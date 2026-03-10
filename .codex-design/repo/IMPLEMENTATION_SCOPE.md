# Run-services implementation scope

## Mission

`chummer.run-services` owns hosted orchestration: identity, session relay, Spider, Coach, approvals, play API aggregation, delivery, memory, and service-to-service policy.

## Owns

* identity and campaign/session access control
* play API aggregation
* relay and hosted session coordination
* approvals and reviewable actions
* Coach / Spider / Director orchestration
* memory, recap, and delivery workflows
* service policy and external-service coordination
* run-service contract canon

## Must not own long-term

* registry persistence internals after `chummer-hub-registry`
* media render internals after `chummer-media-factory`
* duplicate engine event semantics
* canonical rules math

## Current split focus

* publish and stabilize `Chummer.Play.Contracts`
* keep `Chummer.Run.Contracts` focused on orchestration concerns
* dedupe any semantic session DTO overlap with engine canon
* route registry work through `chummer-hub-registry`
* route render/media execution through `chummer-media-factory`
* shrink root-level legacy clutter and stale README architecture claims

## Milestone spine

* R0 shrink-to-boundary reset
* R1 package canon
* R2 identity/campaign core
* R3 play APIs and relay
* R4 skill runtime
* R5 Spider/Director/memory
* R6 orchestration-only registry/media mode
* R7 notifications/docs/delivery
* R8 resilience/compliance
* R9 finished hosted orchestration

## Worker rule

If it is about hosted orchestration and policy, it belongs here.
If it is about canonical mechanics, registry persistence, or render execution, it does not.
