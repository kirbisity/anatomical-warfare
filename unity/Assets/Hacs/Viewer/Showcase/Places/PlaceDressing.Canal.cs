using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The Jiangnan canal town (12-22), drawn from its plan's solids (CanalTown); its lit windows are the hour's (PlaceHours).</summary>
    public sealed partial class PlaceDressing
    {
        private void Canal()
        {
            CanalTown town = CanalTown.For(Key);
            double lit = PlaceHours.Lit(PlaceLookApplier.Resolve(Key)?.Data);
            foreach (TownPlan.Block block in town.Build(CanalTown.Own(lit))) Kit.Lay(block.Name, block.Mesh, block.Low, block.Cast);
            // (the court lit from its four sides: 9 m of reach from the four lanterns nearest one another left it black)
            // (1-2: and in a storm by day, 0.18: its lanterns light the wet flags)
            if (lit > 0.15) foreach (double[] at in town.Lamps()) Lamp((float)at[0], (float)at[2], new Color(1f, 0.66f, 0.36f), 17f, (float)at[1], share: 1.6f);
            _canalTown = town;
        }

        /// <summary>
        /// (final) The canal's water: dark olive, the town mirrored in it and broken by a breeze's ripples, duckweed drifted along the quays (the Nanxun photograph, aw-reference-images
        /// battlefields/wokou). First it was the kit's smooth sheet, which held only the sky: a pale pavement by day, a navy one by night.
        /// </summary>
        public static readonly PlaceLandscapeStage.WaterLook CanalWater = new PlaceLandscapeStage.WaterLook
        {
            Shallow = new Color(0.016f, 0.034f, 0.02f), Deep = new Color(0.012f, 0.032f, 0.02f), DeepAt = 0.9f, Clear = 0.7f, Shore = 0.02f, MinAlpha = 0.85f, Ripple = 0.3f, RippleScale = 1.5f, Rough = 0.1f,
            SkyGain = 0.36f, Reflect = 0.75f, Mirror = 1f, MirrorFloor = 0.12f, Scum = 1f, ScumWidth = 1.2f, ScumColour = new Color(0.06f, 0.085f, 0.02f), Glint = 0.3f,
        };

        private Mesh _canalMesh;
        private Material _canalMaterial;

        private CanalTown _canalTown;

        private void MakeCanalWater()
        {
            if (_canalTown == null) return;
            _canalMaterial = PlaceLandscapeStage.MakeWater(CanalWater);
            if (_canalMaterial == null) return;
            var at = new List<Vector3>(); var uv = new List<Vector2>(); var bank = new List<Vector2>(); var tris = new List<int>();
            // (a strip from a to b, its banks along its long sides, in lengths of about 10 m so the fog is carried by near corners; each row a bank, the middle, the other bank)
            void Strip(Vector3 a, Vector3 b, float half, bool endA = false, bool endB = false)
            {
                Vector3 way = (b - a).normalized, side = new Vector3(-way.z, 0f, way.x);
                int n = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 10f)), first = at.Count;
                for (int i = 0; i <= n; i++)
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, (float)i / n) + side * (k * half);
                        // (a closed end is a bank too)
                        float d = k == 0 ? half : 0f;
                        if (endA && i == 0 || endB && i == n) d = 0f;
                        at.Add(p); uv.Add(new Vector2(p.x / 8f, p.z / 8f)); bank.Add(new Vector2(d, 0f));
                    }
                for (int i = 0; i < n; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        int c = first + i * 3 + k;
                        // (wound to face up whichever way the strip runs)
                        bool up = Vector3.Cross(at[c + 3] - at[c], at[c + 1] - at[c]).y > 0f;
                        if (up) { tris.Add(c); tris.Add(c + 3); tris.Add(c + 1); tris.Add(c + 1); tris.Add(c + 3); tris.Add(c + 4); }
                        else { tris.Add(c); tris.Add(c + 1); tris.Add(c + 3); tris.Add(c + 1); tris.Add(c + 4); tris.Add(c + 3); }
                    }
            }
            float level = (float)CanalTown.Water, near = -(float)CanalTown.Bank, far = -(float)CanalTown.FarBank, reach = (float)CanalTown.Reach, mid = (near + far) / 2f;
            // (a hand past the quays' faces, so no gap shows at them)
            Strip(new Vector3(-reach, level, mid), new Vector3(reach, level, mid), (near - far) / 2f + 0.05f);
            // (the side canals', either side of it and not under it: two sheets one over the other draw twice)
            foreach (double x in CanalTown.SideCanals)
            {
                Strip(new Vector3((float)x, level, near + 0.05f), new Vector3((float)x, level, reach), (float)CanalTown.SideHalf);
                Strip(new Vector3((float)x, level, -reach), new Vector3((float)x, level, far - 0.05f), (float)CanalTown.SideHalf);
            }
            _canalMesh = new Mesh { name = "Place canal " + Key, hideFlags = HideFlags.DontSave };
            _canalMesh.SetVertices(at); _canalMesh.SetUVs(0, uv); _canalMesh.SetUVs(1, bank); _canalMesh.SetTriangles(tris, 0);
            var normals = new Vector3[at.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            _canalMesh.normals = normals;
            _canalMesh.RecalculateBounds();
            var go = new GameObject("Place canal water") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _canalMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _canalMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbesAndSkybox;
            go.AddComponent<WaterMirror>();
        }
    }
}
