// hrpl.mjs Writer (slice LS1's encoder; B2 ports it): a little-endian writer as Node's Buffer and a DataView write, with the same range errors.
// A value is checked against its type's range as the source checks it (a NaN passes the check, as `v > max || v < min` lets it, and is
// written as the DataView writes it: 0); a fraction in range is cut toward zero (ToUint8, ToInt16 ...).
using System;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Frames
{
    /// <summary>hrpl.mjs Writer: u8 i8 u16 i16 u32 i32 f32 f64, bytes, latin1 and str (u8 length, UTF-8 cut at 255 bytes).</summary>
    public sealed class HrplWriter
    {
        private byte[] _array;

        public HrplWriter(int size = 1 << 16) { _array = new byte[size < 1 ? 1 : size]; }

        /// <summary>Bytes written.</summary>
        public int At { get; private set; }

        private void Room(int bytes)
        {
            if (At + bytes <= _array.Length) return;
            int doubled = _array.Length * 2;
            var next = new byte[doubled > At + bytes ? doubled : At + bytes];
            Buffer.BlockCopy(_array, 0, next, 0, At);
            _array = next;
        }

        private static void InRange(double value, double min, double max, string name)
        {
            if (value > max || value < min) throw new ArgumentOutOfRangeException(name, "hrpl: " + name + " " + value + " is out of range (" + min + " to " + max + ")");
        }

        /// <summary>A DataView's integer conversion of a value already in range: NaN 0, else cut toward zero.</summary>
        private static long Whole(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0 : (long)Math.Truncate(value);

        public void U8(double v) { InRange(v, 0, 0xff, "u8"); Room(1); _array[At++] = (byte)Whole(v); }

        public void I8(double v) { InRange(v, -0x80, 0x7f, "i8"); Room(1); _array[At++] = unchecked((byte)(sbyte)Whole(v)); }

        public void U16(double v) { InRange(v, 0, 0xffff, "u16"); Room(2); Put16(unchecked((ushort)Whole(v))); }

        public void I16(double v) { InRange(v, -0x8000, 0x7fff, "i16"); Room(2); Put16(unchecked((ushort)(short)Whole(v))); }

        /// <summary>`v >>> 0`: ToUint32, any number.</summary>
        public void U32(double v) { Room(4); Put32(Js.ToUint32(v)); }

        public void I32(double v) { InRange(v, -0x80000000L, 0x7fffffff, "i32"); Room(4); Put32(unchecked((uint)(int)Whole(v))); }

        /// <summary>setFloat32: rounded to the nearest float (JsMath.Fround, the one sanctioned narrowing); a NaN is V8's one NaN, 0x7fc00000
        /// (.NET's double.NaN has the sign bit set).</summary>
        public void F32(double v) { Room(4); Put32(double.IsNaN(v) ? 0x7fc00000u : BitConverter.ToUInt32(BitConverter.GetBytes(JsMath.Fround(v)), 0)); }

        /// <summary>setFloat64: the double's bits; a NaN is V8's one NaN, 0x7ff8000000000000 (.NET's double.NaN is 0xfff8...).</summary>
        public void F64(double v)
        {
            Room(8);
            ulong bits = double.IsNaN(v) ? 0x7ff8000000000000UL : unchecked((ulong)BitConverter.DoubleToInt64Bits(v));
            for (int i = 0; i < 8; i++) _array[At++] = (byte)(bits >> (8 * i));
        }

        public void Bytes(byte[] bytes) => Bytes(bytes, 0, bytes.Length);

        public void Bytes(byte[] bytes, int from, int count)
        {
            Room(count);
            Buffer.BlockCopy(bytes, from, _array, At, count);
            At += count;
        }

        /// <summary>The bytes <paramref name="other"/> has written, copied in as <c>Bytes(other.Done())</c> does, without the copy between.</summary>
        public void Bytes(HrplWriter other)
        {
            Room(other.At);
            Buffer.BlockCopy(other._array, 0, _array, At, other.At);
            At += other.At;
        }

        /// <summary>Characters 0-255 as single bytes (the magic words).</summary>
        public void Latin1(string s)
        {
            Room(s.Length);
            for (int i = 0; i < s.Length; i++) _array[At++] = (byte)(s[i] & 0xff);
        }

        /// <summary>str: u8 length, UTF-8 (cut at 255 bytes; null written as '').</summary>
        public void Str(string s)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(s ?? "");
            int length = bytes.Length < 255 ? bytes.Length : 255;
            U8(length);
            Bytes(bytes, 0, length);
        }

        /// <summary>The bytes written, copied.</summary>
        public byte[] Done()
        {
            var done = new byte[At];
            Buffer.BlockCopy(_array, 0, done, 0, At);
            return done;
        }

        /// <summary>The bytes written, copied into the first <see cref="At"/> places of <paramref name="into"/>.</summary>
        public void DoneInto(byte[] into) => Buffer.BlockCopy(_array, 0, into, 0, At);

        public HrplWriter Reset() { At = 0; return this; }

        private void Put16(ushort v)
        {
            _array[At++] = (byte)v;
            _array[At++] = (byte)(v >> 8);
        }

        private void Put32(uint v)
        {
            for (int i = 0; i < 4; i++) _array[At++] = (byte)(v >> (8 * i));
        }
    }
}
