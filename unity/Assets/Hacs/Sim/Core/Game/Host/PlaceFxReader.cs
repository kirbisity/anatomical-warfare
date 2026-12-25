// Reads a fight's soft ground and fire points out of its world as the viewer's plain records (Engine/PlaceFxViews.cs; slice U-PLACEFX). The soft
// ground is the arena's works (a baked floor's, a level's own: both end in world.arena.works.soft); a preset's key is found by matching the area's
// numbers to the content pack's presets. The fires are the level stage's props (a brazier, a torch). No Unity API, no LINQ.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    public static class PlaceFxReader
    {
        public static PlaceFxView Of(World world, SoftPresets presets)
        {
            var soft = new List<SoftGroundView>();
            var fires = new List<FirePointView>();
            List<Soft> areas = world?.Arena?.Works?.Soft;
            if (areas != null)
            {
                for (int i = 0; i < areas.Count; i++) soft.Add(SoftOf(areas[i], presets));
            }
            AddFires(world?.Stage?.Def, fires);
            return new PlaceFxView(soft, fires, FloorOf(world));
        }

        /// <summary>How far (m) past the fought floor's edge its ground is still the sim's (EnvLie's margin); how far (m) over a man's own height a floor may lie and be his (a step up).</summary>
        private const double FloorPast = 2, FloorUp = 0.3;

        /// <summary>The floor <paramref name="world"/>'s men stand on (<see cref="PlaceFxView.Floor"/>), by the place's plan (x, z: SimSpace.Plan).</summary>
        public static System.Func<double, double, double, double> FloorOf(World world)
        {
            Arena arena = world?.Arena;
            if (arena == null) return null;
            TerrainData terrain = arena.Terrain;
            GridWorks works = FieldWorks.WorksOf(world.Memo, arena);
            double halfX = arena.HalfX + FloorPast, halfZ = arena.HalfZ + FloorPast;
            return (x, plan, y) =>
            {
                double z = SimSpace.Plan(plan);
                if (terrain != null)
                {
                    double top = Terrain.FloorAt(terrain, x, z, y + FloorUp);
                    return double.IsNegativeInfinity(top) ? double.NaN : top;
                }
                return System.Math.Abs(x) > halfX || System.Math.Abs(z) > halfZ ? double.NaN : FieldWorks.ReliefAt(works, x, z);
            };
        }

        /// <summary>Append the braziers and torches of <paramref name="stage"/>'s sections (a level stage's decor props) to <paramref name="into"/>.</summary>
        public static void AddFires(Def stage, List<FirePointView> into)
        {
            List<Section> sections = stage?.Sections;
            if (sections == null) return;
            for (int s = 0; s < sections.Count; s++)
            {
                Section section = sections[s];
                if (section.Decor == null) continue;
                for (int d = 0; d < section.Decor.Count; d++)
                {
                    Decor decor = section.Decor[d];
                    if (decor.Kind != "prop" || (decor.What != "brazier" && decor.What != "torch") || decor.At == null || decor.At.Length < 3) continue;
                    into.Add(new FirePointView
                    {
                        Kind = decor.What, X = decor.At[0], Y = decor.At[1], Z = -decor.At[2],
                        Rest = decor.Rest == true, Dim = decor.Dim == true, Section = section.Id ?? "",
                    });
                }
            }
        }

        private static SoftGroundView SoftOf(Soft area, SoftPresets presets)
        {
            // (the box as it is drawn, its z range the right way round whichever way the simulation's z lies: SimSpace)
            double a = SimSpace.Z(area.Z[0]), b = SimSpace.Z(area.Z[1]);
            return new SoftGroundView
            {
                Preset = presets != null ? presets.NameOf(area) : "",
                Surface = area.Surface ?? "",
                MinX = area.X[0], MaxX = area.X[1], MinZ = Js.Min(a, b), MaxZ = Js.Max(a, b),
                Ellipse = area.Shape == "ellipse",
                Depth = area.Depth, Water = area.Water, Edge = area.Edge, Murk = area.Murk ?? "",
            };
        }
    }
}
