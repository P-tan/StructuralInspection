# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | ObjectDiff.NET | Full | 203.555 | 199.913 | 211.919 | 89728 |
| 128 | none | ObjectDiff.NET | Any | 192.141 | 161.544 | 281.393 | 89752 |
| 128 | none | aqua-graphcompare | Full | 80397.500 | 76335.000 | 92555.700 | 56745192 |
| 128 | none | aqua-graphcompare | Any | 78881.900 | 74962.200 | 81100.200 | 56745216 |
| 128 | none | SmartObjectDiffKit | Full | 204.297 | 191.002 | 215.713 | 69016 |
| 128 | none | SmartObjectDiffKit | Any | 269.535 | 246.339 | 403.525 | 69040 |
| 128 | none | CompareNETObjects | Full | 1257.487 | 1222.041 | 1376.997 | 631088 |
| 128 | none | CompareNETObjects | Any | 1699.522 | 1279.737 | 1831.525 | 631112 |
| 128 | none | SI v4 reflection | Full | 132.542 | 126.639 | 205.666 | 30144 |
| 128 | none | SI v4 reflection | Any | 113.883 | 82.298 | 210.613 | 30080 |
| 128 | none | SI v4 generated | Full | 68.848 | 45.713 | 85.129 | 29960 |
| 128 | none | SI v4 generated | Any | 43.756 | 43.521 | 45.140 | 29896 |
| 128 | first | ObjectDiff.NET | Full | 153.582 | 77.538 | 176.240 | 89832 |
| 128 | first | ObjectDiff.NET | Any | 61.804 | 60.800 | 64.425 | 89824 |
| 128 | first | aqua-graphcompare | Full | 85270.100 | 84304.800 | 109186.100 | 56745496 |
| 128 | first | aqua-graphcompare | Any | 79885.200 | 79395.500 | 82379.100 | 56745384 |
| 128 | first | SmartObjectDiffKit | Full | 77.857 | 55.477 | 84.257 | 69198 |
| 128 | first | SmartObjectDiffKit | Any | 54.375 | 49.036 | 60.754 | 69224 |
| 128 | first | CompareNETObjects | Full | 1329.747 | 1142.381 | 1447.947 | 631296 |
| 128 | first | CompareNETObjects | Any | 151.938 | 131.509 | 165.085 | 174363 |
| 128 | first | SI v4 reflection | Full | 46.774 | 44.897 | 48.174 | 33072 |
| 128 | first | SI v4 reflection | Any | 9.819 | 9.619 | 10.095 | 24944 |
| 128 | first | SI v4 generated | Full | 45.701 | 43.783 | 46.112 | 33080 |
| 128 | first | SI v4 generated | Any | 9.818 | 9.645 | 10.342 | 24952 |
| 128 | last | ObjectDiff.NET | Full | 63.016 | 62.095 | 79.798 | 89832 |
| 128 | last | ObjectDiff.NET | Any | 61.206 | 60.271 | 65.130 | 89824 |
| 128 | last | aqua-graphcompare | Full | 78682.700 | 76582.600 | 80264.900 | 56745360 |
| 128 | last | aqua-graphcompare | Any | 79766.600 | 78579.300 | 82431.400 | 56745384 |
| 128 | last | SmartObjectDiffKit | Full | 51.680 | 47.940 | 55.407 | 69200 |
| 128 | last | SmartObjectDiffKit | Any | 50.431 | 47.829 | 52.717 | 69224 |
| 128 | last | CompareNETObjects | Full | 426.506 | 396.039 | 524.752 | 539216 |
| 128 | last | CompareNETObjects | Any | 398.731 | 393.038 | 410.691 | 537072 |
| 128 | last | SI v4 reflection | Full | 45.390 | 43.393 | 47.149 | 33072 |
| 128 | last | SI v4 reflection | Any | 44.340 | 43.303 | 52.180 | 32824 |
| 128 | last | SI v4 generated | Full | 45.758 | 44.273 | 49.400 | 33080 |
| 128 | last | SI v4 generated | Any | 44.312 | 43.411 | 44.675 | 32832 |
| 128 | sparse | ObjectDiff.NET | Full | 62.730 | 61.177 | 65.387 | 90648 |
| 128 | sparse | ObjectDiff.NET | Any | 64.388 | 61.930 | 65.728 | 90640 |
| 128 | sparse | aqua-graphcompare | Full | 89821.000 | 84042.400 | 93123.900 | 56746944 |
| 128 | sparse | aqua-graphcompare | Any | 80105.200 | 79289.000 | 81419.300 | 56746928 |
| 128 | sparse | SmartObjectDiffKit | Full | 49.895 | 49.287 | 57.894 | 70976 |
| 128 | sparse | SmartObjectDiffKit | Any | 51.908 | 49.748 | 52.163 | 71000 |
| 128 | sparse | CompareNETObjects | Full | 401.087 | 394.605 | 421.062 | 541280 |
| 128 | sparse | CompareNETObjects | Any | 121.962 | 117.046 | 127.443 | 174360 |
| 128 | sparse | SI v4 reflection | Full | 52.892 | 50.350 | 60.391 | 40400 |
| 128 | sparse | SI v4 reflection | Any | 10.733 | 9.940 | 10.950 | 25008 |
| 128 | sparse | SI v4 generated | Full | 52.449 | 49.969 | 54.818 | 40408 |
| 128 | sparse | SI v4 generated | Any | 10.638 | 10.070 | 10.731 | 24952 |
| 128 | all | ObjectDiff.NET | Full | 67.054 | 64.335 | 73.990 | 98032 |
| 128 | all | ObjectDiff.NET | Any | 70.013 | 68.856 | 70.671 | 98024 |
| 128 | all | aqua-graphcompare | Full | 82071.000 | 79181.700 | 105998.600 | 56761688 |
| 128 | all | aqua-graphcompare | Any | 84776.400 | 82861.100 | 85390.500 | 56761672 |
| 128 | all | SmartObjectDiffKit | Full | 59.006 | 58.029 | 66.158 | 87560 |
| 128 | all | SmartObjectDiffKit | Any | 60.364 | 58.498 | 64.106 | 87584 |
| 128 | all | CompareNETObjects | Full | 468.203 | 400.448 | 539.997 | 560624 |
| 128 | all | CompareNETObjects | Any | 128.449 | 123.800 | 132.498 | 174360 |
| 128 | all | SI v4 reflection | Full | 78.881 | 76.534 | 83.027 | 85376 |
| 128 | all | SI v4 reflection | Any | 10.283 | 10.143 | 12.844 | 25008 |
| 128 | all | SI v4 generated | Full | 81.388 | 79.058 | 86.419 | 85384 |
| 128 | all | SI v4 generated | Any | 11.644 | 10.746 | 17.386 | 24952 |
| 1024 | none | ObjectDiff.NET | Full | 546.355 | 520.223 | 609.487 | 769632 |
| 1024 | none | ObjectDiff.NET | Any | 555.780 | 526.272 | 950.220 | 769624 |
| 1024 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | none | SmartObjectDiffKit | Full | 452.889 | 434.875 | 582.134 | 607608 |
| 1024 | none | SmartObjectDiffKit | Any | 453.409 | 423.950 | 456.570 | 607632 |
| 1024 | none | CompareNETObjects | Full | 3990.775 | 3757.613 | 4234.837 | 4287416 |
| 1024 | none | CompareNETObjects | Any | 4135.562 | 3752.238 | 6998.700 | 4287440 |
| 1024 | none | SI v4 reflection | Full | 576.747 | 437.863 | 629.986 | 163344 |
| 1024 | none | SI v4 reflection | Any | 593.542 | 530.131 | 621.250 | 163280 |
| 1024 | none | SI v4 generated | Full | 351.409 | 331.738 | 369.558 | 163352 |
| 1024 | none | SI v4 generated | Any | 328.695 | 325.302 | 351.227 | 163288 |
| 1024 | first | ObjectDiff.NET | Full | 533.886 | 507.788 | 602.611 | 769736 |
| 1024 | first | ObjectDiff.NET | Any | 562.530 | 539.689 | 595.903 | 769728 |
| 1024 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | first | SmartObjectDiffKit | Full | 479.814 | 434.848 | 652.163 | 607792 |
| 1024 | first | SmartObjectDiffKit | Any | 436.681 | 411.719 | 494.248 | 607816 |
| 1024 | first | CompareNETObjects | Full | 3872.963 | 3755.537 | 4399.825 | 4287624 |
| 1024 | first | CompareNETObjects | Any | 1031.750 | 990.466 | 1088.509 | 1363792 |
| 1024 | first | SI v4 reflection | Full | 346.362 | 334.764 | 353.823 | 166464 |
| 1024 | first | SI v4 reflection | Any | 47.377 | 39.902 | 64.965 | 88784 |
| 1024 | first | SI v4 generated | Full | 323.614 | 319.903 | 389.856 | 166472 |
| 1024 | first | SI v4 generated | Any | 41.384 | 39.227 | 42.491 | 88792 |
| 1024 | last | ObjectDiff.NET | Full | 516.384 | 498.045 | 530.028 | 769736 |
| 1024 | last | ObjectDiff.NET | Any | 513.125 | 484.597 | 644.672 | 769728 |
| 1024 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | last | SmartObjectDiffKit | Full | 394.211 | 386.775 | 412.319 | 607792 |
| 1024 | last | SmartObjectDiffKit | Any | 397.502 | 386.652 | 410.250 | 607816 |
| 1024 | last | CompareNETObjects | Full | 3723.625 | 3705.238 | 3834.725 | 4287656 |
| 1024 | last | CompareNETObjects | Any | 3595.188 | 3499.675 | 3672.250 | 4285512 |
| 1024 | last | SI v4 reflection | Full | 323.614 | 304.006 | 324.398 | 166464 |
| 1024 | last | SI v4 reflection | Any | 317.855 | 313.023 | 368.366 | 166216 |
| 1024 | last | SI v4 generated | Full | 344.423 | 321.221 | 357.372 | 166472 |
| 1024 | last | SI v4 generated | Any | 343.239 | 313.664 | 360.084 | 166224 |
| 1024 | sparse | ObjectDiff.NET | Full | 602.606 | 566.984 | 980.569 | 776736 |
| 1024 | sparse | ObjectDiff.NET | Any | 552.428 | 523.381 | 591.341 | 776728 |
| 1024 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | sparse | SmartObjectDiffKit | Full | 465.108 | 411.894 | 491.725 | 622952 |
| 1024 | sparse | SmartObjectDiffKit | Any | 471.352 | 420.609 | 473.906 | 622976 |
| 1024 | sparse | CompareNETObjects | Full | 6974.837 | 6519.325 | 7357.875 | 4307568 |
| 1024 | sparse | CompareNETObjects | Any | 1820.181 | 1639.362 | 2134.550 | 1363792 |
| 1024 | sparse | SI v4 reflection | Full | 375.784 | 365.027 | 401.599 | 246168 |
| 1024 | sparse | SI v4 reflection | Any | 42.630 | 39.119 | 43.213 | 88784 |
| 1024 | sparse | SI v4 generated | Full | 800.706 | 705.613 | 967.082 | 246176 |
| 1024 | sparse | SI v4 generated | Any | 44.905 | 39.220 | 55.410 | 88792 |
| 1024 | all | ObjectDiff.NET | Full | 580.734 | 560.858 | 597.878 | 835352 |
| 1024 | all | ObjectDiff.NET | Any | 562.184 | 552.861 | 606.828 | 835344 |
| 1024 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | all | SmartObjectDiffKit | Full | 697.722 | 512.809 | 1014.416 | 755248 |
| 1024 | all | SmartObjectDiffKit | Any | 830.184 | 775.806 | 1673.653 | 755272 |
| 1024 | all | CompareNETObjects | Full | 4497.475 | 3985.075 | 7926.975 | 4482832 |
| 1024 | all | CompareNETObjects | Any | 981.206 | 937.222 | 1057.309 | 1363792 |
| 1024 | all | SI v4 reflection | Full | 602.816 | 579.122 | 636.084 | 606024 |
| 1024 | all | SI v4 reflection | Any | 42.413 | 38.405 | 56.238 | 88784 |
| 1024 | all | SI v4 generated | Full | 617.950 | 561.380 | 634.856 | 606032 |
| 1024 | all | SI v4 generated | Any | 39.294 | 37.891 | 43.367 | 88792 |
| 4096 | none | ObjectDiff.NET | Full | 2698.262 | 2470.469 | 2845.394 | 3192072 |
| 4096 | none | ObjectDiff.NET | Any | 2583.287 | 2379.113 | 2863.144 | 3192064 |
| 4096 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | none | SmartObjectDiffKit | Full | 1948.006 | 1816.862 | 2041.537 | 2211120 |
| 4096 | none | SmartObjectDiffKit | Any | 4446.663 | 3607.588 | 4464.125 | 2211144 |
| 4096 | none | CompareNETObjects | Full | 26655.550 | 25649.400 | 39849.050 | 17206296 |
| 4096 | none | CompareNETObjects | Any | 28144.700 | 24322.600 | 52981.400 | 17206320 |
| 4096 | none | SI v4 reflection | Full | 1475.491 | 1447.225 | 1519.325 | 644512 |
| 4096 | none | SI v4 reflection | Any | 1488.509 | 1376.897 | 1597.906 | 644448 |
| 4096 | none | SI v4 generated | Full | 1474.487 | 1412.103 | 1612.794 | 644520 |
| 4096 | none | SI v4 generated | Any | 1468.150 | 1347.006 | 1752.366 | 644456 |
| 4096 | first | ObjectDiff.NET | Full | 2511.775 | 2145.675 | 2823.275 | 3192176 |
| 4096 | first | ObjectDiff.NET | Any | 2349.294 | 2267.088 | 2427.181 | 3192168 |
| 4096 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | first | SmartObjectDiffKit | Full | 1881.344 | 1797.406 | 1985.519 | 2211304 |
| 4096 | first | SmartObjectDiffKit | Any | 1886.756 | 1836.644 | 2042.094 | 2211328 |
| 4096 | first | CompareNETObjects | Full | 23639.650 | 23026.800 | 38167.500 | 17206504 |
| 4096 | first | CompareNETObjects | Any | 4626.075 | 4042.475 | 5192.425 | 5511512 |
| 4096 | first | SI v4 reflection | Full | 1351.972 | 1322.112 | 1482.766 | 647632 |
| 4096 | first | SI v4 reflection | Any | 207.891 | 202.048 | 216.274 | 331488 |
| 4096 | first | SI v4 generated | Full | 1344.016 | 1340.369 | 1459.634 | 647640 |
| 4096 | first | SI v4 generated | Any | 201.549 | 189.009 | 207.667 | 331496 |
| 4096 | last | ObjectDiff.NET | Full | 2564.619 | 2403.094 | 2640.306 | 3192176 |
| 4096 | last | ObjectDiff.NET | Any | 2540.637 | 2338.850 | 2734.456 | 3192168 |
| 4096 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | last | SmartObjectDiffKit | Full | 2121.988 | 1886.100 | 5324.456 | 2211304 |
| 4096 | last | SmartObjectDiffKit | Any | 1960.963 | 1880.519 | 2042.088 | 2211328 |
| 4096 | last | CompareNETObjects | Full | 23552.300 | 22492.700 | 34098.500 | 17206536 |
| 4096 | last | CompareNETObjects | Any | 23793.000 | 22885.350 | 33888.800 | 17204392 |
| 4096 | last | SI v4 reflection | Full | 1434.938 | 1319.716 | 2134.175 | 647632 |
| 4096 | last | SI v4 reflection | Any | 1384.544 | 1277.862 | 1531.763 | 647384 |
| 4096 | last | SI v4 generated | Full | 1400.975 | 1357.097 | 1441.237 | 647640 |
| 4096 | last | SI v4 generated | Any | 1355.222 | 1323.681 | 1478.647 | 647392 |
| 4096 | sparse | ObjectDiff.NET | Full | 2597.856 | 2479.463 | 2658.731 | 3220104 |
| 4096 | sparse | ObjectDiff.NET | Any | 2602.938 | 2357.481 | 2975.775 | 3220096 |
| 4096 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | sparse | SmartObjectDiffKit | Full | 1903.412 | 1826.000 | 2016.688 | 2271952 |
| 4096 | sparse | SmartObjectDiffKit | Any | 2066.900 | 1905.875 | 3332.556 | 2271976 |
| 4096 | sparse | CompareNETObjects | Full | 26651.600 | 24635.000 | 37687.850 | 17289128 |
| 4096 | sparse | CompareNETObjects | Any | 4626.000 | 4037.188 | 5251.700 | 5511422 |
| 4096 | sparse | SI v4 reflection | Full | 1560.856 | 1473.494 | 1678.575 | 974680 |
| 4096 | sparse | SI v4 reflection | Any | 219.620 | 217.679 | 251.954 | 331488 |
| 4096 | sparse | SI v4 generated | Full | 1726.463 | 1595.162 | 3258.213 | 974688 |
| 4096 | sparse | SI v4 generated | Any | 206.177 | 192.584 | 225.664 | 331496 |
| 4096 | all | ObjectDiff.NET | Full | 2723.537 | 2574.150 | 2813.525 | 3454448 |
| 4096 | all | ObjectDiff.NET | Any | 2654.512 | 2555.688 | 2733.881 | 3454440 |
| 4096 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | all | SmartObjectDiffKit | Full | 2187.244 | 2132.869 | 2457.606 | 2801176 |
| 4096 | all | SmartObjectDiffKit | Any | 2280.113 | 2194.606 | 2527.119 | 2801200 |
| 4096 | all | CompareNETObjects | Full | 25119.750 | 22788.450 | 47747.050 | 18016160 |
| 4096 | all | CompareNETObjects | Any | 4321.462 | 3880.512 | 4944.512 | 5511422 |
| 4096 | all | SI v4 reflection | Full | 2440.012 | 2398.356 | 2851.688 | 2414728 |
| 4096 | all | SI v4 reflection | Any | 225.807 | 216.991 | 244.510 | 331488 |
| 4096 | all | SI v4 generated | Full | 2551.838 | 2323.131 | 2980.787 | 2414736 |
| 4096 | all | SI v4 generated | Any | 233.614 | 217.792 | 253.633 | 331496 |

## Feature probes (observed native events; no speed ranking for different semantics)
### key distinct from position
- ObjectDiff.NET: 1 native events
  - Modified: Peaks[73].Area (10 -> 20)
- aqua-graphcompare: 1 native events
  - Modified: Peaks[73].Area (10 -> 20)
- SmartObjectDiffKit: 1 native events
  - Modified: Peaks[73].Area (10 -> 20)
- CompareNETObjects: 1 native events
  - Modified: Peaks[Id:73].Area (10 -> 20)
- SI v4 reflection: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
- SI v4 generated: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
### duplicate key
- ObjectDiff.NET: threw ObjectDiffException
- aqua-graphcompare: 3 native events
  - Modified: Peaks[73].Area (10 -> 12)
  - Modified: Peaks[73].Area (11 -> 12)
  - Modified: Peaks[73].Channel (2 -> 1)
- SmartObjectDiffKit: 1 native events
  - Modified: Peaks[73].Area (10 -> 12)
- CompareNETObjects: 5 native events
  - Modified: Peaks.Count (2 -> 1)
  - Modified: Peaks[Id:73].Area (10 -> 12)
  - Modified: Peaks[Id:73].Item (Peak { Id = 73, Area = 10, Channel = 1 } -> (null))
  - Modified: Peaks.Length (2 -> 1)
  - Modified: Peaks.LongLength (2 -> 1)
- SI v4 reflection: threw ArgumentException
- SI v4 generated: threw ArgumentException
### reorder only
- ObjectDiff.NET: 0 native events
- aqua-graphcompare: 0 native events
- SmartObjectDiffKit: 0 native events
- CompareNETObjects: 0 native events
- SI v4 reflection: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- SI v4 generated: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
### key insert/remove/change
- ObjectDiff.NET: 3 native events
  - Removed: Peaks[2] (Peak { Id = 2, Area = 20, Channel = 0 } -> )
  - Modified: Peaks[3].Area (30 -> 31)
  - Added: Peaks[4] ( -> Peak { Id = 4, Area = 40, Channel = 0 })
- aqua-graphcompare: 7 native events
  - Removed: Peaks[2].Id (2 -> )
  - Removed: Peaks[2].Area (20 -> )
  - Removed: Peaks[2].Channel (0 -> )
  - Modified: Peaks[3].Area (30 -> 31)
  - Added: Peaks[4].Id ( -> 4)
  - Added: Peaks[4].Area ( -> 40)
  - Added: Peaks[4].Channel ( -> 0)
- SmartObjectDiffKit: 3 native events
  - Removed: Peaks[1] (Peak { Id = 2, Area = 20, Channel = 0 } -> )
  - Modified: Peaks[3].Area (30 -> 31)
  - Added: Peaks[4] ( -> Peak { Id = 4, Area = 40, Channel = 0 })
- CompareNETObjects: 3 native events
  - Modified: Peaks[Id:2].Item (Peak { Id = 2, Area = 20, Channel = 0 } -> (null))
  - Modified: Peaks[Id:3].Area (30 -> 31)
  - Modified: Peaks[Id:4].Item ((null) -> Peak { Id = 4, Area = 40, Channel = 0 })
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
- ObjectDiff.NET: 1 native events
  - Added: Peaks[1] ( -> Peak { Id = 1, Area = 10, Channel = 0 })
- aqua-graphcompare: 3 native events
  - Added: Peaks[1].Id ( -> 1)
  - Added: Peaks[1].Area ( -> 10)
  - Added: Peaks[1].Channel ( -> 0)
- SmartObjectDiffKit: 1 native events
  - Added: Peaks[1] ( -> Peak { Id = 1, Area = 10, Channel = 0 })
- CompareNETObjects: 4 native events
  - Modified: Peaks.Count (0 -> 1)
  - Modified: Peaks[Id:1].Item ((null) -> Peak { Id = 1, Area = 10, Channel = 0 })
  - Modified: Peaks.Length (0 -> 1)
  - Modified: Peaks.LongLength (0 -> 1)
- SI v4 reflection: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- SI v4 generated: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
### nested value
- SI v4 generated: 1 native events
- SI v4 reflection: 1 native events
- CompareNETObjects: 1 native events
- SmartObjectDiffKit: 1 native events
- ObjectDiff.NET: 1 native events
- aqua-graphcompare: 1 native events
### null parent
- SI v4 generated: 1 native events
- SI v4 reflection: 1 native events
- CompareNETObjects: 1 native events
- SmartObjectDiffKit: 1 native events
- ObjectDiff.NET: 1 native events
- aqua-graphcompare: 1 native events
### missing map key to null
- SI v4 generated: 1 native events
- SI v4 reflection: 1 native events
- CompareNETObjects: 1 native events
- SmartObjectDiffKit: 1 native events
- ObjectDiff.NET: 1 native events
- aqua-graphcompare: 1 native events
### null map value to zero
- SI v4 generated: 1 native events
- SI v4 reflection: 1 native events
- CompareNETObjects: 1 native events
- SmartObjectDiffKit: 1 native events
- ObjectDiff.NET: 1 native events
- aqua-graphcompare: 3 native events
### matrix element
- SI v4 reflection: threw NotSupportedException
- CompareNETObjects: 2 native events
- SmartObjectDiffKit: 1 native events
- ObjectDiff.NET: 1 native events
- aqua-graphcompare: 0 native events
### matrix shape only
- SI v4 reflection: threw NotSupportedException
- CompareNETObjects: 0 native events
- SmartObjectDiffKit: 0 native events
- ObjectDiff.NET: 0 native events
- aqua-graphcompare: 0 native events
