using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// A room heard (src/audio/acoustics.js roomFromProbe): how shut in it is, its mean free path and volume, its RT60 by Sabine, the critical
    /// distance, how wet, the pre-delay, the damping, a roof, a flutter between two near walls.
    /// </summary>
    public sealed class AudioRoom
    {
        public double Enclosure, HitShare, MeanFree, Volume, Rt60, Critical, Wet, PreDelay, Damping, FlutterDelay, FlutterFeedback;
        public bool Roofed;

        public void CopyFrom(AudioRoom other)
        {
            Enclosure = other.Enclosure; HitShare = other.HitShare; MeanFree = other.MeanFree; Volume = other.Volume; Rt60 = other.Rt60; Critical = other.Critical;
            Wet = other.Wet; PreDelay = other.PreDelay; Damping = other.Damping; FlutterDelay = other.FlutterDelay; FlutterFeedback = other.FlutterFeedback; Roofed = other.Roofed;
        }
    }

    /// <summary>
    /// The place's acoustics (src/audio/acoustics.js): the probe's 12 rays round the circle's centre (8 level, 3 rising at 45°, 1 straight up), the
    /// room they make (Sabine's RT60 from the mean free path and the share that escapes), its easing, and each voice's sends to the reverb and to
    /// the open-air tail. The rays are cast by the caller (<see cref="Cast"/>: the page's terrain, Unity's colliders).
    /// </summary>
    public static class Acoustics
    {
        public const double Length = 30, Radius = 0.05, Absorption = 0.08, Rate = 4, Smoothing = 0.5, FlutterNear = 3.5, FlutterOpen = 12;
        public static readonly double[] RoofChecks = { 4, 12, 26 };
        public const int RayCount = 12;

        /// <summary>PROBE_RAYS: each ray's direction (JS axes) and kind (0 side, 1 rising, 2 up).</summary>
        public static readonly double[][] Rays = BuildRays(out Kinds);
        public static readonly int[] Kinds;

        private static double[][] BuildRays(out int[] kinds)
        {
            var rays = new double[RayCount][];
            kinds = new int[RayCount];
            for (int k = 0; k < 8; k++)
            {
                rays[k] = new[] { JsMath.Cos((k * Math.PI) / 4), 0, JsMath.Sin((k * Math.PI) / 4) };
                kinds[k] = 0;
            }
            double s = Math.Sqrt(0.5);
            for (int k = 0; k < 3; k++)
            {
                rays[8 + k] = new[] { JsMath.Cos((k * 2 * Math.PI) / 3) * s, s, JsMath.Sin((k * 2 * Math.PI) / 3) * s };
                kinds[8 + k] = 1;
            }
            rays[11] = new double[] { 0, 1, 0 };
            kinds[11] = 2;
            return rays;
        }

        /// <summary>How far a ray from (x, y, z) along (dx, dy, dz) goes before it meets a solid, at most `length` (the page's terrain.js sweepReach).</summary>
        public delegate double Cast(double x, double y, double z, double dx, double dy, double dz, double length);

        /// <summary>acoustics.js probeRays: each ray's distance to a solid; Infinity where it escapes; a passage's length where a level ray stays roofed.</summary>
        public static void Probe(Cast cast, double x, double y, double z, double[] hits)
        {
            for (int index = 0; index < RayCount; index++)
            {
                double[] dir = Rays[index];
                double reach = cast != null ? cast(x, y, z, dir[0], dir[1], dir[2], Length) : Length;
                hits[index] = reach >= Length - 1e-6 ? (Kinds[index] == 0 && cast != null ? RoofedAlong(cast, x, y, z, dir) : double.PositiveInfinity) : reach;
            }
        }

        /// <summary>A place's room as a plan (followcam.js cameraRoom: walls without a height): is (x, z) inside it? JS axes.</summary>
        public delegate bool Plan(double x, double z);

        /// <summary>The marching step against a place's plan (acoustics.js PROBE.roomStep, m).</summary>
        public const double RoomStep = 0.5;

        /// <summary>The Colosseum's podium wall, the camera 0.4 m inside it (followcam.js cameraRoom; props/arenasize.js COLOSSEUM rx 22, rz 13); other places: none.</summary>
        public static Plan PlaceRoom(string place)
        {
            if (place == "colosseum") return (x, z) => (x / (22 - 0.4)) * (x / (22 - 0.4)) + (z / (13 - 0.4)) * (z / (13 - 0.4)) < 1;
            return null;
        }

        /// <summary>
        /// acoustics.js probeRays with a place's <paramref name="plan"/> (slice V3): only the rays round the head are marched against it, half a metre a step,
        /// and stop where they leave it. <paramref name="cast"/> null is the page's place with no terrain.
        /// </summary>
        public static void Probe(Cast cast, Plan plan, double x, double y, double z, double[] hits)
        {
            for (int index = 0; index < RayCount; index++)
            {
                double[] dir = Rays[index];
                double reach = cast != null ? cast(x, y, z, dir[0], dir[1], dir[2], Length) : Length;
                if (plan != null && Kinds[index] == 0)
                {
                    for (double along = RoomStep; along < reach; along += RoomStep)
                    {
                        if (!plan(x + dir[0] * along, z + dir[2] * along)) { reach = along; break; }
                    }
                }
                hits[index] = reach >= Length - 1e-6 ? (Kinds[index] == 0 && cast != null ? RoofedAlong(cast, x, y, z, dir) : double.PositiveInfinity) : reach;
            }
        }

        private static double RoofedAlong(Cast cast, double x, double y, double z, double[] dir)
        {
            for (int index = 0; index < RoofChecks.Length; index++)
            {
                double along = RoofChecks[index];
                if (cast(x + dir[0] * along, y, z + dir[2] * along, 0, 1, 0, Length) >= Length - 1e-6) return index == 0 ? double.PositiveInfinity : along;
            }
            return Length;
        }

        /// <summary>acoustics.js roomFromProbe.</summary>
        public static void RoomFromProbe(double[] hits, AudioRoom room)
        {
            double up = hits[RayCount - 1];
            int risingHits = 0;
            for (int i = 0; i < RayCount; i++) if (Kinds[i] == 1 && !double.IsInfinity(hits[i]) && !double.IsNaN(hits[i])) risingHits++;
            bool roofed = (!double.IsInfinity(up) && !double.IsNaN(up)) || risingHits >= 2;
            int escapes = 0, found = 0, kept = 0;
            double pathSum = 0, cubeSum = 0, nearest = double.PositiveInfinity;
            for (int i = 0; i < RayCount; i++)
            {
                double d = hits[i];
                bool finite = !double.IsInfinity(d) && !double.IsNaN(d);
                if (finite)
                {
                    found++;
                    nearest = Math.Min(nearest, d);
                }
                else
                {
                    escapes++;
                    continue;
                }
                double span = Math.Max(0.3, d);
                pathSum += span;
                cubeSum += JsMath.Pow(span, 3);
                kept++;
            }
            double enclosure = 1 - (double)escapes / RayCount;
            double meanFree = kept > 0 ? pathSum / kept : Length;
            double volume = Math.Max(1, ((4.0 / 3) * Math.PI * cubeSum) / RayCount);
            double alpha = Absorption * enclosure + (1 - enclosure);
            double rt60 = Math.Max(0.05, Math.Min(6, (0.04 * meanFree) / alpha));
            room.Enclosure = enclosure;
            room.HitShare = (double)found / RayCount;
            room.MeanFree = meanFree;
            room.Volume = volume;
            room.Rt60 = rt60;
            room.Critical = 0.057 * Math.Sqrt(volume / rt60);
            room.Roofed = roofed;
            room.Wet = enclosure * enclosure;
            room.PreDelay = Math.Max(0.002, Math.Min(0.08, !double.IsInfinity(nearest) ? (2 * nearest) / 343 : 0.08));
            room.Damping = Ear.AirCutoff(343 * rt60 * 0.5);
            room.FlutterDelay = 0;
            room.FlutterFeedback = 0;
            if (!roofed) return;
            for (int k = 0; k < 4; k++)
            {
                double a = hits[k], b = hits[k + 4], c = hits[(k + 2) % 8], d = hits[((k + 2) % 8) + 4];
                if (a < FlutterNear && b < FlutterNear && Far(c) && Far(d))
                {
                    room.FlutterDelay = (2 * (a + b)) / 343;
                    room.FlutterFeedback = 0.5 * (1 - Absorption) * enclosure;
                    break;
                }
            }
        }

        private static bool Far(double value) => double.IsInfinity(value) || double.IsNaN(value) || value > FlutterOpen;

        /// <summary>OPEN_ROOM: nothing met (the start, and a place with nothing to probe).</summary>
        public static AudioRoom OpenRoom()
        {
            var hits = new double[RayCount];
            for (int i = 0; i < RayCount; i++) hits[i] = double.PositiveInfinity;
            var room = new AudioRoom();
            RoomFromProbe(hits, room);
            return room;
        }

        /// <summary>acoustics.js smoothRoom: ease toward the target over the smoothing time (the reverb never jumps at a doorway).</summary>
        public static void Smooth(AudioRoom current, AudioRoom target, double dt, double seconds = Smoothing)
        {
            double k = 1 - JsMath.Exp(-dt / seconds);
            current.Enclosure += (target.Enclosure - current.Enclosure) * k;
            current.MeanFree += (target.MeanFree - current.MeanFree) * k;
            current.Volume += (target.Volume - current.Volume) * k;
            current.Rt60 += (target.Rt60 - current.Rt60) * k;
            current.Critical += (target.Critical - current.Critical) * k;
            current.Wet += (target.Wet - current.Wet) * k;
            current.PreDelay += (target.PreDelay - current.PreDelay) * k;
            current.Damping += (target.Damping - current.Damping) * k;
            current.HitShare += (target.HitShare - current.HitShare) * k;
            current.FlutterDelay += (target.FlutterDelay - current.FlutterDelay) * k;
            current.FlutterFeedback += (target.FlutterFeedback - current.FlutterFeedback) * k;
            current.Roofed = target.Roofed;
        }

        /// <summary>acoustics.js reverbSend: the reverberant field over the direct one by the critical distance, times the room's wetness.</summary>
        public static double ReverbSend(AudioRoom room, double distance) => room.Wet * Math.Min(1, Math.Max(0.3, distance) / Math.Max(0.05, room.Critical));

        /// <summary>acoustics.js openAirSend: the share by distance to the open-air tail, less what the room's reverb already takes.</summary>
        public static double OpenAirSend(AudioRoom room, double distance) => Math.Max(0, Ear.TailShare(distance) - ReverbSend(room, distance));

        public static readonly double[] ReverbLengths = { 0.5, 1.6, 4.5 };

        /// <summary>The open-air tail's sound (ear.js OPEN_AIR_SOUND): its length (s), swell (s), low-pass (Hz), level, and the echo's delay, feedback, low-pass and level.</summary>
        public const double TailSeconds = 2.6, TailAttack = 0.06, TailCutoff = 2600, TailLevel = 1.2, EchoSeconds = 0.35, EchoFeedback = 0.22, EchoCutoff = 2000, EchoLevel = 0.6;
    }
}
