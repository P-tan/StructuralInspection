Baseline API generation: V4
Baseline commit: 830d3913e2ad13db112bfc127b85d25947da5d5a
Candidate commit: 34bc22d69eca4c59ba0e029b490e5a95c1e54e3b
SDK: 11.0.101

## baseline (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| False | 0 | False | 12290 | 34130.66 | 32435864 |
| False | 0 | True | 1 | 1144.08 | 439784 |
| False | 1 | False | 12290 | 58820.08 | 32436344 |
| False | 1 | True | 4 | 8224.12 | 11695272 |
| False | 4096 | False | 12290 | 64218.74 | 33641104 |
| False | 4096 | True | 8194 | 39300.48 | 29388744 |
| True | 0 | False | 12290 | 33719.60 | 32436048 |
| True | 0 | True | 1 | 1230.52 | 439968 |
| True | 1 | False | 12290 | 58962.14 | 32436528 |
| True | 1 | True | 4 | 17087.20 | 11695456 |
| True | 4096 | False | 12290 | 68601.72 | 33641288 |
| True | 4096 | True | 8194 | 41370.96 | 29388928 |

## candidate (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| False | 0 | False | 12290 | 26362.36 | 23812472 |
| False | 0 | True | 1 | 1089.86 | 438480 |
| False | 1 | False | 12290 | 26663.14 | 23812952 |
| False | 1 | True | 4 | 1163.18 | 449064 |
| False | 4096 | False | 12290 | 29305.58 | 25017712 |
| False | 4096 | True | 8194 | 21619.42 | 19536320 |
| True | 0 | False | 12290 | 27982.58 | 23812656 |
| True | 0 | True | 1 | 1202.84 | 438664 |
| True | 1 | False | 12290 | 25117.58 | 23813136 |
| True | 1 | True | 4 | 1177.94 | 449248 |
| True | 4096 | False | 12290 | 30159.12 | 25017896 |
| True | 4096 | True | 8194 | 18906.44 | 19536504 |

## candidate (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| True | 0 | True | 1 | 1513.60 | 438664 |
| True | 0 | False | 12290 | 26189.62 | 23812656 |
| True | 1 | True | 4 | 1271.82 | 449248 |
| True | 1 | False | 12290 | 26627.78 | 23813136 |
| True | 4096 | True | 8194 | 20033.94 | 19536504 |
| True | 4096 | False | 12290 | 27218.00 | 25017896 |
| False | 0 | True | 1 | 1239.02 | 438480 |
| False | 0 | False | 12290 | 25807.22 | 23812472 |
| False | 1 | True | 4 | 1161.82 | 449064 |
| False | 1 | False | 12290 | 26136.40 | 23812952 |
| False | 4096 | True | 8194 | 20061.36 | 19536320 |
| False | 4096 | False | 12290 | 28180.04 | 25017712 |

## baseline (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| True | 0 | True | 1 | 1224.36 | 439968 |
| True | 0 | False | 12290 | 58237.32 | 32436048 |
| True | 1 | True | 4 | 16975.66 | 11695456 |
| True | 1 | False | 12290 | 59431.42 | 32436528 |
| True | 4096 | True | 8194 | 38789.76 | 29388928 |
| True | 4096 | False | 12290 | 33333.06 | 33641288 |
| False | 0 | True | 1 | 1203.56 | 439784 |
| False | 0 | False | 12290 | 61168.48 | 32435864 |
| False | 1 | True | 4 | 8251.20 | 11695272 |
| False | 1 | False | 12290 | 59250.82 | 32436344 |
| False | 4096 | True | 8194 | 38666.86 | 29388744 |
| False | 4096 | False | 12290 | 35141.58 | 33641104 |
