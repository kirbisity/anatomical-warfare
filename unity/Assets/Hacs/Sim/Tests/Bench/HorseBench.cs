using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Bench
{
    /// <summary>One horse alone against the mud, the arrows and the stakes: tables, never checks. Run by name; HACS_BENCH_OUT, the file they are added to.</summary>
    [Explicit("a measurement: run by name")]
    public class HorseBench
    {
        private static readonly Tables T = Tables.Load(name => SimFiles.Read("Data", name));

        private static string F(double x, int digits = 1) => x.ToString("F" + digits, CultureInfo.InvariantCulture);

        /// <summary>Mud `firm` m deep to the pan, the reference man sinking `depth`; no mud for 0.</summary>
        internal static Works Ground(double depth, double firm, double viscosity = 2, bool stakes = false)
        {
            var works = new Works();
            if (depth > 0) works.Soft = new List<Soft> { new Soft { X = new double[] { -300, 300 }, Z = new double[] { -60, 60 }, Depth = depth, Firm = firm, Viscosity = viscosity, Footing = 0.7, Surface = "mud", Edge = 0.1, Water = 0 } };
            if (stakes) works.Stakes = new List<Stake> { new Stake { From = new double[] { 0, -10 }, To = new double[] { 0, 10 }, Rows = 2, Every = 0.95, RowGap = 0.9, Toward = -1, Height = 1.05, Reach = 0.95, Stagger = 0.5 } };
            return works;
        }

        /// <summary>A knight (or another preset) on his horse at (x, z), its armour by name, its head along +x.</summary>
        internal static World Mounted(Works works, double x, double z, string barding = "chanfron", string preset = "knight", string breed = null)
        {
            BodyInputs rider = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets[preset]), ("mounted", true));
            rider.Outfit = BodyOutfit.JsWith(rider.Outfit, ("barding", barding));
            if (breed != null) rider.Outfit = BodyOutfit.JsWith(rider.Outfit, ("horse", breed));
            World world = Engine.Sim.CreateWorld(T, new List<WorldEntry> { new WorldEntry { Inputs = rider, Corner = "red" }, new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["longbow"]), Corner = "blue" } },
                new WorldOptions { Seed = 1, KitLevel = _ => 0, Arena = new Arena { HalfX = 320, HalfZ = 70, Works = works } });
            Physics.Mounted.PlaceMounted(world, world.Fighters[0], x, z, 0);
            Engine.Sim.PlaceFighter(world.Fighters[1], -310, 65);
            return world;
        }

        internal static void Ride(World world, double seconds, double speed, Action<World> each = null)
        {
            for (int i = 0; i < seconds * 60; i++)
                Engine.Sim.Advance(world, 1.0 / 60, (w, dt) =>
                {
                    Horse horse = w.Horses[0];
                    if (horse.Rider != null) { horse.Goal = new Goal { Heading = 0, Speed = Math.Min(speed, horse.Paces.Gallop) }; horse.GoalAt = w.Time; }
                    each?.Invoke(w);
                });
        }

        /// <summary>The horse's own steps and nothing else of the world: ridden flat out along +x.</summary>
        private static void Alone(World w, double seconds, Action<World> each)
        {
            Horse horse = w.Horses[0];
            for (int i = 0; i < seconds * 60; i++)
            {
                horse.Goal = new Goal { Heading = 0, Speed = horse.Paces.Gallop };
                each(w);
                for (int k = 0; k < 4; k++) Physics.Mounted.StepHorse(w, horse, 1.0 / 240);
                Physics.Mounted.HorseTimers(w, horse, 1.0 / 60);
                w.Time += 1.0 / 60;
            }
        }

        [Test]
        public void OneHorseInTheMud()
        {
            var o = new StringBuilder("| ground (reference man / pan, m) | horse | sunk m | breath's pace | legs' pace | m/s kept, 0-20 s | 40-60 s | tire at 60 s | speed lost in stumbles m/s | falls of 24 | bolted: falls of 24 |\n|" + string.Concat(Enumerable.Repeat("---|", 11)) + "\n");
            foreach ((double depth, double firm) in new[] { (0.0, 0.0), (0.05, 0.1), (0.13, 0.2), (0.18, 0.25), (0.26, 0.35), (0.26, 0.5) }) // js-for-of
                foreach ((string breed, string preset, string barding) in new[] { ("destrier", "knight", "chanfron"), ("destrier", "knight", "plate"), ("steppe", "steppeBow", "bare") }) // js-for-of
                {
                    double sunk = 0, early = 0, late = 0, tire = 0, lost = 0, breath = 0, legs = 0; int falls = 0, wild = 0, stayed = 0;
                    for (int run = 0; run < 48; run++)
                    {
                        bool bolted = run >= 24;
                        World w = Mounted(Ground(depth, firm), -290, (run % 24) * 1.7 - 20, barding, preset, breed);
                        Horse horse = w.Horses[0];
                        if (bolted) { horse.Fright = 9; horse.FledFrom = 0; horse.BoltUntil = 1000; }
                        double was = 0, at20 = double.NaN, at40 = double.NaN;
                        Alone(w, 60, x =>
                        {
                            if (horse.Speed < was - 0.1 && horse.State == "up") lost += bolted ? 0 : was - horse.Speed;
                            was = horse.Speed;
                            if (double.IsNaN(at20) && x.Time >= 20) at20 = horse.At[0];
                            if (double.IsNaN(at40) && x.Time >= 40) at40 = horse.At[0];
                        });
                        bool fell = horse.State != "up";
                        if (bolted) { wild += fell ? 1 : 0; continue; }
                        HorseMired mired = FieldWorks.HorseMire(w, horse);
                        sunk += mired.Sunk / 24; breath += mired.Pace * horse.Paces.Gallop / 24; legs += mired.Legs * horse.Paces.Gallop / 24;
                        falls += fell ? 1 : 0;
                        if (fell) continue;
                        stayed++; early += (at20 + 290) / 20; late += (horse.At[0] - at40) / 20; tire += horse.Tire;
                    }
                    o.Append("| ").Append(F(depth, 2)).Append(" / ").Append(F(firm, 2)).Append(" | ").Append(breed).Append(", ").Append(barding);
                    foreach (string cell in new[] { F(sunk, 2), F(breath), F(legs), F(early / stayed), F(late / stayed), F(tire / stayed, 2), F(lost / 24, 2), falls.ToString(), wild.ToString() }) o.Append(" | ").Append(cell);
                    o.Append(" |\n");
                }
            ArrowBench.Write(o.ToString());
        }

        /// <summary>Horses of one side in a file or a rank at a gallop, one of them hurt (from ahead, from the side) or none: how many collide, how fast, how many go down.</summary>
        [Test]
        public void ABoltingHorseAmongOthers()
        {
            var o = new StringBuilder("| horses | hurt | runs | collisions over 2 m/s | hardest m/s | horses down | by the bolter |\n|---|---|---|---|---|---|---|\n");
            foreach ((string name, int count, double back, double aside) in new[] { ("a pair, one 6 m behind", 2, 6.0, 0.0), ("a pair abreast, 2.5 m", 2, 0, 2.5), ("a file of five, 6 m", 5, 6, 0), ("a rank of five, 2.5 m", 5, 0, 2.5), ("two ranks of four, 3 m by 8 m", 8, 8, 3) }) // js-for-of
                foreach (string hurt in new[] { "none", "from ahead", "from the side" }) // js-for-of
                {
                    int hits = 0, down = 0, by = 0; double most = 0;
                    const int Runs = 6;
                    for (int run = 0; run < Runs; run++)
                    {
                        var entries = new List<WorldEntry>();
                        for (int i = 0; i < count; i++) entries.Add(new WorldEntry { Inputs = BodyInputs.JsWith(BodyInputsClone.Of(T.Body.Presets["steppeBow"]), ("mounted", true)), Corner = "red" });
                        entries.Add(new WorldEntry { Inputs = BodyInputsClone.Of(T.Body.Presets["longbow"]), Corner = "blue" });
                        World w = Engine.Sim.CreateWorld(T, entries, new WorldOptions { Seed = (uint)(run + 1), KitLevel = _ => 0, Arena = new Arena { HalfX = 320, HalfZ = 90 } });
                        for (int i = 0; i < count; i++)
                        {
                            int row = count == 8 ? i / 4 : back > 0 ? i : 0, place = count == 8 ? i % 4 : aside > 0 ? i : 0;
                            Physics.Mounted.PlaceMounted(w, w.Fighters[i], -200 - row * back, place * aside + 0.05 * run, 0);
                        }
                        Engine.Sim.PlaceFighter(w.Fighters[count], -310, 85);
                        int bolter = count == 8 ? 1 : count / 2 - (count == 2 ? 1 : 0), read = 0;
                        bool done = false;
                        for (int i = 0; i < 14 * 60; i++)
                            Engine.Sim.Advance(w, 1.0 / 60, (x, dt) =>
                            {
                                foreach (Horse horse in x.Horses) // js-for-of
                                    if (horse.Rider != null) { horse.Goal = new Goal { Heading = 0, Speed = horse.Paces.Gallop }; horse.GoalAt = x.Time; }
                                if (!done && x.Time > 5 && hurt != "none")
                                {
                                    done = true;
                                    double[] dir = hurt == "from ahead" ? new double[] { -1, 0, 0.05 } : new double[] { 0, 0, 1 };
                                    for (int n = 0; n < 3; n++) Physics.Mounted.Hurt(x, x.Horses[bolter], 1.2, dir[0], dir[2]);
                                }
                                for (; read < x.Events.Count; read++)
                                {
                                    SimEvent e = x.Events[read];
                                    if (e.Kind == "horseCrash" && e.Speed > 2) { hits++; most = Math.Max(most, e.Speed ?? 0); }
                                    if (e.Kind == "horseDown") { down++; if (e.Horse == x.Horses[bolter].Id) by++; }
                                }
                            });
                    }
                    o.Append("| ").Append(name).Append(" | ").Append(hurt).Append(" | ").Append(Runs).Append(" | ").Append(hits / 2).Append(" | ").Append(F(most)).Append(" | ").Append(down).Append(" | ").Append(by).Append(" |\n");
                }
            ArrowBench.Write(o.ToString());
        }

        /// <summary>Each people's rider in his saddle: where he sits, how his leg hangs, and how low his hand comes down beside the horse.</summary>
        [Test]
        public void TheSeats()
        {
            var o = new StringBuilder("| rider, pace | withers m | hips m | knee deg | foot m | foot before hip m | head m | shoulder m |\n|---|---|---|---|---|---|---|---|\n");
            foreach (string preset in new[] { "knight", "steppeBow", "mingBow", "bannerBow", "azap", "samurai" }) // js-for-of
                foreach (double pace in new[] { 0.0, 20 }) // js-for-of
                {
                    World w = Mounted(null, -150, 0, "bare", preset);
                    Ride(w, 8, pace);
                    Fighter man = w.Fighters[0];
                    if (man.Mount == null) { o.Append("| ").Append(preset).Append(" | off his horse |\n"); continue; }
                    double[] hip = Fighters.Point(man.X, P.LHip), knee = Fighters.Point(man.X, P.LKnee), foot = Fighters.Point(man.X, P.LFoot);
                    double bend = Math.Acos(V3.Dot(V3.Normalize(V3.Sub(hip, knee)), V3.Normalize(V3.Sub(foot, knee)))) * 180 / Math.PI;
                    o.Append("| ").Append(preset).Append(pace > 0 ? ", gallop" : ", standing");
                    foreach (string cell in new[] { F(man.Mount.Withers, 2), F(hip[1], 2), F(bend, 0), F(foot[1], 2), F(foot[0] - hip[0], 2), F(Fighters.Point(man.X, P.Head)[1], 2), F(Fighters.Point(man.X, P.RShoulder)[1], 2) }) o.Append(" | ").Append(cell);
                    o.Append(" |\n");
                }
            ArrowBench.Write(o.ToString());
        }

        /// <summary>A horse brought down, standing and at a gallop: how far it has fallen and rolled, and where its barrel is, till it lies and after.</summary>
        [Test]
        public void AHorseFalls()
        {
            var o = new StringBuilder("| from | s after | state | Fall | Roll deg | barrel's middle m | withers' height m | speed |\n|---|---|---|---|---|---|---|---|\n");
            foreach (double pace in new[] { 0.0, 20 }) // js-for-of
            {
                World w = Mounted(null, -200, 0, "bare");
                Ride(w, 6, pace);
                Horse horse = w.Horses[0];
                Physics.Mounted.BringDown(w, horse, "bled out");
                double began = w.Time;
                foreach (double after in new[] { 0.0, 0.25, 0.45, 0.65, 0.8, 0.95, 2, 12 }) // js-for-of
                {
                    if (w.Time < began + after - 1e-6) Engine.Sim.Advance(w, began + after - w.Time);
                    Capsule barrel = horse.Capsules.Find(c => c.Key == "body");
                    o.Append("| ").Append(pace > 0 ? "gallop" : "standing").Append(" | ").Append(F(after, 2)).Append(" | ").Append(horse.State);
                    foreach (string cell in new[] { F(horse.Fall, 2), F(horse.Roll * 180 / Math.PI, 0), F((barrel.A[1] + barrel.B[1]) / 2, 2), F(Physics.Mounted.HorsePoint(horse, new[] { 0.3 * horse.Withers, horse.Withers, 0 })[1], 2), F(horse.Speed) }) o.Append(" | ").Append(cell);
                    o.Append(" |\n");
                }
            }
            ArrowBench.Write(o.ToString());
        }

        [Test]
        public void ArrowsInOneHorse()
        {
            var o = new StringBuilder("| horse, from | bow, m, head | J | hit | kept out % | heart or great vessel % | one lung % | both % | gut % | lamed % | down within 30 s % | 2 min % | 10 min % |\n|" + string.Concat(Enumerable.Repeat("---|", 13)) + "\n");
            foreach (string barding in new[] { "bare", "chanfron", "peytral", "mingFront", "plate" }) // js-for-of
                foreach (bool side in new[] { false, true })
                    foreach (string bow in new[] { "longbow", "manchuBow" }) // js-for-of
                        foreach (double range in new[] { 60.0 }) // js-for-of
                            foreach (int head in new[] { 0, 1 }) // js-for-of
                            {
                                (_, double joules, _) = ArrowBench.At(bow, range);
                                double width = ArrowBench.SpecOf(bow, null).Cast.Points[head].Width;
                                int hits = 0, kept = 0, heart = 0, one = 0, both = 0, gut = 0, lame = 0, d30 = 0, d120 = 0, d600 = 0;
                                World w = Mounted(null, 0, 0, barding);
                                Horse horse = w.Horses[0];
                                for (double y = 0.1; y < 1.9; y += 0.11)
                                    for (double across = -1.4; across < 1.4; across += 0.11)
                                    {
                                        double[] dir = V3.Normalize(side ? new[] { 0, -0.15, 1.0 } : new[] { -1.0, -0.15, 0 });
                                        double[] mark = { side ? across : 0, y, side ? 0 : across };
                                        HorseHit hit = Ranged.HorseOnPath(w, null, V3.Sub(mark, V3.Scale(dir, 4)), V3.Add(mark, V3.Scale(dir, 4)));
                                        if (hit == null) continue;
                                        hits++;
                                        horse.State = "up"; horse.Bleed = 0; horse.BloodLost = 0; horse.Lungs = null; horse.Lame = null; horse.Trauma = 0; horse.Shock = 0; horse.Fright = null; horse.BoltUntil = null; horse.Speed = 0; horse.Shove = new double[] { 0, 0 };
                                        int events = w.Events.Count;
                                        Ranged.MissileInHorse(w, null, hit, dir, joules, true, 0, width);
                                        SimEvent e = w.Events.Skip(events).First(x => x.Kind == "horseHit");
                                        bool Has(string what) => e.Effects.Exists(f => f.Contains(what));
                                        if (!Has("stabbed") && !Has("run through")) kept++;
                                        if (Has("heart") || Has("vessel")) heart++;
                                        if (Has("a lung")) one++;
                                        if (Has("both")) both++;
                                        if (Has("gut")) gut++;
                                        if (Has("lamed")) lame++;
                                        double bleed = horse.Bleed, lost = 0, down = horse.State == "up" ? double.PositiveInfinity : 0;
                                        for (double t = 0; t < 600 && double.IsInfinity(down); t += 0.5) { lost += bleed * 0.5; bleed *= Math.Exp(-0.5 / T.Weapons.Blades.ClotSeconds); if (lost >= Collapse) down = t; }
                                        if (down <= 30) d30++;
                                        if (down <= 120) d120++;
                                        if (down <= 600) d600++;
                                    }
                                string P(int n) => F(100.0 * n / hits, 0);
                                o.Append("| ").Append(barding).Append(side ? ", side" : ", front").Append(" | ").Append(bow).Append(' ').Append(F(range, 0)).Append(head == 0 ? " narrow" : " broad");
                                foreach (string cell in new[] { F(joules, 0), hits.ToString(), P(kept), P(heart), P(one), P(both), P(gut), P(lame), P(d30), P(d120), P(d600) }) o.Append(" | ").Append(cell);
                                o.Append(" |\n");
                            }
            ArrowBench.Write(o.ToString());
        }

        private static readonly double Collapse = T.Weapons.Blades.CollapseAt * T.Body.Body.Toughness;

        [Test]
        public void ArrowsToBoltAHorse()
        {
            var o = new StringBuilder("| barding | arrows a second at its front | seconds to bolt (mean of 12) | arrows in or on it | rider thrown of 12 | down in 30 s of 12 |\n|---|---|---|---|---|---|\n");
            foreach (string barding in new[] { "bare", "chanfron", "peytral", "plate" }) // js-for-of
                foreach (double rate in new[] { 0.5, 1, 3 }) // js-for-of
                {
                    double bolts = 0, struck = 0; int bolted = 0, thrown = 0, down = 0;
                    for (int run = 0; run < 12; run++)
                    {
                        World w = Mounted(Ground(0.26, 0.5), -100, 0, barding);
                        Horse horse = w.Horses[0];
                        Rng random = Rng.Seeded(run + 5);
                        (_, double joules, _) = ArrowBench.At("longbow", 60);
                        double width = ArrowBench.SpecOf("longbow", null).Cast.Points[barding == "plate" ? 0 : 1].Width, next = 0, first = double.NaN; int hits = 0;
                        Ride(w, 30, 20, x =>
                        {
                            if (double.IsNaN(first) && Physics.Mounted.Bolting(x, horse)) first = x.Time;
                            if (horse.State != "up" || !double.IsNaN(first) || x.Time < next) return;
                            next += 1 / rate;
                            for (int look = 0; look < 40; look++)
                            {
                                double[] dir = V3.Normalize(new[] { -1.0, -0.12, 0.2 * (random.Next() - 0.5) });
                                double[] mark = { horse.At[0], 0.4 + 1.3 * random.Next(), horse.At[1] + random.Next() - 0.5 };
                                HorseHit hit = Ranged.HorseOnPath(x, null, V3.Sub(mark, V3.Scale(dir, 4)), V3.Add(mark, V3.Scale(dir, 4)));
                                if (hit == null) continue;
                                hits++;
                                Ranged.MissileInHorse(x, null, hit, dir, joules, true, 0, width);
                                break;
                            }
                        });
                        struck += hits;
                        if (!double.IsNaN(first)) { bolted++; bolts += first; }
                        if (w.Fighters[0].Mount == null && horse.State == "up") thrown++;
                        if (horse.State != "up") down++;
                    }
                    o.Append("| ").Append(barding).Append(" | ").Append(F(rate)).Append(" | ").Append(bolted == 0 ? "-" : F(bolts / bolted) + " (" + bolted + " of 12)").Append(" | ").Append(F(struck / 12)).Append(" | ").Append(thrown).Append(" | ").Append(down).Append(" |\n");
                }
            ArrowBench.Write(o.ToString());
        }

        [Test]
        public void StakesBeforeOneHorse()
        {
            var o = new StringBuilder("| ground at the stakes | seen? | wanted m/s | reached m/s | stopped short | met a stake | stakes over | J at the point (mean) | heart or vessel | lung | down in a minute after | thrown | (of 12) |\n|" + string.Concat(Enumerable.Repeat("---|", 13)) + "\n");
            foreach ((string name, double depth, double firm) in new[] { ("firm", 0.0, 0.0), ("plough 0.2 m on its pan", 0.13, 0.2), ("0.5 m of mud", 0.26, 0.5) }) // js-for-of
                foreach (bool seen in new[] { true, false })
                    foreach (double speed in new[] { 3.0, 6, 11 }) // js-for-of
                    {
                        int stopped = 0, met = 0, over = 0, heart = 0, lung = 0, down = 0, thrown = 0; double joules = 0, reached = 0; int points = 0;
                        for (int run = 0; run < 12; run++)
                        {
                            // (The mud at the stakes alone, so the pace is the horse's own up to them. Unseen: a horse ridden at them close behind another, or in the dark: set down 1 m off them at its pace.)
                            Works works = Ground(depth, firm, 2, true);
                            if (works.Soft != null) works.Soft[0].X = new double[] { -2.5, 300 };
                            World w = Mounted(works, seen ? -60 : -3.2, run * 0.17 - 1, "chanfron");
                            Horse horse = w.Horses[0];
                            if (!seen) { horse.Speed = speed; horse.Fright = 9; horse.FledFrom = 0; horse.BoltUntil = 5; }
                            int read = 0; bool struck = false; double fastest = 0;
                            Ride(w, seen ? 25 : 8, speed, x =>
                            {
                                if (horse.At[0] < 0) fastest = Math.Max(fastest, horse.Speed);
                                for (; read < x.Events.Count; read++)
                                {
                                    SimEvent e = x.Events[read];
                                    if (e.Kind != "horseHit") continue;
                                    struck = true; points++; joules += e.Energy ?? 0;
                                    if (e.Effects.Contains("the stake goes over")) over++;
                                    if (e.Effects.Exists(f => f.Contains("heart") || f.Contains("vessel"))) heart++;
                                    if (e.Effects.Exists(f => f.Contains("lung"))) lung++;
                                }
                            });
                            for (int i = 0; i < 60 * 60 && horse.State == "up"; i++) Physics.Mounted.HorseTimers(w, horse, 1.0 / 60);
                            reached += fastest / 12;
                            if (struck) met++; else if (horse.At[0] < 0.5) stopped++;
                            if (horse.State != "up") down++;
                            if (w.Fighters[0].Mount == null && horse.State == "up") thrown++;
                        }
                        o.Append("| ").Append(name).Append(" | ").Append(seen ? "yes" : "no");
                        foreach (string cell in new[] { F(speed, 0), F(reached), stopped.ToString(), met.ToString(), over.ToString(), F(joules / Math.Max(1, points), 0), heart.ToString(), lung.ToString(), down.ToString(), thrown.ToString(), "" }) o.Append(" | ").Append(cell);
                        o.Append(" |\n");
                    }
            foreach ((string name, double depth, double firm) in new[] { ("firm", 0.0, 0.0), ("plough 0.2 m", 0.13, 0.2), ("0.5 m of mud", 0.26, 0.5) }) // js-for-of
            {
                GridWorks works = FieldWorks.WorksOf(new MemoTables(), new Arena { HalfX = 320, HalfZ = 70, Works = Ground(depth, firm, 2, true) });
                o.Append("\na stake in ").Append(name).Append(" holds ").Append(F(FieldWorks.StakeHolds(works, works.Stakes[0]), 0)).Append(" N level at its point\n");
            }
            ArrowBench.Write(o.ToString());
        }
    }
}
