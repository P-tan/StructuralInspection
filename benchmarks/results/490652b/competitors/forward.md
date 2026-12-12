# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI v4 generated | Full | 270.639 | 256.284 | 307.307 | 29960 |
| 128 | none | SI v4 generated | Any | 294.444 | 216.605 | 390.608 | 29896 |
| 128 | none | SI v4 reflection | Full | 223.685 | 211.095 | 246.030 | 30144 |
| 128 | none | SI v4 reflection | Any | 168.913 | 157.952 | 179.905 | 29888 |
| 128 | none | CompareNETObjects | Full | 1564.094 | 1409.669 | 2494.456 | 631088 |
| 128 | none | CompareNETObjects | Any | 1480.231 | 1375.028 | 1587.744 | 631112 |
| 128 | none | SmartObjectDiffKit | Full | 237.612 | 230.651 | 250.646 | 69016 |
| 128 | none | SmartObjectDiffKit | Any | 245.479 | 214.074 | 250.173 | 69040 |
| 128 | none | aqua-graphcompare | Full | 80002.400 | 79703.400 | 102788.800 | 56729792 |
| 128 | none | aqua-graphcompare | Any | 79812.500 | 77877.700 | 80808.400 | 56729816 |
| 128 | none | ObjectDiff.NET | Full | 154.884 | 102.716 | 200.782 | 89728 |
| 128 | none | ObjectDiff.NET | Any | 62.696 | 57.430 | 77.987 | 89720 |
| 128 | first | SI v4 generated | Full | 46.533 | 44.180 | 51.496 | 33080 |
| 128 | first | SI v4 generated | Any | 9.639 | 9.596 | 9.972 | 24952 |
| 128 | first | SI v4 reflection | Full | 48.190 | 46.410 | 74.200 | 33072 |
| 128 | first | SI v4 reflection | Any | 10.613 | 9.742 | 25.446 | 24944 |
| 128 | first | CompareNETObjects | Full | 2016.394 | 1581.944 | 2145.762 | 631296 |
| 128 | first | CompareNETObjects | Any | 165.561 | 149.163 | 180.388 | 174792 |
| 128 | first | SmartObjectDiffKit | Full | 146.763 | 144.535 | 154.553 | 69200 |
| 128 | first | SmartObjectDiffKit | Any | 61.832 | 49.552 | 73.953 | 69192 |
| 128 | first | aqua-graphcompare | Full | 97844.800 | 87198.500 | 189995.300 | 56729960 |
| 128 | first | aqua-graphcompare | Any | 127470.600 | 82732.700 | 315929.100 | 56729984 |
| 128 | first | ObjectDiff.NET | Full | 67.755 | 62.539 | 71.945 | 89832 |
| 128 | first | ObjectDiff.NET | Any | 71.610 | 65.829 | 75.718 | 89824 |
| 128 | last | SI v4 generated | Full | 50.759 | 45.777 | 51.823 | 33080 |
| 128 | last | SI v4 generated | Any | 46.986 | 42.681 | 50.394 | 32832 |
| 128 | last | SI v4 reflection | Full | 52.452 | 49.634 | 53.735 | 33072 |
| 128 | last | SI v4 reflection | Any | 44.347 | 43.706 | 47.795 | 32824 |
| 128 | last | CompareNETObjects | Full | 381.227 | 372.113 | 396.169 | 539216 |
| 128 | last | CompareNETObjects | Any | 379.250 | 371.979 | 394.192 | 537078 |
| 128 | last | SmartObjectDiffKit | Full | 50.516 | 47.866 | 97.001 | 69200 |
| 128 | last | SmartObjectDiffKit | Any | 48.617 | 46.603 | 50.786 | 69224 |
| 128 | last | aqua-graphcompare | Full | 83627.800 | 80279.100 | 151564.600 | 56729960 |
| 128 | last | aqua-graphcompare | Any | 79361.800 | 78637.400 | 81617.300 | 56729984 |
| 128 | last | ObjectDiff.NET | Full | 61.883 | 60.417 | 63.577 | 89832 |
| 128 | last | ObjectDiff.NET | Any | 61.745 | 60.249 | 77.727 | 89824 |
| 128 | sparse | SI v4 generated | Full | 48.297 | 47.690 | 50.702 | 40408 |
| 128 | sparse | SI v4 generated | Any | 9.758 | 9.238 | 9.897 | 24952 |
| 128 | sparse | SI v4 reflection | Full | 49.116 | 48.411 | 50.146 | 40400 |
| 128 | sparse | SI v4 reflection | Any | 9.595 | 9.307 | 9.679 | 24944 |
| 128 | sparse | CompareNETObjects | Full | 383.446 | 378.095 | 402.845 | 541280 |
| 128 | sparse | CompareNETObjects | Any | 116.309 | 107.096 | 135.591 | 174360 |
| 128 | sparse | SmartObjectDiffKit | Full | 50.868 | 48.617 | 66.058 | 70976 |
| 128 | sparse | SmartObjectDiffKit | Any | 61.222 | 48.937 | 75.098 | 71000 |
| 128 | sparse | aqua-graphcompare | Full | 79341.800 | 76516.300 | 80220.800 | 56731544 |
| 128 | sparse | aqua-graphcompare | Any | 79611.900 | 78182.600 | 81432.000 | 56731528 |
| 128 | sparse | ObjectDiff.NET | Full | 61.513 | 59.233 | 63.372 | 90648 |
| 128 | sparse | ObjectDiff.NET | Any | 60.443 | 58.453 | 63.579 | 90640 |
| 128 | all | SI v4 generated | Full | 75.800 | 73.415 | 76.537 | 85384 |
| 128 | all | SI v4 generated | Any | 10.053 | 9.306 | 13.597 | 24952 |
| 128 | all | SI v4 reflection | Full | 77.152 | 73.572 | 79.939 | 85376 |
| 128 | all | SI v4 reflection | Any | 9.576 | 9.283 | 14.164 | 24944 |
| 128 | all | CompareNETObjects | Full | 402.800 | 393.387 | 414.725 | 560630 |
| 128 | all | CompareNETObjects | Any | 113.715 | 106.623 | 124.161 | 174360 |
| 128 | all | SmartObjectDiffKit | Full | 54.528 | 52.537 | 55.721 | 87560 |
| 128 | all | SmartObjectDiffKit | Any | 54.897 | 53.249 | 55.663 | 87584 |
| 128 | all | aqua-graphcompare | Full | 79586.700 | 78211.700 | 85228.600 | 56746288 |
| 128 | all | aqua-graphcompare | Any | 79328.200 | 78517.300 | 80391.400 | 56746272 |
| 128 | all | ObjectDiff.NET | Full | 66.801 | 63.147 | 71.758 | 98032 |
| 128 | all | ObjectDiff.NET | Any | 65.431 | 62.663 | 67.022 | 98024 |
| 1024 | none | SI v4 generated | Full | 319.306 | 309.469 | 333.830 | 163352 |
| 1024 | none | SI v4 generated | Any | 323.645 | 312.446 | 334.234 | 163288 |
| 1024 | none | SI v4 reflection | Full | 322.020 | 311.031 | 328.716 | 163344 |
| 1024 | none | SI v4 reflection | Any | 316.452 | 314.339 | 385.439 | 163280 |
| 1024 | none | CompareNETObjects | Full | 3462.537 | 3364.512 | 3723.650 | 4287416 |
| 1024 | none | CompareNETObjects | Any | 3782.387 | 3411.562 | 4017.963 | 4287440 |
| 1024 | none | SmartObjectDiffKit | Full | 441.890 | 390.916 | 456.606 | 607608 |
| 1024 | none | SmartObjectDiffKit | Any | 372.276 | 371.081 | 399.613 | 607632 |
| 1024 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | none | ObjectDiff.NET | Full | 490.997 | 485.970 | 531.038 | 769632 |
| 1024 | none | ObjectDiff.NET | Any | 491.667 | 478.189 | 511.316 | 769624 |
| 1024 | first | SI v4 generated | Full | 319.255 | 308.898 | 325.612 | 166472 |
| 1024 | first | SI v4 generated | Any | 38.712 | 36.417 | 44.592 | 88792 |
| 1024 | first | SI v4 reflection | Full | 317.237 | 313.037 | 334.625 | 166464 |
| 1024 | first | SI v4 reflection | Any | 37.092 | 35.192 | 38.888 | 88784 |
| 1024 | first | CompareNETObjects | Full | 3491.950 | 3367.988 | 3569.425 | 4287624 |
| 1024 | first | CompareNETObjects | Any | 872.622 | 799.384 | 906.616 | 1363792 |
| 1024 | first | SmartObjectDiffKit | Full | 394.448 | 380.080 | 406.090 | 607792 |
| 1024 | first | SmartObjectDiffKit | Any | 375.283 | 362.561 | 411.658 | 607816 |
| 1024 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | first | ObjectDiff.NET | Full | 503.970 | 479.077 | 572.856 | 769736 |
| 1024 | first | ObjectDiff.NET | Any | 494.098 | 484.913 | 514.442 | 769728 |
| 1024 | last | SI v4 generated | Full | 314.534 | 302.955 | 327.192 | 166472 |
| 1024 | last | SI v4 generated | Any | 308.212 | 305.478 | 324.311 | 166224 |
| 1024 | last | SI v4 reflection | Full | 318.727 | 314.705 | 321.789 | 166464 |
| 1024 | last | SI v4 reflection | Any | 314.633 | 312.321 | 339.633 | 166216 |
| 1024 | last | CompareNETObjects | Full | 3544.475 | 3527.500 | 4158.913 | 4287656 |
| 1024 | last | CompareNETObjects | Any | 3575.488 | 3306.713 | 3613.675 | 4285512 |
| 1024 | last | SmartObjectDiffKit | Full | 371.230 | 363.203 | 411.428 | 607792 |
| 1024 | last | SmartObjectDiffKit | Any | 391.728 | 383.327 | 396.747 | 607816 |
| 1024 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | last | ObjectDiff.NET | Full | 504.627 | 484.953 | 528.780 | 769736 |
| 1024 | last | ObjectDiff.NET | Any | 494.548 | 473.272 | 524.134 | 769728 |
| 1024 | sparse | SI v4 generated | Full | 347.444 | 346.113 | 366.227 | 246176 |
| 1024 | sparse | SI v4 generated | Any | 37.837 | 37.309 | 39.624 | 88792 |
| 1024 | sparse | SI v4 reflection | Full | 353.505 | 342.548 | 367.386 | 246168 |
| 1024 | sparse | SI v4 reflection | Any | 37.932 | 37.367 | 56.118 | 88784 |
| 1024 | sparse | CompareNETObjects | Full | 3667.188 | 3535.150 | 3899.425 | 4307568 |
| 1024 | sparse | CompareNETObjects | Any | 847.616 | 819.200 | 872.753 | 1363792 |
| 1024 | sparse | SmartObjectDiffKit | Full | 407.656 | 385.661 | 415.337 | 622952 |
| 1024 | sparse | SmartObjectDiffKit | Any | 408.434 | 386.516 | 455.016 | 622976 |
| 1024 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | sparse | ObjectDiff.NET | Full | 503.391 | 491.144 | 523.248 | 776736 |
| 1024 | sparse | ObjectDiff.NET | Any | 512.489 | 489.647 | 605.280 | 776728 |
| 1024 | all | SI v4 generated | Full | 562.069 | 543.455 | 598.858 | 606032 |
| 1024 | all | SI v4 generated | Any | 38.616 | 37.375 | 40.750 | 88792 |
| 1024 | all | SI v4 reflection | Full | 598.591 | 584.548 | 632.770 | 606024 |
| 1024 | all | SI v4 reflection | Any | 38.570 | 37.449 | 38.837 | 88784 |
| 1024 | all | CompareNETObjects | Full | 3684.088 | 3506.537 | 7919.887 | 4482832 |
| 1024 | all | CompareNETObjects | Any | 847.459 | 831.569 | 887.403 | 1363792 |
| 1024 | all | SmartObjectDiffKit | Full | 438.059 | 406.742 | 444.778 | 755248 |
| 1024 | all | SmartObjectDiffKit | Any | 445.309 | 429.711 | 454.759 | 755272 |
| 1024 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | all | ObjectDiff.NET | Full | 523.914 | 496.761 | 639.209 | 835352 |
| 1024 | all | ObjectDiff.NET | Any | 539.900 | 522.430 | 913.764 | 835344 |
| 4096 | none | SI v4 generated | Full | 1385.956 | 1337.600 | 1444.678 | 644520 |
| 4096 | none | SI v4 generated | Any | 1387.078 | 1358.772 | 1460.312 | 644456 |
| 4096 | none | SI v4 reflection | Full | 1379.431 | 1374.300 | 1441.912 | 644512 |
| 4096 | none | SI v4 reflection | Any | 1411.778 | 1337.772 | 1538.056 | 644448 |
| 4096 | none | CompareNETObjects | Full | 22924.500 | 21390.700 | 33636.000 | 17206296 |
| 4096 | none | CompareNETObjects | Any | 25699.600 | 21588.900 | 30572.200 | 17206320 |
| 4096 | none | SmartObjectDiffKit | Full | 1831.625 | 1708.850 | 1886.675 | 2211120 |
| 4096 | none | SmartObjectDiffKit | Any | 1789.094 | 1745.994 | 1938.156 | 2211144 |
| 4096 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | none | ObjectDiff.NET | Full | 2448.825 | 2320.887 | 2567.338 | 3192072 |
| 4096 | none | ObjectDiff.NET | Any | 2434.600 | 2195.412 | 2664.325 | 3192064 |
| 4096 | first | SI v4 generated | Full | 1308.234 | 1304.537 | 1448.456 | 647640 |
| 4096 | first | SI v4 generated | Any | 203.389 | 192.209 | 211.959 | 331496 |
| 4096 | first | SI v4 reflection | Full | 1381.688 | 1338.000 | 1435.213 | 647632 |
| 4096 | first | SI v4 reflection | Any | 201.705 | 189.426 | 749.771 | 331488 |
| 4096 | first | CompareNETObjects | Full | 22826.900 | 22142.300 | 35769.450 | 17206504 |
| 4096 | first | CompareNETObjects | Any | 4053.188 | 3474.800 | 4707.887 | 5511422 |
| 4096 | first | SmartObjectDiffKit | Full | 1760.181 | 1748.787 | 1927.744 | 2211304 |
| 4096 | first | SmartObjectDiffKit | Any | 1770.600 | 1730.056 | 2022.838 | 2211328 |
| 4096 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | first | ObjectDiff.NET | Full | 2495.463 | 2293.300 | 2516.506 | 3192176 |
| 4096 | first | ObjectDiff.NET | Any | 2640.262 | 2347.369 | 3055.244 | 3192168 |
| 4096 | last | SI v4 generated | Full | 1482.925 | 1353.263 | 2086.225 | 647640 |
| 4096 | last | SI v4 generated | Any | 1444.287 | 1381.369 | 1531.381 | 647392 |
| 4096 | last | SI v4 reflection | Full | 1511.062 | 1366.491 | 1605.922 | 647632 |
| 4096 | last | SI v4 reflection | Any | 1414.659 | 1347.047 | 1458.209 | 647384 |
| 4096 | last | CompareNETObjects | Full | 22441.100 | 21507.200 | 34321.600 | 17206536 |
| 4096 | last | CompareNETObjects | Any | 22219.650 | 21847.100 | 34529.500 | 17204392 |
| 4096 | last | SmartObjectDiffKit | Full | 1809.531 | 1740.650 | 1918.675 | 2211304 |
| 4096 | last | SmartObjectDiffKit | Any | 1864.781 | 1708.862 | 1976.025 | 2211328 |
| 4096 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | last | ObjectDiff.NET | Full | 2474.356 | 2380.844 | 2533.688 | 3192176 |
| 4096 | last | ObjectDiff.NET | Any | 2475.256 | 2420.206 | 2516.669 | 3192168 |
| 4096 | sparse | SI v4 generated | Full | 1508.816 | 1487.253 | 1552.497 | 974688 |
| 4096 | sparse | SI v4 generated | Any | 221.286 | 201.281 | 389.500 | 331496 |
| 4096 | sparse | SI v4 reflection | Full | 1580.234 | 1507.188 | 1631.475 | 974680 |
| 4096 | sparse | SI v4 reflection | Any | 209.913 | 199.114 | 210.220 | 331488 |
| 4096 | sparse | CompareNETObjects | Full | 23858.100 | 22506.950 | 36840.100 | 17289128 |
| 4096 | sparse | CompareNETObjects | Any | 3847.775 | 3577.637 | 4516.238 | 5511422 |
| 4096 | sparse | SmartObjectDiffKit | Full | 2080.575 | 2016.787 | 2845.506 | 2271952 |
| 4096 | sparse | SmartObjectDiffKit | Any | 2016.244 | 1906.631 | 2164.906 | 2271976 |
| 4096 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | sparse | ObjectDiff.NET | Full | 2466.762 | 2325.488 | 2598.831 | 3220104 |
| 4096 | sparse | ObjectDiff.NET | Any | 2457.656 | 2432.500 | 2551.656 | 3220096 |
| 4096 | all | SI v4 generated | Full | 2765.025 | 2179.863 | 3187.275 | 2414736 |
| 4096 | all | SI v4 generated | Any | 265.501 | 234.505 | 273.555 | 331496 |
| 4096 | all | SI v4 reflection | Full | 2574.394 | 2496.825 | 3057.819 | 2414728 |
| 4096 | all | SI v4 reflection | Any | 252.276 | 241.984 | 288.555 | 331488 |
| 4096 | all | CompareNETObjects | Full | 23060.700 | 22921.900 | 42025.300 | 18016160 |
| 4096 | all | CompareNETObjects | Any | 4503.163 | 3639.375 | 4614.825 | 5511512 |
| 4096 | all | SmartObjectDiffKit | Full | 2060.669 | 2053.000 | 2263.006 | 2801176 |
| 4096 | all | SmartObjectDiffKit | Any | 2028.362 | 2019.362 | 2298.562 | 2801200 |
| 4096 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | all | ObjectDiff.NET | Full | 2664.775 | 2453.456 | 2889.169 | 3454448 |
| 4096 | all | ObjectDiff.NET | Any | 2815.025 | 2647.363 | 4959.288 | 3454440 |

## Feature probes (observed native events; no speed ranking for different semantics)
### key distinct from position
- SI v4 generated: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
- SI v4 reflection: 1 native events
  - Modified: .Peaks[73].Area (10 -> 20)
- CompareNETObjects: 1 native events
  - Modified: Peaks[Id:73].Area (10 -> 20)
- SmartObjectDiffKit: 1 native events
  - Modified: Peaks[73].Area (10 -> 20)
- aqua-graphcompare: 1 native events
  - Modified: Peaks[73].Area (10 -> 20)
- ObjectDiff.NET: 1 native events
  - Modified: Peaks[73].Area (10 -> 20)
### duplicate key
- SI v4 generated: threw ArgumentException
- SI v4 reflection: threw ArgumentException
- CompareNETObjects: 5 native events
  - Modified: Peaks.Count (2 -> 1)
  - Modified: Peaks[Id:73].Area (10 -> 12)
  - Modified: Peaks[Id:73].Item (Peak { Id = 73, Area = 10, Channel = 1 } -> (null))
  - Modified: Peaks.Length (2 -> 1)
  - Modified: Peaks.LongLength (2 -> 1)
- SmartObjectDiffKit: 1 native events
  - Modified: Peaks[73].Area (10 -> 12)
- aqua-graphcompare: 3 native events
  - Modified: Peaks[73].Area (10 -> 12)
  - Modified: Peaks[73].Area (11 -> 12)
  - Modified: Peaks[73].Channel (2 -> 1)
- ObjectDiff.NET: threw ObjectDiffException
### reorder only
- SI v4 generated: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- SI v4 reflection: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- CompareNETObjects: 0 native events
- SmartObjectDiffKit: 0 native events
- aqua-graphcompare: 0 native events
- ObjectDiff.NET: 0 native events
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
- CompareNETObjects: 3 native events
  - Modified: Peaks[Id:2].Item (Peak { Id = 2, Area = 20, Channel = 0 } -> (null))
  - Modified: Peaks[Id:3].Area (30 -> 31)
  - Modified: Peaks[Id:4].Item ((null) -> Peak { Id = 4, Area = 40, Channel = 0 })
- SmartObjectDiffKit: 3 native events
  - Removed: Peaks[1] (Peak { Id = 2, Area = 20, Channel = 0 } -> )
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
- ObjectDiff.NET: 3 native events
  - Removed: Peaks[2] (Peak { Id = 2, Area = 20, Channel = 0 } -> )
  - Modified: Peaks[3].Area (30 -> 31)
  - Added: Peaks[4] ( -> Peak { Id = 4, Area = 40, Channel = 0 })
### empty collection
- SI v4 generated: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- SI v4 reflection: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- CompareNETObjects: 4 native events
  - Modified: Peaks.Count (0 -> 1)
  - Modified: Peaks[Id:1].Item ((null) -> Peak { Id = 1, Area = 10, Channel = 0 })
  - Modified: Peaks.Length (0 -> 1)
  - Modified: Peaks.LongLength (0 -> 1)
- SmartObjectDiffKit: 1 native events
  - Added: Peaks[1] ( -> Peak { Id = 1, Area = 10, Channel = 0 })
- aqua-graphcompare: 3 native events
  - Added: Peaks[1].Id ( -> 1)
  - Added: Peaks[1].Area ( -> 10)
  - Added: Peaks[1].Channel ( -> 0)
- ObjectDiff.NET: 1 native events
  - Added: Peaks[1] ( -> Peak { Id = 1, Area = 10, Channel = 0 })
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
