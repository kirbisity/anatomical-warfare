using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The coastal forts' surfaces (12-22; FortKit's and CoastPlace's names). First values, not judged in Unity. (final: the dressed stones weather as limestone does: Surface.Stone.)</summary>
    public sealed partial class PlaceKit
    {
        private static void CoastSurfaces()
        {
            const string ashlar = "large_sandstone_blocks_01", rock = "Rock030", boards = "weathered_planks";
            var soot = new Color(0.66f, 0.63f, 0.58f, 1f);
            Surface Stone(string map, float r, float g, float b, float tile, float age, float broad, float stone = 0f) =>
                new Surface(map, new Color(r, g, b), tile, 1f, 1.2f) { Shaded = true, Age = age * 0.4f, AgeTint = new Color(0.72f, 0.69f, 0.62f, 1f), MossTint = new Color(0.74f, 0.7f, 0.6f, 1f), DampFrom = 0.32f, DampGain = 2.4f, AgeBroad = broad * 0.4f, Stone = stone };
            // (final: the scan is a dark honey sandstone (146, 133, 104): the tints lift it to the pictures' cream limestone in a white sun, a little blue against its yellow)
            // Malta's globigerina: honey ashlar, darker and pitted at the foot, paler where it is dressed; Rhodes' greyer; the rain's dark runs
            Surfaces["malta-stone"] = Stone(ashlar, 1.3f, 1.3f, 1.42f, 3.6f, 0.7f, 0.6f, 1f);
            Surfaces["malta-foot"] = Stone(ashlar, 1.1f, 1.08f, 1.14f, 3.2f, 0.8f, 0.7f, 0.8f);
            Surfaces["malta-trim"] = Stone(ashlar, 1.45f, 1.46f, 1.62f, 5f, 0.4f, 0.3f, 0.5f);
            Surfaces["rhodes-stone"] = Stone(ashlar, 1.1f, 1.1f, 1.22f, 3f, 0.9f, 0.9f, 1f);
            Surfaces["wallstain"] = new Surface(ashlar, new Color(0.5f, 0.42f, 0.32f), 3.6f, 1f, 1.2f) { Shaded = true };
            // Zeelandia's: red brick, the grey-white stone of its foot, lime flaking off brick
            // (pass 2: red-tinted sandstone blocks read as pure red paint. A scan of old brick in pale lime mortar (Poly Haven medieval_red_brick, CC0), a little dulled)
            Surfaces["fortbrick"] = Stone("medieval_red_brick", 0.8f, 0.6f, 0.52f, 2f, 0.9f, 0.8f);
            Surfaces["coralstone"] = Stone(ashlar, 0.92f, 0.9f, 0.84f, 2.6f, 0.6f, 0.4f, 0.6f);
            Surfaces["limedbrick"] = new Surface("painted_plaster_wall", new Color(0.86f, 0.8f, 0.74f), 2.4f, 1f, 1.1f) { Shaded = true, Age = 1f, AgeTint = new Color(0.62f, 0.44f, 0.38f, 1f), DampFrom = 0.3f, DampGain = 3f, AgeBroad = 1f };
            Surfaces["dun-rubble"] = Stone(rock, 0.72f, 0.56f, 0.44f, 2.4f, 0.8f, 0.6f);
            Surfaces["marble"] = new Surface("painted_plaster_wall", new Color(0.95f, 0.93f, 0.88f), 2f, 0.6f, 0.3f);
            // the shore
            // (final: its wet and weedy beds are itself, dark (FortKit.Slab's tone): the damp's olive on them)
            Surfaces["shorerock"] = new Surface(rock, new Color(1.12f, 1.06f, 0.94f), 2.2f, 1f, 1.5f) { Shaded = true, Age = 0.18f, AgeTint = soot, MossTint = new Color(0.6f, 0.66f, 0.4f, 1f), DampFrom = 0.3f, DampGain = 3.5f };
            Surfaces["wetrock"] = new Surface(rock, new Color(0.42f, 0.36f, 0.27f), 2.6f, 0.35f, 1.2f) { Shaded = true };
            Surfaces["cliffwet"] = new Surface(rock, new Color(0.22f, 0.18f, 0.16f), 3f, 0.4f, 1.4f) { Shaded = true };
            // (pass 3: the beach's own sand scan, wet: the soil map under a warm tint drew a band of another stuff along the strand)
            Surfaces["wetsand"] = new Surface("sand_01", new Color(0.95f, 0.9f, 0.84f), 5f, 0.3f, 0.5f) { Shaded = true };   // (final: 0.62 0.52 0.38 over the dark soil map drew a black road along Zeelandia's white strand)
            Surfaces["weedrock"] = new Surface(rock, new Color(0.17f, 0.17f, 0.09f), 1.4f, 0.45f, 1.4f) { Shaded = true };
            Surfaces["foam"] = new Surface("painted_plaster_wall", new Color(1.5f, 1.55f, 1.56f), 1.2f, 1f, 0.8f);
            // guns, boats and their gear
            Surfaces["gunmetal"] = new Surface(rock, new Color(0.13f, 0.13f, 0.135f), 1f, 0.45f, 0.4f);
            Surfaces["wicker"] = new Surface(boards, new Color(0.62f, 0.46f, 0.27f), 0.5f, 1f, 1.6f) { Shaded = true };
            Surfaces["hullwood"] = new Surface(boards, new Color(0.5f, 0.34f, 0.21f), 1.8f, 0.8f, 0.9f, true) { Shaded = true };
            // (pass 3: the upper works of a ship, payed with ochre and oil, paler than her planking)
            Surfaces["hullochre"] = new Surface(boards, new Color(0.74f, 0.56f, 0.3f), 1.8f, 0.8f, 0.9f, true) { Shaded = true };
            Surfaces["hulltar"] = new Surface(boards, new Color(0.14f, 0.11f, 0.09f), 1.8f, 0.6f, 0.9f, true) { Shaded = true };
            Surfaces["sailcloth"] = new Surface("rough_linen", new Color(0.9f, 0.84f, 0.7f), 1.5f, 1f, 0.6f, true);
            Surfaces["ordercloth"] = new Surface("rough_linen", new Color(0.62f, 0.05f, 0.05f), 1.5f, 1f, 0.6f, true);
            Surfaces["orangecloth"] = new Surface("rough_linen", new Color(0.9f, 0.36f, 0.08f), 1.5f, 1f, 0.6f, true);
            Surfaces["rope"] = new Surface(boards, new Color(0.45f, 0.36f, 0.24f), 0.5f, 1f, 0.8f);
            Surfaces["netting"] = new Surface("rough_linen", new Color(0.36f, 0.3f, 0.2f), 0.4f, 1f, 1.2f, true) { Shaded = true };
            // the dry country's plants
            Surfaces["palmtrunk"] = new Surface(boards, new Color(0.5f, 0.39f, 0.27f), 0.6f, 1f, 1.8f) { Shaded = true };
            Surfaces["palmleaf"] = new Surface("Grass004", new Color(0.4f, 0.52f, 0.22f), 0.7f, 0.8f, 0.6f, true) { Shaded = true };
            Surfaces["cypressleaf"] = new Surface("Grass004", new Color(0.15f, 0.22f, 0.12f), 0.6f, 1f, 1.4f) { Shaded = true };
            // (12-23, the geometry's: tufts and scrub on the walls and the ground before them, the fields and olives behind, the spoil of the sap, the camp's tents)
            Surfaces["scrub"] = new Surface("Grass004", new Color(0.4f, 0.43f, 0.27f), 0.6f, 1f, 1.2f, true) { Shaded = true };
            Surfaces["dryscrub"] = new Surface("Grass004", new Color(0.86f, 0.76f, 0.52f), 0.6f, 1f, 1.2f, true) { Shaded = true };
            Surfaces["fieldgreen"] = new Surface("Grass004", new Color(0.36f, 0.42f, 0.2f), 4f, 1f, 0.8f) { Shaded = true };
            Surfaces["fieldbrown"] = new Surface("Ground054", new Color(1f, 0.74f, 0.5f), 4f, 1f, 0.8f) { Shaded = true };
            Surfaces["oliveleaf"] = new Surface("Grass004", new Color(0.26f, 0.31f, 0.2f), 0.7f, 1f, 1.2f) { Shaded = true };
            Surfaces["spoil"] = new Surface("Ground054", new Color(1.05f, 0.82f, 0.58f), 2.5f, 1f, 1f) { Shaded = true };
            Surfaces["tentcloth"] = new Surface("rough_linen", new Color(0.86f, 0.82f, 0.72f), 1.5f, 1f, 0.6f, true);
        }
    }
}
