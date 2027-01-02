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
            // (-hacsFrom SECONDS: the night begun that far in, for a still of a moment of it: the searcher's torch in the yard, the tide half up)
            int fromAt = Array.IndexOf(args, "-hacsFrom");
            StoryHost.From = fromAt >= 0 && fromAt + 1 < args.Length ? double.Parse(args[fromAt + 1], CultureInfo.InvariantCulture) : 0;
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
            // (-hacsWho father|daughter: the card's question answered, the first of them where none is named; the night is made anew as him)
            if (view.Choose != null && view.Choose.Length > 0)
            {
                int whoAt = Array.IndexOf(args, "-hacsWho");
                string who = whoAt >= 0 && whoAt + 1 < args.Length ? args[whoAt + 1] : view.Choose[0];
                if (Array.IndexOf(view.Choose, who) < 0) throw new InvalidOperationException("-hacsWho " + who + ": the story has " + string.Join(", ", view.Choose));
                StoryHost.Wire.RequestWho(who);
                yield return Until(() => StoryHost.Wire.Current != null && StoryHost.Wire.Current.Choose == null || live.Failure != null, 60, "the night made anew as " + who);
                if (live.Failure != null) throw new InvalidOperationException(live.Failure);
                yield return new WaitForSecondsRealtime(3f);
                view = StoryHost.Wire.Current;
                Line("played: " + who);
            }
            // (-hacsPut x:z[:floor[:yaw]]: the player stood there on his feet, for stills of a place no proven walk leads to; he was put there, and the log and the still say so)
            int putAt = Array.IndexOf(args, "-hacsPut");
            if (putAt >= 0 && putAt + 1 < args.Length)
            {
                string[] p = args[putAt + 1].Split(':');
                double At(int k) => k < p.Length ? double.Parse(p[k], CultureInfo.InvariantCulture) : 0;
                StoryHost.Wire.RequestPut(new[] { At(0), At(1), At(2), At(3) });
                yield return new WaitForSecondsRealtime(6f);
                LivePlayer me = live.Shown != null ? live.Shown.Player : null;
                Line("PUT, not walked: asked " + args[putAt + 1] + (me != null ? string.Format(CultureInfo.InvariantCulture, ", he is at {0:F1}, {1:F1}", me.MeX, me.MeZ) : ""));
                view = StoryHost.Wire.Current;
                yield return Shot("story-put");
            }
            Line("started: " + view.Story + ", in " + view.Area + ", bell " + view.Bell + "/" + view.Bells + ", light on him " + view.Lit.ToString("F2", CultureInfo.InvariantCulture));
            yield return Shot("story-00");
            // (-hacsView NAME=ex,ey,ez,ax,ay,az[,fov]: the place from any eye, in its own plan's numbers as it is drawn: east, height, north)
            yield return NamedViews("view");
            // (-hacsHold, the kept editor only: the live tuner answers from here on, while the night plays and its stills are taken and after, until it lets go: unity/Docs~/lead/live-tune.md. It was
            // asked only when the seconds were over: with -hacsSeconds 75000 never, and by itself after a minute and more.)
            bool hold = Array.IndexOf(args, "-hacsHold") >= 0;
            if (hold) StartCoroutine(StoryTuner(live));
            // (the frames of the story timed as a battle's are: uncapped, after 3 s of warm-up, and none while a still is taken)
            _noVsync = true;
            _frames.Clear();
            double began = Time.realtimeSinceStartupAsDouble, timedFrom = began + 3;
            if (!stand)
            {
                live.Pad.Keys.Press("w", began);
                live.Pad.Keys.Press("shift", began);
            }
            int still = 0;
            string area = view.Area;
            while (Time.realtimeSinceStartupAsDouble - began < seconds && !(hold && LiveHold.Release))
            {
                while (Time.realtimeSinceStartupAsDouble < timedFrom) yield return null;
                _sampling = true;
                yield return new WaitForSecondsRealtime(every);
                _sampling = false;
                if (live.Failure != null) throw new InvalidOperationException(live.Failure);
                view = StoryHost.Wire.Current;
                still += 1;
                Line(string.Format(CultureInfo.InvariantCulture, "{0:F0} s: in {1}, light {2:F2}{3}{4}{5}", Time.realtimeSinceStartupAsDouble - began, view.Area, view.Lit, view.Hunted ? ", hunted" : "",
                    view.Down ? ", down" : "", view.Prompt != null ? ", at hand: " + string.Join(" ", view.Prompt) : ""));
                area = view.Area;
                yield return Shot("story-" + still.ToString("00", CultureInfo.InvariantCulture));
                timedFrom = Time.realtimeSinceStartupAsDouble + 0.5;
            }
            var sorted = new List<float>(_frames);
            sorted.Sort();
            Line(string.Format(CultureInfo.InvariantCulture, "frames: {0}; frame time ms: p50 {1}, p95 {2}, p99 {3}, max {4}", sorted.Count, Ms(sorted, 0.5), Ms(sorted, 0.95), Ms(sorted, 0.99),
                sorted.Count > 0 ? sorted[sorted.Count - 1].ToString("F2", CultureInfo.InvariantCulture) : "n/a"));
            Line("quality " + QualitySettings.names[QualitySettings.GetQualityLevel()] + ", " + Screen.width + "x" + Screen.height + ", vsync " + QualitySettings.vSyncCount + ", men " + (live.Shown != null ? live.Viewer?.Source?.FighterCount ?? 0 : 0));
            Line("the log: exceptions " + _exceptions + ", errors " + _errors + ", warnings " + _warnings + (_thrown.Count > 0 ? "; thrown: " + string.Join(" | ", _thrown) : ""));
            foreach (var warned in _warned) Line("  warned " + warned.Value + " times: " + warned.Key);
            int walkAt = Array.IndexOf(args, "-hacsWalk");
            if (walkAt >= 0 && walkAt + 1 < args.Length) yield return Walk(live, args[walkAt + 1]);
            double ended = Time.realtimeSinceStartupAsDouble;
            if (!stand)
            {
                live.Pad.Keys.Release("w", ended);
                live.Pad.Keys.Release("shift", ended);
            }
            // (the seconds over: the night held for the tuner's knobs and stills until it lets go)
            if (hold)
            {
                // (The night itself stands still, not only the walk: its playback stopped, and the tuner's pace, clock and play given to it, as a held battle's are. The men walked on between two stills.)
                BattleViewer viewer = live.Viewer;
                if (viewer != null) viewer.Playback.Playing = false;
                Line("held: the story " + _story + " at " + (viewer != null ? "a standstill" : "its own pace: no viewer"));
                while (!LiveHold.Release) yield return null;
                if (live.Viewer != null) live.Viewer.Playback.Playing = true;
            }
            live.Pad.Steer = null;
            Line(StoryHost.StepsLine() ?? "[story] no step came to the ear");
            Line("ended in " + area + ", deaths " + StoryHost.Wire.Current.Deaths + ", bouts " + StoryHost.Wire.Current.Bouts);
        }

        // The live tuner asked every frame of a story held for it (LiveHold), until it lets go. "call" Hacs.Viewer.Showcase.LiveHold.Stop stands the night still, Run lets it go on.
        private IEnumerator StoryTuner(LiveWatch live)
        {
            LiveHold.Release = false;
            LiveHold.Pace = pace => { if (live.Viewer != null) live.Viewer.Playback.SetSpeed(pace); };
            LiveHold.Clock = dt => live.FixedDt = dt;
            LiveHold.Playing = on => { if (live.Viewer != null) live.Viewer.Playback.Playing = on; };
            LiveHold.Held = true;
            Line("the tuner is listened to from here on");
            string release = System.IO.Path.Combine(Application.dataPath, "..", "Live", "tune", "release");
            while (!LiveHold.Release)
            {
                LiveHold.Stepped();
                try { LiveHold.Tick?.Invoke(); }
                catch (Exception e) { Line("the tuner threw: " + e); }
                if (Time.frameCount % 30 == 0 && System.IO.File.Exists(release)) { System.IO.File.Delete(release); LiveHold.Release = true; }
                yield return null;
            }
            LiveHold.Held = false;
        }

        /// <summary>
        /// (12-25) A way walked in the drawn game by a list of steps, comma by comma (-hacsWalk "..."): a link's name walks its proof points in the place's data
        /// (a leading '-' walks them backward); "to:E:N" goes to a point; "run", "walk", "creep" set the pace of what follows; "act" waits for something at hand and
        /// uses it; "dark" waits until the light is off him; "unseen" (or "unseen:S") waits until nobody of the watch would see him at the next point, at most S s (90),
        /// and fails saying who still would; "careful" does that before every point from then on ("bold" ends it); "wait:S"; "shot:NAME" takes a still. Each step is written with where he is, the light on him and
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
                    foreach (Hacs.Sim.Foundation.DataNode p in walk["points"].Items) points.Add(Hacs.Story.StorySpace.Ground(p[0].Number(), p[1].Number()));
                    walks[walk["link"].Text()] = points;
                }
            }
            string pace = "walk";
            bool hunted = false, crept = false, careful = false;
            int shots = 0;
            double filmed = Time.realtimeSinceStartupAsDouble;
            Line("walk: " + script);
            // every step's points first, so that "unseen" can ask about the point that comes after it
            string[] steps = script.Split(',');
            var ways = new List<double[]>[steps.Length];
            for (int n = 0; n < steps.Length; n++)
            {
                string step = steps[n] = steps[n].Trim();
                if (step.StartsWith("to:"))
                {
                    string[] at = step.Split(':');
                    ways[n] = new List<double[]> { Hacs.Story.StorySpace.Ground(double.Parse(at[1], CultureInfo.InvariantCulture), double.Parse(at[2], CultureInfo.InvariantCulture)) };
                }
                else if (step.Length > 0 && step != "run" && step != "walk" && step != "creep" && step != "careful" && step != "bold" && step != "act" && step != "dark"
                    && !step.StartsWith("wait:") && !step.StartsWith("shot") && !step.StartsWith("unseen"))
                {
                    bool back = step[0] == '-';
                    string name = back ? step.Substring(1) : step;
                    if (!walks.TryGetValue(name, out List<double[]> points)) { Line("walk FAILED: no proof walk for the link " + name); yield break; }
                    ways[n] = new List<double[]>(points);
                    if (back) ways[n].Reverse();
                }
            }
            for (int n = 0; n < steps.Length; n++)
            {
                string step = steps[n];
                if (step.Length == 0) continue;
                if (step == "run" || step == "walk" || step == "creep") { pace = step; continue; }
                if (step == "careful" || step == "bold") { careful = step == "careful"; continue; }
                if (step.StartsWith("wait:")) { yield return new WaitForSecondsRealtime(float.Parse(step.Substring(5), CultureInfo.InvariantCulture)); }
                else if (step.StartsWith("shot")) { yield return Shot("walk-" + (shots++).ToString("00", CultureInfo.InvariantCulture) + (step.Length > 5 ? "-" + step.Substring(5) : "")); }
                else if (step.StartsWith("unseen"))
                {
                    double[] next = null;
                    for (int k = n + 1; k < steps.Length && next == null; k++) if (ways[k] != null && ways[k].Count > 0) next = ways[k][0];
                    if (next == null) { Line("walk FAILED at unseen: no point comes after it"); yield break; }
                    string why = null;
                    yield return Unseen(next, step.Length > 7 ? double.Parse(step.Substring(7), CultureInfo.InvariantCulture) : 90, w => why = w);
                    if (why != null) { Line("walk FAILED at unseen: " + why); yield break; }
                }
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
                double[] last = null;
                foreach (double[] point in ways[n] ?? new List<double[]>())
                {
                    if (careful)
                    {
                        string why = null;
                        live.Pad.Keys.Release("w", live.Now);
                        yield return Unseen(point, 90, w => why = w);
                        if (why != null) { Line("walk FAILED, careful: " + why); live.Pad.Steer = null; yield break; }
                    }
                    double from = Time.realtimeSinceStartupAsDouble, far = double.MaxValue, movedAt = from;
                    double[] was = null;
                    BattleHud.QuietAsked = crept = pace == "creep";
                    live.Pad.Keys.Press("w", live.Now);
                    if (pace == "run") live.Pad.Keys.Press("shift", live.Now); else live.Pad.Keys.Release("shift", live.Now);
                    while (true)
                    {
                        LivePlayer me = live.Shown != null ? live.Shown.Player : null;
                        StoryView now = StoryHost.Wire.Current;
                        if (me != null)
                        {
                            // (seen in the editor: the man's own z and the heading the keys go by are both the place's north, as its data is written)
                            double x = me.MeX, z = me.MeZ;
                            far = Math.Sqrt((x - point[0]) * (x - point[0]) + (z - point[1]) * (z - point[1]));
                            if (last == null) last = new[] { x, z };
                            // He is steered along the line from the last point to this one, two metres ahead of where he is on it: a man who overshoots a
                            // corner comes back to the way and does not cut across beside a stair (seen: a runner pressed into the flank of the den's steps).
                            double lx = point[0] - last[0], lz = point[1] - last[1], length = Math.Sqrt(lx * lx + lz * lz);
                            double ax = point[0], az = point[1];
                            if (length > 0.5)
                            {
                                double along = Math.Max(0, Math.Min(length, ((x - last[0]) * lx + (z - last[1]) * lz) / length + 2.0));
                                ax = last[0] + lx * along / length; az = last[1] + lz * along / length;
                            }
                            live.Pad.Steer = new[] { x, z, ax, az };
                            if (was == null || Math.Sqrt((x - was[0]) * (x - was[0]) + (z - was[1]) * (z - was[1])) > 0.4) { was = new[] { x, z }; movedAt = Time.realtimeSinceStartupAsDouble; }
                            if (Time.realtimeSinceStartupAsDouble - movedAt > 15)
                            {
                                Line(string.Format(CultureInfo.InvariantCulture, "walk FAILED: he stands stuck at {0:F1}, {1:F1} in {2}, {3:F1} m short of {4}, {5}: no step for 15 s", x, z, now.Area, far, point[0], point[1]));
                                live.Pad.Keys.Release("w", live.Now); live.Pad.Keys.Release("shift", live.Now); live.Pad.Steer = null;
                                yield break;
                            }
                        }
                        if (now.Hunted && !hunted) Line("walk: the watch has him: " + WatchLog());
                        hunted |= now.Hunted;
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
                    last = point;
                }
                live.Pad.Keys.Release("w", live.Now);
                live.Pad.Keys.Release("shift", live.Now);
                StoryView view = StoryHost.Wire.Current;
                Line(string.Format(CultureInfo.InvariantCulture, "walk: {0} done, in {1}, light {2:F2}{3}", step, view.Area, view.Lit, view.Hunted ? ", hunted" : ""));
            }
            live.Pad.Steer = null;
            StoryHost.Wire.Ask = null;
            StoryView end = StoryHost.Wire.Current;
            Line("walk DONE: in " + end.Area + ", open " + (end.Open != null ? string.Join(" ", end.Open) : "") + (hunted ? ", seen and hunted on the way" : ", never seen by the watch"));
        }

        // The minds' last changes ("time id from>to why"), read across the threads for the proof's line: what there is, or why not.
        private static string WatchLog()
        {
            try
            {
                var game = Hacs.Viewer.CSharpSim.Data.Stage as StoryGame;
                string[] log = game.Run.Stage.Minds.Log.ToArray();
                return string.Join("; ", log, Math.Max(0, log.Length - 4), Math.Min(4, log.Length));
            }
            catch (Exception e) { return "(not read: " + e.Message + ")"; }
        }

        /// <summary>
        /// Waits until nobody of the watch would see him at a point as he carries himself now (the story's own rule: light there, each man's distance, facing and
        /// line), three answers running; after `limit` seconds gives up and says who still would.
        /// </summary>
        private IEnumerator Unseen(double[] point, double limit, Action<string> failed)
        {
            double from = Time.realtimeSinceStartupAsDouble;
            StoryHost.Wire.Ask = new[] { point[0], point[1] };
            int clear = 0;
            string last = "no answer came";
            while (clear < 3)
            {
                yield return new WaitForSecondsRealtime(0.25f);
                StoryView now = StoryHost.Wire.Current;
                if (now != null && now.AskedAt != null && now.AskedAt[0] == point[0] && now.AskedAt[1] == point[1])
                {
                    if (now.Asked == null) clear += 1; else { clear = 0; last = now.Asked; }
                }
                if (Time.realtimeSinceStartupAsDouble - from > limit)
                {
                    failed(string.Format(CultureInfo.InvariantCulture, "after {0:F0} s the point {1}, {2} is still watched: {3}", limit, point[0], point[1], last));
                    break;
                }
            }
            if (clear >= 3) Line(string.Format(CultureInfo.InvariantCulture, "walk: unseen at {0}, {1} after {2:F0} s", point[0], point[1], Time.realtimeSinceStartupAsDouble - from));
            StoryHost.Wire.Ask = null;
        }
    }
}
