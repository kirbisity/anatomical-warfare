using System;

namespace Hacs.Sim.Foundation
{
    /// <summary>
    /// The shortest round-trip digits of a double (what Js.NumberToString writes), by exact arithmetic on 32-bit limbs, without System.Numerics.BigInteger:
    /// Unity's Mono has a slow, allocating BigInteger, and the frame's sound packet writes thousands of numbers a step.
    ///
    /// It gives exactly the digits Js.ShortestDigits gives (that code stays as the reference and as the fallback for the values this does not take),
    /// by the same search: the exact decimal value of the double is `all` x 10^e2 (m x 2^e2 = m x 5^k x 10^-k, k = -e2); a p-digit string is the first p
    /// digits (`down`) or that plus one in the last place (`up`); it reads back as the double iff it lies in the double's rounding interval. In units of
    /// 10^e2 the exact value is A = m x 5^k and the interval's half-width is 5^k / 2 (the lower half is 5^k / 4 for the lowest double of a binade), so with
    /// r = the dropped digits of A (down = A - r, up = A - r + 10^t): down reads back iff r &lt;= floor(5^k / 2) and up iff 10^t - r &lt;= floor(5^k / 2).
    /// 5^k is odd, so no candidate lies on a boundary, and ParseNumber's ties-to-even never decides. Those comparisons are made on decimal digits.
    /// Taken: values below 2^53 with a fraction part, down to exponent2 -190 (that is, magnitudes from about 1e-40 to 2^53); anything else returns false.
    /// </summary>
    internal static class ShortestDouble
    {
        private const int Limbs = 17;       // 544 bits: 2^53 x 5^190 is below 2^495
        private const int MaxDigits = 168;  // digits of 544 bits, rounded up to a multiple of 9

        /// <summary>The digits (trailing zeros dropped) of the shortest round-trip form of positive finite `abs`, and the decimal point's place (value = 0.digits x 10^point).</summary>
        public static bool TryDigits(double abs, Span<char> digits, out int count, out int point)
        {
            count = 0; point = 0;
            long bits = BitConverter.DoubleToInt64Bits(abs);
            int biased = (int)((bits >> 52) & 0x7ff);
            ulong m = (ulong)bits & 0xfffffffffffffUL;
            if (biased == 0) biased = 1; else m |= 1UL << 52;
            int e2 = biased - 1075;
            if (e2 >= 0 || e2 < -190) return false;
            bool bottom = m == (1UL << 52) && biased > 1;
            int k = -e2;

            Span<uint> five = stackalloc uint[Limbs];
            five.Clear();
            five[0] = 1;
            int fiveN = 1;
            for (int left = k; left > 0;)
            {
                int step = left >= 13 ? 13 : left;
                left -= step;
                uint factor = 1;
                for (int i = 0; i < step; i++) factor *= 5;
                ulong carry = 0;
                for (int i = 0; i < fiveN; i++) { ulong t = (ulong)five[i] * factor + carry; five[i] = (uint)t; carry = t >> 32; }
                if (carry != 0) five[fiveN++] = (uint)carry;
            }

            // A = 5^k x m
            Span<uint> a = stackalloc uint[Limbs];
            a.Clear();
            {
                uint lo = (uint)m, hi = (uint)(m >> 32);
                ulong carry = 0;
                for (int i = 0; i < fiveN; i++) { ulong t = (ulong)five[i] * lo + carry; a[i] = (uint)t; carry = t >> 32; }
                a[fiveN] = (uint)carry;
                carry = 0;
                for (int i = 0; i < fiveN; i++) { ulong t = (ulong)five[i] * hi + a[i + 1] + carry; a[i + 1] = (uint)t; carry = t >> 32; }
                for (int j = fiveN + 1; carry != 0; j++) { ulong t = a[j] + carry; a[j] = (uint)t; carry = t >> 32; }
            }

            Span<byte> allBuffer = stackalloc byte[MaxDigits];
            int allStart = Decimal(a, allBuffer);
            Span<byte> all = allBuffer.Slice(allStart);
            int n = all.Length;

            // floor(5^k / 2) and (at the bottom of a binade) floor(5^k / 4), as decimal digits
            Span<uint> shifted = stackalloc uint[Limbs];
            Span<byte> halfBuffer = stackalloc byte[MaxDigits];
            Span<byte> quarterBuffer = stackalloc byte[MaxDigits];
            ShiftRight(five, shifted, 1);
            Span<byte> half = halfBuffer.Slice(Decimal(shifted, halfBuffer));
            Span<byte> lowLimit = half;
            if (bottom)
            {
                ShiftRight(five, shifted, 2);
                lowLimit = quarterBuffer.Slice(Decimal(shifted, quarterBuffer));
            }

            Span<byte> complement = stackalloc byte[MaxDigits];

            int exactPoint = n - k;
            int low = 1, high = 17, bestP = 0, bestKind = 0;
            while (low <= high)
            {
                int p = (low + high) / 2;
                int kind = Candidate(all, p, half, lowLimit, complement);
                if (kind != 0) { bestP = p; bestKind = kind; high = p - 1; }
                else low = p + 1;
            }
            if (bestKind == 0) return false;

            // the chosen candidate's digits
            int length;
            point = exactPoint;
            if (bestKind == KindAll) { length = n; for (int i = 0; i < n; i++) digits[i] = (char)('0' + all[i]); }
            else
            {
                length = bestP;
                for (int i = 0; i < length; i++) digits[i] = (char)('0' + all[i]);
                if (bestKind == KindUp)
                {
                    int i = length - 1;
                    while (i >= 0 && digits[i] == '9') { digits[i] = '0'; i--; }
                    if (i >= 0) digits[i]++;
                    else { digits[0] = '1'; point = exactPoint + 1; } // all nines: 10^p, as p digits "1000.." one place up
                }
            }
            while (length > 1 && digits[length - 1] == '0') length--;
            count = length;
            return true;
        }

        private const int KindDown = 1, KindUp = 2, KindAll = 3;

        /// <summary>Js.RoundTripCandidate: 0 none, else which of the p-digit strings (or the exact digits, when no more than p).</summary>
        private static int Candidate(Span<byte> all, int p, Span<byte> half, Span<byte> lowLimit, Span<byte> scratch)
        {
            int n = all.Length;
            if (n <= p) return KindAll;
            bool exactDown = true;
            for (int i = p; i < n; i++) if (all[i] != 0) { exactDown = false; break; }
            bool downOk = TailAtMost(all, p, lowLimit);
            if (exactDown) return downOk ? KindDown : 0;
            // up reads back iff 10^t - r <= floor(5^k / 2), the ten's complement of the dropped digits
            int t = n - p;
            int last = n - 1;
            while (all[last] == 0) last--;
            for (int i = p; i < n; i++) scratch[i - p] = (byte)(i < last ? 9 - all[i] : i == last ? 10 - all[i] : 0);
            bool upOk = AtMost(scratch.Slice(0, t), half);
            if (downOk && upOk)
            {
                // the closer; the rest against 0.5: ties go to the even last digit
                int compare = 0;
                for (int i = p; i < n && compare == 0; i++) compare = all[i].CompareTo(i == p ? (byte)5 : (byte)0);
                bool takeUp = compare > 0 || (compare == 0 && all[p - 1] % 2 == 1);
                return takeUp ? KindUp : KindDown;
            }
            if (upOk) return KindUp;
            return downOk ? KindDown : 0;
        }

        /// <summary>The digits from `from` to the end, as a number, are at most `limit` (digits, no leading zero).</summary>
        private static bool TailAtMost(Span<byte> digits, int from, Span<byte> limit) => AtMost(digits.Slice(from), limit);

        private static bool AtMost(Span<byte> value, Span<byte> limit)
        {
            int start = 0;
            while (start < value.Length && value[start] == 0) start++;
            int length = value.Length - start;
            if (length != limit.Length) return length < limit.Length;
            for (int i = 0; i < length; i++)
            {
                if (value[start + i] != limit[i]) return value[start + i] < limit[i];
            }
            return true;
        }

        private static void ShiftRight(Span<uint> from, Span<uint> to, int bits)
        {
            for (int i = 0; i < Limbs; i++)
            {
                uint next = i + 1 < Limbs ? from[i + 1] : 0;
                to[i] = (from[i] >> bits) | (next << (32 - bits));
            }
        }

        /// <summary>The decimal digits (0-9 each, no leading zero) of the limbs' number, written at the end of `digits`; returns where they start.</summary>
        private static int Decimal(Span<uint> limbs, Span<byte> digits)
        {
            Span<uint> work = stackalloc uint[Limbs];
            limbs.CopyTo(work);
            int n = Limbs;
            while (n > 0 && work[n - 1] == 0) n--;
            int at = digits.Length;
            while (n > 0)
            {
                ulong rest = 0;
                for (int i = n - 1; i >= 0; i--)
                {
                    ulong current = (rest << 32) | work[i];
                    work[i] = (uint)(current / 1000000000UL);
                    rest = current - (ulong)work[i] * 1000000000UL;
                }
                while (n > 0 && work[n - 1] == 0) n--;
                uint group = (uint)rest;
                for (int d = 0; d < 9; d++) { digits[--at] = (byte)(group % 10); group /= 10; }
            }
            while (at < digits.Length - 1 && digits[at] == 0) at++;
            return at;
        }
    }
}
