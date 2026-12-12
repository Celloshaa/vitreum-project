# Evidence — Instagram comment delete

Date: 2026-09-30
Evidence: SUPPORT_CONFIRMED + LIVE_PROVEN
Ticket: sup_282

HookMyApp support inspected provider logs and confirmed:
- the first controlled delete request succeeded at Meta;
- a later second delete request targeted the same now-missing comment and Meta rejected it;
- the CLI does not automatically retry deletes;
- for automation, this specific post-success duplicate-delete error can be treated as already deleted.

Implication: comment delete is not an unsupported Admin gap. The observed rejection was a duplicate invocation after a successful delete.
