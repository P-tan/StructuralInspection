# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI v4 reflection | Full | 163.137 | 148.673 | 296.004 | 30144 |
| 128 | none | SI v4 reflection | Any | 194.956 | 131.564 | 428.110 | 30080 |
| 128 | none | SI v4 generated | Full | 205.021 | 130.232 | 246.941 | 29960 |
| 128 | none | SI v4 generated | Any | 54.232 | 50.933 | 58.022 | 29896 |
| 128 | first | SI v4 reflection | Full | 55.580 | 50.828 | 59.029 | 33072 |
| 128 | first | SI v4 reflection | Any | 10.677 | 9.913 | 10.957 | 24944 |
| 128 | first | SI v4 generated | Full | 52.133 | 49.533 | 55.769 | 33080 |
| 128 | first | SI v4 generated | Any | 11.015 | 10.005 | 11.480 | 24952 |
| 128 | last | SI v4 reflection | Full | 50.475 | 48.613 | 54.225 | 33136 |
| 128 | last | SI v4 reflection | Any | 47.342 | 45.068 | 55.435 | 32824 |
| 128 | last | SI v4 generated | Full | 63.974 | 47.151 | 158.012 | 33080 |
| 128 | last | SI v4 generated | Any | 46.836 | 46.310 | 52.187 | 32832 |
| 128 | sparse | SI v4 reflection | Full | 55.204 | 50.008 | 55.545 | 40464 |
| 128 | sparse | SI v4 reflection | Any | 10.460 | 9.430 | 11.057 | 24944 |
| 128 | sparse | SI v4 generated | Full | 51.670 | 49.410 | 55.471 | 40408 |
| 128 | sparse | SI v4 generated | Any | 10.383 | 10.081 | 11.267 | 24952 |
| 128 | all | SI v4 reflection | Full | 83.465 | 81.260 | 85.493 | 85440 |
| 128 | all | SI v4 reflection | Any | 10.370 | 10.053 | 10.919 | 24944 |
| 128 | all | SI v4 generated | Full | 82.310 | 79.875 | 150.442 | 85384 |
| 128 | all | SI v4 generated | Any | 9.861 | 9.821 | 10.150 | 24952 |
| 1024 | none | SI v4 reflection | Full | 331.805 | 317.109 | 344.527 | 163344 |
| 1024 | none | SI v4 reflection | Any | 330.452 | 322.667 | 389.903 | 163280 |
| 1024 | none | SI v4 generated | Full | 326.913 | 320.450 | 347.734 | 163352 |
| 1024 | none | SI v4 generated | Any | 323.936 | 317.373 | 644.473 | 163288 |
| 1024 | first | SI v4 reflection | Full | 371.688 | 327.873 | 708.722 | 166464 |
| 1024 | first | SI v4 reflection | Any | 40.489 | 38.984 | 41.867 | 88784 |
| 1024 | first | SI v4 generated | Full | 347.447 | 324.214 | 375.497 | 166472 |
| 1024 | first | SI v4 generated | Any | 40.997 | 38.236 | 43.912 | 88792 |
| 1024 | last | SI v4 reflection | Full | 349.343 | 324.188 | 374.076 | 166464 |
| 1024 | last | SI v4 reflection | Any | 346.039 | 324.046 | 352.913 | 166216 |
| 1024 | last | SI v4 generated | Full | 339.691 | 326.134 | 376.151 | 166472 |
| 1024 | last | SI v4 generated | Any | 362.600 | 317.475 | 748.463 | 166224 |
| 1024 | sparse | SI v4 reflection | Full | 367.570 | 346.020 | 398.758 | 246168 |
| 1024 | sparse | SI v4 reflection | Any | 38.517 | 37.043 | 41.919 | 88784 |
| 1024 | sparse | SI v4 generated | Full | 375.073 | 350.345 | 719.384 | 246176 |
| 1024 | sparse | SI v4 generated | Any | 44.215 | 40.275 | 46.247 | 88792 |
| 1024 | all | SI v4 reflection | Full | 605.972 | 590.061 | 629.300 | 606024 |
| 1024 | all | SI v4 reflection | Any | 38.194 | 36.933 | 40.870 | 88848 |
| 1024 | all | SI v4 generated | Full | 595.042 | 586.138 | 918.417 | 606032 |
| 1024 | all | SI v4 generated | Any | 39.801 | 37.930 | 40.209 | 88792 |
| 4096 | none | SI v4 reflection | Full | 1411.719 | 1346.706 | 1505.588 | 644512 |
| 4096 | none | SI v4 reflection | Any | 1455.706 | 1343.388 | 1487.972 | 644448 |
| 4096 | none | SI v4 generated | Full | 1421.841 | 1395.388 | 1444.188 | 644520 |
| 4096 | none | SI v4 generated | Any | 1421.550 | 1388.475 | 1537.706 | 644456 |
| 4096 | first | SI v4 reflection | Full | 1389.787 | 1382.487 | 1501.588 | 647632 |
| 4096 | first | SI v4 reflection | Any | 218.859 | 188.533 | 815.352 | 331488 |
| 4096 | first | SI v4 generated | Full | 1507.641 | 1359.156 | 1958.797 | 647640 |
| 4096 | first | SI v4 generated | Any | 210.450 | 196.966 | 229.681 | 331496 |
| 4096 | last | SI v4 reflection | Full | 1767.138 | 1497.819 | 2305.659 | 647632 |
| 4096 | last | SI v4 reflection | Any | 1632.725 | 1498.806 | 2299.162 | 647384 |
| 4096 | last | SI v4 generated | Full | 2009.588 | 1496.081 | 2258.738 | 647640 |
| 4096 | last | SI v4 generated | Any | 1595.606 | 1426.588 | 3345.031 | 647392 |
| 4096 | sparse | SI v4 reflection | Full | 1697.713 | 1653.625 | 1818.731 | 974680 |
| 4096 | sparse | SI v4 reflection | Any | 222.270 | 202.920 | 693.286 | 331488 |
| 4096 | sparse | SI v4 generated | Full | 1798.112 | 1749.237 | 4228.031 | 974688 |
| 4096 | sparse | SI v4 generated | Any | 246.941 | 218.970 | 265.613 | 331496 |
| 4096 | all | SI v4 reflection | Full | 3019.325 | 2425.150 | 5363.950 | 2414728 |
| 4096 | all | SI v4 reflection | Any | 266.366 | 243.910 | 340.293 | 331488 |
| 4096 | all | SI v4 generated | Full | 3241.838 | 2348.650 | 4206.925 | 2414736 |
| 4096 | all | SI v4 generated | Any | 271.772 | 244.817 | 299.732 | 331496 |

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
