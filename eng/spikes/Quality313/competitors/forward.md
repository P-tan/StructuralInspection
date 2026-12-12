# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI v4 generated | Full | 246.423 | 143.138 | 306.557 | 23312 |
| 128 | none | SI v4 generated | Any | 240.089 | 149.539 | 535.434 | 23248 |
| 128 | none | SI v4 reflection | Full | 146.182 | 87.910 | 155.963 | 23377 |
| 128 | none | SI v4 reflection | Any | 73.786 | 59.568 | 74.006 | 23240 |
| 128 | none | CompareNETObjects | Full | 3253.706 | 2866.581 | 5435.756 | 631088 |
| 128 | none | CompareNETObjects | Any | 2593.506 | 2539.025 | 2733.137 | 631112 |
| 128 | none | SmartObjectDiffKit | Full | 467.809 | 405.902 | 494.219 | 69016 |
| 128 | none | SmartObjectDiffKit | Any | 421.148 | 388.323 | 436.837 | 69040 |
| 128 | none | aqua-graphcompare | Full | 169428.300 | 160507.200 | 184863.300 | 56729792 |
| 128 | none | aqua-graphcompare | Any | 169916.300 | 161472.600 | 175125.600 | 56729816 |
| 128 | none | ObjectDiff.NET | Full | 269.899 | 266.145 | 336.442 | 89728 |
| 128 | none | ObjectDiff.NET | Any | 106.327 | 103.288 | 130.009 | 89720 |
| 128 | first | SI v4 generated | Full | 63.707 | 60.615 | 68.554 | 25616 |
| 128 | first | SI v4 generated | Any | 14.301 | 13.071 | 23.336 | 20480 |
| 128 | first | SI v4 reflection | Full | 67.385 | 62.424 | 71.056 | 25608 |
| 128 | first | SI v4 reflection | Any | 13.569 | 12.707 | 20.162 | 20472 |
| 128 | first | CompareNETObjects | Full | 3587.738 | 2934.175 | 5727.012 | 631296 |
| 128 | first | CompareNETObjects | Any | 309.259 | 267.055 | 334.581 | 174789 |
| 128 | first | SmartObjectDiffKit | Full | 396.391 | 375.423 | 430.766 | 69200 |
| 128 | first | SmartObjectDiffKit | Any | 107.574 | 95.331 | 229.709 | 69202 |
| 128 | first | aqua-graphcompare | Full | 89133.400 | 87544.500 | 94046.000 | 56729960 |
| 128 | first | aqua-graphcompare | Any | 87811.000 | 84122.600 | 91116.600 | 56729984 |
| 128 | first | ObjectDiff.NET | Full | 66.413 | 64.110 | 71.859 | 89832 |
| 128 | first | ObjectDiff.NET | Any | 64.445 | 62.002 | 72.747 | 89824 |
| 128 | last | SI v4 generated | Full | 46.004 | 44.740 | 48.035 | 25616 |
| 128 | last | SI v4 generated | Any | 45.010 | 43.269 | 45.924 | 25368 |
| 128 | last | SI v4 reflection | Full | 43.145 | 42.228 | 47.405 | 25608 |
| 128 | last | SI v4 reflection | Any | 43.866 | 41.048 | 46.429 | 25360 |
| 128 | last | CompareNETObjects | Full | 425.627 | 410.080 | 435.767 | 539216 |
| 128 | last | CompareNETObjects | Any | 426.495 | 406.095 | 450.841 | 537072 |
| 128 | last | SmartObjectDiffKit | Full | 54.331 | 51.911 | 55.854 | 69200 |
| 128 | last | SmartObjectDiffKit | Any | 55.669 | 54.491 | 70.403 | 69224 |
| 128 | last | aqua-graphcompare | Full | 126287.300 | 94753.400 | 235710.800 | 56729960 |
| 128 | last | aqua-graphcompare | Any | 169231.000 | 166815.100 | 170691.800 | 56729984 |
| 128 | last | ObjectDiff.NET | Full | 117.963 | 106.999 | 118.393 | 89832 |
| 128 | last | ObjectDiff.NET | Any | 112.728 | 106.614 | 113.796 | 89824 |
| 128 | sparse | SI v4 generated | Full | 82.185 | 73.610 | 170.439 | 32128 |
| 128 | sparse | SI v4 generated | Any | 8.975 | 8.615 | 12.715 | 20480 |
| 128 | sparse | SI v4 reflection | Full | 50.105 | 46.080 | 53.403 | 32120 |
| 128 | sparse | SI v4 reflection | Any | 8.952 | 8.111 | 10.460 | 20472 |
| 128 | sparse | CompareNETObjects | Full | 419.461 | 381.933 | 429.408 | 541280 |
| 128 | sparse | CompareNETObjects | Any | 138.180 | 117.409 | 237.275 | 174360 |
| 128 | sparse | SmartObjectDiffKit | Full | 56.609 | 53.815 | 62.146 | 70976 |
| 128 | sparse | SmartObjectDiffKit | Any | 96.449 | 53.309 | 110.672 | 71000 |
| 128 | sparse | aqua-graphcompare | Full | 94818.100 | 86799.200 | 100391.500 | 56731544 |
| 128 | sparse | aqua-graphcompare | Any | 90609.600 | 89722.900 | 140529.700 | 56731664 |
| 128 | sparse | ObjectDiff.NET | Full | 75.717 | 63.775 | 104.498 | 90648 |
| 128 | sparse | ObjectDiff.NET | Any | 77.590 | 68.619 | 112.204 | 90640 |
| 128 | all | SI v4 generated | Full | 95.605 | 91.724 | 135.067 | 77104 |
| 128 | all | SI v4 generated | Any | 14.057 | 8.931 | 18.850 | 20480 |
| 128 | all | SI v4 reflection | Full | 98.817 | 93.491 | 245.759 | 77096 |
| 128 | all | SI v4 reflection | Any | 14.278 | 8.701 | 15.924 | 20472 |
| 128 | all | CompareNETObjects | Full | 597.916 | 425.559 | 843.514 | 560624 |
| 128 | all | CompareNETObjects | Any | 131.555 | 122.131 | 173.974 | 174360 |
| 128 | all | SmartObjectDiffKit | Full | 66.460 | 56.097 | 68.001 | 87560 |
| 128 | all | SmartObjectDiffKit | Any | 59.168 | 57.130 | 87.901 | 87584 |
| 128 | all | aqua-graphcompare | Full | 90423.700 | 86103.900 | 91431.500 | 56746288 |
| 128 | all | aqua-graphcompare | Any | 91018.200 | 87466.000 | 102305.200 | 56746272 |
| 128 | all | ObjectDiff.NET | Full | 71.280 | 68.940 | 73.918 | 98032 |
| 128 | all | ObjectDiff.NET | Any | 71.095 | 69.049 | 75.033 | 98024 |
| 1024 | none | SI v4 generated | Full | 325.087 | 322.519 | 351.105 | 130048 |
| 1024 | none | SI v4 generated | Any | 367.315 | 319.336 | 776.117 | 129984 |
| 1024 | none | SI v4 reflection | Full | 328.841 | 324.645 | 341.809 | 130040 |
| 1024 | none | SI v4 reflection | Any | 322.237 | 313.984 | 369.613 | 129976 |
| 1024 | none | CompareNETObjects | Full | 4082.125 | 3735.300 | 5718.863 | 4287416 |
| 1024 | none | CompareNETObjects | Any | 3971.438 | 3641.438 | 4900.300 | 4287440 |
| 1024 | none | SmartObjectDiffKit | Full | 423.906 | 412.248 | 444.791 | 607608 |
| 1024 | none | SmartObjectDiffKit | Any | 433.034 | 415.659 | 466.736 | 607632 |
| 1024 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | none | ObjectDiff.NET | Full | 548.697 | 525.188 | 576.197 | 769632 |
| 1024 | none | ObjectDiff.NET | Any | 543.197 | 520.356 | 553.364 | 769624 |
| 1024 | first | SI v4 generated | Full | 329.432 | 321.641 | 361.022 | 132352 |
| 1024 | first | SI v4 generated | Any | 40.123 | 38.099 | 46.260 | 84320 |
| 1024 | first | SI v4 reflection | Full | 320.251 | 317.613 | 506.987 | 132344 |
| 1024 | first | SI v4 reflection | Any | 39.367 | 37.166 | 79.892 | 84312 |
| 1024 | first | CompareNETObjects | Full | 3859.938 | 3807.625 | 4147.038 | 4287649 |
| 1024 | first | CompareNETObjects | Any | 921.366 | 893.641 | 966.028 | 1363792 |
| 1024 | first | SmartObjectDiffKit | Full | 430.177 | 412.730 | 439.292 | 607792 |
| 1024 | first | SmartObjectDiffKit | Any | 421.022 | 403.811 | 449.692 | 607816 |
| 1024 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | first | ObjectDiff.NET | Full | 530.656 | 517.525 | 540.969 | 769736 |
| 1024 | first | ObjectDiff.NET | Any | 541.914 | 526.386 | 558.378 | 769728 |
| 1024 | last | SI v4 generated | Full | 322.263 | 315.166 | 335.193 | 132352 |
| 1024 | last | SI v4 generated | Any | 320.665 | 304.591 | 337.612 | 132104 |
| 1024 | last | SI v4 reflection | Full | 322.748 | 308.072 | 349.820 | 132344 |
| 1024 | last | SI v4 reflection | Any | 318.402 | 296.140 | 323.518 | 132096 |
| 1024 | last | CompareNETObjects | Full | 3830.475 | 3765.900 | 4241.087 | 4287656 |
| 1024 | last | CompareNETObjects | Any | 3786.325 | 3746.938 | 3930.938 | 4285512 |
| 1024 | last | SmartObjectDiffKit | Full | 437.941 | 409.792 | 477.211 | 607792 |
| 1024 | last | SmartObjectDiffKit | Any | 412.363 | 405.420 | 432.416 | 607816 |
| 1024 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | last | ObjectDiff.NET | Full | 562.058 | 537.264 | 1816.089 | 769736 |
| 1024 | last | ObjectDiff.NET | Any | 538.114 | 518.848 | 543.175 | 769728 |
| 1024 | sparse | SI v4 generated | Full | 363.973 | 360.366 | 386.280 | 199816 |
| 1024 | sparse | SI v4 generated | Any | 38.472 | 37.311 | 41.526 | 84320 |
| 1024 | sparse | SI v4 reflection | Full | 378.641 | 360.651 | 391.661 | 199808 |
| 1024 | sparse | SI v4 reflection | Any | 38.790 | 38.008 | 40.881 | 84312 |
| 1024 | sparse | CompareNETObjects | Full | 3837.550 | 3652.575 | 3853.725 | 4307568 |
| 1024 | sparse | CompareNETObjects | Any | 937.638 | 876.381 | 1024.209 | 1363792 |
| 1024 | sparse | SmartObjectDiffKit | Full | 441.048 | 429.314 | 449.961 | 622952 |
| 1024 | sparse | SmartObjectDiffKit | Any | 424.178 | 418.761 | 443.216 | 622976 |
| 1024 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | sparse | ObjectDiff.NET | Full | 576.700 | 531.547 | 586.191 | 776736 |
| 1024 | sparse | ObjectDiff.NET | Any | 566.344 | 545.013 | 968.564 | 776728 |
| 1024 | all | SI v4 generated | Full | 671.564 | 664.545 | 705.328 | 559672 |
| 1024 | all | SI v4 generated | Any | 41.789 | 39.901 | 42.336 | 84320 |
| 1024 | all | SI v4 reflection | Full | 945.678 | 684.747 | 1480.889 | 559664 |
| 1024 | all | SI v4 reflection | Any | 47.266 | 43.411 | 103.034 | 84312 |
| 1024 | all | CompareNETObjects | Full | 4210.587 | 3931.775 | 5479.825 | 4482832 |
| 1024 | all | CompareNETObjects | Any | 975.428 | 877.903 | 1950.325 | 1363792 |
| 1024 | all | SmartObjectDiffKit | Full | 508.531 | 490.886 | 2188.422 | 755248 |
| 1024 | all | SmartObjectDiffKit | Any | 485.923 | 445.641 | 522.116 | 755272 |
| 1024 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | all | ObjectDiff.NET | Full | 584.544 | 548.222 | 674.678 | 835352 |
| 1024 | all | ObjectDiff.NET | Any | 579.644 | 556.420 | 583.186 | 835344 |
| 4096 | none | SI v4 generated | Full | 1604.263 | 1424.806 | 1892.381 | 519824 |
| 4096 | none | SI v4 generated | Any | 1467.250 | 1320.844 | 1579.850 | 519760 |
| 4096 | none | SI v4 reflection | Full | 1364.178 | 1324.250 | 1479.206 | 519816 |
| 4096 | none | SI v4 reflection | Any | 1410.872 | 1337.922 | 1550.647 | 519752 |
| 4096 | none | CompareNETObjects | Full | 24691.300 | 23766.300 | 77726.250 | 17206296 |
| 4096 | none | CompareNETObjects | Any | 24357.200 | 23174.300 | 45150.300 | 17206320 |
| 4096 | none | SmartObjectDiffKit | Full | 1900.963 | 1863.169 | 2095.406 | 2211120 |
| 4096 | none | SmartObjectDiffKit | Any | 1955.600 | 1888.150 | 2156.150 | 2211144 |
| 4096 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | none | ObjectDiff.NET | Full | 2653.556 | 2583.706 | 2782.719 | 3192072 |
| 4096 | none | ObjectDiff.NET | Any | 2715.581 | 2538.350 | 3406.156 | 3192064 |
| 4096 | first | SI v4 generated | Full | 1419.941 | 1372.469 | 2583.572 | 522128 |
| 4096 | first | SI v4 generated | Any | 225.829 | 212.037 | 541.828 | 327024 |
| 4096 | first | SI v4 reflection | Full | 2001.956 | 1780.506 | 2601.844 | 522120 |
| 4096 | first | SI v4 reflection | Any | 324.911 | 299.623 | 344.567 | 327016 |
| 4096 | first | CompareNETObjects | Full | 25389.400 | 23495.250 | 37658.350 | 17206504 |
| 4096 | first | CompareNETObjects | Any | 4734.225 | 4047.600 | 5385.850 | 5511422 |
| 4096 | first | SmartObjectDiffKit | Full | 2533.688 | 1967.625 | 6452.444 | 2211304 |
| 4096 | first | SmartObjectDiffKit | Any | 3045.469 | 2063.531 | 3739.006 | 2211328 |
| 4096 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | first | ObjectDiff.NET | Full | 2884.125 | 2292.244 | 3628.419 | 3192176 |
| 4096 | first | ObjectDiff.NET | Any | 2843.625 | 2551.938 | 3859.688 | 3192168 |
| 4096 | last | SI v4 generated | Full | 1294.119 | 1257.056 | 1880.106 | 522128 |
| 4096 | last | SI v4 generated | Any | 1545.312 | 1324.438 | 1851.844 | 521880 |
| 4096 | last | SI v4 reflection | Full | 1401.369 | 1298.756 | 1819.394 | 522120 |
| 4096 | last | SI v4 reflection | Any | 2085.175 | 1537.588 | 2531.688 | 521872 |
| 4096 | last | CompareNETObjects | Full | 24858.500 | 23405.100 | 59782.300 | 17206536 |
| 4096 | last | CompareNETObjects | Any | 27377.000 | 24246.550 | 34387.100 | 17204392 |
| 4096 | last | SmartObjectDiffKit | Full | 2164.950 | 1825.075 | 2604.825 | 2211304 |
| 4096 | last | SmartObjectDiffKit | Any | 2262.213 | 1936.544 | 3187.094 | 2211328 |
| 4096 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | last | ObjectDiff.NET | Full | 8928.575 | 5405.262 | 11381.812 | 3192176 |
| 4096 | last | ObjectDiff.NET | Any | 5628.050 | 4866.375 | 16847.825 | 3192168 |
| 4096 | sparse | SI v4 generated | Full | 1755.519 | 1590.900 | 3345.675 | 797768 |
| 4096 | sparse | SI v4 generated | Any | 240.800 | 194.562 | 1273.963 | 327024 |
| 4096 | sparse | SI v4 reflection | Full | 1683.037 | 1442.900 | 3738.400 | 797760 |
| 4096 | sparse | SI v4 reflection | Any | 354.438 | 327.937 | 365.373 | 327016 |
| 4096 | sparse | CompareNETObjects | Full | 73381.200 | 38077.600 | 163656.100 | 17289128 |
| 4096 | sparse | CompareNETObjects | Any | 35012.275 | 10126.250 | 46804.350 | 5509220 |
| 4096 | sparse | SmartObjectDiffKit | Full | 6120.275 | 5055.775 | 9921.450 | 2271952 |
| 4096 | sparse | SmartObjectDiffKit | Any | 12463.000 | 5770.475 | 17883.725 | 2271976 |
| 4096 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | sparse | ObjectDiff.NET | Full | 7772.725 | 4437.775 | 10675.575 | 3220104 |
| 4096 | sparse | ObjectDiff.NET | Any | 6481.275 | 3459.225 | 10775.775 | 3220096 |
| 4096 | all | SI v4 generated | Full | 8594.250 | 5674.975 | 13448.750 | 2237816 |
| 4096 | all | SI v4 generated | Any | 523.686 | 302.747 | 620.569 | 327024 |
| 4096 | all | SI v4 reflection | Full | 4458.150 | 3920.600 | 8500.800 | 2237808 |
| 4096 | all | SI v4 reflection | Any | 330.531 | 319.325 | 383.072 | 327016 |
| 4096 | all | CompareNETObjects | Full | 45563.400 | 26151.300 | 67007.500 | 18016160 |
| 4096 | all | CompareNETObjects | Any | 12819.500 | 7708.800 | 30312.500 | 5509040 |
| 4096 | all | SmartObjectDiffKit | Full | 5044.850 | 3183.950 | 9829.850 | 2801176 |
| 4096 | all | SmartObjectDiffKit | Any | 4158.550 | 3625.900 | 6010.900 | 2801200 |
| 4096 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | all | ObjectDiff.NET | Full | 3266.400 | 3086.600 | 7389.100 | 3454448 |
| 4096 | all | ObjectDiff.NET | Any | 6512.038 | 4731.663 | 9302.425 | 3454440 |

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
