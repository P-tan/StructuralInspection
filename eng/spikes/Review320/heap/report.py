"""Count selected runtime types in dotnet-gcdump text reports."""
import collections
import re
import sys

targets = [
    "Group", "Scalar", "StructuralInspection.AlignmentNode",
    "StructuralInspection.InspectionPath", "StructuralInspection.MemberLayout",
    "Page<StructuralInspection.InspectionNode>", "Page<StructuralInspection.AlignmentNode>",
]
for filename in sys.argv[1:]:
    counts = collections.Counter()
    with open(filename) as rows:
        for line in rows:
            match = re.fullmatch(r"\s*[\d,]+\s+([\d,]+)  (.+?)  \[StructuralInspection.dll\]\s*", line)
            if match:
                count, name = match.groups()
                counts[name] += int(count.replace(",", ""))
    print(filename)
    for name in targets:
        print(f"{counts[name]:8}  {name}")
