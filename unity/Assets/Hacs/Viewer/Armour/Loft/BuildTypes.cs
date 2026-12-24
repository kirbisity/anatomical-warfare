using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    // The types the lofted armour's build (src/loftbody.js buildLoftBodySteps, its pieces and the helpers they call) is made of: the JS's
    // plain objects (a ring, the mesh being built) and the closures it passes about, named. Not for the skin: the base mesh is another
    // slice's (BaseBody.cs); this is what is lofted over it (the build up to the golden's `pre` stage).

    /// <summary>loftbody.js's sets of roles (STEEL_ROLES :644, FABRIC_ROLES :654, SHELL_ROLES :688, PLATE_PAINTS :718, WAIST_ROLES .. HARD_ROLES :4844-4851), for the build, the fit and the finish.</summary>
    internal static class LoftRoles
    {
        public static readonly HashSet<string> Steel = new HashSet<string> { "steel", "steel2", "gold" };
        public static readonly HashSet<string> Fabric = new HashSet<string> { "top", "bottom", "cloth", "cloth2" };
        public static readonly HashSet<string> Shell = new HashSet<string> { "armor", "pad" };
        public static readonly HashSet<string> PlatePaints = new HashSet<string> { "steel", "steel2", "gold", "armor" };
        public static readonly HashSet<string> Waist = new HashSet<string> { "kit", "under", "band", "trim2", "belt", "mawashi", "rope" };
        public static readonly HashSet<string> Cinched = new HashSet<string> { "band", "belt", "mawashi", "rope" };
        public static readonly HashSet<string> Band = new HashSet<string> { "band", "trim2", "belt", "rope" };
        public static readonly HashSet<string> Hard = new HashSet<string> { "steel", "steel2", "gold", "armor", "pad", "mail", "charge" };
    }

    /// <summary>A paint: the role a vertex takes, from its ring, the angle round it, the ring's index and the step round (loft's `color`).</summary>
    internal delegate string PaintFunc(ArmourRing ring, double angle, int index, int step);
    /// <summary>The bones a vertex may take (null: any); a list is one shared array, as the JS compares them by identity.</summary>
    internal delegate int[] BonesFunc(ArmourRing ring, double front);
    internal delegate double ShapeFunc(ArmourRing ring, double angle);
    /// <summary>Where cloth is torn away: t and angle to true where it is gone.</summary>
    internal delegate bool HolesFunc(double t, double angle);
    internal delegate void ArcFunc(ArmourRing ring, out double from, out double to);

    /// <summary>A loft's texture coordinates: ring, share round, ring index, step to [u, v]; <see cref="Worn"/> the tile of something that gives (retile).</summary>
    internal sealed class UvMaker
    {
        public Func<ArmourRing, double, int, int, double[]> Fn;
        public string Worn;
        public UvMaker(Func<ArmourRing, double, int, int, double[]> fn) { Fn = fn; }
    }

    /// <summary>One ring of a loft (loftbody.js `along`'s object, and the fields later code puts on it).</summary>
    internal sealed class ArmourRing
    {
        public double T, Depth, Width;
        public D3 Center, DepthAxis, WidthAxis;
        /// <summary>`ring.piece`: the first vertex of the piece lofted on it (-1: none yet).</summary>
        public int Piece = -1;
        /// <summary>`ring.kind` (stiffen's kind, 'rows' for a lames skirt), null: none.</summary>
        public string Kind;
        /// <summary>`ring.body`: one stiff body, or `Panels` (a body to each panel round), or none (0).</summary>
        public int Body;
        public int[] Panels;
        public bool HasBody => Body != 0 || Panels != null;
        public bool Band, Collar, Free, Over, Torn;
        /// <summary>Where the piece first lofted on it is worn (<see cref="DressPlace"/>), as the build stood then.</summary>
        public int Place;
        /// <summary>`ring.hung` (NaN: undefined).</summary>
        public double Hung = double.NaN;
        /// <summary>(Unity) The share of its cloth's free swing a ring's points take (NaN: all of it): a full gown's, by its fullness (GownOn).</summary>
        public double Swing = double.NaN;
        /// <summary>`ring.flare` (NaN: undefined), read by shape functions.</summary>
        public double Flare = double.NaN;
        /// <summary>A shell's row (lacedShell): its paint, how far out, its v.</summary>
        public string Role;
        public double Out, V;
        /// <summary>(Unity) The stretch of a limb a garment with a drape of its own lies on (<see cref="LooseCloth"/>; 0: none).</summary>
        public int Limb;
        /// <summary>`ring.along` (tiltWaist): the part's own axis.</summary>
        public D3? Along;
        /// <summary>FLARED's fields: `hang` (bagged: the bag's depth below the limb, m; 0 none), `fall` (a hung bag's limb bone: fallOf; NaN: undefined),
        /// `pleats`/`fold`/`pleatTurn` (pleated: knife pleats across the front; fold 0 none), `flat` (flattened: an ellipse `flat` as deep as wide; 0 none).</summary>
        public double Hang, Fall = double.NaN, Pleats, Fold, PleatTurn = 1, Flat;
        /// <summary>`ring.swell` (a puffed sleeve's), `ring.fall` as a gown's share of its length is kept in <see cref="Down"/> (NaN: undefined).</summary>
        public double Swell, Down = double.NaN;

        /// <summary>`{ ...ring }`: every field (the part tag is the list's).</summary>
        public ArmourRing Copy() => (ArmourRing)MemberwiseClone();

        /// <summary>`{ ...ring }` as ringAt makes one: the geometry and the body only.</summary>
        public ArmourRing Blank() => new ArmourRing { T = T, Depth = Depth, Width = Width, Center = Center, DepthAxis = DepthAxis, WidthAxis = WidthAxis };
    }

    /// <summary>
    /// Where a piece is worn, inside to out: what is worn beneath stays beneath whatever its standoff (FitLayers.KeepLayersInside ranks the pieces
    /// by it first). Hakama go over the robe tucked into them; armour over the clothes; cloth worn over armour is marked `over` on its rings.
    /// </summary>
    public static class DressPlace
    {
        public const int Bottom = 1, Top = 2, OverTop = 3, Armour = 4;
    }

    /// <summary>A run of rings, tagged with the skin part it lies along (loftbody.js `tagged`: `rings.part`).</summary>
    internal sealed class ArmourRings : List<ArmourRing>
    {
        public string Part;
        public bool Over;
        public ArmourRings() { }
        public ArmourRings(IEnumerable<ArmourRing> rings) : base(rings) { }
    }

    // detailmaps.js measureRings' result is W1c's RingMeasure (PaintDetail.cs), the same fields.

    /// <summary>A stiff body's hang (stiffen's `hangs`: its tile's give and bend, and how far down its fall).</summary>
    internal sealed class BodyFall
    {
        public double Give, Bend, Share, Top, Hem;
    }

    /// <summary>A point laid on a piece that rides it once fitted (loftbody.js ridePiece's `riders`).</summary>
    internal sealed class Rider
    {
        public int Vertex;
        public double Angle;
        public D3 Centre;
        public List<RiderUnder> Under = new List<RiderUnder>();
    }

    internal sealed class RiderUnder
    {
        public ArmourRing Ring;
        public List<int> Points;
        public double Weight, Was;
    }

    /// <summary>`mesh.caps`: a loft's cap's middle kept on its ring (capsFollow).</summary>
    internal struct ArmourCap
    {
        public int Center, From, Count;
        public D3 Away;
    }

    /// <summary>`mesh.boards`: a board hung beside a limb (boardOn), laid on what is under it afterwards (clearBoards).</summary>
    internal sealed class ArmourBoard
    {
        public int From, To;
        public D3 Origin, Axis, Fore, Out;
        public double Length, Half, Over, Give;
        public double Bow, Clear;
    }

    /// <summary>`mesh.wornTiles` entries (retile).</summary>
    internal struct WornTile
    {
        public int Start, Rows, Stride;
        public string Tile;
    }

    /// <summary>
    /// The `mesh` of loftbody.js buildLoftBodySteps as the pieces are lofted onto it (the golden's `pre` stage reads it): vertices as flat lists
    /// of doubles, the roles (`colors`), the bone lists, the stiff bodies, the tile coordinates; and what fitting the pieces to the base skin
    /// afterwards reads (the ring of each vertex, the points riding a piece, the boards, the caps, the covers).
    /// </summary>
    public sealed class ArmourMesh
    {
        public readonly List<double> Positions = new List<double>(), WeightPositions = new List<double>();
        public readonly List<int> Indices = new List<int>();
        /// <summary>A vertex's role (`mesh.colors`).</summary>
        public readonly List<string> Colors = new List<string>();
        /// <summary>A vertex's bone list: one of the build's shared arrays, null for any bone.</summary>
        public readonly List<int[]> Bones = new List<int[]>();
        /// <summary>A vertex's stiff body (0: none).</summary>
        public readonly List<int> Stiff = new List<int>();
        /// <summary>Stiff bodies made so far (`mesh.bodies`), and the kind of each (`mesh.kinds`, body number to kind; bodies are numbered from 1).</summary>
        public int Bodies;
        public readonly Dictionary<int, string> Kinds = new Dictionary<int, string>();
        /// <summary>A robe to the knee or lower was lofted as one closed tube round both legs.</summary>
        public bool Tube;
        /// <summary>Long hakama: wide legs of cloth (<see cref="LegCloth"/>).</summary>
        public bool WideLegs;
        /// <summary>The piece being built as one body (`mesh.body`; 0: none).</summary>
        public int Body;
        public bool Stiffens = true;
        public readonly Dictionary<int, double[]> Uvs = new Dictionary<int, double[]>();
        public readonly List<int[]> Welds = new List<int[]>();
        public readonly Dictionary<int, double> RingT = new Dictionary<int, double>(), RingA = new Dictionary<int, double>();
        /// <summary>The stretches of each skin part a closed piece covers (`mesh.cover`), in the order the parts were first covered.</summary>
        public readonly List<string> CoverParts = new List<string>();
        public readonly Dictionary<string, List<double[]>> Cover = new Dictionary<string, List<double[]>>();
        /// <summary>What each skin part's cloth covers by its own table (`mesh.covers`).</summary>
        public readonly Dictionary<string, List<double[]>> Covers = new Dictionary<string, List<double[]>>();

        /// <summary>Where what is being lofted now is worn (<see cref="DressPlace"/>): the build sets it as it goes from one garment to the next.</summary>
        internal int Place = DressPlace.Bottom;
        internal Dictionary<int, ArmourRing> RingOf = new Dictionary<int, ArmourRing>();
        internal bool HasRingOf = true;
        /// <summary>`mesh.ringPoints` exists (the first loft of a fitted mesh makes it; ridePiece does nothing before).</summary>
        internal bool RingPointsMade;
        internal readonly Dictionary<ArmourRing, List<int>> RingPoints = new Dictionary<ArmourRing, List<int>>();
        internal readonly Dictionary<int, ArmourRing> GridRing = new Dictionary<int, ArmourRing>();
        internal readonly List<Rider> Riders = new List<Rider>();
        internal readonly List<ArmourCap> Caps = new List<ArmourCap>();
        internal readonly List<ArmourBoard> Boards = new List<ArmourBoard>();
        internal readonly List<WornTile> WornTiles = new List<WornTile>();
        internal readonly Dictionary<int, BodyFall> BodyFall = new Dictionary<int, BodyFall>();
        internal readonly HashSet<int> Held = new HashSet<int>();
        internal readonly Dictionary<int, double> Hung = new Dictionary<int, double>();
        /// <summary>`mesh.falls`: a hung bag's points (fallOf): vertex, its ring, the angle round, the points round.</summary>
        internal readonly List<(int vertex, ArmourRing ring, double angle, int points)> Falls = new List<(int, ArmourRing, double, int)>();
        /// <summary>The decals laid (decalOn: `mesh.decals`, `mesh.decalPieces`), each point's host face (`mesh.decalHosts`: its points and shares) and the least it hangs (`mesh.decalLoose`).</summary>
        internal readonly List<DecalLaid> Decals = new List<DecalLaid>();
        internal readonly HashSet<NotedPiece> DecalPieces = new HashSet<NotedPiece>();
        internal readonly Dictionary<int, (int vertex, double share)[]> DecalHosts = new Dictionary<int, (int, double)[]>();
        internal readonly Dictionary<int, double> DecalLoose = new Dictionary<int, double>();
        /// <summary>`mesh.steelUv`, and the tiles its steel and shell wear.</summary>
        public bool SteelUv;
        public string SteelTile, ShellTile, PatchTile;
        internal Func<string, string> ClothOf;
        /// <summary>`mesh.topPiece`: the trunk's top as noted (notedPiece).</summary>
        internal NotedPiece TopPiece;
        /// <summary>`baseParts` (the skin parts, in the JS's key order), and the build's chest-only bone list (a rigid breastplate's: compared by identity).</summary>
        internal readonly List<SkinPartShape> BaseParts = new List<SkinPartShape>();
        internal int[] ChestOnly;

        public int Count => Positions.Count / 3;

        public D3 Point(int vertex) => new D3(Positions[vertex * 3], Positions[vertex * 3 + 1], Positions[vertex * 3 + 2]);
        internal void Push(in D3 p) { Positions.Add(p.X); Positions.Add(p.Y); Positions.Add(p.Z); }
        internal void PushWeight(in D3 p) { WeightPositions.Add(p.X); WeightPositions.Add(p.Y); WeightPositions.Add(p.Z); }

        /// <summary>stiffBody: a new stiff body of the mesh (its number), of a kind; none (0) in a crowd's body.</summary>
        internal int StiffBody(string kind)
        {
            if (!Stiffens) return 0;
            Bodies += 1;
            Kinds[Bodies] = kind;
            return Bodies;
        }
    }

    /// <summary>
    /// A skin part as the loft hands it to the fit (loftbody.js `baseParts[name]`): its ends, its forward axis, and what the fit asks of it at a t
    /// along it (the sculpt profiles the pieces were lofted on): depth, width, offset, the trunk's `bulged` and `bones` (null where it has none).
    /// </summary>
    internal sealed class SkinPartShape
    {
        public string Name;
        public D3 A, B, Forward;
        public Func<double, double> Depth, Width, Offset, Bulged;
        public Func<double, double, int[]> Bones;
    }

    /// <summary>notedPiece's result: a lofted piece noted for laying faces on afterwards.</summary>
    internal sealed class NotedPiece
    {
        /// <summary>`piece.joined`: index ranges of other lofts whose faces count as the piece's (pieceFace): a sleeve's head, a hakama's waist.</summary>
        public List<int[]> Joined = new List<int[]>();
        /// <summary>`piece.seen` and `piece.boxes`: points' places in the frame and faces boxed, kept till the mesh is fitted (relayDecals clears them).</summary>
        public readonly Dictionary<int, double[]> Seen = new Dictionary<int, double[]>();
        public readonly Dictionary<(int, int), List<BoxedTri>> Boxes = new Dictionary<(int, int), List<BoxedTri>>();

        /// <summary>`{ ...piece, joined: [range] }`: the same piece with other faces joined to it in place of its own (caches its own).</summary>
        public NotedPiece WithJoined(int[] range) => new NotedPiece
        {
            Rings = Rings, From = From, To = To, CornerFrom = CornerFrom, CornerTo = CornerTo, Origin = Origin, Up = Up, Left = Left, Ahead = Ahead,
            Joined = range != null ? new List<int[]> { range } : new List<int[]>(),
        };
        public ArmourRings Rings;
        public int From, To, CornerFrom, CornerTo;
        public D3 Origin, Up, Left, Ahead;
    }
}
