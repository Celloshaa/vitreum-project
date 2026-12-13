# ADR-0003: Central AI Metering, Provider Evidence, Pricing Authority and Cache

- Status: Accepted
- Date: 2026-12-13
- Scope: all Vitreum AI execution: chat/agents, RAG, embeddings, reranking, speech, TTS, vision/image/video and future modalities
- Owner decision: Vitreum owns usage measurement and pricing semantics. Provider usage is optional evidence, never the only accounting authority.

## 1. Problem

Vitreum may buy AI through Cloudflare Workers AI today and later through OpenAI, OpenRouter, a reseller/marketplace, or another provider.

Some providers return detailed usage. Some return partial usage. A reseller may expose inference but no reliable usage endpoint at all.

Vitreum must still know:

- which user/tenant/flow consumed AI;
- which logical model/capability was used;
- how much text/embedding/audio/image/video work Vitreum measured;
- whether Vitreum cache avoided a provider call;
- what the provider reported when it did report usage;
- later, what Vitreum prices that usage at.

Usage cannot be reconstructed from vendor dashboards after the fact and cannot be scattered across Admin, RAG, Coach, Content or provider adapters.

## 2. Current source reality

Current Development uses one Cloudflare Workers AI route in `Vitreum.AI`.

Configured models at the time of this decision:

- chat: `@cf/qwen/qwen3.8-27b`;
- embeddings: `@cf/qwen/qwen3-embedding-0.6b`, 1024 dimensions;
- transcription: `@cf/openai/whisper-large-v3-turbo`.

Current `VitreumAiModule` already exposes shared .NET abstractions:

- `IChatClient`;
- `IEmbeddingGenerator<string, Embedding<float>>`;
- `IAiTranscriptionService`;
- PostgreSQL-backed vector storage.

Current AI consumers include Admin/Agent Framework through `IChatClient` and Business Knowledge through the shared embedding generator.

This is the correct central boundary. Domain code must not gain direct provider SDK/accounting paths.

## 3. One metering system

There is exactly one Vitreum usage authority: `AiUsageLedger`, owned by `Vitreum.AI`.

There is exactly one central metering pipeline around the shared AI abstractions.

Do not create:

- per-domain token ledgers;
- a Cloudflare usage database plus a Vitreum usage database;
- separate RAG/Admin/Coach meters;
- separate cache-accounting tables;
- a vendor-specific cost authority.

Every real AI execution passes through the same meter.

## 4. Attribution

Every AI execution receives one explicit attribution context before provider dispatch.

Minimum fields:

- `InvocationId`;
- `TenantId` when tenant-owned;
- `VitreumUserId` when user-triggered;
- actor kind: `USER`, `SYSTEM`, or another reviewed closed value;
- flow/capability, e.g. `admin.reply`, `knowledge.embedding`, `audio.transcription`;
- resource/conversation identifier when relevant;
- logical model/capability;
- correlation id.

Do not infer business attribution from provider request metadata after the call.

A background/system invocation can have no user, but it must explicitly be `SYSTEM`; it must not disappear into an unattributed bucket silently.

The implementation may use one scoped attribution accessor around the central AI pipeline if that is the cleanest integration with Agent Framework, but it must be explicit at AI-entry points, nest-safe, async-safe and covered against cross-request leakage.

## 5. Spend cannot occur before durable accounting intent

For a provider-bound paid AI call:

1. allocate `InvocationId`;
2. calculate/store the internal input measurement available before dispatch;
3. durably create the ledger row as `PENDING`;
4. only then call the provider;
5. complete the same row with output/internal/provider measurements.

If the initial ledger write fails, do not dispatch an unmetered paid provider call.

If the provider call succeeds but the final ledger update fails, the existing row remains `PENDING_RECONCILIATION` rather than losing the spend.

This is one ledger with one failure lifecycle, not a fallback accounting system.

## 6. Vitreum Standard Token v1

Vitreum needs a stable internal text unit that does not change when providers or models change.

Define:

`MeteringStandard = VST-v1`

VST-v1 uses one pinned tokenizer/encoding for all Vitreum internal text accounting. The initial implementation uses Microsoft's `Microsoft.ML.Tokenizers` with the pinned `o200k_base` data package.

Why:

- it is local and provider-independent;
- Microsoft provides a supported tokenizer abstraction and `CountTokens`;
- the same historical unit can be compared across Cloudflare/OpenRouter/OpenAI/reseller routes;
- it is not coupled to a vendor's billing tokenizer.

VST-v1 is an **internal accounting unit**, not a claim that a provider billed exactly the same number of tokens.

Never silently change the VST tokenizer. A future change requires `VST-v2`; historical records keep their original standard.

## 7. What VST-v1 counts

For text chat input, count the deterministic textual/structured material Vitreum sends at the central abstraction boundary:

- system/developer/user/assistant textual content included in the request;
- tool names/descriptions/schemas actually supplied;
- textual tool/function arguments supplied;
- other textual structured content that Vitreum explicitly sends.

For output, count:

- visible returned text;
- returned tool/function names/arguments that are visible to Vitreum.

The serializer/canonicalization rules used to form VST accounting input must be deterministic and versioned with VST-v1.

Do not pretend to know provider-internal hidden prompt framing, invisible reasoning tokens or proprietary multimodal tokenization. Those are provider evidence only when reported.

## 8. Provider-reported usage is evidence on the same row

Normalize provider-returned usage into the same ledger record.

Use `Microsoft.Extensions.AI.UsageDetails` as the .NET normalization shape where applicable. It already models input/output/total, text/audio, cached input, reasoning and extensible additional counts.

Persist provider evidence such as:

- provider;
- provider account/route;
- provider model;
- provider request id;
- provider-reported input/output/total tokens;
- provider-reported cached input tokens;
- provider-reported reasoning tokens;
- provider-reported audio token counts where applicable;
- provider-reported cost if available.

Do not overwrite VST counts with provider counts. They are two labeled measurements in one ledger row:

- `VitreumMeasured`;
- `ProviderReported`.

If a provider reports no usage, provider fields are null/unavailable and the Vitreum measurement remains valid.

## 9. Current Cloudflare adapter

Cloudflare is the first provider adapter, not the permanent architecture.

Current chat model `@cf/qwen/qwen3.8-27b` exposes a response `usage` object and has separate input/output/cached-input pricing. Workers AI also reports cached token counts for supported prefix-cached models.

Therefore the first adapter should capture available Cloudflare/OpenAI-compatible usage into `UsageDetails` and the ledger.

Current embedding model is priced by input tokens. Vitreum always records VST input for embedding text; provider-reported embedding usage is recorded when the current response exposes it through the shared abstraction.

Current Whisper model is priced by audio minute. Its internal Vitreum authority is audio duration, not an invented token conversion.

Do not query Cloudflare dashboards after each request to build primary accounting.

## 10. One ledger, typed physical units for every modality

Do not force every AI modality into fake "tokens".

The same `AiUsageLedger` row has typed nullable usage dimensions.

### Text/chat/reranking/embeddings

- VST-v1 input;
- VST-v1 visible output where output exists;
- provider token evidence when available.

### Speech-to-text

- exact audio input milliseconds as Vitreum authority;
- resulting transcript VST tokens may also be recorded for observability;
- provider usage/cost evidence when available.

### Text-to-speech

- input characters;
- optional input VST count;
- output audio milliseconds;
- provider usage evidence when available.

### Image/vision

- image input/output counts;
- dimensions/pixels or megapixels where needed by the selected model/rate;
- text VST for textual prompt/context;
- provider-specific image/vision tokens only as reported evidence.

### Video

- input/output duration milliseconds;
- dimensions/other physical unit only when used by the selected product/rate;
- textual prompt VST where applicable.

### Future modality

Add a typed physical dimension only when a real model/provider/product consumer needs it. Do not add generic arbitrary usage dictionaries as product authority.

## 11. Pricing authority

Vitreum owns pricing.

Usage measurement must work before pricing is configured.

A later/parallel versioned `AiPriceProfile` maps Vitreum usage dimensions to owner-defined rates, for example:

- VST input/output;
- audio minute;
- TTS characters;
- image count/tile/megapixel;
- video second.

Provider-reported cost is optional reconciliation evidence, not the Vitreum price.

Historical calculated cost must reference/snapshot the effective price-profile version so later rate edits do not rewrite history.

The current Dashboard may ship usage views before owner pricing rules exist. Do not fabricate cost values.

## 12. Dashboard semantics

Normal users can see their own usage, scoped to their tenant/user according to product policy.

Platform Owner can see:

- total usage;
- per-user usage;
- per-tenant usage;
- by capability/flow;
- by logical model;
- by provider/provider model;
- Vitreum VST/physical measurements;
- provider-reported usage side-by-side when available;
- cache hits/savings;
- reconciliation state.

The UI must label measurements clearly. Never present VST as "Cloudflare tokens" or provider tokens as Vitreum internal units.

## 13. Cache architecture: one small Vitreum cache layer

Do not adopt 9Router/OmniRouter as a second AI gateway.

Their useful architectural ideas are a single choke point, centralized usage, routing and caching. Vitreum already has the correct central choke point in `Vitreum.AI` and can use the .NET stack directly.

Baseline Vitreum cache uses `Microsoft.Extensions.AI` caching decorators and one `IDistributedCache` backend.

Because Vitreum already uses PostgreSQL and no distributed cache is currently configured, prefer `Microsoft.Extensions.Caching.Postgres` over introducing Redis solely for AI cache, provided hosted verification confirms package/runtime compatibility.

Do not layer HybridCache and MEAI caching over the same AI responses. One cache authority for this purpose is enough.

## 14. What is cacheable

### Embeddings

Enable exact embedding cache by content/model/configuration key.

This is the highest-confidence RAG optimization:

- identical normalized text;
- same embedding model;
- same dimensions/configuration;
- same normalization/version;

=> reuse the stored embedding.

Use the MEAI distributed embedding caching decorator where it fits.

### Chat/model responses

Exact response caching is opt-in, not global.

Allow only calls explicitly marked cache-safe, such as deterministic/read-only transformations where the cache key contains all behavior-changing state.

Do not cache by default:

- Admin/customer conversations;
- tool-using agent turns;
- requests using mutable live business state;
- human-ownership decisions;
- publishing/social actions;
- anything with side effects.

Use MEAI `DistributedCachingChatClient` / `UseDistributedCache` for approved exact-response cases.

### Semantic cache

Do not implement semantic response cache in the baseline.

Semantic caches, like those exposed by some router products, can substitute a similar request for a different request and therefore change correctness. Add one only after real workload evidence and evaluation prove acceptable behavior.

## 15. Provider-side caching

Provider prefix/prompt cache is a separate optimization, not a second Vitreum accounting system.

For Cloudflare Workers AI:

- supported models can automatically prefix-cache;
- keep stable system prompts/tool definitions before dynamic user content to improve prefix reuse;
- use session affinity only when it fits existing session semantics;
- record provider-reported cached tokens when available.

Provider cache savings stay visible as provider evidence. Vitreum's own exact-cache hit remains separately labeled as `ExecutionSource=VITREUM_CACHE`.

## 16. Cache accounting

Cache behavior is recorded in the same `AiUsageLedger`.

For a Vitreum exact-cache hit:

- `ProviderInvoked=false`;
- `ExecutionSource=VITREUM_CACHE`;
- provider usage is zero/unavailable;
- record VST input and cached output measurement as appropriate;
- optionally expose VST/provider-call savings derived from the avoided request.

For a Cloudflare prefix-cache hit:

- provider was invoked;
- `ExecutionSource=PROVIDER`;
- provider-reported cached input token evidence is stored.

Do not create a second cache-savings ledger.

## 17. Central pipeline

Conceptually:

```text
Domain / Agent Framework / RAG
        |
        v
Vitreum.AI central abstractions
        |
        +-- explicit AiInvocationAttribution
        |
        +-- VST / physical pre-measurement
        |
        +-- durable AiUsageLedger PENDING
        |
        +-- optional approved Vitreum exact cache
        |       |
        |       +-- hit -> finalize same ledger row, no provider
        |
        +-- provider adapter
                |
                +-- Cloudflare today
                +-- OpenRouter later
                +-- OpenAI later
                +-- reseller later
        |
        +-- normalize UsageDetails/provider evidence
        |
        +-- output/physical measurement
        |
        +-- finalize AiUsageLedger
```

Agent Framework and RAG must consume the same central `IChatClient` / embedding pipeline. They do not receive a private meter.

## 18. Provider adapters

A provider adapter owns only provider-specific concerns:

- credentials/endpoint;
- logical-model to provider-model mapping;
- provider request formatting if the shared SDK cannot handle it;
- normalization of response usage/request id/provider metadata;
- provider-specific cache evidence.

It does not own:

- tenant/user attribution;
- Vitreum VST counting;
- the ledger;
- Vitreum pricing;
- Dashboard aggregation.

Cloudflare is adapter #1.

A future OpenRouter/OpenAI/reseller adapter plugs into the same runtime without changing domain code or historical usage semantics.

## 19. Observability and privacy

Reuse existing OpenTelemetry/MEAI telemetry for technical traces.

The ledger is business/accounting authority, not a duplicate telemetry store.

Never store raw prompts, transcripts, embeddings, images or responses merely for accounting.

Ledger fields are counts, identities, route/model metadata, status, timestamps and pricing/cache evidence only.

## 20. Anti-loss invariants

Implementation must prove:

1. every provider-bound AI call creates a durable ledger intent before dispatch;
2. all current chat calls through `IChatClient` are metered;
3. all current embedding calls through the shared generator are metered;
4. current transcription calls are metered by exact audio duration;
5. one invocation produces one authoritative ledger record lifecycle, not duplicate rows from middleware/provider code;
6. provider usage absence does not remove Vitreum usage;
7. provider usage presence is preserved separately and can be compared with VST;
8. user/tenant/system attribution is explicit;
9. missing initial accounting prevents unmetered provider spend;
10. finalization failure leaves a reconcilable pending record;
11. cache hits and provider cache reads are distinguishable;
12. no domain creates its own usage table/counter;
13. no pricing calculation depends on a provider usage dashboard;
14. no raw user AI content is persisted in the accounting ledger.

## 21. Current framework choices

Use the existing .NET/Microsoft ecosystem rather than introducing a separate gateway product:

- `Microsoft.Extensions.AI` for shared AI abstractions, normalized `UsageDetails`, middleware and exact caches;
- `Microsoft.ML.Tokenizers` + pinned O200k data for VST-v1;
- existing PostgreSQL for `AiUsageLedger`;
- `Microsoft.Extensions.Caching.Postgres` as the preferred `IDistributedCache` backend if implementation verification confirms compatibility;
- existing OpenTelemetry for technical traces;
- Agent Framework consumes the central MEAI path; it does not own accounting.

Do not add 9Router, OmniRouter, LiteLLM or another gateway/router merely to obtain usage/caching features already available at the central Vitreum/.NET boundary.

## 22. Verification scope

Focused tests should cover:

- deterministic VST-v1 counts, including Persian/English/mixed/tool-schema fixtures;
- same canonical text produces stable VST-v1 count across provider routes;
- Cloudflare provider usage normalization;
- provider-with-no-usage fixture still produces internal counts;
- audio duration measurement;
- embedding measurement;
- pending-before-dispatch ordering;
- finalization/reconciliation failure;
- per-user/per-tenant isolation;
- exact embedding cache hit;
- opt-in exact chat cache hit;
- non-cacheable agent/tool/live-state call bypasses cache;
- one invocation/one ledger lifecycle;
- Dashboard aggregation from the single ledger.

Do not create provider-by-provider duplicate test suites for behavior already proven at the shared meter contract.
