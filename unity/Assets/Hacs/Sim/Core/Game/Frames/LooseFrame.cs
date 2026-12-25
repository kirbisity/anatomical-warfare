// The loose weapons, arrows and drawn bows of a live tick as typed rows (allocation lane), as SoundFrame carries the men heard: the in-process live path hands
// this across instead of the loose packet's JSON, which was made whole each tick an arrow flew and read back into three small arrays a row. The JSON
// (LooseWeapons.Json) stays for recordings, fixtures, tests and the twin; both carry the same rows in the same order, the numbers to four places.
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace Hacs.Game.Frames
{
    /// <summary>One packet's loose things, in the JS axes. Reused: the host rents one a tick from a pool, the viewer gives it back (<see cref="Release"/>) once read.</summary>
    public sealed class LooseFrame
    {
        /// <summary>A weapon standing in a wound, or lying on the ground (<see cref="Dropped"/>): its grip, the way along it and the edge's way.</summary>
        public struct ArmRow
        {
            public string Kind;
            /// <summary>A flag's cloth (`#rrggbb`), null where the weapon has no colour.</summary>
            public string Colour;
            public bool Dropped;
            public double Ox, Oy, Oz, Yx, Yy, Yz, Zx, Zy, Zz;
        }

        /// <summary>An arrow in the air or spent: where it is, the way it flew.</summary>
        public struct ShotRow
        {
            public double Ox, Oy, Oz, Vx, Vy, Vz, Length;
            public bool Landed;
        }

        /// <summary>A bow being drawn: the draw, the string hand.</summary>
        public struct BowRow
        {
            public int Fighter;
            public double Draw, Hx, Hy, Hz, Handle, Length;
        }

        /// <summary>A shield lying (or still falling): whose it was, its middle, its height's way and its face's.</summary>
        public struct ShieldRow
        {
            public string Kind;
            public int Bearer;
            public double Ox, Oy, Oz, Yx, Yy, Yz, Zx, Zy, Zz;
        }

        public readonly List<ShieldRow> Shields = new List<ShieldRow>();
        public readonly List<ArmRow> LooseArms = new List<ArmRow>();
        public readonly List<ShotRow> Shots = new List<ShotRow>();
        public readonly List<BowRow> Bows = new List<BowRow>();

        /// <summary>The pool this frame is given back to (null: none).</summary>
        public ConcurrentBag<LooseFrame> Home;

        public int Count => LooseArms.Count + Shields.Count + Shots.Count + Bows.Count;

        public LooseFrame Begin()
        {
            LooseArms.Clear();
            Shields.Clear();
            Shots.Clear();
            Bows.Clear();
            return this;
        }

        /// <summary>Whether it holds the very rows <paramref name="other"/> does (the packet is sent when they changed).</summary>
        public bool Same(LooseFrame other)
        {
            if (other == null || LooseArms.Count != other.LooseArms.Count || Shields.Count != other.Shields.Count || Shots.Count != other.Shots.Count || Bows.Count != other.Bows.Count) return false;
            for (int i = 0; i < LooseArms.Count; i++)
            {
                ArmRow a = LooseArms[i], b = other.LooseArms[i];
                if (a.Kind != b.Kind || a.Dropped != b.Dropped || a.Ox != b.Ox || a.Oy != b.Oy || a.Oz != b.Oz || a.Yx != b.Yx || a.Yy != b.Yy || a.Yz != b.Yz || a.Zx != b.Zx || a.Zy != b.Zy || a.Zz != b.Zz) return false;
            }
            for (int i = 0; i < Shields.Count; i++)
            {
                ShieldRow a = Shields[i], b = other.Shields[i];
                if (a.Kind != b.Kind || a.Bearer != b.Bearer || a.Ox != b.Ox || a.Oy != b.Oy || a.Oz != b.Oz || a.Yx != b.Yx || a.Yy != b.Yy || a.Yz != b.Yz || a.Zx != b.Zx || a.Zy != b.Zy || a.Zz != b.Zz) return false;
            }
            for (int i = 0; i < Shots.Count; i++)
            {
                ShotRow a = Shots[i], b = other.Shots[i];
                if (a.Landed != b.Landed || a.Ox != b.Ox || a.Oy != b.Oy || a.Oz != b.Oz || a.Vx != b.Vx || a.Vy != b.Vy || a.Vz != b.Vz || a.Length != b.Length) return false;
            }
            for (int i = 0; i < Bows.Count; i++)
            {
                BowRow a = Bows[i], b = other.Bows[i];
                if (a.Fighter != b.Fighter || a.Draw != b.Draw || a.Hx != b.Hx || a.Hy != b.Hy || a.Hz != b.Hz || a.Handle != b.Handle || a.Length != b.Length) return false;
            }
            return true;
        }

        public void CopyTo(LooseFrame into)
        {
            into.Begin();
            for (int i = 0; i < LooseArms.Count; i++) into.LooseArms.Add(LooseArms[i]);
            for (int i = 0; i < Shields.Count; i++) into.Shields.Add(Shields[i]);
            for (int i = 0; i < Shots.Count; i++) into.Shots.Add(Shots[i]);
            for (int i = 0; i < Bows.Count; i++) into.Bows.Add(Bows[i]);
        }

        /// <summary>Give the frame back to its pool, if it has one.</summary>
        public void Release() => Home?.Add(this);
    }
}
