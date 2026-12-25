// The plan: N battles drawn from a seed, spread over the modes the game starts offline, every custom ground and its weathers, sizes from a
// handful to about 500, foot and horse, watched and played. A line of it is the whole start (`entry` is the menu's game entry as the host
// takes it), so one battle can be run again alone from its line.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;

namespace Hacs.Repeat
{
    /// <summary>splitmix64: the tool's own draws (the plan, the pad), nothing of the game's.</summary>
    internal sealed class Draw
    {
        private ulong _s;
        public Draw(ulong seed) { _s = seed * 0x9E3779B97F4A7C15UL + 0x1234567UL; }
        public ulong Next()
        {
            ulong z = _s += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
        public int Int(int n) => (int)(Next() % (ulong)n);
        public double Unit() => (Next() >> 11) * (1.0 / 9007199254740992.0);
        public T Of<T>(IReadOnlyList<T> list) => list[Int(list.Count)];
    }

    internal sealed class Battle
    {
        public int I;
        public string Label;
        public int Seed, PlayAs, MaxSteps;
        public bool Pad;
        public string Entry;

        public string Line()
        {
            var o = new StringBuilder("{\"i\":").Append(I).Append(",\"label\":").Append(Json.Str(Label)).Append(",\"seed\":").Append(Seed)
                .Append(",\"playAs\":").Append(PlayAs).Append(",\"pad\":").Append(Pad ? "true" : "false").Append(",\"maxSteps\":").Append(MaxSteps)
                .Append(",\"entry\":").Append(Entry).Append('}');
            return o.ToString();
        }

        public static Battle Read(string line)
        {
            const string mark = ",\"entry\":";
            int at = line.IndexOf(mark, StringComparison.Ordinal);
            if (at < 0) throw new FormatException("a plan line has no entry: " + line);
            DataNode head = Data.ParseJson(line.Substring(0, at) + "}", "plan");
            return new Battle
            {
                I = head["i"].Int(), Label = head["label"].Text(), Seed = head["seed"].Int(), PlayAs = head["playAs"].Int(), Pad = head["pad"].Bool(),
                MaxSteps = head["maxSteps"].Int(), Entry = line.Substring(at + mark.Length, line.LastIndexOf('}') - at - mark.Length),
            };
        }

        public string StartJson() => "{\"entry\":" + Entry + ",\"seed\":" + Seed + ",\"playAs\":" + PlayAs + "}";
    }

    internal static class Json
    {
        public static string Str(string s)
        {
            if (s == null) return "null";
            var o = new StringBuilder("\"");
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') o.Append('\\').Append(c);
                else if (c == '\n') o.Append("\\n");
                else if (c == '\r') o.Append("\\r");
                else if (c == '\t') o.Append("\\t");
                else if (c < 0x20) o.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                else o.Append(c);
            }
            return o.Append('"').ToString();
        }
    }

    internal static class Plan
    {
        // (men a side; the last is the big battle, about 500 on the field)
        private static readonly int[] Sizes = { 3, 8, 15, 30, 60, 120, 250 };
        private static readonly int[] SmallSizes = { 2, 4, 8, 14, 24 };

        public static List<Battle> Make(GameContent game, int count, int seed, int maxSteps, bool small)
        {
            var draw = new Draw((ulong)seed);
            var list = new List<Battle>();
            List<string> cards = game.Scenarios.Keys();
            CustomBattles custom = game.Custom;
            List<string> maps = custom.MapKeys();
            List<CustomFaction> factions = custom.CustomFactions();
            var warriors = new List<string>();
            foreach (RosterCard card in game.Roster.Warriors) warriors.Add(card.Key);
            int[] sizes = small ? SmallSizes : Sizes;
            var weathered = new List<string>();
            foreach (string m in maps) if (custom.CustomWeathersOf(m).Count > 0) weathered.Add(m);
            int customAt = 0;
            int cardAt = draw.Int(cards.Count), mapAt = draw.Int(maps.Count), sizeAt = 0, otherAt = 0, weatherTurn = 0;
            for (int i = 0; i < count; i++)
            {
                var b = new Battle { I = i, Seed = 1 + draw.Int(9999), MaxSteps = maxSteps };
                // (who plays: watched, red's man, blue's man; a played man has the pad's stream)
                int who = draw.Int(3);
                b.PlayAs = who - 1;
                b.Pad = b.PlayAs >= 0;
                int kind = i % 6;
                if (!small && (kind == 0 || kind == 3))
                {
                    string key = cards[cardAt++ % cards.Count];
                    b.Label = "battle " + key;
                    b.Entry = "{\"mode\":\"battle\",\"key\":" + Json.Str(key) + "}";
                }
                else if (kind == 5)
                {
                    int other = otherAt++ % 6;
                    string place = draw.Of(maps);
                    if (other == 0 || other == 3)
                    {
                        string red = draw.Of(warriors), blue = draw.Of(warriors);
                        bool mounted = other == 3;
                        b.Label = "versus " + red + " v " + blue + " at " + place + (mounted ? " mounted" : "");
                        b.Entry = "{\"mode\":\"versus\",\"red\":[" + Json.Str(red) + "],\"blue\":[" + Json.Str(blue) + "],\"place\":" + Json.Str(place)
                            + (mounted ? ",\"kits\":{\"red\":{\"mounted\":true},\"blue\":{\"mounted\":true}}" : "") + (draw.Int(2) == 0 ? ",\"faceOff\":2" : "") + "}";
                    }
                    else if (other == 1 || other == 4)
                    {
                        int reds = 1 + draw.Int(small ? 2 : 4), blues = 1 + draw.Int(small ? 2 : 4);
                        var o = new StringBuilder("{\"mode\":\"sandbox\",\"red\":[");
                        for (int k = 0; k < reds; k++) o.Append(k > 0 ? "," : "").Append(Json.Str(draw.Of(warriors)));
                        o.Append("],\"blue\":[");
                        for (int k = 0; k < blues; k++) o.Append(k > 0 ? "," : "").Append(Json.Str(draw.Of(warriors)));
                        o.Append("],\"place\":").Append(Json.Str(place));
                        if (other == 4) o.Append(",\"sandbox\":{\"mounted\":true}");
                        o.Append('}');
                        b.Label = "sandbox " + reds + " v " + blues + " at " + place + (other == 4 ? " mounted" : "");
                        b.Entry = o.ToString();
                    }
                    else if (other == 2)
                    {
                        string part = draw.Int(2) == 0 ? "yard" : "battle";
                        b.Label = "tutorial " + part;
                        b.Entry = "{\"mode\":\"tutorial\",\"key\":\"" + part + "\"}";
                        b.PlayAs = 0;
                        b.Pad = true;
                    }
                    else
                    {
                        string unit = draw.Of(warriors);
                        b.Label = "bench " + unit;
                        b.Entry = "{\"mode\":\"bench\",\"key\":" + Json.Str(unit) + "}";
                        b.PlayAs = 0;
                        b.Pad = true;
                    }
                }
                else
                {
                    // a custom battle: each ground in turn, each of its weathers and none in turn, two factions drawn, the sizes in turn
                    // (every fourth one on a ground that has weathers, with its next weather: few grounds have any)
                    string map;
                    if (customAt++ % 4 == 3 && weathered.Count > 0) map = weathered[weatherTurn % weathered.Count];
                    else map = maps[mapAt++ % maps.Count];
                    List<DataNode> weathers = custom.CustomWeathersOf(map);
                    int w = weathers.Count == 0 ? 0 : (weatherTurn++ / Math.Max(1, weathered.Count) + weatherTurn) % (weathers.Count + 1);
                    string weather = w < weathers.Count ? weathers[w]["key"].Text() : null;
                    int men = sizes[sizeAt++ % sizes.Length];
                    string red = draw.Of(factions).Key, blue = draw.Of(factions).Key;
                    double rs = 1 + draw.Int(99999), bs = 1 + draw.Int(99999);
                    string file;
                    try { file = CustomFile(custom, map, weather, red, blue, men, rs, bs, b.PlayAs); }
                    catch (Exception e)
                    {
                        // (a draw the content cannot make is told and replaced by the first visit's battle on that ground: the plan stays N long)
                        Console.Error.WriteLine("repeat: plan " + i + ": custom " + map + " " + red + " v " + blue + " x" + men + " not made (" + e.GetType().Name + ": " + e.Message.Split('\n')[0] + "); the first battle moved there instead");
                        try { file = custom.ChangeBattle(custom.FirstBattle(), LevelPlain.Of(map)).Json(); red = blue = "first"; }
                        catch (Exception) { file = custom.FirstBattle().Json(); map = "first"; }
                    }
                    b.Label = "custom " + map + (weather != null ? " " + weather : "") + " " + red + " v " + blue + " x" + men;
                    b.Entry = "{\"mode\":\"custom\",\"battle\":" + file + "}";
                    if (men >= 120) b.MaxSteps = Math.Min(maxSteps, 3600);
                }
                list.Add(b);
            }
            return list;
        }

        /// <summary>As the menu's picker makes a custom battle (MusterSheet.ForCustom: ChangeBattle of the first visit's), then each side made afresh at its size (FirstBattle's own way).</summary>
        private static string CustomFile(CustomBattles custom, string map, string weather, string red, string blue, int men, double redSeed, double blueSeed, int playAs)
        {
            var factions = new OrderedMap<string, string>();
            factions["red"] = red;
            factions["blue"] = blue;
            LevelPlain file = custom.ChangeBattle(custom.FirstBattle(), LevelPlain.Of(map), factions, null, weather == null ? null : LevelPlain.Of(weather));
            LevelPlain own = custom.FreshSide(file["map"], new List<string> { red }, "red", men: men, seed: redSeed);
            LevelPlain enemy = custom.FreshSide(file["map"], new List<string> { blue }, "blue", men: men, seed: blueSeed);
            string corner = playAs == 1 ? "blue" : "red";
            LevelPlain general = (playAs == 1 ? enemy : own)["general"];
            LevelPlain lead = general.IsNullish ? LevelPlain.Null : LevelPlain.Object(("corner", LevelPlain.Of(corner)), ("index", general));
            return custom.SettleBattle(file.With(("sides", LevelPlain.Object(("red", own), ("blue", enemy))), ("lead", lead))).Json();
        }
    }
}
