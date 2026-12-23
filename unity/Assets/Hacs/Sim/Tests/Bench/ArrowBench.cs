using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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
    /// <summary>The bows and what their arrows do to each armour, place, angle and range: tables, never checks. Run by name; HACS_BENCH_OUT, the file they are added to.</summary>
    [Explicit("a measurement: run by name")]
    public class ArrowBench
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        internal static readonly (string Bow, string Make, string Preset)[] Bows =
        {
            ("compositeBow", "ottomans", "azap"), ("compositeBow", null, "steppeBow"), ("yumi", null, null), ("chineseBow", null, "mingBow"), ("longbow", null, "longbow"), ("manchuBow", null, "bannerBow"),
        };

        private static string F(double x, int digits = 1) => x.ToString("F" + digits, CultureInfo.InvariantCulture);

        internal static WeaponSpec SpecOf(string bow, string make)
        {
            WeaponSpec spec = T.Weapons.Weapons[bow];
            return make == null ? spec : WeaponSpec.JsSpread(spec, spec.Makes[make]);
        }

        private static Fighter Man(BodyInputs inputs) => Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(inputs), Corner = "red" },
            new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["knight"]), Corner = "blue" } }, new WorldOptions { Seed = 1, KitLevel = _ => 0 }).Fighters[0];

        internal static void Write(string text)
        {
            TestContext.Out.WriteLine(text);
            string path = Environment.GetEnvironmentVariable("HACS_BENCH_OUT");
            if (!string.IsNullOrEmpty(path)) File.AppendAllText(path, text + "\n");
        }

        [Test]
        public void TheSixBows()
        {
            var o = new StringBuilder("| Bow | man pulls | draw lb | load | drawn | stored J | kept | J | arrow g | m/s | N s | J 30 | J 60 | J 100 | J 200 | m/s 60 | flat drop 60 m | longest cast m | draw time | shot costs |\n|" + string.Concat(Enumerable.Repeat("---|", 20)) + "\n");
            foreach (bool same in new[] { true, false })
            {
                o.Append(same ? "| **the same man (pulls 580 N)** |\n" : "| **its own typical man** |\n");
                foreach ((string bow, string make, string preset) in Bows)
                {
                    WeaponSpec spec = SpecOf(bow, make);
                    double pull = 580, time = spec.DrawN.Value / (580 * T.Handling.DrawEase);
                    if (!same)
                    {
                        BodyInputs inputs = preset != null ? T.Body.Presets[preset] : BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["samurai"]), ("style", "yumi"));
                        Handling handling = HandlingFns.HandlingOf(T.Handling, Man(inputs).Body, HandlingSpec.Of(spec));
                        pull = spec.DrawN.Value / handling.HoldLoad;
                        time = handling.DrawTime;
                    }
                    double share = HandlingFns.DrawEnergyAt(spec.Cast.Fullness, pull / spec.DrawN.Value);
                    BowCastResult cast = Weapons.BowCast(T, spec, share);
                    var flies = Ranged.ArrowFlight(new ShotMemo(), Ranged.ArrowProjectileOf(T, new ShotMemo(), spec));
                    double Speed(double m) => cast.Speed * Math.Exp(-Ballistics.DragRate(T.Ballistics, flies, cast.Speed) * m);
                    double J(double m) => 0.5 * cast.Kg * Speed(m) * Speed(m);
                    double longest = 0;
                    for (double a = 0.5; a < 0.85; a += 0.02) longest = Math.Max(longest, Ballistics.TraceFlight(T.Ballistics, flies, new[] { 0, 1.5, 0 }, new[] { cast.Speed * Math.Cos(a), cast.Speed * Math.Sin(a), 0 }).Last().To[0]);
                    double k = Ballistics.DragRate(T.Ballistics, flies, cast.Speed), drop = 9.81 * Ballistics.FlatFallOf(k, 0, 60).Fall / (cast.Speed * cast.Speed);
                    o.Append("| ").Append(make ?? bow).Append(" | ").Append(F(pull, 0)).Append(" | ").Append(F(spec.DrawN.Value / 4.448, 0)).Append(" | ").Append(F(spec.DrawN.Value / pull, 2)).Append(" | ").Append(F(share, 2));
                    foreach (string cell in new[] { F(cast.Stored * share), F(cast.Efficiency, 2), F(cast.Joules), F(cast.Kg * 1000, 0), F(cast.Speed), F(cast.Kg * cast.Speed, 2), F(J(30)), F(J(60)), F(J(100)), F(J(200)), F(Speed(60)), F(drop, 2), F(longest, 0), F(time, 2), F(Effort.BowShotCost(T, spec, share), 4) })
                        o.Append(" | ").Append(cell);
                    o.Append(" |\n");
                }
            }
            // The tests the wooden and the horn bows are held to: what each gives the arrow tested.
            o.Append("\n| Test | measured m/s | here |\n|---|---|---|\n");
            void Against(string name, string bow, string make, double lb, double draw, double grams, double measured)
            {
                WeaponSpec spec = SpecOf(bow, make);
                double newtons = lb * 4.448, stroke = draw - spec.Cast.Brace;
                double stored = spec.Cast.Fullness * newtons * stroke, kg = grams / 1000, j = stored * spec.Cast.Kept * kg / (kg + spec.Cast.VirtualKg);
                o.Append("| ").Append(name).Append(" | ").Append(F(measured)).Append(" | ").Append(F(Math.Sqrt(2 * j / kg))).Append(" |\n");
            }
            Against("Great Warbow, 150 lb, 57.8 g", "longbow", null, 150, 0.762, 57.8, 62.25);
            Against("Great Warbow, 144 lb, 102 g", "longbow", null, 144, 0.762, 102, 47.2);
            Against("Tod 2019, 160 lb, 80 g (123 J at 10 m)", "longbow", null, 160, 0.762, 80, 55.5);
            Against("Karpowicz 136 lb at 29.9 in, 47.5 g", "compositeBow", "ottomans", 136, 0.759, 47.5, 74.7);
            Against("Karpowicz 136 lb at 29.9 in, 100.3 g", "compositeBow", "ottomans", 136, 0.759, 100.3, 55);
            Against("Karpowicz 72 lb at 28 in, 47.9 g", "compositeBow", "ottomans", 72.1, 0.711, 47.9, 56.4);
            Write(o.ToString());
        }
    }
}
