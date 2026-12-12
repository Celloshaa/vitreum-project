# Vitreum Instagram Authentication Model

Status: historical pointer; current implementation and alternatives are under independent verification.

Read:
- `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
- `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`
- `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`

Current code uses:
- explicit HookMyApp customer workspace creation;
- targeted SaaS onboarding;
- organization-level message destination;
- signed connection-event authority;
- exact workspace/channel ownership;
- an internal first-hop branding workaround.

The first-hop workaround is not a documented stable provider contract in the evidence currently stored; support evidence classified it as internal/unsupported. Do not treat this file as selecting the final OAuth path.
