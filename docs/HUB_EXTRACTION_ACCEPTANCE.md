# Hosted services source scope

This predecessor repository contains hosted-service implementation and compatibility work, not a completed extraction into other repositories. Its active solution contains the play/media contract projects and the Run API, Identity, Registry and AI projects.

Publication controllers and workflows belong to Registry. The API no longer hosts publication ownership. Compatibility adapters stay internal to AI, while render-only contracts remain separate from narrative orchestration contracts. The verification entry point checks those assembly and project boundaries directly; it does not depend on private queue, feedback or auditor records.

## Interoperability limits

The interop service stages and validates incoming asset documents before deleting anything in replacement mode. A payload-hash, contract-family or schema mismatch rejects the entire replacement batch and preserves existing imported assets. Merge mode retains per-document acceptance. The replacement regression covers those rejection cases and successful merge/replacement.

Export is read-only with respect to the imported asset store. Imported records take precedence over the existing synthetic fallback IDs; fallback records are projected only and are never upserted by export. Session and asset filters remain available. These fallback records are still scaffolding, not authoritative user-character data or a durable character export boundary.

Offline reconciliation validates the snapshot before calling the ledger or prep mutation interfaces. Session and prep fingerprints are recomputed from all portable fields, including event payloads, prep bodies and checklists. The package checksum binds the complete snapshot, including scope, projection and runtime bundle. Invalid fingerprints, changed content, wrong contract family or package mismatch reject without applying pending local edits; the existing HTTP endpoint returns a bad request. Local edits belong in `LocalPendingEvents` and `LocalPrepAssets`, leaving the exported snapshot unchanged.

Existing DTOs and service signatures remain unchanged. Snapshots produced by the former partial-field checksum algorithm are rejected; re-export them with the current service. Checksums detect corruption and inconsistency, not an authorized author: a party able to rewrite a package can also recompute its unkeyed hashes. This is not authentication, transactional rollback across stores, durable persistence or a production recovery guarantee.

## Verification scope

`scripts/ai/verify.sh` is the repository's .NET 8 build, verification and smoke entry point. Focused source tests on a different SDK do not establish that this entry point passes. The source change alone proves no deployment, external repository cutover, native client journey, durable storage or production readiness. Run the required .NET 8 checks before accepting a runnable services release.
