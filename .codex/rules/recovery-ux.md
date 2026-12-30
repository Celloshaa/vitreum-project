---
paths:
  - "frontend/src/**"
  - "backend/src/**"
  - "poc/instagram_connection/**"
  - "src/vitreum/browser/**"
---

# Product-wide: no dead-end states and recoverable user flows

This policy applies to every user-facing flow: frontend, backend, authentication, browser lifecycle, and critical journeys.

- Design every meaningful state around a recoverable path forward. Failures, interruptions, timeouts, unexpected errors, and unavailable dependencies must never leave a user trapped without an actionable recovery, retry, cancellation, navigation, or escalation path.
- Apply Nielsen Norman Group usability heuristics (visibility of system status, user control and freedom, recognition/diagnosis/recovery from errors) and WCAG 2.2. Users must always understand what is happening and what to do next without technical knowledge.
- Maintain explicit state management, graceful error handling, safe retry, and fault-recovery strategies. A failed operation must never become unexplained or unrecoverable.
- Keep stack traces, correlation IDs, internal job names, raw diagnostics, and technical implementation details out of user-facing UI (including user-friendly error copy); preserve them in structured server logs.
- Validate recovery paths through end-to-end checks, including failure and interruption scenarios, before claiming a flow complete. Browser product acceptance follows `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` §7.
