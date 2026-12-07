using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    // Ports src/moves.js: the fighting styles and their moves, and the small functions over them.
    //
    // The tables (MOVES, DEFENCES, STYLES, STRATEGIES) are read from Sim/Data/moves.json: that is the module's tables as they stand once the
    // module has run, which includes the moves its own code derives at import (the mirrored moves, the player's tap moves, the thrusts'
    // low zone). The record types are generated from that data (Tools~/gen-moves.mjs -> MovesTypes.g.cs). POINT_ROOM and TAP_SIDES, which
    // the data export does not carry, come from MovesTapData.g.cs, generated from the module. The derived lists (STYLE_KEYS,
    // CUSTOM_STYLE_KEYS, TAP_MOVES) are computed by the module's own algorithm (MovesTap.cs), which on the baked data adds no move.
    //
    // The tables are instance state (no static state in Hacs.Sim): one Moves per run, in Tables (a later slice).

    /// <summary>The body a move's targets and reach are worked on: the fields of the source's `body` (height, `reach`, `lengths`) that moves.js reads.</summary>
    // SEAM (C6a): body.js's BodyModel implements this.
    public interface IMoveBody
    {
        double HeightM { get; }
        double Reach { get; }
        double Ankle { get; }
        double Shank { get; }
        double Thigh { get; }
        double HeadRadius { get; }
    }

    /// <summary>The weapon spec fields moves.js reads. A number the spec lacks (JS undefined) is null.</summary>
    // SEAM (C6a): weapons.js's WeaponSpec implements this.
    public interface IMoveWeapon
    {
        bool Ranged { get; }
        double? StrikeFrom { get; }
        double? Reach { get; }
        double? Length { get; }
        /// <summary>Whether the spec has a `halfSword` grip.</summary>
        bool HasHalfSword { get; }
        /// <summary>`halfSword.along`; null when absent (a `halfSword` without it gives NaN in moveRange, as JS's undefined does).</summary>
        double? HalfSwordAlong { get; }
    }

    /// <summary>The fighter fields pointRoomOf reads.</summary>
    // SEAM (C7.1): the engine's Fighter implements this.
    public interface IMoveFighter
    {
        IMoveBody Body { get; }
        /// <summary>`fighter.weapon.spec` when `fighter.weapon?.held`, else null.</summary>
        IMoveWeapon HeldWeapon { get; }
    }

    /// <summary>How a man kicks (strikeTargets' `form`): his hips' and knee's highest, and how far the knee is chambered (0 to 1). Null is JS undefined.</summary>
    public sealed class KickForm
    {
        public double? Ceiling;
        public double? KneeCeiling;
        public double? Chamber;
    }

    /// <summary>The source's TAP_SIDES: see src/moves.js.</summary>
    public sealed class TapSides
    {
        public readonly double Lateral;
        public readonly double AngledHand;
        public readonly double AngledIn;
        public readonly double BackhandWindup;
        public readonly OrderedSet<string> LimbPaths;
        public readonly MoveSpec Jab;
        public readonly OrderedSet<string> NoJab;

        public TapSides(DataNode n)
        {
            Lateral = n["lateral"].Number();
            AngledHand = n["angledHand"].Number();
            AngledIn = n["angledIn"].Number();
            BackhandWindup = n["backhandWindup"].Number();
            LimbPaths = Strings(n["limbPaths"]);
            Jab = MoveSpec.Read(n["jab"]);
            NoJab = Strings(n["noJab"]);
        }

        private static OrderedSet<string> Strings(DataNode set)
        {
            var r = new OrderedSet<string>();
            for (int i = 0; i < set.Count; i++) r.Add(set[i].Text());
            return r;
        }
    }

    public sealed partial class Moves
    {
        /// <summary>MOVES, in the source's key order (the module's own moves first, then the ones it derives).</summary>
        public readonly OrderedMap<string, MoveSpec> All = new OrderedMap<string, MoveSpec>();
        public readonly OrderedMap<string, DefenceSpec> Defences = new OrderedMap<string, DefenceSpec>();
        public readonly OrderedMap<string, StyleSpec> Styles = new OrderedMap<string, StyleSpec>();
        public readonly OrderedMap<string, StrategySpec> Strategies = new OrderedMap<string, StrategySpec>();
        /// <summary>STYLE_KEYS: the styles a player can pick (not `hidden`).</summary>
        public readonly List<string> StyleKeys = new List<string>();
        /// <summary>CUSTOM_STYLE_KEYS: the styles the custom builder offers (not `hidden`, or `custom`).</summary>
        public readonly List<string> CustomStyleKeys = new List<string>();
        /// <summary>TAP_MOVES: for each style that has some, the player's extra blows (names in All).</summary>
        public readonly OrderedMap<string, List<string>> TapMoves = new OrderedMap<string, List<string>>();
        public readonly TapSides TapSides;
        /// <summary>POINT_ROOM.deadFrom.</summary>
        public readonly double PointRoomDeadFrom;

        /// <summary>Reads the tables of Sim/Data/moves.json (<paramref name="tables"/> is its "tables" node) and runs the module's derivations over them.</summary>
        public static Moves Load(DataNode tables) => new Moves(tables);

        private Moves(DataNode tables)
        {
            DataNode tap = Data.Parse(MovesTapData.Json, "MovesTapData")["tables"];
            PointRoomDeadFrom = tap["POINT_ROOM"]["deadFrom"].Number();
            TapSides = new TapSides(tap["TAP_SIDES"]);
            foreach (var m in tables["MOVES"].Members) All[m.Key] = MoveSpec.Read(m.Value); // js-for-of
            foreach (var m in tables["DEFENCES"].Members) Defences[m.Key] = DefenceSpec.Read(m.Value); // js-for-of
            foreach (var m in tables["STYLES"].Members) Styles[m.Key] = StyleSpec.Read(m.Value); // js-for-of
            foreach (var m in tables["STRATEGIES"].Members) Strategies[m.Key] = StrategySpec.Read(m.Value); // js-for-of
            // A5a-null: the objects the source's tables share (a spread's nested objects, the mirrored moves' mass and zones) one object here too.
            MovesRead.ShareAsTheSource(this);
            foreach (var m in Styles) // js-for-of
            {
                if (m.Value.Hidden != true) StyleKeys.Add(m.Key);
                if (m.Value.Hidden != true || m.Value.Custom == true) CustomStyleKeys.Add(m.Key);
            }
            BuildTapMoves();
        }

        /// <summary>The keys of an object, as Object.keys lists them (a snapshot, as JS's is).</summary>
        private static List<string> Keys<V>(OrderedMap<string, V> map)
        {
            var keys = new List<string>(map.Count);
            foreach (var m in map) keys.Add(m.Key); // js-for-of
            return keys;
        }

        /// <summary>Which moves the style can use, for the player's pad (an unknown style has the boxer's).</summary>
        public List<string> MovesFor(string styleKey)
        {
            StyleSpec style = null;
            if (styleKey != null) Styles.TryGetValue(styleKey, out style);
            return Keys(style?.Attacks ?? Styles["boxing"].Attacks);
        }

        /// <summary>Every blow the player can tap with a style: its own attacks and the ones from the other side made for him.</summary>
        public List<string> TapAttacks(string styleKey)
        {
            StyleSpec style = null;
            if (styleKey != null) Styles.TryGetValue(styleKey, out style);
            List<string> all = style?.Attacks != null ? Keys(style.Attacks) : new List<string>();
            List<string> taps = null;
            if (styleKey != null) TapMoves.TryGetValue(styleKey, out taps);
            for (int i = 0; taps != null && i < taps.Count; i++) all.Add(taps[i]);
            return all;
        }

        /// <summary>
        /// Where a fighter's long weapon begins to strike, as a distance between hips (m): his reach, the dead length, and his man's head's radius.
        /// Null for a weapon that strikes from near the hands (POINT_ROOM.deadFrom), or none held. (A weapon with no `strikeFrom` gives NaN, as JS's undefined sums.)
        /// </summary>
        public double? PointRoomOf(IMoveFighter fighter, IMoveFighter man)
        {
            IMoveWeapon weapon = fighter.HeldWeapon;
            if (weapon == null || weapon.Ranged || weapon.StrikeFrom < PointRoomDeadFrom) return null;
            return fighter.Body.Reach + (weapon.StrikeFrom ?? double.NaN) + man.Body.HeadRadius;
        }

        /// <summary>How far a move reaches from the attacker's pelvis, for choosing moves by distance.</summary>
        public static double MoveRange(MoveSpec move, IMoveBody body, IMoveWeapon weapon = null)
        {
            double legReach = body.Thigh + body.Shank;
            if (move.Reach == "gun") return 30;
            // A whip strikes with its thong's tip: its own `reach`, not its handle's length.
            if (move.Reach == "weapon" && weapon != null && Js.Or(weapon.Reach, 0) != 0) return body.Reach * 1.05 + weapon.Reach.Value;
            // (A sliding grip's move reaches with the length it holds out ahead, `lead`.)
            if (move.Reach == "weapon") return body.Reach * 1.05 + (move.Lead ?? weapon?.Length ?? 0) * (move.Mode == "thrust" ? 0.9 : 0.85) + (move.Lunge ?? 0) * body.HeightM;
            // At the half-sword: a short spear, the hand on the blade reaching as far as a hand does and the point only the blade beyond it.
            if (move.Half == true && weapon != null && weapon.HasHalfSword) return body.Reach * 1.05 + (weapon.Length ?? double.NaN) * (1 - (weapon.HalfSwordAlong ?? double.NaN));
            if (move.Reach == "leg") return legReach * 1.25;
            if (move.Reach == "close") return body.Reach * 0.95;
            return body.Reach * 1.3;
        }

        private static double[] Add(double[] a, double x, double y, double z) => new[] { a[0] + x, a[1] + y, a[2] + z };

        /// <summary>
        /// Local targets for a strike at time t, aimed at `aim` (x forward, y up, z left): any of lHand, rHand, lElbow, rElbow, lFoot, rFoot, lKnee, rKnee,
        /// in the order the source gives them. `form` (optional) is how this man kicks.
        /// </summary>
        public static OrderedMap<string, double[]> StrikeTargets(MoveSpec move, double t, double[] aim, IMoveBody body, double followThrough, KickForm form = null)
        {
            double side = move.Limb[0] == 'l' ? 1 : -1;
            string s = move.Limb.Substring(0, 1);
            double H = body.HeightM;
            bool windingUp = t < move.Windup;
            double hipY = body.Ankle + body.Shank + body.Thigh;
            // A kick goes no higher than his hips let it: aimed above that, it lands where it can.
            if (form != null && Js.Or(form.Ceiling, 0) != 0 && move.Reach == "leg" && aim[1] > form.Ceiling.Value) aim = new[] { aim[0], form.Ceiling.Value, aim[2] };
            double chamber = form?.Chamber ?? 0;
            var r = new OrderedMap<string, double[]>();
            switch (move.Path)
            {
                case "straight":
                    r[s + "Hand"] = Add(aim, followThrough, 0, 0);
                    return r;
                case "hook":
                    r[s + "Hand"] = windingUp ? Add(aim, -0.2, 0.02, 0.38 * side) : Add(aim, 0.06, 0, -0.2 * side);
                    return r;
                case "upper":
                    r[s + "Hand"] = windingUp ? Add(aim, -0.18, -0.38, 0) : Add(aim, 0.06, 0.16, 0);
                    return r;
                case "club":
                    // Raised high over the shoulder, then down onto him and through.
                    r[s + "Hand"] = windingUp ? Add(aim, -0.3, 0.5, 0.12 * side) : Add(aim, 0.08, -0.32, -0.02 * side);
                    return r;
                case "swipe":
                    // Opened wide out to the side, then swept round across him.
                    r[s + "Hand"] = windingUp ? Add(aim, -0.25, 0.08, 0.6 * side) : Add(aim, 0.12, -0.05, -0.4 * side);
                    return r;
                case "elbow":
                {
                    // The elbow sweeps across at head height; the fist folds to the ear.
                    double[] elbow = windingUp ? Add(aim, -0.32, 0.04, 0.42 * side) : Add(aim, 0.1, -0.02, -0.3 * side);
                    r[s + "Elbow"] = elbow;
                    r[s + "Hand"] = Add(elbow, -0.06, 0.06, -0.16 * side);
                    return r;
                }
                case "upElbow":
                {
                    double[] elbow = windingUp ? Add(aim, -0.2, -0.32, 0.05 * side) : Add(aim, 0.04, 0.18, 0);
                    r[s + "Elbow"] = elbow;
                    r[s + "Hand"] = Add(elbow, -0.05, 0.14, -0.04 * side);
                    return r;
                }
                case "knee":
                {
                    // Knee up and through; the foot tucks under and behind it.
                    double[] knee = windingUp ? new[] { 0.15 * H, hipY * 0.85, 0.06 * side } : Add(aim, 0.08, -0.02, 0);
                    r[s + "Knee"] = knee;
                    r[s + "Foot"] = Add(knee, -0.22, -0.3, 0);
                    return r;
                }
                case "roundhouse":
                {
                    // Open out to the side, level with the target; then sweep the shin across it and through.
                    if (windingUp)
                    {
                        double[] open = Add(aim, -0.12, 0.04, 0.55 * side);
                        if (chamber == 0 || double.IsNaN(chamber))
                        {
                            r[s + "Foot"] = open;
                            return r;
                        }
                        // Chambered: the knee drawn up and turned towards the line first (as high as the mark, no higher than his hips let
                        // it), the foot folded in under it; the shin then snaps out round from the knee.
                        double kneeY = Js.Min(Js.Max(aim[1], hipY) - 0.05 * H, form?.KneeCeiling ?? double.PositiveInfinity);
                        double[] knee = { 0.16 * H, kneeY, 0.12 * H * side };
                        double[] folded = Add(knee, -0.04 * H, -body.Shank * 0.55, 0.14 * H * side);
                        r[s + "Knee"] = knee;
                        r[s + "Foot"] = new[] { open[0] + (folded[0] - open[0]) * chamber, open[1] + (folded[1] - open[1]) * chamber, open[2] + (folded[2] - open[2]) * chamber };
                        return r;
                    }
                    r[s + "Foot"] = Add(aim, 0.06, 0, -0.35 * side);
                    return r;
                }
                case "pushBoth":
                {
                    // Both palms into his chest, a shoulder's width apart, and through.
                    double through = windingUp ? -0.12 : followThrough;
                    r["lHand"] = Add(aim, through, 0, 0.12);
                    r["rHand"] = Add(aim, through, 0, -0.12);
                    return r;
                }
                case "teep":
                {
                    // Knee up in front, then the sole drives straight out into the target.
                    // (Chambered, the knee comes up higher, towards the mark, before the push: no higher than his hips let it.)
                    if (windingUp)
                    {
                        double kneeY = Js.Min(hipY * 0.98 + Js.Max(0, aim[1] - hipY) * chamber * 0.6, form?.KneeCeiling ?? double.PositiveInfinity);
                        r[s + "Foot"] = new[] { 0.12 * H, kneeY * 0.56, 0.05 * side };
                        r[s + "Knee"] = new[] { 0.18 * H, kneeY, 0.05 * side };
                        return r;
                    }
                    r[s + "Foot"] = Add(aim, followThrough * 0.8, 0, 0);
                    return r;
                }
                default:
                    return r;
            }
        }

        /// <summary>
        /// A move done with the other arm: the same path mirrored across the body. (moves.js's `mirrored`; its results are in the data.)
        /// JS's `...change` would also copy a key set to undefined; no caller in src passes one (all five are literals in moves.js), so an absent field of `change` changes nothing.
        /// </summary>
        public static MoveSpec Mirrored(MoveSpec move, MoveSpec change = null)
        {
            MoveSpec r = move.Copy();
            r.Limb = move.Limb.StartsWith("r", StringComparison.Ordinal) ? "l" + move.Limb.Substring(1) : move.Limb;
            r.Twist = -(move.Twist ?? 0);
            r.From = Place(move.From);
            r.To = Place(move.To);
            r.Mid = Flip(move.Mid);
            if (change != null) r.Override(change);
            return r;
        }

        private static double[] Flip(double[] v) => v == null ? null : new[] { v[0], v[1], -v[2] };

        private static MovePlace Place(MovePlace at) => at == null ? null : new MovePlace { Hand = Flip(at.Hand), Dir = Flip(at.Dir) };
    }
}
