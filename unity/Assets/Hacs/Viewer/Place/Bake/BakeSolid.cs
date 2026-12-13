using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>The kind of a baked solid (terrain.js createTerrain's `kind`).</summary>
    public enum BakeSolidKind { Wall, Slab, Ramp, Stairs, Field, Ceiling }

    /// <summary>
    /// What a BoxCollider is to the sim (BAKED-PLACE.md section 8). A BoxCollider without one is a wall (bottom and top from the box). The box gives a solid's middle,
    /// length (local x), width (local z), turn, bottom and top; the numbers a box cannot hold (a ramp's ends, a stair's steps, a field's heights) are typed here.
    /// <para>The Source numbers: a solid imported from data the game already had (the proof places) keeps that data's doubles while its box still stands where they
    /// put it. A Unity transform holds floats; the baker takes the box's numbers, and where each lies within float rounding of the source's (1e-4 m and a millionth of the number, 1e-5 rad), the
    /// source's exact ones. A box a person moved, turned or resized bakes from the box alone.</para>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BakeSolid : MonoBehaviour
    {
        public BakeSolidKind Kind = BakeSolidKind.Wall;
        /// <summary>The solid reaches down without end (no `bottom`).</summary>
        public bool NoBottom;
        /// <summary>A ramp's heights at its -u and +u ends (m); a stair's first height (From), its steps and each step's rise.</summary>
        public double From, To, Rise;
        public int Steps;
        /// <summary>A field solid's cells (u, v) and its (u + 1)(v + 1) corner heights, as createTerrain takes them.</summary>
        public int CellsU, CellsV;
        public double[] Heights = new double[0];
        /// <summary>Optional texts (empty: absent): the solid's id, and its drawn material as the ear and the walls read it (STYLE_SURFACE: flags, cobble, boards, grass, fence ...).</summary>
        public string Id = "", Style = "";

        [Header("Source (imported numbers, kept while the box stands where they put it)")]
        public bool HasSource;
        public double[] SourceAt = new double[0], SourceSize = new double[0];
        public bool SourceHasYaw, SourceHasTop, SourceHasBottom;
        public double SourceYaw, SourceTop, SourceBottom;
    }
}
