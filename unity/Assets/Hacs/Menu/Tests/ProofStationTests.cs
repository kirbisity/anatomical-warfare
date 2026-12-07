using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hacs.Menu.Tests
{
    /// <summary>
    /// Slice P1b: a large battle's proof hands the sim its camera's view, so the stations the player stands at (Duels.cs) must be the ones the headless anchor
    /// is made with (Tools~/live/battles.mjs BATTLES proof), number for number.
    /// </summary>
    public sealed class ProofStationTests
    {
        [Test]
        public void EveryBattlesStationsAreTheSidecarsOwn()
        {
            // (found from the menu's data folder, as the suite's other files are: the suite runs under dotnet too, with no Unity)
            string text = File.ReadAllText(Path.Combine(TestData.Directory, "..", "..", "..", "..", "Tools~", "live", "battles.mjs"));
            int battles = 0;
            foreach (Duel duel in Duels.All)
            {
                if (!duel.Battle || !duel.Live) continue;
                battles++;
                int at = text.IndexOf("'" + duel.Fight + "':", System.StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), duel.Fight + " is not in battles.mjs");
                int next = text.IndexOf("\n  '", at + 1, System.StringComparison.Ordinal);
                string block = text.Substring(at, (next < 0 ? text.IndexOf("\n};", at, System.StringComparison.Ordinal) : next) - at);
                Assert.That(block, Does.Contain("seed: " + duel.Seed), duel.Fight + ": the seed");
                Assert.That(block, Does.Contain("step: " + duel.ProofStep), duel.Fight + ": the proof's step");
                MatchCollection found = Regex.Matches(block, @"\{ from: (\S+), eye: \[(\S+), (\S+), (\S+)\], at: \[(\S+), (\S+), (\S+)\], half: (\S+) \}");
                Assert.That(found.Count, Is.EqualTo(duel.ProofStations.Length), duel.Fight + ": the stations' count");
                for (int i = 0; i < found.Count; i++)
                {
                    ProofStation s = duel.ProofStations[i];
                    double N(int group) => JsNumber.Parse(found[i].Groups[group].Value);
                    Assert.That(new[] { s.From, s.Eye[0], s.Eye[1], s.Eye[2], s.At[0], s.At[1], s.At[2], s.Half }, Is.EqualTo(new[] { N(1), N(2), N(3), N(4), N(5), N(6), N(7), N(8) }), duel.Fight + ": station " + i);
                    // (the picture's lens is the view's: the half-width on the floor at 16:9)
                    Assert.That(System.Math.Atan(System.Math.Tan(s.Fov / 2 * System.Math.PI / 180) * 16 / 9), Is.EqualTo(s.Half).Within(5e-4), duel.Fight + ": station " + i + "'s lens");
                }
            }
            Assert.That(battles, Is.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void TheWatchFieldReadsBackTheSameNumbers()
        {
            Assert.That(new ProofStation { Eye = new double[] { -33, 9, 24 }, At = new double[] { -33, 1, 0 }, Half = 0.5743 }.WatchJson(), Is.EqualTo("\"watch\":{\"eye\":[-33,24],\"at\":[-33,0],\"half\":0.5743}"));
            Assert.That(ProofStation.For(Duels.Find("battle-pyongyang-walls").ProofStations, 1199).From, Is.EqualTo(0));
            Assert.That(ProofStation.For(Duels.Find("battle-pyongyang-walls").ProofStations, 1200).From, Is.EqualTo(1200));
        }
    }
}
