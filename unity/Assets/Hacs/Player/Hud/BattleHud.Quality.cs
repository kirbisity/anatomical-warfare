using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// The quality "auto" measured on the fight itself (<see cref="AutoQuality"/>): a stretch of play under forty frames a second takes the picture one step down. From high to medium at
    /// once; to low, which draws with another pipeline, from the next fight. Nothing is said in the fight: Settings tells which step it is. A crowd of hundreds is no measure: there
    /// the men cost, not the picture.
    /// </summary>
    public sealed partial class BattleHud
    {
        private const int MostMeasured = 160;
        private static readonly bool SlowAsked = System.Array.IndexOf(EditorArgs.Get(), AutoQuality.SlowArg) >= 0;
        private AutoQuality.Meter _meter = new AutoQuality.Meter();

        private void MeasureQuality(LiveWatch watch, LiveJsFrames bout)
        {
            if (_meter == null || !ShowcaseQuality.Choice.Auto || bout.FighterCount > MostMeasured || PauseOpen || _photo || watch.Replay != null
                || !watch.Viewer.Playback.Playing || !SlowAsked && !LiveKeyboard.Focused()) return;
            // (-hacsSlowPicture: every frame counted as a thirtieth of a second, to see the step down on a machine that is quick)
            _meter.Frame(SlowAsked ? 1 / 30.0 : Time.unscaledDeltaTime);
            if (!_meter.Done) return;
            bool slow = _meter.Slow;
            _meter = null;   // (once a fight's scene)
            QualityChoice now = ShowcaseQuality.Choice;
            if (!slow || now.Quality == LookQuality.Low) return;
            string step = AutoQuality.Lower(now.Quality == LookQuality.High ? AutoQuality.High : AutoQuality.Medium);
            PlayerPrefs.SetString(PrefKeys.QualityAuto, step);
            PlayerPrefs.Save();
            Debug.Log("[quality] auto: a fight stayed under " + AutoQuality.Least + " frames a second; from " + now.Quality + " to " + step);
            if (step != AutoQuality.Medium) return;
            now.Quality = LookQuality.Medium;
            ShowcaseQuality.Choice = now;
            ShowcaseDirector.ApplyProfileNow();
        }
    }
}
