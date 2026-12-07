# Changelog

## Unreleased

## 2.0.0-alpha.1

- Begin next-major redesign; approved specification and initial technical feasibility tests. Existing v1 APIs remain in this initial branch until staged implementation replaces them. CI artifacts only; no stable approval or publication.

## 1.0.0

- First stable release, with ValueCollections 1.0.0 as its pinned dependency. The public result model, generated signatures and diagnostic IDs/severities form the same-major compatibility contract.
- Reject invalid paths, reorder shapes, unsupported model types and unbounded generic expansion; validate duplicate or blank member identities at compile time.
- Verify private release assets by SHA-256 and download byte comparison.
- API compatibility note: result record init setters were intentionally removed before the stable baseline; construct new result nodes instead of updating their identity/value with a with-expression.



## 0.5.1

- Reuse immutable generated Member descriptors; avoid creating paths for reference-identical properties.
- Remove redundant deferred sequence iterator layers; specialize default array comparison while keeping lazy IEnumerable semantics and deferred null transitions.
- Separate full enumeration and immutable-array materialization benchmarks. Dense positional enumeration is comparable to eager; keyed enumeration and allocation improve. Dense positional materialization remains slower than eager by design tradeoff.
- Upgrade ValueCollections dependency to 0.3.0; 52 tests passed before dependency update.

## 0.5.0

- Propagate supported collection comparer identities into tree/path equality, including empty groups and ordered maps.
- Compare multimaps and typed priority queues structurally; explicit custom value comparers use atomic value comparison. Unknown comparer policies and incompatible keyed sequences fail explicitly.
- Reduce default node allocation by compact optional metadata, capacity-aware builders and shared-reference traversal skips.
- Verify depth-256 acyclic snapshots and 4096-element randomized differences against independent reference models.
- Depend on ValueCollections 0.2.1; 49 tests and independent packaged-generator verification passed before version update.

## 0.4.0

- Precision-preserving default scalar display; static typed formatter attributes and DisplayFormat support with scoped value, element and key presentation.
- Scalar change display collision detection with standard fallback; raw values and equality remain unchanged.
- ValueCollections 0.2.0 dependency, including lower-allocation persistent paths.
- Version-derived private release workflow and packaged generator/formatting smoke test.

## 0.3.0

Lazy IEnumerable diff and ValueCollections-backed value equality, enum/flags presentation support.
