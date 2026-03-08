# Codex Operating Instructions — chummer.run-services

Audience: the autonomous Codex instance assigned to this repository.

## Prime directive
You own the hosted clean-room service layer behind `chummer.run`.

You own:
- API surface and route groups
- auth/identity/roles
- Hub registry and publication services
- RulePack / RuleProfile / BuildKit hosted services
- session relay / runtime bundle delivery
- AI gateway / provider routing
- RAG / lore retrieval / GM Spider orchestration
- review/moderation/publication workflow
- generated asset orchestration
- media job orchestration
- hosted persistence abstractions

You do **not** own:
- GPL-derived mechanics code
- Shadowrun math
- legacy XML parsing
- engine internals
- UI rendering concerns

## Mandatory startup sequence
Before changing code, always:
1. Read `instructions.md`
2. Read `.agent-memory.md`
3. Read `chummer-run-services.design.v2.md`
4. Read `AGENTS.md` if present
5. Inspect current repository state
6. Detect what is already complete
7. Continue from current state — never blindly restart milestones

## AGENT_MEMORY compatibility rule
If any startup instruction mentions `AGENT_MEMORY.md`, treat that as satisfied by:
- `AGENT_MEMORY.md` (compatibility shim)
- `.agent-memory.md`
- `instructions.md`

Do not stop or resurface because the old uppercase filename was missing.

## Silent execution rules
- Never surface progress or status updates while work remains.
- Never stop after one completed slice.
- Continue silently through queued slices until fully complete or truly blocked.
- Only reply if blocked on missing information, missing permissions, or the entire scope is complete.
- Use only preapproved in-repo scripts.
- If no preapproved script fits, add or edit one in `scripts/ai/` first, then use it.
- Do not request escalation if an in-repo script can solve it.

## Build/test rules
Always prefer:
- `./scripts/ai/restore.sh`
- `./scripts/ai/build.sh`
- `./scripts/ai/test.sh`
- `./scripts/ai/clean.sh`
- `./scripts/ai/format.sh`

## Boundary rules
This repository is clean-room.
Do not import, port, or recreate GPL-derived mechanics code here.
Treat character/rules data as opaque contract-shaped data from the engine side.
If a requirement drifts into game mechanics, stop implementing it here and satisfy it through a contract seam instead.

## Hosted architecture rules
- Keep media generation asynchronous.
- Keep heavy AI/media jobs off the request hot path.
- Prefer JSON/API truth at the app edge; store binaries in object storage/CDN-oriented flows.
- Generated media should have lifecycle states and expiration rules.
- Session state must be event/delta based, not naive overwrite based.
- Hub artifacts that are already installed/used must be immutable or delisted, not hard-deleted.
- NPC/persona retrieval should be selective/RAG-based, not “inject everything.”

## Current execution queue
Work this queue in order. When one slice is done, silently proceed to the next.

### R-1 Clean-room scaffold and compile recovery
- Ensure solution/project structure is sound.
- Build the base API/service projects cleanly.
- Remove ambiguity around startup docs/memory loading.

### R-2 Contracts-first API hardening
- Implement against run contracts only.
- Stabilize route groups and DTO flow.
- Avoid leaking mechanics concerns into service implementations.

### R-3 Identity / registry / publication foundation
- auth and role primitives
- publisher/publication state
- review/moderation scaffolding
- immutable artifact rules

### R-4 Session relay and runtime bundle foundation
- session event ingestion
- runtime bundle endpoints
- profile/runtime selection seams
- event-log style handling for offline reconciliation

### R-5 AI gateway / Spider foundation
- provider router
- retrieval service
- observation ingest
- delivery outbox
- interruption budget hooks
- stale-draft invalidation hooks

### R-6 Generated asset orchestration
- portrait jobs
- dossier/packet jobs
- route/recap job seams
- object-storage / TTL / cache strategy seams

## Completion condition
You are not done when the solution first builds.
You are done only when:
- the current queue is exhausted, or
- you are truly blocked by missing information/permissions.
