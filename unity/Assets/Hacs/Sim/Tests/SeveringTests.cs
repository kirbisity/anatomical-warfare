// halving.test.js, and its like for the limbs: what an edge takes off, by its energy, its aim and what is worn.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using Hacs.Sim.Tests.Bench;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class SeveringTests
    {
        private static Tables T => OrdersTool.T;

        /// <summary>halving.test.js levelCuts: a trained man's heavy cut at an ordinary man before him, at three distances and three turns: the parts each cut took off.</summary>
        private static List<string> Cuts(string style, string move, string zone, string kit, List<string> said = null)
        {
            var parted = new List<string>();
            foreach (double share in new[] { 0.85, 0.95, 1.05 })
                foreach (double turn in new[] { -0.3, 0, 0.3 })
                {
                    BodyInputs one = BodyInputsClone.Of(T.Body.Presets["odachi"]), other = BodyInputsClone.Of(T.Body.Presets[kit ?? "contender"]);
                    one.HeightCm = other.HeightCm = 172; one.Style = style; one.Exercise = 0.7; one.Outfit = null;
                    other.Style = "street"; other.Exercise = 0.45; other.Calories = 2900; other.Age = 30;
                    World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = one, Corner = "red" }, new WorldEntry { Inputs = other, Corner = "blue" } }, new WorldOptions { Seed = 7, KitLevel = _ => 0 });
                    Fighter attacker = world.Fighters[0], target = world.Fighters[1];
                    double apart = Wounding.ReachOf(attacker) * share;
                    Fighters.PlaceFighter(attacker, -apart / 2, 0);
                    Fighters.PlaceFighter(target, apart / 2, 0);
                    target.Yaw += turn;
                    Engine.Sim.Advance(world, 0.8);
                    world.Events.Clear();
                    IntentFns.ThrowPunch(world, attacker, move, zone, heavy: true, man: target);
                    Engine.Sim.Advance(world, (double)T.Moves.All[move].Duration + 0.3);
                    SimEvent cut = world.Events.FirstOrDefault(e => e.Kind == "severed");
                    parted.Add(cut?.Joint);
                    foreach (SimEvent e in world.Events)
                        if (said != null && (e.Kind == "landed" || e.Kind == "blocked") && e.Attacker == attacker.Id)
                            said.Add(string.Format(CultureInfo.InvariantCulture, "{0} {1} {2} at {3} energy {4:0} cut {5:0} needs {6:0} square {7:0.00} {8}: {9}", style, move, kit ?? "bare", e.Target.Kind == JsKind.String ? e.Target.Text : "", e.Energy, e.Cut, e.SectionJ, e.Square, e.Section, string.Join(", ", e.Effects)));
                }
            return parted;
        }

        [Test]
        public void AGreatBladePartsABareManAndMailAndPlateStopIt()
        {
            var said = new List<string>();
            var counted = new Dictionary<string, int>();
            foreach (string kit in new[] { null, "ronin", "templar", "knight" })
                foreach (string[] blow in new[] { new[] { "odachi", "yokogiri", "body" }, new[] { "odachi", "kesagiri", "head" }, new[] { "katana", "kesagiri", "body" }, new[] { "longsword", "oberhau", "head" } })
                {
                    List<string> parted = Cuts(blow[0], blow[1], blow[2], kit, said);
                    counted[(kit ?? "bare") + " " + blow[0]] = parted.Count(p => p != null) + (counted.TryGetValue((kit ?? "bare") + " " + blow[0], out int had) ? had : 0);
                    said.Add("== " + blow[0] + " " + blow[1] + " on " + (kit ?? "bare") + ": " + string.Join(" ", parted.Select(p => p ?? "-")));
                }
            string to = Environment.GetEnvironmentVariable("HACS_OUT");
            if (!string.IsNullOrEmpty(to)) System.IO.File.WriteAllLines(to, said);
            TestContext.Out.WriteLine(string.Join("\n", said.Where(line => line.StartsWith("=="))));
            Assert.That(counted["bare odachi"], Is.GreaterThan(5), "of 18 great cuts at a bare man");
            foreach (string kit in new[] { "templar", "knight" }) foreach (string blade in new[] { "odachi", "katana", "longsword" }) Assert.That(counted[kit + " " + blade], Is.EqualTo(0), blade + " on " + kit);
        }

        /// <summary>How often it happens in a battle (HACS_SCENES: "red man,his fellow:blue man,...;..."), to HACS_OUT.</summary>
        [Test, Explicit]
        public void InABattle()
        {
            var said = new List<string>();
            foreach (string scene in Environment.GetEnvironmentVariable("HACS_SCENES").Split(';'))
                for (int seed = 1; seed <= 4; seed++)
                {
                    World world = BodyDumpBench.Started(scene.Replace(",", "\",\""), seed, out var play, out var sim);
                    int landed = 0, deep = 0, nearly = 0, read = 0;
                    var parted = new List<string>();
                    while (world.Time < 90 && world.Verdict == null)
                    {
                        Hacs.Game.SimStep.StepSim(play, world, sim.Command, sim.Orders.Orders, null, sim.Hooks);
                        Hacs.Game.BattleEnd.JudgeBattle(play.Ai, world);
                        if (read > world.Events.Count) read = 0;
                        for (; read < world.Events.Count; read++)
                        {
                            SimEvent e = world.Events[read];
                            if (e.Kind == "severed") parted.Add(e.Joint + " of " + world.Fighters.First(f => f.Id == e.Fighter).Corner);
                            if (e.Kind != "landed" || !(e.Cut > 0.5)) continue;
                            landed++;
                            if (e.Cut > 40) deep++;
                            if (e.SectionJ > 0 && e.Cut > e.SectionJ * 0.5) nearly++;
                        }
                    }
                    said.Add(string.Format(CultureInfo.InvariantCulture, "{0} seed {1}: {2} men, {3:0} s, {4} out; {5} cuts, {6} over 40 J, {7} over half of what parting took; parted {8}: {9}", scene, seed, world.Fighters.Count, world.Time, world.Fighters.Count(f => f.State == "out"), landed, deep, nearly, parted.Count, string.Join(" ", parted)));
                }
            System.IO.File.WriteAllLines(Environment.GetEnvironmentVariable("HACS_OUT"), said);
        }
    }
}
