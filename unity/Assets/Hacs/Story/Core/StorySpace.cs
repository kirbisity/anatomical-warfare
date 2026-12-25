// The one place where the story's plan meets the simulation's space. A story's place is written in the picture's true plan: every pair on
// the ground is [east, north] in metres, every facing is counter-clockwise from east seen from above. The simulation has its own axes and
// its own sense of turning; how they are drawn is the simulation's to say (its SimSpace, when that lands), and this file is where the
// story will ask it. StoryPlace turns its data here once as it is read; nothing else of the story holds a sign.
using System;

namespace Hacs.Story
{
    public static class StorySpace
    {
        /// <summary>A point of the plan in the simulation's ground: [x, z]. Today x runs east and z north.</summary>
        public static double[] Ground(double east, double north) => new[] { east, north };

        /// <summary>A point of the simulation's ground in the plan: [east, north]. The inverse of Ground.</summary>
        public static double[] Plan(double x, double z) => new[] { x, z };

        /// <summary>
        /// A facing of the plan (counter-clockwise from east) as the simulation's yaw: there a man at yaw y looks along (cos y, -sin y) in
        /// (x, z), and a solid's long side lies the same way, so with x east and z north the two turn opposite ways.
        /// </summary>
        public static double Yaw(double facing) => facing == 0 ? 0 : -facing;

        /// <summary>The plan's facing of a direction on the simulation's ground: the inverse of Yaw, for a step (dx, dz).</summary>
        public static double FacingOf(double dx, double dz)
        {
            double[] step = Plan(dx, dz);
            return Math.Atan2(step[1], step[0]);
        }
    }
}
