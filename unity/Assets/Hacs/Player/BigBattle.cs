using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Menu;

namespace Hacs.Player
{
    /// <summary>
    /// The large battles the player's proof (<c>-hacsProof &lt;dir&gt; -hacsBattle &lt;key&gt;</c>, PlayerProof's battle mode) can start, as game requests
    /// through the menu's own path (MenuRouter.StartGame): a battle card by its key (the levels' own armies, 2 to 80 men), or a battle made large here:
    /// <c>customN</c> is a custom battle (the game's own battle file, GameRequest.Custom) of N men, half to a side, on the open field, England against
    /// Japan with the units of the first visit's battle in rows; <c>sandboxN</c> is the sandbox's own request (GameRequest.Sandbox) of N gladiators, half
    /// to a side, in the Colosseum (the sandbox has no cap on its sides; the custom battle's is 500 in all). Plain data and strings: no Unity here.
    /// </summary>
    public static class BigBattle
    {
        /// <summary>The custom battle's cap in all (custombattle.json CUSTOM_BATTLE.caps.total).</summary>
        public const int CustomCap = 500;

        private static readonly string[] RedUnits = { "commons.rebel.pitchfork", "lords.foot.spear", "england.archer.longbow", "commons.rebel.spear", "commons.rebel.bow", "england.archer.shortSword" };
        private static readonly string[] BlueUnits = { "west.ashigaru.yari", "east.ashigaru.yari", "west.ashigaru.matchlock", "west.ashigaru.archerYumi", "west.ashigaru.naginata", "east.ashigaru.matchlock" };
        private static readonly string[] LacedUnits = { "koxinga.lamellar.swordShield", "koxinga.lamellar.spear", "koxinga.brigandine.spear" };
        private static readonly string[] Gladiators = { "murmillo", "secutor", "retiarius" };

        /// <summary>The request for a key, or null where the key is not one made here (a battle card's key: the caller asks for that).</summary>
        public static GameRequest Made(string key)
        {
            // ("sandboxN@place": the same sandbox stood at another place: the Last Gate's planted trees, a mode on hold, reached for the proof;
            // "customN@map": the custom battle on another of its maps (12-21: the landscape's frame time at 500 men on a stood place, catalaunian))
            // (live5: "ground-KEY", the walk's own name for the ground KEY, is 500 men on that ground, the landscape's real cost at the battle's size:
            // "ground-meadow" was taken for a battle card's key ("no level ground-meadow"), and the custom battle on the meadow keeps 107 a side (its
            // small floor's cap), so it is the sandbox's 500 stood there, which has no cap on its sides)
            // (12-22: a ground the custom battle makes in code (the canal town's court, Pyongyang's field before its walls) is no sandbox place: its floor is not in the
            // engine's table of them. It is fought as the custom battle fights it, its men laid to fit it and its own caps on them)
            if (key != null && key.StartsWith("ground-", StringComparison.Ordinal) && MadeGrounds.TryGetValue(Hacs.Prefs.PlaceAlias.Of(key.Substring(7)), out double[] floor))
                return GameRequest.Custom(CustomFile(CustomCap / 2, Hacs.Prefs.PlaceAlias.Of(key.Substring(7)), floor[0], floor[1], floor[2]), seed: 1, playAs: -1);
            if (key != null && key.StartsWith("ground-", StringComparison.Ordinal) && key.Length > 7) key = "sandbox" + CustomCap + "@" + key.Substring(7);
            string place = null;
            int at = key?.IndexOf('@') ?? -1;
            if (at > 0) { place = key.Substring(at + 1); key = key.Substring(0, at); }
            // ("lamellarN": N men, Koxinga's lamellar and brigandine foot against the Japanese: the lamellar men are in no level's army)
            if (TryCount(key, "lamellar", out int laced)) return GameRequest.Custom(CustomFile(Math.Min(laced, CustomCap) / 2, place ?? "field", 0, double.PositiveInfinity, double.PositiveInfinity, "ming", LacedUnits, "ironManBlade"), seed: 1, playAs: -1);
            if (TryCount(key, "custom", out int men)) return GameRequest.Custom(CustomFile(Math.Min(men, CustomCap) / 2, place ?? "field"), seed: 1, playAs: -1);
            // (final rounds: "versus-RED-BLUE", a Deadliest Warrior pair by their kinds ("versus-plate-tosei"), watched, in the Colosseum unless a place is asked:
            // the arena's look judged on the mode's own pair)
            if (key != null && key.StartsWith("versus-", StringComparison.Ordinal) && key.Split('-').Length == 3)
                return GameRequest.Versus(key.Split('-')[1], key.Split('-')[2], place ?? "colosseum", seed: 1, playAs: -1);
            place ??= "colosseum";
            if (TryCount(key, "sandbox", out int fighters))
            {
                var red = new List<string>();
                var blue = new List<string>();
                for (int i = 0; i < fighters / 2; i++) { red.Add(Gladiators[i % Gladiators.Length]); blue.Add(Gladiators[(i + 1) % Gladiators.Length]); }
                return GameRequest.Sandbox(red, blue, place: place, seed: 1, playAs: -1);
            }
            return null;
        }

        /// <summary>The custom battle's grounds made in code (CustomBattle's getters): the middle the sides stand about (x), how far each may stand back from it and to the sides (m).</summary>
        private static readonly Dictionary<string, double[]> MadeGrounds = new Dictionary<string, double[]> { ["canaltown"] = new double[] { 0, 16.5, 8 }, ["pyongyang"] = new double[] { -33, 26, 8 }, ["pyongyangtown"] = new double[] { 0, 25, 9 } };

        /// <summary>The request for any key the proof can start: a made one, else the battle card of that name.</summary>
        public static GameRequest Of(string key) => Made(key) ?? GameRequest.Battle(key, playAs: -1);

        private static bool TryCount(string key, string prefix, out int count)
        {
            count = 0;
            return key != null && key.StartsWith(prefix, StringComparison.Ordinal) && key.Length > prefix.Length
                && int.TryParse(key.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out count) && count >= 2;
        }

        /// <summary>
        /// A custom battle's file (the saved-setup format the game reads, CustomBattles.SettleBattle) with <paramref name="perSide"/> men on each side, laid
        /// in rows facing each other across the open field (90 by 60), the first man of each side its general.
        /// </summary>
        public static string CustomFile(int perSide) => CustomFile(perSide, "field");

        /// <summary>The same on the custom battle's map <paramref name="map"/> (one of CUSTOM_BATTLE.maps: an arena as large as the field's for 500 men).</summary>
        public static string CustomFile(int perSide, string map)
        {
            return CustomFile(perSide, map, 0, double.PositiveInfinity, double.PositiveInfinity);
        }

        /// <summary>The same with the sides about x = <paramref name="middle"/>, no man past <paramref name="back"/> m from it nor <paramref name="wide"/> m to the side: as many as fit.</summary>
        private static string CustomFile(int perSide, string map, double middle, double back, double wide, string faction = "england", string[] units = null, string general = "plate@england")
        {
            var o = new StringBuilder("{\"version\":1,\"map\":\"" + map + "\",\"weather\":null,\"factions\":{\"red\":\"" + faction + "\",\"blue\":\"japanese\"},\"allies\":{\"red\":[],\"blue\":[]},\"sides\":{");
            Side(o, "red", perSide, -1, units ?? RedUnits, general, middle, back, wide);
            o.Append(',');
            Side(o, "blue", perSide, 1, BlueUnits, "nanban", middle, back, wide);
            return o.Append("},\"lead\":{\"corner\":\"red\",\"index\":0},\"rolls\":0,\"tier\":0.5,\"budgetScale\":1}").ToString();
        }

        private static void Side(StringBuilder o, string corner, int men, int dir, string[] units, string general, double middle, double back, double wide)
        {
            const double columnStep = 1.5, rowStep = 1.8, nearest = 4;
            int perRow = Math.Min(37, wide > 1000 ? 37 : 1 + (int)(2 * wide / columnStep));
            if (back < 1000) men = Math.Min(men, perRow * (1 + (int)((back - nearest) / rowStep)));
            o.Append('"').Append(corner).Append("\":{\"men\":[");
            for (int i = 0; i < men; i++)
            {
                int row = i / perRow, col = i % perRow;
                double x = middle + dir * (nearest + row * rowStep), z = (col - (perRow - 1) / 2.0) * columnStep;
                if (i > 0) o.Append(',');
                o.Append("{\"unit\":\"").Append(i == 0 ? general : units[i % units.Length]).Append("\",\"at\":[")
                    .Append(x.ToString("0.###", CultureInfo.InvariantCulture)).Append(',').Append(z.ToString("0.###", CultureInfo.InvariantCulture)).Append(']');
                if (i == 0) o.Append(",\"leads\":true");
                o.Append('}');
            }
            o.Append("],\"formation\":\"hand\",\"generated\":true}");
        }
    }
}
