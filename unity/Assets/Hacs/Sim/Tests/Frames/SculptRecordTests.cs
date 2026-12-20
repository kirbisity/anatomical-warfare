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
    /// HRPL v15 (HrplSculpt): a made face's sculpt (the face customiser's sliders and makeup, carried as the made face's `sculpt` text) rides on his cast to the
    /// viewer, and is written after his ERA block as a u32 length and its UTF-8 bytes; a man with none writes a zero length. Drawn only: the cast is the same.
    /// </summary>
    public class SculptRecordTests
    {
        private const string Sculpt = "{\"v\":1,\"preset\":\"eastAsian\",\"sex\":\"male\",\"sliders\":{\"jawWidth\":200},\"makeup\":{\"look\":\"natural\",\"strength\":0.5}}";

        private static string Made(string sculpt) =>
            "{\"faceId\":\"chinese-m2\",\"skin\":\"#8d5524\"" + (sculpt != null ? ",\"sculpt\":" + JsonSerializer.Serialize(sculpt) : "") + "}";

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
                if (face != null) foreach (BoutEntry entry in made.Entries) if (entry.Corner == "blue") entry.Face = BodyLook.ReadMade(Data.ParseJson(face, "face"));
                return LiveSetup.CreateSim(made, data.T, data.Ai, data.ReadData);
            }
        }

        private static HrplFaceRecord Blue(World world)
        {
            LiveHostData data = EraWorlds.HostData.Value;
            HrplFaceRecord[] records = HrplFaceRecords.Records(data.T, world, data.Faces, new HrplCrowdKeys(data.T));
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == "blue") return records[i];
            throw new System.InvalidOperationException("no blue man");
        }

        [Test]
        public void AMadeFacesSculptRidesOnHisCast()
        {
            HrplFaceRecord with = Blue(Men(Made(Sculpt)));
            Assert.That(with.Cast.Sculpt, Is.EqualTo(Sculpt));
            HrplFaceRecord without = Blue(Men(Made(null)));
            Assert.That(without.Cast.Sculpt, Is.Null);
            // (drawn only: the cast is the same either way)
            Assert.That(with.Cast.FaceId, Is.EqualTo(without.Cast.FaceId));
            Assert.That(with.Cast.Skin, Is.EqualTo(without.Cast.Skin));
            Assert.That(with.Cast.Detail, Is.EqualTo(without.Cast.Detail));
            Assert.That(Blue(Men(null)).Cast.Sculpt, Is.Null, "a dealt face has no sculpt");
        }

        [Test]
        public void TheBlockIsALengthAndTheText()
        {
            var record = new HrplFaceRecord { Cast = new HrplCast { Sculpt = "{\"é\":1}" } };
            var out_ = new HrplWriter();
            HrplSculpt.WriteFighter(out_, record);
            byte[] bytes = out_.Done();
            byte[] text = Encoding.UTF8.GetBytes("{\"é\":1}");
            Assert.That(bytes.Length, Is.EqualTo(4 + text.Length));
            Assert.That(bytes[0] | bytes[1] << 8 | bytes[2] << 16 | bytes[3] << 24, Is.EqualTo(text.Length));
            Assert.That(Encoding.UTF8.GetString(bytes, 4, bytes.Length - 4), Is.EqualTo("{\"é\":1}"));
        }

        [Test]
        public void NoSculptIsAZeroLength()
        {
            foreach (HrplFaceRecord record in new[] { null, new HrplFaceRecord(), new HrplFaceRecord { Cast = new HrplCast() } })
            {
                var out_ = new HrplWriter();
                HrplSculpt.WriteFighter(out_, record);
                Assert.That(out_.Done(), Is.EqualTo(new byte[4]));
            }
        }
    }
}
