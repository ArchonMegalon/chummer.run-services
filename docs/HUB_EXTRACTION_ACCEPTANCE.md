# Hub Extraction Acceptance

`WL-089` closes the Contract Reset follow-up for Hub acceptance by turning split blockers into repo-local verification checks.

The acceptance checks for this repo are:

1. Hosted topology stays narrow.
`docs/legacy-interop-boundary.manifest` and `tests/RunServicesVerification/CompatibilityVerification.cs` keep legacy desktop/helper roots outside `Chummer.Run.sln` and outside the active hosted boundary.

2. Registry extraction readiness stays explicit.
`Chummer.Run.Registry` must own `PublicationsController` and `PublicationWorkflowService`, while `Chummer.Run.Api` must not regain them. `tests/RunServicesVerification/HubExtractionReadinessVerification.cs` also enforces that `Chummer.Run.Registry` keeps a single project-reference seam to `Chummer.Run.Contracts`.

3. Media extraction readiness stays explicit.
`Chummer.Media.Contracts` must remain the dependency-light render-only seam with no project or package references. Narrative and delivery orchestration DTOs stay in `Chummer.Run.Contracts.Media`, and the readiness verification blocks render-only DTO families from drifting back across that boundary.

4. Verification remains one command.
Run `scripts/ai/verify.sh` to execute the clean-room build, the Hub extraction readiness checks, and the existing smoke coverage together.

These checks model extraction readiness inside `chummer.run-services`; they do not replace the later cross-repo cutover to canonical `Chummer.Hub.Registry.Contracts` and the dedicated `chummer-media-factory` repo.
