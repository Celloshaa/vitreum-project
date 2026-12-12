# HookMyApp Discovery Audit

Status: generated inventory for purchase validation; inventory remains useful, interpretation moved to the consolidated report  
Updated: 2026-10-01

## Summary

- Official docs index: **218 unique URLs**.
- OpenAPI: **49 operations**.
- Installed CLI: **147 command nodes / 113 leaf commands**.
- Installed vendor Skill: **50 files** under `/root/.agents/skills/integrate-hookmyapp`.

This audit accounts for surfaces mechanically. Current product/technical/business interpretation is in `HOOKMYAPP_TECH_PRODUCT_BUSINESS_REPORT.md`; capability evidence remains in `HOOKMYAPP_CAPABILITY_MAP.md`, and purchase-specific historical analysis remains in `HOOKMYAPP_PURCHASE_DECISION.md`.

## Official docs inventory

### facebook — 43
- `https://docs.hookmyapp.com/facebook/index.md`
- `https://docs.hookmyapp.com/facebook/quickstart.md`
- `https://docs.hookmyapp.com/facebook/build-with-ai.md`
- `https://docs.hookmyapp.com/facebook/personal-agent.md`
- `https://docs.hookmyapp.com/facebook/connect.md`
- `https://docs.hookmyapp.com/facebook/send-messages.md`
- `https://docs.hookmyapp.com/facebook/receive-webhooks.md`
- `https://docs.hookmyapp.com/facebook/inbox.md`
- `https://docs.hookmyapp.com/facebook/sandbox.md`
- `https://docs.hookmyapp.com/facebook/publish.md`
- `https://docs.hookmyapp.com/facebook/comments.md`
- `https://docs.hookmyapp.com/facebook/insights.md`
- `https://docs.hookmyapp.com/facebook/development-advice.md`
- `https://docs.hookmyapp.com/facebook/cli.md`
- `https://docs.hookmyapp.com/facebook/agent-skills.md`
- `https://docs.hookmyapp.com/facebook/mcp-server.md`
- `https://docs.hookmyapp.com/facebook/api/overview.md`
- `https://docs.hookmyapp.com/facebook/api/messages/send-message.md`
- `https://docs.hookmyapp.com/facebook/api/publishing/publish-post.md`
- `https://docs.hookmyapp.com/facebook/api/publishing/publish-photo.md`
- `https://docs.hookmyapp.com/facebook/api/publishing/publish-video.md`
- `https://docs.hookmyapp.com/facebook/api/publishing/publish-reel.md`
- `https://docs.hookmyapp.com/facebook/api/publishing/list-posts.md`
- `https://docs.hookmyapp.com/facebook/api/publishing/delete-post.md`
- `https://docs.hookmyapp.com/facebook/api/comments/list-comments.md`
- `https://docs.hookmyapp.com/facebook/api/comments/reply-to-comment.md`
- `https://docs.hookmyapp.com/facebook/api/comments/private-reply.md`
- `https://docs.hookmyapp.com/facebook/api/comments/hide-comment.md`
- `https://docs.hookmyapp.com/facebook/api/comments/delete-comment.md`
- `https://docs.hookmyapp.com/facebook/api/insights/get-page-insights.md`
- `https://docs.hookmyapp.com/facebook/api/insights/get-post-insights.md`
- `https://docs.hookmyapp.com/facebook/api/channels/list-channels-in-a-workspace.md`
- `https://docs.hookmyapp.com/facebook/api/channels/get-channel.md`
- `https://docs.hookmyapp.com/facebook/api/channels/get-channel-token.md`
- `https://docs.hookmyapp.com/facebook/api/channels/rotate-channel-token.md`
- `https://docs.hookmyapp.com/facebook/api/webhooks/get-webhook-destination.md`
- `https://docs.hookmyapp.com/facebook/api/webhooks/update-webhook-destination.md`
- `https://docs.hookmyapp.com/facebook/api/webhooks/clear-webhook-destination.md`
- `https://docs.hookmyapp.com/facebook/api/webhooks/create-webhook-destination.md`
- `https://docs.hookmyapp.com/facebook/api/webhooks/get-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/facebook/api/webhooks/rotate-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/facebook/api/deliveries/list-delivery-logs.md`
- `https://docs.hookmyapp.com/facebook/api/deliveries/get-a-delivery-log.md`

### general — 3
- `https://docs.hookmyapp.com/index.md`
- `https://docs.hookmyapp.com/setup.md`
- `https://docs.hookmyapp.com/support-from-your-agent.md`

### instagram — 69
- `https://docs.hookmyapp.com/instagram/index.md`
- `https://docs.hookmyapp.com/instagram/quickstart.md`
- `https://docs.hookmyapp.com/instagram/build-with-ai.md`
- `https://docs.hookmyapp.com/instagram/personal-agent.md`
- `https://docs.hookmyapp.com/instagram/connect.md`
- `https://docs.hookmyapp.com/instagram/send-messages/text.md`
- `https://docs.hookmyapp.com/instagram/send-messages/image.md`
- `https://docs.hookmyapp.com/instagram/send-messages/audio.md`
- `https://docs.hookmyapp.com/instagram/send-messages/video.md`
- `https://docs.hookmyapp.com/instagram/send-messages/file.md`
- `https://docs.hookmyapp.com/instagram/send-messages/sticker.md`
- `https://docs.hookmyapp.com/instagram/send-messages/share-post.md`
- `https://docs.hookmyapp.com/instagram/send-messages/quick-replies.md`
- `https://docs.hookmyapp.com/instagram/send-messages/card.md`
- `https://docs.hookmyapp.com/instagram/send-messages/react.md`
- `https://docs.hookmyapp.com/instagram/send-messages/sender-actions.md`
- `https://docs.hookmyapp.com/instagram/receive-webhooks.md`
- `https://docs.hookmyapp.com/instagram/inbox.md`
- `https://docs.hookmyapp.com/instagram/chat-setup.md`
- `https://docs.hookmyapp.com/instagram/sandbox.md`
- `https://docs.hookmyapp.com/instagram/webhook-routing.md`
- `https://docs.hookmyapp.com/instagram/event-subscriptions.md`
- `https://docs.hookmyapp.com/instagram/publish-content.md`
- `https://docs.hookmyapp.com/instagram/your-content.md`
- `https://docs.hookmyapp.com/instagram/comments.md`
- `https://docs.hookmyapp.com/instagram/mentions.md`
- `https://docs.hookmyapp.com/instagram/insights.md`
- `https://docs.hookmyapp.com/instagram/development-advice.md`
- `https://docs.hookmyapp.com/instagram/cli.md`
- `https://docs.hookmyapp.com/instagram/agent-skills.md`
- `https://docs.hookmyapp.com/instagram/mcp-server.md`
- `https://docs.hookmyapp.com/instagram/api/overview.md`
- `https://docs.hookmyapp.com/instagram/api/messages/send-message.md`
- `https://docs.hookmyapp.com/instagram/api/messages/send-message-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/publishing/create-media-container.md`
- `https://docs.hookmyapp.com/instagram/api/publishing/create-container-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/publishing/get-container-status.md`
- `https://docs.hookmyapp.com/instagram/api/publishing/get-container-status-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/publishing/publish-media.md`
- `https://docs.hookmyapp.com/instagram/api/publishing/publish-container-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/mentions/reply-to-mention.md`
- `https://docs.hookmyapp.com/instagram/api/insights/get-account-insights.md`
- `https://docs.hookmyapp.com/instagram/api/insights/get-media-insights.md`
- `https://docs.hookmyapp.com/instagram/api/comments/list-comments.md`
- `https://docs.hookmyapp.com/instagram/api/comments/reply-to-comment.md`
- `https://docs.hookmyapp.com/instagram/api/comments/reply-to-comment-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/comments/hide-comment.md`
- `https://docs.hookmyapp.com/instagram/api/comments/hide-comment-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/comments/toggle-media-comments.md`
- `https://docs.hookmyapp.com/instagram/api/comments/delete-comment.md`
- `https://docs.hookmyapp.com/instagram/api/comments/delete-comment-api-key.md`
- `https://docs.hookmyapp.com/instagram/api/channels/list-channels-in-a-workspace.md`
- `https://docs.hookmyapp.com/instagram/api/channels/get-channel.md`
- `https://docs.hookmyapp.com/instagram/api/channels/get-channel-token.md`
- `https://docs.hookmyapp.com/instagram/api/channels/rotate-channel-token.md`
- `https://docs.hookmyapp.com/instagram/api/channels/get-channel-environment-variables.md`
- `https://docs.hookmyapp.com/instagram/api/webhooks/get-webhook-destination.md`
- `https://docs.hookmyapp.com/instagram/api/webhooks/update-webhook-destination.md`
- `https://docs.hookmyapp.com/instagram/api/webhooks/clear-webhook-destination.md`
- `https://docs.hookmyapp.com/instagram/api/webhooks/create-webhook-destination.md`
- `https://docs.hookmyapp.com/instagram/api/webhooks/get-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/instagram/api/webhooks/rotate-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/instagram/api/deliveries/list-delivery-logs.md`
- `https://docs.hookmyapp.com/instagram/api/deliveries/get-a-delivery-log.md`
- `https://docs.hookmyapp.com/instagram/api/event-subscriptions/create-event-subscription.md`
- `https://docs.hookmyapp.com/instagram/api/event-subscriptions/list-event-subscriptions.md`
- `https://docs.hookmyapp.com/instagram/api/event-subscriptions/get-event-subscription.md`
- `https://docs.hookmyapp.com/instagram/api/event-subscriptions/delete-event-subscription.md`
- `https://docs.hookmyapp.com/instagram/api/event-subscriptions/list-recent-channel-events.md`

### saas-mode — 42
- `https://docs.hookmyapp.com/saas-mode/overview.md`
- `https://docs.hookmyapp.com/saas-mode/customers.md`
- `https://docs.hookmyapp.com/saas-mode/onboarding-links.md`
- `https://docs.hookmyapp.com/saas-mode/connection-events.md`
- `https://docs.hookmyapp.com/saas-mode/event-subscriptions.md`
- `https://docs.hookmyapp.com/saas-mode/cli.md`
- `https://docs.hookmyapp.com/saas-mode/mcp-server.md`
- `https://docs.hookmyapp.com/saas-mode/api/overview.md`
- `https://docs.hookmyapp.com/saas-mode/api/messages/send-message.md`
- `https://docs.hookmyapp.com/saas-mode/api/messages/send-message-api-key.md`
- `https://docs.hookmyapp.com/saas-mode/api/messages/send-whatsapp-message.md`
- `https://docs.hookmyapp.com/saas-mode/api/messages/send-instagram-message.md`
- `https://docs.hookmyapp.com/saas-mode/api/customers/list-organization-workspaces.md`
- `https://docs.hookmyapp.com/saas-mode/api/customers/create-customer.md`
- `https://docs.hookmyapp.com/saas-mode/api/onboarding-links/create-onboarding-link.md`
- `https://docs.hookmyapp.com/saas-mode/api/onboarding-links/list-onboarding-links.md`
- `https://docs.hookmyapp.com/saas-mode/api/onboarding-links/update-onboarding-link.md`
- `https://docs.hookmyapp.com/saas-mode/api/onboarding-links/deactivate-onboarding-link.md`
- `https://docs.hookmyapp.com/saas-mode/api/onboarding-links/regenerate-onboarding-link-url.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channels/list-channels-in-a-workspace.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channels/get-channel.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channels/get-channel-token.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channels/rotate-channel-token.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channels/get-channel-environment-variables.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channels/move-channel.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-webhooks/get-webhook-destination.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-webhooks/update-webhook-destination.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-webhooks/clear-webhook-destination.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-webhooks/create-webhook-destination.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-webhooks/get-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-webhooks/rotate-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-delivery-logs/list-delivery-logs.md`
- `https://docs.hookmyapp.com/saas-mode/api/customer-channel-delivery-logs/get-a-delivery-log.md`
- `https://docs.hookmyapp.com/saas-mode/api/agent-auth/start-email-otp-registration.md`
- `https://docs.hookmyapp.com/saas-mode/api/agent-auth/exchange-otp-for-agent-credential.md`
- `https://docs.hookmyapp.com/saas-mode/api/agent-auth/register-single-call-variants.md`
- `https://docs.hookmyapp.com/saas-mode/api/agent-auth/list-agent-credentials.md`
- `https://docs.hookmyapp.com/saas-mode/api/agent-auth/revoke-agent-credential.md`
- `https://docs.hookmyapp.com/saas-mode/api/support/open-support-ticket.md`
- `https://docs.hookmyapp.com/saas-mode/api/support/list-support-tickets.md`
- `https://docs.hookmyapp.com/saas-mode/api/support/get-support-ticket.md`
- `https://docs.hookmyapp.com/saas-mode/api/support/reply-support-ticket.md`

### whatsapp — 61
- `https://docs.hookmyapp.com/whatsapp/quickstart.md`
- `https://docs.hookmyapp.com/whatsapp/build-with-ai.md`
- `https://docs.hookmyapp.com/whatsapp/personal-agent.md`
- `https://docs.hookmyapp.com/whatsapp/openclaw.md`
- `https://docs.hookmyapp.com/whatsapp/hermes-agent.md`
- `https://docs.hookmyapp.com/whatsapp/connect-waba.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/text.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/buttons.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/lists.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/image.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/video.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/audio.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/document.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/sticker.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/location.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/location-request.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/contact.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/reaction.md`
- `https://docs.hookmyapp.com/whatsapp/send-messages/mark-read.md`
- `https://docs.hookmyapp.com/whatsapp/templates/simple-text.md`
- `https://docs.hookmyapp.com/whatsapp/templates/text-header.md`
- `https://docs.hookmyapp.com/whatsapp/templates/media-header.md`
- `https://docs.hookmyapp.com/whatsapp/templates/location-header.md`
- `https://docs.hookmyapp.com/whatsapp/templates/buttons.md`
- `https://docs.hookmyapp.com/whatsapp/templates/carousel.md`
- `https://docs.hookmyapp.com/whatsapp/templates/authentication.md`
- `https://docs.hookmyapp.com/whatsapp/templates/advanced.md`
- `https://docs.hookmyapp.com/whatsapp/templates/lifecycle.md`
- `https://docs.hookmyapp.com/whatsapp/receive-webhooks.md`
- `https://docs.hookmyapp.com/whatsapp/sandbox.md`
- `https://docs.hookmyapp.com/whatsapp/webhook-routing.md`
- `https://docs.hookmyapp.com/whatsapp/event-subscriptions.md`
- `https://docs.hookmyapp.com/whatsapp/development-advice.md`
- `https://docs.hookmyapp.com/whatsapp/cli.md`
- `https://docs.hookmyapp.com/whatsapp/agent-skills.md`
- `https://docs.hookmyapp.com/whatsapp/mcp-server.md`
- `https://docs.hookmyapp.com/whatsapp/diy.md`
- `https://docs.hookmyapp.com/whatsapp/faq/payment-issues.md`
- `https://docs.hookmyapp.com/whatsapp/faq/pricing.md`
- `https://docs.hookmyapp.com/whatsapp/faq/display-names.md`
- `https://docs.hookmyapp.com/whatsapp/api/overview.md`
- `https://docs.hookmyapp.com/whatsapp/api/messages/send-message.md`
- `https://docs.hookmyapp.com/whatsapp/api/messages/send-message-api-key.md`
- `https://docs.hookmyapp.com/whatsapp/api/channels/list-channels-in-a-workspace.md`
- `https://docs.hookmyapp.com/whatsapp/api/channels/get-channel.md`
- `https://docs.hookmyapp.com/whatsapp/api/channels/get-channel-token.md`
- `https://docs.hookmyapp.com/whatsapp/api/channels/rotate-channel-token.md`
- `https://docs.hookmyapp.com/whatsapp/api/channels/get-channel-environment-variables.md`
- `https://docs.hookmyapp.com/whatsapp/api/webhooks/get-webhook-destination.md`
- `https://docs.hookmyapp.com/whatsapp/api/webhooks/update-webhook-destination.md`
- `https://docs.hookmyapp.com/whatsapp/api/webhooks/clear-webhook-destination.md`
- `https://docs.hookmyapp.com/whatsapp/api/webhooks/create-webhook-destination.md`
- `https://docs.hookmyapp.com/whatsapp/api/webhooks/get-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/whatsapp/api/webhooks/rotate-webhook-signing-secret.md`
- `https://docs.hookmyapp.com/whatsapp/api/deliveries/list-delivery-logs.md`
- `https://docs.hookmyapp.com/whatsapp/api/deliveries/get-a-delivery-log.md`
- `https://docs.hookmyapp.com/whatsapp/api/event-subscriptions/create-event-subscription.md`
- `https://docs.hookmyapp.com/whatsapp/api/event-subscriptions/list-event-subscriptions.md`
- `https://docs.hookmyapp.com/whatsapp/api/event-subscriptions/get-event-subscription.md`
- `https://docs.hookmyapp.com/whatsapp/api/event-subscriptions/delete-event-subscription.md`
- `https://docs.hookmyapp.com/whatsapp/api/event-subscriptions/list-recent-channel-events.md`

## OpenAPI operation inventory

### agent — 6
- `POST /agent/auth/claim`
- `POST /agent/auth/claim/complete`
- `POST /agent/auth`
- `GET /agent/credentials`
- `GET /agent/credentials/eligible-scopes`
- `DELETE /agent/credentials/{publicId}`

### channels — 15
- `POST /channels/{publicId}/move`
- `POST /channels/{ch}/subscriptions`
- `GET /channels/{ch}/subscriptions`
- `GET /channels/{ch}/subscriptions/{sub}`
- `DELETE /channels/{ch}/subscriptions/{sub}`
- `GET /channels/{ch}/events`
- `POST /channels/{ch}/messages`
- `POST /channels/{ch}/instagram/comments/{commentId}/replies`
- `POST /channels/{ch}/instagram/mentions/{mediaId}/replies`
- `PATCH /channels/{ch}/instagram/comments/{commentId}`
- `DELETE /channels/{ch}/instagram/comments/{commentId}`
- `PATCH /channels/{ch}/instagram/media/{mediaId}`
- `POST /channels/{ch}/instagram/containers`
- `GET /channels/{ch}/instagram/containers/{containerId}`
- `POST /channels/{ch}/instagram/containers/{containerId}/publish`

### deliveries — 2
- `GET /deliveries`
- `GET /deliveries/{publicId}`

### meta — 5
- `GET /meta/channels`
- `GET /meta/channels/{id}`
- `GET /meta/channels/{id}/token`
- `POST /meta/channels/{id}/token/rotate`
- `GET /meta/channels/{id}/env`

### org — 5
- `POST /org/onboarding-links`
- `GET /org/onboarding-links`
- `PATCH /org/onboarding-links/{publicId}`
- `DELETE /org/onboarding-links/{publicId}`
- `POST /org/onboarding-links/{publicId}/regenerate`

### organizations — 2
- `GET /organizations/{orgId}/workspaces`
- `POST /organizations/{orgId}/customers`

### support — 4
- `POST /support/tickets`
- `GET /support/tickets`
- `GET /support/tickets/{id}`
- `POST /support/tickets/{id}/messages`

### webhook-config — 6
- `GET /webhook-config/{channelId}`
- `PUT /webhook-config/{channelId}`
- `DELETE /webhook-config/{channelId}`
- `POST /webhook-config`
- `GET /webhook-config/{channelId}/hmac`
- `POST /webhook-config/{channelId}/rotate-hmac`

### workspaces — 4
- `GET /workspaces`
- `POST /workspaces`
- `GET /workspaces/{workspaceId}`
- `PATCH /workspaces/{workspaceId}`

## CLI leaf inventory

### agent — 1
- `hookmyapp agent setup`

### alerts — 5
- `hookmyapp alerts phone status`
- `hookmyapp alerts phone set`
- `hookmyapp alerts phone consents`
- `hookmyapp alerts phone remove`
- `hookmyapp alerts phone verify`

### billing — 3
- `hookmyapp billing status`
- `hookmyapp billing manage`
- `hookmyapp billing upgrade`

### channels — 18
- `hookmyapp channels listen`
- `hookmyapp channels logs list`
- `hookmyapp channels logs show`
- `hookmyapp channels list`
- `hookmyapp channels show`
- `hookmyapp channels connect`
- `hookmyapp channels disconnect`
- `hookmyapp channels enable`
- `hookmyapp channels disable`
- `hookmyapp channels move`
- `hookmyapp channels meta-retry`
- `hookmyapp channels env`
- `hookmyapp channels token`
- `hookmyapp channels health`
- `hookmyapp channels webhook show`
- `hookmyapp channels webhook set`
- `hookmyapp channels webhook clear`
- `hookmyapp channels webhook hmac show`

### config — 4
- `hookmyapp config set`
- `hookmyapp config get`
- `hookmyapp config unset`
- `hookmyapp config show`

### credentials — 2
- `hookmyapp credentials list`
- `hookmyapp credentials revoke`

### customers — 6
- `hookmyapp customers list`
- `hookmyapp customers new`
- `hookmyapp customers use`
- `hookmyapp customers current`
- `hookmyapp customers onboarding-links list`
- `hookmyapp customers onboarding-links create`

### doctor — 1
- `hookmyapp doctor`

### facebook — 14
- `hookmyapp facebook messages send`
- `hookmyapp facebook messages read`
- `hookmyapp facebook threads`
- `hookmyapp facebook posts`
- `hookmyapp facebook publish`
- `hookmyapp facebook delete-post`
- `hookmyapp facebook comments list`
- `hookmyapp facebook comments reply`
- `hookmyapp facebook comments hide`
- `hookmyapp facebook comments unhide`
- `hookmyapp facebook comments delete`
- `hookmyapp facebook comments private-reply`
- `hookmyapp facebook insights`
- `hookmyapp facebook profile`

### feedback — 1
- `hookmyapp feedback`

### instagram — 14
- `hookmyapp instagram messages send`
- `hookmyapp instagram messages read`
- `hookmyapp instagram comments list`
- `hookmyapp instagram comments get`
- `hookmyapp instagram comments reply`
- `hookmyapp instagram comments hide`
- `hookmyapp instagram comments delete`
- `hookmyapp instagram comments private-reply`
- `hookmyapp instagram publish`
- `hookmyapp instagram insights`
- `hookmyapp instagram media`
- `hookmyapp instagram mentions`
- `hookmyapp instagram profile`
- `hookmyapp instagram threads`

### login — 1
- `hookmyapp login`

### logout — 1
- `hookmyapp logout`

### mcp — 1
- `hookmyapp mcp install`

### notifications — 2
- `hookmyapp notifications list`
- `hookmyapp notifications ack`

### org — 2
- `hookmyapp org profile show`
- `hookmyapp org profile set`

### sandbox — 10
- `hookmyapp sandbox start`
- `hookmyapp sandbox status`
- `hookmyapp sandbox stop`
- `hookmyapp sandbox env`
- `hookmyapp sandbox send`
- `hookmyapp sandbox logs`
- `hookmyapp sandbox webhook show`
- `hookmyapp sandbox webhook set`
- `hookmyapp sandbox webhook clear`
- `hookmyapp sandbox listen`

### support — 5
- `hookmyapp support new`
- `hookmyapp support list`
- `hookmyapp support show`
- `hookmyapp support watch`
- `hookmyapp support reply`

### whatsapp — 12
- `hookmyapp whatsapp messages send`
- `hookmyapp whatsapp messages read`
- `hookmyapp whatsapp templates list`
- `hookmyapp whatsapp templates get`
- `hookmyapp whatsapp templates create`
- `hookmyapp whatsapp templates delete`
- `hookmyapp whatsapp media upload`
- `hookmyapp whatsapp media get`
- `hookmyapp whatsapp media download`
- `hookmyapp whatsapp media delete`
- `hookmyapp whatsapp profile get`
- `hookmyapp whatsapp profile update`

### workspace — 10
- `hookmyapp workspace list`
- `hookmyapp workspace new`
- `hookmyapp workspace current`
- `hookmyapp workspace rename`
- `hookmyapp workspace use`
- `hookmyapp workspace members list`
- `hookmyapp workspace members invite`
- `hookmyapp workspace members remove`
- `hookmyapp workspace members role`
- `hookmyapp workspace invites cancel`

## Installed vendor Skill inventory

- `SKILL.md`
- `assets/fb-private-reply.json`
- `assets/fb-send-dm.json`
- `assets/ig-send-dm.json`
- `assets/wa-send-image.json`
- `assets/wa-send-interactive-buttons.json`
- `assets/wa-send-template.json`
- `assets/wa-send-text.json`
- `assets/wa-template-utility.json`
- `package.json`
- `references/access-tokens.md`
- `references/alerts.md`
- `references/api.md`
- `references/auth.md`
- `references/billing.md`
- `references/channels.md`
- `references/config.md`
- `references/customers.md`
- `references/development-advice.md`
- `references/env.md`
- `references/facebook.md`
- `references/getting-started.md`
- `references/health.md`
- `references/instagram.md`
- `references/mcp.md`
- `references/notifications.md`
- `references/sandbox.md`
- `references/sending-messages.md`
- `references/troubleshooting.md`
- `references/webhook.md`
- `references/whatsapp.md`
- `references/workspace.md`
- `scripts/fb-list-comments.mjs`
- `scripts/fb-reply-comment.mjs`
- `scripts/fb-send-dm.mjs`
- `scripts/ig-list-comments.mjs`
- `scripts/ig-mark-seen.mjs`
- `scripts/ig-reply-comment.mjs`
- `scripts/ig-send-dm.mjs`
- `scripts/lib/args.mjs`
- `scripts/lib/env.mjs`
- `scripts/lib/gateway.mjs`
- `scripts/lib/output.mjs`
- `scripts/wa-create-template.mjs`
- `scripts/wa-list-templates.mjs`
- `scripts/wa-mark-read.mjs`
- `scripts/wa-send-message.mjs`
- `scripts/wa-send-template.mjs`
- `scripts/wa-update-profile.mjs`
- `scripts/wa-upload-media.mjs`

## Reconciliation / notable surface differences

- CLI exposes the high-value Instagram operational surface directly: DM send/read, comments list/get/reply/hide/delete/private-reply, publish, insights, media, mentions, profile, and threads.
- Vendor Skill documents raw-Gateway extras not fully represented as dedicated CLI leaves (for example richer Instagram message-body variants, detailed publish-container rules, and script fallbacks).
- OpenAPI covers control-plane/SaaS operations and selected runtime routes; Meta Gateway operations are also documented in prose/Skill and are not all duplicated as first-class OpenAPI paths.
- Dashboard/browser remains necessary for customer-facing OAuth/onboarding observation and billing UI options such as auto top-up/auto-upgrade; these are not all represented as CLI mutations.
- Hosted MCP is optional and mirrors operational concepts; lack of first-class MCP in this ChatGPT session did not block acceptance because CLI/REST/Gateway are available.
- Public documentation currently exposes no full white-label/custom-domain configuration for onboarding.
