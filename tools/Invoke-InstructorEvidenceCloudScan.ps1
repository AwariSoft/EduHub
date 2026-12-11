# One controlled scan of the private evidence container. Run on the trusted scanner host, not IIS.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][ValidatePattern('^[a-z0-9]{3,24}$')][string]$StorageAccount,
    [Parameter(Mandatory=$true)][string]$ScannerDll,
    [Parameter(Mandatory=$true)][string]$PrivateKeyFile,
    [Parameter(Mandatory=$true)][string]$ClamScan
)
$ErrorActionPreference='Stop'
foreach ($p in @($ScannerDll,$PrivateKeyFile,$ClamScan)) { if (!(Test-Path -LiteralPath $p -PathType Leaf)) { throw 'Required file is missing.' } }
$ScannerDll=(Resolve-Path -LiteralPath $ScannerDll).Path
$PrivateKeyFile=(Resolve-Path -LiteralPath $PrivateKeyFile).Path
$ClamScan=(Resolve-Path -LiteralPath $ClamScan).Path
if ((Read-Host "Type $StorageAccount to confirm the CLOUD evidence container") -cne $StorageAccount) { throw 'Cloud scan cancelled.' }
$saved=[Environment]::GetEnvironmentVariable('Media__ConnectionString','Process')
try {
    $secret=Read-Host 'Paste short-lived HTTPS container SAS token (not a URL or account key)' -AsSecureString
    $token=[System.Net.NetworkCredential]::new('', $secret).Password.TrimStart('?')
    # Accept only a container SAS for the ordinary public Azure endpoint, not an arbitrary connection string.
    if ($token -match '[;\s#]' -or $token -notmatch '(?:^|&)sr=c(?:&|$)' -or $token -notmatch '(?:^|&)spr=https(?:&|$)' -or $token -notmatch '(?:^|&)sig=[^&]+') { throw 'Expected a container-scoped HTTPS-only SAS token.' }
    if ($token -notmatch '(?:^|&)sp=([rcwl]+)(?:&|$)') { throw 'Use only read/create/write/list permissions.' }
    $permissions=$Matches[1]
    foreach ($permission in @('r','c','w','l')) { if (!$permissions.Contains($permission)) { throw 'Required SAS permission missing.' } }
    $env:Media__ConnectionString="BlobEndpoint=https://$StorageAccount.blob.core.windows.net;SharedAccessSignature=$token"
    & dotnet $ScannerDll scan $PrivateKeyFile $ClamScan
    if ($LASTEXITCODE -ne 0) { throw "Scanner returned $LASTEXITCODE. Inspect counts and resolve errors before activation." }
} finally {
    [Environment]::SetEnvironmentVariable('Media__ConnectionString',$saved,'Process')
    Remove-Variable secret,token -ErrorAction SilentlyContinue
}
