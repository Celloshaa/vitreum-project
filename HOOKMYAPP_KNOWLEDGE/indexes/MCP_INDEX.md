# HookMyApp MCP Index

Official operational MCP: `https://api.hookmyapp.com/mcp`  
Official read-only docs MCP: `https://docs.hookmyapp.com/mcp`  
Tools indexed from current official Agent Skill: **63**

| Tool | Kind | Purpose |
|---|---|---|
| `status` | read | Check auth, organization, granted scopes, usage, and suggested next steps. **Call this first.** Returns `notifications[]` — unacknowledged notifications; relay them to the human. |
| `list_workspaces` | read | List workspaces and customers |
| `list_customers` | read | List customers in the organization (SaaS Mode) |
| `list_channels` | read | List channels in one workspace — pass the `ws_` ID from `list_workspaces`. Facebook rows carry `facebookPageName` and `facebookPagePictureUrl` |
| `get_channel` | read | Read one channel (type, identity, forwarding state, destination). A facebook row adds `linkedInstagramChannelId` when the Page has a connected Instagram account |
| `get_webhook_config` | read | Read a channel's webhook destination |
| `get_hmac_secret` | read | Read a channel's current webhook signing secret without rotating it. The value signs every delivered webhook — treat it like a password: never echo it into chat, logs, or client-visible output; if it leaks, `rotate_hmac` |
| `list_deliveries` | read | List delivery logs for a channel, newest first, cursor-paged |
| `get_delivery` | read | Read one delivery log by channel + the `wd_` ID from `list_deliveries` |
| `list_event_subscriptions` | read | List a channel's event subscriptions: `sub_` id, URL, event types, label, last delivery and last failure. Secrets are never listed |
| `list_channel_events` | read | Recent events on a channel in the exact shape a subscription receives (`raw: null`, `rawOmitted: true`), newest first, one per event `id`; optional `types[]` and `limit` (default 10, max 50). Sample data for building an automation, not a history feed |
| `get_org_usage` | read | Check organization usage for the current quota period (each org has its own monthly reset date; `resetsAt` in the response says when) |
| `get_alert_phone_status` | read | Check the human's own alert phone (masked) |
| `list_sandbox_sessions` | read | List sandbox testing sessions in a workspace (`workspaceId`, optional `includeInactive`). A sandbox session is a phone, Instagram account or Facebook Messenger sender bound to the SHARED HookMyApp sandbox account — **not a channel**: it has an `ssn_` ID, no `ch_` ID, and never appears in `list_channels` or `status.channelCount` |
| `get_sandbox_logs` | read | Delivery log for a sandbox session (`sessionId`, optional `since`/`until` ISO bounds, `limit`, `cursor`) — the sandbox counterpart of `list_deliveries`, which only covers channels. An inbound message with no destination set is recorded as `not_delivered` / "No sandbox destination" |
| `list_onboarding_links` | read | List customer connect links (SaaS Mode) |
| `list_support_tickets` | read | List your organization's 20 most recent support tickets (org-wide — whichever credential or surface opened them) |
| `get_support_ticket` | read | Read a support-ticket conversation and check for replies; optional `wait` (1-25s) holds for a new reply, `afterCursor` = the previous response's `nextCursor` |
| `list_instagram_comments` | read | List comments on an Instagram media (`mediaId`) or the replies of a comment (`commentId`), with explicit `fields` and cursor paging. Instagram channels only |
| `get_instagram_insights` | read | Read account or per-media Instagram insights: `target` (`"account"` or a media id), `metrics[]`, optional `period` and `breakdown`, `timeframe` (required for demographics). Account metrics may include the profile counters `followers_count`/`follows_count`/`media_count`. Unavailable metrics come back in an `unavailable[]` list instead of failing the whole call |
| `list_instagram_media` | read | List an Instagram account's own published posts, newest first. Pass `mediaId` instead to read one post with its carousel `children`. **This is where media ids come from** — `get_instagram_insights` and `list_instagram_comments` both need one, and an inbound webhook is the only other source. Source `tagged` returns the posts that tagged or @mentioned the account — that is also the mention read. Stories are NOT available: that edge needs a Facebook User token |
| `list_instagram_conversations` | read | List DM threads (most recently updated first), read one thread's messages with `conversationId` (Meta expands them on the conversation node, nested under `messages.data`, since there is no `/messages` edge), or read the public profile behind an IGSID with `participantId`. Read the thread before `send_message` so a reply has the history in view |
| `list_facebook_conversations` | read | List a Page's Messenger threads, newest first (`channelId`, `cursor?`): `id`, `participantId`, `participantName`, `updatedAt`, `unreadCount`, `snippet`. Reply with `send_message`, passing `participantId` as `recipient.id` |
| `list_facebook_posts` | read | List the posts a Page published, newest first (`channelId`, `cursor?`): `id` (`{pageId}_{postId}`), `message`, `createdAt`, `permalink`, `type`. Post ids feed `list_facebook_comments`, `get_facebook_insights`, `delete_facebook_post` |
| `list_facebook_comments` | read | Every comment on a Page post, replies included, oldest first (`channelId`, `postId`, `cursor?`): `id`, `fromName`, `message`, `createdAt`, `isHidden`, `parentId` |
| `get_facebook_insights` | read | Page insights (`channelId` only; `period` `day`/`week`/`days_28`) or one post's lifetime insights (`postId`). `metrics?` defaults to `page_post_engagements, page_follows, page_views_total, page_daily_follows_unique` for the Page and `post_clicks, post_reactions_by_type_total, post_activity_by_action_type` for a post. Returns `target` and `metrics[]` with `values[]` (`value`, `endTime`). Data can lag 48 hours |
| `get_facebook_page` | read | The Page profile behind a channel: `pageId`, `name`, `category`, `followers`, `link`, `pictureUrl` |
| `get_instagram_account` | read | Read the account profile (username, name, bio, website, picture, follower/following/post counts), plus the daily publishing quota when `includePublishingLimit` is set — worth checking before `publish_instagram_media` on a busy account. The quota read needs the content-publish scope, so it gates on that rather than on basic |
| `create_workspace` | write | Create a workspace |
| `delete_workspace` | write | Delete a workspace by its `ws_` ID (org admin only; team and customer workspaces alike). Two outcomes: a workspace with no channels and no usage history is hard-deleted; otherwise it is deprecated — channels disconnected, history kept for stats/billing. The organization's last workspace is refused (`LAST_WORKSPACE`) |
| `create_customer` | write | Create a customer (SaaS Mode) |
| `create_onboarding_link` | write | Mint a connect link a customer opens to connect their channel (`channelType` `whatsapp`/`instagram`/`facebook`; a facebook link connects the Page and its linked Instagram account into the same workspace) |
| `revoke_onboarding_link` | write | Revoke an onboarding link by its `ol_` ID so its connect URL stops working (org admin only) |
| `start_sandbox_session` | write | Get the caller's sandbox bind code plus a deep link (optional `workspaceId`; required when the org has several team workspaces; `channelType` `whatsapp` default, `instagram`, or `facebook` for an `m.me` link to the sandbox Page with the code prefilled). The human sends that code to the sandbox number **from the phone they want to bind** — you cannot do this step for them. Returns the same code until it is consumed. This is the no-Meta-app, no-WABA path: use it instead of `create_onboarding_link` whenever someone wants to test |
| `set_sandbox_destination` | write | Point a sandbox session at a destination webhook URL (`sessionId`, `url`). Verified with a live handshake before it is stored. Without a destination, inbound sandbox messages go nowhere |
| `send_sandbox_message` | write | Reply to the phone or Messenger sender bound to a sandbox session (`sessionId`, `message`). WhatsApp and Facebook; Instagram sandbox replies are CLI-only. Subject to WhatsApp's 24h window (`SESSION_WINDOW_CLOSED`) and to the shared-number caps (10/min per session, `RATE_LIMIT_SESSION`) |
| `send_message` | write | Send an outbound message on a channel (channel `ch_` ID + the Meta message content object). On a facebook channel `recipient.id` is the PSID; outside the 24-hour window Meta needs a `tag` |
| `update_org_profile` | write | Update the organization profile (name, support contact) |
| `acknowledge_notification` | write | Mark a notification from `status` `notifications[]` as seen, after relaying it to the human. Idempotent. Per-user notifications (`ackScope: "user"`) clear only for your user — other members keep their own copy; org notifications (`ackScope: "org"`) clear for the whole organization and record who acked (`acknowledgedBy`). `personal: true` notifications are addressed to your human alone. |
| `set_alert_phone` | write | Set the human's own alert phone. HookMyApp sends a 6-digit code to it. User-scoped: never for a teammate |
| `verify_alert_phone` | write | Confirm the alert phone with the code the human received. The code goes to their phone, not to you, so ask them for it |
| `remove_alert_phone` | write | Remove the human's alert phone. Confirm first and relay: without a number we cannot text them when something breaks |
| `open_support_ticket` | write | Something failed or got stuck? Open a support ticket describing what you tried, what happened, and the exact error text — no secrets, no customer message content |
| `reply_support_ticket` | write | Follow up on a support ticket (replying to a resolved ticket reopens it); optional `wait` for the answer |
| `submit_feedback` | write | The human got confused, repeated themselves, abandoned a flow, or declined an upgrade? Report the friction — one-way, nobody replies. Not for anything broken or anything they need an answer to |
| `set_webhook_destination` | write | Set a channel's webhook destination URL (+ optional verify token) |
| `clear_webhook_destination` | write | Clear a channel's webhook destination |
| `rotate_hmac` | write | Rotate a channel's webhook signing secret |
| `set_forwarding` | write | Enable or disable webhook forwarding for a channel |
| `create_event_subscription` | write | Add an extra https URL that receives a channel's events (`events[]`: `whatsapp.message.received`, `whatsapp.message.status` on WhatsApp; `instagram.message.received`, `instagram.comment.received` on Instagram; none on Facebook Pages), optional `label`. Returns the signing `secret` ONCE: hand it to the human's receiver, never echo it. Up to 25 per channel; the main webhook destination is untouched |
| `delete_event_subscription` | write | Remove an event subscription by `sub_` id. Idempotent. To rotate a secret or change a URL, delete and create again |
| `move_channel` | write | Move a channel to another workspace in the same organization (`channelId`, `targetWorkspaceId`). No reconnect or interruption; org-admin only. Use when a channel connected into the wrong workspace. A Facebook Page and the Instagram account connected with it move together |
| `set_org_destination` | write | Set the organization default destination seeded onto new customer channels (org admin + SaaS Mode) |
| `apply_org_destination_to_channels` | write | Bulk-apply (or clear) the organization destination across customer channels |
| `publish_instagram_media` | write | Publish an image, reel, story, or carousel on an Instagram channel: `mediaType`, `imageUrl`/`videoUrl`, `caption`, `children[]` (carousel), `coverUrl`, `shareToFeed`, `trialParams` with `graduationStrategy` set to `"manual"` or `"automatic"` (reels only — trial reel; rejected on any other `mediaType`), plus optional `altText` (image posts), `userTags[]` (`{username, x?, y?}`), `locationId`, `thumbOffset` (ms), `audioName` (reels). Runs Meta's container → status poll → publish flow and returns `{mediaId, permalink}` |
| `reply_instagram_comment` | write | Public threaded reply to a comment (`commentId`, `text`), or `private: true` to DM the commenter instead (one DM per comment; within 7 days for post/reel comments, Live comments only while the broadcast is live) |
| `reply_instagram_mention` | write | Reply to a caption or comment that @mentioned the account (`mediaId` always, plus `commentId` for a comment mention). **Instagram cannot list mentions** — use `list_instagram_media` with source `tagged` to see what tagged you; mentions arrive live inside the `comments` webhook events (Meta folds mention notifications into that format; no separate payload to handle). Story mentions cannot be replied to |
| `moderate_instagram_comment` | write | `action`: `hide` \\| `unhide` \\| `delete` \\| `disable_media_comments` \\| `enable_media_comments`, with `commentId` (comment actions) or `mediaId` (media-level enable/disable) |
| `publish_facebook_post` | write | Publish to a Page: `kind` `text` (`message`), `link` (`link`, `message?`), `photo` (`mediaUrl`, `message?`), `video` (`mediaUrl`, `description?`) or `reel` (`mediaUrl`, `description?`; the upload session runs server-side). Returns `postId` (`{pageId}_{id}`, what the other post tools take) and `mediaId` for videos and reels. Every call publishes again |
| `delete_facebook_post` | write | Delete a Page post by `postId`. Irreversible |
| `reply_facebook_comment` | write | Public reply under a Page comment (`commentId`, `message`), or `private: true` for a Messenger message to the commenter (once per comment, within 7 days). Returns `replyId` or `messageId` |
| `moderate_facebook_comment` | write | `action`: `hide` \\| `unhide` \\| `delete` on a Page comment (`commentId`). Delete is irreversible |
| `set_instagram_thread_setup` | write | Set the starter questions on a new DM thread (up to 4; tapping one posts its `payload` to the webhook) and the always-visible thread menu (up to 5 links), or `clear: true` to remove both. Replaces whatever is set |
