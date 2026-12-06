# Private release procedure

The version in Directory.Build.props is the NuGet package version and vVERSION is the release tag. Follow [AGENTS.md](../AGENTS.md) and [stable-major readiness](v1-readiness.md). Record the version in CHANGELOG.md, verify dependency availability and review API compatibility. A stable major requires explicit approval in eng/release-policy.json.

Merge the version change only after CI succeeds. Main CI packs and validates the actual package and an isolated consumer. The release job creates a private GitHub Release for the version if absent and uploads the nupkg; it never replaces a previously published asset. Retain tags and release assets as immutable API baselines. Consumers download the nupkg and configure the ValueCollections feed as described in [NuGet setup](nuget.md). If a release fails, inspect the failure and rerun the same commit; never repoint a tag or overwrite a package. Use a new version if the published version is defective.
