// Math.sin, cos, tan, asin, acos, atan, atan2, exp, log, log2, log10, cbrt, tanh and pow as V8 12.4 (Node 22.23.5) computes them: a C# port,
// operation for operation, of V8's src/base/ieee754.cc, which is V8's port of fdlibm (log2 and cbrt from FreeBSD msun, in the same file).
// Proved bit for bit against Node by Tests/Golden/v8ieee.json (unity/Tools~/golden/v8ieee.mjs). Called only through JsMath.
//
// ====================================================
// Copyright (C) 1993-2004 by Sun Microsystems, Inc. All rights reserved.
//
// Developed at SunSoft, a Sun Microsystems, Inc. business.
// Permission to use, copy, modify, and distribute this
// software is freely granted, provided that this notice
// is preserved.
// ====================================================
//
// The original source code covered by the above license above has been
// modified significantly by Google Inc.
// Copyright 2016 the V8 project authors. All rights reserved.
// (V8's LICENSE, BSD-3-Clause; see unity/THIRD-PARTY.md.)
//
// Ported to C# for the HACS Unity port. Every floating-point operation is one double operation, in the C source's order: nothing here may be
// rewritten "more nicely" (the order is the result). No FMA: RyuJIT and Mono x64 emit none for these expressions (spike/bitexact-math).
// Tables are switch accessors and locals (Hacs.Sim holds no static arrays); __kernel_rem_pio2's work arrays are on the stack.
using System;

namespace Hacs.Sim.Foundation
{
    /// <summary>V8's (fdlibm's) transcendentals, bit for bit. JsMath calls these; nothing else in Hacs.Sim should.</summary>
    public static class V8Ieee754
    {
        // ---- word access (EXTRACT_WORDS, GET_HIGH_WORD, SET_LOW_WORD...) ----

        private static int Hi(double d) => (int)(BitConverter.DoubleToInt64Bits(d) >> 32);
        private static uint Lo(double d) => (uint)BitConverter.DoubleToInt64Bits(d);
        private static double Words(int hi, uint lo) => BitConverter.Int64BitsToDouble(((long)hi << 32) | lo);
        private static double WithHi(double d, int hi) => Words(hi, Lo(d));
        private static double WithLo(double d, uint lo) => Words(Hi(d), lo);

        /// <summary>x * 2^n with one rounding (into the subnormals), as scalbn.</summary>
        private static double Scalbn(double x, int n)
        {
            double y = x;
            const double p1023 = 8.98846567431158e307; // 2^1023
            const double pm969 = 2.004168360008973e-292; // 2^-1022 * 2^53
            if (n > 1023)
            {
                y *= p1023;
                n -= 1023;
                if (n > 1023)
                {
                    y *= p1023;
                    n -= 1023;
                    if (n > 1023) n = 1023;
                }
            }
            else if (n < -1022)
            {
                y *= pm969;
                n += 1022 - 53;
                if (n < -1022)
                {
                    y *= pm969;
                    n += 1022 - 53;
                    if (n < -1022) n = -1022;
                }
            }
            return y * BitConverter.Int64BitsToDouble((long)(0x3ff + n) << 52);
        }

        // ---- argument reduction: __ieee754_rem_pio2, __kernel_rem_pio2 ----

        /// <summary>2/pi in 24-bit pieces (two_over_pi).</summary>
        private static int TwoOverPi(int i)
        {
            switch (i)
            {
                case 0: return 0xA2F983; case 1: return 0x6E4E44; case 2: return 0x1529FC; case 3: return 0x2757D1; case 4: return 0xF534DD; case 5: return 0xC0DB62;
                case 6: return 0x95993C; case 7: return 0x439041; case 8: return 0xFE5163; case 9: return 0xABDEBB; case 10: return 0xC561B7; case 11: return 0x246E3A;
                case 12: return 0x424DD2; case 13: return 0xE00649; case 14: return 0x2EEA09; case 15: return 0xD1921C; case 16: return 0xFE1DEB; case 17: return 0x1CB129;
                case 18: return 0xA73EE8; case 19: return 0x8235F5; case 20: return 0x2EBB44; case 21: return 0x84E99C; case 22: return 0x7026B4; case 23: return 0x5F7E41;
                case 24: return 0x3991D6; case 25: return 0x398353; case 26: return 0x39F49C; case 27: return 0x845F8B; case 28: return 0xBDF928; case 29: return 0x3B1FF8;
                case 30: return 0x97FFDE; case 31: return 0x05980F; case 32: return 0xEF2F11; case 33: return 0x8B5A0A; case 34: return 0x6D1F6D; case 35: return 0x367ECF;
                case 36: return 0x27CB09; case 37: return 0xB74F46; case 38: return 0x3F669E; case 39: return 0x5FEA2D; case 40: return 0x7527BA; case 41: return 0xC7EBE5;
                case 42: return 0xF17B3D; case 43: return 0x0739F7; case 44: return 0x8A5292; case 45: return 0xEA6BFB; case 46: return 0x5FB11F; case 47: return 0x8D5D08;
                case 48: return 0x560330; case 49: return 0x46FC7B; case 50: return 0x6BABF0; case 51: return 0xCFBC20; case 52: return 0x9AF436; case 53: return 0x1DA9E3;
                case 54: return 0x91615E; case 55: return 0xE61B08; case 56: return 0x659985; case 57: return 0x5F14A0; case 58: return 0x68408D; case 59: return 0xFFD880;
                case 60: return 0x4D7327; case 61: return 0x310606; case 62: return 0x1556CA; case 63: return 0x73A8C9; case 64: return 0x60E27B; case 65: return 0xC08C6B;
                default: throw new ArgumentOutOfRangeException(nameof(i));
            }
        }

        /// <summary>The high words of n * pi / 2, n = 1..32 (npio2_hw), by n - 1.</summary>
        private static int Npio2Hw(int i)
        {
            switch (i)
            {
                case 0: return 0x3FF921FB; case 1: return 0x400921FB; case 2: return 0x4012D97C; case 3: return 0x401921FB; case 4: return 0x401F6A7A; case 5: return 0x4022D97C;
                case 6: return 0x4025FDBB; case 7: return 0x402921FB; case 8: return 0x402C463A; case 9: return 0x402F6A7A; case 10: return 0x4031475C; case 11: return 0x4032D97C;
                case 12: return 0x40346B9C; case 13: return 0x4035FDBB; case 14: return 0x40378FDB; case 15: return 0x403921FB; case 16: return 0x403AB41B; case 17: return 0x403C463A;
                case 18: return 0x403DD85A; case 19: return 0x403F6A7A; case 20: return 0x40407E4C; case 21: return 0x4041475C; case 22: return 0x4042106C; case 23: return 0x4042D97C;
                case 24: return 0x4043A28C; case 25: return 0x40446B9C; case 26: return 0x404534AC; case 27: return 0x4045FDBB; case 28: return 0x4046C6CB; case 29: return 0x40478FDB;
                case 30: return 0x404858EB; case 31: return 0x404921FB;
                default: throw new ArgumentOutOfRangeException(nameof(i));
            }
        }

        /// <summary>pi/2 in 24-bit pieces (PIo2).</summary>
        private static double PIo2(int i)
        {
            switch (i)
            {
                case 0: return 1.57079625129699707031e+00;
                case 1: return 7.54978941586159635335e-08;
                case 2: return 5.39030252995776476554e-15;
                case 3: return 3.28200341580791294123e-22;
                case 4: return 1.27065575308067607349e-29;
                case 5: return 1.22933308981111328932e-36;
                case 6: return 2.73370053816464559624e-44;
                default: return 2.16741683877804819444e-51;
            }
        }

        /// <summary>__ieee754_rem_pio2: x - n * pi / 2 as y0 + y1, and n.</summary>
        private static int RemPio2(double x, out double y0, out double y1)
        {
            const double half = 5.00000000000000000000e-01, two24 = 1.67772160000000000000e+07, invpio2 = 6.36619772367581382433e-01,
                pio2_1 = 1.57079632673412561417e+00, pio2_1t = 6.07710050650619224932e-11, pio2_2 = 6.07710050630396597660e-11,
                pio2_2t = 2.02226624879595063154e-21, pio2_3 = 2.02226624871116645580e-21, pio2_3t = 8.47842766036889956997e-32;
            double z, w, t, r, fn;
            int e0, i, j, nx, n, ix, hx;
            hx = Hi(x);
            ix = hx & 0x7FFFFFFF;
            if (ix <= 0x3FE921FB) { y0 = x; y1 = 0; return 0; } // |x| ~<= pi/4
            if (ix < 0x4002D97C) // |x| < 3pi/4, special case with n = +-1
            {
                if (hx > 0)
                {
                    z = x - pio2_1;
                    if (ix != 0x3FF921FB) { y0 = z - pio2_1t; y1 = (z - y0) - pio2_1t; }
                    else { z -= pio2_2; y0 = z - pio2_2t; y1 = (z - y0) - pio2_2t; }
                    return 1;
                }
                z = x + pio2_1;
                if (ix != 0x3FF921FB) { y0 = z + pio2_1t; y1 = (z - y0) + pio2_1t; }
                else { z += pio2_2; y0 = z + pio2_2t; y1 = (z - y0) + pio2_2t; }
                return -1;
            }
            if (ix <= 0x413921FB) // |x| ~<= 2^19 * (pi/2), medium size
            {
                t = Math.Abs(x);
                n = (int)(t * invpio2 + half);
                fn = n;
                r = t - fn * pio2_1;
                w = fn * pio2_1t; // first round good to 85 bits
                if (n < 32 && ix != Npio2Hw(n - 1))
                {
                    y0 = r - w; // quick check no cancellation
                }
                else
                {
                    j = ix >> 20;
                    y0 = r - w;
                    i = j - ((int)((uint)Hi(y0) >> 20) & 0x7FF);
                    if (i > 16) // 2nd iteration needed, good to 118 bits
                    {
                        t = r;
                        w = fn * pio2_2;
                        r = t - w;
                        w = fn * pio2_2t - ((t - r) - w);
                        y0 = r - w;
                        i = j - ((int)((uint)Hi(y0) >> 20) & 0x7FF);
                        if (i > 49) // 3rd iteration, 151 bits, covers all cases
                        {
                            t = r;
                            w = fn * pio2_3;
                            r = t - w;
                            w = fn * pio2_3t - ((t - r) - w);
                            y0 = r - w;
                        }
                    }
                }
                y1 = (r - y0) - w;
                if (hx < 0) { y0 = -y0; y1 = -y1; return -n; }
                return n;
            }
            if (ix >= 0x7FF00000) { y0 = y1 = x - x; return 0; } // inf or NaN
            // all other (large) arguments: z = scalbn(|x|, ilogb(x) - 23)
            z = Words(0, Lo(x));
            e0 = (ix >> 20) - 1046;
            z = WithHi(z, ix - (int)((uint)e0 << 20));
            Span<double> tx = stackalloc double[3];
            for (i = 0; i < 2; i++)
            {
                tx[i] = (int)z;
                z = (z - tx[i]) * two24;
            }
            tx[2] = z;
            nx = 3;
            while (tx[nx - 1] == 0.0) nx--; // skip zero terms
            n = KernelRemPio2(tx, e0, nx, out double r0, out double r1);
            if (hx < 0) { y0 = -r0; y1 = -r1; return -n; }
            y0 = r0;
            y1 = r1;
            return n;
        }

        /// <summary>__kernel_rem_pio2 with prec 2 (53-bit results, jk = init_jk[2] = 4), as __ieee754_rem_pio2 calls it.</summary>
        private static int KernelRemPio2(Span<double> x, int e0, int nx, out double y0, out double y1)
        {
            const double two24 = 1.67772160000000000000e+07, twon24 = 5.96046447753906250000e-08;
            const int jk = 4;
            int jz, jx, jv, jp, carry, n, i, j, k, m, q0, ih;
            double z, fw;
            Span<int> iq = stackalloc int[20];
            Span<double> f = stackalloc double[20];
            Span<double> fq = stackalloc double[20];
            Span<double> q = stackalloc double[20];

            jp = jk;
            jx = nx - 1;
            jv = (e0 - 3) / 24;
            if (jv < 0) jv = 0;
            q0 = e0 - 24 * (jv + 1);

            // set up f[0] to f[jx + jk] where f[jx + jk] = ipio2[jv + jk]
            j = jv - jx;
            m = jx + jk;
            for (i = 0; i <= m; i++, j++) f[i] = j < 0 ? 0.0 : (double)TwoOverPi(j);

            // compute q[0], q[1], ... q[jk]
            for (i = 0; i <= jk; i++)
            {
                for (j = 0, fw = 0.0; j <= jx; j++) fw += x[j] * f[jx + i - j];
                q[i] = fw;
            }

            jz = jk;
            while (true) // recompute:
            {
                // distill q[] into iq[] reversingly
                for (i = 0, j = jz, z = q[jz]; j > 0; i++, j--)
                {
                    fw = (int)(twon24 * z);
                    iq[i] = (int)(z - two24 * fw);
                    z = q[j - 1] + fw;
                }

                // compute n
                z = Scalbn(z, q0); // actual value of z
                z -= 8.0 * Math.Floor(z * 0.125); // trim off integer >= 8
                n = (int)z;
                z -= n;
                ih = 0;
                if (q0 > 0) // need iq[jz-1] to determine n
                {
                    i = iq[jz - 1] >> (24 - q0);
                    n += i;
                    iq[jz - 1] -= i << (24 - q0);
                    ih = iq[jz - 1] >> (23 - q0);
                }
                else if (q0 == 0)
                {
                    ih = iq[jz - 1] >> 23;
                }
                else if (z >= 0.5)
                {
                    ih = 2;
                }

                if (ih > 0) // q > 0.5
                {
                    n += 1;
                    carry = 0;
                    for (i = 0; i < jz; i++) // compute 1 - q
                    {
                        j = iq[i];
                        if (carry == 0)
                        {
                            if (j != 0)
                            {
                                carry = 1;
                                iq[i] = 0x1000000 - j;
                            }
                        }
                        else
                        {
                            iq[i] = 0xFFFFFF - j;
                        }
                    }
                    if (q0 > 0) // rare case: chance is 1 in 12
                    {
                        switch (q0)
                        {
                            case 1: iq[jz - 1] &= 0x7FFFFF; break;
                            case 2: iq[jz - 1] &= 0x3FFFFF; break;
                        }
                    }
                    if (ih == 2)
                    {
                        z = 1.0 - z;
                        if (carry != 0) z -= Scalbn(1.0, q0);
                    }
                }

                // check if recomputation is needed
                if (z == 0.0)
                {
                    j = 0;
                    for (i = jz - 1; i >= jk; i--) j |= iq[i];
                    if (j == 0) // need recomputation
                    {
                        for (k = 1; jk >= k && iq[jk - k] == 0; k++) { } // k = no. of terms needed
                        for (i = jz + 1; i <= jz + k; i++) // add q[jz+1] to q[jz+k]
                        {
                            f[jx + i] = TwoOverPi(jv + i);
                            for (j = 0, fw = 0.0; j <= jx; j++) fw += x[j] * f[jx + i - j];
                            q[i] = fw;
                        }
                        jz += k;
                        continue;
                    }
                }
                break;
            }

            // chop off zero terms
            if (z == 0.0)
            {
                jz -= 1;
                q0 -= 24;
                while (iq[jz] == 0)
                {
                    jz--;
                    q0 -= 24;
                }
            }
            else // break z into 24-bit if necessary
            {
                z = Scalbn(z, -q0);
                if (z >= two24)
                {
                    fw = (int)(twon24 * z);
                    iq[jz] = (int)(z - two24 * fw);
                    jz += 1;
                    q0 += 24;
                    iq[jz] = (int)fw;
                }
                else
                {
                    iq[jz] = (int)z;
                }
            }

            // convert integer "bit" chunk to floating-point value
            fw = Scalbn(1.0, q0);
            for (i = jz; i >= 0; i--)
            {
                q[i] = fw * iq[i];
                fw *= twon24;
            }

            // compute PIo2[0, ..., jp] * q[jz, ..., 0]
            for (i = jz; i >= 0; i--)
            {
                for (fw = 0.0, k = 0; k <= jp && k <= jz - i; k++) fw += PIo2(k) * q[i + k];
                fq[jz - i] = fw;
            }

            // compress fq[] into y[] (prec 2)
            fw = 0.0;
            for (i = jz; i >= 0; i--) fw += fq[i];
            y0 = ih == 0 ? fw : -fw;
            fw = fq[0] - fw;
            for (i = 1; i <= jz; i++) fw += fq[i];
            y1 = ih == 0 ? fw : -fw;
            return n & 7;
        }

        // ---- kernels on [-pi/4, pi/4] ----

        private static double KernelCos(double x, double y)
        {
            const double one = 1.0, C1 = 4.16666666666666019037e-02, C2 = -1.38888888888741095749e-03, C3 = 2.48015872894767294178e-05,
                C4 = -2.75573143513906633035e-07, C5 = 2.08757232129817482790e-09, C6 = -1.13596475577881948265e-11;
            double a, iz, z, r, qx;
            int ix = Hi(x) & 0x7FFFFFFF;
            if (ix < 0x3E400000) // |x| < 2^-27
            {
                if ((int)x == 0) return one;
            }
            z = x * x;
            r = z * (C1 + z * (C2 + z * (C3 + z * (C4 + z * (C5 + z * C6)))));
            if (ix < 0x3FD33333) return one - (0.5 * z - (z * r - x * y)); // |x| < 0.3
            if (ix > 0x3FE90000) qx = 0.28125; // x > 0.78125
            else qx = Words(ix - 0x00200000, 0); // x / 4
            iz = 0.5 * z - qx;
            a = one - qx;
            return a - (iz - (z * r - x * y));
        }

        private static double KernelSin(double x, double y, int iy)
        {
            const double half = 5.00000000000000000000e-01, S1 = -1.66666666666666324348e-01, S2 = 8.33333333332248946124e-03,
                S3 = -1.98412698298579493134e-04, S4 = 2.75573137070700676789e-06, S5 = -2.50507602534068634195e-08, S6 = 1.58969099521155010221e-10;
            double z, r, v;
            int ix = Hi(x) & 0x7FFFFFFF;
            if (ix < 0x3E400000) // |x| < 2^-27
            {
                if ((int)x == 0) return x;
            }
            z = x * x;
            v = z * x;
            r = S2 + z * (S3 + z * (S4 + z * (S5 + z * S6)));
            if (iy == 0) return x + v * (S1 + z * r);
            return x - ((z * (half * y - v * r) - y) - v * S1);
        }

        private static double KernelTan(double x, double y, int iy)
        {
            const double one = 1.0, pio4 = 7.85398163397448278999e-01, pio4lo = 3.06161699786838301793e-17,
                T0 = 3.33333333333334091986e-01, T1 = 1.33333333333201242699e-01, T2 = 5.39682539762260521377e-02, T3 = 2.18694882948595424599e-02,
                T4 = 8.86323982359930005737e-03, T5 = 3.59207910759131235356e-03, T6 = 1.45620945432529025516e-03, T7 = 5.88041240820264096874e-04,
                T8 = 2.46463134818469906812e-04, T9 = 7.81794442939557092300e-05, T10 = 7.14072491382608190305e-05, T11 = -1.85586374855275456654e-05,
                T12 = 2.59073051863633712884e-05;
            double z, r, v, w, s;
            int hx = Hi(x);
            int ix = hx & 0x7FFFFFFF;
            if (ix < 0x3E300000) // |x| < 2^-28
            {
                if ((int)x == 0)
                {
                    uint low = Lo(x);
                    if (((ix | (int)low) | (iy + 1)) == 0) return one / Math.Abs(x);
                    if (iy == 1) return x;
                    // compute -1 / (x + y) carefully
                    double a0, t0;
                    z = w = x + y;
                    z = WithLo(z, 0);
                    v = y - (z - x);
                    t0 = a0 = -one / w;
                    t0 = WithLo(t0, 0);
                    s = one + t0 * z;
                    return t0 + a0 * (s + t0 * v);
                }
            }
            if (ix >= 0x3FE59428) // |x| >= 0.6744
            {
                if (hx < 0)
                {
                    x = -x;
                    y = -y;
                }
                z = pio4 - x;
                w = pio4lo - y;
                x = z + w;
                y = 0.0;
            }
            z = x * x;
            w = z * z;
            r = T1 + w * (T3 + w * (T5 + w * (T7 + w * (T9 + w * T11))));
            v = z * (T2 + w * (T4 + w * (T6 + w * (T8 + w * (T10 + w * T12)))));
            s = z * x;
            r = y + z * (s * (r + v) + y);
            r += T0 * s;
            w = x + r;
            if (ix >= 0x3FE59428)
            {
                v = iy;
                return (1 - ((hx >> 30) & 2)) * (v - 2.0 * (x - (w * w / (w + v) - r)));
            }
            if (iy == 1) return w;
            // compute -1.0 / (x + r) accurately
            double a, t;
            z = w;
            z = WithLo(z, 0);
            v = r - (z - x); // z + v = r + x
            t = a = -1.0 / w;
            t = WithLo(t, 0);
            s = 1.0 + t * z;
            return t + a * (s + t * v);
        }

        // ---- Math.sin, Math.cos, Math.tan ----

        public static double Sin(double x)
        {
            int ix = Hi(x) & 0x7FFFFFFF;
            if (ix <= 0x3FE921FB) return KernelSin(x, 0.0, 0);
            if (ix >= 0x7FF00000) return x - x;
            int n = RemPio2(x, out double y0, out double y1);
            switch (n & 3)
            {
                case 0: return KernelSin(y0, y1, 1);
                case 1: return KernelCos(y0, y1);
                case 2: return -KernelSin(y0, y1, 1);
                default: return -KernelCos(y0, y1);
            }
        }

        public static double Cos(double x)
        {
            int ix = Hi(x) & 0x7FFFFFFF;
            if (ix <= 0x3FE921FB) return KernelCos(x, 0.0);
            if (ix >= 0x7FF00000) return x - x;
            int n = RemPio2(x, out double y0, out double y1);
            switch (n & 3)
            {
                case 0: return KernelCos(y0, y1);
                case 1: return -KernelSin(y0, y1, 1);
                case 2: return -KernelCos(y0, y1);
                default: return KernelSin(y0, y1, 1);
            }
        }

        public static double Tan(double x)
        {
            int ix = Hi(x) & 0x7FFFFFFF;
            if (ix <= 0x3FE921FB) return KernelTan(x, 0.0, 1);
            if (ix >= 0x7FF00000) return x - x;
            int n = RemPio2(x, out double y0, out double y1);
            return KernelTan(y0, y1, 1 - ((n & 1) << 1)); // 1: n even, -1: n odd
        }

        // ---- Math.asin, Math.acos ----

        private const double pS0 = 1.66666666666666657415e-01, pS1 = -3.25565818622400915405e-01, pS2 = 2.01212532134862925881e-01,
            pS3 = -4.00555345006794114027e-02, pS4 = 7.91534994289814532176e-04, pS5 = 3.47933107596021167570e-05,
            qS1 = -2.40339491173441421878e+00, qS2 = 2.02094576023350569471e+00, qS3 = -6.88283971605453293030e-01, qS4 = 7.70381505559019352791e-02;

        public static double Acos(double x)
        {
            const double one = 1.0, pi = 3.14159265358979311600e+00, pio2_hi = 1.57079632679489655800e+00, pio2_lo = 6.12323399573676603587e-17;
            double z, p, q, r, w, s, c, df;
            int hx = Hi(x);
            int ix = hx & 0x7FFFFFFF;
            if (ix >= 0x3FF00000) // |x| >= 1
            {
                uint lx = Lo(x);
                if (((ix - 0x3FF00000) | (int)lx) == 0) // |x| == 1
                {
                    if (hx > 0) return 0.0; // acos(1) = 0
                    return pi + 2.0 * pio2_lo; // acos(-1) = pi
                }
                return double.NaN; // acos(|x| > 1) is NaN
            }
            if (ix < 0x3FE00000) // |x| < 0.5
            {
                if (ix <= 0x3C600000) return pio2_hi + pio2_lo; // |x| < 2^-57
                z = x * x;
                p = z * (pS0 + z * (pS1 + z * (pS2 + z * (pS3 + z * (pS4 + z * pS5)))));
                q = one + z * (qS1 + z * (qS2 + z * (qS3 + z * qS4)));
                r = p / q;
                return pio2_hi - (x - (pio2_lo - x * r));
            }
            if (hx < 0) // x < -0.5
            {
                z = (one + x) * 0.5;
                p = z * (pS0 + z * (pS1 + z * (pS2 + z * (pS3 + z * (pS4 + z * pS5)))));
                q = one + z * (qS1 + z * (qS2 + z * (qS3 + z * qS4)));
                s = JsMath.Sqrt(z);
                r = p / q;
                w = r * s - pio2_lo;
                return pi - 2.0 * (s + w);
            }
            // x > 0.5
            z = (one - x) * 0.5;
            s = JsMath.Sqrt(z);
            df = s;
            df = WithLo(df, 0);
            c = (z - df * df) / (s + df);
            p = z * (pS0 + z * (pS1 + z * (pS2 + z * (pS3 + z * (pS4 + z * pS5)))));
            q = one + z * (qS1 + z * (qS2 + z * (qS3 + z * qS4)));
            r = p / q;
            w = r * s + c;
            return 2.0 * (df + w);
        }

        public static double Asin(double x)
        {
            const double one = 1.0, huge = 1.000e+300, pio2_hi = 1.57079632679489655800e+00, pio2_lo = 6.12323399573676603587e-17,
                pio4_hi = 7.85398163397448278999e-01;
            double t = 0, w, p, q, c, r, s;
            int hx = Hi(x);
            int ix = hx & 0x7FFFFFFF;
            if (ix >= 0x3FF00000) // |x| >= 1
            {
                uint lx = Lo(x);
                if (((ix - 0x3FF00000) | (int)lx) == 0) return x * pio2_hi + x * pio2_lo; // asin(+-1) = +-pi/2
                return double.NaN; // asin(|x| > 1) is NaN
            }
            if (ix < 0x3FE00000) // |x| < 0.5
            {
                if (ix < 0x3E400000) // |x| < 2^-27
                {
                    if (huge + x > one) return x;
                }
                else
                {
                    t = x * x;
                }
                p = t * (pS0 + t * (pS1 + t * (pS2 + t * (pS3 + t * (pS4 + t * pS5)))));
                q = one + t * (qS1 + t * (qS2 + t * (qS3 + t * qS4)));
                w = p / q;
                return x + x * w;
            }
            // 1 > |x| >= 0.5
            w = one - Math.Abs(x);
            t = w * 0.5;
            p = t * (pS0 + t * (pS1 + t * (pS2 + t * (pS3 + t * (pS4 + t * pS5)))));
            q = one + t * (qS1 + t * (qS2 + t * (qS3 + t * qS4)));
            s = JsMath.Sqrt(t);
            if (ix >= 0x3FEF3333) // |x| > 0.975
            {
                w = p / q;
                t = pio2_hi - (2.0 * (s + s * w) - pio2_lo);
            }
            else
            {
                w = s;
                w = WithLo(w, 0);
                c = (t - w * w) / (s + w);
                r = p / q;
                p = 2.0 * s * r - (pio2_lo - 2.0 * c);
                q = pio4_hi - 2.0 * w;
                t = pio4_hi - (p - q);
            }
            return hx > 0 ? t : -t;
        }

        // ---- Math.atan, Math.atan2 ----

        private static double AtanHi(int id)
        {
            switch (id)
            {
                case 0: return 4.63647609000806093515e-01; // atan(0.5) hi
                case 1: return 7.85398163397448278999e-01; // atan(1.0) hi
                case 2: return 9.82793723247329054082e-01; // atan(1.5) hi
                default: return 1.57079632679489655800e+00; // atan(inf) hi
            }
        }

        private static double AtanLo(int id)
        {
            switch (id)
            {
                case 0: return 2.26987774529616870924e-17;
                case 1: return 3.06161699786838301793e-17;
                case 2: return 1.39033110312309984516e-17;
                default: return 6.12323399573676603587e-17;
            }
        }

        public static double Atan(double x)
        {
            const double one = 1.0, huge = 1.0e300,
                aT0 = 3.33333333333329318027e-01, aT1 = -1.99999999998764832476e-01, aT2 = 1.42857142725034663711e-01, aT3 = -1.11111104054623557880e-01,
                aT4 = 9.09088713343650656196e-02, aT5 = -7.69187620504482999495e-02, aT6 = 6.66107313738753120669e-02, aT7 = -5.83357013379057348645e-02,
                aT8 = 4.97687799461593236017e-02, aT9 = -3.65315727442169155270e-02, aT10 = 1.62858201153657823623e-02;
            double w, s1, s2, z;
            int ix, hx, id;
            hx = Hi(x);
            ix = hx & 0x7FFFFFFF;
            if (ix >= 0x44100000) // |x| >= 2^66
            {
                uint low = Lo(x);
                if (ix > 0x7FF00000 || (ix == 0x7FF00000 && low != 0)) return x + x; // NaN
                if (hx > 0) return AtanHi(3) + AtanLo(3);
                return -AtanHi(3) - AtanLo(3);
            }
            if (ix < 0x3FDC0000) // |x| < 0.4375
            {
                if (ix < 0x3E400000) // |x| < 2^-27
                {
                    if (huge + x > one) return x;
                }
                id = -1;
            }
            else
            {
                x = Math.Abs(x);
                if (ix < 0x3FF30000) // |x| < 1.1875
                {
                    if (ix < 0x3FE60000) { id = 0; x = (2.0 * x - one) / (2.0 + x); } // 7/16 <= |x| < 11/16
                    else { id = 1; x = (x - one) / (x + one); } // 11/16 <= |x| < 19/16
                }
                else
                {
                    if (ix < 0x40038000) { id = 2; x = (x - 1.5) / (one + 1.5 * x); } // |x| < 2.4375
                    else { id = 3; x = -1.0 / x; } // 2.4375 <= |x| < 2^66
                }
            }
            // end of argument reduction
            z = x * x;
            w = z * z;
            // break sum from i = 0 to 10 aT[i] z^(i+1) into odd and even poly
            s1 = z * (aT0 + w * (aT2 + w * (aT4 + w * (aT6 + w * (aT8 + w * aT10)))));
            s2 = w * (aT1 + w * (aT3 + w * (aT5 + w * (aT7 + w * aT9))));
            if (id < 0) return x - x * (s1 + s2);
            z = AtanHi(id) - ((x * (s1 + s2) - AtanLo(id)) - x);
            return hx < 0 ? -z : z;
        }

        public static double Atan2(double y, double x)
        {
            const double tiny = 1.0e-300, zero = 0.0, pi_o_4 = 7.8539816339744827900E-01, pi_o_2 = 1.5707963267948965580E+00,
                pi = 3.1415926535897931160E+00, pi_lo = 1.2246467991473531772E-16;
            double z;
            int k, m, hx, hy, ix, iy;
            uint lx, ly;
            hx = Hi(x);
            lx = Lo(x);
            ix = hx & 0x7FFFFFFF;
            hy = Hi(y);
            ly = Lo(y);
            iy = hy & 0x7FFFFFFF;
            // ((lx | -lx) >> 31) as uint32: 1 iff lx != 0
            if ((ix | (int)((lx | unchecked(0u - lx)) >> 31)) > 0x7FF00000 || (iy | (int)((ly | unchecked(0u - ly)) >> 31)) > 0x7FF00000)
                return x + y; // x or y is NaN
            if ((unchecked(hx - 0x3FF00000) | (int)lx) == 0) return Atan(y); // x = 1.0
            m = ((hy >> 31) & 1) | ((hx >> 30) & 2); // 2 * sign(x) + sign(y)

            // when y = 0
            if ((iy | (int)ly) == 0)
            {
                switch (m)
                {
                    case 0:
                    case 1: return y; // atan(+-0, +anything) = +-0
                    case 2: return pi + tiny; // atan(+0, -anything) = pi
                    default: return -pi - tiny; // atan(-0, -anything) = -pi
                }
            }
            // when x = 0
            if ((ix | (int)lx) == 0) return hy < 0 ? -pi_o_2 - tiny : pi_o_2 + tiny;

            // when x is INF
            if (ix == 0x7FF00000)
            {
                if (iy == 0x7FF00000)
                {
                    switch (m)
                    {
                        case 0: return pi_o_4 + tiny;
                        case 1: return -pi_o_4 - tiny;
                        case 2: return 3.0 * pi_o_4 + tiny;
                        default: return -3.0 * pi_o_4 - tiny;
                    }
                }
                switch (m)
                {
                    case 0: return zero;
                    case 1: return -zero;
                    case 2: return pi + tiny;
                    default: return -pi - tiny;
                }
            }
            // when y is INF
            if (iy == 0x7FF00000) return hy < 0 ? -pi_o_2 - tiny : pi_o_2 + tiny;

            // compute y / x
            k = (iy - ix) >> 20;
            if (k > 60) // |y / x| > 2^60
            {
                z = pi_o_2 + 0.5 * pi_lo;
                m &= 1;
            }
            else if (hx < 0 && k < -60)
            {
                z = 0.0; // 0 > |y| / x > -2^-60
            }
            else
            {
                z = Atan(Math.Abs(y / x)); // safe to do y / x
            }
            switch (m)
            {
                case 0: return z; // atan(+, +)
                case 1: return -z; // atan(-, +)
                case 2: return pi - (z - pi_lo); // atan(+, -)
                default: return (z - pi_lo) - pi; // atan(-, -)
            }
        }

        // ---- Math.exp ----

        public static double Exp(double x)
        {
            const double one = 1.0, o_threshold = 7.09782712893383973096e+02, u_threshold = -7.45133219101941108420e+02,
                ln2HI = 6.93147180369123816490e-01, ln2LO = 1.90821492927058770002e-10, invln2 = 1.44269504088896338700e+00,
                P1 = 1.66666666666666019037e-01, P2 = -2.77777777770155933842e-03, P3 = 6.61375632143793436117e-05,
                P4 = -1.65339022054652515390e-06, P5 = 4.13813679705723846039e-08, E = 2.718281828459045,
                huge = 1.0e+300, twom1000 = 9.33263618503218878990e-302, two1023 = 8.988465674311579539e307;
            double y, hi = 0.0, lo = 0.0, c, t, twopk;
            int k = 0, xsb;
            uint hx = (uint)Hi(x);
            xsb = (int)((hx >> 31) & 1); // sign bit of x
            hx &= 0x7FFFFFFF; // high word of |x|

            // filter out non-finite argument
            if (hx >= 0x40862E42) // |x| >= 709.78...
            {
                if (hx >= 0x7FF00000)
                {
                    uint lx = Lo(x);
                    if (((hx & 0xFFFFF) | lx) != 0) return x + x; // NaN
                    return xsb == 0 ? x : 0.0; // exp(+-inf) = {inf, 0}
                }
                if (x > o_threshold) return huge * huge; // overflow
                if (x < u_threshold) return twom1000 * twom1000; // underflow
            }

            // argument reduction
            if (hx > 0x3FD62E42) // |x| > 0.5 ln2
            {
                if (hx < 0x3FF0A2B2) // and |x| < 1.5 ln2
                {
                    // V8: exp(1) is special-cased to return E (TODO(rtoy) in ieee754.cc)
                    if (x == 1.0) return E;
                    hi = x - (xsb == 0 ? ln2HI : -ln2HI);
                    lo = xsb == 0 ? ln2LO : -ln2LO;
                    k = 1 - xsb - xsb;
                }
                else
                {
                    k = (int)(invln2 * x + (xsb == 0 ? 0.5 : -0.5));
                    t = k;
                    hi = x - t * ln2HI; // t * ln2HI is exact here
                    lo = t * ln2LO;
                }
                x = hi - lo;
            }
            else if (hx < 0x3E300000) // |x| < 2^-28
            {
                if (huge + x > one) return one + x; // trigger inexact
            }
            else
            {
                k = 0;
            }

            // x is now in primary range
            t = x * x;
            if (k >= -1021) twopk = Words(0x3FF00000 + (int)((uint)k << 20), 0);
            else twopk = Words((int)(0x3FF00000 + ((uint)(k + 1000) << 20)), 0);
            c = x - t * (P1 + t * (P2 + t * (P3 + t * (P4 + t * P5))));
            if (k == 0) return one - ((x * c) / (c - 2.0) - x);
            y = one - ((lo - (x * c) / (2.0 - c)) - hi);
            if (k >= -1021)
            {
                if (k == 1024) return y * 2.0 * two1023;
                return y * twopk;
            }
            return y * twopk * twom1000;
        }

        // ---- Math.log, Math.log2, Math.log10 ----

        private const double Lg1 = 6.666666666666735130e-01, Lg2 = 3.999999999940941908e-01, Lg3 = 2.857142874366239149e-01, Lg4 = 2.222219843214978396e-01,
            Lg5 = 1.818357216161805012e-01, Lg6 = 1.531383769920937332e-01, Lg7 = 1.479819860511658591e-01;

        public static double Log(double x)
        {
            const double ln2_hi = 6.93147180369123816490e-01, ln2_lo = 1.90821492927058770002e-10, two54 = 1.80143985094819840000e+16, zero = 0.0;
            double hfsq, f, s, z, R, w, t1, t2, dk;
            int k, hx, i, j;
            uint lx;
            hx = Hi(x);
            lx = Lo(x);
            k = 0;
            if (hx < 0x00100000) // x < 2^-1022
            {
                if (((hx & 0x7FFFFFFF) | (int)lx) == 0) return double.NegativeInfinity; // log(+-0) = -inf
                if (hx < 0) return double.NaN; // log(-#) = NaN
                k -= 54;
                x *= two54; // subnormal number, scale up x
                hx = Hi(x);
            }
            if (hx >= 0x7FF00000) return x + x;
            k += (hx >> 20) - 1023;
            hx &= 0x000FFFFF;
            i = (hx + 0x95F64) & 0x100000;
            x = WithHi(x, hx | (i ^ 0x3FF00000)); // normalize x or x / 2
            k += i >> 20;
            f = x - 1.0;
            if ((0x000FFFFF & (2 + hx)) < 3) // -2^-20 <= f < 2^-20
            {
                if (f == zero)
                {
                    if (k == 0) return zero;
                    dk = k;
                    return dk * ln2_hi + dk * ln2_lo;
                }
                R = f * f * (0.5 - 0.33333333333333333 * f);
                if (k == 0) return f - R;
                dk = k;
                return dk * ln2_hi - ((R - dk * ln2_lo) - f);
            }
            s = f / (2.0 + f);
            dk = k;
            z = s * s;
            i = hx - 0x6147A;
            w = z * z;
            j = 0x6B851 - hx;
            t1 = w * (Lg2 + w * (Lg4 + w * Lg6));
            t2 = z * (Lg1 + w * (Lg3 + w * (Lg5 + w * Lg7)));
            i |= j;
            R = t2 + t1;
            if (i > 0)
            {
                hfsq = 0.5 * f * f;
                if (k == 0) return f - (hfsq - s * (hfsq + R));
                return dk * ln2_hi - ((hfsq - (s * (hfsq + R) + dk * ln2_lo)) - f);
            }
            if (k == 0) return f - s * (f - R);
            return dk * ln2_hi - ((s * (f - R) - dk * ln2_lo) - f);
        }

        /// <summary>k_log1p (FreeBSD k_log.h): log(1 + f) - f + f*f/2 for sqrt(2)/2 - 1 &lt;= f &lt;= sqrt(2) - 1.</summary>
        private static double KLog1p(double f)
        {
            double hfsq, s, z, R, w, t1, t2;
            s = f / (2.0 + f);
            z = s * s;
            w = z * z;
            t1 = w * (Lg2 + w * (Lg4 + w * Lg6));
            t2 = z * (Lg1 + w * (Lg3 + w * (Lg5 + w * Lg7)));
            R = t2 + t1;
            hfsq = 0.5 * f * f;
            return s * (hfsq + R);
        }

        public static double Log2(double x)
        {
            const double two54 = 1.80143985094819840000e+16, ivln2hi = 1.44269504072144627571e+00, ivln2lo = 1.67517131648865118353e-10;
            double f, hfsq, hi, lo, r, val_hi, val_lo, w, y;
            int i, k, hx;
            uint lx;
            hx = Hi(x);
            lx = Lo(x);
            k = 0;
            if (hx < 0x00100000) // x < 2^-1022
            {
                if (((hx & 0x7FFFFFFF) | (int)lx) == 0) return double.NegativeInfinity;
                if (hx < 0) return double.NaN;
                k -= 54;
                x *= two54;
                hx = Hi(x);
            }
            if (hx >= 0x7FF00000) return x + x;
            if (hx == 0x3FF00000 && lx == 0) return 0.0; // log(1) = +0
            k += (hx >> 20) - 1023;
            hx &= 0x000FFFFF;
            i = (hx + 0x95F64) & 0x100000;
            x = WithHi(x, hx | (i ^ 0x3FF00000)); // normalize x or x / 2
            k += i >> 20;
            y = k;
            f = x - 1.0;
            hfsq = 0.5 * f * f;
            r = KLog1p(f);
            hi = f - hfsq;
            hi = WithLo(hi, 0);
            lo = (f - hi) - hfsq + r;
            val_hi = hi * ivln2hi;
            val_lo = (lo + hi) * ivln2lo + lo * ivln2hi;
            // spadd(val_hi, val_lo, y)
            w = y + val_hi;
            val_lo += (y - w) + val_hi;
            val_hi = w;
            return val_lo + val_hi;
        }

        public static double Log10(double x)
        {
            const double two54 = 1.80143985094819840000e+16, ivln10 = 4.34294481903251816668e-01, log10_2hi = 3.01029995663611771306e-01,
                log10_2lo = 3.69423907715893078616e-13;
            double y, z;
            int i, k, hx;
            uint lx;
            hx = Hi(x);
            lx = Lo(x);
            k = 0;
            if (hx < 0x00100000) // x < 2^-1022
            {
                if (((hx & 0x7FFFFFFF) | (int)lx) == 0) return double.NegativeInfinity; // log(+-0) = -inf
                if (hx < 0) return double.NaN; // log(-#) = NaN
                k -= 54;
                x *= two54; // subnormal number, scale up x
                hx = Hi(x);
                lx = Lo(x);
            }
            if (hx >= 0x7FF00000) return x + x;
            if (hx == 0x3FF00000 && lx == 0) return 0.0; // log(1) = +0
            k += (hx >> 20) - 1023;
            i = (int)(((uint)k & 0x80000000) >> 31);
            hx = (hx & 0x000FFFFF) | ((0x3FF - i) << 20);
            y = k + i;
            x = Words(hx, lx);
            z = y * log10_2lo + ivln10 * Log(x);
            return z + y * log10_2hi;
        }

        // ---- Math.cbrt ----

        public static double Cbrt(double x)
        {
            const uint B1 = 715094163, B2 = 696219795;
            const double P0 = 1.87595182427177009643, P1 = -1.88497979543377169875, P2 = 1.621429720105354466140, P3 = -0.758397934778766047437,
                P4 = 0.145996192886612446982;
            int hx;
            double r, s, t = 0.0, w;
            uint sign, high, low;
            hx = Hi(x);
            low = Lo(x);
            sign = (uint)hx & 0x80000000; // sign = sign(x)
            hx ^= (int)sign;
            if (hx >= 0x7FF00000) return x + x; // cbrt(NaN, INF) is itself
            // rough cbrt to 5 bits
            if (hx < 0x00100000) // zero or subnormal?
            {
                if ((hx | (int)low) == 0) return x; // cbrt(0) is itself
                t = WithHi(t, 0x43500000); // t = 2^54
                t *= x;
                high = (uint)Hi(t);
                t = Words((int)(sign | ((high & 0x7FFFFFFF) / 3 + B2)), 0);
            }
            else
            {
                t = Words((int)(sign | ((uint)hx / 3 + B1)), 0);
            }
            // new cbrt to 23 bits: cbrt(x) = t * cbrt(x / t^3) ~= t * P(t^3 / x)
            r = (t * t) * (t / x);
            t = t * ((P0 + r * (P1 + r * P2)) + ((r * r) * r) * (P3 + r * P4));
            // round t away from zero to 23 bits
            ulong bits = (ulong)BitConverter.DoubleToInt64Bits(t);
            bits = (bits + 0x80000000UL) & 0xFFFFFFFFC0000000UL;
            t = BitConverter.Int64BitsToDouble((long)bits);
            // one step Newton iteration to 53 bits with error < 0.667 ulps
            s = t * t; // t * t is exact
            r = x / s; // error <= 0.5 ulps; |r| < |t|
            w = t + t; // t + t is exact
            r = (r - t) / (w + r); // r - t is exact; w + r ~= 3 * t
            t = t + t * r; // error <= 0.5 + 0.5 / 3 + epsilon
            return t;
        }

        // ---- Math.tanh (and expm1, which it calls) ----

        private static double Expm1(double x)
        {
            const double one = 1.0, tiny = 1.0e-300, o_threshold = 7.09782712893383973096e+02, ln2_hi = 6.93147180369123816490e-01,
                ln2_lo = 1.90821492927058770002e-10, invln2 = 1.44269504088896338700e+00,
                Q1 = -3.33333333333331316428e-02, Q2 = 1.58730158725481460165e-03, Q3 = -7.93650757867487942473e-05, Q4 = 4.00821782732936239552e-06,
                Q5 = -2.01099218183624371326e-07, huge = 1.0e+300;
            double y, hi, lo, c = 0.0, t, e, hxs, hfx, r1, twopk;
            int k;
            uint hx = (uint)Hi(x);
            uint xsb = hx & 0x80000000; // sign bit of x
            hx &= 0x7FFFFFFF; // high word of |x|

            // filter out huge and non-finite argument
            if (hx >= 0x4043687A) // |x| >= 56 * ln2
            {
                if (hx >= 0x40862E42) // |x| >= 709.78...
                {
                    if (hx >= 0x7FF00000)
                    {
                        uint low = Lo(x);
                        if (((hx & 0xFFFFF) | low) != 0) return x + x; // NaN
                        return xsb == 0 ? x : -1.0; // exp(+-inf) = {inf, -1}
                    }
                    if (x > o_threshold) return huge * huge; // overflow
                }
                if (xsb != 0) // x < -56 * ln2, return -1.0 with inexact
                {
                    if (x + tiny < 0.0) return tiny - one;
                }
            }

            // argument reduction
            if (hx > 0x3FD62E42) // |x| > 0.5 ln2
            {
                if (hx < 0x3FF0A2B2) // and |x| < 1.5 ln2
                {
                    if (xsb == 0) { hi = x - ln2_hi; lo = ln2_lo; k = 1; }
                    else { hi = x + ln2_hi; lo = -ln2_lo; k = -1; }
                }
                else
                {
                    k = (int)(invln2 * x + (xsb == 0 ? 0.5 : -0.5));
                    t = k;
                    hi = x - t * ln2_hi; // t * ln2_hi is exact here
                    lo = t * ln2_lo;
                }
                x = hi - lo;
                c = (hi - x) - lo;
            }
            else if (hx < 0x3C900000) // |x| < 2^-54, return x
            {
                t = huge + x;
                return x - (t - (huge + x));
            }
            else
            {
                k = 0;
            }

            // x is now in primary range
            hfx = 0.5 * x;
            hxs = x * hfx;
            r1 = one + hxs * (Q1 + hxs * (Q2 + hxs * (Q3 + hxs * (Q4 + hxs * Q5))));
            t = 3.0 - r1 * hfx;
            e = hxs * ((r1 - t) / (6.0 - x * t));
            if (k == 0) return x - (x * e - hxs); // c is 0
            twopk = Words(0x3FF00000 + (int)((uint)k << 20), 0); // 2^k
            e = x * (e - c) - c;
            e -= hxs;
            if (k == -1) return 0.5 * (x - e) - 0.5;
            if (k == 1)
            {
                if (x < -0.25) return -2.0 * (e - (x + 0.5));
                return one + 2.0 * (x - e);
            }
            if (k <= -2 || k > 56) // suffice to return exp(x) - 1
            {
                y = one - (e - x);
                if (k == 1024) y = y * 2.0 * 8.98846567431158e+307;
                else y = y * twopk;
                return y - one;
            }
            t = one;
            if (k < 20)
            {
                t = WithHi(t, 0x3FF00000 - (0x200000 >> k)); // t = 1 - 2^-k
                y = t - (e - x);
                y = y * twopk;
            }
            else
            {
                t = WithHi(t, (0x3FF - k) << 20); // 2^-k
                y = x - (e + t);
                y += one;
                y = y * twopk;
            }
            return y;
        }

        public static double Tanh(double x)
        {
            const double tiny = 1.0e-300, one = 1.0, two = 2.0, huge = 1.0e300;
            double t, z;
            int jx = Hi(x);
            int ix = jx & 0x7FFFFFFF;
            // x is INF or NaN
            if (ix >= 0x7FF00000)
            {
                if (jx >= 0) return one / x + one; // tanh(+-inf) = +-1
                return one / x - one; // tanh(NaN) = NaN
            }
            if (ix < 0x40360000) // |x| < 22
            {
                if (ix < 0x3E300000) // |x| < 2^-28
                {
                    if (huge + x > one) return x; // tanh(tiny) = tiny with inexact
                }
                if (ix >= 0x3FF00000) // |x| >= 1
                {
                    t = Expm1(two * Math.Abs(x));
                    z = one - two / (t + two);
                }
                else
                {
                    t = Expm1(-two * Math.Abs(x));
                    z = -t / (t + two);
                }
            }
            else // |x| >= 22, return +-1
            {
                z = one - tiny; // raise inexact flag
            }
            return jx >= 0 ? z : -z;
        }

        // ---- Math.pow and `**` (V8 12.4: fdlibm's e_pow.c, ieee754::legacy::pow) ----

        public static double Pow(double x, double y)
        {
            const double zero = 0.0, one = 1.0, two = 2.0, two53 = 9007199254740992.0, huge = 1.0e300, tiny = 1.0e-300,
                // poly coefs for (3/2) * (log(x) - 2s - 2/3 * s^3)
                L1 = 5.99999999999994648725e-01, L2 = 4.28571428578550184252e-01, L3 = 3.33333329818377432918e-01, L4 = 2.72728123808534006489e-01,
                L5 = 2.30660745775561754067e-01, L6 = 2.06975017800338417784e-01,
                P1 = 1.66666666666666019037e-01, P2 = -2.77777777770155933842e-03, P3 = 6.61375632143793436117e-05, P4 = -1.65339022054652515390e-06,
                P5 = 4.13813679705723846039e-08,
                lg2 = 6.93147180559945286227e-01, lg2_h = 6.93147182464599609375e-01, lg2_l = -1.90465429995776804525e-09,
                ovt = 8.0085662595372944372e-0017, // -(1024 - log2(ovfl + .5ulp))
                cp = 9.61796693925975554329e-01, cp_h = 9.61796700954437255859e-01, cp_l = -7.02846165095275826516e-09,
                ivln2 = 1.44269504088896338700e+00, ivln2_h = 1.44269502162933349609e+00, ivln2_l = 1.92596299112661746887e-08;
            double z, ax, z_h, z_l, p_h, p_l;
            double y1, t1, t2, r, s, t, u, v, w;
            int i, j, k, yisint, n;
            int hx, hy, ix, iy;
            uint lx, ly;

            hx = Hi(x);
            lx = Lo(x);
            hy = Hi(y);
            ly = Lo(y);
            ix = hx & 0x7fffffff;
            iy = hy & 0x7fffffff;

            // y == zero: x ** 0 = 1
            if ((iy | (int)ly) == 0) return one;

            // +-NaN return x + y
            if (ix > 0x7ff00000 || (ix == 0x7ff00000 && lx != 0) || iy > 0x7ff00000 || (iy == 0x7ff00000 && ly != 0)) return x + y;

            // determine if y is an odd int when x < 0: yisint = 0 not an integer, 1 an odd int, 2 an even int
            yisint = 0;
            if (hx < 0)
            {
                if (iy >= 0x43400000)
                {
                    yisint = 2; // even integer y
                }
                else if (iy >= 0x3ff00000)
                {
                    k = (iy >> 20) - 0x3ff; // exponent
                    if (k > 20)
                    {
                        j = (int)(ly >> (52 - k));
                        if ((j << (52 - k)) == (int)ly) yisint = 2 - (j & 1);
                    }
                    else if (ly == 0)
                    {
                        j = iy >> (20 - k);
                        if ((j << (20 - k)) == iy) yisint = 2 - (j & 1);
                    }
                }
            }

            // special value of y
            if (ly == 0)
            {
                if (iy == 0x7ff00000) // y is +-inf
                {
                    if (((ix - 0x3ff00000) | (int)lx) == 0) return y - y; // inf ** +-1 is NaN
                    if (ix >= 0x3ff00000) return hy >= 0 ? y : zero; // (|x| > 1) ** +-inf = inf, 0
                    return hy < 0 ? -y : zero; // (|x| < 1) ** -,+inf = inf, 0
                }
                if (iy == 0x3ff00000) // y is +-1
                {
                    if (hy < 0) return one / x;
                    return x;
                }
                if (hy == 0x40000000) return x * x; // y is 2
                if (hy == 0x3fe00000) // y is 0.5
                {
                    if (hx >= 0) return JsMath.Sqrt(x); // x >= +0
                }
            }

            ax = Math.Abs(x);
            // special value of x
            if (lx == 0)
            {
                if (ix == 0x7ff00000 || ix == 0 || ix == 0x3ff00000)
                {
                    z = ax; // x is +-0, +-inf, +-1
                    if (hy < 0) z = one / z; // z = (1 / |x|)
                    if (hx < 0)
                    {
                        if (((ix - 0x3ff00000) | yisint) == 0) z = double.NaN; // (-1) ** non-int is NaN
                        else if (yisint == 1) z = -z; // (x < 0) ** odd = -(|x| ** odd)
                    }
                    return z;
                }
            }

            n = (hx >> 31) + 1;

            // (x < 0) ** (non-int) is NaN
            if ((n | yisint) == 0) return double.NaN;

            s = one; // s (sign of result -ve ** odd) = -1 else = 1
            if ((n | (yisint - 1)) == 0) s = -one; // (-ve) ** (odd int)

            // |y| is huge
            if (iy > 0x41e00000) // |y| > 2^31
            {
                if (iy > 0x43f00000) // |y| > 2^64, must o/uflow
                {
                    if (ix <= 0x3fefffff) return hy < 0 ? huge * huge : tiny * tiny;
                    if (ix >= 0x3ff00000) return hy > 0 ? huge * huge : tiny * tiny;
                }
                // over/underflow if x is not close to one
                if (ix < 0x3fefffff) return hy < 0 ? s * huge * huge : s * tiny * tiny;
                if (ix > 0x3ff00000) return hy > 0 ? s * huge * huge : s * tiny * tiny;
                // now |1 - x| is tiny <= 2^-20, suffice to compute log(x) by x - x^2/2 + x^3/3 - x^4/4
                t = ax - one; // t has 20 trailing zeros
                w = (t * t) * (0.5 - t * (0.3333333333333333333333 - t * 0.25));
                u = ivln2_h * t; // ivln2_h has 21 sig. bits
                v = t * ivln2_l - w * ivln2;
                t1 = u + v;
                t1 = WithLo(t1, 0);
                t2 = v - (t1 - u);
            }
            else
            {
                double ss, s2, s_h, s_l, t_h, t_l, bp, dp_h, dp_l;
                n = 0;
                // take care subnormal number
                if (ix < 0x00100000)
                {
                    ax *= two53;
                    n -= 53;
                    ix = Hi(ax);
                }
                n += (ix >> 20) - 0x3ff;
                j = ix & 0x000fffff;
                // determine interval
                ix = j | 0x3ff00000; // normalize ix
                if (j <= 0x3988E) k = 0; // |x| < sqrt(3/2)
                else if (j < 0xBB67A) k = 1; // |x| < sqrt(3)
                else
                {
                    k = 0;
                    n += 1;
                    ix -= 0x00100000;
                }
                ax = WithHi(ax, ix);
                // bp[k], dp_h[k], dp_l[k]
                bp = k == 0 ? 1.0 : 1.5;
                dp_h = k == 0 ? 0.0 : 5.84962487220764160156e-01;
                dp_l = k == 0 ? 0.0 : 1.35003920212974897128e-08;

                // compute ss = s_h + s_l = (x - 1) / (x + 1) or (x - 1.5) / (x + 1.5)
                u = ax - bp;
                v = one / (ax + bp);
                ss = u * v;
                s_h = ss;
                s_h = WithLo(s_h, 0);
                // t_h = ax + bp[k] High
                t_h = zero;
                t_h = WithHi(t_h, ((ix >> 1) | 0x20000000) + 0x00080000 + (k << 18));
                t_l = ax - (t_h - bp);
                s_l = v * ((u - s_h * t_h) - s_h * t_l);
                // compute log(ax)
                s2 = ss * ss;
                r = s2 * s2 * (L1 + s2 * (L2 + s2 * (L3 + s2 * (L4 + s2 * (L5 + s2 * L6)))));
                r += s_l * (s_h + ss);
                s2 = s_h * s_h;
                t_h = 3.0 + s2 + r;
                t_h = WithLo(t_h, 0);
                t_l = r - ((t_h - 3.0) - s2);
                // u + v = ss * (1 + ...)
                u = s_h * t_h;
                v = s_l * t_h + t_l * ss;
                // 2 / (3 log2) * (ss + ...)
                p_h = u + v;
                p_h = WithLo(p_h, 0);
                p_l = v - (p_h - u);
                z_h = cp_h * p_h; // cp_h + cp_l = 2 / (3 * log2)
                z_l = cp_l * p_h + p_l * cp + dp_l;
                // log2(ax) = (ss + ..) * 2 / (3 * log2) = n + dp_h + z_h + z_l
                t = n;
                t1 = ((z_h + z_l) + dp_h) + t;
                t1 = WithLo(t1, 0);
                t2 = z_l - (((t1 - t) - dp_h) - z_h);
            }

            // split up y into y1 + y2 and compute (y1 + y2) * (t1 + t2)
            y1 = y;
            y1 = WithLo(y1, 0);
            p_l = (y - y1) * t1 + y * t2;
            p_h = y1 * t1;
            z = p_l + p_h;
            j = Hi(z);
            i = (int)Lo(z);
            if (j >= 0x40900000) // z >= 1024
            {
                if (((j - 0x40900000) | i) != 0) return s * huge * huge; // if z > 1024: overflow
                if (p_l + ovt > z - p_h) return s * huge * huge; // overflow
            }
            else if ((j & 0x7fffffff) >= 0x4090cc00) // z <= -1075
            {
                if ((unchecked(j - (int)0xc090cc00) | i) != 0) return s * tiny * tiny; // z < -1075: underflow
                if (p_l <= z - p_h) return s * tiny * tiny; // underflow
            }
            // compute 2 ** (p_h + p_l)
            i = j & 0x7fffffff;
            k = (i >> 20) - 0x3ff;
            n = 0;
            if (i > 0x3fe00000) // if |z| > 0.5, set n = [z + 0.5]
            {
                n = j + (0x00100000 >> (k + 1));
                k = ((n & 0x7fffffff) >> 20) - 0x3ff; // new k for n
                t = zero;
                t = WithHi(t, n & ~(0x000fffff >> k));
                n = ((n & 0x000fffff) | 0x00100000) >> (20 - k);
                if (j < 0) n = -n;
                p_h -= t;
            }
            t = p_l + p_h;
            t = WithLo(t, 0);
            u = t * lg2_h;
            v = (p_l - (t - p_h)) * lg2 + t * lg2_l;
            z = u + v;
            w = v - (z - u);
            t = z * z;
            t1 = z - t * (P1 + t * (P2 + t * (P3 + t * (P4 + t * P5))));
            r = (z * t1) / ((t1 - two) - (w + z * w));
            z = one - (r - z);
            j = Hi(z);
            j += (int)((uint)n << 20);
            if ((j >> 20) <= 0) z = Scalbn(z, n); // subnormal output
            else z = WithHi(z, Hi(z) + (int)((uint)n << 20));
            return s * z;
        }
    }
}
