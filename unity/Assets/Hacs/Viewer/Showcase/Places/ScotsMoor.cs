using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A moor's plants, stood from the game's own sets (PlacePlants' models on the Forest shader, drawn instanced from one buffer, the wind
    /// in them): moor grass from the straw tufts, dead bracken from the fern in rust, heather from the shrub, low and dark. Where each stands
    /// is the place file's (ScotsPlace.Plants: dense along the trodden way and the brink, thin over the open ground). A stretch drawn dense
    /// has the tuft at half its blades, the thin ground a quarter, each widened (ShowcaseForest.Thin), since a story's camera goes anywhere
    /// and there is no middle to ring them from. Decoration only: nothing here is a solid. No shadows cast.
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

        public int Plants { get; private set; }
        public long Triangles { get; private set; }

        private sealed class Batch { public Mesh Mesh; public int Sub; public Material Material; public int Count; public Bounds Bounds; public MaterialPropertyBlock Block; }
        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        private GraphicsBuffer _buffer;

        public ScotsMoor(IReadOnlyList<ScotsPlant> plants, Func<double, double> north)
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
            var lists = new SortedDictionary<int, List<Matrix4x4>>();
            foreach (ScotsPlant s in plants)
            {
                PlacePlants.Model[] set = sets[Mathf.Clamp(s.Kind, 0, 2)];
                if (set.Length == 0) continue;
                int pick = (int)(Math.Abs(s.X * 7.13 + s.Z * 3.71) * 10.0) % set.Length;
                float tall = (float)s.Tall / Mathf.Max(0.05f, set[pick].Height), across = tall * wide[Mathf.Clamp(s.Kind, 0, 2)];
                int group = (Mathf.Clamp(s.Kind, 0, 2) * 16 + pick) * 2 + (s.Dense ? 1 : 0);
                if (!lists.TryGetValue(group, out List<Matrix4x4> list)) lists[group] = list = new List<Matrix4x4>();
                list.Add(Matrix4x4.TRS(new Vector3((float)s.X, (float)s.Y, (float)north(s.Z)), Quaternion.Euler(0f, (float)s.Turn, 0f), new Vector3(across, tall, across)));
                Plants++;
            }
            var all = new List<Matrix4x4>();
            foreach (KeyValuePair<int, List<Matrix4x4>> pair in lists)
            {
                bool dense = (pair.Key & 1) == 1;
                PlacePlants.Model model = sets[pair.Key / 32][pair.Key / 2 % 16];
                Mesh mesh = ShowcaseForest.Thin(model.Mesh, dense ? 2 : 4, dense ? 1.4f : 1.9f);
                List<Matrix4x4> at = pair.Value;
                var bounds = new Bounds(at[0].GetColumn(3), Vector3.zero);
                float most = 0f;
                foreach (Matrix4x4 m in at) { bounds.Encapsulate(m.GetColumn(3)); most = Mathf.Max(most, Mathf.Max(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude)); }
                bounds.Expand(2f * most * new Vector3(model.Radius, model.Height, model.Radius) + Vector3.one);
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (sub >= model.Materials.Length || model.Materials[sub] == null) continue;
                    var block = new MaterialPropertyBlock();
                    block.SetInt("_HacsTuftBase", all.Count);
                    _batches.Add(new Batch { Mesh = mesh, Sub = sub, Material = model.Materials[sub], Count = at.Count, Bounds = bounds, Block = block });
                    Triangles += mesh.GetIndexCount(sub) / 3 * at.Count;
                }
                all.AddRange(at);
            }
            Debug.Log("[places] a moor: " + Plants + " plants, " + (Triangles / 1e6).ToString("0.00") + "M triangles, " + _batches.Count + " batches");
            if (all.Count == 0) return;
            _buffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _buffer.SetData(all);
            foreach (Batch b in _batches) b.Block.SetBuffer("_HacsTufts", _buffer);
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        private void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView) return;
            foreach (Batch b in _batches)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, b.Sub, b.Material, b.Bounds, b.Count, b.Block, ShadowCastingMode.Off, true, 0, camera, LightProbeUsage.Off);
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
