using System;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// physics.js:7973-9696 (slice C7.4a) against the JS (Tools~/golden/contacts.mjs -> Tests/Golden/contacts.json): the range's functions that
    /// run without another slice's code, each over the file's inputs, every result compared by its float64 bits (no transcendental but
    /// the square root is on any of these paths: all exact).
    /// </summary>
    public class ContactsGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("contacts");
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => Loaded.Config;

        private static double D(DataNode n) => SimFiles.Double(n);
        // "u" is undefined.
        private static double? U(DataNode n) => n.IsNull || n.Text() == "u" ? (double?)null : SimFiles.Double(n);
        private static bool? UB(DataNode n) => n.IsString && n.Text() == "u" ? (bool?)null : n.Bool();

        private static double[] Arr(DataNode n)
        {
            var a = new double[n.Count];
            for (int i = 0; i < a.Length; i++) a[i] = D(n[i]);
            return a;
        }

        private static void Same(double got, DataNode want, string where) =>
            Assert.That(SimFiles.Canonical(got), Is.EqualTo(SimFiles.Canonical(D(want))), where + ": " + got.ToString("R") + " is not " + want.Text());

        private static void Same(double[] got, DataNode want, string where)
        {
            Assert.That(got.Length, Is.EqualTo(want.Count), where + " length");
            for (int i = 0; i < got.Length; i++) Same(got[i], want[i], where + "[" + i + "]");
        }

        [Test]
        public void ClosestBetweenAndSegmentsGap()
        {
            DataNode rows = Golden["segments"];
            var pair = new double[12];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                double[] p1 = Arr(row["in"][0]), q1 = Arr(row["in"][1]), p2 = Arr(row["in"][2]), q2 = Arr(row["in"][3]);
                Closest closest = Contacts.ClosestBetween(p1, q1, p2, q2);
                string where = "segments[" + i + "]";
                Same(closest.S, row["s"], where + ".s");
                Same(closest.T, row["t"], where + ".t");
                Same(closest.OnFirst, row["onFirst"], where + ".onFirst");
                Same(closest.OnSecond, row["onSecond"], where + ".onSecond");
                Array.Copy(p1, 0, pair, 0, 3);
                Array.Copy(q1, 0, pair, 3, 3);
                Array.Copy(p2, 0, pair, 6, 3);
                Array.Copy(q2, 0, pair, 9, 3);
                Same(Contacts.SegmentsGap(pair), row["gap"], where + ".gap");
            }
            Assert.That(rows.Count, Is.GreaterThan(400));
        }

        [Test]
        public void EveryWeaponsHaftBluntHeadAndStrikerDistance()
        {
            DataNode rows = Golden["weapons"];
            Assert.That(rows.Count, Is.EqualTo(Loaded.Weapons.Weapons.Count), "every weapon");
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                string kind = row["kind"].Text();
                WeaponSpec spec = Loaded.Weapons.Weapons[kind];
                Assert.That(spec, Is.Not.Null, kind);
                Assert.That(Contacts.HasHaft(Cfg, spec), Is.EqualTo(row["hasHaft"].Bool()), kind + " hasHaft");
                Assert.That(Contacts.BluntHeaded(spec), Is.EqualTo(row["bluntHeaded"].Bool()), kind + " bluntHeaded");
                var weapon = new Weapon { Spec = spec };
                DataNode distances = row["distances"];
                for (int k = 0; k < distances.Count; k++)
                {
                    DataNode d = distances[k];
                    var striker = new Striker { Weapon = weapon, Haft = d["haft"].Bool(), Span = d["span"].IsString ? null : Arr(d["span"]) };
                    Same(Contacts.StrikerDistance(Cfg, striker, D(d["s"])), d["at"], kind + " distances[" + k + "]");
                }
            }
        }

        [Test]
        public void CrashOfCrashMassCrashBetween()
        {
            DataNode rows = Golden["crashOf"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                (double reduced, double impulse, double energy) = Contacts.CrashOf(Cfg, D(row["in"][0]), D(row["in"][1]), D(row["in"][2]), U(row["in"][3]));
                Same(reduced, row["reduced"], "crashOf[" + i + "].reduced");
                Same(impulse, row["impulse"], "crashOf[" + i + "].impulse");
                Same(energy, row["energy"], "crashOf[" + i + "].energy");
            }
            rows = Golden["crashMass"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode a = rows[i]["in"];
                bool supported = UB(a[4]) == true;
                Same(Contacts.CrashMass(D(a[0]), D(a[1]), D(a[2]), D(a[3]), supported), rows[i]["out"], "crashMass[" + i + "]");
            }
            rows = Golden["crashBetween"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                Crash crash = Contacts.CrashBetween(Cfg, PartyOf(row["first"]), PartyOf(row["second"]), Arr(row["toward"]), D(row["closing"]), U(row["bounce"]));
                string where = "crashBetween[" + i + "]";
                Same(crash.MassFirst, row["massFirst"], where + ".massFirst");
                Same(crash.MassSecond, row["massSecond"], where + ".massSecond");
                Same(crash.Reduced, row["reduced"], where + ".reduced");
                Same(crash.Impulse, row["impulse"], where + ".impulse");
                Same(crash.Energy, row["energy"], where + ".energy");
                Same(crash.Motion, row["motion"], where + ".motion");
            }
        }

        private static CrashParty PartyOf(DataNode n) =>
            new CrashParty { Local = D(n["local"]), Whole = D(n["whole"]), Velocity = Arr(n["velocity"]), Supported = n["supported"].Bool() };

        [Test]
        public void CrashGiveCrashHardnessWholeVelocity()
        {
            var world = new World(Loaded);
            DataNode rows = Golden["crashGive"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                Same(Contacts.CrashGive(world, null, row["key"].Text(), D(row["reduced"]), UB(row["soft"])), row["out"], "crashGive[" + i + "]");
            }
            rows = Golden["crashHardness"];
            for (int i = 0; i < rows.Count; i++) Same(Contacts.CrashHardness(Cfg, U(rows[i]["blunt"])), rows[i]["out"], "crashHardness[" + i + "]");
            rows = Golden["wholeVelocity"];
            for (int i = 0; i < rows.Count; i++)
            {
                var fighter = new Fighter { Body = new BodyModel { Masses = Arr(rows[i]["masses"]) }, V = Arr(rows[i]["v"]) };
                Same(Contacts.WholeVelocity(fighter), rows[i]["out"], "wholeVelocity[" + i + "]");
            }
        }

        [Test]
        public void GlanceBrainContactStressBlowPeak()
        {
            DataNode rows = Golden["glanceShare"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                // (`!(curve > 0)`: undefined is no curve, as NaN is.)
                Same(Contacts.GlanceShare(Cfg, U(row["curve"]) ?? double.NaN, Arr(row["dir"]), Arr(row["normal"])), row["out"], "glanceShare[" + i + "]");
            }
            rows = Golden["brainShare"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode a = rows[i]["in"];
                double? padding = U(a[3]);
                double share = padding.HasValue ? Contacts.BrainShare(Cfg, D(a[0]), a[1].Bool(), D(a[2]), padding.Value) : Contacts.BrainShare(Cfg, D(a[0]), a[1].Bool(), D(a[2]));
                Same(share, rows[i]["out"], "brainShare[" + i + "]");
            }
            rows = Golden["contactStress"];
            for (int i = 0; i < rows.Count; i++) Same(Contacts.ContactStress(Cfg, U(rows[i]["face"]), U(rows[i]["reference"])), rows[i]["out"], "contactStress[" + i + "]");
            rows = Golden["blowPeak"];
            for (int i = 0; i < rows.Count; i++)
            {
                double[] a = Arr(rows[i]["in"]);
                Same(Contacts.BlowPeak(Cfg, a[0], a[1], a[2], a[3], a[4], a[5]), rows[i]["out"], "blowPeak[" + i + "]");
            }
        }

        [Test]
        public void EveryHelmetsShellStretchRigidityAndCurve()
        {
            var world = new World(Loaded);
            DataNode rows = Golden["shellStretch"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                var gear = new GearTraits { Helmet = HelmetOf(row["helmet"]) };
                var protection = new PartProtection { Deflects = UB(row["deflects"]) };
                Same(Contacts.ShellStretch(Cfg, gear, row["key"].Text(), protection), row["out"], "shellStretch[" + i + "]");
            }
            rows = Golden["rigidHelmet"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                var gear = new GearTraits { Helmet = HelmetOf(row["helmet"]) };
                var protection = new PartProtection { Deflects = UB(row["deflects"]), Cut = U(row["cut"]) };
                Assert.That(Contacts.RigidHelmet(world, gear, protection), Is.EqualTo(row["out"].Bool()), "rigidHelmet[" + i + "]");
            }
            rows = Golden["surfaceCurve"];
            for (int i = 0; i < rows.Count; i++)
            {
                DataNode row = rows[i];
                var fighter = new Fighter { Body = new BodyModel { Gear = new GearTraits { Helmet = HelmetOf(row["helmet"]), Breastplate = D(row["breastplate"]) } } };
                Same(Contacts.SurfaceCurve(fighter, row["key"].Text()), row["out"], "surfaceCurve[" + i + "]");
            }
        }

        private static HelmetSpec HelmetOf(DataNode key)
        {
            if (key.IsNull) return null;
            HelmetSpec helmet = Loaded.Outfits.Helmets[key.Text()];
            Assert.That(helmet, Is.Not.Null, key.Text());
            return helmet;
        }
    }

    /// <summary>test/contact.test.js: the same cases, assertions and tolerances (both pass on the frozen source).</summary>
    public class ContactSourceTests
    {
        private static readonly Tables Loaded = Tables.Load(name => SimFiles.Read("Data", name));
        private static Config Cfg => Loaded.Config;

        [Test]
        public void ATwoHandedSpearThrustIsAShoveOfAboutAKilonewtonAsMeasuredAHammerSwungAllHeadIsAKnock()
        {
            // The thrust at the measured mean (Milks et al. 2016: 4.65 m/s, peak 362-1120 N): a ~2.3 kg shaft, ~9 kg of arms and body
            // behind it, into a man's trunk (~28 kg), on soft flesh (its knock drawn out, ~8 ms).
            const double trunk = 28;
            Func<double, double, double, double, double> shove = (rigid, behind, speed, seconds) => Contacts.BlowPeak(Cfg, (behind * trunk) / (behind + trunk) * speed * 1.2, speed, seconds, rigid, behind, trunk);
            double thrust = shove(0.3, 11.3, 4.65, 0.008);
            Assert.That(thrust > 360 && thrust < 1800, Is.True, Js.ToFixed(thrust, 0) + " N");
            // All of it rigid, it would land as a knock several times as hard.
            Assert.That(shove(11.3, 11.3, 4.65, 0.008) > 4 * thrust, Is.True);
            // A hammer: 1.5 kg of head on ~1 kg of arm, at 11 m/s: a knock of several kN.
            Assert.That(shove(1.5, 2.5, 11, 0.004) > 3000, Is.True);
        }

        [Test]
        public void PaddingUnderAHelmetOrARigidShellDrawsAKnockOutFlexibleArmourAndAGapDoNot()
        {
            Func<double, GearTraits> gear = padding => new GearTraits { Helmet = HelmetSpec.JsLiteral(("padding", padding)) };
            Assert.That(Contacts.ShellStretch(Cfg, gear(0), "head", new PartProtection()), Is.EqualTo(1));
            Assert.That(Math.Abs(Contacts.ShellStretch(Cfg, gear(0.65), "head", new PartProtection()) - (1 + Cfg.World.Helmet.PaddingStretch * 0.65)) < 1e-9, Is.True);
            Assert.That(Contacts.ShellStretch(Cfg, gear(0), "trunk", new PartProtection { Deflects = false }), Is.EqualTo(1), "brigandine, mail: the weapon's own contact");
            Assert.That(Contacts.ShellStretch(Cfg, gear(0), "trunk", new PartProtection { Deflects = true }) > 2, Is.True, "plate over the arming doublet");
        }
    }
}
