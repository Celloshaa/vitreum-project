# Read-only Social provider reports

The existing .NET host can read provider usage, actual spend, billing access status and remaining credits for an authorized host operator. These team-wide reports are unavailable to tenant HTTP callers. They reuse the configured provider client, request budget, error normalization and strict generated response contracts. No billing change or purchase is implemented.

Use the canonical deployed host executable with its existing environment/configuration:

```
Vitreum.Host --social-provider-report usage /private/new-usage-report.json
Vitreum.Host --social-provider-report spend /private/new-spend-report.json --period current --granularity day --groupBy account
Vitreum.Host --social-provider-report billing /private/new-billing-report.json
Vitreum.Host --social-provider-report credits /private/new-credit-report.json
```

This mode does not start web/background workers or initialize database migrations. Host access and the configured full-team provider credential are the authority; the provider may reject a scoped key. Credentials come from existing secrets configuration, never command arguments.

Usage accepts `--profileId` or `--externalId`, `--include`, and explicit `--reconcile true|false`. Reconcile refreshes the stored plan from the provider billing authority after an existing plan change; it makes no purchase and is never enabled automatically.

Spend also accepts `--period previous`, or paired `--fromDate YYYY-MM-DD --toDate YYYY-MM-DD` instead of period (at most 366 days apart). Granularity is `day`, `month` or `total`; grouping is `profile` or `account`. Choose at most one attribution filter: `--profileId`, `--externalId` or `--accountId`. The provider may mark attribution or the current period incomplete. Non-usage-based accounts may return unsupported/empty spend results.

Output must be a new file under an operator-controlled private directory. Existing files are never replaced. Unix creation permissions are owner read/write only. Typed reports contain private team/financial information: retain them according to operator policy and do not attach their contents to public logs. Errors print only a normalized provider code or a fixed command/output error. Billing/credit amounts are minor currency units; spend reports use the provider's USD units.

Canonical mappings and official references: `backend/src/Vitreum.Social/SocialProviderReportCommand.cs` (`getUsage`, `getUsageSpend`, `getBilling`, `getBillingCredits`, all GET). This is an operator execution path, not another integration or permanent raw-data store. Product frontend work is deferred by the 2026-12-15 owner instruction.


### Contact export

The existing host-only `--social-provider-report contacts /new/private/contacts.csv` writes the provider UTF-8 CSV bytes unchanged, including the BOM. Optional `--automationId`, `--from` and `--to` (ISO 8601 timestamps with timezone; inclusive/exclusive) narrow the workspace-authorized export. This is an operator export of personal data, not a tenant HTTP endpoint. Output is created exclusively with owner-only permissions; existing files are refused. Provider truncation is preserved in the typed result and CLI exit code **3**, with a fixed non-sensitive diagnostic: narrow the dates or automation and export again. No contact values are logged. This read does not send messages or modify automations.
