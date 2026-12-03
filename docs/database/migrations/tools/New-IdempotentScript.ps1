# Generates an idempotent EF Core migration script that is safe to run with sqlcmd.
#
# EF emits one "IF NOT EXISTS (... __EFMigrationsHistory ...) BEGIN ... END;" guard per operation.
# Several operations in one batch break compilation (SQL Server Msg 207 when a column added by an
# earlier ALTER TABLE is referenced later in the same batch). This script inserts "GO" only before
# each column-0 guard line, which is always outside a BEGIN...END block, so each operation compiles
# in its own batch. The transaction and SET XACT_ABORT are connection-scoped and survive GO.
#
# Usage (from repo root):
#   pwsh docs/database/migrations/tools/New-IdempotentScript.ps1 -From 20261127193325_CatalogProfiles -To 20261128072617_AddStripePaymentSchema -Output docs/database/migrations/dev-apply-2026-11-28/pending-chain.sql

param(
    [string]$From = "0",
    [string]$To = "",
    [Parameter(Mandatory)][string]$Output,
    [string]$Project = "src/EduHub.Data",
    [string]$StartupProject = "src/EduHub.Web"
)

$ErrorActionPreference = "Stop"
$raw = [System.IO.Path]::GetTempFileName()

try {
    $efArgs = @("ef", "migrations", "script", $From, "--idempotent", "--project", $Project, "--startup-project", $StartupProject, "--output", $raw)
    if ($To) { $efArgs = @("ef", "migrations", "script", $From, $To, "--idempotent", "--project", $Project, "--startup-project", $StartupProject, "--output", $raw) }
    & dotnet @efArgs
    if ($LASTEXITCODE -ne 0) { throw "dotnet ef migrations script failed with exit $LASTEXITCODE" }

    $lines = [System.IO.File]::ReadAllLines($raw)
    $out = New-Object System.Collections.Generic.List[string]
    # Filtered indexes require QUOTED_IDENTIFIER ON; sqlcmd defaults it to OFF without -I.
    $out.Add("SET ANSI_NULLS ON;")
    $out.Add("SET QUOTED_IDENTIFIER ON;")
    $out.Add("SET XACT_ABORT ON;")
    $out.Add("GO")
    $guards = 0
    foreach ($line in $lines) {
        if ($line.StartsWith("IF NOT EXISTS (")) {
            $guards++
            if ($out.Count -gt 0 -and $out[$out.Count - 1].Trim() -ne "GO") { $out.Add("GO") }
        }
        $out.Add($line)
    }
    $out.Add("GO")

    $outPath = Join-Path (Get-Location) $Output
    [System.IO.File]::WriteAllLines($outPath, $out, (New-Object System.Text.UTF8Encoding($false)))
    Write-Output "Wrote $Output : $guards guards, $($out.Count) lines"
}
finally {
    Remove-Item $raw -ErrorAction SilentlyContinue
}
