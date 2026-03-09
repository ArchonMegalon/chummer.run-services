
# Run-Services Implementation Scope

`chummer.run-services` owns hosted orchestration: identity, session relay, Spider, Coach, approvals, play API aggregation, and service-to-service policy.

Must not own long-term:
- registry persistence internals after `chummer-hub-registry`
- media render internals after `chummer-media-factory`
- duplicate engine event semantics

Current split focus:
- publish `Chummer.Play.Contracts`
- shrink toward orchestrator/service-client ownership
