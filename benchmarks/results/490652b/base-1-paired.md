# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | HasChanges | 43.691 | 18424 |
| generated | scalar | none | Diff enumerate | 17.240 | 18512 |
| generated | scalar | none | Compare enumerate | 8.607 | 18384 |
| generated | scalar | none | Compare cached foreach | 0.022 | 0 |
| generated | scalar | none | Compare and full projection | 14943.850 | 9177744 |
| generated | scalar | none | Inspect full traversal | 847.828 | 1590432 |
| generated | scalar | first | HasChanges | 7.912 | 21688 |
| generated | scalar | first | Diff enumerate | 18.965 | 24496 |
| generated | scalar | first | Compare enumerate | 18.545 | 24496 |
| generated | scalar | first | Compare cached foreach | 0.037 | 32 |
| generated | scalar | first | Compare and full projection | 8771.675 | 9181632 |
| generated | scalar | first | Inspect full traversal | 804.009 | 1590432 |
| generated | scalar | last | HasChanges | 19.163 | 24256 |
| generated | scalar | last | Diff enumerate | 19.072 | 24496 |
| generated | scalar | last | Compare enumerate | 18.225 | 24496 |
| generated | scalar | last | Compare cached foreach | 0.037 | 32 |
| generated | scalar | last | Compare and full projection | 10011.875 | 9181632 |
| generated | scalar | last | Inspect full traversal | 1439.188 | 1590432 |
| generated | scalar | all | HasChanges | 7.765 | 21688 |
| generated | scalar | all | Diff enumerate | 1777.844 | 3623584 |
| generated | scalar | all | Compare enumerate | 1869.787 | 3623584 |
| generated | scalar | all | Compare cached foreach | 29.722 | 32 |
| generated | scalar | all | Compare and full projection | 5981.350 | 10372232 |
| generated | scalar | all | Inspect full traversal | 847.581 | 1590432 |
| generated | keyed | none | HasChanges | 1091.938 | 514312 |
| generated | keyed | none | Diff enumerate | 987.500 | 514400 |
| generated | keyed | none | Compare enumerate | 983.150 | 514400 |
| generated | keyed | none | Compare cached foreach | 0.021 | 0 |
| generated | keyed | none | Compare and full projection | 26148.800 | 31257632 |
| generated | keyed | none | Inspect full traversal | 2453.025 | 4285120 |
| generated | keyed | first | HasChanges | 369.337 | 330298 |
| generated | keyed | first | Diff enumerate | 978.025 | 517680 |
| generated | keyed | first | Compare enumerate | 1358.106 | 517685 |
| generated | keyed | first | Compare cached foreach | 0.036 | 32 |
| generated | keyed | first | Compare and full projection | 22438.400 | 31258112 |
| generated | keyed | first | Inspect full traversal | 4677.387 | 4285120 |
| generated | keyed | last | HasChanges | 957.781 | 513728 |
| generated | keyed | last | Diff enumerate | 1024.138 | 517680 |
| generated | keyed | last | Compare enumerate | 1741.225 | 517680 |
| generated | keyed | last | Compare cached foreach | 0.037 | 32 |
| generated | keyed | last | Compare and full projection | 83878.300 | 31258112 |
| generated | keyed | last | Inspect full traversal | 2873.088 | 4285120 |
| generated | keyed | all | HasChanges | 344.881 | 330280 |
| generated | keyed | all | Diff enumerate | 2682.400 | 3038256 |
| generated | keyed | all | Compare enumerate | 2395.113 | 3038256 |
| generated | keyed | all | Compare cached foreach | 30.247 | 32 |
| generated | keyed | all | Compare and full projection | 30209.900 | 32462872 |
| generated | keyed | all | Inspect full traversal | 2706.113 | 4285120 |
| reflection | scalar | none | HasChanges | 8.129 | 18928 |
| reflection | scalar | none | Diff enumerate | 7.501 | 19016 |
| reflection | scalar | none | Compare enumerate | 8.576 | 19016 |
| reflection | scalar | none | Compare cached foreach | 0.019 | 0 |
| reflection | scalar | none | Compare and full projection | 4850.350 | 9178376 |
| reflection | scalar | none | Inspect full traversal | 876.456 | 1590808 |
| reflection | scalar | first | HasChanges | 8.386 | 22320 |
| reflection | scalar | first | Diff enumerate | 19.850 | 25128 |
| reflection | scalar | first | Compare enumerate | 19.652 | 25128 |
| reflection | scalar | first | Compare cached foreach | 0.037 | 32 |
| reflection | scalar | first | Compare and full projection | 11624.000 | 9182264 |
| reflection | scalar | first | Inspect full traversal | 837.097 | 1590808 |
| reflection | scalar | last | HasChanges | 20.536 | 24888 |
| reflection | scalar | last | Diff enumerate | 19.601 | 25128 |
| reflection | scalar | last | Compare enumerate | 19.290 | 25128 |
| reflection | scalar | last | Compare cached foreach | 0.038 | 32 |
| reflection | scalar | last | Compare and full projection | 11586.350 | 9182264 |
| reflection | scalar | last | Inspect full traversal | 825.731 | 1590808 |
| reflection | scalar | all | HasChanges | 8.254 | 22320 |
| reflection | scalar | all | Diff enumerate | 1842.469 | 3624216 |
| reflection | scalar | all | Compare enumerate | 1835.237 | 3624216 |
| reflection | scalar | all | Compare cached foreach | 32.237 | 32 |
| reflection | scalar | all | Compare and full projection | 6764.600 | 10372864 |
| reflection | scalar | all | Inspect full traversal | 808.956 | 1590808 |
| reflection | keyed | none | HasChanges | 2043.706 | 514955 |
| reflection | keyed | none | Diff enumerate | 1134.487 | 515032 |
| reflection | keyed | none | Compare enumerate | 991.825 | 515032 |
| reflection | keyed | none | Compare cached foreach | 0.019 | 0 |
| reflection | keyed | none | Compare and full projection | 62579.800 | 30733976 |
| reflection | keyed | none | Inspect full traversal | 2880.950 | 4023352 |
| reflection | keyed | first | HasChanges | 395.564 | 330797 |
| reflection | keyed | first | Diff enumerate | 1204.025 | 518248 |
| reflection | keyed | first | Compare enumerate | 971.156 | 518248 |
| reflection | keyed | first | Compare cached foreach | 0.049 | 32 |
| reflection | keyed | first | Compare and full projection | 45460.000 | 30734456 |
| reflection | keyed | first | Inspect full traversal | 2747.400 | 4023352 |
| reflection | keyed | last | HasChanges | 2045.769 | 514168 |
| reflection | keyed | last | Diff enumerate | 1112.237 | 518248 |
| reflection | keyed | last | Compare enumerate | 1021.269 | 518248 |
| reflection | keyed | last | Compare cached foreach | 0.037 | 32 |
| reflection | keyed | last | Compare and full projection | 59759.700 | 30734456 |
| reflection | keyed | last | Inspect full traversal | 2564.963 | 4023352 |
| reflection | keyed | all | HasChanges | 293.397 | 330712 |
| reflection | keyed | all | Diff enumerate | 2394.963 | 2776744 |
| reflection | keyed | all | Compare enumerate | 2806.650 | 2776744 |
| reflection | keyed | all | Compare cached foreach | 32.382 | 32 |
| reflection | keyed | all | Compare and full projection | 141116.800 | 31939216 |
| reflection | keyed | all | Inspect full traversal | 2605.600 | 4023352 |
