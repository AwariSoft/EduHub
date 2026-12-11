# Patch 04H — Signed evidence scanning and acceptance

Baseline: fb18746 plus patches 04B through 04G, with the reported Razor `section` rename and media-authoring test isolation correction. No new migration. The local generated migration and model snapshot from 04B are not included in this patch and must remain in your checkout. No new NuGet dependency is introduced. The solution now also builds the operator-only `EduHub.EvidenceScanner` console tool; the web publish does not deploy the tool.

## What changed and why

The previous `TrustDefenderIndexTags` switch is retired. Azure Blob index tags are not tamper-resistant and are no longer read by the evidence adapter. A separate RSA-signed receipt (`.scan-v1` next to each evidence blob) binds a clean/rejected verdict to the exact storage URI and ETag. The verifier receives only a public key; the scanner alone has the private key. The adapter reads receipts with a bounded, conditional request and requires the signed ETag on document download. Missing, altered, wrong-key, wrong-version and unsigned receipts fail closed. The database Clean flag alone never authorizes submission, approval or download. Drafts can refresh an old Clean verdict and return to pending/rejected if its receipt is missing or invalid.

The offline operator utility downloads only generated evidence names in the private `instructor-documents` container. It uses conditional reads, 5 MiB size bounds, ClamAV with current definitions (at most two days old), encrypted-document and scan-limit alerts, and a four-minute per-file operation timeout. A clean result requires exit 0 and a one-file, zero-infection scan summary with no stderr. An infected result requires exit 1 with a positive infected count; all other outcomes remain pending. No web endpoint accepts verdicts. Neither the private key nor a verdict-setting API belongs in the application. The scanner skips already valid receipts; there is no scheduled rescan, receipt expiry, or automatic retry. Scanner success does not prove a file is safe against every threat.

This model is intended for isolated development and a controlled, low-volume pilot. Run the scanner under a trusted, restricted account on a dedicated, patched machine for real applicant evidence; never execute or open unknown files on the scanner host. Do not let untrusted users access the scanner, keys, or storage credentials. The tool is a manual sweep, not a daemon or a production malware-scanning SLA. It does not run on MonsterASP.NET. Production onboarding requires an approved operating model, secrets management, periodic scanning/monitoring, review of sandbox isolation, quota/retention controls and a verified cloud smoke test. Azure storage charges may still apply. If a scanner is offline, applicants wait; never fake a scan result or set database Clean manually.

## Local setup (all evidence and data isolated)

1. Stop EduHub. Apply the Git patch, then `dotnet build EduHub.slnx -c Release -warnaserror`. Run tests as described below.
2. Install a supported current ClamAV Windows build from https://www.clamav.net/downloads. Configure freshclam using the installed `conf_examples/freshclam.conf.sample` or `.example` (actual filename depends on distribution); remove/comment its `Example` directive, configure a writable DatabaseDirectory if needed, and run `freshclam.exe --config-file=<absolute config path>`. ClamAV must load that database by default when `clamscan.exe` runs. Check the official configuration docs and `clamscan --version`. Do not turn off the scanner's safety flags if checks fail.
3. Start Azurite in a separate PowerShell terminal (do not run two instances on the same port):
   ```powershell
   New-Item -ItemType Directory -Force 'D:\DEPI\EduHub-Audit\Patch04H-Azurite' | Out-Null
   azurite --location 'D:\DEPI\EduHub-Audit\Patch04H-Azurite'
   ```
4. In another terminal from the repository, prepare a local-only keypair and container. Restrict the directory to your own account using NTFS permissions; do not commit or upload the private PEM. The public key is safe to share with the application. Generate once; subsequent runs reuse the same key.
   ```powershell
   $scanner = '.\tools\EduHub.EvidenceScanner\bin\Release\net10.0\EduHub.EvidenceScanner.dll'
   $keyDir = Join-Path $env:LOCALAPPDATA 'EduHub\Patch04H-LocalScanner'
   New-Item -ItemType Directory -Force $keyDir | Out-Null
   $private = Join-Path $keyDir 'scanner-private.pem'
   $public = Join-Path $keyDir 'scanner-public.txt'
   if (!(Test-Path $private)) {
       $pub = & dotnet $scanner keygen $private
       if ($LASTEXITCODE -ne 0) { throw 'Key generation failed.' }
       $pub | Set-Content -LiteralPath $public -Encoding ascii
   }
   if (!(Test-Path $public)) { throw 'Recover the matching public key before proceeding.' }
   $env:Media__ConnectionString = 'UseDevelopmentStorage=true'
   dotnet $scanner init-local
   if ($LASTEXITCODE -ne 0) { throw 'Local container setup failed.' }
   ```
5. Optional scanner preflight: `dotnet $scanner check 'C:\Program Files\ClamAV\clamscan.exe' 'D:\path\to\EduHub_Test_Instructor_CV.pdf'`. Expected `Scanner check: Clean` and exit 0. Adjust the executable and sample paths. To verify a negative detection in a disposable test environment, use the official harmless EICAR test file (https://www.eicar.org/download-anti-malware-testfile/); it may be quarantined by endpoint protection. Run `check` on that file and expect Rejected, never use real malware. `check` never accesses Azure or creates receipts. If the check returns Pending, inspect ClamAV directly on the synthetic sample and resolve its configuration, definitions or compatibility. Do not suppress errors or issue a clean receipt by hand.
6. In a fresh application terminal (repository root), start:
   ```powershell
   $public = Join-Path $env:LOCALAPPDATA 'EduHub\Patch04H-LocalScanner\scanner-public.txt'
   & .\tools\Start-InstructorVerificationLocal.ps1 -PublicKeyFile $public
   ```
   It uses the existing `EduHub_InstructorVerification_Dev` LocalDB database, Azurite, file email, local thumbnails, disabled Stripe and no account seeding. It assumes the local test admin was already seeded. It deliberately overrides the public email base URL with whitespace: account links use the local request origin and lifecycle mail omits the public link. It does not modify User Secrets or hosted environment variables. Close the terminal when finished. If PowerShell execution policy blocks the script, inspect it and run the equivalent commands manually rather than changing machine-wide policy.
7. Sign into the existing fictional Student applicant, open `/InstructorApplication?step=3`, upload the sample CV. Confirm PendingScan and that submission/download is blocked. In the scanner terminal from step 4 (with local storage variable still set):
   ```powershell
   $clam = 'C:\Program Files\ClamAV\clamscan.exe'
   dotnet $scanner scan $private $clam
   ```
   Expect a clean count for the sample. For subsequent uploads, run the same scan command again. In the browser click Refresh scan, confirm Clean, continue to review, accept declaration and submit. Sign in as local Admin, review, begin, assess, approve/reject/request changes. Use only synthetic evidence for the demonstration and never falsely verify an actual applicant. Inspect in-app notifications and `D:\DEPI\EduHub-Audit\Patch04H-Mail`. Sign out/in after approval and test the instructor workspace. The sample portfolio/demo URLs are placeholders, not real qualifications.

## Automated tests

```
dotnet build EduHub.slnx -c Release -warnaserror
dotnet test EduHub.slnx -c Release --no-build --filter "FullyQualifiedName~InstructorVerification|FullyQualifiedName~Instructor_policy_rechecks_database|FullyQualifiedName~Instructor_role_alone"
dotnet test EduHub.slnx -c Release --no-build --logger trx --results-directory D:\DEPI\EduHub-Audit\Patch04H
```

Expected count 483 = 467 - 6 obsolete tag mapping cases + 20 receipt cases + 2 new integration cases. This is an expected count, not an executed result. The normal suite uses simulated document storage and does not require ClamAV, Azurite or actual Azure. Confirm `Media:AuthoringEnabled=true` remains in the integration factory. Never run these tests against production SQL. The tests check signatures, replay/tampering, key validity, generated keys, invalidation of clean draft status, and racing administrative decisions. They do not prove the live scanner/SDK/host combination works; manual acceptance is mandatory.

## Release gates before 04I

- Build clean; all tests pass; 21 migrations and no pending model changes. Review the locally generated additive migration and dry-run against an isolated DB restored from a representative backup (with sensitive data protected).
- Test a clean PDF through real Azurite, scan rejection or scanner unavailable, unauthorized direct requests, invalid/oversize uploads, removal/replacement, receipt deletion and re-scan in a disposable environment, approval/rejection/revision, SMTP failure and role access. Never delete live receipts or deliberately modify real evidence for testing.
- Verify responsive layout at 390px, 768px, 1440px; test keyboard navigation and error messages. Verify private no-store downloads and attachment disposition; no anonymous/SAS evidence URLs.
- Verify actual Azure container private, scanner can read/upload only intended evidence/receipts, no public access, no unrelated media changes. Use separate keys for local and production. On the application configure `InstructorDocuments:Enabled=true`, `InstructorDocuments:UseSignedScanReceipts=true`, `InstructorDocuments:ScanPublicKey=<production public key>` only after the scanner and cloud workflow are tested. Keep legacy flag off. Production storage/operator secrets are not shared or committed.
- Production scan availability, signing key backup/rotation, compromise response, orphan cleanup and retention policy must be accepted. Rotation invalidates old receipts; re-scan before restoring access. Do not blindly delete database records, evidence, or receipts. For continuous unrestricted production, prefer a hardened separate scanning service with authenticated version-bound results, retries, monitoring and periodic re-scans; this manual utility is not that service.
- Review SMTP deliverability; best-effort post-commit email remains unchanged. Existing video/media tokens have their previous lifetime; no platform-wide security certification is claimed.

## References

- https://learn.microsoft.com/en-us/azure/defender-for-cloud/understand-malware-scan-results
- https://learn.microsoft.com/en-us/azure/storage/blobs/concurrency-manage
- https://docs.clamav.net/manual/Usage/Scanning.html
- https://docs.clamav.net/manual/Usage/SignatureManagement.html
- https://cheatsheetseries.owasp.org/cheatsheets/File_Upload_Cheat_Sheet.html
