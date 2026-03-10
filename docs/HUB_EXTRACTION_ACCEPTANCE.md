# Hub Extraction Acceptance

`WL-089` closes the Contract Reset follow-up for Hub acceptance by turning split blockers into repo-local verification checks.
The explicit executable mapping for this acceptance lane lives in `.codex-design/product/PROGRAM_MILESTONES.yaml` under `repo_execution_tracks -> project: hub -> P0`.

The acceptance checks for this repo are:

1. Hosted topology stays narrow.
This closes auditor finding `4367` (`project.hub_legacy_host_clutter_present`).
`docs/legacy-interop-boundary.manifest`, `docs/LEGACY_INTEROP_BOUNDARY.md`, and `tests/RunServicesVerification/CompatibilityVerification.cs` keep legacy desktop/helper roots (`Chummer`, `Chummer.Api`, `ChummerDataViewer`, `ChummerHub`, `Plugins/ChummerHub.Client`, `TextblockConverter`, and `Translator`) outside `Chummer.Run.sln` and outside the active hosted boundary.

2. Registry extraction readiness stays explicit.
`Chummer.Run.Registry` must own `PublicationsController` and `PublicationWorkflowService`, while `Chummer.Run.Api` must not regain them. `tests/RunServicesVerification/HubExtractionReadinessVerification.cs` also enforces that `Chummer.Run.Registry` keeps a single project-reference seam to `Chummer.Run.Contracts`.

3. Media extraction readiness stays explicit.
This closes auditor findings `8697` and `21924` (`project.media_contracts_mix_render_and_narrative`).
`Chummer.Media.Contracts` must remain the dependency-light render-only seam with no project or package references. Narrative and delivery orchestration DTOs stay in `Chummer.Run.Contracts.Media`, and the readiness verification blocks render-only DTO families from drifting back across that boundary.

4. Group-level publication seams stay mapped.
This closes auditor finding `2369` (`project.queue_exhausted_with_uncovered_scope`) by keeping the publication lane explicit under `.codex-design/product/PROGRAM_MILESTONES.yaml` `repo_execution_tracks -> project: hub -> P3`.
`tests/RunServicesVerification/PublicationVerification.cs` and `tests/RunServicesSmoke/Program.cs` keep review, publication, immutable retention, and moderation timeline behavior covered without moving publication workflow ownership back into `Chummer.Run.Api`.

5. Verification remains one command.
Run `scripts/ai/verify.sh` to execute the clean-room build, the Hub extraction readiness checks, and the existing smoke coverage together.

These checks model extraction readiness inside `chummer.run-services`; they do not replace the later cross-repo cutover to canonical `Chummer.Hub.Registry.Contracts` and the dedicated `chummer-media-factory` repo.
