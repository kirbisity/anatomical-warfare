using System;
using System.Collections.Generic;

namespace Hacs.Menu
{
    /// <summary>
    /// Photo mode's replay: a fight held whole is wound back and forward, run at a quarter, a half or its own speed, and the camera's place put down at moments of it; played, the
    /// camera goes through them softly (<see cref="Shot"/>), the fight at each moment's speed. The fight itself is not touched. Plain, so its rules are tested without a scene.
    /// </summary>
    public sealed class ReplayCam
    {
        public static readonly double[] Speeds = { 0.25, 0.5, 1 };
        /// <summary>Seconds of the fight a second of winding passes, and the faster one.</summary>
        public const double Wind = 1.5, WindFast = 8;
        /// <summary>Two keys nearer in the fight than this are one: the later put down stands.</summary>
        public const double Same = 0.04;

        public double First { get; private set; }
        public double Last { get; private set; }
        /// <summary>The moment of the fight shown (s).</summary>
        public double At { get; private set; }
        public bool Running;
        public int SpeedAt { get; private set; } = Speeds.Length - 1;
        public double Speed => Speeds[SpeedAt];

        /// <summary>The shot being played, and how far into it (s of film); null: the camera is free.</summary>
        public Shot Film { get; private set; }
        public double FilmAt { get; private set; }

        private struct Put { public double At, Speed; public ShotKey Pose; }
        private readonly List<Put> _put = new List<Put>();
        public int Keys => _put.Count;
        /// <summary>The man the keys are put down beside ("number 1"), moving with him; null: they stand on the ground.</summary>
        public string Beside { get; private set; }
        /// <summary>For <see cref="Follow"/>: with the two of a duel at once (PairFollow).</summary>
        public const string Both = "both";

        public void Begin(double first, double last)
        {
            First = first;
            Last = Math.Max(first, last);
            At = Last;
            Running = false;
            Film = null;
            _put.Clear();
            Beside = null;
        }

        /// <summary>Wound by <paramref name="way"/> (-1 back to 1 on) for a frame; a hand on it holds the run and ends a shot.</summary>
        public void Turn(double way, bool fast, double dt)
        {
            if (way == 0) return;
            Film = null;
            Running = false;
            At = Clamp(At + way * (fast ? WindFast : Wind) * dt);
        }

        public void Faster(int by) => SpeedAt = Math.Max(0, Math.Min(Speeds.Length - 1, SpeedAt + by));

        /// <summary>Run or held; run at the end begins again.</summary>
        public void Run()
        {
            Film = null;
            Running = !Running;
            if (Running && At >= Last - 1e-6) At = First;
        }

        /// <summary>A frame: the moment moves on by the run, or by the shot played.</summary>
        public void Frame(double dt)
        {
            if (Film != null)
            {
                FilmAt = Math.Min(Film.Length, FilmAt + dt);
                At = Clamp(Film.FightAt(FilmAt));
                if (FilmAt >= Film.Length) Film = null;
                return;
            }
            if (!Running) return;
            At = Clamp(At + dt * Speed);
            if (At >= Last) Running = false;
        }

        /// <summary>The keys put down from now on go with a man (null: with the ground). Only before the first is down.</summary>
        public bool Follow(string man)
        {
            if (_put.Count > 0) return false;
            Beside = man;
            return true;
        }

        /// <summary>The camera's place put down at this moment, at this speed.</summary>
        public void Key(ShotKey pose)
        {
            _put.RemoveAll(p => Math.Abs(p.At - At) < Same);
            int i = 0;
            while (i < _put.Count && _put[i].At < At) i++;
            _put.Insert(i, new Put { At = At, Speed = Speed, Pose = pose });
        }

        /// <summary>The key nearest this moment taken up again.</summary>
        public bool TakeUp()
        {
            int best = -1;
            for (int i = 0; i < _put.Count; i++) if (best < 0 || Math.Abs(_put[i].At - At) < Math.Abs(_put[best].At - At)) best = i;
            if (best < 0) return false;
            _put.RemoveAt(best);
            return true;
        }

        /// <summary>The keys as a shot (two at least; else null): each key's film time is what the fight takes to reach it at the speeds between.</summary>
        public Shot Made(string name)
        {
            if (_put.Count < 2) return null;
            var shot = new Shot { Name = name, Start = _put[0].At, Frame = Beside == Both ? Both : Beside != null ? "with" : "world", Man = Beside == Both ? null : Beside, Fov = _put[0].Pose.Fov };
            double t = 0;
            for (int i = 0; i < _put.Count; i++)
            {
                if (i > 0) t += (_put[i].At - _put[i - 1].At) / ((_put[i].Speed + _put[i - 1].Speed) / 2);
                ShotKey key = _put[i].Pose;
                key.T = t;
                shot.Keys.Add(key);
                shot.Speeds.Add((t, _put[i].Speed));
            }
            shot.Length = t;
            return shot;
        }

        /// <summary>Plays a shot from its beginning (or from before it: <paramref name="lead"/> s of film, its first pose held).</summary>
        public void Play(Shot shot, double lead = 0)
        {
            Film = shot ?? throw new ArgumentNullException(nameof(shot));
            Running = false;
            FilmAt = -Math.Max(0, lead);
            At = Clamp(shot.FightAt(FilmAt));
        }

        private double Clamp(double t) => Math.Max(First, Math.Min(Last, t));
    }
}
