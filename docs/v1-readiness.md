# Stable-major readiness

A stable major commits to API and behavioral compatibility. Before approving 1.0.0:

- Stabilize ValueCollections first. Verify the exact dependency version and a clean isolated package consumer.
- Review all public runtime members, including generator-facing helpers, generated Inspect/Diff signatures and diagnostic IDs/severities. Validate construction-time result invariants and reject unsupported schemas deterministically. Do not freeze accidental public APIs without review.
- Confirm deterministic generator diagnostics and compilation tests, finite-domain Diff/Inspect consistency, comparer/domain equality, formatting precision, localization, nulls, laziness, exception behavior and documented input constraints.
- Review first-read documentation and verify executable examples. Keep benchmark results and past changes outside current specifications.
- Record review and explicitly approve major 1 in eng/release-policy.json in the release PR.

The first stable nupkg is the immutable API baseline. Future patch/minor releases compare against the latest stable same-major package; deterministic behavior tests and review are required in addition to binary API comparison. No guarantee of arbitrary-depth traversal or coherence of arbitrary comparers.
