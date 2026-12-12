using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// An authored place's land (PlaceAuthored, PARITY D57): its key and family, the fought floor's half sizes it was stood round (the sim's area, centred on the
    /// place's middle; its margin is EnvLie's), and its near and far Terrains' data with where each lies (its corner, m from the floor's middle). What a person
    /// paints is this data; the stage stands it as it is, and makes the ground itself only where a place has none.
    /// </summary>
    public sealed class PlaceAuthoredLand : ScriptableObject
    {
        public string Key, Family;
        public float HalfX, HalfZ;
        public TerrainData Near, Far;
        public Vector3 NearAt, FarAt;
    }
}
