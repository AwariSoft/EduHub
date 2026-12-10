# Generate the additive Patch 04B EF Core migration and review SQL. Never updates a database.
[CmdletBinding()]
param([string]$SqlOutput = (Join-Path ([System.IO.Path]::GetTempPath()) 'EduHub-Patch04B.sql'))
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$oldMigration = '20261202044635_AddAdministration'
$name = 'AddInstructorVerification'
$settings = @{
    'ASPNETCORE_ENVIRONMENT' = 'Development'
    'DOTNET_ENVIRONMENT' = 'Development'
    'ConnectionStrings__DefaultConnection' = 'Server=(localdb)\MSSQLLocalDB;Database=EduHub_Patch04B_DesignOnly;Trusted_Connection=True;TrustServerCertificate=True;'
    'Database__AutoMigrate' = 'false'
    'Seed__Enabled' = 'false'
    'Stripe__Enabled' = 'false'
    'Commerce__ReconciliationEnabled' = 'false'
    'Media__WorkerEnabled' = 'false'
}
$saved = @{}
function Invoke-Dotnet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet command failed (exit $LASTEXITCODE). Review the output before continuing." }
}
Push-Location $root
try {
    $migrations = @(Get-ChildItem 'src/EduHub.Data/Migrations' -Filter '*.cs' | Where-Object { $_.Name -match '^\d{14}_.+\.cs$' -and $_.Name -notlike '*.Designer.cs' } | Sort-Object Name)
    if ($migrations.Count -ne 20 -or $migrations[-1].BaseName -ne $oldMigration) {
        throw 'Expected exactly 20 baseline migrations ending in AddAdministration. Do not generate a duplicate or out-of-order migration.'
    }
    foreach ($key in $settings.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $settings[$key], 'Process')
    }
    $ef = @('--project', 'src/EduHub.Data', '--startup-project', 'src/EduHub.Web', '--context', 'ApplicationDbContext')
    Invoke-Dotnet tool restore
    Invoke-Dotnet ef migrations add $name @ef --output-dir Migrations
    Invoke-Dotnet ef migrations has-pending-model-changes @ef
    $newMigration = @(Get-ChildItem 'src/EduHub.Data/Migrations' -Filter "*_$name.cs")
    if ($newMigration.Count -ne 1) { throw 'Expected exactly one generated migration.' }
    Invoke-Dotnet ef migrations script $oldMigration $newMigration[0].BaseName @ef --idempotent --output $SqlOutput
    Write-Host "Generated migration: $($newMigration[0].Name)"
    Write-Host "Review-only SQL: $SqlOutput"
    Write-Host 'Review Up/Down and snapshot. No database update was requested. Do not apply to production.'
}
finally {
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key], 'Process') }
    Pop-Location
}
