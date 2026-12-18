# Vitreum repository instructions

Project operating rules live in `.developer/PROJECT_POLICY.md` and are mandatory.

## Product-wide policy: no dead-end states and recoverable user flows

- Every meaningful state, including failures, interruptions, timeouts and unexpected errors, must provide a clear recovery, retry, cancellation, navigation or escalation path.
- Follow Norman/Nielsen usability heuristics and WCAG 2.2; keep technical details, stack traces, internal job names and diagnostics out of user-facing UI and preserve them in structured logs.
- Validate recovery paths end to end, including failure and interruption cases. See `.developer/PROJECT_POLICY.md`.

## Native capabilities and standard interfaces first

- Obtain status from the authoritative source through its own standard/native capability (installed library API/events, browser/CDP protocol events, vendor API) before writing any custom mechanism.
- Never approximate readiness, completion, errors or teardown with arbitrary timeouts, polling loops, settle/close delays or DOM-shape heuristics. Loading/readiness for the browser flow comes from the Vitreum Browser runtime and FloeBrowser native state/projection signals (including usable-paint readiness), not timers.
- Confirm product errors against authoritative backend state when a transport/session signal may be an expected lifecycle transition.
- Timeouts are allowed only as documented transport/resource-safety/protocol bounds, never as product logic. No invented session-expiry constants where explicit lifecycle and ownership govern.
- When no official capability exists: prove the gap against the installed version, keep any patch/fallback minimal, isolated and version-pinned, and report it explicitly as non-native. Third-party UI automation (Instagram DOM/internal endpoints) is unofficial and must remain isolated and fail-closed.
- See `.developer/PROJECT_POLICY.md` for full engineering, verification and delivery policy.
