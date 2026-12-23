using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
            int more = Array.IndexOf(args, "-hacsKitWearer");
            if (more >= 0 && more + 1 < args.Length) KitShelf.Wearers[args[more + 1]] = "MingOfficer";
            int asked = Array.IndexOf(args, "-hacsKitsAt");
            foreach (string at in (asked >= 0 && asked + 1 < args.Length ? args[asked + 1] : "4,12,24").Split(','))
            {
                float second = float.Parse(at, CultureInfo.InvariantCulture);
                yield return Step(key + ": at " + at + " s", KitsAt(key + "-" + at, from + second), null);
            }
            yield return Home();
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
                if (screen.rootVisualElement != null && screen.rootVisualElement.visible) { screens.Add(screen.rootVisualElement); screen.rootVisualElement.visible = false; }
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
                KitCheck.Neither();
                foreach (VisualElement screen in screens) screen.visible = true;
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
