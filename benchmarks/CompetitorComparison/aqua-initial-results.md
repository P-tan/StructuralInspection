# aqua-graphcompare追加時の部分測定（2026-12-10）

[Workflow 48536484517](https://github.com/P-tan/StructuralInspection/actions/runs/48536484517)、commit fc25acbd4d691f508722560ce9615ae052e98921。復元/ビルド成功、15分の制限で測定途中キャンセル。以下は完了した測定のみ。128/1024のaquaは妥当性ゲートを通過。1024要素で約3秒・3.55GB割当/操作、4096は測定未完了。原因の計算量・実装詳細は未検証。4096の性能値は推定しない。競合比較の条件/固定順/JITの制限はinitial-results.mdと同様。全体完了に必要な実行コストを抑えるため、後続の反復ではaquaを128要素までに限定し、1024の既存実測を本報告で保持する。

| N | Scenario | Library | Operation | Median us | Min us | Max us | B/op |
|---:|---|---|---|---:|---:|---:|---:|
| 128 | none | SI generated | Full | 76.760 | 74.204 | 142.541 | 45552 |
| 128 | none | SI generated | Any | 98.927 | 28.523 | 147.685 | 45576 |
| 128 | none | SI reflection | Full | 53.579 | 51.409 | 53.778 | 64168 |
| 128 | none | SI reflection | Any | 17.390 | 16.025 | 26.954 | 64128 |
| 128 | none | CompareNETObjects | Full | 943.734 | 910.956 | 971.003 | 622912 |
| 128 | none | CompareNETObjects | Any | 846.072 | 829.103 | 868.600 | 622936 |
| 128 | none | SmartObjectDiffKit | Full | 122.284 | 120.519 | 146.811 | 64920 |
| 128 | none | SmartObjectDiffKit | Any | 181.549 | 165.018 | 189.604 | 64944 |
| 128 | none | aqua-graphcompare | Full | 50020.100 | 48998.800 | 51426.000 | 56730672 |
| 128 | none | aqua-graphcompare | Any | 48978.900 | 47565.300 | 55789.400 | 56730696 |
| 128 | none | ObjectDiff.NET | Full | 79.974 | 35.182 | 90.404 | 82928 |
| 128 | none | ObjectDiff.NET | Any | 33.575 | 32.289 | 34.900 | 82920 |
| 128 | first | SI generated | Full | 16.980 | 16.324 | 17.305 | 45888 |
| 128 | first | SI generated | Any | 3.094 | 2.953 | 3.144 | 13368 |
| 128 | first | SI reflection | Full | 18.184 | 17.856 | 18.421 | 64328 |
| 128 | first | SI reflection | Any | 3.371 | 3.307 | 3.578 | 13424 |
| 128 | first | CompareNETObjects | Full | 1139.866 | 851.353 | 1292.747 | 623710 |
| 128 | first | CompareNETObjects | Any | 87.505 | 84.939 | 93.989 | 172913 |
| 128 | first | SmartObjectDiffKit | Full | 76.017 | 71.002 | 76.971 | 65096 |
| 128 | first | SmartObjectDiffKit | Any | 30.939 | 29.757 | 31.198 | 65120 |
| 128 | first | aqua-graphcompare | Full | 49575.300 | 48545.500 | 50834.500 | 56730840 |
| 128 | first | aqua-graphcompare | Any | 48796.700 | 48166.700 | 49029.600 | 56730864 |
| 128 | first | ObjectDiff.NET | Full | 32.585 | 32.018 | 32.823 | 83032 |
| 128 | first | ObjectDiff.NET | Any | 32.293 | 31.671 | 32.601 | 83024 |
| 128 | last | SI generated | Full | 16.224 | 16.011 | 16.406 | 45888 |
| 128 | last | SI generated | Any | 15.908 | 15.427 | 16.069 | 45880 |
| 128 | last | SI reflection | Full | 18.984 | 17.837 | 20.674 | 64328 |
| 128 | last | SI reflection | Any | 18.147 | 18.040 | 18.777 | 64224 |
| 128 | last | CompareNETObjects | Full | 246.428 | 240.149 | 250.173 | 531338 |
| 128 | last | CompareNETObjects | Any | 239.766 | 234.417 | 241.716 | 529197 |
| 128 | last | SmartObjectDiffKit | Full | 30.260 | 29.028 | 32.508 | 65104 |
| 128 | last | SmartObjectDiffKit | Any | 29.626 | 29.456 | 29.921 | 65128 |
| 128 | last | aqua-graphcompare | Full | 49506.500 | 48601.100 | 50671.000 | 56730840 |
| 128 | last | aqua-graphcompare | Any | 49363.300 | 48594.800 | 49959.700 | 56730864 |
| 128 | last | ObjectDiff.NET | Full | 32.555 | 32.371 | 37.040 | 83032 |
| 128 | last | ObjectDiff.NET | Any | 32.802 | 32.743 | 33.544 | 83024 |
| 128 | sparse | SI generated | Full | 18.168 | 17.715 | 20.545 | 49632 |
| 128 | sparse | SI generated | Any | 3.232 | 3.094 | 3.316 | 13368 |
| 128 | sparse | SI reflection | Full | 19.946 | 19.738 | 21.644 | 66728 |
| 128 | sparse | SI reflection | Any | 3.450 | 3.351 | 3.547 | 13424 |
| 128 | sparse | CompareNETObjects | Full | 228.996 | 224.316 | 233.427 | 533110 |
| 128 | sparse | CompareNETObjects | Any | 63.495 | 62.070 | 67.787 | 172443 |
| 128 | sparse | SmartObjectDiffKit | Full | 30.889 | 30.296 | 31.030 | 66872 |
| 128 | sparse | SmartObjectDiffKit | Any | 30.295 | 30.134 | 30.940 | 66896 |
| 128 | sparse | aqua-graphcompare | Full | 48473.300 | 48261.100 | 49425.800 | 56732424 |
| 128 | sparse | aqua-graphcompare | Any | 49403.000 | 48855.200 | 49449.400 | 56732408 |
| 128 | sparse | ObjectDiff.NET | Full | 34.775 | 34.127 | 53.823 | 83848 |
| 128 | sparse | ObjectDiff.NET | Any | 34.601 | 33.838 | 35.695 | 83840 |
| 128 | all | SI generated | Full | 30.996 | 30.709 | 31.621 | 85512 |
| 128 | all | SI generated | Any | 3.307 | 3.241 | 3.367 | 13368 |
| 128 | all | SI reflection | Full | 32.496 | 31.797 | 32.623 | 89728 |
| 128 | all | SI reflection | Any | 3.482 | 3.456 | 3.602 | 13424 |
| 128 | all | CompareNETObjects | Full | 248.030 | 245.168 | 253.825 | 552741 |
| 128 | all | CompareNETObjects | Any | 66.312 | 64.121 | 70.418 | 172514 |
| 128 | all | SmartObjectDiffKit | Full | 33.715 | 33.256 | 47.069 | 83384 |
| 128 | all | SmartObjectDiffKit | Any | 33.211 | 33.118 | 33.502 | 83408 |
| 128 | all | aqua-graphcompare | Full | 49340.600 | 48892.500 | 49480.400 | 56747168 |
| 128 | all | aqua-graphcompare | Any | 49198.600 | 49017.700 | 50111.500 | 56747152 |
| 128 | all | ObjectDiff.NET | Full | 32.781 | 32.281 | 33.561 | 91232 |
| 128 | all | ObjectDiff.NET | Any | 34.513 | 34.136 | 36.136 | 91224 |
| 1024 | none | SI generated | Full | 128.255 | 126.118 | 155.131 | 352080 |
| 1024 | none | SI generated | Any | 125.852 | 124.393 | 130.681 | 352104 |
| 1024 | none | SI reflection | Full | 146.837 | 146.020 | 148.356 | 499720 |
| 1024 | none | SI reflection | Any | 149.284 | 145.943 | 158.076 | 499680 |
| 1024 | none | CompareNETObjects | Full | 2333.756 | 2277.762 | 2902.994 | 4260526 |
| 1024 | none | CompareNETObjects | Any | 2278.338 | 2246.588 | 2306.269 | 4260550 |
| 1024 | none | SmartObjectDiffKit | Full | 253.102 | 247.938 | 263.050 | 598008 |
| 1024 | none | SmartObjectDiffKit | Any | 249.239 | 243.879 | 253.799 | 598032 |
| 1024 | none | aqua-graphcompare | Full | 3047187.900 | 2944678.700 | 3140722.400 | 3551350136 |
| 1024 | none | aqua-graphcompare | Any | 3030449.100 | 3002887.100 | 3067355.500 | 3551350368 |
| 1024 | none | ObjectDiff.NET | Full | 274.337 | 271.687 | 284.159 | 750352 |
| 1024 | none | ObjectDiff.NET | Any | 268.882 | 259.030 | 269.973 | 750344 |
| 1024 | first | SI generated | Full | 122.121 | 120.387 | 123.531 | 352416 |
| 1024 | first | SI generated | Any | 18.554 | 18.019 | 20.855 | 90520 |
| 1024 | first | SI reflection | Full | 140.831 | 139.050 | 144.304 | 499944 |
| 1024 | first | SI reflection | Any | 20.969 | 20.608 | 21.303 | 90576 |
| 1024 | first | CompareNETObjects | Full | 2293.144 | 2287.412 | 2352.944 | 4260784 |
| 1024 | first | CompareNETObjects | Any | 494.941 | 489.964 | 497.492 | 1362748 |
| 1024 | first | SmartObjectDiffKit | Full | 240.676 | 239.181 | 246.834 | 598184 |
| 1024 | first | SmartObjectDiffKit | Any | 244.756 | 241.655 | 247.539 | 598208 |
| 1024 | first | aqua-graphcompare | Full | 3068310.500 | 3022668.800 | 3094293.600 | 3551350552 |
| 1024 | first | aqua-graphcompare | Any | 3059660.000 | 3040161.400 | 3150828.900 | 3551350288 |
| 1024 | first | ObjectDiff.NET | Full | 272.566 | 261.878 | 352.036 | 750456 |
| 1024 | first | ObjectDiff.NET | Any | 275.500 | 272.368 | 283.982 | 750448 |
| 1024 | last | SI generated | Full | 127.699 | 126.692 | 128.414 | 352416 |
| 1024 | last | SI generated | Any | 123.200 | 122.404 | 125.824 | 352408 |
| 1024 | last | SI reflection | Full | 144.735 | 141.847 | 149.253 | 499944 |
| 1024 | last | SI reflection | Any | 131.710 | 126.892 | 138.637 | 499776 |
| 1024 | last | CompareNETObjects | Full | 2193.387 | 2179.363 | 2259.744 | 4260816 |
| 1024 | last | CompareNETObjects | Any | 2296.963 | 2159.650 | 2378.006 | 4258672 |
| 1024 | last | SmartObjectDiffKit | Full | 241.537 | 240.006 | 243.660 | 598192 |
| 1024 | last | SmartObjectDiffKit | Any | 241.963 | 239.899 | 251.305 | 598216 |
| 1024 | last | aqua-graphcompare | Full | 3013155.700 | 2954512.200 | 3044954.100 | 3551350552 |
| 1024 | last | aqua-graphcompare | Any | 2991173.800 | 2911947.000 | 3042718.600 | 3551350536 |
| 1024 | last | ObjectDiff.NET | Full | 257.434 | 254.540 | 269.854 | 750456 |
| 1024 | last | ObjectDiff.NET | Any | 249.559 | 246.272 | 251.416 | 750448 |
| 1024 | sparse | SI generated | Full | 129.759 | 127.550 | 133.682 | 384240 |
| 1024 | sparse | SI generated | Any | 17.879 | 17.514 | 18.219 | 90520 |
| 1024 | sparse | SI reflection | Full | 149.255 | 146.221 | 157.107 | 520344 |
| 1024 | sparse | SI reflection | Any | 18.946 | 18.543 | 19.353 | 90576 |
| 1024 | sparse | CompareNETObjects | Full | 2205.150 | 2196.856 | 2283.500 | 4280728 |
| 1024 | sparse | CompareNETObjects | Any | 485.872 | 479.359 | 495.505 | 1362748 |
| 1024 | sparse | SmartObjectDiffKit | Full | 243.401 | 237.742 | 244.302 | 613344 |
| 1024 | sparse | SmartObjectDiffKit | Any | 240.080 | 238.209 | 243.490 | 613368 |
| 1024 | sparse | aqua-graphcompare | Full | 2980079.900 | 2917723.800 | 2997646.100 | 3551363832 |
| 1024 | sparse | aqua-graphcompare | Any | 2992865.800 | 2954764.100 | 3072238.200 | 3551363816 |
| 1024 | sparse | ObjectDiff.NET | Full | 273.968 | 258.698 | 301.038 | 757456 |
| 1024 | sparse | ObjectDiff.NET | Any | 267.450 | 265.354 | 276.274 | 757448 |
| 1024 | all | SI generated | Full | 221.605 | 214.311 | 230.077 | 671592 |
| 1024 | all | SI generated | Any | 16.753 | 16.373 | 17.410 | 90520 |
| 1024 | all | SI reflection | Full | 227.630 | 225.772 | 233.770 | 704544 |
| 1024 | all | SI reflection | Any | 19.023 | 18.434 | 20.439 | 90576 |
| 1024 | all | CompareNETObjects | Full | 2335.600 | 2236.056 | 2388.775 | 4455992 |
| 1024 | all | CompareNETObjects | Any | 465.692 | 429.634 | 479.853 | 1362748 |
| 1024 | all | SmartObjectDiffKit | Full | 250.732 | 243.156 | 262.445 | 745568 |
| 1024 | all | SmartObjectDiffKit | Any | 257.246 | 254.377 | 271.026 | 745592 |
| 1024 | all | aqua-graphcompare | Full | 2977892.800 | 2922511.900 | 3056300.300 | 3551481640 |
| 1024 | all | aqua-graphcompare | Any | 2926500.800 | 2916257.700 | 3065291.300 | 3551481376 |
| 1024 | all | ObjectDiff.NET | Full | 265.294 | 264.328 | 269.190 | 816072 |
| 1024 | all | ObjectDiff.NET | Any | 267.284 | 260.135 | 276.236 | 816064 |
| 4096 | none | SI generated | Full | 577.402 | 572.505 | 585.000 | 1433664 |
| 4096 | none | SI generated | Any | 575.545 | 572.739 | 605.992 | 1433688 |
| 4096 | none | SI reflection | Full | 611.917 | 609.933 | 621.284 | 2023672 |
| 4096 | none | SI reflection | Any | 610.619 | 587.577 | 633.625 | 2023632 |
| 4096 | none | CompareNETObjects | Full | 14077.000 | 13030.750 | 15269.300 | 17162096 |
| 4096 | none | CompareNETObjects | Any | 14481.750 | 14002.100 | 15106.650 | 17162120 |
| 4096 | none | SmartObjectDiffKit | Full | 1046.941 | 1033.781 | 1058.256 | 2201520 |
| 4096 | none | SmartObjectDiffKit | Any | 1090.347 | 1044.372 | 1111.256 | 2201544 |
