# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI v4 generated | Full | 171.860 | 154.139 | 412.462 | 29960 |
| 128 | none | SI v4 generated | Any | 136.968 | 113.522 | 288.129 | 29896 |
| 128 | none | SI v4 reflection | Full | 153.228 | 113.149 | 300.725 | 30144 |
| 128 | none | SI v4 reflection | Any | 65.875 | 54.651 | 174.849 | 29952 |
| 128 | first | SI v4 generated | Full | 56.512 | 50.738 | 86.180 | 33080 |
| 128 | first | SI v4 generated | Any | 12.295 | 10.556 | 13.469 | 24952 |
| 128 | first | SI v4 reflection | Full | 52.383 | 46.358 | 54.909 | 33136 |
| 128 | first | SI v4 reflection | Any | 11.523 | 9.998 | 20.238 | 24944 |
| 128 | last | SI v4 generated | Full | 51.617 | 45.675 | 59.055 | 33080 |
| 128 | last | SI v4 generated | Any | 55.414 | 43.021 | 64.858 | 32832 |
| 128 | last | SI v4 reflection | Full | 62.340 | 55.331 | 91.129 | 33136 |
| 128 | last | SI v4 reflection | Any | 54.462 | 49.687 | 59.965 | 32824 |
| 128 | sparse | SI v4 generated | Full | 64.274 | 52.657 | 72.693 | 40408 |
| 128 | sparse | SI v4 generated | Any | 11.235 | 10.669 | 13.401 | 24952 |
| 128 | sparse | SI v4 reflection | Full | 64.011 | 58.642 | 66.309 | 40464 |
| 128 | sparse | SI v4 reflection | Any | 12.105 | 10.659 | 17.113 | 24944 |
| 128 | all | SI v4 generated | Full | 88.590 | 77.068 | 108.083 | 85384 |
| 128 | all | SI v4 generated | Any | 11.458 | 10.315 | 13.067 | 24952 |
| 128 | all | SI v4 reflection | Full | 103.671 | 89.394 | 128.896 | 85440 |
| 128 | all | SI v4 reflection | Any | 10.898 | 10.142 | 12.495 | 24944 |
| 1024 | none | SI v4 generated | Full | 381.727 | 360.502 | 404.917 | 163352 |
| 1024 | none | SI v4 generated | Any | 373.393 | 322.641 | 397.984 | 163288 |
| 1024 | none | SI v4 reflection | Full | 390.725 | 363.472 | 397.547 | 163344 |
| 1024 | none | SI v4 reflection | Any | 416.038 | 349.591 | 429.398 | 163280 |
| 1024 | first | SI v4 generated | Full | 368.917 | 343.706 | 420.769 | 166472 |
| 1024 | first | SI v4 generated | Any | 68.579 | 51.999 | 87.461 | 88792 |
| 1024 | first | SI v4 reflection | Full | 460.750 | 408.538 | 807.169 | 166464 |
| 1024 | first | SI v4 reflection | Any | 44.495 | 38.114 | 46.416 | 88784 |
| 1024 | last | SI v4 generated | Full | 340.025 | 329.006 | 382.900 | 166472 |
| 1024 | last | SI v4 generated | Any | 358.059 | 323.864 | 403.683 | 166224 |
| 1024 | last | SI v4 reflection | Full | 386.712 | 369.462 | 394.255 | 166464 |
| 1024 | last | SI v4 reflection | Any | 343.969 | 325.371 | 370.548 | 166216 |
| 1024 | sparse | SI v4 generated | Full | 397.875 | 379.225 | 418.314 | 246176 |
| 1024 | sparse | SI v4 generated | Any | 43.164 | 40.579 | 60.462 | 88792 |
| 1024 | sparse | SI v4 reflection | Full | 397.137 | 388.041 | 483.898 | 246168 |
| 1024 | sparse | SI v4 reflection | Any | 45.717 | 40.494 | 48.150 | 88784 |
| 1024 | all | SI v4 generated | Full | 608.975 | 578.159 | 722.845 | 606032 |
| 1024 | all | SI v4 generated | Any | 44.813 | 42.310 | 47.663 | 88792 |
| 1024 | all | SI v4 reflection | Full | 610.528 | 598.108 | 643.558 | 606024 |
| 1024 | all | SI v4 reflection | Any | 42.473 | 40.823 | 47.163 | 88784 |
| 4096 | none | SI v4 generated | Full | 1605.894 | 1454.578 | 3868.931 | 644520 |
| 4096 | none | SI v4 generated | Any | 1436.934 | 1403.959 | 1596.547 | 644456 |
| 4096 | none | SI v4 reflection | Full | 1482.600 | 1349.562 | 1854.312 | 644512 |
| 4096 | none | SI v4 reflection | Any | 1463.631 | 1333.525 | 1692.675 | 644448 |
| 4096 | first | SI v4 generated | Full | 1439.438 | 1375.334 | 1544.041 | 647640 |
| 4096 | first | SI v4 generated | Any | 210.781 | 197.568 | 247.100 | 331496 |
| 4096 | first | SI v4 reflection | Full | 1479.181 | 1389.034 | 1557.456 | 647632 |
| 4096 | first | SI v4 reflection | Any | 222.855 | 208.651 | 741.872 | 331488 |
| 4096 | last | SI v4 generated | Full | 1565.013 | 1298.156 | 2019.900 | 647640 |
| 4096 | last | SI v4 generated | Any | 1356.722 | 1331.350 | 1581.578 | 647392 |
| 4096 | last | SI v4 reflection | Full | 1515.900 | 1402.981 | 1865.856 | 647632 |
| 4096 | last | SI v4 reflection | Any | 1502.491 | 1474.178 | 1569.891 | 647384 |
| 4096 | sparse | SI v4 generated | Full | 1688.247 | 1589.781 | 1837.447 | 974688 |
| 4096 | sparse | SI v4 generated | Any | 243.245 | 200.742 | 342.810 | 331496 |
| 4096 | sparse | SI v4 reflection | Full | 1749.325 | 1585.031 | 1785.237 | 974680 |
| 4096 | sparse | SI v4 reflection | Any | 219.633 | 202.616 | 1177.938 | 331488 |
| 4096 | all | SI v4 generated | Full | 3284.725 | 2254.625 | 4128.650 | 2414736 |
| 4096 | all | SI v4 generated | Any | 271.226 | 254.021 | 298.925 | 331496 |
| 4096 | all | SI v4 reflection | Full | 2887.481 | 2764.412 | 3240.006 | 2414728 |
| 4096 | all | SI v4 reflection | Any | 281.761 | 256.113 | 289.511 | 331488 |

## Feature probes (observed native events; no speed ranking for different semantics)
### key distinct from position
- SI v4 generated: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
- SI v4 reflection: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
### duplicate key
- SI v4 generated: threw ArgumentException
- SI v4 reflection: threw ArgumentException
### reorder only
- SI v4 generated: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- SI v4 reflection: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
### key insert/remove/change
- SI v4 generated: 4 native events
  - Removed: .Peaks[2] (<structural> -> <structural>)
  - Modified: .Peaks[3].Area (30 -> 31)
  - Added: .Peaks[4] (<structural> -> <structural>)
  - Reordered: .Peaks (<structural> -> <structural>)
- SI v4 reflection: 4 native events
  - Removed: .Peaks[2] (<structural> -> <structural>)
  - Modified: .Peaks[3].Area (30 -> 31)
  - Added: .Peaks[4] (<structural> -> <structural>)
  - Reordered: .Peaks (<structural> -> <structural>)
### empty collection
- SI v4 generated: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- SI v4 reflection: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
