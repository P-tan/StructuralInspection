# Private NuGet dependency

StructuralInspection uses a pinned ValueCollections 0.1.0 package from the P-tan GitHub Packages registry. No source vendoring, git submodules, or floating versions. The package dependency is included in the StructuralInspection nupkg metadata and consumed transitively. The source generator is still bundled as an analyzer.

Producer publication: merge and tag ValueCollections v0.1.0; its publish workflow builds/tests/pushes. Verify private package visibility. Under package settings / Manage Actions access grant P-tan/StructuralInspection Read. GitHub Actions uses the repository GITHUB_TOKEN with packages: read, and NuGetPackageSourceCredentials_github. Local restore needs a user-level credential or environment variable containing a classic PAT with read:packages. Do not commit credentials.

For downstream projects using local StructuralInspection release assets, add a local feed mapping StructuralInspection to that feed and map ValueCollections to GitHub Packages. The CI smoke test exercises this configuration and checks the transitive dependency.

This PR must not be merged until package publication, repository read permission, build, test, package smoke test and performance results have been verified.

https://docs.github.com/en/packages/working-with-a-github-packages-registry/working-with-the-nuget-registry
