using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>A decal left off a man's clothes for want of a place (ArmourLoft.LayDecal) is written in the log, once: the loft itself names no Unity.</summary>
    internal static class DecalsSaid
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hear() => ArmourLoft.Say = Debug.LogWarning;
    }
}
