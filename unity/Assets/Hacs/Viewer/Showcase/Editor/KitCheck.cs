using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The armour kits looked at in a battle held open (Tools~/live/kits.sh; each method a live tuner's "call"): the two switches turned and every man's body made
    /// again, a man picked (a kit's wearer, a rider in one, or the men in the deepest strides), and the held camera set round him.
    /// </summary>
    public static class KitCheck
    {
        private static int _man = -1;
        private static float _side, _away = 3.2f, _high = 0.35f;

        private static BattleViewer Viewer => Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no battle is open");

        // ---- the switches

        public static void Neither() => Set(false, false);
        public static void Kits() => Set(true, false);
        public static void Skirts() => Set(false, true);
        public static void Both() => Set(true, true);

        private static void Set(bool kits, bool skirts)
        {
            KitShelf.On = kits;
            LoftSkirts.On = skirts;
            KitShelf.Forget();
            string asked = System.IO.Path.Combine(LiveRefresh.Folder, "kit-folder.txt");
            if (System.IO.File.Exists(asked)) KitShelf.Folder = System.IO.File.ReadAllText(asked).Trim();
            BattleViewer viewer = Viewer;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            viewer.Rebuilder.RebuildFighter(viewer.Source, 0);
            Debug.Log("[kits] kits " + kits + ", skirts " + skirts + ", every body made again in " + clock.ElapsedMilliseconds + " ms");
        }

        /// <summary>The kits left out of the drawing (what their covers cut away is seen), and back.</summary>
        public static void HideKits() => DrawParts.Kits = false;
        public static void ShowKits() => DrawParts.Kits = true;

        /// <summary>What was drawn of the kits in the last frame, and at which level each wearer is.</summary>
        public static void Report()
        {
            BodyRenderer bodies = Viewer.Bodies;
            var levels = new int[4];
            for (int i = 0; i < Viewer.Source.FighterCount; i++) levels[bodies.KitLevelOf(i) + 1]++;
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[kits] {0} men in kits drawn in {1} calls, {2} crowd solves; without {3}, near {4}, crowd {5}, far {6}; bodies {7} in {8} calls", bodies.KitMen, bodies.KitCalls, bodies.KitSolves,
                levels[0], levels[1], levels[2], levels[3], bodies.Instances, bodies.Calls));
        }

        // ---- whom to look at

        public static void Wearer() => Pick("a kit's wearer", i => Viewer.Bodies.KitLevelOf(i) >= 0 ? 1 : 0);
        public static void Rider() => Pick("a rider in a kit", i => Viewer.Bodies.KitLevelOf(i) >= 0 && FrameFlags.Mounted(Viewer.Bodies.Posed.Flags[i]) ? 1 : 0);
        /// <summary>The next deepest stride on foot, by how far the two thighs are apart.</summary>
        public static void Strider() => Pick("a deep stride", Stride);
        public static void Fallen() => Pick("a man down", i => FrameFlags.State(Viewer.Bodies.Posed.Flags[i]) != FrameFlags.Up ? 1 : 0);

        private static double Stride(int i)
        {
            FrameBuffer f = Viewer.Bodies.Posed;
            if (FrameFlags.Mounted(f.Flags[i]) || FrameFlags.State(f.Flags[i]) != FrameFlags.Up) return 0;
            return Vector3.Angle(f.Particle(i, P.LKnee) - f.Particle(i, P.LHip), f.Particle(i, P.RKnee) - f.Particle(i, P.RHip)) - 35;
        }

        // (the best after the last one picked: a second call gives the next)
        private static string _why;
        private static readonly HashSet<int> Seen = new HashSet<int>();

        private static void Pick(string why, Func<int, double> worth)
        {
            if (why != _why) Seen.Clear();
            _why = why;
            int best = -1;
            double most = 0;
            for (int i = 0; i < Viewer.Source.FighterCount; i++)
            {
                if (Seen.Contains(i) || !Viewer.Bodies.Lofted(i)) continue;
                double w = worth(i);
                if (w > most) { most = w; best = i; }
            }
            if (best < 0) { Seen.Clear(); throw new InvalidOperationException("no more of: " + why); }
            Seen.Add(best);
            _man = best;
            _side = 0;
            FighterInfo info = Viewer.Source.Fighter(best);
            Debug.Log("[kits] man " + best + " " + info.Name + " (" + info.Dress?.Kind + "/" + info.Dress?.Design + "), " + why + (Viewer.Bodies.CrowdMan(best) ? ", crowd" : ", lead") + ", kit level " + Viewer.Bodies.KitLevelOf(best));
            Front();
        }

        /// <summary>The held fight played on two frames.</summary>
        public static void StepTwo()
        {
            LiveHold.Steps = 2;
            Time.captureDeltaTime = 1f / 60f;
            LiveHold.Run();
        }

        // ---- from where

        public static void Front() => Look(25);
        public static void LeftSide() => Look(100);
        public static void Back() => Look(190);
        public static void RightSide() => Look(-60);
        public static void Near() { _away = 1.6f; Look(_side); }
        public static void Whole() { _away = 3.2f; Look(_side); }
        public static void Far() { _away = 14f; Look(_side); }
        public static void Low() { _high = -0.45f; Look(_side); _high = 0.35f; }

        /// <summary>The held camera round the man picked: <paramref name="degrees"/> from straight ahead of him.</summary>
        private static void Look(float degrees)
        {
            if (_man < 0) throw new InvalidOperationException("pick a man first (Wearer, Strider, Rider, Fallen)");
            _side = degrees;
            FrameBuffer f = Viewer.Bodies.Posed;
            Vector3 ahead = Vector3.Cross(f.Particle(_man, P.LHip) - f.Particle(_man, P.RHip), Vector3.up);
            ahead.y = 0;
            ahead = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.right;
            Vector3 aim = f.Particle(_man, P.Pelvis) + Vector3.up * (_away < 2f ? 0.35f : 0.05f);
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            director.HoldEye = aim + Quaternion.AngleAxis(degrees, Vector3.up) * ahead * _away + Vector3.up * _high;
            director.HoldAim = aim;
            director.HoldFov = 40f;
            director.HoldFirst = true;
            director.Holding = true;
        }

        /// <summary>A line on what a still of the man picked shows, for its caption.</summary>
        public static void Caption()
        {
            var o = new StringBuilder("[kits] man " + _man + " from " + _side.ToString("F0", CultureInfo.InvariantCulture) + " degrees");
            if (Viewer.Bodies.FramesOf(_man) is BoneFrame[] b)
                o.AppendFormat(CultureInfo.InvariantCulture, ", thighs {0:F0} and {1:F0} from plumb, hips' rise {2:F2}", Math.Acos(Math.Max(-1, Math.Min(1, -b[Rig.LThigh].Y.Y))) * 180 / Math.PI, Math.Acos(Math.Max(-1, Math.Min(1, -b[Rig.RThigh].Y.Y))) * 180 / Math.PI, b[Rig.Pelvis].Y.Y);
            Debug.Log(o.ToString());
        }
    }
}
