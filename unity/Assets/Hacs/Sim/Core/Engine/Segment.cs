// A built body's segment (body.js buildBody's `segments[key]`, slice C6b.3) as physiology.js deriveStats reads it: IStatsSegment. Its fields
// are gen-shape's (Fighter.Fields.g.cs); this partial is here because gen-shape lets only Core/Engine declare the Engine partials it fills.
using Hacs.Sim.Body;

namespace Hacs.Sim.Engine
{
    /// <summary>A segment of a built body as deriveStats reads it: `tissue.muscle`, `tissue.fat`, `skinRadius`.</summary>
    public sealed partial class Segment : IStatsSegment
    {
        double IStatsSegment.Muscle => Tissue.Muscle;
        double IStatsSegment.Fat => Tissue.Fat;
        double IStatsSegment.SkinRadius => SkinRadius;
    }
}
