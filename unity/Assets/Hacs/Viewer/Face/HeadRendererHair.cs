using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// The heads' hair (lane hair): each head drawn wears its hair cards (<see cref="HairCards"/>), one mesh and one call a man (shadows near only), in
    /// <c>Hacs/Hair</c>. By the head's size on screen: every shell layer and card near (<see cref="HairNearPixels"/>), three layers and the silhouette's
    /// cards further, and the painted scalp alone (the face's shader) under <see cref="HairFarPixels"/>. A crowd man wears his template's hair, instanced.
    /// The points follow the face: each moves with the lattice vertex it was rooted at, so a beard follows the jaw.
    /// </summary>
    public sealed partial class HeadRenderer
    {
        /// <summary>The head's height on screen (pixels) from which the hair is drawn in full, and under which none is drawn (the painted scalp).</summary>
        public const double HairNearPixels = 40, HairFarPixels = 12;

        /// <summary>False: no hair cards (the painted scalp alone, as before lane hair): for before-and-after sheets.</summary>
        public static bool HairCardsOn = true;

        internal sealed class HairDraw
        {
            public Mesh Mesh;
            public MaterialPropertyBlock Block;
            public Vector3[] Points;
            public int[] Anchors;
            public Vector3[] Offsets;
            public int NearTriangles, FarTriangles;
            public HairMesh Built;
            /// <summary>(lane hair 3) The points as the face last placed them (before the swing), each point's swing weight, the head's pendulum.</summary>
            public Vector3[] Base;
            public float[] Weights;
            public HairSwing Swing;
            public bool Swung;
        }

        private Material _hairMaterial;
        private bool _hairLooked;
        private readonly Dictionary<HeadMesh, List<Matrix4x4>> _crowdHairNear = new Dictionary<HeadMesh, List<Matrix4x4>>(), _crowdHairFar = new Dictionary<HeadMesh, List<Matrix4x4>>();

        public int HairCalls { get; private set; }
        public int HairTriangles { get; private set; }

        private Material HairMaterial
        {
            get
            {
                if (_hairLooked) return _hairMaterial;
                _hairLooked = true;
                Material asset = Resources.Load<Material>("HacsHair");
                Shader shader = ShaderLookup.Find("Hacs/Hair");
                if (asset != null && (ShaderLookup.Override == null || shader == asset.shader)) _hairMaterial = new Material(asset);
                else if (shader != null) _hairMaterial = new Material(shader);
                if (_hairMaterial != null) _hairMaterial.enableInstancing = true;
                return _hairMaterial;
            }
        }

        private static readonly int HairColourId = Shader.PropertyToID("_HairColor"), GreyColourId = Shader.PropertyToID("_GreyColor"), HairGreyId = Shader.PropertyToID("_HairGrey"),
            HairSeedId = Shader.PropertyToID("_HairSeed"), VolumeId = Shader.PropertyToID("_Volume");

        /// <summary>His hair for his head (<paramref name="head"/>, built from <paramref name="g"/>): null when he has none to draw.</summary>
        private HairDraw MakeHair(HeadGeometry g, FaceRecord record, HeadMesh head, string name) => MakeHair(HairCardsOf(g, record), g, record, head, name);

        /// <summary>His hair's cards (a pure build: round 14 makes a crowd's on worker threads).</summary>
        private static HairMesh HairCardsOf(HeadGeometry g, FaceRecord record)
        {
            FaceCast cast = record.Cast;
            return HairCards.Build(g, cast.HairStyle, cast.HairLength, cast.FacialHair, HairCards.HelmOf(record), (int)(cast.Detail[0] * 1000) + 7,
                cast.FaceId == null || !cast.FaceId.StartsWith("japanese", StringComparison.Ordinal), record.HelmKind);
        }

        /// <summary>His hair from its cards (<see cref="HairCardsOf"/>): null when he has none to draw.</summary>
        private HairDraw MakeHair(HairMesh built, HeadGeometry g, FaceRecord record, HeadMesh head, string name, bool crowd = false)
        {
            FaceCast cast = record.Cast;
            if (built.Empty) return null;
            int n = built.Count;
            var points = new Vector3[n];
            var normals = new Vector3[n];
            var tangents = new Vector4[n];
            for (int v = 0; v < n; v++)
            {
                Vector3 p = built.Points[v], q = built.Normals[v];
                Vector4 t = built.Tangents[v];
                points[v] = new Vector3(p.x, p.y, SimDrawn.Z(p.z));
                normals[v] = new Vector3(q.x, q.y, SimDrawn.Z(q.z));
                tangents[v] = new Vector4(t.x, t.y, SimDrawn.Z(t.z), 1);
            }
            var mesh = new Mesh { name = "hair " + name, indexFormat = IndexFormat.UInt32 };
            mesh.vertices = points;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.SetUVs(0, built.Uv);
            mesh.SetUVs(1, built.Uv2);
            // (D61: a solid part's vertex colour is its albedo, sRGB (a tie, a ribbon, a band), and goes linear; the cards' colours are data, kept)
            var colours = new List<Color>(built.Colours);
            for (int v = 0; v < colours.Count; v++) if (built.Uv2[v].y == HairMesh.Solid) colours[v] = LookColor.ToLinear(colours[v]);
            mesh.SetColors(colours);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(built.Near, 0, false);
            mesh.SetTriangles(built.Far, 1, false);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand((float)(g.Radius * 0.3));
            mesh.bounds = bounds;
            var draw = new HairDraw { Mesh = mesh, Points = points, Anchors = built.Anchors.ToArray(), NearTriangles = built.NearTriangles, FarTriangles = built.FarTriangles, Built = built };
            draw.Base = (Vector3[])points.Clone();
            float most = 0;
            foreach (float w in built.Swing) most = Mathf.Max(most, w);
            // (only hair with something to swing carries a pendulum: a crop, a bun or a beard's shell does not)
            if (most > 0.01f * (float)g.Radius) { draw.Weights = built.Swing.ToArray(); draw.Swing = new HairSwing(); }
            // each point's offset from the head vertex it moves with (the head's rest points, Unity's axes)
            // (the geometry's, not the mesh's, whose points the face has moved when the hair is made in the fight)
            float[] rest = g.Positions;
            draw.Offsets = new Vector3[n];
            for (int v = 0; v < n; v++)
            {
                int a = draw.Anchors[v] * 3;
                draw.Offsets[v] = a >= 0 && a < rest.Length ? points[v] - new Vector3(rest[a], rest[a + 1], SimDrawn.Z(rest[a + 2])) : Vector3.zero;
            }
            draw.Block = HairBlock(cast, g.Scalp);
            if (crowd)
            {
                // (round 22, the Mono heap) a crowd template's hair is drawn instanced as it was built: no face moves it (FollowFace is a full head's) and
                // it does not swing (SwingHair is a full head's), so its points, their anchors and offsets and the cards' build are let go (90 MB at 510 men)
                draw.Points = draw.Base = draw.Offsets = null;
                draw.Anchors = null;
                draw.Weights = null;
                draw.Swing = null;
                draw.Built = null;
            }
            // (round 20, the showcase look's URP pass only) a bare head's cap stands fuller (Hacs/Hair's _Volume); under any headgear it stays as it is,
            // so nothing pokes through a band, a brim or a helmet
            // (a short cut's a little, a long one's most: _Volume x 2 cm at the outer layer)
            float volume = cast.HairLength == "long" ? 1.2f : cast.HairLength == "medium" ? 0.9f : cast.HairLength == "short" ? 0.5f : 0f;
            draw.Block.SetFloat(VolumeId, HairCards.HelmOf(record) == HairCards.Helm.None ? volume : 0f);
            return draw;
        }

        /// <summary>His hair as it is with nothing on it, its cards made on a worker.</summary>
        private static void UncoverAhead(HeadMesh head)
        {
            var bare = new FaceRecord { HelmKind = "", Cast = head.Record.Cast };
            HeadGeometry geometry = head.Geometry;
            _ = HairStyles.Keys; // (the styles' table made here, before the worker reads it)
            head.UncoveredCards = System.Threading.Tasks.Task.Run(() => HairCardsOf(geometry, bare));
        }

        /// <summary>
        /// Fighter <paramref name="i"/>'s headgear is off him, or on: his hair is cut to what he wears, so a man whose hat was knocked off stood bald to where its brim had been. His whole
        /// hair is made beside the other when his head is (<see cref="UncoverAhead"/>), so it is there in the first frame without the hat. (A crowd man's hair is his template's, with its hat.)
        /// </summary>
        public void Bare(int i, bool off)
        {
            HeadMesh head = i < _men.Length && _men[i] != null && !_men[i].Crowd ? _men[i].Head : null;
            if (head == null || head.Bared == off || head.Geometry == null || head.Record?.Cast == null) return;
            if (off && head.Uncovered == null)
            {
                // (made since his head was, and waited for if it is not done: he is never drawn without it)
                if (head.UncoveredCards == null) UncoverAhead(head);
                try { head.UncoveredCards.Wait(); } catch (AggregateException) { }
                if (head.UncoveredCards.IsFaulted) { Debug.LogException(head.UncoveredCards.Exception); head.Covered = head.Hair; head.Uncovered = head.Hair; }
                else head.Uncovered = MakeHair(head.UncoveredCards.Result, head.Geometry, new FaceRecord { HelmKind = "", Cast = head.Record.Cast }, head, "uncovered");
            }
            if (off) head.Covered = head.Hair;
            head.Hair = off ? head.Uncovered : head.Covered;
            head.Bared = off;
            if ((head.Tuck != null || head.Neck != null) && head.Points != null) head.Mesh.SetVertices(Tucked(head), 0, head.Points.Length);
            FollowFace(head.Hair, head.Points);
        }

        private static MaterialPropertyBlock HairBlock(FaceCast cast, Scalp scalp)
        {
            var block = new MaterialPropertyBlock();
            Color hair = DrawnHair(cast.Paint);
            block.SetColor(HairColourId, hair);
            // (lane hair 2: a touch lighter than the painted scalp's grey, which the shell's own shade darkens, so the two read one tone at a distance)
            block.SetColor(GreyColourId, AgeGrey * 1.12f);
            block.SetFloat(HairGreyId, (float)HairGrey(cast.Age));
            block.SetFloat(HairSeedId, (float)scalp.Seed);
            block.SetFloat("_Hairline", (float)scalp.Hairline);
            block.SetFloat("_Temple", (float)scalp.Temple);
            block.SetFloat("_Sideburn", (float)scalp.Sideburn);
            block.SetFloat("_HairNape", (float)scalp.Nape);
            block.SetFloat("_HairDensity", (float)scalp.Density);
            block.SetFloat("_Crown", (float)scalp.Crown);
            block.SetFloat("_Age", (float)cast.Age);
            return block;
        }

        /// <summary>The hair's points moved with the face's (<paramref name="headPoints"/>: the head's points as the face last wrote them).</summary>
        private static void FollowFace(HairDraw hair, Vector3[] headPoints)
        {
            if (hair == null || headPoints == null || hair.Points == null) return;
            for (int v = 0; v < hair.Points.Length; v++)
            {
                int a = hair.Anchors[v];
                if (a >= 0 && a < headPoints.Length) hair.Base[v] = headPoints[a] + hair.Offsets[v];
            }
            Compose(hair);
        }

        /// <summary>(lane hair 3) The points: where the face put them, each lock's moved by the swing's lean times its weight.</summary>
        private static void Compose(HairDraw hair)
        {
            if (hair.Swing == null || !hair.Swung) System.Array.Copy(hair.Base, hair.Points, hair.Points.Length);
            else
            {
                Vector3 lean = hair.Swing.Lean;
                for (int v = 0; v < hair.Points.Length; v++) hair.Points[v] = hair.Base[v] + lean * hair.Weights[v];
            }
            hair.Mesh.SetVertices(hair.Points, 0, hair.Points.Length);
        }

        /// <summary>(lane hair 3) Whether hair swings (not on the Very Low and Low qualities; a test or a tool may turn it off).</summary>
        public static bool HairSwingOn = true;

        /// <summary>(lane hair 3) Step a head's hair pendulum for its matrix this frame and move its locks; only a head drawn near (the cards) swings.</summary>
        private static void SwingHair(HairDraw hair, Matrix4x4 matrix, float dt)
        {
            if (hair?.Swing == null) return;
            if (!HairSwingOn || !HairSwing.Enabled(QualitySettings.GetQualityLevel()))
            {
                if (hair.Swung) { hair.Swing.Reset(); hair.Swung = false; Compose(hair); }
                return;
            }
            bool moving = hair.Swing.Step(matrix, dt);
            if (moving || hair.Swung)
            {
                hair.Swung = moving;
                Compose(hair);
            }
        }

        /// <summary>Which of the hair's lists a head of <paramref name="pixels"/> on screen draws: 0 near, 1 far, -1 none.</summary>
        public static int HairLevel(double pixels) => !HairCardsOn ? -1 : pixels >= HairNearPixels ? 0 : pixels >= HairFarPixels ? 1 : -1;

        private void DrawHair(HairDraw hair, Matrix4x4 matrix, double pixels, Camera camera)
        {
            if (hair == null || HairMaterial == null) return;
            int level = HairLevel(pixels);
            if (level < 0) return;
            DrawTap.Sink?.Rigid(hair.Mesh, 0, matrix, "hair");
            if (DrawParts.Heads) Graphics.DrawMesh(hair.Mesh, matrix, _hairMaterial, 0, camera, level, hair.Block, level == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off, true);
            HairCalls++;
            HairTriangles += level == 0 ? hair.NearTriangles : hair.FarTriangles;
        }

        private void QueueCrowdHair(HeadMesh head, Matrix4x4 matrix, double pixels)
        {
            if (head.Hair == null) return;
            int level = HairLevel(pixels);
            if (level < 0) return;
            Dictionary<HeadMesh, List<Matrix4x4>> lists = level == 0 ? _crowdHairNear : _crowdHairFar;
            if (!lists.TryGetValue(head, out List<Matrix4x4> list)) lists[head] = list = new List<Matrix4x4>();
            list.Add(matrix);
        }

        private void DrawCrowdHair()
        {
            if (HairMaterial == null) return;
            for (int level = 0; level < 2; level++)
            {
                foreach (KeyValuePair<HeadMesh, List<Matrix4x4>> pair in level == 0 ? _crowdHairNear : _crowdHairFar)
                {
                    List<Matrix4x4> list = pair.Value;
                    for (int from = 0; from < list.Count; from += InstanceBatch.MaxPerCall)
                    {
                        int count = Math.Min(InstanceBatch.MaxPerCall, list.Count - from);
                        list.CopyTo(from, _matrices, 0, count);
                        if (DrawTap.Sink != null) for (int k = 0; k < count; k++) DrawTap.Sink.Rigid(pair.Key.Hair.Mesh, level, _matrices[k], "hair");
                        if (DrawParts.Heads) Graphics.DrawMeshInstanced(pair.Key.Hair.Mesh, level, _hairMaterial, _matrices, count, pair.Key.Hair.Block, ShadowCastingMode.Off, true);
                        HairCalls++;
                        HairTriangles += count * (level == 0 ? pair.Key.Hair.NearTriangles : pair.Key.Hair.FarTriangles);
                    }
                    list.Clear();
                }
            }
        }

        /// <summary>A head's height on screen (pixels) at <paramref name="matrix"/>'s place, for <paramref name="camera"/>.</summary>
        private static double PixelsOf(double radius, Matrix4x4 matrix, Camera camera)
        {
            float tan = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float distance = Mathf.Max(1e-3f, ((Vector3)matrix.GetColumn(3) - camera.transform.position).magnitude);
            return (2 * radius * 1.06) / (2 * distance * tan) * camera.pixelHeight;
        }

        private static void ReleaseHair(HeadMesh head)
        {
            if (head == null) return;
            ReleaseHair(head.Hair);
            if (!ReferenceEquals(head.Covered, head.Hair)) ReleaseHair(head.Covered);
            if (!ReferenceEquals(head.Uncovered, head.Hair)) ReleaseHair(head.Uncovered);
            head.Hair = head.Covered = head.Uncovered = null;
        }

        private static void ReleaseHair(HairDraw hair)
        {
            if (hair?.Mesh == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(hair.Mesh);
            else UnityEngine.Object.DestroyImmediate(hair.Mesh);
        }
    }
}
