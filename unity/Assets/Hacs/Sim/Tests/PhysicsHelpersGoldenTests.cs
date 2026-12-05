using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// effort.js, hilt.js, polegrip.js and jump.js (C3b) against the JS (Tools~/golden/physics-helpers.mjs -> Tests/Golden/physics-helpers.json):
    /// over every weapon, make, guard part, move and preset body, the edges, and the calls short fights made (recorded at call time).
    /// EXACT (float64 bits; strings and booleans equal; identity by first sight): guardPartReach (V8's hypot), guardBars, guardCatch, guardShelters,
    /// gatheredPast, poleGripSpec, stepPoleGrip (its cos/sin, yawRotate, only decide which end leads), slidingHandAlong, offHandSide, gripDrawing,
    /// jumpBody, jumpOf (sqrt, hypot), wadeFactor, jumpBlocked.
    /// TOLERANT (1e-9 relative, floor 1e-12): weaponInertia, strokeHeft, swingEffort (pow ^2), bowShotCost (bowCast's pow), jumpLanding
    /// (pow ^massExp). Each writes how many of its values came out bit-identical.
    /// </summary>
    public class PhysicsHelpersGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("physics-helpers");
        private static Tables T => WeaponsFixture.T;
        private static Config C => WeaponsFixture.T.Config;

        // ---- reading and comparing --------------------------------------------------------------------------------------------------------------

        private sealed class Tally
        {
            public int Compared;
            public int Identical;
        }

        private static bool IsU(DataNode n) => n.IsString && n.Text() == "u";

        private static double? Opt(DataNode n) => n.IsNull || IsU(n) ? (double?)null : SimFiles.Double(n);

        private static double D(DataNode n) => IsU(n) ? double.NaN : SimFiles.Double(n);

        private static string Str(DataNode n) => n.IsNull || IsU(n) ? null : n.Text();

        private static double[] Vec(DataNode n)
        {
            if (n.IsNull || IsU(n)) return null;
            var v = new double[n.Count];
            for (int i = 0; i < v.Length; i++) v[i] = SimFiles.Double(n[i]);
            return v;
        }

        private static string Show(double? x) => x.HasValue ? Js.ToFixed(x.Value, 17) : "null";

        private static void Exact(double? actual, DataNode expected, string where)
        {
            if (expected.IsNull || IsU(expected))
            {
                Assert.That(actual, Is.Null, where + ": " + Show(actual) + " vs " + (expected.IsNull ? "null" : "undefined"));
                return;
            }
            Assert.That(actual.HasValue, Is.True, where + ": null vs " + expected.Text());
            Assert.That(SimFiles.Canonical(actual.Value), Is.EqualTo(SimFiles.Bits(expected)), where + ": " + Show(actual) + " vs " + expected.Text());
        }

        private static void Exact(double[] actual, DataNode expected, string where)
        {
            if (expected.IsNull || IsU(expected)) { Assert.That(actual, Is.Null, where); return; }
            Assert.That(actual, Is.Not.Null, where);
            Assert.That(actual.Length, Is.EqualTo(expected.Count), where + ": length");
            for (int i = 0; i < actual.Length; i++) Exact(actual[i], expected[i], where + "[" + i + "]");
        }

        private static void Close(double actual, DataNode expected, string where, Tally tally)
        {
            double want = SimFiles.Double(expected);
            tally.Compared++;
            if (SimFiles.Canonical(actual) == SimFiles.Canonical(want)) { tally.Identical++; return; }
            if (double.IsNaN(actual) || double.IsNaN(want) || double.IsInfinity(actual) || double.IsInfinity(want))
            {
                Assert.Fail(where + ": " + Show(actual) + " vs " + expected.Text());
                return;
            }
            double scale = Math.Max(Math.Abs(actual), Math.Abs(want));
            Assert.That(Math.Abs(actual - want), Is.LessThanOrEqualTo(1e-9 * scale + 1e-12), where + ": " + Show(actual) + " vs " + expected.Text());
        }

        private static void Report(string group, Tally tally) =>
            TestContext.Out.WriteLine(group + ": " + tally.Compared + " values at 1e-9, " + tally.Identical + " bit-identical");

        /// <summary>A move as effort.js reads it: "u"/null is none, else `{ refWeapon, mode }`.</summary>
        private static MoveSpec Move(DataNode n) => n.IsNull || IsU(n) ? null : new MoveSpec { RefWeapon = Str(n["refWeapon"]), Mode = Str(n["mode"]) };

        private static Sided<double> Legs(DataNode n) => IsU(n) ? null : new Sided<double> { L = D(n["l"]), R = D(n["r"]) };

        // ---- the module constants ---------------------------------------------------------------------------------------------------------------

        [Test]
        public void ConstantsAreTheSources()
        {
            DataNode c = Golden["constants"];
            Exact(Hilt.Plane, c["hiltPlane"], "HILT.plane");
            Assert.That(c["hiltKeys"].Count, Is.EqualTo(1));
            Exact(PoleGrip.Slide, c["poleGrip"]["slide"], "POLE_GRIP.slide");
            Exact(PoleGrip.EndClear, c["poleGrip"]["endClear"], "POLE_GRIP.endClear");
            Exact(PoleGrip.Quantum, c["poleGrip"]["quantum"], "POLE_GRIP.quantum");
            Assert.That(c["poleGripKeys"].Count, Is.EqualTo(3));
            Exact(Jump.G, c["G"], "jump.js G");
        }

        // ---- effort.js ----------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void WeaponInertia()
        {
            var specs = new HelperSpecs();
            var tally = new Tally();
            foreach (string group in new[] { "weaponInertia", "fights.weaponInertia" }) // js-for-of
            {
                DataNode list = group == "weaponInertia" ? Golden["weaponInertia"] : Golden["fights"]["weaponInertia"];
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = list[i];
                    Close(Effort.WeaponInertia(specs.Spec(e[0].Text()), D(e[1])), e[2], group + "[" + i + "] " + e[0].Text(), tally);
                }
            }
            Report("weaponInertia", tally);
        }

        private static void HeftLike(string name, Func<WeaponSpec, double, MoveSpec, double> fn)
        {
            var specs = new HelperSpecs();
            var tally = new Tally();
            foreach (DataNode list in new[] { Golden[name], Golden["fights"][name] }) // js-for-of
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = list[i];
                    string where = list.Path + "[" + i + "] " + e[0].Text();
                    WeaponSpec spec = specs.Spec(e[0].Text());
                    MoveSpec move = Move(e[2]);
                    if (e[3].IsObject)
                    {
                        Assert.Throws<InvalidOperationException>(() => fn(spec, D(e[1]), move), where + ": throws " + e[3]["threw"].Text());
                        continue;
                    }
                    Close(fn(spec, D(e[1]), move), e[3], where, tally);
                }
            }
            Report(name, tally);
        }

        [Test]
        public void StrokeHeft() => HeftLike("strokeHeft", (spec, reach, move) => Effort.StrokeHeft(T, spec, reach, move));

        [Test]
        public void SwingEffort() => HeftLike("swingEffort", (spec, reach, move) => Effort.SwingEffort(T, spec, reach, move));

        [Test]
        public void BowShotCost()
        {
            var specs = new HelperSpecs();
            var tally = new Tally();
            foreach (DataNode list in new[] { Golden["bowShotCost"], Golden["fights"]["bowShotCost"] }) // js-for-of
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = list[i];
                    Close(Effort.BowShotCost(T, specs.Spec(e[0].Text()), Opt(e[1])), e[2], list.Path + "[" + i + "] " + e[0].Text(), tally);
                }
            }
            Report("bowShotCost", tally);
        }

        // ---- hilt.js ------------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void GuardPartReach()
        {
            DataNode table = Golden["guardPartReach"]["table"];
            for (int i = 0; i < table.Count; i++)
            {
                DataNode e = table[i];
                WeaponGuardPart part = T.Weapons.Weapons[e[0].Text()].CrossGuard[e[1].Text()];
                Exact(Hilt.GuardPartReach(part), e[2], "guardPartReach " + e[0].Text() + "." + e[1].Text());
            }
            DataNode literal = Golden["guardPartReach"]["literal"];
            for (int i = 0; i < literal.Count; i++)
            {
                DataNode e = literal[i];
                WeaponGuardPart part = WeaponGuardPart.Read(Data.Parse("{\"version\": 1, \"tables\": " + e[0].Text() + "}", "part")["tables"], new TableLinks());
                Exact(Hilt.GuardPartReach(part), e[1], "guardPartReach " + e[0].Text());
            }
        }

        [Test]
        public void GuardBars()
        {
            var specs = new HelperSpecs();
            DataNode list = Golden["guardBars"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                string where = "guardBars " + (e[0].IsNull ? "null" : e[0].Text());
                List<GuardBar> bars = Hilt.GuardBars(specs.Spec(Str(e[0])));
                Assert.That(bars.Count, Is.EqualTo(e[1].Count), where);
                for (int b = 0; b < bars.Count; b++)
                {
                    Exact(bars[b].At, e[1][b][0], where + "[" + b + "].at");
                    Exact(bars[b].Reach, e[1][b][1], where + "[" + b + "].reach");
                }
            }
        }

        private static void CatchIs(GuardCatchResult actual, DataNode expected, string where)
        {
            if (expected.IsNull) { Assert.That(actual, Is.Null, where); return; }
            Assert.That(actual, Is.Not.Null, where);
            Exact(actual.Along, expected["along"], where + ".along");
            Exact(actual.OnFirst, expected["onFirst"], where + ".onFirst");
            Exact(actual.OnSecond, expected["onSecond"], where + ".onSecond");
            Exact(actual.T, expected["t"], where + ".t");
            Exact(actual.Distance, expected["distance"], where + ".distance");
            Exact(actual.Reach, expected["reach"], where + ".reach");
        }

        [Test]
        public void GuardCatchAndShelters()
        {
            var specs = new HelperSpecs();
            DataNode list = Golden["guardCatch"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                string where = "guardCatch[" + i + "] " + e[0].Text();
                WeaponSpec spec = specs.Spec(e[0].Text());
                CatchIs(Hilt.GuardCatch(spec, Vec(e[1]), Vec(e[2]), Vec(e[3]), Vec(e[4]), D(e[5])), e[6], where);
                Assert.That(Hilt.GuardShelters(spec, Vec(e[1]), Vec(e[2]), Vec(e[3]), Vec(e[4]), D(e[5])), Is.EqualTo(e[7].Bool()), where + " shelters");
            }
            DataNode fights = Golden["fights"]["guardCatch"];
            for (int i = 0; i < fights.Count; i++)
            {
                DataNode e = fights[i];
                CatchIs(Hilt.GuardCatch(specs.Spec(e[0].Text()), Vec(e[1]), Vec(e[2]), Vec(e[3]), Vec(e[4]), D(e[5])), e[6], "fights.guardCatch[" + i + "] " + e[0].Text());
            }
            DataNode shelters = Golden["fights"]["guardShelters"];
            for (int i = 0; i < shelters.Count; i++)
            {
                DataNode e = shelters[i];
                Assert.That(Hilt.GuardShelters(specs.Spec(e[0].Text()), Vec(e[1]), Vec(e[2]), Vec(e[3]), Vec(e[4]), D(e[5])), Is.EqualTo(e[6].Bool()), "fights.guardShelters[" + i + "]");
            }
        }

        [Test]
        public void GatheredPast()
        {
            DataNode list = Golden["gatheredPast"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                MoveSpec move = WeaponsFixture.M.All[e[0].Text()];
                double live = D(e[2]);
                // The callback is physics.js strikeLiveUntil (C7.4): its value for this move, as the JS computed it.
                Assert.That(Hilt.GatheredPast(new FakeStroke(D(e[1]), move), spec => live), Is.EqualTo(e[3].Bool()), "gatheredPast[" + i + "] " + e[0].Text());
            }
            Assert.That(Hilt.GatheredPast(null, spec => 0), Is.EqualTo(Golden["gatheredPastNull"][0].Bool()));
            DataNode fights = Golden["fights"]["gatheredPast"];
            for (int i = 0; i < fights.Count; i++)
            {
                DataNode e = fights[i];
                FakeStroke stroke = e[0].IsNull ? null : new FakeStroke(D(e[0]["t"]), new MoveSpec { Windup = Opt(e[0]["windup"]) });
                double live = e[0].IsNull ? 0 : D(e[0]["live"]);
                Assert.That(Hilt.GatheredPast(stroke, spec => live), Is.EqualTo(e[1].Bool()), "fights.gatheredPast[" + i + "]");
            }
        }

        // ---- polegrip.js --------------------------------------------------------------------------------------------------------------------------

        [Test]
        public void PoleGripSpecValuesKeysAndIdentity()
        {
            var specs = new HelperSpecs();
            DataNode list = Golden["poleGripSpec"];
            var made = new List<WeaponSpec>();
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                string where = "poleGripSpec[" + i + "] " + e[0].Text() + " " + e[1].Text() + (e[2].Bool() ? " flipped" : "");
                WeaponSpec baseSpec = specs.Spec(e[0].Text());
                WeaponSpec spec = PoleGrip.PoleGripSpec(specs.PoleSpecs, specs.Maker, baseSpec, D(e[1]), e[2].Bool());
                made.Add(spec);
                int same = (int)e[3].Number();
                if (same >= 0)
                {
                    Assert.That(ReferenceEquals(spec, made[same]), Is.True, where + ": the object of call " + same);
                    continue;
                }
                for (int j = 0; j < i; j++) Assert.That(ReferenceEquals(spec, made[j]), Is.False, where + ": a new object");
                DataNode r = e[4];
                Exact(spec.Length, r["length"], where + ".length");
                Exact(spec.Handle, r["handle"], where + ".handle");
                Exact(spec.StrikeFrom, r["strikeFrom"], where + ".strikeFrom");
                Exact(spec.Balance, r["balance"], where + ".balance");
                if (r["pointFrom"].IsString && r["pointFrom"].Text() == "absent") Assert.That(spec.Has("pointFrom"), Is.False, where + ": no pointFrom key");
                else
                {
                    Assert.That(spec.Has("pointFrom"), Is.True, where + ": a pointFrom key");
                    Exact(spec.PointFrom, r["pointFrom"], where + ".pointFrom");
                }
                Assert.That(r["gripOf"].Bool(), Is.True);
                Assert.That(ReferenceEquals(specs.Maker.GripOf[spec], baseSpec), Is.True, where + ".gripOf");
                // The key list the maker was asked for (the spread's order), against the JS object's.
                string[] keys = specs.Maker.KeysOf[spec];
                Assert.That(keys.Length, Is.EqualTo(r["keys"].Count), where + ": keys");
                for (int k = 0; k < keys.Length; k++) Assert.That(keys[k], Is.EqualTo(r["keys"][k].Text()), where + ": key " + k);
            }
        }

        private static IStroke StrokeOf(DataNode n, List<FakeStroke> strokes, IStroke current)
        {
            if (IsU(n)) return null;
            if (n.IsString) return n.Text() == "same" ? current : new FakeStroke(0, new MoveSpec());
            return strokes[(int)n.Number()];
        }

        private static void Load(FakePoleWeapon weapon, DataNode w, HelperSpecs specs, List<FakeStroke> strokes, IStroke current)
        {
            weapon.Spec = specs.Spec(Str(w["spec"]));
            weapon.GripBase = specs.Spec(Str(w["gripBase"]));
            weapon.GripSpec = specs.Spec(Str(w["gripSpec"]));
            weapon.Grip = IsU(w["grip"]) ? null : new Grip { Lead = D(w["grip"]["lead"]), Flipped = w["grip"]["flipped"].Bool() };
            weapon.Dir = Vec(w["dir"]);
            weapon.OffSide = Opt(w["offSide"]);
            weapon.BraceLead = Opt(w["braceLead"]);
            weapon.ChokeLead = Opt(w["chokeLead"]);
            weapon.GripStroke = StrokeOf(w["gripStroke"], strokes, current);
        }

        private static void WeaponIs(FakePoleWeapon weapon, DataNode w, HelperSpecs specs, string where, Func<IStroke, string> strokeName)
        {
            Assert.That(specs.Name(weapon.Spec), Is.EqualTo(w["spec"].Text()), where + ".spec");
            Assert.That(specs.Name(weapon.GripBase), Is.EqualTo(w["gripBase"].Text()), where + ".gripBase");
            Assert.That(specs.Name(weapon.GripSpec), Is.EqualTo(w["gripSpec"].Text()), where + ".gripSpec");
            if (IsU(w["grip"])) Assert.That(weapon.Grip, Is.Null, where + ".grip");
            else
            {
                Assert.That(weapon.Grip, Is.Not.Null, where + ".grip");
                Exact(weapon.Grip.Lead, w["grip"]["lead"], where + ".grip.lead");
                Assert.That(weapon.Grip.Flipped, Is.EqualTo(w["grip"]["flipped"].Bool()), where + ".grip.flipped");
            }
            Exact(weapon.Dir, w["dir"], where + ".dir");
            Exact(weapon.OffSide, w["offSide"], where + ".offSide");
            Exact(weapon.BraceLead, w["braceLead"], where + ".braceLead");
            Exact(weapon.ChokeLead, w["chokeLead"], where + ".chokeLead");
            Assert.That(strokeName(weapon.GripStroke), Is.EqualTo(IsU(w["gripStroke"]) ? "u" : w["gripStroke"].IsString ? w["gripStroke"].Text() : Js.NumberToString(w["gripStroke"].Number())), where + ".gripStroke");
        }

        [Test]
        public void StepPoleGripScenarios()
        {
            DataNode scenarios = Golden["stepPoleGrip"];
            for (int s = 0; s < scenarios.Count; s++)
            {
                DataNode scenario = scenarios[s];
                var specs = new HelperSpecs();
                StyleSpec style = IsU(scenario["style"]) ? null : WeaponsFixture.M.Styles[scenario["style"].Text()];
                var strokes = new List<FakeStroke>();
                var fighter = new FakePoleFighter();
                var weapon = new FakePoleWeapon();
                DataNode steps = scenario["steps"];
                for (int i = 0; i < steps.Count; i++)
                {
                    DataNode step = steps[i];
                    string where = scenario["name"].Text() + "[" + i + "]";
                    FakeStroke stroke = null;
                    if (!step["stroke"].IsNull)
                    {
                        int at = (int)step["stroke"].Number();
                        while (strokes.Count <= at) strokes.Add(new FakeStroke(0, WeaponsFixture.M.All[step["move"].Text()]));
                        stroke = strokes[at];
                        stroke.T = D(step["t"]);
                    }
                    fighter.Yaw = D(step["yaw"]);
                    // The weapon as the step found it: what the last step left, then what was set from outside (checked against the record).
                    Load(weapon, step["weapon"], specs, new List<FakeStroke>(strokes), stroke);
                    PoleGrip.StepPoleGrip(specs.PoleSpecs, specs.Maker, fighter, weapon, stroke, style, D(step["h"]));
                    WeaponIs(weapon, step["after"], specs, where, g => g == null ? "u" : Js.NumberToString(strokes.IndexOf((FakeStroke)g)));
                }
            }
        }

        [Test]
        public void StepPoleGripFromFights()
        {
            var specs = new HelperSpecs();
            DataNode list = Golden["fights"]["stepPoleGrip"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                DataNode before = e[0];
                string where = "fights.stepPoleGrip[" + i + "]";
                var fighter = new FakePoleFighter { Yaw = D(before["yaw"]) };
                FakeStroke stroke = null;
                if (!before["stroke"].IsNull)
                {
                    DataNode st = before["stroke"];
                    stroke = new FakeStroke(D(st["t"]), new MoveSpec { Duration = Opt(st["duration"]), Lead = Opt(st["lead"]), From = IsU(st["fromDir"]) ? null : new MovePlace { Dir = Vec(st["fromDir"]) } });
                }
                StyleSpec style = IsU(before["style"]) ? null : new StyleSpec { WeaponGuard = new StyleWeaponGuard { Lead = Opt(before["guardLead"]) } };
                var weapon = new FakePoleWeapon();
                Load(weapon, before["weapon"], specs, new List<FakeStroke>(), stroke);
                PoleGrip.StepPoleGrip(specs.PoleSpecs, specs.Maker, fighter, weapon, stroke, style, D(e[1]));
                WeaponIs(weapon, e[2], specs, where, g => g == null ? "u" : g == stroke ? "same" : "other");
            }
        }

        [Test]
        public void StepPoleGripLeavesOtherWeaponsAlone()
        {
            var specs = new HelperSpecs();
            DataNode nothing = Golden["stepPoleGripNothing"];
            for (int i = 0; i < nothing.Count; i++) Assert.That(nothing[i].Bool(), Is.True);
            PoleGrip.StepPoleGrip(specs.PoleSpecs, specs.Maker, new FakePoleFighter(), null, null, null, 1);
            var katana = new FakePoleWeapon { Spec = specs.Spec("w:katana") };
            PoleGrip.StepPoleGrip(specs.PoleSpecs, specs.Maker, new FakePoleFighter(), katana, null, null, 1);
            Assert.That(ReferenceEquals(katana.Spec, specs.Spec("w:katana")) && katana.GripBase == null && katana.Grip == null && specs.PoleSpecs.Count == 0, Is.True);
        }

        [Test]
        public void SlidingHandAlong()
        {
            var specs = new HelperSpecs();
            DataNode list = Golden["slidingHandAlong"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                string where = "slidingHandAlong[" + i + "] " + e[0].Text();
                var weapon = new FakePoleWeapon { Spec = specs.Spec(e[0].Text()), OffSide = Opt(e[1]) };
                Exact(PoleGrip.SlidingHandAlong(weapon, D(e[2]), D(e[3]), D(e[4])), e[5], where);
                Exact(weapon.OffSide, e[6], where + ".offSide");
            }
            DataNode fights = Golden["fights"]["slidingHandAlong"];
            for (int i = 0; i < fights.Count; i++)
            {
                DataNode e = fights[i];
                string where = "fights.slidingHandAlong[" + i + "]";
                var weapon = new FakePoleWeapon { Spec = specs.Spec(e[0]["spec"].Text()), OffSide = Opt(e[0]["offSide"]) };
                Exact(PoleGrip.SlidingHandAlong(weapon, D(e[1]), D(e[2]), D(e[3])), e[4], where);
                Exact(weapon.OffSide, e[5], where + ".offSide");
            }
        }

        [Test]
        public void OffHandSideAndGripDrawing()
        {
            var specs = new HelperSpecs();
            DataNode list = Golden["offHandSide"];
            for (int i = 0; i < list.Count; i++)
            {
                DataNode e = list[i];
                var weapon = new FakePoleWeapon { GripBase = specs.Spec(e[0].Text()), OffSide = Opt(e[1]) };
                Exact(PoleGrip.OffHandSide(weapon), e[2], "offHandSide[" + i + "]");
            }
            Exact(PoleGrip.OffHandSide(null), Golden["offHandSideNull"][0], "offHandSide(undefined)");
            DataNode fights = Golden["fights"]["offHandSide"];
            for (int i = 0; i < fights.Count; i++)
            {
                DataNode e = fights[i];
                var weapon = new FakePoleWeapon { GripBase = IsU(e[0]) ? null : specs.Spec("w:staff"), OffSide = Opt(e[1]) };
                Exact(PoleGrip.OffHandSide(weapon), e[2], "fights.offHandSide[" + i + "]");
            }
            DataNode drawing = Golden["gripDrawing"];
            for (int i = 0; i < drawing.Count; i++)
            {
                DataNode e = drawing[i];
                var weapon = new FakePoleWeapon { GripBase = specs.Spec(e[0].Text()), Grip = new Grip { Lead = D(e[1]), Flipped = e[2].Bool() } };
                GripDrawingResult r = PoleGrip.GripDrawing(weapon);
                Assert.That(r.Flipped, Is.EqualTo(e[3].Bool()), "gripDrawing[" + i + "].flipped");
                Exact(r.Shift, e[4], "gripDrawing[" + i + "].shift");
            }
            DataNode none = Golden["gripDrawingNone"];
            for (int i = 0; i < none.Count; i++) Assert.That(none[i].IsNull, Is.True);
            Assert.That(PoleGrip.GripDrawing(null), Is.Null);
            Assert.That(PoleGrip.GripDrawing(new FakePoleWeapon { Spec = specs.Spec("w:staff") }), Is.Null);
        }

        // ---- jump.js ------------------------------------------------------------------------------------------------------------------------------

        private sealed class JumpWorld
        {
            private readonly List<FakeJumpBody> _bodies = new List<FakeJumpBody>();

            public JumpWorld()
            {
                DataNode bodies = Golden["bodies"];
                for (int i = 0; i < bodies.Count; i++)
                {
                    DataNode b = bodies[i];
                    _bodies.Add(new FakeJumpBody
                    {
                        MuscleForce = Vec(b["muscleForce"]), MotorForce = Vec(b["motorForce"]), Masses = Vec(b["masses"]), TopSpeed = Vec(b["topSpeed"]),
                        Thigh = D(b["thigh"]), Shank = D(b["shank"]), Joints = Opt(b["joints"]), GearFoot = Opt(b["gearFoot"]), Aerobic = Opt(b["aerobic"]), BoneDensity = Opt(b["boneDensity"]),
                    });
                }
            }

            public FakeJumpBody Body(DataNode index) => _bodies[(int)index.Number()];

            /// <summary>A fighter as the golden's `{ body, cache, wading }` (cache: his jumpBody where it is of this body, values as they were).</summary>
            public FakeJumpFighter Fighter(DataNode n)
            {
                var fighter = new FakeJumpFighter { Body = Body(n["body"]) };
                if (!IsU(n["cache"]))
                {
                    DataNode c = n["cache"];
                    fighter.JumpBody = new JumpBodyCache { Body = fighter.Body, LegForce = D(c["legForce"]), Shortening = D(c["shortening"]), LegLength = D(c["legLength"]), MassKg = D(c["massKg"]), Joints = D(c["joints"]), Foot = D(c["foot"]) };
                }
                if (!IsU(n["wading"])) fighter.Wading = new FakeWading { Jump = Opt(n["wading"]["jump"]) };
                return fighter;
            }
        }

        private static void CacheIs(JumpBodyCache actual, DataNode expected, string where)
        {
            Exact(actual.LegForce, expected["legForce"], where + ".legForce");
            Exact(actual.Shortening, expected["shortening"], where + ".shortening");
            Exact(actual.LegLength, expected["legLength"], where + ".legLength");
            Exact(actual.MassKg, expected["massKg"], where + ".massKg");
            Exact(actual.Joints, expected["joints"], where + ".joints");
            Exact(actual.Foot, expected["foot"], where + ".foot");
        }

        private static void ModelIs(JumpModel actual, DataNode expected, string where)
        {
            Exact(actual.V, expected["v"], where + ".v");
            Exact(actual.Height, expected["height"], where + ".height");
            Exact(actual.Flight, expected["flight"], where + ".flight");
            Exact(actual.Force, expected["force"], where + ".force");
            Exact(actual.Push, expected["push"], where + ".push");
            Exact(actual.Cost, expected["cost"], where + ".cost");
            Assert.That(actual.Can, Is.EqualTo(expected["can"].Bool()), where + ".can");
        }

        private static void LandingIs(JumpLandingResult a, DataNode e, string where, Tally tally)
        {
            Close(a.Speed, e["speed"], where + ".speed", tally);
            Close(a.Force, e["force"], where + ".force", tally);
            Close(a.KN, e["kN"], where + ".kN", tally);
            Close(a.Ratio, e["ratio"], where + ".ratio", tally);
            Close(a.Dip, e["dip"], where + ".dip", tally);
            Close(a.Seconds, e["seconds"], where + ".seconds", tally);
            Assert.That(a.Buckle, Is.EqualTo(e["buckle"].Bool()), where + ".buckle");
            Assert.That(a.Stumble, Is.EqualTo(e["stumble"].Bool()), where + ".stumble");
            Assert.That(a.Fall, Is.EqualTo(e["fall"].Bool()), where + ".fall");
            Close(a.LegDamage, e["legDamage"], where + ".legDamage", tally);
            Close(a.Bruise, e["bruise"], where + ".bruise", tally);
            Close(a.Fracture, e["fracture"], where + ".fracture", tally);
            Close(a.FractureFrom, e["fractureFrom"], where + ".fractureFrom", tally);
            Close(a.Trunk, e["trunk"], where + ".trunk", tally);
            Close(a.Stamina, e["stamina"], where + ".stamina", tally);
            Close(a.Recover, e["recover"], where + ".recover", tally);
        }

        [Test]
        public void JumpBody()
        {
            var world = new JumpWorld();
            DataNode list = Golden["jumpBody"];
            for (int i = 0; i < list.Count; i++)
            {
                JumpBodyCache cache = Jump.JumpBody(C, world.Body(list[i][0]));
                Assert.That(cache.Body, Is.Null);
                CacheIs(cache, list[i][1], "jumpBody[" + i + "]");
            }
        }

        [Test]
        public void JumpOf()
        {
            var world = new JumpWorld();
            foreach (DataNode list in new[] { Golden["jumpOf"], Golden["fights"]["jumpOf"] }) // js-for-of
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = list[i];
                    string where = list.Path + "[" + i + "]";
                    FakeJumpFighter fighter = world.Fighter(e[0]);
                    JumpBodyCache had = fighter.JumpBody;
                    ModelIs(Jump.JumpOf(C, fighter, Legs(e[1]), Opt(e[2]), Opt(e[3])), e[4], where);
                    Assert.That(fighter.JumpBody, Is.Not.Null, where + ": cached");
                    Assert.That(ReferenceEquals(fighter.JumpBody.Body, fighter.Body), Is.True, where + ": cached for his body");
                    if (had != null) Assert.That(ReferenceEquals(fighter.JumpBody, had), Is.True, where + ": the cache kept");
                }
            }
        }

        [Test]
        public void JumpLanding()
        {
            var world = new JumpWorld();
            var tally = new Tally();
            foreach (DataNode list in new[] { Golden["jumpLanding"], Golden["fights"]["jumpLanding"] }) // js-for-of
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = list[i];
                    LandingIs(Jump.JumpLanding(C, world.Fighter(e[0]), D(e[1]), Legs(e[2]), Opt(e[3])), e[4], list.Path + "[" + i + "]", tally);
                }
            }
            Report("jumpLanding", tally);
        }

        [Test]
        public void JumpBodyCacheIsKeptForTheSameBodyAndMadeAgainForAnother()
        {
            var world = new JumpWorld();
            DataNode e = Golden["jumpCache"][0];
            var fighter = new FakeJumpFighter { Body = world.Body(e["body"]) };
            ModelIs(Jump.JumpOf(C, fighter), e["first"], "first");
            JumpBodyCache cache = fighter.JumpBody;
            CacheIs(cache, e["cache"], "cache");
            fighter.JumpBody = new JumpBodyCache { Body = cache.Body, LegForce = cache.LegForce * 0.5, Shortening = cache.Shortening, LegLength = cache.LegLength, MassKg = cache.MassKg, Joints = cache.Joints, Foot = cache.Foot };
            JumpBodyCache halved = fighter.JumpBody;
            ModelIs(Jump.JumpOf(C, fighter), e["kept"], "kept");
            Assert.That(ReferenceEquals(fighter.JumpBody, halved) == e["keptSame"].Bool(), Is.True);
            fighter.JumpBody = new JumpBodyCache { Body = new FakeJumpBody(), LegForce = cache.LegForce, Shortening = cache.Shortening, LegLength = cache.LegLength, MassKg = cache.MassKg, Joints = cache.Joints, Foot = cache.Foot };
            ModelIs(Jump.JumpOf(C, fighter), e["remade"], "remade");
            Assert.That(ReferenceEquals(fighter.JumpBody.Body, fighter.Body), Is.EqualTo(e["remadeOfBody"].Bool()));
        }

        [Test]
        public void WadeFactor()
        {
            DataNode list = Golden["wadeFactor"];
            var cases = new OrderedMap<string, FakeJumpFighter>
            {
                ["null"] = null,
                ["undefined"] = null,
                ["{}"] = new FakeJumpFighter(),
                ["gear"] = new FakeJumpFighter { Wading = new FakeWading() },
                ["0.3"] = new FakeJumpFighter { Wading = new FakeWading { Jump = 0.3 } },
                ["NaN"] = new FakeJumpFighter { Wading = new FakeWading { Jump = double.NaN } },
                ["string"] = new FakeJumpFighter { Wading = new FakeWading { Jump = null } },
                ["0"] = new FakeJumpFighter { Wading = new FakeWading { Jump = 0 } },
            };
            for (int i = 0; i < list.Count; i++) Exact(Jump.WadeFactor(C, cases[list[i][0].Text()]), list[i][1], "wadeFactor " + list[i][0].Text());
        }

        [Test]
        public void JumpBlocked()
        {
            foreach (DataNode list in new[] { Golden["jumpBlocked"], Golden["fights"]["jumpBlocked"] }) // js-for-of
            {
                for (int i = 0; i < list.Count; i++)
                {
                    DataNode e = list[i];
                    FakeJumpFighter fighter = null;
                    if (!IsU(e[0]))
                    {
                        DataNode f = e[0];
                        var flags = new List<string>();
                        for (int k = 0; k < f["flags"].Count; k++) flags.Add(f["flags"][k].Text());
                        fighter = new FakeJumpFighter
                        {
                            State = Str(f["state"]), Jump = flags.Contains("jump"), Air = flags.Contains("air"), Crawling = flags.Contains("crawling"), Mount = flags.Contains("mount"),
                            Netted = flags.Contains("netted"), Pain = flags.Contains("pain"), Clinch = flags.Contains("clinch"), Pin = flags.Contains("pin"), Pickup = flags.Contains("pickup"),
                            Finisher = flags.Contains("finisher"), Kneel = flags.Contains("kneel"), Tending = flags.Contains("tending"), Punch = flags.Contains("punch"),
                            Stagger = Opt(f["stagger"]), Dazed = Opt(f["dazed"]), JumpReadyAt = Opt(f["jumpReadyAt"]),
                        };
                    }
                    Assert.That(Jump.JumpBlocked(fighter, D(e[1])), Is.EqualTo(Str(e[2])), list.Path + "[" + i + "]");
                }
            }
        }
    }
}
