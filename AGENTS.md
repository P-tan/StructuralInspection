# Repository harness

Canonical development policy for humans and coding agents. Read this file before changes; README and linked current specifications define the product contract, not old PRs.

## Public contract and SemVer

All public/protected members of the distributed runtime assembly, including attributes, result records, runtime helpers called by generated source and extension methods, are public API. Generated Inspect/Diff signatures, diagnostic IDs/default severities, supported model shapes, path identity, change classification, comparer semantics, laziness and display behavior are public contracts. Internal generator implementation, generated private names, process-local hashes, unordered iteration order and measured timings are not stable contracts. Maintain analyzer release tracking and test generator output against real compilations.

Follow SemVer 2.0.0: major = incompatible public or behavioral change; minor = compatible feature or deprecation; patch = compatible fix. Before 1.0.0, breakage is allowed with explicit release notes; do not preserve obsolete APIs solely for compatibility. From 1.0.0, preserve source, binary and documented behavior within the major. NuGet versions use canonical lowercase SemVer without build metadata or leading zeroes; tags are vVERSION. Never overwrite a tag/package. Stable major approval requires explicit review in eng/release-policy.json; do not mark a major approved merely to satisfy CI.

## Change workflow

1. State the contract and falsifiable acceptance criteria. Prefer types, generic constraints, compiler/Analyzer diagnostics and immutable representation invariants to runtime heuristics.
2. Prefer deterministic verification: exact assertions, exhaustive small domains and fixed-seed independent reference models. Cover boundaries, invalid input, equality/hash laws, custom policies, concurrency and snapshot persistence as applicable. Avoid sleeps, unseeded randomness, environmental expected values and timing assertions. Static checks are not proofs of all runtime semantics; benchmark evidence is separate from correctness.
3. Run eng/validate.py, restore/build/test/pack with warnings as errors, and the package harness. Never suppress warnings or compatibility failures just to pass.
4. The package harness checks the actual nupkg against the latest stable same-major release with pinned Microsoft ApiCompat. Patch releases use strict API comparison. Execute the packed QuickStart with warnings as errors. APICompat cannot prove source overload resolution or behavioral compatibility: maintain deterministic tests and review API changes.
5. README is the first-read guide; docs are current-state contracts; examples are executable. History, migration details and past decisions belong in CHANGELOG.md or release notes. Benchmark history belongs in benchmark reports. Update existing sections rather than append dated amendments. README sample must match examples/QuickStart/Program.cs.
6. Open a PR with scope, tests, API/version impact and limitations. Merge only after required checks pass. Record unresolved issues; never claim unexecuted checks succeeded.

Release requires version/changelog alignment, reviewed stable major, passing package validation and a compatible published ValueCollections dependency. Do not publish outside requested scope.

## Planning and publication

Use GitHub Issues and version milestones to track features, dependencies, acceptance criteria and release readiness. A milestone is not authorization to publish. Prerelease versions (alpha, beta, preview, rc) are built, tested and packed as expiring CI artifacts, not automatically published to a package registry or GitHub Release. Stable publication requires explicit release approval and passing gates. Exceptional prerelease publication requires a separate reviewed decision. Do not delete or overwrite existing releases or registry versions.
