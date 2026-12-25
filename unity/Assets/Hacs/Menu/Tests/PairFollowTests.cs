using System;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>The replay camera that goes with both men: it looks across them, turns slowly, and keeps its side.</summary>
    public class PairFollowTests
    {
        private const double Step = 1 / 60.0;

        private static PairFollow Of(double seconds, Func<double, (double Rx, double Rz, double Bx, double Bz)> at)
        {
            int n = (int)(seconds / Step) + 1;
            double[] rx = new double[n], rz = new double[n], bx = new double[n], bz = new double[n];
            for (int i = 0; i < n; i++) (rx[i], rz[i], bx[i], bz[i]) = at(i * Step);
            return new PairFollow(rx, rz, bx, bz, Step);
        }

        private static double Way(PairFollow f, double t) { f.At(t, out _, out _, out double way, out _); return way; }

        [Test]
        public void ItBeginsAheadFromRedToBlue_InTheMiddle()
        {
            PairFollow f = Of(5, t => (-35, 0, -31, 0));
            f.At(2, out double x, out double z, out double way, out double apart);
            Assert.That((x, z, apart), Is.EqualTo((-33.0, 0.0, 4.0)).Using<double>((a, b) => Math.Abs(a - b) < 1e-6 ? 0 : 1));
            Assert.That(way, Is.Zero.Within(1e-6));
        }

        [Test]
        public void TwoWhoChangePlaces_DoNotTakeItRound()
        {
            // (through each other in half a second, a little to one side)
            PairFollow f = Of(12, t => { double u = Math.Max(-1, Math.Min(1, (t - 6) * 4)); return (2 * u, 0.2, -2 * u, -0.2); });
            double from = Way(f, 0);
            for (double t = 0; t <= 12; t += 0.1) Assert.That(Math.Abs(Way(f, t) - from), Is.LessThan(Math.PI / 4), "at " + t);
        }

        [Test]
        public void ALineThatTurns_IsFollowedSlowly_AndReached()
        {
            PairFollow f = Of(20, t => { double a = t < 5 ? 0 : Math.PI / 3; return (-2 * Math.Cos(a), -2 * Math.Sin(a), 2 * Math.Cos(a), 2 * Math.Sin(a)); });
            Assert.That(Way(f, 19), Is.EqualTo(Math.PI / 3).Within(0.02));
            for (double t = 0; t < 19.9; t += Step) Assert.That(Math.Abs(Way(f, t + Step) - Way(f, t)) / Step, Is.LessThan(PairFollow.TurnMost * 1.05));
        }

        [Test]
        public void TheirSteps_DoNotShakeIt()
        {
            PairFollow f = Of(10, t => (-2 + 0.1 * Math.Sin(t * 12), 0, 2 + 0.1 * Math.Sin(t * 12), 0.1 * Math.Cos(t * 12)));
            f.At(5, out double x, out _, out _, out _);
            for (double t = 4; t < 6; t += Step) { f.At(t, out double at, out _, out _, out _); Assert.That(at, Is.EqualTo(x).Within(0.004)); }
        }

        [Test]
        public void FartherApart_ItStandsFartherBack()
        {
            Assert.That(PairFollow.Back(3.2), Is.EqualTo(1).Within(1e-9));
            Assert.That(PairFollow.Back(8), Is.EqualTo(2).Within(1e-9));
        }
    }
}
