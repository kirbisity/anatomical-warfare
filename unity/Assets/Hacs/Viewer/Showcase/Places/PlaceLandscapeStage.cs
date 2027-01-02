using System;
using System.Collections.Generic;
using Hacs.Viewer.Env;
using Hacs.Viewer.Env.Plants;
using Hacs.Viewer.Land;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The landscape layer stood (PlaceLandscape's plan, after PlaceStage has laid its relief, water and pads into the Terrains): the water's surfaces on their carved
    /// beds (and each river as a com.unity.splines SplineContainer for the editor, where the package is in), and the trees and rocks (PlaceScatter) written into the
    /// Terrains' own treeInstances, Unity's store a person can paint over in the editor, then drawn from there instanced on the graphics card in the flagship wood's
    /// Poly Haven models (PlacePlants' way), lighter selves farther out. The camera arm's trunks (<see cref="Posts"/>) come from the same instances.
    /// Decoration only: no collider, no solid; the sim is never asked.
    /// </summary>
    public sealed class PlaceLandscapeStage : IDisposable
    {
        public readonly PlaceLandscape.Plan Plan;
        /// <summary>The trees and rocks stood (read back from the Terrains' treeInstances).</summary>
        public List<PlaceScatter.Thing> Things { get; private set; } = new List<PlaceScatter.Thing>();
        /// <summary>The trunks near the field (ShowcaseForest.Posts' form) for the camera arm and the sound.</summary>
        public List<double[]> Posts { get; private set; } = new List<double[]>();
        public int Waters { get; private set; }
        public long Triangles { get; private set; }

        /// <summary>
        /// The trees' draw by distance from the field's middle (m): the whole model to <see cref="WholeTo"/> (0: never; a whole pine is some 300 thousand triangles and the
        /// near planting is PlacePlants' to 25 m), the asset's far self to <see cref="FarTo"/>, one needle card in 6 to <see cref="MidTo"/>, in 24 to <see cref="LightTo"/>, in 32
        /// beyond; shrubs and rocks to <see cref="LightTo"/>; shadows to <see cref="ShadowTo"/>. Estimates to tune on the laptop at 500 men (the log gives the triangles).
        /// </summary>
        public static float WholeTo = 0f, FarTo = 80f, MidTo = 250f, LightTo = 700f, ShadowTo = 300f;   // (live1: shadows to 300, was 100: the meadow's trees seen wide cast none)
        /// <summary>The trunks handed to the camera arm: within this many metres of the middle.</summary>
        public static double PostReach = 250;

        private GameObject _root;
        private readonly PlaceKit _kit = new PlaceKit();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private readonly Dictionary<string, PlacePlants.Model[]> _models = new Dictionary<string, PlacePlants.Model[]>();
        private sealed class Batch { public Mesh Mesh; public int Sub; public Material Material; public int Count; public Bounds Bounds; public bool Cast, Only; public MaterialPropertyBlock Block; }
        private readonly List<Batch> _batches = new List<Batch>();
        private GraphicsBuffer _buffer;
        private PlaceTreeShade _shade;

        private PlaceLandscapeStage(PlaceLandscape.Plan plan) => Plan = plan;

        private static bool _argsRead;

        /// <summary>The command line's switches (-hacsLandscape "meadow:relief+water,pearlRiver"), read once (PlaceLandscape.Parse).</summary>
        public static void ReadArgs()
        {
            if (_argsRead) return;
            _argsRead = true;
            Defaults();
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            for (int i = 0; args != null && i + 1 < args.Length; i++)
            {
                // (-hacsLandscape off: none, the defaults too; else the spec adds to them)
                if (args[i] == "-hacsLandscape") { if (args[i + 1] == "off") PlaceLandscape.Reset(); else PlaceLandscape.Parse(args[i + 1]); }
                // (-hacsBlades on|off|<density 0..1>: the indirect blades for a proof or a bench)
                if (args[i] == "-hacsBlades")
                {
                    string v = args[i + 1];
                    if (v == "off") { PlaceBlades.Enabled = false; PlaceBlades.Off = true; }
                    else
                    {
                        PlaceBlades.Enabled = true;
                        if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d)) PlaceBlades.DensityScale = d;
                    }
                }
            }
        }

        /// <summary>
        /// (12-21) The places whose landscape was judged in Unity and kept on, each with the pieces kept (<see cref="DefaultPlaces"/>): the meadow, Canton and Sanyuanli's
        /// pearlRiver, the field (Pavia, the custom battles' open field) and Tumu's steppe (mobei) first; (next16) every other open-air place family by family, judged from
        /// the battle's camera and from high up. Indoor places (the subway, the stadium, the ring) never take it.
        /// </summary>
        public static void Defaults()
        {
            foreach (KeyValuePair<string, PlaceLandscape.Piece> place in DefaultPlaces) PlaceLandscape.Turn(place.Key, place.Value);
        }

        private const PlaceLandscape.Piece Land = PlaceLandscape.Piece.Relief | PlaceLandscape.Piece.Trees | PlaceLandscape.Piece.Rocks;

        /// <summary>The places <see cref="Defaults"/> turns on, and their pieces.</summary>
        public static readonly Dictionary<string, PlaceLandscape.Piece> DefaultPlaces = new Dictionary<string, PlaceLandscape.Piece>
        {
            ["meadow"] = PlaceLandscape.Piece.All, ["pearlRiver"] = PlaceLandscape.Piece.All, ["field"] = PlaceLandscape.Piece.All, ["mobei"] = PlaceLandscape.Piece.All,
            // (next16: the rest of the open air)
            ["plain"] = PlaceLandscape.Piece.All, ["catalaunian"] = PlaceLandscape.Piece.All, ["agincourt"] = PlaceLandscape.Piece.All, ["cerignola"] = PlaceLandscape.Piece.All,
            ["carrhae"] = PlaceLandscape.Piece.All, ["cajamarca"] = PlaceLandscape.Piece.All, ["sarhu"] = PlaceLandscape.Piece.All,
            ["town"] = PlaceLandscape.Piece.All, ["edoMansion"] = PlaceLandscape.Piece.All, ["hospitallerFort"] = PlaceLandscape.Piece.All,
            ["coastFort"] = PlaceLandscape.Piece.All, ["coastVillage"] = PlaceLandscape.Piece.All, ["port"] = Land, ["canaltown"] = PlaceLandscape.Piece.All,
            ["pyongyang"] = PlaceLandscape.Piece.All, ["pyongyangtown"] = PlaceLandscape.Piece.All,
            // (left off: sengoku, the wood's flagship, stands its own forest (ShowcaseForest) and no stage; the port keeps its night harbour's own buildings and water,
            // the land round it only; the Colosseum, lastgate, dunnottar and the stage are walled or authored grounds of their own)
        };

        /// <summary>The height of the land as laid at Unity (x, z): the near Terrain inside its square, else the far one.</summary>
        public static Func<double, double, double> HeightOn(Terrain near, Terrain far) => (x, z) =>
        {
            var p = new Vector3((float)x, 0f, (float)z);
            Terrain t = near != null && Within(near, p) ? near : far != null ? far : near;
            return t == null ? 0 : t.SampleHeight(p) + t.GetPosition().y;
        };

        private static bool Within(Terrain t, Vector3 p)
        {
            Vector3 o = t.GetPosition(), s = t.terrainData.size;
            return p.x >= o.x && p.z >= o.z && p.x <= o.x + s.x && p.z <= o.z + s.z;
        }

        /// <summary>Stand <paramref name="plan"/>'s water, trees and rocks on the Terrains under <paramref name="parent"/>.</summary>
        public static PlaceLandscapeStage Stand(PlaceLandscape.Plan plan, Terrain near, Terrain far, Transform parent)
        {
            PlaceLandscapeStage stands = null;
            LoadSteps.Drain(StandSteps(made => stands = made, plan, near, far, parent));
            return stands;
        }

        /// <summary>The same in steps (LoadSteps); <paramref name="mine"/> is given it before its first piece stands.</summary>
        public static System.Collections.IEnumerator StandSteps(Action<PlaceLandscapeStage> mine, PlaceLandscape.Plan plan, Terrain near, Terrain far, Transform parent)
        {
            var stage = new PlaceLandscapeStage(plan);
            mine(stage);
            stage._root = new GameObject("Place landscape " + plan.Key) { hideFlags = HideFlags.DontSave };
            stage._root.transform.SetParent(parent, false);
            long lap = LoadLap.Now;
            if (plan.Has(PlaceLandscape.Piece.Water)) stage.Water();
            LoadLap.Add("stands: landscape: its water", lap);
            yield return "landscape: its water";
            lap = LoadLap.Now;
            if (plan.Has(PlaceLandscape.Piece.Trees) || plan.Has(PlaceLandscape.Piece.Rocks))
            {
                Func<double, double, double> height = HeightOn(near, far);
                bool phone = PlaceLookApplier.Tier == PlaceTier.Phone;
                // (the PC's 6000 trees and the phone's 2000, to 900 m: estimates for the 60 fps at 500 men gate)
                var rules = phone ? new PlaceScatter.Rules { MaxTrees = 2000, MaxRocks = 600, Reach = 900 } : new PlaceScatter.Rules { MaxTrees = 6000 };
                rules.NearReach = PlacePlants.StoodPlantReach;
                // (an authored land's own instances, painted in the editor, are its trees; else the plan's, written into the Terrains)
                List<PlaceScatter.Thing> things = Read(near, far);
                if (things.Count == 0)
                {
                    things = new List<PlaceScatter.Thing>();
                    yield return PlaceScatter.PlanSteps(things, plan, height, rules);
                    LoadLap.Add("stands: landscape: trees and rocks scattered", lap);
                    yield return "landscape: trees and rocks scattered";
                    LoadSteps.Mark(0.84f);
                    lap = LoadLap.Now;
                    // (next16: none in the place's own sea, canal or lake (PlaceDress's sea, carved into the Terrain past its shore): the coasts' woods stood in the water)
                    PlaceDress dress = PlaceDress.For(plan.Key);
                    if (dress.SeaSide != 0) things.RemoveAll(t => dress.SeaPull(t.X, t.Z, plan.HalfX, plan.HalfZ) > 0.02);
                    things.AddRange(plan.Planted);
                    Write(things, near, far);
                    things = Read(near, far);
                }
                LoadLap.Add("stands: landscape: written into the Terrains", lap);
                yield return "landscape: written into the Terrains";
                lap = LoadLap.Now;
                stage.Things = things;
                stage.Posts = PlaceScatter.Posts(things, height, PostReach);
                // (live5: the far woods past the planted trees, drawn only: no trunks for the camera, not written into the Terrains)
                if (!phone && FarWoods)
                {
                    double planted = 0;
                    foreach (PlaceScatter.Thing t in things) if (t.Kind <= PlaceScatter.Kind.Young) planted = Math.Max(planted, Math.Sqrt(t.X * t.X + t.Z * t.Z));
                    stage.Things = new List<PlaceScatter.Thing>(things);
                    stage.Things.AddRange(PlaceScatter.FarWoods(plan, height, Math.Min(planted, PlaceScatter.FarFrom)));
                }
                LoadLap.Add("stands: landscape: the far woods", lap);
                yield return "landscape: the far woods";
                lap = LoadLap.Now;
                yield return stage.DrawSteps(height);
                LoadLap.Add("stands: landscape: its meshes and draws, all", lap);
                yield return "landscape: its meshes and draws, all";
                lap = LoadLap.Now;
            }
            Debug.Log("[places] " + plan.Key + "'s landscape (" + plan.Pieces + "): " + plan.Rivers.Count + " rivers, " + plan.Ponds.Count + " ponds, " + plan.Paddies.Count + " paddies, "
                + plan.Sites.Count + " buildings, " + stage.Things.Count + " trees and rocks (" + (stage.Triangles / 1e6).ToString("0.00") + "M triangles), " + stage.Posts.Count + " trunks for the camera");
        }

        // ---- the water

        private void Water()
        {
            foreach (PlaceWater.River r in Plan.Rivers)
            {
                if (r.Kind == PlaceWater.Kind.Flowing) Sheet("river", PlaceWater.Surface(r), null, WaterLook.River);
                else if (r.Kind == PlaceWater.Kind.Frozen) Sheet("river", PlaceWater.Surface(r), "river-ice", null);
                Spline(r);
            }
            foreach (PlaceWater.Pond p in Plan.Ponds) Sheet("pond", PlaceWater.Surface(p), null, WaterLook.Pond);
            if (Plan.Paddies.Count > 0)
            {
                Sheet("paddies", PlaceWater.Surface(Plan.Paddies), null, WaterLook.Paddy);
                Paddies();
            }
        }

        /// <summary>
        /// (12-21, next16) The landscape water's looks on Hacs/Showcase/Water: shallow and deep colours (linear), the depth (m) of the deep colour and of full opacity, the
        /// ripples' strength and wavelength (m), the reflection's roughness. Rivers and ponds a peaty green-brown over their beds, dark where deep; the paddies a thin
        /// muddy olive sheet (the web's 0x3e4a3a) between the rice, letting the mud through.
        /// </summary>
        public sealed class WaterLook
        {
            public Color Shallow, Deep;
            public float DeepAt, Clear, Shore, MinAlpha, Ripple, RippleScale, Rough, SkyGain = 1.3f, Reflect = 1f;
            /// <summary>(final, the canal town) The frame mirrored in the water (0: none; Water.shader _Mirror), its least share at any angle, and the banks' scum (0: none), its reach (m) and colour.</summary>
            public float Mirror, MirrorFloor, Scum, ScumWidth = 1.6f, Glint = 1f;
            /// <summary>(the meadow's variants) A puddle's: its shore's wander (m of water), whether its sheet carries its depth (uv2.x), and the rain's rings on it (times the weather's fall).</summary>
            public float ShoreNoise, Rings;
            /// <summary>The wet mud round a pool (m of depth under its shore that the rim reaches; 0: none).</summary>
            public float Rim;
            /// <summary>Rain standing on the ground (a puddle, a pool, the flags'): its mirror takes <see cref="PoolMirrorMost"/>.</summary>
            public bool Standing;
            public bool BankDepth;
            public Color ScumColour = new Color(0.2f, 0.27f, 0.08f);
            /// <summary>
            /// (final, the coastal fort) A sea (Water.shader _SEA; PlaceSea drives its wind from the weather): the least wind it ever has (0..1: a North Sea swell under any sky), its
            /// foam's colour, its whitecaps, the depth (m) the shore's lace lies over in a calm, the sun's road, the far water's mean slope, the sky's hue in its body.
            /// </summary>
            public bool Sea;
            public float WindLeast, Caps = 1f, Surf = 0.5f, Glitter = 1f, SeaRough = 1f, SeaSky = 0.5f;
            public Color Foam = new Color(0.86f, 0.9f, 0.9f);
            public static readonly WaterLook River = new WaterLook { Shallow = new Color(0.10f, 0.12f, 0.08f), Deep = new Color(0.012f, 0.03f, 0.035f), DeepAt = 1.2f, Clear = 0.9f, Shore = 0.1f, MinAlpha = 0.3f, Ripple = 0.4f, RippleScale = 1.8f, Rough = 0.06f, SkyGain = 0.7f, Reflect = 0.6f };
            public static readonly WaterLook Pond = new WaterLook { Shallow = new Color(0.09f, 0.11f, 0.07f), Deep = new Color(0.01f, 0.028f, 0.03f), DeepAt = 1.0f, Clear = 0.8f, Shore = 0.1f, MinAlpha = 0.3f, Ripple = 0.22f, RippleScale = 2.2f, Rough = 0.05f, SkyGain = 0.7f, Reflect = 0.6f };
            /// <summary>
            /// (the meadow's variants: Agincourt) Rain standing on mud, a few centimetres of it: clear enough to show the clay under it looked down into, the sky and whoever
            /// stands over it mirrored looked along (the canal town's mirror), its edge thin and wandering, small wind ripples, rings under rain. FIRST VALUES, not yet judged in a still.
            /// </summary>
            public static readonly WaterLook Puddle = new WaterLook { Shallow = new Color(0.07f, 0.06f, 0.045f), Deep = new Color(0.04f, 0.033f, 0.025f), DeepAt = 0.08f, Clear = 0.05f, Shore = 0.012f, MinAlpha = 0.2f,
                Ripple = 0.1f, RippleScale = 0.5f, Rough = 0.03f, SkyGain = 1f, Reflect = 0.85f, Glint = 0.6f, Mirror = 1f, MirrorFloor = 0f, ShoreNoise = 0.016f, Rings = 1f, Standing = true };
            /// <summary>(the meadow's variants) The same on level ground with no mud's relief under it (PlacePuddles): the sheet carries its depth.</summary>
            public static readonly WaterLook Pool = new WaterLook { Shallow = Puddle.Shallow, Deep = Puddle.Deep, DeepAt = 0.08f, Clear = 0.05f, Shore = 0.006f, MinAlpha = 0.2f,
                Ripple = 0.1f, RippleScale = 0.5f, Rough = 0.03f, SkyGain = 1f, Reflect = 0.85f, Glint = 0.6f, Mirror = 1f, MirrorFloor = 0f, ShoreNoise = 0.03f, Rings = 1f, BankDepth = true, Standing = true, Rim = 0.03f };
            /// <summary>
            /// (the canal town, round 5) Rain standing on stone flags, a finger or two of it: clear, the wet stone dark under it, no mud's colour and no wandering
            /// shore (the mud's fine noise drew dots across so shallow a sheet); it mirrors the sky and the walls even looked down into. FIRST VALUES, not yet judged in a still.
            /// </summary>
            public static readonly WaterLook Flags = new WaterLook { Shallow = new Color(0.05f, 0.05f, 0.048f), Deep = new Color(0.03f, 0.032f, 0.034f), DeepAt = 0.02f, Clear = 0.03f, Shore = 0.008f, MinAlpha = 0.15f,
                Ripple = 0.04f, RippleScale = 0.5f, Rough = 0.25f, SkyGain = 1f, Reflect = 0.5f, Glint = 0.3f, Mirror = 0f, MirrorFloor = 0f, Rings = 1f, Standing = true };
            // (seen live: at a mirror floor of 0.3 the pools were white sheets from above. Then, in the player at Qi Jiguang's square: the frame's mirror on a pool a
            // metre wide drew a grid of dots or hard stripes where a man stood over it, a white sheet looked along and pale paper from above, its edge cut as
            // paper. No frame's mirror on so small a water: the probe's sky and surroundings, soft and at half; thinner, so the stones show through and the
            // water is a dark wet patch; its shore fades over the pool's whole two fingers of depth, a wet rim into the dry stone. NOT YET SEEN)
            public static readonly WaterLook Paddy = new WaterLook { Shallow = new Color(0.07f, 0.08f, 0.05f), Deep = new Color(0.035f, 0.045f, 0.03f), DeepAt = 0.25f, Clear = 0.2f, Shore = 0.03f, MinAlpha = 0.55f, Ripple = 0.12f, RippleScale = 1.2f, Rough = 0.12f, SkyGain = 1.1f, Reflect = 0.2f };  // (next17: Reflect the web's own, paddyLook.water.userData.reflects 0.2: at 0.4 the sky's grey between the young rice read as bare sheets)
        }

        private readonly Dictionary<WaterLook, Material> _waters = new Dictionary<WaterLook, Material>();

        private Material WaterOf(WaterLook look)
        {
            if (_waters.TryGetValue(look, out Material made)) return made;
            Material m = MakeWater(look);
            if (m == null) return null;
            _owned.Add(m);
            return _waters[look] = m;
        }

        /// <summary>
        /// The water mirror's ray: a standing pool's even first steps (0: growing from the first; 7
        /// against the grid of dots on a pool where a man stands over it, Qi Jiguang's square), a pixel's own share of the first step (0.4), and the most a standing
        /// pool mirrors of the frame, times the sky's own light (0: any; 1 tried against the flags' pools drawn as white sheets). -hacsKnob Places.PlaceLandscapeStage.MirrorEven=7
        /// </summary>
        public static float MirrorEven = 7f, MirrorJitter = 0.4f, PoolMirrorMost = 0f;

        /// <summary>A material of the landscape's water shader in <paramref name="look"/>, the caller's to destroy (12-22: the coasts' sea too: PlaceSea); null without the shader.</summary>
        public static Material MakeWater(WaterLook look)
        {
            Shader shader = PlaceSea.Surface("Hacs/Showcase/Water");
            if (shader == null) return null;
            var m = new Material(shader) { name = "Place landscape water", hideFlags = HideFlags.DontSave };
            m.SetColor("_Shallow", look.Shallow.gamma); m.SetColor("_Deep", look.Deep.gamma);
            m.SetFloat("_DeepAt", look.DeepAt); m.SetFloat("_Clear", look.Clear); m.SetFloat("_Shore", look.Shore); m.SetFloat("_MinAlpha", look.MinAlpha);
            m.SetFloat("_Ripple", look.Ripple); m.SetFloat("_RippleScale", look.RippleScale); m.SetFloat("_Rough", look.Rough); m.SetFloat("_SkyGain", look.SkyGain); m.SetFloat("_Reflect", look.Reflect);
            m.SetFloat("_Glint", look.Glint); m.SetFloat("_Mirror", look.Mirror); m.SetFloat("_MirrorFloor", look.MirrorFloor); m.SetFloat("_Scum", look.Scum); m.SetFloat("_ScumWidth", look.ScumWidth); m.SetColor("_ScumColour", look.ScumColour.gamma);
            m.SetFloat("_ShoreNoise", look.ShoreNoise); m.SetFloat("_BankDepth", look.BankDepth ? 1f : 0f); m.SetFloat("_Rings", look.Rings);
            m.SetFloat("_MirrorEven", look.Standing ? MirrorEven : 0f); m.SetFloat("_MirrorJitter", MirrorJitter); m.SetFloat("_MirrorMost", look.Standing ? PoolMirrorMost : 0f);
            m.SetFloat("_Pool", look.Standing ? 1f : 0f); m.SetFloat("_PoolRim", look.Rim); m.SetFloat("_PoolBias", look.BankDepth ? -1f : 0f);
            if (look.Sea)
            {
                m.EnableKeyword("_SEA");
                m.SetFloat("_SeaWind", look.WindLeast); m.SetColor("_SeaFoam", look.Foam.gamma); m.SetFloat("_SeaCaps", look.Caps); m.SetFloat("_SeaSurf", look.Surf);
                m.SetFloat("_SeaGlitter", look.Glitter); m.SetFloat("_SeaRough", look.SeaRough); m.SetFloat("_SeaSky", look.SeaSky);
            }
            return m;
        }

        // (one water surface: the pure mesh as a Unity one, on the landscape's water shader (else the kit's surface: URP Lit, smooth, the sky's reflection))
        private void Sheet(string name, PlaceWater.Mesh water, string surface, WaterLook look)
        {
            if (water.Count == 0) return;
            var vertices = new Vector3[water.Count];
            var normals = new Vector3[water.Count];
            var uv = new Vector2[water.Count];
            for (int i = 0; i < water.Count; i++)
            {
                vertices[i] = new Vector3((float)water.Vertices[3 * i], (float)water.Vertices[3 * i + 1], (float)water.Vertices[3 * i + 2]);
                normals[i] = Vector3.up;
                uv[i] = new Vector2(vertices[i].x / 8f, vertices[i].z / 8f);
            }
            var mesh = new Mesh { name = "Place landscape " + name, hideFlags = HideFlags.DontSave, indexFormat = water.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uv;
            mesh.triangles = water.Triangles.ToArray();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            _owned.Add(mesh);
            var go = new GameObject("Landscape " + name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            Material material = look != null ? WaterOf(look) : null;
            renderer.sharedMaterial = material != null ? material : _kit.MaterialOf(surface ?? "stream", null);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            Waters++;
        }

        /// <summary>
        /// (12-21, next16) The paddies as the web draws them (props/pearlriver.js paddies): red-earth bunds along each paddy's two edges (0.4 m wide, their tops 0.17 m over
        /// the water, their feet carried down as the terrace's face), and the young rice in rows 0.6 m apart, a clump every 0.6 m (the web's cones, 0.34 m high,
        /// 0.8 to 1.3 of that), standing out of the water.
        /// </summary>
        private void Paddies()
        {
            var random = new System.Random(4121);
            double R() => random.NextDouble();
            _kit.Begin("Landscape paddy bunds", low: true);
            if (PlaceLookApplier.WeatherLook(Plan.Key) is PlaceWeatherLook weather) { _kit.CropLight = weather.CropLight; _kit.CropGrey = weather.CropGrey; }
            // (final, the canal town: Jiangnan's bunds are grey loam under grass, not Canton's red earth, which drew orange lines round every plot from above)
            string bund = CanalTown.Has(Plan.Key) ? "bund-loam" : "bund-earth";
            foreach (PlaceWater.Paddy p in Plan.Paddies)
            {
                float x = (float)p.X, z = (float)p.Z, w = (float)(2 * p.HalfW), d = (float)(2 * p.HalfD), top = (float)p.Level + 0.17f;
                _kit.Box(bund, new Vector3(x, top - 1.37f, z - d / 2), new Vector3(w + 0.5f, 1.37f, 0.5f), 0f);
                _kit.Box(bund, new Vector3(x - w / 2, top - 1.37f, z), new Vector3(d + 0.5f, 1.37f, 0.5f), 90f);
            }
            if (CanalTown.Has(Plan.Key))
            {
                // (and its fields a patchwork: three plots in five stand in rice, a green sheet a hand over the water, where every plot was the same grey flood; no clumps:
                // these lie 70 m and more from any fight)
                _kit.Begin("Landscape paddy crop", low: true, cast: false);
                int k = 0;
                foreach (PlaceWater.Paddy p in Plan.Paddies)
                {
                    // (pass 2: the rice stands in from the bund, a rim of water round it, and in some plots in two beds with a water lane between: whole green slabs from above)
                    if (k++ * 7 % 10 >= 4) continue;
                    string crop = k % 3 == 0 ? "rice-ripe" : "rice";
                    float w = (float)(2 * p.HalfW) - 2.4f, d = (float)(2 * p.HalfD) - 2.2f, y = (float)p.Level + 0.1f;
                    if (k % 4 == 1) foreach (int side in new[] { -1, 1 }) _kit.Flat(crop, new Vector3((float)p.X + side * (w * 0.25f + 0.45f), y, (float)p.Z), w * 0.5f - 0.9f, d, 0f);
                    else _kit.Flat(crop, new Vector3((float)p.X, y, (float)p.Z), w, d, 0f);
                }
            }
            _kit.Begin("Landscape paddy rice", low: true, cast: false);
            foreach (PlaceWater.Paddy p in Plan.Paddies)
            {
                if (!p.Rice) continue;
                float y = (float)p.Level - 0.04f;
                // (next17: the web's own planting (props/pearlriver.js paddies): a clump every 0.6 m each way, each a cone 0.07 m round, 1.6 times that across,
                // 0.34 m high, 0.8 to 1.3 of it. Rows 0.6 m apart with a clump every 0.35 m of 0.2 by 0.5 m cones on four sides stood the near rice as stiff
                // green saw-toothed hedges where the page's are soft tufts)
                for (double u = -p.HalfW + 0.4; u < p.HalfW - 0.3; u += RiceStep)
                    for (double v = -p.HalfD + 0.4; v < p.HalfD - 0.3; v += RiceStep)
                    {
                        float scale = 0.8f + 0.5f * (float)R();
                        var foot = new Vector3((float)(p.X + u + (R() - 0.5) * 0.1), y, (float)(p.Z + v + (R() - 0.5) * 0.1));
                        _kit.Cone("rice-plant", foot, RiceRadius * scale, RiceHeight * scale, 6);
                    }
            }
            // (the rice's blades turned to the sky, as the wood's foliage: lit as leaves, not as dark cones)
            Shader forest = Shader.Find("Hacs/Showcase/Forest");
            if (forest != null) _kit.MaterialOf("rice-plant", forest).SetFloat("_Foliage", 0.7f);
            _kit.Build(_root.transform);
        }

        /// <summary>(next17) A rice clump's cone: its radius and height (m) before its 0.8 to 1.3 (the web's 0.07 x 1.6 and 0.34).</summary>
        public const float RiceRadius = 0.112f, RiceHeight = 0.34f, RiceStep = 0.6f;

        // (the river's line as a spline, every tenth point a knot at its water's level: the editor's handle on it, for PlaceAuthoring to carve from later)
        private void Spline(PlaceWater.River r)
        {
#if HACS_SPLINES
            var go = new GameObject("Landscape river spline") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(_root.transform, false);
            var container = go.AddComponent<UnityEngine.Splines.SplineContainer>();
            UnityEngine.Splines.Spline spline = container.Spline;
            for (int i = 0; i < r.X.Length; i += 10)
                spline.Add(new UnityEngine.Splines.BezierKnot(new Unity.Mathematics.float3((float)r.X[i], (float)r.Level[i], (float)r.Z[i])), UnityEngine.Splines.TangentMode.AutoSmooth);
#endif
        }

        // ---- the trees and rocks in the Terrains' own store

        /// <summary>The kinds' reference heights (m): a tree instance's heightScale is its height over its kind's.</summary>
        public static float RefHeight(PlaceScatter.Kind kind) { double[] h = PlaceScatter.Heights[(int)kind]; return (float)((h[0] + h[1]) / 2); }

        // (the prototypes, one a kind in PlaceScatter.Kind's order: a hidden holder with the kind's model's mesh, which Unity's tree store asks for. Unity does not draw
        // them: the Terrains' drawTreesAndFoliage is off and the stage draws the instances itself)
        private static GameObject _holders;

        private static TreePrototype[] Prototypes()
        {
            if (_holders == null)
            {
                _holders = new GameObject("Place landscape tree prototypes") { hideFlags = HideFlags.HideAndDontSave };
                _holders.SetActive(false);
            }
            var kinds = (PlaceScatter.Kind[])Enum.GetValues(typeof(PlaceScatter.Kind));
            var prototypes = new TreePrototype[kinds.Length];
            for (int k = 0; k < kinds.Length; k++)
            {
                Transform held = _holders.transform.Find(kinds[k].ToString());
                if (held == null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = kinds[k].ToString();
                    go.hideFlags = HideFlags.HideAndDontSave;
                    UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                    // (12-21: a holder with a LODGroup is a mesh tree to the Terrain: no "must use Nature/Soft Occlusion" warning, no billboard shader asked for)
                    var lods = go.AddComponent<LODGroup>();
                    lods.SetLODs(new[] { new LOD(0.01f, new Renderer[] { go.GetComponent<Renderer>() }) });
                    go.transform.SetParent(_holders.transform, false);
                    held = go.transform;
                }
                prototypes[k] = new TreePrototype { prefab = held.gameObject };
            }
            return prototypes;
        }

        /// <summary>Write the things into the Terrains' treeInstances: the near Terrain's inside its square, the far one's beyond; Unity's own tree draw kept off.</summary>
        public static void Write(List<PlaceScatter.Thing> things, Terrain near, Terrain far)
        {
            var nearList = new List<TreeInstance>();
            var farList = new List<TreeInstance>();
            foreach (PlaceScatter.Thing t in things)
            {
                var p = new Vector3((float)t.X, 0f, (float)t.Z);
                Terrain on = near != null && Within(near, p) ? near : far;
                if (on == null || !Within(on, p)) continue;
                Vector3 o = on.GetPosition(), s = on.terrainData.size;
                float scale = (float)t.Height / RefHeight(t.Kind);
                var instance = new TreeInstance
                {
                    prototypeIndex = (int)t.Kind, position = new Vector3((p.x - o.x) / s.x, 0f, (p.z - o.z) / s.z), heightScale = scale, widthScale = scale,
                    rotation = (float)(t.Turn * Math.PI / 180), color = Color.white, lightmapColor = Color.white,
                };
                (on == near ? nearList : farList).Add(instance);
            }
            foreach ((Terrain terrain, List<TreeInstance> list) in new[] { (near, nearList), (far, farList) })
            {
                if (terrain == null) continue;
                try
                {
                    terrain.terrainData.treePrototypes = Prototypes();
                    terrain.terrainData.SetTreeInstances(list.ToArray(), true);
                }
                catch (Exception e) { Debug.LogWarning("[places] the landscape's trees were not written into " + terrain.name + "'s store: " + e.Message); }
                terrain.drawTreesAndFoliage = false;
                terrain.treeDistance = 0f; terrain.treeBillboardDistance = 0f;
            }
        }

        /// <summary>The things in the Terrains' treeInstances (an authored land's as painted; the stage's as written), back in Unity's frame.</summary>
        public static List<PlaceScatter.Thing> Read(Terrain near, Terrain far)
        {
            var things = new List<PlaceScatter.Thing>();
            int kinds = Enum.GetValues(typeof(PlaceScatter.Kind)).Length;
            foreach (Terrain terrain in new[] { near, far })
            {
                if (terrain == null || terrain.terrainData.treePrototypes.Length != kinds) continue;
                Vector3 o = terrain.GetPosition(), s = terrain.terrainData.size;
                foreach (TreeInstance t in terrain.terrainData.treeInstances)
                {
                    if (t.prototypeIndex < 0 || t.prototypeIndex >= kinds) continue;
                    var kind = (PlaceScatter.Kind)t.prototypeIndex;
                    double x = o.x + t.position.x * s.x, z = o.z + t.position.z * s.z;
                    // (the far Terrain's store under the near square is the near one's: not counted twice)
                    if (terrain == far && near != null && Within(near, new Vector3((float)x, 0, (float)z))) continue;
                    things.Add(new PlaceScatter.Thing { Kind = kind, X = x, Z = z, Height = t.heightScale * RefHeight(kind), Turn = t.rotation * 180 / Math.PI });
                }
                terrain.drawTreesAndFoliage = false;
            }
            return things;
        }

        // ---- the draw (PlacePlants' way: one buffer, a batch a model's submesh and a cell of the land, the Forest shader)

        /// <summary>
        /// (12-21, next16) Past this far from the middle (m) a tree stands as its impostor (ShowcaseForest's crossed cards, baked once at the stand from the tree's whole
        /// far self in its own dressed materials): six triangles in place of thousands, and the far woods read as full crowns, not the thinned selves' speckle.
        /// </summary>
        public static float ImpostorFrom = 200f;
        /// <summary>(12-25) A near round tree's shadow cast by its far self (off: by its own full crown, as before). TO PROVE in the player at Agincourt by its own day.</summary>
        public static bool ShadowFar = true;
        /// <summary>(12-25) Every casting tree's and bush's shadow by a plain dome (off: by its far self or its own crown). Its width, a share of the model's radius. TO PROVE in the player and to see.</summary>
        public static bool ShadowDome = true;
        public static float DomeWide = 0.85f;
        private PlacePlants.Model _domeTree, _domeBush;

        /// <summary>A unit caster: a crown one high and one in radius (a tree's from 0.3 up over a thin trunk, a bush's from the ground), drawn in the shadow pass only.</summary>
        private PlacePlants.Model Dome(bool bush, Shader shader)
        {
            if (bush ? _domeBush != null : _domeTree != null) return bush ? _domeBush : _domeTree;
            const int around = 8, rings = 4;
            var points = new List<Vector3>();
            var corners = new List<int>();
            float from = bush ? 0f : 0.3f, middle = (1f + from) / 2f, half = (1f - from) / 2f;
            for (int r = 0; r <= rings; r++)
                for (int a = 0; a < around; a++)
                {
                    float lat = Mathf.PI * r / rings, lon = 2f * Mathf.PI * a / around;
                    points.Add(new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), middle + half * Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon)));
                }
            for (int r = 0; r < rings; r++)
                for (int a = 0; a < around; a++)
                {
                    int i = r * around + a, j = r * around + (a + 1) % around, k = i + around, l = j + around;
                    corners.AddRange(new[] { i, j, k, j, l, k });
                }
            if (!bush)
            {
                int b = points.Count;
                const float trunk = 0.05f;
                points.AddRange(new[] { new Vector3(-trunk, 0f, 0f), new Vector3(trunk, 0f, 0f), new Vector3(trunk, from + 0.1f, 0f), new Vector3(-trunk, from + 0.1f, 0f),
                    new Vector3(0f, 0f, -trunk), new Vector3(0f, 0f, trunk), new Vector3(0f, from + 0.1f, trunk), new Vector3(0f, from + 0.1f, -trunk) });
                corners.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3, b + 4, b + 5, b + 6, b + 4, b + 6, b + 7 });
            }
            var mesh = new Mesh { name = bush ? "bush shadow dome" : "tree shadow dome", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(points);
            mesh.SetTriangles(corners, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var material = new Material(shader) { name = "shadow dome", hideFlags = HideFlags.DontSave, enableInstancing = true };
            material.SetFloat("_Cull", 0f);
            _owned.Add(mesh); _owned.Add(material);
            var model = new PlacePlants.Model { Mesh = mesh, Materials = new[] { material }, Height = 1f, Radius = 1f };
            if (bush) _domeBush = model; else _domeTree = model;
            return model;
        }
        /// <summary>The land's cells (m): each batch is one cell's, so the camera's frustum (and each shadow cascade's) culls the cells it does not see.</summary>
        public static float CellNear = 128f, CellFar = 320f;
        /// <summary>The small rocks and shrubs stop here (m): a few pixels farther out.</summary>
        public static float SmallTo = 320f;
        /// <summary>The impostors' tint (0..1): their baked crowns read pale and minty beside the meshes, which shade themselves.</summary>
        public static float ImpostorShade = 1f;   // (final: 1, was 0.85. Proven live at the meadow's wide view with ImpostorFrom 5000: the near-black wood beside the lime copse was the cards past 200 m from the floor, darkened, against whole trees brightened; the two brought to one tone)
        /// <summary>(live5) The far woods stood past the planted trees (PlaceScatter.FarWoods), batched in cells <see cref="CellFarthest"/> m across past the scatter's reach.</summary>
        public static bool FarWoods = true;
        public static float CellFarthest = 1600f;

        private readonly Dictionary<string, PlacePlants.Model> _impostors = new Dictionary<string, PlacePlants.Model>();

        private System.Collections.IEnumerator DrawSteps(Func<double, double, double> height)
        {
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            if (shader == null || ShowcaseForest.Load == null || Things.Count == 0) yield break;
            Shader impostorShader = PlaceLookApplier.Tier == PlaceTier.Phone ? null : Shader.Find("Hacs/Showcase/ForestImpostor");
            using IDisposable held = ShowcaseForest.HoldModelBytes();
            var look = new ForestLook();
            ShowcaseTuning.Apply("forest", look);
            LandPlace land = PlaceGround.CoverLand(Plan.Key) ?? PlaceGround.DressedLand(Plan.Key, Plan.Family);
            Color rock = PlaceGround.ColoursOf(land)[3];
            // (final: a dry ground's stones are its own gravel grown large: warmed and lit as the ground is and half way to its soil's colour. The land's dark
            // rock, untouched, stood as black lumps on the steppe's pale ground from the wide views)
            if (PlaceLookApplier.WeatherLook(Plan.Key) is PlaceWeatherLook dryLook && dryLook.Pebbles > 0f)
                rock = PlaceLookApplier.Warmed(Plan.Key, Color.Lerp(rock, PlaceGround.ColoursOf(land)[2], 0.55f));
            float snow = SnowOn(Plan);
            var lists = new Dictionary<string, (PlacePlants.Model model, bool cast, List<Matrix4x4> at)>();
            var shadowOnly = new HashSet<string>();
            _shade = new PlaceTreeShade(height);
            var bands = new long[4];
            PlacePlants.Model[] SetOf(string specs, PlaceScatter.Kind thing, int source)
            {
                // (the meadow's variants: a source under 0 is one of the recipe's own kinds (KindOf), each with models of its own)
                string name = specs + "/" + thing + (source < 0 ? "~" + source : "");
                if (_models.TryGetValue(name, out PlacePlants.Model[] set)) return set;
                using var lap = LoadLap.Time("stands: landscape: models read and dressed");
                TreeKind kind = KindOf(source);
                Color leaf = PlaceGround.Hex(kind.Leaf[0]), leaf2 = PlaceGround.Hex(kind.Leaf[Math.Min(1, kind.Leaf.Length - 1)]), bark = PlaceGround.Hex(kind.Bark);
                Action<Material> dress = thing >= PlaceScatter.Kind.Rock ? m => PlacePlants.Stone(m, rock)
                    : thing == PlaceScatter.Kind.Shrub ? m => PlacePlants.Leafy(m, look, PlacePlants.LowLeaf(Plan.Key, leaf), PlacePlants.LowLeaf(Plan.Key, leaf2))   // (desert 4: dried under a finish that asks it)
                    : (Action<Material>)(m => PlacePlants.Tree(m, look, leaf, leaf2, bark));
                // (a mixed wood's kind: one shape of its own a kind, so the wood's draws stay about as many as one kind's three)
                PlacePlants.Model[] made = specs.StartsWith("round") ? PlaceRoundTree.Models(specs.StartsWith("round-bush") ? Bush(kind) : specs.StartsWith("round-young") ? Sapling(kind) : kind, specs.EndsWith("@far"), shader, look, leaf, leaf2, bark, _owned,
                        source < 0 && source > ShrubOwn ? 1 : 0, source < 0 ? -source * 101 : 0)
                    : PlacePlants.ModelsOf(shader, specs, dress, _owned);
                if (snow > 0f && thing < PlaceScatter.Kind.Rock)
                    foreach (PlacePlants.Model m in made) foreach (Material material in m.Materials) if (material != null) material.SetFloat(SnowId, snow);
                return _models[name] = made;
            }
            long since = LoadLap.Now;
            int put = 0;
            foreach (PlaceScatter.Thing t in Things)
            {
                if (++put % 500 == 0) LoadSteps.Mark(0.84f + 0.08f * put / Things.Count);
                // (38 thousand of them: some a frame, while a card is watched)
                if ((LoadLap.Now - since) * 1000 > 20 * System.Diagnostics.Stopwatch.Frequency) { yield return "landscape: trees and rocks set out"; since = LoadLap.Now; }
                var at = new Vector3((float)t.X, (float)height(t.X, t.Z), (float)t.Z);
                float far = new Vector2(at.x, at.z).magnitude;
                int pick = (int)(Math.Abs(t.X * 7.13 + t.Z * 3.71) * 10.0);
                bool tree = t.Kind <= PlaceScatter.Kind.Young;
                bool card = tree && impostorShader != null && far > ImpostorFrom;
                string specs = card ? Whole(t.Kind) : Specs(t.Kind, far, pick, out _);
                if (specs == null) continue;
                Source(t.Kind, out int source);
                if (specs.StartsWith("round-young")) source = Plan.Recipe.BroadSource;
                // (the meadow's variants: in a mixed wood each broad-leaved tree and sapling is one of its kinds, by where it stands)
                if (Plan.Recipe.BroadMix != null && specs.StartsWith("round") && (t.Kind == PlaceScatter.Kind.Broad || specs.StartsWith("round-young")))
                {
                    int[] shares = Plan.Recipe.BroadShares;
                    int slot = (int)(Math.Abs(t.X * 3.37 + t.Z * 5.91) * 7.0);
                    source = -1 - (shares != null && shares.Length > 0 ? shares[slot % shares.Length] : slot % Plan.Recipe.BroadMix.Length);
                }
                PlacePlants.Model[] set = SetOf(specs, t.Kind, source);
                if (set.Length == 0) continue;
                int one = pick % set.Length;
                PlacePlants.Model model = set[one];
                string name = specs + "/" + t.Kind + (source < 0 ? "~" + source : "") + "#" + one;
                if (card)
                {
                    if (!_impostors.TryGetValue(name, out PlacePlants.Model cards))
                    {
                        using var lap = LoadLap.Time("stands: landscape: impostors baked");
                        (Mesh mesh, Material material) = ShowcaseForest.BakeImpostor(model.Mesh, model.Materials, impostorShader, look, _owned);
                        // (the cards miss the crown's own shade inside it, which the whole tree's needles give: darkened to the meshes' tone beside them, a little varied)
                        material.SetColor("_Tint", new Color(ImpostorShade, ImpostorShade, ImpostorShade));
                        material.SetColor("_Tint2", new Color(ImpostorShade * 0.8f, ImpostorShade * 0.82f, ImpostorShade * 0.8f));
                        if (snow > 0f) material.SetFloat(SnowId, snow);
                        _impostors[name] = cards = new PlacePlants.Model { Mesh = mesh, Materials = new[] { material }, Height = model.Height, Radius = model.Radius };
                    }
                    model = cards;
                    name += "@cards";
                }
                bool rockish = t.Kind >= PlaceScatter.Kind.Rock;
                float scale = rockish ? (float)t.Height : Mathf.Clamp((float)t.Height / Mathf.Max(0.1f, model.Height), 0.4f, 2.2f);
                bool cast = far < ShadowTo;
                float size = far < MidTo ? CellNear : far < 1500f ? CellFar : CellFarthest;
                // (12-25, Agincourt by its own day at 20 ms a frame against 13 at noon: at a low sun the woods' near trees are drawn into every shadow cascade, 6.4 of
                // the 7.6 ms by the player's runs with ShadowTo. A near round tree casts by its far self (fewer cards, a rounder core): the same shadow on the ground)
                // (the second step: the far selves gave 3.8 of the 6.4 ms back. A plain dome as the caster, sixty-four triangles and no leaf card to cut: a crown's
                // shadow at the tree's own width and height, a trunk under it; every casting tree and bush, near and far)
                if (ShadowDome && cast && !card && t.Kind <= PlaceScatter.Kind.Shrub)
                {
                    bool low = t.Kind == PlaceScatter.Kind.Shrub;
                    PlacePlants.Model dome = Dome(low, shader);
                    string shade = (low ? "dome-bush*" : "dome*") + Mathf.FloorToInt(at.x / size) + "," + Mathf.FloorToInt(at.z / size) + "/" + size;
                    if (!lists.TryGetValue(shade, out var domes)) { lists[shade] = domes = (dome, true, new List<Matrix4x4>()); shadowOnly.Add(shade); }
                    float wide = model.Radius * scale * DomeWide, tall = model.Height * scale;
                    domes.at.Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, (float)t.Turn, 0f), new Vector3(wide, tall, wide)));
                    cast = false;
                }
                PlacePlants.Model[] caster = ShadowFar && cast && !card && specs.StartsWith("round") && !specs.EndsWith("@far") ? SetOf(specs + "@far", t.Kind, source) : null;
                if (caster != null && caster.Length > 0)
                {
                    PlacePlants.Model shadow = caster[one % caster.Length];
                    float shadowScale = Mathf.Clamp((float)t.Height / Mathf.Max(0.1f, shadow.Height), 0.4f, 2.2f);
                    string shade = name + "@shadow#" + (one % caster.Length) + "*" + Mathf.FloorToInt(at.x / size) + "," + Mathf.FloorToInt(at.z / size) + "/" + size;
                    if (!lists.TryGetValue(shade, out var shadows)) { lists[shade] = shadows = (shadow, true, new List<Matrix4x4>()); shadowOnly.Add(shade); }
                    shadows.at.Add(Matrix4x4.TRS(at - Vector3.up * 0.05f * shadowScale, Quaternion.Euler(0f, (float)t.Turn, 0f), Vector3.one * shadowScale));
                    cast = false;
                }
                string group = name + (cast ? "+" : "-") + Mathf.FloorToInt(at.x / size) + "," + Mathf.FloorToInt(at.z / size) + "/" + size;
                if (!lists.TryGetValue(group, out var list)) lists[group] = list = (model, cast, new List<Matrix4x4>());
                list.at.Add(Matrix4x4.TRS(at - Vector3.up * 0.05f * scale, Quaternion.Euler(0f, (float)t.Turn, 0f), Vector3.one * scale));
                if (tree) _shade.Add(at, model.Height * scale, model.Radius * scale, 0.62f);
                if (t.Kind == PlaceScatter.Kind.Broad && far < FootReach) Foot(at, scale * model.Height, far, pick);
                int band = card ? 3 : far <= FarTo ? 0 : far <= MidTo ? 1 : 2;
                for (int sub = 0; sub < model.Mesh.subMeshCount; sub++) bands[band] += model.Mesh.GetIndexCount(sub) / 3;
            }
            // (live7, the owner: "at bottom of the tree the transition need to be natural, some bushes as well": a broad tree near enough to see has a skirt at its
            // foot, as a field tree has where the mower and the cattle do not reach: a low bush or two, ferns and long grass clumped round the trunk, darker soil under
            // them (PlaceTreeShade's contact), each tree's own draw of them)
            void Foot(Vector3 at, float tall, float far, int pick)
            {
                Source(PlaceScatter.Kind.Shrub, out int shrubSource);
                Color[] colours = PlaceGround.ColoursOf(land);
                var random = new System.Random(pick * 7 + 3);
                float trunk = Mathf.Max(0.25f, tall * 0.035f);
                void Put(string key, PlacePlants.Model[] set, Vector3 p, float size, bool cast)
                {
                    if (set.Length == 0) return;
                    int one = random.Next(set.Length);
                    PlacePlants.Model m = set[one];
                    float sc = size / Mathf.Max(0.05f, m.Height);
                    string group = key + "#" + one + (cast ? "+" : "-") + Mathf.FloorToInt(p.x / CellFar) + "," + Mathf.FloorToInt(p.z / CellFar) + "/foot";
                    // (in the far cells (CellFar), not the near: the feet's small things in 128 m cells were 230 more draw calls)
                    if (!lists.TryGetValue(group, out var list)) lists[group] = list = (m, cast, new List<Matrix4x4>());
                    list.at.Add(Matrix4x4.TRS(p - Vector3.up * 0.04f * sc, Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f), Vector3.one * sc));
                }
                Vector3 Round(float from, float to)
                {
                    float a = (float)random.NextDouble() * Mathf.PI * 2f, d = Mathf.Lerp(from, to, (float)random.NextDouble());
                    var p = at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    p.y = (float)height(p.x, p.z);
                    return p;
                }
                bool near = far <= FarTo, cast = far < FootShadow;
                int bushes = random.NextDouble() < FootBushShare ? 1 + (random.NextDouble() < 0.4 ? 1 : 0) : 0;
                if (bushes > 0)
                {
                    PlacePlants.Model[] set = SetOf(near ? "round-bush" : "round-bush@far", PlaceScatter.Kind.Shrub, shrubSource);
                    for (int k = 0; k < bushes; k++) Put("foot-bush" + (near ? "" : "@far"), set, Round(trunk * 1.2f, trunk * 1.2f + 1.4f), FootBush * (0.7f + 0.6f * (float)random.NextDouble()), cast);
                }
                if (far > FootSmallTo) return;
                string fern = "fern_02/foot";
                if (!_models.TryGetValue(fern, out PlacePlants.Model[] ferns)) _models[fern] = ferns = PlacePlants.ModelsOf(shader, "fern_02", m =>
                {
                    // (in the land's own grass green, darker, and little light let through: in the shrub's leaf colours, lit through, they glowed a neon green)
                    PlacePlants.Leafy(m, look, PlacePlants.LowLeaf(Plan.Key, colours[0] * FootFernShade), PlacePlants.LowLeaf(Plan.Key, colours[0] * (FootFernShade * 0.8f)));
                    m.SetColor("_Translucency", look.GrassThrough * 0.3f);
                }, _owned);
                for (int k = 0; k < FootFerns; k++) Put(fern, ferns, Round(trunk, trunk + 1.6f), FootFern * (0.7f + 0.6f * (float)random.NextDouble()), cast && far < 60f);
                string grass = "grass/foot";
                if (!_models.TryGetValue(grass, out PlacePlants.Model[] tufts)) _models[grass] = tufts = PlacePlants.ModelsOf(shader, PlacePlants.TuftSpecs(Plan.Key), m =>
                {
                    // (as the ferns: at a tree's foot, in its shade, blades lit through like a meadow's stood neon green)
                    PlacePlants.Blade(m, look, PlacePlants.LowLeaf(Plan.Key, colours[0] * FootGrassShade));
                    m.SetColor("_Translucency", look.GrassThrough * 0.3f);
                }, _owned);
                for (int k = 0; k < FootTufts; k++) Put(grass, tufts, Round(trunk * 0.6f, trunk + 2.2f), FootGrass * (0.7f + 0.6f * (float)random.NextDouble()), false);
            }

            var all = new List<Matrix4x4>();
            foreach (var pair in lists)
            {
                (PlacePlants.Model model, bool cast, List<Matrix4x4> at) = pair.Value;
                var bounds = new Bounds(at[0].GetColumn(3), Vector3.zero);
                float most = 0f;
                foreach (Matrix4x4 m in at) { bounds.Encapsulate(m.GetColumn(3)); most = Mathf.Max(most, m.GetColumn(1).magnitude); }
                bounds.Expand(2f * most * new Vector3(model.Radius, model.Height, model.Radius) + Vector3.one);
                for (int sub = 0; sub < model.Mesh.subMeshCount; sub++)
                {
                    if (sub >= model.Materials.Length || model.Materials[sub] == null || model.Mesh.GetIndexCount(sub) == 0) continue;
                    var block = new MaterialPropertyBlock();
                    block.SetInt("_HacsTuftBase", all.Count);
                    _batches.Add(new Batch { Mesh = model.Mesh, Sub = sub, Material = model.Materials[sub], Count = at.Count, Bounds = bounds, Cast = cast, Only = shadowOnly.Contains(pair.Key), Block = block });
                    if (!shadowOnly.Contains(pair.Key)) Triangles += model.Mesh.GetIndexCount(sub) / 3 * at.Count;
                }
                all.AddRange(at);
            }
            Debug.Log("[places] " + Plan.Key + "'s landscape trees by band (M triangles): to " + FarTo + " m " + (bands[0] / 1e6).ToString("0.00") + ", to " + MidTo + " m " + (bands[1] / 1e6).ToString("0.00")
                + ", beyond " + (bands[2] / 1e6).ToString("0.00") + ", impostors past " + ImpostorFrom + " m " + (bands[3] / 1e6).ToString("0.000") + " (" + _impostors.Count + " baked); " + _batches.Count + " batches");
            if (all.Count == 0) yield break;
            yield return "landscape: its batches";
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (Batch b in _batches) b.Block.SetBuffer("_HacsTufts", _buffer);
            RenderPipelineManager.beginCameraRendering += DrawFor;
        }

        private static readonly int SnowId = Shader.PropertyToID("_Snow");

        /// <summary>(next17) The share of a tree's sky-facing boughs the snow lies on in a snow place (the web's snow towns: pines with snow on their tiers, not dark green
        /// crowns on white ground; by eye).</summary>
        public static float SnowOnTrees = 0.8f;
        /// <summary>(final, Edo pass 3) A garden's pines drawn whole (every needle) within this of the middle (m); 0: none. Set by the stage for the place.</summary>
        public static float GardenWholeTo = 0f;

        /// <summary>(next18) The broad-leaved trees as the page's round crowns (PlaceRoundTree), not Poly Haven's island tree.</summary>
        public static bool RoundCrowns = true;
        /// <summary>(live3) Bushes stood as low round crowns (<see cref="Bush"/>), not the shrub scan; their crown's width, height and the trunk's share.</summary>
        public static bool RoundBushes = true;
        public static float BushWide = 0.75f, BushTall = 0.8f, BushTrunk = 0.004f;
        /// <summary>(live7) A broad tree's foot within <see cref="FootReach"/> m: the share with a bush or two at it and the bushes' height (m), ferns and long grass
        /// tufts (to <see cref="FootSmallTo"/> m) and their heights, the tufts' colour times the land's grass, and how near the foot casts shadows.</summary>
        public static float FootReach = 260f, FootSmallTo = 140f, FootBushShare = 0.7f, FootBush = 1.1f, FootFern = 0.7f, FootGrass = 1.2f, FootGrassShade = 0.9f, FootFernShade = 0.75f, FootShadow = 120f;
        public static int FootFerns = 4, FootTufts = 18;

        /// <summary>A bush of the broad-leaved <paramref name="kind"/>'s leaves: the crown brought down to the ground, a stub of a stem.</summary>
        private static TreeKind Bush(TreeKind kind) => new TreeKind
        {
            Name = kind.Name + " bush", HeightLo = 1.2, HeightHi = 2.4, CrownWide = BushWide, CrownTall = BushTall, CrownAt = BushTall * 0.55, Fork = 0.2,
            Card = kind.Card * 1.6, Trunk = BushTrunk, Boughs = false, Tuft = kind.Tuft, Limbs = Math.Max(3, kind.Limbs), Cards = kind.Cards, Bark = kind.Bark,
            Picture = kind.Picture, Leaf = kind.Leaf, Vary = kind.Vary,
        };

        /// <summary>(live4) A young broad-leaved tree of <paramref name="kind"/>: a third of its height, its crown a little rounder and lower, its stem thin.</summary>
        private static TreeKind Sapling(TreeKind kind) => new TreeKind
        {
            Name = kind.Name + " young", HeightLo = 3.5, HeightHi = 6.5, CrownWide = kind.CrownWide * 1.1, CrownTall = kind.CrownTall * 1.15, CrownAt = kind.CrownAt * 0.95, Fork = kind.Fork,
            Card = kind.Card * 1.5, Trunk = kind.Trunk * 0.9, Boughs = false, Tuft = kind.Tuft, Limbs = Math.Max(4, kind.Limbs - 2), Cards = kind.Cards, Bark = kind.Bark,
            Picture = kind.Picture, Leaf = kind.Leaf, Vary = kind.Vary,
        };

        /// <summary>(live4) A broad-leaved landscape (no pines or firs in the place's recipe): its young trees are young broadleaves, not conifer saplings (the pine
        /// saplings' thinned cards stood as bare white skeletons among the meadow's oaks).</summary>
        private bool Broadleaved => RoundCrowns && Plan.Recipe.Kinds != null && Plan.Recipe.Kinds.Length > (int)PlaceScatter.Kind.Fir
            && Plan.Recipe.Kinds[(int)PlaceScatter.Kind.Pine] + Plan.Recipe.Kinds[(int)PlaceScatter.Kind.Fir] <= 0;

        /// <summary>(next17) The snow on the landscape's trees: <see cref="SnowOnTrees"/> where the place's family is the snow's, else as much as its weather lays (PlaceData.Snow).</summary>
        public static float SnowOn(PlaceLandscape.Plan plan)
        {
            if (plan.Family == PlaceFamilies.Snow) return SnowOnTrees;
            double weather = PlaceLookApplier.Resolve(plan.Key)?.Data?.Snow ?? 0;
            return Mathf.Clamp01((float)weather) * SnowOnTrees;
        }

        // (a tree's whole far self, every needle: what its impostor is baked from)
        private string Whole(PlaceScatter.Kind kind)
        {
            switch (kind)
            {
                case PlaceScatter.Kind.Pine: return "pine_tree_01@_far";
                case PlaceScatter.Kind.Fir: return "fir_tree_01@_far";
                case PlaceScatter.Kind.Broad: return RoundCrowns ? "round" : "island_tree_01@_far";
                default: return Broadleaved ? "round-young@far" : "pine_sapling_medium@_far|fir_sapling_medium@_far";
            }
        }

        /// <summary>(the meadow's variants) The source that stands for the recipe's own underwood (<see cref="PlaceLandscape.Recipe.Shrub"/>); -1 - i is its mixed wood's kind i.</summary>
        private const int ShrubOwn = -1000;

        private TreeKind KindOf(int source) => source >= 0 ? PlantTables.Kinds[source] : source == ShrubOwn ? Plan.Recipe.Shrub : Plan.Recipe.BroadMix[-1 - source];

        // (the source kind whose colours a thing takes: PlantTables.KindNames; the place's own broad-leaved kind and shrub (PlaceLandscape.FromWeb: Canton's camphor,
        // Carrhae's camelthorn), else the source's broadleaf and shrub)
        private void Source(PlaceScatter.Kind kind, out int source)
        {
            switch (kind)
            {
                case PlaceScatter.Kind.Pine: case PlaceScatter.Kind.Fir: case PlaceScatter.Kind.Young: source = 1; break;
                case PlaceScatter.Kind.Broad: source = Plan.Recipe.BroadSource; break;
                case PlaceScatter.Kind.Shrub: source = Plan.Recipe.Shrub != null ? ShrubOwn : Plan.Recipe.ShrubSource; break;
                default: source = 0; break;
            }
        }

        /// <summary>
        /// The models a thing stands as at <paramref name="far"/> m from the middle (ShowcaseForest's manifests: "id", "id@_far", "~n" one needle card in n kept), and the
        /// source kind whose colours it takes (PlantTables.KindNames). A broadleaf stands as Poly Haven's island tree (its leaf cards cut by alpha) in its kind's leaf colours.
        /// </summary>
        private string Specs(PlaceScatter.Kind kind, float far, int pick, out int source)
        {
            Source(kind, out source);
            // (12-21, measured at 500 men: 64M triangles cost 4 ms; the mid and far bands thinned harder)
            string lighter = far <= FarTo ? "" : far <= MidTo ? "~10" : far <= LightTo ? "~32" : "~48";
            string young = far <= FarTo ? "~2" : far <= MidTo ? "~12" : "~32";
            bool whole = far <= WholeTo || (kind == PlaceScatter.Kind.Pine && far <= GardenWholeTo);
            switch (kind)
            {
                case PlaceScatter.Kind.Pine: return whole ? "pine_tree_01" : "pine_tree_01@_far" + lighter;
                case PlaceScatter.Kind.Fir: return whole ? "fir_tree_01" : "fir_tree_01@_far" + lighter;
                // (12-21: Poly Haven's island tree (CC0), the owner's yes: the broadleaf, Canton's camphor and banyan; its far self (27 thousand triangles) near, thinned farther)
                case PlaceScatter.Kind.Broad:
                    // (next18: the page's own round crowns, PlaceRoundTree; the far ones with fewer cards and rounder cores)
                    if (RoundCrowns) return far <= FarTo ? "round" : "round@far";
                    return whole ? "island_tree_01" : "island_tree_01@_far" + (far <= FarTo ? "" : far <= MidTo ? "~4" : far <= LightTo ? "~12" : "~16");
                case PlaceScatter.Kind.Young: return Broadleaved ? (far <= FarTo ? "round-young" : "round-young@far") : "pine_sapling_medium@_far" + young + "|fir_sapling_medium@_far" + young;
                // (live3: a bush as a low round crown on the ground, the trees' own builder: Poly Haven's shrub stood as a few thin bright shoots)
                case PlaceScatter.Kind.Shrub: return far > SmallTo ? null : RoundBushes ? (far <= FarTo ? "round-bush" : "round-bush@far") : "shrub_02";
                case PlaceScatter.Kind.Dead: return far <= FarTo ? "dead_tree_trunk" : null;
                case PlaceScatter.Kind.Rock: return far <= SmallTo ? "rock_moss_set_01" : null;
                default: return far <= LightTo ? "rock_moss_set_01" : null;
            }
        }

        private void DrawFor(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            foreach (Batch b in _batches)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, b.Sub, b.Material, b.Bounds, b.Count, b.Block, b.Only ? ShadowCastingMode.ShadowsOnly : b.Cast ? ShadowCastingMode.On : ShadowCastingMode.Off, !b.Only, 0, camera, LightProbeUsage.Off);
            _shade?.Draw(camera);
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= DrawFor;
            _batches.Clear();
            _buffer?.Release(); _buffer = null;
            _shade?.Dispose(); _shade = null;
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _owned.Clear();
            _models.Clear();
            _impostors.Clear();
            _kit.Dispose();
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            _root = null;
        }
    }
}
