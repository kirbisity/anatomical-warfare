using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Soft ground a foot sinks in (BAKED-PLACE.md section 4, the engine's Soft): the area's middle is this transform's position (under a BakeFloor, the floor's own),
    /// its half sizes and every number as the designer typed them; the baker copies them and never chooses one (a texture is not a softness).
    /// </summary>
    public sealed class BakeSoft : MonoBehaviour
    {
        public double HalfX = 5, HalfZ = 5;
        public double Depth, Firm, Viscosity, Footing, Edge, Water;
        /// <summary>The ground's kind: mud, water, ...</summary>
        public string Surface = "mud";
        /// <summary>Optional texts (empty: absent).</summary>
        public string Shape = "", Murk = "";
        public BakeFlag Bare;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.5f, 0.35f, 0.2f, 0.9f);
            Gizmos.DrawWireCube(transform.position, new Vector3((float)HalfX * 2, 0.05f, (float)HalfZ * 2));
        }
    }
}
