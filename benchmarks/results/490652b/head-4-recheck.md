# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | Diff enumerate | 6.964 | 16928 |
| generated | keyed | none | Inspect full traversal | 2333.681 | 3497960 |
| generated | keyed | last | Inspect full traversal | 2306.912 | 3497960 |
| reflection | keyed | none | Inspect full traversal | 2658.162 | 3498144 |
| reflection | keyed | last | Compare enumerate | 1086.422 | 516346 |
| reflection | keyed | last | Inspect full traversal | 2258.050 | 3498144 |
