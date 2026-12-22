using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A coast's sea (12-22): one level sheet at the coast's own level out to the horizon, on the landscape's water shader, so it is clear over the shelving shore, green and then blue
    /// over the deep, and has no edge of its own where it meets the ground (the bed is the Terrain's: CoastGround). Its foam and its wet shore are CoastPlace's meshes.
    /// </summary>
    public sealed class PlaceSea : IDisposable
    {
        /// <summary>The Mediterranean's water, a sand coast's, the North Sea's. First values, not judged in Unity.</summary>
        public static readonly PlaceLandscapeStage.WaterLook Blue = new PlaceLandscapeStage.WaterLook { Shallow = new Color(0.1f, 0.3f, 0.29f), Deep = new Color(0.008f, 0.06f, 0.11f), DeepAt = 3.2f, Clear = 2.2f, Shore = 0.12f, MinAlpha = 0.25f, Ripple = 0.5f, RippleScale = 3.6f, Rough = 0.1f };
        public static readonly PlaceLandscapeStage.WaterLook Sand = new PlaceLandscapeStage.WaterLook { Shallow = new Color(0.2f, 0.3f, 0.24f), Deep = new Color(0.015f, 0.075f, 0.1f), DeepAt = 2.6f, Clear = 1.4f, Shore = 0.08f, MinAlpha = 0.25f, Ripple = 0.55f, RippleScale = 4.2f, Rough = 0.12f };
        public static readonly PlaceLandscapeStage.WaterLook North = new PlaceLandscapeStage.WaterLook { Shallow = new Color(0.07f, 0.13f, 0.13f), Deep = new Color(0.01f, 0.035f, 0.05f), DeepAt = 2.5f, Clear = 1.2f, Shore = 0.15f, MinAlpha = 0.4f, Ripple = 0.8f, RippleScale = 6f, Rough = 0.14f };

        private GameObject _root;
        private Material _material;
        private Mesh _mesh;

        public static PlaceSea Stand(CoastPlace coast, Transform parent)
        {
            Material material = PlaceLandscapeStage.MakeWater(coast.What == CoastPlace.Plan.Dunnottar ? North : coast.Coast.Shore == CoastGround.Kind.Sand ? Sand : Blue);
            if (material == null) return null;
            const float reach = 4000f;
            const int cells = 40;
            var sea = new PlaceSea { _material = material };
            // (in cells, finer toward the middle, so the fog and the sun's glint are carried by near corners)
            var points = new Vector3[(cells + 1) * (cells + 1)];
            var normals = new Vector3[points.Length];
            var uv = new Vector2[points.Length];
            var triangles = new int[cells * cells * 6];
            float At(int i) { float t = 2f * i / cells - 1f; return Mathf.Sign(t) * t * t * reach; }
            for (int j = 0, k = 0; j <= cells; j++)
                for (int i = 0; i <= cells; i++, k++) { points[k] = new Vector3(At(i), (float)coast.Coast.Sea, At(j)); normals[k] = Vector3.up; uv[k] = new Vector2(points[k].x / 8f, points[k].z / 8f); }
            for (int j = 0, k = 0; j < cells; j++)
                for (int i = 0; i < cells; i++)
                {
                    int a = j * (cells + 1) + i, b = a + cells + 1;
                    triangles[k++] = a; triangles[k++] = b; triangles[k++] = b + 1;
                    triangles[k++] = a; triangles[k++] = b + 1; triangles[k++] = a + 1;
                }
            sea._mesh = new Mesh { name = "Place sea " + coast.Key, hideFlags = HideFlags.DontSave, vertices = points, normals = normals, uv = uv, triangles = triangles };
            sea._mesh.RecalculateBounds();
            sea._root = new GameObject("Place sea " + coast.Key) { hideFlags = HideFlags.DontSave };
            sea._root.transform.SetParent(parent, false);
            sea._root.AddComponent<MeshFilter>().sharedMesh = sea._mesh;
            var renderer = sea._root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
            return sea;
        }

        public void Dispose()
        {
            if (_root != null) UnityEngine.Object.DestroyImmediate(_root);
            if (_mesh != null) UnityEngine.Object.DestroyImmediate(_mesh);
            if (_material != null) UnityEngine.Object.DestroyImmediate(_material);
            _root = null; _mesh = null; _material = null;
        }
    }
}
