// src/lastgate.js (slice C8a): the Last Stand Squad, a mode (Hacs.Game, ENGINE-ARCHITECTURE.md section 8). Here its functions of tables and plain
// values (census class (a)), line for line; LastGateTables (gen-lastgate.mjs) is its data, `lg` the loaded tables. Waiting (c8a/CENSUS.md): the foes' and heroes' inputs (cast.js: C9a), the run on a
// world (createLastGate, stepLastGate: C8b), lastGateArena (the census's Arena has no `ride`, works no `gatehouse`: c8a needs), and the page's
// board and words (createLastGateBoard, lastGateCompare's localeCompare, lastGateRank, lastGateShareText, lastGatePosterWords, lastGateFoeName:
// localStorage and i18n, the menu's).
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>lastgate.js lastGateZone's `{ x: [from, to], z: [from, to] }`.</summary>
    public sealed class LastGateZoneBox
    {
        public double[] X;
        public double[] Z;
    }

    public static class LastGateFns
    {
        // ---- lastgate.js:126 lgRamp ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A figure of the pressure: [at 1, more for each step up to `steepFrom`, more for each step after it, least, most] (the last two -Infinity and
        /// Infinity where the array stops short).
        /// </summary>
        public static double LgRamp(double[] ramp, double pressure, double steepFrom)
        {
            double first = ramp.Length > 0 ? ramp[0] : double.NaN;
            double early = ramp.Length > 1 ? ramp[1] : double.NaN;
            double late = ramp.Length > 2 ? ramp[2] : double.NaN;
            double low = ramp.Length > 3 ? ramp[3] : double.NegativeInfinity;
            double high = ramp.Length > 4 ? ramp[4] : double.PositiveInfinity;
            double value = first + early * (Js.Min(pressure, steepFrom) - 1) + late * Js.Max(0, pressure - steepFrom);
            return Js.Max(low, Js.Min(high, value));
        }

        // ---- lastgate.js:270 lgMode --------------------------------------------------------------------------------------------------------

        /// <summary>A level by its key, the samurai's for an unknown one (or null).</summary>
        public static LastGateMode LgMode(LastGateTables lg, string key)
        {
            TableMap<LastGateMode> modes = lg.LastGateModes;
            return key != null && modes.TryGetValue(key, out LastGateMode mode) ? mode : modes["samurai"];
        }

        // ---- lastgate.js:273 lastGatePressure, :278 lastGateStreamValue, :284 lastGateAlive ---------------------------------------------------

        /// <summary>The pressure after `seconds` of the run: 1 until the opening moment ends, then one more every LAST_GATE.stream.secondsPerStep s.</summary>
        public static double LastGatePressure(LastGateTables lg, double seconds)
        {
            var spec = lg.LastGate;
            return 1 + Js.Max(0, seconds - spec.Opening) / spec.Stream.SecondsPerStep;
        }

        /// <summary>A level's figure at this pressure (`knob`: alive, every, pace, run, skill; null if the level leaves it to its foes).</summary>
        public static double? LastGateStreamValue(LastGateTables lg, string mode, string knob, double pressure)
        {
            LastGateModeStream stream = LgMode(lg, mode).Stream;
            // (stream[knob]: one of the level's ramps, or nothing.)
            double[] ramp = knob == "alive" ? stream.Alive : knob == "every" ? stream.Every : knob == "pace" ? stream.Pace : knob == "run" ? stream.Run : knob == "skill" ? stream.Skill : null;
            return ramp != null ? LgRamp(ramp, pressure, stream.SteepFrom) : (double?)null;
        }

        /// <summary>The most foes of a level on their feet at once at this pressure (never more than LAST_GATE.liveCap).</summary>
        public static double LastGateAlive(LastGateTables lg, string mode, double pressure) =>
            Js.Min(lg.LastGate.LiveCap, Js.Round(LastGateStreamValue(lg, mode, "alive", pressure) ?? 0)); // (Math.round(null) is 0)

        // ---- lastgate.js:364 lgHips, :365 lgApart, :367 lgAt ------------------------------------------------------------------------------

        public static double[] LgHips(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        public static double LgApart(double[] a, double[] b) => JsMath.Hypot(a[0] - b[0], a[1] - b[1]);

        /// <summary>Where a man stands on the field: his horse's place if he rides, else his hips.</summary>
        public static double[] LgAt(Fighter fighter) => fighter.Mount != null ? new[] { fighter.Mount.At[0], fighter.Mount.At[1] } : LgHips(fighter);

        // ---- lastgate.js:370 lastGateZone, :376 intoLastGateZone, :382 lastGateDefaultPlaces -------------------------------------------------

        /// <summary>The ground the squad may be placed on: x from `x[0]` to `x[1]`, z from `z[0]` to `z[1]` (m).</summary>
        public static LastGateZoneBox LastGateZone(LastGateTables lg)
        {
            var spec = lg.LastGate;
            return new LastGateZoneBox
            {
                X = new[] { spec.Gate.X + spec.Zone.Ahead[0], spec.Gate.X + spec.Zone.Ahead[1] },
                Z = new[] { -(spec.Arena.HalfZ - spec.Zone.Edge), spec.Arena.HalfZ - spec.Zone.Edge },
            };
        }

        /// <summary>A place brought onto the squad's ground.</summary>
        public static double[] IntoLastGateZone(LastGateTables lg, double[] place)
        {
            LastGateZoneBox zone = LastGateZone(lg);
            double x = place.Length > 0 ? place[0] : double.NaN;
            double z = place.Length > 1 ? place[1] : double.NaN;
            return new[] { Js.Min(zone.X[1], Js.Max(zone.X[0], x)), Js.Min(zone.Z[1], Js.Max(zone.Z[0], z)) };
        }

        /// <summary>The default places ([x, z]) of a hero and `count` men (LAST_GATE.posts; a rider's further out; any more in a rank behind).</summary>
        public static List<double[]> LastGateDefaultPlaces(LastGateTables lg, double count, bool heroRides = false)
        {
            var spec = lg.LastGate;
            var posts = spec.Posts;
            double[] heroPost = heroRides ? posts.Rider : posts.Hero;
            double ahead = heroPost[0];
            double across = heroPost[1];
            var places = new List<double[]> { new[] { spec.Gate.X + ahead, across } };
            for (double index = 0; index < count; index += 1)
            {
                double[][] companions = posts.Companions;
                double[] post = index < companions.Length ? companions[(int)index] : new[] { 0.8, (index % 2 != 0 ? 1 : -1) * (1 + System.Math.Floor((index - companions.Length) / 2)) * 1.5 };
                places.Add(IntoLastGateZone(lg, new[] { spec.Gate.X + post[0], post[1] }));
            }
            return places;
        }

        // ---- lastgate.js:472 lastGateRung, :481 lastGateRebelKind --------------------------------------------------------------------------

        /// <summary>How far up its ladder this level's stream has climbed at this pressure (a rung, fractional).</summary>
        public static double LastGateRung(LastGateTables lg, double pressure, string mode = "samurai")
        {
            LastGateMode spec = LgMode(lg, mode);
            return LgRamp(spec.Ladder.Climb, pressure, spec.Stream.SteepFrom);
        }

        /// <summary>The kind of the next foe woken at this pressure in this level (`roll` 0–1): the rung below the climb or the one above it.</summary>
        public static string LastGateRebelKind(LastGateTables lg, double pressure, double roll, string mode = "samurai")
        {
            string[] rungs = LgMode(lg, mode).Ladder.Rungs;
            double at = Js.Max(0, Js.Min(rungs.Length - 1, System.Math.Floor(LastGateRung(lg, pressure, mode) + roll)));
            // (rungs[NaN], or past the end, is undefined: null.)
            return double.IsNaN(at) || at >= rungs.Length ? null : rungs[(int)at];
        }

        // ---- lastgate.js:873 lastGateClock -------------------------------------------------------------------------------------------------

        /// <summary>A run's time as m:ss.</summary>
        public static string LastGateClock(double seconds)
        {
            double whole = Js.Max(0, Js.Round(seconds));
            string ss = Js.NumberToString(whole % 60);
            return Js.NumberToString(System.Math.Floor(whole / 60)) + ":" + (ss.Length < 2 ? "0" + ss : ss);
        }
    }
}
