using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A subtree the sim never meets (BAKED-PLACE.md section 8: look data stays the viewer's): the baker skips its Terrains and colliders. Put it on set dressing whose
    /// colliders are not walls a body stops at, and on a backdrop Terrain beyond the fought land (a PlaceAuthored root's far Terrain is skipped without it).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BakeLookOnly : MonoBehaviour
    {
    }
}
