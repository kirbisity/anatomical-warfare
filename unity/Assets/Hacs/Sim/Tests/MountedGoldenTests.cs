using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// mounted.js's tables and pure exports (slice C7.5b) against the JS (Tools~/golden/mounted.mjs -> Tests/Golden/mounted.json). EXACT (float64
    /// bits; strings, booleans and key lists equal) for HORSE_SHAPE, GAITS, gaitAt, turnRadius, yawAccelOf, turnAhead, hoofSpeed, horseTiring,
    /// horseLoadTiring, horseHealth, barded, mountFootprint and harmHorse's wounds and trauma (sums, products, quotients and square roots:
    /// correctly rounded in both runtimes); harmHorse's bleed goes through Math.exp (weapons.js bleedRate): bits or 1e-12.
    /// horsePoint, horseMotion, horseVelocityAt and turretLine turn by cos and sin (V8's fdlibm, .NET's C runtime: they may differ in the last ulp):
    /// bits, or relative 1e-12 (README rule 4), the count of values off by an ulp printed.
    /// A horse is made from the golden's keys as createHorse and stepHorse leave them (its spec the census copy of its breed, its shape
    /// HORSE_SHAPE, no gaits of its own: GAITS).
    /// </summary>
    public class MountedGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("mounted");
        private static readonly Tables T = HorsesFixture.T;
        private static readonly MemoTables Memo = HorsesFixture.Memo;

        private static void Exact(double actual, DataNode expected, string where) =>
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());

        private static void Exact(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ".length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        /// <summary>Values not bit-exact but within 1e-12 relative (a transcendental's last ulp), counted per test.</summary>
        private int _offByUlps;

        private void Close(double actual, DataNode expected, string where)
        {
            double e = SimFiles.Double(expected);
            if (SimFiles.Canonical(actual) == SimFiles.Bits(expected)) return;
            double scale = Math.Abs(e) > Math.Abs(actual) ? Math.Abs(e) : Math.Abs(actual);
            Assert.That(Math.Abs(actual - e) <= 1e-12 * scale, Is.True, where + ": " + Js.ToFixed(actual, 17) + " vs " + expected.Text());
            _offByUlps++;
        }

        private void Close(double[] actual, DataNode expected, string where)
        {
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ".length");
            for (int i = 0; i < actual.Length; i++) Close(actual[i], expected[i], where + "[" + i + "]");
        }

        private static double D(DataNode n) => SimFiles.Double(n);

        private static double[] Vec(DataNode n)
        {
            var v = new double[n.Count];
            for (int i = 0; i < v.Length; i++) v[i] = D(n[i]);
            return v;
        }

        private static List<string> Texts(DataNode n)
        {
            var list = new List<string>();
            for (int i = 0; i < n.Count; i++) list.Add(n[i].Text());
            return list;
        }

        private static string[] KeysOf(Type type) => ((JsKeysAttribute)type.GetCustomAttribute(typeof(JsKeysAttribute), false)).Keys.Split(',');

        // ---- the tables -----------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void HorseShapeIsTheSources()
        {
            DataNode g = Golden["shape"];
            Shape shape = T.HorseShape;
            Assert.That(Texts(g["keys"]), Is.EqualTo(KeysOf(typeof(Shape))), "HORSE_SHAPE's keys: the census' order");
            Assert.That(shape.Parts.Count, Is.EqualTo(g["parts"].Count));
            for (int i = 0; i < shape.Parts.Count; i++)
            {
                DataNode p = g["parts"][i];
                string at = "parts[" + i + "]";
                Assert.That(Texts(p[0]), Is.EqualTo(KeysOf(typeof(Part))), at + " keys");
                Assert.That(shape.Parts[i].Key, Is.EqualTo(p[1].Text()), at + ".key");
                Assert.That(shape.Parts[i].PartValue, Is.EqualTo(p[2].Text()), at + ".part");
                Exact(shape.Parts[i].A, p[3], at + ".a");
                Exact(shape.Parts[i].B, p[4], at + ".b");
                Exact(shape.Parts[i].Radius, p[5], at + ".radius");
                Exact(shape.Parts[i].Mass, p[6], at + ".mass");
            }
            Assert.That(shape.Legs.Count, Is.EqualTo(g["legs"].Count));
            for (int i = 0; i < shape.Legs.Count; i++)
            {
                DataNode l = g["legs"][i];
                string at = "legs[" + i + "]";
                Assert.That(Texts(l[0]), Is.EqualTo(KeysOf(typeof(Leg))), at + " keys");
                Assert.That(shape.Legs[i].Key, Is.EqualTo(l[1].Text()), at + ".key");
                Assert.That(shape.Legs[i].Fore, Is.EqualTo(l[2].Bool()), at + ".fore");
                Exact(shape.Legs[i].Root, l[3], at + ".root");
                Exact(shape.Legs[i].Mass, l[4], at + ".mass");
            }
            Exact(shape.LegRadius, g["legRadius"], "legRadius");
            Assert.That(Texts(g["brain"][0]), Is.EqualTo(KeysOf(typeof(ShapeBrain))), "brain keys");
            Exact(shape.Brain.At, g["brain"][1], "brain.at");
            Exact(shape.Brain.Radius, g["brain"][2], "brain.radius");
            Exact(shape.UpperLeg, g["upperLeg"], "upperLeg");
            Exact(shape.LowerLeg, g["lowerLeg"], "lowerLeg");
            Exact(shape.Seat, g["seat"], "seat");
        }

        /// <summary>GAITS, in order; a gait's `phase` by leg (its keys' order per gait is the source's, which Engine.Phase cannot hold: the needs file).</summary>
        [Test]
        public void GaitsAreTheSources()
        {
            DataNode g = Golden["gaits"];
            Assert.That(T.Gaits.Count, Is.EqualTo(g.Count));
            for (int i = 0; i < g.Count; i++)
            {
                Gait gait = T.Gaits[i];
                string at = "GAITS[" + i + "]";
                Assert.That(Texts(g[i][0]), Is.EqualTo(KeysOf(typeof(Gait))), at + " keys");
                Assert.That(gait.Name, Is.EqualTo(g[i][1].Text()), at + ".name");
                Exact(gait.UpTo, g[i][2], at + ".upTo");
                Exact(gait.Hz, g[i][3], at + ".hz");
                Exact(gait.Duty, g[i][4], at + ".duty");
                DataNode keys = g[i][5];
                for (int k = 0; k < keys.Count; k++)
                {
                    string leg = keys[k].Text();
                    double value = leg == "lFore" ? gait.Phase.LFore : leg == "rFore" ? gait.Phase.RFore : leg == "lHind" ? gait.Phase.LHind : leg == "rHind" ? gait.Phase.RHind : double.NaN;
                    Exact(value, g[i][6][k], at + ".phase." + leg);
                }
            }
        }

        [Test]
        public void GaitAtIsTheJs()
        {
            DataNode g = Golden["gaitAt"];
            for (int i = 0; i < g.Count; i++)
            {
                Gait gait = Mounted.GaitAt(T, D(g[i][0]));
                if (g[i][1].IsNull) Assert.That(gait, Is.Null, "gaitAt(" + g[i][0].Text() + ")");
                else
                {
                    Assert.That(gait, Is.Not.Null, "gaitAt(" + g[i][0].Text() + ")");
                    Assert.That(gait.Name, Is.EqualTo(g[i][1].Text()), "gaitAt(" + g[i][0].Text() + ")");
                    Assert.That(gait, Is.SameAs(T.Gaits[T.Gaits.IndexOf(gait)]), "a GAITS entry itself");
                }
            }
        }

        // ---- horses ---------------------------------------------------------------------------------------------------------------------------------

        private static readonly string[] HorseKeys =
        {
            "spec", "withers", "burden", "tire", "paces", "at", "yaw", "speed", "yawRate", "shove", "stride", "state", "fall", "roll", "bleed", "bloodLost",
            "trauma", "bob", "pitch", "rock", "yawWant", "bankRate", "bank", "sunk", "lame",
        };

        private static double? Optional(DataNode o, string key) => o.Has(key) ? D(o[key]) : (double?)null;

        /// <summary>A horse of the golden's keys: its spec the census copy of its breed (createHorse :136), its shape HORSE_SHAPE, no gaits (GAITS).</summary>
        private static Horse HorseOf(DataNode node)
        {
            DataNode h = node["o"];
            foreach (KeyValuePair<string, DataNode> member in h.Members) // js-for-of
                Assert.That(Array.IndexOf(HorseKeys, member.Key), Is.GreaterThanOrEqualTo(0), "a horse key this test reads: " + member.Key);
            HorseBreed breed = T.Horses.Horses[h["spec"].Text()];
            DataNode paces = h["paces"]["o"];
            return new Horse
            {
                Spec = new Spec
                {
                    Label = breed.Label, Mass = breed.Mass, Withers = breed.Withers, Gallop = breed.Gallop, Canter = breed.Canter, Trot = breed.Trot, Walk = breed.Walk,
                    Accel = breed.Accel, Lateral = breed.Lateral, Spin = breed.Spin, Coats = new List<string>(breed.Coats),
                },
                Withers = D(h["withers"]), Burden = D(h["burden"]), Tire = D(h["tire"]),
                Paces = new Paces { Gallop = D(paces["gallop"]), Canter = D(paces["canter"]), Trot = D(paces["trot"]), Walk = D(paces["walk"]) },
                At = Vec(h["at"]), Yaw = D(h["yaw"]), Speed = D(h["speed"]), YawRate = D(h["yawRate"]), Shove = Vec(h["shove"]), Stride = D(h["stride"]),
                State = h["state"].Text(), Fall = D(h["fall"]), Roll = D(h["roll"]), Bleed = D(h["bleed"]), BloodLost = D(h["bloodLost"]), Trauma = D(h["trauma"]),
                Bob = D(h["bob"]), Pitch = D(h["pitch"]), Rock = D(h["rock"]),
                YawWant = Optional(h, "yawWant"), BankRate = Optional(h, "bankRate"), Bank = Optional(h, "bank"), Sunk = Optional(h, "sunk"),
                Lame = h.Has("lame") ? h["lame"].Bool() : (bool?)null,
                Shape = T.HorseShape,
            };
        }

        private static DataNode Horses => Golden["horses"];

        [Test]
        public void TurningIsTheJs()
        {
            for (int i = 0; i < Horses.Count; i++)
            {
                DataNode g = Horses[i];
                Horse horse = HorseOf(g["horse"]);
                string at = "horses[" + i + "]";
                for (int k = 0; k < g["turnRadius"].Count; k++)
                    Exact(Mounted.TurnRadius(horse, D(g["turnRadius"][k][0])), g["turnRadius"][k][1], at + " turnRadius(" + g["turnRadius"][k][0].Text() + ")");
                Exact(Mounted.YawAccelOf(T, horse), g["yawAccel"], at + " yawAccelOf");
                for (int k = 0; k < g["turnAhead"].Count; k++)
                    Exact(Mounted.TurnAhead(T, horse, D(g["turnAhead"][k][0])), g["turnAhead"][k][1], at + " turnAhead(" + g["turnAhead"][k][0].Text() + ")");
            }
        }

        [Test]
        public void TheBodysFrameAndMotionAreTheJs()
        {
            _offByUlps = 0;
            int values = 0;
            for (int i = 0; i < Horses.Count; i++)
            {
                DataNode g = Horses[i];
                Horse horse = HorseOf(g["horse"]);
                string at = "horses[" + i + "]";
                for (int k = 0; k < g["horsePoint"].Count; k++, values += 3)
                    Close(Mounted.HorsePoint(horse, Vec(g["horsePoint"][k][0])), g["horsePoint"][k][1], at + " horsePoint #" + k);
                HorseMotion motion = Mounted.HorseMotionOf(T, horse);
                DataNode m = g["motion"]["o"];
                Assert.That(new List<string>(KeysOfObject(g["motion"])), Is.EqualTo(new[] { "bob", "pitch", "rock" }), at + " horseMotion keys");
                Close(motion.Bob, m["bob"], at + " horseMotion.bob");
                Close(motion.Pitch, m["pitch"], at + " horseMotion.pitch");
                Close(motion.Rock, m["rock"], at + " horseMotion.rock");
                values += 3;
                for (int k = 0; k < g["velocityAt"].Count; k++, values += 3)
                    Close(Mounted.HorseVelocityAt(horse, Vec(g["velocityAt"][k][0])), g["velocityAt"][k][1], at + " horseVelocityAt #" + k);
                for (int k = 0; k < g["turretLine"].Count; k++, values += 3)
                    Close(Mounted.TurretLine(horse, D(g["turretLine"][k][0]), D(g["turretLine"][k][1])), g["turretLine"][k][2], at + " turretLine #" + k);
            }
            TestContext.Progress.WriteLine("horsePoint, horseMotion, horseVelocityAt, turretLine: " + _offByUlps + " of " + values + " values within 1e-12 but not bit-exact");
        }

        private static IEnumerable<string> KeysOfObject(DataNode node)
        {
            var keys = new List<string>();
            foreach (KeyValuePair<string, DataNode> member in node["o"].Members) keys.Add(member.Key); // js-for-of
            return keys;
        }

        [Test]
        public void HoovesAndWindAreTheJs()
        {
            for (int i = 0; i < Horses.Count; i++)
            {
                DataNode g = Horses[i];
                Horse horse = HorseOf(g["horse"]);
                string at = "horses[" + i + "]";
                Exact(Mounted.HoofSpeed(T, horse), g["hoofSpeed"], at + " hoofSpeed");
                for (int k = 0; k < g["hoofSpeedByGait"].Count; k++)
                {
                    Gait gait = T.Gaits[k];
                    Assert.That(gait.Name, Is.EqualTo(g["hoofSpeedByGait"][k][0].Text()));
                    Exact(Mounted.HoofSpeed(T, horse, gait), g["hoofSpeedByGait"][k][1], at + " hoofSpeed(" + gait.Name + ")");
                }
                for (int k = 0; k < g["tiring"].Count; k++)
                {
                    DataNode c = g["tiring"][k];
                    Exact(Mounted.HorseTiring(T, horse, D(c[0]), D(c[1])), c[2], at + " horseTiring(" + c[0].Text() + ", " + c[1].Text() + ")");
                }
            }
            DataNode load = Golden["horseLoadTiring"];
            for (int i = 0; i < load.Count; i++) Exact(Mounted.HorseLoadTiring(T, D(load[i][0])), load[i][1], "horseLoadTiring(" + load[i][0].Text() + ")");
        }

        [Test]
        public void HorseHealthIsTheJs()
        {
            for (int i = 0; i < Horses.Count; i++)
            {
                DataNode g = Horses[i];
                HorseHealth health = Mounted.HorseHealthOf(T, HorseOf(g["horse"]));
                DataNode e = g["health"]["o"];
                string at = "horses[" + i + "] horseHealth";
                Assert.That(new List<string>(KeysOfObject(g["health"])), Is.EqualTo(new[] { "harm", "bleeding", "lame", "down" }), at + " keys");
                Exact(health.Harm, e["harm"], at + ".harm");
                Assert.That(health.Bleeding, Is.EqualTo(e["bleeding"].Bool()), at + ".bleeding");
                Assert.That(health.Lame, Is.EqualTo(e["lame"].Bool()), at + ".lame");
                Assert.That(health.Down, Is.EqualTo(e["down"].Bool()), at + ".down");
            }
            Assert.That(Golden["healthOfNull"].IsNull, Is.True);
            Assert.That(Mounted.HorseHealthOf(T, null), Is.Null, "horseHealth(null)");
        }

        // ---- barded ---------------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void BardedIsTheJs()
        {
            DataNode cases = Golden["barded"];
            DataNode mixes = Golden["bardedMixes"];
            DataNode options = Golden["bardedOptions"];
            Assert.That(cases.Count, Is.GreaterThan(500));
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode c = cases[i];
                BardingPart protection = T.Horses.Barding[c[0].Text()].Parts[c[1].Text()];
                DataNode m = mixes[c[3].Int()]["o"];
                var mix = new HarmMixResult(D(m["blunt"]), D(m["cut"]), D(m["pierce"]));
                DataNode o = options[c[4].Int()];
                BardedHarm harm;
                string at = "barded(" + c[0].Text() + "." + c[1].Text() + ", " + c[2].Text() + ", mix " + c[3].Int() + ", options " + c[4].Int() + ")";
                if (OutfitsFixture.IsUndefined(o)) harm = Mounted.Barded(T, protection, D(c[2]), mix);
                else
                {
                    DataNode k = o["o"];
                    harm = Mounted.Barded(T, protection, D(c[2]), mix, Optional(k, "pointShare"), Optional(k, "sharp") ?? 1, Optional(k, "slice") ?? 1, Optional(k, "width"),
                        Optional(k, "edgeDraw") ?? 0.5, Optional(k, "pointDraw") ?? 0.5, Optional(k, "crush") ?? 0);
                }
                DataNode e = c[5]["o"];
                Assert.That(new List<string>(KeysOfObject(c[5])), Is.EqualTo(new[] { "cut", "pierce", "blunt" }), at + " keys");
                Exact(harm.Cut, e["cut"], at + ".cut");
                Exact(harm.Pierce, e["pierce"], at + ".pierce");
                Exact(harm.Blunt, e["blunt"], at + ".blunt");
            }
        }

        // ---- harmHorse ------------------------------------------------------------------------------------------------------------------------------

        private static double? WoundOf(Wounds wounds, string key)
        {
            switch (key)
            {
                case "chest": return wounds.Chest;
                case "head": return wounds.Head;
                case "neck": return wounds.Neck;
                case "body": return wounds.Body;
                case "rHind": return wounds.RHind;
                case "rFore": return wounds.RFore;
                case "lFore": return wounds.LFore;
                default: throw new ArgumentException("no wound key " + key);
            }
        }

        private static void SetWound(Wounds wounds, string key, double value)
        {
            switch (key)
            {
                case "chest": wounds.Chest = value; return;
                case "head": wounds.Head = value; return;
                case "neck": wounds.Neck = value; return;
                case "body": wounds.Body = value; return;
                case "rHind": wounds.RHind = value; return;
                case "rFore": wounds.RFore = value; return;
                case "lFore": wounds.LFore = value; return;
                default: throw new ArgumentException("no wound key " + key);
            }
        }

        private static readonly string[] WoundKeys = { "chest", "head", "neck", "body", "rHind", "rFore", "lFore" };

        /// <summary>
        /// Three successive blows on one part of a horse (some already wounded): the wound summed as :1558 sums it, left to right (the golden
        /// has hits where the other order gives other bits), its trauma, lameness and the event's effects after each, exact; its bleed (through
        /// weapons.js bleedRate's Math.exp) bits or 1e-12 relative.
        /// </summary>
        [Test]
        public void HarmHorseIsTheJs()
        {
            DataNode cases = Golden["harmHorse"];
            Assert.That(Golden["harmHorseReordered"].Int(), Is.GreaterThanOrEqualTo(10), "hits where the order of the wound's sum matters");
            var world = new World(T);
            _offByUlps = 0;
            for (int i = 0; i < cases.Count; i++)
            {
                DataNode h = cases[i]["horse"]["o"];
                HorseBreed breed = T.Horses.Horses[h["spec"].Text()];
                var horse = new Horse
                {
                    Spec = new Spec
                    {
                        Label = breed.Label, Mass = breed.Mass, Withers = breed.Withers, Gallop = breed.Gallop, Canter = breed.Canter, Trot = breed.Trot, Walk = breed.Walk,
                        Accel = breed.Accel, Lateral = breed.Lateral, Spin = breed.Spin, Coats = new List<string>(breed.Coats),
                    },
                    Mass = D(h["mass"]), State = "up", Bleed = 0, BloodLost = 0, Trauma = 0, Wounds = new Wounds(),
                };
                foreach (KeyValuePair<string, DataNode> wound in h["wounds"]["o"].Members) SetWound(horse.Wounds, wound.Key, D(wound.Value)); // js-for-of
                DataNode c = cases[i]["capsule"]["o"];
                var capsule = new Capsule { Key = c["key"].Text(), Part = c["part"].Text(), Radius = D(c["radius"]) };
                DataNode hits = cases[i]["hits"];
                for (int k = 0; k < hits.Count; k++)
                {
                    DataNode hit = hits[k];
                    DataNode harm = hit["harm"]["o"];
                    var evt = new SimEvent { Effects = new List<string>() };
                    Mounted.HarmHorse(world, horse, capsule, D(harm["blunt"]), D(harm["cut"]), D(harm["pierce"]), evt);
                    string at = "harmHorse case " + i + " (" + capsule.Key + ") hit " + k;
                    DataNode wounds = hit["wounds"]["o"];
                    for (int w = 0; w < WoundKeys.Length; w++)
                    {
                        double? actual = WoundOf(horse.Wounds, WoundKeys[w]);
                        if (!wounds.Has(WoundKeys[w])) Assert.That(actual, Is.Null, at + " wounds." + WoundKeys[w]);
                        else
                        {
                            Assert.That(actual, Is.Not.Null, at + " wounds." + WoundKeys[w]);
                            Exact(actual.Value, wounds[WoundKeys[w]], at + " wounds." + WoundKeys[w]);
                        }
                    }
                    Close(horse.Bleed, hit["bleed"], at + " bleed");
                    Exact(horse.Trauma, hit["trauma"], at + " trauma");
                    Assert.That(horse.Lame, Is.EqualTo(OutfitsFixture.IsUndefined(hit["lame"]) ? (bool?)null : hit["lame"].Bool()), at + " lame");
                    Assert.That(evt.Effects, Is.EqualTo(Texts(hit["effects"])), at + " effects");
                    Assert.That(horse.State, Is.EqualTo("up"), at);
                }
            }
            TestContext.Progress.WriteLine("harmHorse bleed: " + _offByUlps + " values within 1e-12 but not bit-exact");
        }

        // ---- mountFootprint -------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void MountFootprintIsTheJs()
        {
            DataNode cases = Golden["mountFootprint"];
            for (int i = 0; i < cases.Count; i++)
            {
                HorseInputs inputs = HorseInputs.From(cases[i][0]);
                MountFootprint footprint = Mounted.MountFootprintOf(T, Memo, inputs);
                string at = "mountFootprint(" + inputs.Outfit.Horse + ")";
                Assert.That(new List<string>(KeysOfObject(cases[i][1])), Is.EqualTo(new[] { "length", "width" }), at + " keys");
                Exact(footprint.Length, cases[i][1]["o"]["length"], at + ".length");
                Exact(footprint.Width, cases[i][1]["o"]["width"], at + ".width");
            }
        }
    }
}
