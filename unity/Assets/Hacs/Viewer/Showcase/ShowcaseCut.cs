using System;
using System.Collections.Generic;
using UnityEngine;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase
{
    /// <summary>The flagship's shots (slice F1), each a camera of its own over a stretch of the fight.</summary>
    public enum CutKind { Crane, LowTrack, ShoulderA, ShoulderB, Faces, SlowBlow, WideEnd, IntoSun }

    /// <summary>Where a shot's camera is at a moment of the clip: its eye, aim, lens and focus, whether a fill light stands by it, and whether this frame is the shot's first.</summary>
    public struct CutCamera
    {
        public Vector3 Eye, Aim;
        public float Fov, Aperture, Focal, Focus;
        public bool Fill, First;
        public int Shot;
        public CutKind Kind;
    }

    /// <summary>
    /// The flagship clip's cut (slice F1): a cinematic edit of one recorded fight, planned from the fight's own key moments. The record's events (the ticker's: where blades
    /// meet, a clash, a parry, a block, a glance, and where a blow lands, and the kill) are scored and the best spread over the fight are kept; a fight with none falls back to
    /// the peaks of the men's hands' speed. Shots: an establishing crane up out of the grass, a low tracking shot, over the shoulder of each man (shallow focus), a slow push-in
    /// on a face under its helmet, three-quarter front from the sun's side, with a fill light by the camera, the decisive blow at a third of its speed, and a wide to end. Each
    /// shot plays its stretch of the fight, the fight's time only going forward (the edit leaves out what lies between two shots, never shows a stretch twice). The cameras
    /// follow the two men's smoothed track (half a second each way), so nothing in them shakes with a frame.
    /// Deterministic: the same fight gives the same cut, frame for frame.
    /// </summary>
    public sealed class ShowcaseCut
    {
        public sealed class Shot
        {
            public CutKind Kind;
            /// <summary>Seconds of the clip it starts and ends at; seconds of the fight it starts at, and fight seconds a clip second.</summary>
            public float ClipFrom, ClipTo, FightFrom, Speed;
            /// <summary>The moment it is cut round (fight seconds; -1 none), and what it is.</summary>
            public float Moment = -1;
            public string Why = "";
            public float FightTo => FightFrom + (ClipTo - ClipFrom) * Speed;
        }

        /// <summary>A key moment of the fight: its time (s), kind, the men, the point (Unity axes) and its score.</summary>
        public struct Moment
        {
            public float Seconds;
            public string Kind;
            public int A, B;
            public Vector3 Point;
            public float Score;
            public bool Steel;
        }

        public readonly List<Shot> Shots = new List<Shot>();
        public readonly List<Moment> Moments = new List<Moment>();
        /// <summary>Every steel-on-steel and blow of the record (fight seconds), for the sparks.</summary>
        public readonly List<Moment> All = new List<Moment>();
        public float ClipSeconds => Shots.Count > 0 ? Shots[Shots.Count - 1].ClipTo : 0;
        public int A { get; private set; }
        public int B { get; private set; }
        public float FightSeconds { get; private set; }
        /// <summary>The unit way toward the sun (Unity axes, level): the side the faces are shot from.</summary>
        public Vector3 SunSide { get; private set; }
        /// <summary>Where the ground is (Unity world position -> height), or null: flat at 0.</summary>
        public Func<Vector3, float> Ground;
        /// <summary>The floor's half sizes (the rail): the low cameras stay inside it.</summary>
        public float HalfX = 20, HalfZ = 12;

        private float _frameSeconds;
        private Vector3[] _pelvisA, _pelvisB, _headA, _headB, _mid, _axis;
        private bool _intoSun;

        private static readonly string[] SteelKinds = { "clash", "bladeBlock", "parry", "blocked", "deflect", "glance" };
        private static readonly string[] BlowKinds = { "killed", "landed", "staggered", "disarmed", "weaponBroke", "shieldBroke" };

        public static bool IsSteel(string kind) => Array.IndexOf(SteelKinds, kind) >= 0;
        public static bool IsBlow(string kind) => Array.IndexOf(BlowKinds, kind) >= 0;

        private static float ScoreOf(string kind)
        {
            switch (kind)
            {
                case "killed": return 6;
                case "landed": return 4;
                case "clash": case "bladeBlock": return 3.2f;
                case "parry": case "blocked": return 2.8f;
                case "deflect": case "glance": return 2.2f;
                case "staggered": case "disarmed": case "weaponBroke": case "shieldBroke": return 3;
                default: return 0;
            }
        }

        /// <summary>Plan the cut of <paramref name="source"/>, its cameras on the side of <paramref name="toSun"/> (Unity axes; its level part is used).</summary>
        /// <param name="intoSun">The opening is the wood's (F2: low, behind a man, into the sun past the trunks, as the video opens), not the crane.</param>
        public static ShowcaseCut Plan(IFrameSource source, Vector3 toSun, float clipSeconds = 21f, bool intoSun = false)
        {
            var cut = new ShowcaseCut { _intoSun = intoSun };
            cut.Make(source, toSun, clipSeconds);
            return cut;
        }

        private void Make(IFrameSource source, Vector3 toSun, float clipSeconds)
        {
            _frameSeconds = source.FrameSeconds;
            int n = source.FrameCount;
            FightSeconds = (n - 1) * _frameSeconds;
            // the two men: the first of corner 0, and the man of the other corner nearest him at the start
            var buffer = source.CreateBuffer();
            source.ReadFrame(0, buffer);
            A = -1; B = -1;
            for (int i = 0; i < source.FighterCount && A < 0; i++) if (source.Fighter(i).Corner == 0) A = i;
            if (A < 0) A = 0;
            float best = float.MaxValue;
            for (int i = 0; i < source.FighterCount; i++)
            {
                if (i == A || source.Fighter(i).Corner == source.Fighter(A).Corner) continue;
                float d = (buffer.Particle(i, P.Pelvis) - buffer.Particle(A, P.Pelvis)).sqrMagnitude;
                if (d < best) { best = d; B = i; }
            }
            if (B < 0) B = Math.Min(1, source.FighterCount - 1);

            // the men's track, frame by frame, and the hands' speed (the fallback's moments)
            _pelvisA = new Vector3[n]; _pelvisB = new Vector3[n]; _headA = new Vector3[n]; _headB = new Vector3[n];
            var hands = new float[n];
            Vector3 lastA = Vector3.zero, lastB = Vector3.zero;
            for (int f = 0; f < n; f++)
            {
                source.ReadFrame(f, buffer);
                _pelvisA[f] = buffer.Particle(A, P.Pelvis); _pelvisB[f] = buffer.Particle(B, P.Pelvis);
                _headA[f] = buffer.Particle(A, P.Head); _headB[f] = buffer.Particle(B, P.Head);
                Vector3 ta = new Vector3(buffer.Main[A * 6 + 3], buffer.Main[A * 6 + 4], buffer.Main[A * 6 + 5]);
                Vector3 tb = new Vector3(buffer.Main[B * 6 + 3], buffer.Main[B * 6 + 4], buffer.Main[B * 6 + 5]);
                if (f > 0) hands[f] = Mathf.Max((ta - lastA).magnitude, (tb - lastB).magnitude) / _frameSeconds;
                lastA = ta; lastB = tb;
            }
            int w = Mathf.Max(1, Mathf.RoundToInt(0.5f / _frameSeconds));
            _pelvisA = Smooth(_pelvisA, w); _pelvisB = Smooth(_pelvisB, w); _headA = Smooth(_headA, w / 2 + 1); _headB = Smooth(_headB, w / 2 + 1);
            _mid = new Vector3[n]; _axis = new Vector3[n];
            for (int f = 0; f < n; f++)
            {
                _mid[f] = (_pelvisA[f] + _pelvisB[f]) * 0.5f;
                Vector3 axis = Flat(_pelvisB[f] - _pelvisA[f]);
                _axis[f] = axis.sqrMagnitude > 1e-4f ? axis.normalized : (f > 0 ? _axis[f - 1] : Vector3.right);
            }
            Vector3 sun = Flat(toSun);
            SunSide = sun.sqrMagnitude > 1e-6f ? sun.normalized : Vector3.forward;

            // the key moments: the record's events, else the peaks of the hands' speed
            foreach (FightEvent e in source.Events)
            {
                float score = ScoreOf(e.Kind);
                if (score <= 0 || e.Frame < 0 || e.Frame >= n) continue;
                var m = new Moment { Seconds = e.Frame * _frameSeconds, Kind = e.Kind, A = e.A, B = e.B, Point = e.Point, Score = score, Steel = IsSteel(e.Kind) };
                All.Add(m);
            }
            if (All.Count == 0)
            {
                for (int f = 2; f < n - 2; f++)
                    if (hands[f] > 6f && hands[f] >= hands[f - 1] && hands[f] >= hands[f + 1] && hands[f] >= hands[f - 2] && hands[f] >= hands[f + 2])
                        All.Add(new Moment { Seconds = f * _frameSeconds, Kind = "swing", A = A, B = B, Score = hands[f] / 6f, Steel = false });
            }
            PlanShots(clipSeconds);
        }

        private void PlanShots(float clipSeconds)
        {
            // the decisive moment: the kill, else the last blow that landed, else the best moment
            int decisive = -1;
            for (int i = 0; i < All.Count; i++) if (All[i].Kind == "killed") decisive = i;
            if (decisive < 0) for (int i = 0; i < All.Count; i++) if (All[i].Kind == "landed") decisive = i;
            if (decisive < 0) for (int i = 0; i < All.Count; i++) if (decisive < 0 || All[i].Score > All[decisive].Score) decisive = i;
            // the fight's time only goes forward through the cut (an edit leaves out what lies between two shots, never shows a stretch twice): the crane over the opening,
            // the decisive blow slowed near the end, and the moments' shots in the stretch between
            const float slowSpeed = 0.34f, slowSeconds = 3.4f, slowLead = 0.65f, gap = 2.4f, edge = 1.0f;
            float crane = Mathf.Clamp(FightSeconds * 0.22f, 2.4f, 3.4f);
            float slowFrom = decisive >= 0 ? Mathf.Clamp(All[decisive].Seconds - slowLead, crane, Mathf.Max(crane, FightSeconds - slowSeconds * slowSpeed)) : FightSeconds;
            if (decisive >= 0 && All[decisive].Seconds < slowFrom + 0.2f) decisive = -1; // too early in the fight to be its end: no slowed blow
            if (decisive < 0) slowFrom = FightSeconds;

            // four moments between, the best spread out (each at least 2.4 s from the others, a second clear of the crane and of the slowed blow), in time order
            var picked = new List<int>();
            var order = new List<int>();
            for (int i = 0; i < All.Count; i++) if (i != decisive && All[i].Seconds > crane + edge && All[i].Seconds < slowFrom - edge) order.Add(i);
            order.Sort((x, y) => All[y].Score != All[x].Score ? All[y].Score.CompareTo(All[x].Score) : All[x].Seconds.CompareTo(All[y].Seconds));
            foreach (int i in order)
            {
                bool clear = true;
                foreach (int j in picked) if (Mathf.Abs(All[i].Seconds - All[j].Seconds) < gap) clear = false;
                if (clear) picked.Add(i);
                if (picked.Count == 4) break;
            }
            picked.Sort((x, y) => All[x].Seconds.CompareTo(All[y].Seconds));
            foreach (int i in picked) Moments.Add(All[i]);
            if (decisive >= 0) Moments.Add(All[decisive]);

            // the shots: a crane over the opening, one round each moment (low tracking, over each shoulder, the faces: the moment at 60% of its nominal length, cut
            // short where the next moment's stretch starts, halfway between the two), the decisive blow slowed, a wide after it
            // (fewer moments drop the second shoulder first, then the first: the faces and the low tracking shot stay)
            CutKind[] kinds = picked.Count >= 4 ? new[] { CutKind.LowTrack, CutKind.ShoulderA, CutKind.ShoulderB, CutKind.Faces }
                : picked.Count == 3 ? new[] { CutKind.LowTrack, CutKind.ShoulderA, CutKind.Faces }
                : picked.Count == 2 ? new[] { CutKind.LowTrack, CutKind.Faces } : new[] { CutKind.Faces };
            float clip = 0;
            void Add(CutKind kind, float from, float seconds, float speed, float moment, string why)
            {
                Shots.Add(new Shot { Kind = kind, ClipFrom = clip, ClipTo = clip + seconds, FightFrom = from, Speed = speed, Moment = moment, Why = why });
                clip += seconds;
            }
            Add(_intoSun ? CutKind.IntoSun : CutKind.Crane, 0, crane, 1f, -1, "the opening");
            for (int k = 0; k < picked.Count; k++)
            {
                Moment m = All[picked[k]];
                float nominal = kinds[k] == CutKind.Faces ? 3.2f : 2.8f;
                float before = k > 0 ? (All[picked[k - 1]].Seconds + m.Seconds) * 0.5f : crane;
                float after = k + 1 < picked.Count ? (m.Seconds + All[picked[k + 1]].Seconds) * 0.5f : slowFrom;
                float from = Mathf.Max(before, m.Seconds - nominal * 0.6f), to = Mathf.Min(after, m.Seconds + nominal * 0.4f);
                Add(kinds[k], from, to - from, 1f, m.Seconds, m.Kind + " at " + m.Seconds.ToString("0.00") + " s");
            }
            float fightAt = Shots[Shots.Count - 1].FightTo;
            if (decisive >= 0)
            {
                Moment d = All[decisive];
                Add(CutKind.SlowBlow, slowFrom, slowSeconds, slowSpeed, d.Seconds, d.Kind + " at " + d.Seconds.ToString("0.00") + " s, at a third of its speed");
                fightAt = slowFrom + slowSeconds * slowSpeed;
            }
            // (a short fight's cut would end under 16 s: its wide stays on the wood longer, F4)
            // the wide plays what is left of the fight, at its speed if there is enough, else slowing toward a stop on the fight's last frame
            float wide = Mathf.Max(2.6f, Mathf.Min(Mathf.Max(3.6f, 16f - clip), clipSeconds - clip)), left = Mathf.Max(0, FightSeconds - fightAt);
            Add(CutKind.WideEnd, fightAt, wide, Mathf.Min(1f, left / wide), -1, "the end");
        }

        // ---- a moment of the clip

        public int ShotAt(float clipTime)
        {
            for (int i = 0; i < Shots.Count; i++) if (clipTime < Shots[i].ClipTo) return i;
            return Shots.Count - 1;
        }

        /// <summary>The fight's time (s) at <paramref name="clipTime"/> (s of the clip).</summary>
        public float FightAt(float clipTime)
        {
            Shot s = Shots[ShotAt(clipTime)];
            return Mathf.Min(FightSeconds, s.FightFrom + Mathf.Max(0, clipTime - s.ClipFrom) * s.Speed);
        }

        /// <summary>The camera at <paramref name="clipTime"/>; <paramref name="frameSeconds"/> is the clip's frame (its first frame of a shot is marked).</summary>
        public CutCamera Camera(float clipTime, float frameSeconds)
        {
            int index = ShotAt(clipTime);
            Shot s = Shots[index];
            float u = Mathf.Clamp01((clipTime - s.ClipFrom) / (s.ClipTo - s.ClipFrom));
            float e = u * u * (3 - 2 * u);
            float t = FightAt(clipTime);
            float t0 = s.FightFrom;
            Vector3 mid = At(_mid, t), axis = Dir(At(_axis, t)), mid0 = At(_mid, t0), axis0 = Dir(At(_axis, t0));
            Vector3 headA = At(_headA, t), headB = At(_headB, t);
            // the side the camera stands: toward the sun (the men lit from it), across the line between the men (the edit keeps to one side of it)
            Vector3 across0 = new Vector3(axis0.z, 0, -axis0.x);
            Vector3 side0 = Vector3.Dot(across0, SunSide) >= 0 ? across0 : -across0;
            Vector3 across = new Vector3(axis.z, 0, -axis.x);
            Vector3 side = Vector3.Dot(across, side0) >= 0 ? across : -across;
            var c = new CutCamera { Shot = index, Kind = s.Kind, First = clipTime - s.ClipFrom < frameSeconds * 0.5f };
            switch (s.Kind)
            {
                case CutKind.Crane:
                {
                    // up out of the grass on the shade side, half against the sun (the grass lit through), rising and closing on the men
                    Vector3 way = Dir(Quaternion.AngleAxis(-35f, Vector3.up) * -side0);
                    c.Eye = Lift(mid0 + way * Mathf.Lerp(14f, 8.5f, e), Mathf.Lerp(0.32f, 4.6f, e));
                    c.Aim = mid + Vector3.up * Mathf.Lerp(0.55f, 0.15f, e);
                    c.Fov = 40f; c.Aperture = Mathf.Lerp(2.0f, 5.6f, e); c.Focal = 50f;
                    break;
                }
                case CutKind.IntoSun:
                {
                    // the wood's opening (F2, as the video opens): low behind the man farther from the sun, looking past him and the other into the sun, the
                    // trunks black against the mist burning white; creeping in at a walk
                    Vector3 pa = At(_pelvisA, t), pb = At(_pelvisB, t);
                    Vector3 back = Vector3.Dot(pa, SunSide) <= Vector3.Dot(pb, SunSide) ? pa : pb;
                    Vector3 beside = new Vector3(SunSide.z, 0, -SunSide.x);
                    c.Eye = Lift(Inside(back - SunSide * Mathf.Lerp(3.4f, 2.6f, e) + beside * 0.8f, 0.6f), Mathf.Lerp(0.7f, 0.85f, e));
                    c.Aim = mid + SunSide * 6f + Vector3.up * 1.3f;
                    c.Fov = 44f; c.Aperture = 2.8f; c.Focal = 35f;
                    break;
                }
                case CutKind.LowTrack:
                {
                    // low beside the men and drifting along with them, a long lens
                    c.Eye = Lift(Inside(mid + side * 5.6f + axis * Mathf.Lerp(-1.4f, 1.4f, u), 0.8f), 0.55f);
                    c.Aim = mid + Vector3.up * 0.35f;
                    c.Fov = 34f; c.Aperture = 2.4f; c.Focal = 70f;
                    break;
                }
                case CutKind.ShoulderA:
                case CutKind.ShoulderB:
                {
                    // over one man's shoulder (the side toward the sun) onto the other's face, shallow focus on it, pushing in a little
                    bool a = s.Kind == CutKind.ShoulderA;
                    Vector3 near = a ? headA : headB, far = a ? headB : headA;
                    Vector3 look = Dir(Flat(far - near));
                    Vector3 shoulder = Vector3.Dot(new Vector3(look.z, 0, -look.x), side0) >= 0 ? new Vector3(look.z, 0, -look.x) : -new Vector3(look.z, 0, -look.x);
                    c.Eye = near - look * Mathf.Lerp(1.35f, 1.05f, e) + shoulder * 0.5f + Vector3.up * 0.1f;
                    c.Aim = far + Vector3.down * 0.18f;
                    c.Fov = 30f; c.Aperture = 1.8f; c.Focal = 85f;
                    break;
                }
                case CutKind.Faces:
                {
                    // a slow push in on a face under its helmet, three-quarter front from the sun's side: the face of the man who faces the sun more at the shot's
                    // start (lit from the front), the other man at the frame's edge, a fill light by the camera
                    bool onA = Vector3.Dot(Dir(At(_headB, t0) - At(_headA, t0)), SunSide) >= 0;
                    Vector3 face = onA ? headA : headB, facing = Dir(onA ? headB - headA : headA - headB);
                    Vector3 way = Dir(facing + side);
                    // (F5: from a little under the face, looking up: behind it the trunks and the lit mist, not the palisade)
                    c.Eye = face + way * Mathf.Lerp(2.7f, 1.5f, e) + Vector3.down * Mathf.Lerp(0.55f, 0.32f, e);
                    c.Aim = face + Vector3.down * 0.02f;
                    c.Fov = 26f; c.Aperture = 2.0f; c.Focal = 85f; c.Fill = true;
                    break;
                }
                case CutKind.SlowBlow:
                {
                    // the decisive blow at a third of its speed: low and close, the camera turning a little round the men
                    Vector3 round = Quaternion.AngleAxis(Mathf.Lerp(-14f, 14f, u), Vector3.up) * side;
                    c.Eye = Lift(Inside(mid + round * 2.9f - axis * 0.4f, 0.6f), 0.6f);
                    c.Aim = mid + Vector3.up * 0.45f;
                    c.Fov = 36f; c.Aperture = 2.0f; c.Focal = 60f; c.Fill = true;
                    break;
                }
                default:
                {
                    // the wide to end: high and back, pulling away
                    Vector3 way = Dir(Quaternion.AngleAxis(30f, Vector3.up) * side0);
                    c.Eye = Lift(mid0 + way * Mathf.Lerp(13f, 21f, e), Mathf.Lerp(2.8f, 6.5f, e));
                    c.Aim = mid + Vector3.up * 0.2f;
                    c.Fov = 34f; c.Aperture = 6f; c.Focal = 50f;
                    break;
                }
            }
            // never under the ground (the land rolls beyond the floor), never in it
            float ground = GroundAt(c.Eye);
            float least = s.Kind == CutKind.Crane ? 0.3f : 0.45f;
            if (c.Eye.y < ground + least) c.Eye.y = ground + least;
            c.Focus = Mathf.Max(0.5f, Vector3.Distance(c.Eye, c.Aim));
            if (s.Kind == CutKind.Crane || s.Kind == CutKind.WideEnd || s.Kind == CutKind.IntoSun) c.Focus = Vector3.Distance(c.Eye, mid + Vector3.up * 0.4f);
            return c;
        }

        private float GroundAt(Vector3 p) => Ground != null ? Ground(p) : 0f;
        private Vector3 Lift(Vector3 p, float height) => new Vector3(p.x, GroundAt(p) + height, p.z);

        /// <summary>A low camera kept inside the floor's rail (by a margin), so the rail does not cross its frame.</summary>
        private Vector3 Inside(Vector3 p, float margin)
        {
            p.x = Mathf.Clamp(p.x, -HalfX + margin, HalfX - margin);
            p.z = Mathf.Clamp(p.z, -HalfZ + margin, HalfZ - margin);
            return p;
        }

        private Vector3 At(Vector3[] track, float seconds)
        {
            float f = Mathf.Clamp(seconds / _frameSeconds, 0, track.Length - 1);
            int i = Mathf.Min((int)f, track.Length - 2);
            if (i < 0) return track[0];
            return Vector3.Lerp(track[i], track[i + 1], f - i);
        }

        private static Vector3[] Smooth(Vector3[] track, int w)
        {
            var o = new Vector3[track.Length];
            for (int f = 0; f < track.Length; f++)
            {
                Vector3 sum = Vector3.zero; float weight = 0;
                for (int k = -w; k <= w; k++)
                {
                    int g = Mathf.Clamp(f + k, 0, track.Length - 1);
                    float q = 1f - Mathf.Abs(k) / (w + 1f);
                    sum += track[g] * q; weight += q;
                }
                o[f] = sum / weight;
            }
            return o;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        private static Vector3 Dir(Vector3 v) { v = Flat(v); return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.right; }

        /// <summary>The plan in words (for the log).</summary>
        public string Describe()
        {
            var b = new System.Text.StringBuilder();
            b.Append("cut of ").Append(ClipSeconds.ToString("0.0")).Append(" s, fight ").Append(FightSeconds.ToString("0.0")).Append(" s, men ").Append(A).Append(" and ").Append(B)
             .Append(", ").Append(All.Count).Append(" moments in the record");
            foreach (Shot s in Shots)
                b.Append("\n  ").Append(s.Kind).Append(": clip ").Append(s.ClipFrom.ToString("0.00")).Append("-").Append(s.ClipTo.ToString("0.00")).Append(" s, fight ")
                 .Append(s.FightFrom.ToString("0.00")).Append("-").Append(s.FightTo.ToString("0.00")).Append(" s x").Append(s.Speed.ToString("0.00")).Append(" (").Append(s.Why).Append(')');
            return b.ToString();
        }
    }
}
