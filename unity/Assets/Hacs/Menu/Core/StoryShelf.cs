using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>A story as its card on the Story screen shows it: its name, its year and place, a line or two, its picture, and whether a night of it is kept.</summary>
    public sealed class StoryCard
    {
        public string Id;
        public Localized Title, When, Lines;
        /// <summary>The picture's name under Resources/Stories; one that is not there leaves the card's plate dark.</summary>
        public string Picture;
        /// <summary>A save is there: the card offers Continue, and New asks first.</summary>
        public bool Saved;
        /// <summary>Dark and quiet: no gold on its card, and the brightness is asked for once before it begins.</summary>
        public bool Dark;
    }

    /// <summary>
    /// The stories the game has, for the Story screen: set by the player's assembly, which holds them (Hacs.Player StoryShelfHook), while the story's door is open. None set: Story on the menu
    /// does what the door does (<see cref="GameModeKeys.StoryDoor"/>), or is parked.
    /// </summary>
    public static class StoryShelf
    {
        /// <summary>The cards as they stand now (asked each time the screen opens: a save comes and goes).</summary>
        public static Func<IReadOnlyList<StoryCard>> Cards;

        /// <summary>The run a story's button starts: the story's id, and whether it begins anew (true) or from its save.</summary>
        public static Func<string, bool, GameRequest> Begin;

        public static bool Open => Cards != null && Begin != null;
    }
}
