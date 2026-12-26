using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>
    /// What a man's own kit costs his run: flat out from a stand for a minute, on level ground and up a slope of 15 in 100, the same body in all he wears and in nothing that weighs. For The Last
    /// Night's chase (the black one, an ashigaru, the father). A measurement, never a check and never a target. Run by name (Name~WhatHisKitCostsHisRun).
    /// </summary>
    [Explicit("a measurement: run by name")]
    public class RunBench
    {
        private static Tables T => OrdersTool.T;
        private static readonly double[] Marks = { 1, 2, 3, 5, 10, 20, 30, 45, 60 };

        private static BodyInputs Bare(BodyInputs man) => BodyInputs.JsWith(BodyInputsClone.Of(man), ("outfit", BodyOutfit.JsLiteral(("kind", "sports"), ("design", 0.0))), ("accessories", Array.Empty<string>()));

        private static string F(double v, string f = "0.0") => v.ToString(f, CultureInfo.InvariantCulture);

        [TestCase("demonOdachi", null, 0)]
        [TestCase("yari", "ashigaru", 0)]
        [TestCase("pyFather", null, 0)]
        [TestCase("pyDaughter", null, 0)]
        public void WhatHisKitCostsHisRun(string preset, string outfit, int design)
        {
            BodyInputs own = LevelPresets.Keys().Contains(preset) ? LevelPresets.Preset(T, preset) : BodyInputsClone.Of(T.Body.Presets[preset]);
            if (outfit != null) own = BodyInputs.JsWith(BodyInputsClone.Of(own), ("outfit", BodyOutfit.JsLiteral(("kind", outfit), ("design", (double)design))));
            var o = new StringBuilder("run: " + preset + " " + (outfit ?? own.Outfit?.Kind) + "\n");
            foreach (bool kit in new[] { true, false })
                foreach (double slope in new[] { 0.0, 0.15 })
                    foreach (bool flatOut in new[] { true, false })
                    {
                        BodyInputs man = kit ? own : Bare(own);
                        var solids = new[] { new SolidSpec { Kind = "slab", At = new[] { -200.0, 0 }, Size = new[] { 400.0, 40 }, Top = 0, Bottom = -2, Style = "snow" },
                            slope > 0 ? new SolidSpec { Kind = "ramp", At = new[] { 200.0, 0 }, Size = new[] { 400.0, 40 }, From = 0, To = 400 * slope, Bottom = -2, Style = "snow" } : new SolidSpec { Kind = "slab", At = new[] { 200.0, 0 }, Size = new[] { 400.0, 40 }, Top = 0, Bottom = -2, Style = "snow" } };
                        World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = man, Corner = "red" }, new WorldEntry { Inputs = Bare(own), Corner = "blue" } },
                            Hacs.Content.WorldContent.Load(T).Given(new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 400, HalfZ = 20, Terrain = Terrain.CreateTerrain(T.Config, solids) } }));
                        Fighter he = world.Fighters[0];
                        Fighters.PlaceFighter(he, 0.5, 0);
                        Fighters.PlaceFighter(world.Fighters[1], -190, 0);
                        double from = he.Root[0], last = from, at = 0, top = 0, topAt = 0;
                        var speeds = new List<string>();
                        int next = 0;
                        Engine.Sim.Advance(world, 60.05, (w, dt) =>
                        {
                            he.GoTo = new[] { he.Root[0] + 60, 0.0, 0 };
                            he.Running = true; he.RunMode = flatOut; he.Walking = false; he.Move = 1; he.Strafe = 0;
                            double v = Math.Sqrt(he.RootVelocity[0] * he.RootVelocity[0] + he.RootVelocity[1] * he.RootVelocity[1]);
                            if (v > top + 0.05) { top = v; topAt = w.Time; }
                            if (next < Marks.Length && w.Time >= Marks[next]) { speeds.Add(F(Marks[next], "0") + "s " + F(v) + " m/s " + F(he.Root[0] - from, "0") + " m" + " breath " + F(he.Stamina, "0.00")); next++; }
                            last = he.Root[0]; at = w.Time;
                        });
                        GearTraits gear = he.Body.Gear;
                        o.Append((kit ? "in his kit (" + F(gear.ExtraMass * N(he.Body.MassKg)) + " kg)" : "without    (" + F(gear.ExtraMass * N(he.Body.MassKg)) + " kg)") + ", body " + F(N(he.Body.BodyMassKg)) + " kg, " + (slope > 0 ? "uphill" : "level ") + ", " + (flatOut ? "flat out" : "a run   ")
                            + ": top " + F(top, "0.00") + " at " + F(topAt) + " s, foot " + F(gear.Foot, "0.00") + " accel " + F(gear.Accel, "0.00") + "; " + string.Join(", ", speeds) + (he.State != "up" ? "; " + he.State : "") + "\n");
                    }
            Console.WriteLine(o.ToString());
        }

        private static double N(double? v) => v ?? 0;
    }
}
