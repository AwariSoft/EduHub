# Defect register

| Status | Finding | Verification or follow-up |
| --- | --- | --- |
| Resolved | Browser video failed against Azurite because the read SAS allowed HTTPS only while the local emulator served HTTP. | Loopback-only read exception verified using a private MP4 in Chrome. Remote SAS remains HTTPS-only. |
| Resolved | Admin user filters produced EF Core query translation errors after applying filters to projected records. | Filters now precede projection. Playwright verified search, details and account access changes. |
| Open | Production instructor media upload and managed identity composition are incomplete. | See the deployment gate and security audit. |
| Open | Public account-email origin depends on host configuration. | Require an explicit allowlist and trusted public origin before staging acceptance. |
| Open | Certificate PDF QA covered Latin script. | Verify and implement Unicode font coverage and shaping before a multilingual rollout. |
| Open | Broader accessibility, representative load testing and cloud restore drills remain pending. | Track in staging and independent acceptance. |
