from __future__ import annotations

from typing import Any

CATALOG_SNAPSHOT = "2026-11-24"

# This catalog is a product projection of the current official Zernio API/CLI surface.
# It is intentionally not an executable CLI bridge. Vitreum calls typed SDK/API adapters
# server-side and owns authorization, tenant resolution, audit, policy, reasoning and UX.
OPERATOR_CAPABILITY_GROUPS: tuple[dict[str, Any], ...] = (
    {"id": "profiles", "label": "Customer profiles", "description": "Create, read and manage Zernio Profiles used as provider-side customer containers.", "mutating": True},
    {"id": "accounts", "label": "Connected accounts", "description": "List social accounts, inspect account details and health, move or disconnect an account.", "mutating": True},
    {"id": "connect", "label": "Account connection", "description": "Create official OAuth connection URLs, reconnect accounts, manage branded welcome/handoff flows and supported OAuth apps.", "mutating": True},
    {"id": "account_groups", "label": "Account groups", "description": "Group connected accounts for provider-side organization and targeting.", "mutating": True},
    {"id": "posts", "label": "Publishing", "description": "Create, schedule, inspect, retry and delete provider publishing jobs.", "mutating": True},
    {"id": "media", "label": "Media", "description": "Upload and prepare media used by provider publishing operations.", "mutating": True},
    {"id": "queue", "label": "Publishing queue", "description": "Inspect provider publishing queues and delivery state.", "mutating": False},
    {"id": "validation", "label": "Preflight validation", "description": "Validate provider/platform payloads before mutation.", "mutating": False},
    {"id": "analytics", "label": "Analytics", "description": "Read post, account, follower, inbox and timing analytics exposed by the provider.", "mutating": False},
    {"id": "inbox", "label": "Inbox and messages", "description": "Read conversations/messages, send replies, mark read, react and use supported thread-control primitives.", "mutating": True},
    {"id": "comments", "label": "Comments and moderation", "description": "Read/reply to comments and execute supported moderation/private-reply actions.", "mutating": True},
    {"id": "reviews", "label": "Reviews", "description": "Read and reply to supported platform reviews.", "mutating": True},
    {"id": "contacts", "label": "Contacts", "description": "Manage provider contact records and connected-channel identities.", "mutating": True},
    {"id": "custom_fields", "label": "Contact custom fields", "description": "Set and clear provider-side contact metadata when a provider-native feature needs it.", "mutating": True},
    {"id": "broadcasts", "label": "Broadcasts", "description": "Create recipient sets and send/schedule provider-native broadcasts.", "mutating": True},
    {"id": "sequences", "label": "Sequences", "description": "Manage linear delayed provider-native message sequences.", "mutating": True},
    {"id": "comment_automations", "label": "Comment and story automations", "description": "Provider-native comment-to-DM, story-reply and deterministic engagement triggers.", "mutating": True},
    {"id": "workflows", "label": "Provider workflows", "description": "Event-driven provider workflow engine. Vitreum may compile bounded deterministic flows internally; customers do not author graphs.", "mutating": True},
    {"id": "webhooks", "label": "Webhooks", "description": "Create, inspect, test, scope and troubleshoot signed provider event destinations.", "mutating": True},
    {"id": "activity_logs", "label": "Activity and delivery logs", "description": "Inspect provider request/delivery evidence, webhook attempts and operational diagnostics.", "mutating": False},
    {"id": "usage", "label": "Usage and billing", "description": "Read team-level provider usage/cost inputs for Vitreum chargeback and capacity monitoring.", "mutating": False},
    {"id": "api_changelog", "label": "Provider changelog", "description": "Monitor OpenAPI/provider capability drift and action-required/breaking changes.", "mutating": False},
    {"id": "ads", "label": "Ads", "description": "Provider ad account, ad and automated-rule operations where a connected platform supports them.", "mutating": True},
    {"id": "campaigns", "label": "Campaigns", "description": "Campaign/ad-set lifecycle and reporting for supported advertising platforms.", "mutating": True},
    {"id": "audiences", "label": "Audiences", "description": "Audience and targeting operations exposed by supported ad platforms.", "mutating": True},
    {"id": "lead_forms", "label": "Lead forms", "description": "Read/manage supported lead-form resources and lead delivery.", "mutating": True},
    {"id": "conversions", "label": "Conversions", "description": "Send or inspect supported conversion events.", "mutating": True},
    {"id": "tracking_tags", "label": "Tracking tags", "description": "Manage provider-supported pixels/site tags, sharing, stats and conversion tracking used by campaign attribution.", "mutating": True},
    {"id": "post_tracking_authenticity", "label": "Post tracking and authenticity", "description": "Track provider post view samples and authenticity/quality signals where exposed.", "mutating": False},
    {"id": "commerce", "label": "Commerce", "description": "Provider commerce APIs for supported Shopify/WooCommerce stores, products, inventory, collections, discounts, orders and Meta catalog sync.", "mutating": True},
    {"id": "blogs", "label": "Blogs and CMS", "description": "Connected Shopify/WordPress publishing and content-management operations exposed through provider blog/CMS surfaces.", "mutating": True},
    {"id": "creator_campaigns", "label": "Creator campaigns", "description": "Create creator campaigns, invite creators, verify eligible content/views and manage provider-supported payouts.", "mutating": True},
    {"id": "account_settings", "label": "Platform account settings", "description": "Manage provider-supported account features such as Instagram ice breakers, Facebook persistent menu and Telegram bot commands.", "mutating": True},
    {"id": "platform_invites", "label": "Platform invites and connect entry points", "description": "Provider-managed invitation/connect entry points used to onboard accounts without exposing provider administration.", "mutating": True},
    {"id": "connection_logs", "label": "Connection logs", "description": "Inspect OAuth/connect attempts and provider connection diagnostics independently from general activity logs.", "mutating": False},
    {"id": "feedback_support", "label": "Provider feedback and support", "description": "Submit structured provider bug/feature feedback and use provider support-assistant surfaces when useful for operator diagnostics.", "mutating": True},
    {"id": "integrations", "label": "External integrations", "description": "Provider adapters/integrations for MCP, Chat SDK, n8n, Make, Zapier and other external automation environments; optional operator/integration surfaces only.", "mutating": True},
    {"id": "phone_numbers", "label": "Phone numbers", "description": "Provision/manage provider telephony numbers where enabled.", "mutating": True},
    {"id": "calls", "label": "Calls", "description": "Provider calling operations and call lifecycle where enabled.", "mutating": True},
    {"id": "sms", "label": "SMS", "description": "Provider SMS send/registration operations where enabled.", "mutating": True},
    {"id": "whatsapp", "label": "WhatsApp", "description": "WhatsApp-specific connection, templates, messaging and account operations.", "mutating": True},
    {"id": "instagram", "label": "Instagram", "description": "Instagram-specific publishing, inbox, comments, analytics and connection primitives.", "mutating": True},
    {"id": "platform_specific", "label": "Other platform commands", "description": "Platform-specific operations for supported channels such as Facebook, X, Reddit, Discord and Google Business Profile.", "mutating": True},
    {"id": "auth", "label": "CLI/operator authentication", "description": "Authorize the Zernio CLI/API client. This is operator tooling, never end-customer Instagram login.", "mutating": True},
    {"id": "api_keys", "label": "API keys", "description": "Create/list/revoke provider API keys and scopes. Secrets are never exposed in the customer UI.", "mutating": True},
    {"id": "team_users", "label": "Provider team users", "description": "Inspect/manage Zernio team members.", "mutating": True},
    {"id": "invites", "label": "Provider team invites", "description": "Invite/revoke provider administrative team access.", "mutating": True},
    {"id": "settings", "label": "Provider settings", "description": "Read/manage supported team/account settings.", "mutating": True},
    {"id": "generated_api_surface", "label": "Generated OpenAPI surface", "description": "CLI commands generated from the current SDK/OpenAPI cover API operations not represented by hand-written command groups.", "mutating": True},
)

CUSTOMER_PRODUCT_SURFACES: tuple[dict[str, str], ...] = (
    {"id": "connection", "label": "Instagram connection", "description": "Connect/reconnect the professional Instagram account and see connection health."},
    {"id": "inbox", "label": "Inbox", "description": "Messages, conversation history, read state, reactions and owner/AI handoff state."},
    {"id": "comments", "label": "Comments", "description": "Comment inbox, replies, private replies and supported moderation."},
    {"id": "content", "label": "Publishing", "description": "Posts, Reels, Stories, carousels, scheduling and provider delivery state."},
    {"id": "analytics", "label": "Analytics", "description": "Account/content outcomes available from the connected Instagram account."},
    {"id": "automations", "label": "AI automations", "description": "Vitreum-authored automations driven by Business Truth, memory, policy and AI; users do not build provider workflow graphs."},
    {"id": "contacts", "label": "People and context", "description": "Conversation participants and useful customer context, modeled by Vitreum even when provider contact primitives are used underneath."},
    {"id": "activity", "label": "Activity", "description": "Auditable product actions and provider delivery outcomes relevant to this customer."},
)

AUTOMATION_PRIMITIVES: tuple[dict[str, str], ...] = (
    {
        "id": "comment_to_dm",
        "label": "Comment-to-DM",
        "meaning": "A qualifying comment can trigger a private DM and optionally a public reply/action.",
        "vitreum_rule": "Vitreum owns eligibility, copy, Business Truth and policy. Provider-native execution is useful for deterministic trigger/delivery mechanics.",
    },
    {
        "id": "story_mention",
        "label": "Story Mention automation",
        "meaning": "When a user mentions the connected business in a Story, the event can start a response/action when Meta exposes the event.",
        "vitreum_rule": "Treat the mention as an inbound event to Vitreum; AI/policy decides the response. Use provider automation only for a simple deterministic acknowledgement if justified.",
    },
    {
        "id": "story_reply",
        "label": "Story Reply",
        "meaning": "A reply to the business's Story becomes an automation/message trigger, optionally filtered by keywords or story scope.",
        "vitreum_rule": "Prefer Vitreum event -> RAG/policy -> ActionIntent. Provider-native trigger may be used when it materially improves delivery/timing.",
    },
    {
        "id": "live_comment",
        "label": "Live Comment",
        "meaning": "Comments on supported live content can be treated as real-time engagement triggers when the platform/provider exposes them.",
        "vitreum_rule": "Keep interpretation, ranking and response policy in Vitreum; provider supplies the event/action transport.",
    },
    {
        "id": "referral_entry",
        "label": "Referral link / QR entry",
        "meaning": "An ig.me/m or equivalent referral link carries a ref payload into a conversation; a QR code can encode that link for offline entry and attribution.",
        "vitreum_rule": "Vitreum owns campaign/referral semantics and attribution; provider carries the referral metadata/event.",
    },
    {
        "id": "button_postback",
        "label": "Button / Postback",
        "meaning": "Interactive message buttons can open a URL or send a postback payload representing a user's explicit choice.",
        "vitreum_rule": "Postback payloads should normally return to Vitreum's state machine/agent. Do not expose provider workflow graphs just to branch on a button.",
    },
    {
        "id": "wait_for_reply",
        "label": "Wait for Reply",
        "meaning": "Pause a deterministic interaction until the contact replies, then continue or time out according to the provider/product contract.",
        "vitreum_rule": "Use provider-native waiting only when durable provider-side waiting is materially safer; otherwise Vitreum conversation state remains authoritative.",
    },
    {
        "id": "repeat_policy",
        "label": "Repeat Policy",
        "meaning": "Controls whether and how often the same automation may trigger again for the same contact/content/context.",
        "vitreum_rule": "Product eligibility/cooldown policy is Vitreum-owned. Provider repeat controls may act as a secondary execution guard, never the sole policy source.",
    },
    {
        "id": "contact_tags",
        "label": "Contact Tags",
        "meaning": "Labels attached to provider contact records for segmentation or deterministic routing.",
        "vitreum_rule": "Canonical customer knowledge stays in Vitreum. Mirror only tags required by a provider-native feature; do not make provider tags product truth.",
    },
    {
        "id": "thread_control",
        "label": "Human Handover / Thread Control",
        "meaning": "Transfer supported conversation control between an app/AI surface and another Meta inbox/app when platform routing supports it.",
        "vitreum_rule": "Vitreum AI/policy decides escalation and owns assignment/audit. Provider Thread Control is only an optional transport action and must fail closed when the selected Instagram login method does not support take/request.",
    },
)

PROVIDER_BOUNDARY = {
    "zernio_owns": (
        "official social authorization and token lifecycle",
        "platform API transport",
        "signed provider events and delivery evidence",
        "provider-native rate/billing/account-health metadata",
        "platform-native thread-control or workflow primitives when explicitly selected",
    ),
    "vitreum_owns": (
        "customer/tenant identity and authorization",
        "Business Truth and RAG",
        "conversation/style memory and knowledge candidates",
        "AI/toolchain decisions and confidence policy",
        "human escalation and assignment state",
        "auditing, attribution and product outcomes",
        "customer-facing UX and product automation semantics",
    ),
}


def customer_capabilities() -> list[dict[str, str]]:
    return [dict(item) for item in CUSTOMER_PRODUCT_SURFACES]


def operator_capabilities() -> list[dict[str, Any]]:
    return [dict(item) for item in OPERATOR_CAPABILITY_GROUPS]


def automation_capabilities() -> list[dict[str, str]]:
    return [dict(item) for item in AUTOMATION_PRIMITIVES]
