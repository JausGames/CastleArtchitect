using System.Collections;
using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.DualGrid;
using CastleArchitect.Grid;
using CastleArchitect.UI;
using CastleArchitect.View;
using UnityEngine;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 082 evidence (<c>--between-waves-demo repair|rubble|endless|end</c>), Siege only. <c>repair</c> and <c>rubble</c>
    /// buy lone towers through the ledger, then a wave chips one, cracks one and destroys two, and ends into Review.
    /// <c>repair</c> repairs the cracked one through the mend tool, logs its price against the formula and whether its mark
    /// went, and pins the pointer over the chipped one (its repair price in the hover note). <c>rubble</c> clears one rubble,
    /// rebuilds on the other and logs the price and the refund it would give back, then breaks the rebuilt tower again and
    /// pins the pointer over its rubble ("Clear rubble • free"). <c>endless</c> survives six waves (past the preset of five) and logs the wave, score and
    /// credits. <c>end</c> survives three waves, then the keep falls: the end of run screen. <c>retry</c> survives one wave,
    /// loses the keep, presses Retry this board, and logs the fresh run the reloaded scene starts. A capture hook only.
    /// </summary>
    public sealed class BetweenWavesDemoStage : MonoBehaviour
    {
        private const int Towers = 5;
        private const float ChipDamage = 0.3f;  // of full health: chipped (chip_below_fraction 0.8)
        private const float CrackDamage = 0.7f; // cracked (crack_below_fraction 0.4)
        private const int EndlessWaves = 6;
        private const int WavesBeforeTheFall = 3;
        private const int SettleFrames = 5;

        private static bool s_retried; // "retry": the run has ended once and Retry this board reloaded the scene

        private SiegeDirector _director;
        private GridRenderer _grid;
        private string _mode;

        /// <summary>Stage <paramref name="mode"/> once the castle, the credits and the damage view exist.</summary>
        public void Begin(SiegeDirector director, GridRenderer grid, string mode)
        {
            _director = director;
            _grid = grid;
            _mode = mode;
            StartCoroutine(Stage());
        }

        private IEnumerator Stage()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            if (!_director.IsSiege || _director.Ledger == null)
            {
                Debug.LogWarning("[between-waves-demo] needs a Siege run with the economy data file.");
                yield break;
            }
            switch (_mode)
            {
                case "endless":
                    for (int wave = 0; wave < EndlessWaves; wave++) yield return SurviveWave();
                    Log("endless: next wave " + (_director.WaveIndex + 1) + " (preset " + _director.WaveCount + "), score " +
                        _director.Score.WavesSurvived + ", credits " + _director.Ledger.Credits + ", restore offered " +
                        _director.CanRestoreCastle);
                    break;
                case "end":
                    Log("end: best before the run " + _director.Score.Best);
                    for (int wave = 0; wave < WavesBeforeTheFall; wave++) yield return SurviveWave();
                    _director.StartWave();
                    VertexAddress keep = _director.Placement.VertexState.KeepVertex;
                    _director.Health.Damage(keep, _director.Health.KeepMaxHealth);
                    Log("end: state " + _director.EndState + ", score " + _director.Score.WavesSurvived + ", best " +
                        _director.Score.Best + ", new best " + _director.Score.NewBest);
                    break;
                case "retry":
                    // The scene reloads on Retry this board and this stage runs again: the second time, report the fresh run.
                    if (s_retried)
                    {
                        Log("retry: fresh run, " + _director.Run.Describe() + ", next wave " + (_director.WaveIndex + 1) +
                            ", score " + _director.Score.WavesSurvived + ", best " + _director.Score.Best + ", credits " +
                            _director.Ledger.Credits + ", state " + _director.EndState);
                        break;
                    }
                    s_retried = true;
                    yield return SurviveWave();
                    _director.StartWave();
                    _director.Health.Damage(_director.Placement.VertexState.KeepVertex, _director.Health.KeepMaxHealth);
                    Log("retry: state " + _director.EndState + " on board " + _director.Run.Seed + ", retrying this board");
                    for (int i = 0; i < SettleFrames; i++) yield return null;
                    _director.NewRun(true);
                    break;
                case "repair":
                case "rubble":
                    yield return StageDamage();
                    break;
                default:
                    Debug.LogWarning("[between-waves-demo] unknown mode " + _mode);
                    break;
            }
        }

        private IEnumerator SurviveWave()
        {
            int credits = _director.Ledger.Credits;
            _director.StartWave();
            yield return null;
            _director.EndWaveForDemo();
            Log("survived wave " + _director.Score.WavesSurvived + ": income " + (_director.Ledger.Credits - credits));
            yield return null;
            _director.Continue();
            yield return null;
        }

        private IEnumerator StageDamage()
        {
            BlockPlacementController placement = _director.Placement;
            VertexCastleState castle = placement.VertexState;
            CreditLedger ledger = _director.Ledger;
            string typeId = null;
            foreach (BlockDefinition definition in placement.Palette.Definitions)
                if (!definition.IsKeep) { typeId = definition.Id; break; }
            var towers = new List<VertexAddress>();
            foreach (int spot in CreditsDemoStage.LoneSpots(castle))
            {
                var at = new VertexAddress(spot, 0);
                if (ledger.TryApply(castle, c => c.TryPlace(at, typeId), out _)) towers.Add(at);
                if (towers.Count == Towers) break;
            }
            if (towers.Count < 4)
            {
                Debug.LogWarning("[between-waves-demo] only " + towers.Count + " towers fit.");
                yield break;
            }
            VertexAddress chipped = towers[0], cracked = towers[1], fallen = towers[2], fallenToo = towers[3];
            HealthModel health = _director.Health;
            Log("built " + towers.Count + " towers, credits " + ledger.Credits);

            _director.StartWave();
            health.Damage(chipped, ChipDamage * health.MaxHealthOf(chipped));
            health.Damage(cracked, CrackDamage * health.MaxHealthOf(cracked));
            health.Damage(fallen, health.MaxHealthOf(fallen));
            health.Damage(fallenToo, health.MaxHealthOf(fallenToo));
            _director.EndWaveForDemo();
            Log("after the wave: " + health.TierAt(chipped) + " " + Point(chipped) + ", " + health.TierAt(cracked) + " " +
                Point(cracked) + ", rubble " + Point(fallen) + " and " + Point(fallenToo) + "; credits " + ledger.Credits +
                ", restore offered " + _director.CanRestoreCastle);
            Frame(Centre(towers));
            for (int i = 0; i < SettleFrames; i++) yield return null;

            var panel = GetComponent<BetweenWavesPanel>();
            EconomySettings economy = ledger.Economy;
            if (_mode == "repair")
            {
                int formula = RepairRule.Cost(economy, castle.Classify(cracked), 0, health.FractionAt(cracked));
                int credits = ledger.Credits, marks = MarksAt(cracked);
                panel.MendAt(cracked);
                yield return null;
                Log("repair " + Point(cracked) + ": paid " + (credits - ledger.Credits) + ", formula " + formula +
                    " (block cost " + RepairRule.PieceCost(economy, castle.Classify(cracked), 0) + " x " + economy.RepairFactor +
                    " x " + CrackDamage + "), health " + health.FractionAt(cracked) + ", marks " + marks + " -> " +
                    MarksAt(cracked));
                Log("chipped " + Point(chipped) + " would cost " + _director.Mending.RepairPrice(chipped) + ", formula " +
                    RepairRule.Cost(economy, castle.Classify(chipped), 0, health.FractionAt(chipped)));
                panel.SetMending(true);
                Pin(chipped, placement.BlockHeight * 0.98f);
            }
            else
            {
                int marks = MarksAt(fallen);
                bool cleared = _director.Mending.ClearRubble(fallen);
                yield return null;
                Log("clear rubble " + Point(fallen) + ": " + cleared + ", credits unchanged " + ledger.Credits + ", marks " + marks +
                    " -> " + MarksAt(fallen));
                EditQuote rebuild = ledger.Quote(castle, c => c.TryPlace(fallenToo, typeId));
                bool built = ledger.TryApply(castle, c => c.TryPlace(fallenToo, typeId), out _);
                EditQuote refund = ledger.Quote(castle, c => c.TryRemove(fallenToo));
                Log("rebuild on rubble " + Point(fallenToo) + ": " + built + ", price " + rebuild.Price + " (block cost " +
                    CostRule.BlockCost(economy, 0, castle.Classify(fallenToo)) + "), removing it now refunds " + -refund.Price +
                    ", rubble left " + health.IsRubble(fallenToo));
                // Both rubbles are gone now: break the rebuilt tower again (outside a wave) so the hover shot has rubble.
                health.Damage(fallenToo, health.MaxHealthOf(fallenToo));
                panel.SetMending(true);
                yield return null;
                Pin(fallenToo, 0f);
            }
        }

        private int MarksAt(VertexAddress vertex)
        {
            Transform root = _grid.transform.Find("Damage Marks");
            if (root == null) return -1;
            int count = 0;
            string suffix = " " + vertex.VertexIndex + ":" + vertex.Level;
            foreach (Transform child in root)
                if (child.name.StartsWith("Damage ") && child.name.EndsWith(suffix)) count++;
            return count;
        }

        private void Pin(VertexAddress vertex, float above)
        {
            VertexCastleState castle = _director.Placement.VertexState;
            Vector2 point = _grid.Data.Vertices[vertex.VertexIndex];
            var local = new Vector3(point.x, castle.GroundLevel(vertex.VertexIndex) * _grid.Data.TerrainLevelHeight + above, point.y);
            Vector3 screen = UnityEngine.Camera.main.WorldToScreenPoint(_grid.transform.TransformPoint(local));
            _director.Placement.PinnedPointer = new Vector2(screen.x, screen.y);
            Log("pointer pinned over " + Point(vertex));
        }

        private Vector2 Centre(List<VertexAddress> points)
        {
            Vector2 sum = Vector2.zero;
            foreach (VertexAddress point in points) sum += _grid.Data.Vertices[point.VertexIndex];
            return sum / points.Count;
        }

        private void Frame(Vector2 centre)
        {
            var orbit = FindFirstObjectByType<OrbitCamera>();
            if (orbit == null) return;
            var focus = new GameObject("Between Waves Demo Focus").transform;
            focus.position = _grid.transform.TransformPoint(new Vector3(centre.x, 0f, centre.y));
            orbit.SetTarget(focus);
            orbit.SetMinimumDistance(1f);
            orbit.SetView(35f, 50f, 6f);
        }

        private static string Point(VertexAddress vertex) => "point " + vertex.VertexIndex;

        private static void Log(string line) => Debug.Log("[between-waves-demo] " + line);
    }
}
