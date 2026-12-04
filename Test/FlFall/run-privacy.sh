#!/bin/sh
# The federations whose models are kept, then the attacks on them (Privacy.cs), for the seeds and the dataset given.
#   CSV=<windows> OUT=<results folder> MODELS=<folder for the models> SEEDS="1 2 3" sh run-privacy.sh
# Two federations with the thesis's setting (100 local passes) and two with 10 local passes, FedAvg and teacher-student each.
cd "$(dirname "$0")"
dll=bin/Release/net10.0/Mpai.Aih.FlFall.dll
mkdir -p "$OUT" "$MODELS"
for s in ${SEEDS:-1 2 3 4 5 6 7 8 9 10}; do
  for e in 100 10; do
    for m in teacher fedavg; do dotnet $dll $m $s --csv "$CSV" --epochs $e --save "$MODELS" --out "$OUT/runs.jsonl" > /dev/null || echo "FAILED $m $s e$e"; done
    dotnet $dll attack $s --csv "$CSV" --epochs $e --save "$MODELS" --out "$OUT/attacks.jsonl" > /dev/null || echo "FAILED attack $s e$e"
  done
  echo "seed $s done $(date +%H:%M)"
done
