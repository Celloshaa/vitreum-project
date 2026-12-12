# Vitreum Instagram Connection UX

Status: current UX/code pointer; final OAuth/white-label path is under independent verification.

Read:
- `VITREUM_HOOKMYAPP_PRODUCT_INTEGRATION_REVIEW.md`
- `VITREUM_HOOKMYAPP_INDEPENDENT_VERIFICATION_HANDOFF_FA.md`
- `HOOKMYAPP_KNOWLEDGE/notes/VITREUM_INSTAGRAM_INTEGRATION_STANDARD.md`

Product invariants that should be evaluated independently of provider choice:
- Connect Instagram is currently the Vitreum signup/sign-in entry for this MVP;
- one authenticated Vitreum customer must never inherit another customer's Instagram account;
- browser success alone must not guess account ownership;
- server-side connection truth and exact account mapping must be deterministic;
- fresh browsers must not adopt an arbitrary connected channel.

Current HookMyApp-specific code additionally uses a targeted customer workspace, org-level destination, signed connection event, and an internal first-hop branding workaround. Historical support evidence classified that first-hop endpoint as unsupported, so it is a review subject rather than a UX invariant.
