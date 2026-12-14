using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// A head drawn on its own (the face studio, <see cref="FaceStudio"/>): built from a FACE record as a man drawn in full is, posed with a recorded-style
    /// expression frame (no blinks, no gaze wander), its points and uniforms set as <see cref="HeadRenderer.Drive"/> sets a man's. The same mesh, property
    /// block, face and shader path as the battle's, so a sheet of studio heads shows what a fight's close-up shows.
    /// </summary>
    public sealed partial class HeadRenderer
    {
        public sealed class StudioHead : IDisposable
        {
            internal HeadMesh Head;
            public HeadFace Face { get; internal set; }
            public HeadGeometry Geometry => Head.Geometry;
            public Mesh Mesh => Head.Mesh;
            public MaterialPropertyBlock Block => Head.Block;
            /// <summary>(lane hair) His hair as built, or null.</summary>
            public HairMesh Hair => Head.Hair?.Built;
            /// <summary>(lane hair 3) His skin's colour, for the studio body's neck.</summary>
            public Color32 Skin;

            /// <summary>(lane hair 3) Step the hair's swing for the head at <paramref name="matrix"/> this frame (a tool's moving head).</summary>
            public void Swing(Matrix4x4 matrix, float dt) => SwingHair(Head.Hair, matrix, dt);

            /// <summary>(lane hair 3) The hair's swing now (null: nothing on him swings).</summary>
            public HairSwing HairSwing => Head.Hair?.Swing;

            /// <summary>Settle the face on <paramref name="pose"/> over <paramref name="seconds"/> (60 steps a second, as the replay's frames), then write it to the mesh and block.</summary>
            public void Settle(FaceExprFrame pose, double seconds = 1.5)
            {
                int steps = Math.Max(1, (int)Math.Round(seconds * 60));
                for (int k = 0; k < steps; k++) Face.Step(1.0 / 60, pose);
                ApplyFace(Head, Face, true);
            }

            public void Dispose()
            {
                if (Head?.Mesh == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(Head.Mesh);
                else UnityEngine.Object.DestroyImmediate(Head.Mesh);
                Head.Mesh = null;
                ReleaseHair(Head);
            }
        }

        /// <summary>A studio head for <paramref name="record"/> (a man drawn in full, with his living face), or null without the face data.</summary>
        public StudioHead Studio(FaceRecord record, bool female, double radius, int seed = 1, double? gain = null)
        {
            _data ??= FaceData.Shared();
            if (_data == null || record?.Cast == null) return null;
            HeadGeometry geometry = HeadGeometries.Build(_data, record, female, radius, painted: false, drawn: true);
            HeadMesh head = Make(geometry, record, female, "studio " + record.Cast.FaceId);
            head.Hair = MakeHair(geometry, record, head, "studio " + record.Cast.FaceId);
            var man = new Man { Draws = true, Radius = radius };
            AttachFace(man, head, geometry, seed);
            // (the studio's faces do not blink or wander: a sheet is a still)
            HeadFace face = Gained(new HeadFace(geometry, _data.Skull, seed, blinks: false), gain);
            return new StudioHead { Head = head, Face = face, Skin = record.Cast.Skin };
        }

        /// <summary>(lane hair 3) Draw a plain body under studio heads (neck, shoulders, upper back), so long hair is seen lying on something.</summary>
        public static bool StudioBodyOn;

        private Mesh _bodyMesh;
        private double _bodyRadius;
        private Material _bodySkin, _bodyCloth;
        private MaterialPropertyBlock _bodyBlock;

        /// <summary>
        /// (lane hair 3) The studio's body, in the head's own frame (x forward, y up; symmetric in z) for a head of <paramref name="r"/>: a neck
        /// (submesh 0) from inside the head down into the chest, and a torso (submesh 1) whose top slopes from the neck's foot out to the shoulders
        /// (about 2.2 r under the head's centre, 1.95 r out to each side) and runs down the upper back and chest.
        /// </summary>
        public static Mesh StudioBody(double r)
        {
            float R = (float)r;
            var points = new System.Collections.Generic.List<Vector3>();
            var neck = new System.Collections.Generic.List<int>();
            var torso = new System.Collections.Generic.List<int>();
            const int around = 28, neckRows = 6, torsoRows = 16;
            // the neck
            for (int k = 0; k <= neckRows; k++)
            {
                float y = Mathf.Lerp(-0.45f, -2.1f, k / (float)neckRows) * R;
                for (int i = 0; i <= around; i++)
                {
                    float ph = 2 * Mathf.PI * i / around;
                    points.Add(new Vector3(-0.12f * R + 0.55f * R * Mathf.Cos(ph) * 1.05f, y, 0.55f * R * Mathf.Sin(ph)));
                }
            }
            for (int k = 0; k < neckRows; k++)
                for (int i = 0; i < around; i++)
                {
                    int a = k * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    neck.Add(a); neck.Add(b); neck.Add(c); neck.Add(b); neck.Add(d); neck.Add(c);
                }
            // the torso: rings from the neck's foot out over the shoulders and down
            int start = points.Count;
            for (int k = 0; k <= torsoRows; k++)
            {
                float t = k / (float)torsoRows;
                float out_ = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / 0.32f));
                float spread = 0.42f + 0.58f * out_;
                float y = (t < 0.32f ? -1.62f - 0.58f * (t / 0.32f) : -2.2f - 2.6f * (t - 0.32f) / 0.68f) * R;
                for (int i = 0; i <= around; i++)
                {
                    float ph = 2 * Mathf.PI * i / around;
                    float cx = Mathf.Cos(ph), sz = Mathf.Sin(ph);
                    // (a rounded box: flatter front and back, the shoulders' caps round; the chest a little forward)
                    float px = Mathf.Sign(cx) * Mathf.Pow(Mathf.Abs(cx), 0.8f), pz = Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), 0.7f);
                    float depth = (cx > 0 ? 1.0f : 0.95f) * R;
                    // (the trapezius: the top slopes down toward the shoulder's point)
                    points.Add(new Vector3(-0.15f * R + depth * spread * px, y - 0.18f * R * out_ * pz * pz, 1.95f * R * spread * pz));
                }
            }
            for (int k = 0; k < torsoRows; k++)
                for (int i = 0; i < around; i++)
                {
                    int a = start + k * (around + 1) + i, b = a + 1, c = a + around + 1, d = c + 1;
                    torso.Add(a); torso.Add(b); torso.Add(c); torso.Add(b); torso.Add(d); torso.Add(c);
                }
            // the top's middle closed round the neck
            int middle = points.Count;
            points.Add(new Vector3(-0.15f * R, -1.6f * R, 0));
            for (int i = 0; i < around; i++) { torso.Add(middle); torso.Add(start + i + 1); torso.Add(start + i); }
            var mesh = new Mesh { name = "studio body" };
            mesh.SetVertices(points);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(neck, 0);
            mesh.SetTriangles(torso, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void DrawStudioBody(StudioHead head, Matrix4x4 matrix, Camera camera)
        {
            double r = head.Head.Radius;
            if (_bodyMesh == null || _bodyRadius != r) { _bodyMesh = StudioBody(r); _bodyRadius = r; }
            Shader standard = Shader.Find("Standard");
            if (standard == null) return;
            _bodySkin ??= new Material(standard) { name = "studio neck" };
            _bodyCloth ??= new Material(standard) { name = "studio tunic", color = new Color(0.36f, 0.31f, 0.25f) };
            _bodySkin.SetFloat("_Glossiness", 0.3f);
            _bodyCloth.SetFloat("_Glossiness", 0.05f);
            Color32 skin = head.Skin;
            _bodySkin.color = new Color(skin.r / 255f, skin.g / 255f, skin.b / 255f);
            Graphics.DrawMesh(_bodyMesh, matrix, _bodySkin, 0, camera, 0, null, ShadowCastingMode.On, true);
            Graphics.DrawMesh(_bodyMesh, matrix, _bodyCloth, 0, camera, 1, null, ShadowCastingMode.On, true);
        }

        /// <summary>Draw a studio head at <paramref name="matrix"/> for <paramref name="camera"/> (null: every camera).</summary>
        public void DrawStudio(StudioHead head, Matrix4x4 matrix, Camera camera)
        {
            if (StudioBodyOn) DrawStudioBody(head, matrix, camera);
            Graphics.DrawMesh(head.Mesh, matrix, _full, 0, camera, 0, head.Block, ShadowCastingMode.On, true);
            // (lane hair: the hair at the level the game would draw it for this camera)
            if (camera != null) DrawHair(head.Head.Hair, matrix, PixelsOf(head.Head.Radius, matrix, camera), camera);
            else DrawHair(head.Head.Hair, matrix, HairNearPixels, null);
        }
    }
}
