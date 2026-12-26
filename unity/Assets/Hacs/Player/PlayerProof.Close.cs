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
        /// -hacsWalk closemen-KEY (-hacsKitLooks ashigaru/*,archer/*; -hacsKitsAt 12): the battle stopped, and of each outfit a crowd man on his feet (a rider where none is) from four places, close and as the crowd was;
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

        /// <summary>-hacsFaces: of each outfit a portrait from in front and from either side in place of the rest.</summary>
        private static readonly bool Faces = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? new string[0], "-hacsFaces") >= 0;
        private static readonly float[] Away = AwayAsked();

        private static float[] AwayAsked()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            int at = System.Array.IndexOf(args, "-hacsAway");
            return at < 0 || at + 1 >= args.Length ? new float[0] : System.Array.ConvertAll(args[at + 1].Split(','), m => float.Parse(m, CultureInfo.InvariantCulture));
        }

        /// <summary>-hacsShields: of each outfit a man with a shield, from behind and from either side.</summary>
        private static readonly bool Shields = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? new string[0], "-hacsShields") >= 0;
        /// <summary>-hacsHats: after them six Ming soldiers in a row, iron hats and red ones, and the head of one in red.</summary>
        private static readonly bool Hats = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? new string[0], "-hacsHats") >= 0;
        /// <summary>-hacsRiders: of each outfit a man in the saddle, not on foot.</summary>
        private static readonly bool Riders = System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? new string[0], "-hacsRiders") >= 0;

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
                    if (!KitCheck.TryTake(look, i => viewer.Bodies.CrowdMan(i) && (!Shields || FrameFlags.HasShield(viewer.Drawn.Flags[i])) ? (Riders ? 0.5 * (1 - KitCheck.Lies(i)) * (1 - KitCheck.Stands(i)) : KitCheck.Stands(i) + 0.5 * (1 - KitCheck.Lies(i))) : 0, kitted: false)) continue;
                    found++;
                    string of = key + "-" + look.Split('/')[0];
                    // (whose face a still shows: his number and name, his face's record and his template's, and the head he is drawn with)
                    {
                        int man = KitCheck.Man;
                        var his = viewer.Source.Fighter(man);
                        int template = viewer.Heads.TemplateOf(man);
                        string theirs = template >= 0 && template != man ? ", template's face " + (viewer.Source.Fighter(template).Body?.Face?.Cast?.FaceId ?? "-") : "";
                        Line(of + " man " + man + " " + his.Name + ", face " + (his.Body?.Face?.Cast?.FaceId ?? "-") + theirs + ", " + viewer.Heads.HeadKindOf(man));
                    }
                    foreach ((string from, int side) in Shields ? new[] { ("near", 190), ("near", -80), ("near", 100), ("near", 25) } : Faces ? new[] { ("near", 25) } : new[] { ("stand", 25), ("stand", 190), ("near", 25), ("near", 100) })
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
                    // (-hacsAway 10,20,40: as the crowd is seen, the lens a man's eye level and a half up)
                    if (Away.Length > 0)
                    {
                        foreach (float metres in Away)
                            foreach (int side in new[] { 25, 190 }) { KitCheck.Whole(); KitCheck.Look(side); KitCheck.Away(metres); yield return KitShot(of + "-at" + metres.ToString("0", CultureInfo.InvariantCulture) + "-" + side); }
                        continue;
                    }
                    if (Faces) foreach (int side in new[] { 0, 40, -40, 180 }) { KitCheck.Face(side); yield return KitShot(of + "-face" + side); }
                    if (Faces)
                    {
                        // (what stands out through a hat: the same two places without the head and its hair, and without the hat)
                        foreach (int side in new[] { 0, 180 })
                        {
                            KitCheck.Face(side);
                            DrawParts.Heads = false; yield return KitShot(of + "-face" + side + "-nohead"); DrawParts.Heads = true;
                            DrawParts.Kit = false; yield return KitShot(of + "-face" + side + "-nohat"); DrawParts.Kit = true;
                        }
                    }
                    if (Faces) continue;
                    yield return CloseStrip(viewer, of);
                    Line("close men, " + of + ": " + viewer.Bodies.CloseDrawn + " drawn, " + viewer.Bodies.CloseCalls + " calls");
                }
                if (Hats)
                {
                    KitCheck.HatRow(); yield return KitShot(key + "-hats-row");
                    KitCheck.HatNear(); yield return KitShot(key + "-hats-near");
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

        /// <summary>
        /// -hacsWalk limbs-KEY (-hacsLimbs mingElite/*:pole,archer/*:draw,knight/*:down; -hacsKitsAt 10,20): of each outfit the man whose arms are most tried that way (both hands on a pole, a bow
        /// drawn, lying on an arm, at grips), from round him, whole and near.
        /// </summary>
        private IEnumerator WalkLimbs(string key)
        {
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            string Asked(string name, string other) { int at = System.Array.IndexOf(args, name); return at >= 0 && at + 1 < args.Length ? args[at + 1] : other; }
            float from = Time.time;
            foreach (string at in Asked("-hacsKitsAt", "10,20").Split(','))
                yield return Step(key + ": limbs at " + at + " s", LimbStills(key + "-" + at, Asked("-hacsLimbs", "mingElite/*:pole").Split(','), from + float.Parse(at, CultureInfo.InvariantCulture)), null);
            yield return Home();
        }

        private IEnumerator LimbStills(string name, string[] asked, float when)
        {
            while (Time.time < when) yield return null;
            BattleViewer viewer = Watched;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(viewer != null && director != null, "no battle to look at");
            viewer.Playback.Playing = false;
            var screens = new List<VisualElement>();
            foreach (UIDocument screen in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (screen.rootVisualElement != null) { screens.Add(screen.rootVisualElement); screen.rootVisualElement.style.display = DisplayStyle.None; }
            int found = 0;
            try
            {
                foreach (string one in asked)
                {
                    string look = one.Split(':')[0], way = one.Split(':')[1];
                    System.Func<int, double> worth = way == "pole" ? KitCheck.Poles : way == "draw" ? KitCheck.Draws : way == "down" ? KitCheck.LiesOnArm : (System.Func<int, double>)KitCheck.Closes;
                    if (!KitCheck.TryTake(look, worth, kitted: false)) continue;
                    found++;
                    string of = name + "-" + look.Split('/')[0] + "-" + way;
                    KitCheck.Whole();
                    foreach (int side in new[] { 25, 115, 205, -65 }) { KitCheck.Look(side); yield return KitShot(of + side); }
                    KitCheck.Near();
                    foreach (int side in new[] { 0, 60, -60 }) { KitCheck.Look(side); yield return KitShot(of + "-near" + side); }
                }
                Note(found + " of " + asked.Length + " found");
            }
            finally
            {
                foreach (VisualElement screen in screens) screen.style.display = StyleKeyword.Null;
                director.Holding = false;
                viewer.Playback.Playing = true;
            }
        }

        /// <summary>The man taken up fading from the crowd's body into his close one while the fight goes on: six stills.</summary>
        private IEnumerator CloseStrip(BattleViewer viewer, string of)
        {
            for (int k = 0; k < 6; k++)
            {
                BodyRenderer.CloseHeld = k / 5f;
                viewer.Playback.Playing = true;
                yield return null;
                yield return null;
                viewer.Playback.Playing = false;
                KitCheck.Look(60);
                for (int f = 0; f < 4; f++) yield return null;
                yield return Shot(of + "-strip" + k);
            }
            BodyRenderer.CloseHeld = -1f;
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
