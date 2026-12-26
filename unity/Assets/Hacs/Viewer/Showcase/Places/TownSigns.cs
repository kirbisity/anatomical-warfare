using System;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// Writing on the towns' boards (pure; 12-25): real characters, laid as flat triangles in a surface of the kit. The characters' shapes and the words are in
    /// TownSigns.g.cs, made by Tools~/places/make_signs.py from the repo's Noto Serif SC. Before this a board carried five random strokes a character, the weight of
    /// writing and no writing: whoever reads Chinese saw it at once.
    /// </summary>
    public static partial class TownSigns
    {
        /// <summary>Whether <paramref name="c"/> can be written.</summary>
        public static bool Has(char c) => Glyphs.ContainsKey(c);

        /// <summary>
        /// <paramref name="text"/> in one row on a face of frame <paramref name="f"/> that looks along local z (<paramref name="looks"/> 1: +z, -1: -z), its middle at
        /// local (<paramref name="x"/>, <paramref name="y"/>), the face at <paramref name="z"/>; each character <paramref name="size"/> m square, <paramref name="pitch"/>
        /// m from the next. Written as boards were, from the right: the first character stands at the reader's right. (Seen from before a face that looks along +z,
        /// the frame's +x is to the reader's LEFT: Unity's axes.)
        /// </summary>
        public static void Row(TownMesh m, TownFrame f, string text, double x, double y, double z, double size, double pitch, int looks, string surface)
        {
            P3 facing = f.Way(0, 0, looks);
            for (int i = 0; i < text.Length; i++)
            {
                if (!Glyphs.TryGetValue(text[i], out (short[] Corners, short[] Triangles) g)) continue;
                // (the character's middle, counted to the reader's right from the row's middle)
                double right = ((text.Length - 1) / 2.0 - i) * pitch;
                P3 At(int corner) => f.P(x - looks * (right + (g.Corners[corner * 2] / 1000.0 - 0.5) * size), y + (g.Corners[corner * 2 + 1] / 1000.0 - 0.5) * size, z);
                for (int t = 0; t + 2 < g.Triangles.Length; t += 3) m.Tri(surface, At(g.Triangles[t]), At(g.Triangles[t + 1]), At(g.Triangles[t + 2]), facing);
            }
        }
    }
}
