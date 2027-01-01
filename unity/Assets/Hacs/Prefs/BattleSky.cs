// The hour a custom battle is seen at (owner, 2026-12-22): picked in the menu beside the weather, read by the showcase as the battle opens. It is a wish about the picture
// alone, so it is kept here, between the menu and the viewer, and never goes into the battle's file or to the sim. Pure (no Unity).
using System;

namespace Hacs.Prefs
{
    public static class BattleSky
    {
        /// <summary>The hours, in the day's order (the showcase's PlaceHours.Hours; a test holds the two together).</summary>
        public static readonly string[] Hours = { "dawn", "morning", "noon", "late", "dusk", "night" };

        /// <summary>
        /// The custom battle's grounds an hour is offered on: those staged under the open air. Not the halls (the subway, the stadium), the quay with its own night, nor the Sengoku valley, whose wood stands under its own mist and has not been seen at other hours. (A test holds them to the showcase's rule.)
        /// </summary>
        public static readonly string[] Grounds =
        {
            "field", "plain", "meadow", "sarhu", "town", "canaltown", "cajamarca", "coastFort", "mobei", "catalaunian", "carrhae", "agincourt", "cerignola", "coastVillage", "hospitallerFort",
            "edoMansion", "pearlRiver", "pyongyang", "pyongyangtown",
        };

        /// <summary>The ground the hour was picked for, and the hour; null: as the weather has it.</summary>
        public static string Ground { get; private set; }
        public static string Hour { get; private set; }

        public static bool Offers(string ground) => ground != null && Array.IndexOf(Grounds, ground) >= 0;

        /// <summary>Pick <paramref name="hour"/> (null: as the weather has it) for a battle on <paramref name="ground"/>; false where it is not offered.</summary>
        public static bool Pick(string ground, string hour)
        {
            if (hour != null && (!Offers(ground) || Array.IndexOf(Hours, hour) < 0)) return false;
            Ground = ground;
            Hour = hour;
            return true;
        }

        /// <summary>A duel's weather, one of its ground's own (a custom battle keeps its weather in its file); the picture only. Null: as the ground has it.</summary>
        public static string Weather { get; private set; }
        private static string _weatherGround;
        public static void PickWeather(string ground, string weather) { _weatherGround = ground; Weather = weather; }
        public static string WeatherFor(string ground) => ground != null && ground == _weatherGround ? Weather : null;

        /// <summary>
        /// (owner, 2026-12-25) The grounds the shared weather's storm is offered on, each with the weather the battle is then fought under: the heaviest rain the
        /// simulation's content knows for that ground (the coordinator: a storm is never a picture only; no new weather in the content). The canal
        /// town's own "rain" (Showers), and the rain Unity gave the meadow, Agincourt, the coastal fort and Canton (Content's CustomBattles.DryOrRain): a
        /// custom battle's rain sets the simulation's rule (wet matches), so the storm's battle is fought under it. The storm itself is the picture and the sound over that rain, kept here as the hour is.
        /// </summary>
        public static readonly string[] StormGrounds = { "canaltown", "meadow", "agincourt", "coastFort", "pearlRiver" };
        private static readonly string[] StormRains = { "rain", "rain", "rain", "rain", "rain" };
        /// <summary>The content's weather a storm on <paramref name="ground"/> is fought under, or null where none is offered.</summary>
        public static string StormRainOf(string ground) { int i = ground == null ? -1 : Array.IndexOf(StormGrounds, ground); return i < 0 ? null : StormRains[i]; }
        public const string StormKey = "storm";
        private static string _stormGround;
        /// <summary>Whether the menus offer the storm at all. Off since 12-26: its puddles read as paper and wet cloth as dry; on again when both are mended. (A run started with
        /// <c>-hacsStormOffered</c> has it, for looking; a story's own storm and the films' asked weather do not go by this.)</summary>
        public static bool StormOffered = Array.IndexOf(EditorArgs.Get(), "-hacsStormOffered") >= 0;
        public static bool OffersStorm(string ground) => StormOffered && ground != null && Array.IndexOf(StormGrounds, ground) >= 0;
        /// <summary>A custom battle on <paramref name="ground"/> seen in the storm, or not (a duel picks it as its weather: <see cref="PickWeather"/>).</summary>
        public static bool PickStorm(string ground, bool storm) { if (storm && !OffersStorm(ground)) return false; _stormGround = storm ? ground : null; return true; }
        public static bool StormFor(string ground) => ground != null && ground == _stormGround;

        /// <summary>The hour picked for <paramref name="ground"/>, or null.</summary>
        public static string HourFor(string ground) => ground != null && ground == Ground ? Hour : null;
    }
}
