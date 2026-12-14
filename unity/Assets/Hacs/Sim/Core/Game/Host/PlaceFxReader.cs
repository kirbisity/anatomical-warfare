// Reads a fight's soft ground and fire points out of its world as the viewer's plain records (Engine/PlaceFxViews.cs; slice U-PLACEFX). The soft
// ground is the arena's works (a baked floor's, a level's own: both end in world.arena.works.soft); a preset's key is found by matching the area's
// numbers to the content pack's presets. The fires are the level stage's props (a brazier, a torch). No Unity API, no LINQ.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Engine;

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
            return new PlaceFxView(soft, fires);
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
                        Kind = decor.What, X = (float)decor.At[0], Y = (float)decor.At[1], Z = (float)-decor.At[2],
                        Rest = decor.Rest == true, Dim = decor.Dim == true, Section = section.Id ?? "",
                    });
                }
            }
        }

        private static SoftGroundView SoftOf(Soft area, SoftPresets presets)
        {
            // (the sim's z is negated for the viewer: the box's z range turns over)
            return new SoftGroundView
            {
                Preset = presets != null ? presets.NameOf(area) : "",
                Surface = area.Surface ?? "",
                MinX = (float)area.X[0], MaxX = (float)area.X[1], MinZ = (float)-area.Z[1], MaxZ = (float)-area.Z[0],
                Ellipse = area.Shape == "ellipse",
                Depth = (float)area.Depth, Water = (float)area.Water, Edge = (float)area.Edge, Murk = area.Murk ?? "",
            };
        }
    }
}
