// The story's proof (-hacsProof <dir> -hacsStory <id> [-hacsStills s] [-hacsSeconds n]): the story begun by the menu's own door, from its
// beginning and keeping no save; a still where he stands at the start; then the man walked by the keys a player has (W held, Shift to run),
// a still every so many seconds, for so long. What he meets he meets: a shut gate stops him, an edge drops him, the watch sees him.
using System;
using System.Collections;
using System.Collections.Generic;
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
            int walkAt = Array.IndexOf(args, "-hacsWalk");
            if (walkAt >= 0 && walkAt + 1 < args.Length) yield return Walk(live, args[walkAt + 1]);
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
            live.Pad.Steer = null;
            Line(StoryHost.StepsLine() ?? "[story] no step came to the ear");
            Line("ended in " + area + ", deaths " + StoryHost.Wire.Current.Deaths + ", bouts " + StoryHost.Wire.Current.Bouts);
        }
    
        /// <summary>
        /// (12-25) A way walked in the drawn game by a list of steps, comma by comma (-hacsWalk "..."): a link's name walks its proof points in the place's data
        /// (a leading '-' walks them backward); "to:E:N" goes to a point; "run", "walk", "creep" set the pace of what follows; "act" waits for something at hand and
        /// uses it; "dark" waits until the light is off him; "wait:S"; "shot:NAME" takes a still. Each step is written with where he is, the light on him and
        /// whether he is hunted; at the end, whether he was ever hunted and which doors stand open. He is steered by LivePad.Steer: forward is toward the point.
        /// </summary>
        private IEnumerator Walk(LiveWatch live, string script)
        {
            Hacs.Sim.Foundation.DataFolder content = Hacs.Sim.Foundation.DataFolder.Content();
            var walks = new Dictionary<string, List<double[]>>();
            var files = new List<string> { "place.json" };
            files.AddRange(Hacs.Story.StoryPlace.Parts());
            foreach (string file in files)
            {
                string path = "stories/" + _story + "/" + file;
                if (!content.Has(path)) continue;
                Hacs.Sim.Foundation.DataNode root = content.Parse(path);
                if (!root.Has("proof") || !root["proof"].Has("walks")) continue;
                foreach (Hacs.Sim.Foundation.DataNode walk in root["proof"]["walks"].Items)
                {
                    var points = new List<double[]>();
                    foreach (Hacs.Sim.Foundation.DataNode p in walk["points"].Items) points.Add(new[] { p[0].Number(), p[1].Number() });
                    walks[walk["link"].Text()] = points;
                }
            }
            string pace = "walk";
            bool hunted = false, seen = false, crept = false;
            int shots = 0;
            double filmed = Time.realtimeSinceStartupAsDouble;
            Line("walk: " + script);
            foreach (string raw in script.Split(','))
            {
                string step = raw.Trim();
                if (step.Length == 0) continue;
                var way = new List<double[]>();
                if (step == "run" || step == "walk" || step == "creep") { pace = step; continue; }
                if (step.StartsWith("wait:")) { yield return new WaitForSecondsRealtime(float.Parse(step.Substring(5), CultureInfo.InvariantCulture)); }
                else if (step.StartsWith("shot")) { yield return Shot("walk-" + (shots++).ToString("00", CultureInfo.InvariantCulture) + (step.Length > 5 ? "-" + step.Substring(5) : "")); }
                else if (step == "dark")
                {
                    double from = Time.realtimeSinceStartupAsDouble;
                    while (StoryHost.Wire.Current.Lit >= 0.5 && Time.realtimeSinceStartupAsDouble - from < 40) yield return null;
                }
                else if (step == "act")
                {
                    double from = Time.realtimeSinceStartupAsDouble;
                    while (StoryHost.Wire.Current.Prompt == null && Time.realtimeSinceStartupAsDouble - from < 6) yield return null;
                    if (StoryHost.Wire.Current.Prompt == null) { Line("walk FAILED at act: nothing at hand"); yield break; }
                    Line("walk: act on " + string.Join(" ", StoryHost.Wire.Current.Prompt));
                    StoryHost.Wire.RequestAct();
                    yield return new WaitForSecondsRealtime(1.5f);
                }
                else if (step.StartsWith("to:"))
                {
                    string[] at = step.Split(':');
                    way.Add(new[] { double.Parse(at[1], CultureInfo.InvariantCulture), double.Parse(at[2], CultureInfo.InvariantCulture) });
                }
                else
                {
                    bool back = step[0] == '-';
                    string name = back ? step.Substring(1) : step;
                    if (!walks.TryGetValue(name, out List<double[]> points)) { Line("walk FAILED: no proof walk for the link " + name); yield break; }
                    way.AddRange(points);
                    if (back) way.Reverse();
                }
                foreach (double[] point in way)
                {
                    double from = Time.realtimeSinceStartupAsDouble, far = double.MaxValue;
                    if (pace == "creep" && !crept) { live.Pad.Keys.PressAction(Hacs.Game.Host.FightAction.WalkMode, live.Now); crept = true; yield return null; live.Pad.Keys.ReleaseAction(Hacs.Game.Host.FightAction.WalkMode, live.Now); }
                    if (pace != "creep" && crept) { live.Pad.Keys.PressAction(Hacs.Game.Host.FightAction.WalkMode, live.Now); crept = false; yield return null; live.Pad.Keys.ReleaseAction(Hacs.Game.Host.FightAction.WalkMode, live.Now); }
                    live.Pad.Keys.Press("w", live.Now);
                    if (pace == "run") live.Pad.Keys.Press("shift", live.Now); else live.Pad.Keys.Release("shift", live.Now);
                    while (true)
                    {
                        LivePlayer me = live.Shown != null ? live.Shown.Player : null;
                        if (me != null)
                        {
                            double x = me.MeX, z = Hacs.Sim.SimSpace.Plan(me.MeZ);
                            // (the pad's plan is the camera's: its z the drawn world's turned over, LivePad.StepOn; the place's north is the drawn z)
                            double north = -point[1];
                            far = Math.Sqrt((x - point[0]) * (x - point[0]) + (z - north) * (z - north));
                            live.Pad.Steer = new[] { x, z, point[0], north };
                        }
                        StoryView now = StoryHost.Wire.Current;
                        hunted |= now.Hunted;
                        seen |= now.Seen != null && now.Seen.Length > 0;
                        if (far < 0.7) break;
                        if (now.Down) { Line("walk FAILED: he is down on the way to " + point[0] + ", " + point[1]); live.Pad.Keys.Release("w", live.Now); live.Pad.Steer = null; yield break; }
                        if (Time.realtimeSinceStartupAsDouble - from > 180)
                        {
                            Line(string.Format(CultureInfo.InvariantCulture, "walk FAILED: {0:F1} m short of {1}, {2} after 180 s, in {3}", far, point[0], point[1], now.Area));
                            live.Pad.Keys.Release("w", live.Now); live.Pad.Keys.Release("shift", live.Now); live.Pad.Steer = null;
                            yield break;
                        }
                        if (Time.realtimeSinceStartupAsDouble - filmed > Mathf.Max(2f, _stillEvery > 0f ? _stillEvery : 6f))
                        {
                            filmed = Time.realtimeSinceStartupAsDouble;
                            yield return Shot("walk-" + (shots++).ToString("00", CultureInfo.InvariantCulture));
                        }
                        yield return null;
                    }
                }
                live.Pad.Keys.Release("w", live.Now);
                live.Pad.Keys.Release("shift", live.Now);
                StoryView view = StoryHost.Wire.Current;
                Line(string.Format(CultureInfo.InvariantCulture, "walk: {0} done, in {1}, light {2:F2}{3}", step, view.Area, view.Lit, view.Hunted ? ", hunted" : ""));
            }
            live.Pad.Steer = null;
            StoryView end = StoryHost.Wire.Current;
            Line("walk DONE: in " + end.Area + ", open " + (end.Open != null ? string.Join(" ", end.Open) : "") + (hunted ? ", hunted on the way" : ", never hunted") + (seen ? ", seen" : ", never seen"));
        }
    }
}
