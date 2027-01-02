using System.Collections.Generic;
using Hacs.Prefs;

namespace Hacs.Menu
{
    /// <summary>One answer of the side pick: play the red side, play the blue side, or just watch.</summary>
    public enum SideChoice { Red, Blue, Watch }

    /// <summary>
    /// The choice a battle card asks before it starts (main.js askSide / takeSide: Play as red, Play as blue, Just watch): which side the player
    /// controls, or none. Pure rules: the answer's place in the request (<see cref="GameRequest.PlayAs"/>: 0 red, 1 blue, -1 watch) and the words'
    /// keys. The router shows the three buttons and starts the game with the request returned here.
    /// </summary>
    public static class SidePick
    {
        public static readonly IReadOnlyList<SideChoice> Choices = new[] { SideChoice.Red, SideChoice.Blue, SideChoice.Watch };

        /// <summary>The request's PlayAs for an answer.</summary>
        public static int PlayAs(SideChoice choice) => choice == SideChoice.Red ? 0 : choice == SideChoice.Blue ? 1 : -1;

        /// <summary>The answer a PlayAs stands for (0 red, 1 blue, anything else watch).</summary>
        public static SideChoice Of(int playAs) => playAs == 0 ? SideChoice.Red : playAs == 1 ? SideChoice.Blue : SideChoice.Watch;

        /// <summary>The request with the player's side set to the answer; the same request, for chaining.</summary>
        public static GameRequest Apply(GameRequest request, SideChoice choice)
        {
            request.PlayAs = PlayAs(choice);
            return request;
        }

        /// <summary>The key of the button's words in the ui strings (fight.playRed, fight.playBlue, fight.watch).</summary>
        public static string WordKey(SideChoice choice) => choice == SideChoice.Red ? "fight.playRed" : choice == SideChoice.Blue ? "fight.playBlue" : "fight.watch";
    }

    /// <summary>What the loading card shows besides the title: the place and date, and the blurb (main.js levelLoadInfo: kicker and line).</summary>
    public static class LoadInfo
    {
        /// <summary>Puts a battle's place (kicker) and blurb (line) on the request, in the language in force. A battle not in the catalog leaves them empty.</summary>
        public static void ForBattle(GameRequest request, Battle battle, Strings strings)
        {
            if (battle == null) return;
            request.Kicker = strings.Name(battle.Place);
            request.Line = strings.Name(battle.Blurb);
        }

        /// <summary>A custom battle's loading card: its ground as the kicker, its own line (the armies against each other, on the ground) under the title.</summary>
        public static void ForCustom(GameRequest request, string place, Localized blurb, Strings strings)
        {
            if (!string.IsNullOrEmpty(place)) request.Kicker = strings.Name(place);
            string line = strings.Name(blurb);
            if (!string.IsNullOrEmpty(line)) request.Line = line;
        }

        private const string VersusJoin = " against ", BenchLead = "Test bench: ";

        /// <summary>
        /// The loading card of every mode but a battle card and a custom battle (main.js matchLoadInfo and the menuGame entries): Deadliest Warrior's two
        /// fighters under its name, a roster bench under "Test bench", the sandbox and the tutorials by name, a flagship duel by its card's words. The request's English title (two names joined
        /// by " against ", as the menus make it) is put in the language in force. A request that has a kicker already (a battle's) is left as it is.
        /// </summary>
        public static void ForRun(GameRequest request, Strings strings)
        {
            if (request == null || request.Kicker != null) return;
            switch (request.Mode)
            {
                case GameModeKeys.Versus:
                    request.Kicker = strings.T("menu.home.versus.title");
                    int at = request.Title == null ? -1 : request.Title.IndexOf(VersusJoin, System.StringComparison.Ordinal);
                    if (at > 0)
                        request.Title = strings.T("load.versus", new Dictionary<string, string>
                        {
                            ["red"] = strings.Name(request.Title.Substring(0, at)),
                            ["blue"] = strings.Name(request.Title.Substring(at + VersusJoin.Length)),
                        });
                    break;
                case GameModeKeys.Bench:
                    request.Kicker = strings.T("bench.kicker");
                    if (request.Title != null && request.Title.StartsWith(BenchLead, System.StringComparison.Ordinal)) request.Title = strings.Name(request.Title.Substring(BenchLead.Length));
                    break;
                case GameModeKeys.Sandbox:
                    request.Title = strings.T("menu.home.sandbox.title");
                    break;
                case GameModeKeys.Tutorial:
                    request.Title = request.Key == NewcomerPath.Arms ? HudWords.Of(strings.Lang, "lesson.arms") : strings.T(request.Key == "battle" ? "tutorial.battle" : "menu.levels.yard.title");
                    break;
                case GameModeKeys.Duel:
                    // (a flagship duel: its card's words, kicker, title and note, in the language in force)
                    Duel duel = Duels.Find(request.Key);
                    if (duel == null) break;
                    request.Kicker = duel.KickerIn(strings);
                    request.Title = duel.TitleIn(strings);
                    request.Line = duel.NoteIn(strings);
                    break;
            }
        }
    }
}
