# Peppol Workspace — administrator guide

## Deployment layout and identities

Use a supported Windows Server release, preferably 2022 or 2025, with trusted internal HTTPS. Keep the desktop API on the LAN. The internet-facing reverse proxy must expose only exact `/webhooks/test` and, after production approval, `/webhooks/live` POST routes. Never publish `/api`, settings, files or health endpoints.

Suggested folders: `C:\Apps\Peppol\Server`, `C:\Apps\Peppol\Worker`, and `D:\PeppolArchive`. The archive is shared by the API and processor; it is never served as static web content. Test and Live occupy separate subdirectories and database records.

Create AD groups `DOMAIN\Peppol-Users` and `DOMAIN\Peppol-Admins`. Add the deployment administrator to the admin group before first sign-in. Group membership is managed in AD, not by storing employee passwords in the app. Configure the actual group names in `Setup:Access.UserGroup` and `Setup:Access.AdminGroup`. Admins also have normal user access. Domain PCs and the server must have working DNS and synchronized time.

Use separate least-privilege domain service accounts/gMSAs for the IIS app pool and worker. Both need SQL access and read/write access to the archive. The worker must have permission to log on as a service and execute its bundled Java runtime. Grant write access only to these identities and the designated backup operators, not to desktop users. Use NTFS ACLs and volume encryption on the server. Do not grant application identities database-owner or schema-alteration rights during ordinary operation.

## SQL Server and application settings

Create an empty `Peppol` database. Use a short-lived deployment identity with DDL permissions for the initial migration; run `Peppol.Server.exe --migrate` from the Server folder with its local configuration in place. This applies all embedded Entity Framework migrations, including inbox processing and partner invoice email fields. Review the migrations in the Infrastructure project. The migration command maintains `__EFMigrationsHistory` and runs the required SQL scripts.

Application identities need SELECT/INSERT/UPDATE on Documents, Artifacts, Attempts, Jobs, Inbox, Settings, PartnerPolicies, EmailTests and InboxNotifications, and SELECT/INSERT on Events. The database trigger rejects updates or deletion of audit rows. Grant no DELETE permission. Only the application service accounts should directly access these tables. File hashes and the append-only application history detect certain changes; the system is not certified WORM storage and does not prevent a privileged system/database administrator from tampering.

Copy `deploy/appsettings.Local.example.json` as `appsettings.Local.json` into **both** Server and Worker. Set the same connection string and archive path in each. Replace sample domain, hostnames and proxy address. Configure the SQL server certificate; keep `Encrypt=true;TrustServerCertificate=false`. Set `AllowedHosts` to your actual names. Retain `Safety:AllowLive=false` throughout development. Optional exact storage hostname lists are `Setup:Test.DownloadHosts` and `Setup:Live.DownloadHosts`; obtain these from Digiteal when using download-link reception. Arbitrary S3 domains, wildcards, IP literals and redirect chains are not accepted.

The server and worker load `appsettings.Local.json` after their defaults; keep this file outside source control. Secrets entered in Settings are DPAPI-encrypted for this Windows machine before storage. Protect SQL backups and local configuration with the same care as the archive.

## Deployment-specific values

Set these values in the local JSON files on both components. The checked-in template leaves participant details blank. The application reads `Safety` and `Corrections` directly from deployment configuration. Saved settings in SQL take precedence over `Setup` defaults.

| Key | Value |
|---|---|
| `Safety:TestIdentifier` | Your registered test participant, with a four-digit scheme, a colon and the participant value. Test delivery and company management require a match. |
| `Safety:TestVatNumber` | Your test VAT number. Required when the buyer in the source invoice has a VAT entry. This value is separate from the participant identifier. |
| `Setup:Company.Identifier` | The company identifier for the initial profile. Match the test participant while onboarding in Test. |
| `Setup:Company.CountryCode` | The two-letter country code for the company address. Complete the name and postal address in Settings. |
| `Setup:Notifications.InboxEnabled` | Defaults to `"false"`. Set the notification mailbox in Settings before enabling notifications. Test messages use the SMTP test mailbox. |

Use the identifiers issued to your organization. The repository XML files are synthetic fixtures for offline tests. Create a separate test invoice outside the repository with your own supplier endpoint for a provider round trip.

The optional Luxembourg registration correction requires all three `Corrections` fields. Set `Identifier` to the supplier's `9938:LU` identifier with eight digits, `SupplierName` to the exact legal name, and `RegistrationNumber` to the verified RCS number. Leave the section blank to disable this mapping. Tax category suggestions remain available. Users must review and approve changes before the server creates a corrected copy.

## Desktop sign-in policy

The client sends Windows credentials only to HTTPS origins explicitly approved on the machine. Deploy a multi-string registry value named `AllowedServerOrigins` under `HKLM\SOFTWARE\Policies\PeppolWorkspace` in the 64-bit registry view. The first valid entry is the initial login address. No origin is trusted by default.

For example, replace the reserved example host with your internal DNS name. Run the following in elevated 64-bit PowerShell on a test workstation or distribute the equivalent policy centrally. The command replaces the allowed list.

```powershell
$policy = 'HKLM:\SOFTWARE\Policies\PeppolWorkspace'
New-Item -Path $policy -Force | Out-Null
New-ItemProperty -Path $policy -Name AllowedServerOrigins -PropertyType MultiString -Value @('https://peppol.internal.example') -Force
```

List each approved scheme, hostname and optional port exactly. Paths, query strings, IP addresses and usernames are rejected. Keep the public webhook hostname separate.

## IIS and worker service

Install the current .NET 10 Hosting Bundle for the IIS ASP.NET Core module, even though the application ZIP includes its runtime. Create an application pool with **No Managed Code**, 64-bit enabled, and the provisioned domain identity. Point an HTTPS IIS site to the Server folder. The supplied `web.config` configures the executable and 60 MB request ceiling.

Enable **both Anonymous Authentication and Windows Authentication** on the IIS site. Anonymous is required so Digiteal callbacks reach the application’s own Basic-auth check. `/api` requires Windows authentication and an authorized AD group in application policy. Do not configure IIS Basic Authentication for this site. In a domain environment, configure the HTTP SPN for the internal service hostname when using a custom app-pool identity; check Kerberos/Windows sign-in from an actual client PC. The reverse proxy never carries employee sign-in traffic.

Ensure the Worker folder also contains `appsettings.Local.json` and the packaged `validation` directory. With service-install privileges, run:

```powershell
.\deploy\Install-Worker.ps1 -Executable 'C:\Apps\Peppol\Worker\Peppol.Worker.exe' -ServiceAccount 'DOMAIN\PeppolSvc$'
```

The gMSA must already be installed and usable on this machine. Use **one worker instance per deployment**; SQL row locks protect claims, and stale jobs are recovered after 15 minutes. Interrupted external submissions become Outcome unknown and are not automatically resent. Provider notifications waiting for correlation retry with backoff; failed jobs remain visible to admins for review and retry.

## Reverse proxy and network rules

Adapt `deploy/nginx-webhook.conf.example` to your proxy. Use a trusted certificate on both internet-to-proxy and proxy-to-Windows HTTPS hops. Set `ReverseProxy:Address` to the actual proxy IP so forwarded headers are trusted only from that proxy. Preserve the Authorization header and raw body. Allow a 60 MB body limit and at least 60 seconds response time; processing occurs after durable webhook capture.

Network policy:

| Source | Destination | Port | Purpose |
|---|---|---|---|
| Authorized employee LAN PCs | Windows API server | TCP 443 | Internal Windows-authenticated API |
| Digiteal test webhook address | Public reverse proxy | TCP 443 | Exact `/webhooks/test` route |
| Reverse proxy | Windows API server | TCP 443 | Forward webhook requests |
| API and worker | SQL server | Configured SQL TCP port | Shared database |
| Worker/API server | `api-test.digiteal.eu` | TCP 443 | Sandbox API |
| Worker | Approved provider download hostnames | TCP 443 | Temporary document links |
| Worker | Company SMTP/Exchange server | TCP 587 or 465 | TLS email submission |

Also retain your ordinary domain DNS, time and AD connectivity. Use a fixed SQL port rather than opening arbitrary dynamic ranges. The example proxy configuration denies access until you add the verified Digiteal source addresses for the selected environment. See [Digiteal security documentation](https://doc.digiteal.eu/docs/security).

## Configure and verify Digiteal Test

In app Settings complete the company name and postal address, test API username/password, company SMTP sender, company test mailbox, and webhook username/password. Webhook passwords need at least 20 characters. SMTP uses mandatory STARTTLS on ordinary ports or TLS immediately on 465, and validates the server certificate. For an internal relay on port 25, it must advertise STARTTLS. Use a relay restricted to the worker identity/IP and approved sender address.

Set Public webhook base URL to your public origin, for example `https://peppol-webhook.example.com`, without a webhook path. The Configure webhooks action registers the environment-specific path for incoming generic documents, asynchronous outcomes, transport receipts, technical responses, invoice responses and future-validation warnings. This action replaces existing webhook configuration; review its prompt. Check participant registration in Settings. Register or update a participant only after reviewing the profile and confirming that your account has permission to do so.

The recipient lookup uses the authenticated generic capabilities endpoint and matches both document type and process. During Test, the effective recipient is always the company test identifier. The application conservatively offers fallback only on an explicit `RECIPIENT_NOT_IN_PEPPOL` business result; it does not interpret an ambiguous 404 as absence. See [the capabilities contract](https://doc.digiteal.eu/reference/retrievegenericsupportedpeppoldocuments).

## Archive, receipts and monitoring

All originals, transmission copies, reports and provider evidence are retained without automatic deletion. Invalid uploads are retained too. Identical uploads return the existing record and add an audit entry. Original bytes are not edited. Test copies replace customer routing, legal-name/tax/address details from the company profile and are independently validated. Signed XML is blocked from rewriting.

Document statuses distinguish submission, delivery to the recipient access point, provider rejection and mail-server acceptance. Technical and business responses remain separate events and archived provider documents. A received transport receipt is preserved verbatim; it is not promoted to successful delivery merely from its event name. Use the signed receipt and timeline in disputes. Conflicting later events do not erase earlier delivery evidence.

Settings → Service health & jobs shows storage availability, free space, database connectivity, worker heartbeat, last webhook capture and failed jobs. A worker heartbeat older than five minutes needs investigation; while processing a large batch the heartbeat may temporarily be older. Monitor this internal endpoint with an authorized Windows admin account: `/api/admin/health`. Monitor the Windows service and application event logs, disk usage, SQL Express size limits, failed jobs and pending outcomes. SQL Express has no SQL Agent; schedule database backups using your existing backup system or Windows Task Scheduler.

## Backup, restore and upgrades

Back up **SQL plus the entire archive**, configuration, and any protected machine/system state required for DPAPI recovery. To produce a consistent backup, stop the worker, stop/quiesce IIS ingestion, back up SQL and the archive, then restart them. Digiteal retries failed webhooks; an outage must be kept within your operational agreement. Keep external backup copies with restricted access. There is no automatic retention deletion.

Restore SQL and archive together to a separate recovery environment first. Verify an evidence export and its hashes, document counts, queued attempts, and an authenticated webhook replay. On a new Windows machine, re-enter **all** stored API, webhook and SMTP passwords because DPAPI machine-bound secrets may not decrypt. Restore the same AD/service access and TLS trust. Inspect any Submitting/Outcome unknown attempts with Digiteal before resuming deliveries. Test restoration regularly; a backup alone is not a restore test.

For upgrades, back up the system and pause ingestion. Review the coordinated update script in the deploy folder before running it. It stops both components, preserves installed configuration, copies binaries and runs migrations. Compare new configuration keys manually. Restore the database and archive together if rollback is needed. Rebuild the validator when applicable Peppol rule releases change; retain its rule version in each report.

## Later production activation

After test acceptance, onboard the company in Digiteal Production and configure distinct credentials and the Live webhook path. Recheck production API/download hosts and proxy source-IP restrictions. Explicitly allow the production hostname at the network boundary. On **both** server and worker set `Safety:AllowLive=true` and use a non-Development environment. In Settings enter live API and webhook credentials, enable `Live.Enabled=true`, select Live, and confirm the live-delivery prompt.

The live API host is fixed to `api-prod.digiteal.eu`. There is no arbitrary API base-URL input. The runtime gate and administrator confirmation are both required. Test records never move into Live and queued work retains its original environment even if the selected view changes.

## Acceptance before operational use

Complete and record: actual AD login and admin denial for normal users; SQL migration and concurrent send claims; proxy TLS/authentication; Digiteal test participant capability; valid invoice and credit-note send/receive round trips with desktop closed; provider receipts and duplicate callbacks; temporary-download link renewal using the approved host; SMTP acceptance and nondelivery handling; unknown-outcome review; archive restore and evidence hash verification; French/German/English usability and display scaling. Development checks use an isolated test database/transport and do not substitute for these infrastructure checks.


## Email and partner policy

Update the server, worker and database together before rolling out a new desktop version. In Settings → Email, save settings before using **Send test email**. This diagnostic runs through the worker and always uses the company test mailbox, including when Live is selected. Review SMTP acceptance and then check the mailbox manually. No invoice attachment is sent. A connection loss after submission produces Outcome unknown and is never automatically resent.

Administrators manage **Peppol only — no email fallback** in each business partner's detail view, separately for Test and Live. Policies are enforced on the server during drafting, approval and worker execution. Existing per-document restrictions remain in force. Back up the new policy and diagnostic tables with the rest of the database. Do not roll back to older processing binaries while expecting them to enforce the new policy.
