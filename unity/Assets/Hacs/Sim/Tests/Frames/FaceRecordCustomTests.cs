using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hacs.Game.Frames;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// A made face (BoutEntry.Face, the face customiser's): the man who carries one is cast from it, a man without one is cast as he always was,
    /// and the face in `entry.face` is worn by the man played (GameFaces).
    /// </summary>
    public class FaceRecordCustomTests
    {
        private const string Wear = "{\"faceId\":\"chinese-m2\",\"skin\":\"#8d5524\",\"hair\":\"#1a1a1a\",\"width\":1,\"eyeRow\":-0.5,\"mouthRow\":0.25,\"stubble\":0.7,\"freckles\":0.4,\"moles\":0.02,\"redness\":0.1,\"wrinkles\":0.9}";

        /// <summary>Kirbis (blue) and a Han lancer (red), kirbis wearing <paramref name="face"/> as his entry's Face where it is given.</summary>
        private static World Men(string face)
        {
            LiveHostData data = EraWorlds.HostData.Value;
            using (JsonDocument roster = JsonDocument.Parse(SimFiles.Read("Data", "roster.json")))
            {
                var entries = new StringBuilder();
                foreach (JsonElement unit in roster.RootElement.GetProperty("tables").GetProperty("WARRIORS").EnumerateArray())
                {
                    string key = unit.GetProperty("key").GetString();
                    if (key != "hanLancer" && key != "kirbis") continue;
                    if (entries.Length > 0) entries.Append(',');
                    JsonObject inputs = JsonNode.Parse(unit.GetProperty("inputs").GetRawText()).AsObject();
                                        entries.Append("{\"inputs\":").Append(inputs.ToJsonString()).Append(",\"corner\":\"").Append(key == "kirbis" ? "blue" : "red").Append("\"}");
                }
                string setup = "{\"mode\":\"sandbox\",\"scenario\":null,\"muster\":null,\"entries\":[" + entries + "],\"seed\":3,\"place\":null}";
                BoutSetup made = LiveSetup.Read(Data.ParseJson(setup, "face"), null);
                // (the made face is worn beside the man's inputs, BoutEntry.Face: it is no key of his look)
                if (face != null) foreach (BoutEntry entry in made.Entries) if (entry.Corner == "blue") entry.Face = BodyLook.ReadMade(Data.ParseJson(face, "face"));
                return LiveSetup.CreateSim(made, data.T, data.Ai, data.ReadData);
            }
        }

        private static HrplFaceRecord[] Records(World world)
        {
            LiveHostData data = EraWorlds.HostData.Value;
            return HrplFaceRecords.Records(data.T, world, data.Faces, new HrplCrowdKeys(data.T));
        }

        private static int Kirbis(World world)
        {
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == "blue") return i;
            throw new System.InvalidOperationException("no blue man");
        }

        [Test]
        public void AManWhoCarriesAMadeFaceIsCastFromIt()
        {
            World world = Men(Wear);
            HrplFaceRecord record = Records(world)[Kirbis(world)];
            Assert.That(record.Cast, Is.Not.Null);
            Assert.That(record.Cast.FaceId, Is.EqualTo("chinese-m2"));
            Assert.That(record.Cast.Set, Is.EqualTo("chinese"));
            Assert.That(record.Cast.Skin, Is.EqualTo("#8d5524"));
            Assert.That(record.Cast.Hair, Is.EqualTo("#1a1a1a"));
            Assert.That(record.Skin, Is.EqualTo(0xff8d5524u));
            Assert.That(record.Cast.Jitter[0], Is.EqualTo(HrplFaceTables.VaryWidth).Within(1e-12));
            Assert.That(record.Cast.Jitter[1], Is.EqualTo(-0.5 * HrplFaceTables.VaryEyeRow).Within(1e-12));
            Assert.That(record.Cast.Jitter[2], Is.EqualTo(0.25 * HrplFaceTables.VaryMouthRow).Within(1e-12));
            Assert.That(record.Cast.Detail[1], Is.EqualTo(0.7).Within(1e-12), "stubble");
            Assert.That(record.Cast.Detail[2], Is.EqualTo(0.4).Within(1e-12), "freckles");
            Assert.That(record.Cast.Detail[3], Is.EqualTo(0.02).Within(1e-12), "moles");
            Assert.That(record.Cast.Detail[4], Is.EqualTo(0.1).Within(1e-12), "redness");
            Assert.That(record.Cast.Detail[5], Is.EqualTo(0.9).Within(1e-12), "wrinkles");
        }

        [Test]
        public void ASliderPastItsEndIsHeldAtIt_AndALeftOutOneIsWhatTheManHasAnyway()
        {
            World world = Men("{\"faceId\":\"chinese-m2\",\"width\":9,\"stubble\":-3}");
            HrplCast cast = Records(world)[Kirbis(world)].Cast;
            Assert.That(cast.Jitter[0], Is.EqualTo(HrplFaceTables.VaryWidth).Within(1e-12));
            Assert.That(cast.Detail[1], Is.EqualTo(0).Within(1e-12));
            Assert.That(cast.Jitter[1], Is.EqualTo(0));
            Assert.That(cast.Skin, Does.StartWith("#"), "his face's own skin");
        }

        [Test]
        public void AMadeFaceTakesItsTurnInTheCasting_SoTheOtherManIsDealtAsHeAlwaysWas()
        {
            World with = Men(Wear);
            World without = Men(null);
            int lancer = 1 - Kirbis(with);
            HrplCast a = Records(with)[lancer].Cast;
            HrplCast b = Records(without)[lancer].Cast;
            Assert.That(a, Is.Not.Null);
            // (the leads are cast first: kirbis, then the lancer; the made face takes the place the dealt one would have)
            Assert.That(a.FaceId, Is.EqualTo(b.FaceId));
            Assert.That(a.Skin, Is.EqualTo(b.Skin));
            Assert.That(a.Detail[0], Is.EqualTo(b.Detail[0]));
        }

        [Test]
        public void AFaceTheManifestHasNotIsNoMadeFace_TheManIsDealtOne()
        {
            World world = Men("{\"faceId\":\"no-such-face\"}");
            World plain = Men(null);
            HrplCast a = Records(world)[Kirbis(world)].Cast;
            HrplCast b = Records(plain)[Kirbis(plain)].Cast;
            Assert.That(a.FaceId, Is.EqualTo(b.FaceId));
            Assert.That(a.Skin, Is.EqualTo(b.Skin));
        }

        [Test]
        public void TheOtherSexsFaceIsWornAsItsTwin()
        {
            World world = Men("{\"faceId\":\"chinese-w1\"}");
            HrplCast cast = Records(world)[Kirbis(world)].Cast;
            Assert.That(cast.FaceId, Is.EqualTo("chinese-m1"), "kirbis is a man: the twin of the woman's face");
        }

        [Test]
        public void TheFaceInAnEntryIsWornByTheManPlayed_AndByNoOneElse()
        {
            var entries = new List<BoutEntry>();
            World world = Men(null);
            BodyInputs a = (BodyInputs)((IFighterView)world.Fighters[1 - Kirbis(world)]).Rig.Inputs;
            BodyInputs b = (BodyInputs)((IFighterView)world.Fighters[Kirbis(world)]).Rig.Inputs;
            entries.Add(new BoutEntry { Inputs = a, Corner = "red" });
            entries.Add(new BoutEntry { Inputs = b, Corner = "blue" });
            GameFaces.Wear(Data.ParseJson("{\"faceId\":\"british-m1\",\"hair\":\"#222222\",\"eyeColor\":\"#336699\",\"facialHair\":\"beard\"}", "face"), entries, "blue", 0);
            Assert.That(entries[0].Inputs, Is.SameAs(a), "the red man is untouched");
            Assert.That(entries[0].Face, Is.Null);
            Assert.That(entries[1].Face, Is.Not.Null);
            Assert.That(entries[1].Inputs.Look.HairColor, Is.EqualTo("#222222"));
            Assert.That(entries[1].Inputs.Look.EyeColor, Is.EqualTo("#336699"));
            Assert.That(entries[1].Inputs.Look.FacialHair, Is.EqualTo("beard"));
            Assert.That(b.Look.Has("faceCustom"), Is.False, "the roster's man is not changed");
            Assert.That(world.MadeFaces, Is.Null, "no face worn, no table");
        }

        [Test]
        public void AFaceWithNoFaceIdIsRefused()
        {
            var entries = new List<BoutEntry>();
            Assert.That(() => GameFaces.Wear(Data.ParseJson("{\"skin\":\"#fff\"}", "face"), entries, "red", 0), Throws.ArgumentException);
        }
    }
}
