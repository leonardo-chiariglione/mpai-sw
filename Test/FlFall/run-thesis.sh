#!/bin/sh
# The rerun owed (2026-12-04): the 32 features, the thesis's labelling (every window of a fall recording is a fall) and a joint federation of UP-Fall, UMAFall and Erciyes,
# beside each dataset on its own with the same labelling. Seed by seed, so that the first seeds are complete early; a run already written is not run again.
# Windows: Test\Tools\FlLab\fall_windows_thesis.py.      SEEDS="1 2 3" sh run-thesis.sh
cd "$(dirname "$0")"
dll=bin/Release/net10.0/Mpai.Aih.FlFall.dll
data='D:/AI/Test/Data/Fall'
res='D:/AI/Test/Results/2026-12-04/fl-fall-thesis'
for s in ${SEEDS:-1 2 3 4 5 6 7 8 9 10}; do
  for d in joint upfall umafall erciyes; do
    mkdir -p "$res/$d"
    for m in fedavg teacher local central; do
      grep -q "\"Method\":\"$m\",\"Seed\":$s," "$res/$d/runs.jsonl" 2>/dev/null && continue
      dotnet $dll $m $s --csv "$data/$d-windows-thesis.csv" --out "$res/$d/runs.jsonl" > /dev/null || echo "FAILED $d $m $s"
      echo "$(date +%H:%M) $d $m seed $s done"
    done
  done
done
