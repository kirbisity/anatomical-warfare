using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// The quality "auto" measured on the fight itself (<see cref="AutoQuality"/>): play under forty frames a second takes the picture one step down, and back where that does not help. From high to medium at
    /// once; to low, which draws with another pipeline, from the next fight. Nothing is said in the fight: Settings tells which step it is. A crowd of hundreds is no measure: there
    /// the men cost, not the picture.
    /// </summary>
    public sealed partial class BattleHud
    {
        private const int MostMeasured = 160;
        private static readonly bool SlowAsked = System.Array.IndexOf(EditorArgs.Get(), AutoQuality.SlowArg) >= 0;
        private AutoQuality.Watch _measure;

        // (a screen of 30 pictures a second, or a game told to draw no more, shows nothing of what the picture costs)
        private static bool HeldBack => Screen.currentResolution.refreshRateRatio.value < 50 || Application.targetFrameRate > 0 && Application.targetFrameRate < 50;

        private void MeasureQuality(LiveWatch watch, LiveJsFrames bout)
        {
            if (!ShowcaseQuality.Choice.Auto || _measure != null && _measure.Done || bout.FighterCount > MostMeasured || PauseOpen || _photo || watch.Replay != null
                || !watch.Viewer.Playback.Playing || !SlowAsked && (HeldBack || !LiveKeyboard.Focused())) return;
            _measure ??= SlowAsked ? new AutoQuality.Watch(null, AutoQuality.High) : ShowcaseQuality.AutoKept();
            // (-hacsSlowPicture: frames counted as a thirtieth of a second, and a step lower as a fiftieth, to see the step down on a machine that is quick)
            if (!_measure.Frame(!SlowAsked ? Time.unscaledDeltaTime : _measure.OnTrial ? 1 / 50.0 : 1 / 30.0)) return;
            // (a medium picture still on trial is not remembered: a fight that ends too soon has shown nothing)
            if (!_measure.OnTrial || _measure.Step == AutoQuality.Low) { PlayerPrefs.SetString(PrefKeys.QualityAuto, _measure.Kept); PlayerPrefs.Save(); }
            Debug.Log("[quality] auto: " + _measure.Kept);
            QualityChoice now = ShowcaseQuality.Choice;
            if (now.Quality == LookQuality.Low || _measure.Step == AutoQuality.Low || !QualityRules.Parse(_measure.Step, out LookQuality step) || step == now.Quality) return;
            now.Quality = step;
            ShowcaseQuality.Choice = now;
            ShowcaseDirector.ApplyProfileNow();
        }
    }
}
