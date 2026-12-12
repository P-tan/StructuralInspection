"""位置照合の変更後も残る7つの変異を、隔離した作業ツリーで個別に検査。"""
from pathlib import Path
import subprocess

source = Path("src/StructuralInspection/V3/InspectionComparison.cs")
original = source.read_text()
condition = 'a == right || b < left && before.OriginalPosition(b) < after.OriginalPosition(a)'
cases = {
    3896: (condition, f'!({condition})'),
    3897: ('a == right ||', 'a != right ||'),
    3903: ('yield return (b++, -1);', '{}'),
    3904: ('yield return (b++, -1);', 'yield return (b--, -1);'),
    3911: ('yield return (-1, a++);', '{}'),
    3913: ('yield return (-1, a++);', 'yield return (-1, a--);'),
    3914: ('yield return (b++, a++);', '{}'),
}
def run(case):
    process = subprocess.run(['dotnet','test','tests/StructuralInspection.Tests','--no-restore','-c','Release','-f','net10.0',
        '-warnaserror','--filter','FullyQualifiedName~Sparse_position_changes_preserve'],
        stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, timeout=180)
    summary = [s.strip() for s in process.stdout.splitlines() if 'Position matching did not consume' in s or 'Passed!' in s or 'Failed!' in s]
    print(case, process.returncode, *summary, flush=True)
    if (case and (process.returncode != 1 or 'Failed!' not in process.stdout)) or (not case and (process.returncode != 0 or 'Passed!' not in process.stdout)):
        print(process.stdout[-1200:])
        raise RuntimeError(case)
try:
    for case, (old, new) in cases.items():
        assert original.count(old) == 1
        source.write_text(original.replace(old,new))
        run(case)
finally:
    source.write_text(original)
run(0)
