#!/usr/bin/env bash
set -euo pipefail
# Each scenario is a fresh process. Counterbalance the order across two blocks.
for scenario in alone alone-warm alone-untiered suite-warm; do
  case "$scenario" in
    alone) flags=(REPORT_ONLY=1);;
    alone-warm) flags=(REPORT_ONLY=1 REPORT_WARMUP=128);;
    alone-untiered) flags=(REPORT_ONLY=1 DOTNET_TieredCompilation=0);;
    suite-warm) flags=(REPORT_WARMUP=128);;
  esac
  for v in base candidate candidate base candidate base base candidate;do
    printf '%s %s ' "$scenario" "$v"
    env "${flags[@]}" dotnet "consumer-$v/bin/Release/net10.0/Consumer.dll" |grep '^report-128 '
  done
done
