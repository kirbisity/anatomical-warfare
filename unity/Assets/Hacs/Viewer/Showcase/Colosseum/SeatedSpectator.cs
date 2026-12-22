using System;
using Hacs.Sim;
using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// A spectator for the Colosseum's stands made from the game's own body (lane 4): a body record lofted at the crowd's detail (<see cref="LoftBody.Build"/>,
    /// lowDetail), posed on the CPU (<see cref="Skinning.Pose"/>) sitting on the bench (hands on the knees), sitting with the right arm up, or standing, and frozen
    /// into a mesh for instancing. Its colours are a four-texel palette's (cloth, skin, hair, the belt and shoes), each vertex's by the skin part it lies on:
    /// the tunic over the trunk, upper arms and thighs, the draped toga's fold over the left forearm too; bare shins, forearms, neck and face; hair on the crown.
    /// Feet at y = 0 (seated: on the tread below the bench, the seat a shank above), facing +z.
    /// </summary>
    public static class SeatedSpectator
    {
        public const int Seated = 0, Standing = 1, Cheering = 2;
        /// <summary>The palette's texels, left to right: u at their middles.</summary>
        public const int ClothTexel = 0, SkinTexel = 1, HairTexel = 2, BeltTexel = 3, Texels = 4;

        /// <summary>A copy of <paramref name="like"/>'s lengths and girths (no armour, no face, no baked base): <paramref name="scale"/> on the lengths, the sex given.</summary>
        public static BodyRecord BodyLike(BodyRecord like, bool female, double scale, double girth)
        {
            var body = new BodyRecord { Flags = female ? BodyRecord.Female : 0, HeightM = like.HeightM * scale, NeckIndex = like.NeckIndex };
            for (int i = 0; i < BodyRecord.LengthCount; i++) body.Lengths[i] = like.Lengths[i] * scale;
            for (int s = 0; s < BodyRecord.SegmentCount; s++)
            {
                body.Segments[s * 4] = like.Segments[s * 4] * scale * girth;
                body.Segments[s * 4 + 1] = like.Segments[s * 4 + 1] * scale * Math.Min(1.0, girth);
                body.Segments[s * 4 + 2] = like.Segments[s * 4 + 2];
                body.Segments[s * 4 + 3] = like.Segments[s * 4 + 3] * girth;
            }
            return body;
        }

        /// <summary>The fifteen particles of <paramref name="pose"/>: the body's forward is +x, its left +z (the rig's frame), the feet at y = 0.</summary>
        public static D3[] Points(BodyRecord body, int pose)
        {
            D3[] p = Rig.BindPoints(body);
            double[] L = body.Lengths;
            if (pose == Standing) return p;
            if (pose == Cheering)
            {
                // standing, the right arm up (the rig's right is -z)
                D3 top = p[P.RShoulder];
                p[P.RElbow] = D3.Add(top, new D3(0.1, L[BodyRecord.UpperArm] * 0.9, -0.1));
                p[P.RHand] = D3.Add(p[P.RElbow], new D3(0.05, L[BodyRecord.ForearmToFist] * 0.95, -0.03));
                return p;
            }
            double thigh = L[BodyRecord.Thigh], shank = L[BodyRecord.Shank] + L[BodyRecord.Ankle], trunk = L[BodyRecord.Trunk];
            double hip = L[BodyRecord.HipSpan] / 2, shoulder = L[BodyRecord.ShoulderSpan] / 2, upper = L[BodyRecord.UpperArm];
            const double lean = 0.06;  // forward, watching
            double seat = shank + 0.03;
            p[P.Pelvis] = new D3(0, seat + 0.02, 0);
            p[P.Neck] = new D3(lean, seat + trunk, 0);
            p[P.Head] = new D3(lean + 0.012 * body.HeightM + 0.02, seat + trunk + L[BodyRecord.NeckToHead], 0);
            for (int s = 0; s < 2; s++)
            {
                double side = s == 0 ? 1 : -1;
                bool left = s == 0;
                double z = side * hip;
                p[left ? P.LHip : P.RHip] = new D3(0, seat + 0.02, z);
                p[left ? P.LKnee : P.RKnee] = new D3(thigh * 0.97, seat + 0.03, z * 1.15);
                // (the lofted skin has no feet: its shin ends at the ankle, so the ankle is set down on the tread, or the legs hang 10 cm over it)
                p[left ? P.LFoot : P.RFoot] = new D3(thigh * 0.97 + 0.06, 0.02, z * 1.2);
                var top = new D3(lean * 0.9, seat + trunk - 0.025 * body.HeightM, side * shoulder);
                p[left ? P.LShoulder : P.RShoulder] = top;
                {
                    // the forearm laid along the thigh, the hand on the knee
                    var hand = new D3(thigh * 0.8, seat + 0.1, z * 1.1);
                    var elbow = D3.Add(top, new D3(0.12, -upper * 0.9, -side * 0.02));
                    p[left ? P.LElbow : P.RElbow] = elbow;
                    p[left ? P.LHand : P.RHand] = hand;
                }
            }
            return p;
        }

        /// <summary>
        /// The spectator's mesh: <paramref name="body"/> lofted for a crowd and posed as <paramref name="pose"/>, in Unity's frame (facing +z), uv into the palette.
        /// <paramref name="draped"/>: the toga's fold over the left forearm is cloth as well.
        /// </summary>
        public static Mesh Build(BodyRecord body, int pose, bool draped, string name, bool simplified = true)
        {
            LoftMesh skin = LoftBody.Build(body, true);
            // (simplified: the game's own far body, the crowd's skin clustered by FarBody (crowdview.js CROWD_VIEW: 10 cm cells), about a sixth of the triangles)
            FarMesh far = simplified ? FarBody.Build(skin, new[] { 1f, 1f, 1f }) : null;
            var rig = new Rig(body);
            var frames = new BoneFrame[Rig.BoneCount];
            rig.BoneFrames(Points(body, pose), frames);
            double[] inverses = Skinning.Inverses(skin.BindFrames);
            var matrices = new float[Rig.BoneCount * 16];
            Skinning.BoneMatrices(frames, inverses, matrices, 0, new double[32]);
            int n = far != null ? far.Vertices : skin.Vertices;
            var positions = new float[n * 3];
            var normals = new float[n * 3];
            if (far != null) Skinning.Pose(far.Positions, far.Normals, far.SkinIndex, far.SkinWeight, n, matrices, 0, positions, normals);
            else Skinning.Pose(skin.Positions, skin.Normals, skin.SkinIndex, skin.SkinWeight, n, matrices, 0, positions, normals);

            // the part each vertex lies on (LoftBody.PartNames: trunk, neck, lUpper, lFore, lThigh, lShin, rUpper, rFore, rThigh, rShin)
            var skinPart = new int[skin.Vertices];
            for (int k = 0; k + 1 < skin.PartStart.Length; k++)
                for (int v = skin.PartStart[k]; v < skin.PartStart[k + 1] && v < skin.Vertices; v++) skinPart[v] = k;
            double crown = double.MinValue;
            for (int v = 0; v < skin.Vertices; v++) if (skinPart[v] == 1) crown = Math.Max(crown, skin.Positions[v * 3 + 1]);
            double hairFrom = crown - body.Lengths[BodyRecord.HeadRadius] * 0.75;
            // each vertex's part and its rest height (a far vertex: the first skin vertex clustered into it)
            var part = new int[n];
            var restY = new double[n];
            var seen = new bool[n];
            for (int v = 0; v < skin.Vertices; v++)
            {
                int to = far != null ? far.ClusterOf[v] : v;
                if (to < 0 || to >= n || seen[to]) continue;
                seen[to] = true; part[to] = skinPart[v]; restY[to] = skin.Positions[v * 3 + 1];
            }

            var vertices = new Vector3[n];
            var unityNormals = new Vector3[n];
            var uv = new Vector2[n];
            for (int v = 0; v < n; v++)
            {
                // the rig's frame (forward +x, left +z) to Unity's facing +z: (x, y, z) -> (-z, y, x)
                vertices[v] = new Vector3(-positions[v * 3 + 2], positions[v * 3 + 1], positions[v * 3]);
                unityNormals[v] = new Vector3(-normals[v * 3 + 2], normals[v * 3 + 1], normals[v * 3]);
                int texel;
                switch (part[v])
                {
                    case 0: case 2: case 4: case 6: case 8: texel = ClothTexel; break;
                    case 3: texel = draped ? ClothTexel : SkinTexel; break;
                    case 1: texel = restY[v] > hairFrom ? HairTexel : SkinTexel; break;
                    default: texel = SkinTexel; break;
                }
                uv[v] = new Vector2((texel + 0.5f) / Texels, 0.5f);
            }
            // the head (the lofted skin ends at the neck: the game draws a man's head apart, and the crowd sat headless): a plain egg on the neck, its crown and back hair
            D3 headAt = Points(body, pose)[P.Head];
            float r = (float)body.Lengths[BodyRecord.HeadRadius];
            var centre = new Vector3(-(float)headAt.Z, (float)headAt.Y - r * 0.3f, (float)headAt.X);
            const int rings = 5, around = 8;
            var headVertices = new List<Vector3>(); var headNormals = new List<Vector3>(); var headUv = new List<Vector2>(); var headTriangles = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float lat = Mathf.PI * (i / (float)rings - 0.5f), y = Mathf.Sin(lat), ring = Mathf.Cos(lat);
                for (int k = 0; k < around; k++)
                {
                    float turn = k * Mathf.PI * 2f / around;
                    var way = new Vector3(Mathf.Sin(turn) * ring, y, Mathf.Cos(turn) * ring);
                    headVertices.Add(centre + new Vector3(way.x * r * 0.82f, way.y * r * 1.12f, way.z * r * 0.95f));
                    headNormals.Add(way);
                    bool hair = way.y > 0.2f || (way.z < 0.1f && way.y > -0.4f);
                    headUv.Add(new Vector2(((hair ? HairTexel : SkinTexel) + 0.5f) / Texels, 0.5f));
                }
            }
            for (int i = 0; i < rings; i++)
                for (int k = 0; k < around; k++)
                {
                    int a0 = n + i * around + k, a1 = n + i * around + (k + 1) % around, b0 = a0 + around, b1 = a1 + around;
                    headTriangles.AddRange(new[] { a0, a1, b0, a1, b1, b0 });
                }
            var allVertices = new List<Vector3>(vertices); allVertices.AddRange(headVertices);
            var allNormals = new List<Vector3>(unityNormals); allNormals.AddRange(headNormals);
            var allUv = new List<Vector2>(uv); allUv.AddRange(headUv);
            vertices = allVertices.ToArray(); unityNormals = allNormals.ToArray(); uv = allUv.ToArray();
            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            if (vertices.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.normals = unityNormals;
            mesh.uv = uv;
            // (the rig's numbers are the sim's and the sim's are Unity's, as the viewer draws its men: three.js's counter-clockwise front read in Unity's
            // left-handed frame is Unity's clockwise front, so the triangles are kept as they are)
            var allTriangles = new List<int>(far != null ? far.Indices : skin.Indices); allTriangles.AddRange(headTriangles);
            int[] triangles = allTriangles.ToArray();
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>The palette for one dye and one complexion (point-filtered, four texels).</summary>
        public static Texture2D Palette(Color cloth, Color skin, Color hair, Color belt)
        {
            var t = new Texture2D(Texels, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(new[] { cloth, skin, hair, belt });
            t.Apply(false, true);
            return t;
        }
    }
}
