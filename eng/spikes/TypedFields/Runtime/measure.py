"""Run with python3 measure.py. Report medians of three fresh .NET processes per case."""
import argparse
import os
from pathlib import Path
from statistics import median
import subprocess

HERE = Path(__file__).resolve().parent
os.chdir(HERE)
ENV = {**os.environ, "DOTNET_TieredCompilation": "0"}


def model(width):
    # A nonselected getter must never be evaluated, even in the widest model.
    unused = "".join(f"    public int Unused{i} => throw new InvalidOperationException();\n"
                     for i in range(1, width))
    Path("obj").mkdir(exist_ok=True)
    Path("obj/Model.g.cs").write_text(
        "#if SI_SCOPED_ROWS\n[TypedSpike.GenerateTypedFields]\n#endif\n"
        '[StructuralInspection.GenerateFieldCatalog("runtime")]\n'
        "public sealed partial class Model\n{\n"
        "    public int Amount { get; init; }\n" + unused + "}\n")


def run(width):
    output = subprocess.check_output(
        ["dotnet", "bin/Release/net10.0/Runtime.dll", str(width)], env=ENV, text=True)
    return list(map(int, output.split()))


parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--no-dependencies", action="store_true",
                    help="Reuse a restored Runtime project and existing Release runtime and generator.")
options = parser.parse_args()
print("width mode first-select-B select+prepare-B/op ns/op read-B/op ns/op compare-B/op ns/op")
for width in (10, 100, 500):
    model(width)
    for mode, name in (("Manual", "manual"), ("A", "A"), ("Scoped", "A+")):
        args = ["dotnet", "build", "Runtime.csproj", "-c", "Release", "-warnaserror", f"-p:Mode={mode}"]
        if options.no_dependencies or width != 10 or mode != "Manual":
            args += ["--no-restore", "--no-dependencies"]
        else:
            args += ["--source", "https://api.nuget.org/v3/index.json"]
        result = subprocess.run(args, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        if result.returncode:
            raise SystemExit(result.stdout)
        trials = [run(width) for _ in range(3)]
        print(width, name, *map(median, zip(*trials)), flush=True)
