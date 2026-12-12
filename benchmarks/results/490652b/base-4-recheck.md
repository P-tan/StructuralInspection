# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | Diff enumerate | 7.809 | 18384 |
| generated | keyed | none | Inspect full traversal | 2644.863 | 4285120 |
| generated | keyed | last | Inspect full traversal | 2553.637 | 4285120 |
| reflection | keyed | none | Inspect full traversal | 2293.694 | 4023352 |
| reflection | keyed | last | Compare enumerate | 1176.831 | 518296 |
| reflection | keyed | last | Inspect full traversal | 2363.037 | 4023352 |
