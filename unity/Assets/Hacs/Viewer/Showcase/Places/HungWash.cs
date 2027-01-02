using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The washing of a place (TownMesh.Hung with Line: a cloth over a rail or a line by its top edge alone): the same cloth as the flags' (FlagCloth) in the same wind, but a mesh and a
    /// renderer of its own in the place's own surface, so that it is lit as the frame it hangs on: by the coals near it, and by a torch that comes by.
    /// </summary>
    public sealed class HungWash : MonoBehaviour
    {
        /// <summary>Beyond this from the eye it stands still (m).</summary>
        public static float Moves = 40f;
        /// <summary>A tile of the surface's scan (m), as the kit's builder lays it (StoneBuilder.Tile).</summary>
        private const float Tile = 2.5f;
        /// <summary>The share of the open wind that comes to it: it hangs breast high in a yard with walls of two metres and a house about it (an estimate). In the whole of it, 4 m/s, it stood out like a flag.</summary>
        public static float Lee = 0.28f;
        private const int Across = 11, Down = 9, Steps = 3, Settle = 60;

        private FlagCloth _cloth;
        private FlagPose _pose;
        private readonly FlagBodies _bodies = new FlagBodies { StaffRadius = 0 };
        private Mesh _mesh;
        private Vector3[] _at, _way;
        private float _clock;

        public static void Hang(Transform parent, TownMesh.Hung h, Material material, int seed)
        {
            var go = new GameObject("washing") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var wash = go.AddComponent<HungWash>();
            go.AddComponent<MeshFilter>().sharedMesh = wash.Make(h, seed);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
        }

        private Mesh Make(TownMesh.Hung h, int seed)
        {
            _cloth = new FlagCloth((float)h.W, (float)h.H, 0, FlagHold.Bar, FlagStuff.Named(h.Stuff), Across, Down, seed);
            _pose = new FlagPose { X = (float)h.Top.X, Y = (float)h.Top.Y, Z = (float)h.Top.Z, DownY = -1, OutX = (float)h.Out.X, OutY = (float)h.Out.Y, OutZ = (float)h.Out.Z };
            _bodies.Ground = _pose.Y - (float)h.H - 10f;
            int n = Across * Down;
            _at = new Vector3[n * 2]; _way = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var colours = new Color32[n * 2];
            var along = new Vector4[n * 2];
            var triangles = new int[(Across - 1) * (Down - 1) * 12];
            for (int p = 0; p < n; p++)
            {
                uv[p] = uv[p + n] = new Vector2(p % Across / (float)(Across - 1) * (float)h.W, p / Across / (float)(Down - 1) * (float)h.H) / Tile;
                colours[p] = colours[p + n] = new Color32(255, 255, 255, 255);
                along[p] = along[p + n] = new Vector4(_pose.OutX, _pose.OutY, _pose.OutZ, -1f);
            }
            for (int j = 0, t = 0; j < Down - 1; j++)
                for (int i = 0; i < Across - 1; i++)
                {
                    int a = j * Across + i, b = a + 1, c = a + Across, d = c + 1;
                    foreach (int k in new[] { a, b, d, a, d, c, a + n, d + n, b + n, a + n, c + n, d + n }) triangles[t++] = k;
                }
            _cloth.Lay(_pose);
            for (int k = 0; k < Settle; k++) _cloth.Step(1f / 30, 1, _pose, Air(k / 30f), _bodies);
            _clock = Settle / 30f;
            _mesh = new Mesh { name = "washing", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            Write();
            _mesh.uv = uv; _mesh.colors32 = colours; _mesh.tangents = along; _mesh.triangles = triangles;
            float reach = (float)(h.W + h.H);
            _mesh.bounds = new Bounds(new Vector3(_pose.X, _pose.Y, _pose.Z), Vector3.one * reach * 2f);
            return _mesh;
        }

        private static FlagAir Air(float time) => new FlagAir { X = (float)ClothWind.AirX * Lee, Z = SimDrawn.Z((float)ClothWind.AirZ) * Lee, Wet = Mathf.Clamp01(FlagCloths.Wet), Frost = Mathf.Clamp01(FlagCloths.Frost), Time = time };

        // Both faces a hair apart, each with the cloth's own normals.
        private void Write()
        {
            _cloth.Renormal();
            int n = Across * Down;
            float[] at = _cloth.At, normal = _cloth.Normal;
            for (int p = 0, q = 0; p < n; p++, q += 3)
            {
                var place = new Vector3(at[q], at[q + 1], at[q + 2]);
                var way = new Vector3(normal[q], normal[q + 1], normal[q + 2]);
                _at[p] = place + way * 0.001f; _way[p] = way;
                _at[p + n] = place - way * 0.001f; _way[p + n] = -way;
            }
            _mesh.vertices = _at;
            _mesh.normals = _way;
        }

        private void LateUpdate()
        {
            float seconds = Mathf.Min(Time.deltaTime, 0.05f);
            Camera view = Camera.main;
            if (_cloth == null || seconds <= 0f) return;
            _clock += seconds;
            if (view != null && (view.transform.position - transform.TransformPoint(new Vector3(_pose.X, _pose.Y, _pose.Z))).sqrMagnitude > Moves * Moves) return;
            if (_cloth.Step(seconds, Steps, _pose, Air(_clock), _bodies)) Write();
        }

        private void OnDestroy() { if (_mesh != null) { if (Application.isPlaying) Destroy(_mesh); else DestroyImmediate(_mesh); } }
    }
}
