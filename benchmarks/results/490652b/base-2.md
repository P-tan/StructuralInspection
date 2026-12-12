# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI v4 reflection | Full | 180.411 | 154.333 | 330.353 | 31728 |
| 128 | none | SI v4 reflection | Any | 337.768 | 180.491 | 364.143 | 31664 |
| 128 | none | SI v4 generated | Full | 248.219 | 143.252 | 269.447 | 31160 |
| 128 | none | SI v4 generated | Any | 128.207 | 71.073 | 194.512 | 30968 |
| 128 | first | SI v4 reflection | Full | 48.055 | 46.150 | 59.666 | 34848 |
| 128 | first | SI v4 reflection | Any | 10.973 | 10.592 | 12.663 | 26656 |
| 128 | first | SI v4 generated | Full | 46.902 | 44.968 | 51.263 | 34344 |
| 128 | first | SI v4 generated | Any | 10.977 | 10.383 | 29.582 | 26216 |
| 128 | last | SI v4 reflection | Full | 49.994 | 48.973 | 50.824 | 34784 |
| 128 | last | SI v4 reflection | Any | 49.283 | 47.927 | 50.831 | 34536 |
| 128 | last | SI v4 generated | Full | 49.660 | 47.851 | 51.953 | 34344 |
| 128 | last | SI v4 generated | Any | 48.933 | 47.722 | 49.401 | 34096 |
| 128 | sparse | SI v4 reflection | Full | 53.874 | 52.876 | 56.738 | 43648 |
| 128 | sparse | SI v4 reflection | Any | 13.231 | 10.537 | 18.078 | 26656 |
| 128 | sparse | SI v4 generated | Full | 52.630 | 50.018 | 56.049 | 43976 |
| 128 | sparse | SI v4 generated | Any | 14.759 | 11.653 | 23.853 | 26216 |
| 128 | all | SI v4 reflection | Full | 117.805 | 88.798 | 156.845 | 103344 |
| 128 | all | SI v4 reflection | Any | 11.177 | 10.992 | 11.403 | 26656 |
| 128 | all | SI v4 generated | Full | 98.430 | 89.204 | 146.180 | 111032 |
| 128 | all | SI v4 generated | Any | 10.982 | 10.356 | 11.531 | 26216 |
| 1024 | none | SI v4 reflection | Full | 349.502 | 335.092 | 399.794 | 164928 |
| 1024 | none | SI v4 reflection | Any | 346.384 | 330.220 | 374.977 | 164864 |
| 1024 | none | SI v4 generated | Full | 415.031 | 357.041 | 747.462 | 164424 |
| 1024 | none | SI v4 generated | Any | 348.927 | 328.759 | 370.644 | 164360 |
| 1024 | first | SI v4 reflection | Full | 350.009 | 337.759 | 366.782 | 168176 |
| 1024 | first | SI v4 reflection | Any | 41.861 | 39.821 | 43.945 | 90496 |
| 1024 | first | SI v4 generated | Full | 348.688 | 339.986 | 380.211 | 167736 |
| 1024 | first | SI v4 generated | Any | 40.785 | 40.322 | 43.046 | 90056 |
| 1024 | last | SI v4 reflection | Full | 347.181 | 331.305 | 620.827 | 168176 |
| 1024 | last | SI v4 reflection | Any | 347.019 | 334.491 | 369.136 | 167928 |
| 1024 | last | SI v4 generated | Full | 447.056 | 393.169 | 813.925 | 167736 |
| 1024 | last | SI v4 generated | Any | 370.314 | 348.970 | 393.913 | 167488 |
| 1024 | sparse | SI v4 reflection | Full | 404.139 | 399.255 | 438.241 | 260936 |
| 1024 | sparse | SI v4 reflection | Any | 44.270 | 38.550 | 55.510 | 90496 |
| 1024 | sparse | SI v4 generated | Full | 397.036 | 362.723 | 417.166 | 267024 |
| 1024 | sparse | SI v4 generated | Any | 45.523 | 42.950 | 46.924 | 90056 |
| 1024 | all | SI v4 reflection | Full | 684.748 | 671.528 | 826.062 | 738680 |
| 1024 | all | SI v4 reflection | Any | 43.286 | 39.651 | 81.756 | 90496 |
| 1024 | all | SI v4 generated | Full | 673.814 | 649.962 | 696.856 | 803712 |
| 1024 | all | SI v4 generated | Any | 40.211 | 38.697 | 42.049 | 90056 |
| 4096 | none | SI v4 reflection | Full | 1439.481 | 1380.031 | 1556.428 | 646096 |
| 4096 | none | SI v4 reflection | Any | 1507.619 | 1376.800 | 1697.838 | 646032 |
| 4096 | none | SI v4 generated | Full | 1418.409 | 1385.756 | 1476.556 | 645592 |
| 4096 | none | SI v4 generated | Any | 1455.612 | 1389.825 | 1499.253 | 645528 |
| 4096 | first | SI v4 reflection | Full | 1479.481 | 1450.028 | 1636.391 | 649344 |
| 4096 | first | SI v4 reflection | Any | 227.370 | 203.512 | 361.874 | 333200 |
| 4096 | first | SI v4 generated | Full | 1546.891 | 1468.147 | 1710.731 | 648904 |
| 4096 | first | SI v4 generated | Any | 225.466 | 205.064 | 243.670 | 332760 |
| 4096 | last | SI v4 reflection | Full | 1429.828 | 1345.072 | 1552.828 | 649344 |
| 4096 | last | SI v4 reflection | Any | 1465.959 | 1374.400 | 1533.866 | 649096 |
| 4096 | last | SI v4 generated | Full | 1502.975 | 1376.763 | 4614.600 | 648904 |
| 4096 | last | SI v4 generated | Any | 1439.297 | 1416.600 | 1584.059 | 648656 |
| 4096 | sparse | SI v4 reflection | Full | 1774.131 | 1599.375 | 2080.356 | 1028744 |
| 4096 | sparse | SI v4 reflection | Any | 203.706 | 188.893 | 252.299 | 333200 |
| 4096 | sparse | SI v4 generated | Full | 1614.263 | 1533.850 | 1806.906 | 1054480 |
| 4096 | sparse | SI v4 generated | Any | 207.777 | 196.103 | 219.034 | 332760 |
| 4096 | all | SI v4 reflection | Full | 3699.650 | 2527.713 | 4139.500 | 2940600 |
| 4096 | all | SI v4 reflection | Any | 266.302 | 259.725 | 291.527 | 333200 |
| 4096 | all | SI v4 generated | Full | 3489.169 | 3351.394 | 12200.769 | 3202240 |
| 4096 | all | SI v4 generated | Any | 267.238 | 235.887 | 359.006 | 332760 |

## Feature probes (observed native events; no speed ranking for different semantics)
### key distinct from position
- SI v4 reflection: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
- SI v4 generated: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
### duplicate key
- SI v4 reflection: threw ArgumentException
- SI v4 generated: threw ArgumentException
### reorder only
- SI v4 reflection: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- SI v4 generated: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
### key insert/remove/change
- SI v4 reflection: 4 native events
  - Removed: .Peaks[2] (<structural> -> <structural>)
  - Modified: .Peaks[3].Area (30 -> 31)
  - Added: .Peaks[4] (<structural> -> <structural>)
  - Reordered: .Peaks (<structural> -> <structural>)
- SI v4 generated: 4 native events
  - Removed: .Peaks[2] (<structural> -> <structural>)
  - Modified: .Peaks[3].Area (30 -> 31)
  - Added: .Peaks[4] (<structural> -> <structural>)
  - Reordered: .Peaks (<structural> -> <structural>)
### empty collection
- SI v4 reflection: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- SI v4 generated: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
