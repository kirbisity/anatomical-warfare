using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The Scottish masonry's surfaces (12-25; ScotsStyle's names), on the coastal fort's scans. First values, not judged in Unity. Dunnottar is built
    /// of its own rock (a brown-red pudding stone, "dun-rubble") and dressed in red sandstone; its roofs were stone slates, grey-brown.
    /// </summary>
    public sealed partial class PlaceKit
    {
        private static void ScotsSurfaces()
        {
            Surface Stone(string map, float r, float g, float b, float tile, float age) =>
                new Surface(map, new Color(r, g, b), tile, 1f, 1.2f) { Shaded = true, Age = age * 0.4f, AgeTint = new Color(0.72f, 0.69f, 0.62f, 1f), MossTint = new Color(0.6f, 0.66f, 0.4f, 1f), DampFrom = 0.32f, DampGain = 2.4f, AgeBroad = 0.25f };
            // dressed red sandstone: corners, margins, copes, steps (paler and redder than the rubble, so a quoin is read at dusk)
            // (editor, by day: 0.95 0.7 0.58 drew every quoin orange, and the coast's "dun-rubble" (a rock scan) drew the walls as red earth with no stone in them)
            Surfaces["dun-dressed"] = Stone("large_sandstone_blocks_01", 0.98f, 0.86f, 0.84f, 2.4f, 0.4f);
            // the walls: coursed rubble of the rock's own stone, grey-brown with a little of its red
            // (editor: the scans are warm and the day's grade warms them more, so the tint leans blue to land on grey-brown. The ashlar scan laid
            // small (large_sandstone_blocks_01 at 1.5 m) repeated as a dark blot every course and went near black; this one reads as coursed stone from
            // a pace to 30 m. Still open: from 40 m the Keep's shadowed faces show level bands some 4.5 m apart, whatever the scan or its size)
            // (the coordinator, at the gate by night: "the scan runs in stripes across whole walls". sandstone_blocks_05 has a dark course every
            // repeat, and a wall 27 m high shows eight of them. The ashlar scan at 3 m, which the dressed stone wears at 2.4 without a stripe,
            // greyer and darker than the dressed. NOT SEEN: written with no editor)
            // (seen at night in the ashlar scan: every block's lower half dark under the sky's fill, in rows: the relief down from 1.5, the broad weathering up so the rows are broken from afar)
            Surfaces["dun-wall"] = new Surface("large_sandstone_blocks_01", new Color(0.62f, 0.6f, 0.62f), 3f, 1f, 0.8f) { Shaded = true, Age = 0.5f, AgeTint = new Color(0.72f, 0.69f, 0.62f, 1f), MossTint = new Color(0.6f, 0.66f, 0.4f, 1f), AgeBroad = 0.8f };
            Surfaces["dun-wall-b"] = new Surface("large_sandstone_blocks_01", new Color(0.58f, 0.57f, 0.6f), 4.1f, 1f, 0.8f) { Shaded = true, Age = 0.5f, AgeTint = new Color(0.7f, 0.68f, 0.62f, 1f), MossTint = new Color(0.6f, 0.66f, 0.4f, 1f), AgeBroad = 0.8f };
            // the living rock, conglomerate: red-brown to grey, never the cracked red earth of "cliff"
            // (no ageing on it: the crag hands its own light and dark down as the vertex shade, which the ageing reads as damp and blackens)
            Surfaces["dun-rock"] = new Surface("Rock030", new Color(0.6f, 0.52f, 0.48f), 4.5f, 1f, 1.5f) { Shaded = true };
            // March turf on a sea rock: olive and yellowed, not a lawn
            Surfaces["dun-turf"] = new Surface("Grass004", new Color(0.46f, 0.39f, 0.27f), 3f, 1f, 1f) { Shaded = true };
            // the havens' strand: wet grey-brown sand with the rock's own pebbles in it
            Surfaces["dun-strand"] = new Surface("gravelly_sand", new Color(0.44f, 0.41f, 0.38f), 3.4f, 0.62f, 1.3f) { Shaded = true };
            // dug or trodden-bare soil, peat
            Surfaces["dun-soil"] = new Surface("Ground054", new Color(0.34f, 0.29f, 0.25f), 3f, 0.8f, 1.2f) { Shaded = true };
            // floors and treads: the same stone trodden grey
            Surfaces["dun-flags"] = Stone("large_sandstone_blocks_01", 0.62f, 0.56f, 0.52f, 2.2f, 0.7f);
            // stone slates: thick, grey-brown, lichened
            Surfaces["dun-slate"] = Stone("sandstone_blocks_05", 0.42f, 0.42f, 0.44f, 1.4f, 0.9f);
            // brick new that winter, its lime still white: another colour and another bond than any wall round it
            Surfaces["dun-brick"] = new Surface("medieval_red_brick", new Color(0.7f, 0.56f, 0.5f), 1.2f, 1f, 1.3f) { Shaded = true, Age = 0.4f, AgeTint = new Color(0.7f, 0.68f, 0.64f, 1f) };   // (editor: 1.05 0.74 0.6 was a fresh red poster in the dark stair; still the one red thing there)
            // a trodden way: wet earth paler than the turf beside it (the kit's "earth" is a black strip at night)
            // (the coordinator: "the path shines like a river": it was smooth (0.6) and pale. Dull mud, a shade over the turf; the water is the puddles')
            Surfaces["dun-path"] = new Surface("Ground054", new Color(0.44f, 0.37f, 0.27f), 2.5f, 1f, 1.4f) { Shaded = true };
            Surfaces["dun-puddle"] = new Surface(null, new Color(0.05f, 0.06f, 0.07f), 1f, 0.08f, 0f) { Water = true };   // (no scan: the plain wet surface, or the kit finds no map and the whole ground is left unbuilt)
            // gorse: black-green, harder and darker than any grass
            Surfaces["dun-gorse"] = new Surface("Grass004", new Color(0.14f, 0.2f, 0.11f), 0.5f, 1f, 1.4f);
            // a leaguer's things in the wet: canvas gone grey (the fort's "tentcloth" shone white in the night), old wicker (its "wicker" was orange)
            Surfaces["dun-canvas"] = new Surface("rough_linen", new Color(0.4f, 0.38f, 0.33f), 1.5f, 1f, 0.6f, true);
            Surfaces["dun-wicker"] = new Surface("weathered_planks", new Color(0.3f, 0.25f, 0.19f), 0.5f, 1f, 1.6f) { Shaded = true };
            Surfaces["dun-bone"] = new Surface("painted_plaster_wall", new Color(0.8f, 0.76f, 0.64f), 1f, 0.8f, 0.4f);
            // embers: a banked fire's dull red, a fifth of a lamp's glow
            Surfaces["dun-ember"] = new Surface(null, new Color(1f, 0.16f, 0.03f), 1f, 1f, 0f) { Glow = 0.3f };
            // the house's (12-25; first values, not judged in Unity): a court's cobbles, small and dark in the wet; iron worked bright by hands; what runs down a wall under a sill
            Surfaces["dun-cobble"] = Stone("sandstone_blocks_05", 0.5f, 0.47f, 0.45f, 1.1f, 0.5f);
            Surfaces["dun-worn"] = new Surface("Rock030", new Color(0.62f, 0.62f, 0.66f), 1f, 0.25f, 0.2f);
            Surfaces["dun-stain"] = new Surface("Ground054", new Color(0.16f, 0.11f, 0.07f), 2f, 0.6f, 0.3f);
        }
    }
}
