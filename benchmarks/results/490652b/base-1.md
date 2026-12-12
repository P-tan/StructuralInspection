# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI v4 generated | Full | 154.089 | 152.005 | 354.915 | 31160 |
| 128 | none | SI v4 generated | Any | 229.679 | 174.839 | 292.395 | 31096 |
| 128 | none | SI v4 reflection | Full | 142.724 | 126.837 | 293.185 | 31728 |
| 128 | none | SI v4 reflection | Any | 98.436 | 54.877 | 117.900 | 31536 |
| 128 | first | SI v4 generated | Full | 51.172 | 47.877 | 60.879 | 34344 |
| 128 | first | SI v4 generated | Any | 12.380 | 11.423 | 16.920 | 26216 |
| 128 | first | SI v4 reflection | Full | 54.654 | 48.321 | 62.777 | 34912 |
| 128 | first | SI v4 reflection | Any | 14.002 | 11.387 | 18.185 | 26656 |
| 128 | last | SI v4 generated | Full | 48.273 | 46.160 | 55.767 | 34344 |
| 128 | last | SI v4 generated | Any | 55.945 | 48.615 | 62.162 | 34096 |
| 128 | last | SI v4 reflection | Full | 50.562 | 47.953 | 52.717 | 34848 |
| 128 | last | SI v4 reflection | Any | 55.341 | 48.681 | 62.529 | 34536 |
| 128 | sparse | SI v4 generated | Full | 61.433 | 57.100 | 116.356 | 43976 |
| 128 | sparse | SI v4 generated | Any | 14.205 | 10.580 | 43.058 | 26216 |
| 128 | sparse | SI v4 reflection | Full | 58.529 | 56.171 | 113.321 | 43712 |
| 128 | sparse | SI v4 reflection | Any | 11.765 | 10.615 | 18.750 | 26656 |
| 128 | all | SI v4 generated | Full | 95.268 | 87.550 | 97.037 | 111032 |
| 128 | all | SI v4 generated | Any | 11.849 | 11.494 | 15.690 | 26216 |
| 128 | all | SI v4 reflection | Full | 106.819 | 94.078 | 110.189 | 103344 |
| 128 | all | SI v4 reflection | Any | 11.880 | 11.586 | 13.488 | 26656 |
| 1024 | none | SI v4 generated | Full | 352.271 | 335.242 | 384.555 | 164424 |
| 1024 | none | SI v4 generated | Any | 352.823 | 336.188 | 575.642 | 164360 |
| 1024 | none | SI v4 reflection | Full | 356.523 | 332.773 | 392.023 | 164928 |
| 1024 | none | SI v4 reflection | Any | 357.242 | 334.833 | 397.148 | 164864 |
| 1024 | first | SI v4 generated | Full | 422.751 | 329.520 | 565.692 | 167736 |
| 1024 | first | SI v4 generated | Any | 45.917 | 42.113 | 59.731 | 90056 |
| 1024 | first | SI v4 reflection | Full | 395.615 | 336.078 | 673.044 | 168176 |
| 1024 | first | SI v4 reflection | Any | 45.395 | 41.769 | 127.538 | 90496 |
| 1024 | last | SI v4 generated | Full | 377.033 | 350.492 | 422.186 | 167736 |
| 1024 | last | SI v4 generated | Any | 366.089 | 337.606 | 376.872 | 167488 |
| 1024 | last | SI v4 reflection | Full | 363.402 | 352.578 | 419.162 | 168176 |
| 1024 | last | SI v4 reflection | Any | 352.298 | 320.082 | 396.263 | 167928 |
| 1024 | sparse | SI v4 generated | Full | 442.255 | 400.205 | 468.234 | 267024 |
| 1024 | sparse | SI v4 generated | Any | 44.319 | 40.540 | 55.897 | 90056 |
| 1024 | sparse | SI v4 reflection | Full | 474.619 | 359.931 | 660.628 | 260936 |
| 1024 | sparse | SI v4 reflection | Any | 49.720 | 40.043 | 79.028 | 90496 |
| 1024 | all | SI v4 generated | Full | 708.850 | 686.625 | 778.406 | 803712 |
| 1024 | all | SI v4 generated | Any | 44.552 | 40.273 | 55.670 | 90056 |
| 1024 | all | SI v4 reflection | Full | 734.316 | 675.481 | 776.761 | 738680 |
| 1024 | all | SI v4 reflection | Any | 41.225 | 38.206 | 47.885 | 90560 |
| 4096 | none | SI v4 generated | Full | 1492.769 | 1315.181 | 1838.956 | 645592 |
| 4096 | none | SI v4 generated | Any | 1605.419 | 1364.112 | 1660.800 | 645528 |
| 4096 | none | SI v4 reflection | Full | 1723.544 | 1581.963 | 1858.213 | 646096 |
| 4096 | none | SI v4 reflection | Any | 1555.562 | 1348.500 | 2121.750 | 646032 |
| 4096 | first | SI v4 generated | Full | 1596.544 | 1437.069 | 1974.338 | 648904 |
| 4096 | first | SI v4 generated | Any | 224.676 | 210.716 | 259.207 | 332760 |
| 4096 | first | SI v4 reflection | Full | 1577.234 | 1423.416 | 1718.356 | 649344 |
| 4096 | first | SI v4 reflection | Any | 311.020 | 202.527 | 366.658 | 333200 |
| 4096 | last | SI v4 generated | Full | 1574.381 | 1446.706 | 1990.656 | 648904 |
| 4096 | last | SI v4 generated | Any | 1571.969 | 1557.953 | 1791.013 | 648656 |
| 4096 | last | SI v4 reflection | Full | 2940.959 | 1840.138 | 4048.741 | 649344 |
| 4096 | last | SI v4 reflection | Any | 1561.463 | 1454.856 | 1849.169 | 649096 |
| 4096 | sparse | SI v4 generated | Full | 1758.725 | 1545.031 | 3033.838 | 1054480 |
| 4096 | sparse | SI v4 generated | Any | 229.113 | 208.502 | 247.730 | 332760 |
| 4096 | sparse | SI v4 reflection | Full | 1919.125 | 1820.250 | 2193.838 | 1028744 |
| 4096 | sparse | SI v4 reflection | Any | 237.182 | 194.701 | 250.391 | 333200 |
| 4096 | all | SI v4 generated | Full | 3480.250 | 2923.700 | 7720.250 | 3202240 |
| 4096 | all | SI v4 generated | Any | 283.842 | 255.565 | 717.827 | 332760 |
| 4096 | all | SI v4 reflection | Full | 3429.844 | 3108.900 | 4195.694 | 2940600 |
| 4096 | all | SI v4 reflection | Any | 275.955 | 265.433 | 289.641 | 333200 |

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
