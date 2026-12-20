// Lane smooth-near: src/main.js:1986 smoothProxies(world, since), around each frame the live host writes. A big battle's pose (physics.js
// poseProxy: a man in the ranks behind the front, a far man, a ghost) is posed only on his own beat (WORLD.tiers.proxyEvery steps, a ghost or a
// far pose ghostEvery), so in the frames as stepped he stood still between beats and moved in jerks, men close to the man played among them.
// The page draws him the share of the way from the pose he left to the one he was given that the clock has gone since his beat, a beat
// behind; the host does the same for each frame (since 0: a frame is the world right after a step), then puts every man back as he was, so
// only the picture changes: the world, its hash and its recording are untouched.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    /// <summary>The proxies of a world drawn between their beats for one frame (<see cref="Apply"/>), then put back (<see cref="Restore"/>).</summary>
    public sealed class LiveProxyBlend
    {
        private sealed class ProxyBlendEntry
        {
            public Fighter Fighter;
            public double[] Now;
            public double[] Dir0, Dir1;
            public readonly double[] Blend0 = new double[3], Blend1 = new double[3];
        }

        private readonly List<ProxyBlendEntry> _kept = new List<ProxyBlendEntry>();
        private int _count;

        /// <summary>The men blended by the last <see cref="Apply"/>.</summary>
        public int Count => _count;

        /// <summary>
        /// main.js smoothProxies: each pose on foot between his beats moved to the share of the way from the pose he left (proxyFrom) to the one he
        /// was given, (beats + <paramref name="since"/>) / his beat, and his weapons' ways blended the same. Returns how many were moved.
        /// </summary>
        public int Apply(World world, double since)
        {
            Restore();
            List<Fighter> fighters = world.Fighters;
            double steps = world.Steps ?? 0;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter fighter = fighters[i];
                if (fighter.Detail != FighterDetails.Proxy || fighter.Dormant == true || fighter.Mount != null || fighter.ProxyFromF32 == null || !fighter.ProxyAt.HasValue) continue;
                // (each posed as often as his own beat: physics.js proxyEveryOf)
                double every = fighter.ProxyEvery ?? world.Tables.Config.World.Tiers.ProxyEvery;
                if (every <= 1) continue;
                double beats = steps - fighter.ProxyAt.Value;
                if (beats < 0 || beats >= every) continue;
                double share = Js.Min(1, (beats + since) / every);
                if (share >= 1) continue;
                double[] x = fighter.X;
                if (x == null || fighter.ProxyFromF32.Length != x.Length) continue;
                if (_count == _kept.Count) _kept.Add(new ProxyBlendEntry());
                ProxyBlendEntry entry = _kept[_count];
                _count++;
                if (entry.Now == null || entry.Now.Length != x.Length) entry.Now = new double[x.Length];
                double[] now = entry.Now;
                for (int at = 0; at < x.Length; at++) now[at] = x[at];
                entry.Fighter = fighter;
                entry.Dir0 = fighter.Weapon?.Dir;
                entry.Dir1 = fighter.OffWeapon?.Dir;
                for (int at = 0; at < x.Length; at++) x[at] = fighter.ProxyFromF32[at] + (now[at] - fighter.ProxyFromF32[at]) * share;
                List<double[]> then = fighter.ProxyDirs;
                if (then != null)
                {
                    if (fighter.Weapon?.Dir != null && then.Count > 0 && then[0] != null) fighter.Weapon.Dir = UnitBlend(then[0], fighter.Weapon.Dir, share, entry.Blend0);
                    if (fighter.OffWeapon?.Dir != null && then.Count > 1 && then[1] != null) fighter.OffWeapon.Dir = UnitBlend(then[1], fighter.OffWeapon.Dir, share, entry.Blend1);
                }
            }
            return _count;
        }

        /// <summary>Every man the last <see cref="Apply"/> moved put back as he stood (his places, his weapons' ways: the very arrays).</summary>
        public void Restore()
        {
            for (int k = 0; k < _count; k++)
            {
                ProxyBlendEntry entry = _kept[k];
                Fighter fighter = entry.Fighter;
                double[] x = fighter.X;
                for (int at = 0; at < x.Length; at++) x[at] = entry.Now[at];
                if (fighter.Weapon != null && entry.Dir0 != null) fighter.Weapon.Dir = entry.Dir0;
                if (fighter.OffWeapon != null && entry.Dir1 != null) fighter.OffWeapon.Dir = entry.Dir1;
                entry.Fighter = null;
                entry.Dir0 = entry.Dir1 = null;
            }
            _count = 0;
        }

        /// <summary>main.js:1859 unitBlend(from, to, share, out): the blend, made a unit (a zero length taken as 1).</summary>
        private static double[] UnitBlend(double[] from, double[] to, double share, double[] o)
        {
            double x = from[0] + (to[0] - from[0]) * share;
            double y = from[1] + (to[1] - from[1]) * share;
            double z = from[2] + (to[2] - from[2]) * share;
            double length = JsMath.Hypot(x, y, z);
            if (length == 0 || double.IsNaN(length)) length = 1;
            o[0] = x / length;
            o[1] = y / length;
            o[2] = z / length;
            return o;
        }
    }
}
