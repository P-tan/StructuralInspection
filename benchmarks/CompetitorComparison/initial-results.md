# 初回実測（2026-12-10）

[Workflow 48534415434](https://github.com/P-tan/StructuralInspection/actions/runs/48534415434)、commit f0e8a75dbf13a210964db1ad50bcd104816edf63。 .NET 10.0.16 / Ubuntu 26.04.1 LTS / x64 / 4 logical CPUs。共有ランナー、固定順の予備測定。128要素の初期ケースはJIT等による大きなばらつきあり。空コレクションの実行時型が左右で異なったため該当プローブは型差も含む。修正版で再測定する。

| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI generated | Full | 184.330 | 181.884 | 204.843 | 45552 |
| 128 | none | SI generated | Any | 199.549 | 62.332 | 318.743 | 45576 |
| 128 | none | SI reflection | Full | 66.178 | 42.885 | 90.862 | 64120 |
| 128 | none | SI reflection | Any | 44.175 | 43.098 | 44.909 | 64128 |
| 128 | none | CompareNETObjects | Full | 1996.156 | 1837.381 | 2103.125 | 622928 |
| 128 | none | CompareNETObjects | Any | 1957.787 | 1855.088 | 1986.025 | 622952 |
| 128 | none | SmartObjectDiffKit | Full | 388.455 | 294.652 | 484.162 | 64920 |
| 128 | none | SmartObjectDiffKit | Any | 324.217 | 298.284 | 447.764 | 64944 |
| 128 | none | ObjectDiff.NET | Full | 199.209 | 198.327 | 204.180 | 82928 |
| 128 | none | ObjectDiff.NET | Any | 75.872 | 74.320 | 117.625 | 82952 |
| 128 | first | SI generated | Full | 29.185 | 28.842 | 33.595 | 45888 |
| 128 | first | SI generated | Any | 5.338 | 5.282 | 5.433 | 13368 |
| 128 | first | SI reflection | Full | 43.235 | 43.185 | 43.461 | 64392 |
| 128 | first | SI reflection | Any | 5.774 | 5.718 | 5.870 | 13424 |
| 128 | first | CompareNETObjects | Full | 2226.856 | 1789.744 | 2338.731 | 623136 |
| 128 | first | CompareNETObjects | Any | 169.128 | 166.445 | 173.532 | 172784 |
| 128 | first | SmartObjectDiffKit | Full | 156.364 | 147.170 | 211.737 | 65096 |
| 128 | first | SmartObjectDiffKit | Any | 61.265 | 60.896 | 70.940 | 65120 |
| 128 | first | ObjectDiff.NET | Full | 69.937 | 69.375 | 81.901 | 83032 |
| 128 | first | ObjectDiff.NET | Any | 69.421 | 69.004 | 69.928 | 83024 |
| 128 | last | SI generated | Full | 28.872 | 28.701 | 29.083 | 45888 |
| 128 | last | SI generated | Any | 28.142 | 28.024 | 29.356 | 45880 |
| 128 | last | SI reflection | Full | 43.403 | 42.769 | 43.579 | 64392 |
| 128 | last | SI reflection | Any | 42.638 | 42.295 | 45.761 | 64224 |
| 128 | last | CompareNETObjects | Full | 448.925 | 444.233 | 529.444 | 531046 |
| 128 | last | CompareNETObjects | Any | 439.706 | 423.422 | 517.964 | 528910 |
| 128 | last | SmartObjectDiffKit | Full | 62.795 | 61.437 | 64.386 | 65104 |
| 128 | last | SmartObjectDiffKit | Any | 60.907 | 60.782 | 61.373 | 65128 |
| 128 | last | ObjectDiff.NET | Full | 69.944 | 69.444 | 70.690 | 83032 |
| 128 | last | ObjectDiff.NET | Any | 69.608 | 69.477 | 70.501 | 83024 |
| 128 | sparse | SI generated | Full | 32.163 | 31.929 | 32.683 | 49632 |
| 128 | sparse | SI generated | Any | 5.427 | 5.389 | 5.486 | 13368 |
| 128 | sparse | SI reflection | Full | 45.495 | 45.293 | 45.874 | 66728 |
| 128 | sparse | SI reflection | Any | 5.912 | 5.875 | 6.096 | 13424 |
| 128 | sparse | CompareNETObjects | Full | 430.567 | 428.016 | 450.261 | 533110 |
| 128 | sparse | CompareNETObjects | Any | 129.677 | 128.038 | 132.424 | 172408 |
| 128 | sparse | SmartObjectDiffKit | Full | 61.441 | 61.159 | 61.743 | 66872 |
| 128 | sparse | SmartObjectDiffKit | Any | 61.360 | 61.299 | 61.664 | 66896 |
| 128 | sparse | ObjectDiff.NET | Full | 70.285 | 69.836 | 70.976 | 83848 |
| 128 | sparse | ObjectDiff.NET | Any | 70.180 | 69.610 | 70.565 | 83840 |
| 128 | all | SI generated | Full | 49.415 | 48.978 | 50.419 | 85512 |
| 128 | all | SI generated | Any | 5.397 | 5.353 | 5.467 | 13368 |
| 128 | all | SI reflection | Full | 61.106 | 60.722 | 61.392 | 89792 |
| 128 | all | SI reflection | Any | 5.906 | 5.874 | 5.928 | 13424 |
| 128 | all | CompareNETObjects | Full | 451.997 | 451.272 | 466.716 | 552454 |
| 128 | all | CompareNETObjects | Any | 130.580 | 127.709 | 137.683 | 172408 |
| 128 | all | SmartObjectDiffKit | Full | 66.423 | 65.910 | 66.665 | 83384 |
| 128 | all | SmartObjectDiffKit | Any | 67.008 | 65.949 | 67.078 | 83408 |
| 128 | all | ObjectDiff.NET | Full | 73.596 | 73.117 | 73.706 | 91232 |
| 128 | all | ObjectDiff.NET | Any | 73.998 | 73.667 | 74.474 | 91224 |
| 1024 | none | SI generated | Full | 222.356 | 219.484 | 223.731 | 352080 |
| 1024 | none | SI generated | Any | 224.075 | 220.749 | 233.855 | 352104 |
| 1024 | none | SI reflection | Full | 336.714 | 335.760 | 337.856 | 499656 |
| 1024 | none | SI reflection | Any | 338.794 | 334.337 | 340.695 | 499680 |
| 1024 | none | CompareNETObjects | Full | 4176.425 | 4097.850 | 4391.087 | 4260526 |
| 1024 | none | CompareNETObjects | Any | 4092.950 | 4020.075 | 4150.250 | 4260550 |
| 1024 | none | SmartObjectDiffKit | Full | 496.927 | 488.595 | 498.908 | 598008 |
| 1024 | none | SmartObjectDiffKit | Any | 498.681 | 495.091 | 501.044 | 598032 |
| 1024 | none | ObjectDiff.NET | Full | 583.489 | 578.170 | 595.117 | 750352 |
| 1024 | none | ObjectDiff.NET | Any | 585.666 | 576.073 | 588.258 | 750344 |
| 1024 | first | SI generated | Full | 220.887 | 218.715 | 222.038 | 352416 |
| 1024 | first | SI generated | Any | 34.064 | 33.500 | 34.360 | 90520 |
| 1024 | first | SI reflection | Full | 337.098 | 333.125 | 338.318 | 499944 |
| 1024 | first | SI reflection | Any | 37.550 | 37.000 | 38.063 | 90576 |
| 1024 | first | CompareNETObjects | Full | 4160.613 | 4040.188 | 4202.238 | 4260784 |
| 1024 | first | CompareNETObjects | Any | 1031.409 | 1010.828 | 1069.194 | 1362472 |
| 1024 | first | SmartObjectDiffKit | Full | 502.512 | 496.552 | 503.189 | 598184 |
| 1024 | first | SmartObjectDiffKit | Any | 496.664 | 493.853 | 504.562 | 598208 |
| 1024 | first | ObjectDiff.NET | Full | 588.873 | 584.864 | 592.069 | 750456 |
| 1024 | first | ObjectDiff.NET | Any | 580.967 | 580.034 | 584.666 | 750448 |
| 1024 | last | SI generated | Full | 222.031 | 221.645 | 225.446 | 352416 |
| 1024 | last | SI generated | Any | 219.927 | 217.542 | 220.733 | 352408 |
| 1024 | last | SI reflection | Full | 338.880 | 336.936 | 340.331 | 499944 |
| 1024 | last | SI reflection | Any | 341.549 | 334.312 | 422.160 | 499776 |
| 1024 | last | CompareNETObjects | Full | 4161.913 | 4079.537 | 4273.625 | 4260816 |
| 1024 | last | CompareNETObjects | Any | 4090.925 | 4067.825 | 4220.275 | 4258672 |
| 1024 | last | SmartObjectDiffKit | Full | 500.944 | 495.750 | 503.656 | 598192 |
| 1024 | last | SmartObjectDiffKit | Any | 500.053 | 496.119 | 527.166 | 598216 |
| 1024 | last | ObjectDiff.NET | Full | 591.500 | 585.381 | 593.244 | 750456 |
| 1024 | last | ObjectDiff.NET | Any | 581.822 | 579.763 | 584.920 | 750448 |
| 1024 | sparse | SI generated | Full | 242.092 | 241.028 | 247.743 | 384240 |
| 1024 | sparse | SI generated | Any | 33.225 | 32.769 | 34.292 | 90520 |
| 1024 | sparse | SI reflection | Full | 357.405 | 354.405 | 358.299 | 520344 |
| 1024 | sparse | SI reflection | Any | 36.985 | 36.546 | 37.242 | 90576 |
| 1024 | sparse | CompareNETObjects | Full | 4253.988 | 4206.938 | 4315.512 | 4280728 |
| 1024 | sparse | CompareNETObjects | Any | 1005.259 | 995.441 | 1031.978 | 1361900 |
| 1024 | sparse | SmartObjectDiffKit | Full | 503.425 | 501.033 | 512.803 | 613344 |
| 1024 | sparse | SmartObjectDiffKit | Any | 507.072 | 503.159 | 510.403 | 613368 |
| 1024 | sparse | ObjectDiff.NET | Full | 597.608 | 592.766 | 601.691 | 757456 |
| 1024 | sparse | ObjectDiff.NET | Any | 590.720 | 585.702 | 611.850 | 757448 |
| 1024 | all | SI generated | Full | 405.597 | 398.095 | 414.302 | 671592 |
| 1024 | all | SI generated | Any | 34.602 | 34.244 | 34.778 | 90520 |
| 1024 | all | SI reflection | Full | 498.033 | 490.089 | 500.927 | 704544 |
| 1024 | all | SI reflection | Any | 38.487 | 37.487 | 40.536 | 90576 |
| 1024 | all | CompareNETObjects | Full | 4381.325 | 4355.700 | 4517.000 | 4455992 |
| 1024 | all | CompareNETObjects | Any | 1030.656 | 1024.197 | 1061.044 | 1362472 |
| 1024 | all | SmartObjectDiffKit | Full | 557.019 | 545.136 | 561.534 | 745568 |
| 1024 | all | SmartObjectDiffKit | Any | 557.670 | 550.583 | 569.236 | 745592 |
| 1024 | all | ObjectDiff.NET | Full | 634.620 | 631.534 | 642.116 | 816072 |
| 1024 | all | ObjectDiff.NET | Any | 631.472 | 627.256 | 640.934 | 816064 |
| 4096 | none | SI generated | Full | 1098.400 | 1090.197 | 1126.409 | 1433664 |
| 4096 | none | SI generated | Any | 1115.131 | 1080.647 | 1139.072 | 1433688 |
| 4096 | none | SI reflection | Full | 1497.638 | 1451.519 | 1554.713 | 2023672 |
| 4096 | none | SI reflection | Any | 1517.534 | 1487.041 | 1554.209 | 2023632 |
| 4096 | none | CompareNETObjects | Full | 27685.100 | 25335.100 | 30954.000 | 17152928 |
| 4096 | none | CompareNETObjects | Any | 28119.500 | 25506.000 | 28945.000 | 17171288 |
| 4096 | none | SmartObjectDiffKit | Full | 2270.175 | 2231.825 | 2354.713 | 2201520 |
| 4096 | none | SmartObjectDiffKit | Any | 2250.550 | 2231.219 | 2338.569 | 2201544 |
| 4096 | none | ObjectDiff.NET | Full | 2991.463 | 2884.731 | 3046.019 | 3172792 |
| 4096 | none | ObjectDiff.NET | Any | 2977.713 | 2857.931 | 3018.294 | 3172784 |
| 4096 | first | SI generated | Full | 1136.153 | 1116.941 | 1165.159 | 1434000 |
| 4096 | first | SI generated | Any | 243.173 | 239.707 | 247.866 | 385672 |
| 4096 | first | SI reflection | Full | 1495.784 | 1482.494 | 1530.006 | 2023896 |
| 4096 | first | SI reflection | Any | 256.726 | 252.449 | 262.051 | 385728 |
| 4096 | first | CompareNETObjects | Full | 28152.800 | 25930.100 | 37228.400 | 17153336 |
| 4096 | first | CompareNETObjects | Any | 6428.775 | 4860.700 | 6795.650 | 5511844 |
| 4096 | first | SmartObjectDiffKit | Full | 2252.562 | 2192.325 | 2313.238 | 2201696 |
| 4096 | first | SmartObjectDiffKit | Any | 2240.838 | 2223.500 | 2345.137 | 2201720 |
| 4096 | first | ObjectDiff.NET | Full | 2972.769 | 2840.356 | 3025.188 | 3172896 |
| 4096 | first | ObjectDiff.NET | Any | 2973.244 | 2848.688 | 3016.312 | 3172888 |
| 4096 | last | SI generated | Full | 1102.350 | 1087.659 | 1107.328 | 1434000 |
| 4096 | last | SI generated | Any | 1079.459 | 1054.719 | 1101.219 | 1433992 |
| 4096 | last | SI reflection | Full | 1500.609 | 1483.000 | 1636.597 | 2023896 |
| 4096 | last | SI reflection | Any | 1476.516 | 1470.659 | 1483.456 | 2023728 |
| 4096 | last | CompareNETObjects | Full | 28227.000 | 25587.000 | 33251.100 | 17153368 |
| 4096 | last | CompareNETObjects | Any | 27030.000 | 25834.000 | 28881.000 | 17151224 |
| 4096 | last | SmartObjectDiffKit | Full | 2239.981 | 2223.625 | 2330.419 | 2201704 |
| 4096 | last | SmartObjectDiffKit | Any | 2271.850 | 2241.463 | 2344.575 | 2201728 |
| 4096 | last | ObjectDiff.NET | Full | 2787.331 | 2704.656 | 2861.762 | 3172896 |
| 4096 | last | ObjectDiff.NET | Any | 2833.412 | 2733.231 | 2887.406 | 3172888 |
| 4096 | sparse | SI generated | Full | 1202.772 | 1191.472 | 1308.697 | 1561608 |
| 4096 | sparse | SI generated | Any | 245.425 | 244.759 | 256.200 | 385672 |
| 4096 | sparse | SI reflection | Full | 1642.550 | 1545.244 | 1660.931 | 2105696 |
| 4096 | sparse | SI reflection | Any | 276.777 | 269.637 | 283.111 | 385728 |
| 4096 | sparse | CompareNETObjects | Full | 28707.900 | 25879.200 | 31166.700 | 17254296 |
| 4096 | sparse | CompareNETObjects | Any | 5840.488 | 5435.825 | 6303.562 | 5509642 |
| 4096 | sparse | SmartObjectDiffKit | Full | 2341.650 | 2330.294 | 2465.475 | 2262344 |
| 4096 | sparse | SmartObjectDiffKit | Any | 2342.756 | 2313.988 | 2458.363 | 2262368 |
| 4096 | sparse | ObjectDiff.NET | Full | 2973.944 | 2818.731 | 3409.350 | 3200824 |
| 4096 | sparse | ObjectDiff.NET | Any | 2844.438 | 2748.363 | 2915.738 | 3200816 |
| 4096 | all | SI generated | Full | 1945.800 | 1698.412 | 2371.312 | 2711640 |
| 4096 | all | SI generated | Any | 249.391 | 247.335 | 264.601 | 385672 |
| 4096 | all | SI reflection | Full | 2291.975 | 2255.675 | 2381.088 | 2842896 |
| 4096 | all | SI reflection | Any | 270.068 | 262.992 | 293.203 | 385728 |
| 4096 | all | CompareNETObjects | Full | 30288.000 | 27868.800 | 39255.000 | 17981328 |
| 4096 | all | CompareNETObjects | Any | 6223.350 | 5877.900 | 6472.900 | 5509642 |
| 4096 | all | SmartObjectDiffKit | Full | 2658.719 | 2634.369 | 2781.200 | 2791496 |
| 4096 | all | SmartObjectDiffKit | Any | 2647.850 | 2589.581 | 2736.325 | 2791520 |
| 4096 | all | ObjectDiff.NET | Full | 3168.369 | 3031.181 | 3281.756 | 3435168 |
| 4096 | all | ObjectDiff.NET | Any | 3184.681 | 2988.319 | 3227.206 | 3435160 |

## Feature probes (observed native events; no speed ranking for different semantics)
### reorder only
- SI generated: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- SI reflection: 1 native events
  - Reordered: .Peaks (<structural> -> <structural>)
- CompareNETObjects: 0 native events
- SmartObjectDiffKit: 0 native events
- ObjectDiff.NET: 0 native events
### key insert/remove/change
- SI generated: 4 native events
  - Removed: .Peaks[2] (<structural> -> <structural>)
  - Modified: .Peaks[3].Area (30 -> 31)
  - Added: .Peaks[4] (<structural> -> <structural>)
  - Reordered: .Peaks (<structural> -> <structural>)
- SI reflection: 4 native events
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
- ObjectDiff.NET: 3 native events
  - Removed: Peaks[2] (Peak { Id = 2, Area = 20, Channel = 0 } -> )
  - Modified: Peaks[3].Area (30 -> 31)
  - Added: Peaks[4] ( -> Peak { Id = 4, Area = 40, Channel = 0 })
### empty collection
- SI generated: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- SI reflection: 1 native events
  - Added: .Peaks[1] (<structural> -> <structural>)
- CompareNETObjects: 1 native events
  - Modified: Different Types: Peaks.GetType() (Peak[] -> <>z__ReadOnlySingleElementList`1[[Peak, CompetitorComparison, Version=3.1.0.0, Culture=neutral, PublicKeyToken=null]])
- SmartObjectDiffKit: 1 native events
  - TypeChanged: Peaks (Peak[] -> <>z__ReadOnlySingleElementList`1[Peak])
- ObjectDiff.NET: 1 native events
  - Modified: Peaks (Peak[] -> <>z__ReadOnlySingleElementList`1[Peak])
