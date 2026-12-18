# Owner-Intent Alignment, Policy Reconciliation & Evidence-Based Token Efficiency Audit

Date: 2026-12-18
Repository: `/var/lib/developer/repositories/vitreum`
Branch / HEAD at audit start: `dev` / `5bb3ebc40b480dc3702d67ed3e203cd5312640f7` (`origin/dev` matched)
Audit scope: read-only analysis of the current session's persisted telemetry plus low-risk policy/documentation corrections and this persisted deliverable. No product code, settings, services, credentials, or deployment state were changed.

## Evidence sources and method

- Session ID: `6719ee1d-3927-43f6-ac7e-bd4427c43835`.
- Native persisted transcript: `/var/lib/developer/.claude/projects/-var-lib-developer-repositories-vitreum/6719ee1d-3927-43f6-ac7e-bd4427c43835.jsonl`.
- Audit cutoff: `2026-12-18T20:14:36.844Z` (the owner's audit request timestamp). The transcript grew while this audit ran; all quantitative figures below are filtered to records at or before that cutoff so audit-turn activity is excluded.
- Working analysis artifacts (ephemeral, outside the repository): `/tmp/vitreum_token_audit.py`, `/tmp/vitreum_token_audit.json`, `/tmp/vitreum_token_audit_summary.txt`, `/tmp/vitreum_audit_extra.py`, `/tmp/vitreum_audit_extra.json`.
- Parsing method: stream the JSONL once, deduplicate assistant responses by `requestId` (and inspect content-block duplicates), aggregate provider-reported `message.usage` fields, tool calls/results from `assistant`/user records, `compact_boundary` and `cost-state` events. Within request ID groups there were 0 usage mismatches, so the deduplicated response usage is internally consistent.
- Epistemic labels used throughout:
  - **Measured (provider-reported in persisted responses):** `input_tokens`, `cache_read_input_tokens`, `cache_creation_input_tokens`, `output_tokens`, `thinking_tokens` fields in the persisted assistant records, and local client `cost-state` snapshots.
  - **Derived:** sums, ratios, distributions, phase/turn aggregates, repeated-call counts, durations, and character/byte counts computed from transcript records.
  - **Unavailable / not claimed:** full-session authoritative billing, dollar cost after the last client cost snapshot, provider token counts for calls not persisted in the transcript, exact token counts corresponding to tool-result characters or bytes, and pricing for the custom gateway model.

## Executive summary

- The session accumulated **6,264 deduplicated API responses** (6,262 real + 2 synthetic zero-usage records) across 10 work phases and 95 owner turns. Persisted provider usage totals are **647,865,951 prompt tokens** (`28,022,751` uncached input + `619,843,200` cache-read + `0` reported cache-creation), **4,464,214 output tokens**, and a separately reported **2,833,671 thinking tokens**. The derived cache-hit share is **95.67%**; repeated full-context prompts dominate the token count, while output is a small fraction of prompt volume.
- Context growth produced **111 automatic compactions** (mean pre-compaction 169,083 tokens, mean post-compaction 23,002 tokens, 5,861,971 ms total compaction duration, 16,214,970 cumulative dropped tokens). All 111 occurred automatically near the 200k auto-compact window. No assistant request is persisted inside any compaction duration window, while native cost-state counters exceed persisted usage increasingly with compaction count; hidden compaction/helper provider calls are a strong evidence-based inference, not a proven attribution.
- A complete-session authoritative dollar cost is **not available**. The client `cost-state` is marked `hasUnknownModelCost: true`, uses a custom endpoint/model identifier, and its last snapshot was at line 52665 (approximately 15:56Z) at **$298.8523992** with 87 prior compactions. After that snapshot, 1,043 more persisted requests occurred (4,104,140 input, 107,860,096 cache-read, 936,001 output) plus 24 further compactions whose provider calls are not persisted. Those dollar figures are local client estimates, not authoritative billing, and no extrapolated total is asserted here.
- There were **9,336 unique tool calls**, 229 error results (**2.45%**), 596 duplicate tool signatures beyond first occurrence, 724 extra Read calls beyond the first read of the same path, 23 `schema_missing` errors from calling deferred MCP tools before loading their schemas, and 20 `workspace_path` errors from an early session-root/worktree mismatch. 5,685 Bash calls included 3,124 beginning with `cd` (55%) and 399 containing a `sleep` command.
- CI activity was the largest tool-workflow inefficiency pattern: verified shell-invocation counts show **124 workflow-run dispatches**, **102 `gh run watch` calls**, **267 `gh run view` calls** (114 unique run IDs; 141 extra views beyond the first view of each ID; one run viewed 16 times), **178 `gh run list` calls**, and **399 Bash commands containing `sleep`**. Some diagnostics and CI reruns were legitimate, but repeated polling and repeated views/watches are avoidable workflow waste.
- Persisted large tool outputs are a disk/context-engineering signal, not a token measurement: 276 Bash results were persisted (18,502,209 bytes), 845 results were marked `content_not_in_model_context`, and 76 results were at least 20k characters (11 at least 50k). Character/byte counts are never substituted for billed tokens here.
- Low-risk corrections implemented: reconciled owner-intent/account-authorization policy in existing authoritative documents, removed stale `vitreum_1`-only/three-account allowlist restrictions while preserving security and identity fail-closed rules, corrected the stale browser-runtime rule, and tightened existing harness rules for CI waiting, ToolSearch schema batching, targeted reads, and natural-boundary compaction. No new hooks, skills, MCP servers, settings changes, product changes, or service restarts were made. Detailed benchmark methodology is provided; no speculative percentage savings are claimed.

---

## 1. Complete Session Token Audit

### 1.1 Transcript record counts and counting method

At the analysis snapshot the transcript was 328,351,629 bytes / 66,383 lines (including 2 invalid lines). Record counts by top-level type:

| Record type | Count | Note |
|---|---:|---|
| `api-request` | 6,264 | Request/response records; matches deduplicated usage responses |
| `assistant` | 15,748 | Content-block records; one API response can produce multiple records |
| `api-request-blob` | 2,948 | ~39.4 MB persisted request blobs; not proof of tokens sent to the model |
| `compact_boundary` | 111 | Automatic compaction events |
| `turn_duration` | 148 | Turn timing records |
| `cost-state` | 6 | Only 3 unique token snapshots (others duplicate/unchanged state) |

Counting rules:

1. Filter to the cutoff.
2. Extract provider `message.usage` from unique `requestId` groups; ignore duplicate content-block records for the same response and verify that usage is identical within each group.
3. Exclude `<synthetic>` zero-usage records from real-request claims while retaining them in record counts.
4. Do not treat `cache_read_input_tokens` as context size rather than billed/provider-reported tokens; do not treat chars, bytes, JSONL size, or `api-request-blob` size as tokens.
5. Tool-result character totals and persisted-output byte totals are reported separately as **derived byte/character measurements**, never as provider tokens.

### 1.2 Measured provider-reported usage (persisted responses through cutoff)

| Provider field | Measured total | Notes |
|---|---:|---|
| Unique responses | 6,264 | 6,262 real + 2 synthetic zero-usage |
| `input_tokens` (uncached input) | 28,022,751 | 4.33% of prompt total (derived) |
| `cache_read_input_tokens` | 619,843,200 | 95.67% of prompt total (derived) |
| `cache_creation_input_tokens` | 0 | Provider-reported field; custom endpoint/gateway may not report cache writes separately. Do not infer "no cache writes"; cache reads are large and nonzero. |
| Prompt total | 647,865,951 | Derived: input + cache_read + cache_creation |
| `output_tokens` | 4,464,214 | Provider-reported output field |
| `thinking_tokens` | 2,833,671 | Separately reported provider field; relationship to `output_tokens` (subset vs additional) was not independently established from the transcript schema, so it is not added to output totals here. |
| Output / (prompt + output) | 0.0068 | Derived ratio (~0.68%) |

Other derived volume indicators:

- Cache-hit ratio: **0.9567** (median per request 0.9862; p95 0.9977).
- Uncached input ratio: **0.0433**.
- Zero-cache requests: **39** by the broad audit definition; the nonempty subset was **36 requests** with uncached input sum 3,204,525, output 30,574, and median input 98,064.5. Zero-cache count differs by definition; use the stated definition when citing it.

### 1.3 By model

All real requests routed through the custom endpoint model identifiers below (not mapped to public Anthropic pricing):

| Model string | Requests | Input | Output | Cache read | Thinking | Prompt total |
|---|---:|---:|---:|---:|---:|---:|
| `deepseek/deepseek-v4.1-flash-20261214` | 3,825 | 14,774,680 | 2,752,989 | 380,268,544 | 1,672,404 | 395,043,224 |
| `deepseek/deepseek-v4.1-flash-1214` | 2,437 | 13,248,071 | 1,711,225 | 239,574,656 | 1,161,267 | 252,822,727 |
| `<synthetic>` | 2 | 0 | 0 | 0 | 0 | 0 |

### 1.4 By day (UTC)

| Date | Requests | Prompt total | Output | Thinking | Cache read | Tool calls |
|---|---:|---:|---:|---:|---:|---:|
| 2026-12-16 | 2,019 | 207,806,924 | 1,277,318 | 912,299 | 198,078,848 | 2,669 |
| 2026-12-17 | 2,710 | 277,015,607 | 1,781,735 | 1,051,009 | 265,596,416 | 4,208 |
| 2026-12-18 | 1,535 | 163,043,420 | 1,405,161 | 870,363 | 156,167,936 | 2,459 |

### 1.5 Prompt, output, and thinking distributions (per unique response)

| Measure | Prompt tokens | Output tokens | Thinking tokens |
|---|---:|---:|---:|
| Median | 104,594 | 337.5 | 141 |
| p90 | 153,236 | — | — |
| p95 | 159,602 | 2,668 | 1,919 |
| p99 | 164,923 | — | — |
| Max | 169,380 | 21,614 | 21,324 |

Prompt context was over 100k tokens for **3,366** responses and over 150k for **781** responses. Tool blocks per request: 0 blocks = 224, 1 = 4,462, 2 = 710, 3 = 491, 4 = 217, 5 = 47, 6 = 45, 7 = 27, 8 = 15, 9 = 12, 10 = 5, 11 = 2, plus single outliers at 13, 15, 16, 17, 18, 19, and 21. The distribution shows most API turns carry one tool result, so tool-call loop count—not large parallel batches—is the main round-trip driver.

### 1.6 Phase breakdown

Phase boundaries are derived from the owner/task sequence; the phase labels are analytical groupings, not provider metadata.

| Phase | Short label | Requests | Prompt total | Output | Thinking | Tool calls | Tool errors | Compactions |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| P0 | Initial onboarding | 25 | 2,052,474 | 24,975 | 12,477 | 59 | 0 | 1 |
| P1 | Zernio/priority/planning | 338 | 35,093,107 | 308,290 | 236,704 | 530 | 4 | 7 |
| P2 | DOM projection initial | 1,625 | 167,218,032 | 877,707 | 632,565 | 2,041 | 51 | 20 |
| P3 | File bridge | 31 | 3,443,311 | 66,346 | 30,553 | 39 | 2 | 0 |
| P4 | DOM/mobile/controls | 856 | 89,884,591 | 696,297 | 366,636 | 1,689 | 40 | 21 |
| P5 | Alignment + implementation | 898 | 89,699,816 | 506,217 | 356,966 | 1,206 | 46 | 12 |
| P6 | Native browser settings/debug | 737 | 75,342,107 | 406,858 | 224,616 | 980 | 28 | 11 |
| P7 | Second-login debug | 364 | 37,519,206 | 304,688 | 185,871 | 538 | 13 | 7 |
| P8 | Architecture simplification | 670 | 69,015,096 | 595,411 | 358,572 | 1,151 | 14 | 16 |
| P9 | Retrospective/CI remediation | 565 | 61,173,275 | 570,059 | 359,705 | 878 | 15 | 14 |
| P10 | Git strategy/integration/deploy | 155 | 17,424,936 | 107,366 | 69,006 | 225 | 16 | 2 |

P2, P4, P5, P8, and P9 dominate provider token volume and tool work. P2/P4/P5/P8/P9 together account for most of the 111 compactions and 9,336 tool calls.

### 1.7 Turns and conversation structure

- **95 owner/input turns**; **89** had at least one API request; **6** had zero requests (interruptions or quick exchanges).
- Other prompt kinds: 111 compaction summaries, 31 meta prompts, 62 task notifications.
- Largest owner turns by request count / prompt total:
  - 2026-12-17T15:31:45 “ok proceed”: 566 requests, 57,338,883 prompt, 356,246 output, 264,636 thinking, 869 tool calls, 9 compactions.
  - 2026-12-16T14:23 DOM projection: 530 requests, 55,653,945 prompt, 276,989 output, 625 tool calls, 6 compactions.
  - 2026-12-16T17:57: 502 requests, 51,205,480 prompt, 290,659 output, 651 tool calls, 7 compactions.
  - 2026-12-18T17:59 “HIGH PRIORITY” remediation: 330 requests, 35,699,424 prompt, 313,200 output, 474 tool calls, 7 compactions.
  - 2026-12-16T16:38: 341 requests, 35,495,397 prompt, 206,390 output, 497 tool calls, 4 compactions.
- Long multi-request turns are legitimate deep implementation/debugging work, but they also show why a single growing context across phases accumulated 111 compactions rather than separate focused contexts.

### 1.8 Compaction overhead and hidden-call evidence

| Compaction metric | Measured / derived value |
|---|---:|
| Automatic compactions | 111 (trigger `auto`) |
| Pre-compaction tokens | sum 18,768,195; mean 169,083; median 167,922; p95 178,807; max 184,754 |
| Post-compaction tokens | sum 2,553,225; mean 23,002; median 21,160; p95 38,335; max 47,047 |
| Duration (`durationMs`) | sum 5,861,971 ms (~97.7 min); mean 52.8s; median 45.3s; p90 82.7s; p95 91.7s; p99 230.9s; max 280.8s |
| Final `cumulativeDroppedTokens` | 16,214,970 |
| Spacing between compactions | n=110; median 674.6s; p90 2,295.5s; p95 4,564.8s; max 46,025s |

Important boundaries and inference:

- All 111 compaction records are automatic near the configured 200k auto-compact window (`CLAUDE_CODE_AUTO_COMPACT_WINDOW=200000`). Compaction itself is a large model operation and resets/rebuilds context; official Claude Code documentation states compaction sends a separate request repeating system/tools/history and that the next turn rebuilds a shorter cache.
- **Zero persisted assistant requests** fall inside all 111 compaction duration windows. Meanwhile the native `cost-state` counters exceed transcript-persisted usage by increasing amounts as compaction count grows (for example, at the last snapshot: input +871,675; output +1,048,180; thinking +141,995; cache read +25,683,872; native `webSearchRequests` 63 vs transcript 0). This strongly indicates unpersisted provider calls (likely compaction/summarization/helper calls and/or unreported tool/server features), but the exact attribution is **not proven** by the persisted transcript. Treat hidden call counts/tokens as unavailable, with the discrepancy as evidence of missing telemetry rather than a fabricated token total.
- The 111 compactions compressed 18.77M pre-compaction tokens to 2.55M post-compaction tokens (derived). That does not mean 16.2M tokens were avoided at the provider: the pre-compaction context had already been re-sent on many preceding requests, and compaction calls themselves are not in the persisted usage.

### 1.9 Local `cost-state` snapshots versus persisted usage

`cost-state` is the client's local estimate, not authoritative provider billing. It contains only 3 unique token snapshots; snapshot lines 2883, 21743, and 52665 (last snapshot event at line 52668).

| Snapshot | Compactions before | Local cost USD | Transcript requests | Field | Native snapshot | Persisted pre-snapshot | Native − persisted |
|---|---:|---:|---:|---|---:|---:|---:|
| Line 2883 | 6 | $14.753624 | 217 | Input | 1,065,944 | 1,037,266 | +28,678 |
| | | | | Output | 304,358 | 215,385 | +88,973 |
| | | | | Thinking | 168,808 | 159,589 | +9,219 |
| | | | | Cache read | 22,013,440 | 20,250,624 | +1,762,816 |
| Line 21743 | 35 | $135.853288 | 2,309 | Input | 11,876,039 | 11,452,412 | +423,627 |
| | | | | Output | 2,046,983 | 1,574,318 | +472,665 |
| | | | | Thinking | 1,181,150 | 1,108,217 | +72,933 |
| | | | | Cache read | 235,647,360 | 226,698,880 | +8,948,480 |
| | | | | Web searches | 28 | 0 | +28 |
| Line 52665 | 87 | $298.8523992 | 5,221 | Input | 24,790,286 | 23,918,611 | +871,675 |
| | | | | Output | 4,576,393 | 3,528,213 | +1,048,180 |
| | | | | Thinking | 2,407,940 | 2,265,945 | +141,995 |
| | | | | Cache read | 537,666,976 | 511,983,104 | +25,683,872 |
| | | | | Web searches | 63 | 0 | +63 |

Additional native state at/near the last snapshot: `hasUnknownModelCost: true`; `totalAPIDuration` 27,970,445 ms (~7.77 h); `totalToolDuration` 15,787,068 ms (~4.39 h); `totalDuration` 187,752,768 ms (~52.15 h wall, matching the multi-day session span); lines added 14,471 / removed 4,032.

After the last snapshot through the audit cutoff, the persisted transcript still recorded **1,043 requests**: 4,104,140 input, 107,860,096 cache-read, 936,001 output, 567,726 thinking, plus 24 compactions whose own calls are not persisted. Consequently:

- **Available:** exact persisted-response provider usage through cutoff; derived ratios/distributions; local cost-state snapshots (clearly labeled estimates).
- **Unavailable:** authoritative full-session billing/dollar cost; cost after ~15:56Z; provider tokens for hidden/unpersisted calls; reliable per-model pricing for the custom endpoint; exact tokenization of tool outputs from character/byte counts.

### 1.10 Tool calls, errors, repeated work, and output sizes

Unique tool call accounting through cutoff:

- **9,336 unique tool calls** across 9,427 `tool_use` blocks (91 duplicate content-block records) and 9,428 tool-result blocks; 2 orphan results.
- **229 error results** = 2.45% of unique calls.
- Tool result durations in transcript are recorded as intervals only and can include waiting; rare long gaps (e.g., Bash maximum 315.72 s, 3 commands over 300 s) inflate sums. They are not used as pure tool execution latency.

Top tools by calls (selected):

| Tool | Calls | Errors | Result chars (derived) |
|---|---:|---:|---:|
| Bash | 5,685 | 138 | 24,719,311 |
| Edit | 1,073 | 9 | — |
| Read | 1,027 | 2 | 7,247,816 |
| `mcp__chrome-devtools__evaluate_script` | 509 | 14 | 313,234 |
| `mcp__chrome-devtools__take_screenshot` | 133 | 2 | — |
| Write | 102 | 4 | — |
| `mcp__chrome-devtools__take_snapshot` | 92 | 1 | 251,248 |
| `mcp__chrome-devtools__click` | 76 | 15 | — |
| WebSearch | 67 | 0 | 168,451 |
| ToolSearch | 65 | 0 | — |
| WebFetch | 56 | 4 | 234,557 |
| `mcp__chrome-devtools__press_key` | 51 | 1 | — |
| `mcp__chrome-devtools__navigate_page` | 48 | 0 | — |
| `mcp__chrome-devtools__list_pages` | 32 | 0 | — |
| `mcp__chrome-devtools__wait_for` | 27 | 6 | — |
| `mcp__shrimp__update_task` | 25 | 0 | — |
| `mcp__gitnexus__detect_changes` | 24 | 4 | — |

Error categories (229 total):

| Category | Count | Examples |
|---|---:|---|
| `command_failed` | 85 | Bash command failures |
| `not_found` | 31 | Missing files/targets |
| `other` | 26 | Mixed failures |
| `schema_missing` | 23 | Deferred MCP tool invoked before schema load (chrome click/evaluate/wait_for/snapshot, gitnexus detect_changes/context, etc.) |
| `workspace_path` | 20 | Early LSP workspace mismatch (18 `get_diagnostics`, 1 `get_references`, 1 `get_document_symbols`) |
| `hook_denied` | 11 | PreToolUse Bash guard denials |
| `timeout` | 9 | Timeouts |
| `interactive_timeout` | 9 | Chrome interactive timeouts |
| `edit_no_match` | 6 | Edit old string not found |
| `file_not_read` | 4 | Write before Read |
| `permission_denied` | 3 | Permission failures |
| `schema_validation` | 2 | Schema/validation failures |

By tool family, Bash had 138 errors (85 `command_failed`, 30 `not_found`, 11 `hook_denied`, 5 timeout, 4 other, 3 permission denied); LSP had 20 errors (18 `workspace_path`, 1 `workspace_path` references, 1 `workspace_path` document symbols); Chrome had multiple categories including evaluate errors, click interactive/schema-missing errors, wait_for timeouts/schema errors, and fill interactive timeouts; GitNexus had 5 schema-missing/other errors; Edit/Write had the procedural no-match/read-before-write errors above.

Repeated calls and reads (derived from canonical tool signatures):

- 9,336 calls produced **8,740 unique signatures**; **596 duplicate calls beyond first**; only **1** was a same-request duplicate. Most repeats occurred across different assistant turns.
- **1,027 Read calls** yielded **724 extra reads beyond the first read per path** across **127 paths read more than once**. Some repeat reads are legitimate post-edit verification, but the volume shows repeated full-file retrieval opportunities. Top affected paths by calls / distinct requests:
  - `vitreum_browser_bridge.py`: 112 / 65
  - `vitreum_browser_projection_server.mjs`: 40 / 29
  - `test_vitreum_browser_bridge.py`: 32 / 26
  - `AdvancedCoachingPage.tsx`: 32 / 32
  - `vitreum_browser_projection_chromium.test.mjs`: 31 / 25
  - `vitreum_browser_projection_viewer.ts`: 24 / 24
  - `AdvancedCoachingPage.test.tsx`: 21 / 20
  - `vitreumBrowser.ts`: 16 / 16
  - `.github/workflows/verify.yml`: 15 / 12
  - `VitreumBrowserController.cs`: 15 / 15
  - `AdvancedCoachingCoordinator.tsx`: 15 / 13
  - onboarding memory: 13 / 13
- Exact repeated tool signatures included Chrome `list_pages` (signature repeated up to 32 times), repeated `take_snapshot`/`take_screenshot` signatures in the 12–23 range, and repeated Read signatures. Chrome snapshot/screenshot repeats may be legitimate visual/debug checks; they are flagged for benchmark classification rather than assumed waste.

Persisted and large outputs:

- `persisted_outputs`: **276** (all Bash in the deep pass), `persisted_output_bytes` **18,502,209**; `content_not_in_model_context` **845** results.
- Tool results ≥20k characters: **76**; ≥50k characters: **11**.
- Current filesystem snapshot under the session `tool-results` directory: 382 files / 35,457,492 bytes (296 txt / 23,076,525 bytes; 86 images / 12,380,967 bytes). This directory includes post-cutoff/audit artifacts and is not a cutoff baseline; it is disk telemetry, not provider token usage.
- Settings already cap output: `BASH_MAX_OUTPUT_LENGTH=20000`, `MAX_MCP_OUTPUT_TOKENS=12000`, `CLAUDE_CODE_FILE_READ_MAX_OUTPUT_TOKENS=20000`. Persisted output files were not directly sent to the model where marked `contentNotInModelContext`; therefore do not count their bytes as billed tokens.

### 1.11 Bash, working-directory, and CI workflow measurements

Bash totals and patterns (all derived from shell commands; overlapping categories are not additive):

- **5,685 Bash calls**; background flag true 78, false 5,607.
- First token `cd`: **3,124 (55%)**. This reflects implementation work in `/var/lib/developer/repositories/vitreum-task-p1-04-6` while the session was rooted in canonical `/var/lib/developer/repositories/vitreum`; it also correlates with the 20 LSP `workspace_path` errors.
- **399 Bash commands contained `sleep N`**; 153 were standalone `sleep` commands; 162 contained other `gh` commands; 82 embedded elsewhere; 2 accompanied `gh run watch`. Common durations: 2s ×84, 3s ×68, 1s ×54, 5s ×45, 4s ×32, 8s ×18, 45s ×16, 6s ×14, 60s ×11. Sleep was often used around CI/process polling.
- Common commands (first token / pattern): `python3` 206, `sed` 203, `grep` 191, `sleep` 153, `echo` 125, `ls` 114, `gh` 109, `node` 95, `git` 94. Git subpatterns: status 219, log 186, diff 205, rev-parse 94, show 120, search CLI 635, commit 122, push 132, merge 12 (these are pattern counts, not mutually exclusive).

**CI measurement caveat:** earlier naive substring counts inflated pipeline activity because compound shell commands and quoted search terms contained `gh run ...` or `sleep`. The audit re-parsed actual shell command segments. Corrected invocation counts:

| Operation | Verified count | Detail |
|---|---:|---|
| `gh workflow run` / dispatch-or-rerun | 124 | 120 calls contained the substring; some calls dispatched multiple scopes |
| `gh run watch` | 102 | 75 background-flagged |
| `gh run view` | 267 | 255 with numeric run IDs; 114 unique run IDs; 72 IDs viewed more than once; 141 extra views beyond first; max 16 views of one run |
| `gh run list` | 178 | — |
| `gh run download` | 29 | — |
| `gh run cancel` | 9 | — |
| Bash with `sleep` | 399 | 153 standalone; 2 accompanied watch |

Per-phase dispatch/watch counts among phases with activity:

| Phase | Workflow-run dispatches | `gh run watch` |
|---|---:|---:|
| P1 | 9 | 10 |
| P2 | 25 | 16 |
| P4 | 24 | 11 |
| P5 | 16 | 14 |
| P6 | 6 | 6 |
| P7 | 5 | 5 |
| P8 | 22 | 21 |
| P9 | 17 | 16 |
| P10 | 0 | 3 |

The corrected tool output character totals for CI commands are approximate because compound classifiers overlap: `run_view` ~876k chars, `workflow_run` ~159k, `run_list` ~107k, watch ~69k. They are not token counts. The prior retrospective's 13 failing CI runs in a 26-minute subset is historical context, not a full-session failure count; no exact full-session CI failure count was derived.

### 1.12 Deferred tool-search timing

- ToolSearch calls: **65** total. Phase distribution: P1 4, P2 34, P3 1, P4 13, P5 3, P6 1, P7 1, P8 2, P9 4, P10 2.
- Queries were mostly `select:` batches for chrome-devtools/Shrimp/WebSearch schemas.
- Correct bisected timing after the most recent compaction: median 255s; 8 within ≤5s, 14 within ≤60s, 33 within ≤300s, and only 7 within 3 assistant requests after compaction. The earlier "56 within 20m" statistic was misleading because compactions occurred frequently enough that most timestamps fall within 20 minutes of some compaction; do not use it to claim compaction causes all ToolSearch calls.
- There were **23 `schema_missing` errors**, including 19 occurrences of the exact schema-missing phrase, across Chrome click/evaluate/wait_for/take_snapshot and GitNexus detect_changes/context. These are avoidable attempts to invoke deferred tools before loading their schemas; 4 occurred within 60s of a compaction. Deferred Tool Search itself is a normal, documented context-saving mechanism; the waste is in unbatched schema loading and invalid calls, not in ToolSearch's existence.

---

## 2. Waste Attribution Report

No exact dollar or token savings are claimed without a controlled benchmark. The table separates measured frequency/volume from qualitative impact and confidence. Priority uses avoidable-cost × frequency × confidence × feasibility, with correctness constraints preserved.

| ID | Waste pattern | Evidence (measured/derived) | Root cause | Preventability | Correction and trade-off | Confidence / priority |
|---|---|---|---|---|---|---|
| W1 | CI polling and repeated run inspection | 102 watches, 267 run views (141 extra views; 72 repeated run IDs; max 16 views/run), 178 run lists, 124 workflow dispatches, 399 commands containing `sleep`. Some dispatches/views were legitimate debugging. | Iterative CI remediation plus multiple polling mechanisms; policy asked for one background watch but the workflow used repeated views/lists/sleep and multiple waits. | High for repeated views/lists/sleep/duplicate watches; medium for dispatch count because real failures required fixes. | Enforce one background `gh run watch <id> --exit-status` per run, wait for completion, inspect bounded failure summary once; do not combine with sleep or repeated `gh run view/list`. Trade-off: must still collect enough failure evidence and cannot cancel/skip legitimate fixes. | High confidence on frequency; high priority. Exact model-token savings depend on round-trips and cache/prefix reuse; benchmark required. |
| W2 | Long-lived context and compaction churn | 111 auto compactions; mean pre 169,083 tokens; ~97.7 min compaction duration; 16.2M dropped tokens; hidden native-vs-transcript gaps grow with compaction count; prompt median 104,594 tokens. | One continuous session carried 10 phases and 95 owner turns across a ~52 h wall span; unrelated tasks accumulated until auto-compaction repeatedly fired. | Medium-high; some compaction is necessary within a long task, but carrying unrelated phases without natural-boundary focused compaction/checkpoint is avoidable process sprawl. | Update checkpoint and use focused compaction at natural task boundaries; keep only current task context. Trade-off: aggressive clearing can lose details and cause re-reads/errors; do not lower window blindly. | High confidence on cost driver; medium on achievable reduction; top priority for benchmarked context policy. |
| W3 | Oversized tool results and persisted output bloat | 276 persisted Bash outputs / 18,502,209 bytes; 845 `content_not_in_model_context`; 76 results ≥20k chars, 11 ≥50k; Bash 24.7M result chars, Read 7.25M chars. | Broad inspection commands, large logs/JSON, and full-file reads; caps already limit what reaches context, while persisted files consume disk and sometimes require re-reading. | Medium; persisted content marked not-in-context was not billed directly; oversized in-context results and rereads are avoidable. | Use bounded pipelines (`head`/`tail`/`rg`/`jq`), targeted ranges, and summarize saved diagnostics; keep existing caps. Trade-off: over-truncation can hide the failing assertion; preserve key failure lines. | Medium confidence on token impact because chars ≠ tokens; medium priority. |
| W4 | Workspace/worktree mismatch and shell `cd` overhead | 3,124/5,685 Bash calls began with `cd` (55%); 20 `workspace_path` errors; LSP `get_diagnostics` 18/18 failed in the mismatched workspace. | Session rooted in canonical repo while implementation happened in a separate worktree; path-scoped LSP and write/read flows had to compensate with shell `cd`. | High; direct-to-dev now uses one canonical checkout, so rooting the session correctly avoids this class. | Root session in the assigned workspace/canonical checkout before code work; validate cwd and LSP availability once; use one bounded fallback only if tool fails. Trade-off: none for canonical single-checkout flow. | High confidence; high priority (fixes hard errors and enables semantic tools). |
| W5 | Deferred MCP schema misses | 23 `schema_missing` errors; 65 ToolSearch calls; 4 schema misses within 60s of compaction. | Tools are deferred by default; model invoked Chrome/GitNexus tools before loading schemas in a batch. | High; one `ToolSearch` `select:` batch loads all needed schemas before first use. | Add batching rule (implemented); don't disable deferred loading or over-fetch unrelated schemas. Trade-off: one extra small ToolSearch request vs avoiding repeated failed calls. | High confidence; moderate-high priority; small absolute count, easy fix. |
| W6 | Repeated reads/calls | 596 duplicate signatures beyond first; 1,027 Read calls with 724 repeat extras across 127 paths; top files read up to 112 times; Chrome `list_pages` repeated up to 32 times. | Full-file/whole-context re-inspection, iterative debugging, and unavailable semantic workspace/LSP forced manual retrieval. Some repeats were legitimate post-edit verification. | Medium; impossible to eliminate all verification reads, but repeated unchanged full-file reads are avoidable. | Prefer targeted Read ranges, LSP symbols/diagnostics, and GitNexus context once workspace rooted; track unchanged-read duplicates in benchmark. Trade-off: missing surrounding context can cause wrong edits; preserve necessary verification. | Medium confidence on avoidable share; medium priority. |
| W7 | Procedural failures and hook-denied commands | 229 tool errors (2.45%): 85 Bash command_failed, 31 not_found, 11 hook_denied, 9 timeout, 9 interactive_timeout, 6 edit_no_match, 4 file_not_read, plus schema/workspace misses above. | Mix of legitimate exploratory failures/debugging, malformed commands, attempts to edit via shell despite policy, and missing Read-before-Edit/Write. | Mixed; debugging failures are legitimate; hook denials and procedural edit/read errors are avoidable. | Keep existing guard hook; reinforce Read-before-Edit/Write, no inline shell edits, verify target paths, and use native actionability; classify errors in benchmarks rather than assuming all are waste. Trade-off: do not weaken guard or suppress useful failure diagnostics. | High confidence on counts; low-medium avoidable share; lower priority than W1/W2/W4. |
| W8 | High output/thinking and effort level | Output 4,464,214; thinking 2,833,671; output p95 2,668; max 21,614; session configured `effortLevel: high`. | Complex architecture/debug work naturally produces large reasoning/output; no evidence effort is globally excessive. | Unknown; some high effort is correctness-critical. | Conditional benchmark of effort level/model on routine tasks only; do not reduce reasoning for complex correctness work or claim savings without accuracy checks. | Low confidence on waste; conditional/low priority. |
| W9 | Compaction-hidden provider calls | Zero persisted requests in 111 compaction windows; native-vs-transcript gaps grow with compaction count (+871,675 input/+1,048,180 output/+25,683,872 cache-read by snapshot); native webSearch 63 vs transcript 0. | Likely unpersisted compaction/helper calls and/or unreported server tool features; exact cause not proven. | Medium for reducing compaction frequency via W2; cannot remove necessary compaction. | Track native-vs-transcript delta where cost-state is available; reduce unnecessary compaction via task-boundary context discipline. Do not invent hidden token totals. | High confidence on discrepancy; medium attribution confidence; monitor after W2 benchmark. |

### Data-quality pitfalls explicitly excluded from waste claims

- Duplicate assistant content-block records inflate naive JSON/usage sums; community reports (e.g., GitHub issue #94177) describe duplicate JSONL lines overstating sums unless deduped. This audit deduplicated by `requestId` and verified 0 usage mismatches; naive transcript sums must not be used.
- `api-request-blob` (~39.4 MB) and persisted tool-result files are disk/context artifacts; `contentNotInModelContext` outputs were not directly sent to the model. Bytes/chars are not provider tokens.
- Tool-result duration gaps include waiting and occasional long commands; sums are not pure execution time.
- CI command substring counts overstate invocations; only the shell-segment-parsed counts above are used.
- The custom endpoint/model may not report prompt-cache writes (`cache_creation=0`) or all server-side helpers; absence of a field is not proof of zero cost.

---

## 3. Root-Cause Analysis

### 3.1 Session-level causal chain

The dominant measured cost driver is **repeated full-context prompting over a very long session**, not a single runaway tool output. The causal chain is:

1. **Single continuous session spanning multiple large work phases** (10 phases, 95 owner turns, ~52 h wall duration, ~32 h active transcript span) accumulated implementation, debugging, CI, browser, and documentation context in one conversation.
2. **Each API request re-sent the growing conversation prefix**, yielding 647.9M prompt tokens across 6,264 responses. Prompt caching served **95.67%** of those prompt tokens as cache reads; uncached input was 28.0M and output 4.46M (plus 2.83M reported thinking). Thus caching materially mitigated repeated prompt cost, but cannot reduce the underlying context growth or compaction overhead.
3. **Auto-compaction fired 111 times near the 200k window**, each time spending model work to summarize and rebuilding a shorter context. Native counters suggest unpersisted helper/compaction calls; the persisted transcript only exposes the visible summary events.
4. **Long contexts and broad tasks produced high tool round-trips** (9,336 unique calls, mostly one-tool-per-request), repeated reads of large files, and repeated full-file/excerpt retrieval. Some repetition was legitimate post-edit verification and browser debugging; the measured rates show room for targeted retrieval and semantic tools.
5. **Early workspace mismatch** (rooted in canonical repo while editing a separate worktree) created 3,124 shell `cd` prefixes and 20 LSP workspace errors, blocking the intended semantic-tool path and increasing fallback retrieval. Direct-to-dev's single canonical checkout addresses the structural cause for future work.
6. **CI remediation became a tool loop** with 102 watches, 267 views, 178 lists, and 399 sleep-containing commands. The underlying fixes were often legitimate, but repeated poll/list/view calls added avoidable model turns and cache-context re-sends. The existing "one background watch" rule was not consistently followed; repeated polling and sleep also competed with native background/notification waiting.
7. **Deferred MCP schema loading was used normally** (65 ToolSearch calls), but 23 calls attempted deferred tools before schema loading. This is a small, deterministic process gap fixable by one batched `select:` call.
8. **Output/context safeguards already existed**: `BASH_MAX_OUTPUT_LENGTH=20000`, `MAX_MCP_OUTPUT_TOKENS=12000`, file-read token cap 20000, persisted-output spillover. Large result bytes mainly affected disk and retrieval behavior; we do not attribute them to billed tokens. Remaining opportunity is bounded command output and avoiding re-reading spilled logs.

### 3.2 Counterfactuals and verification boundaries

- **Counterfactual for caching:** without prefix cache reads, 619.8M cache-read tokens would have been charged as uncached input; caching is highly effective here and should not be disabled. However cache reads still appear in provider usage, so reducing context size remains the main lever.
- **Counterfactual for compaction:** a lower compaction count at natural task boundaries would reduce summary calls and cache rebuilds, but could increase re-retrieval or errors if context is lost. This must be validated with equal-complexity paired tasks, not assumed.
- **Counterfactual for workspace:** rooting in the canonical `dev` checkout would have eliminated the worktree path mismatch and likely enabled functional LSP diagnostics; direct-to-dev now removes the cause for future work.
- **Counterfactual for CI waiting:** one background `gh run watch --exit-status` plus one bounded failure summary would replace repeated view/list/sleep turns while preserving all required evidence and fixes. Legitimate CI dispatches after real fixes remain necessary.
- **Unproven attribution:** exact tokens consumed by hidden compaction/helper calls are not in the persisted transcript; native-vs-transcript gaps are measured, but cause attribution (compaction summarizer vs other server-side helpers) requires provider-side telemetry not available here. Do not report invented hidden totals or extrapolated session cost.

### 3.3 Policy inconsistency root cause

The account-authorization conflict was a documentation-state problem, not a product or runtime failure:

- The owner's current explicit authorization covers owner-provided accounts, credentials, and resources for intended development/testing/verification and explicitly rejects arbitrary restriction to an outdated allowlist.
- Historical documents encoded a 2026-12-05 three-account fixture list and P1-02.11 `vitreum_1`-only allocation as if universally current, including `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`, `VITREUM_PROJECT_WORKING_RULES.md` §10, `HANDOFF_CURRENT.md` §8.1, `HOOKMYAPP_SURFACE_GAPS.md`, and a historical line in `VITREUM_PROJECT_REFERENCE.md`'s change log.
- `VITREUM_PROJECT_WORKING_RULES.md` also still called Developer Browser "the only current browser runtime" despite the established Dedicated Vitreum Browser/DOMBrowserView product architecture.
- The root cause is missing current-authority labeling/supersession at the points where old snapshots were being read as live policy. The correction updates the existing authoritative documents, keeps historical evidence labeled as historical, preserves credential secrecy/fail-closed/no-write/human-challenge boundaries, and adds no parallel policy hierarchy.

---

## 4. Harness Optimization Assessment

### 4.1 Official/current guidance reviewed and applicability

Research was bounded to official Anthropic/Claude Code documentation and a small set of credible community reports, fetched 2026-12-18. Sources are listed at the end.

| Guidance area | What current documentation says (summary) | Fit to this environment | Action |
|---|---|---|---|
| Cost / usage reporting | Claude Code `/usage` Session block computes local dollar estimates from token counts/list pricing; it is not authoritative billing and depends on model pricing configuration; custom/gateway/unknown costs are caveated. | This session uses a custom endpoint and `hasUnknownModelCost: true`; local cost-state stops ~15:56Z. | Use provider-reported token fields for audit; report local cost-state as estimate only; never extrapolate unsupported pricing. |
| Prompt caching | Cache reads are a fraction of base price; caching matches exact prefix order tools→system→messages; compaction sends separate request and rebuilds shorter cache; model/effort/MCP/plugin/compaction changes invalidate prefixes. | Provider reports 619.8M cache-read tokens (95.67%) and 0 cache-creation; actual gateway caching semantics are custom. | Do not disable caching; reduce context/compaction churn; do not claim cache-write savings without gateway telemetry. |
| Context management / compaction | Long context exhausts attention budget; compaction is useful but expensive; keep context high-signal; `/clear` between unrelated tasks is free; per-project custom compaction instructions possible; auto-compaction reattaches root rules/auto memory and selected recent skills. | 111 auto compactions at ~169k pre-tokens; one continuous session across phases. | Add natural-boundary checkpoint/focused compaction rule; preserve root rules and checkpoint; benchmark before changing window or adding compaction instructions. |
| MCP / Tool Search | Tool search defers MCP tool definitions until needed; only names/instructions load at session start; `select:` loads schemas; official docs recommend deferring MCP tools and using efficient CLI tools where appropriate. | 65 ToolSearch calls were mostly batched; 23 schema-missing errors came from unloaded deferred calls. | Keep deferred loading; batch-load schemas before first use (implemented rule); do not add/remove MCP servers merely for savings without benchmark. |
| Hooks | PreToolUse hooks can deterministically block commands; `onFailure:block` handles missing/crash/timeout; hooks add process overhead and must be narrow. | Existing guard-bash hook enforces no local verification and had 11 denials; hook is valid deterministic policy. | Keep guard; do not add broad polling/sleep hooks without benchmark; tighten instructions first. |
| Subagents | Subagents have separate context/cache and return summaries; useful for verbose isolation; non-fork agents re-gather context; costs count toward usage; avoid unnecessary swarms. | Owner explicitly forbids expensive subagent swarms; this audit stayed main-agent only. | Use selectively only for genuinely isolated verbose retrieval if future benchmark justifies; not for routine checks. |
| Skills | Progressive disclosure keeps descriptions in context and loads body on use; skills can hold detailed procedures; avoid bloat and redundant skills; compaction reattaches recent skills capped. | Root CLAUDE is short; detailed rules are path-scoped; adding skills now would add context/harness surface without demonstrated need. | Do not add new skills or policy files; keep instructions concise in existing docs. |
| Structured outputs | JSON-schema output/strict tools reduce retries for machine-consumed formats when supported. | Only 2 schema_validation errors; output format is not a demonstrated primary failure. | Not justified as a primary fix; revisit only if benchmark shows repeated schema/format failures. |
| Background commands / waiting | Background Bash supports `run_in_background`; native Monitor/background notifications exist; official guidance warns against polling loops and sleeps where native completion/notification exists. | 102 watches (75 background), 267 views, 178 lists, 399 sleep-containing commands. | Enforce one background watch and one bounded summary; no polling/sleep loops (implemented rule); benchmark compliance. |
| Tool output limits | Bounded output/filter hooks/skills can preprocess verbose commands; persisted output spillover keeps large outputs out of context where marked `contentNotInModelContext`. | Existing caps (`BASH_MAX_OUTPUT_LENGTH=20000`, MCP 12000, file read 20000 tokens) are already active; 18.5 MB persisted Bash output. | Keep caps; prefer `rg`/`head`/`tail`/`jq` bounded pipelines and targeted reads; consider narrow preprocessor only if benchmark shows repeated oversized in-context results. |
| GitNexus / LSP | Semantic indexing and LSP reduce broad search/read; workspace-rooted tools require correct cwd/workspace; schema loading applies to MCP tools. | LSP failed 18/18 `get_diagnostics` in early worktree mismatch; GitNexus had 5 errors; direct-to-dev fixes root cause. | Keep tool protocol; root correctly; batch schema loads; use targeted `impact`/`context`/`detect_changes` and LSP diagnostics once per coherent edit. |
| Verification economy | Hosted CI owns build/test; smallest invalidated gate; evidence bundle before dispatch; avoid reruns and sleeps; native Playwright actionability. | Policy already present; session still had heavy CI polling and dispatches. | Strengthen existing rules, track CI iterations/waits in benchmark; no local verification or weakened tests. |

### 4.2 Harness decision summary

- **Keep unchanged:** existing guard-bash hook, hosted CI gates, path-scoped rules, root CLAUDE brevity, deferred MCP Tool Search, existing output caps, shared persistent Chrome policy, Playwright native checks, no-legacy/no-raster/native-first constraints.
- **Corrected now (low risk, docs-only):** owner-intent/account authorization reconciliation; stale browser runtime statement; CI no-polling/no-sleep rule; ToolSearch batch `select:` guidance; targeted read/semantic lookup guidance; natural-boundary checkpoint/focused compaction guidance; reference link to this audit.
- **Potential future changes only after controlled benchmark:** narrower output-filter hooks/skills, compaction instructions/window tuning, effort/model selection for routine tasks, additional deterministic polling guard, subagent use for isolated verbose work. None added now because evidence does not justify new harness surface or risk to correctness/active session.

---

## 5. Prioritized Remediation Plan

Priority order reflects measured cost/frequency/confidence/feasibility and preserving product correctness.

### 5.1 Immediate low-risk corrections implemented

| Priority | Correction | Files / mechanism | Why / expected impact | Risk / validation |
|---|---|---|---|---|
| 1 | Reconcile owner-intent and testing authorization; remove exclusive allowlist/stale `vitreum_1`-only restrictions; preserve credential secrecy and fail-closed identity/no-write rules | `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`, `VITREUM_PROJECT_WORKING_RULES.md`, `HANDOFF_CURRENT.md` historical label, `HOOKMYAPP_SURFACE_GAPS.md`, `VITREUM_PROJECT_REFERENCE.md` 1.1.13, `CLAUDE.md`, `.claude/rules/workflow.md` | Removes contradiction between owner authorization and docs; prevents future arbitrary testing restrictions | Low risk; docs only; static diff review and authority cross-references |
| 2 | Correct stale Developer Browser runtime statement | `VITREUM_PROJECT_WORKING_RULES.md` §7 | Aligns working rules with Dedicated Vitreum Browser/DOMBrowserView product rules | Low; docs-only |
| 3 | Reinforce one background CI watch, no polling/repeated views/lists/sleeps | `CLAUDE.md`, `.claude/rules/testing-ci.md`, `.claude/rules/workflow.md` | Targets W1 highest-frequency avoidable workflow pattern without altering CI behavior | Low; docs-only; benchmark should track compliance |
| 4 | Batch deferred MCP schema loading with `ToolSearch select:` before first use / after compaction | `CLAUDE.md`, `.claude/rules/workflow.md` | Targets 23 schema-missing calls; keeps deferred Tool Search context benefit | Low; docs-only |
| 5 | Prefer targeted reads, LSP/GitNexus semantic lookup, no unchanged re-reads | `CLAUDE.md` | Targets 724 repeat Read extras and 127 repeated paths; enables semantic tooling after workspace fix | Low; docs-only; never weaken verification |
| 6 | Checkpoint + focused compaction at natural task boundaries | `CLAUDE.md`, `.claude/rules/workflow.md` | Targets W2/W9 by reducing unrelated-phase context accumulation without changing settings or services | Low; docs-only; correctness validated later by benchmark |
| 7 | Persist this audit and update checkpoint/reference link | `.claude/references/2026-12-18-owner-intent-policy-and-token-audit.md`, `CLAUDE.md`, auto-memory checkpoint | Makes findings/deliverables discoverable and reproducible | Docs-only; no product/service changes |

### 5.2 Controlled benchmarking candidates (do not deploy as global policy yet)

| Candidate | Trigger evidence | Experiment | Success criteria (equal quality) | Guardrails / trade-offs |
|---|---|---|---|---|
| B1 CI wait/polling behavior | W1 counts | Paired equal-complexity CI failure tasks; baseline current habits vs one background watch + bounded summary; measure tool calls, views/lists, wait commands, provider tokens, CI latency/fix correctness | Fewer redundant views/lists/sleeps and fewer model round-trips; same exact-SHA evidence and successful fix | Must not skip failure diagnosis or legitimate dispatches; keep one watch per run. |
| B2 Natural-boundary compaction | W2/W9 | Paired tasks continued from checkpoint vs single long context across two unrelated phases; compare compactions, prompt tokens, cache reads, errors, re-reads, task accuracy | Lower compaction/hidden-call exposure and prompt volume without lower completion/regression quality | Do not lower auto-compact window globally or discard necessary context; test handoff completeness. |
| B3 Schema-batched tool use | W5 | Same browser/GitNexus inspection task with explicit one-call ToolSearch batch vs lazy loads | Zero schema_missing errors; fewer failed calls; equal verification coverage | Do not load all possible MCP schemas; only select needed tools. |
| B4 Targeted/semantic reads | W4/W6 | Same code comprehension/edit task using LSP/GitNexus + targeted ranges vs broad full-file reads | Fewer duplicate reads and prompt/tool-result size with equal edit correctness | Verify tests/static checks and avoid missing context; no weakened assertions. |
| B5 Effort/model tuning | W8 | Routine bounded tasks under high vs lower effort (where available) with strict accuracy rubric | No quality regression and measurable output/thinking/latency reduction if present | Keep high effort for complex architecture/debugging; do not apply blanket downgrade. |
| B6 Narrow output filter hook/skill | W3 | Compare bounded-command instructions vs a narrow preprocessor hook on large-log tasks | Reduced in-context oversized results/re-reads with preserved failure lines | Hook must not drop diagnostics or secrets; avoid adding harness surface if docs suffice. |

### 5.3 Conditional or explicitly unnecessary optimizations

- **Do not** add a new hook just to block `sleep`/`gh` calls now: existing policy plus benchmark B1 should first prove compliance gap and false-positive cost; a broad hook risks blocking legitimate process waits or CI commands.
- **Do not** add a new skill or parallel policy hierarchy: current root/rules are concise; this audit lives in existing `.claude/references/` and links from existing authority docs.
- **Do not** change `CLAUDE_CODE_AUTO_COMPACT_WINDOW`, model/provider, effort level, MCP server list, or output caps without controlled evidence; these affect correctness/cache behavior and active development stability.
- **Do not** use subagent swarms or replay the full session; owner explicitly limits cost and the benchmark methodology below uses small paired tasks.
- **Do not** use structured outputs as a token fix: only 2 schema-validation errors; revisit only if a benchmark shows repeated output-contract failures.

---

## 6. Implemented Low-Risk Corrections

All implemented changes are documentation/policy only. No product code, configuration, settings, credentials, hooks, services, or deployment artifacts were modified.

1. **`INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`**
   - Updated status/date to 2026-12-18.
   - §1 now states owner authorization covers owner-provided accounts/test credentials/resources for intended development/testing/verification; known QA fixtures remain listed as known fixtures, not an exclusive allowlist; authoritative expected identity comes from the official binding; no Instagram writes without separate authorization; third-party/platform/challenge constraints remain.
   - §2 clarifies additional owner-authorized accounts use existing credential/authorization sources and never duplicate secret values.
   - §4 replaces the stale P1-02.11 `vitreum_1`-only allocation with account-selection/identity/route-ambiguity rules and explicitly labels old allocation/exit-IP evidence historical.
   - §5 applies live preconditions to any authorized account and preserves Dedicated Vitreum Browser, profile, route-scoping, expected-identity fail-closed, and no-write rules.

2. **`VITREUM_PROJECT_WORKING_RULES.md`**
   - Updated date to 2026-12-18.
   - §7 corrected the stale "Developer Browser is the only current browser runtime" rule to establish Dedicated Vitreum Browser as the product runtime and Developer Browser as operator tooling only.
   - §10 reframed the three known QA credentials as known fixtures, explicitly not an exclusive allowlist; added owner-authorization scope, official-binding expected identity, fail-closed verification, and credential non-disclosure/no-duplication rules.

3. **`HANDOFF_CURRENT.md`**
   - Marked §8.1 (three-account list / `vitreum_1`-only historical allocation and old proxy-route authority) as historical 2026-12-05 evidence with current authority pointing to `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`; preserved historical evidence otherwise.

4. **`HOOKMYAPP_SURFACE_GAPS.md`**
   - Corrected the old "only `vitreum_1` and `vitreum_2` current for new tests" header to owner-authorization/current-inventory authority.

5. **`VITREUM_PROJECT_REFERENCE.md`**
   - Added change-log entry `1.1.13 — 2026-12-18` documenting owner-intent precedence, explicit testing authorization, supersession of the restrictive account allocation, credential/identity safety preservation, and the audit reference path.

6. **`CLAUDE.md`**
   - Added owner-intent/authorization authority and identity/credential-safety bullet.
   - Strengthened CI waiting rule: no repeated `gh run view`/`list` or shell `sleep` polling while a wait is active.
   - Strengthened continuity/tools: batch deferred MCP schemas with one ToolSearch `select:` call, prefer targeted reads/semantic lookups, checkpoint + focused compaction at natural task boundaries; linked this audit reference alongside the existing retrospective.

7. **`.claude/rules/workflow.md` and `.claude/rules/testing-ci.md`**
   - Added owner-intent/testing-authorization rule, batched ToolSearch rule, no-polling/no-sleep CI rule, targeted-read/semantic guidance, and natural-boundary checkpoint/compaction guidance.
   - `testing-ci.md` now explicitly forbids repeated `gh run view`/`list`, shell `sleep` loops, and starting a second wait for the same run.

8. **Created this deliverable** at `.claude/references/2026-12-18-owner-intent-policy-and-token-audit.md`, containing deliverables (1)–(9) in the existing `.claude/references/` documentation structure, linked from `CLAUDE.md` and `VITREUM_PROJECT_REFERENCE.md` 1.1.13.

9. **Updated checkpoint** (see §9 and authoritative auto-memory checkpoint). Repository `.developer/` pre-existing dirty files were preserved untouched; no credentials were printed or committed.

Validation performed: static `git diff --check`, review of staged/intended diff, link/path existence checks for referenced documents, and confirmation that only markdown/doc files were changed. No local build/test/run/package commands were executed; hosted CI was not triggered because the changes are markdown-only under workflow `paths-ignore`.

---

## 7. Benchmark and Monitoring Methodology

### 7.1 Objectives and equality constraints

The benchmark must prove that a harness change improves efficiency **without reducing correctness, verification completeness, safety, or recovery quality**. It must not reward shorter answers, fewer checks, skipped failure evidence, or weaker assertions.

- **Equal-complexity requirement:** every paired task uses the same frozen commit/fixtures, same starting repository state, same acceptance rubric, same tool availability, same model/provider/effort/settings (except the single variable under test), and comparable context starting point.
- **Paired design:** baseline (`A`) and treatment (`B`) run on equivalent tasks; alternate order to reduce order/cache bias where feasible. Use small, bounded tasks; do not replay the full historic session or run expensive subagent swarms.
- **Safe scope:** use read-only or static configuration/doc tasks, hosted CI evidence tasks, and harmless browser/live checks allowed by product rules; never perform Instagram writes, CAPTCHA/challenge bypass, credential exposure, or production disruption; shared persistent Chrome rules apply.
- **Metric integrity:** use provider-reported usage from native JSONL deduplicated by `requestId`; label derived metrics; do not treat chars/bytes/context size as billed tokens; do not assume pricing for custom models.

### 7.2 Representative lightweight task suite

Derive tasks from actual session failure patterns, with a small fixed suite:

| Task class | Example bounded task | Why representative | Primary metrics |
|---|---|---|---|
| Policy/authority lookup | Reconcile a stale testing-account sentence with current owner authorization and produce a minimal doc patch | Matches policy reconciliation work; small context; checks instruction discoverability | Tool calls, Read repeats, completion accuracy, policy compliance |
| Targeted code comprehension/edit | Inspect one named controller/service symbol and make one small owner-appropriate change validated by static check/hosted scoped test | Matches worktree/LSP/read repetition pattern | LSP/GitNexus use, schema_missing, duplicate reads, prompt/output tokens, regression result |
| CI failure diagnosis | Given a real failing hosted run, collect bounded evidence bundle, identify root cause, prepare one coherent fix; use one background watch | Matches 124 dispatches / 102 watches / 267 views pattern | Dispatch count, views per run, wait/sleep calls, CI iterations, token usage, diagnosis accuracy |
| Browser/projection verification | Run a harmless read-only UI/state check using shared persistent Chrome and native checks (no Instagram writes) | Matches browser tooling and real user-flow verification | Tool calls, errors, duplicate screenshots/snapshots where avoidable, acceptance completeness |
| Compaction/handoff boundary | Continue a task from an explicit checkpoint after a natural phase boundary and verify preserved constraints | Matches 111 compactions / long session pattern | Compaction count, prompt/cache tokens, re-reads, constraint recall, task accuracy |

### 7.3 Instrumentation and formulas

Collect from each run:

1. **Provider tokens (measured, deduped by `requestId`):**
   - `input = Σ input_tokens`
   - `cache_read = Σ cache_read_input_tokens`
   - `cache_creation = Σ cache_creation_input_tokens` (report unavailable/zero-report caveat for custom gateway)
   - `prompt = input + cache_read + cache_creation`
   - `output = Σ output_tokens`
   - `thinking = Σ thinking_tokens` (report separately)
   - `cache_hit_ratio = cache_read / prompt`
   - `output_ratio = output / (prompt + output)`
   - Cost only if an authoritative provider billing export or contractually correct price schedule is available; otherwise record "unavailable" and use token counts, not invented dollars.

2. **Tool behavior (derived from transcript records):**
   - total unique tool calls, calls per task, error count/rate by category (`schema_missing`, `workspace_path`, `hook_denied`, `edit_no_match`, etc.);
   - repeated exact signatures beyond first; repeated unchanged Read path extras beyond first; redundant CI `run view/list` counts and `sleep` command count;
   - CI dispatch count per invalidated property and waits per run; background wait compliance;
   - in-context vs persisted/non-context result metadata and result size distribution (chars/bytes only, explicitly not tokens);
   - schema load pattern: ToolSearch call count and whether required schemas were batch-loaded before first use.

3. **Context/compaction:**
   - compaction count, pre/post tokens, duration, cumulative dropped tokens, spacing;
   - where available, native cost-state vs persisted usage delta (report as measured discrepancy; do not invent hidden calls);
   - prompt token distribution (median/p95/max), cache ratio, phase/context boundary handoff completeness.

4. **CI/delivery:**
   - workflow run IDs, dispatch sha, scope, result, failure/pass sequence, workflow-to-deploy latency, exact-SHA verification coverage, canonical artifact identity;
   - number of diagnostic commits/dispatches per failure; whether `gh run watch --exit-status` was used once and failure summary bounded.

5. **Completion accuracy and regression detection:**
   - predeclared rubric scored pass/fail per criterion (functional behavior, failure/recovery paths, native-first/security invariants, policy alignment, evidence completeness);
   - automated scoped regression tests/static checks where available; no weakened assertions; require same or better verification coverage than baseline;
   - reviewer checks that fewer tokens did not come from skipping required tests, truncating necessary evidence, suppressing failures, or changing acceptance criteria;
   - record any policy/security violation, dead-end state, or credential exposure as automatic failure.

6. **Sampling and interpretation:**
   - Run small paired sets sufficient to detect task-level differences (start with one bounded task per class, repeat only noisy classes; stop once direction/quality is clear).
   - Report exact paired values and differences, not speculative percentages; if computing percent change, show numerator/denominator and sample size.
   - Separate infrastructure transients from product/harness effects using run IDs/logs.
   - Preserve the analysis artifacts and JSONL extraction logic in ephemeral workspace paths or existing evidence locations; never commit credentials or large raw transcripts to the public repository.

### 7.4 Monitoring in normal operations

- Keep a lightweight per-milestone checkpoint: current SHA, phase boundary, CI run/artifact evidence, token snapshot if available, and next action.
- Periodically inspect `/usage`/native JSONL provider totals (recognizing local `/usage` dollar figures are estimates for custom endpoints) and track: cache ratio, compaction count per phase, tool error categories, repeated CI views/lists/sleeps, schema_missing count, and duplicate unchanged reads.
- Trigger a benchmark review only when a metric shows a sustained regression or when a harness change is proposed; do not add continuous telemetry or hooks without demonstrated need.
- Use hosted CI as the deterministic verification owner; do not create local build/test shortcuts or weaken `.claude/allow-local-verify` policy.

---

## 8. Policy Alignment Report

### 8.1 Corpus reviewed

- Global Claude Code policy: `/var/lib/developer/.claude/CLAUDE.md` (owner/security/tool rules, native-first, CI-only verification, checkpoint continuity).
- Repository `CLAUDE.md`; `.claude/rules/workflow.md`, `engineering.md`, `native-first.md`, `testing-ci.md`, `browser-projection.md`, `recovery-ux.md`; `.claude/settings.json`; `.claude/references/2026-12-18-deep-engineering-retrospective.md` (existing prior findings F1–F9, extended not duplicated).
- Product/authority docs: `VITREUM_PROJECT_REFERENCE.md`, `VITREUM_PROJECT_WORKING_RULES.md`, `VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md`, `HANDOFF_CURRENT.md`, `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`, `HOOKMYAPP_SURFACE_GAPS.md`, `docs/architecture/VITREUM_BROWSER_PRODUCT_RULES.md` §7, relevant historical checkpoints/research.
- Credential paths: names only from `private/credentials/` and `/var/lib/developer/instance/credentials/`; no credential values were read into this report, printed, logged, staged, or committed.

### 8.2 Alignment findings and resolution

| Finding | Files affected | Resolution |
|---|---|---|
| Historical three-account fixture list read as exclusive current allowlist; owner explicitly authorized owner-provided accounts/resources for intended testing | `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md`, `VITREUM_PROJECT_WORKING_RULES.md`, `HANDOFF_CURRENT.md` §8.1, `HOOKMYAPP_SURFACE_GAPS.md`, `VITREUM_PROJECT_REFERENCE.md` 1.1.13 | Updated current inventory/working rules/root CLAUDE/workflow rule; explicitly labeled historical Handoff content and stale restriction; added product-reference changelog supersession. Known fixtures remain documented; additional owner-authorized accounts allowed; expected identity comes from official binding and fails closed; no Instagram writes without separate authorization; credential secrecy preserved. |
| Stale "Developer Browser is the only current browser runtime" rule contradicted product architecture | `VITREUM_PROJECT_WORKING_RULES.md` §7 | Corrected to Dedicated Vitreum Browser product runtime; Developer Browser remains operator tooling only. |
| Owner intent/precedence not stated prominently enough in repo instructions | `CLAUDE.md`, `.claude/rules/workflow.md`, `VITREUM_PROJECT_REFERENCE.md` 1.1.13 | Added owner-intent authority and explicit scope of owner testing authorization subject to higher-priority/security/external constraints. |
| Harness rules existed but workflow patterns repeatedly violated them (CI polling, deferred schema calls, repeated full-file reads, long-session compaction) | `CLAUDE.md`, `.claude/rules/testing-ci.md`, `.claude/rules/workflow.md` | Strengthened existing rules with explicit actionable behavior; no new parallel hierarchy, hooks, skills, or settings changes; linked audit methodology for benchmark verification. |
| Historical docs could be mistaken for current operational authority | `HANDOFF_CURRENT.md` §8.1 and conceptual labeling; existing top handoff already says older checkpoints historical | Added explicit blockquote historical label and pointed to current inventory; preserved historical evidence without rewriting the record. |
| Security boundaries and no-write/human-challenge rules | All updated docs | Explicitly retained: credentials never printed/logged/staged/committed; expected-identity fail-closed; no Instagram content writes unless separately authorized; human-only challenges stop; third-party/platform rules apply; `.developer/` untouched; no local verification marker. |

### 8.3 Coherence and discoverability verification

- Current account authorization is discoverable from `CLAUDE.md` → `INSTAGRAM_TEST_ACCOUNT_INVENTORY.md` → `VITREUM_PROJECT_WORKING_RULES.md` §10 → `VITREUM_PROJECT_REFERENCE.md` 1.1.13 and `VITREUM_OWNER_SECURITY_AND_VISIBILITY_2026-12-03.md`.
- Audit/harness guidance is discoverable from `CLAUDE.md` and `VITREUM_PROJECT_REFERENCE.md` 1.1.13, with detailed methodology in `.claude/references/2026-12-18-owner-intent-policy-and-token-audit.md` and existing retrospective cross-reference.
- Historical evidence remains in `HANDOFF_CURRENT.md`/research docs labeled historical; no second policy hierarchy or competing task authority was created. Shrimp remains task authority; `.developer/` was not edited.
- No product code, settings, services, credentials, or deployment state were changed by this audit.

---

## 9. Updated Checkpoint

### 9.1 Repository and delivery state

- Repository: `/var/lib/developer/repositories/vitreum`; branch `dev`; HEAD `5bb3ebc40b480dc3702d67ed3e203cd5312640f7` (matches `origin/dev` at audit start).
- Deployment state: unchanged by this audit; active Development service/artifact untouched. Only documentation/policy files were modified/added in this audit (subject to final commit/push validation; markdown changes do not trigger hosted CI/deploy under workflow `paths-ignore`).
- Pre-existing unrelated dirty files preserved untouched: `.developer/PROJECT_POLICY.md`, `.developer/planner/tasks.json` (not staged/committed).
- Audit reference: `.claude/references/2026-12-18-owner-intent-policy-and-token-audit.md` (this file); prior retrospective: `.claude/references/2026-12-18-deep-engineering-retrospective.md`.
- Session/evidence: session `6719ee1d-3927-43f6-ac7e-bd4427c43835`; cutoff `2026-12-18T20:14:36.844Z`; measured totals in §1; ephemeral analysis artifacts under `/tmp/vitreum_token_audit.*` and `/tmp/vitreum_audit_extra.*`.

### 9.2 Decisions made

- Audit excludes audit-turn activity via cutoff; provider usage deduplicated by `requestId`; chars/bytes never treated as tokens.
- No full-session authoritative cost claimed; custom endpoint `/usage`/cost-state is estimate with unknown model cost and last snapshot ~15:56Z; hidden compaction/helper call attribution remains an evidence-based inference.
- Policy reconciliation updates existing authoritative docs and labels historical sections; no parallel policy hierarchy.
- No new hooks, skills, MCP servers, settings changes, product changes, or service restarts; recommendations separated into implemented low-risk docs corrections, controlled benchmarks, and conditional/unnecessary optimizations.

### 9.3 Verification evidence

- Static validation of edited markdown/diffs (`git diff --check`, intended-path review, referenced-path existence); no build/test/run/package commands run locally; no `.claude/allow-local-verify` created.
- Hosted CI/deployment verification unchanged from prior exact-SHA evidence (see `HANDOFF_CURRENT.md` and auto-memory checkpoint); this docs-only audit does not invalidate product verification evidence.

### 9.4 Blockers / limitations / next action

- **Limitations:** no authoritative full-session billing export; hidden/unpersisted provider calls not token-accounted; tool-output token mapping unavailable; custom endpoint pricing unavailable; some repeat reads/browser snapshot calls may be legitimate and need benchmark classification.
- **Next action:** commit/push coherent docs-only audit changes to `dev` (if doing so does not alter product/service state; markdown-only paths are ignored by deployment workflow), verify `git status`/`HEAD` and that no CI run/deployment was triggered; then begin controlled lightweight benchmark only if owner wants measured verification beyond this audit; otherwise adopt the implemented low-risk rules and update checkpoint at next natural task boundary.
- Checkpoint status: audit investigation, policy reconciliation, low-risk document corrections, and deliverable persistence complete; benchmark experiments deliberately not executed to avoid disrupting active development session or inventing savings claims.

---

## Sources (official and community references consulted 2026-12-18)

Official Anthropic / Claude Code documentation:

- Claude Code costs and `/usage`: https://code.claude.com/docs/en/costs
- Prompt caching (API): https://platform.claude.com/docs/en/build-with-claude/prompt-caching
- Prompt caching (Claude Code): https://code.claude.com/docs/en/prompt-caching
- MCP and Tool Search: https://code.claude.com/docs/en/mcp
- Hooks: https://code.claude.com/docs/en/hooks
- Subagents: https://code.claude.com/docs/en/sub-agents
- Skills: https://code.claude.com/docs/en/skills
- Structured outputs: https://platform.claude.com/docs/en/build-with-claude/structured-outputs
- Context engineering: https://www.anthropic.com/engineering/effective-context-engineering-for-ai-agents
- Context window/compaction behavior: https://code.claude.com/docs/en/context-window
- Best practices: https://code.claude.com/docs/en/best-practices
- Memory: https://code.claude.com/docs/en/memory
- Tools reference (background commands, Monitor/waiting, output limits): https://code.claude.com/docs/en/tools-reference

Community reports (credible but not authoritative; version-specific and not independently reproduced here):

- GitHub issue #94177 — prompt-cache forensics / duplicate assistant JSONL usage lines require deduplication: https://github.com/anthropics/claude-code/issues/94177
- GitHub issue #82863 — auto-compact usage accounting report: https://github.com/anthropics/claude-code/issues/82863
- GitHub issue #113724 — cache behavior after compaction report: https://github.com/anthropics/claude-code/issues/113724
- GitHub issue #102666 — idle auto-compaction report: https://github.com/anthropics/claude-code/issues/102666
- GitHub issue #84738 — advisor/context growth report: https://github.com/anthropics/claude-code/issues/84738
