"""同じ変異集合でFsCheck追加前後の検出力・実行コストを比較する。"""
from collections import Counter
from pathlib import Path
import argparse
import json
import statistics
import subprocess
import time

ROOT=Path(__file__).resolve().parent.parent
TEST=ROOT/"tests/StructuralInspection.Tests"
PROJECT=TEST/"StructuralInspection.Tests.csproj"
RESULTS=ROOT/"quality-cost-results"
EXCLUDE="FullyQualifiedName!~FsCheckQualityTests"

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

def ordinary():
    run(["dotnet","restore",str(PROJECT),"-warnaserror"],RESULTS/"restore.log")
    run(["dotnet","build",str(PROJECT),"-c","Release","--no-restore","-warnaserror"],RESULTS/"build.log")
    base=["dotnet","test",str(PROJECT),"-c","Release","--no-build","--no-restore"]
    modes={"without-fscheck":["--filter",EXCLUDE],"with-fscheck":[],"fscheck-only":["--filter","FullyQualifiedName~FsCheckQualityTests"]}
    times={key:[] for key in modes}
    # Warm one pass in each mode; alternate ordering to reduce warm-cache bias.
    for name,args in modes.items():
        run(base+args,RESULTS/f"{name}-warm.log")
    for i in range(3):
        for name in (list(modes) if i%2==0 else list(reversed(modes))):
            times[name].append(run(base+modes[name],RESULTS/f"{name}-{i}.log"))
    return times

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

def summarize(times,runs):
    lines=["# FsCheck / Stryker.NET コスト比較","",
        "通常テストはRelease・既存ビルド・3回のプロセス実時間の中央値（起動コスト込み）。",
        "| Test mode | 1 | 2 | 3 | Median (s) |","|---|---:|---:|---:|---:|"]
    for name,values in times.items():
        lines.append("| "+name+" | "+" | ".join(f"{v:.2f}" for v in values)+f" | {statistics.median(values):.2f} |")
    lines+=["","| Mutation mode | Wall (s) | Killed | Survived | NoCoverage | Timeout | Other | Killed/min |",
            "|---|---:|---:|---:|---:|---:|---:|---:|"]
    for name,(elapsed,mutants) in runs.items():
        c=Counter(mutants.values())
        lines.append(f"| {name} | {elapsed:.2f} | {c['Killed']} | {c['Survived']} | {c['NoCoverage']} | {c['Timeout']} | {sum(c.values())-sum(c[x] for x in ('Killed','Survived','NoCoverage','Timeout'))} | {60*c['Killed']/elapsed:.2f} |")
        lines.append("")
        lines.append(f"{name} statuses: "+json.dumps(dict(c),sort_keys=True))
    old=runs["without-fscheck"][1]
    new=runs["with-fscheck"][1]
    if old.keys()!=new.keys():
        raise RuntimeError("Mutant populations differ; cannot compare directly")
    added=[k for k in old if old[k] in ("Survived","NoCoverage") and new[k]=="Killed"]
    lost=[k for k in old if old[k]=="Killed" and new[k]!="Killed"]
    lines+=["",f"共通変異数: {len(old)}; 追加検出: {len(added)}; 検出喪失: {len(lost)}",
        "Timeout・CompileErrorはKilledと分離。全プロジェクトのMutation Scoreではない。",
        "各変異の状態と位置はJSON/HTMLを参照。"]
    return "\n".join(lines)+"\n"

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--stryker",required=True)
    parser.add_argument("--compare",action="store_true",help="Repeat the FsCheck cost experiment; default is one targeted audit.")
    args=parser.parse_args()
    RESULTS.mkdir(exist_ok=False)
    if not args.compare:
        elapsed,mutants=mutation(args.stryker,"targeted-audit",EXCLUDE)
        counts=Counter(mutants.values())
        evaluated=sum(counts[x] for x in ("Killed","Survived","NoCoverage","Timeout"))
        if evaluated==0:
            raise RuntimeError("No executable mutants")
        lines=["# Stryker targeted audit","",
               f"Wall time: {elapsed:.2f}s",
               f"Statuses: {json.dumps(dict(counts),sort_keys=True)}",
               f"Killed / executable: {counts['Killed']}/{evaluated} ({100*counts['Killed']/evaluated:.2f}%)",
               "", "| Status | File | Location | Mutation |", "|---|---|---|---|"]
        for (file,location,mutator,replacement),status in mutants.items():
            if status not in ("Survived","NoCoverage","Timeout"):
                continue
            loc=json.loads(location)["start"]
            lines.append(f"| {status} | {Path(file).name} | {loc['line']}:{loc['column']} | {mutator}: {replacement.replace('|',chr(92)+'|')} |")
        report="\n".join(lines)+"\n"
        (RESULTS/"summary.md").write_text(report,encoding="utf-8")
        print(report)
        raise SystemExit(0)
    times=ordinary()
    # Preserve ordinary-test timings even when a later mutation run fails.
    (RESULTS/"ordinary-times.json").write_text(json.dumps(times,indent=2),encoding="utf-8")
    print("通常テスト中央値（秒）: "+json.dumps({k:round(statistics.median(v),3) for k,v in times.items()}),flush=True)
    # Same checkout, runner, mutation level and source spans. Only the test filter changes.
    runs={}
    for name,filter_text in (("without-fscheck",EXCLUDE),("with-fscheck",None)):
        elapsed,mutants=mutation(args.stryker,name,filter_text)
        runs[name]=(elapsed,mutants)
        partial={"elapsed_seconds":elapsed,"statuses":dict(Counter(mutants.values()))}
        (RESULTS/f"{name}-metrics.json").write_text(json.dumps(partial,indent=2),encoding="utf-8")
        print(name+": "+json.dumps(partial),flush=True)
    report=summarize(times,runs)
    (RESULTS/"summary.md").write_text(report,encoding="utf-8")
    print(report)
