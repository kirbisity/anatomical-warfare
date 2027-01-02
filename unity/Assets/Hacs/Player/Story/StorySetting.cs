// A story's setting on the screen: what the viewer puts round its ground while it is played. One row a story (StoryHost.Settings).
using System;
using Hacs.Menu;
using Hacs.Viewer.Showcase.Places;

namespace Hacs.Player
{
    public sealed class StorySetting
    {
        /// <summary>The viewer's place the story is dressed as (its hours, weathers, sky, far land): a place's key. The story's own ground is its place.json.</summary>
        public string Place;
        /// <summary>The hour and the weather it is played under (the shared system's names).</summary>
        public string Hour = "night", Weather = "rain";
        /// <summary>Its own night's finish over the place's, and its own ground's dress; null: the place's.</summary>
        public PlaceWeatherLook Night;
        /// <summary>Its own storm by night (PlaceWeatherLook.StormNights), and how strong its lightning is on the land and in the cloud (ShowcaseDirector.FlashGain, SkyFlashGain; 0: the battles').</summary>
        public PlaceWeatherLook StormNight;
        public float Flash, SkyFlash;
        public PlaceDress Ground;
        /// <summary>The coast its ground stands on, where the place is a coast; null: none.</summary>
        public Func<CoastGround> Coast;
        /// <summary>How bright the rain's streaks are at night (1: the battles').</summary>
        public float RainNight = 1f;
        /// <summary>Whether the place file's solids are drawn by the story's own ground (rock, masonry, stairs: StoryGround); false where the viewer's place draws its own town.</summary>
        public bool Solids = true;
        /// <summary>What else it changes before its place is dressed: every setting through the loan it is given, which puts it back with the rest; null: nothing.</summary>
        public Action<Lent> Lend;
        /// <summary>The story tells its beginning, its choice, its dark and its ending on cards of its own (StoryCards): the screen's own ending is not drawn.</summary>
        public bool Cards;
        /// <summary>Its card on the Story screen (StoryShelfHook): the name, the year and place, a line or two, and the picture's name under Resources/Stories (none: the story has no card).</summary>
        public Localized Name, When, About;
        public string Picture;
        /// <summary>Told in the dark: a quiet card and pause without gold, and the brightness asked for once before it begins.</summary>
        public bool Dark;
        /// <summary>The loading card's words in English where the words file has none.</summary>
        public string Title, Kicker = "Story \u00b7 In the making", Line;
    }
}
