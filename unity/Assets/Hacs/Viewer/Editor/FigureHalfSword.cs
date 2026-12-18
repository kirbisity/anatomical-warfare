using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Hacs.Game.Host;
using Hacs.Sim;
using Hacs.Sim.Engine;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// mac/figure-export: sallet knight against sallet knight (the versus entry, roster key "plate" both sides, the AI on both), fought here on the C#
    /// sim (Hacs.Game.Host.LiveHost, as <see cref="CSharpSim"/> runs it, but on this thread, so the world can be read after each step), its packets
    /// applied to a <see cref="LiveJsFrames"/> the viewer draws. Each step notes, per man, the sim's own half-sword state: his AI's half-sword hold
    /// (fighter.halfSword, ai.js keepHalfSword) and the grip his weapon is held at (weapon.half: the off hand on the blade).
    /// </summary>
    public static class FigureHalfSword
    {
        public const int MostFrames = 3600;

        public sealed class Fought
        {
            public int Seed;
            public LiveJsFrames Frames;
            /// <summary>Per frame, per man: bit 1 his AI holds the half-sword, bit 2 his weapon is gripped at the half.</summary>
            public readonly List<byte[]> Half = new List<byte[]>();
            public int Takes;
        }

        public static string Entry(string red, string blue) => "{\"mode\":\"versus\",\"red\":[\"" + red + "\"],\"blue\":[\"" + blue + "\"]}";

        public static Fought Fight(int seed, string red = "plate", string blue = "plate", int most = MostFrames) => Fight(seed, Entry(red, blue), most, null);

        /// <summary>A versus (or any game entry) fought at <paramref name="seed"/>; <paramref name="each"/> is handed the world and the frame just drawn after every step.</summary>
        public static Fought Fight(int seed, string entry, int most, Action<World, int> each)
        {
            var rx = new LiveReceiver { Name = "figure" };
            var fought = new Fought { Seed = seed };
            var host = new LiveHost(CSharpSim.Data, () => 0, (kind, payload, length) => rx.Apply(kind, payload, length), RecordedJsFrames.RebuiltVersion);
            byte[] start = Encoding.UTF8.GetBytes(LiveStart.Json(entry, seed, -1));
            rx.Sent();
            host.Receive(LivePackets.Start, start, start.Length);
            if (rx.Failure != null) throw new InvalidOperationException(rx.Failure);
            var tick = new byte[25];
            double now = 0;
            byte[] last = null;
            for (int step = 0; step < most; step++)
            {
                now += 1.0 / 60.0;
                int at = 0;
                F64(tick, ref at, 1.0 / 60.0); F64(tick, ref at, 1.0); F64(tick, ref at, now * 1000.0); tick[at] = 0;
                rx.Sent();
                host.Receive(LivePackets.Tick, tick, tick.Length);
                if (rx.Failure != null) throw new InvalidOperationException(rx.Failure);
                World world = host.World;
                var half = new byte[world.Fighters.Count];
                for (int i = 0; i < half.Length; i++)
                {
                    Fighter f = world.Fighters[i];
                    half[i] = (byte)((f.HalfSword != null ? 1 : 0) | (f.Weapon != null && f.Weapon.Half == true ? 2 : 0));
                }
                for (int i = 0; i < half.Length; i++) if ((half[i] & 1) != 0 && (last == null || (last[i] & 1) == 0)) fought.Takes++;
                last = half;
                // (one frame a step: the frame this step drew is the newest)
                while (fought.Half.Count < rx.Frames.FrameCount) fought.Half.Add(half);
                each?.Invoke(world, rx.Frames.FrameCount - 1);
                if (host.Ended != null) break;
            }
            fought.Frames = rx.Frames;
            return fought;
        }

        private static void F64(byte[] into, ref int at, double value)
        {
            long bits = BitConverter.DoubleToInt64Bits(value);
            for (int k = 0; k < 8; k++) into[at++] = (byte)(bits >> (8 * k));
        }
    }
}
