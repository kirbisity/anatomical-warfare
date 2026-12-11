// SRC-1: the legion floater in C#. After each step from --trace-from to --trace-to, the man --trace-man (default 9): his detail
// (full, coarse, proxy), his jump (phase, seconds), his hips' height and his hips' speed. Used through Program.cs `record --trace-man`.
using System;
using System.Globalization;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Battles
{
    internal sealed class Src1Trace
    {
        private readonly int _man, _from, _to, _every;
        private int _step;

        public Src1Trace(int man, int from, int to, int every) { _man = man; _from = from; _to = to; _every = every; }

        public void After(World world)
        {
            _step++;
            if (_step < _from || _step > _to || (_step - _from) % _every != 0) return;
            Fighter f = world.Fighters[_man];
            double y = f.X[P.Pelvis * 3 + 1];
            Console.WriteLine("src1 step " + _step + " detail " + (f.Detail ?? "-") + " state " + f.State + " jump " + (f.Jump == null ? "-" : f.Jump.Phase + " t=" + f.Jump.T.ToString("0.000", CultureInfo.InvariantCulture))
                + " pelvisY " + y.ToString("0.000", CultureInfo.InvariantCulture) + " vy " + f.V[P.Pelvis * 3 + 1].ToString("0.00", CultureInfo.InvariantCulture));
        }
    }
}
