// src/story/ground/walls.js (slice B3-S1), line for line: story mode's walls to storm, as the battle-map fieldworks already know them (a
// rampart a ditch whose profile only rises, its face a stone wall line with a ladder in each gap, a parapet over the walk; cover masonry).
// Nothing new in the physics: the smallest honest wall the bodies can be made to climb. Its numbers (STORY_WALL) are each set by what the
// source sets them by: the face's run under FIELDWORKS.wall.root, the ladder's gap LADDERS.width.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>wallWorks's `{ works, walk }`: the arena's works, and the walk's span in x [x0, x1].</summary>
    public sealed class StoryWallWorks
    {
        public readonly Works Works;
        public readonly double[] Walk;

        public StoryWallWorks(Works works, double[] walk)
        {
            Works = works;
            Walk = walk;
        }
    }

    /// <summary>walls.js: STORY_WALL, wallWorks and mergeWorks.</summary>
    public static class StoryWalls
    {
        /// <summary>walls.js:40 STORY_WALL.face: the outer face's run (m), sheer stone under the 0.32 m a wall's line holds a stance off it.</summary>
        public static readonly double Face = Js.Min(0.3, FieldWorksSpec.Walls.Root - 0.02);

        /// <summary>walls.js:42 STORY_WALL.parapet: the parapet over the walk (m).</summary>
        public const double Parapet = 1.1;

        /// <summary>walls.js:44 STORY_WALL.ladder: a ladder's gap (m), LADDERS.width.</summary>
        public const double Ladder = LaddersSpec.Width;

        /// <summary>walls.js:46 STORY_WALL.walk: the walk's width (m) on top.</summary>
        public const double Walk = 3.5;

        /// <summary>walls.js:49 STORY_WALL.thick: the parapet's thickness (m) against shot.</summary>
        public const double Thick = 0.6;

        /// <summary>walls.js:51 STORY_WALL.innerRun: the inner ramp's run (m) per m of height.</summary>
        public const double InnerRun = 2;

        /// <summary>
        /// walls.js:60 wallWorks: the works of a wall along z at `x` (its outer foot), facing -x, from `z[0]` to `z[1]`: `height` m from its foot
        /// to the walk (its foot `base` m up), `ladders` the z of each ladder (null: none). `walk`, `parapet`, `inner` null: STORY_WALL's.
        /// </summary>
        public static StoryWallWorks WallWorks(double x, double[] z, double height, double @base = 0, double[] ladders = null, double? walk = null, double? parapet = null, double? inner = null, string kind = "stone")
        {
            double[] at = ladders ?? new double[0];
            double walkWidth = walk ?? Walk, parapetHeight = parapet ?? Parapet, innerRun = inner ?? InnerRun;
            double run = Face;
            double top = @base + height;
            // The ditch's line runs along +z: its left (+offset) is +x, the defenders' side.
            var rampart = new Ditch
            {
                From = new[] { x, z[0] },
                To = new[] { x, z[1] },
                Profile = new List<double[]> { new[] { 0, @base }, new[] { run, top }, new[] { run + walkWidth, top }, new[] { run + walkWidth + top * innerRun, 0 } },
            };
            var gaps = new List<double[]>(at.Length);
            for (int i = 0; i < at.Length; i++) gaps.Add(new[] { at[i] - Ladder / 2 - z[0], at[i] + Ladder / 2 - z[0] });
            Js.StableSort(gaps, (a, b) => a[0] - b[0]);
            // One cover and one gaps list for both lines, as the source's objects are.
            var cover = new WallCover { Material = "masonry", Thick = Thick };
            // Against a missile: the face's stone to the walk (in a ladder's gap too), and the parapet on the walk's outer edge over it, open only
            // at the ladders' heads.
            var face = new WorksWall { Points = new List<double[]> { new[] { x, z[0] }, new[] { x, z[1] } }, Height = top + parapetHeight, Kind = kind, Gaps = gaps, Cover = cover, Solid = top, ScreenHeight = top };
            var parapetLine = new WorksWall { Points = new List<double[]> { new[] { x + run, z[0] }, new[] { x + run, z[1] } }, Height = top + parapetHeight, Kind = kind, Gaps = gaps, Cover = cover, Solid = top, Screen = true };
            var standing = new List<WorksLadder>(at.Length);
            for (int i = 0; i < at.Length; i++) standing.Add(new WorksLadder { X = x, Z = at[i], Height = height, Base = @base, Run = run });
            var works = new Works { Ditches = new List<Ditch> { rampart }, Walls = new List<WorksWall> { face, parapetLine }, Ladders = standing };
            return new StoryWallWorks(works, new[] { x + run, x + run + walkWidth });
        }

        /// <summary>
        /// walls.js:78 mergeWorks: several works as one arena's `works`, each array key's items one after another (a value that is not an array,
        /// placeDraws, a breach, a gatehouse, left out, as the source's `Array.isArray` leaves it).
        /// </summary>
        public static Works MergeWorks(params Works[] parts)
        {
            var merged = new Works();
            for (int i = 0; i < parts.Length; i++)
            {
                Works part = parts[i];
                merged.Ground = Concat(merged.Ground, part.Ground);
                merged.Soft = Concat(merged.Soft, part.Soft);
                merged.Walls = Concat(merged.Walls, part.Walls);
                merged.Stakes = Concat(merged.Stakes, part.Stakes);
                merged.Ditches = Concat(merged.Ditches, part.Ditches);
                merged.Ladders = Concat(merged.Ladders, part.Ladders);
            }
            return merged;
        }

        /// <summary>`[...(merged[key] ?? []), ...value]` where the part has the key; the merged key as it was where it does not.</summary>
        private static List<T> Concat<T>(List<T> merged, List<T> value)
        {
            if (value == null) return merged;
            var all = merged == null ? new List<T>(value.Count) : new List<T>(merged);
            all.AddRange(value);
            return all;
        }
    }
}
