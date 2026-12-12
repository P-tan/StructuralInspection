"""Build all three programs against one runtime. No timing or AI requests."""
import os
from pathlib import Path
import re
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
os.chdir(HERE)
MODES = ("Original", "Compact", "Bound", "Scoped")
DLL = "bin/Release/net10.0/Trial.dll"


def preprocess(source, mode):
    enabled = {"SI_BOUND_ROWS": mode == "Bound", "SI_SCOPED_ROWS": mode == "Scoped"}
    output = []
    keep = True
    for line in source.splitlines():
        if line.startswith(("#if ", "#elif ")):
            if line.startswith("#if "):
                matched = False
            keep = not matched and any(enabled[name] for name in line.split(" ", 1)[1].split(" || "))
            matched |= keep
        elif line == "#else":
            keep = not matched
        elif line == "#endif":
            keep = True
        else:
            output.append(line if keep else "")
            continue
        output.append("")
    return "\n".join(output)


def build(sample, mode, negative=False):
    result = subprocess.run(
        ["dotnet", "build", "Trial.csproj", "--no-restore", "-c", "Release", "-warnaserror",
         f"-p:Sample={sample}", f"-p:Mode={mode}", f"-p:Negative={str(negative).lower()}"],
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    if sample == "Collisions":
        errors = {line for line in result.stdout.splitlines() if ": error " in line}
        if (not result.returncode or len(errors) != 2 or
                not all(any(f"Collisions.cs({n}," in line and ": error SI001:" in line
                            and message in line for line in errors)
                        for n, message in [(5, "nested name"), (8, "row helper")])):
            raise SystemExit(f"Unexpected collision diagnostics\n{result.stdout}")
        print("Two name collisions rejected on the model declarations", flush=True)
        return
    if not negative:
        if result.returncode:
            raise SystemExit(result.stdout)
        return
    source = preprocess(Path("Negative.cs").read_text(), mode)
    expected = {(str(i), m[1]) for i, line in enumerate(source.splitlines(), 1)
                if (m := re.search(r"// (CS\d+)", line))}
    actual = set(re.findall(r"Negative.cs\((\d+),\d+\): error (CS\d+)", result.stdout))
    errors = {line for line in result.stdout.splitlines() if ": error " in line}
    if not result.returncode or not expected or expected != actual or len(errors) != len(expected):
        raise SystemExit(f"Expected only {expected}\n{result.stdout}")
    print(f"{mode}: {len(expected)} invalid uses rejected as expected", flush=True)


def size(sample, mode):
    path = HERE.parents[2] / "examples" / sample / "Program.cs" if mode == "Original" else Path(sample+".cs")
    text = preprocess(path.read_text(), mode)
    lines = [s.strip() for s in text.splitlines() if s.strip() and not s.lstrip().startswith("//")]
    return len(lines), sum(map(len, lines))


with tempfile.TemporaryDirectory() as temp:
    surface = Path(temp) / "api.txt"
    print("sample mode lines chars exported-types properties+methods+operators")
    for sample in ("PeakReport", "MeasurementReport", "DynamicReport"):
        for mode in MODES:
            build(sample, mode)
            output = subprocess.check_output(["dotnet", DLL], env={**os.environ, "TRIAL_SURFACE": str(surface)})
            if mode == "Original":
                original = output
            if output != original:
                raise SystemExit(f"Output mismatch: {sample} {mode}")
            api = surface.read_text().splitlines()
            types = sum(line.startswith("type ") for line in api)
            print(sample, mode, *size(sample, mode), types, len(api)-types, flush=True)
            if os.getenv("SHOW_API"):
                print("\n".join(api))
    for mode in MODES[1:]:
        build("Cases", mode)
        subprocess.run(["dotnet", DLL], check=True)
        build("Cases", mode, negative=True)
    build("Collisions", "Scoped")
