"""Repository and packed-package checks. Standard-library Python; pinned .NET tool."""
from pathlib import Path
import json
import hashlib
import os
import re
import subprocess
import sys
import tempfile
import zipfile
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
ID = "StructuralInspection"
SEMVER = re.compile(r"(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9a-z-]+(?:\.[0-9a-z-]+)*))?\Z")

def require(condition, message):
    if not condition:
        raise SystemExit(message)

def parse(value):
    m = SEMVER.fullmatch(value) if isinstance(value, str) else None
    require(m is not None, "Invalid canonical NuGet SemVer: " + str(value))
    pre = m[4]
    if pre:
        require(all(not x.isdigit() or len(x) == 1 or x[0] != "0" for x in pre.split(".")), "Leading zero in prerelease")
    return tuple(int(m[i]) for i in (1, 2, 3)), pre

def version():
    return ET.parse(ROOT / "Directory.Build.props").getroot().findtext("./PropertyGroup/Version")

def precedence(value):
    core, pre = parse(value)
    identifiers = tuple((0, int(x)) if x.isdigit() else (1, x)
                        for x in pre.split(".")) if pre else ()
    return core, pre is None, identifiers

def baseline_for(current, tags, exclude_current=False):
    core, _ = parse(current)
    versions = [t[1:] for t in tags if SEMVER.fullmatch(t[1:])]
    if versions:
        require(precedence(current) >= max(map(precedence, versions)),
                "Version regresses behind a release tag")
    stable = sorted((parse(v)[0], v) for v in versions if parse(v)[1] is None)
    candidates = [v for c, v in stable if c[0] == core[0] and c <= core and
                  (core[0] >= 1 or c == core) and not (exclude_current and v == current)]
    return candidates[-1] if candidates else None

def baseline(current, exclude_current=False):
    tags = subprocess.check_output(["git", "tag", "--list", "v*"], cwd=ROOT, text=True).splitlines()
    return baseline_for(current, tags, exclude_current)

def compatibility_baseline_for(current, tags, first_supported_major):
    candidate = baseline_for(current, tags)
    return candidate if parse(current)[0][0] >= first_supported_major else None

def compatibility_baseline(current):
    policy = json.loads((ROOT / "eng/release-policy.json").read_text())
    first = policy["firstCompatibilityMajor"]
    require(type(first) is int and first >= 1, "Invalid firstCompatibilityMajor")
    tags = subprocess.check_output(["git", "tag", "--list", "v*"], cwd=ROOT, text=True).splitlines()
    return compatibility_baseline_for(current, tags, first)

def verify_baseline_package(package, prior):
    require(package.is_file(), f"Missing compatibility baseline: {package}")
    with zipfile.ZipFile(package) as archive:
        nuspec = ET.fromstring(archive.read(ID + ".nuspec"))
        metadata = next(n for n in nuspec if n.tag.split("}")[-1] == "metadata")
        fields = {n.tag.split("}")[-1]: n.text for n in metadata}
        require(fields.get("id") == ID and fields.get("version") == prior,
                "Compatibility baseline package identity/version mismatch")
    return package

def source_baseline_commit(prior, policy, tag_commit):
    pinned = policy.get("sourceOnlyBaselines", {}).get(prior)
    require(pinned is not None and pinned == tag_commit,
            "Release package missing; no matching approved source-only baseline")
    return pinned

def compatibility_package(prior, work):
    name = f"{ID}.{prior}.nupkg"
    directory = os.environ.get("STRUCTURALINSPECTION_BASELINE_DIR")
    if directory is not None:
        require(bool(directory), "Empty explicit baseline directory")
        print("Compatibility baseline: explicitly supplied trusted package", flush=True)
        return verify_baseline_package(Path(directory).resolve() / name, prior)

    tag = "v" + prior
    tag_commit = subprocess.check_output(
        ["git", "rev-parse", "--verify", "refs/tags/" + tag + "^{commit}"],
        cwd=ROOT, text=True).strip()
    policy = json.loads((ROOT / "eng/release-policy.json").read_text())
    release = json.loads(subprocess.check_output(
        ["gh", "api", f"repos/P-tan/StructuralInspection/releases/tags/{tag}"],
        cwd=ROOT, text=True, encoding="utf-8"))
    require(release["tag_name"] == tag and not release["draft"] and not release["prerelease"],
            "Compatibility baseline is not the expected stable release")
    assets = [a for a in release["assets"] if a["name"] == name]
    require(len(assets) <= 1, "Ambiguous compatibility baseline asset")
    output = work / "baseline"
    output.mkdir()
    package = output / name
    if assets:
        asset = assets[0]
        require(asset["state"] == "uploaded", "Compatibility asset is not uploaded")
        run("gh", "release", "download", tag, "--repo", "P-tan/StructuralInspection",
            "--pattern", name, "--dir", str(output))
        digest = asset.get("digest")
        if digest:
            require(digest == "sha256:" + hashlib.sha256(package.read_bytes()).hexdigest(),
                    "Compatibility baseline asset digest mismatch")
        print(f"Compatibility baseline: released package {tag}", flush=True)
    else:
        commit = source_baseline_commit(prior, policy, tag_commit)
        source = work / "baseline-source"
        run("git", "worktree", "add", "--detach", str(source), commit)
        try:
            props = ET.parse(source / "Directory.Build.props").getroot()
            require(props.findtext("./PropertyGroup/Version") == prior,
                    "Source baseline version mismatch")
            subprocess.run(["dotnet", "pack", "src/StructuralInspection/StructuralInspection.csproj",
                            "-c", "Release", "-o", str(output), "-warnaserror"],
                           cwd=source, check=True)
        finally:
            run("git", "worktree", "remove", "--force", str(source))
        print(f"Compatibility baseline: source reconstruction {tag} ({commit}), not distributed bytes",
              flush=True)
    return verify_baseline_package(package, prior)

def validate_version(current):
    core, pre = parse(current)
    approved = json.loads((ROOT / "eng/release-policy.json").read_text())["approvedStableMajor"]
    require(type(approved) is int and approved >= 0, "Invalid approvedStableMajor")
    require(pre is not None or core[0] <= approved, "Stable major requires explicit readiness approval")
    baseline(current)
    return core, pre

def validate():
    current = version()
    core, pre = validate_version(current)
    if 1 <= core[0] < 3 and pre is None:
        project = ET.parse(ROOT/"src/StructuralInspection/StructuralInspection.csproj").getroot()
        dependency = next((node.attrib["Version"] for node in project.iter("PackageReference")
                           if node.attrib.get("Include") == "ValueCollections"), "")
        dep_core, dep_pre = parse(dependency)
        require(dep_core[0] >= 1 and dep_pre is None,
                "Stable StructuralInspection requires stable ValueCollections 1.0.0 or later")
    if core[0] >= 3:
        project = ET.parse(ROOT/"src/StructuralInspection/StructuralInspection.csproj").getroot()
        require(not any(n.attrib.get("Include", "").lower() == "valuecollections" for n in project.iter("PackageReference")),
                "v3 core must not reference ValueCollections")
    require(re.search(r"^## " + re.escape(current) + r"\s*$", (ROOT / "CHANGELOG.md").read_text(), re.M), "Missing version heading in CHANGELOG.md")
    props = ET.parse(ROOT / "Directory.Build.props").getroot()
    require(props.findtext("./PropertyGroup/TreatWarningsAsErrors") == "true", "Warnings must be errors")
    for project in [*ROOT.rglob("*.csproj"), *ROOT.rglob("Directory.Build.props"), *ROOT.rglob("Directory.Build.targets")]:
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

SKILL_ROOT = "skills/structuralinspection/"
SKILL_REFERENCES = ("contracts.md", "entrypoints.md", "source-generator.md", "reflection.md", "inspection.md", "results.md",
                    "projection.md", "presentation.md", "localization.md", "diagnostics.md")
SKILL_FILES = {SKILL_ROOT+"SKILL.md", *(SKILL_ROOT+"references/"+name for name in SKILL_REFERENCES)}

def validate_skill(archive):
    require({n for n in archive.namelist() if n.startswith("skills/") and not n.endswith("/")} == SKILL_FILES,
            "Unexpected or missing packaged skill files")
    source_files = {p.relative_to(ROOT).as_posix() for p in (ROOT / SKILL_ROOT).rglob("*") if p.is_file()}
    require(source_files == SKILL_FILES, "Unexpected or missing source Skill files")
    docs = {}
    for name in sorted(SKILL_FILES):
        require(archive.read(name) == (ROOT / name).read_bytes(), f"Packaged skill differs: {name}")
        docs[name] = archive.read(name).decode("utf-8").replace("\r\n", "\n")
    skill = docs[SKILL_ROOT+"SKILL.md"]
    require(skill.startswith("---\nname: structuralinspection\ndescription: ") and "\n---\n" in skill,
            "Invalid skill frontmatter")
    for name in SKILL_REFERENCES:
        if name != "contracts.md":
            require("](references/"+name+")" in skill, f"Missing capability link: {name}")
    # Resolve local links from every packaged document. Do not depend on repo-only files.
    import posixpath
    for name, content in docs.items():
        for link in re.findall(r"\]\(([^)\s]+)\)", content):
            target = link.split("#", 1)[0]
            if not target or ":" in target:
                continue
            require(posixpath.normpath(posixpath.join(posixpath.dirname(name), target)) in docs,
                    f"Broken packaged Skill link: {name} -> {link}")
    examples = []
    expected_counts = {"source-generator.md": 1, "reflection.md": 1, "inspection.md": 1, "projection.md": 1,
                       "presentation.md": 2, "localization.md": 1, "results.md": 1}
    require(not re.findall(r"^\x60\x60\x60csharp\n(.*?)^\x60\x60\x60\s*$", skill, re.M | re.S),
            "Entry-point Skill must defer full examples to capability references")
    for name in SKILL_REFERENCES:
        content = docs[SKILL_ROOT+"references/"+name]
        found = re.findall(r"^\x60\x60\x60csharp\n(.*?)^\x60\x60\x60\s*$", content, re.M | re.S)
        require(len(found) == expected_counts.get(name, 0), f"Unexpected example count: {name}")
        examples.extend(found)
    localization = docs[SKILL_ROOT+"references/localization.md"]
    resources = dict(re.findall(r"^### (Labels(?:\.ja)?\.resx)\n\n\x60\x60\x60xml\n(.*?)^\x60\x60\x60\s*$", localization, re.M | re.S))
    require(set(resources) == {"Labels.resx", "Labels.ja.resx"}, "Missing packaged Skill resource example files")
    for xml in resources.values():
        ET.fromstring(xml)
    require(not any(n.lower().startswith(("build/", "buildtransitive/", "buildmultitargeting/", "tools/"))
                    and not n.endswith("/") for n in archive.namelist()),
            "Package must not install build or script hooks")
    return examples, resources

def package():
    current = version()
    package = ROOT/"artifacts"/f"{ID}.{current}.nupkg"
    require(package.is_file(), f"Missing {package}")
    frameworks = ("net10.0", "net11.0")
    skill_examples = None
    skill_resources = {}
    documented_ids = None
    with zipfile.ZipFile(package) as archive:
        if parse(current)[0][0] >= 3:
            nuspec = ET.fromstring(archive.read(ID+".nuspec"))
            require(not any(n.attrib.get("id", "").lower() == "valuecollections" for n in nuspec.iter() if n.tag.split("}")[-1] == "dependency"),
                    "v3 package must not depend on ValueCollections")
            if parse(current)[0][0] >= 4:
                readme = archive.read("README.md").decode("utf-8").replace("\r\n", "\n")
                example = (ROOT/"examples/QuickStart/Program.cs").read_text().strip()
                fence = chr(96)*3
                require(fence+"csharp\n"+example+"\n"+fence in readme, "Packaged QuickStart differs from executable example")
                for link in re.findall(r"\]\(([^)\s]+)\)", readme):
                    target = link.split("#", 1)[0]
                    require(not target or target.startswith("https://") or target in archive.namelist(),
                            f"Packaged README link has no target: {target}")
            skill_examples, skill_resources = validate_skill(archive)
        for tfm in frameworks:
            require(f"lib/{tfm}/{ID}.dll" in archive.namelist(), f"Missing {tfm} assembly")
            if parse(current)[0][0] >= 3:
                xml_path = f"lib/{tfm}/{ID}.xml"
                require(xml_path in archive.namelist(), f"Missing {tfm} XML documentation")
                xml_bytes = archive.read(xml_path)
                document = ET.fromstring(xml_bytes)
                require(document.findtext("./assembly/name") == ID, f"Wrong {tfm} documentation assembly")
                entries = list(document.iter("member"))
                members = {m.attrib.get("name") for m in entries}
                require(None not in members and len(entries) == len(members),
                        f"Invalid or duplicate {tfm} documentation member ID")
                require(len(members) > 100, f"Unexpectedly sparse {tfm} XML documentation")
                built_xml = ROOT / "src" / ID / "bin" / "Release" / tfm / (ID + ".xml")
                require(built_xml.is_file() and built_xml.read_bytes() == xml_bytes,
                        f"Packed {tfm} XML differs from the compiler output")
                if documented_ids is None:
                    documented_ids = members
                else:
                    require(documented_ids == members, "Documentation surface differs between target frameworks")
                print(f"Verified {tfm}: {len(members)} XML member IDs, exact compiler output", flush=True)
                for name in ("T:StructuralInspection.InspectionNode", "T:StructuralInspection.Comparison",
                             "T:StructuralInspection.ProjectedNode", "T:StructuralInspection.ProjectionConfiguration",
                             "T:StructuralInspection.PresentationConfiguration", "T:StructuralInspection.ReflectionInspection",
                             "T:StructuralInspection.Generated.GeneratedSchema`1"):
                    require(name in members, f"Missing {tfm} XML member: {name}")
    prior = compatibility_baseline(current)
    run("dotnet", "tool", "restore")
    with tempfile.TemporaryDirectory() as directory:
        work = Path(directory)
        previous = package
        if prior:
            previous = compatibility_package(prior, work)
        else:
            print("No supported same-major compatibility baseline; validating current package only.", flush=True)
        args = ["dotnet","tool","run","apicompat","package",str(package),"--baseline-package",str(previous),"--enable-rule-cannot-change-parameter-name"]
        if prior and parse(current)[0][0]>=1 and parse(current)[0][:2]==parse(prior)[0][:2]:
            args.append("--enable-strict-mode-for-baseline-validation")
        run(*args)
        project = work/"QuickStart.csproj"
        project.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFrameworks>{";".join(frameworks)}</TargetFrameworks><OutputType>Exe</OutputType><RootNamespace>SkillExamples</RootNamespace><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable><TreatWarningsAsErrors>true</TreatWarningsAsErrors></PropertyGroup><ItemGroup><PackageReference Include="{ID}" Version="[{current}]"/></ItemGroup></Project>')
        config = work/"nuget.config"
        config.write_text(f"""<configuration>
  <packageSources>
    <clear/>
    <add key="local" value="{ROOT / "artifacts"}"/>
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json"/>
  </packageSources>
  <auditSources>
    <clear/>
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json"/>
  </auditSources>
  <packageSourceMapping>
    <packageSource key="local"><package pattern="{ID}"/></packageSource>
    <packageSource key="nuget.org"><package pattern="*"/></packageSource>
  </packageSourceMapping>
</configuration>
""")
        (work/"Program.cs").write_text((ROOT/"examples/QuickStart/Program.cs").read_text())
        run("dotnet","restore",str(project),"--configfile",str(config),"--packages",str(work/"packages"),"-warnaserror")
        run("dotnet","build",str(project),"-c","Release","--no-restore","-warnaserror")
        for tfm in frameworks:
            run("dotnet","run","--project",str(project),"-f",tfm,"-c","Release","--no-build")
        if skill_examples is not None:
            # Discover the actual restored version in the explicitly selected
            # custom NuGet cache. Simulate only user-initiated installation
            # into an isolated directory, never into the real user's project.
            import shutil
            restored = work/"packages"/ID.lower()/current.lower()/"skills"/"structuralinspection"
            expected = {name.removeprefix(SKILL_ROOT) for name in SKILL_FILES}
            require({p.relative_to(restored).as_posix() for p in restored.rglob("*") if p.is_file()} == expected,
                    "Restored Skill files missing or unexpected")
            with tempfile.TemporaryDirectory() as staging:
                installed = Path(staging)/".agents"/"skills"/"structuralinspection"
                shutil.copytree(restored, installed)
                for relative in expected:
                    original = ROOT/"skills"/"structuralinspection"/relative
                    require((installed/relative).read_bytes() == original.read_bytes(),
                            f"Restored/installed Skill differs: {relative}")
                require("](references/entrypoints.md)" in (installed/"SKILL.md").read_text(encoding="utf-8"),
                        "Installed Skill reference missing")
            print("Verified Skill discovery in custom restore cache and explicit isolated installation.", flush=True)
            for filename, xml in skill_resources.items():
                (work/filename).write_text(xml, encoding="utf-8")
            for i, example in enumerate(skill_examples, 1):
                print(f"Compile/run packaged Skill example {i}/{len(skill_examples)}", flush=True)
                (work/"Program.cs").write_text(example, encoding="utf-8")
                run("dotnet","build",str(project),"-c","Release","--no-restore","-warnaserror")
                for tfm in frameworks:
                    run("dotnet","run","--project",str(project),"-f",tfm,"-c","Release","--no-build")

            for name, source in (
                ("FieldTree", ROOT/"examples/FieldTree/Program.cs"),
                ("ViewComparison", ROOT/"examples/ViewComparison/Program.cs"),
                ("PeakReport", ROOT/"examples/PeakReport/Program.cs"),
                ("MeasurementReport", ROOT/"examples/MeasurementReport/Program.cs"),
                ("AggregateReport", ROOT/"examples/AggregateReport/Program.cs"),
                ("DynamicReport", ROOT/"examples/DynamicReport/Program.cs"),
                ("ReportReview", ROOT/"examples/ReportReview/Program.cs"),
                ("ReflectionScenario", ROOT/"eng/skill-evaluation/review/ReflectionScenario.cs"),
            ):
                print(f"Compile/run package scenario: {name}", flush=True)
                (work/"Program.cs").write_text(source.read_text(encoding="utf-8"), encoding="utf-8")
                run("dotnet","build",str(project),"-c","Release","--no-restore","-warnaserror")
                for tfm in frameworks:
                    run("dotnet","run","--project",str(project),"-f",tfm,"-c","Release","--no-build")

if __name__ == "__main__":
    require(sys.argv[1:] in ([], ["--package"]), "Unknown arguments")
    validate()
    if sys.argv[1:]:
        package()
