# Build quality

Every repository project inherits TreatWarningsAsErrors from Directory.Build.props. CI uses MSBuild -warnaserror for restore, build and pack, including the benchmark project and isolated package consumer. No blanket warning suppressions. Fix the cause of new compiler, analyzer, NuGet and MSBuild warnings. Generator diagnostics retain their published default severity for external consumers; SI004 becomes an error in this repository through the build policy. Maintain AnalyzerReleases files when adding/changing diagnostic descriptors. BenchmarkDotNet/statistical measurement warnings and GitHub Actions platform annotations are not compiler diagnostics and require independent interpretation.

GitHub-hosted workflows use explicit official action release versions targeting Node.js 24. The action runtime deprecation is separate from .NET warning policy. Upgrade action versions when their runtime becomes unsupported; do not suppress runner deprecation diagnostics.
