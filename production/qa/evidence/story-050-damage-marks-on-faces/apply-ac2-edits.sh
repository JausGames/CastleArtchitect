#!/bin/bash
# Story 050 slice 1, after the owner's AC-2 decision: adds the AC-2 verdict line, the list of failing axis patches (.axis) and the finder/oracle
# disagreements (.disagree) to the oracle. Usage: apply-ac2-edits.sh <path of WallSeamValidation.DamageFace.cs>
set -e
f=$1
sed -i 's|        private static void TestPatch(|        private static string TestPatch(|' $f
sed -i 's|^\(            if (comesOut) { counts.Add("FAIL back comes out"); counts.Add("FAIL back " + style); }\)$|\1\n            return showsFailed ? "shows " + Mathf.RoundToInt(share * 100f) + "%, front stands " + (haveFace ? stand.ToString("F3") : "n/a") + " past the face, face distance " + (haveFace ? (Vector3.Distance(faceHit, new Vector3(point3.x, patch.Centre.y, point3.z)) / shortest).ToString("F2") : "n/a") + " shortest edges, oracle face normal (" + faceNormal.x.ToString("F2") + "," + faceNormal.z.ToString("F2") + ")" : null;|' $f
sed -i 's|^\(        private static string FaceNote = "";\)$|\1\n        private static readonly System.Text.StringBuilder FaceAxisFailures = new System.Text.StringBuilder(), FaceDisagreements = new System.Text.StringBuilder();|' $f
sed -i 's|^\(                                counts.Add(agrees ? "finder face = oracle ray face (within 0.01)" : "finder face differs from the oracle ray face");\)$|\1\n                                if (!agrees \&\& FaceDisagreements.Length < 200000) FaceDisagreements.AppendLine("DISAGREE " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " ray " + Mathf.Round(Mathf.Atan2(expectedFace.Direction.y, expectedFace.Direction.x) * Mathf.Rad2Deg) + " deg: finder face at " + (Vector3.Distance(expectedFace.Point, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + " shortest edges, normal (" + expectedFace.Normal.x.ToString("F2") + "," + expectedFace.Normal.y.ToString("F2") + "); oracle ray face at " + (Vector3.Distance(oracleHit, new Vector3(point.x, markHeight, point.y)) / shortest).ToString("F3") + " (0 = none)");|' $f
sed -i 's|^\(        Log.AppendLine("  VERDICT " + board + ": " + (pass ? "PASS" : "FAIL"));\)$|\1|' $f
sed -i 's|^\(            Log.AppendLine("  VERDICT " + board + ": " + (pass ? "PASS" : "FAIL"));\)$|\1\n            int axisPatches = counts.Get("AC-2 axis patches"), axisFails = counts.Get("AC-2 axis Shows fails");\n            Log.AppendLine($"  AC-2 Shows on axis attacks: {axisPatches} patches, {axisFails} fail ({(axisPatches > 0 ? axisFails * 100f / axisPatches : 0f):F1}%) {(axisFails == 0 ? "PASS" : "FAIL")}");|' $f
sed -i 's|^\(            File.WriteAllText(FaceProgress, "");\)$|\1\n            File.WriteAllText(output + ".axis", ""); File.WriteAllText(output + ".disagree", "");|' $f
s=$(grep -n "foreach (int p in tested) TestPatch" $f | cut -d: -f1)
head -n $((s-1)) $f > $f.tmp
cat >> $f.tmp <<'EOT'
                                foreach (int p in tested)
                                {
                                    bool axis = !diagonal.Contains(p);
                                    string detail = TestPatch(patches[p], point3, shortest, standOut, framed, index, style, tier + (axis ? ", ray along the patch axis" : ", ray 45 degrees off the patch axis"), scratch, counts);
                                    if (!axis) continue;
                                    counts.Add("AC-2 axis patches");
                                    if (detail == null) continue;
                                    counts.Add("AC-2 axis Shows fails");
                                    int[] around = castle.Topology.GetVertexNeighbors(vertex);
                                    Vector2 patchNormal = new Vector2(patches[p].Normal.x, patches[p].Normal.z);
                                    if (!sample.Name.StartsWith("generated") && FaceAxisFailures.Length < 200000)
                                        FaceAxisFailures.AppendLine("AXISFAIL " + sample.Name + " point " + block.VertexIndex + "@" + block.Level + " " + style + " " + tier + " attack " + (d * 45) + " deg, patch normal (" + patchNormal.x.ToString("F2") + "," + patchNormal.y.ToString("F2") + "), " + detail + ", neighbours occupied at this level " + around.Count(next => castle.Contains(new VertexAddress(next, block.Level))) + " of " + around.Length + ", one of them beyond the patch " + around.Any(next => Vector2.Dot((sample.Grid.Vertices[next] - point).normalized, patchNormal) > 0.7f && castle.Contains(new VertexAddress(next, block.Level))));
                                }
EOT
tail -n +$((s+1)) $f >> $f.tmp
mv $f.tmp $f
# write the extra files after each board of the first run
first=$(grep -n '^                    File.WriteAllText(output, Log.ToString());' $f | head -1 | cut -d: -f1)
sed -i "${first}s|\$|\n                    if (run == 1) { File.AppendAllText(output + \".axis\", FaceAxisFailures.ToString()); File.AppendAllText(output + \".disagree\", FaceDisagreements.ToString()); }\n                    FaceAxisFailures.Clear(); FaceDisagreements.Clear();|" $f
