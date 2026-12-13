using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A fought floor of a baked place (BAKED-PLACE.md section 4, the engine's Arena): its middle is this transform's position, its half sizes and flags as typed here.
    /// Floors are authored, never inferred from the scene's bounds. BakeHeightField and BakeSoft under it are the floor's own (they replace the place's for this
    /// floor), placed relative to the floor. The floors are baked in the hierarchy's order: the first is the place's default.
    /// </summary>
    public sealed class BakeFloor : MonoBehaviour
    {
        /// <summary>The floor's name: small letters, digits, '-' and '_'.</summary>
        public string Name = "main";
        public double HalfX = 20, HalfZ = 12;
        public BakeFlag Ring, Camps, Forts, Paddies, Storm, Open;

        [Header("Drop (the floor ends in a fall)")]
        public bool HasDrop;
        public double DropAt, DropFloor, DropTo;
        public string DropReason = "";

        [Header("Ride (where riders may go)")]
        public bool HasRide;
        public double[] RideX = new double[0], RideZ = new double[0];
        public double RideEdge;

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(transform.position, new Vector3((float)HalfX * 2, 0.05f, (float)HalfZ * 2));
        }
    }
}
