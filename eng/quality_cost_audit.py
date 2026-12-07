"""Stryker重点監査と、移行時のみ実施するPBTの同一条件比較。"""
from collections import Counter
from pathlib import Path
import argparse
import json
import statistics
import subprocess
import time
import xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parent.parent
TEST=ROOT/"tests/StructuralInspection.Tests"
PROJECT=TEST/"StructuralInspection.Tests.csproj"
RESULTS=ROOT/"quality-cost-results"
EXCLUDE="FullyQualifiedName!~QualityProperties.Random_baseline"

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

def compare_pbt():
    run(["dotnet","restore",str(PROJECT),"-warnaserror"],RESULTS/"restore.log")
    run(["dotnet","build",str(PROJECT),"-c","Release","--no-restore","-warnaserror"],RESULTS/"build.log")
    base=["dotnet","test",str(PROJECT),"-c","Release","--no-build","--no-restore"]
    modes={"random":"FullyQualifiedName~QualityProperties.Random_baseline",
           "fscheck":"FullyQualifiedName~QualityProperties.Mixed_nested_models_obey_equality_inverse_and_backend_parity"}
    times={name:[] for name in modes}
    def measure(name,label):
        folder=RESULTS/f"{name}-{label}"
        folder.mkdir()
        wall=run(base+["--filter",modes[name],"--logger","trx;LogFileName=result.trx","--results-directory",str(folder)],
                 RESULTS/f"{name}-{label}.log")
        trx=ET.parse(folder/"result.trx").getroot()
        results=trx.findall(".//{*}UnitTestResult")
        if len(results)!=1 or results[0].attrib["outcome"]!="Passed":
            raise RuntimeError(f"Expected one successful test: {name}")
        duration=results[0].attrib["duration"]
        hours,minutes,seconds=duration.split(":")
        case_seconds=int(hours)*3600+int(minutes)*60+float(seconds)
        print(f"{name}-{label}: test body {case_seconds:.4f}s",flush=True)
        return {"wall":wall,"test":case_seconds}
    for name in modes:
        measure(name,"warm")
    for i in range(5):
        for name in (list(modes) if i%2==0 else list(reversed(modes))):
            times[name].append(measure(name,str(i)))
    (RESULTS/"pbt-times.json").write_text(json.dumps(times,indent=2),encoding="utf-8")
    lines=["# PBT実行時間比較（144ケース×4設定、同じProperty本体）","",
           "| Mode | CLI wall median (s) | TRX test median (s) |","|---|---:|---:|"]
    for name,values in times.items():
        lines.append(f"| {name} | {statistics.median(v['wall'] for v in values):.4f} | {statistics.median(v['test'] for v in values):.4f} |")
    lines+=["","入力の分布は同一の範囲・構造、乱数列自体は異なる。TRXの時間は生成・アサーション・runnerを含む。"]
    return "\n".join(lines)+"\n"

def mutation(tool,name,filter_text=None):
    config={"stryker-config":{"project":"StructuralInspection.csproj","configuration":"Release",
        "target-framework":"net10.0","test-runner":"vstest","mutation-level":"Standard",
        "coverage-analysis":"perTest","concurrency":2,"mutate":scope(),
        "reporters":["json","html","cleartext"],"thresholds":{"high":80,"low":60,"break":0}}}
    if filter_text:
        config["stryker-config"]["test-case-filter"]=filter_text
    config_path=RESULTS/f"{name}.json"
    config_path.write_text(json.dumps(config,indent=2),encoding="utf-8")
    reports=TEST/"StrykerOutput"
    before=set(reports.rglob("mutation-report.json"))
    elapsed=run([tool,"--config-file",str(config_path)],RESULTS/f"{name}-stryker.log",cwd=TEST,timeout=720)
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
    parser.add_argument("--compare-pbt",action="store_true",help="Compare the temporary baseline before removing it.")
    args=parser.parse_args()
    RESULTS.mkdir(exist_ok=False)
    comparison=compare_pbt() if args.compare_pbt else ""
    if comparison:
        (RESULTS/"pbt-summary.md").write_text(comparison,encoding="utf-8")
        print(comparison,flush=True)
    elapsed,mutants=mutation(args.stryker,"targeted-audit",EXCLUDE)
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
    report=comparison+"\n".join(lines)+"\n"
    (RESULTS/"summary.md").write_text(report,encoding="utf-8")
    print(report)
