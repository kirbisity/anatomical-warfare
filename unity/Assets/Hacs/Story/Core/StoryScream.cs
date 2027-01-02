// The player's own scream as he runs from a man who has seen him (a level's `minds.screams`; the web's AWARE.flee): it is his body's, he does not choose it. It lasts as long as his voice has
// it (CryVoice.FlightScreamSeconds), costs breath, needs a breath before the next, and is a noise that brings the watch within 40 m. It is cut short when nobody is after him, and it does not
// come while he holds his breath, stands or walks: who can make himself stop running, or slip out of sight, falls silent.
using System;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    public sealed class StoryScream
    {
        /// <summary>How far it calls the watch (m), how often it is a noise anew (s), the breath between two (s), and what it costs of his breath a second (a fit man's; more the less fit he is).</summary>
        public const double Calls = 40, Every = 1, Stamina = 0.01;
        /// <summary>The pace over which he runs (m/s): under it he has himself in hand.</summary>
        public const double Runs = 2;

        private double _from = double.NaN, _until, _next = double.NegativeInfinity, _called, _was = double.NaN;
        private int _number;

        public StoryCry Cry { get; private set; }

        internal void Step(World world, StoryMinds minds, string voice)
        {
            Fighter me = world.Fighters[0];
            double now = world.Time, dt = double.IsNaN(_was) ? 0 : Math.Max(0, Math.Min(0.1, now - _was));
            _was = now;
            Fighter chaser = me.State == "out" ? null : Chaser(world, minds, me);
            bool sounding = !double.IsNaN(_from) && now < _until;
            if (sounding && chaser == null) { _from = double.NaN; _next = now + 1; sounding = false; }
            else if (!double.IsNaN(_from) && !sounding) { _from = double.NaN; _next = now + 0.6 + 0.4 * ((_number * 7 % 10) / 10.0); }
            if (!sounding && chaser != null && now >= _next && double.IsNaN(_from) && minds.Breath?.Held != true && From(me, chaser))
            {
                _from = _called = now;
                _until = now + CryVoice.FlightScreamSeconds(me);
                _number++;
                sounding = true;
                minds.Sounds.Make(world, "scream", me, Calls);
                minds.Sound(world, StoryMinds.X(me), StoryMinds.Z(me), me.X[P.Pelvis * 3 + 1] - 0.9, Calls, "heard a scream");
                minds.Cried(world, StoryMinds.X(me), StoryMinds.Z(me));
            }
            if (!sounding) { Cry = null; return; }
            me.Stamina = Math.Max(Math.Min(0, me.Stamina), me.Stamina - Stamina * dt / Math.Max(0.2, me.Body.Aerobic ?? 1));
            if (now >= _called + Every)
            {
                _called = now;
                minds.Sound(world, StoryMinds.X(me), StoryMinds.Z(me), me.X[P.Pelvis * 3 + 1] - 0.9, Calls, "heard a scream");
            }
            Cry = new StoryCry { X = StoryMinds.X(me), Y = me.X[P.Head * 3 + 1], Z = StoryMinds.Z(me), On = true, Since = now - _from, Number = _number, Voice = voice };
        }

        // The nearest man who has seen him and is after him now.
        private static Fighter Chaser(World world, StoryMinds minds, Fighter me)
        {
            Fighter nearest = null;
            double near = double.PositiveInfinity;
            foreach (StoryMind mind in minds.Minds)
            {
                if (mind.State != "alert") continue;
                Fighter man = world.Fighters[mind.Fighter];
                double apart = StoryMinds.Flat(man, new[] { StoryMinds.X(me), StoryMinds.Z(me) });
                if (man.State == "out" || apart >= near) continue;
                near = apart;
                nearest = man;
            }
            return nearest;
        }

        // He runs, and away from him.
        private static bool From(Fighter me, Fighter from)
        {
            if (me.State != "up" || me.Crawling == true || me.RootVelocity == null) return false;
            double vx = me.RootVelocity[0], vz = me.RootVelocity[1];
            return Math.Sqrt(vx * vx + vz * vz) > Runs && vx * (StoryMinds.X(me) - StoryMinds.X(from)) + vz * (StoryMinds.Z(me) - StoryMinds.Z(from)) > 0;
        }
    }
}
