# Changelog

## Unreleased

## 1.0.0-rc.1

- Candidate version for pre-release CI only; result-model init setters are deliberately removed before the stable API baseline is established.
- Verify path and reorder construction shape; verify new private release assets by checksum and download comparison.

- Make result node values, identifiers and change properties get-only; validate manual group identities and change construction. This prevents record with-expressions from retaining incompatible typed comparer/formatter metadata. Construct replacement nodes instead.

- Enforce strict build warnings, track Roslyn diagnostic releases and upgrade Actions to Node.js 24.
- Preserve Stack/Queue/Deque/MultiMap domain identity and expose comparer changes.
- Establish SemVer, deterministic tests, package/API compatibility validation, executable QuickStart and current-state documentation.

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
