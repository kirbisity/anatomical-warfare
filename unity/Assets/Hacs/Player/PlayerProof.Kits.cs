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
        /// -hacsWalk kitduel-KEY ("versus-plate-tosei"): a duel stopped soon after it opens (the kit's wearer from four sides and close by, his kit and his loft), then at the
        /// first blow swung from over his head, and at the first clinch.
        /// </summary>
        private IEnumerator WalkKitDuel(string key)
        {
            yield return Step(key + ": the duel opened", key == "knight" ? KnightDuel() : LevelRun(key), null);
            WearAlso();
            yield return Step(key + ": standing", DuelAt(key + "-0stand", _ => true, 3f, 20f, true), null);
            yield return Step(key + ": a blow from overhead", DuelAt(key + "-1over", v => KitCheck.HandOverHead(v) > 0.12f, 0f, 60f, false), null);
            yield return Step(key + ": a clinch", DuelAt(key + "-2clinch", v => KitCheck.Apart(v) < 0.62f, 0f, 90f, false), null);
            yield return Home();
        }

        /// <summary>The Noble Knight in his own first design (the Gothic harness; the card fights as England's, whose knights wear another) against the samurai's card, watched in the Colosseum.</summary>
        private IEnumerator KnightDuel()
        {
            GameContent content = Hacs.Menu.Setup.VersusFighters.Load(ReadSimData).Content;
            SavedFighter knight = SavedFighters.OfRoster(content, "plate"), samurai = SavedFighters.OfRoster(content, "tosei");
            knight.Inputs.Set("outfit", SetupValue.NewObject().Set("kind", "knight").Set("design", 0.0));
            knight.Faction = "empire";
            var request = new GameRequest { Mode = GameModeKeys.Versus, Place = "colosseum", Seed = 1, PlayAs = -1, Title = "knight against samurai", FightersJson = "{\"red\":[" + SavedFighters.JsonOf(knight) + "],\"blue\":[" + SavedFighters.JsonOf(samurai) + "]}" };
            Expect(MenuRouter.StartGame(request), "the duel was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            IFrameSource source = Watched?.Source;
            for (int i = 0; source != null && i < source.FighterCount; i++) Note(source.Fighter(i).Name + " " + source.Fighter(i).Dress?.Kind + "/" + source.Fighter(i).Dress?.Design + " of " + source.Fighter(i).Dress?.Faction);
        }

        // (-hacsKitWearer KIND/DESIGN: that look in a kit too, for this walk only)
        private static void WearAlso()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            int more = Array.IndexOf(args, "-hacsKitWearer");
            if (more >= 0 && more + 1 < args.Length) KitShelf.Wearers[args[more + 1]] = args[more + 1].StartsWith("knight", StringComparison.Ordinal) ? "KnightGothic" : "MingOfficer";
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
                Expect(KitCheck.TryPick(KitCheck.Who.Wearer) || KitCheck.TryPick(KitCheck.Who.Wearer), "nobody wears a kit here");
                foreach (bool on in both ? new[] { true, false } : new[] { true })
                {
                    if (both) yield return KitSwitch(on, on);
                    foreach (bool near in new[] { false, true })
                        foreach (int side in new[] { 25, 100, 190, -80 })
                        {
                            if (near) KitCheck.Near(); else KitCheck.Whole();
                            KitCheck.Look(side);
                            yield return KitShot(name + "-" + side + (near ? "-near" : "") + (on ? "-on" : "-off"));
                        }
                }
                if (both) yield return KitSwitch(true, true);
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
            KitCheck.Caption();
            yield return Shot(name);
            yield return null;
        }
    }
}
