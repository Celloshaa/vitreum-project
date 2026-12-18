---
paths:
  - "poc/instagram_connection/**"
  - "frontend/src/features/advanced-coaching/**"
  - "frontend/src/api/vitreumBrowser.ts"
  - "frontend/src/api/errors.ts"
  - "backend/src/Vitreum.Social/**"
  - "tests/unit/vitreum_browser_projection*"
  - "tests/unit/test_vitreum_browser*"
  - "docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md"
---

# Vitreum Browser and projection rules

- One Vitreum browser/projection per user across all tabs. No per-tab lease/visibility API, pagehide-unmount stop, per-tab timers, or "active in another tab" error. Remove legacy code even if commented; keep statuses/paths DRY and user copy free of technical/internal terms.
- Projection WebSocket viewers are online presence: viewer count > 0 online, count 0 offline. One 5-minute offline grace timer per user/browser starts when confirmed count reaches 0 (and at startup orphan guard), is canceled by viewer reconnect, and on expiry stops browser/projection and checkpoints the profile. Explicit cancel, verified success, and wrong-account stop immediately. Presence is server WS viewer count; client Page Visibility/pagehide must not decide product presence. No SignalR, BroadcastChannel, Web Locks, `navigator.onLine`, or hosted presence service. Server WS ping/pong heartbeat is ~30s and configurable.
- Multiple tabs use FloeBrowser multi-observer `observe()` per tab plus exclusive `acquireControl()` controller with seamless handoff. One controller exists per session; the relay owns one serialized controller state machine, and input and viewport authorization derive from it. Observers fit the authoritative viewport and cannot race the controller's size. Control acquisition is driven by explicit mount/user activation intent and server arbitration, not repeated transport/presentation `live` events; first click after handoff is deterministic.
- Readiness is one pure derivation from native FloeBrowser signals for the exact pinned version in `poc/instagram_connection/projection/package.json` (currently 0.1.28): selection/target, snapshot/presentation `ready`, `onStatus`, `usable_paint` emitted once per selected view, source status, and explicit error. Do not mirror writable readiness flags or reset once-per-view native signals. Loading stays until the real full painted/prepared screen is ready; never invent success at a timeout.
- Use FloeBrowser native `responsive`/`fit`/`actual` viewport ownership first; do not add DOM-scan overflow measurement or RAF fit loops racing controller sizing. Any proven gap gets a minimal, isolated, version-pinned adapter documented as non-native, outside readiness/control paths.
- Relay-to-bridge presence propagation is an ordered, idempotent, revisioned contract with acknowledgement, bounded retry/reconciliation, and resync on restart/reconnect; the bridge rejects stale revisions per session/epoch. A fire-and-forget update must not determine stop/continue. Bridge lifecycle stays one grace timer per session with identity check under the profile lock.
- FloeBrowser's projection WebSocket documents no automatic reconnect or command replay; any reconnect wrapper creates a fresh view and never replays commands.
- Durable encrypted customer profile; correct Zernio identity binding (bound username + `platformUserId`, `tenant-{tenantId}` profile path).
- Security/scope: no anti-detect/fingerprint spoofing/stealth and no zero-ban claims; no Instagram content writes in tests (no posts, comments, likes, follows, messages, or other content mutations); no raster fallback. Credentials/encrypted bundles remain server-only and are never exposed. Use only the shared persistent Chrome via the configured chrome-devtools MCP; never launch a second persistent profile and never close the shared Chrome (close only task tabs).
- Product behavior and live acceptance: `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md`, especially §7.
