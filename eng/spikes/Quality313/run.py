"""指定したローカルパッケージだけを使い、監査時のコンソールアプリを再実行する。"""
from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import os
import shutil
import subprocess
import sys

ROOT = Path(__file__).resolve().parent


def run(package, work):
    print(sha256(package.read_bytes()).hexdigest(), package.name, flush=True)
    feed = work / "feed"
    feed.mkdir()
    shutil.copyfile(package, feed / package.name)
    (work / "NuGet.Config").write_text(
        '<configuration><packageSources><clear/><add key="candidate" value="feed"/>'
        '</packageSources></configuration>', encoding="utf-8")
    for source, project, sdk, targets in (
        ("first", "first/First.csproj", "11.0.101", ("net10.0", "net11.0")),
        ("semantics", "semantics/Check.csproj", "11.0.101", ("net10.0",)),
        ("semantics/lazy", "semantics/Check.csproj", "11.0.101", ("net10.0",)),
        ("semantics/markdown", "semantics/Check.csproj", "11.0.101", ("net10.0",)),
        ("stress", "stress/Stress.csproj", "10.0.405", ("net10.0",)),
    ):
        print(source, flush=True)
        app = work / source.replace("/", "-")
        app.mkdir()
        shutil.copy(ROOT / source / "Program.cs", app)
        shutil.copy(ROOT / project, app)
        (app / "global.json").write_text(
            json.dumps({"sdk": {"version": sdk, "rollForward": "disable"}}), encoding="utf-8")
        env = dict(PATH=os.environ["PATH"], HOME=str(app), NUGET_PACKAGES=str(app / "packages"),
                   DOTNET_ROOT=str(Path(shutil.which("dotnet")).resolve().parent),
                   LANG="C.UTF-8", DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1",
                   DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true")

        def dotnet(*args):
            subprocess.run(["dotnet", *args], cwd=app, env=env, check=True)

        dotnet("--version")
        dotnet("restore", "--configfile", str(work / "NuGet.Config"), "-warnaserror", "-v:q")
        dotnet("build", "-c", "Release", "--no-restore", "-warnaserror", "-v:q",
               "-p:UseSharedCompilation=false")
        for target in targets:
            print(target, flush=True)
            dotnet(f"bin/Release/{target}/{Path(project).stem}.dll")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit("python3 run.py <ローカルフィードのディレクトリ>")
    with TemporaryDirectory() as temporary:
        run(Path(sys.argv[1]) / "StructuralInspection.4.0.0-alpha.1.nupkg", Path(temporary))
