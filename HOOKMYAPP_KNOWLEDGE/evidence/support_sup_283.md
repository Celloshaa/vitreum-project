# Evidence — Instagram channel session expiry / reconnect

Date: 2026-09-30
Evidence: SUPPORT_CONFIRMED + LIVE_PROVEN
Ticket: sup_283

HookMyApp support traced the transient disconnect:
- Meta invalidated Customer B's Instagram session.
- HookMyApp detected the invalidation and marked the channel disconnected.
- A reconnect restored the same customer/channel path and it remained healthy afterwards.
- Vitreum/CLI authentication itself was not the problem.
- The CLI error text incorrectly suggested running HookMyApp login; HookMyApp acknowledged this as their bug and said they are fixing it.
- Production recovery when metaConnected=false is to send the affected customer a new onboarding link to reconnect.

Implication: the disconnect is a recoverable customer-channel auth lifecycle event, but the observed CLI diagnostic quality was faulty and remains a vendor-quality finding.
