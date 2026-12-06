"""Repository and packed-package checks. Standard-library Python; pinned .NET tool."""
from pathlib import Path
import json
import os
import re
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
ID = "StructuralInspection"
SEMVER = re.compile(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9a-z-]+(?:\.[0-9a-z-]+)*))?\Z")

def require(condition, message):
    if not condition:
        raise SystemExit(message)

def parse(value):
    m = SEMVER.fullmatch(value)
    require(m is not None, "Invalid canonical NuGet SemVer: " + value)
    pre = m[4]
    if pre:
        require(all(not x.isdigit() or len(x) == 1 or x[0] != "0" for x in pre.split(".")), "Leading zero in prerelease")
    return tuple(int(m[i]) for i in (1, 2, 3)), pre

def version():
    return ET.parse(ROOT / "Directory.Build.props").getroot().findtext("./PropertyGroup/Version")

def baseline(current):
    core, pre = parse(current)
    tags = subprocess.check_output(["git", "tag", "--list", "v*"], cwd=ROOT, text=True).splitlines()
    stable = sorted((parse(t[1:])[0], t[1:]) for t in tags if SEMVER.fullmatch(t[1:]) and "-" not in t)
    if stable:
        require(core >= stable[-1][0], "Version regresses behind latest stable tag")
        require(not (core == stable[-1][0] and pre), "Prerelease cannot follow its stable version")
    candidates = [v for c, v in stable if c[0] == core[0] and c <= core and (core[0] >= 1 or c == core)]
    return candidates[-1] if candidates else None

def validate():
    current = version()
    core, pre = parse(current)
    approved = json.loads((ROOT / "eng/release-policy.json").read_text())["approvedStableMajor"]
    require(type(approved) is int and approved >= 0, "Invalid approvedStableMajor")
    require(pre is not None or core[0] <= approved, "Stable major requires explicit readiness approval")
    baseline(current)
    require(re.search(r"^## " + re.escape(current) + r"\s*$", (ROOT / "CHANGELOG.md").read_text(), re.M), "Missing version heading in CHANGELOG.md")
    props = ET.parse(ROOT / "Directory.Build.props").getroot()
    require(props.findtext("./PropertyGroup/TreatWarningsAsErrors") == "true", "Warnings must be errors")
    for project in ROOT.rglob("*.csproj"):
        if any(p in ("obj", "bin") for p in project.parts):
            continue
        for node in ET.parse(project).getroot().iter():
            if node.tag in ("NoWarn", "WarningsNotAsErrors", "TreatWarningsAsErrors"):
                require(node.tag == "TreatWarningsAsErrors" and node.text == "true", f"Warning policy override: {project}")
    readme = (ROOT / "README.md").read_text()
    example = (ROOT / "examples/QuickStart/Program.cs").read_text().strip()
    fence = chr(96)*3
    require(fence+"csharp\n"+example+"\n"+fence in readme, "README QuickStart differs from executable example")
    for file in [ROOT/"README.md", ROOT/"AGENTS.md", *sorted((ROOT/"docs").glob("*.md"))]:
        content = re.sub(r"^"+fence+r".*?^"+fence+r"\s*$", "", file.read_text(), flags=re.M|re.S)
        for link in re.findall(r"\]\(([^)\s]+)\)", content):
            target = link.split("#",1)[0]
            if not target or ":" in target or target.startswith("/"):
                continue
            require((file.parent/target).exists(), f"Broken local link in {file.relative_to(ROOT)}: {target}")
    print("Repository policy passed:", current, flush=True)

def run(*args):
    subprocess.run(args, cwd=ROOT, check=True)

def package():
    current = version()
    package = ROOT/"artifacts"/f"{ID}.{current}.nupkg"
    require(package.is_file(), f"Missing {package}")
    prior = baseline(current)
    run("dotnet", "tool", "restore")
    with tempfile.TemporaryDirectory() as directory:
        work = Path(directory)
        previous = package
        if prior:
            previous = work/f"{ID}.{prior}.nupkg"
            run("gh","release","download","v"+prior,"--repo",os.environ["GITHUB_REPOSITORY"],"--pattern",previous.name,"--dir",str(work))
        args = ["dotnet","tool","run","apicompat","package",str(package),"--baseline-package",str(previous),"--enable-rule-cannot-change-parameter-name"]
        if prior and parse(current)[0][0]>=1 and parse(current)[0][:2]==parse(prior)[0][:2]:
            args.append("--enable-strict-mode-for-baseline-validation")
        run(*args)
        project = work/"QuickStart.csproj"
        project.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup><ItemGroup><PackageReference Include="{ID}" Version="[{current}]"/></ItemGroup></Project>')
        config = work/"nuget.config"
        config.write_text(f'<configuration><packageSources><clear/><add key="local" value="{ROOT / "artifacts"}"/><add key="github" value="https://nuget.pkg.github.com/P-tan/index.json"/><add key="nuget.org" value="https://api.nuget.org/v3/index.json"/></packageSources><packageSourceMapping><packageSource key="local"><package pattern="{ID}"/></packageSource><packageSource key="github"><package pattern="ValueCollections"/></packageSource><packageSource key="nuget.org"><package pattern="*"/></packageSource></packageSourceMapping></configuration>')
        (work/"Program.cs").write_text((ROOT/"examples/QuickStart/Program.cs").read_text())
        run("dotnet","restore",str(project),"--configfile",str(config),"--packages",str(work/"packages"),"-warnaserror")
        run("dotnet","build",str(project),"-c","Release","--no-restore","-warnaserror")
        run("dotnet","run","--project",str(project),"-c","Release","--no-build")

if __name__ == "__main__":
    require(sys.argv[1:] in ([], ["--package"]), "Unknown arguments")
    validate()
    if sys.argv[1:]:
        package()
