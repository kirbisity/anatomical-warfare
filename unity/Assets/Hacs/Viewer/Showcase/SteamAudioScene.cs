using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The place's solids as Steam Audio's geometry (slice V2): the wood's trunks (each a six-sided post), and the camps' fence, curtains and banners (their own meshes),
    /// handed to Steam Audio's scene when a live bout opens, so that its occlusion, transmission and reflections are of the scene drawn. The wood is built when the bout
    /// opens, so nothing can be exported in the editor: the mesh is made at run time (Steam Audio's own StaticMesh from vertices and triangles) and the scene committed.
    /// Without the package (no STEAMAUDIO_ENABLED) nothing is done and <see cref="State"/> says so.
    /// </summary>
    public static class SteamAudioScene
    {
        /// <summary>What was marked last, for the log and the proof.</summary>
        public static string State = "not marked";
        public static int Triangles, Trunks, CampMeshes;

#if STEAMAUDIO_ENABLED && !UNITY_IOS   // (lane 6: Steam Audio is left out of the iPhone build; its assembly excludes iOS)
        private static SteamAudio.StaticMesh _mesh;
        private static SteamAudio.Scene _scene;

        // (Steam Audio's own presets: wood, and carpet for the camps' cloth)
        private static readonly SteamAudio.Material Wood = new SteamAudio.Material { absorptionLow = 0.11f, absorptionMid = 0.07f, absorptionHigh = 0.06f, scattering = 0.05f, transmissionLow = 0.070f, transmissionMid = 0.014f, transmissionHigh = 0.005f };
        private static readonly SteamAudio.Material Cloth = new SteamAudio.Material { absorptionLow = 0.24f, absorptionMid = 0.69f, absorptionHigh = 0.73f, scattering = 0.05f, transmissionLow = 0.020f, transmissionMid = 0.005f, transmissionHigh = 0.003f };

        /// <summary>The trunks (ShowcaseForest.Posts: x, z in JS axes, radius, low, high) and every mesh under <paramref name="camps"/> as the scene's geometry; the last bout's is taken out first.</summary>
        public static bool Mark(IReadOnlyList<double[]> posts, GameObject camps)
        {
            Clear();
            Triangles = 0; Trunks = 0; CampMeshes = 0;
            if (SteamAudio.SteamAudioManager.Singleton == null || SteamAudio.SteamAudioManager.CurrentScene == null || SteamAudio.SteamAudioManager.Simulator == null) { State = "Steam Audio has no scene or simulator (its manager did not start)"; Debug.LogWarning("[audio] " + State); return false; }
            var vertices = new List<SteamAudio.Vector3>();
            var triangles = new List<SteamAudio.Triangle>();
            var materials = new List<int>();
            // (Steam Audio's axes are right-handed: Unity's z negated)
            void Vertex(Vector3 p) => vertices.Add(new SteamAudio.Vector3 { x = p.x, y = p.y, z = -p.z });
            void Triangle(int a, int b, int c, int material) { triangles.Add(new SteamAudio.Triangle { index0 = a, index1 = b, index2 = c }); materials.Add(material); }
            if (posts != null)
                foreach (double[] p in posts)
                {
                    const int sides = 6;
                    float radius = Mathf.Clamp((float)p[2] * 0.5f, 0.15f, 0.6f), low = (float)p[3], high = (float)p[4];
                    var centre = new Vector3((float)p[0], 0f, -(float)p[1]);
                    int first = vertices.Count;
                    for (int k = 0; k < sides; k++)
                    {
                        float angle = k * Mathf.PI * 2f / sides;
                        var out2 = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                        Vertex(centre + out2 + Vector3.up * low);
                        Vertex(centre + out2 + Vector3.up * high);
                    }
                    for (int k = 0; k < sides; k++)
                    {
                        int a = first + k * 2, b = first + (k + 1) % sides * 2;
                        Triangle(a, b, a + 1, 0);
                        Triangle(b, b + 1, a + 1, 0);
                    }
                    Trunks++;
                }
            if (camps != null)
                foreach (MeshFilter filter in camps.GetComponentsInChildren<MeshFilter>())
                {
                    Mesh mesh = filter.sharedMesh;
                    if (mesh == null || !mesh.isReadable) continue;
                    // (cloth: the curtains and the banners, by what the camps name them; the rest is timber)
                    string name = filter.name.ToLowerInvariant();
                    int material = name.Contains("curtain") || name.Contains("banner") || name.Contains("cloth") || name.Contains("flag") || name.Contains("jinmaku") || name.Contains("nobori") ? 1 : 0;
                    Matrix4x4 world = filter.transform.localToWorldMatrix;
                    int first = vertices.Count;
                    foreach (Vector3 v in mesh.vertices) Vertex(world.MultiplyPoint3x4(v));
                    int[] index = mesh.triangles;
                    for (int k = 0; k + 2 < index.Length; k += 3) Triangle(first + index[k], first + index[k + 1], first + index[k + 2], material);
                    CampMeshes++;
                }
            if (triangles.Count == 0) { State = "no solids to mark"; return false; }
            try
            {
                _scene = SteamAudio.SteamAudioManager.CurrentScene;
                _mesh = new SteamAudio.StaticMesh(SteamAudio.SteamAudioManager.Context, _scene, vertices.ToArray(), triangles.ToArray(), materials.ToArray(), new[] { Wood, Cloth });
                _mesh.AddToScene(_scene);
                SteamAudio.SteamAudioManager.ScheduleCommitScene();
            }
            catch (System.Exception e)
            {
                _mesh = null; _scene = null;
                State = "Steam Audio refused the geometry: " + e.Message;
                Debug.LogWarning("[audio] " + State);
                return false;
            }
            Triangles = triangles.Count;
            State = "Steam Audio geometry: " + Trunks + " trunks and " + CampMeshes + " camp meshes (fence, curtains, banners), " + Triangles + " triangles";
            Debug.Log("[audio] " + State);
            return true;
        }

        /// <summary>The geometry taken out of Steam Audio's scene (the bout is over, or a new one opens).</summary>
        public static void Clear()
        {
            if (_mesh == null) return;
            try
            {
                if (SteamAudio.SteamAudioManager.Singleton != null && _scene != null && ReferenceEquals(SteamAudio.SteamAudioManager.CurrentScene, _scene))
                {
                    _mesh.RemoveFromScene(_scene);
                    SteamAudio.SteamAudioManager.ScheduleCommitScene();
                }
                _mesh.Release();
            }
            catch (System.Exception e) { Debug.LogWarning("[audio] Steam Audio geometry not released: " + e.Message); }
            _mesh = null; _scene = null;
            State = "not marked";
        }
#else
        public static bool Mark(IReadOnlyList<double[]> posts, GameObject camps) { State = "Steam Audio is not in the project"; return false; }
        public static void Clear() { }
#endif
    }
}
