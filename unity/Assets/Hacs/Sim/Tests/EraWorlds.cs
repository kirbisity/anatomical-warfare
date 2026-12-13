using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Hacs.Game.Frames;
using Hacs.Game.Host;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    /// <summary>K-ERA's tests' bout: the host's data, and Guan Yu, a Han cavalryman and a knight (the roster's own men) mounted, from their kits.</summary>
    internal static class EraWorlds
    {
        private static string Repo => Path.GetFullPath(Path.Combine(SimFiles.Root, "..", "..", "..", ".."));

        internal static readonly Lazy<LiveHostData> HostData = new Lazy<LiveHostData>(() =>
            new LiveHostData(name => SimFiles.Read("Data", name), path => File.ReadAllText(Path.Combine(Repo, "assets", path))));

        /// <summary>Guan Yu and a Han cavalryman against a knight, each set to ride (`inputs.mounted`), where their kits ride.</summary>
        internal static World Riders()
        {
            LiveHostData data = HostData.Value;
            using (JsonDocument roster = JsonDocument.Parse(SimFiles.Read("Data", "roster.json")))
            {
                var entries = new StringBuilder();
                foreach (JsonElement unit in roster.RootElement.GetProperty("tables").GetProperty("WARRIORS").EnumerateArray())
                {
                    string key = unit.GetProperty("key").GetString();
                    if (key != "guanYu" && key != "hanLancer" && key != "kirbis") continue;
                    if (entries.Length > 0) entries.Append(',');
                    JsonObject inputs = JsonNode.Parse(unit.GetProperty("inputs").GetRawText()).AsObject();
                    inputs["mounted"] = true;
                    entries.Append("{\"inputs\":").Append(inputs.ToJsonString()).Append(",\"corner\":\"").Append(key == "kirbis" ? "blue" : "red").Append("\"}");
                }
                string setup = "{\"mode\":\"sandbox\",\"scenario\":null,\"muster\":null,\"entries\":[" + entries + "],\"seed\":3,\"place\":null}";
                DataNode given = Data.ParseJson(setup, "era");
                return LiveSetup.CreateSim(LiveSetup.Read(given, null), data.T, data.Ai, data.ReadData);
            }
        }

        /// <summary>The index of the man whose outfit kind is <paramref name="outfit"/>.</summary>
        internal static int IndexOf(World world, string outfit)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
                if ((string)JsWalk.Plain(JsRecord.At(JsRecord.Record(((IFighterView)world.Fighters[i]).Rig.Inputs, "outfit"), "kind")) == outfit) return i;
            throw new InvalidOperationException("no " + outfit + " in the bout");
        }
    }
}
