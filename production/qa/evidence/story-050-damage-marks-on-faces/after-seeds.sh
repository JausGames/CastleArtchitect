#!/bin/bash
# Waits for the seed 7 and 11 runs (started earlier) to end, only then edits the oracle (apply-ac2-edits.sh), compiles, and reruns everything:
# fixtures, seed5, seed7, seed11 with the AC-2 verdict line. The logs of the earlier runs are kept in before-ac2/.
cd /d/Unity/CastleArtchitect
E=production/qa/evidence/story-050-damage-marks-on-faces
F=Assets/Scripts/DualGrid/Editor/WallSeamValidation.DamageFace.cs
while [ ! -s $E/oracle-seed11-old-placement-B.exit ]; do sleep 10; done
mkdir -p $E/before-ac2 && cp $E/oracle-*.log $E/oracle-*.exit $E/before-ac2/ 2>/dev/null
cp $F $E/before-ac2/WallSeamValidation.DamageFace.cs.txt
bash $E/apply-ac2-edits.sh $F
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 "C:/Program Files/Unity 6000.3.10f1/Editor/Unity.exe" -batchmode -quit -projectPath . -logFile stdout > $E/compile-ac2.log 2>&1
echo $? > $E/compile-ac2.exit
if grep -q "error CS" $E/compile-ac2.log; then
  cp $E/before-ac2/WallSeamValidation.DamageFace.cs.txt $F
  grep "error CS" $E/compile-ac2.log | sort -u > $E/apply-failed.txt
  exit 1
fi
rm -f $E/oracle-*.exit
bash $E/run-oracle.sh fixtures seed5 seed7 seed11
echo finished > $E/after-seeds.done
