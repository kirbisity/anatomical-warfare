// src/story/remount.js (slice B3-S1), line for line: a loose horse near him (the battle's HUD says so). This only finds the horse and says
// where it is; the mounting is the engine's (Mounted.HorseToMount, mountHorse), by its own rules.
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Story
{
    /// <summary>storyLooseHorse's `{ horse, distance, ready, toHorse: { ahead, right } }`.</summary>
    public sealed class StoryLooseHorse
    {
        public readonly Horse Horse;
        /// <summary>m, pelvis to the horse's ground point.</summary>
        public readonly double Distance;
        /// <summary>He can mount it now (Mounted.HorseToMount gives this horse).</summary>
        public readonly bool Ready;
        /// <summary>m ahead of him, in his own facing.</summary>
        public readonly double Ahead;
        /// <summary>m to his right hand.</summary>
        public readonly double Right;

        public StoryLooseHorse(Horse horse, double distance, bool ready, double ahead, double right)
        {
            Horse = horse;
            Distance = distance;
            Ready = ready;
            Ahead = ahead;
            Right = right;
        }
    }

    /// <summary>remount.js.</summary>
    public sealed class StoryRemount
    {
        private readonly double _near;

        public StoryRemount(StoryChaptersTables tables)
        {
            _near = StoryJs.Get(tables.StoryRemount, "near").Number;
        }

        /// <summary>remount.js:83 STORY_REMOUNT.near: a loose horse is told of within this many m of him.</summary>
        public double Near => _near;

        /// <summary>
        /// remount.js:95 storyLooseHorse: the loose horse nearest him (riderless, on its feet, on the ground) within `near` m of a man on his
        /// feet, or null. Nothing for a man already riding, down, or out.
        /// </summary>
        public StoryLooseHorse LooseHorse(World world, Fighter hero)
        {
            if (hero == null || hero.Mount != null || hero.State != "up" || hero.Fled == true) return null;
            double atX = hero.X[P.Pelvis * 3], atZ = hero.X[P.Pelvis * 3 + 2];
            Horse best = null;
            double bestDistance = _near;
            if (world.Horses != null)
            {
                for (int i = 0; i < world.Horses.Count; i++)
                {
                    Horse horse = world.Horses[i];
                    if (horse.State != "up" || horse.Rider != null || horse.Air != null) continue;
                    double distance = JsMath.Hypot(horse.At[0] - atX, horse.At[1] - atZ);
                    if (distance <= bestDistance)
                    {
                        best = horse;
                        bestDistance = distance;
                    }
                }
            }
            if (best == null) return null;
            // His facing (pose.js yawRotate of +x: [cos, -sin] in x, z) and his right hand (forward x up: [sin, cos]).
            double forwardX = JsMath.Cos(hero.Yaw), forwardZ = -JsMath.Sin(hero.Yaw);
            double rightX = -forwardZ, rightZ = forwardX;
            double offsetX = best.At[0] - atX, offsetZ = best.At[1] - atZ;
            return new StoryLooseHorse(best, bestDistance, Mounted.HorseToMount(world, hero) == best,
                offsetX * forwardX + offsetZ * forwardZ, offsetX * rightX + offsetZ * rightZ);
        }
    }
}
