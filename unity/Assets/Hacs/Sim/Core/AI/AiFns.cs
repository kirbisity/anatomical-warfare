// src/ai.js's functions that read tables and plain values only (slice C8a, census class (a)), line for line, in the source's order. Its table is
// AiTables (d.Ai.Ai, gen-ai.mjs); MOVES, POINT_ROOM, STYLES are C2's (t.Moves), WORLD C1's (t.Config), weapons.js C6b.1's (Weapons, t.Weapons).
// The world-bound functions that today's engine types carry are in AiFns.Readers.cs; the rest wait for C8b (scratchpad c8a/CENSUS.md).
// `random` is the world's generator (world.random: Rng), drawn as the source draws it.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.AI
{
    /// <summary>
    /// What blowThrough reads of a harm mix (a weapon's `harm.swing` / `harm.thrust`, physics/arts.js hiltMix, or `{ blunt: 1 }`): a seam until C7.3b
    /// (hiltMix) and C8b choose the caller's type. A null field is an absent key (undefined).
    /// </summary>
    public sealed class HarmMix
    {
        public double? Cut;
        public double? Pierce;
        public double? Blunt;
    }

    /// <summary>
    /// What blowThrough reads of protection (physics.js protectionAt's result: C7.1 owns its type): a seam. A null field is an absent key.
    /// </summary>
    public sealed class ArmourOn
    {
        public double? Cut;
        public double? Pierce;
        public double? Blunt;
        public bool? Deflects;
    }

    public static partial class AiFns
    {
        private static double N(double? x) => x ?? double.NaN;

        // ---- ai.js:885 pickWeighted --------------------------------------------------------------------------------------------------------

        /// <summary>A key of `weights` drawn by its weight (only those above 0, in the object's order); the first such key, or null, if the roll runs past them.</summary>
        public static string PickWeighted(OrderedMap<string, double> weights, Rng random)
        {
            var keys = new List<string>();
            var values = new List<double>();
            foreach (KeyValuePair<string, double> entry in weights) // js-for-of (Object.entries: a copy, then filtered)
            {
                if (entry.Value > 0)
                {
                    keys.Add(entry.Key);
                    values.Add(entry.Value);
                }
            }
            double total = 0;
            for (int i = 0; i < values.Count; i++) total += values[i];
            double roll = random.Next() * total;
            for (int i = 0; i < keys.Count; i++)
            {
                roll -= values[i];
                if (roll <= 0) return keys[i];
            }
            return keys.Count > 0 ? keys[0] : null;
        }

        // ---- ai.js:2161 levelGap -----------------------------------------------------------------------------------------------------------

        /// <summary>How far the floor point (px, pz) is from the segment a-b on the floor.</summary>
        public static double LevelGap(double px, double pz, double ax, double az, double bx, double bz)
        {
            double dx = bx - ax;
            double dz = bz - az;
            double span = dx * dx + dz * dz;
            double t = span > 1e-12 ? Js.Max(0, Js.Min(1, ((px - ax) * dx + (pz - az) * dz) / span)) : 0;
            return JsMath.Hypot(ax + dx * t - px, az + dz * t - pz);
        }

        // ---- ai.js:2472 trait, :2498 phaseLength -------------------------------------------------------------------------------------------

        /// <summary>A man's cadence trait: e^(±AI.cadence.spread), one draw.</summary>
        public static double Trait(AiData d, Rng random) => JsMath.Exp((random.Next() * 2 - 1) * d.Ai.Ai.Cadence.Spread);

        /// <summary>A phase's length about `mean` (0.4 to 1.6 of it), one draw.</summary>
        public static double PhaseLength(Rng random, double mean) => mean * (0.4 + 1.2 * random.Next());

        // ---- ai.js:2890 chokedLead, :2918 strikesWithHead ------------------------------------------------------------------------------------

        /// <summary>
        /// Where a two-handed thrusting weapon is held choked up (AI.chokeUp): the lead hand's place along it, or null for a weapon or a style that
        /// is not one for it.
        /// </summary>
        public static double? ChokedLead(AiData d, Tables t, WeaponSpec spec, StyleSpec style)
        {
            var choke = d.Ai.Ai.ChokeUp;
            if (spec == null || spec.Slides == true || spec.Ranged == true || spec.LongGun == true || spec.Hands == "one" || N(spec.StrikeFrom) < t.Moves.PointRoomDeadFrom || N(spec.Length) + N(spec.Handle) > choke.Longest) return null;
            double all = 0;
            double thrust = 0;
            OrderedMap<string, double> attacks = style?.Attacks;
            if (attacks != null)
            {
                // (Object.entries(style.attacks) filtered to the moves struck with the weapon's head, summed in its order twice.)
                foreach (KeyValuePair<string, double> entry in attacks) // js-for-of (a copy: nothing here writes the style)
                    if (StrikesWithHead(t, entry.Key)) all += entry.Value;
                foreach (KeyValuePair<string, double> entry in attacks) // js-for-of
                    if (StrikesWithHead(t, entry.Key)) thrust += t.Moves.All[entry.Key].Mode == "thrust" ? entry.Value : 0;
            }
            if (!(all > 0) || thrust / all < choke.Thrusts) return null;
            double point = N(spec.Length) - N(spec.StrikeFrom);
            return Js.Min(N(spec.Length), point + Js.Max(choke.Keep * N(spec.StrikeFrom), (spec.Spacing ?? 0) + t.Config.World.Grip.HeadClear));
        }

        /// <summary>Whether a move is struck with the weapon's head (MOVES[name].reach 'weapon'); false for no such move.</summary>
        public static bool StrikesWithHead(Tables t, string name) => t.Moves.All.TryGetValue(name, out MoveSpec move) && move.Reach == "weapon";

        // ---- ai.js:3371 capKnot, :3374 standingWeighed -------------------------------------------------------------------------------------

        /// <summary>A knot's strength counted for at most AI.standing.most heads (a crowd is no stronger for its size past them).</summary>
        public static double CapKnot(AiData d, double strength, double heads) => heads > d.Ai.Ai.Standing.Most ? (strength * d.Ai.Ai.Standing.Most) / heads : strength;

        /// <summary>standingFear from the two knots' strengths and how far the nearest of theirs is (AI.standing).</summary>
        public static double StandingWeighed(AiData d, double ours, double theirs, double apart)
        {
            var spec = d.Ai.Ai.Standing;
            if (!Truthy(theirs) || !Truthy(ours)) return 0;
            double gap = JsMath.Log(theirs / ours);
            double coming = Js.Min(1, 1 - (apart - spec.Near) / (spec.Sight - spec.Near));
            return coming * (spec.Fear * Past(spec, gap) - spec.Steady * Past(spec, -gap));
        }

        private static double Past(AiStanding spec, double value) => Js.Max(0, Js.Min(1, (value - spec.Parity) / spec.Span));

        private static bool Truthy(double x) => x != 0 && !double.IsNaN(x);

        // ---- ai.js:5247 lungeReach ---------------------------------------------------------------------------------------------------------

        /// <summary>How far a move's lunge carries him (its step over its reach-out, AI.press.lunge of it).</summary>
        public static double LungeReach(AiData d, MoveSpec spec) => (spec.Step ?? 0) * Js.Max(0, N(spec.ExtendUntil) - N(spec.Windup) + (spec.StepLead ?? 0)) * d.Ai.Ai.Press.Lunge;

        // ---- ai.js:5365 ARMOUR_DRAWS, :5375 blowThrough ------------------------------------------------------------------------------------

        /// <summary>ai.js:5365: the armour's three draws of its proof (rolls of the edge-proof and puncture spreads).</summary>
        public const int ArmourDrawCount = 3;

        /// <summary>The `index`th of ARMOUR_DRAWS (1/6, 1/2, 5/6).</summary>
        public static double ArmourDraw(int index) => index == 0 ? 1.0 / 6 : index == 1 ? 1.0 / 2 : index == 2 ? 5.0 / 6 : double.NaN;

        /// <summary>
        /// What of a blow of `joules` and harm `mix` gets past protection `on`, in the mix's own units, as physics registerWeaponImpact reckons it
        /// (ai.js:5367-5374): an edge past the armour's proof, a point past its puncture, what it stops still a blow (BLADES.stopped of it).
        /// </summary>
        public static double BlowThrough(Tables t, HarmMix mix, ArmourOn on, double crush, double joules, double? width)
        {
            double edge = 0;
            double point = 0;
            double stopped = 0;
            for (int i = 0; i < ArmourDrawCount; i++)
            {
                double draw = ArmourDraw(i);
                if (N(mix.Cut) > 0)
                {
                    double edgeJoules = joules * N(mix.Cut);
                    double proof = Weapons.EdgeProofOf(t, on.Cut ?? 0, draw);
                    edge += (N(mix.Cut) * Weapons.EdgeThrough(t, on.Cut, Js.Max(0, edgeJoules - proof))) / edgeJoules;
                    if (on.Deflects != true) stopped += N(mix.Cut) * (Js.Min(edgeJoules, proof) / edgeJoules) * t.Weapons.Blades.Stopped;
                }
                if (N(mix.Pierce) > 0)
                {
                    double? across = N(mix.Cut) > 0 && width.HasValue && Truthy(width.Value) ? Weapons.CuttingWidth(t, width, on.Cut ?? 0) : width;
                    double goes = Weapons.PointThrough(t, joules, on.Pierce ?? 0, draw, across);
                    point += N(mix.Pierce) * goes;
                    stopped += N(mix.Pierce) * (1 - goes) * t.Weapons.Blades.Stopped;
                }
            }
            double blunt = Weapons.StoppedBlunt(t, N(mix.Blunt), stopped / ArmourDrawCount) * (1 - (on.Blunt ?? 0) * (1 - crush));
            return (edge + point) / ArmourDrawCount + blunt;
        }

        // ---- ai.js:5571 halfGuards --------------------------------------------------------------------------------------------------------

        /// <summary>One of a half-sword grip's guards (halfGuards' [name, guard, thrust]): its guard is the grip's own table object.</summary>
        public sealed class HalfGuard
        {
            public readonly string Name;
            public readonly TableRecord Guard;
            public readonly string Move;

            public HalfGuard(string name, TableRecord guard, string move)
            {
                Name = name;
                Guard = guard;
                Move = move;
            }
        }

        /// <summary>The half-sword's guards of a grip (weapons.js `halfSword`): [name, guard, thrust], the high and, if it has one, the low.</summary>
        public static List<HalfGuard> HalfGuards(WeaponHalfSword grip) =>
            grip.Low != null
                ? new List<HalfGuard> { new HalfGuard("high", grip.Guard, grip.Move), new HalfGuard("low", grip.Low.Guard, grip.Low.Move) }
                : new List<HalfGuard> { new HalfGuard("high", grip.Guard, grip.Move) };

        // ---- ai.js:5494 sensedWorth --------------------------------------------------------------------------------------------------------

        /// <summary>How much a mark is worth to a man who senses armour at `power`: what comes through there over the mean, at most 1, to the power.</summary>
        public static double SensedWorth(double through, double mean, double power) => power > 0 ? JsMath.Pow(Js.Min(1, through / Js.Max(1e-6, mean)), power) : 1;
    }
}
