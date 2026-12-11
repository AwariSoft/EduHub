# Builds review-only release artifacts. Never deploys or connects to the hosted DB.
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$out = [IO.Path]::GetFullPath($OutputDirectory)
if ($out.TrimEnd('\','/') -eq $root.TrimEnd('\','/') -or $out.StartsWith($root.TrimEnd('\','/') + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Choose an output directory outside the repository.' }
if (Test-Path -LiteralPath $out) { throw 'Choose a new, nonexistent output directory.' }
$baseline = '20261202044635_AddAdministration'
$settings = @{
    ASPNETCORE_ENVIRONMENT = 'Development'; DOTNET_ENVIRONMENT = 'Development'
    ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=EduHub_Patch04I_DesignOnly;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True'
    Database__AutoMigrate = 'false'; Seed__Enabled = 'false'
    Seed__AdminEmail = ''; Seed__AdminPassword = ''
    InstructorVerification__Enabled = 'false'; InstructorDocuments__Enabled = 'false'
    InstructorDocuments__UseSignedScanReceipts = 'false'; InstructorDocuments__ScanPublicKey = ' '
    Media__ConnectionString = 'UseDevelopmentStorage=true'; Media__WorkerEnabled = 'false'; Media__AuthoringEnabled = 'true'
    Email__Provider = 'File'; Email__FileDirectory = (Join-Path $out 'local-only-mail'); Email__PublicBaseUrl = ' '
    CourseThumbnails__Provider = 'Local'; CourseThumbnails__Root = (Join-Path $out 'local-only-thumbnails')
    Stripe__Enabled = 'false'; Commerce__ReconciliationEnabled = 'false'
}
$saved = @{}
function Run-Dotnet { & dotnet @args; if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE). No release should be deployed." } }
function Write-Ascii([string]$Path,[string]$Content) { [IO.File]::WriteAllText($Path,$Content,[Text.Encoding]::ASCII) }
Push-Location $root
try {
    $dirty = @(git status --porcelain --untracked-files=normal)
    if ($LASTEXITCODE -ne 0 -or $dirty.Count -ne 0) { throw 'Commit the reviewed changes (including the generated migration and local hotfixes) before packaging.' }
    $sha = (git rev-parse HEAD).Trim(); if ($LASTEXITCODE -ne 0 -or $sha -notmatch '^[a-f0-9]{40}$') { throw 'Unable to identify commit.' }
    $files = @(Get-ChildItem 'src/EduHub.Data/Migrations' -Filter '*.cs' | Where-Object { $_.Name -match '^\d{14}_.+\.cs$' -and $_.Name -notlike '*.Designer.cs' } | Sort-Object Name)
    if ($files.Count -ne 21 -or $files[19].BaseName -ne $baseline -or $files[20].BaseName -notmatch '^\d{14}_AddInstructorVerification$') { throw 'Expected 20 baseline migrations followed by the existing AddInstructorVerification migration. Do not generate another migration.' }
    $target = $files[20].BaseName
    if (!(Test-Path (Join-Path $files[20].DirectoryName ($target + '.Designer.cs')))) { throw 'Migration designer file missing.' }
    # Refuse local production config overrides rather than packaging credentials accidentally.
    if (@(Get-ChildItem 'src/EduHub.Web' -Filter 'appsettings*.json' | Where-Object { $_.Name -notin @('appsettings.json','appsettings.Development.json') }).Count -ne 0) { throw 'Move custom appsettings files outside the source tree before release packaging. Keep hosted secrets in host configuration.' }
    if ((Get-Content 'src/EduHub.Web/EduHub.Web.csproj' -Raw) -match '(?i)NU190[1-4]') { throw 'Remove historical vulnerability warning suppression before packaging.' }
    $runtimes = @(dotnet --list-runtimes); if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect installed runtimes.' }
    foreach ($runtime in @('Microsoft.NETCore.App','Microsoft.AspNetCore.App')) {
        $patched = @($runtimes | Where-Object { $_ -match ('^' + [regex]::Escape($runtime) + ' (10\.0\.\d+) ') -and [version]$Matches[1] -ge [version]'10.0.16' })
        if ($patched.Count -eq 0) { throw "Install a supported, patched .NET 10 runtime ($runtime >= 10.0.16) before packaging." }
    }
    New-Item -ItemType Directory -Path $out | Out-Null
    foreach ($k in $settings.Keys) { $saved[$k] = [Environment]::GetEnvironmentVariable($k,'Process'); [Environment]::SetEnvironmentVariable($k,$settings[$k],'Process') }
    Run-Dotnet tool restore
    Run-Dotnet restore EduHub.slnx --force-evaluate --no-cache -warnaserror -p:NuGetAudit=true -p:NuGetAuditMode=all -p:NuGetAuditLevel=low
    $audit = (& dotnet list EduHub.slnx package --vulnerable --include-transitive --format json --no-restore | Out-String)
    if ($LASTEXITCODE -ne 0) { throw 'Package audit failed.' }
    $auditPath = Join-Path $out 'nuget-audit.json'; [IO.File]::WriteAllText($auditPath,$audit)
    $report = $audit | ConvertFrom-Json
    # Some SDKs omit projects with no vulnerable packages. Strict audited restore above is the main gate.
    if ($null -eq $report -or $null -eq $report.version) { throw 'Unrecognized NuGet audit JSON; inspect report.' }
    if ($audit -match '(?i)NU190[0-5]') { throw 'NuGet audit reported a vulnerability or source error; inspect report.' }
    foreach ($p in $report.projects) { foreach ($f in $p.frameworks) { foreach ($pkg in (@($f.topLevelPackages) + @($f.transitivePackages))) { if ($null -ne $pkg -and @($pkg.vulnerabilities | Where-Object { $_ }).Count -gt 0) { throw 'Vulnerable package detected; inspect nuget-audit.json.' } } } }
    Run-Dotnet build EduHub.slnx -c Release --no-restore -warnaserror
    Run-Dotnet test EduHub.slnx -c Release --no-build --logger trx --results-directory (Join-Path $out 'test-results')
    $trx = @(Get-ChildItem (Join-Path $out 'test-results') -Filter '*.trx')
    $total=0; $passed=0; $failed=0
    foreach ($file in $trx) { [xml]$x=Get-Content -LiteralPath $file.FullName -Raw; $c=$x.TestRun.ResultSummary.Counters; $total += [int]$c.total; $passed += [int]$c.passed; $failed += [int]$c.failed }
    if ($trx.Count -ne 3 -or $total -ne $passed -or $failed -ne 0 -or $passed -lt 483) { throw "Regression gate failed: total=$total passed=$passed failed=$failed reports=$($trx.Count)." }
    $ef = @('--project','src/EduHub.Data','--startup-project','src/EduHub.Web','--context','ApplicationDbContext','--configuration','Release','--no-build')
    Run-Dotnet ef migrations has-pending-model-changes @ef
    Run-Dotnet ef migrations script $baseline $target @ef --idempotent --output (Join-Path $out '04I-Migration-REVIEW.sql')
    # Produce exact-history checks for before and after the reviewed migration. Read-only.
    foreach ($stage in @('Before','After')) {
        $ids = if ($stage -eq 'Before') { $files[0..19] } else { $files }
        $values = ($ids | ForEach-Object { "(N'$($_.BaseName)')" }) -join ",`r`n"
        $tableCheck = if ($stage -eq 'Before') { "IF OBJECT_ID(N'dbo.InstructorApplication',N'U') IS NOT NULL OR OBJECT_ID(N'dbo.InstructorDocument',N'U') IS NOT NULL OR OBJECT_ID(N'dbo.InstructorReview',N'U') IS NOT NULL THROW 51002, 'Unexpected verification tables; stop.', 1;" } else { "IF OBJECT_ID(N'dbo.InstructorApplication',N'U') IS NULL OR OBJECT_ID(N'dbo.InstructorDocument',N'U') IS NULL OR OBJECT_ID(N'dbo.InstructorReview',N'U') IS NULL THROW 51002, 'Verification tables missing; stop.', 1;" }
        $sql = @"
-- Run separately in the intended database. This does not change persistent data.
SELECT @@SERVERNAME AS ServerName, DB_NAME() AS DatabaseName;
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL THROW 51000, 'Migration history missing; stop.', 1;
DECLARE @Expected TABLE (MigrationId nvarchar(150) PRIMARY KEY);
INSERT INTO @Expected VALUES
$values;
IF EXISTS (SELECT MigrationId FROM @Expected EXCEPT SELECT MigrationId FROM dbo.__EFMigrationsHistory)
 OR EXISTS (SELECT MigrationId FROM dbo.__EFMigrationsHistory EXCEPT SELECT MigrationId FROM @Expected)
 THROW 51001, 'Unexpected migration history; stop and investigate.', 1;
$tableCheck
SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
SELECT N'$stage migration check passed' AS Result;
"@
        Write-Ascii (Join-Path $out "04I-$stage-ReadOnly.sql") $sql
    }
    $web = Join-Path $out 'web'; $scanner = Join-Path $out 'scanner'
    Run-Dotnet publish src/EduHub.Web -c Release --no-build --no-restore --self-contained false -o $web
    Run-Dotnet publish tools/EduHub.EvidenceScanner -c Release --no-build --no-restore --self-contained false -o $scanner
    Remove-Item (Join-Path $web 'appsettings.Development.json') -ErrorAction SilentlyContinue
    foreach ($dir in @($web,$scanner)) {
        $suspect = @(Get-ChildItem $dir -Recurse -File | Where-Object { $_.Extension -in @('.pem','.pfx','.p12','.key','.publishSettings','.pubxml','.user') -or $_.Name -eq '.env' -or $_.Name -eq 'secrets.json' })
        if ($suspect.Count -gt 0) { throw 'Unexpected private configuration or key file in publish output. Review before packaging.' }
    }
    if (!(Test-Path (Join-Path $web 'web.config')) -or !(Test-Path (Join-Path $web 'EduHub.Web.dll')) -or !(Test-Path (Join-Path $scanner 'EduHub.EvidenceScanner.dll'))) { throw 'Publish output incomplete.' }
    Compress-Archive -Path (Join-Path $web '*') -DestinationPath (Join-Path $out 'EduHub-Web.zip')
    Compress-Archive -Path (Join-Path $scanner '*') -DestinationPath (Join-Path $out 'EduHub-Scanner.zip')
    Write-Ascii (Join-Path $out 'RELEASE.txt') "Commit: $sha`r`nMigration: $target`r`nTests passed: $passed/$total`r`nReview required. No production change executed.`r`n"
    $hashes = Get-ChildItem -LiteralPath $out -File |
    Where-Object { $_.Name -ne "SHA256.csv" } |
    ForEach-Object {
        Get-FileHash -LiteralPath $_.FullName `
            -Algorithm SHA256 -ErrorAction Stop
    }

$hashes |
    Select-Object Algorithm, Hash, Path |
    Export-Csv `
        -LiteralPath (Join-Path $out "SHA256.csv") `
        -NoTypeInformation `
        -Encoding UTF8 `
        -ErrorAction Stop
    Write-Host "Release candidate prepared: $out. Inspect archives, configuration, SQL and audit evidence before deployment."
} finally {
    foreach ($k in $saved.Keys) { [Environment]::SetEnvironmentVariable($k,$saved[$k],'Process') }
    Pop-Location
}
