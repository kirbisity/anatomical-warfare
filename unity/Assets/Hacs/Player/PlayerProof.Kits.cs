using System;
using System.Collections;
using System.Globalization;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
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
            try
            {
                LiveHold.Pose pose = LiveHold.At(LiveHold.Place, 0);
                foreach (bool on in new[] { false, true })
                {
                    KitCheck.Set(false, on);
                    director.HoldEye = pose.Eye; director.HoldAim = pose.Aim; director.HoldFov = pose.Fov;
                    director.HoldFirst = true; director.Holding = true;
                    yield return KitShot(name + "-field" + (on ? "-on" : "-off"));
                }
                int taken = 0;
                foreach (KitCheck.Who who in new[] { KitCheck.Who.Walker, KitCheck.Who.Strider, KitCheck.Who.Strider, KitCheck.Who.Kneeler, KitCheck.Who.Rider, KitCheck.Who.Fallen })
                {
                    if (!KitCheck.TryPick(who)) continue;
                    foreach (bool on in new[] { false, true })
                    {
                        KitCheck.Set(false, on);
                        foreach (int side in new[] { 25, 100 })
                        {
                            KitCheck.Look(side);
                            yield return KitShot(name + "-" + taken + who + "-" + side + (on ? "-on" : "-off"));
                        }
                    }
                    taken++;
                }
                KitCheck.Set(true, true);
                yield return null;
                yield return null;
                if (KitCheck.TryPick(KitCheck.Who.Wearer))
                {
                    foreach (bool on in new[] { true, false })
                    {
                        KitCheck.Set(on, on);
                        foreach (int side in new[] { 25, 100, 190, -60 })
                        {
                            KitCheck.Look(side);
                            yield return KitShot(name + "-wearer" + side + (on ? "-on" : "-off"));
                        }
                    }
                }
                KitCheck.Neither();
                Note(taken + " men looked at");
            }
            finally
            {
                director.Holding = false;
                viewer.Playback.Playing = true;
            }
        }

        private IEnumerator KitShot(string name)
        {
            yield return new WaitForSecondsRealtime(0.8f);
            KitCheck.Caption();
            yield return Shot(name);
            yield return null;
        }
    }
}
