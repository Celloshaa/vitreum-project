# Zernio MCP / CLI / Skills / SDK Index

## Hosted MCP

Main account MCP:
- URL: `https://mcp.zernio.com/mcp`
- authenticated;
- current captured `tools/list`: 52 upfront tools;
- exposes core account/profile/posts/analytics/ads/inbox operations;
- long-tail API operations are discovered/called lazily rather than dumping the entire 939-operation API into agent context.

Documentation MCP:
- URL: `https://docs.zernio.com/api/mcp`
- no authentication;
- tools: `list_pages`, `get_page`, `search`.

## CLI

Official package/repo: `@zernio/cli` / `zernio-dev/zernio-cli`.

- browser login: `zernio auth:login`;
- API-key mode supported;
- JSON output by default;
- command groups include profiles, accounts, posts, media, inbox, contacts, broadcasts, sequences, automations, analytics, usage, ads and more.
- CLI repo includes its own `SKILL.md`.

## Skills

Official public repositories currently include:
- `zernio-api/SKILL.md` plus focused rules for auth, accounts, connect, inbox, posts, analytics, webhooks, errors, media and others.
- `social-media-api-best-practices/SKILL.md`.
- `zernio-cli/SKILL.md`.

The source snapshots are stored under `ZERNIO_KNOWLEDGE/sources/github/`.

## SDKs

Official current public SDK repositories exist for:
- Node.js
- Python
- Go
- Ruby
- Java
- PHP
- .NET
- Rust

## Agent plugins / examples

Public official examples include Claude/Cursor plugins, an open-source unified inbox, Zernflow automation builder, Latewiz scheduler, Convex integration and an ads dashboard.

These extra agent/AI/automation surfaces are optional. Vitreum's provider boundary should stay API-first unless a specific operator workflow benefits from CLI/MCP.
