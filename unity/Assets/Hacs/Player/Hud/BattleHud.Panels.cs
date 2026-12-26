using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>The battle screen's two panels: the pause (the fight held, the ways out of it) and the end (who holds the field, why, how it went).</summary>
    public sealed partial class BattleHud
    {
        private VisualElement _pause, _end, _result, _tally;
        private VisualElement _felled;
        private readonly Label[] _felledLines = new Label[2];
        private Button _lesson, _harder;
        private Label _endFate, _endTip, _pausedAt, _pauseTitle, _endWhen, _endTitle, _endWhy, _endBest;
        private Button _setup, _justWatch, _pauseConclude, _pauseSkip, _pauseResult;
        private CourseChart _chart;
        private VisualElement _battleFoot, _duelFoot;
        private Button _tabControls, _tabSettings;
        private ScrollView _sideBody;
        private bool _settingsTab;
        private bool _pauseOpen, _heldByUs, _endDrawn;

        /// <summary>The end's panel was put away to look at the field (until the next bout).</summary>
        public bool ResultClosed { get; set; }

        /// <summary>The pause is open: the fight is held while it is (a fight something else held stays held when it closes).</summary>
        public bool PauseOpen
        {
            get => _pauseOpen;
            set
            {
                if (_pauseOpen == value) return;
                _pauseOpen = value;
                Playback playback = Watch != null && Watch.Viewer != null ? Watch.Viewer.Playback : null;
                if (value) { _heldByUs = playback != null && playback.Playing; if (_heldByUs) playback.Playing = false; }
                else if (_heldByUs && playback != null) { playback.Playing = true; _heldByUs = false; }
                if (_touch != null) _touch.Away = value;
                _activeAt = Time.unscaledTime;
                StoryAskAway();
                if (value)
                {
                    WheelCancel();
                    // (a story's pause opens on what he carries)
                    _storyTab = InStory ? "carried" : null;
                    if (_storyTab != null) FillStory(_storyTab); else FillSide(_settingsTab);
                }
                else _sideBody?.Clear();
            }
        }

        private void BuildPanels()
        {
            // the pause
            _pause = HudKit.Box(_root, "shade", true);
            _pause.name = "pause";
            VisualElement menu = HudKit.Box(_pause, "pause-menu");
            _pausedAt = HudKit.Text(menu, "gold");
            _pauseTitle = HudKit.Text(menu, "name");
            HudKit.Press(menu, "hud-resume", W("hud.resume"), () => PauseOpen = false, "primary", null, Touch ? null : "Esc").Pad(PadMarks.Back);
            // (only when it applies: the last man left fighting on, the tutorial's step)
            _pauseConclude = HudKit.Press(menu, "hud-conclude-now", W("conclude"), () => { PauseOpen = false; Watch?.Pad.Keys.Conclude(); });
            _pauseSkip = HudKit.Press(menu, "hud-skip-step", W("skip"), () => { PauseOpen = false; CSharpSim.Data.Tutorial?.RequestSkip(); });
            _pauseResult = HudKit.Press(menu, "hud-result", W("hud.result"), () => { ResultClosed = false; PauseOpen = false; });
            _restart = HudKit.Press(menu, "hud-restart", W("hud.restart"), () => { PauseOpen = false; Again(); });
            BuildStoryButtons(menu);
            _justWatch = HudKit.Press(menu, "hud-watch", W("hud.justWatch"), () => { PauseOpen = false; JustWatch(); });
            HudKit.Press(menu, "hud-photo", W("hud.photo"), () => { PauseOpen = false; Photo = true; }, null, null, Touch ? null : "F2");
            HudKit.Press(menu, "hud-lang", _lang == Lang.Zh ? "English" : "中文", SwitchLanguage);
            _setup = HudKit.Press(menu, "hud-setup", W("sandboxSetup"), () => { if (_live != null) _live.RequestSetup(); });
            _leave = HudKit.Press(menu, "hud-menu", W("hud.leave"), Menu, "apart");
            VisualElement side = HudKit.Box(_pause, "pause-side plate", true);
            VisualElement tabs = HudKit.Box(side, "row tabs").Pad(PadMarks.Tabs);
            BuildStoryTabs(tabs);
            _tabControls = HudKit.Press(tabs, "pause-controls", W("hud.controls"), () => FillSide(false));
            _tabSettings = HudKit.Press(tabs, "pause-settings", W("hud.settings"), () => FillSide(true));
            _sideBody = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            side.Add(_sideBody);
            _storyAsk = null;
            if (_pauseOpen) { if (_storyTab != null && InStory) FillStory(_storyTab); else FillSide(_settingsTab); }
            HudKit.Show(_pause, false);

            // the end
            _end = HudKit.Box(_root, "shade light");
            _end.name = "end";
            _result = HudKit.Box(_end, "result plate", true);
            _endWhen = HudKit.Text(_result, "muted");
            _endFate = HudKit.Text(_result, "name fate");
            _endTitle = HudKit.Text(_result, "name title");
            _endWhy = HudKit.Text(_result, "why");
            _endTip = HudKit.Text(_result, "tip");
            _chart = new CourseChart();
            _result.Add(_chart);
            _tally = HudKit.Box(_result, "");
            _felled = HudKit.Box(_result, "felled");
            HudKit.Text(_felled, "muted", W("felled.title"));
            _felledLines[0] = HudKit.Text(_felled, "soft");
            _felledLines[1] = HudKit.Text(_felled, "soft");
            VisualElement foot = HudKit.Box(_result, "foot");
            _endBest = HudKit.Text(foot, "muted");
            _battleFoot = HudKit.Box(foot, "row");
            HudKit.Press(_battleFoot, "battle-watch", W("hud.watchOn"), () => ResultClosed = true).Pad(PadMarks.Back);
            HudKit.Press(_battleFoot, "battle-menu", W("menu"), Menu);
            _lesson = HudKit.Press(_battleFoot, "battle-lesson", W("nextArms"), () => { if (LiveGameFlow.Running != null) LiveGameFlow.Running.Replace(GameRequest.Tutorial(NewcomerPath.Arms)); });
            _harder = HudKit.Press(_battleFoot, "battle-harder", W("nextHarder"), () => { if (LiveGameFlow.Running != null) LiveGameFlow.Running.Replace(MenuRouter.OfferedBattle(NewcomerPath.HarderBattle, LiveLaunch.Catalog, LiveLaunch.Words)); });
            HudKit.Show(_lesson, false);
            HudKit.Show(_harder, false);
            HudKit.Press(_battleFoot, "battle-again", W("hud.fightAgain"), Again, "primary");
            _duelFoot = HudKit.Box(foot, "row");
            HudKit.Press(_duelFoot, "hud-banner-menu", W("menu"), Menu).Pad(PadMarks.Back);
            HudKit.Press(_duelFoot, "hud-retry", W("hud.retry"), () => Watch?.NewBout(Watch.Seed)).tooltip = W("hud.retryTitle");
            HudKit.Press(_duelFoot, "hud-again", W("hud.anew"), Again, "primary");
            HudKit.Show(_end, false);
            _endDrawn = false;
        }

        /// <summary>The button of the pause named <paramref name="name"/>, shown there or not (the proof's walk opens the pause for it); null: the pause has none, or no fight is up.</summary>
        public Button InPause(string name)
        {
            Button b = _pause?.Q<Button>(name);
            return b != null && _root.style.display == DisplayStyle.Flex && b.style.display != DisplayStyle.None ? b : null;
        }

        /// <summary>The pause's other half: the controls (each key to be changed), or the settings that matter in a fight.</summary>
        public void FillSide(bool settings)
        {
            _settingsTab = settings;
            _storyTab = null;
            _tabCarried.EnableInClassList("on", false);
            _tabRead.EnableInClassList("on", false);
            _tabControls.EnableInClassList("on", !settings);
            _tabSettings.EnableInClassList("on", settings);
            _sideBody.Clear();
            _sideBody.scrollOffset = Vector2.zero;
            if (!settings) { _sideBody.Add(KeySettingsRows.Build(_lang, false)); return; }
            foreach (VisualElement row in KeySettingsRows.Screen(_lang)) _sideBody.Add(row);
            Strings words = LiveLaunch.Words;
            if (words == null) return;
            foreach (DisplaySetting setting in DisplaySettings.All)
            {
                DisplaySetting each = setting;
                string held = PlayerPrefs.GetString(each.PrefKey, "");
                var values = new System.Collections.Generic.List<string>(DisplaySettings.Offered(each, Application.isMobilePlatform, held)).ToArray();
                var names = new string[values.Length];
                for (int i = 0; i < values.Length; i++) names[i] = words.T(DisplaySettings.NameKey(each, values[i]));
                VisualElement row = KeySettingsRows.Choice(_lang, "row-" + each.Id, each.TitleKey, values, names, each.Has(held) ? held : each.Fallback, v =>
                {
                    if (each == DisplaySettings.Controls && _touch != null) _touch.Choose(v); else PlayerPrefs.SetString(each.PrefKey, v);
                    if (each == DisplaySettings.Quality && v == "auto") PlayerPrefs.DeleteKey(PrefKeys.QualityAuto);
                    // (these two are seen at once, behind the pause)
                    Hacs.Prefs.Comfort.Take(each.PrefKey, v);
                });
                row.Q<Label>(className: "row-title").text = words.T(each.TitleKey).ToUpperInvariant();
                _sideBody.Add(row);
            }
            HudKit.Text(_sideBody.contentContainer, "row-note", W("keys.nextFight"));
            foreach (System.Func<Strings, VisualElement> make in new[] { SettingsScreen.AudioSection, SettingsScreen.HitFeelSection })
            {
                VisualElement section = make?.Invoke(words);
                if (section != null) _sideBody.Add(section);
            }
        }

        private static void Again()
        {
            LiveWatch watch = Watch;
            if (watch != null) watch.NewBout(watch.Seed + 1);
        }

        private void Menu()
        {
            _pauseOpen = false;
            if (LiveGameFlow.Running != null) LiveGameFlow.Running.BackToMenu();
        }

        private void SwitchLanguage()
        {
            if (_live != null) _live.SwitchLanguage();
        }

        private void DrawPanels(LiveWatch watch, LiveJsFrames bout, BattleReading r, bool over)
        {
            HudKit.Show(_pause, _pauseOpen);
            if (_pauseOpen)
            {
                HudKit.Set(_pausedAt, W("hud.pausedAt").Replace("{time}", HudNames.Clock(bout.Status.Time)));
                HudKit.Set(_pauseTitle, Title());
                HudKit.Show(_setup, LiveHud.InSandbox);
                HudKit.Show(_justWatch, watch.Played && !over && !Lessons);
                HudKit.Show(_pauseResult, over && ResultClosed);
                HudKit.Show(_pauseConclude, bout.Hud.VerdictPending && bout.Status.Winner == 0 && !over);
                HudKit.Show(_pauseSkip, Lessons && !over);
                DrawStoryPause();
            }
            bool show = over && !ResultClosed && !_pauseOpen;
            HudKit.Show(_end, show);
            if (!over) { _endDrawn = false; return; }
            if (!show || _endDrawn) return;
            _endDrawn = true;
            bool battle = r != null && r.Battle && r.Over;
            HudKit.Show(_battleFoot, battle);
            HudKit.Show(_duelFoot, !battle);
            HudKit.Show(_chart, battle && !Low);
            HudKit.Show(_tally, battle);
            string leftFelled = battle ? FelledWords.Line(_lang, _leftName, _left) : null, rightFelled = battle ? FelledWords.Line(_lang, _rightName, _right) : null;
            HudKit.Show(_felled, !Low && (leftFelled ?? rightFelled) != null);
            HudKit.Set(_felledLines[0], leftFelled ?? "");
            HudKit.Set(_felledLines[1], rightFelled ?? "");
            HudKit.Show(_felledLines[0], leftFelled != null);
            HudKit.Show(_felledLines[1], rightFelled != null);
            if (battle) DrawBattleEnd(watch, r); else DrawDuelEnd(bout, r);
            Fate(watch, r, battle);
            if (!_counted) Count(watch, battle);
            HudKit.Show(_harder, _offersHarder);
            HudKit.Show(_lesson, _offersLesson);
        }

        // (this bout's end is counted once, whatever draws the panel again: the language switched, the screen built anew)
        private bool _counted, _offersHarder, _offersLesson;

        /// <summary>A battle fought to its end: to a newcomer a harder one is offered; that one fought, the second lesson, which the menu has besides.</summary>
        private void Count(LiveWatch watch, bool battle)
        {
            _counted = true;
            GameRequest asked = GameSession.Current.Request;
            NewcomerPath path = MenuRouter.Newcomer;
            if (!battle || !watch.Played || asked == null || path.Offered == null || asked.Mode != GameModeKeys.Battle && asked.Mode != GameModeKeys.Custom) return;
            path.Fight(asked.Mode == GameModeKeys.Battle ? asked.Key : null);
            PlayerPrefs.Save();
            _offersHarder = path.Offered == NewcomerPath.HarderBattle;
            _offersLesson = path.Offered == null && !path.Done(NewcomerPath.Arms);
        }

        /// <summary>To a man who fought: won or lost, in a word; and to one who lost, the one thing that would have helped, while he has not learnt it.</summary>
        private void Fate(LiveWatch watch, BattleReading r, bool battle)
        {
            bool told = watch.Played && r != null && r.Over && r.Winner != "draw", won = told && r.Winner == r.Corner;
            HudKit.Show(_endFate, told);
            string tip = !told || won || Lessons ? null : battle ? _ordered || !_couldOrder ? null : "tip.orders" : _learnt != null && _learnt.Knows("guard") && _learnt.Knows("stepOut") ? null : "tip.guard";
            HudKit.Show(_endTip, tip != null);
            if (tip != null) HudKit.Set(_endTip, Hands(W(tip)));
            if (!told) return;
            HudKit.Set(_endFate, W(won ? "hud.won" : "hud.lost").ToUpperInvariant());
            _endFate.EnableInClassList("gold", won);
            _endFate.EnableInClassList("bad", !won);
        }

        private string Title()
        {
            GameRequest request = GameSession.Current.Request;
            string title = request?.Title;
            // (a battle card by its own name, in the language now in force: its request may carry only its key)
            if (request != null && request.Mode == GameModeKeys.Battle && request.Key != null && LiveLaunch.Catalog != null && LiveLaunch.Catalog.Battles.TryGetValue(request.Key, out Battle card)) title = card.Title;
            // (a custom battle and the sandbox have no card: named by the menu's own words, in the language now in force)
            if (request != null && request.Mode == GameModeKeys.Custom) return N("Custom Battle");
            if (request != null && request.Mode == GameModeKeys.Sandbox) return W("menu.home.sandbox.title");
            return string.IsNullOrEmpty(title) ? W("paused") : N(title);
        }

        private void DrawBattleEnd(LiveWatch watch, BattleReading r)
        {
            int winner = r.Winner == "draw" ? -1 : (r.Winner == "red") == _leftRed ? 0 : 1;
            string kicker = GameSession.Current.Request?.Kicker;
            HudKit.Set(_endWhen, (string.IsNullOrEmpty(kicker) ? Title() : kicker) + "  \u00b7  " + HudNames.Clock(r.Time));
            HudKit.Set(_endTitle, winner < 0 ? W("hud.drawn") : W("hud.holds").Replace("{side}", winner == 0 ? _leftName : _rightName));
            // (played: the player's own victory in gold)
            _endTitle.EnableInClassList("gold", watch.Played && winner == 0);
            HudKit.Show(_endWhy, true);
            HudKit.Set(_endWhy, _course.Why(_lang, _leftName, _rightName, winner, r.How));
            _chart.Set(_course, _leftRed, m => W("moment." + m.Kind).Replace("{side}", m.Side == 0 ? _leftName : _rightName));
            _tally.Clear();
            VisualElement head = HudKit.Box(_tally, "tally head");
            HudKit.Box(head, "tally-side");
            bool taken = _left.Taken + _right.Taken > 0;
            foreach (string key in new[] { "men", "hud.stillStanding", "killed", "hud.down", taken ? "hud.taken" : null, "hud.fled" }) if (key != null) HudKit.Text(head, "tally-figure", W(key));
            Row(_leftName, _left, _leftRed, taken);
            Row(_rightName, _right, !_leftRed, taken);
            HudKit.Set(_endBest, r.Best == null ? "" : W("hud.mostKills").Replace("{name}", HudNames.Short(N(r.Best))).Replace("{n}", r.BestCount.ToString()));
        }

        private void Row(string name, SideNumbers n, bool red, bool taken)
        {
            VisualElement row = HudKit.Box(_tally, "tally");
            VisualElement side = HudKit.Box(row, "tally-side");
            side.Add(new SideSign(red));
            HudKit.Text(side, "", name);
            foreach (int figure in taken ? new[] { n.Start, n.Fit, n.Dead, n.Wounded, n.Taken, n.Fled } : new[] { n.Start, n.Fit, n.Dead, n.Wounded, n.Fled })
                HudKit.Text(row, figure == 0 ? "tally-figure muted" : "tally-figure", figure.ToString());
        }

        private void DrawDuelEnd(LiveJsFrames bout, BattleReading r)
        {
            LiveBanner banner = bout.Banner;
            HudKit.Set(_endWhen, HudNames.Clock(bout.Status.Time));
            _endTitle.EnableInClassList("gold", false);
            HudKit.Set(_endTitle, banner.battle ? W("hud.drawn") : HudWords.Wins(_lang, banner.kind, HudNames.Short(N(banner.name))));
            WoundReading w = r != null ? r.Wound : null;
            HudKit.Set(_endWhy, w == null ? "" : DuelWhy.Line(_lang, w.How, w.Part, w.BledOut, w.Seconds, w.Bleeding));
            HudKit.Show(_endWhy, w != null);
            HudKit.Set(_endBest, "");
        }
    }
}
