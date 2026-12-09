"""Stryker重点監査。既知の変異検出を確認し、未検出変異をレビューする。"""
from collections import Counter
from pathlib import Path
import argparse
import json
import subprocess
import time
import sys

ROOT=Path(__file__).resolve().parent.parent
TEST=ROOT/"tests/StructuralInspection.Tests"
RESULTS=ROOT/"quality-cost-results"

def run(args, log, cwd=ROOT, timeout=600):
    start=time.perf_counter()
    with log.open("w",encoding="utf-8") as output:
        result=subprocess.run(args,cwd=cwd,stdout=output,stderr=subprocess.STDOUT,timeout=timeout)
    elapsed=time.perf_counter()-start
    print(f"{log.name}: {elapsed:.2f}s, exit={result.returncode}",flush=True)
    if result.returncode:
        print(log.read_text(encoding="utf-8",errors="replace")[-12000:],flush=True)
        raise RuntimeError(f"Failed: {log}")
    return elapsed

def scope():
    # Target the current comparison kernel and relative reorder predicate.
    # Keep the bounded optional audit affordable; ordinary CI remains separate.
    spans=[
        ("V3/SnapshotComparison.cs","private static void ValidateRoots(","// A complete comparison is deliberately eager initially."),
        ("V3/KeyedIndex.cs","internal bool HasRelativeReorder(","internal IEnumerable<TKey> SurvivingKeys("),
        ("InspectionRuntime.V3.cs","private static IEnumerable<Delta> DiffKeyedV3<","private static Segment.Key KeyV3<"),
        ("V3/ProjectionEngine.cs","private static void Mark(","private static readonly DisplayKeyRule ListKey")
    ]
    result=[]
    for file,first,last in spans:
        source=(ROOT/"src/StructuralInspection"/file).read_text(encoding="utf-8")
        begin=source.index(first)
        end=source.index(last,begin+len(first))
        # Roslyn uses UTF-16 character offsets.
        offset=lambda index:len(source[:index].encode("utf-16-le"))//2
        result.append("**/"+Path(file).name+"{"+str(offset(begin))+".."+str(offset(end))+"}")
    return result

def mutation(tool,name):
    config={"stryker-config":{"project":"StructuralInspection.csproj","configuration":"Release",
        "target-framework":"net10.0","test-runner":"vstest","mutation-level":"Standard",
        "coverage-analysis":"off","concurrency":1,"mutate":scope(),
        "additional-timeout":20000,
        "reporters":["json","html","cleartext"],"thresholds":{"high":80,"low":60,"break":0}}}
    config_path=RESULTS/f"{name}.json"
    config_path.write_text(json.dumps(config,indent=2),encoding="utf-8")
    reports=TEST/"StrykerOutput"
    before=set(reports.rglob("mutation-report.json"))
    # Keep coverage selection disabled. Explicitly run the targeted contract tests,
    # while the full property/exhaustive suite runs separately in mandatory CI.
    test_filter="|".join("FullyQualifiedName~"+name for name in (
        "MutationGapTests","SnapshotDiffTests","V3ComparisonTests","V3KeyedIndexTests",
        "V3KeyedPlanTests","V3ProjectionCollectionTests","V3ProjectionEngineTests",
        "V3ProjectionSourceTests","V3ProjectionOptionsTests","V3ProjectionOperationsTests",
        "V3ProjectionAttributeTests","V3ProjectionRuleBindingTests","V3DisplayKeyTests",
        "V3PresentationTests","V3GeneratedIntegrationTests","CollectionPolicyTests",
        "ReflectionConfiguredKeyTests","GeneratedCollectionOptionsTests"))
    # Diagnostic experiment: capture only compiler diagnostics from verbose
    # output, not a full verbose log or tool environment in public artifacts.
    import re
    import tempfile
    with tempfile.TemporaryDirectory() as tmp:
        raw=Path(tmp)/"stryker-debug.log"
        start=time.perf_counter()
        with raw.open("w",encoding="utf-8") as output:
            completed=subprocess.run([tool,"--config-file",str(config_path),
                "--test-case-filter",test_filter,"--verbosity","debug"],
                cwd=TEST,stdout=output,stderr=subprocess.STDOUT,timeout=1500)
        elapsed=time.perf_counter()-start
        diagnostic_pattern=re.compile(r"\b(?:error|warning)\s+CS\d{4}\b|\bCS\d{4}:")
        diagnostics=[]
        for line in raw.read_text(encoding="utf-8",errors="replace").splitlines():
            if diagnostic_pattern.search(line):
                diagnostics.append(line.strip())
        counts=Counter(diagnostics)
        print(f"Compiler diagnostic lines: {len(diagnostics)}; unique: {len(counts)}",flush=True)
        # Only write lines containing compiler diagnostic codes to CI logs;
        # GitHub applies its configured secret masking there.
        for line,count in counts.most_common(30):
            print(f"{count}x {line[:1000]}",flush=True)
        if completed.returncode:
            raise RuntimeError(f"Stryker exited with {completed.returncode}")
    created=set(reports.rglob("mutation-report.json"))-before
    if len(created)!=1:
        raise RuntimeError(f"Expected exactly one new report, got {created}")
    report=created.pop()
    (RESULTS/f"{name}-mutation-report.json").write_bytes(report.read_bytes())
    html=report.with_suffix(".html")
    if html.exists():
        (RESULTS/f"{name}-mutation-report.html").write_bytes(html.read_bytes())
    data=json.loads(report.read_text(encoding="utf-8"))
    mutants={}
    for file,details in data["files"].items():
        for m in details["mutants"]:
            key=(file,json.dumps(m["location"],sort_keys=True),m["mutatorName"],m["replacement"])
            if key in mutants:
                raise RuntimeError(f"Duplicate mutant: {key}")
            mutants[key]=m["status"]
    # Report compile-error locations in the requested spans. File-wide counts
    # include mutants generated outside the configured text ranges.
    for file,details in data["files"].items():
        if Path(file).name not in ("SnapshotComparison.cs","KeyedIndex.cs","InspectionRuntime.V3.cs","ProjectionEngine.cs"):
            continue
        errors=[m for m in details["mutants"] if m["status"]=="CompileError"]
        print(f"{Path(file).name}: compile-error mutants={len(errors)}; reasons={dict(Counter(m.get('statusReason') or '<none>' for m in errors))}",flush=True)
        if Path(file).name=="InspectionRuntime.V3.cs":
            for m in errors:
                loc=m["location"]["start"]
                print(f"  compile-error {loc['line']}:{loc['column']} {m['mutatorName']}: {m['replacement']}",flush=True)
    if not mutants:
        raise RuntimeError("No mutants produced")
    return elapsed,mutants

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--stryker",required=True)
    args=parser.parse_args()
    RESULTS.mkdir(exist_ok=False)
    # One-off negative control only: do not merge this experiment into main.
    # A representative Stryker CompileError is syntactically valid when
    # directly substituted. Check that the real regression test rejects it.
    import xml.etree.ElementTree as ET
    project=TEST/"StructuralInspection.Tests.csproj"
    source=ROOT/"src/StructuralInspection/InspectionRuntime.V3.cs"
    original=source.read_bytes()
    old=b"if (ordered && b.HasRelativeReorder(a))"
    new=b"if (!(ordered && b.HasRelativeReorder(a)))"
    if original.count(old)!=1:
        raise RuntimeError("Expected a single mutation anchor")
    test="FullyQualifiedName~V3KeyedPlanTests.Ordered_map_preserves_both_actual_keys_and_reorder"
    def command(directory):
        return ["dotnet","test",str(project),"-f","net10.0","-c","Release",
                "-warnaserror","--filter",test,"--logger","trx",
                "--results-directory",str(directory)]
    def outcome(directory):
        reports=list(directory.rglob("*.trx"))
        if len(reports)!=1:
            raise RuntimeError(f"Expected exactly one TRX: {reports}")
        result=ET.parse(reports[0]).getroot()
        rows=[node.attrib.get("outcome") for node in result.iter()
              if node.tag.split("}")[-1]=="UnitTestResult"]
        return rows
    baseline=RESULTS/"baseline"
    run(command(baseline),RESULTS/"baseline.log",timeout=600)
    if outcome(baseline)!=["Passed"]:
        raise RuntimeError("Baseline test did not pass exactly once")
    mutated=RESULTS/"mutated"
    try:
        source.write_bytes(original.replace(old,new))
        with (RESULTS/"mutated.log").open("w",encoding="utf-8") as output:
            result=subprocess.run(command(mutated),cwd=ROOT,stdout=output,
                                  stderr=subprocess.STDOUT,timeout=600)
        if result.returncode==0 or outcome(mutated)!=["Failed"]:
            raise RuntimeError("Expected actual test failure, not a compile error or success")
        summary=("Negative control: baseline Passed, directly substituted Stryker "
                 "Negate expression compiled and test Failed. "
                 "Only this representative mutation was verified.\n")
        (RESULTS/"summary.md").write_text(summary,encoding="utf-8")
        print(summary,flush=True)
    finally:
        source.write_bytes(original)
    sys.exit(0)
    elapsed,mutants=mutation(args.stryker,"targeted-audit")
    counts=Counter(mutants.values())
    evaluated=sum(counts[x] for x in ("Killed","Survived","NoCoverage","Timeout"))
    if evaluated==0:
        raise RuntimeError("No executable mutants")
    lines=["# Stryker targeted audit","",
           f"Wall time: {elapsed:.2f}s",
           f"Statuses: {json.dumps(dict(counts),sort_keys=True)}",
           f"Killed / executable: {counts['Killed']}/{evaluated} ({100*counts['Killed']/evaluated:.2f}%)",
           "", "| Status | File | Location | Mutation |", "|---|---|---|---|---|"]
    for (file,location,mutator,replacement),status in mutants.items():
        if status not in ("Survived","NoCoverage","Timeout"):
            continue
        loc=json.loads(location)["start"]
        lines.append(f"| {status} | {Path(file).name} | {loc['line']}:{loc['column']} | {mutator}: {replacement.replace('|',chr(92)+'|')} |")
    by_file={}
    for (file,location,mutator,replacement),status in mutants.items():
        by_file.setdefault(file,Counter())[status]+=1
    lines += ["", "## Per-file status counts", "", "| File | Killed | Survived | NoCoverage | Timeout | CompileError | Ignored | Other |", "|---|---:|---:|---:|---:|---:|---:|---:|"]
    statuses=("Killed","Survived","NoCoverage","Timeout","CompileError","Ignored")
    for file,stats in sorted(by_file.items()):
        if any(stats[x] for x in statuses[:-1]):
            lines.append(f"| {file} | "+" | ".join(str(stats[x]) for x in statuses)+f" | {sum(stats.values())-sum(stats[x] for x in statuses)} |")
    report="\n".join(lines)+"\n"
    (RESULTS/"summary.md").write_text(report,encoding="utf-8")
    print(report)
    # These are known non-equivalent mutations with explicit regression tests.
    # A regression in their detection indicates an unreliable audit.
    sentinels=[
        ("V3/SnapshotComparison.cs","ArgumentNullException.ThrowIfNull(before);","Statement mutation",";"),
        ("V3/SnapshotComparison.cs","ArgumentNullException.ThrowIfNull(after);","Statement mutation",";"),
    ]
    for file,anchor,mutator,replacement in sentinels:
        source=(ROOT/"src/StructuralInspection"/file).read_text(encoding="utf-8")
        line=source[:source.index(anchor)].count("\n")+1
        found=[status for (f,location,m,r),status in mutants.items()
               if Path(f).name==Path(file).name and json.loads(location)["start"]["line"]==line and m==mutator and r==replacement]
        if found!=["Killed"]:
            raise RuntimeError(f"Known mutation was not detected: {file}:{line} {mutator}: {found}")
