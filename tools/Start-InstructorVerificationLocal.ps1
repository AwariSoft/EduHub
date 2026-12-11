param(
    [Parameter(Mandatory = $true)] [string] $PublicKeyFile
)
$ErrorActionPreference = 'Stop'
$publicKey = (Get-Content -LiteralPath $PublicKeyFile -Raw).Trim()
if ([string]::IsNullOrWhiteSpace($publicKey)) { throw 'Public key file is empty.' }
Set-Location (Join-Path $PSScriptRoot '..')
# Process-local overrides only. Never point this script at production services.
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=EduHub_InstructorVerification_Dev;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True'
$env:Database__AutoMigrate = 'true'
$env:Seed__Enabled = 'false'
$env:InstructorVerification__Enabled = 'true'
$env:InstructorDocuments__Enabled = 'true'
$env:InstructorDocuments__TrustDefenderIndexTags = 'false'
$env:InstructorDocuments__UseSignedScanReceipts = 'true'
$env:InstructorDocuments__ScanPublicKey = $publicKey
$env:Media__ConnectionString = 'UseDevelopmentStorage=true'
$env:Media__AuthoringEnabled = 'false'
$env:Media__WorkerEnabled = 'false'
$env:CourseThumbnails__Provider = 'Local'
$env:CourseThumbnails__Root = 'D:\DEPI\EduHub-Audit\Patch04H-Thumbnails'
$env:Email__Provider = 'File'
$env:Email__FileDirectory = 'D:\DEPI\EduHub-Audit\Patch04H-Mail'
# Whitespace deliberately overrides any hosted URL in User Secrets without failing the origin validator.
$env:Email__PublicBaseUrl = ' '
$env:Stripe__Enabled = 'false'
$env:Commerce__ReconciliationEnabled = 'false'
Remove-Item Env:Seed__AdminPassword, Env:Seed__AdminEmail -ErrorAction SilentlyContinue
# Launch in a dedicated terminal; close it after testing to discard the environment overrides.
dotnet run --project src/EduHub.Web -c Release --no-build --no-launch-profile --urls 'https://localhost:7021'
exit $LASTEXITCODE
