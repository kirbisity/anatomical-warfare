// The player's breath, as the watch hears it and as he may hold it. Breath is a noise of the body's own: little at rest, more when he is spent, more when he shivers. He can hold
// it a while: longer rested, shorter spent or cold. Let go in time it is a long breath; held to the end it breaks out of him, and that is heard.
// The body's state is the simulation's (its stamina, its chill); nothing here changes it. A level asks for it (minds.breath).
using System;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Physics;

namespace Hacs.Story
{
    public sealed class StoryBreath
    {
        /// <summary>How long a rested, warm man holds his breath (s), and how long he needs to have it all back.</summary>
        public double Longest = 24, Back = 14;
        /// <summary>How far his breath is heard (m): at rest; what being spent adds, and what the cold's shivering adds, each at its full.</summary>
        public double Rest = 1.5, Spent = 5, Cold = 1.5;
        /// <summary>How far it is heard when it breaks out of him, and when he lets it go himself with little left.</summary>
        public double Gasp = 7, LongBreath = 3;

        /// <summary>What he has left to hold it with, 1 to 0.</summary>
        public double Air { get; private set; } = 1;
        public bool Held { get; private set; }
        /// <summary>How far his breath is heard now (m); 0 while he holds it.</summary>
        public double Reach { get; private set; }
        /// <summary>How spent and how cold he is (0 to 1): the screen shakes his hands and thickens the white of his breath by these.</summary>
        public double Spentness { get; private set; }
        public double Chill { get; private set; }

        private bool _must;

        /// <summary>How long he could hold it now (s), from full.</summary>
        public double Seconds => Longest * (0.3 + 0.7 * (1 - Spentness)) * (1 - 0.55 * Chill);

        public void Step(World world, StoryMinds minds, bool hold, double dt)
        {
            Fighter me = world.Fighters[0];
            if (me.State == "out") { Held = false; Reach = 0; return; }
            Spentness = Math.Max(0, Math.Min(1, 1 - me.Stamina));
            Chill = Math.Max(0, Math.Min(1, Afflictions.ChillOf(me)));
            // (Once it has broken out of him he must have some of it back before he can hold it again.)
            if (_must && Air > 0.35) _must = false;
            bool was = Held;
            Held = hold && !_must && Air > 0;
            if (Held)
            {
                Air = Math.Max(0, Air - dt / Math.Max(1, Seconds));
                Reach = 0;
                if (Air > 0) return;
                Held = false;
                _must = true;
                Out(world, minds, me, "gasp", Gasp);
            }
            else if (was && Air < 0.45) Out(world, minds, me, "breath", LongBreath);
            Air = Math.Min(1, Air + dt / Back);
            // (After holding it he breathes harder until it is back.)
            Reach = Rest + Spent * Math.Max(Spentness * Spentness, 0.6 * (1 - Air)) + Cold * Chill;
        }

        private static void Out(World world, StoryMinds minds, Fighter me, string kind, double reach)
        {
            minds.Sounds.Make(world, kind, me, reach);
            minds.Sound(world, StoryMinds.X(me), StoryMinds.Z(me), me.X[P.Pelvis * 3 + 1] - 0.9, reach * minds.Hush(me), "heard his breath");
        }
    }
}
