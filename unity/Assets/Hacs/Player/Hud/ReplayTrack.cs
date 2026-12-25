using System;
using System.Globalization;
using Hacs.Menu;
using Hacs.Viewer;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// Where every man of a fight held whole (LiveJsFrames.Whole) was and which way he faced, frame by frame, read once as the replay begins; and a shot's camera in the world from it
    /// (Shot.Frame's words). A man's place is evened over a third of a second either side, so a camera that goes with him does not shake with his steps.
    /// </summary>
    public sealed class ReplayTrack
    {
        private const float Even = 0.35f, Clear = 0.55f, Over = 0.15f, Sole = 0.06f;

        private readonly int _men, _frames;
        private readonly float _seconds;
        private readonly Vector3[] _at;
        private readonly Vector2[] _ahead;
        private readonly float[] _foot;
        private readonly int[] _corner;
        private readonly PairFollow _both;

        public ReplayTrack(IFrameSource source)
        {
            _men = source.FighterCount;
            _frames = source.FrameCount;
            _seconds = source.FrameSeconds;
            _at = new Vector3[_men * _frames];
            _ahead = new Vector2[_men * _frames];
            _foot = new float[_men * _frames];
            _corner = new int[_men];
            for (int m = 0; m < _men; m++) _corner[m] = source.Fighter(m).Corner;
            FrameBuffer buffer = source.CreateBuffer();
            for (int f = 0; f < _frames; f++)
            {
                source.ReadFrame(f, buffer);
                for (int m = 0; m < _men; m++)
                {
                    _at[f * _men + m] = buffer.Particle(m, Hacs.Sim.P.Pelvis);
                    _foot[f * _men + m] = Mathf.Min(buffer.Particle(m, Hacs.Sim.P.LFoot).y, buffer.Particle(m, Hacs.Sim.P.RFoot).y) - Sole;
                    Vector3 way = Hacs.Viewer.SimDrawn.Cross(buffer.Particle(m, Hacs.Sim.P.LHip) - buffer.Particle(m, Hacs.Sim.P.RHip), Vector3.up);
                    _ahead[f * _men + m] = new Vector2(way.x, way.z).normalized;
                }
            }
            int red = Array.IndexOf(_corner, 0), blue = Array.IndexOf(_corner, 1);
            if (red < 0 || blue < 0) return;
            double[] Of(int man, bool z)
            {
                var to = new double[_frames];
                for (int f = 0; f < _frames; f++) to[f] = z ? _at[f * _men + man].z : _at[f * _men + man].x;
                return to;
            }
            _both = new PairFollow(Of(red, false), Of(red, true), Of(blue, false), Of(blue, true), _seconds);
        }

        /// <summary>His pelvis at a moment, evened (between frames too: a slowed shot moves smoothly).</summary>
        public Vector3 At(int man, double t)
        {
            double at = Math.Max(0, Math.Min(_frames - 1, t / _seconds));
            int half = Mathf.Max(1, Mathf.RoundToInt(Even / _seconds)), low = (int)at;
            return Vector3.Lerp(Mean(man, low, half), Mean(man, Math.Min(_frames - 1, low + 1), half), (float)(at - low));
        }

        /// <summary>The ground he stands on, by his own lower foot, evened over a second each way: the height the drawn men have, whatever a place's height map says.</summary>
        private float Stand(int man, double t)
        {
            int frame = Mathf.Clamp((int)Math.Round(t / _seconds), 0, _frames - 1), half = Mathf.Max(1, Mathf.RoundToInt(1f / _seconds));
            float sum = 0f, weight = 0f;
            for (int k = -half; k <= half; k++)
            {
                float w = 1f + Mathf.Cos(Mathf.PI * k / (half + 1));
                sum += _foot[Mathf.Clamp(frame + k, 0, _frames - 1) * _men + man] * w;
                weight += w;
            }
            return sum / weight;
        }

        private Vector3 Mean(int man, int frame, int half)
        {
            Vector3 sum = Vector3.zero;
            float weight = 0f;
            for (int k = -half; k <= half; k++)
            {
                float w = 1f + Mathf.Cos(Mathf.PI * k / (half + 1));
                sum += _at[Mathf.Clamp(frame + k, 0, _frames - 1) * _men + man] * w;
                weight += w;
            }
            return sum / weight;
        }

        public Vector3 Ahead(int man, double t)
        {
            int frame = Mathf.Clamp((int)Math.Round(t / _seconds), 0, _frames - 1), half = Mathf.Max(1, Mathf.RoundToInt(Even / _seconds));
            Vector2 sum = Vector2.zero;
            for (int k = -half; k <= half; k++) sum += _ahead[Mathf.Clamp(frame + k, 0, _frames - 1) * _men + man];
            return sum.sqrMagnitude > 1e-6f ? new Vector3(sum.x, 0, sum.y).normalized : Vector3.forward;
        }

        /// <summary>The man nearest a point at a moment.</summary>
        public int Nearest(Vector3 to, double t)
        {
            int best = 0;
            for (int m = 1; m < _men; m++) if ((At(m, t) - to).sqrMagnitude < (At(best, t) - to).sqrMagnitude) best = m;
            return best;
        }

        private int First(int corner)
        {
            for (int m = 0; m < _men; m++) if (_corner[m] == corner) return m;
            throw new FormatException("nobody fights for " + (corner == 0 ? "red" : "blue"));
        }

        /// <summary>The man a shot's words mean ("first blue", "number 1", "near 3 -4").</summary>
        public int Man(string words, double t)
        {
            string[] w = words.Split(' ');
            float N(int i) => float.Parse(w[i], CultureInfo.InvariantCulture);
            if (w[0] == "first") return First(w[1] == "red" ? 0 : 1);
            if (w[0] == "near") return Nearest(new Vector3(N(1), 1f, N(2)), t);
            int man = (int)N(1);
            return man >= 0 && man < _men ? man : throw new FormatException("there is no man number " + man);
        }

        /// <summary>The frame a shot's numbers are in, at a moment of the fight: its middle on the ground, and its way ahead.</summary>
        public void Frame(Shot shot, double t, Func<Vector3, float> ground, out Vector3 middle, out Vector3 ahead)
        {
            middle = Vector3.zero;
            ahead = Vector3.forward;
            if (shot.Frame == "world") return;
            float foot;
            if (shot.Frame == ReplayCam.Both)
            {
                if (_both == null) throw new FormatException("there are not two to go with");
                _both.At(t, out double x, out double z, out double way, out _);
                middle = new Vector3((float)x, 1f, (float)z);
                foot = (Stand(First(0), t) + Stand(First(1), t)) / 2f;
                ahead = new Vector3(Mathf.Cos((float)way), 0, Mathf.Sin((float)way));
            }
            else if (shot.Frame == "pair")
            {
                int red = First(0), blue = First(1);
                middle = (At(red, t) + At(blue, t)) / 2f;
                foot = (Stand(red, t) + Stand(blue, t)) / 2f;
                ahead = At(blue, shot.Start) - At(red, shot.Start);
                ahead.y = 0;
                ahead = ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.forward;
            }
            else
            {
                int man = Man(shot.Man, shot.Start);
                middle = At(man, t);
                foot = Stand(man, t);
                if (shot.Frame != "with") ahead = Ahead(man, shot.Frame == "man" ? shot.Start : t);
            }
            middle.y = foot;
        }

        /// <summary>The camera of a shot at a moment of it, clear of the ground and of the men.</summary>
        public void Camera(Shot shot, double film, Func<Vector3, float> ground, out Vector3 eye, out Vector3 aim, out float fov)
        {
            double t = shot.FightAt(film);
            ShotKey k = shot.At(film);
            Frame(shot, t, ground, out Vector3 middle, out Vector3 ahead);
            Vector3 right = Vector3.Cross(Vector3.up, ahead), at = middle;
            Vector3 Place(double x, double y, double z) => at + right * (float)x + Vector3.up * (float)y + ahead * (float)z;
            eye = shot.Turned ? middle + Quaternion.AngleAxis((float)k.A, Vector3.up) * ahead * (float)k.B + Vector3.up * (float)k.C : Place(k.A, k.B, k.C);
            aim = Place(k.AimX, k.AimY, k.AimZ);
            fov = (float)k.Fov;
            if (shot.Frame == ReplayCam.Both)
            {
                _both.At(t, out _, out _, out _, out double apart);
                float back = (float)PairFollow.Back(apart), up = eye.y;
                eye = middle + (eye - middle) * back;
                eye.y = up;
            }
            for (int m = 0; m < _men; m++)
            {
                Vector3 man = At(m, t), off = eye - man;
                off.y = 0;
                if (eye.y - man.y < 1.1f && off.magnitude < Clear) eye += (off.sqrMagnitude > 1e-6f ? off.normalized : -ahead) * (Clear - off.magnitude);
            }
            eye.y = Mathf.Max(eye.y, ground(eye) + Over);
        }
    }
}
