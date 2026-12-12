# 4.0.0.0; .NET 10.0.16; X64; N=4096
| Backend | Shape | Changes | Operation | Median us | Allocated B |
|---|---|---|---|---:|---:|
| generated | scalar | none | HasChanges | 28.547 | 16968 |
| generated | scalar | none | Diff enumerate | 30.246 | 17056 |
| generated | scalar | none | Compare enumerate | 10.451 | 17023 |
| generated | scalar | none | Compare cached foreach | 0.019 | 0 |
| generated | scalar | none | Compare and full projection | 7274.600 | 7144672 |
| generated | scalar | none | Inspect full traversal | 456.200 | 573896 |
| generated | scalar | first | HasChanges | 7.388 | 19736 |
| generated | scalar | first | Diff enumerate | 18.782 | 22544 |
| generated | scalar | first | Compare enumerate | 17.696 | 22544 |
| generated | scalar | first | Compare cached foreach | 0.042 | 32 |
| generated | scalar | first | Compare and full projection | 6095.825 | 7148562 |
| generated | scalar | first | Inspect full traversal | 439.581 | 573896 |
| generated | scalar | last | HasChanges | 17.200 | 22304 |
| generated | scalar | last | Diff enumerate | 17.454 | 22544 |
| generated | scalar | last | Compare enumerate | 17.880 | 22544 |
| generated | scalar | last | Compare cached foreach | 0.036 | 32 |
| generated | scalar | last | Compare and full projection | 4135.450 | 7148560 |
| generated | scalar | last | Inspect full traversal | 450.458 | 573896 |
| generated | scalar | all | HasChanges | 7.364 | 19736 |
| generated | scalar | all | Diff enumerate | 1031.744 | 1590512 |
| generated | scalar | all | Compare enumerate | 986.106 | 1590512 |
| generated | scalar | all | Compare cached foreach | 25.623 | 32 |
| generated | scalar | all | Compare and full projection | 8076.800 | 8339160 |
| generated | scalar | all | Inspect full traversal | 433.539 | 573896 |
| generated | keyed | none | HasChanges | 1422.669 | 512856 |
| generated | keyed | none | Diff enumerate | 1054.222 | 512988 |
| generated | keyed | none | Compare enumerate | 986.206 | 512944 |
| generated | keyed | none | Compare cached foreach | 0.020 | 0 |
| generated | keyed | none | Compare and full projection | 31510.900 | 29683312 |
| generated | keyed | none | Inspect full traversal | 2812.250 | 3497960 |
| generated | keyed | first | HasChanges | 350.028 | 329074 |
| generated | keyed | first | Diff enumerate | 1085.144 | 516032 |
| generated | keyed | first | Compare enumerate | 1175.225 | 516032 |
| generated | keyed | first | Compare cached foreach | 0.039 | 32 |
| generated | keyed | first | Compare and full projection | 23370.200 | 29683792 |
| generated | keyed | first | Inspect full traversal | 2281.275 | 3497960 |
| generated | keyed | last | HasChanges | 1034.338 | 512416 |
| generated | keyed | last | Diff enumerate | 995.425 | 516032 |
| generated | keyed | last | Compare enumerate | 981.875 | 516032 |
| generated | keyed | last | Compare cached foreach | 0.034 | 32 |
| generated | keyed | last | Compare and full projection | 34675.700 | 29683792 |
| generated | keyed | last | Inspect full traversal | 3784.400 | 3497960 |
| generated | keyed | all | HasChanges | 324.878 | 329037 |
| generated | keyed | all | Diff enumerate | 3234.175 | 2250368 |
| generated | keyed | all | Compare enumerate | 2395.213 | 2250368 |
| generated | keyed | all | Compare cached foreach | 24.962 | 32 |
| generated | keyed | all | Compare and full projection | 40394.600 | 30888552 |
| generated | keyed | all | Inspect full traversal | 2266.050 | 3497960 |
| reflection | scalar | none | HasChanges | 7.154 | 17088 |
| reflection | scalar | none | Diff enumerate | 6.901 | 17176 |
| reflection | scalar | none | Compare enumerate | 7.030 | 17176 |
| reflection | scalar | none | Compare cached foreach | 0.020 | 0 |
| reflection | scalar | none | Compare and full projection | 5977.038 | 7144920 |
| reflection | scalar | none | Inspect full traversal | 426.414 | 574080 |
| reflection | scalar | first | HasChanges | 7.152 | 19984 |
| reflection | scalar | first | Diff enumerate | 18.049 | 22792 |
| reflection | scalar | first | Compare enumerate | 18.129 | 22792 |
| reflection | scalar | first | Compare cached foreach | 0.034 | 32 |
| reflection | scalar | first | Compare and full projection | 8566.200 | 7148808 |
| reflection | scalar | first | Inspect full traversal | 465.769 | 574080 |
| reflection | scalar | last | HasChanges | 19.786 | 22552 |
| reflection | scalar | last | Diff enumerate | 16.729 | 22792 |
| reflection | scalar | last | Compare enumerate | 17.149 | 22792 |
| reflection | scalar | last | Compare cached foreach | 0.037 | 32 |
| reflection | scalar | last | Compare and full projection | 7608.012 | 7148808 |
| reflection | scalar | last | Inspect full traversal | 439.695 | 574080 |
| reflection | scalar | all | HasChanges | 6.679 | 19984 |
| reflection | scalar | all | Diff enumerate | 1055.881 | 1590760 |
| reflection | scalar | all | Compare enumerate | 998.413 | 1590760 |
| reflection | scalar | all | Compare cached foreach | 24.779 | 32 |
| reflection | scalar | all | Compare and full projection | 4548.575 | 8339408 |
| reflection | scalar | all | Inspect full traversal | 445.272 | 574080 |
| reflection | keyed | none | HasChanges | 1005.706 | 513104 |
| reflection | keyed | none | Diff enumerate | 928.837 | 513192 |
| reflection | keyed | none | Compare enumerate | 962.362 | 513192 |
| reflection | keyed | none | Compare cached foreach | 0.019 | 0 |
| reflection | keyed | none | Compare and full projection | 20912.000 | 29683560 |
| reflection | keyed | none | Inspect full traversal | 3048.150 | 3498144 |
| reflection | keyed | first | HasChanges | 302.598 | 329224 |
| reflection | keyed | first | Diff enumerate | 1111.144 | 516280 |
| reflection | keyed | first | Compare enumerate | 1333.294 | 516280 |
| reflection | keyed | first | Compare cached foreach | 0.037 | 32 |
| reflection | keyed | first | Compare and full projection | 50692.500 | 29684040 |
| reflection | keyed | first | Inspect full traversal | 2380.600 | 3498144 |
| reflection | keyed | last | HasChanges | 1136.819 | 512664 |
| reflection | keyed | last | Diff enumerate | 1197.194 | 516280 |
| reflection | keyed | last | Compare enumerate | 1326.694 | 516287 |
| reflection | keyed | last | Compare cached foreach | 0.035 | 32 |
| reflection | keyed | last | Compare and full projection | 28312.400 | 29684040 |
| reflection | keyed | last | Inspect full traversal | 8070.650 | 3498144 |
| reflection | keyed | all | HasChanges | 294.002 | 329248 |
| reflection | keyed | all | Diff enumerate | 2427.588 | 2250616 |
| reflection | keyed | all | Compare enumerate | 3333.750 | 2250616 |
| reflection | keyed | all | Compare cached foreach | 24.740 | 32 |
| reflection | keyed | all | Compare and full projection | 22688.900 | 30888800 |
| reflection | keyed | all | Inspect full traversal | 2850.525 | 3498144 |
