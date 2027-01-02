using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A moor's plants, stood from the game's own sets (PlacePlants' models on the Forest shader, drawn instanced from one buffer, the wind
    /// in them): moor grass from the straw tufts, dead bracken from the fern in rust, heather from the shrub, low and dark. Where each stands
    /// is the place file's (ScotsPlace.Plants: dense along the trodden way and the brink, thin over the open ground). The battle grounds
    /// ring their grass round the floor's middle (PlacePlants: whole, then a half, a quarter, a sixth of the blades, each kept blade widened,
    /// ShowcaseForest.Thin, and none past the reach); a story's camera goes anywhere, so here the same rings go round the camera: the plants
    /// stand in squares of <see cref="Square"/> metres, a run of the buffer each, and every frame each square is drawn at the version its
    /// distance from the camera asks (<see cref="Near"/>, <see cref="Mid"/>, harsher than the grounds' own), the grass not at all past <see cref="GrassReach"/>, bracken and
    /// heather (dark masses that shape the hill) to <see cref="ShrubReach"/>. Close by a stretch drawn dense has the tuft at half its blades,
    /// the thin ground a quarter, as it had everywhere before (3.53M triangles for 3,982 plants, however far off). Decoration only: nothing
    /// here is a solid. No shadows cast. NOT SEEN: written with no editor; the reaches are to be judged on a still (a square changes version
    /// whole, which rain and night should hide).
    /// </summary>
    public sealed class ScotsMoor : IDisposable
    {
        /// <summary>March on a sea cliff: bleached moor grass, last year's bracken, heather out of flower.</summary>
        public static Color Grass = new Color(0.5f, 0.45f, 0.3f), Bracken = new Color(0.4f, 0.25f, 0.14f), Heather = new Color(0.2f, 0.17f, 0.15f);
        /// <summary>The wind's sway over the wood's own (a gale off the sea).</summary>
        public static float Sway = 1.8f;
        /// <summary>
        /// (seen at night by a8c7: "the moor's tufts glow bright white, each blade as if unlit, the bracken flat pale-pink sheets". The desert's
        /// white tufts again (PlacePlants.StrawMost, be1c8a08f): a wanted colour goes over a scan by its ratio to the scan's mean, which is mostly
        /// the scan's black ground, so rust over the green fern is several times its red; and the blade let light through, which a night sky's
        /// fill gave back from every side.) The most a tint may scale its scan, by day and by night (grass, bracken, heather), and the share of
        /// the light let through: none at night. NOT SEEN since: written with no editor.
        /// </summary>
        public static float DayMost = 1.0f, NightGrass = 0.5f, NightBracken = 0.45f, NightHeather = 0.4f, DayThrough = 0.25f, NightThrough = 0f;

        // the two tints held to `most` of the scan (their greatest part), the light let through set
        private static void Hold(Material m, float most, Color through)
        {
            foreach (string name in new[] { "_Tint", "_Tint2" })
            {
                Color tint = m.GetColor(name);
                float a = tint.a;
                if (tint.maxColorComponent > most) { tint *= most / tint.maxColorComponent; tint.a = a; m.SetColor(name, tint); }
            }
            m.SetColor("_Translucency", through);
        }

        /// <summary>The side of a square of plants (metres), and how far from the camera (to the square's nearest edge) each version is drawn:
        /// within Near as rich as the moor was; to Mid one blade in MidOneIn; past it one in FarOneIn and every other plant; grass to GrassReach
        /// (the game's grounds keep grass to about 40 m), bracken and heather to ShrubReach. (The whole moor is some hundred paces, most of it
        /// within the reaches of any spot on it, so the far versions are harsher than a battle ground's sixth: a few wide blades a plant.)</summary>
        /// (Read in the editor by a8c7 with Near 5, one in 10 and one in 24: "at most 0.59M triangles round one spot", all directions at once,
        /// about a third of it in any one view. Drawn in since: Near 3.5, one in 14 and one in 28. NOT SEEN.)
        public static float Square = 8f, Near = 3.5f, Mid = 16f, GrassReach = 40f, ShrubReach = 90f;
        public static int MidOneIn = 14, FarOneIn = 28;
        public static float MidWiden = 3.2f, FarWiden = 4.3f;
        /// <summary>(12-25) Bracken and heather beside a grown sward: their mid and far versions (one leaf in so many, each kept one widened by so much). NOT SEEN.</summary>
        public static int ShrubMidOneIn = 4, ShrubFarOneIn = 9;
        public static float ShrubMidWiden = 1.6f, ShrubFarWiden = 2.2f;

        public int Plants { get; private set; }
        /// <summary>The most triangles drawn round any one spot a camera may stand at (every square's middle tried), all directions at once.</summary>
        public long Triangles { get; private set; }

        // a square's plants of one model: a run of the buffer, drawn by one of three meshes (near, mid, far)
        private sealed class Batch { public Mesh[] Meshes; public int Sub; public Material Material; public int Count; public Bounds Bounds; public MaterialPropertyBlock Block; public bool Grass; }
        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private GraphicsBuffer _buffer;

        /// <param name="grass">(12-25) false: the moor grass is left out (a sward grown on the moor's Terrain stands in its place) and bracken and heather
        /// keep more of themselves far off (<see cref="ShrubMidOneIn"/>): thinned to a few blades each widened fourfold, they drew as bent twigs.</param>
        public ScotsMoor(IReadOnlyList<ScotsPlant> plants, Func<double, double> north, bool grass = true)
        {
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            if (plants == null || plants.Count == 0 || shader == null || ShowcaseForest.Load == null) return;
            using IDisposable held = ShowcaseForest.HoldModelBytes();
            var look = new ForestLook();
            ShowcaseTuning.Apply("forest", look);
            look.GrassSway *= Sway; look.GrassShake *= Sway;
            bool night = PlaceHours.Hour == "night";
            Color through = look.GrassThrough * (night ? NightThrough : DayThrough);
            PlacePlants.Model[][] sets =
            {
                PlacePlants.ModelsOf(shader, PlacePlants.StrawTufts, m => { PlacePlants.Blade(m, look, Grass); Hold(m, night ? NightGrass : DayMost, through); }, _owned),
                PlacePlants.ModelsOf(shader, "fern_02", m => { PlacePlants.Leafy(m, look, Bracken, Bracken * 0.8f); Hold(m, night ? NightBracken : DayMost, through); }, _owned),
                PlacePlants.ModelsOf(shader, "shrub_02", m => { PlacePlants.Leafy(m, look, Heather, Heather * 1.25f); Hold(m, night ? NightHeather : DayMost, through); }, _owned),
            };
            // how wide each kind stands for its height, over its model's own
            float[] wide = { 1.5f, 1.3f, 1.6f };
            var lists = new SortedDictionary<(int square, int group), List<Matrix4x4>>();
            foreach (ScotsPlant s in plants)
            {
                if (!grass && s.Kind <= 0) continue;
                PlacePlants.Model[] set = sets[Mathf.Clamp(s.Kind, 0, 2)];
                if (set.Length == 0) continue;
                int pick = (int)(Math.Abs(s.X * 7.13 + s.Z * 3.71) * 10.0) % set.Length;
                float tall = (float)s.Tall / Mathf.Max(0.05f, set[pick].Height), across = tall * wide[Mathf.Clamp(s.Kind, 0, 2)];
                int group = (Mathf.Clamp(s.Kind, 0, 2) * 16 + pick) * 2 + (s.Dense ? 1 : 0);
                var at = new Vector3((float)s.X, (float)s.Y, (float)north(s.Z));
                int square = (Mathf.FloorToInt(at.x / Square) + 4096) * 8192 + Mathf.FloorToInt(at.z / Square) + 4096;
                if (!lists.TryGetValue((square, group), out List<Matrix4x4> list)) lists[(square, group)] = list = new List<Matrix4x4>();
                list.Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, (float)s.Turn, 0f), new Vector3(across, tall, across)));
                Plants++;
            }
            var all = new List<Matrix4x4>();
            long whole = 0;
            foreach (KeyValuePair<(int square, int group), List<Matrix4x4>> pair in lists)
            {
                int group = pair.Key.group;
                bool dense = (group & 1) == 1;
                PlacePlants.Model model = sets[group / 32][group / 2 % 16];
                Mesh[] meshes =
                {
                    ShowcaseForest.Thin(model.Mesh, dense ? 2 : 4, dense ? 1.4f : 1.9f),
                    grass || group / 32 == 0 ? ShowcaseForest.Thin(model.Mesh, MidOneIn, MidWiden) : ShowcaseForest.Thin(model.Mesh, ShrubMidOneIn, ShrubMidWiden),
                    grass || group / 32 == 0 ? ShowcaseForest.Thin(model.Mesh, FarOneIn, FarWiden) : ShowcaseForest.Thin(model.Mesh, ShrubFarOneIn, ShrubFarWiden),
                };
                List<Matrix4x4> at = pair.Value;
                var bounds = new Bounds(at[0].GetColumn(3), Vector3.zero);
                float most = 0f;
                foreach (Matrix4x4 m in at) { bounds.Encapsulate(m.GetColumn(3)); most = Mathf.Max(most, Mathf.Max(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude)); }
                bounds.Expand(2f * most * new Vector3(model.Radius, model.Height, model.Radius) + Vector3.one);
                for (int sub = 0; sub < meshes[0].subMeshCount; sub++)
                {
                    if (sub >= model.Materials.Length || model.Materials[sub] == null) continue;
                    var block = new MaterialPropertyBlock();
                    block.SetInt("_HacsTuftBase", all.Count);
                    _batches.Add(new Batch { Meshes = meshes, Sub = sub, Material = model.Materials[sub], Count = at.Count, Bounds = bounds, Block = block, Grass = group / 32 == 0 });
                    whole += meshes[0].GetIndexCount(sub) / 3 * at.Count;
                }
                all.AddRange(at);
            }
            // the most drawn round one spot: a camera tried at every square's middle, a man's height up
            foreach (Batch from in _batches)
            {
                Vector3 eye = from.Bounds.center;
                long sum = 0;
                foreach (Batch b in _batches)
                    if (Version(b, eye, out Mesh mesh, out int count)) sum += mesh.GetIndexCount(b.Sub) / 3 * count;
                if (sum > Triangles) Triangles = sum;
            }
            Debug.Log("[places] a moor: " + Plants + " plants in " + _batches.Count + " runs, at most " + (Triangles / 1e6).ToString("0.00") + "M triangles round one spot (" + (whole / 1e6).ToString("0.00") + "M were all drawn near)");
            if (all.Count == 0) return;
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (Batch b in _batches) b.Block.SetBuffer("_HacsTufts", _buffer);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            Vector3 eye = camera.transform.position;
            foreach (Batch b in _batches)
                if (Version(b, eye, out Mesh mesh, out int count))
                    Graphics.DrawMeshInstancedProcedural(mesh, b.Sub, b.Material, b.Bounds, count, b.Block, ShadowCastingMode.Off, true, 0, camera, LightProbeUsage.Off);
        }

        // which version of a run an eye there is shown, and how many of its plants (the first of the run); false: none
        private static bool Version(Batch b, Vector3 eye, out Mesh mesh, out int count)
        {
            float far = Mathf.Sqrt(b.Bounds.SqrDistance(eye));
            mesh = null; count = 0;
            if (far > (b.Grass ? GrassReach : ShrubReach)) return false;
            int ring = far < Near ? 0 : far < Mid ? 1 : 2;
            mesh = b.Meshes[ring];
            count = ring == 2 ? (b.Count + 1) / 2 : b.Count;
            return mesh != null && b.Sub < mesh.subMeshCount && count > 0;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            _batches.Clear();
            _buffer?.Release(); _buffer = null;
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _owned.Clear();
        }
    }
}
