"""fa6d6d8 の MatchPositions を抽出し、9件の単独変異を上限付きで検査する。"""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

# Stryker 5.2.0 の JSON から抽出。行と列は 1 始まり、末尾は含めない。
MUTATIONS = {
    "3889": (22, 15, 62, "!(b<before.Children.Count||a<after.Children.Count)"),
    "3893": (22, 40, 62, "a<=after.Children.Count"),
    "3896": (24, 16, 118, "!(a==after.Children.Count||b<before.Children.Count&&before.OriginalPosition(b)<after.OriginalPosition(a))"),
    "3897": (24, 16, 39, "a!=after.Children.Count"),
    "3903": (25, 17, 38, ";"),
    "3904": (25, 30, 33, "b--"),
    "3911": (27, 17, 38, ";"),
    "3913": (27, 33, 36, "a--"),
    "3914": (28, 18, 40, ";"),
}
SHA = "6e526f1297525b96c63f57d34dbea4144c574fca89c17d38a184c5cb273bfd26"


def check_report(path, source):
    found = {}
    for name, entry in json.loads(path.read_text(encoding="utf-8"))["files"].items():
        for m in entry["mutants"]:
            if m["status"] != "Timeout":
                continue
            start, end = m["location"]["start"], m["location"]["end"]
            if (not name.endswith("/InspectionComparison.cs") or entry["source"] != source
                    or start["line"] != end["line"] or m["id"] in found):
                raise ValueError("想定外の対象・範囲・ID")
            found[m["id"]] = start["line"], start["column"], end["column"], m["replacement"]
    if found != MUTATIONS:
        raise ValueError("9 件の位置または置換内容が監査記録と異なる")


def method(source, identifier):
    lines = source.splitlines()
    if identifier != "Original":
        line, start, end, replacement = MUTATIONS[identifier]
        text = lines[line - 1]
        lines[line - 1] = text[:start - 1] + replacement + text[end - 1:]
    # 19–30 行を抽出。yield を削除する変異でも必ず制限できるようループ内で監視。
    lines.insert(23, "            if (steps++ == 8) throw new Limit(b,a);")
    return "\n".join(lines[18:31]).replace(" MatchPositions(", f" Match{identifier}(")


DRIVER = r"""
class InspectionNode
{
    public class Group(int[] positions)
    {
        public IReadOnlyList<int> Children => positions;
        public int OriginalPosition(int slot) => positions[slot];
    }
}

class Probe
{
    class Limit(int b, int a) : Exception { public string State => $"({b},{a})"; }
    static int steps;
    static int[] Positions(int mask) => Enumerable.Range(0,4).Where(i => (mask & (1 << i)) != 0).ToArray();

    static void Run(string id, Func<InspectionNode.Group, InspectionNode.Group, IEnumerable<(int,int)>> match)
    {
        int correct = 0, wrong = 0, fault = 0, exceeded = 0;
        string first = "-";
        for (int b = 0; b < 16; b++)
        for (int a = 0; a < 16; a++)
        {
            int[] left = Positions(b), right = Positions(a);
            var expected = Positions(b | a).Select(i => (Array.IndexOf(left,i), Array.IndexOf(right,i)));
            steps = 0;
            try
            {
                var rows = match(new(left), new(right)).ToArray();
                if (rows.SequenceEqual(expected) && steps <= left.Length + right.Length) correct++;
                else wrong++;
            }
            catch (IndexOutOfRangeException) { fault++; }
            catch (Limit stop)
            {
                if (exceeded++ == 0) first = $"[{string.Join(',',left)}] [{string.Join(',',right)}] {stop.State}";
            }
        }
        Console.WriteLine($"{id} {correct} {wrong} {fault} {exceeded} {first}");
        if (id == "Original" ? correct != 256 : exceeded == 0) throw new Exception(id);
    }

    static void Main()
    {
        Console.WriteLine("id correct wrong indexError limit firstBefore firstAfter stateAfter8");
        CALLS
    }
    METHODS
}
"""

PROJECT = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
</Project>"""


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit("python3 probe.py InspectionComparison.cs [targeted-audit-mutation-report.json]")
    source = Path(sys.argv[1]).read_text(encoding="utf-8")
    if hashlib.sha256(source.encode()).hexdigest() != SHA:
        sys.exit("fa6d6d8 の InspectionComparison.cs を指定してください")
    if len(sys.argv) == 3:
        check_report(Path(sys.argv[2]), source)
    identifiers = ["Original", *MUTATIONS]
    methods = "\n".join(method(source, i) for i in identifiers)
    calls = "\n".join(f'Run("{i}", Match{i});' for i in identifiers)
    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder)
        (work / "Probe.csproj").write_text(PROJECT, encoding="utf-8")
        (work / "Program.cs").write_text(DRIVER.replace("METHODS", methods).replace("CALLS", calls), encoding="utf-8")
        (work / "NuGet.Config").write_text(
            "<configuration><packageSources><clear/></packageSources></configuration>", encoding="utf-8")
        env = dict(os.environ, HOME=folder, TMPDIR=folder, DOTNET_CLI_HOME=folder, NUGET_PACKAGES=str(work / "packages"),
                   DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1", DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE="true")
        subprocess.run(["dotnet", "build", "-c", "Release", "-p:UseSharedCompilation=false",
                        "--configfile", "NuGet.Config", "-v:q"], cwd=work, env=env,
                       check=True, timeout=120, stdout=sys.stderr)
        subprocess.run(["dotnet", "bin/Release/net10.0/Probe.dll"], cwd=work, env=env,
                       check=True, timeout=10)


if __name__ == "__main__":
    main()
