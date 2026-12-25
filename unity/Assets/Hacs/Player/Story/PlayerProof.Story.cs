// The story's proof (-hacsProof <dir> -hacsStory <id> [-hacsStills s] [-hacsSeconds n]): the story begun by the menu's own door, from its
// beginning and keeping no save; a still where he stands at the start; then the man walked by the keys a player has (W held, Shift to run),
// a still every so many seconds, for so long. What he meets he meets: a shut gate stops him, an edge drops him, the watch sees him.
using System;
using System.Collections;
using System.Globalization;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Story;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hacs.Player
{
    public sealed partial class PlayerProof
    {
        private string _story;

        private IEnumerator StoryBody()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            float seconds = 75f, every = _stillEvery > 0f ? _stillEvery : 6f;
            int secs = Array.IndexOf(args, "-hacsSeconds");
            if (secs >= 0 && secs + 1 < args.Length) float.TryParse(args[secs + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
            bool stand = Array.IndexOf(args, "-hacsStand") >= 0;
            Line("the story '" + _story + "': begun by the menu's door; " + (stand ? "he stands" : "W and Shift held") + " for " + seconds + " s, a still every " + every + " s");
            LiveGameFlow.ReturnAfterEnd = -1f;
            GameSession session = GameSession.Current;
            MenuRouter router = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && (router = UnityEngine.Object.FindAnyObjectByType<MenuRouter>()) != null && router.Backdrop != null, 60, "the menu's router");
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("story-menu");
            StoryHost.Keeps = false;
            StoryHost.Fresh = true;
            if (!MenuRouter.StartGame(StoryHost.Request(_story, true))) throw new InvalidOperationException("the story '" + _story + "' was refused");
            yield return Until(() => session.Phase != GamePhase.Loading, 600, "loading the story");
            if (session.Phase != GamePhase.Playing) throw new InvalidOperationException("after loading, " + session.Phase + (session.Outcome != null ? " (" + session.Outcome + ")" : ""));
            LiveWatch live = LiveGameFlow.Running?.Watch;
            if (live == null) throw new InvalidOperationException("no live watch in the live scene");
            _live = live;
            yield return new WaitForSecondsRealtime(4f);
            if (live.Failure != null) throw new InvalidOperationException(live.Failure);
            StoryView view = StoryHost.Wire.Current;
            if (view == null) throw new InvalidOperationException("the story's game published no card");
            Line("started: " + view.Story + ", in " + view.Area + ", bell " + view.Bell + "/" + view.Bells + ", light on him " + view.Lit.ToString("F2", CultureInfo.InvariantCulture));
            yield return Shot("story-00");
            double began = Time.realtimeSinceStartupAsDouble;
            if (!stand)
            {
                live.Pad.Keys.Press("w", began);
                live.Pad.Keys.Press("shift", began);
            }
            int still = 0;
            string area = view.Area;
            while (Time.realtimeSinceStartupAsDouble - began < seconds)
            {
                yield return new WaitForSecondsRealtime(every);
                if (live.Failure != null) throw new InvalidOperationException(live.Failure);
                view = StoryHost.Wire.Current;
                still += 1;
                Line(string.Format(CultureInfo.InvariantCulture, "{0:F0} s: in {1}, light {2:F2}{3}{4}{5}", Time.realtimeSinceStartupAsDouble - began, view.Area, view.Lit, view.Hunted ? ", hunted" : "",
                    view.Down ? ", down" : "", view.Prompt != null ? ", at hand: " + string.Join(" ", view.Prompt) : ""));
                area = view.Area;
                yield return Shot("story-" + still.ToString("00", CultureInfo.InvariantCulture));
            }
            double ended = Time.realtimeSinceStartupAsDouble;
            if (!stand)
            {
                live.Pad.Keys.Release("w", ended);
                live.Pad.Keys.Release("shift", ended);
            }
            // (-hacsHold, the kept editor only: the night held for the live tuner's knobs and stills until it lets go; unity/Docs~/lead/live-tune.md)
            if (Array.IndexOf(args, "-hacsHold") >= 0)
            {
                LiveHold.Release = false;
                LiveHold.Held = true;
                Line("held: the story " + _story);
                string release = System.IO.Path.Combine(Application.dataPath, "..", "Live", "tune", "release");
                while (!LiveHold.Release)
                {
                    try { LiveHold.Tick?.Invoke(); }
                    catch (Exception e) { Line("the tuner threw: " + e); }
                    if (Time.frameCount % 30 == 0 && System.IO.File.Exists(release)) { System.IO.File.Delete(release); LiveHold.Release = true; }
                    yield return null;
                }
                LiveHold.Held = false;
            }
            Line(StoryHost.StepsLine() ?? "[story] no step came to the ear");
            Line("ended in " + area + ", deaths " + StoryHost.Wire.Current.Deaths + ", bouts " + StoryHost.Wire.Current.Bouts);
        }
    }
}
