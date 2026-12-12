using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A place's own tuning beyond its data (PLAN-PLACES section 5): what its family slice finds the place needs that the data does not say (a few degrees of sun
    /// for a wall's shadow, a stop of exposure). All zero is no change. A family's root has none: it is the family as tuned (PlaceLookResolverTests holds it).
    /// </summary>
    [CreateAssetMenu(menuName = "Hacs/Place look override", fileName = "PlaceLookOverride")]
    public sealed class PlaceLookOverride : ScriptableObject
    {
        public string Key;
        public PlaceOverrideData Data;
    }
}
