using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>What a switch costs, measured inside one run: the same stopped moment with it on and off in turns, so the machine's heat and its other work fall on both alike.</summary>
    public sealed partial class PlayerProof
    {
        /// <summary>
        /// -hacsWalk turns-KEY-Type.Field (turns-custom500-Fx.WetBook.On; -hacsKitsAt 12): the battle KEY stopped at that second, then the public static bool named as a knob
        /// (<see cref="ShowcaseKnobs"/>) true and false in turns of 3 s, ten times each way; the frame's time for both, half and 95 of 100. The switch is left as it was found.
        /// </summary>
        private IEnumerator WalkTurns(string asked)
        {
            int cut = asked.IndexOf('-');
            Expect(cut > 0 && cut + 1 < asked.Length, "turns-KEY-Type.Field asked as '" + asked + "'");
            string key = asked.Substring(0, cut), knob = asked.Substring(cut + 1);
            string was = ShowcaseKnobs.Get(knob);
            Expect(was == knob + "=True" || was == knob + "=False", "no public static bool " + knob + " (" + was + ")");
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            int at = System.Array.IndexOf(args, "-hacsKitsAt");
            yield return new WaitForSeconds(at >= 0 && at + 1 < args.Length ? float.Parse(args[at + 1], CultureInfo.InvariantCulture) : 12f);
            yield return Step(key + ": " + knob + " in turns", Turns(knob, was.EndsWith("True", System.StringComparison.Ordinal)), null);
            yield return Home();
        }

        private IEnumerator Turns(string knob, bool was)
        {
            BattleViewer viewer = Watched;
            Expect(viewer != null, "no battle to look at");
            int vsync = QualitySettings.vSyncCount, rate = Application.targetFrameRate;
            viewer.Playback.Playing = false;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            var frames = new[] { new List<float>(), new List<float>() };
            try
            {
                for (int round = 0; round < 10; round++)
                    for (int way = 0; way < 2; way++)
                    {
                        ShowcaseKnobs.Set(knob + (way == 0 ? "=true" : "=false"));
                        // (the frames in hand from the way before, and whatever the switch builds or lets go at its turning)
                        yield return new WaitForSecondsRealtime(0.4f);
                        float until = Time.realtimeSinceStartup + 2.6f;
                        while (Time.realtimeSinceStartup < until) { yield return null; frames[way].Add(Time.unscaledDeltaTime * 1000f); }
                    }
            }
            finally
            {
                ShowcaseKnobs.Set(knob + (was ? "=true" : "=false"));
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = rate;
                viewer.Playback.Playing = true;
            }
            foreach (List<float> f in frames) f.Sort();
            string At(List<float> f, int hundredth) => f[f.Count * hundredth / 100].ToString("F2", CultureInfo.InvariantCulture);
            string said = "the stopped frame, " + viewer.Source.FighterCount + " men, " + knob + ": true p50 " + At(frames[0], 50) + " p95 " + At(frames[0], 95) + " ms (" + frames[0].Count + " frames); false p50 "
                + At(frames[1], 50) + " p95 " + At(frames[1], 95) + " ms (" + frames[1].Count + " frames)";
            Line(said);
            // (and in the walk's own note, walk.md, where the path's row is read)
            Note(said);
        }
    }
}
