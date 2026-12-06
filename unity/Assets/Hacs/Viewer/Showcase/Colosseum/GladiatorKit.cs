using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>The gladiators' kit's values (the live loop's colosseum.Kit.*).</summary>
    [System.Serializable]
    public sealed class KitLook
    {
        public bool On = true;
        public Color Bronze = new Color(0.86f, 0.62f, 0.28f), Steel = new Color(0.62f, 0.63f, 0.64f), Leather = new Color(0.30f, 0.19f, 0.10f), Linen = new Color(0.78f, 0.72f, 0.60f);
        public Color Red = new Color(0.50f, 0.05f, 0.05f), Blue = new Color(0.10f, 0.17f, 0.42f), Plume = new Color(0.90f, 0.86f, 0.78f), Grille = new Color(0.20f, 0.14f, 0.07f);
        public float BronzeSmooth = 0.72f, SteelSmooth = 0.7f, LeatherSmooth = 0.3f, ClothSmooth = 0.12f;
        /// <summary>The helmet against the head's radius, the crest's height (head radii), the brim's reach.</summary>
        public float Helm = 1.22f, Crest = 1.25f, Brim = 1.95f;
        /// <summary>The belt's height over the pelvis (m), its width, how far it and the cloth stand off the hips (of the hips' half span), the cloth's fall (m) and flare.</summary>
        public float BeltAt = 0.13f, BeltWide = 0.085f, HipOut = 1.18f, HipDeep = 0.86f, ClothFall = 0.30f, ClothFlare = 1.3f;
        public float Sleeve = 1.28f, Greave = 1.3f;
        /// <summary>Which way a man's bone faces forward and which way the trunk's side is (1 or -1: the rig's z and x).</summary>
        public float Front = 1f, Side = 1f;
    }

    /// <summary>
    /// The gladiators dressed (slice C1). The viewer's own dress (Armour/Loft, the page's loftbody.js ported for the pilots' men) does not draw a murmillo or a retiarius yet
    /// (a loincloth, the balteus, the manica and the arena's helmets are not ported: BodyRenderer.ArmourNote), so the two would fight bare. Until that port, the showcase
    /// dresses them itself: rigid pieces of its own make riding the men's bones as the viewer posed them (<see cref="BodyRenderer.FramesOf"/>): the murmillo's crested
    /// and visored helmet, the manica on the sword arm, the greave and its padding on the lead leg, the balteus and the subligaculum; the retiarius' belt and cloth, the
    /// manica and the galerus on his left arm. The men, their weapons, shield and net are the viewer's own, untouched. Decorative (D30): nothing here is the sim's.
    /// </summary>
    public sealed class GladiatorKit
    {
        private struct Piece { public Mesh Mesh; public int Bone; public Material Material; }
        private readonly List<(int man, List<Piece> pieces)> _men = new List<(int, List<Piece>)>();
        private readonly List<Object> _owned = new List<Object>();
        public int Pieces { get; private set; }

        public GladiatorKit(IFrameSource source, KitLook k)
        {
            if (source == null || !k.On) return;
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) return;
            Material Make(Color colour, float metal, float smooth)
            {
                var m = new Material(lit) { hideFlags = HideFlags.DontSave };
                m.SetColor("_BaseColor", colour); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
                _owned.Add(m);
                return m;
            }
            Material bronze = Make(k.Bronze, 1f, k.BronzeSmooth), steel = Make(k.Steel, 1f, k.SteelSmooth), leather = Make(k.Leather, 0f, k.LeatherSmooth), linen = Make(k.Linen, 0f, k.ClothSmooth);
            Material red = Make(k.Red, 0f, k.ClothSmooth), blue = Make(k.Blue, 0f, k.ClothSmooth), plume = Make(k.Plume, 0f, 0.1f), grille = Make(k.Grille, 1f, 0.45f);

            for (int i = 0; i < source.FighterCount; i++)
            {
                FighterInfo info = source.Fighter(i);
                string style = (info.Style ?? "") + " " + (info.Name ?? "");
                bool murmillo = style.Contains("murmillo") || (source.FighterCount == 2 && i == 0), retiarius = !murmillo;
                BodyRecord body = info.Body;
                if (body == null || body.Lengths == null) continue;
                float head = (float)body.Lengths[BodyRecord.HeadRadius], hips = (float)body.Lengths[BodyRecord.HipSpan] * 0.5f;
                float upper = (float)body.Lengths[BodyRecord.UpperArm], fore = (float)body.Lengths[BodyRecord.ForearmToFist], shank = (float)body.Lengths[BodyRecord.Shank], thigh = (float)body.Lengths[BodyRecord.Thigh];
                float R(int segment, float fallback) => info.Radii != null && info.Radii.Length > segment && info.Radii[segment] > 0.01f ? info.Radii[segment] : fallback;
                var pieces = new List<Piece>();
                void Add(KitMesh mesh, int bone, Material material, string name)
                {
                    if (mesh.Empty) return;
                    Mesh built = mesh.Build(name);
                    _owned.Add(built);
                    pieces.Add(new Piece { Mesh = built, Bone = bone, Material = material });
                }
                float f = k.Front, s = k.Side;

                // the balteus and the subligaculum, on the pelvis
                float rx = hips * k.HipOut + 0.045f, rz = (hips * k.HipOut + 0.045f) * k.HipDeep;
                var belt = new KitMesh();
                belt.Lathe(new[] { (k.BeltAt - k.BeltWide * 0.5f, rx * 1.02f, rz * 1.02f), (k.BeltAt - k.BeltWide * 0.4f, rx * 1.05f, rz * 1.05f), (k.BeltAt + k.BeltWide * 0.4f, rx * 1.03f, rz * 1.03f), (k.BeltAt + k.BeltWide * 0.5f, rx, rz) }, 28);
                Add(belt, Rig.Pelvis, bronze, "Balteus");
                var cloth = new KitMesh();
                // (a short wrapped skirt off the belt, its hem dagged, and the long tongue of cloth hanging before it)
                var rings = new List<(float, float, float)>();
                for (int j = 0; j <= 5; j++) { float t = j / 5f, w = Mathf.Lerp(1f, k.ClothFlare, t * t * 0.6f + t * 0.4f); rings.Add((k.BeltAt - k.BeltWide * 0.4f - t * k.ClothFall, rx * w, rz * w)); }
                cloth.Lathe(rings.ToArray(), 28, dag: 0.045f);
                cloth.Tongue(new Vector3(0f, k.BeltAt, rz * 1.04f * f), 0.11f, k.ClothFall * 1.45f, f * 0.06f, 0.012f);
                Add(cloth, Rig.Pelvis, murmillo ? red : blue, "Subligaculum");

                if (murmillo)
                {
                    // the helmet: bowl, broad brim, the visor's two halves with their round grilles, the fin crest and its plume
                    float h = head * k.Helm;
                    var bowl = new KitMesh();
                    var dome = new List<(float, float, float)>();
                    for (int j = 0; j <= 8; j++) { float a = j / 8f * Mathf.PI * 0.5f; dome.Add((-0.1f * head + Mathf.Sin(a) * h * 1.02f, Mathf.Cos(a) * h, Mathf.Cos(a) * h * 1.08f)); }
                    bowl.Lathe(dome.ToArray(), 32, capEnd: true);
                    bowl.Lathe(new[] { (-0.08f * head, h, h * 1.08f), (-0.2f * head, h * 1.25f, h * 1.34f), (-0.36f * head, head * k.Brim * 0.94f, head * k.Brim), (-0.4f * head, head * k.Brim * 0.97f, head * k.Brim * 1.03f), (-0.34f * head, head * k.Brim * 0.94f, head * k.Brim) }, 32);
                    // (the visor: down to the chin all round, and the neck's guard behind)
                    bowl.Lathe(new[] { (-0.1f * head, h * 0.98f, h * 1.06f), (-0.8f * head, h * 0.96f, h * 1.04f), (-1.38f * head, h * 0.86f, h * 0.98f), (-1.46f * head, h * 0.9f, h * 1.02f) }, 32);
                    Add(bowl, Rig.Head, bronze, "Galea");
                    var eyes = new KitMesh();
                    for (int side = -1; side <= 1; side += 2) eyes.Disc(new Vector3(side * 0.42f * h, -0.52f * head, f * h * 0.97f), new Vector3(side * 0.42f, 0f, f * 0.9f).normalized, head * 0.36f, 12, head * 0.07f);
                    Add(eyes, Rig.Head, grille, "Galea grilles");
                    var crest = new KitMesh();
                    var plumes = new KitMesh();
                    crest.Fin(head, h, k.Crest, f, plumes);
                    Add(crest, Rig.Head, bronze, "Galea crest");
                    Add(plumes, Rig.Head, plume, "Galea plume");

                    // the manica on the sword arm (the right): padded bands of leather, shoulder to wrist
                    float ua = R(2, 0.05f) * k.Sleeve, fa = R(3, 0.042f) * k.Sleeve;
                    var sleeve = new KitMesh();
                    sleeve.Bands(-0.03f, upper * 0.98f, ua * 1.12f, ua, 0.028f);
                    Add(sleeve, Rig.RUpperArm, leather, "Manica upper");
                    var cuff = new KitMesh();
                    cuff.Bands(0.01f, fore * 0.72f, fa * 1.05f, fa * 0.82f, 0.026f);
                    Add(cuff, Rig.RForearm, leather, "Manica fore");

                    // the lead leg (the left): a short bronze greave over a quilted wrap up the thigh
                    float sr = R(5, 0.055f) * k.Greave, tr = R(4, 0.08f);
                    var greave = new KitMesh();
                    greave.Lathe(new[] { (-0.05f, sr * 1.25f, sr * 1.3f), (0.02f, sr * 1.12f, sr * 1.18f), (shank * 0.3f, sr * 1.04f, sr * 1.1f), (shank * 0.62f, sr * 0.8f, sr * 0.86f), (shank * 0.66f, sr * 0.84f, sr * 0.9f) }, 20, from: -1.9f * f, to: 1.9f * f);
                    Add(greave, Rig.LShin, bronze, "Greave");
                    var pad = new KitMesh();
                    pad.Bands(thigh * 0.5f, thigh * 1.02f, tr * 1.08f, tr * 1.0f, 0.045f);
                    Add(pad, Rig.LThigh, linen, "Thigh wrap");
                    var wrap = new KitMesh();
                    wrap.Bands(-0.02f, shank * 0.7f, sr * 0.98f, sr * 0.72f, 0.045f);
                    Add(wrap, Rig.LShin, linen, "Shin wrap");
                }
                if (retiarius)
                {
                    // the manica on the net arm (the left) and the galerus standing up off that shoulder
                    float ua = R(2, 0.05f) * k.Sleeve, fa = R(3, 0.042f) * k.Sleeve;
                    var sleeve = new KitMesh();
                    sleeve.Bands(0.02f, upper * 0.98f, ua * 1.1f, ua, 0.028f);
                    Add(sleeve, Rig.LUpperArm, leather, "Manica upper");
                    var cuff = new KitMesh();
                    cuff.Bands(0.01f, fore * 0.72f, fa * 1.05f, fa * 0.82f, 0.026f);
                    Add(cuff, Rig.LForearm, leather, "Manica fore");
                    var guard = new KitMesh();
                    // (a plate bent round the shoulder's outside, flaring as it rises past the head's height)
                    guard.Lathe(new[] { (0.10f, ua * 1.2f, ua * 1.2f), (0.0f, ua * 1.3f, ua * 1.3f), (-0.07f, ua * 1.45f, ua * 1.45f), (-0.13f, ua * 1.7f, ua * 1.7f), (-0.15f, ua * 1.8f, ua * 1.8f) }, 14, from: Mathf.PI * 0.5f * s - 1.0f, to: Mathf.PI * 0.5f * s + 1.0f);
                    Add(guard, Rig.LUpperArm, bronze, "Galerus");
                }
                _men.Add((i, pieces));
                Pieces += pieces.Count;
            }
        }

        private static Vector3 U(D3 d) => new Vector3((float)d.X, (float)d.Y, -(float)d.Z);

        /// <summary>Queue the kit on the men as the viewer last posed them.</summary>
        public void Draw(BattleViewer viewer)
        {
            BodyRenderer bodies = viewer != null ? viewer.Bodies : null;
            if (bodies == null) return;
            foreach ((int man, List<Piece> pieces) in _men)
            {
                BoneFrame[] frames = bodies.FramesOf(man);
                if (frames == null || bodies.Culled(man)) continue;
                foreach (Piece p in pieces)
                {
                    BoneFrame b = frames[p.Bone];
                    var m = Matrix4x4.identity;
                    m.SetColumn(0, U(b.X)); m.SetColumn(1, U(b.Y)); m.SetColumn(2, U(b.Z));
                    Vector3 o = U(b.Origin);
                    m.SetColumn(3, new Vector4(o.x, o.y, o.z, 1f));
                    Graphics.DrawMesh(p.Mesh, m, p.Material, 0, null, 0, null, ShadowCastingMode.On, true);
                }
            }
        }

        public void Destroy()
        {
            foreach (Object o in _owned) if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            _owned.Clear(); _men.Clear();
        }
    }

    /// <summary>A kit piece's mesh in its bone's axes (x the bone's side, y along it, z its front), in metres.</summary>
    public sealed class KitMesh
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<int> _indices = new List<int>();
        public bool Empty => _indices.Count == 0;

        // (which way each point's face looks, roughly: its normal is turned to that side when the mesh is built)
        private readonly List<Vector3> _hints = new List<Vector3>();
        private Vector3 _hint;
        private bool _radial = true;
        private int Point(Vector3 p) { _points.Add(p); _hints.Add(_radial ? new Vector3(p.x, 0f, p.z) : _hint); return _points.Count - 1; }
        private void Quad(int a, int b, int c, int d) { _indices.Add(a); _indices.Add(b); _indices.Add(c); _indices.Add(a); _indices.Add(c); _indices.Add(d); }

        /// <summary>Rings (y, the half width along x, along z) joined round the bone, whole or from one angle to another (0: the front, z; a quarter turn: x).
        /// <paramref name="dag"/>: the last ring's hem cut in points that deep.</summary>
        public void Lathe((float y, float rx, float rz)[] rings, int around, float from = 0f, float to = Mathf.PI * 2f, bool capEnd = false, float dag = 0f)
        {
            int first = _points.Count;
            for (int j = 0; j < rings.Length; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = Mathf.Lerp(from, to, i / (float)around);
                    float y = rings[j].y - (dag > 0f && j == rings.Length - 1 && (i & 1) == 1 ? dag : 0f);
                    Point(new Vector3(Mathf.Sin(a) * rings[j].rx, y, Mathf.Cos(a) * rings[j].rz));
                }
            for (int j = 0; j + 1 < rings.Length; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = first + j * (around + 1) + i;
                    Quad(a, a + 1, a + around + 2, a + around + 1);
                }
            if (!capEnd) return;
            int centre = Point(new Vector3(0f, rings[rings.Length - 1].y, 0f)), last = first + (rings.Length - 1) * (around + 1);
            for (int i = 0; i < around; i++) { _indices.Add(last + i); _indices.Add(last + i + 1); _indices.Add(centre); }
        }

        /// <summary>Padded bands round the bone from one height to another, the radius running from one to another: each band swells and is drawn in at its seams.</summary>
        public void Bands(float from, float to, float radiusFrom, float radiusTo, float band)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(to - from) / band));
            var rings = new List<(float, float, float)>();
            for (int j = 0; j <= count * 3; j++)
            {
                float t = j / (float)(count * 3), r = Mathf.Lerp(radiusFrom, radiusTo, t) * (j % 3 == 0 ? 0.94f : 1.04f);
                rings.Add((Mathf.Lerp(from, to, t), r, r));
            }
            Lathe(rings.ToArray(), 16);
        }

        /// <summary>A round boss facing <paramref name="normal"/>: a low dome.</summary>
        public void Disc(Vector3 centre, Vector3 normal, float radius, int around, float proud)
        {
            _radial = false; _hint = normal;
            Vector3 side = Vector3.Cross(Vector3.up, normal).normalized, up = Vector3.Cross(normal, side);
            int middle = Point(centre + normal * proud), first = _points.Count;
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2f, r = radius * ring * 0.5f;
                    Point(centre + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r + normal * proud * (ring == 1 ? 0.75f : 0f));
                }
            for (int i = 0; i < around; i++)
            {
                _indices.Add(middle); _indices.Add(first + i); _indices.Add(first + i + 1);
                Quad(first + i, first + around + 1 + i, first + around + 2 + i, first + i + 1);
            }
            _radial = true;
        }

        /// <summary>A tongue of cloth hung from a point: so wide, so long, swung so far forward at its foot, so thick.</summary>
        public void Tongue(Vector3 top, float wide, float fall, float swing, float thick)
        {
            const int rows = 5;
            _radial = false; _hint = new Vector3(0f, 0f, Mathf.Sign(top.z));
            int first = _points.Count;
            for (int layer = 0; layer < 2; layer++)
                for (int j = 0; j <= rows; j++)
                {
                    float t = j / (float)rows, half = wide * 0.5f * (1f - t * t * 0.75f);
                    float z = top.z + swing * t * t + (layer == 0 ? 0f : Mathf.Sign(top.z) * thick);
                    Point(new Vector3(-half, top.y - fall * t, z));
                    Point(new Vector3(half, top.y - fall * t, z));
                }
            for (int layer = 0; layer < 2; layer++)
                for (int j = 0; j < rows; j++)
                {
                    int a = first + layer * (rows + 1) * 2 + j * 2;
                    Quad(a, a + 1, a + 3, a + 2);
                }
            _radial = true;
        }

        /// <summary>The murmillo's crest: a tall fin along the crown from the nape over to the brow, leaning forward, a plume along its edge (into <paramref name="plume"/>).</summary>
        public void Fin(float head, float helm, float tall, float front, KitMesh plume)
        {
            const int n = 18;
            float thick = head * 0.07f;
            var foot = new Vector3[n + 1]; var top = new Vector3[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, a = Mathf.Lerp(-1.25f, 0.95f, t);
                // (the foot on the bowl; the fin's height swelling toward the front, where it curls over the brow)
                var on = new Vector3(0f, -0.1f * head + Mathf.Cos(a) * helm * 1.02f, Mathf.Sin(a) * helm * 1.08f * front);
                float rise = head * tall * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)) * (0.45f + 0.55f * t);
                Vector3 outward = new Vector3(0f, Mathf.Cos(a + 0.35f), Mathf.Sin(a + 0.35f) * front);
                foot[i] = on - outward * head * 0.03f;
                top[i] = on + outward * (rise + head * 0.04f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                _radial = false; _hint = Vector3.right * side;
                int first = _points.Count;
                for (int i = 0; i <= n; i++) { Point(foot[i] + Vector3.right * side * thick); Point(top[i] + Vector3.right * side * thick * 0.6f); }
                for (int i = 0; i < n; i++) { int a = first + i * 2; Quad(a, a + 1, a + 3, a + 2); }
            }
            _hint = Vector3.up;
            int edge = _points.Count;
            for (int i = 0; i <= n; i++) { Point(top[i] - Vector3.right * thick * 0.6f); Point(top[i] + Vector3.right * thick * 0.6f); }
            for (int i = 0; i < n; i++) { int a = edge + i * 2; Quad(a, a + 1, a + 3, a + 2); }
            // the plume: a soft ridge standing off the fin's edge, thickest at its height
            for (int i = 0; i < n; i++)
            {
                float t0 = i / (float)n, t1 = (i + 1) / (float)n;
                Vector3 out0 = (top[i] - foot[i]).normalized, out1 = (top[i + 1] - foot[i + 1]).normalized;
                float w0 = head * (0.05f + 0.06f * Mathf.Sin(Mathf.PI * t0)), w1 = head * (0.05f + 0.06f * Mathf.Sin(Mathf.PI * t1));
                float h0 = head * (0.08f + 0.16f * Mathf.Sin(Mathf.PI * t0)), h1 = head * (0.08f + 0.16f * Mathf.Sin(Mathf.PI * t1));
                plume._radial = false; plume._hint = Vector3.up;
                int a = plume._points.Count;
                plume.Point(top[i] - Vector3.right * w0); plume.Point(top[i] + out0 * h0); plume.Point(top[i] + Vector3.right * w0);
                plume.Point(top[i + 1] - Vector3.right * w1); plume.Point(top[i + 1] + out1 * h1); plume.Point(top[i + 1] + Vector3.right * w1);
                plume.Quad(a, a + 1, a + 4, a + 3); plume.Quad(a + 1, a + 2, a + 5, a + 4);
            }
            _radial = true; plume._radial = true;
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(_points);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < normals.Length; i++) if (Vector3.Dot(normals[i], _hints[i]) < 0f) normals[i] = -normals[i];
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
