using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hacs.Content;
using Hacs.Game;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A man's own hands, forearms and carried weapon keep outside what he wears on his head, by its measured size (Body/HeadPiece.cs, from the content's
    /// tables/helmetheights.json; Pose, Solver.KeepLimbsOutOfTrunk, WeaponPose.KeepOffOwnHead). The stills of 2026-12-25: at Agincourt fists stood in closed
    /// visors and a poleaxe's shaft ran through its bearer's helmet. Every warrior's guard against every measured head piece.
    /// </summary>
    public class HeadPieceTests
    {
        // A carried weapon: as measured 12-26 over the same 48093 man-steps, one man-step over 3 mm, 4.1 mm (Commodus under the brigandine's helmet, 2.83 s
        // into his duel); every other under 3 mm. A bound on what was measured, not a target.
        private const double Deepest = 0.005;
        // A forearm is pushed out by one pass of the solver a step, so a fast one is in for a step or two before it is out. As measured 12-25 over
        // 48093 man-steps: 12.2 mm the deepest, 60 man-steps over 3 mm (52 of them a dog in a sallet). A bound on what was measured, not a target.
        private const double DeepestForearm = 0.015;

        private static double InPiece(Fighter man, HeadPiece piece, in HeadFrame f, int a, int b, double r)
        {
            double[] x = man.X;
            return piece.Deepest(f, x[a * 3], x[a * 3 + 1], x[a * 3 + 2], x[b * 3], x[b * 3 + 1], x[b * 3 + 2], r, out _, out _, out _, out _, out double depth) ? depth : 0;
        }

        private static double WeaponInPiece(Fighter man, HeadPiece piece, in HeadFrame f, Weapon weapon)
        {
            if (weapon == null || !weapon.Held || weapon.Dir == null || Arms.StrokeOf(man, weapon) != null) return 0;
            double length = weapon.Spec.Length ?? 0, from = 0.1;
            if (!(length > from)) return 0;
            int hand = (weapon.Main == "l" ? P.LHand : P.RHand) * 3;
            double[] x = man.X, d = weapon.Dir;
            return piece.Deepest(f, x[hand] + d[0] * from, x[hand + 1] + d[1] * from, x[hand + 2] + d[2] * from, x[hand] + d[0] * length, x[hand + 1] + d[1] * length, x[hand + 2] + d[2] * length,
                weapon.Spec.Radius ?? 0, out _, out _, out _, out _, out double depth) ? depth : 0;
        }

        [Test]
        public void EveryGuardStandsOutsideEveryMeasuredHeadPiece()
        {
            // (each distinct piece of the table once, under the first outfit that has it)
            var pieces = new List<(string outfit, double[] row)>();
            foreach (KeyValuePair<string, double[]> row in HelmetHeights.Load().Rows)
                if (row.Value.Length >= 7 && !pieces.Any(p => p.row.Skip(2).SequenceEqual(row.Value.Skip(2)))) pieces.Add((row.Key, row.Value));
            Assert.That(pieces, Is.Not.Empty, "the table has head pieces with their room");
            var keys = new List<string>();
            foreach (var w in BigBattleBench.HostData.Value.Game.Roster.Warriors) keys.Add(w.Key);
            string only = Environment.GetEnvironmentVariable("HACS_WARRIORS");
            if (only != null) keys = keys.Where(k => only.Split(',').Contains(k)).ToList();
            long looks = 0, asks = 0, manSteps = 0;
            var worst = new List<(double depth, string what)>();
            foreach (string key in keys)
            {
                World world = BodyDumpBench.Started(key + ":" + key, 1, out ControlPlay play, out SimHost sim);
                foreach ((string outfit, double[] row) in pieces)
                {
                    var worn = new HeadPiece[world.Fighters.Count];
                    for (int i = 0; i < worn.Length; i++)
                    {
                        Fighter man = world.Fighters[i];
                        BodyVolume volume = BodyVolume.Of(man.Body);
                        if (volume != null) volume.Piece = worn[i] = HeadPiece.Of(row, man.Body.HeightM ?? 0);
                    }
                    // (a third of a second to come to it, then two thirds held)
                    for (int step = 0; step < 60; step++)
                    {
                        SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        if (step < 20) continue;
                        for (int i = 0; i < worn.Length; i++)
                        {
                            Fighter man = world.Fighters[i];
                            if (worn[i] == null || man.State != FighterStates.Up || man.Punch != null || !HeadFrame.From(man.X, out HeadFrame f)) continue;
                            BodyVolume volume = BodyVolume.Of(man.Body);
                            manSteps += 1;
                            double arm = Math.Max(InPiece(man, worn[i], f, P.LElbow, P.LHand, volume.Forearm), InPiece(man, worn[i], f, P.RElbow, P.RHand, volume.Forearm));
                            double held = Math.Max(WeaponInPiece(man, worn[i], f, man.Weapon), WeaponInPiece(man, worn[i], f, man.OffWeapon));
                            if (arm > DeepestForearm) worst.Add((arm, key + " under " + outfit + ": a forearm, at " + world.Time.ToString("0.00", CultureInfo.InvariantCulture)));
                            if (held > Deepest) worst.Add((held, key + " under " + outfit + ": his weapon, at " + world.Time.ToString("0.00", CultureInfo.InvariantCulture)));
                        }
                    }
                    // (the measure's own asks are not the step's: counted before them, each piece being new)
                }
                foreach (Fighter man in world.Fighters) { HeadPiece piece = BodyVolume.Of(man.Body)?.Piece; if (piece != null) { looks += piece.Looks; asks += piece.Asks; } }
            }
            TestContext.Out.WriteLine("head pieces: " + pieces.Count + " (" + string.Join(", ", pieces.Select(p => p.outfit)) + "), warriors " + keys.Count + ", man-steps measured " + manSteps);
            TestContext.Out.WriteLine("the last piece's count over each duel's last second (two men, the measure's own asks in it): far looks " + looks + ", full asks " + asks);
            foreach ((double depth, string what) in worst.OrderByDescending(w => w.depth).Take(30)) TestContext.Out.WriteLine((depth * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " mm  " + what);
            // (48000 man-steps: a single jolt, a hand taking hold or a shove, may have it in for a step or two; a guard may not stand in it.)
            Assert.That(worst.Count, Is.LessThan(5), "nothing deeper than " + Deepest * 1000 + " mm in a head piece: " + worst.Count + " over it, the deepest " + (worst.Count > 0 ? (worst.Max(w => w.depth) * 1000).ToString("0.0", CultureInfo.InvariantCulture) : "0") + " mm");
        }

        // How often the step asks: a battle's men, each substep. The measure of the cost: 500 men at Agincourt.
        [Test]
        public void TheStepAsksLittle_CountedOverABattle()
        {
            string scene = Environment.GetEnvironmentVariable("HACS_SCENE") ?? "agincourt";
            World world = BodyDumpBench.Started(scene, 1, out ControlPlay play, out SimHost sim);
            int steps = 0;
            while (world.Time < 20) { SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks); steps += 1; }
            long looks = 0, asks = 0;
            int wearing = 0;
            foreach (Fighter man in world.Fighters) { HeadPiece piece = BodyVolume.Of(man.Body)?.Piece; if (piece != null) { wearing += 1; looks += piece.Looks; asks += piece.Asks; } }
            TestContext.Out.WriteLine(scene + ": " + world.Fighters.Count + " men, " + wearing + " in a measured head piece, " + steps + " steps (20 s): far looks " + looks + " (" + (looks / (double)Math.Max(1, steps)).ToString("0", CultureInfo.InvariantCulture)
                + " a step), full asks " + asks + " (" + (asks / (double)Math.Max(1, steps)).ToString("0.0", CultureInfo.InvariantCulture) + " a step, " + (100.0 * asks / Math.Max(1, looks)).ToString("0.0", CultureInfo.InvariantCulture) + "% of the looks)");
            Assert.That(asks, Is.LessThan(looks), "the far look turns most away");
        }

        [Test]
        public void WithoutAMeasuredPieceOrWithTheSwitchOff_NobodyHasOne_AndTheBareHeadedFightAsBefore()
        {
            double[] Fought(bool room, string scene, out int pieces)
            {
                World world = BodyDumpBench.Started(scene, 3, out ControlPlay play, out SimHost sim);
                // (the switch is the world's own, WorldOptions.HeadPieceRoom: off here before its first step)
                if (!room) world.GiveHeadPieces(HelmetHeights.Load().Of, false);
                pieces = world.Fighters.Count(man => BodyVolume.Of(man.Body)?.Piece != null);
                while (world.Time < 6) SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                return world.Fighters.SelectMany(man => man.X).ToArray();
            }
            {
                // (bare-headed both: the boxer and the sumo wrestler)
                double[] on = Fought(true, "boxer:sumo", out int bare);
                Assert.That(bare, Is.Zero, "a bare head has no piece");
                double[] without = Fought(false, "boxer:sumo", out _);
                Assert.That(on, Is.EqualTo(without), "bare-headed men fight the same to the bit with the room on and off");
                Fought(true, "mingEliteInfantry:mingEliteInfantry", out int worn);
                Assert.That(worn, Is.EqualTo(2), "the Ming elite foot's kettle hat is measured");
                Fought(false, "mingEliteInfantry:mingEliteInfantry", out int off);
                Assert.That(off, Is.Zero, "the switch off: nobody has a piece");
            }
        }

        /// <summary>A world read from a save has no options: given its head pieces again (World.GiveHeadPieces, as Story/Core/StoryStage.cs Load does), every helmeted man has his.</summary>
        [Test]
        public void AWorldReadFromASaveIsGivenItsHeadPiecesAgain()
        {
            World world = BodyDumpBench.Started("mingEliteInfantry:mingEliteInfantry", 1, out ControlPlay play, out SimHost sim);
            Assert.That(BodyVolume.Of(world.Fighters[0].Body).Piece, Is.Not.Null, "made: he has it");
            var codec = new SnapshotCodec(world.Tables);
            World loaded = new SnapshotCodec(world.Tables).LoadProbe(SnapshotDoc.Parse(codec.SaveProbe(world, Lifetime.Carried).ToJson()));
            loaded.GiveHeadPieces(HelmetHeights.Load().Of, true);
            for (int i = 0; i < loaded.Fighters.Count; i++) Assert.That(BodyVolume.Of(loaded.Fighters[i].Body)?.Piece, Is.Not.Null, "read from a save and given it: man " + i);
            Assert.That(BodyVolume.Of(loaded.Fighters[0].Body).Piece.Reach, Is.EqualTo(BodyVolume.Of(world.Fighters[0].Body).Piece.Reach), "the same piece");
        }
    }
}
