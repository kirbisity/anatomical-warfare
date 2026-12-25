// The story's water as the screen draws it, where the simulation has it: the coast's one sheet of sea lifted to the tide (StoryView.WaterLevel; the coast's own ground was made for a sea
// at StoryGround.Sea), creeping as the tide creeps; and a surface on every pool of the place (a cistern). A man wades in what is seen.
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer.Showcase.Places;
using UnityEngine;

namespace Hacs.Player
{
    public sealed class StoryWater : MonoBehaviour
    {
        public string Story;

        private readonly List<Object> _made = new List<Object>();
        private StoryPlace _place;
        private float _level = float.NaN;

        /// <summary>The surface of the water over a point of the picture (world y), or negative infinity where there is none: the sea's by the tide now, a pool's its own.</summary>
        public float SurfaceAt(Vector3 at)
        {
            if (_place == null) return float.NegativeInfinity;
            double x = at.x, z = Hacs.Sim.SimSpace.Z(at.z);
            foreach (StoryBox pool in _place.Pools) if (pool.Holds(x, z, at.y)) return (float)pool.Y[1];
            return !float.IsNaN(_level) && _place.Water != null && _place.Water.Over(x, z) ? _level : float.NegativeInfinity;
        }

        private void Start()
        {
            _place = StoryPlace.Load(DataFolder.Content(), Story);
            for (int i = 0; i < _place.Pools.Count; i++) Pool(_place.Pools[i], i);
        }

        // A still sheet over the pool's box: its rim lies inside the rock round it.
        private void Pool(StoryBox box, int index)
        {
            Material material = PlaceLandscapeStage.MakeWater(new PlaceLandscapeStage.WaterLook
            {
                Shallow = new Color(0.03f, 0.05f, 0.05f), Deep = new Color(0.004f, 0.01f, 0.014f), DeepAt = 1.6f, Clear = 1.1f, Shore = 0.05f, MinAlpha = 0.45f,
            });
            if (material == null) return;
            float hx = (float)box.Size[0] / 2f, hz = (float)box.Size[1] / 2f;
            var mesh = new Mesh
            {
                name = "story pool " + index, hideFlags = HideFlags.DontSave,
                vertices = new[] { new Vector3(-hx, 0, -hz), new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz), new Vector3(hx, 0, -hz) },
                normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
                uv = new[] { new Vector2(-hx / 8f, -hz / 8f), new Vector2(-hx / 8f, hz / 8f), new Vector2(hx / 8f, hz / 8f), new Vector2(hx / 8f, -hz / 8f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            var pool = new GameObject("story pool " + index) { hideFlags = HideFlags.DontSave };
            pool.transform.SetParent(transform, false);
            pool.transform.localPosition = StoryGround.At(box.At[0], box.Y[1], box.At[1]);
            pool.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = pool.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _made.Add(mesh);
            _made.Add(material);
        }

        private void Update()
        {
            StoryView view = StoryHost.Wire.Current;
            if (view == null || view.Story != Story) return;
            _level = view.WaterLevel.HasValue ? (float)view.WaterLevel.Value : float.NaN;
            if (PlaceSea.Current != null && !float.IsNaN(_level)) PlaceSea.Current.Rise = _level - (float)StoryGround.Sea;
        }

        private void OnDestroy()
        {
            if (PlaceSea.Current != null) PlaceSea.Current.Rise = 0f;
            foreach (Object made in _made) if (made != null) Destroy(made);
            _made.Clear();
        }
    }
}
