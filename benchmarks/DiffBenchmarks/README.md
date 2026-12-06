# Diff benchmark

Run `dotnet run --project benchmarks/DiffBenchmarks -c Release`. The baseline is the actual eager runtime and generator at b10675f7ae8dcf9d3e80668494cd258e051ce853, with namespace renamed solely to avoid collision. Both versions run on equivalent inputs in the same process. Full measures immutable materialization; Any measures first-match short-circuiting. Sequence and keyed cases cover no, first, last, and all changes. Median wall-clock and thread-local allocated bytes are reported over seven alternating calibrated rounds. This lightweight benchmark is not BenchmarkDotNet or a statistical significance test; shared CI runners are noisy. The PR CI writes the table to its summary and artifact. Do not infer production latency without representative hardware and datasets.

## Historical evidence



Metadata allocations at N=4096 (Inspect / full enumeration, bytes): default 491936 / 1049112; formatter 655776 / 1376792; custom comparer 786976 / 1639024; both 950816 / 1966704. [CI measurement](https://github.com/P-tan/StructuralInspection/actions/runs/47698170521). Exploratory shared-runner timings are not correctness gates.
