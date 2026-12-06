# Private release procedure

The version in Directory.Build.props is the NuGet package version and vVERSION is the release tag. Follow [AGENTS.md](../AGENTS.md) and [stable-major readiness](v1-readiness.md). Record the version in CHANGELOG.md, verify dependency availability and review API compatibility. A stable major requires explicit approval in eng/release-policy.json.

Merge the version change only after CI succeeds. Main CI packs and validates the actual package and an isolated consumer. The release job creates a private GitHub Release for the version if absent and uploads the nupkg and SHA256SUMS.txt, then downloads both to verify checksums and byte equality. It never replaces a previously published asset. Retain tags and release assets as immutable API baselines. Consumers download the nupkg and configure the ValueCollections feed as described in [NuGet setup](nuget.md). If a release fails, inspect the failure and rerun the same commit; never repoint a tag or overwrite a package. Use a new version if the published version is defective.

## Prerelease validation

Build and test canonical SemVer prereleases normally, including ApiCompat against the latest stable same-major package. CI keeps the nupkg as a seven-day Actions artifact; download it into a local NuGet feed for downstream validation. Prereleases do not create tags or GitHub Releases automatically and are not uploaded to a package registry. An exceptional publication requires a separately reviewed change. Retain stable release assets and checksums as permanent compatibility baselines. Track new release scope in the corresponding GitHub milestone.
