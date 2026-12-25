using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>
    /// A ring a piece was lofted on (loftbody.js loft's `rings`, the fields the fit reads): its middle, axes, depth, width, t along its
    /// part, and what the loft and the piece builders noted on it (the piece it belongs to, what it is cut as, and flags).
    /// </summary>
    public sealed class FitRing
    {
        public D3 Center, DepthAxis, WidthAxis, Along;
        public bool HasAlong;
        public double Depth, Width, T;
        /// <summary>The first vertex of the loft that first used the ring (loft's `ring.piece ??= start`): a piece's identity.</summary>
        public int Piece;
        /// <summary>`ring.kind` (stiffen): plate, rows, panel, boned, coat, hung, soft...; null where the ring has none.</summary>
        public string Kind;
        public bool Free, Collar, Band, Over, Torn;
        /// <summary>Where its piece is worn (DressPlace; 0: not known, as a bottom).</summary>
        public int Place;
        /// <summary>(Unity) ArmourRing.Limb.</summary>
        public int Limb;
        /// <summary>The ring's own index in the build's ring table (identity for maps).</summary>
        public int Id;
        /// <summary>A hung bag's ring (fallOf): `ring.hang` (its depth, m) and `ring.fall` (its limb's bone); NaN where the ring has none.</summary>
        public double Hang = double.NaN, Fall = double.NaN;
        /// <summary>(Unity) ArmourRing.Swing: the share of its cloth's swing its points take (NaN: all of it).</summary>
        public double Swing = double.NaN;
    }

    /// <summary>A skin part's frame on the loft (baseParts[name]): its ends and forward axis, and what it can be asked.</summary>
    public sealed class FitPart
    {
        public string Name;
        public D3 A, B, Forward;
        public bool HasSwell, HasBulged, HasBones;
        public int Index;
    }

    /// <summary>
    /// What the fit asks of the loft's closures (baseParts[name].depth, .width, .offset, .bulged and the trunk's `bones`). The source holds them as
    /// closures over the sculpt profiles (slice W1a builds them); the golden's oracle answers them from what the JS was asked.
    /// </summary>
    public interface IFitParts
    {
        double Depth(FitPart part, double t);
        double Width(FitPart part, double t);
        double Offset(FitPart part, double t);
        double Bulged(FitPart part, double t);
        /// <summary>The bones a base point of the part may take: a bit mask of rig bones (-1: any, as the JS's null), and whether the list is the chest-only one (a rigid breastplate's).</summary>
        void Bones(FitPart part, double t, double front, out int mask, out bool chestOnly);
        /// <summary>The garment cut a role takes on a part (garmentCut: loose, padded, tight, fitted), or null.</summary>
        string CutOf(string role, string part);
    }

    /// <summary>A board laid on a limb (boardOn): its points are moved out to clear what lies under them (clearBoards).</summary>
    public sealed class FitBoard
    {
        public int From, To;
        public D3 Origin, Axis, Fore, Out;
        public double Length, Half, Clear, Bow, Over, Give;
        /// <summary>stand(share) = clear - bow * share * share.</summary>
        public double Stand(double share) => Clear - Bow * share * share;
    }

    /// <summary>A point laid on a piece that rides it when the piece is fitted (ridePiece).</summary>
    public sealed class FitRider
    {
        public int Vertex;
        public double Angle;
        public D3 Centre;
        public int[] Rings;
        public double[] Weights, Was;
        /// <summary>
        /// The points of each ring it rides, where they are not the ring's last (<see cref="FitMesh.RingPoints"/>): a piece lofted on the same rings
        /// afterwards (a coat's front panel over its skirt) gives the ring new last points, and the JS's rider keeps the list it noted. Null: all its rings' last.
        /// </summary>
        public int[][] Points;
    }

    /// <summary>What the loft noted of the base skin (loftbody.js addBaseSkin's `mesh.base`).</summary>
    public sealed class FitBase
    {
        public int Start, Count, Sources;
        public int[] Source;
        public byte[] Own, ArmSkin;
        public double[] Swell;
        public double HerShare;
        public bool Family;
        /// <summary>The neck's top lit as the head's wall: source -> (share, normal); empty where not drawn.</summary>
        public int[] NeckSources;
        public double[] NeckShares, NeckNormals;
        public int TrianglesFrom, TrianglesTo;
        /// <summary>mesh.base.armFlesh: per base point the arm it is the root of ("lUpper", "rUpper", "trunk"), or null.</summary>
        public string[] ArmFlesh;
        /// <summary>mesh.base.open: per base point 1 where it is trunk skin no piece lies over (a family body out of armour: skinInTheOpen), else null.</summary>
        public byte[] Open;
    }

    /// <summary>
    /// The `mesh` object of loftbody.js buildLoftBodySteps as the fit and the finish read it, in the source's vertex order: the pieces lofted over
    /// the body (slice W1a builds this; the golden gives it), then the base skin added (<see cref="FitBaseSkin"/>). Doubles, as the JS's arrays.
    /// </summary>
    public sealed class FitMesh
    {
        public int Count;
        public double[] Positions, WeightPositions;
        /// <summary>(Unity) His skin is the mended one and the clothes are cut to it (<see cref="BodyForm.Cut"/>; FitCloth: the sleeve's head, the cloth under a belt).</summary>
        public bool Mended;
        public List<int> Indices = new List<int>();
        /// <summary>Each vertex's role (mesh.colors).</summary>
        public string[] Colors;
        /// <summary>The bones a vertex may take (a bit mask of rig bones; -1 any), and whether its list is the chest-only one.</summary>
        public int[] BoneMask;
        public bool[] BoneChest;
        public int[] Stiff;
        public Dictionary<int, string> Kinds = new Dictionary<int, string>();
        /// <summary>A closed robe hides his legs (<see cref="ArmourMesh.Tube"/>).</summary>
        public bool Tube, WideLegs;
        /// <summary>mesh.ringT and ringA: NaN where the vertex has none.</summary>
        public double[] RingT, RingA;
        /// <summary>mesh.uvs: two a vertex, NaN where none.</summary>
        public double[] Uvs;
        /// <summary>mesh.ringOf: the id of the ring a vertex was lofted on, -1 for none.</summary>
        public int[] RingOf;
        public FitRing[] Rings;
        public List<int[]> Welds = new List<int[]>();
        public Dictionary<int, double> Hung = new Dictionary<int, double>();
        public HashSet<int> Held = new HashSet<int>();
        /// <summary>mesh.bodyFall: stiff body -> (give, bend, share).</summary>
        public Dictionary<int, double[]> BodyFall = new Dictionary<int, double[]>();
        public List<(int start, int rows, int stride, string tile)> WornTiles = new List<(int, int, int, string)>();
        /// <summary>mesh.cover: part -> stretches [from, to].</summary>
        public Dictionary<string, List<double[]>> Cover = new Dictionary<string, List<double[]>>();
        public List<string> CoverOrder = new List<string>();
        /// <summary>mesh.parts: part name -> [from, to), in insertion order.</summary>
        public Dictionary<string, int[]> Parts = new Dictionary<string, int[]>();
        public List<string> PartOrder = new List<string>();
        public List<(int center, int from, int count, D3 away)> Caps = new List<(int, int, int, D3)>();
        public List<FitBoard> Boards = new List<FitBoard>();
        public List<FitRider> Riders = new List<FitRider>();
        /// <summary>mesh.ringPoints: ring id -> the vertices lofted on it last.</summary>
        public Dictionary<int, int[]> RingPoints = new Dictionary<int, int[]>();
        /// <summary>mesh.gridRing: vertex -> ring id (insertion order).</summary>
        public List<(int vertex, int ring)> GridRing = new List<(int, int)>();
        public FitBase Base;
        /// <summary>mesh.heat: per vertex the bone-heat weights of the skin point it follows (bones, weights), null where none.</summary>
        public (int[] bones, double[] weights)[] Heat;
        public bool[] HasHeat;
        /// <summary>mesh.falls: the points of a hung bag (vertex, its ring's id, its angle round, the points round the ring), in insertion order.</summary>
        public List<(int vertex, int ring, double angle, int points)> Falls = new List<(int, int, double, int)>();
        /// <summary>The build's decals (decalOn), laid again once fitted (relayDecals), their points' host faces and least looseness (decalsFollow).</summary>
        internal List<DecalLaid> Decals;
        internal HashSet<NotedPiece> DecalPieces;
        public Dictionary<int, (int vertex, double share)[]> DecalHosts;
        /// <summary>How many decals the build laid.</summary>
        public int DecalCount => Decals?.Count ?? 0;
        internal Dictionary<int, double> DecalLoose;

        // what the fit makes
        public Dictionary<int, string> WornPart = new Dictionary<int, string>();
        public HashSet<int> OnSkin = new HashSet<int>();
        public SortedSet<int> UnderLayer;
        public HashSet<int> CollarBare, CollarUnder;

        public FitRing RingOfVertex(int vertex) => RingOf[vertex] < 0 ? null : Rings[RingOf[vertex]];

        public D3 P(int vertex) => new D3(Positions[vertex * 3], Positions[vertex * 3 + 1], Positions[vertex * 3 + 2]);
        public void SetP(int vertex, in D3 p) { Positions[vertex * 3] = p.X; Positions[vertex * 3 + 1] = p.Y; Positions[vertex * 3 + 2] = p.Z; }
        public void SetW(int vertex, in D3 p) { WeightPositions[vertex * 3] = p.X; WeightPositions[vertex * 3 + 1] = p.Y; WeightPositions[vertex * 3 + 2] = p.Z; }
        public D3 W(int vertex) => new D3(WeightPositions[vertex * 3], WeightPositions[vertex * 3 + 1], WeightPositions[vertex * 3 + 2]);

        /// <summary>Make room for <paramref name="extra"/> more vertices (the base skin's), keeping the lofted ones.</summary>
        public void Grow(int extra)
        {
            int total = Count + extra;
            Array.Resize(ref Positions, total * 3);
            Array.Resize(ref WeightPositions, total * 3);
            Array.Resize(ref Colors, total);
            Array.Resize(ref BoneMask, total);
            Array.Resize(ref BoneChest, total);
            Array.Resize(ref Stiff, total);
            Array.Resize(ref RingT, total);
            Array.Resize(ref RingA, total);
            int oldUv = Uvs.Length;
            Array.Resize(ref Uvs, total * 2);
            for (int i = oldUv; i < Uvs.Length; i++) Uvs[i] = double.NaN;
            int old = RingOf.Length;
            Array.Resize(ref RingOf, total);
            for (int i = old; i < total; i++) RingOf[i] = -1;
            for (int i = Count; i < total; i++) { RingT[i] = double.NaN; RingA[i] = double.NaN; }
        }
    }
}
