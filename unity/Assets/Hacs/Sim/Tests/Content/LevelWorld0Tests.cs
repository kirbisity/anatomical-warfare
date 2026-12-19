// Slice B6a: a scenario level's world 0 made by the C# from its setup (as main.js starts a level): the helper the baked-place and frame tests build their worlds with.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Hacs.Content;
using Hacs.Game;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    [TestFixture]
    public class LevelWorld0Tests
    {
        // HACS's pack with the places' objects in (PlacesPack: pyongyang's floor), until HacsPack registers them itself (B3-T, needs/b7.md 1).
        private static readonly Tables T = PlacesPack.LoadTables(name => SimFiles.Read("Data", name));

        /// <summary>A level's run: its setup, its call, the C#'s world 0.</summary>
        internal sealed class LevelRun
        {
            public ScenarioLevel Level;
            public BoutSetup Setup;
            public WorldCall Call;
            public World World;
            public WorldContent Content;
        }

        /// <summary>
        /// The C#'s world 0 of a level at a seed, its setup as main.js makes it (probes-b6-world0.mjs levelSetup, which cites the lines): the
        /// cast from the seeded stream (:4008-4009), each side at its size (:4011, :219), its lead (:4002, :4013), the names told apart
        /// (:605-612), the level's scene its place (:616), the red lead played (:619), Battle Mode (:623), 'high' (:625); then createSim's call
        /// (sim.js:78-80) and createWorld (SimWorld). createSim itself stops at armGenerals (B6b): world 0 is createWorld's world.
        /// </summary>
        internal static LevelRun Run(string key, int seed, Scenarios scenarios = null)
        {
            scenarios ??= new Scenarios(T, new CastMakers(T, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(T, ArmyThemesTables.Load()));
            var setup = new BoutSetup { Mode = "level", Scenario = key, Muster = null };
            var bout = (SimSetup.ScenarioBoutLevel)SimSetup.SimLevel(setup, scenarios);
            ScenarioLevel level = bout.Level;
            WorldContent content = WorldContent.Load(T);
            var rosters = new OrderedMap<string, List<BodyInputs>>();
            if (level.Cast != null)
            {
                CastSides sides = level.Cast(Rng.Seeded(seed));
                rosters["red"] = sides["red"];
                rosters["blue"] = sides["blue"];
            }
            else
            {
                List<(BodyInputs Inputs, string Corner)> fighters = scenarios.ScenarioFighters(level);
                for (int i = 0; i < fighters.Count; i++) rosters[fighters[i].Corner] = new List<BodyInputs> { fighters[i].Inputs };
            }
            bool stage = level.Stage.Truthy;
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            string[] corners = { "red", "blue" };
            if (level.Cast != null && !stage)
            {
                WorldOptions kit = content.Given(new WorldOptions());
                for (int c = 0; c < corners.Length; c++)
                {
                    int index = Worlds.DefaultGeneralIndex(kit, rosters[corners[c]]);
                    lead[corners[c]] = index < 0 ? 0 : index;
                }
            }
            var entries = new List<BoutEntry>();
            for (int c = 0; c < corners.Length; c++)
            {
                List<BodyInputs> men = rosters[corners[c]];
                for (int i = 0; i < men.Count; i++) entries.Add(new BoutEntry { Inputs = men[i], Corner = corners[c] });
            }
            var names = new OrderedMap<string, int>();
            for (int i = 0; i < entries.Count; i++)
            {
                string name = entries[i].Inputs.Name;
                int count = (names.TryGetValue(name, out int had) ? had : 0) + 1;
                names[name] = count;
                if (count > 1) entries[i].Inputs = BodyInputs.JsWith(entries[i].Inputs, ("name", name.Split(' ')[0] + " " + count));
            }
            setup.Entries = entries;
            setup.Seed = seed;
            setup.Place = level.Scene;
            setup.General = new BoutGeneral { Corner = "red", Index = lead["red"] };
            setup.BattleMode = !stage;
            setup.SimQuality = "high";
            WorldCall call = SimSetup.WorldCallOf(setup, bout, null);
            World world = SimWorld.CreateWorld(T, call, content);
            return new LevelRun { Level = level, Setup = setup, Call = call, World = world, Content = content };
        }
    }
}
