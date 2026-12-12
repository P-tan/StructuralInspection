"""Extend の 2 オーバーロードと現行版を、ローカルパッケージから比較する。"""
import argparse
import pathlib
import subprocess
import tempfile
import re
import shutil

here = pathlib.Path(__file__).resolve().parent
root = here.parents[2]
args = argparse.ArgumentParser()
args.add_argument("--configfile", type=pathlib.Path)
args.add_argument("--build", default="767dc31")
options = args.parse_args()
config = ["--configfile", str(options.configfile.resolve())] if options.configfile else []


def execute(cwd, *cmd):
    subprocess.run(cmd, cwd=cwd, check=True)


def package(base, unified):
    target = base / "tree"
    target.mkdir(parents=True)
    archive = base / "source.tar"
    execute(root, "git", "archive", options.build, "--output", archive,
            "src", "examples", "Directory.Build.props", "skills", "nuget.config")
    execute(target, "tar", "xf", archive)
    project = target / "src/StructuralInspection"
    catalog = project / "FieldCatalog.cs"
    if unified:
        old = catalog.read_text()
        assert old.count("ExtendElement") == 2
        catalog.write_text(old.replace("ExtendElement", "Extend"))
    execute(project, "dotnet", "restore", "-warnaserror", *config)
    execute(project, "dotnet", "pack", "-c", "Release", "-warnaserror", "--no-restore",
            "-o", base / "feed")


def verify(base, unified, previous):
    local = base / "nuget.config"
    local.write_text("<configuration><packageSources><clear/></packageSources></configuration>")
    for example in ["ViewComparison", "DynamicReport", "PeakReport", "Probe"]:
        app = base / example
        app.mkdir()
        shutil.copy(here / "Consumer.csproj", app)
        src = here / "Probe.cs" if example == "Probe" else base / "tree/examples" / example / "Program.cs"
        source = src.read_text()
        if unified:
            source = source.replace("ExtendElement", "Extend")
        (app / "Program.cs").write_text(source)
        execute(app, "dotnet", "restore", "--configfile", local, "-s", base / "feed", "--packages", base / "cache", "-warnaserror")
        build = ["dotnet", "build", "-c", "Release", "--no-restore", "-warnaserror"]
        execute(app, *build)
        for framework in ["net10.0", "net11.0"]:
            out = subprocess.check_output(["dotnet", f"bin/Release/{framework}/Consumer.dll"], cwd=app)
            key = (example, framework)
            assert out and previous.setdefault(key, out) == out
            print(base.name, example, framework, "OK", flush=True)
        if example == "Probe":
            failure = subprocess.run([*build, "-f", "net10.0", "-p:DefineConstants=INVALID"], cwd=app,
                                     capture_output=True, text=True)
            errors = sorted(set(re.findall(r"Program.cs\((\d+),\d+\): error (CS\d+)", failure.stdout)))
            assert failure.returncode and len(set(line for line, _ in errors)) == 3, failure.stdout
            assert previous.setdefault("errors", errors) == errors, errors
            print(base.name, "negative", errors, flush=True)


def main():
    (here / "artifacts").mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(dir=here / "artifacts") as tmp:
        previous = {}
        for unified in (False, True):
            target = pathlib.Path(tmp) / ("unified" if unified else "current")
            package(target, unified)
            verify(target, unified, previous)


if __name__ == "__main__":
    main()
