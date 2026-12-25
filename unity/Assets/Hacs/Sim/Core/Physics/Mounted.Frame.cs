// A horse's own frame as it stands, its sines and cosines taken once (allocation lane): HorsePoint's arithmetic, term for term, for the thirty points a pose asks of
// it at one yaw, roll, pitch and lean, each written where it is wanted.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Mounted
    {
        internal struct HorseFrame
        {
            private bool _rolls, _pitches, _banks;
            private double _pivot, _rollCos, _rollSin, _sinks, _pitchCos, _pitchSin, _bankCos, _bankSin, _f0, _f2, _l0, _l2, _atX, _atZ, _bob, _lift, _sunk;

            public static HorseFrame Of(Horse horse)
            {
                var m = new HorseFrame { _pivot = 0.76 * horse.Withers };
                double roll = horse.Roll + horse.Rock;
                if (Truthy(roll))
                {
                    m._rolls = true;
                    m._rollCos = JsMath.Cos(roll);
                    m._rollSin = JsMath.Sin(roll);
                    // (Fallen, it comes down only as it turns over: HorsePoint.)
                    m._sinks = horse.Fall > 0 ? (m._pivot - 0.21 * horse.Withers) * (1 - JsMath.Cos(horse.Roll)) : 0;
                }
                if (Truthy(horse.Pitch))
                {
                    m._pitches = true;
                    m._pitchCos = JsMath.Cos(horse.Pitch);
                    m._pitchSin = JsMath.Sin(horse.Pitch);
                }
                if (Truthy(horse.Bank))
                {
                    m._banks = true;
                    m._bankCos = JsMath.Cos(horse.Bank.Value);
                    m._bankSin = JsMath.Sin(horse.Bank.Value);
                }
                Ways(horse.Yaw, out m._f0, out m._f2, out m._l0, out m._l2);
                m._atX = horse.At[0];
                m._atZ = horse.At[1];
                m._bob = horse.Bob;
                m._lift = HorseLift(horse) ?? 0;
                m._sunk = horse.Sunk ?? 0;
                return m;
            }

            /// <summary>HorsePoint of (x, y, z), written in <paramref name="into"/>.</summary>
            public readonly double[] Point(double x, double y, double z, double[] into)
            {
                if (_rolls)
                {
                    double dy = y - _pivot;
                    y = _pivot + dy * _rollCos - z * _rollSin - _sinks;
                    z = dy * _rollSin + z * _rollCos;
                }
                if (_pitches)
                {
                    double dy = y - _pivot;
                    double nx = x * _pitchCos - dy * _pitchSin;
                    double ny = _pivot + x * _pitchSin + dy * _pitchCos;
                    x = nx;
                    y = ny;
                }
                if (_banks)
                {
                    double ny = y * _bankCos - z * _bankSin;
                    double nz = y * _bankSin + z * _bankCos;
                    y = ny;
                    z = nz;
                }
                into[0] = _atX + _f0 * x + _l0 * z;
                into[1] = y + _bob + _lift - _sunk;
                into[2] = _atZ + _f2 * x + _l2 * z;
                return into;
            }
        }

        /// <summary>ForwardOf and LeftOf in numbers (each one's y is 0): Yaw.Rotate of (1, 0, 0) and of (0, 0, 1), term for term.</summary>
        internal static void Ways(double yaw, out double f0, out double f2, out double l0, out double l2)
        {
            double cos = JsMath.Cos(yaw), sin = JsMath.Sin(yaw), one = 1, none = 0;
            f0 = one * cos + none * sin;
            f2 = -one * sin + none * cos;
            l0 = none * cos + one * sin;
            l2 = -none * sin + one * cos;
        }
    }
}
