using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hacs.Sim;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The armour kits looked at in a battle held open (Tools~/live/kits.sh, each method a live tuner's "call"; and a built player's -hacsWalk kits-level-KEY): the two switches turned and every man's body made
    /// again, a man picked (a kit's wearer, a rider in one, or the men in the deepest strides), and the held camera set round him.
    /// </summary>
    public static class KitCheck
    {
        private static int _man = -1;
        /// <summary>The man picked (-1: none).</summary>
        public static int Man => _man;
        private static float _side, _away = 3.2f, _high = 0.35f;

        private static BattleViewer Viewer => Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no battle is open");

        // ---- the switches

        public static void Neither() => Set(false, false);
        public static void Kits() => Set(true, false);
        public static void Skirts() => Set(false, true);
        public static void Both() => Set(true, true);

        public static void Set(bool kits, bool skirts)
        {
            KitShelf.On = kits;
            LoftSkirts.On = skirts;
            KitShelf.Forget();
            string asked = System.IO.Path.Combine(Application.dataPath, "..", "Live", "kit-folder.txt");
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

        public static void Wearer() => Pick(Who.Wearer);
        public static void KitRider() => Pick(Who.KitRider);
        public static void Strider() => Pick(Who.Strider);
        public static void Walker() => Pick(Who.Walker);
        public static void Kneeler() => Pick(Who.Kneeler);
        public static void Rider() => Pick(Who.Rider);
        public static void Fallen() => Pick(Who.Fallen);

        /// <summary>A kit's wearer, on foot or mounted; the next deepest stride; a man walking; one on a knee; one in the saddle; one down.</summary>
        public enum Who { Wearer, KitRider, Strider, Walker, Kneeler, Rider, Fallen }

        private static double Worth(Who who, int i)
        {
            FrameBuffer f = Viewer.Drawn;
            bool mounted = FrameFlags.Mounted(f.Flags[i]), up = FrameFlags.State(f.Flags[i]) == FrameFlags.Up, kit = Viewer.Bodies.KitLevelOf(i) >= 0;
            switch (who)
            {
                case Who.Wearer: return kit ? 1 : 0;
                case Who.KitRider: return kit && mounted ? 1 : 0;
                case Who.Rider: return mounted && up ? 1 : 0;
                case Who.Fallen: return up || mounted ? 0 : 1;
            }
            if (mounted || !up) return 0;
            double apart = Apart(i);
            if (who == Who.Walker) return apart > 15 && apart < 32 ? 1 : 0;
            if (who == Who.Strider) return apart - 35;
            float ground = Mathf.Min(f.Particle(i, P.LFoot).y, f.Particle(i, P.RFoot).y);
            return 0.22 - (Mathf.Min(f.Particle(i, P.LKnee).y, f.Particle(i, P.RKnee).y) - ground);
        }

        // how far the two thighs are apart (degrees)
        private static double Apart(int i)
        {
            FrameBuffer f = Viewer.Drawn;
            return Vector3.Angle(f.Particle(i, P.LKnee) - f.Particle(i, P.LHip), f.Particle(i, P.RKnee) - f.Particle(i, P.RHip));
        }

        // (the best after the last one picked: a second call gives the next)
        private static Who _who;
        private static readonly HashSet<int> Seen = new HashSet<int>();

        private static void Pick(Who who)
        {
            if (!TryPick(who)) throw new InvalidOperationException("no more of: " + who);
        }

        /// <summary>The next man of the kind asked taken up, the camera before him; false where there is none left (the next call begins again).</summary>
        public static bool TryPick(Who who)
        {
            if (who != _who) Seen.Clear();
            _who = who;
            int best = -1;
            double most = 0;
            for (int i = 0; i < Viewer.Source.FighterCount; i++)
            {
                if (Seen.Contains(i) || !Viewer.Bodies.Lofted(i)) continue;
                double w = Worth(who, i);
                if (w > most) { most = w; best = i; }
            }
            if (best < 0) { Seen.Clear(); return false; }
            Seen.Add(best);
            _man = best;
            _side = 0;
            FighterInfo info = Viewer.Source.Fighter(best);
            Debug.Log("[kits] man " + best + " " + info.Name + " (" + info.Dress?.Kind + "/" + info.Dress?.Design + "), " + who + (Viewer.Bodies.CrowdMan(best) ? ", crowd" : ", lead") + ", kit level " + Viewer.Bodies.KitLevelOf(best));
            Front();
            return true;
        }

        /// <summary>The man in this outfit ("knight/9"; "ashigaru/*": any of its designs), and in a kit unless <paramref name="kitted"/> is false, worth the most (over 0) by <paramref name="worth"/> taken up, the camera before him; false for none.</summary>
        public static bool TryTake(string outfit, Func<int, double> worth, bool kitted = true)
        {
            int best = -1;
            double most = 0;
            for (int i = 0; i < Viewer.Source.FighterCount; i++)
            {
                DressInputs dress = Viewer.Source.Fighter(i).Dress;
                if (dress == null || dress.Kind + "/" + (int)dress.Design != outfit && dress.Kind + "/*" != outfit || kitted && Viewer.Bodies.KitLevelOf(i) < 0) continue;
                double w = worth(i);
                if (w > most) { most = w; best = i; }
            }
            if (best < 0) return false;
            _man = best;
            _side = 0;
            Debug.Log("[kits] man " + best + " " + Viewer.Source.Fighter(best).Name + " (" + outfit + ")" + (Viewer.Bodies.CrowdMan(best) ? ", crowd" : ", lead"));
            Whole();
            return true;
        }

        /// <summary>(the light's check sheet, Tools~/live/lightsheet.sh) The outfit <see cref="Take"/> takes a man of, on his feet before in the saddle; <see cref="Portrait"/>: his face.</summary>
        public static string Want = "knight/*";
        public static void Take()
        {
            if (!TryTake(Want, i => FrameFlags.State(Viewer.Drawn.Flags[i]) == FrameFlags.Up ? 1 + Stands(i) : 0, kitted: false)) throw new InvalidOperationException("nobody in " + Want);
            Look(25);
        }
        public static void Portrait() => Face(25);
        public static void FaceBack() => Face(150);
        public static void HideHats() => HelmetDresser.AllOff = true;
        public static void ShowHats() => HelmetDresser.AllOff = false;

        /// <summary>On his feet; down; and how near (0 to 1 over 1.2 m) the nearest standing man of the other side is to him, he standing too.</summary>
        public static double Stands(int i) => FrameFlags.State(Viewer.Drawn.Flags[i]) == FrameFlags.Up && !FrameFlags.Mounted(Viewer.Drawn.Flags[i]) ? 1 : 0;
        public static double Lies(int i) => FrameFlags.State(Viewer.Drawn.Flags[i]) == FrameFlags.Up ? 0 : 1;
        public static double Closes(int i)
        {
            if (Stands(i) == 0) return 0;
            double near = 1.2;
            for (int j = 0; j < Viewer.Source.FighterCount; j++)
                if (Viewer.Source.Fighter(j).Corner != Viewer.Source.Fighter(i).Corner && Stands(j) > 0) near = Math.Min(near, (Viewer.Drawn.Particle(i, P.Pelvis) - Viewer.Drawn.Particle(j, P.Pelvis)).magnitude);
            return 1 - near / 1.2;
        }

        /// <summary>How crossed a man's arms are on a weapon both hands hold (his shoulders turned from his hips, his arms before him).</summary>
        public static double Poles(int i)
        {
            FrameBuffer f = Viewer.Drawn;
            if (Stands(i) == 0 || !FrameFlags.HasMain(f.Flags[i])) return 0;
            Vector3 a = new Vector3(f.Main[i * 6], f.Main[i * 6 + 1], f.Main[i * 6 + 2]), b = new Vector3(f.Main[i * 6 + 3], f.Main[i * 6 + 4], f.Main[i * 6 + 5]), way = (b - a).normalized;
            foreach (int hand in new[] { P.LHand, P.RHand }) if (Vector3.Cross(f.Particle(i, hand) - a, way).magnitude > 0.1f) return 0;
            Vector3 shoulders = f.Particle(i, P.LShoulder) - f.Particle(i, P.RShoulder), hips = f.Particle(i, P.LHip) - f.Particle(i, P.RHip);
            return 0.1 + Vector3.Angle(shoulders, hips) / 90 + (f.Particle(i, P.LHand) - f.Particle(i, P.RHand)).magnitude;
        }

        /// <summary>How far drawn a bow is: one arm out, the other's hand back by the head.</summary>
        public static double Draws(int i)
        {
            FrameBuffer f = Viewer.Drawn;
            if (FrameFlags.State(f.Flags[i]) != FrameFlags.Up || !FrameFlags.HasMain(f.Flags[i])) return 0;
            Vector3 l = f.Particle(i, P.LHand), r = f.Particle(i, P.RHand), head = f.Particle(i, P.Head);
            return Math.Max(0, (l - r).magnitude - 0.35 - Math.Max(0, Math.Min((l - head).magnitude, (r - head).magnitude) - 0.3));
        }

        /// <summary>A man down with an arm under him.</summary>
        public static double LiesOnArm(int i)
        {
            FrameBuffer f = Viewer.Drawn;
            if (Lies(i) == 0) return 0;
            Vector3 neck = f.Particle(i, P.Neck), hips = f.Particle(i, P.Pelvis);
            double worth = 0.05;
            foreach (int at in new[] { P.LElbow, P.RElbow, P.LHand, P.RHand })
            {
                Vector3 p = f.Particle(i, at), on = Vector3.Lerp(neck, hips, Mathf.Clamp01(Vector3.Dot(p - neck, hips - neck) / (hips - neck).sqrMagnitude));
                if (p.y < on.y) worth = Math.Max(worth, 0.5 - new Vector2(p.x - on.x, p.z - on.z).magnitude);
            }
            return worth;
        }

        /// <summary>The held fight played on two frames.</summary>
        public static void StepTwo()
        {
            LiveHold.Steps = 2;
            Time.captureDeltaTime = 1f / 60f;
            LiveHold.Run();
        }

        /// <summary>How far (m) the higher of the first man's hands is over his head, and how far he and the second are apart: when to stop a duel.</summary>
        public static float HandOverHead(BattleViewer viewer)
        {
            FrameBuffer f = viewer.Drawn;
            return Mathf.Max(f.Particle(0, P.LHand).y, f.Particle(0, P.RHand).y) - f.Particle(0, P.Head).y;
        }

        public static float Apart(BattleViewer viewer)
        {
            FrameBuffer f = viewer.Drawn;
            Vector3 d = f.Particle(0, P.Pelvis) - f.Particle(1, P.Pelvis);
            d.y = 0;
            return d.magnitude;
        }

        /// <summary>The held fight played on so many frames (30: half a second, enough to see a cloth move between two stills).</summary>
        public static void Steps(int frames)
        {
            LiveHold.Steps = Math.Max(1, frames);
            Time.captureDeltaTime = 1f / 60f;
            LiveHold.Run();
        }

        // ---- the flags (the armies' standards and the places' own: whichever were cloth in the last frame drawn)

        private enum Flags { Borne, Down, Place }
        private static Flags _flags;
        private static readonly HashSet<Vector3Int> FlagsSeen = new HashSet<Vector3Int>();
        private static FlagCloths.Found _flag;
        private static bool _flagPicked;

        /// <summary>The next standard carried by a man on his feet or in the saddle, the camera to its side some 6 m off, the whole flag and staff in the frame.</summary>
        public static void Bearer() => PickFlag(Flags.Borne);
        /// <summary>The next standard that lies (dropped, or its bearer down), staff and cloth on the ground in the frame.</summary>
        public static void BearerDown() => PickFlag(Flags.Down);
        /// <summary>The next flag of the place itself (over a fort, at a ship's stern, a wall's banner, a pennon), the camera some 8 m from it.</summary>
        public static void PlaceFlag() => PickFlag(Flags.Place);

        private static void PickFlag(Flags which)
        {
            if (which != _flags) FlagsSeen.Clear();
            _flags = which;
            FrameBuffer f = Viewer.Drawn;
            List<FlagCloths.Found> all = FlagCloths.All();
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Vector3 eye = director != null && director.Holding ? director.HoldEye : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);
            int best = -1;
            float nearest = float.MaxValue;
            for (int k = 0; k < all.Count; k++)
            {
                FlagCloths.Found a = all[k];
                bool up = !a.Hung && a.Bearer >= 0 && a.Bearer < f.FighterCount && FrameFlags.State(f.Flags[a.Bearer]) == FrameFlags.Up;
                if (which == Flags.Place ? !a.Hung : a.Hung || up != (which == Flags.Borne)) continue;
                if (FlagsSeen.Contains(Vector3Int.RoundToInt(a.Top * 2f))) continue;
                float far = (a.Top - eye).sqrMagnitude;
                if (far < nearest) { nearest = far; best = k; }
            }
            // (what the battle has for standards, so that one without cloth is named: every kind of standard among its weapons against the cloths found)
            var kinds = new StringBuilder();
            for (int w = 0; w < Viewer.Source.Weapons.Count; w++)
            {
                string kind = Viewer.Source.Weapons[w].Kind;
                if (Array.IndexOf(StandardCloths.Kinds, kind) >= 0 || kind == "tug") kinds.Append(kinds.Length > 0 ? ", " : "").Append(kind);
            }
            int borne = 0, lying = 0, hung = 0;
            foreach (FlagCloths.Found a in all) { if (a.Hung) hung++; else if (a.Bearer >= 0) borne++; else lying++; }
            string census = "cloth flags now: " + borne + " carried, " + lying + " without a bearer, " + hung + " of the place; the battle's standards by weapon: " + (kinds.Length > 0 ? kinds.ToString() : "none") + "; cloth " + (FlagCloths.On ? "on" : "OFF");
            if (best < 0)
            {
                FlagsSeen.Clear();
                _flagPicked = false;
                throw new InvalidOperationException("no more of: " + which + " (" + census + ")");
            }
            _flag = all[best];
            _flagPicked = true;
            FlagsSeen.Add(Vector3Int.RoundToInt(_flag.Top * 2f));
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[flags] {0}: {1}, {2:F2} by {3:F2} m, level {4}{5}{6}, top at {7:F1},{8:F1},{9:F1}; {10}", which, _flag.Name, _flag.Width, _flag.Height, _flag.Level, _flag.Picture ? ", picture" : "",
                _flag.Bearer >= 0 ? ", bearer " + _flag.Bearer + " " + Viewer.Source.Fighter(_flag.Bearer).Name : "", _flag.Top.x, _flag.Top.y, _flag.Top.z, census));
            FlagFace(0);
        }

        /// <summary>The held camera round the flag picked: <paramref name="degrees"/> from square on to the way it flies (0 and 180: its two faces; 90: from downwind, along it).</summary>
        public static void FlagFace(float degrees)
        {
            if (!_flagPicked) throw new InvalidOperationException("pick a flag first");
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            // (the way the cloth flies: down the wind where it blows, else as it was hung)
            var wind = new Vector3((float)ClothWind.AirX, 0f, SimDrawn.Z((float)ClothWind.AirZ));
            Vector3 fly = wind.magnitude > 1.5f ? wind.normalized : new Vector3(_flag.Out.x, 0f, _flag.Out.z);
            fly = fly.sqrMagnitude > 1e-6f ? fly.normalized : Vector3.right;
            Vector3 side = Vector3.Cross(Vector3.up, fly);
            bool down = _flags == Flags.Down;
            float foot = _flag.Top.y - _flag.Height;
            if (!_flag.Hung && _flag.Bearer >= 0) foot = Mathf.Min(Viewer.Drawn.Particle(_flag.Bearer, P.LFoot).y, Viewer.Drawn.Particle(_flag.Bearer, P.RFoot).y);
            float tall = Mathf.Max(_flag.Height, _flag.Top.y - foot), away = _flag.Hung ? Mathf.Max(8f, 2.4f * Mathf.Max(_flag.Width, _flag.Height)) : Mathf.Max(6f, 1.7f * Mathf.Max(tall, _flag.Width));
            Vector3 aim = down
                ? _flag.Top + 0.5f * (_flag.Out * _flag.Width + _flag.Down * _flag.Height)
                : _flag.Hung ? _flag.Top + _flag.Down * (0.5f * _flag.Height) + fly * (0.4f * _flag.Width)
                : new Vector3(_flag.Top.x, _flag.Top.y - tall / 3f, _flag.Top.z) + fly * (0.3f * _flag.Width);
            director.HoldEye = aim + Quaternion.AngleAxis(degrees, Vector3.up) * side * away + Vector3.up * (down ? 2.2f : 0.3f);
            director.HoldAim = aim;
            director.HoldFov = 40f;
            director.HoldFirst = true;
            director.Holding = true;
        }

        // ---- from where

        public static void Front() => Look(25);
        public static void LeftSide() => Look(100);
        public static void Back() => Look(190);
        public static void RightSide() => Look(-60);
        public static void Near() { _away = 1.7f; Look(_side); }
        public static void Whole() { _away = 3.2f; if (_man >= 0) Look(_side); }
        /// <summary>From where a man is some 280 px tall at 1440p: the crowd level, close.</summary>
        public static void Middle() { _away = 7f; Look(_side); }
        public static void Far() { _away = 14f; Look(_side); }
        public static void Away(float metres) { _away = metres; Look(_side); }
        public static void Low() { _high = -0.45f; Look(_side); _high = 0.35f; }

        /// <summary>The held camera round the man picked: <paramref name="degrees"/> from straight ahead of him.</summary>
        public static void Look(float degrees)
        {
            if (_man < 0) throw new InvalidOperationException("pick a man first");
            _side = degrees;
            FrameBuffer f = Viewer.Drawn;
            Vector3 ahead = SimDrawn.Cross(f.Particle(_man, P.LHip) - f.Particle(_man, P.RHip), Vector3.up);
            ahead.y = 0;
            ahead = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.right;
            Vector3 aim = f.Particle(_man, P.Pelvis) + Vector3.up * (_away < 2f ? 0.3f : 0.05f);
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            director.HoldEye = aim + Quaternion.AngleAxis(degrees, Vector3.up) * ahead * _away + Vector3.up * _high;
            director.HoldAim = aim;
            director.HoldFov = 40f;
            director.HoldFirst = true;
            director.Holding = true;
        }

        /// <summary>His face, as a portrait: <paramref name="degrees"/> from straight ahead of it, his head's own bearing.</summary>
        public static void Face(float degrees, float high = -0.1f)
        {
            Look(degrees);
            if (!Viewer.Bodies.HeadFrame(_man, out BoneFrame head)) return;
            FighterInfo info = Viewer.Source.Fighter(_man);
            Debug.Log("[kits] hat of man " + _man + ": " + Viewer.Helmets?.Sits(_man) + "; his head " + info.Body.Lengths[BodyRecord.HeadRadius].ToString("F4", CultureInfo.InvariantCulture) + ", helm '" + info.Body.Face?.HelmKind + "' " + info.Body.Face?.HelmFlags + ", hair " + info.Body.Face?.Cast?.HairStyle + ", " + info.Body.Face?.Cast?.FaceId);
            var ahead = new Vector3((float)head.X.X, 0f, (float)SimDrawn.Z(head.X.Z)).normalized;
            Vector3 aim = Viewer.Drawn.Particle(_man, P.Head);
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            director.HoldEye = aim + Quaternion.AngleAxis(degrees, Vector3.up) * ahead * 0.85f + Vector3.up * high;
            director.HoldAim = aim;
            director.HoldFov = 26f;
        }

        // ---- the Ming soldiers' two hats (KitRecipes.Second)

        /// <summary>
        /// Six soldiers side by side from before them, two or three in the red hat: the closest such row of one side. The man of them in red nearest its middle is the one picked
        /// (<see cref="HatNear"/>).
        /// </summary>
        public static void HatRow()
        {
            FrameBuffer f = Viewer.Drawn;
            var men = new List<int>();
            int red = 0;
            for (int i = 0; i < Viewer.Source.FighterCount; i++)
            {
                if (Stands(i) == 0 || Viewer.Bodies.KitLevelOf(i) < 0 || KitRecipes.Without(KitShelf.Of(Viewer.Source.Fighter(i).Dress)?.Name ?? "", i) == null) continue;
                men.Add(i);
                if (KitRecipes.Second(i)) red++;
            }
            Debug.Log("[kits] " + red + " of " + men.Count + " Ming soldiers on their feet in the red hat");
            List<int> row = null;
            double best = double.MaxValue;
            foreach (int i in men)
            {
                Vector3 ahead = AheadOf(i), at = f.Particle(i, P.Pelvis);
                // (a pace before or behind him counts as three to the side)
                double Off(int j) { Vector3 d = f.Particle(j, P.Pelvis) - at; float depth = Vector3.Dot(d, ahead); return Math.Sqrt(Math.Max(0, d.sqrMagnitude - depth * depth)) + 3 * Math.Abs(depth) + (Vector3.Dot(AheadOf(j), ahead) < 0.7f ? 5 : 0); }
                var six = new List<int>(men);
                six.RemoveAll(j => Viewer.Source.Fighter(j).Corner != Viewer.Source.Fighter(i).Corner);
                six.Sort((a, b) => Off(a).CompareTo(Off(b)));
                if (six.Count < 6) continue;
                six.RemoveRange(6, six.Count - 6);
                int reds = six.FindAll(KitRecipes.Second).Count;
                double worth = Off(six[5]) + (reds == 2 || reds == 3 ? 0 : 50);
                if (worth < best) { best = worth; row = six; }
            }
            if (row == null) throw new InvalidOperationException("no six Ming soldiers on their feet");
            Vector3 middle = Vector3.zero, way = Vector3.zero;
            foreach (int i in row) { middle += f.Particle(i, P.Pelvis) / 6f; way += AheadOf(i); }
            way.Normalize();
            float wide = 0, near = float.MaxValue;
            foreach (int i in row)
            {
                Vector3 d = f.Particle(i, P.Pelvis) - middle;
                wide = Mathf.Max(wide, Vector3.Cross(d, way).magnitude);
                if (KitRecipes.Second(i) && d.magnitude < near) { near = d.magnitude; _man = i; }
            }
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            director.HoldAim = middle + Vector3.up * 0.15f;
            // (from where nobody else stands before them: straight ahead first, then more and more to a side and from higher)
            float far = Mathf.Max(3.2f, wide * 2f + 1.6f);
            Vector3 eye = Vector3.zero;
            int least = int.MaxValue;
            foreach (float high in new[] { 0.55f, 1.4f })
                foreach (float side in new[] { 0f, 18f, -18f, 36f, -36f, 54f, -54f })
                {
                    Vector3 from = middle + Quaternion.AngleAxis(side, Vector3.up) * way * far + Vector3.up * high;
                    int before = Before(from, row);
                    if (before < least) { least = before; eye = from; }
                }
            director.HoldEye = eye;
            if (least > 0) Debug.Log("[kits] the row: " + least + " others still stand in the way");
            director.HoldFov = 40f;
            director.HoldFirst = true;
            director.Holding = true;
            Debug.Log("[kits] a row of " + string.Join(", ", row.ConvertAll(i => i + (KitRecipes.Second(i) ? " (red)" : ""))));
        }

        /// <summary>How many times another man, or a horse under him, stands between a place and one of these men (within 0.45 m of the line to his head or his hips, a rider's 1.1 m).</summary>
        private static int Before(Vector3 eye, List<int> row)
        {
            FrameBuffer f = Viewer.Drawn;
            int n = 0;
            foreach (int i in row)
                foreach (int at in new[] { P.Head, P.Pelvis })
                {
                    Vector3 to = f.Particle(i, at);
                    for (int j = 0; j < Viewer.Source.FighterCount; j++)
                    {
                        if (row.Contains(j)) continue;
                        bool rides = FrameFlags.Mounted(f.Flags[j]);
                        Vector3 his = f.Particle(j, P.Pelvis);
                        // (level: a man is as tall as the line is high, near enough, unless he lies)
                        if (Lies(j) > 0 && !rides) continue;
                        Vector2 a = new Vector2(eye.x, eye.z), b = new Vector2(to.x, to.z), c = new Vector2(his.x, his.z), d = b - a;
                        float share = Mathf.Clamp01(Vector2.Dot(c - a, d) / d.sqrMagnitude);
                        if (share < 0.97f && (a + d * share - c).magnitude < (rides ? 1.1f : 0.45f)) n++;
                    }
                }
            return n;
        }

        /// <summary>The head of the man in red <see cref="HatRow"/> picked.</summary>
        public static void HatNear() => Face(12, 0.02f);

        private static Vector3 AheadOf(int i)
        {
            FrameBuffer f = Viewer.Drawn;
            Vector3 ahead = SimDrawn.Cross(f.Particle(i, P.LHip) - f.Particle(i, P.RHip), Vector3.up);
            ahead.y = 0;
            return ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.right;
        }

        /// <summary>A line on what a still of the man picked shows, for its caption.</summary>
        public static void Caption()
        {
            if (_man < 0) return;
            var o = new StringBuilder("[kits] man " + _man + " from " + _side.ToString("F0", CultureInfo.InvariantCulture) + " degrees");
            if (Viewer.Bodies.FramesOf(_man) is BoneFrame[] b)
                o.AppendFormat(CultureInfo.InvariantCulture, ", thighs {0:F0} and {1:F0} from plumb, hips' rise {2:F2}", Math.Acos(Math.Max(-1, Math.Min(1, -b[Rig.LThigh].Y.Y))) * 180 / Math.PI, Math.Acos(Math.Max(-1, Math.Min(1, -b[Rig.RThigh].Y.Y))) * 180 / Math.PI, b[Rig.Pelvis].Y.Y);
            Debug.Log(o.ToString());
        }
    }
}
