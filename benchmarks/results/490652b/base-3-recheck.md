# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | Diff enumerate | 8.164 | 18384 |
| generated | keyed | none | Inspect full traversal | 2665.113 | 4285120 |
| generated | keyed | last | Inspect full traversal | 2748.562 | 4285120 |
| reflection | keyed | none | Inspect full traversal | 2335.181 | 4023352 |
| reflection | keyed | last | Compare enumerate | 1228.197 | 518408 |
| reflection | keyed | last | Inspect full traversal | 2289.650 | 4023352 |
