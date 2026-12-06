# StructuralInspection v0.1 design

## Scope
.NET 10 runtime; netstandard2.0 Roslyn incremental generator. Independent of CFAA, Value Collections and GUI. No reflection, mandatory interface on model types, or generic persistence format. Use [GenerateInspection] on sealed record roots. Traverse public readable instance properties, recursively inspect records, scalar values and standard read-only collection interfaces. [InspectionIgnore] excludes a property, [InspectionAtomic] treats a property/type as one value, [InspectionId] provides a stable localization identifier, [InspectionKey] identifies an entity. For positional record attributes use the property target.

## Contract
Inputs must be stable, acyclic snapshots with side-effect-free getters. Read-only interfaces do not enforce immutability. Atomic values and element keys must themselves be immutable. Reference equality skips unchanged shared nodes. No deep value equality pre-pass. Unsupported shapes are a compile-time error; arbitrary polymorphism is not supported. Default equality comparers are used for scalar values and keys; custom dictionary/set comparers are not propagated in v0.1. Keys must be unique and non-null. Do not use mutable or cyclic objects. Default ImmutableArray values must be normalized before inspection.

## Collection semantics
IReadOnlyDictionary is keyed by its dictionary key; IReadOnlySet by value; IReadOnlyList and IReadOnlyCollection by stable enumeration order, or by a single annotated entity key. Ordered keyed diff emits add/remove with indices, modified child paths, and Reordered only if surviving keys change relative order. Positional diff does not infer insertion or identity. Unordered collections are not sorted. Keyed comparison is expected O(n+m) plus child comparisons. Sequence comparison enumerates once per input. No proprietary collection dependency.

## Outputs
ValueTree = Scalar | Group; NamedValue = PathSegment + ValueTree. GroupKind distinguishes record, sequence, map and set. Change has kind, leaf-first ImmutableStack<PathSegment>, before/after trees and optional indices. Missing node is null; present null is Scalar(null). Inspect builds an entire tree; Diff traverses original objects directly and only projects changed values. Paths are persistent shared stacks; RootFirst converts for display. Stack equality is not structural by default; ContentEquals is available. No generic patch or persistence format. Result objects preserve values, not translated text.

## Localization
Member.Id defaults to fully qualified declaring type plus property name. Override with InspectionId for stable persisted IDs. Use a resource lookup in the app, and format scalar values with the desired culture and unit. Element keys are identifiers, not resource keys. Ignore secrets and huge buffers explicitly. Audit persistence must define its own typed serialization schema and redaction.

## Validation
Tests cover generated methods, standard read-only interfaces with both immutable and ordinary collections, add/remove/modify, reorder, null, ignored fields and duplicate keys. CI restores, builds, tests, packs, and builds an independent package consumer. Release is private GitHub only. Known limits: no arbitrary cycles, custom comparers, polymorphism, or optimized traversal of proprietary collection internals. Future improvements must be benchmark-driven.
