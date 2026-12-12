# Competitor comparison: .NET 10.0.16, Debian GNU/Linux 13 (trixie), X64, CPU count 4
Source build: StructuralInspection v4; fixed competitor packages: CompareNETObjects 4.84.0, SmartObjectDiffKit 1.0.1, ObjectDiff.Net 0.3.0, aqua-graphcompare 1.4.0
Full native result, warm reusable options, median of 5 batches; allocation = current-thread managed B/op.

## Full result and change-existence (same-key same-order input)
| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | ObjectDiff.NET | Full | 886.500 | 642.898 | 1203.427 | 89728 |
| 128 | none | ObjectDiff.NET | Any | 556.169 | 542.736 | 1037.830 | 89752 |
| 128 | none | aqua-graphcompare | Full | 163789.400 | 153090.900 | 232971.200 | 56745192 |
| 128 | none | aqua-graphcompare | Any | 144985.900 | 142595.200 | 149631.100 | 56745216 |
| 128 | none | SmartObjectDiffKit | Full | 361.573 | 351.462 | 449.628 | 69016 |
| 128 | none | SmartObjectDiffKit | Any | 419.127 | 337.066 | 438.341 | 69040 |
| 128 | none | CompareNETObjects | Full | 2018.344 | 1946.981 | 2392.881 | 631088 |
| 128 | none | CompareNETObjects | Any | 1727.412 | 1612.031 | 2109.331 | 631112 |
| 128 | none | SI v4 reflection | Full | 148.728 | 124.136 | 192.861 | 23496 |
| 128 | none | SI v4 reflection | Any | 88.659 | 68.335 | 232.828 | 23432 |
| 128 | none | SI v4 generated | Full | 74.852 | 65.803 | 109.835 | 23312 |
| 128 | none | SI v4 generated | Any | 50.871 | 41.198 | 64.540 | 23248 |
| 128 | first | ObjectDiff.NET | Full | 93.638 | 65.518 | 184.621 | 89832 |
| 128 | first | ObjectDiff.NET | Any | 75.941 | 61.395 | 79.577 | 89824 |
| 128 | first | aqua-graphcompare | Full | 86189.000 | 83367.600 | 87176.100 | 56745360 |
| 128 | first | aqua-graphcompare | Any | 86763.600 | 84646.000 | 92007.000 | 56745384 |
| 128 | first | SmartObjectDiffKit | Full | 58.764 | 54.784 | 60.950 | 69160 |
| 128 | first | SmartObjectDiffKit | Any | 54.499 | 51.118 | 60.139 | 69184 |
| 128 | first | CompareNETObjects | Full | 1621.756 | 1377.606 | 2511.684 | 631296 |
| 128 | first | CompareNETObjects | Any | 339.966 | 330.113 | 378.664 | 174684 |
| 128 | first | SI v4 reflection | Full | 45.898 | 44.971 | 63.488 | 25608 |
| 128 | first | SI v4 reflection | Any | 9.492 | 8.595 | 14.626 | 20472 |
| 128 | first | SI v4 generated | Full | 58.051 | 49.917 | 273.104 | 25616 |
| 128 | first | SI v4 generated | Any | 9.216 | 9.087 | 9.843 | 20480 |
| 128 | last | ObjectDiff.NET | Full | 66.056 | 63.647 | 68.393 | 89832 |
| 128 | last | ObjectDiff.NET | Any | 63.831 | 60.975 | 67.536 | 89824 |
| 128 | last | aqua-graphcompare | Full | 85815.800 | 83365.200 | 91565.700 | 56745496 |
| 128 | last | aqua-graphcompare | Any | 86525.800 | 85288.700 | 91523.400 | 56745384 |
| 128 | last | SmartObjectDiffKit | Full | 55.191 | 52.226 | 58.667 | 69160 |
| 128 | last | SmartObjectDiffKit | Any | 56.405 | 54.840 | 65.930 | 69184 |
| 128 | last | CompareNETObjects | Full | 469.353 | 466.311 | 496.845 | 539216 |
| 128 | last | CompareNETObjects | Any | 453.750 | 449.288 | 487.730 | 537072 |
| 128 | last | SI v4 reflection | Full | 45.236 | 43.804 | 61.037 | 25608 |
| 128 | last | SI v4 reflection | Any | 61.608 | 60.762 | 63.367 | 25360 |
| 128 | last | SI v4 generated | Full | 61.830 | 60.328 | 66.825 | 25616 |
| 128 | last | SI v4 generated | Any | 58.863 | 58.497 | 61.225 | 25368 |
| 128 | sparse | ObjectDiff.NET | Full | 104.000 | 97.602 | 125.697 | 90648 |
| 128 | sparse | ObjectDiff.NET | Any | 101.001 | 99.558 | 108.315 | 90640 |
| 128 | sparse | aqua-graphcompare | Full | 146580.700 | 143601.700 | 154963.200 | 56746944 |
| 128 | sparse | aqua-graphcompare | Any | 86118.500 | 78835.700 | 143613.500 | 56747064 |
| 128 | sparse | SmartObjectDiffKit | Full | 57.502 | 54.393 | 89.480 | 70936 |
| 128 | sparse | SmartObjectDiffKit | Any | 104.339 | 94.167 | 107.974 | 70960 |
| 128 | sparse | CompareNETObjects | Full | 897.206 | 805.567 | 1112.945 | 541280 |
| 128 | sparse | CompareNETObjects | Any | 267.662 | 248.688 | 280.941 | 174360 |
| 128 | sparse | SI v4 reflection | Full | 86.028 | 65.339 | 134.923 | 32120 |
| 128 | sparse | SI v4 reflection | Any | 14.058 | 12.285 | 17.629 | 20472 |
| 128 | sparse | SI v4 generated | Full | 67.852 | 64.428 | 71.782 | 32128 |
| 128 | sparse | SI v4 generated | Any | 13.638 | 12.465 | 15.499 | 20480 |
| 128 | all | ObjectDiff.NET | Full | 113.625 | 107.530 | 126.730 | 98032 |
| 128 | all | ObjectDiff.NET | Any | 108.033 | 101.629 | 119.127 | 98024 |
| 128 | all | aqua-graphcompare | Full | 150495.700 | 141366.000 | 167728.300 | 56761688 |
| 128 | all | aqua-graphcompare | Any | 87899.600 | 85227.900 | 89076.500 | 56761672 |
| 128 | all | SmartObjectDiffKit | Full | 65.440 | 60.079 | 67.395 | 87520 |
| 128 | all | SmartObjectDiffKit | Any | 62.247 | 61.594 | 68.538 | 87544 |
| 128 | all | CompareNETObjects | Full | 504.416 | 481.952 | 543.402 | 560624 |
| 128 | all | CompareNETObjects | Any | 169.879 | 159.048 | 198.296 | 174360 |
| 128 | all | SI v4 reflection | Full | 126.357 | 78.180 | 199.230 | 77096 |
| 128 | all | SI v4 reflection | Any | 9.154 | 8.582 | 10.380 | 20472 |
| 128 | all | SI v4 generated | Full | 78.696 | 74.619 | 80.258 | 77104 |
| 128 | all | SI v4 generated | Any | 9.003 | 8.597 | 9.111 | 20480 |
| 1024 | none | ObjectDiff.NET | Full | 516.922 | 504.750 | 533.161 | 769632 |
| 1024 | none | ObjectDiff.NET | Any | 522.916 | 500.902 | 572.742 | 769624 |
| 1024 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | none | SmartObjectDiffKit | Full | 428.141 | 412.617 | 481.198 | 607568 |
| 1024 | none | SmartObjectDiffKit | Any | 434.370 | 429.527 | 887.309 | 607592 |
| 1024 | none | CompareNETObjects | Full | 4345.238 | 4086.825 | 4640.650 | 4287416 |
| 1024 | none | CompareNETObjects | Any | 4325.425 | 4087.363 | 4723.387 | 4287440 |
| 1024 | none | SI v4 reflection | Full | 332.229 | 313.698 | 334.545 | 130040 |
| 1024 | none | SI v4 reflection | Any | 317.711 | 307.777 | 332.039 | 129976 |
| 1024 | none | SI v4 generated | Full | 321.730 | 307.603 | 338.040 | 130048 |
| 1024 | none | SI v4 generated | Any | 318.548 | 307.857 | 335.092 | 129984 |
| 1024 | first | ObjectDiff.NET | Full | 878.663 | 526.581 | 953.914 | 769736 |
| 1024 | first | ObjectDiff.NET | Any | 521.869 | 494.444 | 901.995 | 769728 |
| 1024 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | first | SmartObjectDiffKit | Full | 467.273 | 435.352 | 499.509 | 607752 |
| 1024 | first | SmartObjectDiffKit | Any | 444.066 | 431.559 | 672.722 | 607776 |
| 1024 | first | CompareNETObjects | Full | 4494.775 | 4368.975 | 4614.500 | 4287624 |
| 1024 | first | CompareNETObjects | Any | 1304.344 | 1231.803 | 2383.456 | 1363792 |
| 1024 | first | SI v4 reflection | Full | 958.825 | 850.942 | 1013.638 | 132344 |
| 1024 | first | SI v4 reflection | Any | 39.070 | 36.731 | 95.972 | 84312 |
| 1024 | first | SI v4 generated | Full | 304.803 | 302.259 | 331.540 | 132352 |
| 1024 | first | SI v4 generated | Any | 36.204 | 35.103 | 37.525 | 84320 |
| 1024 | last | ObjectDiff.NET | Full | 483.119 | 480.887 | 528.131 | 769736 |
| 1024 | last | ObjectDiff.NET | Any | 474.528 | 467.925 | 514.025 | 769728 |
| 1024 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | last | SmartObjectDiffKit | Full | 409.733 | 394.230 | 421.233 | 607752 |
| 1024 | last | SmartObjectDiffKit | Any | 414.475 | 402.281 | 452.392 | 607776 |
| 1024 | last | CompareNETObjects | Full | 3965.700 | 3894.275 | 4211.550 | 4287656 |
| 1024 | last | CompareNETObjects | Any | 4137.700 | 3910.600 | 4345.712 | 4285512 |
| 1024 | last | SI v4 reflection | Full | 304.850 | 300.405 | 307.525 | 132344 |
| 1024 | last | SI v4 reflection | Any | 305.564 | 289.402 | 324.009 | 132096 |
| 1024 | last | SI v4 generated | Full | 299.136 | 291.891 | 308.032 | 132352 |
| 1024 | last | SI v4 generated | Any | 301.066 | 293.027 | 375.645 | 132104 |
| 1024 | sparse | ObjectDiff.NET | Full | 477.411 | 470.861 | 503.711 | 776736 |
| 1024 | sparse | ObjectDiff.NET | Any | 752.369 | 747.459 | 842.828 | 776728 |
| 1024 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | sparse | SmartObjectDiffKit | Full | 407.044 | 404.283 | 418.872 | 622912 |
| 1024 | sparse | SmartObjectDiffKit | Any | 479.184 | 413.777 | 669.678 | 622936 |
| 1024 | sparse | CompareNETObjects | Full | 4337.988 | 3991.600 | 6290.100 | 4307568 |
| 1024 | sparse | CompareNETObjects | Any | 1168.100 | 1130.138 | 1696.037 | 1363792 |
| 1024 | sparse | SI v4 reflection | Full | 352.273 | 323.802 | 458.288 | 199808 |
| 1024 | sparse | SI v4 reflection | Any | 55.947 | 50.171 | 63.503 | 84312 |
| 1024 | sparse | SI v4 generated | Full | 459.262 | 438.084 | 535.206 | 199816 |
| 1024 | sparse | SI v4 generated | Any | 67.463 | 54.646 | 85.765 | 84320 |
| 1024 | all | ObjectDiff.NET | Full | 1046.320 | 779.367 | 1514.925 | 835352 |
| 1024 | all | ObjectDiff.NET | Any | 804.356 | 740.653 | 875.391 | 835344 |
| 1024 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 1024 | all | SmartObjectDiffKit | Full | 673.441 | 555.034 | 894.053 | 755208 |
| 1024 | all | SmartObjectDiffKit | Any | 798.397 | 745.386 | 1073.200 | 755232 |
| 1024 | all | CompareNETObjects | Full | 9771.775 | 6909.450 | 12013.650 | 4482832 |
| 1024 | all | CompareNETObjects | Any | 3019.206 | 1988.119 | 3535.050 | 1363792 |
| 1024 | all | SI v4 reflection | Full | 1591.597 | 846.119 | 3700.781 | 559664 |
| 1024 | all | SI v4 reflection | Any | 55.270 | 36.562 | 129.940 | 84312 |
| 1024 | all | SI v4 generated | Full | 844.041 | 741.231 | 1289.597 | 559672 |
| 1024 | all | SI v4 generated | Any | 75.212 | 55.698 | 152.777 | 84320 |
| 4096 | none | ObjectDiff.NET | Full | 4619.363 | 4153.663 | 6272.438 | 3192072 |
| 4096 | none | ObjectDiff.NET | Any | 6293.512 | 3877.000 | 7115.012 | 3192064 |
| 4096 | none | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | none | SmartObjectDiffKit | Full | 3589.825 | 2872.050 | 15426.475 | 2211080 |
| 4096 | none | SmartObjectDiffKit | Any | 3860.887 | 3421.762 | 6379.775 | 2211104 |
| 4096 | none | CompareNETObjects | Full | 49212.000 | 39057.300 | 82953.800 | 17206296 |
| 4096 | none | CompareNETObjects | Any | 45974.600 | 39644.300 | 88554.800 | 17206320 |
| 4096 | none | SI v4 reflection | Full | 2595.350 | 1735.412 | 3149.344 | 519816 |
| 4096 | none | SI v4 reflection | Any | 1987.331 | 1711.506 | 2916.262 | 519752 |
| 4096 | none | SI v4 generated | Full | 2271.544 | 1747.044 | 3698.394 | 519824 |
| 4096 | none | SI v4 generated | Any | 2074.863 | 1593.775 | 3155.419 | 519760 |
| 4096 | first | ObjectDiff.NET | Full | 5688.650 | 3808.213 | 10921.812 | 3192176 |
| 4096 | first | ObjectDiff.NET | Any | 13337.250 | 12348.900 | 18268.250 | 3192168 |
| 4096 | first | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | first | SmartObjectDiffKit | Full | 13993.400 | 4429.300 | 30733.900 | 2211264 |
| 4096 | first | SmartObjectDiffKit | Any | 3374.500 | 2983.800 | 9035.700 | 2211288 |
| 4096 | first | CompareNETObjects | Full | 48280.400 | 37447.000 | 76978.700 | 17206504 |
| 4096 | first | CompareNETObjects | Any | 8167.188 | 5964.113 | 9427.775 | 5511422 |
| 4096 | first | SI v4 reflection | Full | 2029.112 | 1858.812 | 2152.325 | 522120 |
| 4096 | first | SI v4 reflection | Any | 517.443 | 397.668 | 790.975 | 327016 |
| 4096 | first | SI v4 generated | Full | 3892.613 | 2729.450 | 5268.731 | 522128 |
| 4096 | first | SI v4 generated | Any | 362.878 | 307.539 | 1676.344 | 327024 |
| 4096 | last | ObjectDiff.NET | Full | 3919.675 | 3430.738 | 5494.337 | 3192176 |
| 4096 | last | ObjectDiff.NET | Any | 4290.913 | 3673.088 | 6025.925 | 3192168 |
| 4096 | last | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | last | SmartObjectDiffKit | Full | 3886.150 | 2972.838 | 5598.363 | 2211264 |
| 4096 | last | SmartObjectDiffKit | Any | 4147.863 | 3236.575 | 6106.350 | 2211288 |
| 4096 | last | CompareNETObjects | Full | 53375.400 | 38612.200 | 74181.500 | 17206536 |
| 4096 | last | CompareNETObjects | Any | 33278.700 | 23328.100 | 52362.000 | 17204392 |
| 4096 | last | SI v4 reflection | Full | 1897.550 | 1406.862 | 3239.794 | 522120 |
| 4096 | last | SI v4 reflection | Any | 2391.828 | 1480.381 | 3906.562 | 521872 |
| 4096 | last | SI v4 generated | Full | 1925.806 | 1768.044 | 1973.537 | 522128 |
| 4096 | last | SI v4 generated | Any | 1788.750 | 1729.725 | 2330.713 | 521880 |
| 4096 | sparse | ObjectDiff.NET | Full | 4533.525 | 4112.087 | 6749.387 | 3220104 |
| 4096 | sparse | ObjectDiff.NET | Any | 4718.100 | 3710.500 | 6499.025 | 3220096 |
| 4096 | sparse | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | sparse | SmartObjectDiffKit | Full | 3597.325 | 2914.175 | 8384.675 | 2271912 |
| 4096 | sparse | SmartObjectDiffKit | Any | 3632.887 | 3437.312 | 5924.688 | 2271936 |
| 4096 | sparse | CompareNETObjects | Full | 51126.300 | 24670.200 | 85965.500 | 17289128 |
| 4096 | sparse | CompareNETObjects | Any | 12309.312 | 8531.737 | 12400.062 | 5511422 |
| 4096 | sparse | SI v4 reflection | Full | 3167.750 | 2075.406 | 3224.600 | 797760 |
| 4096 | sparse | SI v4 reflection | Any | 460.610 | 353.788 | 549.387 | 327016 |
| 4096 | sparse | SI v4 generated | Full | 2382.675 | 1919.138 | 5151.750 | 797768 |
| 4096 | sparse | SI v4 generated | Any | 497.709 | 325.903 | 556.987 | 327024 |
| 4096 | all | ObjectDiff.NET | Full | 5544.762 | 4020.838 | 6659.688 | 3454448 |
| 4096 | all | ObjectDiff.NET | Any | 3236.050 | 3029.713 | 4527.075 | 3454440 |
| 4096 | all | aqua-graphcompare | SKIPPED (resource budget; see aqua-initial-results.md) | - | - | - | - |
| 4096 | all | SmartObjectDiffKit | Full | 4169.387 | 3629.238 | 6783.050 | 2801136 |
| 4096 | all | SmartObjectDiffKit | Any | 6624.863 | 4250.925 | 15338.550 | 2801160 |
| 4096 | all | CompareNETObjects | Full | 124377.500 | 33289.700 | 205675.700 | 18016160 |
| 4096 | all | CompareNETObjects | Any | 15299.250 | 8188.900 | 35159.350 | 5509040 |
| 4096 | all | SI v4 reflection | Full | 8434.400 | 5528.000 | 17072.300 | 2237808 |
| 4096 | all | SI v4 reflection | Any | 1028.869 | 698.745 | 1148.745 | 327016 |
| 4096 | all | SI v4 generated | Full | 16221.950 | 5330.250 | 20926.700 | 2237816 |
| 4096 | all | SI v4 generated | Any | 946.311 | 746.737 | 1214.734 | 327024 |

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
