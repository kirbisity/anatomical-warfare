using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// handling.js, stancefit.js and crowdgrid.js against the JS (Tools~/golden/handling-stancefit-crowd.mjs -> Tests/Golden/handling-stancefit-crowd.json).
    /// Every export, over the inputs the callers pass (every weapon and make against real bodies, every style's stance, the callers' looks over two fights' hips)
    /// and the edges. EXACT (float64 bits; strings, booleans equal; identity by reference where the JS hands out an input's own object, or one object twice):
    /// everything with no transcendental on its path: HANDLING and STANCE_FIT and CROWD_GRID, holdLoad, drawTime, a bow's speed, reloadSeconds, canSpan, canHold
    /// of a non-bow, armForce, armKg, armHold, guardHeight, freshShare, and every crowdgrid result (hypot is V8's own, JsMath.Hypot).
    /// TOLERANT (1e-9 relative, floor 1e-12; System.Math's pow and sin need not equal V8's last bit): the values through a pow or a sin: drawShares (draw, drawEnergy,
    /// pow with a fractional exponent) and a bow's handling.draw and drawEnergy, a non-bow's handling.speed (pow(x, 2): bit-identical in all 4,500 cases here),
    /// stanceAbility.legs and .kick (pow of joints), fitStance.crouch and .weight (through legs), kickCeiling (sin). Each such check writes how many of its
    /// values came out bit-identical (about 99% of them).
    /// </summary>
    public class HandlingStanceFitCrowdGoldenTests
    {
        private static readonly DataNode Golden = SimFiles.Golden("handling-stancefit-crowd");

        // ---- tokens: a packed row is "a|b|c": a number "<JS text> <bits hex>", u undefined, n null, 1/0 a boolean ----

        private static string[] Tok(string packed) => packed.Split('|');

        private static bool IsU(string token) => token == "u" || token == "n";

        private static long BitsOf(string token)
        {
            string[] parts = token.Split(' ');
            long bits = long.Parse(parts[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
            Assert.That(SimFiles.Canonical(Js.ParseNumber(parts[0])), Is.EqualTo(SimFiles.Canonical(BitConverter.Int64BitsToDouble(bits))), "golden text " + token + " does not parse to its bits");
            return SimFiles.Canonical(BitConverter.Int64BitsToDouble(bits));
        }

        private static double Dbl(string token) => IsU(token) ? double.NaN : BitConverter.Int64BitsToDouble(BitsOf(token));

        private static double Dbl(DataNode node) => node.IsString && node.Text() == "u" ? double.NaN : SimFiles.Double(node);

        private static string Show(double x) => Js.ToFixed(x, 17);

        private sealed class Tally
        {
            public int Compared;
            public int Identical;
        }

        private static void Exact(double actual, string token, string where)
        {
            if (IsU(token)) { Assert.Fail(where + ": " + Show(actual) + " vs " + token); return; }
            Assert.That(SimFiles.Canonical(actual), Is.EqualTo(BitsOf(token)), where + ": " + Show(actual) + " vs " + token);
        }

        private static void Exact(double? actual, string token, string where)
        {
            if (IsU(token)) { Assert.That(actual, Is.Null, where + ": " + (actual.HasValue ? Show(actual.Value) : "null") + " vs " + token); return; }
            Assert.That(actual.HasValue, Is.True, where + ": null vs " + token);
            Exact(actual.Value, token, where);
        }

        private static void Close(double actual, string token, string where, Tally tally)
        {
            if (IsU(token)) { Assert.Fail(where + ": " + Show(actual) + " vs " + token); return; }
            double want = BitConverter.Int64BitsToDouble(BitsOf(token));
            tally.Compared++;
            if (SimFiles.Canonical(actual) == SimFiles.Canonical(want)) { tally.Identical++; return; }
            if (double.IsNaN(actual) || double.IsNaN(want) || double.IsInfinity(actual) || double.IsInfinity(want)) { Assert.Fail(where + ": " + Show(actual) + " vs " + token); return; }
            double tolerance = Math.Max(1e-12, 1e-9 * Math.Abs(want));
            Assert.That(Math.Abs(actual - want), Is.LessThanOrEqualTo(tolerance), where + ": " + Show(actual) + " vs " + token);
        }

        private static void Close(double? actual, string token, string where, Tally tally)
        {
            if (IsU(token)) { Assert.That(actual, Is.Null, where); return; }
            Assert.That(actual.HasValue, Is.True, where + ": null vs " + token);
            Close(actual.Value, token, where, tally);
        }

        private static string Flag(bool value) => value ? "1" : "0";

        private static StanceBodyFake Body(string name) => StanceBodyFake.From(Golden["bodies"][name]);

        private static void Report(string name, Tally tally) => TestContext.Out.WriteLine(name + ": " + tally.Identical + " of " + tally.Compared + " compared values bit-identical");

        // ---- the tables ----

        [Test]
        public void HandlingTableIsTheSource()
        {
            DataNode t = Golden["handling"]["table"];
            var h = new HandlingTable();
            var keys = new List<string>();
            foreach (var m in t.Members) keys.Add(m.Key); // js-for-of
            DataNode order = Golden["handling"]["keys"];
            Assert.That(keys.Count, Is.EqualTo(order.Count));
            for (int i = 0; i < keys.Count; i++) Assert.That(keys[i], Is.EqualTo(order[i].Text()));
            foreach (var m in t.Members) Exact(HandlingValue(h, m.Key), m.Value.Text(), "HANDLING." + m.Key); // js-for-of
        }

        private static double HandlingValue(HandlingTable h, string key)
        {
            switch (key)
            {
                case "referenceArmN": return h.ReferenceArmN;
                case "holdLever": return h.HoldLever;
                case "holdShare": return h.HoldShare;
                case "secondHand": return h.SecondHand;
                case "inertiaWeight": return h.InertiaWeight;
                case "minSpeed": return h.MinSpeed;
                case "maxSpeed": return h.MaxSpeed;
                case "drawPerArmN": return h.DrawPerArmN;
                case "minDraw": return h.MinDraw;
                case "drawEase": return h.DrawEase;
                case "drawSlowest": return h.DrawSlowest;
                case "drawQuickest": return h.DrawQuickest;
                case "referencePullN": return h.ReferencePullN;
                case "spanQuickest": return h.SpanQuickest;
                default: throw new ArgumentException("HANDLING." + key);
            }
        }

        private static void SetHandling(HandlingTable h, string key, double value)
        {
            switch (key)
            {
                case "referenceArmN": h.ReferenceArmN = value; return;
                case "holdLever": h.HoldLever = value; return;
                case "inertiaWeight": h.InertiaWeight = value; return;
                case "minSpeed": h.MinSpeed = value; return;
                case "drawPerArmN": h.DrawPerArmN = value; return;
                case "drawEase": h.DrawEase = value; return;
                case "referencePullN": h.ReferencePullN = value; return;
                case "spanQuickest": h.SpanQuickest = value; return;
                default: throw new ArgumentException("perturbed HANDLING." + key);
            }
        }

        [Test]
        public void StanceFitTableIsTheSource()
        {
            DataNode t = Golden["stancefit"]["table"];
            var s = new StanceFitTable();
            Exact(s.Legs.Reference, t["legs"]["reference"].Text(), "legs.reference");
            Exact(s.Legs.Full, t["legs"]["full"].Text(), "legs.full");
            Exact(s.Legs.Free, t["legs"]["free"].Text(), "legs.free");
            Exact(s.JointPower, t["jointPower"].Text(), "jointPower");
            Exact(s.Arms.Full, t["arms"]["full"].Text(), "arms.full");
            Exact(s.GuardDrop, t["guardDrop"].Text(), "guardDrop");
            Exact(s.Spent, t["spent"].Text(), "spent");
            Exact(s.Kick.Lift, t["kick"]["lift"].Text(), "kick.lift");
            Exact(s.Kick.Trained[0], t["kick"]["trained"][0].Text(), "kick.trained[0]");
            Exact(s.Kick.Trained[1], t["kick"]["trained"][1].Text(), "kick.trained[1]");
            Assert.That(s.Kick.Trained.Length, Is.EqualTo(t["kick"]["trained"].Count));
            Exact(s.Kick.LegsFull, t["kick"]["legsFull"].Text(), "kick.legsFull");
            Exact(s.Kick.Least, t["kick"]["least"].Text(), "kick.least");
            StanceFitTable copy = s.Clone();
            copy.Kick.Trained[0] = 9;
            copy.Legs.Full = 9;
            Assert.That(s.Kick.Trained[0], Is.EqualTo(0.15), "a clone shares nothing");
            Assert.That(s.Legs.Full, Is.EqualTo(0.75));
        }

        [Test]
        public void CrowdGridTableIsTheSource()
        {
            DataNode t = Golden["crowd"]["table"];
            var c = new CrowdGridTable();
            Assert.That(c.Enabled, Is.EqualTo(t["enabled"].Bool()));
            Exact(c.Slack, t["slack"].Text(), "slack");
            Exact(c.Cell, t["cell"].Text(), "cell");
            Assert.That(t["keys"].Text(), Is.EqualTo("enabled,slack,cell"));
        }

        // ---- handling.js ----

        private static string KeysOf(string code) => code == "plain" ? "canHold,holdLoad,speed,draw,drawTime" : code == "bow" ? "canHold,holdLoad,speed,draw,drawEnergy,drawTime" : "canHold,holdLoad,speed,draw,drawTime,canSpan,reloadSeconds";

        private static void CheckHandling(Handling r, string packed, string where, Tally tally)
        {
            string[] t = Tok(packed);
            Assert.That(string.Join(",", HandlingFns.KeysOf(r)), Is.EqualTo(KeysOf(t[0])), where + ": keys");
            Assert.That(Flag(r.CanHold), Is.EqualTo(t[1]), where + ": canHold");
            Exact(r.HoldLoad, t[2], where + ".holdLoad");
            if (t[0] == "bow") Exact(r.Speed, t[3], where + ".speed"); else Close(r.Speed, t[3], where + ".speed", tally); // (a bow's is 1 / drawTime; the rest go through inertia's pow)
            Close(r.Draw, t[4], where + ".draw", tally);
            Close(r.DrawEnergy, t[5], where + ".drawEnergy", tally);
            Exact(r.DrawTime, t[6], where + ".drawTime");
            if (t[7] == "u") Assert.That(r.CanSpan, Is.Null, where + ": canSpan");
            else Assert.That(r.CanSpan.HasValue && Flag(r.CanSpan.Value) == t[7], Is.True, where + ": canSpan");
            Exact(r.ReloadSeconds, t[8], where + ".reloadSeconds");
        }

        private static IHandlingSpec SpecOf(string name) => HandlingSpec.Of(WeaponsFixture.Spec(name));

        private static void RunHandlingCases(HandlingTable h, DataNode cases, string bodyName, string label, Tally tally)
        {
            StanceBodyFake body = Body(bodyName);
            foreach (var m in cases.Members) // js-for-of
            {
                string where = label + bodyName + " x " + m.Key;
                string expected = m.Value.Text();
                IHandlingSpec spec = SpecOf(m.Key);
                if (expected.StartsWith("threw:", StringComparison.Ordinal)) { Assert.That(() => HandlingFns.HandlingOf(h, body, spec), Throws.Exception, where); continue; }
                CheckHandling(HandlingFns.HandlingOf(h, body, spec), expected, where, tally);
            }
        }

        [Test]
        public void HandlingOverEveryWeaponAndBody()
        {
            var tally = new Tally();
            DataNode cases = Golden["handling"]["cases"];
            int n = 0;
            foreach (var m in cases.Members) // js-for-of
            {
                RunHandlingCases(new HandlingTable(), m.Value, m.Key, "handling ", tally);
                n++;
            }
            Assert.That(n, Is.GreaterThan(20));
            Report("handling", tally);
        }

        [Test]
        public void HandlingPerturbedAsTheOracleDoes()
        {
            var tally = new Tally();
            DataNode list = Golden["handling"]["perturbed"];
            for (int i = 0; i < list.Count; i++)
            {
                HandlingTable h = new HandlingTable().Clone();
                string key = list[i]["key"].Text();
                SetHandling(h, key, SimFiles.Double(list[i]["value"]));
                foreach (var m in list[i]["cases"].Members) RunHandlingCases(h, m.Value, m.Key, "HANDLING." + key + " ", tally); // js-for-of
            }
            Assert.That(list.Count, Is.GreaterThan(4));
            Report("handling perturbed", tally);
        }

        [Test]
        public void DrawSharesOverPulls()
        {
            var tally = new Tally();
            DataNode pulls = Golden["handling"]["drawSharesPulls"];
            int specs = 0;
            foreach (var m in Golden["handling"]["drawShares"].Members) // js-for-of
            {
                IHandlingSpec spec = SpecOf(m.Key);
                specs++;
                for (int i = 0; i < pulls.Count; i++)
                {
                    string where = "drawShares " + m.Key + " @ " + pulls[i].Text();
                    string[] t = Tok(m.Value[i].Text());
                    DrawSharesResult r = HandlingFns.DrawShares(spec, SimFiles.Double(pulls[i]));
                    Close(r.Draw, t[0], where + ".draw", tally);
                    Close(r.DrawEnergy, t[1], where + ".drawEnergy", tally);
                    Assert.That(t[2], Is.EqualTo("draw,drawEnergy"), where);
                }
            }
            Assert.That(specs, Is.GreaterThan(5));
            Report("drawShares", tally);
        }

        [Test]
        public void CrossbowSpanOverPulls()
        {
            var h = new HandlingTable();
            var tally = new Tally();
            DataNode pulls = Golden["handling"]["drawSharesPulls"];
            int specs = 0;
            foreach (var m in Golden["handling"]["crossbowSpan"].Members) // js-for-of
            {
                IHandlingShot shot = SpecOf(m.Key).Shot;
                specs++;
                for (int i = 0; i < pulls.Count; i++)
                {
                    string where = "crossbowSpan " + m.Key + " @ " + pulls[i].Text();
                    string expected = m.Value[i].Text();
                    double pull = SimFiles.Double(pulls[i]);
                    if (expected.StartsWith("threw:", StringComparison.Ordinal)) { Assert.That(() => HandlingFns.CrossbowSpan(h, shot, pull), Throws.Exception, where); continue; }
                    string[] t = Tok(expected);
                    CrossbowSpanResult r = HandlingFns.CrossbowSpan(h, shot, pull);
                    Assert.That(Flag(r.CanSpan), Is.EqualTo(t[0]), where + ".canSpan");
                    Exact(r.ReloadSeconds, t[1], where + ".reloadSeconds");
                    Assert.That(t[2], Is.EqualTo("canSpan,reloadSeconds"), where);
                }
            }
            Assert.That(specs, Is.GreaterThan(5));
            Report("crossbowSpan", tally);
        }

        // ---- stancefit.js ----

        /// <summary>
        /// A stance of the golden as the census Stance, the one class of every stance (engine-review RULING-6): a core number the golden marks "u"
        /// (the JS object lacks the key) is NaN, the codec's convention for an absent census double, and its own keys are its key log (so a key
        /// held NaN, edge:nan's, is held: fitStance's `guardHeight ?? 0` keeps it NaN).
        /// </summary>
        private static Stance StanceOf(DataNode v)
        {
            bool Held(string key) => !(v[key].IsString && v[key].Text() == "u");
            double Number(string key) => Held(key) ? SimFiles.Double(v[key]) : double.NaN;
            var stance = new Stance
            {
                Blade = Number("blade"), Crouch = Number("crouch"), Width = Number("width"), Lean = Number("lean"), GuardHeight = Number("guardHeight"),
                Weight = Held("weight") ? SimFiles.Double(v["weight"]) : (double?)null,
                Guard = v["hasGuard"].Bool() ? new Guard() : null,
                Lunge = v["hasLunge"].Bool() ? new Lunge() : null,
            };
            var keys = new List<string>();
            foreach (string key in new[] { "blade", "crouch", "width", "lean", "guardHeight", "weight" }) if (Held(key)) keys.Add(key); // js-for-of
            if (stance.Guard != null) keys.Add("guard");
            if (stance.Lunge != null) keys.Add("lunge");
            stance.JsKeysFrom(keys.ToArray());
            return stance;
        }

        /// <summary>A core number of a stance (a census double): "u" (the key absent) reads NaN, the codec's convention; else as Close.</summary>
        private static void CloseOrAbsent(double actual, string token, string where, Tally tally)
        {
            if (token == "u") { Assert.That(double.IsNaN(actual), Is.True, where + ": " + Show(actual) + " vs u (absent: NaN)"); return; }
            Close(actual, token, where, tally);
        }

        /// <summary>A core number of a stance (a census double): "u" (the key absent) reads NaN, the codec's convention; else as Exact.</summary>
        private static void ExactOrAbsent(double actual, string token, string where)
        {
            if (token == "u") { Assert.That(double.IsNaN(actual), Is.True, where + ": " + Show(actual) + " vs u (absent: NaN)"); return; }
            Exact(actual, token, where);
        }

        [Test]
        public void FreshShareOverStaminas()
        {
            var t = new StanceFitTable();
            DataNode staminas = Golden["stancefit"]["staminas"];
            DataNode expected = Golden["stancefit"]["freshShare"];
            var tally = new Tally();
            for (int i = 0; i < staminas.Count; i++)
            {
                double got = staminas[i].IsString && staminas[i].Text() == "u" ? StanceFitFns.FreshShare(t) : StanceFitFns.FreshShare(t, SimFiles.Double(staminas[i]));
                Exact(got, expected[i].Text(), "freshShare(" + (staminas[i].IsString ? "undefined" : staminas[i].Text()) + ")");
            }
            Report("freshShare", tally);
        }

        [Test]
        public void StanceAbilityArmHoldKickCeilingAndFitStance()
        {
            var t = new StanceFitTable();
            var tally = new Tally();
            DataNode staminas = Golden["stancefit"]["staminas"];
            DataNode held = Golden["stancefit"]["held"];
            DataNode stances = Golden["stancefit"]["stances"];
            int fits = 0;
            foreach (var m in Golden["stancefit"]["cases"].Members) // js-for-of
            {
                string name = m.Key;
                DataNode c = m.Value;
                StanceBodyFake body = Body(name);
                string ability = c["ability"].Text();
                if (ability.StartsWith("threw:", StringComparison.Ordinal)) Assert.That(() => StanceFitFns.StanceAbility(t, body), Throws.Exception, name);
                else
                {
                    string[] a = Tok(ability);
                    StanceFitValue fit = StanceFitFns.StanceAbility(t, body);
                    Close(fit.Legs, a[0], name + " ability.legs", tally);
                    Exact(fit.ArmForce, a[1], name + " ability.armForce");
                    Exact(fit.ArmKg, a[2], name + " ability.armKg");
                    Close(fit.Kick, a[3], name + " ability.kick", tally);
                    Assert.That(a[4], Is.EqualTo("legs,armForce,armKg,kick"), name);
                    Assert.That(ReferenceEquals(StanceFitFns.StanceAbility(t, body), fit), Is.EqualTo(c["again"].Bool()), name + ": the second call hands out the one object");
                }
                for (int hi = 0; hi < held.Count; hi++)
                {
                    string[] row = Tok(c["armHold"][hi].Text());
                    for (int si = 0; si < staminas.Count; si++)
                    {
                        string where = name + " armHold(held " + hi + ", stamina " + si + ")";
                        bool heldU = held[hi].IsString && held[hi].Text() == "u";
                        bool stU = staminas[si].IsString && staminas[si].Text() == "u";
                        double heldKg = heldU ? 0 : SimFiles.Double(held[hi]);
                        double stamina = stU ? 1 : SimFiles.Double(staminas[si]);
                        if (row[si].StartsWith("threw:", StringComparison.Ordinal)) { Assert.That(() => StanceFitFns.ArmHold(t, body, heldKg, stamina), Throws.Exception, where); continue; }
                        Exact(StanceFitFns.ArmHold(t, body, heldKg, stamina), row[si], where);
                    }
                }
                string[] kicks = Tok(c["kick"].Text());
                double?[] lengths = { null, 0, 0.45, double.NaN, -1, double.PositiveInfinity };
                for (int ki = 0; ki < lengths.Length; ki++)
                {
                    string where = name + " kickCeiling(length " + ki + ")";
                    double? length = lengths[ki];
                    if (kicks[ki].StartsWith("threw:", StringComparison.Ordinal)) { Assert.That(() => StanceFitFns.KickCeiling(t, body, length), Throws.Exception, where); continue; }
                    Close(StanceFitFns.KickCeiling(t, body, length), kicks[ki], where, tally);
                }
                if (!c.Has("fit")) continue;
                foreach (var f in c["fit"].Members) // js-for-of
                {
                    Stance stance = StanceOf(stances[f.Key]);
                    for (int si = 0; si < staminas.Count; si++)
                    {
                        string where = name + " fitStance(" + f.Key + ", stamina " + si + ")";
                        bool stU = staminas[si].IsString && staminas[si].Text() == "u";
                        double stamina = stU ? 1 : SimFiles.Double(staminas[si]);
                        string expected = f.Value[si].Text();
                        if (expected.StartsWith("threw:", StringComparison.Ordinal)) { Assert.That(() => StanceFitFns.FitStance(t, stance, body, stamina), Throws.Exception, where); continue; }
                        string[] e = Tok(expected);
                        Stance r = StanceFitFns.FitStance(t, stance, body, stamina);
                        Assert.That(Flag(ReferenceEquals(r, stance)), Is.EqualTo(e[0]), where + ": returns the stance itself");
                        CloseOrAbsent(r.Crouch, e[1], where + ".crouch", tally);
                        Close(r.Weight, e[2], where + ".weight", tally);
                        ExactOrAbsent(r.GuardHeight, e[3], where + ".guardHeight");
                        Assert.That(Flag(ReferenceEquals(r.Guard, stance.Guard)), Is.EqualTo(e[4]), where + ": guard shared");
                        Assert.That(Flag(ReferenceEquals(r.Lunge, stance.Lunge)), Is.EqualTo(e[5]), where + ": lunge shared");
                        // (The keys of a copy, e[6]: crouch, weight and guardHeight are all it can add; checked above by value.)
                        fits++;
                    }
                }
            }
            Assert.That(fits, Is.GreaterThan(1000));
            Report("stancefit", tally);
        }

        [Test]
        public void FitStanceOfNoStanceIsTheNoStance()
        {
            DataNode none = Golden["stancefit"]["noStance"];
            Assert.That(none[0].Text(), Is.EqualTo("u"));
            Assert.That(none[1].Text(), Is.EqualTo("null"));
            Assert.That(StanceFitFns.FitStance(new StanceFitTable(), null, Body("test:young")), Is.Null);
        }

        [Test]
        public void StanceAbilityIsTheFirstReadingOfTheBody()
        {
            var t = new StanceFitTable();
            DataNode memo = Golden["stancefit"]["memo"];
            StanceBodyFake body = Body("fake:full");
            StanceFitValue first = StanceFitFns.StanceAbility(t, body);
            body.MassKg = 200;
            body.MuscleForce = new double[15];
            StanceFitValue second = StanceFitFns.StanceAbility(t, body);
            Assert.That(ReferenceEquals(first, second), Is.EqualTo(memo["same"].Bool()));
            DataNode v = memo["values"];
            Exact(second.Legs, v[0].Text(), "memo legs");
            Exact(second.ArmForce, v[1].Text(), "memo armForce");
            Exact(second.ArmKg, v[2].Text(), "memo armKg");
            Exact(second.Kick, v[3].Text(), "memo kick");
            var tally = new Tally();
            Exact(StanceFitFns.ArmHold(t, body, 0.9, 1), memo["laterArmHold"].Text(), "memo armHold");
            Close(StanceFitFns.KickCeiling(t, body), memo["laterKick"].Text(), "memo kickCeiling", tally);
        }

        // ---- crowdgrid.js ----

        private static List<int> Ints(DataNode list)
        {
            var r = new List<int>();
            for (int i = 0; i < list.Count; i++) r.Add((int)list[i].Number());
            return r;
        }

        private static void SameIds(IList<int> got, DataNode expected, string where)
        {
            Assert.That(got.Count, Is.EqualTo(expected.Count), where + ": count");
            for (int i = 0; i < got.Count; i++) Assert.That(got[i], Is.EqualTo((int)expected[i].Number()), where + "[" + i + "]");
        }

        private static List<int> IdsOf(IList<ICrowdFighter> men)
        {
            var r = new List<int>();
            for (int i = 0; i < men.Count; i++) r.Add(IdOf(men[i]));
            return r;
        }

        private static string IdText(ICrowdFighter man) => man == null ? "null" : IdOf(man).ToString(CultureInfo.InvariantCulture);

        private static string RetText(DataNode ret) => ret.IsNull ? "null" : ret.IsNumber ? ((int)ret.Number()).ToString(CultureInfo.InvariantCulture) : ret.Text();

        private static double[] Dbls(DataNode list)
        {
            var row = new double[list.Count];
            for (int j = 0; j < row.Length; j++) row[j] = Dbl(list[j]);
            return row;
        }

        private static IReadOnlyList<double[]> Rows(DataNode list)
        {
            var r = new List<double[]>();
            for (int i = 0; i < list.Count; i++) r.Add(Dbls(list[i]));
            return r;
        }

        /// <summary>The ops of a scenario, run as the golden's interpreter runs them, each checked against what the JS gave and the order the JS put its men to the callbacks.</summary>
        private sealed class Interpreter
        {
            public ICrowdWorld World;
            public ICrowdWorld Other;

            public void Exec(DataNode op, DataNode expected, string where)
            {
                string kind = op["op"].Text();
                switch (kind)
                {
                    case "near":
                    {
                        ICrowdWorld w = op["world"].Text() == "other" ? Other : World;
                        List<ICrowdFighter> found = CrowdGridFns.CrowdNear(w, Rows(op["points"]), Rows(op["segments"]));
                        if (expected["ids"].IsNull) Assert.That(found, Is.Null, where);
                        else
                        {
                            Assert.That(found, Is.Not.Null, where);
                            SameIds(IdsOf(found), expected["ids"], where + ".ids");
                            Assert.That(expected["distinct"].Bool(), Is.True, where);
                        }
                        return;
                    }
                    case "each":
                    {
                        var visited = new List<int>();
                        int grown = 0;
                        int grow = (int)op["grow"].Number();
                        double x = Dbl(op["x"]), z = Dbl(op["z"]);
                        bool ret = CrowdGridFns.CrowdEach(World, x, z, Dbl(op["radius"]), man =>
                        {
                            visited.Add(IdOf(man));
                            if (grow > 0 && grown < grow)
                            {
                                grown++;
                                AddMan(World, x, z);
                            }
                        });
                        Assert.That(ret, Is.EqualTo(expected["ret"].Bool()), where + ".ret");
                        SameIds(visited, expected["visited"], where + ".visited");
                        return;
                    }
                    case "any":
                    {
                        var tested = new List<int>();
                        var hit = new HashSet<int>(Ints(op["hits"]));
                        bool? ret = CrowdGridFns.CrowdAnyAlong(World, Dbl(op["ax"]), Dbl(op["az"]), Dbl(op["bx"]), Dbl(op["bz"]), Dbl(op["width"]), man =>
                        {
                            tested.Add(IdOf(man));
                            return hit.Contains(IdOf(man));
                        });
                        Assert.That(ret.HasValue ? (ret.Value ? "true" : "false") : "u", Is.EqualTo(expected["ret"].IsBool ? (expected["ret"].Bool() ? "true" : "false") : expected["ret"].Text()), where + ".ret");
                        SameIds(tested, expected["tested"], where + ".tested");
                        return;
                    }
                    case "first":
                    {
                        var counted = new List<int>();
                        var accepted = new List<int>();
                        var counts = new HashSet<int>(Ints(op["counts"]));
                        var accept = new HashSet<int>(Ints(op["accept"]));
                        bool live = CrowdGridFns.CrowdFirst(World, Dbl(op["x"]), Dbl(op["z"]), Dbl(op["within"]),
                            man => { counted.Add(IdOf(man)); return counts.Contains(IdOf(man)); },
                            man => { accepted.Add(IdOf(man)); return accept.Contains(IdOf(man)); },
                            out ICrowdFighter found);
                        Assert.That(live ? IdText(found) : "u", Is.EqualTo(RetText(expected["ret"])), where + ".ret");
                        SameIds(counted, expected["counted"], where + ".counted");
                        SameIds(accepted, expected["accepted"], where + ".accepted");
                        return;
                    }
                    case "nearest":
                    {
                        var measured = new List<int>();
                        var ok = new HashSet<int>(Ints(op["ok"]));
                        double x = Dbl(op["x"]), z = Dbl(op["z"]);
                        double[] extra = Dbls(op["extra"]);
                        bool live = CrowdGridFns.CrowdNearest(World, x, z, man =>
                        {
                            int id = IdOf(man);
                            measured.Add(id);
                            return ok.Contains(id) ? JsMath.Hypot(Hip(man, 0) - x, Hip(man, 2) - z) + extra[id % extra.Length] : double.PositiveInfinity;
                        }, out ICrowdFighter found);
                        Assert.That(live ? IdText(found) : "u", Is.EqualTo(RetText(expected["ret"])), where + ".ret");
                        SameIds(measured, expected["measured"], where + ".measured");
                        return;
                    }
                    case "add":
                        AddMan(World, Dbl(op["x"]), Dbl(op["z"]));
                        return;
                    case "move":
                    {
                        ICrowdFighter man = World.Fighters[(int)op["id"].Number()];
                        man.X[P.Pelvis * 3] = Dbl(op["x"]);
                        man.X[P.Pelvis * 3 + 2] = Dbl(op["z"]);
                        return;
                    }
                    case "nest":
                    {
                        DataNode returns = op["returns"];
                        DataNode result = CrowdGridFns.WithCrowdGrid(op["kind"].Text(), World, () =>
                        {
                            for (int i = 0; i < op["ops"].Count; i++) Exec(op["ops"][i], expected["inner"][i], where + ".inner[" + i + "]");
                            return returns;
                        });
                        Assert.That(ReferenceEquals(result, returns), Is.True, where + ": the body's value is returned");
                        Assert.That(RetText(returns), Is.EqualTo(RetText(expected["ret"])), where + ".ret");
                        return;
                    }
                    case "throw":
                    {
                        bool thrown = false;
                        try
                        {
                            CrowdGridFns.WithCrowdGrid(op["kind"].Text(), World, () =>
                            {
                                for (int i = 0; i < op["ops"].Count; i++) Exec(op["ops"][i], expected["inner"][i], where + ".inner[" + i + "]");
                                throw new StopException();
                            });
                        }
                        catch (StopException)
                        {
                            thrown = true;
                        }
                        Assert.That(thrown, Is.EqualTo(expected["thrown"].Bool()), where + ".thrown");
                        return;
                    }
                    default:
                        throw new ArgumentException(kind);
                }
            }
        }

        private sealed class StopException : Exception { }

        // `man.x[P.pelvis * 3 + axis]`: a row too short has none (undefined, NaN).
        private static double Hip(ICrowdFighter man, int axis) => P.Pelvis * 3 + axis < man.X.Length ? man.X[P.Pelvis * 3 + axis] : double.NaN;

        private static void RunScenario(string name, DataNode s, bool engineState)
        {
            var world = new CrowdWorld();
            if (engineState) world.CrowdGridState = new Hacs.Sim.Engine.EngineCrowdGridState(new Hacs.Sim.Engine.CrowdGridState());
            DataNode hips = s["hips"];
            for (int i = 0; i < hips.Count; i++)
            {
                if (hips[i].IsString) world.Men.Add(CrowdWorld.Man(i, 0, 0, true));
                else world.Men.Add(CrowdWorld.Man(i, Dbl(hips[i][0]), Dbl(hips[i][1])));
            }
            RunOn(name, s, world, new CrowdWorld(world));
        }

        /// <summary>The C7.1 engine's own World and Fighters (World.Crowd.cs) in the fakes' place: `world.fighters`, its engine's grids, Tables.CrowdGrid.</summary>
        private static readonly Lazy<Tables> EngineTables = new Lazy<Tables>(() => Tables.Load(name => SimFiles.Read("Data", name)));

        private static void RunScenarioOnTheEngineWorld(string name, DataNode s)
        {
            Tables tables = EngineTables.Value;
            // (CROWD_GRID as the source module starts it: a scenario's `table` changes it for that scenario only.)
            var start = new CrowdGridTable();
            tables.CrowdGrid.Enabled = start.Enabled;
            tables.CrowdGrid.Slack = start.Slack;
            tables.CrowdGrid.Cell = start.Cell;
            var world = new World(tables) { Fighters = new List<Fighter>() };
            DataNode hips = s["hips"];
            for (int i = 0; i < hips.Count; i++)
            {
                CrowdMan man = hips[i].IsString ? CrowdWorld.Man(i, 0, 0, true) : CrowdWorld.Man(i, Dbl(hips[i][0]), Dbl(hips[i][1]));
                world.Fighters.Add(new Fighter { Id = i, X = man.X });
            }
            // (The source's `{ fighters: world.fighters }`: another world over the same men, with grids of its own.)
            RunOn(name, s, world, new World(tables) { Fighters = world.Fighters });
        }

        private static int IdOf(ICrowdFighter man) => man is CrowdMan fake ? fake.Id : (int)((Fighter)man).Id;

        /// <summary>A man joins the world during a look (the golden's `add` and `grow`): the next id, at the hips (x, z).</summary>
        private static void AddMan(ICrowdWorld world, double x, double z)
        {
            if (world is CrowdWorld fakes)
            {
                fakes.Add(x, z);
                return;
            }
            List<Fighter> fighters = ((World)world).Fighters;
            fighters.Add(new Fighter { Id = fighters.Count, X = CrowdWorld.Man(fighters.Count, x, z).X });
        }

        private static void RunOn(string name, DataNode s, ICrowdWorld world, ICrowdWorld other)
        {
            var interp = new Interpreter { World = world, Other = other };
            if (!s["table"].IsNull)
            {
                DataNode t = s["table"];
                if (t.Has("enabled")) world.CrowdGridTable.Enabled = t["enabled"].Bool();
                if (t.Has("slack")) world.CrowdGridTable.Slack = Dbl(t["slack"]);
                if (t.Has("cell")) world.CrowdGridTable.Cell = Dbl(t["cell"]);
            }
            DataNode result = s["result"];
            if (s["kind"].IsNull)
            {
                for (int i = 0; i < s["ops"].Count; i++) interp.Exec(s["ops"][i], result["log"][i], name + ".ops[" + i + "] " + s["ops"][i]["op"].Text());
                Assert.That(result["returned"].Text(), Is.EqualTo("u"), name);
            }
            else
            {
                string body = CrowdGridFns.WithCrowdGrid(s["kind"].Text(), world, () =>
                {
                    for (int i = 0; i < s["ops"].Count; i++) interp.Exec(s["ops"][i], result["log"][i], name + ".ops[" + i + "] " + s["ops"][i]["op"].Text());
                    return "body";
                });
                Assert.That(body, Is.EqualTo(result["returned"].Text()), name);
            }
            for (int i = 0; i < s["after"].Count; i++) interp.Exec(s["after"][i], result["after"][i], name + ".after[" + i + "] " + s["after"][i]["op"].Text());
            Assert.That(world.CrowdGridState.Live, Is.Null, name + ": no grid live after");
        }

        [Test]
        public void CrowdLooksOverTheFightsAndTheEdges()
        {
            int ops = 0;
            int scenarios = 0;
            foreach (var m in Golden["crowd"]["scenarios"].Members) // js-for-of
            {
                RunScenario(m.Key, m.Value, false);
                RunScenario(m.Key + " (the engine's CrowdGrid)", m.Value, true);
                scenarios++;
                ops += m.Value["ops"].Count;
            }
            Assert.That(scenarios, Is.GreaterThanOrEqualTo(20));
            Assert.That(ops, Is.GreaterThan(1000));
            TestContext.Out.WriteLine("crowd: " + scenarios + " scenarios, " + ops + " ops");
        }

        /// <summary>C7.1: the same scenarios over the engine's World as ICrowdWorld (its Fighters, world.Engine.CrowdGrid, Tables.CrowdGrid).</summary>
        [Test]
        public void CrowdLooksOverTheEngineWorldAreTheSources()
        {
            int ops = 0;
            int scenarios = 0;
            foreach (var m in Golden["crowd"]["scenarios"].Members) // js-for-of
            {
                RunScenarioOnTheEngineWorld(m.Key + " (the engine's World)", m.Value);
                scenarios++;
                ops += m.Value["ops"].Count;
            }
            Assert.That(scenarios, Is.GreaterThanOrEqualTo(20));
            Assert.That(ops, Is.GreaterThan(1000));
            TestContext.Out.WriteLine("crowd over the engine's World: " + scenarios + " scenarios, " + ops + " ops");
        }

        [Test]
        public void WithCrowdGridOfUnknownKindThrows()
        {
            Assert.That(Golden["crowd"]["badKind"].Text(), Is.EqualTo("TypeError"));
            var world = new CrowdWorld();
            Assert.That(() => CrowdGridFns.WithCrowdGrid("thunk", world, () => 1), Throws.ArgumentException);
            Assert.That(world.CrowdGridState.Live, Is.Null);
        }
    }
}
