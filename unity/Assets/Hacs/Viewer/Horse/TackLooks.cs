using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// The viewer's touch on the baked tack's small pieces (Fable review 1, B #2). The goggles, the muzzle box and the buckets the review saw were the
    /// tack swollen by the armour shader's cloth fall reading empty vertex streams (fixed in <see cref="HorseTackRenderer.NoSway"/>); drawn at their
    /// own size the pieces are right, and here they only take a better colour:
    /// - the stirrup irons (ring and tread) and the bit's rings (metal within <see cref="BitReach"/> of rig.bit) are dark, blackened iron
    ///   (<see cref="Iron"/>; the renderer's iron material is more metal and smoother), not the page's light steel grey;
    /// - the eye's catchlight (horsemesh.js headMarks: a 0.95 white blob on the dark eye) is drawn smaller and dimmer, a glint and not a white spot.
    /// A bard's chanfron and its steel are left alone. Reference: reference-images armour/ (cavalry tack: dark iron bits and stirrups).
    /// </summary>
    public static class TackLooks
    {
        public const float CatchlightScale = 0.6f, BitReach = 0.045f;
        /// <summary>The iron's vertex colour (the renderer's <see cref="HorseTackRenderer.Iron"/> tint halves it again: ~0.15 albedo).</summary>
        public static readonly float[] Iron = { 0.32f, 0.31f, 0.3f };
        public static readonly float[] Catchlight = { 0.62f, 0.62f, 0.64f };

        /// <summary>The piece as the viewer draws it: a copy with its colours (and the catchlight's size) refined where it is one of the small pieces above, else itself.</summary>
        public static TackPiece Refine(TackModel model, TackPiece p)
        {
            bool stirrup = p.Part == TackFile.StirrupRing || p.Part == TackFile.StirrupTread;
            bool bit = p.Part == TackFile.Head && p.Kind == TackFile.Metal && model != null && model.Numbers != null && model.Numbers.Length > 18;
            bool eye = p.Part == TackFile.Head && p.Kind == TackFile.Soft;
            if (!stirrup && !bit && !eye) return p;
            var q = new TackPiece
            {
                Part = p.Part, Kind = p.Kind, Tile = p.Tile, Vertices = p.Vertices, Normals = p.Normals, Uvs = p.Uvs, Indices = p.Indices, Hair = p.Hair,
                BlueVertices = p.BlueVertices, BlueColours = p.BlueColours,
                Positions = (float[])p.Positions.Clone(), Colours = (float[])p.Colours.Clone(),
            };
            if (stirrup)
                for (int v = 0; v < q.Vertices; v++) Paint(q.Colours, v, Iron);
            else if (bit)
            {
                float cx = (float)model.Bit(0), cy = (float)model.Bit(1), cz = (float)Math.Abs(model.Bit(2));
                for (int v = 0; v < q.Vertices; v++)
                    if (Near(p.Positions, v, cx, cy, cz) || Near(p.Positions, v, cx, cy, -cz)) Paint(q.Colours, v, Iron);
            }
            else
            {
                // the catchlights: the near-white vertices, one blob a side, each drawn in to its middle
                for (int side = -1; side <= 1; side += 2)
                {
                    float mx = 0, my = 0, mz = 0;
                    int n = 0;
                    for (int v = 0; v < q.Vertices; v++)
                        if (White(p.Colours, v) && Math.Sign(p.Positions[v * 3 + 2]) == side) { mx += p.Positions[v * 3]; my += p.Positions[v * 3 + 1]; mz += p.Positions[v * 3 + 2]; n++; }
                    if (n == 0) continue;
                    mx /= n; my /= n; mz /= n;
                    for (int v = 0; v < q.Vertices; v++)
                    {
                        if (!White(p.Colours, v) || Math.Sign(p.Positions[v * 3 + 2]) != side) continue;
                        q.Positions[v * 3] = mx + (p.Positions[v * 3] - mx) * CatchlightScale;
                        q.Positions[v * 3 + 1] = my + (p.Positions[v * 3 + 1] - my) * CatchlightScale;
                        q.Positions[v * 3 + 2] = mz + (p.Positions[v * 3 + 2] - mz) * CatchlightScale;
                        Paint(q.Colours, v, Catchlight);
                    }
                }
            }
            return q;
        }

        private static bool Near(float[] p, int v, float x, float y, float z)
        {
            float dx = p[v * 3] - x, dy = p[v * 3 + 1] - y, dz = p[v * 3 + 2] - z;
            return dx * dx + dy * dy + dz * dz < BitReach * BitReach;
        }

        private static bool White(float[] c, int v) => c[v * 3] > 0.9f && c[v * 3 + 1] > 0.9f && c[v * 3 + 2] > 0.9f;

        private static void Paint(float[] c, int v, float[] rgb)
        {
            c[v * 3] = rgb[0];
            c[v * 3 + 1] = rgb[1];
            c[v * 3 + 2] = rgb[2];
        }
    }
}
