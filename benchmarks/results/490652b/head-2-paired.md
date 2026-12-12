# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | HasChanges | 73.551 | 16968 |
| generated | scalar | none | Diff enumerate | 32.794 | 17056 |
| generated | scalar | none | Compare enumerate | 11.181 | 16928 |
| generated | scalar | none | Compare cached foreach | 0.026 | 0 |
| generated | scalar | none | Compare and full projection | 12490.000 | 7144672 |
| generated | scalar | none | Inspect full traversal | 736.406 | 573896 |
| generated | scalar | first | HasChanges | 7.273 | 19736 |
| generated | scalar | first | Diff enumerate | 18.531 | 22544 |
| generated | scalar | first | Compare enumerate | 17.053 | 22544 |
| generated | scalar | first | Compare cached foreach | 0.033 | 32 |
| generated | scalar | first | Compare and full projection | 4519.350 | 7148560 |
| generated | scalar | first | Inspect full traversal | 463.223 | 573896 |
| generated | scalar | last | HasChanges | 19.017 | 22304 |
| generated | scalar | last | Diff enumerate | 17.319 | 22544 |
| generated | scalar | last | Compare enumerate | 19.468 | 22544 |
| generated | scalar | last | Compare cached foreach | 0.038 | 32 |
| generated | scalar | last | Compare and full projection | 7467.750 | 7148560 |
| generated | scalar | last | Inspect full traversal | 479.108 | 573896 |
| generated | scalar | all | HasChanges | 6.793 | 19736 |
| generated | scalar | all | Diff enumerate | 1098.784 | 1590512 |
| generated | scalar | all | Compare enumerate | 1014.300 | 1590512 |
| generated | scalar | all | Compare cached foreach | 24.624 | 32 |
| generated | scalar | all | Compare and full projection | 4988.900 | 8339160 |
| generated | scalar | all | Inspect full traversal | 483.750 | 573896 |
| generated | keyed | none | HasChanges | 986.094 | 512856 |
| generated | keyed | none | Diff enumerate | 1052.194 | 512944 |
| generated | keyed | none | Compare enumerate | 1213.019 | 512950 |
| generated | keyed | none | Compare cached foreach | 0.020 | 0 |
| generated | keyed | none | Compare and full projection | 24285.300 | 29683312 |
| generated | keyed | none | Inspect full traversal | 4329.738 | 3497960 |
| generated | keyed | first | HasChanges | 341.567 | 329001 |
| generated | keyed | first | Diff enumerate | 1245.456 | 516032 |
| generated | keyed | first | Compare enumerate | 1211.519 | 516032 |
| generated | keyed | first | Compare cached foreach | 0.035 | 32 |
| generated | keyed | first | Compare and full projection | 75324.800 | 29683792 |
| generated | keyed | first | Inspect full traversal | 2128.700 | 3497960 |
| generated | keyed | last | HasChanges | 1187.219 | 512416 |
| generated | keyed | last | Diff enumerate | 1302.575 | 516032 |
| generated | keyed | last | Compare enumerate | 1048.938 | 516032 |
| generated | keyed | last | Compare cached foreach | 0.035 | 32 |
| generated | keyed | last | Compare and full projection | 151611.400 | 29683792 |
| generated | keyed | last | Inspect full traversal | 2457.238 | 3497960 |
| generated | keyed | all | HasChanges | 326.587 | 328964 |
| generated | keyed | all | Diff enumerate | 2409.387 | 2250368 |
| generated | keyed | all | Compare enumerate | 2679.675 | 2250368 |
| generated | keyed | all | Compare cached foreach | 25.788 | 32 |
| generated | keyed | all | Compare and full projection | 42281.600 | 30888552 |
| generated | keyed | all | Inspect full traversal | 2258.662 | 3497960 |
| reflection | scalar | none | HasChanges | 7.186 | 17152 |
| reflection | scalar | none | Diff enumerate | 7.087 | 17176 |
| reflection | scalar | none | Compare enumerate | 7.326 | 17176 |
| reflection | scalar | none | Compare cached foreach | 0.020 | 0 |
| reflection | scalar | none | Compare and full projection | 7465.762 | 7144920 |
| reflection | scalar | none | Inspect full traversal | 451.316 | 574080 |
| reflection | scalar | first | HasChanges | 6.583 | 19984 |
| reflection | scalar | first | Diff enumerate | 18.220 | 22792 |
| reflection | scalar | first | Compare enumerate | 19.091 | 22792 |
| reflection | scalar | first | Compare cached foreach | 0.034 | 32 |
| reflection | scalar | first | Compare and full projection | 7536.663 | 7148808 |
| reflection | scalar | first | Inspect full traversal | 482.331 | 574080 |
| reflection | scalar | last | HasChanges | 17.344 | 22552 |
| reflection | scalar | last | Diff enumerate | 17.914 | 22792 |
| reflection | scalar | last | Compare enumerate | 17.140 | 22792 |
| reflection | scalar | last | Compare cached foreach | 0.039 | 32 |
| reflection | scalar | last | Compare and full projection | 3318.750 | 7148808 |
| reflection | scalar | last | Inspect full traversal | 1029.875 | 574080 |
| reflection | scalar | all | HasChanges | 6.986 | 19984 |
| reflection | scalar | all | Diff enumerate | 1123.338 | 1590760 |
| reflection | scalar | all | Compare enumerate | 1016.231 | 1590760 |
| reflection | scalar | all | Compare cached foreach | 24.009 | 32 |
| reflection | scalar | all | Compare and full projection | 8429.500 | 8339408 |
| reflection | scalar | all | Inspect full traversal | 458.066 | 574080 |
| reflection | keyed | none | HasChanges | 1370.688 | 513104 |
| reflection | keyed | none | Diff enumerate | 1024.269 | 513192 |
| reflection | keyed | none | Compare enumerate | 1221.219 | 513192 |
| reflection | keyed | none | Compare cached foreach | 0.021 | 0 |
| reflection | keyed | none | Compare and full projection | 62315.600 | 29683560 |
| reflection | keyed | none | Inspect full traversal | 12996.100 | 3498144 |
| reflection | keyed | first | HasChanges | 380.169 | 329232 |
| reflection | keyed | first | Diff enumerate | 1449.519 | 516280 |
| reflection | keyed | first | Compare enumerate | 994.763 | 516280 |
| reflection | keyed | first | Compare cached foreach | 0.036 | 32 |
| reflection | keyed | first | Compare and full projection | 33082.300 | 29684040 |
| reflection | keyed | first | Inspect full traversal | 15448.800 | 3498144 |
| reflection | keyed | last | HasChanges | 1312.362 | 512674 |
| reflection | keyed | last | Diff enumerate | 1060.769 | 516280 |
| reflection | keyed | last | Compare enumerate | 1267.669 | 516280 |
| reflection | keyed | last | Compare cached foreach | 0.042 | 32 |
| reflection | keyed | last | Compare and full projection | 22719.700 | 29684040 |
| reflection | keyed | last | Inspect full traversal | 8867.300 | 3498144 |
| reflection | keyed | all | HasChanges | 345.534 | 329244 |
| reflection | keyed | all | Diff enumerate | 2515.675 | 2250616 |
| reflection | keyed | all | Compare enumerate | 2259.250 | 2250616 |
| reflection | keyed | all | Compare cached foreach | 23.616 | 32 |
| reflection | keyed | all | Compare and full projection | 38290.400 | 30888800 |
| reflection | keyed | all | Inspect full traversal | 2834.550 | 3498144 |
