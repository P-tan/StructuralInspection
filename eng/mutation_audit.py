"""比較契約を狙った小規模ミューテーション試験（隔離した作業コピーで実行）。"""
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parent.parent
PROJECT = ROOT / "tests/StructuralInspection.Tests/StructuralInspection.Tests.csproj"
RESULTS = ROOT / "mutation-results"
RUNTIME = "src/StructuralInspection/InspectionRuntime.cs"
MODEL = "src/StructuralInspection/Model.cs"
SCHEMA = "src/StructuralInspection/GeneratedSchema.cs"
TREE = "src/StructuralInspection/ValueTreeInspection.cs"
GEN = "src/StructuralInspection.Generator/InspectionGenerator.cs"

# One unique replacement per experiment. These are deliberately non-equivalent
# violations of specified behavior, not a general mutation score.
MUTATIONS = [
    ("scalar-array-missed-change", RUNTIME,
     "if(!EqualityComparer<T>.Default.Equals(before[i],after[i]))",
     "if(EqualityComparer<T>.Default.Equals(before[i],after[i]))",
     "ScalarFastPathTests|FullyQualifiedName~FiniteDomainTests"),
    ("key-removal-inverted", RUNTIME,
     "if (!a.Items.ContainsKey(k))", "if (a.Items.ContainsKey(k))",
     "V2ConformanceAuditTests"),
    ("survivor-reorder-inverted", RUNTIME,
     "if (entry.Index < previous)", "if (entry.Index > previous)",
     "DafnyOracleTests|FullyQualifiedName~V2ConformanceAuditTests"),
    ("tree-reorder-inverted", TREE,
     "reordered |= old.Position < previous;", "reordered |= old.Position > previous;",
     "ValueTreeDiffTests|FullyQualifiedName~DafnyOracleTests"),
    ("explicit-policy-id-case-insensitive", MODEL,
     "StringComparer.Ordinal.Equals(a.ExplicitId, b.ExplicitId)",
     "StringComparer.OrdinalIgnoreCase.Equals(a.ExplicitId, b.ExplicitId)",
     "V2TypedPolicyTests"),
    ("ignore-projection-inverted", SCHEMA,
     "ignored?Projection.Ignore:null) is Projection.Ignore)",
     "ignored?Projection.Ignore:null) is Projection.Include)",
     "GeneratedObjectOptionsTests|FullyQualifiedName~OptionalSchemaTests"),
    ("display-collision-inverted", MODEL,
     "public bool HasDisplayCollision=>StringComparer.Ordinal.Equals(Before,After);",
     "public bool HasDisplayCollision=>!StringComparer.Ordinal.Equals(Before,After);",
     "PresentationContractTests"),
    ("generator-missing-resource-not-diagnosed", GEN,
     "if (file.Error != null || file.Keys?.Contains(name!) != true)",
     "if (file.Error != null || file.Keys?.Contains(name!) == true)",
     "GeneratorDiagnosticTests"),
]

def run(args, log, check=True):
    with log.open("w", encoding="utf-8") as out:
        result = subprocess.run(args, cwd=ROOT, stdout=out, stderr=subprocess.STDOUT, text=True)
    if check and result.returncode:
        raise RuntimeError(f"Command failed ({result.returncode}); see {log}")
    return result.returncode

def build(name):
    run(["dotnet", "build", str(PROJECT), "-c", "Release", "--no-restore", "-warnaserror"],
        RESULTS / f"{name}-build.log")

def test(name, filter_text):
    directory = RESULTS / name
    directory.mkdir(exist_ok=False)
    code = run(["dotnet", "test", str(PROJECT), "-c", "Release", "--no-build", "--no-restore",
                "--filter", "FullyQualifiedName~" + filter_text,
                "--logger", "trx;LogFileName=result.trx", "--results-directory", str(directory)],
               RESULTS / f"{name}-test.log", check=False)
    trx = directory / "result.trx"
    if not trx.is_file():
        raise RuntimeError(f"No TRX: {name}")
    counts = ET.parse(trx).getroot().find(".//{*}Counters")
    if counts is None:
        raise RuntimeError(f"No test counters: {name}")
    executed = int(counts.attrib["executed"])
    failed = int(counts.attrib["failed"])
    passed = int(counts.attrib["passed"])
    if executed <= 0 or passed + failed != executed or (code != 0) != (failed > 0):
        raise RuntimeError(f"Unexpected test runner result: {name}, {counts.attrib}, exit={code}")
    return executed, failed

def main():
    RESULTS.mkdir(exist_ok=False)
    # Preflight before editing: no missing/ambiguous anchor or dirty source.
    originals = {}
    for _, file, old, _, _ in MUTATIONS:
        source = ROOT / file
        originals.setdefault(file, source.read_bytes())
        if originals[file].decode("utf-8").count(old) != 1:
            raise RuntimeError(f"Missing or ambiguous mutation anchor: {file}: {old}")
        if subprocess.check_output(["git", "status", "--porcelain", "--", file], cwd=ROOT).strip():
            raise RuntimeError(f"Refusing to mutate a locally changed source: {file}")
    rows = ["# 選択した非等価変異の検出結果", "", "| 変異 | 実行テスト | 失敗 | 判定 |", "|---|---:|---:|---|"]
    survivors = []
    try:
        run(["dotnet", "restore", str(PROJECT), "-warnaserror"], RESULTS / "restore.log")
        build("baseline")
        baselines = {}
        for name, file, old, new, filter_text in MUTATIONS:
            if filter_text not in baselines:
                total, failed = test(name + "-baseline", filter_text)
                if failed:
                    raise RuntimeError(f"Baseline test failed: {name}")
                baselines[filter_text] = total
            path = ROOT / file
            try:
                path.write_bytes(originals[file].decode("utf-8").replace(old, new, 1).encode("utf-8"))
                build(name)
                total, failed = test(name, filter_text)
                if total != baselines[filter_text]:
                    raise RuntimeError(f"Test selection changed: {name}")
                status = "検出" if failed else "生存"
                if not failed:
                    survivors.append(name)
                row = f"| {name} | {total} | {failed} | {status} |"
                rows.append(row)
                print(row, flush=True)
            finally:
                path.write_bytes(originals[file])
                # Restore the exact baseline binary before testing the next mutant.
                build(name + "-restored")
    finally:
        for file, content in originals.items():
            if (ROOT / file).read_bytes() != content:
                (ROOT / file).write_bytes(content)
        rows += ["", f"対象: {len(MUTATIONS)}個。生存: {len(survivors)}個。", "",
                 "コンパイル失敗・テスト実行基盤の異常は検出として数えない。全ソースのMutation Scoreではない。"]
        (RESULTS / "summary.md").write_text("\n".join(rows) + "\n", encoding="utf-8")
    if survivors:
        raise RuntimeError(f"Surviving non-equivalent mutations: {survivors}")

if __name__ == "__main__":
    main()
