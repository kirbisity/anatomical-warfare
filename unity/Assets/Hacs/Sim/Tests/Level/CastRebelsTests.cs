// Slice B3-S: cast.js starvedRebel (:288) and soheiMonk (:449), Content/Scenarios/Cast.Makers.Rebels.cs. The source's own test
// (test/starved.test.js:90, its cases and bounds as there), and the makers by draw order against the JS (Tests/Probes~/b3-s/cast, written by
// unity/Tools~/probes-b3-s.mjs): each maker's men from one seeded stream, as a probe record of a world holding them; the C#'s men put in
// their places save each man's inputs as the JS's by value (RecordValues: every key, its order and every number's bits, the rows below
// unfolded), and the stream's next draw is the JS's (so a draw too many or too few shows even where its value went unused). The record's
// world is the probe's `{ fighters: [{ body: { inputs } }] }`, no World: a C# World saves its own keys besides (time, over, a fighter's
// id ...), so the record is not held to save back whole; each man's inputs, loaded and saved back, are.
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public class CastRebelsTests
    {
        private static readonly Tables T = HorsesFixture.T;

        private static CastMakers Makers() => new CastMakers(T, CastTables.Load());

        /// <summary>
        /// test/starved.test.js:90 'starving rebels dealt at random: 18 to 60, 160–175 cm, BMI 14–15.5, each in his own rags'. Its last line,
        /// `finite(buildLoftBody(buildBody(men[0])))`, is the drawn body's (loftbody.js, the viewer's): not the simulation's, not here.
        /// </summary>
        [Test]
        public void StarvingRebelsDealtAtRandom()
        {
            Rng random = Rng.Seeded(21);
            CastMakers makers = Makers();
            var men = new List<BodyInputs>();
            for (int i = 0; i < 24; i++) men.Add(makers.StarvedRebel(random));
            var memo = new MemoTables();
            var names = new OrderedSet<string>();
            var sleeves = new OrderedSet<string>();
            var designs = new OrderedSet<double>();
            for (int i = 0; i < men.Count; i++)
            {
                BodyInputs man = men[i];
                DerivedStats stats = Physiology.DeriveStats(T, Bodies.BuildBody(T, T.Moves, memo, man));
                Assert.That(man.Age >= 18 && man.Age <= 60, Is.True, man.Name + ": " + man.Age);
                Assert.That(man.HeightCm >= 160 && man.HeightCm <= 175, Is.True);
                Assert.That(stats.Bmi >= 13.8 && stats.Bmi <= 15.7, Is.True, man.Name + ": BMI " + stats.Bmi);
                Assert.That(man.Outfit.Kind, Is.EqualTo("rags"));
                Assert.That(man.Style, Is.EqualTo("pitchfork"));
                Assert.That(man.Outfit.Tear.Amount >= 0.6 && man.Outfit.Tear.Amount <= 1, Is.True);
                names.Add(man.Name);
                sleeves.Add(man.Outfit.Tear.Sleeve);
                designs.Add(man.Outfit.Design ?? double.NaN);
            }
            Assert.That(names.Count, Is.GreaterThan(12), "names differ");
            Assert.That(sleeves.Count, Is.GreaterThanOrEqualTo(3), "sleeves torn differently");
            Assert.That(designs.Count, Is.EqualTo(2), "bare and wrapped feet");
        }

        private static IEnumerable<TestCaseData> Sets()
        {
            yield return new TestCaseData("starved").SetName("TheMakersByDrawOrder(starvedRebel)");
            yield return new TestCaseData("sohei").SetName("TheMakersByDrawOrder(soheiMonk)");
        }

        [TestCaseSource(nameof(Sets))]
        public void TheMakersByDrawOrder(string name)
        {
            DataNode makers = Data.Parse(File.ReadAllText(Path.Combine(ReviveGoldenTests.Dir, "cast", "index.json")), "cast/index.json")["tables"]["makers"];
            DataNode entry = null;
            for (int i = 0; i < makers.Count; i++) if (makers[i]["name"].Text() == name) entry = makers[i];
            Assert.That(entry, Is.Not.Null, "cast/index.json has no " + name);
            string id = entry["record"].Text();
            string text = ReviveGoldenTests.Record("cast", id, name);
            var js = new RecordValues(text);
            var codec = new SnapshotCodec(T);
            World men = codec.LoadProbe(SnapshotDoc.Parse(text));
            int count = (int)entry["count"].Number();
            Assert.That(men.Fighters.Count, Is.EqualTo(count));
            var loaded = new RecordValues(codec.SaveProbe(men, Lifetime.Step).ToJson());
            for (int i = 0; i < count; i++)
                Assert.That(loaded.Hash(InputsRow(loaded, i)), Is.EqualTo(js.Hash(InputsRow(js, i))), name + " man " + i + ": his inputs do not load and save back as the JS wrote them");
            Rng random = Rng.Seeded(entry["seed"].Number());
            CastMakers made = Makers();
            for (int i = 0; i < count; i++) men.Fighters[i].Body.Inputs = name == "starved" ? made.StarvedRebel(random) : made.SoheiMonk(random);
            Assert.That(System.BitConverter.DoubleToInt64Bits(random.Next()), Is.EqualTo(SimFiles.Bits(entry["next"])), name + ": the stream's next draw (a draw too many or too few)");
            var ours = new RecordValues(codec.SaveProbe(men, Lifetime.Step).ToJson());
            for (int i = 0; i < count; i++)
                Assert.That(ours.Hash(InputsRow(ours, i)), Is.EqualTo(js.Hash(InputsRow(js, i))), name + " man " + i + ": the C#'s man is not the JS's");
        }

        /// <summary>The row of man <paramref name="index"/>'s inputs: root > world > fighters[index] > body > inputs.</summary>
        private static int InputsRow(RecordValues record, int index) =>
            record.At(record.At(record.At(record.At(record.At(0, "world"), "fighters"), index), "body"), "inputs");
    }
}
