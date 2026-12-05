namespace Hacs.Menu
{
    /// <summary>
    /// One drawing command, absolute and normalised (SvgPath.Parse): Op is one of M L C Q A Z.
    /// Args: M, L (x y); C (x1 y1 x2 y2 x y); Q (x1 y1 x y); A (rx ry rotation largeArc sweep x y); Z (none).
    /// </summary>
    public readonly struct PathCommand
    {
        public PathCommand(char op, float[] args)
        {
            Op = op;
            Args = args;
        }

        public char Op { get; }
        public float[] Args { get; }
    }
}
