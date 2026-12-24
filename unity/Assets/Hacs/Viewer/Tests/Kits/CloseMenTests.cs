using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>Which of a crowd's men are drawn in full (<see cref="CloseMen"/>). No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class CloseMenTests
    {
        private static void Frame(CloseMen men, double[] px)
        {
            men.Begin();
            for (int i = 0; i < px.Length; i++) men.Add(i, px[i]);
        }

        private static double[] Rising(int n, double from, double step)
        {
            var px = new double[n];
            for (int i = 0; i < n; i++) px[i] = from + i * step;
            return px;
        }

        [Test]
        public void TheTallestAreCloseWhateverTheirNumber()
        {
            var men = new CloseMen();
            Frame(men, Rising(500, 20, 1));
            Assert.That(men.Count, Is.EqualTo(CloseMen.UsualMost));
            for (int i = 0; i < 500; i++) Assert.That(men.Has(i), Is.EqualTo(i >= 500 - CloseMen.UsualMost), "man " + i);
            Frame(men, Rising(500, 0.1, 0.1));
            Assert.That(men.Count, Is.Zero, "a crowd far off");
        }

        [Test]
        public void TwoMenOfAHeightDoNotTakeTurns()
        {
            var men = new CloseMen { Most = 1 };
            Frame(men, new double[] { 300, 290 });
            Assert.That(men.Has(0));
            for (int k = 0; k < 20; k++)
            {
                Frame(men, k % 2 == 0 ? new double[] { 300, 310 } : new double[] { 310, 300 });
                Assert.That(men.Has(0) && !men.Has(1), "frame " + k);
            }
            Frame(men, new double[] { 300, 400 });
            Assert.That(men.Has(1) && !men.Has(0));
        }

        [Test]
        public void AManByTheLineStaysTillHeIsWellUnderIt()
        {
            var men = new CloseMen();
            foreach ((double px, bool close) in new[] { (169.0, false), (171, true), (160, true), (146, true), (143, false), (160, false) })
            {
                Frame(men, new[] { px });
                Assert.That(men.Has(0), Is.EqualTo(close), px + " px");
            }
        }

        [Test]
        public void TheManPlayedIsCloseHoweverSmall()
        {
            var men = new CloseMen();
            double[] px = Rising(100, 300, 2);
            px[0] = CloseMen.Always;
            Frame(men, px);
            Assert.That(men.Has(0));
            Assert.That(men.Count, Is.EqualTo(CloseMen.UsualMost));
        }

        [Test]
        public void NoneWithTheSwitchOff()
        {
            var men = new CloseMen { Most = 0 };
            Frame(men, new[] { 500, CloseMen.Always });
            Assert.That(men.Count, Is.Zero);
        }

        [Test]
        public void ABodyFadesInAndOutAndACutIsAtOnce()
        {
            float share = 0;
            int frames = 0;
            for (; share < 1; frames++) share = CloseMen.Faded(share, true, false, 1 / 60.0);
            Assert.That(frames, Is.EqualTo(12).Within(1));
            Assert.That(CloseMen.Faded(1, false, false, 0.05), Is.EqualTo(0.75f).Within(1e-5));
            Assert.That(CloseMen.Faded(0, true, true, 0), Is.EqualTo(1f));
            Assert.That(CloseMen.Faded(1, false, true, 0), Is.EqualTo(0f));
        }
    }
}
