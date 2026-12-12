# Instagram Connect Branding

Status: historical/current evidence note; branding outcome is under independent re-verification.

Read first:
- `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
- `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`
- `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`

Current code behavior:
- Vitreum owns product UI before and after authorization.
- current code skips the initial HookMyApp relay by calling an internal first-hop endpoint discovered from HookMyApp frontend behavior.
- OAuth/finalize/select semantics remain provider-owned; Vitreum does not reimplement them.

Evidence conflict:
- `HOOKMYAPP_KNOWLEDGE/evidence/support_sup_281.md` says the first-hop endpoint is internal/unsupported and the supported production path is the onboarding URL supplied by HookMyApp.
- the same historical support evidence says custom domain/CNAME, custom onboarding branding, and BYO/dedicated Vitreum Meta app were unavailable in the investigated SaaS Mode.
- earlier live consent displayed HookMyApp's Meta app identity.

These are time-scoped findings, not a permanent impossibility claim. The independent reviewer must check current docs/dashboard/API/CLI/MCP/commercial surfaces and current Meta options again.
