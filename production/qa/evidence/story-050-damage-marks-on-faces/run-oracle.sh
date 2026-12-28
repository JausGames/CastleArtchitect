#!/bin/bash
# Story 050: the oracle through tools/run-hidden.ps1. One Unity call per board; each seed twice (A and B) so the count of marks tested
# can be compared between two separate calls. Usage: bash run-oracle.sh [fixtures] [seed5 seed7 seed11 ...]
cd /d/Unity/CastleArtchitect
E=production/qa/evidence/story-050-damage-marks-on-faces${SUB:+/$SUB}  # SUB=slice2 writes into a subfolder
U="C:/Program Files/Unity 6000.3.10f1/Editor/Unity.exe"
export RUN_HIDDEN_TIMEOUT=${RUN_HIDDEN_TIMEOUT:-5400}
one() { # board, log name, runs
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 "$U" -batchmode -quit -projectPath . -logFile stdout -executeMethod CastleArchitect.DualGrid.Editor.WallSeamValidation.RunDamageFaceOnly -validationPath $E/$2.log -oracleBoards $1 -oracleRuns $3 > $E/$2-unity.log 2>&1
  echo $? > $E/$2.exit
}
for board in "$@"; do
  if [ $board = fixtures ]; then one fixtures oracle-fixtures 2
  else one $board oracle-$board-${TAG:-old-placement}-A 1; one $board oracle-$board-${TAG:-old-placement}-B 1; fi
done
