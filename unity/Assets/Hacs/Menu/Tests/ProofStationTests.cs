using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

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
            string text = File.ReadAllText(Path.Combine(Application.dataPath, "..", "Tools~", "live", "battles.mjs"));
            int battles = 0;
            foreach (Duel duel in Duels.All)
            {
                if (!duel.Battle || !duel.Live) continue;
                battles++;
                int at = text.IndexOf("'" + duel.Fight + "':", System.StringComparison.Ordinal);
                Assert.GreaterOrEqual(at, 0, duel.Fight + " is not in battles.mjs");
                int next = text.IndexOf("\n  '", at + 1, System.StringComparison.Ordinal);
                string block = text.Substring(at, (next < 0 ? text.IndexOf("\n};", at, System.StringComparison.Ordinal) : next) - at);
                Assert.That(block, Does.Contain("seed: " + duel.Seed), duel.Fight + ": the seed");
                Assert.That(block, Does.Contain("step: " + duel.ProofStep), duel.Fight + ": the proof's step");
                MatchCollection found = Regex.Matches(block, @"\{ from: (\S+), eye: \[(\S+), (\S+), (\S+)\], at: \[(\S+), (\S+), (\S+)\], half: (\S+) \}");
                Assert.AreEqual(duel.ProofStations.Length, found.Count, duel.Fight + ": the stations' count");
                for (int i = 0; i < found.Count; i++)
                {
                    ProofStation s = duel.ProofStations[i];
                    double N(int group) => JsNumber.Parse(found[i].Groups[group].Value);
                    Assert.AreEqual(new[] { N(1), N(2), N(3), N(4), N(5), N(6), N(7), N(8) }, new[] { s.From, s.Eye[0], s.Eye[1], s.Eye[2], s.At[0], s.At[1], s.At[2], s.Half }, duel.Fight + ": station " + i);
                    // (the picture's lens is the view's: the half-width on the floor at 16:9)
                    Assert.AreEqual(s.Half, System.Math.Atan(System.Math.Tan(s.Fov / 2 * System.Math.PI / 180) * 16 / 9), 5e-4, duel.Fight + ": station " + i + "'s lens");
                }
            }
            Assert.GreaterOrEqual(battles, 2);
        }

        [Test]
        public void TheWatchFieldReadsBackTheSameNumbers()
        {
            Assert.AreEqual("\"watch\":{\"eye\":[-33,24],\"at\":[-33,0],\"half\":0.5743}", new ProofStation { Eye = new double[] { -33, 9, 24 }, At = new double[] { -33, 1, 0 }, Half = 0.5743 }.WatchJson());
            Assert.AreEqual(ProofStation.For(Duels.Find("battle-pyongyang-walls").ProofStations, 1199).From, 0);
            Assert.AreEqual(ProofStation.For(Duels.Find("battle-pyongyang-walls").ProofStations, 1200).From, 1200);
        }
    }
}
