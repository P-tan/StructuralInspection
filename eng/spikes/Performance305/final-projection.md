Baseline API generation: V4
Baseline commit: 830d3913e2ad13db112bfc127b85d25947da5d5a
Candidate commit: d5d7a586904be749d18095d0323ac3f8adf465eb
SDK: 11.0.101

## baseline (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| False | 0 | False | 12290 | 32667.24 | 32435864 |
| False | 0 | True | 1 | 1186.14 | 439784 |
| False | 1 | False | 12290 | 58211.96 | 32436344 |
| False | 1 | True | 4 | 8206.42 | 11695272 |
| False | 4096 | False | 12290 | 63178.72 | 33641104 |
| False | 4096 | True | 8194 | 37419.40 | 29388744 |
| True | 0 | False | 12290 | 32063.06 | 32436048 |
| True | 0 | True | 1 | 1279.50 | 439968 |
| True | 1 | False | 12290 | 56828.56 | 32436528 |
| True | 1 | True | 4 | 8625.64 | 11695456 |
| True | 4096 | False | 12290 | 63735.10 | 33641288 |
| True | 4096 | True | 8194 | 37174.56 | 29388928 |

## candidate (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| False | 0 | False | 12290 | 22727.80 | 23812520 |
| False | 0 | True | 1 | 1176.06 | 438528 |
| False | 1 | False | 12290 | 24679.68 | 23813000 |
| False | 1 | True | 4 | 1113.30 | 449112 |
| False | 4096 | False | 12290 | 27812.80 | 25017760 |
| False | 4096 | True | 8194 | 19036.02 | 19536368 |
| True | 0 | False | 12290 | 25199.68 | 23812704 |
| True | 0 | True | 1 | 1156.58 | 438712 |
| True | 1 | False | 12290 | 24378.98 | 23813184 |
| True | 1 | True | 4 | 1257.28 | 449296 |
| True | 4096 | False | 12290 | 24492.66 | 25017944 |
| True | 4096 | True | 8194 | 18133.98 | 19536552 |

## candidate (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| True | 0 | True | 1 | 1099.58 | 438712 |
| True | 0 | False | 12290 | 25858.68 | 23812704 |
| True | 1 | True | 4 | 1155.40 | 449296 |
| True | 1 | False | 12290 | 25272.46 | 23813184 |
| True | 4096 | True | 8194 | 21837.52 | 19536552 |
| True | 4096 | False | 12290 | 28602.04 | 25017944 |
| False | 0 | True | 1 | 1081.52 | 438528 |
| False | 0 | False | 12290 | 25812.14 | 23812520 |
| False | 1 | True | 4 | 1371.24 | 449112 |
| False | 1 | False | 12290 | 25393.36 | 23813000 |
| False | 4096 | True | 8194 | 21687.04 | 19536368 |
| False | 4096 | False | 12290 | 26886.70 | 25017760 |

## baseline (N=4096)
| Reflection | Changes | Changes only | Rows | Median µs | Median B |
|---|---:|---|---:|---:|---:|
| True | 0 | True | 1 | 1264.92 | 439968 |
| True | 0 | False | 12290 | 58714.84 | 32436048 |
| True | 1 | True | 4 | 11294.82 | 11695456 |
| True | 1 | False | 12290 | 55299.74 | 32436528 |
| True | 4096 | True | 8194 | 39147.32 | 29388928 |
| True | 4096 | False | 12290 | 34611.88 | 33641288 |
| False | 0 | True | 1 | 1133.06 | 439784 |
| False | 0 | False | 12290 | 59382.02 | 32435864 |
| False | 1 | True | 4 | 8578.30 | 11695272 |
| False | 1 | False | 12290 | 57665.52 | 32436344 |
| False | 4096 | True | 8194 | 40174.44 | 29388744 |
| False | 4096 | False | 12290 | 35777.60 | 33641104 |
