using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Hacs.Viewer
{
    /// <summary>What one kind of flag is: its cloth's size and stuff, how it is held, and what is drawn of it, finely and coarsely cut.</summary>
    public sealed class FlagKind
    {
        public float Width, Height, Taper, Hem, Slack;
        public FlagHold Hold;
        public FlagStuff Stuff;
        /// <summary>Its drawn pieces cut for the cloth nearest the eye, for one near and for one far off (the finer the cut, the more points to lay each frame).</summary>
        public FlagSurface Fine, Middle, Coarse;
    }

    /// <summary>
    /// The flags of a battle: each a <see cref="FlagCloth"/> that is the same cloth from frame to frame (held, fallen with its staff, lifted again: known
    /// by its kind and by where it was), as fine as it is near the eye (the nearest one or two finest, a far one a handful of points at one step), all
    /// stepped together on worker threads. Drawing only: nothing here reaches the fight. No engine types.
    /// </summary>
    public sealed class FlagField
    {
        /// <summary>The finenesses: points across and down, steps a frame; and how far from the eye each is used (m; the finest only for the nearest <see cref="Finest"/>).</summary>
        public static readonly int[] AcrossAt = { 17, 13, 9, 5 }, DownAt = { 12, 9, 6, 4 }, StepsAt = { 4, 4, 2, 1 };
        public static readonly float[] Within = { 14f, 28f, 70f };
        public const int Finest = 2, Levels = 4, MostBodies = 12, Settle = 45;
        /// <summary>How far a flag may have gone between two frames and still be the same cloth (m): a man at a run, a horse, a thrown staff.</summary>
        public const float Reach = 2.5f;
        /// <summary>How long a flag no frame names is kept (s), and how fast its bearer may have gone meanwhile (m/s: it is found again that much further off).</summary>
        public const float Keep = 20f, GoneSpeed = 9f;

        public sealed class Flag
        {
            public FlagKind Kind;
            public int Key, Seed, Level = -1;
            public FlagPose Pose;
            public readonly FlagBodies Bodies = new FlagBodies { Capsules = new float[MostBodies * 7] };
            public FlagCloth Cloth;
            /// <summary>Its distance from the eye; whether this frame named it; whether its cloth moved in the last step (else what is drawn of it stands).</summary>
            public float Far;
            public bool Seen, Moved;
            /// <summary>How long no frame has named it (s; 0: it is there). Kept so for <see cref="Keep"/> seconds, unstepped and undrawn: a bearer the view
            /// culled comes back with his cloth as it was, not built anew and settled before the eye.</summary>
            public float Unseen;
            /// <summary>The drawn points of its surface as the cloth now lies (<see cref="Surface"/>: its kind's fine one for the finest cloth, the coarse one for the coarsest).</summary>
            public float[] Places = new float[0], Normals = new float[0];
            public FlagSurface Surface;
            /// <summary>Whatever the drawer keeps for it.</summary>
            public object Drawn;
            internal readonly FlagCloth[] At = new FlagCloth[Levels];
            internal bool Fresh;

            /// <summary>A body near it this frame (a capsule: two ends and a radius); no more than <see cref="MostBodies"/>.</summary>
            public void Body(float ax, float ay, float az, float bx, float by, float bz, float r)
            {
                if (Bodies.Count >= MostBodies) return;
                int k = Bodies.Count++ * 7;
                float[] c = Bodies.Capsules;
                c[k] = ax; c[k + 1] = ay; c[k + 2] = az; c[k + 3] = bx; c[k + 4] = by; c[k + 5] = bz; c[k + 6] = r;
            }
        }

        public readonly List<Flag> Flags = new List<Flag>();
        /// <summary>Called for a flag that is no longer there (the drawer frees what it kept).</summary>
        public Action<Flag> Gone;
        private int _seeds;
        private float _seconds;
        private FlagAir _air;
        private readonly Action<int> _one;
        private Flag[] _near = new Flag[Finest];

        public FlagField() { _one = One; }

        /// <summary>A new frame: no flag named yet.</summary>
        public void Begin()
        {
            for (int i = 0; i < Flags.Count; i++) { Flags[i].Seen = false; Flags[i].Bodies.Count = 0; }
        }

        /// <summary>The flag of this key (its kind and colours: what tells one army's flag from another's) that is now at this pose: the one that was nearest there a frame ago, or a new one, hanging.</summary>
        public Flag Put(int key, FlagKind kind, in FlagPose pose, float ground)
        {
            Flag best = null;
            float least = Reach * Reach;
            for (int i = 0; i < Flags.Count; i++)
            {
                Flag f = Flags[i];
                if (f.Seen || f.Key != key || f.Kind != kind) continue;
                float dx = f.Pose.X - pose.X, dy = f.Pose.Y - pose.Y, dz = f.Pose.Z - pose.Z, d = dx * dx + dy * dy + dz * dz;
                // (one that was out of view may have been carried on meanwhile: found further off, measured as if it had stood within reach)
                if (f.Unseen > 0) { float far = Reach + GoneSpeed * f.Unseen; d *= Reach * Reach / (far * far); }
                if (d < least) { least = d; best = f; }
            }
            if (best == null)
            {
                best = new Flag { Kind = kind, Key = key, Seed = ++_seeds * 7919 + key * 31 };
                Flags.Add(best);
            }
            // (back in view: its cloth carried to where its staff now is, as it hung)
            if (best.Unseen > 0) { for (int n = 0; n < Levels; n++) best.At[n]?.Carry(pose); best.Unseen = 0; }
            best.Pose = pose; best.Seen = true; best.Bodies.Ground = ground;
            return best;
        }

        private static int LevelOf(float far) => far < Within[1] ? 1 : far < Within[2] ? 2 : 3;

        /// <summary>The frame's step of every flag named since <see cref="Begin"/> (the others are gone), the eye at (x, y, z); their drawn points laid anew where the cloth moved.</summary>
        public void Step(float seconds, in FlagAir air, float eyeX, float eyeY, float eyeZ, bool threads = true)
        {
            _seconds = Math.Min(seconds, 0.05f); _air = air;
            for (int i = Flags.Count - 1; i >= 0; i--)
            {
                if (Flags[i].Seen) continue;
                // (never 0 while unseen: the drawer and the census tell it by this)
                Flags[i].Unseen += Math.Max(_seconds, 1e-4f);
                if (Flags[i].Unseen > Keep) { Gone?.Invoke(Flags[i]); Flags.RemoveAt(i); }
            }
            // how fine each: by its distance, and the nearest few finest; a cloth that is to be coarser waits until it is a tenth past the line (no flicker at it)
            for (int n = 0; n < Finest; n++) _near[n] = null;
            for (int i = 0; i < Flags.Count; i++)
            {
                Flag f = Flags[i];
                if (!f.Seen) continue;
                float dx = f.Pose.X - eyeX, dy = f.Pose.Y - eyeY, dz = f.Pose.Z - eyeZ;
                f.Far = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
                if (f.Far * (f.Level == 0 ? 0.9f : 1f) >= Within[0]) continue;
                Flag at = f;
                for (int n = 0; n < Finest && at != null; n++)
                    if (_near[n] == null || at.Far * (at.Level == 0 ? 0.9f : 1f) < _near[n].Far * (_near[n].Level == 0 ? 0.9f : 1f)) { Flag was = _near[n]; _near[n] = at; at = was; }
            }
            for (int i = 0; i < Flags.Count; i++)
            {
                Flag f = Flags[i];
                if (!f.Seen) continue;
                int nominal = LevelOf(f.Far), level = f.Level < 0 || nominal <= f.Level ? nominal : Math.Max(f.Level == 0 ? 1 : f.Level, LevelOf(f.Far / 1.1f));
                for (int n = 0; n < Finest; n++) if (_near[n] == f) level = 0;
                if (level != f.Level) Fineness(f, level);
            }
            // (no time gone: a second look at the same frame, a held picture; nothing moves, a cloth just made is laid)
            if (_seconds <= 0) { for (int i = 0; i < Flags.Count; i++) One(i); return; }
            // (threads only from five flags on: the hand-out allocates each time, and a few cloths are done sooner without it)
            if (threads && Flags.Count > 4) Parallel.For(0, Flags.Count, _one);
            else for (int i = 0; i < Flags.Count; i++) One(i);
        }

        /// <summary>Every flag gone now (the place or the battle is over): the drawer frees what it kept.</summary>
        public void Clear()
        {
            for (int i = Flags.Count - 1; i >= 0; i--) Gone?.Invoke(Flags[i]);
            Flags.Clear();
        }

        private void Fineness(Flag f, int level)
        {
            FlagKind k = f.Kind;
            FlagCloth to = f.At[level] ??= new FlagCloth(k.Width, k.Height, k.Taper, k.Hold, k.Stuff, AcrossAt[level], DownAt[level], f.Seed, k.Hem, k.Slack);
            if (f.Cloth != null) f.Cloth.GiveTo(to);
            else
            {
                // (a flag first seen has hung or flown there a while already: not laid out flat and then let fall before the eye)
                to.Lay(f.Pose);
                for (int n = 0; n < Settle; n++) if (!to.Step(1f / 30, 1, f.Pose, _air, f.Bodies)) break;
            }
            f.Cloth = to; f.Level = level;
            f.Surface = level == 0 ? k.Fine : level == Levels - 1 ? k.Coarse : k.Middle;
            if (f.Places.Length != f.Surface.Count * 3) { f.Places = new float[f.Surface.Count * 3]; f.Normals = new float[f.Surface.Count * 3]; }
            f.Fresh = true;
        }

        private void One(int i)
        {
            Flag f = Flags[i];
            if (!f.Seen || f.Cloth == null) { f.Moved = false; return; }
            f.Moved = (_seconds > 0 && f.Cloth.Step(_seconds, StepsAt[f.Level], f.Pose, _air, f.Bodies)) || f.Fresh;
            if (!f.Moved) return;
            f.Fresh = false;
            f.Cloth.Renormal();
            f.Surface.Skin(f.Cloth, f.Places, f.Normals);
        }
    }
}
