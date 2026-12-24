// src/tableduel.js (slice C7.5e): large battles' far exchanges decided by the table, and the far tiers' switches.
// TABLE_DUEL (with LEAN spread into it) is TableDuelTable, read from Sim/Data/tableduel.json: a per-fight switch (`enabled`, the oracle's
// and the tests'), so it lives on Config (config.TableDuel; ENGINE-DESIGN 1.2). strengthTables' `strengths` (:92), a lazy constant of
// RATINGS, is TableStrengths, built when the Tables are loaded (tables.TableStrengths; design 1.4). The class is TableDuelFns: Engine's
// generated TableDuel is `fighter.tableDuel`. Its callers (physics.js:5101, :5919-5922, :5964-5967; ai.js) are other slices'.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>TABLE_DUEL (tableduel.js:61, LEAN :39 spread in), in its keys' order. Mutable as the source's (`TABLE_DUEL.enabled = ...`): change a Clone's.</summary>
    public sealed class TableDuelTable
    {
        public bool Enabled;
        public double From;
        public double Far;
        public double Reach;
        public double MeanSeconds;
        public double Collapse;
        public double Recheck;
        public double GhostEvery;
        public double GhostCheck;
        public double ShooterEvery;
        public double InFull;
        public double Keep;
        public double Near;
        public double Sharpness;
        public bool FearMap;
        public double FoeFrom;
        public double FocusEvery;
        public double FarEvery;
        public double MarkFor;
        public bool PoseBeat;
        public bool ShotPose;
        public double UnseenEvery;
        public bool PoseFar;
        public bool HorseFar;

        /// <summary>From tableduel.json's `tables.TABLE_DUEL` (the source's 24 keys).</summary>
        public static TableDuelTable Read(DataNode n)
        {
            if (n.Count != 24) throw new FormatException(n.Path + " has " + n.Count + " keys, expected 24");
            return new TableDuelTable
            {
                Enabled = n["enabled"].Bool(), From = n["from"].Number(), Far = n["far"].Number(), Reach = n["reach"].Number(), MeanSeconds = n["meanSeconds"].Number(),
                Collapse = n["collapse"].Number(), Recheck = n["recheck"].Number(), GhostEvery = n["ghostEvery"].Number(), GhostCheck = n["ghostCheck"].Number(),
                ShooterEvery = n["shooterEvery"].Number(), InFull = n["inFull"].Number(), Keep = n["keep"].Number(), Near = n["near"].Number(), Sharpness = n["sharpness"].Number(),
                FearMap = n["fearMap"].Bool(), FoeFrom = n["foeFrom"].Number(), FocusEvery = n["focusEvery"].Number(), FarEvery = n["farEvery"].Number(),
                MarkFor = n["markFor"].Number(), PoseBeat = n["poseBeat"].Bool(), ShotPose = n["shotPose"].Bool(), UnseenEvery = n["unseenEvery"].Number(),
                PoseFar = n["poseFar"].Bool(), HorseFar = n["horseFar"].Bool(),
            };
        }

        public TableDuelTable Clone() => (TableDuelTable)MemberwiseClone();
    }

    /// <summary>
    /// strengthTables' `strengths` (tableduel.js:92-118): `byType` (a rated character's own strength, by `style|kind`), `centre` (the mean log
    /// strength) and the fitted log parts `ofStyle`, `ofKind`. Immutable once built (Tables.Load builds it from ratings.json).
    /// </summary>
    public sealed class TableStrengths
    {
        public readonly OrderedMap<string, double> ByType = new OrderedMap<string, double>();
        public readonly double Centre;
        public readonly OrderedMap<string, double> OfStyle = new OrderedMap<string, double>();
        public readonly OrderedMap<string, double> OfKind = new OrderedMap<string, double>();

        /// <summary>A rated character's row (:96): `[style, kind, log score]`.</summary>
        private readonly struct Rated
        {
            public readonly string Style;
            public readonly string Kind;
            public readonly double Log;

            public Rated(string style, string kind, double log)
            {
                Style = style;
                Kind = kind;
                Log = log;
            }

            public string Part(int key) => key == 0 ? Style : Kind;
        }

        /// <summary>strengthTables (:93) over ratings.json's RATINGS.</summary>
        public static TableStrengths Load(Func<string, string> readData) => new TableStrengths(Data.Parse(readData("ratings.json"), "ratings.json")["tables"]["RATINGS"]);

        private TableStrengths(DataNode ratings)
        {
            // `Object.values(RATINGS.characters ?? {}).filter((character) => character.type && character.score > 0).map(...)`.
            var rated = new List<Rated>();
            if (ratings.Has("characters") && !ratings["characters"].IsNull)
            {
                foreach (KeyValuePair<string, DataNode> member in ratings["characters"].Members) // js-for-of: Object.values, in key order
                {
                    DataNode character = member.Value;
                    string type = character.Has("type") && character["type"].IsString ? character["type"].Text() : null;
                    double score = character.Has("score") && character["score"].IsNumber ? character["score"].Number() : double.NaN;
                    if (string.IsNullOrEmpty(type) || !(score > 0)) continue;
                    string[] parts = type.Split('|');
                    // (`[...type.split('|'), log]`: the source reads [0], [1] and [2], so a type of other than two parts would shift the log.)
                    if (parts.Length != 2) throw new FormatException(character.Path + ": type " + type + " is not style|kind");
                    rated.Add(new Rated(parts[0], parts[1], JsMath.Log(score)));
                }
            }
            for (int i = 0; i < rated.Count; i += 1) ByType[rated[i].Style + "|" + rated[i].Kind] = JsMath.Exp(rated[i].Log);
            double sum = 0;
            for (int i = 0; i < rated.Count; i += 1) sum = sum + rated[i].Log;
            Centre = sum / Js.Max(1, rated.Count);
            // (Alternating: each style's part given the kits', then each kit's given the styles'; the ridge, 1, as one man's worth at nothing.)
            for (int round = 0; round < 30; round += 1)
            {
                Fit(rated, OfStyle, 0, OfKind, 1);
                Fit(rated, OfKind, 1, OfStyle, 0);
            }
        }

        /// <summary>strengthTables' `fit` (:102): each name's part, the mean of its rows' log strength less the centre and the other part, ridged by one.</summary>
        private void Fit(List<Rated> rated, OrderedMap<string, double> parts, int key, OrderedMap<string, double> other, int otherKey)
        {
            var sums = new OrderedMap<string, double[]>();
            for (int i = 0; i < rated.Count; i += 1)
            {
                Rated row = rated[i];
                if (!sums.TryGetValue(row.Part(key), out double[] entry)) entry = new double[] { 0, 0 };
                entry[0] += row.Log - Centre - (other.TryGetValue(row.Part(otherKey), out double part) ? part : 0);
                entry[1] += 1;
                sums[row.Part(key)] = entry;
            }
            foreach (KeyValuePair<string, double[]> sum in sums) parts[sum.Key] = sum.Value[0] / (sum.Value[1] + 1); // js-for-of
        }
    }

    /// <summary>fullCircle's `{ far, inFull, watch }`.</summary>
    public readonly struct FullCircle
    {
        public readonly double Far;
        public readonly double InFull;
        public readonly double Watch;

        public FullCircle(double far, double inFull, double watch)
        {
            Far = far;
            InFull = inFull;
            Watch = watch;
        }
    }

    /// <summary>
    /// The view keptInFull is handed: ai.js:1111, :1124 perceptionOf's `{ id, at, eye, ahead, cos, engaged }` (C8's), as far as keptInFull reads it.
    /// </summary>
    public interface IPerceptionView
    {
        /// <summary>`view.at`, [x, z].</summary>
        double[] At { get; }
        /// <summary>`view.eye`, [x, z].</summary>
        double[] Eye { get; }
        /// <summary>`view.engaged`, a Set of ids; null where the view has none.</summary>
        OrderedSet<double> Engaged { get; }
    }

    public static class TableDuelFns
    {
        // ---- :67 tableOn, :76 largeBattleOf, :84 fullCircle ----------------------------------------------------------------------------------

        /// <summary>
        /// Whether the table, and the far tiers' cheaper ways with it, are on in this world: everywhere (TABLE_DUEL.enabled, the tools' and tests'
        /// switch), or in a battle big enough to need them (`world.largeBattle`: largeBattleOf) (:67).
        /// </summary>
        public static bool TableOn(World world) => world.Tables.Config.TableDuel.Enabled || world.LargeBattle == true;

        /// <summary>Whether a battle's world is big enough to be fought as a large one: more than TABLE_DUEL `from` men in all (:76).</summary>
        public static bool LargeBattleOf(World world) => world.Fighters.Count > world.Tables.Config.TableDuel.From;

        /// <summary>
        /// `far` and `inFull` as the world has them now (:84): shrunk by its `detailShare` (1, or none set, as TABLE_DUEL has them): `far` by the
        /// share, `inFull` by its square. And `watch` m (WORLD.tiers.unseen.far), by the share as `far` is.
        /// </summary>
        public static FullCircle FullCircleOf(World world)
        {
            TableDuelTable table = world.Tables.Config.TableDuel;
            double share = DetailShareOf(world) ?? 1;
            PaceNow pace = world.Engine.Pace;
            if (pace.Level > 0)
            {
                // (lane pace: the share held to the level's cap; the circle never shrunk inside the near one, nor fewer kept in full than the
                // floor, and never more than level 0's either)
                double paced = share < pace.ShareCap ? share : pace.ShareCap;
                double watchFar = world.Tables.Config.World.Tiers.Unseen.Far;
                return new FullCircle(PacedTo(table.Far * share, pace.NearFar, table.Far * paced), PacedTo(Js.Round(table.InFull * share * share), pace.InFullFloor, Js.Round(table.InFull * paced * paced)),
                    PacedTo(watchFar * share, pace.NearFar, watchFar * paced));
            }
            return new FullCircle(table.Far * share, Js.Round(table.InFull * share * share), world.Tables.Config.World.Tiers.Unseen.Far * share);
        }

        /// <summary>(lane pace) A circle's measure at a level: <paramref name="paced"/>, never below <paramref name="floor"/>, never above level 0's <paramref name="asWas"/>.</summary>
        private static double PacedTo(double asWas, double floor, double paced) => Js.Min(asWas, Js.Max(floor, paced));

        // ---- :93 strengthTables (TableStrengths), :125 fightingStrength ----------------------------------------------------------------------

        /// <summary>
        /// A man's fighting strength (Maximus 100) (:125): his own kit and style's if rated; else the fitted guess from his style's part and his
        /// kit's (a style or kit never rated adds nothing). Worked out again when his style changes.
        /// </summary>
        public static double FightingStrength(World world, Fighter fighter)
        {
            if (fighter.TableStrength?.Style == fighter.Style) return fighter.TableStrength.Value;
            TableStrengths strengths = world.Tables.TableStrengths;
            string kind = OutfitKindOf(world, fighter);
            string style = fighter.Style;
            // (`${style}|${kind}`: an absent one is the text "undefined".)
            double value = strengths.ByType.TryGetValue((style ?? "undefined") + "|" + (kind ?? "undefined"), out double rated) ? rated
                : JsMath.Exp(strengths.Centre + (style != null && strengths.OfStyle.TryGetValue(style, out double ofStyle) ? ofStyle : 0) + (kind != null && strengths.OfKind.TryGetValue(kind, out double ofKind) ? ofKind : 0));
            fighter.TableStrength = new TableStrength { Style = style, Value = value };
            return value;
        }

        // ---- :135 hips, :145 watchPlace, :151 apartFrom, :158 tableEligible --------------------------------------------------------------------

        private static double[] Hips(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        /// <summary>
        /// Where on the floor the fight is watched from ([x, z]), or null with nobody watching (:145): the man played's hips while he is in it;
        /// with him out of it, or nobody played, in a large battle with the camera's view handed in, what the camera looks at (`world.view.at`).
        /// </summary>
        public static double[] WatchPlace(World world)
        {
            Fighter man = world.Perceiver == null ? null : JsObj.At(world.Fighters, world.Perceiver.Value);
            if (man != null && man.State != FighterStates.Out && man.Fled != true) return Hips(man);
            double[] viewAt = ViewAtOf(world);
            if (TableOn(world) && viewAt != null) return viewAt;
            return man != null ? Hips(man) : null;
        }

        private static double ApartFrom(Fighter fighter, double[] place) => JsMath.Hypot(fighter.X[P.Pelvis * 3] - place[0], fighter.X[P.Pelvis * 3 + 2] - place[1]);

        /// <summary>
        /// Whether a man may fight by the table now (:158): on his feet (a rider in a steady saddle), free, unperceived, and far from the man
        /// played (or, with none in the fight, from what the camera looks at: watchPlace) and the camera.
        /// </summary>
        public static bool TableEligible(World world, Fighter fighter)
        {
            if (fighter.Mount != null && (fighter.Mount.State != "up" || HorseAirOf(fighter.Mount))) return false;
            if (fighter.Player == true || fighter.State != FighterStates.Up || fighter.Unperceived != true || fighter.Climbing != null || fighter.Caught != null || fighter.Holding.Kind != JsKind.Undefined) return false;
            if (fighter.Clinch != null || fighter.Pin != null || fighter.Finisher != null || fighter.Netted != null || fighter.Crawling == true || fighter.Fled == true || fighter.Dormant == true || fighter.Hidden == true || DrivenOf(fighter)) return false;
            double[] place = WatchPlace(world);
            if (place == null) return false;
            double far = FullCircleOf(world).Far;
            if (ApartFrom(fighter, place) < far) return false;
            double[] eye = ViewEyeOf(world);
            if (eye != null && ApartFrom(fighter, eye) < far) return false;
            return true;
        }

        // ---- :171 ghostable, :179 ghostNow, :196 ghostStill ----------------------------------------------------------------------------------

        /// <summary>Whether a man may be a ghost or fight by the table at all: eligible (tableEligible), without a missile weapon (:171).</summary>
        public static bool Ghostable(World world, Fighter fighter)
        {
            StyleSpec style = null;
            if (fighter.Style != null) world.Tables.Moves.Styles.TryGetValue(fighter.Style, out style);
            return style?.Ranged == null && TableEligible(world, fighter);
        }

        /// <summary>
        /// Whether a ghostable man may be a ghost now (:179): no enemy within `near` m of him who is not (a man in the physics, a shooter: a pose
        /// could neither be struck by him nor strike him). Men at grips go to the table or stay in the physics together.
        /// </summary>
        public static bool GhostNow(World world, Fighter fighter)
        {
            if (!Ghostable(world, fighter)) return false;
            TableDuelTable table = world.Tables.Config.TableDuel;
            double x = fighter.X[P.Pelvis * 3];
            double z = fighter.X[P.Pelvis * 3 + 2];
            // (`crowdNear(world, [[x, z, radius]])`, the men the live grid has near him in index order, in the engine's list; all of them with no grid live.)
            List<ICrowdFighter> near = world.Engine.Ai.Scratch.GhostNear;
            bool gridded = CrowdGridFns.CrowdNearPointInto(world, x, z, table.Near, near);
            int count = gridded ? near.Count : world.Fighters.Count;
            for (int i = 0; i < count; i += 1)
            {
                Fighter other = gridded ? (Fighter)near[i] : world.Fighters[i];
                // (Nor one crawling, nor one at a man on the floor (finisher.js): neither is in an exchange with a man standing.)
                if (other == fighter || other.Corner == fighter.Corner || other.Corner == "grey" || other.State != FighterStates.Up || other.Crawling == true || other.Finisher != null) continue;
                if (JsMath.Hypot(other.X[P.Pelvis * 3] - x, other.X[P.Pelvis * 3 + 2] - z) < table.Near && !Ghostable(world, other)) return false;
            }
            return true;
        }

        /// <summary>
        /// Whether he is (still) a ghost, each step (:196): ghostNow looked at on his own beat, every TABLE_DUEL `ghostCheck` steps (spread by his
        /// id); between, a ghost stays one while he is standing and unperceived, and a man who is not waits for his beat.
        /// </summary>
        public static bool GhostStill(World world, Fighter fighter)
        {
            if ((((double)(world.Steps ?? 0)) + fighter.Id) % world.Tables.Config.TableDuel.GhostCheck == 0) return GhostNow(world, fighter);
            return fighter.Ghost == true && fighter.State == FighterStates.Up && fighter.Unperceived == true;
        }

        // ---- :202 leaveTable, :210 keepTable, :248 joinTable ---------------------------------------------------------------------------------

        /// <summary>Let a man go from the table: he thinks and fights in the physics again from where he stands (:202).</summary>
        public static void LeaveTable(Fighter fighter)
        {
            fighter.TableDuel = null;
            fighter.JsSetUndefined("tableDuel"); // tableduel.js:203 `fighter.tableDuel = undefined`
        }

        /// <summary>
        /// For a man at the table, before his think (:210): whether he stays (rechecked every TABLE_DUEL.recheck s), and if so, held to his man;
        /// `true` if his think is to be skipped. `strike(loser, collapse, winner)` is the caller's (physics.js openVessel's way down).
        /// </summary>
        public static bool KeepTable(World world, Fighter fighter, double dt, Action<Fighter, double, Fighter> strike)
        {
            TableDuel duel = fighter.TableDuel;
            if (duel == null) return false;
            TableDuelTable table = world.Tables.Config.TableDuel;
            Fighter foe = JsObj.At(world.Fighters, duel.Foe);
            if (foe == null || foe.State != FighterStates.Up || fighter.State != FighterStates.Up || foe.TableStruck == true || fighter.TableStruck == true)
            {
                LeaveTable(fighter);
                return false;
            }
            if (world.Time >= duel.CheckAt)
            {
                if (!GhostNow(world, fighter) || !GhostNow(world, foe))
                {
                    LeaveTable(fighter);
                    return false;
                }
                duel.CheckAt = world.Time + table.Recheck;
            }
            // Held to him: standing, facing him, no blow under way (the pose stands in for the exchange).
            fighter.Move = 0;
            fighter.Running = false;
            // (`fighter.goTo = undefined`: the census types goTo, seen null, undefined and an array, as one nullable field.)
            fighter.GoTo = null;
            fighter.JsSetUndefined("goTo");
            fighter.Focus = foe.Id;
            fighter.FaceFoe = true;
            // Each step the exchange may end: one of the two goes down.
            if (world.Rng.Next() < dt / table.MeanSeconds)
            {
                double mine = JsMath.Pow(FightingStrength(world, fighter), table.Sharpness);
                double theirs = JsMath.Pow(FightingStrength(world, foe), table.Sharpness);
                bool won = world.Rng.Next() < mine / (mine + theirs);
                Fighter winner = won ? fighter : foe;
                Fighter loser = won ? foe : fighter;
                strike(loser, table.Collapse, winner);
                // (Going down: no more exchanges for him at the table, his others let go; a pose still, he falls as any man bleeding out.)
                loser.TableStruck = true;
                // (Counted, for tools/tableduel.js: the men the table put down, by side.)
                if (world.TableDowned == null)
                {
                    world.TableDowned = new OrderedMap<string, double>(jsObjectKeys: true);
                }
                world.TableDowned[loser.Corner] = (world.TableDowned.TryGetValue(loser.Corner, out double downed) ? downed : 0) + 1;
                LeaveTable(fighter);
                if (foe.TableDuel?.Foe == fighter.Id) LeaveTable(foe);
            }
            return true;
        }

        /// <summary>After a man's think: to the table, if he and the man he is on are both eligible and at grips (:248).</summary>
        public static void JoinTable(World world, Fighter fighter)
        {
            if (fighter.TableDuel != null || fighter.Focus == null) return;
            TableDuelTable table = world.Tables.Config.TableDuel;
            Fighter foe = JsObj.At(world.Fighters, fighter.Focus.Value);
            if (foe == null || fighter.TableStruck == true || foe.TableStruck == true || ApartFrom(fighter, Hips(foe)) > table.Reach || !GhostNow(world, fighter) || !GhostNow(world, foe)) return;
            fighter.TableDuel = new TableDuel { Foe = foe.Id, Since = world.Time, CheckAt = world.Time + table.Recheck };
            fighter.JsSet("tableDuel"); // tableduel.js:252 (new and last, or in the place leaveTable's undefined kept)
        }

        // ---- :260 keptInFull -----------------------------------------------------------------------------------------------------------------

        /// <summary>keptInFull's `{ id, score }`.</summary>
        internal readonly struct Ranked
        {
            public readonly double Id;
            public readonly double Score;

            public Ranked(double id, double score)
            {
                Id = id;
                Score = score;
            }
        }

        /// <summary>
        /// The men perceived (`perceived(man)`) who stay in full (a Set of ids) (:260): every one within `far` of the man played or the camera, and
        /// of the rest the nearest to him (a man kept last think counted `keep` as far), up to TABLE_DUEL.inFull in all. The others perceived
        /// are let go to the poses and the table. (Both as fullCircle has them.)
        /// </summary>
        public static OrderedSet<double> KeptInFull(World world, IPerceptionView view, Func<Fighter, bool> perceived)
        {
            FullCircle circle = FullCircleOf(world);
            OrderedSet<double> before = world.InFull ?? new OrderedSet<double>();
            AiScratch scratch = world.Engine.Ai.Scratch;
            List<double> close = scratch.InFullClose;
            List<Ranked> rest = scratch.InFullRest;
            close.Clear();
            rest.Clear();
            double[] eye = view.Eye;
            double keep = world.Tables.Config.TableDuel.Keep;
            for (int i = 0; i < world.Fighters.Count; i += 1)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.State == FighterStates.Out || fighter.Dormant == true || !perceived(fighter)) continue;
                double fromMan = JsMath.Hypot(fighter.X[P.Pelvis * 3] - view.At[0], fighter.X[P.Pelvis * 3 + 2] - view.At[1]);
                double fromEye = JsMath.Hypot(fighter.X[P.Pelvis * 3] - eye[0], fighter.X[P.Pelvis * 3 + 2] - eye[1]);
                double apart = Js.Min(fromMan, fromEye);
                if (apart < circle.Far || fighter.Mount != null || (view.Engaged != null && view.Engaged.Contains(fighter.Id))) close.Add(fighter.Id);
                else rest.Add(new Ranked(fighter.Id, apart * (before.Contains(fighter.Id) ? keep : 1)));
            }
            Js.StableSort(rest, (a, b) => OrNumber(a.Score - b.Score, a.Id - b.Id), ref scratch.InFullFrom, ref scratch.InFullTo);
            // (Two sets in turn: the one the world holds is `before`, read above and let go below.)
            if (scratch.InFullA == null) { scratch.InFullA = new OrderedSet<double>(); scratch.InFullB = new OrderedSet<double>(); }
            OrderedSet<double> kept = ReferenceEquals(world.InFull, scratch.InFullA) ? scratch.InFullB : scratch.InFullA;
            kept.Clear();
            for (int i = 0; i < close.Count; i += 1) kept.Add(close[i]);
            for (int i = 0; i < rest.Count; i += 1)
            {
                if (kept.Count >= circle.InFull) break;
                kept.Add(rest[i].Id);
            }
            world.InFull = kept;
            world.JsSet("inFull");
            return kept;
        }

        /// <summary>`a || b` on numbers: 0 and NaN fall through.</summary>
        private static double OrNumber(double a, double b) => a != 0 && !double.IsNaN(a) ? a : b;

        // ---- the source's small reads ----------------------------------------------------------------------------------------------------------

        /// <summary>JS truthiness of a JsValue.</summary>
        private static bool Truthy(JsValue v)
        {
            switch (v.Kind)
            {
                case JsKind.Bool: return v.Number != 0;
                case JsKind.Number: return v.Number != 0 && !double.IsNaN(v.Number);
                case JsKind.String: return v.Text.Length > 0;
                case JsKind.Object:
                case JsKind.Function: return true;
                default: return false;
            }
        }

        // ---- keys the census (needs/c7-5e-fire-guns.md; E4a typed them; E4c added `world.view.at`) --------------------------------------------

        /// <summary>`world.detailShare` (sim.js:204).</summary>
        private static double? DetailShareOf(World world) => world.DetailShare;

        /// <summary>`world.view?.at` (sim.js:220, main.js:1073 cameraView): View.At, a key no recorded view holds (E4c's ADDED: the page sets it).</summary>
        private static double[] ViewAtOf(World world) => world.View?.At;

        /// <summary>`world.view?.eye`.</summary>
        private static double[] ViewEyeOf(World world) => world.View?.Eye;

        /// <summary>`fighter.mount.air` (mounted.js), truthy.</summary>
        private static bool HorseAirOf(Horse horse) => horse.Air != null;

        /// <summary>`fighter.driven` (lastgate.js:535, :546), truthy.</summary>
        private static bool DrivenOf(Fighter fighter) => fighter.Driven == true;

        // ---- placeholders: other slices' code (the lead swaps in the real calls at integration) ----------------------------------------------

        /// <summary>`outfitOf(fighter.body.inputs).kind`: Outfits.OutfitOf over BodyInputs as IOutfitInputs (C6b.3's seam, since A8a), the world's memo.</summary>
        private static string OutfitKindOf(World world, Fighter fighter) => Outfits.OutfitOf(world.Tables, world.Memo, fighter.Body.Inputs).Kind;
    }
}
