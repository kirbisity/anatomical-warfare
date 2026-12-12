using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Hacs.Game.Story;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using Assert = NUnit.Framework.Legacy.ClassicAssert;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// test/interlude.test.js (slice B3-S3), its five cases with the source's assertions. The data assertions (no world) run now. What plays the night stage
    /// (levelmode/level.js createLevelWorld, updateStage, levelThink, startFlight: B3-L4a; awareness.js mindState; stages/pyongyang-night.js and
    /// places/pyongyang.js: B3-T, B7; presets.js: B3-T) goes through InterludeLevelPending and throws NotPorted naming its source line, so the world part of
    /// a case ends as inconclusive there and runs when the lanes land. The last case, the interlude's due and passed on a life (life.js: B3-S1), runs whole.
    /// </summary>
    public class InterludeTests
    {
        private static JsValue S(JsValue v, params string[] path) => StoryLifeTests.S(v, path);

        private static JsValue Night(StoryMachine m)
        {
            foreach (JsValue each in StoryJs.ListOf(m.Chapters.Interludes)) if (S(each, "id").Text == "lastNight") return each;
            return JsValue.Undefined;
        }

        private static StoryInterludes Interludes() => new StoryInterludes(StoryMachine.T, new InterludePending());

        private static readonly Hacs.Sim.AI.AiData Ai = Hacs.Sim.AI.AiData.Load(name => SimFiles.Read("Data", name));

        /// <summary>What the night's world needs of other lanes (each throws NotPorted naming its source).</summary>
        private static class InterludeLevelPending
        {
            internal static World CreateLevelWorld(JsValue def, string who) => throw new NotPortedException("levelmode/level.js createLevelWorld(PYONGYANG_NIGHT, levelPreset(" + who + ")) (B3-L4a; stage B7; presets B3-T)");

            internal static void UpdateStage(World world) => throw new NotPortedException("levelmode/stage.js updateStage (B3-L4a)");

            internal static void LevelThink(World world, double dt) => throw new NotPortedException("levelmode/level.js levelThink (B3-L4a)");

            /// <summary>awareness.js mindState(world, id) === 'search' and the mind's lastSeen: where a round went to look, or null.</summary>
            internal static double[] SearchSpot(World world, Fighter guard) => throw new NotPortedException("levelmode/awareness.js mindState (B3-L4a)");

            internal static double Visibility() => throw new NotPortedException("places/pyongyang.js PY_NIGHT.visibility (B7)");
        }

        private static double[] Hips(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        private static void Step(World world, double dt)
        {
            InterludeLevelPending.UpdateStage(world);
            InterludeLevelPending.LevelThink(world, dt);
            var held = new OrderedSet<double>();
            held.Add(0);
            Hacs.Sim.AI.Think.ThinkAll(Ai, world, dt, held);
        }

        private sealed class DarkRun
        {
            public World World;
            public InterludeFlight Flight;
            public double[] First;
            public Dictionary<string, double[]> Looked = new Dictionary<string, double[]>();
        }

        /// <summary>
        /// interlude.test.js:34 dark: the opening's dark as the game plays it: the stage's world with `who` played, the decoy's flight begun, `seconds` of the
        /// game's own 1/60 s steps in frames of `perFrame` (1 at 60 fps, 4 at 15).
        /// </summary>
        private static DarkRun Dark(StoryMachine m, StoryInterludes interludes, string who, int perFrame = 1, double seconds = 40)
        {
            JsValue def = Night(m);
            World world = InterludeLevelPending.CreateLevelWorld(def, who);
            InterludeFlight flight = interludes.Flight(world, def, who);
            var run = new DarkRun { World = world, Flight = flight };
            for (int frame = 0; frame < (seconds * 60) / perFrame; frame += 1)
            {
                for (int k = 0; k < perFrame; k += 1)
                {
                    Engine.Sim.Advance(world, 1.0 / 60, Step);
                    Fighter decoy = world.Fighters[flight.Id];
                    if (run.First == null && StoryJs.Truthy(decoy.Screaming)) run.First = Hips(decoy);
                    foreach (Fighter guard in world.Fighters.FindAll(f => f.Spawn != null && f.Spawn.Role == "enemy" && f.Dormant != true))
                    {
                        double[] spot = InterludeLevelPending.SearchSpot(world, guard);
                        if (spot != null && !run.Looked.ContainsKey(guard.Spawn.Id)) run.Looked[guard.Spawn.Id] = spot;
                    }
                }
            }
            return run;
        }

        private static string InterludeSourcePath([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "Core", "Game", "Story", "Interlude.cs"));

        [Test]
        public void WhoIsPlayedAndWhoRunsOutAreTheInterludesDataNotTheNightStages()
        {
            var m = new StoryMachine();
            JsValue def = Night(m);
            // (The data's assertions, which need no world.)
            Assert.AreNotEqual(S(def, "cast", "father", "decoy").Text, S(def, "cast", "daughter", "decoy").Text);
            foreach (JsValue choice in StoryJs.ListOf(S(def, "choice", "choices")))
                Assert.IsTrue(StoryJs.Truthy(StoryJs.Opt(StoryJs.Opt(S(def, "cast"), S(choice, "who").Text), "preset")), S(choice, "who").Text);
            Assert.IsFalse(Regex.IsMatch(File.ReadAllText(InterludeSourcePath()), "stages/pyongyang-night"), "interlude does not import the night stage");
            // (The world part: createLevelWorld is B3-L4a's, the stage B7's.)
            StoryMachine.Waiting(() =>
            {
                StoryInterludes interludes = Interludes();
                World world = InterludeLevelPending.CreateLevelWorld(def, "father");
                Assert.AreEqual(S(def, "cast", "father", "decoy").Text, interludes.Decoy(world, def, "father").Spawn.Id);
                Assert.AreEqual(S(def, "cast", "daughter", "decoy").Text, interludes.Decoy(world, def, "daughter").Spawn.Id);
                // (Another cast, the same stage: the data decides.)
                JsValue other = StoryJs.Spread(def);
                StoryJs.Set(other, "cast", StoryJs.Obj(("father", StoryJs.Obj(("preset", JsValue.Of("pyFather")), ("decoy", JsValue.Of("decoyFather"))))));
                Assert.AreEqual("decoyFather", interludes.Decoy(world, other, "father").Spawn.Id);
            });
        }

        [Test]
        public void TheDecoysFlightIsTheWorldsStepTheSameNightAtAnyFrameRate() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            StoryInterludes interludes = Interludes();
            string At(DarkRun run)
            {
                var parts = new List<string>();
                foreach (Fighter f in run.World.Fighters.FindAll(each => each.Dormant != true))
                {
                    double[] h = Hips(f);
                    parts.Add(h[0].ToString("F4", CultureInfo.InvariantCulture) + "," + h[1].ToString("F4", CultureInfo.InvariantCulture));
                }
                return string.Join(" | ", parts);
            }
            DarkRun sixty = Dark(m, interludes, "father", 1);
            Assert.AreEqual(At(sixty), At(Dark(m, interludes, "father", 2)));
            Assert.AreEqual(At(sixty), At(Dark(m, interludes, "father", 4)));
            Assert.IsTrue(sixty.Flight.Done.HasValue && sixty.Flight.Done.Value < 40, "gone at " + sixty.Flight.Done);
            Assert.AreEqual(true, sixty.World.Fighters[sixty.Flight.Id].Dormant, "held out of the world again");
        });

        [Test]
        public void TheDarkLiftsAShortWayIntoTheFlightNotAtItsEnd() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            StoryInterludes interludes = Interludes();
            JsValue def = Night(m);
            foreach (string who in new[] { "father", "daughter" })
            {
                World world = InterludeLevelPending.CreateLevelWorld(def, who);
                InterludeFlight flight = interludes.Flight(world, def, who);
                double liftAt = interludes.LiftAt(world, def, flight);
                Assert.IsTrue(liftAt - world.Time <= 12, who + ": dark for " + (liftAt - world.Time) + " s");
                while (world.Time < liftAt) Engine.Sim.Advance(world, 1.0 / 60, Step);
                Assert.IsFalse(flight.Done.HasValue, who + ": still running as the dark lifts");
                double[] me = Hips(world.Fighters[0]);
                double[] them = Hips(world.Fighters[flight.Id]);
                Assert.IsTrue(JsMath.Hypot(them[0] - me[0], them[1] - me[1]) > 2 * InterludeLevelPending.Visibility(), who + ": at " + them[0] + "," + them[1] + " as the dark lifts");
            }
        });

        [Test]
        public void TheFirstScreamIsInTheStreetNotAtHisSide() => StoryMachine.Waiting(() =>
        {
            var m = new StoryMachine();
            StoryInterludes interludes = Interludes();
            foreach (string who in new[] { "father", "daughter" })
            {
                DarkRun run = Dark(m, interludes, who);
                double[] me = Hips(run.World.Fighters[0]);
                Assert.IsNotNull(run.First, who + ": a first scream");
                Assert.IsTrue(JsMath.Hypot(run.First[0] - me[0], run.First[1] - me[1]) > 20, who + ": first scream at " + run.First[0] + "," + run.First[1]);
                Assert.IsTrue(run.Looked.Count >= 1, who + ": the scream draws a round to look");
                foreach (var pair in run.Looked) Assert.IsTrue(JsMath.Hypot(pair.Value[0] - me[0], pair.Value[1] - me[1]) > 20, who + ": " + pair.Key + " looks at " + pair.Value[0] + "," + pair.Value[1]);
            }
        });

        [Test]
        public void AnInterludeIsDueOnceALifeBeforeItsChapter()
        {
            var m = new StoryMachine();
            JsValue life = m.Life.NewLife(JsValue.Null);
            JsValue night = Night(m);
            JsValue before = S(night, "before");
            Assert.AreSame(night.Object, StoryLife.InterludeDue(life, before, m.Chapters.Interludes).Object);
            Assert.AreEqual(JsKind.Null, StoryLife.InterludeDue(life, JsValue.Of(before.Number - 1), m.Chapters.Interludes).Kind);
            // (Left on its stage, from the menu: passed for this life, so the chapter is next.)
            StoryLife.InterludePassed(life, S(night, "id"));
            Assert.AreEqual(JsKind.Null, StoryLife.InterludeDue(life, before, m.Chapters.Interludes).Kind);
            // A retry of the chapter is the life as it entered it: still passed.
            m.Life.EnterChapter(life, StoryJs.Obj(("n", before), ("year", JsValue.Of(1593))));
            Assert.AreEqual(JsKind.Null, StoryLife.InterludeDue(m.Life.Retry(life), before, m.Chapters.Interludes).Kind);
            // A new life plays it again.
            Assert.AreSame(night.Object, StoryLife.InterludeDue(m.Life.NewLife(life), before, m.Chapters.Interludes).Object);
        }
    }
}
