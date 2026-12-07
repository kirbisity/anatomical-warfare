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
        /// <summary>The bare skin's muscle relief (slice V3d, SkinRelief): how many times the normals' departure from the smoothed surface is added (0: off), the smoothing's
        /// passes, and the shade (r the furrows' darkening, g their occlusion, b the bellies' lift). Read when a man's mesh is first drawn.</summary>
        public float Relief = 3.2f;
        public int ReliefPasses = 12;
        public Color ReliefShade = new Color(0.6f, 0.6f, 0.15f, 0f);
        /// <summary>How far under the neck's top the relief fades in (m): the collar's ring of vertices against the head's own neck read as a dark smudge under the jaw.</summary>
        public float ReliefNeck = 0.09f;
        /// <summary>The skin's feel (slice V3f, _HacsSkinFeel): r its smoothness scaled, g the sweat's lobe scaled, b the face's share of the tan, a the skin's grain (0: all off).</summary>
        public Color SkinFeel = new Color(0.62f, 0.55f, 0.5f, 1f);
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
        /// <summary>The head bone's front against the other bones' (the rig's head looks down its own -z).</summary>
        public float HeadFront = -1f;
        /// <summary>The cloth wrapped under the skirt (the page's loincloth is shorts under a short skirt: loftbody.js; the viewer's lofted dress draws it now, LC1, so 0 here: off): how far down each thigh it reaches (of the thigh) and how
        /// far it stands off the leg; and the murmillo's shoulder strap: its width (m), the shoulder it hangs from (1 or -1), its height over the chest bone and its rise (of the trunk),
        /// its half width and depth (of the shoulders' half span and the trunk's radius).</summary>
        public float Briefs = 0f, BriefsOut = 1.12f;
        public float Strap = 0.05f, StrapSide = -1f, StrapAt = -0.12f, StrapRise = 0.36f, StrapWide = 0.8f, StrapDeep = 1.08f;
        /// <summary>The scutum's face (KitPaint.Scutum; the page's arenaview.js paintShield): the field's red, the gilt, the wood under worn paint, the sand's dust on its foot; how worn,
        /// how dusty, how smooth the paint and the gilt, the gilt's relief; the shield's own measures (the page's SHIELDS.scutum: its arc's width, height and curve, m) and the boss.</summary>
        public Color ShieldField = new Color(0.46f, 0.07f, 0.06f), ShieldGilt = new Color(0.86f, 0.68f, 0.30f), ShieldWood = new Color(0.50f, 0.36f, 0.22f), ShieldDustColour = new Color(0.66f, 0.56f, 0.42f);
        public float ShieldWear = 0.7f, ShieldDust = 0.5f, ShieldSmooth = 0.32f, GiltSmooth = 0.78f, GiltRelief = 2.5f;
        public float ScutumWide = 0.62f, ScutumTall = 0.95f, ScutumCurve = 0.5f, Boss = 0.082f;
        /// <summary>The bronze's repousse (KitPaint.Repousse): the dirt in its hollows and how much, the relief's depth, the tiles round a piece and a tile's height (m).</summary>
        public Color Patina = new Color(0.30f, 0.22f, 0.12f);
        public float PatinaShare = 0.75f, Emboss = 3f, EmbossAround = 9f, EmbossTall = 0.085f;
        /// <summary>The arena's sun on the men's skin: the skin's colour times this (alpha: how much of it).</summary>
        public Color Tan = new Color(0.78f, 0.56f, 0.42f, 1f);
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
        // (the scutum's painted face and gilt boss, laid over the viewer's own shield where the frame holds it)
        private Mesh _face, _boss;
        private Material _faceMaterial, _gilt;
        private int _scutum;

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
            void Work(Material m, (Texture2D colour, Texture2D metal, Texture2D normal) maps, Vector2 scale)
            {
                _owned.Add(maps.colour); _owned.Add(maps.metal); _owned.Add(maps.normal);
                m.SetTexture("_BaseMap", maps.colour); m.SetTexture("_MetallicGlossMap", maps.metal); m.SetTexture("_BumpMap", maps.normal);
                m.SetTextureScale("_BaseMap", scale);
                m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_NORMALMAP");
            }
            Material bronze = Make(k.Bronze, 1f, k.BronzeSmooth), steel = Make(k.Steel, 1f, k.SteelSmooth), leather = Make(k.Leather, 0f, k.LeatherSmooth), linen = Make(k.Linen, 0f, k.ClothSmooth);
            Material red = Make(k.Red, 0f, k.ClothSmooth), blue = Make(k.Blue, 0f, k.ClothSmooth), plume = Make(k.Plume, 0f, 0.1f), grille = Make(k.Grille, 1f, 0.45f);

            Work(bronze, KitPaint.Repousse(k), new Vector2(k.EmbossAround, 1f / k.EmbossTall));
            grille.SetColor("_BaseColor", Color.white); grille.SetFloat("_Smoothness", 1f);
            Work(grille, KitPaint.Grille(k), Vector2.one);
            for (int s = 0; s < source.Shields.Count; s++) if (source.Shields[s].Kind == "scutum") _scutum = s + 1;
            if (_scutum > 0)
            {
                _faceMaterial = Make(Color.white, 0f, 1f);
                Work(_faceMaterial, KitPaint.Scutum(k, k.ScutumWide, k.ScutumTall), Vector2.one);
                _gilt = Make(k.ShieldGilt, 1f, k.GiltSmooth);
                _face = ScutumFace(k.ScutumWide, k.ScutumTall, k.ScutumCurve, 0.003f);
                _boss = ScutumBoss(k.Boss);
                _owned.Add(_face); _owned.Add(_boss);
            }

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
                // (the wrapped cloth under the skirt, round the top of each thigh: the hip is covered however the leg swings)
                if (k.Briefs > 0f)
                    foreach (int leg in new[] { Rig.LThigh, Rig.RThigh })
                    {
                        float tr0 = R(4, 0.08f) * k.BriefsOut;
                        var briefs = new KitMesh();
                        briefs.Lathe(new[] { (-0.07f, tr0 * 1.12f, tr0 * 1.2f), (0f, tr0 * 1.1f, tr0 * 1.16f), (thigh * k.Briefs * 0.6f, tr0 * 1.04f, tr0 * 1.06f), (thigh * k.Briefs, tr0 * 0.98f, tr0) }, 20);
                        Add(briefs, leg, murmillo ? red : blue, "Subligaculum wrap");
                    }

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
                    for (int side = -1; side <= 1; side += 2) eyes.Disc(new Vector3(side * 0.44f * h, -0.5f * head, f * k.HeadFront * h * 0.99f), new Vector3(side * 0.42f, 0f, f * k.HeadFront * 0.9f).normalized, head * 0.42f, 16, head * 0.1f);
                    Add(eyes, Rig.Head, grille, "Galea grilles");
                    var crest = new KitMesh();
                    var plumes = new KitMesh();
                    crest.Fin(head, h, k.Crest, f * k.HeadFront, plumes);
                    Add(crest, Rig.Head, bronze, "Galea crest");
                    Add(plumes, Rig.Head, plume, "Galea plume");

                    // the strap over the shoulder and across the chest (reference 1)
                    if (k.Strap > 0f)
                    {
                        float trunk = (float)body.Lengths[BodyRecord.Trunk], span = (float)body.Lengths[BodyRecord.ShoulderSpan] * 0.5f;
                        var strap = new KitMesh();
                        strap.Sash(trunk * k.StrapAt, trunk * k.StrapRise * k.StrapSide * s, span * k.StrapWide, R(1, 0.13f) * k.StrapDeep, k.Strap);
                        Add(strap, Rig.Chest, leather, "Shoulder strap");
                    }

                    // the manica on the sword arm (the right): bronze lames lapping one over the next, shoulder to wrist (V3c; the page's are hoops of metal)
                    float ua = R(2, 0.05f) * k.Sleeve, fa = R(3, 0.042f) * k.Sleeve;
                    var sleeve = new KitMesh();
                    sleeve.Lames(-0.03f, upper * 0.98f, ua * 1.12f, ua, 0.04f);
                    Add(sleeve, Rig.RUpperArm, bronze, "Manica upper");
                    var cuff = new KitMesh();
                    cuff.Lames(0.01f, fore * 0.84f, fa * 1.2f, fa * 0.98f, 0.036f);
                    Add(cuff, Rig.RForearm, bronze, "Manica fore");

                    // the lead leg (the left): a short bronze greave over a quilted wrap up the thigh
                    float sr = R(5, 0.055f) * k.Greave, tr = R(4, 0.08f);
                    var greave = new KitMesh();
                    greave.Lathe(new[] { (-0.05f, sr * 1.25f, sr * 1.3f), (0.02f, sr * 1.12f, sr * 1.18f), (shank * 0.3f, sr * 1.04f, sr * 1.1f), (shank * 0.62f, sr * 0.8f, sr * 0.86f), (shank * 0.66f, sr * 0.84f, sr * 0.9f) }, 20, from: -1.9f * f, to: 1.9f * f);
                    Add(greave, Rig.LShin, bronze, "Greave");
                    var wrap = new KitMesh();
                    wrap.Bands(-0.02f, shank * 0.7f, sr * 0.98f, sr * 0.72f, 0.045f);
                    Add(wrap, Rig.LShin, linen, "Shin wrap");
                }
                if (retiarius)
                {
                    // the manica on the net arm (the left) and the galerus standing up off that shoulder
                    float ua = R(2, 0.05f) * k.Sleeve, fa = R(3, 0.042f) * k.Sleeve;
                    var sleeve = new KitMesh();
                    sleeve.Lames(0.02f, upper * 0.98f, ua * 1.1f, ua, 0.04f);
                    Add(sleeve, Rig.LUpperArm, bronze, "Manica upper");
                    var cuff = new KitMesh();
                    cuff.Lames(0.01f, fore * 0.84f, fa * 1.2f, fa * 0.98f, 0.036f);
                    Add(cuff, Rig.LForearm, bronze, "Manica fore");
                    var guard = new KitMesh();
                    // (a plate bent round the shoulder's outside, flaring as it rises past the head's height)
                    guard.Lathe(new[] { (0.10f, ua * 1.2f, ua * 1.2f), (0.0f, ua * 1.3f, ua * 1.3f), (-0.07f, ua * 1.45f, ua * 1.45f), (-0.13f, ua * 1.7f, ua * 1.7f), (-0.15f, ua * 1.8f, ua * 1.8f) }, 14, from: Mathf.PI * 0.5f * s - 1.0f, to: Mathf.PI * 0.5f * s + 1.0f);
                    Add(guard, Rig.LUpperArm, bronze, "Galerus");
                }
                _men.Add((i, pieces));
                Pieces += pieces.Count;
            }
        }

        // the scutum's face in the shield's own axes (the page's mesh, mirrored in z: WeaponPlacement): a strip of the cylinder, a hair proud of the board
        private static Mesh ScutumFace(float wide, float tall, float curve, float proud)
        {
            const int across = 20;
            var points = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var indices = new List<int>();
            float half = wide * 0.5f / curve;
            for (int j = 0; j <= 1; j++)
                for (int i = 0; i <= across; i++)
                {
                    float t = i / (float)across, a = Mathf.Lerp(-half, half, t);
                    points.Add(new Vector3(Mathf.Sin(a) * (curve + proud), (j - 0.5f) * tall, curve - Mathf.Cos(a) * (curve + proud)));
                    normals.Add(new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)));
                    uvs.Add(new Vector2(t, j));
                }
            for (int i = 0; i < across; i++) { int a = i, b = i + 1, c = i + across + 2, d = i + across + 1; indices.AddRange(new[] { a, b, c, a, c, d }); }
            var mesh = new Mesh { name = "Scutum face", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(indices, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            return mesh;
        }

        // the gilt boss over the page's own: its plate, and the dome
        private static Mesh ScutumBoss(float r)
        {
            const int around = 28;
            var profile = new List<(float r, float z)> { (r * 1.5f, 0.004f), (r * 1.5f, 0.011f), (r * 1.38f, 0.014f), (r * 1.08f, 0.014f), (r * 1.02f, 0.02f) };
            for (int j = 0; j <= 7; j++) { float a = j / 7f * Mathf.PI * 0.5f; profile.Add((r * Mathf.Cos(a), 0.02f + r * 0.9f * Mathf.Sin(a))); }
            var points = new List<Vector3>(); var uvs = new List<Vector2>(); var indices = new List<int>();
            for (int j = 0; j < profile.Count; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2f;
                    points.Add(new Vector3(Mathf.Cos(a) * profile[j].r, Mathf.Sin(a) * profile[j].r, -profile[j].z));
                    uvs.Add(new Vector2(i / (float)around, j / (float)profile.Count));
                }
            for (int j = 0; j + 1 < profile.Count; j++)
                for (int i = 0; i < around; i++) { int a = j * (around + 1) + i, b = a + 1, c = a + around + 2, d = a + around + 1; indices.AddRange(new[] { a, b, c, a, c, d }); }
            var mesh = new Mesh { name = "Scutum boss", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points); mesh.SetUVs(0, uvs); mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < normals.Length; i++) if (Vector3.Dot(normals[i], new Vector3(points[i].x, points[i].y, -r * 0.4f)) < 0f) normals[i] = -normals[i];
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Vector3 U(D3 d) => new Vector3((float)d.X, (float)d.Y, -(float)d.Z);

        /// <summary>Queue the kit on the men as the viewer last posed them.</summary>
        public void Draw(BattleViewer viewer)
        {
            BodyRenderer bodies = viewer != null ? viewer.Bodies : null;
            if (bodies == null) return;
            FrameBuffer f = viewer.Drawn;
            if (_face != null && f != null)
                for (int i = 0; i < f.ShieldKind.Length; i++)
                {
                    if (f.ShieldKind[i] != _scutum || !FrameFlags.HasShield(f.Flags[i]) || bodies.Culled(i)) continue;
                    var centre = new Vector3(f.ShieldCentre[i * 3], f.ShieldCentre[i * 3 + 1], f.ShieldCentre[i * 3 + 2]);
                    if (!WeaponPlacement.Shield(f.ShieldFacing, i * 3, centre, out Matrix4x4 held)) continue;
                    Graphics.DrawMesh(_face, held, _faceMaterial, 0, null, 0, null, ShadowCastingMode.Off, true);
                    Graphics.DrawMesh(_boss, held, _gilt, 0, null, 0, null, ShadowCastingMode.Off, true);
                }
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
        // (each point's place in the worked bronze's tile: round the bone and up it, or as its maker says; a flat piece by its own plane)
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private Vector2? _uv;
        private const float Planar = 1.3f;
        private int Point(Vector3 p)
        {
            _points.Add(p); _hints.Add(_radial ? new Vector3(p.x, 0f, p.z) : _hint);
            _uvs.Add(_uv ?? (_radial ? new Vector2(Mathf.Atan2(p.x, p.z) / (Mathf.PI * 2f), p.y) : Mathf.Abs(_hint.x) > 0.7f ? new Vector2(p.z * Planar, p.y) : new Vector2(p.x * Planar, p.y)));
            return _points.Count - 1;
        }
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
                    _uv = new Vector2(a / (Mathf.PI * 2f), y);
                    Point(new Vector3(Mathf.Sin(a) * rings[j].rx, y, Mathf.Cos(a) * rings[j].rz));
                }
            _uv = null;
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

        /// <summary>
        /// (V3c) Lames round the bone, as a manica's (armourkinds.js: "laminated defences, iron hoops lapping one over the next"): each a hoop of its own,
        /// tucked under the one before at its near edge and flaring over the next at its far edge, which is rolled. The plain padded bands read as a tube.
        /// </summary>
        public void Lames(float from, float to, float radiusFrom, float radiusTo, float band)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(to - from) / band));
            float each = (to - from) / count;
            for (int j = 0; j < count; j++)
            {
                float t0 = j / (float)count, t1 = (j + 1) / (float)count;
                float y0 = Mathf.Lerp(from, to, t0), y1 = Mathf.Lerp(from, to, t1) + (j < count - 1 ? each * 0.24f : 0f), tall = y1 - y0;
                float r0 = Mathf.Lerp(radiusFrom, radiusTo, t0) * 0.99f, r1 = Mathf.Lerp(radiusFrom, radiusTo, t1) * 1.085f;
                Lathe(new[]
                {
                    (y0, r0, r0), (y0 + tall * 0.3f, Mathf.Lerp(r0, r1, 0.42f), Mathf.Lerp(r0, r1, 0.42f)), (y0 + tall * 0.78f, r1, r1),
                    (y0 + tall * 0.92f, r1 * 1.03f, r1 * 1.03f), (y1, r1 * 1.015f, r1 * 1.015f), (y1, r1 * 0.95f, r1 * 0.95f),
                }, 20);
            }
        }

        /// <summary>A strap round the trunk, slanted: so high at its middle, rising so much toward one side (x), its half width and depth, so wide.</summary>
        public void Sash(float at, float rise, float rx, float rz, float wide)
        {
            const int around = 28;
            int first = _points.Count;
            for (int i = 0; i <= around; i++)
            {
                float a = i / (float)around * Mathf.PI * 2f, y = at + rise * Mathf.Sin(a);
                // (drawn in toward the neck where it climbs the shoulder)
                float narrow = 1f - 0.28f * Mathf.Max(0f, Mathf.Sin(a) * Mathf.Sign(rise));
                for (int edge = 0; edge < 2; edge++)
                {
                    _uv = new Vector2(i / (float)around * 3f, edge * 0.5f);
                    Point(new Vector3(Mathf.Sin(a) * rx * narrow, y + (edge - 0.5f) * wide, Mathf.Cos(a) * rz));
                }
            }
            _uv = null;
            for (int i = 0; i < around; i++) { int a = first + i * 2; Quad(a, a + 1, a + 3, a + 2); }
        }

        /// <summary>A round boss facing <paramref name="normal"/>: a low dome.</summary>
        public void Disc(Vector3 centre, Vector3 normal, float radius, int around, float proud)
        {
            _radial = false; _hint = normal;
            Vector3 side = Vector3.Cross(Vector3.up, normal).normalized, up = Vector3.Cross(normal, side);
            _uv = new Vector2(0.5f, 0.5f);
            int middle = Point(centre + normal * proud), first = _points.Count;
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2f, r = radius * ring * 0.5f;
                    _uv = new Vector2(0.5f + Mathf.Cos(a) * ring * 0.25f, 0.5f + Mathf.Sin(a) * ring * 0.25f);
                    Point(centre + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r + normal * proud * (ring == 1 ? 0.75f : 0f));
                }
            _uv = null;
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
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(_indices, 0);
            mesh.RecalculateNormals();
            Vector3[] normals = mesh.normals;
            for (int i = 0; i < normals.Length; i++) if (Vector3.Dot(normals[i], _hints[i]) < 0f) normals[i] = -normals[i];
            mesh.normals = normals;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
