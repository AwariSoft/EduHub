# Azure deployment readiness checklist

The local Release is suitable for the isolated graduation demonstration. Azure staging and production remain separate acceptance gates. The proposed topology, local publish validation and cost assumptions are in the [deployment guide](DEPLOYMENT_GUIDE.md).

## Owner approvals and access

- [ ] Approve an Azure subscription and spending cap, region, resource group, App Service tier and optional Front Door tier. Supply subscription and tenant IDs and confirm regional availability.
- [ ] Grant the deployer scoped access to provision only approved resources. For GitHub Actions deployment, create a federated OIDC identity with the correct repository/environment subject, tenant ID, subscription ID, client ID and environment approver. The existing workflow packages locally and contains no Azure deployment.
- [ ] Supply the public DNS hostname and access to manage DNS verification and custom-domain records. Provision TLS through the chosen Azure service. Use this trusted HTTPS origin for checkout, certificates and account-email links.

## Azure resources and settings

| Resource | Required inputs and configuration |
| --- | --- |
| App Service | Linux plan, .NET 10 runtime, HTTPS-only, restricted hostnames, staging host, service identity, persistent thumbnail and Data Protection storage, approved FFmpeg runtime for the production media pipeline |
| Azure SQL Database | SQL server hostname, database name, Entra admin and migration identity, approved firewall or private connectivity, runtime DML principal, backup retention and restore drill. Set `ConnectionStrings__DefaultConnection` through the approved secret or Entra connection strategy. Keep `Database__AutoMigrate=false` |
| Azure Storage | Account name, private uploads and videos containers, capacity and retention, and approved read and write permissions. The current host accepts `Media__ConnectionString` from Key Vault. `Media__AccountUri` uses the app system-assigned managed identity. Configure private-container read/write/delete access and account-scope user-delegation permission |
| Key Vault | Vault name and app identity read access. Store the approved SQL credential if applicable, Stripe secrets and SMTP credentials. Use Key Vault references in App Service settings |
| Front Door and monitoring | DNS zone and origin names, caching only for approved public assets, private/account/webhook paths bypass cache, Application Insights and Log Analytics workspace, liveness and readiness probes, responder contacts and budgets |

## Provider configuration

- [ ] **Stripe**. Supply access to a dedicated sandbox and a restricted API key with the permissions required by the configured Checkout and reconciliation operations. Store it as `Stripe__SecretKey`. Configure an HTTPS event endpoint at `/webhooks/stripe`, obtain its endpoint signing secret as `Stripe__WebhookSecret`, and set `Stripe__PublicBaseUrl` and `Stripe__Enabled=true`. Use the pinned Stripe.net 53.2.0 webhook API version `2026-11-18.endive`. Register `checkout.session.completed`, `checkout.session.async_payment_succeeded`, `checkout.session.async_payment_failed`, `checkout.session.expired`, `refund.created` and `refund.updated`. Verify full and partial refunds in the sandbox and reconcile against EduHub. Treat live keys and payments as a separate approval. [Stripe webhook configuration](https://docs.stripe.com/webhooks)
- [ ] **Email**. Supply an SMTP relay hostname and port, STARTTLS support, SMTP user and password or the approved equivalent, a verified sender address/domain, and DNS records required by the provider. Configure `Email__Provider=Smtp`, `Email__Host`, `Email__Port`, `Email__UseSsl=true`, `Email__User`, `Email__Password` and `Email__FromAddress`. Test registration confirmation and password reset with approved staging recipients.
- [ ] **Certificates**. Set `Certificates__PublicBaseUrl` to the public HTTPS origin and confirm the approved iText license. LinkedIn profile links need a publicly reachable verification URL. Test the destination with a consenting account before claiming profile sharing was accepted.

## Technical release gates

- [ ] Verify App Service FFmpeg, temporary storage and request limits, then enable `Media__AuthoringEnabled=true` in staging. Resolve the trusted account-email origin finding.
- [ ] Verify the private Blob signing and range access configuration. Confirm hosted preview, verified backups, rollback compatibility and monitoring.
- [ ] Verify the identity, payment, media, quiz, certificate and reporting journeys in staging. Approve live release only after reviewing the audit findings and known local gaps.
- [ ] If live checkout is required, approve the application changes and separate validation needed for live mode. The current Stripe options validator accepts test-mode keys only. A live key alone cannot enable checkout.
- [ ] Rotate test credentials and protect the admin bootstrap account. Keep `Seed__Enabled=false` for ordinary app starts.

Provide secrets in the configured vault or local secret store. Documentation and Git require only variable names and resource identifiers.
