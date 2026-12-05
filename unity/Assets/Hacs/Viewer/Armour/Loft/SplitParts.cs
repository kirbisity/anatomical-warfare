using System;
using System.Collections.Generic;

namespace Hacs.Viewer
{
    /// <summary>What a split part of the lofted body is drawn in (src/render.js skinParts :3014): its own material, as the page makes it.</summary>
    public enum SplitRole
    {
        /// <summary>The toon body: skin and the cloth that has no tile.</summary>
        Body,
        /// <summary>Steel, drawn apart as metal (a steel triangle: all three corners in the steel mask) that wears no tile.</summary>
        Steel,
        /// <summary>An armour tile's field (its kind named: 'plate', 'mail', 'yokohagi', ...), double-sided metal wearing the tile's maps.</summary>
        Tile,
        /// <summary>Cloth wearing the cloth atlas, all of it in one material.</summary>
        Cloth,
        /// <summary>Cloth of a metal family (aluminized) in a metallic material of its own.</summary>
        Foil,
        /// <summary>What is worn over the skin and drawn in the skin's material (leather, lacquered shells, lacing: no corner is skin), double-sided.</summary>
        Worn,
    }

    /// <summary>
    /// The page's split of a lofted body's triangles into meshes (render.js skinParts :3038-3045): by the first corner's texture coordinates (an
    /// armour tile's band in u: a tile mesh each kind; a cloth atlas cell: cloth or foil), else steel, else worn, else the body. The index lists are
    /// the triangles' corners in the mesh's own order (a, b, c as the loft has them), each list in triangle order; the lists of the tile kinds are
    /// in the order the kinds are first met.
    /// </summary>
    public sealed class SplitParts
    {
        public int[] Body, Steel, Cloth, Foil, Worn;
        public string[] Kinds;
        public int[][] Tiles;
        /// <summary>The part each triangle went to: 0 body, 1 steel, 3 cloth, 4 foil, 5 worn, 16 + k for tile kind k (the golden's codes).</summary>
        public byte[] TriangleTarget;

        /// <summary>
        /// The split of <paramref name="indices"/> (three a triangle). <paramref name="uvs"/>: two a vertex (the loft's tile coordinates), or null where
        /// there are none (then no tile, cloth or worn part: steel and the body only). <paramref name="steelMask"/>, <paramref name="skinMask"/>:
        /// <see cref="PaintRoles.SteelMask"/> and <see cref="PaintRoles.SkinMask"/>.
        /// </summary>
        public static SplitParts Of(int[] indices, float[] uvs, bool[] steelMask, bool[] skinMask)
        {
            int triangles = indices.Length / 3;
            var body = new List<int>();
            var steel = new List<int>();
            var cloth = new List<int>();
            var foil = new List<int>();
            var worn = new List<int>();
            var kinds = new List<string>();
            var tiles = new List<List<int>>();
            var target = new byte[triangles];
            bool maps = uvs != null;
            for (int t = 0; t < triangles; t++)
            {
                int a = indices[t * 3], b = indices[t * 3 + 1], c = indices[t * 3 + 2];
                string kind = maps ? DetailMaps.DetailKindOf(uvs[a * 2]) : null;
                int cell = maps && kind == null ? DetailMaps.ClothCellOf(uvs[a * 2], uvs[a * 2 + 1]) : -1;
                List<int> into;
                if (kind != null)
                {
                    int at = kinds.IndexOf(kind);
                    if (at < 0) { kinds.Add(kind); tiles.Add(new List<int>()); at = kinds.Count - 1; }
                    into = tiles[at];
                    target[t] = (byte)(16 + at);
                }
                else if (steelMask != null && steelMask[a] && steelMask[b] && steelMask[c]) { into = steel; target[t] = 1; }
                else if (cell >= 0) { bool metal = DetailMaps.MetalClothCell(cell); into = metal ? foil : cloth; target[t] = (byte)(metal ? 4 : 3); }
                else if (maps && skinMask != null && !skinMask[a] && !skinMask[b] && !skinMask[c]) { into = worn; target[t] = 5; }
                else { into = body; target[t] = 0; }
                into.Add(a); into.Add(b); into.Add(c);
            }
            var parts = new SplitParts
            {
                Body = body.ToArray(), Steel = steel.ToArray(), Cloth = cloth.ToArray(), Foil = foil.ToArray(), Worn = worn.ToArray(),
                Kinds = kinds.ToArray(), Tiles = new int[tiles.Count][], TriangleTarget = target,
            };
            for (int i = 0; i < tiles.Count; i++) parts.Tiles[i] = tiles[i].ToArray();
            return parts;
        }
    }
}
