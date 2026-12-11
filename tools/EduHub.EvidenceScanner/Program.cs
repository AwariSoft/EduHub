using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using EduHub.Data.Entities;
using EduHub.Data.Storage;

try
{
    if (args is ["keygen", var path])
    {
        using var key = RSA.Create(3072);
        // Never overwrite an existing signing key. Store outside the repository and web root.
        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        using (var writer = new StreamWriter(file)) writer.Write(key.ExportPkcs8PrivateKeyPem());
        Console.WriteLine(Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()));
        return 0;
    }
    if (args is ["check", var checkScanner, var sample])
    {
        if (!Path.IsPathFullyQualified(checkScanner) || !File.Exists(checkScanner)) throw new InvalidOperationException("Provide the absolute clamscan executable path.");
        var file = new FileInfo(sample);
        if (!file.Exists || file.Length is <= 0 or > InstructorDocument.MaxBytes) throw new InvalidOperationException("Use a sample of at most 5 MiB.");
        using var checkTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var verdict = await ScanAsync(checkScanner, await File.ReadAllBytesAsync(sample, checkTimeout.Token), checkTimeout.Token);
        Console.WriteLine($"Scanner check: {verdict}. No storage or receipt was changed.");
        return verdict == DocumentScanVerdict.Pending ? 2 : verdict == DocumentScanVerdict.Clean ? 0 : 1;
    }
    if (args is not ["init-local"] && args is not ["scan", _, _])
    {
        Console.Error.WriteLine("Usage: keygen <private-key-file> | init-local | check <absolute-clamscan-path> <sample-file> | scan <private-key-file> <absolute-clamscan-path>");
        return 2;
    }
    var connection = Environment.GetEnvironmentVariable("Media__ConnectionString") ?? throw new InvalidOperationException("Set Media__ConnectionString in this process.");
    var service = new BlobServiceClient(connection);
    if (service.Uri.Scheme != Uri.UriSchemeHttps && !service.Uri.IsLoopback) throw new InvalidOperationException("HTTPS storage required.");
    var container = service.GetBlobContainerClient(AzureInstructorDocumentStorage.ContainerName);
    if (args[0] == "init-local")
    {
        if (!service.Uri.IsLoopback) throw new InvalidOperationException("init-local is restricted to local emulators.");
        await container.CreateIfNotExistsAsync(PublicAccessType.None);
        if ((await container.GetPropertiesAsync()).Value.PublicAccess != PublicAccessType.None) throw new InvalidOperationException("Container must be private.");
        Console.WriteLine("Private local container ready.");
        return 0;
    }
    if ((await container.GetPropertiesAsync()).Value.PublicAccess != PublicAccessType.None) throw new InvalidOperationException("Container must be private.");
    using var signingKey = RSA.Create();
    signingKey.ImportFromPem(await File.ReadAllTextAsync(args[1]));
    var publicKey = Convert.ToBase64String(signingKey.ExportSubjectPublicKeyInfo());
    if (!InstructorScanReceipt.IsValidPublicKey(publicKey)) throw new InvalidOperationException("Invalid signing key.");
    var scanner = args[2];
    if (!Path.IsPathFullyQualified(scanner) || !File.Exists(scanner)) throw new InvalidOperationException("Provide the absolute clamscan executable path.");
    int clean = 0, rejected = 0, pending = 0, skipped = 0;
    await foreach (var item in container.GetBlobsAsync())
    {
        if (!InstructorScanReceipt.IsEvidenceName(item.Name)) continue;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
        var ct = timeout.Token;
        try
        {
            var blob = container.GetBlobClient(item.Name);
            var props = (await blob.GetPropertiesAsync(cancellationToken: ct)).Value;
            if (props.ContentLength is <= 0 or > InstructorDocument.MaxBytes) { pending++; continue; }
            if (await InstructorScanReceipt.ReadAsync(container, blob, props.ETag, publicKey, ct) != DocumentScanVerdict.Pending) { skipped++; continue; }
            var result = await blob.DownloadContentAsync(new BlobDownloadOptions
            { Conditions = new BlobRequestConditions { IfMatch = props.ETag } }, ct);
            var content = result.Value.Content.ToArray();
            if (content.LongLength != props.ContentLength) { pending++; continue; }
            var verdict = await ScanAsync(scanner, content, ct);
            if (verdict == DocumentScanVerdict.Pending) { pending++; continue; }
            await blob.GetPropertiesAsync(new BlobRequestConditions { IfMatch = props.ETag }, ct);
            var receipt = InstructorScanReceipt.Sign(signingKey, blob.Uri, props.ETag, verdict);
            // A racing replacement invalidates the receipt because its ETag will no longer match.
            await container.GetBlobClient(item.Name + InstructorScanReceipt.Suffix)
                .UploadAsync(BinaryData.FromString(receipt), overwrite: true, cancellationToken: ct);
            if (verdict == DocumentScanVerdict.Clean) clean++; else rejected++;
        }
        catch (Exception ex) when (ex is RequestFailedException or IOException or InvalidOperationException or OperationCanceledException or System.ComponentModel.Win32Exception)
        { pending++; Console.Error.WriteLine($"Evidence scan incomplete ({ex.GetType().Name}); no new verdict accepted."); }
    }
    Console.WriteLine($"Clean: {clean}; rejected: {rejected}; pending/errors: {pending}; already signed: {skipped}.");
    return pending == 0 ? 0 : 1;
}
catch (Exception ex)
{
    // Do not print configuration secrets, blob URIs, or private file content.
    Console.Error.WriteLine($"Scanner failed ({ex.GetType().Name}). Check arguments, storage and scanner configuration.");
    return 2;
}

static async Task<DocumentScanVerdict> ScanAsync(string scanner, byte[] content, CancellationToken ct)
{
    var start = new ProcessStartInfo(scanner) { UseShellExecute = false, RedirectStandardInput = true,
        RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
        StandardInputEncoding = new UTF8Encoding(false) };
    start.Environment.Remove("Media__ConnectionString");
    foreach (var arg in new[] { "--fail-if-cvd-older-than=2", "--alert-encrypted=yes", "--alert-exceeds-max=yes", "-" })
        start.ArgumentList.Add(arg);
    using var process = Process.Start(start) ?? throw new InvalidOperationException("Scanner could not start.");
    try
    {
        var stdout = process.StandardOutput.ReadToEndAsync(ct);
        var stderr = process.StandardError.ReadToEndAsync(ct);
        await process.StandardInput.BaseStream.WriteAsync(content, ct);
        process.StandardInput.Close();
        await process.WaitForExitAsync(ct);
        var summary = await stdout;
        var errors = await stderr;
        if (process.ExitCode == 1 && Regex.IsMatch(summary, @"(?m)^Infected files:[ \t]*[1-9][0-9]*[ \t]*\r?$")) return DocumentScanVerdict.Rejected;
        // One stdin target can be counted more than once by ClamAV.
        // Require an explicit clean verdict for that target and a nonempty scan.
        // Fail closed on scanner errors, stale definitions, or a skipped input.
        return process.ExitCode == 0 && string.IsNullOrWhiteSpace(errors) &&
            Regex.IsMatch(summary, @"(?m)^stdin: OK[ \t]*\r?$") &&
            Regex.IsMatch(summary, @"(?m)^Known viruses:[ \t]*[1-9][0-9]*[ \t]*\r?$") &&
            Regex.IsMatch(summary, @"(?m)^Scanned files:[ \t]*[1-9][0-9]*[ \t]*\r?$") &&
            Regex.IsMatch(summary, @"(?m)^Infected files:[ \t]*0[ \t]*\r?$")
            ? DocumentScanVerdict.Clean : DocumentScanVerdict.Pending;
    }
    finally
    {
        if (!process.HasExited) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(CancellationToken.None); }
    }
}
