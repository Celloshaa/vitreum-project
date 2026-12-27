# Bounded independent verification review

Use only for an explicit independent review or a material shared harness/guard
boundary change. Use an existing native read-only review context (Claude's
built-in subagent or Codex's supported review surface); inherit model defaults.
Do not grant write access, preload the author's narrative, duplicate the planner,
or launch another reviewer automatically. If unavailable, state that explicitly.

Give the reviewer this contract and the exact changed files/evidence locations:

> Review read-only. Try to refute each consequential claim against the installed
> runtime contract. Inspect the actual change and evidence independently. For
> each affected client, follow event/payload → enforcement/parser → client/model
> feedback. Include a relevant negative/dependency case. Separate source/config
> inspection, synthetic tests and live client-boundary evidence. Report only
> concrete findings or PASS/FAIL/UNVERIFIED with source:line/test receipt, impact
> and the smallest correction. Never equate silence or exit 0 with verified
> behavior. Preserve security, credentials, WIP and hosted-only product tests.
> Do not run CI, product builds/tests, writes or a second agent. If evidence is
> unavailable, report the gap; do not manufacture a pass or block unrelated work.

For audits and shared harness work, retain a small evidence table in the existing
task report, not a second plan:

| Claim / acceptance criterion | Client / enforcement point | Refuting case | Observation / version / location | Status |
| --- | --- | --- | --- | --- |

PASS means the stated criterion was observed, FAIL means it was contradicted,
UNVERIFIED means evidence is insufficient. Out-of-scope files and deliberately
skipped checks are not passing checks. Required acceptance unknowns block only
the corresponding acceptance claim. Do not imply that syntax parsing proves
type correctness, functional correctness, security or deployment.
