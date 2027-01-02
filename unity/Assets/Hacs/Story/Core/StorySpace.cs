// The one place where the story's plan meets the simulation's space. A story's place is written in the picture's true plan: every pair on
// the ground is [east, north] in metres, every facing is counter-clockwise from east seen from above. The simulation has its own axes and
// its own sense of turning; how they are drawn is the simulation's to say (its SimSpace, when that lands), and this file is where the
// story will ask it. StoryPlace turns its data here once as it is read; nothing else of the story holds a sign.
using System;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Story
{
    public static class StorySpace
    {
        /// <summary>
        /// (12-25) How the story being read is written, where it is not the picture's own [east, north] about the world's middle: a story that stands in a PLACE's plan
        /// (The Last Night in Pyongyang's town) writes that plan's numbers, x east and z SOUTH as the page drew every place, about the place's own corner. <see cref="East"/>:
        /// the plan's x of the world's middle (the place's shift). <see cref="South"/>: the second number runs south, and is turned over as every place's ground is, by
        /// <see cref="SimSpace.Plan"/> and by nothing written here. A story's file says it once: "plan": { "east": 60, "second": "south" }.
        /// </summary>
        public static double East { get; private set; }
        public static bool South { get; private set; }

        /// <summary>The plan of the story whose files these are (the first that says one; none: the picture's own). Called as a story's place or level is read, before any number of it is turned.</summary>
        public static void Written(params DataNode[] files)
        {
            // (found first, then written once: the host's thread and the picture's both read a place of the same story, and a reader between
            // a zero and its number would turn that story's points unshifted)
            double east = 0;
            bool south = false;
            foreach (DataNode file in files)
            {
                if (file == null || !file.Has("plan")) continue;
                DataNode plan = file["plan"];
                east = plan.Has("east") ? plan["east"].Number() : 0;
                south = plan.Has("second") && plan["second"].Text() == "south";
                break;
            }
            East = east; South = south;
        }

        /// <summary>The plan of the story <paramref name="id"/>, from its files in the content.</summary>
        public static void Read(DataFolder content, string id)
        {
            var files = new System.Collections.Generic.List<DataNode>();
            var names = new System.Collections.Generic.List<string> { "place.json" }; names.AddRange(StoryPlace.Parts());
            foreach (string name in names)
                if (content.Has("stories/" + id + "/" + name)) files.Add(content.Parse("stories/" + id + "/" + name));
            Written(files.ToArray());
        }

        /// <summary>A point of the plan in the simulation's ground: [x, z]. The picture's own plan: x runs east and z north. A place's plan: east of its shift, and its south turned over.</summary>
        public static double[] Ground(double east, double north) => new[] { east - East, South ? SimSpace.Plan(north) : north };

        /// <summary>A direction of the plan (the wind's, a slope's) on the simulation's ground: Ground without the plan's corner.</summary>
        public static double[] Way(double east, double north) => new[] { east, South ? SimSpace.Plan(north) : north };

        /// <summary>A point of the simulation's ground in the plan. The inverse of Ground.</summary>
        public static double[] Plan(double x, double z) => new[] { x + East, South ? SimSpace.Plan(z) : z };

        /// <summary>
        /// A facing of the plan (counter-clockwise from east) as the simulation's yaw: there a man at yaw y looks along (cos y, -sin y) in
        /// (x, z), and a solid's long side lies the same way, so with x east and z north the two turn opposite ways.
        /// (In a place's plan the second axis is turned over, and a turn with it: the facing is the yaw, by the simulation's own sign.)
        /// </summary>
        public static double Yaw(double facing) => facing == 0 ? 0 : South ? -SimSpace.Plan(facing) : -facing;

        /// <summary>
        /// A piece of land's grid of heights (index i + j * row, j along the plan's second axis) as the simulation's ground has it: where that axis is turned
        /// over, its rows in the other order (as Physics.TurnedGround lays every place's land).
        /// </summary>
        public static double[] Heights(double[] heights, int row)
        {
            if (heights == null || !South || SimSpace.Plan(1) > 0) return heights;
            var turned = new double[heights.Length];
            int rows = heights.Length / row;
            for (int j = 0; j < rows; j++) Array.Copy(heights, j * row, turned, (rows - 1 - j) * row, row);
            return turned;
        }

        /// <summary>The plan's facing of a direction on the simulation's ground: the inverse of Yaw, for a step (dx, dz).</summary>
        public static double FacingOf(double dx, double dz)
        {
            return Math.Atan2(South ? SimSpace.Plan(dz) : dz, dx);
        }
    }
}
