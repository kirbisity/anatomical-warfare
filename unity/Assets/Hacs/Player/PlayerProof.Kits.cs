using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    public sealed partial class PlayerProof
    {
        /// <summary>
        /// -hacsWalk kits-level-KEY | kits-ground-KEY: the battle opened and stopped at each second of -hacsKitsAt (4,12,24), men of each kind looked at from close by, each still
        /// taken twice from one camera at one moment: the skirts' bones off, then on (KitCheck); then a kit's wearer (-hacsKitFolder), his loft and his kit. The battle's
        /// own fixed view too, both ways.
        /// </summary>
        private IEnumerator WalkKits(string what)
        {
            bool level = what.StartsWith("level-", StringComparison.Ordinal);
            string key = what.Substring(what.IndexOf('-') + 1);
            if (!level) yield return Step(key + ": picked and placed", GroundPick(key, null), null);
            yield return Step(key + ": the battle opened", level ? LevelRun(key) : HoldFight(), null);
            float from = Time.time;
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            // (-hacsKitWearer KIND/DESIGN: that look in the officer's kit too, for this walk only: no battle has a kit's wearer on a horse)
            WearAlso();
            int asked = Array.IndexOf(args, "-hacsKitsAt");
            foreach (string at in (asked >= 0 && asked + 1 < args.Length ? args[asked + 1] : "4,12,24").Split(','))
            {
                float second = float.Parse(at, CultureInfo.InvariantCulture);
                yield return Step(key + ": at " + at + " s", KitsAt(key + "-" + at, from + second), null);
            }
            yield return Home();
        }

        /// <summary>
        /// -hacsWalk kitcost-level-KEY: what a kit costs, at one moment: the battle stopped, the camera before the wearer, and the frame timed with the kits not drawn,
        /// drawn in their own bounds, and drawn unbounded, by turns, so a machine that slows down slows them all.
        /// </summary>
        private IEnumerator WalkKitCost(string what)
        {
            string key = what.Substring(what.IndexOf('-') + 1);
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            yield return Step(key + ": the kit's cost", KitCost(), null);
            yield return Home();
        }

        private IEnumerator KitCost()
        {
            yield return new WaitForSecondsRealtime(6f);
            BattleViewer viewer = Watched;
            Expect(viewer != null, "no battle to look at");
            viewer.Playback.Playing = false;
            int vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            try
            {
                Expect(KitCheck.TryPick(KitCheck.Who.Wearer), "nobody wears a kit here");
                KitCheck.Whole();
                yield return new WaitForSecondsRealtime(2f);
                string[] names = { "no kits", "bounded", "unbounded" };
                var taken = new List<float>[names.Length];
                for (int k = 0; k < names.Length; k++) taken[k] = new List<float>();
                for (int round = 0; round < 40; round++)
                    for (int k = 0; k < names.Length; k++)
                    {
                        DrawParts.Kits = k > 0;
                        BodyRenderer.KitBounds = k < 2;
                        for (int f = 0; f < 36; f++)
                        {
                            yield return null;
                            // (the frames still in hand from the way before)
                            if (f >= 6) taken[k].Add(Time.unscaledDeltaTime * 1000f);
                        }
                    }
                for (int k = 0; k < names.Length; k++)
                {
                    taken[k].Sort();
                    float mean = 0;
                    foreach (float ms in taken[k]) mean += ms / taken[k].Count;
                    Line(string.Format(CultureInfo.InvariantCulture, "kit cost, {0}: p50 {1:F3} ms, mean {2:F3}, p95 {3:F3} over {4} frames", names[k], taken[k][taken[k].Count / 2], mean, taken[k][taken[k].Count * 95 / 100], taken[k].Count));
                }
                KitCheck.Report();
            }
            finally
            {
                DrawParts.Kits = true;
                BodyRenderer.KitBounds = true;
                QualitySettings.vSyncCount = vsync;
                viewer.Playback.Playing = true;
            }
        }

        /// <summary>
        /// -hacsWalk kitcrowd-level-KEY (with -hacsKitStandIn foot or all: KitShelf.Standing): what a kit costs worn by many. The battle stopped at -hacsKitsAt (12), from the battle's
        /// own view and from the men's midst; from each the frame timed with the kits not drawn, drawn, drawn in one call without bounds, with the far level's shadows, and with no man
        /// at the near level, by turns; then the same men in their lofted armour. A still of the far level's shadows beside the kits' own.
        /// </summary>
        private IEnumerator WalkKitCrowd(string what)
        {
            string key = what.Substring(what.IndexOf('-') + 1);
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            yield return Step(key + ": many in kits", KitCrowd(key), null);
            yield return Home();
        }

        /// <summary>
        /// -hacsWalk kitline-KEY (-hacsKitLooks knight/9,knight/8; -hacsKitsAt 8,30,60): the battle stopped at each of those seconds, and of each outfit a man on his feet (from the middle
        /// distance, whole and close), one at grips with an enemy, and one down.
        /// </summary>
        private IEnumerator WalkKitLine(string key)
        {
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            string Asked(string name, string other) { int at = Array.IndexOf(args, name); return at >= 0 && at + 1 < args.Length ? args[at + 1] : other; }
            float from = Time.time;
            string[] looks = Asked("-hacsKitLooks", "knight/9,knight/8").Split(',');
            foreach (string at in Asked("-hacsKitsAt", "8,30,60").Split(','))
                yield return Step(key + ": at " + at + " s", KitLine(key + "-" + at, looks, from + float.Parse(at, CultureInfo.InvariantCulture)), null);
            yield return Home();
        }

        private IEnumerator KitLine(string name, string[] looks, float when)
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
                foreach (string look in looks)
                {
                    string of = name + "-" + look.Replace('/', '-');
                    if (KitCheck.TryTake(look, KitCheck.Stands))
                    {
                        found++;
                        foreach (int side in new[] { 25, 190 }) { KitCheck.Middle(); KitCheck.Look(side); yield return KitShot(of + "-middle" + side); }
                        foreach (int side in new[] { 25, 100, 190, -80 }) { KitCheck.Whole(); KitCheck.Look(side); yield return KitShot(of + "-stand" + side); }
                        foreach (int side in new[] { 25, 100, 190 }) { KitCheck.Near(); KitCheck.Look(side); yield return KitShot(of + "-near" + side); }
                    }
                    if (KitCheck.TryTake(look, KitCheck.Closes)) foreach (int side in new[] { 100, -80, 190 }) { KitCheck.Look(side); yield return KitShot(of + "-clinch" + side); }
                    if (KitCheck.TryTake(look, KitCheck.Lies)) foreach (int side in new[] { 25, 100 }) { KitCheck.Look(side); yield return KitShot(of + "-down" + side); }
                }
                Note(found + " of " + looks.Length + " outfits found standing");
            }
            finally
            {
                foreach (VisualElement screen in screens) screen.style.display = StyleKeyword.Null;
                director.Holding = false;
                viewer.Playback.Playing = true;
            }
        }

        private static readonly string[] CrowdWays = { "no kits", "kits", "one box", "far shadows", "none near" };

        private static void CrowdWay(int way)
        {
            DrawParts.Kits = way != 0;
            BodyRenderer.KitBounds = way != 2;
            BodyRenderer.KitShadowsFar = way == 3;
            KitLevels.NearSlots = way == 4 ? 0 : KitLevels.NearMost;
        }

        private IEnumerator KitCrowd(string key)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            int asked = Array.IndexOf(args, "-hacsKitsAt");
            yield return new WaitForSecondsRealtime(asked >= 0 && asked + 1 < args.Length ? float.Parse(args[asked + 1], CultureInfo.InvariantCulture) : 12f);
            BattleViewer viewer = Watched;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(viewer != null && director != null, "no battle to look at");
            viewer.Playback.Playing = false;
            int vsync = QualitySettings.vSyncCount, rate = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            BodyRenderer.KitTimed = true;
            try
            {
                LiveHold.Pose field = LiveHold.At(LiveHold.Place, 0);
                foreach (bool midst in new[] { false, true })
                {
                    string from = midst ? "midst" : "field";
                    if (midst)
                    {
                        Expect(KitCheck.TryPick(KitCheck.Who.Wearer) || KitCheck.TryPick(KitCheck.Who.Wearer), "nobody wears a kit here");
                        KitCheck.Whole();
                    }
                    else { director.HoldEye = field.Eye; director.HoldAim = field.Aim; director.HoldFov = field.Fov; director.HoldFirst = true; director.Holding = true; }
                    yield return new WaitForSecondsRealtime(2f);
                    yield return KitTurns(from, viewer, CrowdWays.Length, 24);
                    foreach (int way in new[] { 1, 3 }) { CrowdWay(way); yield return KitShot(key + "-" + from + (way == 3 ? "-farshadows" : "-kits")); }
                    CrowdWay(1);
                    if (midst) foreach (int side in new[] { 25, 190 }) { KitCheck.Middle(); KitCheck.Look(side); yield return KitShot(key + "-middle" + side + "-kits"); }
                    if (midst) { KitCheck.Whole(); KitCheck.Look(25); }
                    KitCheck.Set(false, true);
                    yield return new WaitForSecondsRealtime(4f);
                    yield return KitTurns(from + ", lofted", viewer, 1, 24);
                    if (midst) foreach (int side in new[] { 25, 190 }) { KitCheck.Middle(); KitCheck.Look(side); yield return KitShot(key + "-middle" + side + "-lofted"); }
                    if (midst) { KitCheck.Whole(); KitCheck.Look(25); yield return new WaitForSecondsRealtime(1f); }
                    yield return KitShot(key + "-" + from + "-lofted");
                    KitCheck.Set(true, true);
                    yield return new WaitForSecondsRealtime(4f);
                    yield return KitTurns(from + ", kits again", viewer, 2, 24);
                }
            }
            finally
            {
                CrowdWay(1);
                BodyRenderer.KitTimed = false;
                director.Holding = false;
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = rate;
                viewer.Playback.Playing = true;
            }
        }

        // The first ways by turns (one alone: the battle as it stands), a line for each.
        private IEnumerator KitTurns(string from, BattleViewer viewer, int ways, int rounds)
        {
            var frames = new List<float>[ways];
            var pose = new double[ways];
            var draw = new double[ways];
            var drawn = new string[ways];
            for (int w = 0; w < ways; w++) frames[w] = new List<float>();
            for (int round = 0; round < rounds; round++)
                for (int w = 0; w < ways; w++)
                {
                    CrowdWay(ways == 1 ? 1 : w);
                    for (int f = 0; f < 36; f++)
                    {
                        yield return null;
                        // (the frames still in hand from the way before)
                        if (f < 6) continue;
                        frames[w].Add(Time.unscaledDeltaTime * 1000f);
                        pose[w] += viewer.Bodies.KitPoseMs;
                        draw[w] += viewer.Bodies.KitDrawMs;
                    }
                    drawn[w] = viewer.Bodies.KitMen + " men, " + viewer.Bodies.KitCalls + " calls, " + viewer.Bodies.KitSolves + " solves";
                }
            CrowdWay(1);
            for (int w = 0; w < ways; w++)
            {
                List<float> taken = frames[w];
                taken.Sort();
                Line(string.Format(CultureInfo.InvariantCulture, "kit crowd, {0}, {1}: p50 {2:F3} ms, p95 {3:F3}; posing {4:F3} ms, calls {5:F3} ms; {6}", from, ways == 1 ? "all" : CrowdWays[w], taken[taken.Count / 2],
                    taken[taken.Count * 95 / 100], pose[w] / taken.Count, draw[w] / taken.Count, drawn[w]));
            }
        }

        /// <summary>
        /// -hacsWalk kitduel-KEY ("versus-plate-tosei"): a duel stopped soon after it opens (each kit's wearer from four sides and close by, his kit and his loft), then at the
        /// first blow swung from over his head, and at the first clinch.
        /// </summary>
        private IEnumerator WalkKitDuel(string key)
        {
            if (key == "lastnight")
            {
                Hacs.Viewer.Showcase.Fx.FireSoot.On();
                foreach (string hour in new[] { "noon", "night" })
                {
                    yield return Step("lastnight: father and daughter opened, " + hour, FugitiveDuel(hour), null);
                    yield return Step("lastnight: their stills, " + hour, Bare(FugitiveShots("lastnight-" + hour)), null);
                    yield return Home();
                }
                Hacs.Viewer.Showcase.Fx.FireSoot.Off();
                yield break;
            }
            if (key == "heavy")
            {
                yield return Step("heavy: the duel opened", HeavyDuel(), null);
                foreach (bool rolled in new[] { false, true })
                {
                    Rig.RollOn = rolled;
                    yield return Step("heavy: standing, elbows " + (rolled ? "in the arm's plane" : "as swung"), DuelAt("heavy-" + (rolled ? "rolled" : "swung"), _ => true, rolled ? 0f : 3f, 20f, false), null);
                }
                yield return Home();
                yield break;
            }
            yield return Step(key + ": the duel opened", LevelRun(key), null);
            WearAlso();
            yield return Step(key + ": standing", DuelAt(key + "-0stand", _ => true, 3f, 20f, true), null);
            yield return Step(key + ": a blow from overhead", DuelAt(key + "-1over", v => KitCheck.HandOverHead(v) > 0.12f, 0f, 60f, false), null);
            yield return Step(key + ": a clinch", DuelAt(key + "-2clinch", v => KitCheck.Apart(v) < 0.62f, 0f, 90f, false), null);
            yield return Home();
        }

        // (kitduel-lastnight) The father and the daughter of The Last Night, who never stand in it together, as a duel that is not begun: they look at each other for ten seconds.
        private IEnumerator FugitiveDuel(string hour)
        {
            const string place = "pyongyangtown";
            Hacs.Prefs.BattleSky.Pick(place, hour);
            var request = new GameRequest
            {
                Mode = GameModeKeys.Versus, Place = place, Seed = 1, PlayAs = -1, Title = "Father and daughter", FaceOff = 10,
                FightersJson = "{\"red\":[" + CastMan("pyFather") + "],\"blue\":[" + CastMan("pyDaughter") + "]}",
            };
            Expect(MenuRouter.StartGame(request), "the bout was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            for (int i = 0; i < 2; i++)
            {
                FighterInfo info = Watched.Source.Fighter(i);
                Note("man " + i + " " + info.Name + ", " + info.Dress?.Kind + "/" + info.Dress?.Design + (info.Dress != null && info.Dress.Female ? ", a woman" : "") + ", kit " + (KitShelf.Of(info.Dress)?.Name ?? "NONE")
                    + ", trunk " + info.Body.SkinRadius(BodyRecord.TrunkSegment).ToString("F4", CultureInfo.InvariantCulture) + " m, hardship " + (info.Body.Face?.Hard != null ? "yes" : "NO"));
            }
        }

        // (a story's person as the cast's table writes him: presets.js LEVEL_PRESETS, his object cut out whole)
        private static string CastMan(string key)
        {
            string all = StagesTables.Presets;
            int from = all.IndexOf("\"" + key + "\":{", StringComparison.Ordinal);
            if (from < 0) throw new InvalidOperationException("no '" + key + "' in the cast");
            from = all.IndexOf('{', from);
            int depth = 0;
            for (int i = from; i < all.Length; i++)
                if (all[i] == '{') depth++;
                else if (all[i] == '}' && --depth == 0) return all.Substring(from, i - from + 1);
            throw new InvalidOperationException("'" + key + "' does not end");
        }

        private IEnumerator FugitiveShots(string name)
        {
            BattleViewer viewer = Watched;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(viewer != null && director != null, "no duel to look at");
            yield return new WaitForSeconds(2f);
            viewer.Playback.Playing = false;
            try
            {
                foreach (float side in new[] { 1f, 0.35f })
                {
                    // (both, from the side they stand along, and from beyond the father's shoulder)
                    Vector3 a = viewer.Drawn.Particle(0, global::Hacs.Sim.P.Pelvis), b = viewer.Drawn.Particle(1, global::Hacs.Sim.P.Pelvis), mid = (a + b) / 2, along = b - a;
                    along.y = 0;
                    Vector3 way = (Vector3.Cross(along.normalized, Vector3.up) * side + along.normalized * (side - 1f)).normalized;
                    director.HoldEye = mid + way * (2.2f + along.magnitude) + Vector3.up * 0.5f;
                    director.HoldAim = mid;
                    director.HoldFov = 42f;
                    director.HoldFirst = director.Holding = true;
                    yield return KitShot(name + "-both" + (side < 1f ? "-over" : ""));
                }
                foreach (string who in new[] { "joseonCivilian/0", "joseonCivilian/1" })
                {
                    string him = name + (who.EndsWith("0") ? "-father" : "-daughter");
                    if (!KitCheck.TryTake(who, KitCheck.Stands, kitted: false)) { Note("nobody stands in " + who); continue; }
                    foreach (int side in new[] { 0, 35, 100, 180 })
                    {
                        KitCheck.Whole();
                        KitCheck.Look(side);
                        yield return KitShot(him + "-" + side);
                    }
                    KitCheck.Face(20);
                    yield return KitShot(him + "-face");
                }
                // (the cloth in motion: from the father's side as they go to each other)
                if (KitCheck.TryTake("joseonCivilian/0", KitCheck.Stands, kitted: false))
                {
                    viewer.Playback.Playing = true;
                    for (float until = Time.realtimeSinceStartup + 11f; Time.realtimeSinceStartup < until;) { KitCheck.Look(100); director.HoldFirst = false; yield return null; }
                    for (int n = 0; n < 6; n++)
                    {
                        for (float until = Time.realtimeSinceStartup + 0.4f; Time.realtimeSinceStartup < until;) { KitCheck.Look(100); director.HoldFirst = false; yield return null; }
                        yield return Shot(name + "-moving" + n);
                    }
                }
            }
            finally
            {
                director.Holding = false;
                viewer.Playback.Playing = true;
            }
        }

        // (kitduel-heavy) The Noble Knight a heavy man, with his long sword against himself with an arming sword and a heater, both in the Gothic kit.
        private IEnumerator HeavyDuel()
        {
            KitShelf.Wearers["knight/0"] = "KnightGothic";
            GameContent content = Hacs.Menu.Setup.VersusFighters.Load(ReadSimData).Content;
            string Man(string style)
            {
                SavedFighter fighter = SavedFighters.OfRoster(content, "plate");
                fighter.Inputs.Set("calories", 6000d).Set("exercise", 0.5d).Set("style", style);
                fighter.Inputs.Get("outfit").Set("design", 0d);
                return SavedFighters.JsonOf(fighter);
            }
            var request = new GameRequest { Mode = GameModeKeys.Versus, Place = "colosseum", Seed = 1, PlayAs = -1, Title = "Two heavy knights", FightersJson = "{\"red\":[" + Man("longsword") + "],\"blue\":[" + Man("templar") + "]}" };
            Expect(MenuRouter.StartGame(request), "the bout was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            for (int i = 0; i < 2; i++) Note("man " + i + " trunk " + Watched.Source.Fighter(i).Body.SkinRadius(BodyRecord.TrunkSegment).ToString("F3", CultureInfo.InvariantCulture) + " m");
        }

        // (-hacsKitWearer KIND/DESIGN: that look in a kit too, for this walk only)
        private static void WearAlso()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            int more = Array.IndexOf(args, "-hacsKitWearer");
            if (more >= 0 && more + 1 < args.Length) KitShelf.Wearers[args[more + 1]] = args[more + 1].StartsWith("knight", StringComparison.Ordinal) ? "KnightGothic" : args[more + 1].StartsWith("samurai", StringComparison.Ordinal) ? "SamuraiTosei" : "MingOfficer";
        }

        private IEnumerator DuelAt(string name, Func<BattleViewer, bool> now, float after, float most, bool both)
        {
            float began = Time.time;
            BattleViewer viewer = Watched;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(viewer != null && director != null, "no duel to look at");
            while (Time.time - began < after || !now(viewer)) { if (Time.time - began > most) { Note("it did not come in " + most + " s"); yield break; } yield return null; }
            viewer.Playback.Playing = false;
            var screens = new List<VisualElement>();
            foreach (UIDocument screen in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (screen.rootVisualElement != null) { screens.Add(screen.rootVisualElement); screen.rootVisualElement.style.display = DisplayStyle.None; }
            try
            {
                // (each of the two who wears one)
                for (int n = 0; n < 2; n++)
                {
                    if (!KitCheck.TryPick(KitCheck.Who.Wearer))
                    {
                        if (n > 0) break;
                        Expect(KitCheck.TryPick(KitCheck.Who.Wearer), "nobody wears a kit here");
                    }
                    foreach (bool on in both ? new[] { true, false } : new[] { true })
                    {
                        if (both) yield return KitSwitch(on, on);
                        foreach (bool near in new[] { false, true })
                            foreach (int side in new[] { 25, 100, 190, -80 })
                            {
                                if (near) KitCheck.Near(); else KitCheck.Whole();
                                KitCheck.Look(side);
                                yield return KitShot(name + "-man" + n + "-" + side + (near ? "-near" : "") + (on ? "-on" : "-off"));
                            }
                    }
                    if (both) yield return KitSwitch(true, true);
                }
            }
            finally
            {
                foreach (VisualElement screen in screens) screen.style.display = StyleKeyword.Null;
                director.Holding = false;
                viewer.Playback.Playing = true;
            }
        }

        private static BattleViewer Watched => LiveGameFlow.Running?.Watch?.Viewer as BattleViewer;

        private IEnumerator KitsAt(string name, float when)
        {
            while (Time.time < when) yield return null;
            BattleViewer viewer = Watched;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(viewer != null && director != null, "no battle to look at");
            viewer.Playback.Playing = false;
            var screens = new List<VisualElement>();
            foreach (UIDocument screen in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (screen.rootVisualElement != null) { screens.Add(screen.rootVisualElement); screen.rootVisualElement.style.display = DisplayStyle.None; }
            try
            {
                LiveHold.Pose pose = LiveHold.At(LiveHold.Place, 0);
                foreach (bool on in new[] { false, true })
                {
                    yield return KitSwitch(false, on);
                    director.HoldEye = pose.Eye; director.HoldAim = pose.Aim; director.HoldFov = pose.Fov;
                    director.HoldFirst = true; director.Holding = true;
                    yield return KitShot(name + "-field" + (on ? "-on" : "-off"));
                }
                int taken = 0;
                KitCheck.Whole();
                foreach (KitCheck.Who who in new[] { KitCheck.Who.Walker, KitCheck.Who.Strider, KitCheck.Who.Strider, KitCheck.Who.Kneeler, KitCheck.Who.Rider, KitCheck.Who.Fallen })
                {
                    if (!KitCheck.TryPick(who)) continue;
                    foreach (bool on in new[] { false, true })
                    {
                        yield return KitSwitch(false, on);
                        foreach (int side in new[] { 25, 100 })
                        {
                            KitCheck.Look(side);
                            yield return KitShot(name + "-" + taken + who + "-" + side + (on ? "-on" : "-off"));
                        }
                    }
                    taken++;
                }
                yield return KitSwitch(true, true);
                if (KitCheck.TryPick(KitCheck.Who.Wearer))
                {
                    foreach (bool on in new[] { true, false })
                    {
                        yield return KitSwitch(on, on);
                        foreach (bool near in new[] { false, true })
                        {
                            foreach (int side in new[] { 25, 100, 190, -80 })
                            {
                                if (near) KitCheck.Near(); else KitCheck.Whole();
                                KitCheck.Look(side);
                                yield return KitShot(name + "-wearer" + side + (near ? "-near" : "") + (on ? "-on" : "-off"));
                            }
                        }
                    }
                    KitCheck.Whole();
                    // (his kit and the skirts in motion: a still each fifth of a second of the fight at a fifth of its pace, the camera going with him)
                    yield return KitSwitch(true, true);
                    viewer.Playback.SetSpeed(0.2f);
                    viewer.Playback.Playing = true;
                    for (int n = 0; n < 10; n++)
                    {
                        for (float until = Time.realtimeSinceStartup + 1f; Time.realtimeSinceStartup < until;) { KitCheck.Look(100); director.HoldFirst = false; yield return null; }
                        yield return Shot(name + "-moving" + n.ToString("00", CultureInfo.InvariantCulture));
                    }
                }
                Note(taken + " men looked at");
            }
            finally
            {
                KitCheck.Both();
                foreach (VisualElement screen in screens) screen.style.display = StyleKeyword.Null;
                director.Holding = false;
                viewer.Playback.SetSpeed(1f);
                viewer.Playback.Playing = true;
            }
        }

        // (the bodies made again take seconds: a few frames let by before the time a still waits is counted)
        private static IEnumerator KitSwitch(bool kits, bool skirts)
        {
            KitCheck.Set(kits, skirts);
            for (int i = 0; i < 6; i++) yield return null;
        }

        private IEnumerator KitShot(string name)
        {
            for (int i = 0; i < 4; i++) yield return null;
            yield return new WaitForSecondsRealtime(0.6f);
            // (the men the camera has come to are made close on a worker)
            for (float until = Time.realtimeSinceStartup + 12f; Watched != null && Watched.Bodies != null && Watched.Bodies.CloseWaiting > 0 && Time.realtimeSinceStartup < until;) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            KitCheck.Caption();
            yield return Shot(name);
            yield return null;
        }
    }
}
