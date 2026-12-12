# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | HasChanges | 34.748 | 18424 |
| generated | scalar | none | Diff enumerate | 18.276 | 18512 |
| generated | scalar | none | Compare enumerate | 7.599 | 18384 |
| generated | scalar | none | Compare cached foreach | 0.020 | 0 |
| generated | scalar | none | Compare and full projection | 4809.500 | 9177744 |
| generated | scalar | none | Inspect full traversal | 760.928 | 1590432 |
| generated | scalar | first | HasChanges | 7.342 | 21688 |
| generated | scalar | first | Diff enumerate | 17.960 | 24496 |
| generated | scalar | first | Compare enumerate | 18.467 | 24496 |
| generated | scalar | first | Compare cached foreach | 0.035 | 32 |
| generated | scalar | first | Compare and full projection | 4723.550 | 9181632 |
| generated | scalar | first | Inspect full traversal | 1104.088 | 1590432 |
| generated | scalar | last | HasChanges | 19.703 | 24256 |
| generated | scalar | last | Diff enumerate | 20.699 | 24496 |
| generated | scalar | last | Compare enumerate | 20.176 | 24496 |
| generated | scalar | last | Compare cached foreach | 0.038 | 32 |
| generated | scalar | last | Compare and full projection | 4977.875 | 9181632 |
| generated | scalar | last | Inspect full traversal | 1106.934 | 1590432 |
| generated | scalar | all | HasChanges | 15.935 | 21688 |
| generated | scalar | all | Diff enumerate | 2067.287 | 3623584 |
| generated | scalar | all | Compare enumerate | 1896.237 | 3623584 |
| generated | scalar | all | Compare cached foreach | 32.820 | 32 |
| generated | scalar | all | Compare and full projection | 5979.000 | 10372232 |
| generated | scalar | all | Inspect full traversal | 803.997 | 1590432 |
| generated | keyed | none | HasChanges | 2169.200 | 514312 |
| generated | keyed | none | Diff enumerate | 1329.994 | 514400 |
| generated | keyed | none | Compare enumerate | 969.456 | 514400 |
| generated | keyed | none | Compare cached foreach | 0.019 | 0 |
| generated | keyed | none | Compare and full projection | 137302.000 | 31257632 |
| generated | keyed | none | Inspect full traversal | 2392.312 | 4285120 |
| generated | keyed | first | HasChanges | 310.438 | 330272 |
| generated | keyed | first | Diff enumerate | 1167.194 | 517680 |
| generated | keyed | first | Compare enumerate | 1017.275 | 517680 |
| generated | keyed | first | Compare cached foreach | 0.037 | 32 |
| generated | keyed | first | Compare and full projection | 48975.000 | 31258112 |
| generated | keyed | first | Inspect full traversal | 2688.575 | 4285120 |
| generated | keyed | last | HasChanges | 1146.975 | 513728 |
| generated | keyed | last | Diff enumerate | 1084.656 | 517680 |
| generated | keyed | last | Compare enumerate | 1834.094 | 517702 |
| generated | keyed | last | Compare cached foreach | 0.046 | 32 |
| generated | keyed | last | Compare and full projection | 28651.000 | 31258112 |
| generated | keyed | last | Inspect full traversal | 3170.675 | 4285120 |
| generated | keyed | all | HasChanges | 325.419 | 330367 |
| generated | keyed | all | Diff enumerate | 2803.613 | 3038256 |
| generated | keyed | all | Compare enumerate | 2764.825 | 3038256 |
| generated | keyed | all | Compare cached foreach | 29.387 | 32 |
| generated | keyed | all | Compare and full projection | 91981.200 | 32462872 |
| generated | keyed | all | Inspect full traversal | 4589.550 | 4285120 |
| reflection | scalar | none | HasChanges | 22.192 | 18928 |
| reflection | scalar | none | Diff enumerate | 12.872 | 19016 |
| reflection | scalar | none | Compare enumerate | 8.187 | 19016 |
| reflection | scalar | none | Compare cached foreach | 0.020 | 0 |
| reflection | scalar | none | Compare and full projection | 15659.550 | 9178376 |
| reflection | scalar | none | Inspect full traversal | 758.247 | 1590808 |
| reflection | scalar | first | HasChanges | 8.300 | 22320 |
| reflection | scalar | first | Diff enumerate | 19.983 | 25128 |
| reflection | scalar | first | Compare enumerate | 19.502 | 25128 |
| reflection | scalar | first | Compare cached foreach | 0.036 | 32 |
| reflection | scalar | first | Compare and full projection | 4657.000 | 9182264 |
| reflection | scalar | first | Inspect full traversal | 793.241 | 1590808 |
| reflection | scalar | last | HasChanges | 19.097 | 24888 |
| reflection | scalar | last | Diff enumerate | 18.605 | 25128 |
| reflection | scalar | last | Compare enumerate | 20.323 | 25128 |
| reflection | scalar | last | Compare cached foreach | 0.036 | 32 |
| reflection | scalar | last | Compare and full projection | 5679.350 | 9182264 |
| reflection | scalar | last | Inspect full traversal | 839.700 | 1590808 |
| reflection | scalar | all | HasChanges | 7.780 | 22320 |
| reflection | scalar | all | Diff enumerate | 1802.838 | 3624216 |
| reflection | scalar | all | Compare enumerate | 1881.419 | 3624216 |
| reflection | scalar | all | Compare cached foreach | 27.724 | 32 |
| reflection | scalar | all | Compare and full projection | 5665.950 | 10372864 |
| reflection | scalar | all | Inspect full traversal | 741.553 | 1590808 |
| reflection | keyed | none | HasChanges | 1224.412 | 514944 |
| reflection | keyed | none | Diff enumerate | 1018.647 | 515032 |
| reflection | keyed | none | Compare enumerate | 1222.037 | 515136 |
| reflection | keyed | none | Compare cached foreach | 0.019 | 0 |
| reflection | keyed | none | Compare and full projection | 22059.900 | 30733976 |
| reflection | keyed | none | Inspect full traversal | 2326.350 | 4023352 |
| reflection | keyed | first | HasChanges | 271.558 | 330712 |
| reflection | keyed | first | Diff enumerate | 1053.706 | 518248 |
| reflection | keyed | first | Compare enumerate | 1029.594 | 518248 |
| reflection | keyed | first | Compare cached foreach | 0.042 | 32 |
| reflection | keyed | first | Compare and full projection | 36935.300 | 30734456 |
| reflection | keyed | first | Inspect full traversal | 4497.288 | 4023352 |
| reflection | keyed | last | HasChanges | 1123.106 | 514168 |
| reflection | keyed | last | Diff enumerate | 1013.112 | 518248 |
| reflection | keyed | last | Compare enumerate | 999.306 | 518248 |
| reflection | keyed | last | Compare cached foreach | 0.038 | 32 |
| reflection | keyed | last | Compare and full projection | 63328.300 | 30734456 |
| reflection | keyed | last | Inspect full traversal | 2595.512 | 4023352 |
| reflection | keyed | all | HasChanges | 321.344 | 330725 |
| reflection | keyed | all | Diff enumerate | 2705.438 | 2776744 |
| reflection | keyed | all | Compare enumerate | 2424.000 | 2776744 |
| reflection | keyed | all | Compare cached foreach | 30.583 | 32 |
| reflection | keyed | all | Compare and full projection | 58334.900 | 31939216 |
| reflection | keyed | all | Inspect full traversal | 2556.125 | 4023352 |
