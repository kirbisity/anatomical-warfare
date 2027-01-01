using System;
using Hacs.Viewer.Showcase.Colosseum;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The giwa town kit in PlaceKit (12-22): the surfaces its shapes name, and <see cref="Lay"/>, which puts a pure <see cref="TownMesh"/> (GiwaKit's roofs, houses, walls,
    /// gates, lanterns, rocks and trees) into a piece. New names only: no other place's surface is changed by them.
    /// </summary>
    public sealed partial class PlaceKit
    {
        // (after the field initialisers: the kit's own table stands)
        static PlaceKit()
        {
            var soot = new Color(0.62f, 0.62f, 0.62f, 1f);
            // the roofs: dark grey fired tile, weathered uneven; the ridges' stacked tile a little paler, a gate's plastered white and gone grey
            Surfaces["giwa"] = new Surface("Rock030", new Color(0.4f, 0.41f, 0.43f), 1.4f, 0.8f, 1.1f) { Shaded = true, Age = 0.5f, AgeTint = soot };
            Surfaces["giwa-ridge"] = new Surface("Rock030", new Color(0.5f, 0.5f, 0.51f), 0.9f, 0.85f, 1.2f) { Shaded = true, Age = 0.5f, AgeTint = soot };
            Surfaces["ridge-pale"] = new Surface("painted_plaster_wall", new Color(0.68f, 0.67f, 0.63f), 2f, 1f, 0.7f) { Shaded = true, Age = 0.9f, AgeTint = soot, AgeBroad = 0.8f };
            // the timber: smoke-dark under the eaves; a gate's red columns and green beams (dancheong), dulled by winters
            Surfaces["eavewood"] = new Surface("weathered_planks", new Color(0.36f, 0.29f, 0.23f), 1.4f, 0.95f, 1f) { Shaded = true, Age = 0.4f, AgeTint = new Color(1.15f, 1.12f, 1.08f, 1f) };
            Surfaces["redpost"] = new Surface("weathered_planks", new Color(0.46f, 0.17f, 0.13f), 1.4f, 0.8f, 0.7f) { Shaded = true, Age = 0.5f, AgeTint = new Color(0.8f, 0.78f, 0.76f, 1f) };
            Surfaces["dancheong"] = new Surface("weathered_planks", new Color(0.2f, 0.42f, 0.35f), 1.4f, 0.8f, 0.6f) { Shaded = true, Age = 0.5f, AgeTint = new Color(0.82f, 0.8f, 0.76f, 1f) };
            Surfaces["hanji"] = new Surface("painted_plaster_wall", new Color(0.78f, 0.74f, 0.64f), 2f, 1f, 0.2f);
            // (final: a hanok's wall, the village plaster with its foot damp and grey: the shared one's foot is mossed green, and drew a green hedge along every wall in the snow)
            Surfaces["hanokwall"] = new Surface("painted_plaster_wall", new Color(0.84f, 0.79f, 0.68f), 3f, 1f, 0.6f) { Shaded = true, Age = 0.85f, AgeTint = new Color(0.8f, 0.75f, 0.63f, 1f), MossTint = new Color(0.52f, 0.49f, 0.45f, 1f), DampFrom = 0.19f, DampGain = 3f, AgeBroad = 0.8f };
            // (final: and the rough stone under a wall or a floor, cold grey: the shared rubble is a mossed green, a hedge under every yard wall in the snow)
            Surfaces["coldrubble"] = new Surface("Rock030", new Color(0.66f, 0.66f, 0.66f), 3f, 1f, 1.2f) { Age = 0.7f, AgeTint = new Color(0.6f, 0.59f, 0.57f, 1f) };
            // the stone: cold grey granite, its pale dressed coping, grey brick, and the wall's great rust-stained footing stones
            Surfaces["granite"] = new Surface("large_sandstone_blocks_01", new Color(0.56f, 0.6f, 0.66f), 2.6f, 1f, 1.3f) { Shaded = true, Age = 0.8f, AgeTint = new Color(0.66f, 0.64f, 0.6f, 1f), DampFrom = 0.2f, DampGain = 2.2f, AgeBroad = 0.9f };
            Surfaces["coldgranite"] = new Surface("large_sandstone_blocks_01", new Color(0.82f, 0.85f, 0.9f), 2.6f, 1f, 1.3f) { Shaded = true, MossTint = new Color(0.5f, 0.48f, 0.45f, 1f), Age = 0.8f, AgeTint = new Color(0.66f, 0.64f, 0.6f, 1f), DampFrom = 0.2f, DampGain = 2.2f, AgeBroad = 0.9f };   // (final: Pyongyang's own, paler and with grey moss: the shared one above is left as it was for the other towns)
            Surfaces["granite-pale"] = new Surface("large_sandstone_blocks_01", new Color(0.72f, 0.76f, 0.82f), 3.2f, 1f, 0.9f) { Shaded = true, Age = 0.6f, AgeTint = new Color(0.7f, 0.69f, 0.66f, 1f), AgeBroad = 0.6f };
            Surfaces["coldgranite-pale"] = new Surface("large_sandstone_blocks_01", new Color(0.72f, 0.76f, 0.82f), 3.2f, 1f, 0.9f) { Shaded = true, MossTint = new Color(0.5f, 0.48f, 0.45f, 1f), Age = 0.6f, AgeTint = new Color(0.7f, 0.69f, 0.66f, 1f), AgeBroad = 0.6f };   // (final: Pyongyang's own, paler and with grey moss: the shared one above is left as it was for the other towns)
            Surfaces["greybrick"] = new Surface("sandstone_blocks_05", new Color(0.44f, 0.47f, 0.51f), 1.5f, 1f, 1.2f) { Shaded = true, Age = 0.7f, AgeTint = soot, AgeBroad = 0.9f };
            Surfaces["coldbrick"] = new Surface("sandstone_blocks_05", new Color(0.6f, 0.63f, 0.67f), 1.5f, 1f, 1.2f) { Shaded = true, MossTint = new Color(0.5f, 0.48f, 0.45f, 1f), Age = 0.7f, AgeTint = soot, AgeBroad = 0.9f };   // (final: Pyongyang's own, paler and with grey moss: the shared one above is left as it was for the other towns)
            Surfaces["citystone"] = new Surface("large_sandstone_blocks_01", new Color(1f, 0.98f, 0.95f), 4.6f, 1f, 1.3f) { Shaded = true, Age = 0.7f, AgeTint = new Color(0.8f, 0.74f, 0.66f, 1f), MossTint = new Color(0.78f, 0.78f, 0.76f, 1f), DampFrom = 0.42f, DampGain = 1.8f, AgeBroad = 0.7f };   // (first seen in Unity: the outer face near black in the shade)
            Surfaces["boulder"] = new Surface("Rock030", new Color(0.36f, 0.35f, 0.34f), 2.4f, 1f, 1.6f) { Shaded = true, Age = 0.5f, AgeTint = soot };
            // the trees and a siege's timber
            Surfaces["pinebark"] = new Surface("weathered_planks", new Color(0.5f, 0.31f, 0.23f), 1.2f, 1f, 1.5f);
            Surfaces["needles"] = new Surface("Grass004", new Color(0.17f, 0.24f, 0.16f), 0.7f, 1f, 1.4f) { Shaded = true };
            Surfaces["rustleaf"] = new Surface("Grass004", new Color(1.05f, 0.36f, 0.16f), 0.6f, 1f, 0.6f, true) { Shaded = true };
            Surfaces["log"] = new Surface("weathered_planks", new Color(0.62f, 0.5f, 0.38f), 1.2f, 1f, 1.2f) { Age = 0.5f, AgeTint = soot };
            Surfaces["charred"] = new Surface("weathered_planks", new Color(0.12f, 0.11f, 0.1f), 1.2f, 1f, 1.4f);
            // (12-25, The Last Night: the banners left on the wall after the fire. Linen grey-black with soot and the red one's dye gone dark; no light comes through them)
            Surfaces["sootcloth"] = new Surface("rough_linen", new Color(0.085f, 0.08f, 0.075f), 1.5f, 1f, 0.6f);
            Surfaces["sootred"] = new Surface("rough_linen", new Color(0.15f, 0.035f, 0.03f), 1.5f, 1f, 0.6f);
            Surfaces["onggi"] = new Surface("Rock030", new Color(0.32f, 0.2f, 0.14f), 2f, 0.4f, 0.3f);
            // the canal town (12-22, the Nanxun photographs): lime plaster gone grey in streaks and dark at its feet, small dark tile, oiled timber near black, quay stone and its worn slabs,
            // the moss at the water line; its boats, their matting, its willows and broad trees
            Surfaces["limewash"] = new Surface("painted_plaster_wall", new Color(1.05f, 1.06f, 1.03f), 3f, 1f, 0.7f) { Shaded = true, Age = 0.8f, AgeTint = new Color(0.7f, 0.72f, 0.72f, 1f), MossTint = new Color(0.58f, 0.62f, 0.53f, 1f), DampFrom = 0.22f, DampGain = 5f, AgeBroad = 0.8f };   // (first seen in Unity: near black. Its shade runs the whole height of a wall, so its damp and its broad grime, both tuned for a cottage's foot, lay over all of it)
            Surfaces["wa"] = new Surface("Rock030", new Color(0.27f, 0.28f, 0.29f), 1.2f, 0.75f, 1.1f) { Shaded = true, Age = 0.6f, AgeTint = soot, MossTint = new Color(0.55f, 0.62f, 0.45f, 1f) };
            Surfaces["wa-ridge"] = new Surface("Rock030", new Color(0.33f, 0.34f, 0.35f), 0.9f, 0.8f, 1.2f) { Shaded = true, Age = 0.5f, AgeTint = soot };
            Surfaces["shopwood"] = new Surface("weathered_planks", new Color(0.5f, 0.37f, 0.25f), 1.4f, 0.75f, 1f) { Shaded = true, Age = 0.4f, AgeTint = new Color(0.95f, 0.85f, 0.75f, 1f) };
            Surfaces["quaystone"] = new Surface("large_sandstone_blocks_01", new Color(0.5f, 0.53f, 0.54f), 2.6f, 0.9f, 1.2f) { Shaded = true, Age = 0.9f, AgeTint = new Color(0.6f, 0.6f, 0.56f, 1f), DampFrom = 0.25f, DampGain = 2.4f, AgeBroad = 0.8f };
            Surfaces["quayslab"] = new Surface("large_sandstone_blocks_01", new Color(0.62f, 0.65f, 0.66f), 3.2f, 0.8f, 0.8f) { Shaded = true, Age = 0.6f, AgeTint = new Color(0.68f, 0.68f, 0.65f, 1f), AgeBroad = 0.5f };
            Surfaces["carvedstone"] = new Surface("large_sandstone_blocks_01", new Color(0.64f, 0.63f, 0.58f), 1.8f, 0.85f, 0.7f) { Shaded = true, Age = 0.45f, AgeTint = new Color(0.66f, 0.66f, 0.6f, 1f) };
            Surfaces["moss"] = new Surface("large_sandstone_blocks_01", new Color(0.2f, 0.27f, 0.15f), 2.6f, 0.7f, 1.2f) { Shaded = true, Age = 0.7f, AgeTint = new Color(0.6f, 0.7f, 0.5f, 1f) };
            Surfaces["oldpaper"] = new Surface("painted_plaster_wall", new Color(0.3f, 0.27f, 0.22f), 2f, 1f, 0.2f);
            // (12-25, The Last Night: a room's floor of oiled paper over the ondol's stone, worn smooth: it takes a sheen from the door's light, where the plain paper was a dark plane)
            Surfaces["quiltcloth"] = new Surface("painted_plaster_wall", new Color(0.4f, 0.36f, 0.29f), 1f, 1f, 0.3f, true);
            Surfaces["floorpaper"] = new Surface("painted_plaster_wall", new Color(0.2f, 0.165f, 0.11f), 2f, 0.82f, 0.2f);   // (seen 12-26 at rough 0.5: the whole floor a bright lilac mirror of the sky)
            Surfaces["redpaper"] = new Surface("painted_plaster_wall", new Color(0.62f, 0.12f, 0.07f), 1f, 0.9f, 0.2f);
            Surfaces["boatwood"] = new Surface("weathered_planks", new Color(0.36f, 0.28f, 0.21f), 1.6f, 0.85f, 1f, true) { Shaded = true };
            Surfaces["matting"] = new Surface("weathered_planks", new Color(0.55f, 0.47f, 0.33f), 0.5f, 1f, 1.3f, true) { Shaded = true };
            // (final, pass 2: bamboo and its leaf, the cloths at the shop doors and on the washing poles)
            Surfaces["bamboo"] = new Surface("weathered_planks", new Color(0.45f, 0.52f, 0.25f), 1.2f, 0.7f, 0.5f) { Shaded = true };
            Surfaces["bambooleaf"] = new Surface("Grass004", new Color(0.34f, 0.5f, 0.2f), 0.6f, 1f, 0.5f, true) { Shaded = true };
            Surfaces["indigocloth"] = new Surface("painted_plaster_wall", new Color(0.2f, 0.27f, 0.42f), 1f, 1f, 0.3f, true);
            Surfaces["palecloth"] = new Surface("painted_plaster_wall", new Color(0.74f, 0.7f, 0.6f), 1f, 1f, 0.3f, true);
            // (final, pass 2: the canal town's own lime, a cream grey, rain-streaked and green at the foot; the shared "limewash" stays the forts' too)
            Surfaces["townwash"] = new Surface("painted_plaster_wall", new Color(0.97f, 0.96f, 0.92f), 3f, 1f, 0.7f) { Shaded = true, Age = 0.7f, AgeTint = new Color(0.68f, 0.69f, 0.65f, 1f), MossTint = new Color(0.42f, 0.5f, 0.34f, 1f), DampFrom = 0.3f, DampGain = 5f, AgeBroad = 1.3f };
            Surfaces["lacquer"] = new Surface("weathered_planks", new Color(0.3f, 0.11f, 0.08f), 1.4f, 0.6f, 0.6f) { Shaded = true, Age = 0.5f, AgeTint = new Color(0.7f, 0.68f, 0.66f, 1f) };   // (round 4: an old red lacquer faded and rubbed, where it stood near black)
            Surfaces["gilt"] = new Surface("painted_plaster_wall", new Color(0.7f, 0.52f, 0.2f), 1f, 0.6f, 0.3f);
            Surfaces["basket"] = new Surface("weathered_planks", new Color(0.62f, 0.5f, 0.3f), 0.5f, 1f, 1.2f) { Shaded = true };
            Surfaces["willowbark"] = new Surface("weathered_planks", new Color(0.29f, 0.28f, 0.25f), 1.2f, 1f, 1.4f) { Shaded = true };
            // (round 4: the market's cloth faded by sun, greens and hemp in its baskets; the fronts' posts an old ox-blood lacquer)
            Surfaces["fadedred"] = new Surface("painted_plaster_wall", new Color(0.5f, 0.2f, 0.15f), 1f, 1f, 0.3f, true);
            Surfaces["greens"] = new Surface("Grass004", new Color(0.32f, 0.42f, 0.18f), 0.4f, 1f, 0.8f);
            Surfaces["hemp"] = new Surface("weathered_planks", new Color(0.6f, 0.52f, 0.36f), 0.4f, 1f, 1.2f);
            Surfaces["oxblood"] = new Surface("weathered_planks", new Color(0.44f, 0.2f, 0.15f), 1.4f, 0.7f, 0.8f) { Shaded = true, Age = 0.5f, AgeTint = new Color(0.75f, 0.72f, 0.7f, 1f) };
            Surfaces["goldleaf"] = new Surface("Grass004", new Color(0.95f, 0.62f, 0.16f), 0.6f, 1f, 0.6f, true) { Shaded = true };
            Surfaces["willowleaf"] = new Surface("Grass004", new Color(0.33f, 0.44f, 0.22f), 0.6f, 1f, 0.5f, true) { Shaded = true };
            Surfaces["greenleaf"] = new Surface("Grass004", new Color(0.32f, 0.46f, 0.2f), 0.6f, 1f, 0.6f, true) { Shaded = true };
            // a card's works (12-22, PlaceWorks): fresh-cut points, wet clay
            Surfaces["cutwood"] = new Surface("weathered_planks", new Color(1.15f, 0.95f, 0.66f), 1.2f, 0.9f, 0.7f);
            // (Qi Jiguang's breastwork: rammed earth, a grey-brown clay; the kit's "earth" (0.3 over a dark scan) is a black slab among grey flags)
            Surfaces["rammedearth"] = new Surface("Ground054", new Color(0.68f, 0.6f, 0.5f), 0.7f, 1f, 1.5f) { Shaded = true };   // (dry clay, paler than the wet flags: the browner one read as carved wood beside the houses' boards)
            Surfaces["edgestrip"] = new Surface("Ground054", new Color(1.5f, 1.05f, 0.2f), 1f, 0.8f, 0.8f);
            Surfaces["mire"] = new Surface("Ground054", new Color(0.3f, 0.25f, 0.19f), 2.2f, 0.45f, 1.2f) { Shaded = true };
            CoastSurfaces();
            ScotsSurfaces();
            // (12-25, The Last Night: a town the night after it burnt. Coals in three phases that breathe out of step and a dull one that is going out (the glow is
            // HDR: the bed is the brightest thing in a frame exposed for a moonless night, and blooms); ash; plaster the fire blackened; ice with soot on it)
            Surfaces["ember-a"] = new Surface(null, new Color(1f, 0.26f, 0.045f), 1f, 1f, 0f) { Glow = 5f, Coal = 1 };
            Surfaces["ember-b"] = new Surface(null, new Color(1f, 0.19f, 0.03f), 1f, 1f, 0f) { Glow = 3.6f, Coal = 2 };
            Surfaces["ember-c"] = new Surface(null, new Color(1f, 0.12f, 0.018f), 1f, 1f, 0f) { Glow = 2.4f, Coal = 3 };
            Surfaces["ember-dim"] = new Surface(null, new Color(1f, 0.07f, 0.01f), 1f, 1f, 0f) { Glow = 0.5f, Coal = 4 };
            Surfaces["ash"] = new Surface("Ground054", new Color(0.2f, 0.195f, 0.19f), 2.5f, 1f, 0.5f);
            Surfaces["sootwall"] = new Surface("painted_plaster_wall", new Color(0.11f, 0.1f, 0.09f), 3f, 1f, 0.9f) { Shaded = true };
            Surfaces["blackice"] = new Surface(null, new Color(0.035f, 0.045f, 0.06f), 8f, 0.12f, 0f) { Water = true };
            Surfaces["bronze"] = new Surface("Rock030", new Color(0.33f, 0.29f, 0.2f), 1.5f, 0.45f, 0.6f);
        }

        /// <summary>The surfaces that throw no shadow of their own: the snow and the paper lying on what already does, and the dark of an opening.</summary>
        private static bool Lying(string surface) => surface == "snowroof" || surface == "hanji" || surface == "oldpaper" || surface == "floorpaper" || surface == "foam" || surface == "wetrock" || surface == "wetsand" || surface == "cliffwet" || surface == "wallstain" || surface == "dark" || surface == "shoji";

        /// <summary>
        /// Put <paramref name="mesh"/> in as pieces named <paramref name="name"/>: what throws a shadow, and what only lies on it (the snow, paper and lamps: a third of a snowed-in
        /// town's triangles, kept out of every shadow cascade).
        /// </summary>
        public void Lay(string name, TownMesh mesh, bool low = false, bool cast = true)
        {
            Hung.AddRange(mesh.Flags);
            for (int pass = 0; pass < 2; pass++)
            {
                bool any = false;
                foreach (var part in mesh.Parts)
                {
                    if (part.Value.Indices.Count == 0 || Lying(part.Key) != (pass == 1)) continue;
                    if (!any) { Begin(pass == 0 ? name : name + " snow", low, cast && pass == 0); any = true; }
                    StoneBuilder b = B(part.Key);
                    int first = b.Positions.Count;
                    float tile = b.Tile;
                    TownMesh.Part p = part.Value;
                    for (int i = 0; i < p.Positions.Count; i++)
                    {
                        P3 at = p.Positions[i], n = p.Normals[i];
                        b.Positions.Add(new Vector3((float)at.X, (float)at.Y, (float)at.Z));
                        b.Normals.Add(new Vector3((float)n.X, (float)n.Y, (float)n.Z));
                        b.Uvs.Add(new Vector2((float)p.U[i] / tile, (float)p.V[i] / tile));
                        b.Colours.Add(StoneBuilder.Grey(p.Shade[i]));
                    }
                    foreach (int i in p.Indices) b.Indices.Add(first + i);
                }
            }
        }

        /// <summary>One of the giwa kit's shapes as a piece of its own, for any place: <c>Kit.Giwa("gate", at, yaw, (m, f) =&gt; GiwaKit.YardGate(m, f, 2.4, 3.6, TownStyle.House(), 2));</c></summary>
        public void Giwa(string name, Vector3 foot, float yaw, Action<TownMesh, TownFrame> shape, bool low = false, bool cast = true)
        {
            var mesh = new TownMesh();
            shape(mesh, new TownFrame(new P3(foot.x, foot.y, foot.z), yaw));
            Lay(name, mesh, low, cast);
        }
    }
}
