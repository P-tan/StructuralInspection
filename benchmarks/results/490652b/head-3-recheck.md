# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | Diff enumerate | 7.208 | 16928 |
| generated | keyed | none | Inspect full traversal | 2388.025 | 3497960 |
| generated | keyed | last | Inspect full traversal | 2425.238 | 3497960 |
| reflection | keyed | none | Inspect full traversal | 2186.700 | 3498144 |
| reflection | keyed | last | Compare enumerate | 1117.219 | 516320 |
| reflection | keyed | last | Inspect full traversal | 2581.919 | 3498144 |
