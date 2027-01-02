namespace Hacs.Viewer
{
    /// <summary>
    /// What the lofted body needs of a man: his body's own numbers (src/body.js buildBody) and the few things his outfit changes in the
    /// skin itself. Written by unity/Tools~/bodyrecord.mjs into a replay's BODY block (HRPL v2) and into the golden (Tests/Golden/loftbody.json),
    /// the source's expression for each named there. Doubles, as the JS has them.
    /// </summary>
    public sealed class BodyRecord
    {
        // ---- flags (bodyrecord.mjs FLAGS)
        public const int Female = 1, Gloved = 2, Corset = 4, Armoured = 8, Breastplate = 16, Ribs = 32;

        // ---- body.lengths, in the record's order (bodyrecord.mjs LENGTHS)
        public const int LengthCount = 10;
        public const int Ankle = 0, Shank = 1, Thigh = 2, Trunk = 3, NeckToHead = 4, HipSpan = 5, ShoulderSpan = 6, UpperArm = 7, ForearmToFist = 8, HeadRadius = 9;

        // ---- body.segments, in the record's order (bodyrecord.mjs SEGMENTS): skinRadius, muscleRadius, tissue.muscle, tissue.fat each
        public const int SegmentCount = 9;
        public const int TrunkSegment = 0, LUpperArmSegment = 1, RUpperArmSegment = 2, LForearmSegment = 3, RForearmSegment = 4,
            LThighSegment = 5, RThighSegment = 6, LShankSegment = 7, RShankSegment = 8;

        public int Flags;
        /// <summary>(Unity) He wears a kit modelled on the unmended body: his skin keeps that shape (<see cref="BodyForm"/>), so the kit sits on him as its modeller saw it.</summary>
        public bool KitShape;
        /// <summary>What the base body needs of the man (HRPL v3's BASE block), or null (a v1 or v2 file, or a man drawn on the crowd's skin).</summary>
        public BaseRecord Base;
        /// <summary>
        /// What the base body needs of the man as a crowd man's, on the crowd mesh (HRPL v11's CROWD block; unity/Tools~/bodyrecord.mjs baseRecord(B, body, true)):
        /// only for the first man of each crowdKey drawn in a crowd. Null for every other man (a man drawn in full, a later man of a key, a file before v11).
        /// </summary>
        public BaseRecord CrowdBase;
        /// <summary>What the head needs of the man (HRPL v7's FACE block), or null (a v1 to v6 file).</summary>
        public FaceRecord Face;
        /// <summary>The span of the trunk (t) a rigid breastplate carries on the chest bone alone (both 0: none).</summary>
        public double BreastplateFrom, BreastplateTo;
        public double HeightM, NeckIndex;
        public readonly double[] Lengths = new double[LengthCount];
        /// <summary>Per segment: skinRadius, muscleRadius, tissue.muscle, tissue.fat.</summary>
        public readonly double[] Segments = new double[SegmentCount * 4];

        public bool Has(int flag) => (Flags & flag) != 0;
        public double SkinRadius(int segment) => Segments[segment * 4];
        public double MuscleRadius(int segment) => Segments[segment * 4 + 1];
        public double Muscle(int segment) => Segments[segment * 4 + 2];
        public double Fat(int segment) => Segments[segment * 4 + 3];
    }
}
