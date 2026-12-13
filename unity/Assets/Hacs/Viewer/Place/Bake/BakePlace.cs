using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The root of a place scene the baker reads (PARITY D57, unity/Docs~/lead/BAKED-PLACE.md): the place's name as the game knows it and the facts the format holds
    /// about the whole place. Everything under it is baked: Terrains as the place's land, BoxColliders as solids (BakeSolid says their kind), BakeFloor as the fought
    /// floors, BakeSoft as soft ground, BakeHeightField as exact height fields; a BakeLookOnly subtree is the look's alone. Its transform is the place's frame:
    /// no turn and no scale (the baker refuses one). A PlaceAuthored root needs none of this (its land's key and floor are used) unless it holds more.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BakePlace : MonoBehaviour
    {
        /// <summary>The game's name of the place (a world's `place`: field, pyongyangtown, coastFort). Empty: the PlaceAuthored land's key.</summary>
        public string Place = "";
        /// <summary>The ground's kind under foot where nothing else says (surface.js PLACE_SURFACE: grass, earth, sand, stone, snow, mud, wood, tile). Empty: absent.</summary>
        public string Surface = "";
        /// <summary>The terrain's sea level (createTerrain's `sea`), only where <see cref="HasSea"/>.</summary>
        public bool HasSea;
        public double Sea;
    }
}
