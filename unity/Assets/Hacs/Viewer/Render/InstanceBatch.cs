using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Instances of one mesh, each with a matrix and a colour, drawn in calls of up to 1023 (<see cref="Graphics.DrawMeshInstanced(Mesh,int,Material,Matrix4x4[],int,MaterialPropertyBlock,ShadowCastingMode,bool,int,Camera)"/>).
    /// Add them all, then <see cref="Flush"/>: the arrays are reused every frame, nothing is allocated.
    /// </summary>
    public sealed class InstanceBatch
    {
        public const int MaxPerCall = 1023;
        private static readonly int ColourId = Shader.PropertyToID("_Color");

        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly Matrix4x4[] _matrices = new Matrix4x4[MaxPerCall];
        private readonly Vector4[] _colours = new Vector4[MaxPerCall];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly ShadowCastingMode _shadows;
        private int _count;

        /// <summary>Instances drawn in the last <see cref="Flush"/>es since <see cref="ResetStats"/> and calls made.</summary>
        public int Drawn { get; private set; }
        public int Calls { get; private set; }

        public InstanceBatch(Mesh mesh, Material material, bool castShadows)
        {
            _mesh = mesh;
            _material = material;
            _shadows = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        public void ResetStats() { Drawn = 0; Calls = 0; }

        public void Add(in Matrix4x4 matrix, Color32 colour)
        {
            if (_count == MaxPerCall) Flush();
            DrawTap.Sink?.Rigid(_mesh, 0, matrix, "kit:" + (_material != null ? _material.name : ""));
            _matrices[_count] = matrix;
            _colours[_count] = LookColor.ToLinear(new Vector4(colour.r / 255f, colour.g / 255f, colour.b / 255f, 1f));
            _count++;
        }

        public void Flush()
        {
            if (_count == 0) return;
            _block.SetVectorArray(ColourId, _colours);
            if (DrawParts.Kit) Graphics.DrawMeshInstanced(_mesh, 0, _material, _matrices, _count, _block, _shadows, true);
            Drawn += _count;
            Calls++;
            _count = 0;
        }
    }
}
