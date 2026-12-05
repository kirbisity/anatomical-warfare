using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    public sealed partial class MoveSpec
    {
        /// <summary>JS truthiness of `hilt` ('cross' or true: the hilt end strikes).</summary>
        public bool HiltTruthy => !string.IsNullOrEmpty(HiltText) || HiltFlag == true;
    }

    // The player's blows from either side (moves.js, "the tap on his man"): a style's swings mostly come from one side; the other side's are
    // made as data, each the mirror of one he has. The source makes them once when the module is imported, adding them to MOVES; the data
    // already holds them, so here the same algorithm finds each style's list (TAP_MOVES) and adds a move only if one is missing.
    public sealed partial class Moves
    {
        private static bool Falsy(double x) => x == 0 || double.IsNaN(x);

        /// <summary>
        /// The side a blow comes from, in his frame: +1 his +z side, -1 his -z, 0 down the middle. A swing comes from where it starts, across to where it
        /// ends; a hook or a kick round from the limb's own side; a thrust (but an angled one), a straight blow, an uppercut down the middle.
        /// </summary>
        public double BlowSide(MoveSpec spec)
        {
            if (spec == null || spec.Kind != "strike") return 0;
            if (spec.Path == "blade")
            {
                if (spec.Mode == "thrust" || spec.To == null) return spec.Angled ?? 0;
                double across = spec.From.Hand[2] - spec.To.Hand[2];
                return Math.Abs(across) < TapSides.Lateral ? 0 : Js.Sign(across);
            }
            if (spec.Path != null && TapSides.LimbPaths.Contains(spec.Path)) return spec.Limb != null && spec.Limb.Length > 0 && spec.Limb[0] == 'l' ? 1 : -1;
            return 0;
        }

        /// <summary>A blow turned over across his middle: a weapon's in the same hand (its path and line mirrored), an empty hand's in the other.</summary>
        public MoveSpec TapMirror(string name, MoveSpec spec)
        {
            MoveSpec mirror = spec.Copy();
            mirror.MirrorOf = name;
            mirror.Twist = -(spec.Twist ?? 0);
            if (spec.Turn.HasValue) mirror.Turn = -spec.Turn.Value;
            if (spec.Path != "blade")
            {
                if (spec.Limb[0] == 'l') mirror.Limb = "r" + spec.Limb.Substring(1);
                else if (spec.Limb[0] == 'r') mirror.Limb = "l" + spec.Limb.Substring(1);
                return mirror;
            }
            mirror.From = TapPlace(spec.From);
            mirror.To = TapPlace(spec.To);
            mirror.Mid = Flip(spec.Mid);
            mirror.CounterArm = Flip(spec.CounterArm);
            // (Across from the hand's own side: a backhand, the arm brought over first.)
            if (BlowSide(mirror) == (spec.Limb[0] == 'l' ? -1 : 1))
            {
                double more = TapSides.BackhandWindup;
                mirror.Windup = (spec.Windup ?? double.NaN) + more;
                mirror.ExtendUntil = (spec.ExtendUntil ?? double.NaN) + more;
                mirror.Duration = (spec.Duration ?? double.NaN) + more;
            }
            return mirror;
        }

        private static MovePlace TapPlace(MovePlace at)
        {
            if (at == null) return null;
            MovePlace r = at.Copy();
            r.Hand = Flip(at.Hand);
            r.Dir = Flip(at.Dir);
            return r;
        }

        /// <summary>A thrust made from out on one side (`side`, his frame) and angled in at him.</summary>
        public MoveSpec TapAngled(string name, MoveSpec spec, double side)
        {
            double[] hand = spec.From.Hand;
            double[] dir = spec.From.Dir;
            double dx = dir[0], dy = dir[1];
            MovePlace from = spec.From.Copy();
            from.Hand = new[] { hand[0], hand[1], side * TapSides.AngledHand };
            from.Dir = new[] { dx, dy, -side * TapSides.AngledIn * JsMath.Hypot(dx, dy) };
            MoveSpec r = spec.Copy();
            r.MirrorOf = name;
            r.Angled = side;
            r.From = from;
            return r;
        }

        /// <summary>Whether a style's blow `a` already has its fellow from the other side in `b` (the same path, about the same heights).</summary>
        public bool TapFellows(MoveSpec a, MoveSpec b)
        {
            if (a.Path != b.Path || BlowSide(b) != -BlowSide(a)) return false;
            if (a.Path != "blade") return string.Join(",", a.Zones) == string.Join(",", b.Zones) && a.Limb.EndsWith("Hand", StringComparison.Ordinal) == b.Limb.EndsWith("Hand", StringComparison.Ordinal);
            // (Two blades: the other hand's cut from the other side is its fellow, as the wakizashi's is the katana's.)
            return a.Mode == b.Mode && Math.Abs(a.From.Hand[1] - b.From.Hand[1]) < 0.12 && Math.Abs(a.To.Hand[1] - b.To.Hand[1]) < 0.15;
        }

        private void BuildTapMoves()
        {
            List<string> styleNames = Keys(Styles);
            for (int k = 0; k < styleNames.Count; k++)
            {
                string key = styleNames[k];
                StyleSpec style = Styles[key];
                var own = new List<string>();
                List<string> attackNames = style.Attacks != null ? Keys(style.Attacks) : new List<string>();
                for (int i = 0; i < attackNames.Count; i++)
                {
                    MoveSpec m;
                    if (All.TryGetValue(attackNames[i], out m) && m.Kind == "strike" && m.Art != true && string.IsNullOrEmpty(m.With) && m.Bash != true && m.Push != true) own.Add(attackNames[i]);
                }
                var added = new List<string>();
                // The moves he has, own and made so far (the source's `has()`).
                List<MoveSpec> Has()
                {
                    var all = new List<MoveSpec>(own.Count + added.Count);
                    for (int i = 0; i < own.Count; i++) all.Add(All[own[i]]);
                    for (int i = 0; i < added.Count; i++) all.Add(All[added[i]]);
                    return all;
                }
                for (int i = 0; i < own.Count; i++)
                {
                    string name = own[i];
                    MoveSpec spec = All[name];
                    if (Falsy(BlowSide(spec))) continue;
                    bool hasFellow = false;
                    List<MoveSpec> has = Has();
                    for (int j = 0; j < has.Count && !hasFellow; j++) hasFellow = TapFellows(spec, has[j]);
                    if (hasFellow) continue;
                    // An empty hand's fellow may be a move already made (a rear hook for the hook, a left club for the right).
                    string made = null;
                    List<string> allNames = Keys(All);
                    for (int j = 0; j < allNames.Count && made == null; j++)
                    {
                        MoveSpec other = All[allNames[j]];
                        if (other.Art != true && other.Kind == "strike" && string.IsNullOrEmpty(other.MirrorOf) && TapFellows(spec, other) && spec.Path != "blade") made = allNames[j];
                    }
                    string mirror = made ?? name + "Mirror";
                    if (made == null && !All.ContainsKey(mirror)) All[mirror] = TapMirror(name, spec);
                    added.Add(mirror);
                }
                // Nothing from the sides at his body, or at his head: the thrust he has (that reaches there), angled in from each.
                bool Bare(string zone)
                {
                    List<MoveSpec> has = Has();
                    for (int i = 0; i < has.Count; i++)
                        if (!Falsy(BlowSide(has[i])) && Array.IndexOf(has[i].Zones, zone) >= 0) return false;
                    return true;
                }
                var thrusts = new List<string>();
                for (int i = 0; i < own.Count; i++)
                {
                    MoveSpec m = All[own[i]];
                    if (m.Path == "blade" && m.Mode == "thrust" && m.Couched == null && !m.HiltTruthy) thrusts.Add(own[i]);
                }
                var angledFor = new OrderedSet<string>();
                string[] zones = { "body", "head" };
                var bareZones = new List<string>();
                for (int i = 0; i < zones.Length; i++)
                    if (Bare(zones[i])) bareZones.Add(zones[i]);
                for (int i = 0; i < bareZones.Count; i++)
                    for (int j = 0; j < thrusts.Count; j++)
                        if (Array.IndexOf(All[thrusts[j]].Zones, bareZones[i]) >= 0) { angledFor.Add(thrusts[j]); break; }
                foreach (string thrust in angledFor) // js-for-of
                {
                    for (int s = 0; s < 2; s++)
                    {
                        double side = s == 0 ? 1 : -1;
                        string angled = thrust + (side > 0 ? "Plus" : "Minus");
                        if (!All.ContainsKey(angled)) All[angled] = TapAngled(thrust, All[thrust], side);
                        added.Add(angled);
                    }
                }
                // Only swings, nothing straight in at his body: a jab with the weapon's head, in the hand that swings it.
                string swing = null;
                for (int i = 0; i < own.Count && swing == null; i++)
                    if (All[own[i]].Path == "blade" && All[own[i]].Mode == "swing") swing = own[i];
                bool straight = false;
                List<MoveSpec> held = Has();
                for (int i = 0; i < held.Count && !straight; i++)
                    straight = Falsy(BlowSide(held[i])) && Array.IndexOf(held[i].Zones, "body") >= 0 && (held[i].Mode == "thrust" || held[i].Path == "straight" || held[i].Path == "pushBoth" || held[i].Path == "teep");
                if (swing != null && !straight && !(style.Weapon != null && TapSides.NoJab.Contains(style.Weapon)))
                {
                    string limb = All[swing].Limb;
                    string grip = All[swing].Grip;
                    string jab = "tapJab" + (limb[0] == 'l' ? "Left" : "") + (grip == "two" ? "Two" : "");
                    MoveSpec made = TapSides.Jab.Copy();
                    made.Limb = limb;
                    made.Grip = grip;
                    if (limb[0] == 'r')
                    {
                        made.Twist = -(made.Twist ?? double.NaN);
                        made.From = made.From.Copy();
                        made.From.Hand = Flip(made.From.Hand);
                    }
                    if (!All.ContainsKey(jab)) All[jab] = made;
                    added.Add(jab);
                }
                if (added.Count > 0) TapMoves[key] = added;
            }
            // A thrust with a weapon laid at the body (zones body then head) may be laid lower, at the thigh: the point under the skirts of a
            // breastplate, a do's kusazuri or a coat's hem, where the armour stops. (Not an art, laid at its own place; not a tap of another side's.)
            List<string> moveNames = Keys(All);
            for (int i = 0; i < moveNames.Count; i++)
            {
                MoveSpec spec = All[moveNames[i]];
                bool atBody = spec.Mode == "thrust" && spec.Reach == "weapon" && spec.Art != true && spec.TapName == null && spec.Zones != null && spec.Zones.Length == 2 && spec.Zones[0] == "body" && spec.Zones[1] == "head";
                if (atBody) spec.Zones = new[] { spec.Zones[0], spec.Zones[1], "legs" };
            }
        }
    }
}
