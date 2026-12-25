using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Sim.Foundation;
using Hacs.Story;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// A story's part of the pause: back to the last fire, begin again (asked first), leaving with the night kept, and at the side what he carries and what he has read, before the controls
    /// and the settings every fight has. What is drawn while he plays is the story's own (Story/StoryScreen.cs); this reads the same card (<see cref="StoryView"/>).
    /// </summary>
    public sealed partial class BattleHud
    {
        private Button _storyFire, _storyAnew, _tabCarried, _tabRead, _restart, _leave;
        private VisualElement _storyAsk;
        private StoryWords _storyWords;
        private string _storyWordsOf, _storyTab = "carried", _storyFilled;

        private static bool InStory => GameSession.Current.Request?.Mode == GameModeKeys.Story && StoryHost.Playing != null;

        private static StoryView Told => StoryHost.Wire.Current;

        /// <summary>A story told in the dark, of people who hide (StorySetting.Dark): nothing of a battle's screen is drawn while it is played, neither his body, the news, the keys nor the buttons of the
        /// corner; Escape opens the pause as ever, and there everything stands. What he must know he has from the story's own (StoryCards): breath, the picture's edge, a line once.</summary>
        public static bool Hushed => InStory && StoryHost.Setting(StoryHost.Playing).Dark;
        private bool _hushed;

        private void Hush(bool on)
        {
            if (on == _hushed) return;
            _hushed = on;
            foreach (VisualElement part in _root.Children())
                if (part != _pause && !(Touch && part == _corner)) part.style.visibility = on ? new StyleEnum<Visibility>(Visibility.Hidden) : new StyleEnum<Visibility>(StyleKeyword.Null);
        }

        private string Say(string key)
        {
            if (_storyWords == null || _storyWordsOf != StoryHost.Playing) { _storyWordsOf = StoryHost.Playing; _storyWords = StoryWords.Load(DataFolder.Content(), _storyWordsOf); }
            return _storyWords.Has(key) ? _storyWords.Say(key, _lang == Lang.Zh ? "zh" : "en") : null;
        }

        private void BuildStoryButtons(VisualElement menu)
        {
            _storyFire = HudKit.Press(menu, "story-fire", W("story.fire"), ToLastFire);
            _storyAnew = HudKit.Press(menu, "story-anew", W("story.anewYes"), AskStoryAnew);
        }

        private void BuildStoryTabs(VisualElement tabs)
        {
            _tabCarried = HudKit.Press(tabs, "pause-carried", W("story.carried"), () => FillStory("carried"));
            _tabRead = HudKit.Press(tabs, "pause-read", W("story.read"), () => FillStory("read"));
        }

        // The night again from the last fire's save, whatever the file holds now (as the pause opens the night as it stands is written there, to be kept if he leaves).
        private void ToLastFire()
        {
            string id = StoryHost.Playing;
            if (id == null || LiveGameFlow.Running == null) return;
            string save = Told?.Save;
            if (save != null) StoryHost.Keep(id, save); else StoryHost.Fresh = true;
            _pauseOpen = false;
            LiveGameFlow.Running.Replace(StoryHost.Request(id, save == null));
        }

        private void AskStoryAnew()
        {
            _storyAsk?.RemoveFromHierarchy();
            _storyAsk = HudKit.Box(_pause, "shade story-ask", true).Pad(PadMarks.Modal);
            VisualElement box = HudKit.Box(_storyAsk, "plate story-ask-box", true);
            HudKit.Text(box, "story-asked", W("story.restartAsk"));
            VisualElement row = HudKit.Box(box, "row");
            HudKit.Press(row, "story-anew-no", W("quit.no"), StoryAskAway, "primary").Pad(PadMarks.Back, PadMarks.First);
            HudKit.Press(row, "story-anew-yes", W("story.anewYes"), () =>
            {
                string id = StoryHost.Playing;
                if (id == null || LiveGameFlow.Running == null) return;
                StoryHost.Forget(id);
                StoryHost.Fresh = true;
                _pauseOpen = false;
                LiveGameFlow.Running.Replace(StoryHost.Request(id, true));
            });
        }

        // The question put away (its own button, Esc, or the pause closed under it); true where one was up.
        private bool StoryAskAwayIfUp()
        {
            if (_storyAsk == null) return false;
            StoryAskAway();
            return true;
        }

        private void StoryAskAway()
        {
            _storyAsk?.RemoveFromHierarchy();
            _storyAsk = null;
        }

        /// <summary>The pause's side with what he carries ("carried") or what he has read ("read"), the newest first.</summary>
        public void FillStory(string tab)
        {
            _storyTab = tab;
            _tabCarried.EnableInClassList("on", tab == "carried");
            _tabRead.EnableInClassList("on", tab == "read");
            _tabControls.EnableInClassList("on", false);
            _tabSettings.EnableInClassList("on", false);
            _sideBody.Clear();
            _sideBody.scrollOffset = UnityEngine.Vector2.zero;
            StoryView view = Told;
            _storyFilled = StoryKey(view);
            VisualElement page = _sideBody.contentContainer;
            if (tab == "carried")
            {
                HudKit.Text(page, "story-steel", W(view != null && view.Steel ? "story.steelDrawn" : "story.steelUp"));
                if (view?.Held == null || view.Held.Length == 0) HudKit.Text(page, "row-note", W("story.carriedNone"));
                else foreach (string item in view.Held)
                {
                    VisualElement one = HudKit.Box(page, "story-found");
                    HudKit.Text(one, "story-found-name", Say("item." + item) ?? item);
                    string why = Say("item." + item + ".why");
                    if (!string.IsNullOrEmpty(why)) HudKit.Text(one, "story-found-text", why);
                }
                return;
            }
            var found = new List<string>(view?.Found ?? new string[0]);
            if (found.Count == 0) { HudKit.Text(page, "row-note", W("story.readNone")); return; }
            for (int i = found.Count - 1; i >= 0; i--)
            {
                VisualElement one = HudKit.Box(page, "story-found");
                HudKit.Text(one, "story-found-name", Say("look." + found[i] + ".name") ?? found[i]);
                string text = Say("look." + found[i]);
                if (!string.IsNullOrEmpty(text)) HudKit.Text(one, "story-found-text", text);
            }
        }

        private static string StoryKey(StoryView v) =>
            v == null ? "" : (v.Steel ? "1" : "0") + "|" + (v.Held == null ? "" : string.Join(",", v.Held)) + "|" + (v.Found == null ? 0 : v.Found.Length);

        // Each frame the pause is open: which of its buttons a story has, and their words.
        private void DrawStoryPause()
        {
            bool story = InStory;
            _pause.EnableInClassList("still", story && StoryHost.Setting(StoryHost.Playing).Dark);
            HudKit.Show(_storyFire, story);
            HudKit.Show(_storyAnew, story);
            HudKit.Show(_tabCarried, story);
            HudKit.Show(_tabRead, story);
            HudKit.Show(_restart, !story);
            if (!story) return;
            HudKit.Show(_justWatch, false);
            HudKit.Show(_pauseSkip, false);
            StoryView view = Told;
            HudKit.Say(_storyFire, W(view?.Save != null ? "story.fire" : "story.fireNone"));
            HudKit.Say(_leave, W(view?.Ended == null && view?.Left != null ? "story.leaveKept" : view?.Ended == null && view?.Save != null ? "story.leaveFire" : "hud.leave"));
            string area = view?.Area == null ? null : Say("area." + view.Area);
            if (area != null) HudKit.Set(_pausedAt, area);
            // (the card may still be one behind as the pause opens)
            if (_storyTab != null && _storyFilled != StoryKey(view)) FillStory(_storyTab);
        }
    }
}
