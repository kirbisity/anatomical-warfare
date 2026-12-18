using System;
using System.Collections.Generic;
using UnityEngine;
using Hacs.Viewer.Env;

namespace Hacs.Viewer.Showcase.Camps
{
    /// <summary>
    /// Sekigahara's camps in the showcase look (slice P1): the two curtains (maku) on their poles and ropes, the banners (nobori), the bamboo palisade along both flanks, laid out as the page lays them out
    /// (<see cref="CampsLayout"/>, golden-checked) and drawn Unity's way: the curtains and the banners are Unity <see cref="Cloth"/> blowing in the place's wind (the page's wind for the sengoku, with its
    /// gusts: <see cref="CampWind"/>), pinned where the page ties them (a curtain along its rope; a banner along its crossbar and at its loops on the pole); the poles, ropes, canes, rails and lashings are
    /// merged static meshes. URP Lit materials (cloth: low-gloss hemp; bamboo; cord), all casting and receiving shadows. All built once, in <see cref="Stand"/>.
    /// </summary>
    public static class SengokuCamps
    {
        public const string LitShader = "Universal Render Pipeline/Lit";
        /// <summary>Hemp's weight per square metre, kg (a stout cloth: a maku was several widths of heavy hemp), for turning the wind's speed into the cloth's acceleration.</summary>
        public const float ClothWeight = 0.6f;

        /// <summary>
        /// Stand the camps of a floor <paramref name="halfX"/> by <paramref name="halfZ"/> (the sengoku place's own is 11 by 7 m) under <paramref name="parent"/>, in the JS world's frame mirrored to Unity's
        /// (so the parent is the place's origin). <paramref name="findShader"/> finds a shader by name (the showcase's lookup; null: Shader.Find). <paramref name="windGain"/> scales the wind's speed (1: the page's).
        /// Returns the root, which holds a <see cref="CampWind"/>; the textures, meshes and materials are made here and live as long as the root (destroy it with <see cref="Destroy"/>).
        /// </summary>
        public static GameObject Stand(Transform parent, double halfX = 11, double halfZ = 7, Func<string, Shader> findShader = null, float windGain = 1f)
        {
            Shader lit = (findShader ?? Shader.Find)(LitShader);
            if (lit == null) throw new InvalidOperationException("the camps need the " + LitShader + " shader (the Showcase's render pipeline)");
            CampsLayout layout = CampsLayout.Of(halfX, halfZ);
            var root = new GameObject("Sekigahara camps");
            root.transform.SetParent(parent, false);
            var owned = root.AddComponent<CampsOwned>();

            Material Lit(string name, Texture texture, Color colour, float smoothness, bool twoSided, Texture normal = null, Texture occlusion = null, float bump = 1f)
            {
                var m = new Material(lit) { name = name, hideFlags = HideFlags.HideAndDontSave };
                m.SetTexture("_BaseMap", texture);
                m.SetColor("_BaseColor", colour);
                m.SetFloat("_Smoothness", smoothness);
                m.SetFloat("_Metallic", 0f);
                if (twoSided) m.SetFloat("_Cull", 0f);
                if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
                if (occlusion != null) { m.SetTexture("_OcclusionMap", occlusion); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP"); }
                owned.Add(m);
                return m;
            }
            Texture2D bamboo = Own(owned, CampsTextures.Bamboo().ToTexture("Camps bamboo"));
            Texture2D[] curtainArt = { Own(owned, CampsTextures.Curtain(0xb3161b).ToTexture("Camps curtain west")), Own(owned, CampsTextures.Curtain(0x1f3f8a).ToTexture("Camps curtain east")) };
            Texture2D[] bannerArt = { Own(owned, CampsTextures.Banner(0xb3161b).ToTexture("Camps banner west")), Own(owned, CampsTextures.Banner(0x1f3f8a).ToTexture("Camps banner east")) };

            // the maps of the physically based materials, shared by every material of a kind
            CampsTextures.BambooRelief(out float[] bambooH, out float[] bambooAo);
            Texture2D bambooNormal = Own(owned, CampsTextures.NormalMap("Camps bamboo normal", bambooH, 128, 512, 1.5f));
            Texture2D bambooOcc = Own(owned, CampsTextures.OcclusionMap("Camps bamboo occlusion", bambooAo, 128, 512));
            CampsTextures.RopeRelief(out float[] ropeH, out float[] ropeAo);
            Texture2D ropeNormal = Own(owned, CampsTextures.NormalMap("Camps rope normal", ropeH, 64, 64, 2f));
            Texture2D ropeOcc = Own(owned, CampsTextures.OcclusionMap("Camps rope occlusion", ropeAo, 64, 64));
            CampsTextures.Weave(1024, 256, new[] { 51, 102, 154, 205 }, 56, 41, out float[] cH, out float[] cAo);
            Texture2D curtainNormal = Own(owned, CampsTextures.NormalMap("Camps curtain normal", cH, 1024, 256, 1.2f));
            Texture2D curtainOcc = Own(owned, CampsTextures.OcclusionMap("Camps curtain occlusion", cAo, 1024, 256));
            CampsTextures.Weave(64, 256, new int[0], 66, 43, out float[] nH, out float[] nAo);
            Texture2D bannerNormal = Own(owned, CampsTextures.NormalMap("Camps banner normal", nH, 64, 256, 1.2f));
            Texture2D bannerOcc = Own(owned, CampsTextures.OcclusionMap("Camps banner occlusion", nAo, 64, 256));

            // ---- the bamboo, rope and cord: parts of one tint are one mesh and one material
            var groups = new Dictionary<int, MeshBuilder>();
            var tints = new Dictionary<int, Color>();
            var roles = new Dictionary<int, int>(); // 0 bamboo, 1 rope, 2 cord
            MeshBuilder Group(double r, double g, double b, int role)
            {
                int key = role * 1000000 + (int)Math.Round(r * 32) * 10000 + (int)Math.Round(g * 32) * 100 + (int)Math.Round(b * 32);
                if (!groups.TryGetValue(key, out MeshBuilder builder))
                {
                    groups[key] = builder = new MeshBuilder();
                    tints[key] = new Color((float)Math.Min(1, Math.Round(r * 32) / 32), (float)Math.Min(1, Math.Round(g * 32) / 32), (float)Math.Min(1, Math.Round(b * 32) / 32));
                    roles[key] = role;
                }
                return builder;
            }
            foreach (CampRod rod in layout.Rods)
            {
                int role = Math.Abs(rod.R - CampsLayout.RopeTint[0]) < 1e-9 && Math.Abs(rod.G - CampsLayout.RopeTint[1]) < 1e-9 ? 1 : 0;
                Group(rod.R, rod.G, rod.B, role).Rod(rod.Ax, rod.Ay, rod.Az, rod.Bx, rod.By, rod.Bz, rod.RadiusBottom, rod.RadiusTop, rod.Sides);
            }
            int loopCount = 0;
            Color[] sideColour = { new Color32(0xb3, 0x16, 0x1b, 255), new Color32(0x1f, 0x3f, 0x8a, 255) };
            var loops = new MeshBuilder[2] { new MeshBuilder(), new MeshBuilder() };
            foreach (CampBox box in layout.Boxes)
            {
                if (box.Nobori < 0) { Group(box.R, box.G, box.B, 2).Box(box.Sx, box.Sy, box.Sz, box.Cx, box.Cy, box.Cz, box.Axes); continue; }
                // a banner's loop: in the banner's own frame, put where the banner stands, of the banner's cloth
                CampNobori n = layout.Noboris[box.Nobori];
                CampsLayout.Move(n.Turn, n.X, n.Z, box.Cx, box.Cy, box.Cz, out double cx, out double cy, out double cz);
                double c = Math.Cos(n.Turn), s = Math.Sin(n.Turn);
                // (the banner's frame turned about y: the box's identity axes become the turn's)
                var axes = new[] { c, 0, -s, 0, 1, 0, s, 0, c };
                loops[n.Side > 0 ? 1 : 0].Box(box.Sx, box.Sy, box.Sz, cx, cy, cz, axes);
                loopCount++;
            }
            foreach (var pair in groups)
            {
                int role = roles[pair.Key];
                Material m = Lit(role == 1 ? "Camps rope" : role == 2 ? "Camps cord" : "Camps bamboo", bamboo, tints[pair.Key], role == 1 ? 0.08f : 0.38f, false, role == 1 ? ropeNormal : bambooNormal, role == 1 ? ropeOcc : bambooOcc, role == 1 ? 1.2f : 0.8f);
                Part(root.transform, owned, role == 1 ? "Rope" : role == 2 ? "Cord" : "Bamboo", pair.Value.ToMesh("Camps " + pair.Key), m, true);
            }
            for (int side = 0; side < 2; side++)
                Part(root.transform, owned, "Banner loops", loops[side].ToMesh("Camps loops"), Lit("Camps loops", bannerArt[side], Color.white, 0.12f, false, bannerNormal, bannerOcc), true);

            // ---- the cloth: curtains and banners (Unity Cloth on a skinned mesh with no bones)
            var wind = root.AddComponent<CampWind>();
            wind.WindGain = windGain;
            foreach (CampCurtain curtain in layout.Curtains)
            {
                int side = curtain.Side > 0 ? 1 : 0;
                var b = new MeshBuilder();
                CampGrid g = curtain.Grid;
                double cos = Math.Cos(curtain.Turn), sin = Math.Sin(curtain.Turn);
                b.Grid(g.Columns, g.Rows, (i, j) =>
                {
                    int k = (j * (g.Columns + 1) + i) * 3;
                    double x = g.Positions[k], y = g.Positions[k + 1], z = g.Positions[k + 2];
                    return new Vector3((float)(curtain.X + x * cos + z * sin), (float)y, (float)(-x * sin + z * cos));
                }, i => (float)i / g.Columns);
                // pinned along its rope: the top row. Its lower rows may hang free.
                // Not a perfect line: the top row is held exactly at the poles and may give a little between them, seeded and uneven, so the cloth sags as hemp on a rope does.
                var pinned = new List<int>();
                var slack = new Dictionary<int, float>();
                var sag = new CampsLayout.Random(59 + (uint)side);
                double[] amplitude = new double[layout.PoleGaps];
                for (int k = 0; k < amplitude.Length; k++) amplitude[k] = 0.02 + 0.05 * sag.Next();
                for (int i = 0; i <= g.Columns; i++)
                {
                    int vertex = g.Rows * (g.Columns + 1) + i;
                    double t = (double)i / g.Columns * layout.PoleGaps;
                    int gap = Math.Min(layout.PoleGaps - 1, (int)t);
                    double s = Math.Sin(Math.PI * (t - gap));
                    if (s < 0.05) pinned.Add(vertex); else slack[vertex] = (float)(amplitude[gap] * s);
                }
                MakeCloth(root.transform, owned, wind, "Curtain " + (side == 1 ? "east" : "west"), b.ToMesh("Camps curtain", true), Lit("Camps curtain", curtainArt[side], Color.white, 0.22f, true, curtainNormal, curtainOcc), pinned, new Vector3((float)curtain.X, 1.3f, 0), 0.5f, slack);
            }
            for (int side = 0; side < 2; side++)
            {
                var b = new MeshBuilder();
                var pinned = new List<int>();
                var ranges = new List<(int First, int Count, CampNobori N)>();
                foreach (CampNobori n in layout.Noboris)
                {
                    if ((n.Side > 0 ? 1 : 0) != side) continue;
                    CampGrid g = n.Grid;
                    int first = b.VertexCount;
                    b.Grid(g.Columns, g.Rows, (i, j) =>
                    {
                        int k = (j * (g.Columns + 1) + i) * 3;
                        CampsLayout.Move(n.Turn, n.X, n.Z, g.Positions[k], g.Positions[k + 1], g.Positions[k + 2], out double x, out double y, out double z);
                        return new Vector3((float)x, (float)y, (float)z);
                    }, i => 1f - (float)i / g.Columns);
                    // laced to the crossbar along its top row, and to the pole where its loops are (the loops hang 0.12 m below the top and every length / 7 after)
                    for (int i = 0; i <= g.Columns; i++) pinned.Add(first + g.Rows * (g.Columns + 1) + i);
                    for (int k = 0; k < 7; k++)
                    {
                        double down = 0.12 + k * (CampsLayout.NoboriLength / 7);
                        int row = g.Rows - (int)Math.Round(down / (CampsLayout.NoboriLength / g.Rows));
                        pinned.Add(first + Math.Max(0, row) * (g.Columns + 1));
                    }
                }
                MakeCloth(root.transform, owned, wind, "Banners " + (side == 1 ? "east" : "west"), b.ToMesh("Camps banners", true), Lit("Camps banners", bannerArt[side], Color.white, 0.2f, true, bannerNormal, bannerOcc), pinned, new Vector3((side == 1 ? 1 : -1) * 12.5f, 2.5f, 0), 0.7f);
            }
            return root;
        }

        /// <summary>Take the camps down: their meshes, textures and materials too.</summary>
        public static void Destroy(GameObject root)
        {
            if (root == null) return;
            root.GetComponent<CampsOwned>()?.Release();
            if (Application.isPlaying) UnityEngine.Object.Destroy(root); else UnityEngine.Object.DestroyImmediate(root);
        }

        private static T Own<T>(CampsOwned owned, T o) where T : UnityEngine.Object { owned.Add(o); return o; }

        private static void Part(Transform parent, CampsOwned owned, string name, Mesh mesh, Material material, bool shadows)
        {
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        /// <summary>A cloth: the mesh on a skinned mesh renderer, the Cloth component pinned (maxDistance 0) at the given vertices and free elsewhere.</summary>
        private static void MakeCloth(Transform parent, CampsOwned owned, CampWind wind, string name, Mesh mesh, Material material, List<int> pinned, Vector3 at, float stiffness, Dictionary<int, float> slack = null)
        {
            owned.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
            renderer.receiveShadows = true;
            renderer.updateWhenOffscreen = false;
            var cloth = go.AddComponent<Cloth>();
            var coefficients = new ClothSkinningCoefficient[mesh.vertexCount];
            for (int i = 0; i < coefficients.Length; i++) coefficients[i] = new ClothSkinningCoefficient { maxDistance = float.MaxValue, collisionSphereDistance = 0 };
            foreach (int i in pinned) coefficients[i].maxDistance = 0;
            if (slack != null) foreach (var pair in slack) coefficients[pair.Key].maxDistance = pair.Value;
            cloth.coefficients = coefficients;
            cloth.useGravity = true;
            cloth.stretchingStiffness = 1f;
            cloth.bendingStiffness = stiffness;
            cloth.damping = 0.25f;
            cloth.friction = 0.4f;
            cloth.worldVelocityScale = 0f;
            cloth.worldAccelerationScale = 0f;
            cloth.useTethers = true;
            cloth.sleepThreshold = 0.05f;
            cloth.clothSolverFrequency = 120f;
            wind.Add(cloth, at);
        }
    }

    /// <summary>What <see cref="SengokuCamps.Stand"/> made and must release: meshes, textures, materials.</summary>
    public sealed class CampsOwned : MonoBehaviour
    {
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        public void Add(UnityEngine.Object o) { _owned.Add(o); }
        public void Release()
        {
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _owned.Clear();
        }
    }

    /// <summary>
    /// The place's wind on the camps' cloth: the page's wind for the sengoku (EnvConfig wind, its mist's share, its gusts as the page reads them at a point: EnvClouds.GustAt), as an acceleration on each cloth
    /// (drag on hemp of <see cref="SengokuCamps.ClothWeight"/> kg a square metre: half rho Cd v squared over the weight) and a little random flutter. Once a frame; it does nothing else.
    /// </summary>
    public sealed class CampWind : MonoBehaviour
    {
        private struct Held { public Cloth Cloth; public Vector3 At; }
        private readonly List<Held> _cloths = new List<Held>();
        public float WindGain = 1f;
        public string Place = "sengoku";
        /// <summary>The clock the gusts ride (s): the fight's if it is given (<see cref="Step"/>), else Time.time.</summary>
        public double Clock;
        public bool Own = true;

        public void Add(Cloth cloth, Vector3 at) { _cloths.Add(new Held { Cloth = cloth, At = at }); }
        public int ClothCount => _cloths.Count;

        private void Update() { if (Own) Step(Time.timeAsDouble); }

        /// <summary>Set every cloth's acceleration for the clock <paramref name="time"/> (s).</summary>
        public void Step(double time)
        {
            // (the one weather's wind: the place's, times the weather it is drawn under (its own, a level's or a preset's), as the open air's EnvRig blows it)
            EnvWind w = EnvPlaces.WindOf(Place);
            EnvWeather weather = Hacs.Viewer.Showcase.Places.PlaceLookApplier.Resolve(Place)?.Data?.Weather ?? EnvPlaces.Place(Place)?.OwnWeather;
            if (weather == null || w == null) return;
            double mean = w.Speed * weather.Wind * WindGain;
            double gust = Math.Min(1, w.Gust + weather.Gust);
            foreach (Held h in _cloths)
            {
                if (h.Cloth == null) continue;
                // the JS's (x, z) of the cloth: Unity's z mirrored
                double local = mean * EnvClouds.GustAt(w.X, w.Z, mean, gust, time, h.At.x, -h.At.z);
                float a = (float)(0.5 * 1.2 * 1.1 * local * local / SengokuCamps.ClothWeight);
                var way = new Vector3((float)w.X, 0f, -(float)w.Z);
                h.Cloth.externalAcceleration = way * a;
                h.Cloth.randomAcceleration = new Vector3(0.25f, 0.12f, 0.25f) * a;
            }
        }
    }
}
