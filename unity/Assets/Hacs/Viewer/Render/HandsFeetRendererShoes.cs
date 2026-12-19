using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// (w4s, the renderer cut) The crowd's shoes drawn by shape, instanced, not a mesh a man in calls of their own. A crowd man's shoe is one of a few
    /// shapes (12 at custom500) in his palette (w4n: each vertex's colour is the shape's black-palette colour plus, for each palette colour, what white
    /// there adds, times it). So each shape is one mesh, with its per-vertex paint in a buffer (seven rows a vertex: the black palette's colour, then
    /// what the upper, accent, skin, gold, trim and steel add); each man's palette is six rows of a buffer of the crowd's palettes, read by his instance's
    /// index. Hacs/Showcase/Props's _SHOE_PAINT sums them as w4n's painting does, to 8 bits a channel and then linear, as the mesh was made; the bare
    /// skin (submesh 0) is the Lambert material's, its colour the man's, per instance. Off where the props shader has no _SHOE_PAINT (the parity look),
    /// with no graphics device, or with <c>-hacsShoesByShape 0</c>; a man whose role colour is white (which footwear.js paints from the vertex colours
    /// instead) keeps his own shoe meshes.
    /// </summary>
    public sealed partial class HandsFeetRenderer
    {
        /// <summary>Whether the crowd's shoes are drawn by shape (<c>-hacsShoesByShape 0</c>: each man's own meshes, as before).</summary>
        public static bool ShoesByShape = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShoesByShape") is int at && at >= 0 && at + 1 < global::Hacs.Prefs.EditorArgs.Get().Length
            ? global::Hacs.Prefs.EditorArgs.Get()[at + 1] != "0" : true;

        private const int PaintRows = 7, PaletteRows = 6;

        private sealed class ShoeShape
        {
            public Mesh Mesh;
            public bool Skin;
            public GraphicsBuffer Paint;
            public readonly List<Matrix4x4> Matrices = new List<Matrix4x4>();
            public readonly List<float> Men = new List<float>();
            public readonly List<Vector4> Skins = new List<Vector4>();
        }

        private readonly List<ShoeShape> _shoeShapes = new List<ShoeShape>();
        private GraphicsBuffer _palettes;
        private Material _shoeMaterial;
        private MaterialPropertyBlock _shapeSkin, _shapePaint;
        private readonly Matrix4x4[] _shapeMatrices = new Matrix4x4[InstanceBatch.MaxPerCall];
        private readonly float[] _shapeMen = new float[InstanceBatch.MaxPerCall];
        private readonly Vector4[] _shapeSkins = new Vector4[InstanceBatch.MaxPerCall], _shapeWhite = new Vector4[InstanceBatch.MaxPerCall];
        private static readonly int ShoeWeightsId = Shader.PropertyToID("_ShoeWeights"), ShoePalettesId = Shader.PropertyToID("_ShoePalettes"), ShoeManId = Shader.PropertyToID("_ShoeMan");

        /// <summary>The crowd's shoes drawn by shape: the shapes made, and the men's feet drawn so in the last frame.</summary>
        public int ShoeShapesMade => _shoeShapes.Count;
        public int ShapedFeet { get; private set; }

        /// <summary>(w4s) The last frame's hand and foot calls, and the shoes drawn by shape (the proof, RenderProbe).</summary>
        public string CallsSaid() => "hand and foot calls " + Calls + " for " + Instances + " hands and feet, " + ShapedFeet + " crowd feet by shape in "
            + _shoeShapes.Count + " shapes (-hacsShoesByShape " + (ShoesByShape ? 1 : 0) + ")";

        /// <summary>Whether the crowd's shoes can be drawn by shape here: the props shader has _SHOE_PAINT, there is a Lambert material and a graphics device.</summary>
        private bool ShapesUsable()
        {
            if (_shoeMaterial != null) return true;
            if (!ShoesByShape || _material == null || _lambert == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsInstancing) return false;
            Shader shader = _material.shader;
            if (shader == null || !shader.keywordSpace.FindKeyword("_SHOE_PAINT").isValid) return false;
            _shoeMaterial = new Material(_material) { name = _material.name + " (crowd shoes)", enableInstancing = true };
            _shoeMaterial.EnableKeyword(new LocalKeyword(shader, "_SHOE_PAINT"));
            _shapeSkin = new MaterialPropertyBlock();
            _shapePaint = new MaterialPropertyBlock();
            for (int i = 0; i < _shapeWhite.Length; i++) _shapeWhite[i] = new Vector4(1, 1, 1, 1);
            return true;
        }

        /// <summary>A role colour footwear.js paints from the vertex colours when it is white (MakeFoot): such a man keeps his own meshes.</summary>
        private static bool White(int hex) => hex < 0 || (hex & 0xffffff) == 0xffffff;

        /// <summary>
        /// (at the load, from MakeCrowdShoes's probes) Each shape's mesh and paint, and each crowd man's palette; every (man, side) given his shape.
        /// <paramref name="shapeOfWant"/> is each want's shape (-1: none).
        /// </summary>
        private void MakeShoeShapes(Footwear.Parts[] probes, int probesEach, List<(HandsFeetDress Dress, int Side, Footwear.Fit? Rounded)> shapes, float[][][] normals,
            List<(Man Man, int Side, int Shape)> wants)
        {
            if (wants.Count == 0 || !ShapesUsable()) return;
            var made = new ShoeShape[shapes.Count];
            var shapePaint = new Vector4[shapes.Count][];
            var paint = new List<Vector4>();
            for (int sh = 0; sh < shapes.Count; sh++)
            {
                Footwear.Parts black = probes[sh * probesEach];
                if (black == null) continue;
                paint.Clear();
                foreach (Footwear.Part part in black.List)
                {
                    int n = part.Positions.Length / 3;
                    int q = black.List.IndexOf(part);
                    for (int v = 0; v < n; v++)
                    {
                        var rows = new Vector4[PaintRows];
                        switch (part.Role)
                        {
                            // (FootSurface's role colours: a palette colour whole, or a fixed one)
                            case "skin": break;
                            case "foil": rows[1] = Vector4.one; break;
                            case "brass": rows[4] = Vector4.one; break;
                            case "metal": rows[6] = Vector4.one; break;
                            case "lacquer": rows[0] = new Vector4(0x12 / 255f, 0x12 / 255f, 0x14 / 255f, 0); break;
                            default:
                                // (the vertex colours: the black probe's, and what each probed colour white adds, w4n's Painted)
                                for (int c = 0; c < 3; c++)
                                {
                                    float b = part.Colors[v * 3 + c];
                                    rows[0][c] = b;
                                    for (int k = 0; k < 5; k++)
                                    {
                                        Footwear.Parts probe = probes[sh * probesEach + 1 + k];
                                        if (probe != null) rows[1 + k][c] = (float)(probe.List[q].Colors[v * 3 + c] - (double)b);
                                    }
                                }
                                break;
                        }
                        paint.AddRange(rows);
                    }
                }
                (HandsFeetDress d, int side, _) = shapes[sh];
                var shape = new ShoeShape { Mesh = MakeFoot(black, d, "crowd shoe shape " + d.FeetKind + " " + (side == 0 ? 'l' : 'r'), normals[sh]) };
                shape.Skin = shape.Mesh.GetIndexCount(0) > 0;
                shape.Paint = new GraphicsBuffer(GraphicsBuffer.Target.Structured, paint.Count, 16) { name = shape.Mesh.name };
                shape.Paint.SetData(paint);
                shapePaint[sh] = paint.ToArray();
                made[sh] = shape;
                _shoeShapes.Add(shape);
            }
            var palettes = new List<Vector4>();
            double worst = 0;
            long checkedVertices = 0;
            foreach ((Man man, int side, int sh) in wants)
            {
                if (sh < 0 || made[sh] == null) continue;
                HandsFeetDress d = man.Dress;
                if (White(d.Palette.Upper) || White(d.Palette.Gold) || White(d.SteelHex)) continue;
                if (man.PaletteSlot < 0)
                {
                    man.PaletteSlot = palettes.Count / PaletteRows;
                    foreach (int hex in new[] { d.Palette.Upper, d.Palette.Accent, d.Palette.Skin, d.Palette.Gold, d.Palette.Trim, d.SteelHex })
                        palettes.Add(hex < 0 ? Vector4.zero : new Vector4(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 0));
                }
                man.Shaped[side] = made[sh];
                if (CrowdShoeCheck) CheckShape(man, side, sh, shapePaint[sh], palettes, ref worst, ref checkedVertices);
            }
            if (CrowdShoeCheck) Debug.Log("[handsfeet] crowd shoes by shape: " + checkedVertices + " vertices of the men's own meshes checked against their shape's paint in their palette (as _SHOE_PAINT sums it): the largest difference "
                + worst.ToString("G3", System.Globalization.CultureInfo.InvariantCulture) + " (linear, 0..1)");
            if (palettes.Count == 0) return;
            _palettes = new GraphicsBuffer(GraphicsBuffer.Target.Structured, palettes.Count, 16) { name = "crowd shoe palettes" };
            _palettes.SetData(palettes);
        }

        /// <summary>(-hacsCrowdShoeCheck) His own shoe mesh's colours (the non-skin triangles' vertices) against the shader's sum, done here as it does it.</summary>
        private static void CheckShape(Man man, int side, int sh, Vector4[] paint, List<Vector4> palettes, ref double worst, ref long checkedVertices)
        {
            Mesh own = man.Shoes[side];
            if (own == null || paint == null) return;
            Color[] colours = own.colors;
            if (colours.Length * PaintRows != paint.Length) { worst = double.PositiveInfinity; return; }
            var used = new HashSet<int>(own.GetTriangles(1));
            int m = man.PaletteSlot * PaletteRows;
            foreach (int v in used)
            {
                Vector4 c = paint[v * PaintRows];
                for (int k = 0; k < PaletteRows; k++) c += Vector4.Scale(paint[v * PaintRows + 1 + k], palettes[m + k]);
                for (int ch = 0; ch < 3; ch++)
                {
                    float q = Mathf.Round(Mathf.Clamp01(c[ch]) * 255f) / 255f;
                    worst = Math.Max(worst, Math.Abs(Mathf.GammaToLinearSpace(q) - colours[v][ch]));
                }
                checkedVertices++;
            }
        }

        /// <summary>A crowd man's foot this frame, into its shape's instances.</summary>
        private void QueueShoe(ShoeShape shape, Man man, Matrix4x4 m)
        {
            shape.Matrices.Add(m);
            shape.Men.Add(man.PaletteSlot);
            shape.Skins.Add(man.Skin);
        }

        /// <summary>The frame's crowd shoes, a shape's in a call for the skin and one for the rest.</summary>
        public void End()
        {
            ShapedFeet = 0;
            foreach (ShoeShape shape in _shoeShapes)
            {
                List<Matrix4x4> list = shape.Matrices;
                ShapedFeet += list.Count;
                for (int from = 0; from < list.Count; from += InstanceBatch.MaxPerCall)
                {
                    int count = Math.Min(InstanceBatch.MaxPerCall, list.Count - from);
                    Instances += count;
                    if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !DrawParts.Bodies) continue;
                    list.CopyTo(from, _shapeMatrices, 0, count);
                    if (DrawTap.Sink != null) for (int k = 0; k < count; k++) { if (shape.Skin) DrawTap.Sink.Rigid(shape.Mesh, 0, _shapeMatrices[k], "feet:skin"); DrawTap.Sink.Rigid(shape.Mesh, 1, _shapeMatrices[k], "feet:shoe"); }
                    ShadowCastingMode shadows = _shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    if (shape.Skin)
                    {
                        shape.Skins.CopyTo(from, _shapeSkins, 0, count);
                        _shapeSkin.SetVectorArray(ColourId, _shapeSkins);
                        Graphics.DrawMeshInstanced(shape.Mesh, 0, _lambert, _shapeMatrices, count, _shapeSkin, shadows, true);
                        Calls++;
                    }
                    shape.Men.CopyTo(from, _shapeMen, 0, count);
                    _shapePaint.SetBuffer(ShoeWeightsId, shape.Paint);
                    _shapePaint.SetBuffer(ShoePalettesId, _palettes);
                    _shapePaint.SetFloatArray(ShoeManId, _shapeMen);
                    _shapePaint.SetVectorArray(ColourId, _shapeWhite);
                    Graphics.DrawMeshInstanced(shape.Mesh, 1, _shoeMaterial, _shapeMatrices, count, _shapePaint, shadows, true);
                    Calls++;
                }
                list.Clear();
                shape.Men.Clear();
                shape.Skins.Clear();
            }
        }

        private void ReleaseShoeShapes()
        {
            foreach (ShoeShape shape in _shoeShapes)
            {
                shape.Paint?.Release();
                DestroyMesh(shape.Mesh);
            }
            _shoeShapes.Clear();
            _palettes?.Release();
            _palettes = null;
            ShapedFeet = 0;
        }
    }
}
