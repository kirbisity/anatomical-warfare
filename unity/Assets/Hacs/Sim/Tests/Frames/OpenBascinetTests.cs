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
    /// <summary>A bascinet without its visor (knight designs 15 to 17, the men of 1351) shows the man's face; one with it draws no head.</summary>
    public class OpenBascinetTests
    {
        [Test]
        public void HisFaceIsSeenInTheOpenOneAndNotBehindAVisor()
        {
            LiveHostData data = EraWorlds.HostData.Value;
            JsonObject knight = null;
            using (JsonDocument roster = JsonDocument.Parse(SimFiles.Read("Data", "roster.json")))
                foreach (JsonElement unit in roster.RootElement.GetProperty("tables").GetProperty("WARRIORS").EnumerateArray())
                {
                    JsonElement inputs = unit.GetProperty("inputs");
                    if (knight == null && inputs.TryGetProperty("outfit", out JsonElement outfit) && outfit.ValueKind == JsonValueKind.Object && outfit.GetProperty("kind").GetString() == "knight") knight = JsonNode.Parse(inputs.GetRawText()).AsObject();
                }
            var entries = new StringBuilder();
            int[] designs = { 8, 10, 11, 15, 16, 17 };
            for (int i = 0; i < designs.Length; i++)
            {
                knight["outfit"] = new JsonObject { ["kind"] = "knight", ["design"] = designs[i] };
                entries.Append(i == 0 ? "" : ",").Append("{\"inputs\":").Append(knight.ToJsonString()).Append(",\"corner\":\"").Append(i % 2 == 0 ? "red" : "blue").Append("\"}");
            }
            string setup = "{\"mode\":\"sandbox\",\"scenario\":null,\"muster\":null,\"entries\":[" + entries + "],\"seed\":3,\"place\":null}";
            World world = LiveSetup.CreateSim(LiveSetup.Read(Data.ParseJson(setup, "bascinets"), null), data.T, data.Ai, data.ReadData);
            HrplFaceRecord[] records = HrplFaceRecords.Records(data.T, world, data.Faces, new HrplCrowdKeys(data.T));
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                double design = world.Fighters[i].Body.Inputs.Outfit.Design.Value;
                Assert.That((records[i].HelmFlags & 1) != 0, Is.EqualTo(design < 15), "closed: design " + design);
            }
        }
    }
}
