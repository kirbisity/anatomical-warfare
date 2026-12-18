using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// mac/figure-export: every mesh the viewer submits for a frame, handed to a listener as it is drawn (null: nobody listens, and each draw site's
    /// check costs a null test). A rigid draw is a mesh's submesh at a matrix; a skinned one (the lofted bodies and armour, skinned on the GPU) a submesh
    /// with the man's bone rows (three float4 rows a bone, the affine part, Unity axes: Hacs/Skinned's _Bones) from his first bone.
    /// </summary>
    public static class DrawTap
    {
        public interface ISink
        {
            void Rigid(Mesh mesh, int submesh, Matrix4x4 matrix, string what);
            void Skinned(Mesh mesh, int submesh, float[] boneRows, int firstBone, string what);
        }

        public static ISink Sink;
    }
}
