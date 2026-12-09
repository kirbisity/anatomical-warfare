using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Hacs.Sim.Engine;

namespace Hacs.Sim.Bench
{
    // PB0 item 4 (PLAN-b1 section 4's decision): what a key-log check on every generated-field write would cost. Three classes of the same
    // shape: 24 of a man's generated fields (16 doubles, 4 strings, 4 arrays, at positions spread over Fighter's public fields, whose
    // declaration order is the generated [JsKeys] order), written as
    // - Plain: public fields, as today;
    // - Mask: properties whose setter writes the field and tests the key's bit in a presence mask (six ulongs: Fighter's 363 keys), calling
    //   the log only where the key is absent (never, once the object has it: the steady state of a step);
    // - TodaysLog: properties whose setter writes the field and calls today's log (Engine.JsKeyLog.Set: List<string>.IndexOf over the keys,
    //   then the undefined flag set), the hand-written JsSet's cost moved into every write.
    // The object holds a log of all of Fighter's keys, each written key present (the steady state).

    internal sealed class PlainMan
    {
        public double D0, D1, D2, D3, D4, D5, D6, D7, D8, D9, D10, D11, D12, D13, D14, D15;
        public string S0, S1, S2, S3;
        public double[] R0, R1, R2, R3;
    }

    internal sealed class MaskMan
    {
        public JsKeyLog Log;
        public ulong P0, P1, P2, P3, P4, P5;
        private double _d0, _d1, _d2, _d3, _d4, _d5, _d6, _d7, _d8, _d9, _d10, _d11, _d12, _d13, _d14, _d15;
        private string _s0, _s1, _s2, _s3;
        private double[] _r0, _r1, _r2, _r3;

        // The cold path: the key is absent; it joins the log, its bit is set.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Absent(int index)
        {
            if (index < 64) P0 |= 1UL << index;
            else if (index < 128) P1 |= 1UL << (index - 64);
            else if (index < 192) P2 |= 1UL << (index - 128);
            else if (index < 256) P3 |= 1UL << (index - 192);
            else if (index < 320) P4 |= 1UL << (index - 256);
            else P5 |= 1UL << (index - 320);
            Log?.Set(KeyLogWriteBench.Keys[index]);
        }

        // Each setter: the field, then the bit of its key (word and bit constant per property, as a generator would write them).
        public double D0 { get => _d0; set { _d0 = value; if ((P0 & (1UL << 3)) == 0) Absent(3); } }
        public double D1 { get => _d1; set { _d1 = value; if ((P0 & (1UL << 18)) == 0) Absent(18); } }
        public double D2 { get => _d2; set { _d2 = value; if ((P0 & (1UL << 33)) == 0) Absent(33); } }
        public double D3 { get => _d3; set { _d3 = value; if ((P0 & (1UL << 48)) == 0) Absent(48); } }
        public double D4 { get => _d4; set { _d4 = value; if ((P0 & (1UL << 63)) == 0) Absent(63); } }
        public double D5 { get => _d5; set { _d5 = value; if ((P1 & (1UL << 14)) == 0) Absent(78); } }
        public double D6 { get => _d6; set { _d6 = value; if ((P1 & (1UL << 29)) == 0) Absent(93); } }
        public double D7 { get => _d7; set { _d7 = value; if ((P1 & (1UL << 44)) == 0) Absent(108); } }
        public double D8 { get => _d8; set { _d8 = value; if ((P1 & (1UL << 59)) == 0) Absent(123); } }
        public double D9 { get => _d9; set { _d9 = value; if ((P2 & (1UL << 10)) == 0) Absent(138); } }
        public double D10 { get => _d10; set { _d10 = value; if ((P2 & (1UL << 25)) == 0) Absent(153); } }
        public double D11 { get => _d11; set { _d11 = value; if ((P2 & (1UL << 40)) == 0) Absent(168); } }
        public double D12 { get => _d12; set { _d12 = value; if ((P2 & (1UL << 55)) == 0) Absent(183); } }
        public double D13 { get => _d13; set { _d13 = value; if ((P3 & (1UL << 6)) == 0) Absent(198); } }
        public double D14 { get => _d14; set { _d14 = value; if ((P3 & (1UL << 21)) == 0) Absent(213); } }
        public double D15 { get => _d15; set { _d15 = value; if ((P3 & (1UL << 36)) == 0) Absent(228); } }
        public string S0 { get => _s0; set { _s0 = value; if ((P3 & (1UL << 51)) == 0) Absent(243); } }
        public string S1 { get => _s1; set { _s1 = value; if ((P4 & (1UL << 2)) == 0) Absent(258); } }
        public string S2 { get => _s2; set { _s2 = value; if ((P4 & (1UL << 17)) == 0) Absent(273); } }
        public string S3 { get => _s3; set { _s3 = value; if ((P4 & (1UL << 32)) == 0) Absent(288); } }
        public double[] R0 { get => _r0; set { _r0 = value; if ((P4 & (1UL << 47)) == 0) Absent(303); } }
        public double[] R1 { get => _r1; set { _r1 = value; if ((P4 & (1UL << 62)) == 0) Absent(318); } }
        public double[] R2 { get => _r2; set { _r2 = value; if ((P5 & (1UL << 13)) == 0) Absent(333); } }
        public double[] R3 { get => _r3; set { _r3 = value; if ((P5 & (1UL << 28)) == 0) Absent(348); } }
    }

    internal sealed class TodaysLogMan
    {
        public JsKeyLog Log;
        private double _d0, _d1, _d2, _d3, _d4, _d5, _d6, _d7, _d8, _d9, _d10, _d11, _d12, _d13, _d14, _d15;
        private string _s0, _s1, _s2, _s3;
        private double[] _r0, _r1, _r2, _r3;
        private static string K(int index) => KeyLogWriteBench.Keys[index];

        public double D0 { get => _d0; set { _d0 = value; Log?.Set(K3); } }
        public double D1 { get => _d1; set { _d1 = value; Log?.Set(K18); } }
        public double D2 { get => _d2; set { _d2 = value; Log?.Set(K33); } }
        public double D3 { get => _d3; set { _d3 = value; Log?.Set(K48); } }
        public double D4 { get => _d4; set { _d4 = value; Log?.Set(K63); } }
        public double D5 { get => _d5; set { _d5 = value; Log?.Set(K78); } }
        public double D6 { get => _d6; set { _d6 = value; Log?.Set(K93); } }
        public double D7 { get => _d7; set { _d7 = value; Log?.Set(K108); } }
        public double D8 { get => _d8; set { _d8 = value; Log?.Set(K123); } }
        public double D9 { get => _d9; set { _d9 = value; Log?.Set(K138); } }
        public double D10 { get => _d10; set { _d10 = value; Log?.Set(K153); } }
        public double D11 { get => _d11; set { _d11 = value; Log?.Set(K168); } }
        public double D12 { get => _d12; set { _d12 = value; Log?.Set(K183); } }
        public double D13 { get => _d13; set { _d13 = value; Log?.Set(K198); } }
        public double D14 { get => _d14; set { _d14 = value; Log?.Set(K213); } }
        public double D15 { get => _d15; set { _d15 = value; Log?.Set(K228); } }
        public string S0 { get => _s0; set { _s0 = value; Log?.Set(K243); } }
        public string S1 { get => _s1; set { _s1 = value; Log?.Set(K258); } }
        public string S2 { get => _s2; set { _s2 = value; Log?.Set(K273); } }
        public string S3 { get => _s3; set { _s3 = value; Log?.Set(K288); } }
        public double[] R0 { get => _r0; set { _r0 = value; Log?.Set(K303); } }
        public double[] R1 { get => _r1; set { _r1 = value; Log?.Set(K318); } }
        public double[] R2 { get => _r2; set { _r2 = value; Log?.Set(K333); } }
        public double[] R3 { get => _r3; set { _r3 = value; Log?.Set(K348); } }

        // (the keys as static fields, as a generator's string literals would be: one load, the same reference the log holds)
        private static readonly string K3 = K(3), K18 = K(18), K33 = K(33), K48 = K(48), K63 = K(63), K78 = K(78), K93 = K(93), K108 = K(108), K123 = K(123),
            K138 = K(138), K153 = K(153), K168 = K(168), K183 = K(183), K198 = K(198), K213 = K(213), K228 = K(228), K243 = K(243), K258 = K(258), K273 = K(273),
            K288 = K(288), K303 = K(303), K318 = K(318), K333 = K(333), K348 = K(348);
    }

    internal static class KeyLogWriteBench
    {
        /// <summary>Fighter's public instance fields' names, in declaration order (the generated [JsKeys] order), interned: the log's keys.</summary>
        public static readonly string[] Keys = KeysOfFighter();

        private const int Iterations = 2_000_000;
        private const int WritesAnIteration = 24;
        private const int Warmups = 3;
        private const int Runs = 7;

        private static string[] KeysOfFighter()
        {
            var keys = new List<string>();
            foreach (FieldInfo field in typeof(Fighter).GetFields(BindingFlags.Public | BindingFlags.Instance)) keys.Add(string.Intern(field.Name));
            while (keys.Count < 349) keys.Add(string.Intern("pad" + keys.Count));
            return keys.ToArray();
        }

        private static JsKeyLog FullLog() => JsKeyLog.Of(Keys);

        private static readonly string[] Texts = { "up", "down", "out", "rising" };
        private static readonly double[][] Arrays = { new double[3], new double[3], new double[3], new double[3] };

        private static double Plain()
        {
            var a = new PlainMan();
            var b = new PlainMan();
            for (int i = 0; i < Iterations; i++)
            {
                PlainMan m = (i & 1) == 0 ? a : b;
                double v = i;
                m.D0 = v; m.D1 = v + 1; m.D2 = v + 2; m.D3 = v + 3; m.D4 = v + 4; m.D5 = v + 5; m.D6 = v + 6; m.D7 = v + 7;
                m.D8 = v + 8; m.D9 = v + 9; m.D10 = v + 10; m.D11 = v + 11; m.D12 = v + 12; m.D13 = v + 13; m.D14 = v + 14; m.D15 = v + 15;
                m.S0 = Texts[i & 3]; m.S1 = Texts[(i + 1) & 3]; m.S2 = Texts[(i + 2) & 3]; m.S3 = Texts[(i + 3) & 3];
                m.R0 = Arrays[i & 3]; m.R1 = Arrays[(i + 1) & 3]; m.R2 = Arrays[(i + 2) & 3]; m.R3 = Arrays[(i + 3) & 3];
            }
            return a.D0 + a.D15 + b.D7 + a.S2.Length + b.R3.Length;
        }

        private static double Mask()
        {
            var a = new MaskMan { Log = FullLog(), P0 = ulong.MaxValue, P1 = ulong.MaxValue, P2 = ulong.MaxValue, P3 = ulong.MaxValue, P4 = ulong.MaxValue, P5 = ulong.MaxValue };
            var b = new MaskMan { Log = FullLog(), P0 = ulong.MaxValue, P1 = ulong.MaxValue, P2 = ulong.MaxValue, P3 = ulong.MaxValue, P4 = ulong.MaxValue, P5 = ulong.MaxValue };
            for (int i = 0; i < Iterations; i++)
            {
                MaskMan m = (i & 1) == 0 ? a : b;
                double v = i;
                m.D0 = v; m.D1 = v + 1; m.D2 = v + 2; m.D3 = v + 3; m.D4 = v + 4; m.D5 = v + 5; m.D6 = v + 6; m.D7 = v + 7;
                m.D8 = v + 8; m.D9 = v + 9; m.D10 = v + 10; m.D11 = v + 11; m.D12 = v + 12; m.D13 = v + 13; m.D14 = v + 14; m.D15 = v + 15;
                m.S0 = Texts[i & 3]; m.S1 = Texts[(i + 1) & 3]; m.S2 = Texts[(i + 2) & 3]; m.S3 = Texts[(i + 3) & 3];
                m.R0 = Arrays[i & 3]; m.R1 = Arrays[(i + 1) & 3]; m.R2 = Arrays[(i + 2) & 3]; m.R3 = Arrays[(i + 3) & 3];
            }
            return a.D0 + a.D15 + b.D7 + a.S2.Length + b.R3.Length;
        }

        private static double TodaysLog(int iterations)
        {
            var a = new TodaysLogMan { Log = FullLog() };
            var b = new TodaysLogMan { Log = FullLog() };
            for (int i = 0; i < iterations; i++)
            {
                TodaysLogMan m = (i & 1) == 0 ? a : b;
                double v = i;
                m.D0 = v; m.D1 = v + 1; m.D2 = v + 2; m.D3 = v + 3; m.D4 = v + 4; m.D5 = v + 5; m.D6 = v + 6; m.D7 = v + 7;
                m.D8 = v + 8; m.D9 = v + 9; m.D10 = v + 10; m.D11 = v + 11; m.D12 = v + 12; m.D13 = v + 13; m.D14 = v + 14; m.D15 = v + 15;
                m.S0 = Texts[i & 3]; m.S1 = Texts[(i + 1) & 3]; m.S2 = Texts[(i + 2) & 3]; m.S3 = Texts[(i + 3) & 3];
                m.R0 = Arrays[i & 3]; m.R1 = Arrays[(i + 1) & 3]; m.R2 = Arrays[(i + 2) & 3]; m.R3 = Arrays[(i + 3) & 3];
            }
            return a.D0 + a.D15 + b.D7 + a.S2.Length + b.R3.Length + a.Log.Count;
        }

        // A5a-null-2b: the real Fighter (gen-shape's setter-logged optional fields, DECISION-SETTER-LOG): 24 of its setter properties (16
        // double?, 3 string, 1 bool?, 4 double[], spread over the class) written through the property (the value not null, the key's bit
        // tested in the presence mask: there, the log holding every key) against the same storage fields written plainly.
        private static Fighter LoggedFighter()
        {
            var keys = new List<string>();
            foreach (FieldInfo field in typeof(Fighter).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (field.GetCustomAttribute<JsAttribute>() is JsAttribute js && js.Key != null) keys.Add(js.Key);
            var fighter = new Fighter();
            fighter.JsKeysFrom(keys.ToArray());
            return fighter;
        }

        private static readonly double?[] Numbers = { 1, 2, 3, 4 };
        private static readonly bool?[] Flags = { true, false, true, false };

        private static double RealStorage()
        {
            Fighter a = LoggedFighter(), b = LoggedFighter();
            for (int i = 0; i < Iterations; i++)
            {
                Fighter m = (i & 1) == 0 ? a : b;
                double v = i;
                m.StoredAiStrength = v; m.StoredPoseOwed = v + 1; m.StoredGuardDownAt = v + 2; m.StoredProxyEvery = v + 3; m.StoredFocusKeptUntil = v + 4;
                m.StoredBraceThreat = v + 5; m.StoredTrampledAt = v + 6; m.StoredLeaning = v + 7; m.StoredRallies = v + 8; m.StoredBreathless = v + 9;
                m.StoredAirEnd = v + 10; m.StoredMountedSince = v + 11; m.StoredStench = v + 12; m.StoredGuardRing = v + 13; m.StoredBrokenOpen = v + 14;
                m.StoredHeatC = v + 15;
                m.StoredCommandArm = Texts[i & 3]; m.StoredOrderComboZone = Texts[(i + 1) & 3]; m.StoredCannotWield = Texts[(i + 2) & 3]; m.StoredGuardUp = Flags[i & 3];
                m.StoredJoltLost = Arrays[i & 3]; m.StoredBraceAim = Arrays[(i + 1) & 3]; m.StoredGuardWay = Arrays[(i + 2) & 3]; m.StoredOrderComboAt = Arrays[(i + 3) & 3];
            }
            return a.StoredAiStrength.Value + a.StoredHeatC.Value + b.StoredLeaning.Value + a.StoredCommandArm.Length + b.StoredOrderComboAt.Length;
        }

        private static double RealProperty()
        {
            Fighter a = LoggedFighter(), b = LoggedFighter();
            for (int i = 0; i < Iterations; i++)
            {
                Fighter m = (i & 1) == 0 ? a : b;
                double v = i;
                m.AiStrength = v; m.PoseOwed = v + 1; m.GuardDownAt = v + 2; m.ProxyEvery = v + 3; m.FocusKeptUntil = v + 4;
                m.BraceThreat = v + 5; m.TrampledAt = v + 6; m.Leaning = v + 7; m.Rallies = v + 8; m.Breathless = v + 9;
                m.AirEnd = v + 10; m.MountedSince = v + 11; m.Stench = v + 12; m.GuardRing = v + 13; m.BrokenOpen = v + 14;
                m.HeatC = v + 15;
                m.CommandArm = Texts[i & 3]; m.OrderComboZone = Texts[(i + 1) & 3]; m.CannotWield = Texts[(i + 2) & 3]; m.GuardUp = Flags[i & 3];
                m.JoltLost = Arrays[i & 3]; m.BraceAim = Arrays[(i + 1) & 3]; m.GuardWay = Arrays[(i + 2) & 3]; m.OrderComboAt = Arrays[(i + 3) & 3];
            }
            return a.AiStrength.Value + a.HeatC.Value + b.Leaning.Value + a.CommandArm.Length + b.OrderComboAt.Length;
        }

        /// <summary>ns a write: the median of seven runs after three warm-ups.</summary>
        private static double NsAWrite(Func<double> work, long writes, out double checksum)
        {
            checksum = 0;
            for (int i = 0; i < Warmups; i++) checksum += work();
            var times = new double[Runs];
            for (int run = 0; run < Runs; run++)
            {
                var watch = Stopwatch.StartNew();
                checksum += work();
                times[run] = watch.Elapsed.TotalMilliseconds * 1e6 / writes;
            }
            Array.Sort(times);
            return times[Runs / 2];
        }

        private static string F(double x, string format) => x.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>`keylog [--writes N]`: ns a write for the three; with N generated-field writes a step (the counting build's), ms a step added.</summary>
        public static int Cli(string[] args)
        {
            double writes = double.NaN;
            for (int i = 0; i + 1 < args.Length; i++) if (args[i] == "--writes") writes = double.Parse(args[i + 1], CultureInfo.InvariantCulture);
            long n = (long)Iterations * WritesAnIteration;
            const int fewer = Iterations / 20;
            double plain = NsAWrite(Plain, n, out double c1);
            double mask = NsAWrite(Mask, n, out double c2);
            double todays = NsAWrite(() => TodaysLog(fewer), (long)fewer * WritesAnIteration, out double c3);
            Console.WriteLine("Fighter-shaped class: " + Keys.Length + " keys in the log; 24 fields written, keys at positions 3 to 348 (every 15th)");
            Console.WriteLine("plain field write:                        " + F(plain, "0.000") + " ns a write");
            Console.WriteLine("property, presence-mask test (key there): " + F(mask, "0.000") + " ns a write (+" + F(mask - plain, "0.000") + ")");
            Console.WriteLine("property, today's JsKeyLog.Set:           " + F(todays, "0.000") + " ns a write (+" + F(todays - plain, "0.000") + ")");
            Console.WriteLine("(checksums " + F(c1, "R") + " " + F(c2, "R") + " " + F(c3, "R") + ")");
            double storage = NsAWrite(RealStorage, n, out double c4);
            double property = NsAWrite(RealProperty, n, out double c5);
            Console.WriteLine("the real Fighter (A5a-null-2b, gen-shape's setters): 24 setter-logged optional fields, the log holding every key");
            Console.WriteLine("storage field write:                      " + F(storage, "0.000") + " ns a write");
            Console.WriteLine("setter property (not null, bit there):    " + F(property, "0.000") + " ns a write (+" + F(property - storage, "0.000") + ")");
            Console.WriteLine("(checksums " + F(c4, "R") + " " + F(c5, "R") + ")");
            if (!double.IsNaN(writes))
                Console.WriteLine("at " + F(writes, "0.0") + " generated-field writes a step: the real setter adds " + F(writes * (property - storage) / 1e6, "0.00000") + " ms a step");
            if (!double.IsNaN(writes))
                Console.WriteLine("at " + F(writes, "0.0") + " generated-field writes a step: the mask adds " + F(writes * (mask - plain) / 1e6, "0.00000") + " ms a step, today's log "
                    + F(writes * (todays - plain) / 1e6, "0.00000") + " ms a step");
            return 0;
        }
    }
}
