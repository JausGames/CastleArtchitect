using System.Collections.Generic;
using CastleArchitect.Building;
using CastleArchitect.Pathfinding;

namespace CastleArchitect.Siege
{
    /// <summary>
    /// Story 079 (brief item 31): which rewards Sandbox can switch on, and the move between the running Sandbox (attack setup and
    /// switched-on rewards) and a saved scenario's extras (<see cref="CastleScenario"/>). Plain C#, so tests use it without a
    /// scene. A scenario comes from a file, so an unit type or reward id the game does not know is left out and counted.
    /// </summary>
    public static class SandboxScenario
    {
        /// <summary>
        /// The reward category (<c>RewardData.json</c>) Sandbox lists but cannot switch on: its rewards only move credits, and
        /// Sandbox has none.
        /// </summary>
        public const string CreditCategory = "Economy";

        /// <summary>Whether Sandbox can switch <paramref name="reward"/> on: it exists and can change an attack.</summary>
        public static bool CanSwitch(RewardDef reward) => reward != null && reward.Category != CreditCategory;

        /// <summary>The scenario extras of the setup and the rewards switched on now.</summary>
        public static CastleScenario Capture(SandboxAttack setup, RunRewards rewards)
        {
            var units = new List<ScenarioUnit>();
            foreach (string type in setup.Types)
                if (setup.CountOf(type) > 0) units.Add(new ScenarioUnit(type, setup.CountOf(type)));
            var sides = new List<int>();
            setup.GetSides(sides);
            var ids = new List<string>();
            if (rewards != null)
                foreach (ActiveReward reward in rewards.Active)
                    if (CanSwitch(reward.Def)) ids.Add(reward.Def.Id);
            return new CastleScenario(units, setup.AnySide, sides, ids);
        }

        /// <summary>
        /// Make the setup and the switched-on rewards exactly the scenario's: unlisted units go to 0 (counts are held to the
        /// setup's maximum) and every other reward is switched off. Returns how many entries could not be used: an unknown unit
        /// type, or a reward that is unknown or cannot be switched in Sandbox.
        /// </summary>
        public static int Apply(CastleScenario scenario, SandboxAttack setup, RunRewards rewards)
        {
            int skipped = 0;
            var known = new HashSet<string>(setup.Types);
            foreach (string type in setup.Types) setup.SetCount(type, 0);
            foreach (ScenarioUnit unit in scenario.Units)
                if (known.Contains(unit.Type)) setup.SetCount(unit.Type, unit.Count);
                else skipped++;

            if (scenario.AnySide) setup.SetAnySide(true);
            else
            {
                setup.SetAnySide(false);
                var chosen = new HashSet<int>(scenario.Sides);
                for (int side = 0; side < BoardSides.Count; side++) setup.SetSide(side, chosen.Contains(side));
            }

            rewards?.Clear();
            foreach (string id in scenario.Rewards)
                if (rewards != null && CanSwitch(rewards.Settings.Find(id))) rewards.Set(id, 1);
                else skipped++;
            return skipped;
        }
    }
}
