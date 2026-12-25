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
            Surfaces["dun-dressed"] = Stone("large_sandstone_blocks_01", 0.95f, 0.7f, 0.58f, 1.6f, 0.5f);
            // floors and treads: the same stone trodden grey
            Surfaces["dun-flags"] = Stone("large_sandstone_blocks_01", 0.62f, 0.56f, 0.52f, 2.2f, 0.7f);
            // stone slates: thick, grey-brown, lichened
            Surfaces["dun-slate"] = Stone("sandstone_blocks_05", 0.42f, 0.42f, 0.44f, 1.4f, 0.9f);
            // brick new that winter, its lime still white: another colour and another bond than any wall round it
            Surfaces["dun-brick"] = new Surface("medieval_red_brick", new Color(1.05f, 0.74f, 0.6f), 1.2f, 1f, 1.3f) { Shaded = true };
            Surfaces["dun-bone"] = new Surface("painted_plaster_wall", new Color(0.8f, 0.76f, 0.64f), 1f, 0.8f, 0.4f);
            // embers: a banked fire's dull red, a fifth of a lamp's glow
            Surfaces["dun-ember"] = new Surface(null, new Color(1f, 0.16f, 0.03f), 1f, 1f, 0f) { Glow = 0.3f };
        }
    }
}
