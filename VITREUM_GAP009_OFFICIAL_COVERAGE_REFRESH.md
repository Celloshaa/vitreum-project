# GAP-009 official coverage sanity check — 2026-11-26

Scope: freshness check only; this does not repeat the completed provider qualification.

Conclusion: no material current Zernio/Meta capability change was found that invalidates the existing GAP-009 missing-action set.

Evidence:
- Zernio's current Instagram platform page documents follow relationship/status reads but does not document a general Follow/Unfollow write route.
  Source: https://docs.zernio.com/platforms/instagram
- Zernio's current Instagram Like/comment-like support remains limited release, requires Facebook Login plus Meta `instagram_manage_engagement`, and ordinary non-allowed accounts can receive `PLATFORM_BETA_RESTRICTED`.
  Sources:
  - https://docs.zernio.com/platforms/instagram
  - https://docs.zernio.com/changelog
- The current public Instagram platform page continues to describe publishing, inbox/comments, analytics, and limited engagement surfaces; no material same-day addition was found that removes the existing fallback need for the mandatory unsupported Community writes.

Disposition: stop official-provider re-research here. Continue immediately with self-hosted private-mobile/API ecosystem and network/session/account-safety research.
