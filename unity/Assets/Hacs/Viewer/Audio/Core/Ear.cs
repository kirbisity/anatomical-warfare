using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// The ear (src/audio/ear.js): the circle sounds are kept round, the distance model (1/r from 1 m with the watching makeup and the circle's
    /// floor, the air's low-pass, the share sent to the open-air tail), the 10-20 m thinning and the per-tick limits. Ported line for line.
    /// </summary>
    public static class Ear
    {
        public const double Radius = 20, Full = 10, Floor = 0.07, ThinFrom = 35, ThinTo = 60, StealMargin = 3, HeldNearer = 4, BlockedLoss = 12, BlockedCutoff = 900, BehindCutoffHz = 4500;
        public const int Budget = 24, PhoneBudget = 14;

        // OPEN_AIR_SOUND (the tail's own numbers are the renderer's: AudioRoom).
        public const double TailHalf = 25, WatchHeard = 3, WatchMakeupMax = 6;

        /// <summary>EAR.perTick: of each kind, the loudest few a tick.</summary>
        public static int PerTick(string type)
        {
            switch (type)
            {
                case "step": return 6;
                case "swing": return 5;
                case "voice": return 4;
                case "hit": return 8;
                case "wound": return 6;
                case "clash": return 6;
                case "fall": return 4;
                case "land": return 4;
                case "clatter": return 3;
                case "horse": return 6;
                case "shot": return 6;
                case "arrowhit": return 6;
                case "whizz": return 3;
                case "mech": return 4;
                case "thunder": return 2;
                case "robotSpark": return 3;
                case "draw": return 4;
                default: return 6;
            }
        }

        public static double TailShare(double distance) => 1 - TailHalf / (Math.Max(0, distance) + TailHalf);

        public static double HeardGain(double distance, double makeup = 1, bool floored = true) => Math.Min(1, Math.Max(floored ? Floor : 0, makeup / Math.Max(1, distance)));

        public static double WatchMakeup(double c) => Math.Max(1, Math.Min(WatchMakeupMax, JsMath.Sqrt(c / WatchHeard)));

        /// <summary>
        /// ear.js placeListener: the circle at `head`; the listener there too (the man played), or at the camera's eye with the makeup (watching).
        /// `camera`: a three.js matrixWorld's elements (column-major: right, up, back, eye), JS axes; null: the head alone.
        /// </summary>
        public static void PlaceListener(AudioListenerState listener, double hx, double hy, double hz, double[] camera, bool watching)
        {
            listener.CircleX = hx; listener.CircleY = hy; listener.CircleZ = hz;
            listener.X = hx; listener.Y = hy; listener.Z = hz;
            listener.Makeup = 1;
            if (camera == null) return;
            if (watching)
            {
                listener.X = camera[12]; listener.Y = camera[13]; listener.Z = camera[14];
                listener.Makeup = WatchMakeup(JsMath.Hypot(camera[12] - hx, camera[13] - hy, camera[14] - hz));
            }
            double r = Length(camera[0], camera[1], camera[2]);
            listener.Right[0] = camera[0] / r; listener.Right[1] = camera[1] / r; listener.Right[2] = camera[2] / r;
            double u = Length(camera[4], camera[5], camera[6]);
            listener.Up[0] = camera[4] / u; listener.Up[1] = camera[5] / u; listener.Up[2] = camera[6] / u;
            double b = Length(camera[8], camera[9], camera[10]);
            listener.Forward[0] = -camera[8] / b; listener.Forward[1] = -camera[9] / b; listener.Forward[2] = -camera[10] / b;
        }

        private static double Length(double x, double y, double z)
        {
            double length = JsMath.Hypot(x, y, z);
            return length == 0 || double.IsNaN(length) ? 1 : length;
        }

        public static double CircleDistance(AudioListenerState listener, double x, double y, double z) => JsMath.Hypot(x - listener.CircleX, y - listener.CircleY, z - listener.CircleZ);

        /// <summary>ear.js earDirection: { distance, azimuth (0 ahead, +π/2 right), elevation } of a point from the ear.</summary>
        public static void Direction(AudioListenerState listener, double x, double y, double z, out double distance, out double azimuth, out double elevation)
        {
            double dx = x - listener.X, dy = y - listener.Y, dz = z - listener.Z;
            distance = JsMath.Hypot(dx, dy, dz);
            double right = dx * listener.Right[0] + dy * listener.Right[1] + dz * listener.Right[2];
            double up = dx * listener.Up[0] + dy * listener.Up[1] + dz * listener.Up[2];
            double front = dx * listener.Forward[0] + dy * listener.Forward[1] + dz * listener.Forward[2];
            azimuth = JsMath.Atan2(right, front);
            elevation = distance > 1e-6 ? JsMath.Asin(Math.Max(-1, Math.Min(1, up / distance))) : 0;
        }

        public static double DistanceGain(double distance, bool mapWide = false) => HeardGain(distance, 1, !(mapWide && distance > Radius));

        public static double AirCutoff(double distance) => Math.Max(250, Math.Min(20000, 8000 * JsMath.Sqrt(30 / Math.Max(1, distance))));

        public static double BehindCutoff(double azimuth)
        {
            double behind = Math.Max(0, -JsMath.Cos(azimuth));
            return 20000 * JsMath.Pow(BehindCutoffHz / 20000, behind);
        }

        public static bool IsMapWide(SoundEvent e) =>
            e.Type == "thunder" || (e.Type == "shot" && (e.Kind == "matchlock" || e.Kind == "cannon" || e.Kind == "frag" || e.Kind == "flashbang")) || (e.Type == "voice" && e.Kind == "flee");

        public static double LevelAtEar(double level, double distance, bool mapWide = false) => level + 20 * JsMath.Log10(DistanceGain(distance, mapWide));

        public static double LevelHeard(AudioListenerState listener, double level, double distance, double reach, bool mapWide) =>
            level + 20 * JsMath.Log10(HeardGain(distance, listener.Makeup, !(mapWide && reach > Radius)));

        /// <summary>
        /// The level at the ear (dB) of a step that carries <paramref name="reach"/> m (<see cref="StepRule"/>): <see cref="StepEdge"/> at that distance, 6 dB more each time it is half as far,
        /// to 1 m. The edge is set so that a walk on plain ground, which carries 5 m, is at 1 m what the game's own step on stone is (72 dB).
        /// </summary>
        public static double StepAtEar(double reach, double distance) => StepEdge + Math.Max(0, 20 * JsMath.Log10(reach / Math.Max(1, distance)));

        public const double StepEdge = 58;

        public static bool ThinningKeeps(double atEar, double distance, bool mapWide)
        {
            if (mapWide) return true;
            if (distance <= Full) return true;
            if (distance > Radius) return false;
            double share = (distance - Full) / (Radius - Full);
            return atEar >= ThinFrom + share * (ThinTo - ThinFrom);
        }

        private static readonly Comparison<SoundCandidate> Louder = (a, b) => b.AtEar.CompareTo(a.AtEar);

        /// <summary>
        /// ear.js limitPerTick: of each kind (in the order the kinds first come), the loudest few; far steps (past `full` from the circle's centre)
        /// merged into the loudest of them with their summed energy. Writes into <paramref name="kept"/>.
        /// </summary>
        public static void LimitPerTick(List<SoundCandidate> candidates, List<SoundCandidate> kept)
        {
            kept.Clear();
            var types = new List<string>();
            foreach (SoundCandidate c in candidates) if (!types.Contains(c.Event.Type)) types.Add(c.Event.Type);
            var list = new List<SoundCandidate>();
            foreach (string type in types)
            {
                list.Clear();
                foreach (SoundCandidate c in candidates) if (c.Event.Type == type) list.Add(c);
                SoundMath.StableSort(list, Louder);
                List<SoundCandidate> pool = list;
                if (type == "step" || type == "horse")
                {
                    var near = new List<SoundCandidate>();
                    var far = new List<SoundCandidate>();
                    foreach (SoundCandidate c in list) (c.Reach <= Full || c.Ruled ? near : far).Add(c);
                    if (far.Count > 1)
                    {
                        SoundCandidate loudest = far[0];
                        double energy = 0;
                        foreach (SoundCandidate c in far) energy += JsMath.Pow(10, c.AtEar / 10);
                        loudest.AtEar = 10 * JsMath.Log10(energy);
                        loudest.Merged = far.Count;
                        pool = near;
                        pool.Add(loudest);
                        SoundMath.StableSort(pool, Louder);
                    }
                }
                int most = PerTick(type);
                for (int i = 0; i < pool.Count && i < most; i++) kept.Add(pool[i]);
            }
        }
    }
}
