using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// An exact height field (BAKED-PLACE.md section 4, fieldworks `ground`): the field's middle is this transform's position (under a BakeFloor, the floor's own land,
    /// placed relative to the floor), its size, cells and corner heights as written here, copied to the file unchanged. For land that must keep its numbers to the bit
    /// (a land imported from the sim's own data, as the proof places' lie); land a person paints is a Terrain. <see cref="Heights"/> is in the sim's order: corner
    /// (i, j) at i + j (CellsX + 1), i along x, j along the sim's z, which is Unity's -z (the viewer draws the sim's z turned over).
    /// </summary>
    public sealed class BakeHeightField : MonoBehaviour
    {
        public double SizeX = 10, SizeZ = 10;
        public int CellsX = 1, CellsZ = 1;
        public double[] Heights = new double[4];
        /// <summary>Ground.base (the mean the lie took off), only where <see cref="HasBase"/>.</summary>
        public bool HasBase;
        public double Base;

        /// <summary>An imported field's middle as its data had it (the sim's frame, relative to its floor or the root): kept while the transform stands within float
        /// rounding of it, as BakeSolid's source numbers are.</summary>
        public bool HasSourceAt;
        public double SourceAtX, SourceAtZ;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.9f, 0.4f, 0.8f);
            Gizmos.DrawWireCube(transform.position, new Vector3((float)SizeX, 0.05f, (float)SizeZ));
        }
    }
}
