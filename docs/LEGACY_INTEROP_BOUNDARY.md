# Legacy And Interop Boundary

`chummer.run-services` keeps its active hosted surface limited to:

- `Chummer.Play.Contracts`
- `Chummer.Media.Contracts`
- `Chummer.Run.Contracts`
- `Chummer.Run.Api`
- `Chummer.Run.Identity`
- `Chummer.Run.Registry`
- `Chummer.Run.AI`

These projects are the hosted runtime boundary for registry, relay, Spider, media orchestration, identity, and policy surfaces.

The following roots remain in-repo only as legacy or interoperability assets and are outside the active hosted topology:

- `Chummer`
- `Chummer.Api`
- `ChummerDataViewer`
- `ChummerHub`
- `Plugins/ChummerHub.Client`
- `TextblockConverter`
- `Translator`

Boundary rules:

1. Legacy/interoperability assets must not be added to `Chummer.Run.sln`.
2. Hosted verification and clean-room build scripts must target only the hosted projects above.
3. Legacy/interoperability assets may remain for regression or adapter work, but net-new hosted behavior must land behind the hosted contracts and services, not inside those roots.
4. Future extraction work should move registry/publication ownership into `chummer-hub-registry` and keep this repo as the orchestrator shell around identity, relay, Spider, and policy.
