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
                    for (double a = 0.5; a < 0.85; a += 0.02) 
                    {
                        double[] v = { cast.Speed * Math.Cos(a), cast.Speed * Math.Sin(a), 0 };
                        double x = 0;
                        for (double y = 1.5; y > 0; y += v[1] / 120, x += v[0] / 120) Ballistics.FlightStep(T.Ballistics, flies, v, 1.0 / 120);
                        longest = Math.Max(longest, x);
                    }
                    double k = Ballistics.DragRate(T.Ballistics, flies, cast.Speed), drop = 9.81 * Ballistics.FlatFallOf(k, 0, 60).Fall / (cast.Speed * cast.Speed);
                    o.Append("| ").Append(make ?? bow).Append(" | ").Append(F(pull, 0)).Append(" | ").Append(F(spec.DrawN.Value / 4.448, 0)).Append(" | ").Append(F(spec.DrawN.Value / pull, 2)).Append(" | ").Append(F(share, 2));
                    foreach (string cell in new[] { F(cast.Stored * share), F(cast.Efficiency, 2), F(cast.Joules), F(cast.Kg * 1000, 0), F(cast.Speed), F(cast.Kg * cast.Speed, 2), F(J(30)), F(J(60)), F(J(100)), F(J(200)), F(Speed(60)), F(drop, 2), F(longest, 0), F(time, 2), F(Effort.BowShotCost(T, spec, share), 4) })
                        o.Append(" | ").Append(cell);
                    o.Append(" |\n");
                }
            }
            BowCastResult heavy = Weapons.BowCast(T, SpecOf("manchuBow", null), 1, 0.14);
            o.Append("\nThe Manchu bow with a 140 g arrow, drawn full: ").Append(F(heavy.Joules)).Append(" J, ").Append(F(heavy.Speed)).Append(" m/s, ").Append(F(heavy.Kg * heavy.Speed, 2)).Append(" N s, at 60 m ").Append(F(At("manchuBow", 60, 0.14).Joules)).Append(" J\n");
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

        /// <summary>What the archers of the battles can pull, against the bows they carry.</summary>
        [Test]
        public void TheArchersOfTheBattles()
        {
            var o = new StringBuilder("| battle, bow | men | one arm N (least, mean, most) | bow lb | load (least, mean, most) |\n|---|---|---|---|---|\n");
            foreach (string battle in new[] { "agincourt", "tumu", "sarhu", "sekigahara", "mohi", "malta" })
            {
                CastSides cast = OrdersTool.Levels.BattleOf(battle).Cast(Rng.Seeded(3));
                var found = new SortedDictionary<string, List<(double Force, double Load, double Lb)>>(StringComparer.Ordinal);
                foreach (string side in new[] { "red", "blue" })
                    foreach (BodyInputs inputs in cast[side])
                    {
                        Fighter man = Man(inputs);
                        if (man.Weapon?.Spec.Bow != true) continue;
                        string key = battle + ", " + man.Weapon.Spec.Label;
                        if (!found.TryGetValue(key, out var list)) found[key] = list = new List<(double, double, double)>();
                        double lb = man.Weapon.Spec.DrawN.Value / 4.448;
                        list.Add((man.Weapon.Spec.DrawN.Value / man.Weapon.Handling.HoldLoad / T.Handling.BowPerArmN, man.Weapon.Handling.HoldLoad, lb));
                    }
                foreach (var each in found) o.Append("| ").Append(each.Key).Append(" | ").Append(each.Value.Count).Append(" | ").Append(F(each.Value.Min(x => x.Force), 0)).Append(", ").Append(F(each.Value.Average(x => x.Force), 0)).Append(", ").Append(F(each.Value.Max(x => x.Force), 0))
                    .Append(" | ").Append(F(each.Value[0].Lb, 0)).Append(" | ").Append(F(each.Value.Min(x => x.Load), 2)).Append(", ").Append(F(each.Value.Average(x => x.Load), 2)).Append(", ").Append(F(each.Value.Max(x => x.Load), 2)).Append(" |\n");
            }
            Write(o.ToString());
        }

        private static readonly (string Name, string Kind, double Design)[] Men =
        {
            ("knight c.1390 (knight/8)", "knight", 8), ("white harness c.1415 (knight/10)", "knight", 10), ("Gothic c.1480 (knight/0)", "knight", 0), ("footman", "footman", 0), ("mail (templar)", "templar", 0),
            ("Ming elite", "mingElite", 0), ("Ming regular", "mingBrigandine", 0), ("banner man", "bannerArmour", 0), ("bayara", "bayara", 0), ("tosei gusoku", "samuraiTosei", 0), ("ashigaru", "ashigaru", 0), ("Mongol guard", "kheshig", 0),
        };

        private static Fighter Wearing(string kind, double design) => Man(BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", design)))));

        private static GuardOver Met(Fighter man, string key, double along) =>
            Arms.ProtectionAt(T, man.Body.Gear, key, along, new StruckSide(T, man, key, Gaps.TrunkFrame(T, man).Forward));

        [Test]
        public void WhatEachPlaceAsksOfAPoint()
        {
            (string Name, string Key, double Along)[] places = { ("head", "head", 0.5), ("breast", "trunk", 0.6), ("belly", "trunk", 0.2), ("upper arm", "lUpperArm", 0.5), ("forearm", "lForearm", 0.5), ("thigh", "lThigh", 0.6), ("shank", "lShank", 0.5) };
            var o = new StringBuilder("| Joules a 10 mm point needs, square on | " + string.Join(" | ", places.Select(p => p.Name)) + " | armpit under |\n|" + string.Concat(Enumerable.Repeat("---|", places.Length + 2)) + "\n");
            foreach ((string name, string kind, double design) in Men)
            {
                Fighter man = Wearing(kind, design);
                o.Append("| ").Append(name);
                foreach (var place in places)
                {
                    GuardOver met = Met(man, place.Key, place.Along);
                    o.Append(" | ").Append((met.Pierce ?? 0) > 0 ? F(Weapons.PunctureOf(T, met.Pierce), 0) : "0").Append(met.Deflects == true ? " P" : "").Append(" b").Append(F(met.Blunt ?? 0, 2));
                }
                var hard = new WoundGuard { Blunt = 1, Cut = 1, Pierce = 1 };
                o.Append(" | ").Append(F(Weapons.PunctureOf(T, Gaps.GapUnder(T, man.Body.Gear, "armpit", hard).Pierce), 0)).Append(" |\n");
            }
            Write(o + "(P: bare plate that turns a slanting point; b: the share of a blunt blow kept out)\n");
            // Each bow against the breast and the forearm: how often through, by range and slope.
            var q = new StringBuilder("\n| through in 100 arrows that strike (dent or stop, glance the rest) | bow | 10 m, square | 30 m | 60 m | 100 m | 30 m at 30 deg | at 45 | at 60 | glance at 60 |\n|" + string.Concat(Enumerable.Repeat("---|", 10)) + "\n");
            foreach ((string name, string kind, double design) in Men)
                foreach (var place in places.Where(p => p.Name == "breast" || p.Name == "forearm"))
                {
                    Fighter man = Wearing(kind, design);
                    GuardOver met = Met(man, place.Key, place.Along);
                    if (!((met.Pierce ?? 0) > 0)) continue;
                    foreach ((string bow, string make, string _) in Bows)
                    {
                        WeaponSpec spec = SpecOf(bow, make);
                        BowCastResult cast = Weapons.BowCast(T, spec);
                        double k = Ballistics.DragRate(T.Ballistics, Ranged.ArrowFlight(new ShotMemo(), Ranged.ArrowProjectileOf(T, new ShotMemo(), spec)), cast.Speed);
                        double width = Weapons.CuttingWidth(T, spec.Cast.Points[0].Width, met.Cut).Value;
                        double Off(double m, double degrees, bool glance)
                        {
                            double cosine = Math.Cos(degrees * Math.PI / 180), j = cast.Joules * Math.Exp(-2 * k * m) * ArmourProof.Square(cosine);
                            int through = 0, glances = 0;
                            for (int a = 0; a < 20; a++) for (int b = 0; b < 20; b++)
                                if (met.Deflects == true && ArmourProof.Skids(cosine, man.Body.Gear.Metal == "hardenedSteel", (a + 0.5) / 20)) glances++;
                                else if (Weapons.PointThrough(T, j, met.Pierce, (b + 0.5) / 20, width) > 0) through++;
                            return (glance ? glances : through) / 4.0;
                        }
                        q.Append("| ").Append(name).Append(", ").Append(place.Name).Append(" | ").Append(make ?? bow);
                        foreach (double cell in new[] { Off(10, 0, false), Off(30, 0, false), Off(60, 0, false), Off(100, 0, false), Off(30, 30, false), Off(30, 45, false), Off(30, 60, false), Off(30, 60, true) }) q.Append(" | ").Append(F(cell, 0));
                        q.Append(" |\n");
                    }
                }
            Write(q.ToString());
        }

        [Test]
        public void ArrowsAtAManStandingBeforeThem()
        {
            var o = new StringBuilder("| 1500 arrows at the front of a man in guard, 30 m | bow | struck | glance | dent | stopped | through armour | through a gap | bare flesh | wounds in head / trunk / arms / legs | mean J into him, of those that wound |\n|" + string.Concat(Enumerable.Repeat("---|", 11)) + "\n");
            foreach ((string name, string kind, double design) in Men)
                foreach (string bow in new[] { "longbow", "manchuBow" })
                {
                    var entries = new List<WorldEntry> { new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["bannerBow"]), Corner = "red" },
                        new WorldEntry { Inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("style", "longsword"), ("outfit", BodyOutfit.JsLiteral(("kind", kind), ("design", design)))), Corner = "blue" } };
                    World world = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = 7, KitLevel = _ => 0 });
                    Fighter shooter = world.Fighters[0], man = world.Fighters[1];
                    WeaponSpec spec = SpecOf(bow, null);
                    BowCastResult cast = Weapons.BowCast(T, spec);
                    double k = Ballistics.DragRate(T.Ballistics, Ranged.ArrowFlight(new ShotMemo(), Ranged.ArrowProjectileOf(T, new ShotMemo(), spec)), cast.Speed), speed = cast.Speed * Math.Exp(-k * 30);
                    double energy = 0.5 * cast.Kg * speed * speed / T.Weapons.Arrow.Joules;
                    double[] hips = Hacs.Sim.Physics.Fighters.Point(man.X, P.Pelvis), from = Hacs.Sim.Physics.Fighters.Point(shooter.X, P.Pelvis);
                    double[] dir = V3.Normalize(new[] { hips[0] - from[0], 0, hips[2] - from[2] }), across = V3.Cross(dir, new double[] { 0, 1, 0 });
                    var rng = new Random(3);
                    var n = new SortedDictionary<string, int>();
                    void Add(string key) => n[key] = (n.TryGetValue(key, out int was) ? was : 0) + 1;
                    int struck = 0;
                    double into = 0;
                    for (int shot = 0; shot < 60000 && struck < 1500; shot++)
                    {
                        double y = rng.NextDouble() * 1.85, x = (rng.NextDouble() - 0.5) * 0.9;
                        double[] mark = V3.Add(new[] { hips[0], y, hips[2] }, V3.Scale(across, x)), start = V3.Sub(mark, V3.Scale(dir, 1.0));
                        PathHit hit = Ranged.FirstHit(world, shooter, start, V3.Add(mark, dir));
                        if (hit == null || hit.Fighter != man || hit.Target == "shield") continue;
                        struck++;
                        man.Gunshot = 0; man.Damage.Clear(); man.State = "up"; man.Bleed = 0;
                        world.Events.Clear(); world.PendingImpulses.Clear();
                        Ranged.ArrowHit(world, shooter, hit, dir, energy, cast.Kg * speed, spec.Cast.Points[0].Width);
                        SimEvent e = world.Events.First(x2 => x2.Kind == "arrow");
                        string effects = string.Join(";", e.Effects);
                        if (e.Bounced == true) Add("glance");
                        else if (effects.Contains("dents")) Add("dent");
                        else if (effects.Contains("stopped")) Add("stopped");
                        else
                        {
                            Add(effects.Contains("through a gap") ? "gap" : effects.Contains("through the armour") ? "armour" : "bare");
                            Add("in " + (e.Region == "limb" ? hit.Capsule.Key.Contains("Arm") || hit.Capsule.Key.Contains("arm") ? "arms" : "legs" : e.Region));
                            double lethal = e.Region == "head" ? T.Weapons.Arrow.Lethal.Head : e.Region == "torso" ? T.Weapons.Arrow.Lethal.Torso : T.Weapons.Arrow.Lethal.Limb;
                            into += e.Harm.Value / lethal * T.Weapons.Arrow.Joules;
                        }
                    }
                    string Share(string key) => F(100.0 * (n.TryGetValue(key, out int c) ? c : 0) / struck);
                    int wounds = (n.TryGetValue("gap", out int g) ? g : 0) + (n.TryGetValue("armour", out int ar) ? ar : 0) + (n.TryGetValue("bare", out int br) ? br : 0);
                    o.Append("| ").Append(name).Append(" | ").Append(bow).Append(" | ").Append(struck).Append(" | ").Append(Share("glance")).Append(" | ").Append(Share("dent")).Append(" | ").Append(Share("stopped")).Append(" | ").Append(Share("armour")).Append(" | ")
                        .Append(Share("gap")).Append(" | ").Append(Share("bare")).Append(" | ").Append(Share("in head")).Append(" / ").Append(Share("in torso")).Append(" / ").Append(Share("in arms")).Append(" / ").Append(Share("in legs")).Append(" | ").Append(F(into / Math.Max(1, wounds), 0)).Append(" |\n");
                }
            Write(o.ToString());
        }

        /// <summary>What a bow's arrow brings this far off, drawn full: its speed, its joules, its weight; another weight of arrow where given.</summary>
        internal static (double Speed, double Joules, double Kg) At(string bow, double metres, double? kg = null)
        {
            WeaponSpec spec = SpecOf(bow, null);
            BowCastResult cast = Weapons.BowCast(T, spec, 1, kg);
            double k = Ballistics.DragRate(T.Ballistics, Ranged.ArrowFlight(new ShotMemo(), Ranged.ArrowProjectileOf(T, new ShotMemo(), spec)), cast.Speed) * spec.Cast.ArrowKg / cast.Kg;
            double speed = cast.Speed * Math.Exp(-k * metres);
            return (speed, 0.5 * cast.Kg * speed * speed, cast.Kg);
        }

        /// <summary>
        /// Arrows at a man who is fighting: he and an opponent go at each other, and every tenth of a second arrows come at him from before him (within 30 degrees either side), coming down as they
        /// do at that range, at random over the whole of him. Where they strike, at what slope, and what comes of it, by place.
        /// </summary>
        [Test]
        public void ArrowsAtAManFighting()
        {
            (string Name, string Bow, double? Kg)[] bows = { ("longbow", "longbow", null), ("Manchu, 110 g", "manchuBow", null), ("Manchu, 140 g", "manchuBow", 0.14) };
            (string Name, string Kind, double Design)[] men = { Men[1], Men[2], Men[0], Men[5], Men[6], Men[9], Men[10] };
            string[] places = { "breast", "back and belly", "arm", "thigh", "shank", "head", "gap" };
            var slopes = new StringBuilder("| slope off square at which arrows meet him (share of strikes, %) | 0-15 | 15-30 | 30-45 | 45-60 | 60-75 | 75-90 | mean cosine |\n|---|---|---|---|---|---|---|---|\n");
            var o = new StringBuilder("| in 100 that strike there: scratch / hampers / puts him out (n) | bow | range | " + string.Join(" | ", places) + " | any wound |\n|" + string.Concat(Enumerable.Repeat("---|", places.Length + 4)) + "\n");
            foreach ((string name, string kind, double design) in men)
            {
                // place -> range, bow -> [struck, wounded]; and the slopes by place
                var counts = new Dictionary<string, int[]>();
                var angles = new Dictionary<string, int[]>();
                for (int seed = 1; seed <= 6; seed++)
                {
                    BodyInputs Fights(string k, double d) => BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["knight"]), ("style", "longsword"), ("outfit", BodyOutfit.JsLiteral(("kind", k), ("design", d))));
                    World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = Fights("knight", 0), Corner = "red" }, new WorldEntry { Inputs = Fights(kind, design), Corner = "blue" } }, new WorldOptions { Seed = (uint)seed, KitLevel = _ => 0 });
                    Fighter shooter = world.Fighters[0], man = world.Fighters[1];
                    var rng = new Random(seed);
                    for (int step = 0; step < 1200 && man.State == "up"; step++)
                    {
                        Engine.Sim.Step(world, 1.0 / 120);
                        if (step % 12 != 0 || step < 120 || man.State != "up") continue;
                        double[] hips = Hacs.Sim.Physics.Fighters.Point(man.X, P.Pelvis);
                        foreach (double range in new[] { 20.0, 60, 120 })
                            for (int b = 0; b < bows.Length; b++)
                                for (int shot = 0; shot < 12; shot++)
                                {
                                    (double speed, double joules, double kg) = At(bows[b].Bow, range, bows[b].Kg);
                                    // (Down at about the angle it went up at.)
                                    double fall = 0.5 * Math.Asin(Math.Min(1, 9.81 * range / (speed * speed))), turn = man.Yaw + (rng.NextDouble() - 0.5) * Math.PI / 3;
                                    double[] dir = global::Hacs.Sim.Yaw.Rotate(new[] { -Math.Cos(fall), -Math.Sin(fall), 0 }, turn), across = V3.Normalize(V3.Cross(dir, new double[] { 0, 1, 0 }));
                                    double[] mark = V3.Add(new[] { hips[0], rng.NextDouble() * 1.9, hips[2] }, V3.Scale(across, (rng.NextDouble() - 0.5) * 0.9));
                                    PathHit hit = Ranged.FirstHit(world, shooter, V3.Sub(mark, dir), V3.Add(mark, dir));
                                    if (hit == null || hit.Fighter != man || hit.Target == "shield") continue;
                                    // (He is shot at without being hurt: what the arrow did is read off the event, and he is as he was.)
                                    double? bleed = man.Bleed, gunshot = man.Gunshot;
                                    var damage = new OrderedMap<string, double>(true);
                                    foreach (var part in man.Damage) damage[part.Key] = part.Value;
                                    bool held = man.Weapon != null && man.Weapon.Held;
                                    string state = man.State;
                                    var impulses = world.PendingImpulses.Count;
                                    int events = world.Events.Count;
                                    double noted = man.UnderFireAt ?? double.NaN;
                                    Ranged.ArrowHit(world, shooter, hit, dir, joules / T.Weapons.Arrow.Joules, kg * speed, SpecOf(bows[b].Bow, null).Cast.Points[0].Width);
                                    SimEvent e = world.Events.Skip(events).First(x => x.Kind == "arrow");
                                    world.Events.RemoveRange(events, world.Events.Count - events);
                                    world.PendingImpulses.RemoveRange(impulses, world.PendingImpulses.Count - impulses);
                                    man.Bleed = bleed; man.Gunshot = gunshot; man.Damage = damage; man.State = state;
                                    if (held && man.Weapon != null) man.Weapon.Held = true;
                                    string key = hit.Capsule.Key;
                                    double[][] ends = Capsules.CapsuleEnds(man, hit.Capsule);
                                    double[] axis = V3.Sub(ends[1], ends[0]);
                                    double along = Math.Max(0, Math.Min(1, V3.Dot(V3.Sub(hit.Point, ends[0]), axis) / Math.Max(1e-9, V3.Dot(axis, axis))));
                                    double[] normal = V3.Normalize(V3.Sub(hit.Point, V3.Add(ends[0], V3.Scale(axis, along))));
                                    bool gap = e.Effects.Exists(f => f.Contains("through a gap"));
                                    bool ahead = V3.Dot(normal, Gaps.TrunkFrame(T, man).Forward) > 0.26 && along > 0.3 && along < 0.92;
                                    string place = gap || hit.Throat ? "gap" : key == "head" ? "head" : key == "trunk" ? ahead ? "breast" : "back and belly" : key.EndsWith("Arm") || key.EndsWith("arm") ? "arm" : key.EndsWith("Thigh") ? "thigh" : "shank";
                                    double cosine = -V3.Dot(dir, Contacts.ArmourNormal(T, man, key, along, normal, axis));
                                    void Count(Dictionary<string, int[]> into, string at, int slot, int size) { if (!into.TryGetValue(at, out int[] row)) into[at] = row = new int[size]; row[slot]++; }
                                    if (b == 0 && range == 20) { Count(angles, place, Math.Min(5, (int)(Math.Acos(Math.Max(0, Math.Min(1, cosine))) * 180 / Math.PI / 15)), 6); Count(angles, "all", Math.Min(5, (int)(Math.Acos(Math.Max(0, Math.Min(1, cosine))) * 180 / Math.PI / 15)), 6); }
                                    foreach (string at in new[] { place, "all" })
                                    {
                                        Count(counts, at + range + "/" + b, 0, 4);
                                        // (What got into him, J: under 15, some 5 cm of flesh at most, a scratch; over it a wound that hampers; one that opens a great vessel or is by itself
                                        // enough to drop him puts him out. The 15 is an estimate; the rest is the engine's own.)
                                        if (!(e.Harm > 0)) continue;
                                        double lethal = e.Region == "head" ? T.Weapons.Arrow.Lethal.Head : e.Region == "torso" ? T.Weapons.Arrow.Lethal.Torso : T.Weapons.Arrow.Lethal.Limb;
                                        double into = e.Harm.Value / lethal * T.Weapons.Arrow.Joules;
                                        bool vessel = e.Effects.Exists(f => f.Contains("vessels") || f.Contains("artery"));
                                        Count(counts, at + range + "/" + b, vessel || e.Harm >= 1 ? 3 : into >= 15 ? 2 : 1, 4);
                                    }
                                }
                    }
                }
                foreach (string place in places.Concat(new[] { "all" }))
                {
                    if (!angles.TryGetValue(place, out int[] row)) continue;
                    double all = row.Sum(), mean = 0;
                    for (int i = 0; i < 6; i++) mean += row[i] * Math.Cos((i * 15 + 7.5) * Math.PI / 180) / all;
                    slopes.Append("| ").Append(name).Append(", ").Append(place).Append(" (").Append(F(all, 0)).Append(") | ").Append(string.Join(" | ", row.Select(x => F(100 * x / all, 0)))).Append(" | ").Append(F(mean, 2)).Append(" |\n");
                }
                for (int b = 0; b < bows.Length; b++)
                    foreach (double range in new[] { 20.0, 60, 120 })
                    {
                        string Cell(string place) => counts.TryGetValue(place + range + "/" + b, out int[] row) ? F(100.0 * row[1] / row[0], 0) + "/" + F(100.0 * row[2] / row[0], 0) + "/" + F(100.0 * row[3] / row[0], 0) + " (" + row[0] + ")" : "-";
                        o.Append("| ").Append(name).Append(" | ").Append(bows[b].Name).Append(" | ").Append(F(range, 0)).Append(" | ").Append(string.Join(" | ", places.Select(Cell))).Append(" | ").Append(Cell("all")).Append(" |\n");
                    }
            }
            Write(slopes + "\n" + o);
        }
    }
}
