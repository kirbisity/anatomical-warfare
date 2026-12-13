namespace Hacs.Viewer
{
    /// <summary>
    /// The two bytes a v13 EXPR record carries past <see cref="FaceExprFrame.Bytes"/> (K-ERA, HrplEra.WriteExpr): the side of his head the last blow
    /// came from, and whether he is out. Both 0 in a v12 source.
    /// </summary>
    public readonly struct EraExpr
    {
        /// <summary>The bytes a v13 record has past the v12 one's.</summary>
        public const int Extra = 2;
        /// <summary><see cref="HeadSide"/>: 0 none, 1 his left, 2 his right, 3 the front.</summary>
        public const int SideNone = 0, SideLeft = 1, SideRight = 2, SideFront = 3;
        /// <summary><see cref="Out"/>: 0 in the fight, 1 knocked out, 2 dead.</summary>
        public const int OutNone = 0, OutKnockedOut = 1, OutDead = 2;

        /// <summary>The side of his head the last blow came from (his own left and right).</summary>
        public readonly int HeadSide;
        /// <summary>0 in the fight, 1 knocked out, 2 dead.</summary>
        public readonly int Out;

        public EraExpr(int headSide, int outKind) { HeadSide = headSide; Out = outKind; }

        /// <summary>The two bytes after a record that starts at <paramref name="at"/> of <paramref name="raw"/>.</summary>
        public static EraExpr At(byte[] raw, int at) => new EraExpr(raw[at + FaceExprFrame.Bytes], raw[at + FaceExprFrame.Bytes + 1]);
    }
}
