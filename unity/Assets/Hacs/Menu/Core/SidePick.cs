using System.Collections.Generic;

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
    }
}
