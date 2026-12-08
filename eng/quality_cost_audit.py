"""Stryker重点監査。既知の変異検出を確認し、未検出変異をレビューする。"""
from collections import Counter
from pathlib import Path
import argparse
import json
import subprocess
import time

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
    source=(ROOT/"src/StructuralInspection/InspectionRuntime.cs").read_text(encoding="utf-8")
    spans=[("private static IEnumerable<Change> DiffDefaultArray<","private static IEnumerable<Change> DiffScalarSequenceCore<"),
           ("private static IEnumerable<Change> DiffKeyedCore<","private static Element MakeElement<")]
    # Roslyn uses UTF-16 character offsets.
    offset=lambda index:len(source[:index].encode("utf-16-le"))//2
    return ["**/ValueTreeInspection.cs"]+[
        "**/InspectionRuntime.cs{"+str(offset(source.index(a)))+".."+str(offset(source.index(b)))+"}"
        for a,b in spans]

def mutation(tool,name):
    config={"stryker-config":{"project":"StructuralInspection.csproj","configuration":"Release",
        "target-framework":"net10.0","test-runner":"vstest","mutation-level":"Standard",
        "coverage-analysis":"off","concurrency":2,"mutate":scope(),
        "reporters":["json","html","cleartext"],"thresholds":{"high":80,"low":60,"break":0}}}
    config_path=RESULTS/f"{name}.json"
    config_path.write_text(json.dumps(config,indent=2),encoding="utf-8")
    reports=TEST/"StrykerOutput"
    before=set(reports.rglob("mutation-report.json"))
    elapsed=run([tool,"--config-file",str(config_path)],RESULTS/f"{name}-stryker.log",cwd=TEST,timeout=1500)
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
    if not mutants:
        raise RuntimeError("No mutants produced")
    return elapsed,mutants

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--stryker",required=True)
    args=parser.parse_args()
    RESULTS.mkdir(exist_ok=False)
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
    report="\n".join(lines)+"\n"
    (RESULTS/"summary.md").write_text(report,encoding="utf-8")
    print(report)
    # These are known non-equivalent mutations with explicit regression tests.
    # A regression in their detection indicates an unreliable audit.
    sentinels=[
        ("ValueTreeInspection.cs","ArgumentNullException.ThrowIfNull(before);","Statement mutation",";"),
        ("ValueTreeInspection.cs","ArgumentNullException.ThrowIfNull(after);","Statement mutation",";"),
        ("InspectionRuntime.cs","if (ReferenceEquals(before, after)) yield break;","Statement mutation",";"),
        ("InspectionRuntime.cs","inspectAfter??=inspect;","CoalesceAssignmentExpression to SimpleAssignmentExpression mutation","inspectAfter=inspect"),
    ]
    for file,anchor,mutator,replacement in sentinels:
        source=(ROOT/"src/StructuralInspection"/file).read_text(encoding="utf-8")
        start=source.index("private static IEnumerable<Change> DiffKeyedCore<") if file=="InspectionRuntime.cs" else 0
        line=source[:source.index(anchor,start)].count("\n")+1
        found=[status for (f,location,m,r),status in mutants.items()
               if Path(f).name==file and json.loads(location)["start"]["line"]==line and m==mutator and r==replacement]
        if found!=["Killed"]:
            raise RuntimeError(f"Known mutation was not detected: {file}:{line} {mutator}: {found}")
