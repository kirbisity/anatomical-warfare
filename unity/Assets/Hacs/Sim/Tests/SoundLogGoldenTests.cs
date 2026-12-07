using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice AUD-a against the JS (Tests/Golden/soundlog.json, written by Tools~/golden/soundlog.mjs): audio/log.js's eight readers and its module
    /// tables, by value. Strings are the source's names; a number by its float64 bits; voiceOf's object by its keys, their order, and each value
    /// (undefined and null both read null in the C#: Voice's doc). No world record: each object is built here from what the golden says the
    /// source's maker made. A roster warrior's body (coveringAt, armourOf) is the port's buildBody of his inputs (body.json proves it on every
    /// warrior; the golden checks his answers are the same from his inputs less the keys BodyInputs lacks); his id, particles and what voiceOf reads
    /// are the golden's plain data. A shield is armFighter's literal over the pack's spec; a weapon the port's createWeapon. A mismatch is a result:
    /// no tolerance, no row skipped.
    /// </summary>
    public class SoundLogGoldenTests
    {
        private static readonly Lazy<DataNode> GoldenOnce = new Lazy<DataNode>(() => SimFiles.Golden("soundlog"));
        private static DataNode Golden => GoldenOnce.Value;
        private static Tables T => WeaponsFixture.T;

        /// <summary>
        /// Returns no row of the golden reaches, by "function|return", with the finding (scratchpad findings/aud-a.md) and the input that would
        /// reach it. A return listed here that a row reaches fails until its entry is taken out.
        /// </summary>
        private static readonly Dictionary<string, string> Unreached = new Dictionary<string, string>
        {
            ["limbStriker|body"] = "findings/aud-a.md: no move of the pack (moves.js MOVES) has a limb ending in none of Hand, Foot, Knee, Elbow (195 limbs; the 6 grapples have none and throw); a headbutt's `head` would reach it (the golden's marked rows)",
            ["voiceOf|massKg"] = "findings/aud-a.md: buildBody always sets bodyMassKg (body.js:1295), so no fighter of the pack reaches `?? fighter.body.massKg`; a body made otherwise (an old body file, a plain test body: the golden's marked rows) would",
            ["weaponStriker|blade (tie)"] = "a tie, not a return of its own (the `blade` return has 120 maker rows): no weapons.js harmMix of the pack gives pierce equal to cut with an edge (a swing pierces 0, a thrust's cut and pierce differ); the grid's marked rows take it ({ cut: 0.3, pierce: 0.3, blunt: 0.5 })",
        };

        private static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);

        private static bool IsUndefined(DataNode n) => n.IsObject && n.Has("u") && n.Count == 1;

        private static string Text(DataNode n) => n.IsNull || IsUndefined(n) ? null : n.Text();

        private static double? Number(DataNode n) => n.IsNull || IsUndefined(n) ? (double?)null : SimFiles.Double(n);

        /// <summary>Collects the rows that differ; fails once, with how many and the first ones, so one run shows them all.</summary>
        private sealed class Misses
        {
            private readonly List<string> _rows = new List<string>();
            public int Rows;

            public void Same(string actual, string expected, string where)
            {
                Rows++;
                if (actual != expected) _rows.Add(where + ": expected " + (expected ?? "null") + ", got " + (actual ?? "null"));
            }

            public void Same(double? actual, DataNode expected, string where)
            {
                Rows++;
                double? wanted = Number(expected);
                bool equal = actual.HasValue == wanted.HasValue && (!actual.HasValue || SimFiles.Canonical(actual.Value) == SimFiles.Canonical(wanted.Value));
                if (!equal) _rows.Add(where + ": expected " + (wanted.HasValue ? expected.Text() : "null/undefined") + ", got " + (actual.HasValue ? R(actual.Value) : "null"));
            }

            public void Fail(string what) => _rows.Add(what);

            public void Assert(string what)
            {
                Console.WriteLine(what + ": " + Rows + " rows, " + _rows.Count + " differ");
                NUnit.Framework.Assert.That(Rows, Is.GreaterThan(0), what + ": no rows");
                NUnit.Framework.Assert.That(_rows, Is.Empty, what + ": " + _rows.Count + " of " + Rows + " rows differ; the first:\n  " + string.Join("\n  ", _rows.Take(20)));
            }
        }

        // ---- the module's tables ---------------------------------------------------------------------------------------------------------------

        private static void SameTable(TableMap<string> table, DataNode entries, string label, Misses misses)
        {
            misses.Same(table.Count.ToString(CultureInfo.InvariantCulture), entries.Count.ToString(CultureInfo.InvariantCulture), label + " count");
            for (int i = 0; i < entries.Count && i < table.Count; i++)
            {
                misses.Same(table.KeyAt(i), entries[i][0].Text(), label + "[" + i + "] key");
                misses.Same(table.ValueAt(i), Text(entries[i][1]), label + "." + entries[i][0].Text());
                misses.Same(table.ContainsKey(entries[i][0].Text()) ? "has" : "lacks", "has", label + "." + entries[i][0].Text() + " held");
            }
        }

        [Test]
        public void TheModuleTablesAreTheSources()
        {
            DataNode tables = Golden["tables"];
            var misses = new Misses();
            SameTable(T.SoundLog.ArmourCovering, tables["ARMOUR_COVERING"], "ARMOUR_COVERING", misses);
            SameTable(T.SoundLog.HelmCovering, tables["HELM_COVERING"], "HELM_COVERING", misses);
            SameTable(T.SoundLog.KitArmour, tables["KIT_ARMOUR"], "KIT_ARMOUR", misses);
            SameTable(T.SoundLog.MovingArmour, tables["MOVING_ARMOUR"], "MOVING_ARMOUR", misses);
            // The Sets by `.has`: each member, each member of the other, none, and a name that is no member.
            var wide = new HashSet<string>(tables["MAP_WIDE_SHOTS"].Items.Select(n => n.Text()));
            var strikers = new HashSet<string>(tables["WEAPON_STRIKERS"].Items.Select(n => n.Text()));
            foreach (string name in wide.Concat(strikers).Concat(new[] { "musket", "fist", "" }))
            {
                misses.Same(SoundLog.IsMapWideShot(name) ? "has" : "lacks", wide.Contains(name) ? "has" : "lacks", "MAP_WIDE_SHOTS.has(" + name + ")");
                misses.Same(SoundLog.IsWeaponStriker(name) ? "has" : "lacks", strikers.Contains(name) ? "has" : "lacks", "WEAPON_STRIKERS.has(" + name + ")");
            }
            misses.Same(SoundLog.IsMapWideShot(null) || SoundLog.IsWeaponStriker(null) ? "has" : "lacks", "lacks", "has(undefined)");
            misses.Same(SoundLog.SoundRing, tables["SOUND_RING"], "SOUND_RING");
            misses.Same(SoundLog.BareBelow, tables["BARE_BELOW"], "BARE_BELOW");
            misses.Same(SoundLog.StruckFull, tables["STRUCK_FULL"], "STRUCK_FULL");
            misses.Same(SoundLog.CutFull, tables["CUT_FULL"], "CUT_FULL");
            misses.Same(SoundLog.CryFrom, tables["CRY_FROM"], "CRY_FROM");
            misses.Same(SoundLog.FallFrom, tables["FALL_FROM"], "FALL_FROM");
            misses.Same(SoundLog.FallAgain, tables["FALL_AGAIN"], "FALL_AGAIN");
            misses.Same(SoundLog.SwingFrom, tables["SWING_FROM"], "SWING_FROM");
            misses.Same(SoundLog.PunchSwingLeast, tables["PUNCH_SWING_LEAST"], "PUNCH_SWING_LEAST");
            misses.Assert("tables");
        }

        // ---- the fighters ----------------------------------------------------------------------------------------------------------------------

        private static double[] Doubles(DataNode n)
        {
            var values = new double[n.Count];
            for (int i = 0; i < n.Count; i++) values[i] = SimFiles.Double(n[i]);
            return values;
        }

        /// <summary>A roster warrior as coveringAt and armourOf read him: his body by the port's buildBody of his inputs; his id and particles the golden's.</summary>
        private static Fighter Warrior(DataNode row, MemoTables memo)
        {
            var dropped = new List<string>();
            BodyInputs inputs = BodyFixture.InputsOf(row["inputs"], dropped);
            var wanted = row["dropped"].Items.Select(n => n.Text()).ToList();
            Assert.That(string.Join(",", dropped), Is.EqualTo(string.Join(",", wanted)), row["key"].Text() + ": the keys BodyInputs lacks are the golden's");
            return new Fighter { Id = (int)SimFiles.Double(row["id"]), Body = Bodies.BuildBody(T, T.Moves, memo, inputs), X = Doubles(row["x"]) };
        }

        [Test]
        public void CoveringAtAndArmourOfAreTheSources()
        {
            var memo = new MemoTables();
            var covering = new Misses();
            var armour = new Misses();
            foreach (DataNode row in Golden["fighters"].Items)
            {
                string key = row["key"].Text();
                Fighter fighter = Warrior(row, memo);
                foreach (DataNode part in row["covering"].Items)
                {
                    string where = key + " coveringAt " + part[0].Text() + " (" + part[2].Text() + ")";
                    try
                    {
                        covering.Same(SoundLog.CoveringAt(T, memo, fighter, part[0].Text()), part[1].Text(), where);
                    }
                    catch (Exception error) when (!(error is AssertionException))
                    {
                        covering.Rows++;
                        covering.Fail(where + ": threw " + error.GetType().Name + ": " + error.Message);
                    }
                }
                string armourWhere = key + " armourOf (" + row["armour"][1].Text() + ")";
                try
                {
                    armour.Same(SoundLog.ArmourOf(T, memo, fighter), row["armour"][0].Text(), armourWhere);
                }
                catch (Exception error) when (!(error is AssertionException))
                {
                    armour.Rows++;
                    armour.Fail(armourWhere + ": threw " + error.GetType().Name + ": " + error.Message);
                }
            }
            covering.Assert("coveringAt");
            armour.Assert("armourOf");
        }

        /// <summary>A fighter as voiceOf reads him (log.js:167), from the golden's plain data: his id, his body's heightM, bodyMassKg, massKg, and his inputs' sex and age (or none).</summary>
        private static Fighter Voiced(DataNode reads)
        {
            DataNode inputs = reads["inputs"];
            return new Fighter
            {
                Id = (int)SimFiles.Double(reads["id"]),
                Body = new BodyModel
                {
                    HeightM = Number(reads["heightM"]),
                    BodyMassKg = Number(reads["bodyMassKg"]),
                    MassKg = Number(reads["massKg"]),
                    Inputs = IsUndefined(inputs) ? null : BodyInputs.JsLiteral(("sex", (object)Text(inputs["o"]["sex"])), ("age", Number(inputs["o"]["age"]))),
                },
            };
        }

        private static void SameVoice(Voice voice, DataNode answer, string where, Misses misses)
        {
            string[] keys = Voice.KeyOrder();
            misses.Same(string.Join(",", keys), string.Join(",", answer.Items.Select(pair => pair[0].Text())), where + " keys");
            for (int i = 0; i < answer.Count; i++)
            {
                DataNode value = answer[i][1];
                switch (answer[i][0].Text())
                {
                    case "size": misses.Same(voice.Size, value, where + " size"); break;
                    case "mass": misses.Same(voice.Mass, value, where + " mass"); break;
                    case "who": misses.Same(voice.Who, value, where + " who"); break;
                    case "sex": misses.Same(voice.Sex, Text(value), where + " sex"); break;
                    case "age": misses.Same(voice.Age, value, where + " age"); break;
                    default: misses.Fail(where + ": a key Voice has no field for: " + answer[i][0].Text()); break;
                }
            }
        }

        [Test]
        public void VoiceOfIsTheSources()
        {
            var misses = new Misses();
            foreach (DataNode row in Golden["fighters"].Items)
                SameVoice(SoundLog.VoiceOf(Voiced(row["voice"]["reads"])), row["voice"]["answer"], row["key"].Text() + " voiceOf (" + row["voice"]["ret"].Text() + ")", misses);
            foreach (DataNode row in Golden["voices"].Items)
                SameVoice(SoundLog.VoiceOf(Voiced(row["reads"])), row["answer"], row["name"].Text() + " voiceOf (" + row["ret"].Text() + ", marked)", misses);
            misses.Assert("voiceOf");
        }

        [Test]
        public void ParticleAtIsTheSources()
        {
            var misses = new Misses();
            foreach (DataNode row in Golden["fighters"].Items)
            {
                var fighter = new Fighter { Id = (int)SimFiles.Double(row["id"]), X = Doubles(row["x"]) };
                IReadOnlyList<DataNode> particles = row["particles"].Items;
                misses.Same(particles.Count.ToString(CultureInfo.InvariantCulture), P.Count.ToString(CultureInfo.InvariantCulture), row["key"].Text() + " particles");
                for (int index = 0; index < particles.Count; index++)
                {
                    double[] at = SoundLog.ParticleAt(fighter, index);
                    misses.Same(at.Length.ToString(CultureInfo.InvariantCulture), "3", row["key"].Text() + " particleAt " + index + " length");
                    for (int k = 0; k < 3; k++) misses.Same(at[k], particles[index][k], row["key"].Text() + " particleAt " + index + "[" + k + "]");
                    at[0] = double.NaN;
                    misses.Same(fighter.X[index * 3], particles[index][0], row["key"].Text() + " particleAt " + index + " is a copy");
                }
            }
            misses.Assert("particleAt");
        }

        // ---- shields, limbs, mixes, parts --------------------------------------------------------------------------------------------------------

        [Test]
        public void ShieldCoveringIsTheSources()
        {
            var misses = new Misses();
            foreach (DataNode row in Golden["shields"].Items)
            {
                string kind = Text(row[0]);
                // physics.js:326 armFighter's `{ kind, spec, strain: undefined, wear: undefined }`; null: no shield.
                Shield shield = kind == null ? null : new Shield { Kind = kind, Spec = T.Weapons.Shields[kind] };
                Assert.That(kind == null || shield.Spec != null, Is.True, "the pack has no shield " + kind);
                misses.Same(SoundLog.ShieldCovering(shield), row[1].Text(), "shieldCovering " + (kind ?? "null") + " (" + row[2].Text() + ")");
            }
            misses.Assert("shieldCovering");
        }

        [Test]
        public void LimbStrikerIsTheSources()
        {
            var misses = new Misses();
            foreach (DataNode row in Golden["limbs"].Items)
            {
                string name = row["name"].Text();
                bool marked = row.Has("marked");
                string limb = row.Has("threw") ? Text(row["limb"]) : row["limb"].Text();
                // A move's limb as the C#'s moves have it: the golden's, the call site's (Contacts.Blows: `spec.Limb`).
                if (!marked)
                {
                    bool known = T.Moves.All.TryGetValue(name, out MoveSpec move);
                    misses.Same(known ? move.Limb : "(no move " + name + ")", limb, name + " limb in the C#'s moves");
                }
                if (row.Has("threw"))
                {
                    // (The source's `undefined.endsWith` is a TypeError; the C#'s null.EndsWith a NullReferenceException.)
                    Exception thrown = null;
                    try
                    {
                        SoundLog.LimbStriker(limb);
                    }
                    catch (NullReferenceException error)
                    {
                        thrown = error;
                    }
                    misses.Same(thrown != null ? "throws" : "answers", "throws", name + " limbStriker(" + (limb ?? "undefined") + ")");
                    continue;
                }
                misses.Same(SoundLog.LimbStriker(limb), row["answer"].Text(), name + " limbStriker(" + limb + ") (" + row["ret"].Text() + (marked ? ", marked" : "") + ")");
            }
            misses.Assert("limbStriker");
        }

        [Test]
        public void WeaponStrikerIsTheSources()
        {
            var misses = new Misses();
            foreach (DataNode row in Golden["mixes"].Items)
            {
                var mix = new HarmMixResult(SimFiles.Double(row[3]), SimFiles.Double(row[1]), SimFiles.Double(row[2]));
                misses.Same(SoundLog.WeaponStriker(mix), row[4].Text(), row[0].Text() + " cut " + row[1].Text() + " pierce " + row[2].Text() + " blunt " + row[3].Text() + " (" + row[5].Text() + ")");
            }
            misses.Assert("weaponStriker");
        }

        [Test]
        public void WeaponPartIsTheSources()
        {
            var memo = new MemoTables();
            var misses = new Misses();
            foreach (DataNode row in Golden["parts"].Items)
            {
                string kind = row[0].Text();
                Weapon weapon = Weapons.CreateWeapon(T, kind);
                Assert.That(weapon, Is.Not.Null, "the pack has no weapon " + kind);
                misses.Same(SoundLog.WeaponPart(T, memo, weapon, SimFiles.Double(row[2])), row[3].Text(), "weaponPart " + kind + " " + row[1].Text() + " (along " + row[2].Text() + ", " + row[4].Text() + ")");
            }
            misses.Assert("weaponPart");
        }

        // ---- the returns ---------------------------------------------------------------------------------------------------------------------------

        /// <summary>Each row's return label, by function: the golden's `returns` recounted from its rows (maker rows and marked rows apart).</summary>
        private static Dictionary<string, (int Maker, int Marked)> Recount()
        {
            var by = new Dictionary<string, (int Maker, int Marked)>();
            void Add(string fn, string ret, bool marked)
            {
                string key = fn + "|" + ret;
                by.TryGetValue(key, out (int Maker, int Marked) slot);
                by[key] = marked ? (slot.Maker, slot.Marked + 1) : (slot.Maker + 1, slot.Marked);
            }
            foreach (DataNode row in Golden["fighters"].Items)
            {
                foreach (DataNode part in row["covering"].Items) Add("coveringAt", part[2].Text(), false);
                Add("armourOf", row["armour"][1].Text(), false);
                Add("voiceOf", row["voice"]["ret"].Text(), false);
                for (int i = 0; i < row["particles"].Count; i++) Add("particleAt", "particle", false);
            }
            foreach (DataNode row in Golden["voices"].Items) Add("voiceOf", row["ret"].Text(), true);
            foreach (DataNode row in Golden["shields"].Items) Add("shieldCovering", row[2].Text(), false);
            foreach (DataNode row in Golden["limbs"].Items) Add("limbStriker", row["ret"].Text(), row.Has("marked"));
            foreach (DataNode row in Golden["mixes"].Items) Add("weaponStriker", row[5].Text(), row[0].Text() == "grid" || row[0].Text() == "NaN");
            foreach (DataNode row in Golden["parts"].Items) Add("weaponPart", row[4].Text(), false);
            return by;
        }

        [Test]
        public void EveryReturnIsReachedOrNamed()
        {
            Dictionary<string, (int Maker, int Marked)> rows = Recount();
            var lines = new List<string>();
            var problems = new List<string>();
            foreach (KeyValuePair<string, DataNode> fn in Golden["returns"].Members) // js-for-of
            {
                foreach (KeyValuePair<string, DataNode> ret in fn.Value.Members) // js-for-of
                {
                    string key = fn.Key + "|" + ret.Key;
                    int maker = ret.Value["maker"].Int();
                    int marked = ret.Value["marked"].Int();
                    rows.TryGetValue(key, out (int Maker, int Marked) counted);
                    if (counted.Maker != maker || counted.Marked != marked) problems.Add(key + ": the golden counts " + maker + "+" + marked + ", its rows " + counted.Maker + "+" + counted.Marked);
                    rows.Remove(key);
                    lines.Add(key + " " + maker + (marked > 0 ? "+" + marked + " marked" : ""));
                    bool listed = Unreached.ContainsKey(key);
                    if (maker == 0 && !listed) problems.Add(key + ": no row of a maker reaches it (name it in Unreached with its finding)");
                    if (maker > 0 && listed) problems.Add(key + ": listed in Unreached, but " + maker + " rows reach it: take it out");
                    if (maker + marked == 0) problems.Add(key + ": no row at all exercises the port's branch");
                }
            }
            foreach (string key in rows.Keys) problems.Add(key + ": a row's return the golden's `returns` does not list");
            foreach (string key in Unreached.Keys) if (!lines.Any(line => line.StartsWith(key + " ", StringComparison.Ordinal))) problems.Add(key + ": Unreached names no return of the golden");
            Console.WriteLine("rows by function and return (maker rows, + marked rows):\n  " + string.Join("\n  ", lines));
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }
    }
}
