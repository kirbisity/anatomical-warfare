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
            return new StudioHead { Head = head, Face = face };
        }

        /// <summary>Draw a studio head at <paramref name="matrix"/> for <paramref name="camera"/> (null: every camera).</summary>
        public void DrawStudio(StudioHead head, Matrix4x4 matrix, Camera camera)
        {
            Graphics.DrawMesh(head.Mesh, matrix, _full, 0, camera, 0, head.Block, ShadowCastingMode.On, true);
            // (lane hair: the hair at the level the game would draw it for this camera)
            if (camera != null) DrawHair(head.Head.Hair, matrix, PixelsOf(head.Head.Radius, matrix, camera), camera);
            else DrawHair(head.Head.Hair, matrix, HairNearPixels, null);
        }
    }
}
