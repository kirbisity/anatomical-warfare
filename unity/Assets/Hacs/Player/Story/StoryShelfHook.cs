// The stories' cards for the Story screen, from their rows (StoryHost.Settings), and the player's own brightness and softer flashes read as the game starts.
// The shelf stands while the stories' door is open. It is opened by -hacsStories until the owner has seen the stories; then by one word here (Opened).
using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Menu;
using Hacs.Prefs;
using UnityEngine;

namespace Hacs.Player
{
    public static class StoryShelfHook
    {
        /// <summary>The Story screen is open to every player. False until the owner has seen the stories: -hacsStories opens it for whoever works on them.</summary>
        public static bool Opened = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Hook()
        {
            foreach (string key in new[] { PrefKeys.Brightness, PrefKeys.SoftFlashes }) Comfort.Take(key, PlayerPrefs.GetString(key, ""));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Shelf()
        {
            StoryShelf.Cards = null;
            StoryShelf.Begin = null;
            if (!Opened && Array.IndexOf(EditorArgs.Get(), "-hacsStories") < 0) return;
            StoryShelf.Cards = Cards;
            StoryShelf.Begin = Begin;
            // (the session lets a story through while a door is set: the shelf is one)
            if (GameModeKeys.StoryDoor == null) GameModeKeys.StoryDoor = () => StoryHost.Request(StoryHost.First, false);
        }

        /// <summary>The stories with a card, in their rows' order: those whose data is in this build.</summary>
        public static IReadOnlyList<StoryCard> Cards()
        {
            var cards = new List<StoryCard>();
            foreach (KeyValuePair<string, StorySetting> row in StoryHost.Settings)
            {
                StorySetting s = row.Value;
                if (s.Picture == null || !File.Exists(Path.Combine(Application.streamingAssetsPath, "Content", "stories", row.Key, "level.json"))) continue;
                cards.Add(new StoryCard { Id = row.Key, Title = s.Name, When = s.When, Lines = s.About, Picture = s.Picture, Dark = s.Dark, Saved = StoryHost.SavedText(row.Key) != null || StoryHost.SaveLost(row.Key) });
            }
            return cards;
        }

        private static GameRequest Begin(string id, bool anew)
        {
            // (the kept night stays on the disk until the new one's first fire writes over it)
            StoryHost.Fresh = anew;
            return StoryHost.Request(id, anew);
        }
    }
}
