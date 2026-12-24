// What a fight's place holds that the viewer draws as effects, as plain data (slice U-PLACEFX): the soft ground (mud, ploughed mud, a ford) with its
// area, and the fire points (braziers, torches). The viewer may name Hacs.Sim.Engine but not Hacs.Content, so the sim side reads the content's
// data (Hacs.Game.Host.PlaceFxReader) and hands the viewer these records. They are static for a fight: read once at its start.
// Positions are Unity world axes (x, y up, z = the sim's z negated), as every position the viewer reads.
using System.Collections.Generic;

namespace Hacs.Sim.Engine
{
    /// <summary>A patch of soft ground in the fight's floor: its area, its sim-owned preset key where it is one of the presets, and what it is.</summary>
    public sealed class SoftGroundView
    {
        /// <summary>The soft-ground preset the patch is ("mud", "ploughed-mud", "ford": the content pack's tables/softground.json); "" where its numbers match none.</summary>
        public string Preset = "";
        /// <summary>What the ground is: "mud" or "water" (the soft area's surface).</summary>
        public string Surface = "";
        /// <summary>The patch's box in Unity world metres; an ellipse patch is the ellipse inside it.</summary>
        public double MinX, MaxX, MinZ, MaxZ;
        /// <summary>True where the patch is the ellipse in its box (a puddle), false for the box itself.</summary>
        public bool Ellipse;
        /// <summary>How deep a man sinks (m), the water standing over it (m), the soft edge's width (m).</summary>
        public double Depth, Water, Edge;
        /// <summary>Its murk ("clear", "sludge", "mud"); "" none.</summary>
        public string Murk = "";
        /// <summary>A ford: standing water a man wades (surface water).</summary>
        public bool Ford => Surface == "water";
    }

    /// <summary>A fire the place keeps lit: where it is and what kind.</summary>
    public sealed class FirePointView
    {
        /// <summary>"brazier" or "torch" (a level's stage props).</summary>
        public string Kind = "";
        /// <summary>The prop's own place in Unity world metres (a brazier's foot, a torch's bracket).</summary>
        public double X, Y, Z;
        /// <summary>A rest point's brazier (the larger one a man rests at); a dim torch.</summary>
        public bool Rest, Dim;
        /// <summary>The stage section it stands in.</summary>
        public string Section = "";
    }

    /// <summary>The soft ground and the fires of one fight (static for it). <see cref="None"/>: a source that does not say.</summary>
    public sealed class PlaceFxView
    {
        public static PlaceFxView None => new PlaceFxView(new List<SoftGroundView>(), new List<FirePointView>());

        public readonly IReadOnlyList<SoftGroundView> Soft;
        public readonly IReadOnlyList<FirePointView> Fires;
        /// <summary>
        /// The floor the fight's men stand on: its height (m) at the sim's (x, z) for one whose own height there is y (a stair over a vault, or the vault's floor under it); NaN where the
        /// fight has none (past its edge). Null: a source that does not say. Pure and read from any thread: the lie of the land, its ditches and banks, a town's solids; not what is dug or built in the fight.
        /// </summary>
        public readonly System.Func<double, double, double, double> Floor;

        public PlaceFxView(IReadOnlyList<SoftGroundView> soft, IReadOnlyList<FirePointView> fires, System.Func<double, double, double, double> floor = null)
        {
            Floor = floor;
            Soft = soft;
            Fires = fires;
        }
    }
}
