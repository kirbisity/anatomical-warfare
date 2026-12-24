using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>The crowd's close men (<see cref="CloseMen"/>) looked at and timed: the same stopped moment with them and without.</summary>
    public sealed partial class PlayerProof
    {
        /// <summary>
        /// -hacsWalk closemen-KEY (-hacsKitLooks ashigaru/*,archer/*; -hacsKitsAt 12): the battle stopped, and of each outfit a crowd man on his feet from four places, close and as the crowd was;
        /// one of them half way between the two; then the frame's time with the close men and without, in turns.
        /// </summary>
        private IEnumerator WalkCloseMen(string key)
        {
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            string Asked(string name, string other) { int at = System.Array.IndexOf(args, name); return at >= 0 && at + 1 < args.Length ? args[at + 1] : other; }
            yield return new WaitForSeconds(float.Parse(Asked("-hacsKitsAt", "12"), CultureInfo.InvariantCulture));
            yield return Step(key + ": close men", CloseStills(key, Asked("-hacsKitLooks", "ashigaru/*").Split(',')), null);
            yield return Home();
        }

        private IEnumerator CloseStills(string key, string[] looks)
        {
            BattleViewer viewer = Watched;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(viewer != null && director != null, "no battle to look at");
            Expect(BodyRenderer.CloseOn, "no close men asked for");
            viewer.Playback.Playing = false;
            var screens = new List<VisualElement>();
            foreach (UIDocument screen in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (screen.rootVisualElement != null) { screens.Add(screen.rootVisualElement); screen.rootVisualElement.style.display = DisplayStyle.None; }
            int most = BodyRenderer.CloseMost, found = 0;
            try
            {
                foreach (string look in looks)
                {
                    if (!KitCheck.TryTake(look, i => viewer.Bodies.CrowdMan(i) ? KitCheck.Stands(i) : 0, kitted: false)) continue;
                    found++;
                    string of = key + "-" + look.Split('/')[0];
                    foreach ((string from, int side) in new[] { ("stand", 25), ("stand", 190), ("near", 25), ("near", 100) })
                    {
                        if (from == "near") KitCheck.Near(); else KitCheck.Whole();
                        KitCheck.Look(side);
                        foreach (bool close in new[] { true, false })
                        {
                            BodyRenderer.CloseMost = close ? most : 0;
                            yield return KitShot(of + "-" + from + side + (close ? "-close" : "-crowd"));
                        }
                        BodyRenderer.CloseMost = most;
                    }
                    BodyRenderer.CloseHeld = 0.5f;
                    yield return KitShot(of + "-near100-half");
                    BodyRenderer.CloseHeld = -1f;
                    Line("close men, " + of + ": " + viewer.Bodies.CloseDrawn + " drawn, " + viewer.Bodies.CloseCalls + " calls");
                }
                yield return CloseTurns(viewer, most);
                Note(found + " of " + looks.Length + " outfits found standing");
            }
            finally
            {
                BodyRenderer.CloseMost = most;
                BodyRenderer.CloseHeld = -1f;
                foreach (VisualElement screen in screens) screen.style.display = StyleKeyword.Null;
                director.Holding = false;
                viewer.Playback.Playing = true;
            }
        }

        private IEnumerator CloseTurns(BattleViewer viewer, int most)
        {
            int vsync = QualitySettings.vSyncCount, rate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var frames = new[] { new List<float>(), new List<float>() };
            for (int round = 0; round < 24; round++)
                for (int way = 0; way < 2; way++)
                {
                    BodyRenderer.CloseMost = way == 0 ? most : 0;
                    // (the fade over, and the frames in hand from the way before)
                    yield return new WaitForSecondsRealtime(0.3f);
                    for (int f = 0; f < 30; f++) { yield return null; frames[way].Add(Time.unscaledDeltaTime * 1000f); }
                }
            BodyRenderer.CloseMost = most;
            QualitySettings.vSyncCount = vsync;
            Application.targetFrameRate = rate;
            foreach (List<float> f in frames) f.Sort();
            string At(List<float> f, int hundredth) => f[f.Count * hundredth / 100].ToString("F2", CultureInfo.InvariantCulture);
            Line("the stopped frame, " + viewer.Source.FighterCount + " men: with the close men p50 " + At(frames[0], 50) + " p95 " + At(frames[0], 95) + " ms; without p50 " + At(frames[1], 50) + " p95 " + At(frames[1], 95) + " ms");
        }
    }
}
