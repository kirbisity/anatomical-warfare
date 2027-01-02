using System;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The indirect blades of a stood place (terrain design S1, section 2.5): the page's sward grown on the graphics card round the camera to about 40 m, in place of
    /// the 16 m ring of Poly Haven tufts that reads as an even lawn. Each frame PlaceBlades.compute grows the blades the place's density map lets stand (its near
    /// map's sward, thinned where the ground is bare), thinned with distance and widened to cover the same ground (BladeField, tested in dotnet-places), on the
    /// near Terrain's own heights, culled by the camera's frustum; Graphics.RenderMeshIndirect draws them with Hacs/Places/Blades (the page's blade: per-blade height
    /// and colour, straw in patches, a darker root, the gust). They cast no shadow.
    /// <para><b>Off by default</b> (<see cref="Enabled"/>): nothing changes until it is proven in Unity (frame time at 500 men on the laptop, the iPhone's). The
    /// density can be lowered at runtime (<see cref="DensityScale"/>), and the tier's caps set the reach and the phone's share (PlaceCaps.BladeReach, BladeDensity).</para>
    /// Decoration only: the sim is never asked.
    /// </summary>
    public sealed class PlaceBlades : IDisposable
    {
        /// <summary>Stand the indirect blades on a stood place. Off until proven in Unity (the design's gate: 60 fps at 500 men on the laptop).</summary>
        public static bool Enabled = false;
        /// <summary>(12-21) Off everywhere, the defaults too (-hacsBlades off).</summary>
        public static bool Off = false;
        /// <summary>(12-21) The places the blades were judged at and measured (500 men, 60 fps held) and stand by default: the meadow, Canton's and Sanyuanli's pearlRiver, the field.</summary>
        public static readonly System.Collections.Generic.HashSet<string> Defaults = new System.Collections.Generic.HashSet<string> { "meadow", "pearlRiver", "field" };
        /// <summary>Whether the blades stand at <paramref name="key"/>.</summary>
        public static bool For(string key) => !Off && (Enabled || (key != null && (Defaults.Contains(key) || Tussocked(key) > 0f)));

        /// <summary>(next20) The spacing (m) of the tussocks the weather's finish stands on a dry ground at <paramref name="key"/> (PlaceWeatherLook.Tussocks; 0 none).</summary>
        public static float Tussocked(string key) => key != null && PlaceLookApplier.WeatherLook(key) is PlaceWeatherLook finish ? finish.Tussocks : 0f;
        /// <summary>(next20) A tussock's share of the clumps' cells that hold one, its radius as a share of the spacing, and its blades' height (m, least and most).</summary>
        // (live1: radius 0.35, high 0.75 (were 0.22, 0.5): the references' clumps read from the battle's view)
        // (live10: from a man's height they read as flat golden mats; the references' are tall narrow bunches: radius 0.22, 0.3 to 0.95 m, denser in the clump)
        public static float TussockShare = 0.55f, TussockRadius = 0.22f, TussockLow = 0.3f, TussockHigh = 0.95f;
        /// <summary>(next20) A tussock's blades a square metre over the sward's finest (a clump is dense where the ground round it is bare).</summary>
        public static float TussockDensity = 9f;
        /// <summary>(final) The tussocks stand in drifts (0: evenly), a drift this many metres across; the share of the clumps that are a woody grey-brown scrub and its
        /// colour (sRGB, warmed as the ground is); and how far the blades of a tussocked ground reach (m; fading from 0.75 of it): sparse clumps, seen as dots to a distance
        /// where a sward's end is hidden by the sward.</summary>
        public static float TussockDrift = 1f, TussockDriftSize = 26f, ScrubShare = 0.35f, TussockReach = 95f;
        public static int ScrubColour = 0x6f6252;
        /// <summary>The share of the blades grown, 0..1, at runtime (lowered if a big battle drops under 60 fps: the owner's yes, 12-21).</summary>
        public static float DensityScale = 1f;
        /// <summary>(live6) The short lawn between the swards times this (a live knob; 0: none).</summary>
        public static float LawnScale = 1f;
        private Texture2D _lawn;
        private float _lawnShare, _lawnHeight;
        /// <summary>Blades a square metre where all grow: the page's finest sward's.</summary>
        public static float Peak = (float)BladeField.WebPerSquareMetre;
        /// <summary>Grow them for the scene view's camera too (the editor's look; off: the game's cameras only).</summary>
        public static bool InSceneView = false;

        public int Capacity { get; private set; }
        public BladeField.Lod Lod { get; private set; }

        private readonly ComputeShader _compute;
        private readonly int _reset, _grow, _clamp;
        private readonly Material _material;
        private readonly Mesh _blade;
        private readonly GraphicsBuffer _blades, _args;
        private readonly Texture2D _height, _density;
        private readonly float[,] _heights;
        private readonly Vector3 _corner;
        private readonly float _step;
        private readonly float _scaleCap;
        private readonly float _tallest;
        private readonly Plane[] _planes = new Plane[6];
        private readonly Vector4[] _planeVectors = new Vector4[6];

        private static readonly int BladesId = Shader.PropertyToID("_Blades"), ArgsId = Shader.PropertyToID("_Args"), CapacityId = Shader.PropertyToID("_Capacity"),
            CameraId = Shader.PropertyToID("_Camera"), LodId = Shader.PropertyToID("_Lod"), Lod2Id = Shader.PropertyToID("_Lod2"), CellsId = Shader.PropertyToID("_Cells"),
            PlanesId = Shader.PropertyToID("_Planes"), HeightId = Shader.PropertyToID("_Height"), HeightAreaId = Shader.PropertyToID("_HeightArea"),
            DensityId = Shader.PropertyToID("_Density"), DensityAreaId = Shader.PropertyToID("_DensityArea"), ClumpId = Shader.PropertyToID("_Clump"),
            LawnId = Shader.PropertyToID("_Lawn"), LawnMapId = Shader.PropertyToID("_LawnMap");

        /// <summary>
        /// The blades of <paramref name="key"/> on <paramref name="near"/> (its heights read once), their density from <paramref name="map"/> (the near map; null: everywhere),
        /// coloured and as tall as <paramref name="land"/>'s blades, flowering as <paramref name="planted"/> says (or none), capped by <paramref name="caps"/>. Null where the
        /// card or the build lacks what they need (a compute shader, the shader, an RFloat texture).
        /// </summary>
        /// <summary>
        /// (12-25) A sward of its own, not a place's: a story's moor on a Terrain of its own. It stands whatever <see cref="For"/> says, in tussocks of its own
        /// numbers (the shared knobs are the steppe's), thinned by its own density (Unity's x and z to a share, read once over a square of <see cref="Area"/> metres
        /// about the world's middle), in its own colours (sRGB; the place's warmth and blade tint still go over them).
        /// </summary>
        public sealed class Own
        {
            public float Spacing = 0.9f, Share = 0.8f, Radius = 0.3f, Low = 0.18f, High = 0.5f, Density = 5f, Drift = 1f, DriftSize = 18f, ScrubShare = 0.4f, Reach = 60f;
            public Color Grass, Dry, Scrub;
            public Func<double, double, double> Thick;
            public float Area = 512f;
            public int Texels = 1024;
            public bool Shadows;
            /// <summary>Lit by the frame's own ambient and key light, as the ground is (a story's night), not by the page's sky.</summary>
            public bool Sky;
        }

        /// <summary>(12-25) A sward of its own on <paramref name="near"/> (see <see cref="Own"/>). One sward at a time: the compute's inputs are shared.</summary>
        public static PlaceBlades Stand(string key, UnityEngine.Terrain near, Own own, PlaceCaps caps)
        {
            if (Off || own == null || near == null || near.terrainData == null) return null;
            var compute = Resources.Load<ComputeShader>("PlaceBlades");
            Shader shader = Shader.Find("Hacs/Places/Blades");
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsIndirectArgumentsBuffer || compute == null || shader == null || !shader.isSupported
                || !SystemInfo.SupportsTextureFormat(TextureFormat.RFloat)) return null;
            var land = new LandPlace { Name = key, BladeLow = own.Low, BladeHigh = own.High };
            return new PlaceBlades(key, compute, shader, near, land, null, null, caps, null, own);
        }

        public static PlaceBlades Stand(string key, UnityEngine.Terrain near, LandPlace land, PlantPlace planted, NearMapData map, PlaceCaps caps, Func<double, double, bool> wet = null)
        {
            if (!For(key) || near == null || near.terrainData == null || land == null) return null;
            var compute = Resources.Load<ComputeShader>("PlaceBlades");
            Shader shader = Shader.Find("Hacs/Places/Blades");
            if (!SystemInfo.supportsComputeShaders || !SystemInfo.supportsIndirectArgumentsBuffer || compute == null || shader == null || !shader.isSupported
                || !SystemInfo.SupportsTextureFormat(TextureFormat.RFloat))
            {
                Debug.LogWarning("[places] " + key + ": the indirect blades cannot stand here (compute " + SystemInfo.supportsComputeShaders + ", shader " + (shader != null) + ")");
                return null;
            }
            return new PlaceBlades(key, compute, shader, near, land, planted, map, caps, wet);
        }

        private PlaceBlades(string key, ComputeShader compute, Shader shader, UnityEngine.Terrain near, LandPlace land, PlantPlace planted, NearMapData map, PlaceCaps caps, Func<double, double, bool> wet, Own own = null)
        {
            _compute = compute;
            _reset = compute.FindKernel("Reset");
            _grow = compute.FindKernel("Grow");
            _clamp = compute.FindKernel("Clamp");

            // (the tier: the phone's reach and share from its caps; a zero is the PC's)
            Lod = BladeField.Lod.For(PlaceLookApplier.Tier);
            if (caps.BladeReach > 0)
            {
                double share = caps.BladeReach / Lod.Reach;
                Lod.Reach = caps.BladeReach;
                Lod.FadeFrom *= share;
                Lod.Near = Math.Min(Lod.Near, Lod.FadeFrom);
            }
            float tussocked = own != null ? own.Spacing : Tussocked(key);
            float reach = own != null ? own.Reach : TussockReach;
            if (tussocked > 0f && reach > Lod.Reach && PlaceLookApplier.Tier != PlaceTier.Phone)
            {
                Lod.Reach = reach; Lod.FadeFrom = reach * 0.75; Lod.Near *= 2; Lod.Least = 0.05;
            }
            _scaleCap = caps.BladeDensity > 0 ? caps.BladeDensity : 1f;
            Capacity = Math.Max(1024, (int)Math.Ceiling(1.5 * BladeField.Expected(Lod, Peak, 1, _scaleCap)));
            float tussocks = tussocked;
            float low = own != null ? own.Low : TussockLow, high = own != null ? own.High : TussockHigh;
            _tallest = (float)(Math.Max(land.BladeHigh, tussocks > 0f ? high : 0f) * 1.5);

            // (the near Terrain's heights, in metres, a texel a sample: the compute stands each blade's foot on them)
            TerrainData data = near.terrainData;
            int r = data.heightmapResolution;
            _corner = near.GetPosition();
            _step = data.size.x / (r - 1);
            float[,] unit = data.GetHeights(0, 0, r, r);
            _heights = new float[r, r];
            var texels = new float[r * r];
            for (int j = 0; j < r; j++)
                for (int i = 0; i < r; i++) texels[j * r + i] = _heights[j, i] = _corner.y + unit[j, i] * data.size.y;
            _height = new Texture2D(r, r, TextureFormat.RFloat, false, true) { name = "PlaceBlades height " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            _height.SetPixelData(texels, 0);
            _height.Apply(false, true);

            // (the density over the near map's square, in its layout)
            int size = map != null ? map.Size : 1;
            float[] density = map != null ? BladeField.DensityFromNearMap(map.Values, size) : new[] { 1f };
            // (live6: the ground between the near map's swards, not bare (no path, no water), a short lawn: the near ground stood a flat texture to the camera's feet
            // between the tall patches. The finish's or the shared kit's BladeLawn its share of the slots, BladeLawnHeight its blades' height)
            float[] lawn = map != null ? BladeField.LawnFromNearMap(map.Values, size) : new[] { 0f };
            float area = (float)(2 * LandTune.TerrainMapHalf);
            if (own != null && own.Thick != null)
            {
                // (a sward of its own: its density over its own square, in the near map's layout: the texture's v runs along -z)
                size = own.Texels; area = own.Area;
                density = new float[size * size];
                Vector3 c0 = near.GetPosition(), c1 = c0 + near.terrainData.size;
                for (int j = 0; j < size; j++)
                    for (int i = 0; i < size; i++)
                    {
                        float x = ((i + 0.5f) / size - 0.5f) * area, z = -((j + 0.5f) / size - 0.5f) * area;
                        if (x < c0.x || x > c1.x || z < c0.z || z > c1.z) continue;
                        density[j * size + i] = Mathf.Clamp01((float)own.Thick(x, z));
                    }
            }
            // (12-21, next16: none in the landscape's water, a river, a pond or a paddy (Unity's x, z; the texture's v runs along -z): the rice stands there, not the sward)
            if (wet != null)
            {
                if (map == null) { size = 512; density = new float[size * size]; lawn = new float[size * size]; for (int k = 0; k < density.Length; k++) density[k] = 1f; }
                double wetArea = 2 * LandTune.TerrainMapHalf;
                for (int j = 0; j < size; j++)
                    for (int i = 0; i < size; i++)
                        if (wet(((i + 0.5) / size - 0.5) * wetArea, -((j + 0.5) / size - 0.5) * wetArea)) { density[j * size + i] = 0f; if (lawn.Length == density.Length) lawn[j * size + i] = 0f; }
            }
            _density = new Texture2D(size, size, TextureFormat.RFloat, false, true) { name = "PlaceBlades density " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            _density.SetPixelData(density, 0);
            _density.Apply(false, true);
            int lawnSize = lawn.Length == density.Length ? size : 1;
            _lawn = new Texture2D(lawnSize, lawnSize, TextureFormat.RFloat, false, true) { name = "PlaceBlades lawn " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave };
            _lawn.SetPixelData(lawnSize == size ? lawn : new[] { 0f }, 0);
            _lawn.Apply(false, true);
            PlaceWeatherLook sward = PlaceLookApplier.WeatherLook(key) ?? PlaceLookApplier.GroundKit(key);
            _lawnShare = tussocks > 0f || sward == null ? 0f : sward.BladeLawn;
            // (live10: a dry steppe's tussocks, sparse, cast the low sun's long shadows (the references'); an even sward does not, the design's budget)
            _castsShadows = own != null ? own.Shadows : tussocks > 0f && TussockShadows;
            _lawnHeight = sward != null ? sward.BladeLawnHeight : 0.4f;

            _blade = PlantField.BladeMesh(PlantTables.GrassLayers[0].Segments);
            _blade.hideFlags = HideFlags.DontSave;
            _blades = new GraphicsBuffer(GraphicsBuffer.Target.Structured, Capacity, 32);
            _args = new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments, 5, sizeof(uint));
            _args.SetData(new uint[] { _blade.GetIndexCount(0), 0, _blade.GetIndexStart(0), _blade.GetBaseVertex(0), 0 });

            _material = new Material(shader) { name = "PlaceBlades " + key, hideFlags = HideFlags.DontSave };
            GrassLayer finest = PlantTables.GrassLayers[0];
            _material.SetVector("uBlades", tussocks > 0f ? new Vector4(low, high, 0f, 0.35f)
                : new Vector4((float)land.BladeLow, (float)land.BladeHigh, planted != null ? (float)planted.GrassFlowers : 0f, 0.35f));
            _material.SetFloat("uRoot", (float)finest.Root);
            _material.SetFloat("uWidth", (float)finest.Width);
            // (next20: warmed as the weather warms the ground)
            // (live10: a dry steppe's blades taken toward the straw, PlaceWeatherLook.BladeDry: its tussocks stood green where the references' are golden)
            _material.SetColor("uGrass", BladeTinted(key, PlaceLookApplier.Warmed(key, own != null ? own.Grass : Color.Lerp(PlaceGround.Hex(land.Grass), PlaceGround.Hex(land.Dry), Mathf.Clamp01(PlaceLookApplier.WeatherLook(key)?.BladeDry ?? 0f)))));
            _material.SetColor("uDry", BladeTinted(key, PlaceLookApplier.Warmed(key, own != null ? own.Dry : Color.Lerp(PlaceGround.Hex(land.Dry), PlaceGround.Hex(land.Grass), Mathf.Clamp01(PlaceLookApplier.WeatherLook(key)?.DryGreen ?? 0f)))));
            int[] flowers = planted?.FlowerColours ?? new int[0];
            int a = flowers.Length > 0 ? flowers[0] : 0xffffff, b = flowers.Length > 1 ? flowers[1] : a;
            _material.SetColor("uFlowerA", PlaceGround.Hex(a));
            _material.SetColor("uFlowerB", PlaceGround.Hex(b));
            _material.SetBuffer(BladesId, _blades);

            _compute.SetBuffer(_grow, BladesId, _blades);
            foreach (int kernel in new[] { _reset, _grow, _clamp }) _compute.SetBuffer(kernel, ArgsId, _args);
            _compute.SetTexture(_grow, HeightId, _height);
            _compute.SetTexture(_grow, DensityId, _density);
            _compute.SetTexture(_grow, LawnMapId, _lawn);
            _compute.SetVector(HeightAreaId, new Vector4(_corner.x, _step, _corner.z, r));
            _compute.SetVector(DensityAreaId, new Vector4(area, 0, 0, 0));
            _compute.SetInt(CapacityId, Capacity);
            // (next20: a dry steppe's grass in tussocks, clumps on bare ground, not an even sward: the blades stand only in them)
            _compute.SetVector(ClumpId, own != null ? new Vector4(own.Spacing, own.Share, own.Radius, own.Density) : new Vector4(tussocks, TussockShare, TussockRadius, tussocks > 0f ? TussockDensity : 1f));
            // (z, 12-25: a sward of its own thins its tussocks by its density map too: none on a moor's trodden way; the steppes' stand as they did)
            _compute.SetVector("_ClumpDrift", own != null ? new Vector4(own.Drift, Mathf.Max(1f, own.DriftSize), own.Thick != null ? 1f : 0f, 0f) : new Vector4(tussocks > 0f ? TussockDrift : 0f, Mathf.Max(1f, TussockDriftSize), 0f, 0f));
            Color scrub = PlaceLookApplier.Warmed(key, own != null ? own.Scrub : PlaceGround.Hex(ScrubColour));
            _material.SetFloat("uSky", own != null && own.Sky ? 1f : 0f);
            _material.SetColor("uScrub", new Color(scrub.r, scrub.g, scrub.b, own != null ? own.ScrubShare : tussocks > 0f ? ScrubShare : 0f));
            Debug.Log("[places] " + key + ": indirect blades to " + Lod.Reach + " m, " + Capacity + " at most (" + (int)BladeField.Expected(Lod, Peak, 1, _scaleCap) + " expected on full sward)");
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        /// <summary>The near Terrain's height (m) at Unity's (x, z), bilinear over its samples (as the compute reads it).</summary>
        public float GroundAt(float x, float z)
        {
            int r = _heights.GetLength(0);
            float u = Mathf.Clamp((x - _corner.x) / _step, 0, r - 1), v = Mathf.Clamp((z - _corner.z) / _step, 0, r - 1);
            int i = Mathf.Min(r - 2, (int)u), j = Mathf.Min(r - 2, (int)v);
            float fu = u - i, fv = v - j;
            float a = Mathf.Lerp(_heights[j, i], _heights[j, i + 1], fu), b = Mathf.Lerp(_heights[j + 1, i], _heights[j + 1, i + 1], fu);
            return Mathf.Lerp(a, b, fv);
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && !(InSceneView && camera.cameraType == CameraType.SceneView)) return;
            float scale = Mathf.Clamp01(DensityScale) * _scaleCap;
            if (scale <= 0f) return;
            Vector3 eye = camera.transform.position;
            float above = Mathf.Max(0f, eye.y - GroundAt(eye.x, eye.z));
            if (above > Lod.Reach) return;
            GeometryUtility.CalculateFrustumPlanes(camera, _planes);
            for (int p = 0; p < 6; p++) _planeVectors[p] = new Vector4(_planes[p].normal.x, _planes[p].normal.y, _planes[p].normal.z, _planes[p].distance);
            int across = BladeField.CellsAcross(Lod);
            int first = BladeField.CellOf(eye.x - Lod.Reach), firstZ = BladeField.CellOf(eye.z - Lod.Reach);
            _compute.SetVector(CameraId, new Vector4(eye.x, above, eye.z, scale));
            _compute.SetVector(LawnId, new Vector4(_lawnShare * LawnScale, _lawnHeight, 0f, 0f));
            _compute.SetVector(LodId, new Vector4((float)Lod.Near, (float)Lod.Falloff, (float)Lod.Least, (float)Lod.FadeFrom));
            _compute.SetVector(Lod2Id, new Vector4((float)Lod.Reach, (float)BladeField.Cell, BladeField.Slots(Peak), _tallest));
            _compute.SetInts(CellsId, first, firstZ, across, 0);
            _compute.SetVectorArray(PlanesId, _planeVectors);
            _compute.Dispatch(_reset, 1, 1, 1);
            _compute.Dispatch(_grow, across, across, 1);
            _compute.Dispatch(_clamp, 1, 1, 1);
            var rp = new RenderParams(_material)
            {
                camera = camera,
                worldBounds = new Bounds(eye, Vector3.one * (2f * (float)Lod.Reach + 2f * _tallest)),
                shadowCastingMode = _castsShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows = true,
                layer = 0,
            };
            Graphics.RenderMeshIndirect(rp, _blade, _args, 1, 0);
            // (12-21: the count grown, read back now and then for the log: the proof's word that the blades stand, and how near the capacity they come)
            if (++_draws % 600 == 120)
                UnityEngine.Rendering.AsyncGPUReadback.Request(_args, r =>
                {
                    if (r.hasError) return;
                    var a = r.GetData<uint>();
                    Debug.Log("[places] blades drawn: " + a[1] + " of " + Capacity + " (index count " + a[0] + "; the eye " + above.ToString("0.0") + " m over the ground, scale " + scale.ToString("0.00") + ")");
                });
        }

        private int _draws;
        /// <summary>(live10) An sRGB blade colour with the finish's own blade tint (PlaceWeatherLook.BladeRed, BladeBlue; linear) over the ground's warmth.</summary>
        private static Color BladeTinted(string key, Color colour)
        {
            PlaceWeatherLook finish = PlaceLookApplier.WeatherLook(key);
            if (finish == null || (finish.BladeRed == 1f && finish.BladeBlue == 1f)) return colour;
            Color l = colour.linear;
            return new Color(l.r * finish.BladeRed, l.g, l.b * finish.BladeBlue, colour.a).gamma;
        }

        private bool _castsShadows;
        /// <summary>(live10) The tussocks of a dry ground cast the sun's shadows.</summary>
        public static bool TussockShadows = true;

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            _blades?.Release();
            _args?.Release();
            if (_height != null) UnityEngine.Object.DestroyImmediate(_height);
            if (_density != null) UnityEngine.Object.DestroyImmediate(_density);
            if (_lawn != null) UnityEngine.Object.DestroyImmediate(_lawn);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            if (_blade != null) UnityEngine.Object.DestroyImmediate(_blade);
        }
    }
}
