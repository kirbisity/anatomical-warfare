using System;
using System.Collections.Generic;
using Hacs.Viewer.Showcase.Colosseum;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The set-dressing kit of a staged place (lane 4, flagship places): simple architectural shapes (boxes, gabled and hipped roofs, poles, cones, discs) laid in the
    /// scanned CC0 surfaces the project already holds (Poly Haven plaster, planks, sandstone, linen; ambientCG ground and rock) on the flagship wood's shader, so a
    /// dressed place is lit, fogged and shadowed as the wood and the Colosseum are. Shapes are gathered per piece (a building, a wall run, a stack) and per surface,
    /// so each piece is one renderer a surface (few draw calls, SRP-batched), and a piece that stands between the camera and the fight can be put to shadows only
    /// (<see cref="ClearView"/>). Every texture is laid by the metre (uv in metres over the surface's tile). Decoration only: no collider is made.
    /// </summary>
    public sealed partial class PlaceKit : IDisposable
    {
        /// <summary>A surface: a scanned map (Poly Haven or ambientCG id) tinted, how rough and how bumpy, and the metres one tile spans.</summary>
        public struct Surface
        {
            public string Map;
            public Color Tint;
            public float Rough, Normal, Tile;
            /// <summary>(live4) The vertex colour's shade on the albedo (the forest shader's _VertexShade): the thatch's eaves, ridge and streaks.</summary>
            public bool Shaded;
            /// <summary>Both faces drawn (cloth, thin boards).</summary>
            public bool TwoSided;
            /// <summary>Smooth and dark (water): no map, the tint is the colour.</summary>
            public bool Water;
            /// <summary>Lit from behind (paper screens with a lamp inside): no map, the tint is the colour and its glow, this many times over.</summary>
            public float Glow;
            /// <summary>(12-25, The Last Night) Coals: a glowing surface of its own colour (the tint, Glow times over) and not a paper screen's, breathing with the others of its phase (1..3; 0 not a coal): <see cref="PlaceEmbers"/>.</summary>
            public int Coal;
            /// <summary>(desert 4) Thin cloth with the sun behind it: this share of the sun let through toward the eye (the shader's _Translucency), so a banner against the light shows its dye and not a black shape.</summary>
            public float Through;
            /// <summary>(live7) Weathered (the Forest shader's _Age, 0..1): patchy grime, rain streaks, the damp's ragged tide line and moss; the grime's and the moss's
            /// colours (alpha 0: the shader's own).</summary>
            public float Age;
            public Color AgeTint, MossTint;
            /// <summary>(live7) The damp's start (the vertex shade's darkening it comes on past) and its gain (0: the shader's 0.05 and 3.2, a wall's foot).</summary>
            public float DampFrom, DampGain;
            /// <summary>(live8) The broad weathering (the Forest shader's _AgeDamp.z, 0..1): discoloured patches metres across and long rain runs that read at 30 to 80 m,
            /// where the metre's grime averages out and an old limewash read clean.</summary>
            public float AgeBroad;
            /// <summary>(final, the coastal fort) Dressed limestone's own weathering (Forest.shader _AgeDamp.w; 0 none): black run-off in tall narrow streaks from the wall's
            /// head, ochre washes beside them, the face pitted in small dark hollows, each course a little its own tone.</summary>
            public float Stone;
            /// <summary>(live7) The soil's darkening round a building's foot (Hacs/Showcase/TreeShade's contact, multiplied over the ground and the grass): no map.</summary>
            public bool Contact;
            /// <summary>(final) A hall's whole lit screen (PlaceKit.Screen): 0 none, else the variant + 1; the glow is Glow / ShojiGlow of the common screen's.</summary>
            public int Screen;
            public Surface(string map, Color tint, float tile, float rough = 1f, float normal = 1f, bool twoSided = false)
            { Map = map; Tint = tint; Tile = tile; Rough = rough; Normal = normal; TwoSided = twoSided; Water = false; Glow = 0f; Coal = 0; Through = 0f; Shaded = false; Age = 0f; AgeTint = default; MossTint = default; DampFrom = 0f; DampGain = 0f; AgeBroad = 0f; Stone = 0f; Contact = false; Screen = 0; }
        }

        /// <summary>The lit paper screens' saved material (Places/Resources), its amber and how many times over it glows (the emission is the colour times it).</summary>
        public const string ShojiResource = "PlaceShoji";
        // (next19: the page's own amber, edomansion.js's shoji emissive 0xffb860 in linear; the red-orange 0.2, 0.04 drew the Edo mansion's lit screens as red stripes where
        // the page's and the owner's night references glow a warm paper amber)
        public static readonly Color ShojiColour = new Color(1f, 0.479f, 0.117f);
        public const float ShojiGlow = 1.4f;

        /// <summary>The kit's surfaces by name. Tints are linear multipliers over the scan's own colours.</summary>
        public static readonly Dictionary<string, Surface> Surfaces = new Dictionary<string, Surface>
        {
            // (live3: aged limewash, off-white going ochre-grey, not a clean white; the whitewash a little brighter)
            // (live4: a little greyer, and Shaded: the walls darker toward their foot (Box))
            // (live7, the owner: "properly aged": an old limewash, ochre-grey and patchy, dirt and green damp rising ragged from the foot (DampFrom: its lowest
            // 0.8 m only; over the whole wall the cottages drew dark from the wide views), rain streaks under the eaves (Age))
            // (live8: the metre's grime averaged out from 30 to 80 m and the walls read clean and light there: the broad weathering (AgeBroad), grey-ochre patches
            // metres across and long rain runs from the eaves; at 1.5 the walls read old from the far side of the green, the door's view still a limewash)
            // (final: paler. Under the storm's low fill the shaded walls and the thatch ran together as one dark brown box from the green; an old limewash is still the
            // palest thing in a village, its grime in the patches. Thatch lighter too, a weathered straw against the wall's shade)
            ["plaster"] = new Surface("painted_plaster_wall", new Color(0.82f, 0.77f, 0.65f), 3f, 1f, 0.6f) { Shaded = true, Age = 0.85f, AgeTint = new Color(0.8f, 0.75f, 0.63f, 1f), MossTint = new Color(0.6f, 0.64f, 0.48f, 1f), DampFrom = 0.19f, DampGain = 6f, AgeBroad = 1.5f },
            ["ochre"] = new Surface("painted_plaster_wall", new Color(0.94f, 0.8f, 0.56f), 3f, 1f, 0.6f) { Shaded = true, Age = 0.8f, AgeTint = new Color(0.86f, 0.82f, 0.72f, 1f), MossTint = new Color(0.6f, 0.64f, 0.48f, 1f), DampFrom = 0.19f, DampGain = 6f, AgeBroad = 1.5f },
            ["whitewash"] = new Surface("painted_plaster_wall", new Color(0.92f, 0.88f, 0.79f), 3f, 1f, 0.5f) { Shaded = true, Age = 0.75f, AgeTint = new Color(0.86f, 0.82f, 0.72f, 1f), MossTint = new Color(0.6f, 0.64f, 0.48f, 1f), DampFrom = 0.19f, DampGain = 6f, AgeBroad = 1.5f },
            ["mud"] = new Surface("rough_plaster_broken", new Color(0.78f, 0.62f, 0.46f), 3f, 1f, 0.8f),
            // (weathered timber, grey-brown: over the lifted planks scan about sRGB 120, 101, 83; at 0.42, 0.33, 0.25 fences and cart shafts drew near black from 60 m)
            ["timber"] = new Surface("weathered_planks", new Color(0.72f, 0.71f, 0.65f), 2f, 1f, 1f) { Age = 0.6f, AgeTint = new Color(1.2f, 1.18f, 1.14f, 1f) },
            // (fresh-cut stakes: the archers cut them in the woods on the march, split and sharpened, pale wood not yet weathered)
            ["stakewood"] = new Surface("weathered_planks", new Color(0.8f, 0.68f, 0.52f), 2f, 1f, 1f),
            ["planks"] = new Surface("brown_planks_03", new Color(0.85f, 0.8f, 0.72f), 2.5f, 1f, 1f),
            ["greyplanks"] = new Surface("weathered_planks", new Color(0.75f, 0.74f, 0.72f), 2.5f, 1f, 1f),
            // (round 2: the green scan under the old tint drew the thatch a lime yellow beside the page's golden-brown long straw: less green, more red)
            // (live3: weathered long straw, grey-brown going to straw (about sRGB 124, 110, 86 over the scan's mean 96, 109, 48, lifted to the scan floor; the tint is sRGB, made linear by SetColor): at 1.15, 0.66, 0.4 it read as rust or tile)
            // (live4: Poly Haven's thatch_roof_angled scan (CC0), its reeds running down the slope, where the grass scan read as a flat grey noise; aged grey-brown
            // straw, shaded in its vertex colour (Thatch: mossy dark eaves, a dark ridge, streaks run down under the eaves))
            // (live7: the straw weathered grey in patches, moss green-dark along the eaves and the bullnose where the vertex shade is low)
            ["thatch"] = new Surface("thatch_roof_angled", new Color(1.36f, 1.24f, 0.98f), 1.3f, 1f, 1.3f) { Shaded = true, Age = 0.85f, AgeTint = new Color(0.88f, 0.85f, 0.78f, 1f), MossTint = new Color(0.78f, 0.84f, 0.62f, 1f), DampFrom = 0.32f, DampGain = 1.6f },
            ["tiles"] = new Surface("Rock030", new Color(0.58f, 0.58f, 0.6f), 2f, 0.9f, 1.2f),
            ["redtiles"] = new Surface("Rock030", new Color(0.95f, 0.5f, 0.36f), 2f, 0.9f, 1.2f),
            ["stone"] = new Surface("large_sandstone_blocks_01", new Color(0.82f, 0.8f, 0.76f), 4f, 1f, 1f) { Age = 0.5f, AgeTint = new Color(0.66f, 0.66f, 0.6f, 1f) },
            ["greystone"] = new Surface("large_sandstone_blocks_01", new Color(0.62f, 0.62f, 0.62f), 4f, 1f, 1f),
            ["incastone"] = new Surface("sandstone_blocks_05", new Color(0.72f, 0.66f, 0.6f), 3f, 1f, 1.2f),
            // (round 10: honey globigerina limestone, as Birgu's walls are, and its weathered foot; it was a pale near-white that read as one bland block)
            ["limestone"] = new Surface("white_sandstone_blocks_02", new Color(0.88f, 0.76f, 0.56f), 4f, 1f, 1f),
            ["shutter-green"] = new Surface("weathered_planks", new Color(0.18f, 0.36f, 0.22f), 1f, 0.9f, 0.6f),
            ["shutter-brown"] = new Surface("weathered_planks", new Color(0.4f, 0.24f, 0.14f), 1f, 0.9f, 0.6f),
            ["gallarija-green"] = new Surface("weathered_planks", new Color(0.16f, 0.38f, 0.26f), 1.2f, 0.8f, 0.5f),
            ["gallarija-red"] = new Surface("weathered_planks", new Color(0.55f, 0.16f, 0.12f), 1.2f, 0.8f, 0.5f),
            // (round 13: Dunnottar's stack is red conglomerate, the "pudding stone"; its ruins a brown-grey sandstone; the plateau's turf; a lone tree's crown)
            ["cliff"] = new Surface("sandstone_cracks", new Color(0.46f, 0.36f, 0.31f), 6f, 1f, 1.4f),
            ["dunstone"] = new Surface("large_sandstone_blocks_01", new Color(0.62f, 0.54f, 0.5f), 3.5f, 1f, 1f),
            ["turf"] = new Surface("Grass004", new Color(0.36f, 0.46f, 0.26f), 3f, 1f, 1f),
            ["skin"] = new Surface("painted_plaster_wall", new Color(0.78f, 0.6f, 0.48f), 3f, 1f, 0.3f),
            ["leaves"] = new Surface("Grass004", new Color(0.62f, 0.8f, 0.4f), 2f, 1f, 1.2f),
            ["limestone-foot"] = new Surface("white_sandstone_blocks_02", new Color(0.6f, 0.52f, 0.4f), 4f, 1f, 1.2f),
            // (live7: a chimney's clay pot, sooted and weathered, not the brick's bright red)
            ["chimneypot"] = new Surface("sandstone_blocks_05", new Color(0.62f, 0.4f, 0.32f), 1.6f, 1f, 1f) { Age = 0.8f, AgeTint = new Color(0.55f, 0.52f, 0.5f, 1f) },
            ["brick"] = new Surface("sandstone_blocks_05", new Color(0.85f, 0.42f, 0.3f), 1.6f, 1f, 1.2f) { Age = 0.5f, AgeTint = new Color(0.62f, 0.62f, 0.6f, 1f) },
            ["paving"] = new Surface("sandstone_blocks_05", new Color(0.62f, 0.6f, 0.58f), 3f, 1f, 0.8f),
            // (12-20, the Jiangnan water towns against the Nanxun canal photographs (aw-reference-images battlefields/wokou): lime plaster gone grey with
            // the damp, not a fresh pinkish white; the shopfronts' and lattices' timber near black-brown; grey tiles; the quays' grey granite. The plaster
            // scan is a pinkish white (171/163/160) and the sky fills it blue, so the tints lean green-yellow to bring it to a plain grey)
            ["jn-plaster"] = new Surface("painted_plaster_wall", new Color(0.8f, 0.82f, 0.78f), 3f, 1f, 0.9f),
            ["jn-plaster-old"] = new Surface("painted_plaster_wall", new Color(0.66f, 0.68f, 0.64f), 2.2f, 1f, 1.1f),
            // (live3: weathered oak, silvered grey-brown: at 0.42, 0.35, 0.3 the cottages' framing read black)
            // (live7: old oak weathered silver-grey in patches (Age, a tint over 1), as exposed oak goes; darkened grime on it drew the framed cottages black from afar)
            ["darkwood"] = new Surface("weathered_planks", new Color(0.6f, 0.54f, 0.48f), 1.6f, 0.95f, 0.9f) { Age = 0.6f, AgeTint = new Color(1.25f, 1.22f, 1.18f, 1f) },
            // (the tiles a mid grey: at 0.44 the roofs read near black and navy under the sky's fill, where the photographs' are a weathered dark grey)
            ["jn-tiles"] = new Surface("Rock030", new Color(0.54f, 0.54f, 0.54f), 1.6f, 0.85f, 1.3f),
            ["jn-stone"] = new Surface("large_sandstone_blocks_01", new Color(0.5f, 0.53f, 0.57f), 2.5f, 0.9f, 1f),
            // (12-20: the hump bridges' granite, a weathered pale grey as the water towns' arched bridges are (aw-reference-images architecture/east-asian-towns-and-palaces
            // chinese-water-town-canal-stone-bridge-dawn-04): in the quays' darker jn-stone, shadowed on their faces, they read as black arches against the bright water)
            ["jn-bridge"] = new Surface("large_sandstone_blocks_01", new Color(0.82f, 0.88f, 0.96f), 2.6f, 0.9f, 0.5f),
            // (12-21, the landscape layer: Canton's Lingnan village row, grey brick (青砖) under dark grey tile with dark coping on its wok-ear gables (props/pearlriver.js
            // lingnanHouse: walls of brick, the roof 0x34363a, the coping 0x2e3034); the hill forts' grey brick walls)
            ["lingnan-brick"] = new Surface("sandstone_blocks_05", new Color(0.52f, 0.54f, 0.56f), 1.4f, 1f, 1.1f),
            ["lingnan-coping"] = new Surface("Rock030", new Color(0.26f, 0.27f, 0.28f), 1.6f, 0.85f, 1.2f),
            // (live3: the plinth's rubble green-grey with damp and moss at the foot of the walls)
            // (live3: the walls' foot, splashed and green with damp)
            ["grime"] = new Surface("rough_plaster_broken", new Color(0.52f, 0.53f, 0.42f), 2f, 1f, 0.8f) { Age = 0.7f },
            ["rubble"] = new Surface("Rock030", new Color(0.74f, 0.77f, 0.62f), 3f, 1f, 1.2f) { Age = 0.7f, AgeTint = new Color(0.62f, 0.66f, 0.5f, 1f) },
            ["linen"] = new Surface("rough_linen", new Color(0.92f, 0.88f, 0.8f), 1.5f, 1f, 0.6f, true),
            ["redcloth"] = new Surface("rough_linen", new Color(0.7f, 0.18f, 0.14f), 1.5f, 1f, 0.6f, true),
            ["bluecloth"] = new Surface("rough_linen", new Color(0.22f, 0.3f, 0.52f), 1.5f, 1f, 0.6f, true),
            ["hessian"] = new Surface("hessian_230", new Color(0.7f, 0.64f, 0.52f), 1f, 1f, 0.8f, true),
            // (desert 4: the frontier's tamped loess, the ground's own tan in rammed courses, weathered pale and streaked; a water jar's fired clay)
            // (desert 4: the standards' dyed cloth, the sun through it)
            ["standard"] = new Surface("painted_plaster_wall", new Color(0.8f, 0.15f, 0.1f), 1f, 1f, 0.3f, true) { Through = 0.9f },
            ["standardgold"] = new Surface("painted_plaster_wall", new Color(0.95f, 0.68f, 0.16f), 1f, 1f, 0.3f, true) { Through = 0.9f },
            // (desert 4: tamped loess, the ground's own scan and colour: a wall is the earth beside it, rammed. Two tones for alternate lifts; the earth fallen at the
            // foot; the scarp's cut face, its harder bands darker)
            ["loesswall"] = new Surface("gravelly_sand", new Color(1.35f, 1.25f, 1.08f), 3.1f, 1f, 1.2f) { Age = 0.4f, AgeTint = new Color(0.86f, 0.8f, 0.7f, 1f) },
            ["loesswall2"] = new Surface("gravelly_sand", new Color(1.29f, 1.18f, 1.01f), 3.7f, 1f, 1.2f) { Age = 0.4f, AgeTint = new Color(0.86f, 0.8f, 0.7f, 1f) },
            ["loessfall"] = new Surface("gravelly_sand", new Color(1.4f, 1.3f, 1.13f), 2.3f, 1f, 0.8f),
            ["loessface"] = new Surface("gravelly_sand", new Color(1.38f, 1.27f, 1.09f), 5.3f, 1f, 1.5f),
            ["loessband"] = new Surface("gravelly_sand", new Color(1.24f, 1.12f, 0.95f), 4.1f, 1f, 1.5f),
            ["jar"] = new Surface("painted_plaster_wall", new Color(0.62f, 0.36f, 0.24f), 1f, 1f, 0.5f),
            // (final: a ger's felt: pale, a little warm, dusty toward the ground; its roof the same a shade greyer (weathered by sun and smoke); rope; a painted door)
            ["gerfelt"] = new Surface("painted_plaster_wall", new Color(1.22f, 1.24f, 1.17f), 3f, 1f, 0.35f) { Age = 0.45f, AgeTint = new Color(0.86f, 0.78f, 0.64f, 1f), AgeBroad = 0.4f },
            ["gerroof"] = new Surface("painted_plaster_wall", new Color(1.12f, 1.13f, 1.06f), 3f, 1f, 0.35f) { Age = 0.6f, AgeTint = new Color(0.74f, 0.7f, 0.63f, 1f), AgeBroad = 0.6f },
            ["rope"] = new Surface("hessian_230", new Color(0.95f, 0.86f, 0.7f), 0.6f, 1f, 0.8f),
            ["gerdoor"] = new Surface("weathered_planks", new Color(1.25f, 0.5f, 0.22f), 1.2f, 1f, 0.8f),
            ["felt"] = new Surface("hessian_230", new Color(0.86f, 0.8f, 0.68f), 1.5f, 1f, 0.8f),
            ["hay"] = new Surface("Grass004", new Color(1.02f, 0.82f, 1.15f), 1.2f, 1f, 1.5f),
            ["concrete"] = new Surface("Ground054", new Color(0.6f, 0.6f, 0.6f), 6f, 0.8f, 0.4f),
            ["steel"] = new Surface("weathered_planks", new Color(0.3f, 0.32f, 0.34f), 4f, 0.5f, 0.2f),
            ["container-red"] = new Surface("weathered_planks", new Color(0.62f, 0.16f, 0.1f), 1.2f, 0.7f, 0.5f),
            ["container-blue"] = new Surface("weathered_planks", new Color(0.12f, 0.24f, 0.46f), 1.2f, 0.7f, 0.5f),
            ["container-green"] = new Surface("weathered_planks", new Color(0.16f, 0.36f, 0.22f), 1.2f, 0.7f, 0.5f),
            ["container-grey"] = new Surface("weathered_planks", new Color(0.55f, 0.56f, 0.56f), 1.2f, 0.7f, 0.5f),
            ["tilewall"] = new Surface("painted_plaster_wall", new Color(0.92f, 0.88f, 0.74f), 1.2f, 0.5f, 0.4f),
            // (the subway's own: Ground054 is a tan earth scan, so the platform's and the slab's tints are blued against it to a grimy grey (about sRGB 55 and 45 lit; at 75 under the hall's exposure the platform read as pale sand), their grain's relief low;
            // its cream wall tile glossier than plaster and soot-dulled; the steel painted the stations' green; the tunnel's lining near black. "concrete" over the earth scan drew
            // the platform, its ceiling and the quay as sand)
            ["platform"] = new Surface("Ground054", new Color(0.36f, 0.4f, 0.52f), 6f, 0.7f, 0.2f),
            ["slab"] = new Surface("Ground054", new Color(0.3f, 0.33f, 0.43f), 6f, 0.9f, 0.3f),
            ["subwaytile"] = new Surface("painted_plaster_wall", new Color(0.78f, 0.76f, 0.66f), 1.2f, 0.3f, 0.4f),
            ["girder"] = new Surface("painted_plaster_wall", new Color(0.38f, 0.53f, 0.45f), 2f, 0.5f, 0.6f),
            ["tunnel"] = new Surface("Ground054", new Color(0.16f, 0.16f, 0.18f), 4f, 1f, 0.5f),
            ["seats"] = new Surface("brown_planks_03", new Color(0.25f, 0.24f, 0.3f), 1.5f, 0.8f, 0.6f),
            // (live3: the glass a little glossy, a faint sky in it)
            // (live7: the windows' old glass dark and only faintly glossy, a dull sheen of the sky, not a mirror)
            ["dark"] = new Surface("Ground054", new Color(0.1f, 0.1f, 0.11f), 6f, 0.5f, 0.3f),
            ["edotiles"] = new Surface("Rock030", new Color(0.8f, 0.8f, 0.82f), 2f, 0.9f, 1.2f),
            ["shoji"] = new Surface(null, ShojiColour, 1f, 1f, 0f) { Glow = ShojiGlow },
            // (final, Edo pass 2: a hall's screens whole (two leaves, a board foot panel, the lamp's light strongest near it): a lamp mid room, one to a side, a
            // room lit from the next, and a dark room's paper)
            ["shoji-a"] = new Surface(null, ShojiColour, 1f, 1f, 0f) { Glow = ShojiGlow, Screen = 1 },
            ["shoji-b"] = new Surface(null, ShojiColour, 1f, 1f, 0f) { Glow = ShojiGlow, Screen = 2 },
            ["shoji-c"] = new Surface(null, ShojiColour, 1f, 1f, 0f) { Glow = ShojiGlow, Screen = 3 },
            ["shoji-dark"] = new Surface("painted_plaster_wall", new Color(0.62f, 0.62f, 0.6f), 2f, 1f, 0.3f),
            ["snowroof"] = new Surface("painted_plaster_wall", new Color(1.1f, 1.12f, 1.18f), 4f, 1f, 0.3f),
            ["sea"] = new Surface(null, new Color(0.05f, 0.12f, 0.14f), 8f, 0.06f, 0f) { Water = true },
            // (12-20: the canal's sheet a little rough (a breeze's ripples): mirror-smooth it threw the whole sky back at a battle camera's grazing angle and
            // read as a pale pavement, where the Nanxun photographs' canal is a dark green-grey with the houses' blurred reflections)
            ["canal"] = new Surface(null, new Color(0.06f, 0.09f, 0.07f), 8f, 0.22f, 0f) { Water = true },
            ["paddy"] = new Surface(null, new Color(0.16f, 0.17f, 0.12f), 8f, 0.1f, 0f) { Water = true },
            ["ice"] = new Surface(null, new Color(0.55f, 0.62f, 0.66f), 8f, 0.25f, 0f) { Water = true },
            // (next17: a landscape river frozen under snow (PlaceWater.Kind.Frozen): white-grey snow-dusted ice, matt, not the sea's smooth sheet, which mirrored the dark
            // land round it and drew Pyongyang's river a black band across the snow from high up)
            ["river-ice"] = new Surface(null, new Color(0.62f, 0.68f, 0.72f), 8f, 0.75f, 0f) { Water = true },
            // (12-21: the landscape's paddies as the web draws Canton's: young rice standing in its plots, green between earthen bunds, not open water mirroring the sky)
            // (12-21: the landscape's rivers and ponds: a dark peaty green, a breeze's roughness so a high view does not see a blue mirror of the sky)
            ["contact"] = new Surface(null, new Color(0.5f, 0.46f, 0.36f), 1f) { Contact = true },
            ["stream"] = new Surface(null, new Color(0.04f, 0.055f, 0.045f), 8f, 0.55f, 0f) { Water = true },
            // (the meadow's variants: rain standing on mud (PlaceWorks.LayMud); the colour is the fallback's, without the water shader)
            ["puddle"] = new Surface(null, new Color(0.17f, 0.15f, 0.12f), 8f, 0.08f, 0f) { Water = true },
            // (the canal town, round 5: rain standing on stone flags, clear: PlaceLandscapeStage.WaterLook.Flags)
            ["flagpool"] = new Surface(null, new Color(0.1f, 0.1f, 0.1f), 8f, 0.05f, 0f) { Water = true },
            // (a fresh plough's wet clay (PlaceWorks.LayPlough), its furrows along the map's u: our own map (Tools~/textures/wet_plough.py), slices of clay a foot wide, broken and clodded, wet in
            // what is low. Poly Haven's farm_furrows, seven unbroken stripes to a tile, read as boards close up)
            ["plough"] = new Surface("wet_plough", new Color(0.6f, 0.55f, 0.5f), 4.5f, 0.8f, 0.9f) { Shaded = true },
            ["rice"] = new Surface("Grass004", new Color(0.3f, 0.4f, 0.16f), 2.5f, 1f, 1.2f),
            // (12-21, next16: the paddies' red-earth bunds and the young rice in its rows, the web's colours (props/pearlriver.js: bund 0x7a4a30, rice 0x5a8a2e))
            ["bund-loam"] = new Surface("Grass004", new Color(0.33f, 0.36f, 0.2f), 2f, 1f, 1f),
            ["rice-ripe"] = new Surface("Grass004", new Color(0.44f, 0.46f, 0.17f), 2.5f, 1f, 1.2f),
            ["bund-earth"] = new Surface("Ground054", new Color(0.74f, 0.42f, 0.25f), 2f, 1f, 1f),
            // (live11: the Edo mansion's garden and its city round it in winter: the black pines' needles, the clipped azaleas' darker leaf under their snow,
            // their bark and the maples', the garden's rocks, the trodden snow of the paths, the dark earth and stones under the eaves where no snow falls,
            // the bamboo of the fences, the storehouses' black-and-white tiled skirt)
            // (final, Edo pass 1: the needles half again lighter: under the night's moon the darker green drew black)
            ["pine"] = new Surface("Grass004", new Color(0.31f, 0.4f, 0.25f), 0.8f, 1f, 1.4f),
            ["shrub"] = new Surface("Grass004", new Color(0.17f, 0.24f, 0.15f), 0.6f, 1f, 1.2f),
            ["bark"] = new Surface("weathered_planks", new Color(0.4f, 0.33f, 0.28f), 1.2f, 1f, 1.4f),
            ["rock"] = new Surface("Rock030", new Color(0.52f, 0.52f, 0.54f), 2.5f, 1f, 1.5f),
            ["trodden"] = new Surface("painted_plaster_wall", new Color(1.6f, 1.6f, 1.66f), 3f, 1f, 1.2f),
            ["swept"] = new Surface("Ground054", new Color(0.34f, 0.34f, 0.35f), 2.5f, 1f, 1f),
            ["earth"] = new Surface("Ground054", new Color(0.3f, 0.28f, 0.26f), 3f, 1f, 1f),
            ["bamboo"] = new Surface("weathered_planks", new Color(0.78f, 0.74f, 0.5f), 0.8f, 0.9f, 0.8f),
            ["namako"] = new Surface("sandstone_blocks_05", new Color(0.32f, 0.33f, 0.35f), 0.9f, 0.8f, 1f),
            ["snow"] = new Surface("painted_plaster_wall", new Color(1.05f, 1.07f, 1.12f), 4f, 1f, 0.4f),
            ["rice-plant"] = new Surface("Grass004", new Color(0.62f, 0.9f, 0.3f), 1f, 1f, 0.5f, true),
        };

        /// <summary>One piece: its shapes per surface, and when built its renderers.</summary>
        public sealed class Piece
        {
            public string Name;
            public readonly Dictionary<string, StoneBuilder> Parts = new Dictionary<string, StoneBuilder>();
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public Bounds Bounds;
            /// <summary>Low things (a fence, a cart) never hide the fight: they are not put to shadows only.</summary>
            public bool Low;
            public bool Cast = true;
            /// <summary>(live12) Put to shadows only by the last <see cref="ClearView"/>.</summary>
            public bool Hidden;
        }

        public readonly List<Piece> Pieces = new List<Piece>();
        public long Triangles { get; private set; }
        public int Renderers { get; private set; }
        private readonly Dictionary<string, Material> _materials = new Dictionary<string, Material>();
        private readonly List<UnityEngine.Object> _owned = new List<UnityEngine.Object>();
        /// <summary>The flags of the meshes laid in (TownMesh.Flags): hung as cloth when the kit is built.</summary>
        public readonly List<TownMesh.Hung> Hung = new List<TownMesh.Hung>();
        private Piece _piece;

        /// <summary>Begin a new piece: what follows goes into it until the next.</summary>
        public Piece Begin(string name, bool low = false, bool cast = true)
        {
            _piece = new Piece { Name = name, Low = low, Cast = cast };
            Pieces.Add(_piece);
            AgeGround = float.NaN;
            return _piece;
        }

        private StoneBuilder B(string surface)
        {
            if (_piece == null) Begin("piece");
            if (!_piece.Parts.TryGetValue(surface, out StoneBuilder b))
            {
                float tile = Surfaces.TryGetValue(surface, out Surface s) ? s.Tile : 3f;
                _piece.Parts[surface] = b = new StoneBuilder { Tile = tile };
            }
            return b;
        }

        private static readonly Color32 White = new Color32(255, 255, 255, 255);

        // ---- shapes (every point in the place's frame: Unity's world about the floor's middle; yaw in degrees about the up axis)

        private static Vector3 Turn(Vector3 v, float yaw) => Quaternion.Euler(0f, yaw, 0f) * v;

        /// <summary>A box from <paramref name="foot"/> (its middle at the bottom) <paramref name="size"/> wide (x), tall (y), deep (z), turned <paramref name="yaw"/>; <paramref name="bottom"/> false leaves the underside off.</summary>
        /// <summary>(live4) A Shaded surface's walls: their light at the foot, and the height (m over the box's foot) they are whole by.</summary>
        public static float AgedFoot = 0.7f, AgedRise = 2.2f;
        /// <summary>(live7) A Shaded surface's walls under the eaves: their light at the top and how far down (m) the shadow reaches.</summary>
        public static float EavesShade = 0.7f, EavesDrop = 0.7f;
        /// <summary>(live4) The ground a building being stood rises from (world y; NaN: each box's own foot): a house's upper storey is not aged as if it stood on the ground.</summary>
        public float AgeGround = float.NaN;

        public void Box(string surface, Vector3 foot, Vector3 size, float yaw, bool bottom = false)
        {
            StoneBuilder b = B(surface);
            float hx = size.x / 2, hz = size.z / 2, h = size.y;
            Vector3 P(float x, float y, float z) => foot + Turn(new Vector3(x, y, z), yaw);
            Vector3 ex = Turn(Vector3.right, yaw), ez = Turn(Vector3.forward, yaw);
            // the four sides: uv along the side and up
            // (live4: a Shaded surface's sides aged from the foot up: splashed and green-grey low down, as limewash weathers, AgedFoot of its light at the ground and
            // whole by AgedRise m; the face's corners differ a little, so no two walls are the same white)
            bool aged = Surfaces.TryGetValue(surface, out Surface own) && own.Shaded;
            float rise = float.IsNaN(AgeGround) ? 0f : foot.y - AgeGround;
            // (live7: and in the shadow of the eaves at the top, EavesShade of its light there, whole EavesDrop m down: the vertex colour's alpha, which the shader takes as
            // occlusion alone (no damp). The sides are cut into rows at the damp's rise and the eaves' drop so each gradient lies where it belongs, not across the whole wall)
            Color32 Up(float y, float side)
            {
                if (!aged) return White;
                float wet = Mathf.Lerp(AgedFoot, 1f, Mathf.Clamp01((y + rise) / AgedRise)) * (0.94f + 0.06f * Mathf.Sin(side * 1.7f + foot.x * 0.37f + foot.z * 0.23f));
                float eaves = Mathf.Lerp(EavesShade, 1f, Mathf.Clamp01((h - y) / EavesDrop));
                return StoneBuilder.Grey(wet, eaves);
            }
            var rows = new List<float> { 0f };
            if (aged)
            {
                float a = AgedRise - rise, e = h - EavesDrop;
                if (a > 0.05f && a < h - 0.05f) rows.Add(a);
                if (e > rows[rows.Count - 1] + 0.05f && e < h - 0.05f) rows.Add(e);
            }
            rows.Add(h);
            for (int k = 0; k < rows.Count - 1; k++)
            {
                float y0 = rows[k], y1 = rows[k + 1];
                b.Quad(P(-hx, y0, -hz), P(hx, y0, -hz), P(hx, y1, -hz), P(-hx, y1, -hz), -ez, new Vector2(0, y0), new Vector2(size.x, y0), new Vector2(size.x, y1), new Vector2(0, y1), Up(y0, 0), Up(y0, 1), Up(y1, 1), Up(y1, 0));
                b.Quad(P(hx, y0, hz), P(-hx, y0, hz), P(-hx, y1, hz), P(hx, y1, hz), ez, new Vector2(0, y0), new Vector2(size.x, y0), new Vector2(size.x, y1), new Vector2(0, y1), Up(y0, 2), Up(y0, 3), Up(y1, 3), Up(y1, 2));
                b.Quad(P(hx, y0, -hz), P(hx, y0, hz), P(hx, y1, hz), P(hx, y1, -hz), ex, new Vector2(0, y0), new Vector2(size.z, y0), new Vector2(size.z, y1), new Vector2(0, y1), Up(y0, 1), Up(y0, 2), Up(y1, 2), Up(y1, 1));
                b.Quad(P(-hx, y0, hz), P(-hx, y0, -hz), P(-hx, y1, -hz), P(-hx, y1, hz), -ex, new Vector2(0, y0), new Vector2(size.z, y0), new Vector2(size.z, y1), new Vector2(0, y1), Up(y0, 3), Up(y0, 0), Up(y1, 0), Up(y1, 3));
            }
            b.Quad(P(-hx, h, -hz), P(hx, h, -hz), P(hx, h, hz), P(-hx, h, hz), Vector3.up, new Vector2(0, 0), new Vector2(size.x, 0), new Vector2(size.x, size.z), new Vector2(0, size.z), White);
            if (bottom) b.Quad(P(-hx, 0, -hz), P(-hx, 0, hz), P(hx, 0, hz), P(hx, 0, -hz), Vector3.down, new Vector2(0, 0), new Vector2(0, size.z), new Vector2(size.x, size.z), new Vector2(size.x, 0), White);
        }

        /// <summary>
        /// A gabled roof over a box of <paramref name="width"/> (x) by <paramref name="length"/> (z) whose eaves are at <paramref name="eaves"/> over <paramref name="foot"/>: the ridge along z,
        /// <paramref name="rise"/> m up, the slopes hanging <paramref name="overhang"/> m past the walls; the two gable ends in <paramref name="gable"/> (null: none).
        /// </summary>
        public void Gable(string roof, string gable, Vector3 foot, float width, float length, float eaves, float rise, float overhang, float yaw, float thickness = 0.15f)
        {
            float hx = width / 2 + overhang, hz = length / 2 + overhang, wx = width / 2, wz = length / 2;
            float drop = overhang * rise / Mathf.Max(0.1f, width / 2);
            Vector3 P(float x, float y, float z) => foot + Turn(new Vector3(x, y, z), yaw);
            StoneBuilder r = B(roof);
            float slope = Mathf.Sqrt(hx * hx + (rise + drop) * (rise + drop));
            Vector3 nl = Turn(new Vector3(-rise, wx, 0).normalized, yaw), nr = Turn(new Vector3(rise, wx, 0).normalized, yaw);
            float y0 = eaves - drop, y1 = eaves + rise;
            r.Quad(P(-hx, y0, -hz), P(0, y1, -hz), P(0, y1, hz), P(-hx, y0, hz), nl, new Vector2(0, 0), new Vector2(0, slope), new Vector2(2 * hz, slope), new Vector2(2 * hz, 0), White);
            r.Quad(P(hx, y0, hz), P(0, y1, hz), P(0, y1, -hz), P(hx, y0, -hz), nr, new Vector2(0, 0), new Vector2(0, slope), new Vector2(2 * hz, slope), new Vector2(2 * hz, 0), White);
            // the slopes' thickness at the eaves and the verges (seen against the sky)
            Vector3 down = Vector3.down * thickness;
            r.Quad(P(-hx, y0, -hz), P(-hx, y0, hz), P(-hx, y0, hz) + down, P(-hx, y0, -hz) + down, Turn(Vector3.left, yaw), Vector2.zero, new Vector2(2 * hz, 0), new Vector2(2 * hz, thickness), new Vector2(0, thickness), White);
            r.Quad(P(hx, y0, hz), P(hx, y0, -hz), P(hx, y0, -hz) + down, P(hx, y0, hz) + down, Turn(Vector3.right, yaw), Vector2.zero, new Vector2(2 * hz, 0), new Vector2(2 * hz, thickness), new Vector2(0, thickness), White);
            // the underside (seen from below the eaves)
            r.Quad(P(-hx, y0, -hz) + down, P(-hx, y0, hz) + down, P(0, y1, hz) + down, P(0, y1, -hz) + down, Turn(new Vector3(rise, -wx, 0).normalized, yaw), Vector2.zero, new Vector2(2 * hz, 0), new Vector2(2 * hz, slope), new Vector2(0, slope), White);
            r.Quad(P(0, y1, -hz) + down, P(0, y1, hz) + down, P(hx, y0, hz) + down, P(hx, y0, -hz) + down, Turn(new Vector3(-rise, -wx, 0).normalized, yaw), Vector2.zero, new Vector2(2 * hz, 0), new Vector2(2 * hz, slope), new Vector2(0, slope), White);
            if (gable == null) return;
            StoneBuilder g = B(gable);
            Vector3 ez = Turn(Vector3.forward, yaw);
            g.Triangle(P(-wx, eaves, -wz), P(wx, eaves, -wz), P(0, y1, -wz), -ez, new Vector2(0, 0), new Vector2(width, 0), new Vector2(wx, rise), White);
            g.Triangle(P(wx, eaves, wz), P(-wx, eaves, wz), P(0, y1, wz), ez, new Vector2(0, 0), new Vector2(width, 0), new Vector2(wx, rise), White);
        }

        /// <summary>A hipped roof (four slopes up to a ridge, or a point where the box is square) over a box of <paramref name="width"/> by <paramref name="length"/>.</summary>
        public void Hip(string roof, Vector3 foot, float width, float length, float eaves, float rise, float overhang, float yaw)
        {
            float hx = width / 2 + overhang, hz = length / 2 + overhang;
            float ridge = Mathf.Max(0f, hz - hx);
            float y0 = eaves - overhang * rise / Mathf.Max(0.1f, width / 2), y1 = eaves + rise;
            Vector3 P(float x, float y, float z) => foot + Turn(new Vector3(x, y, z), yaw);
            StoneBuilder r = B(roof);
            Vector3 a = P(-hx, y0, -hz), b = P(hx, y0, -hz), c = P(hx, y0, hz), d = P(-hx, y0, hz), t0 = P(0, y1, -ridge), t1 = P(0, y1, ridge);
            float s = Mathf.Sqrt(hx * hx + (y1 - y0) * (y1 - y0));
            r.Quad(d, t1, t0, a, Turn(new Vector3(-(y1 - y0), hx, 0).normalized, yaw), new Vector2(0, 0), new Vector2(hz - ridge, s), new Vector2(hz + ridge, s), new Vector2(2 * hz, 0), White);
            r.Quad(b, t0, t1, c, Turn(new Vector3(y1 - y0, hx, 0).normalized, yaw), new Vector2(0, 0), new Vector2(hz - ridge, s), new Vector2(hz + ridge, s), new Vector2(2 * hz, 0), White);
            r.Triangle(a, t0, b, Turn(new Vector3(0, hx, -(y1 - y0)).normalized, yaw), new Vector2(0, 0), new Vector2(hx, s), new Vector2(2 * hx, 0), White);
            r.Triangle(c, t1, d, Turn(new Vector3(0, hx, y1 - y0).normalized, yaw), new Vector2(0, 0), new Vector2(hx, s), new Vector2(2 * hx, 0), White);
        }

        /// <summary>(live7) The darkened soil round a building's foot, its walls <paramref name="halfW"/> by <paramref name="halfD"/> about <paramref name="middle"/> (turned
        /// <paramref name="yaw"/>): a band <see cref="ContactWide"/> m out from the walls, <see cref="ContactStrength"/> at the wall fading to none, laid on
        /// <paramref name="ground"/> (x, z: the height) <see cref="ContactLift"/> m up, over the short grass, so the house sits in the land, not on it.</summary>
        public void Contact(Vector3 middle, float halfW, float halfD, float yaw, Func<float, float, float> ground)
        {
            if (ContactStrength <= 0f || ground == null || Shader.Find("Hacs/Showcase/TreeShade") == null) return;
            StoneBuilder b = B("contact");
            float w = ContactWide;
            byte inner = (byte)Mathf.RoundToInt(Mathf.Clamp01(ContactStrength) * 255f);
            var cIn = new Color32(0, 255, 255, inner);
            var cOut = new Color32(0, 255, 255, 0);
            Vector3 G(Vector3 local)
            {
                Vector3 p = middle + Turn(local, yaw);
                p.y = ground(p.x, p.z) + ContactLift;
                return p;
            }
            // each side a run of quads about a metre long, from the wall out; the corners are filled by running each side out past its ends
            void Side(Vector3 from, Vector3 to, Vector3 outward)
            {
                float length = (to - from).magnitude;
                int n = Mathf.Max(1, Mathf.CeilToInt(length));
                for (int k = 0; k < n; k++)
                {
                    Vector3 a = Vector3.Lerp(from, to, k / (float)n), c = Vector3.Lerp(from, to, (k + 1) / (float)n);
                    b.Quad(G(a), G(c), G(c + outward * w), G(a + outward * w), Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, cIn, cIn, cOut, cOut);
                }
            }
            Side(new Vector3(-halfW - w, 0, halfD), new Vector3(halfW + w, 0, halfD), Vector3.forward);
            Side(new Vector3(halfW + w, 0, -halfD), new Vector3(-halfW - w, 0, -halfD), Vector3.back);
            Side(new Vector3(halfW, 0, halfD), new Vector3(halfW, 0, -halfD), Vector3.right);
            Side(new Vector3(-halfW, 0, -halfD), new Vector3(-halfW, 0, halfD), Vector3.left);
        }
        /// <summary>(live7) The contact round a building: how far out (m), how dark at the wall (0..1 of the soil's colour), how far over the ground.</summary>
        public static float ContactWide = 1.6f, ContactStrength = 0.6f, ContactLift = 0.3f;

        /// <summary>A pole (a post, a log, a mast, a beam) from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public void Pole(string surface, Vector3 from, Vector3 to, float r0, float r1, int sides = 6) => RingShapes.Pole(B(surface), from, to, r0, r1, 1f, sides);

        /// <summary>A cylinder standing on <paramref name="foot"/> with its top capped (a tower, a well, a ger's wall, a barrel).</summary>
        public void Cylinder(string surface, Vector3 foot, float radius, float height, int sides = 12, float topRadius = -1f)
        {
            float top = topRadius < 0 ? radius : topRadius;
            RingShapes.Pole(B(surface), foot, foot + Vector3.up * height, radius, top, 1f, sides);
            Cone(surface, foot + Vector3.up * height, top, 0f, sides);
        }

        /// <summary>A cone (a tent, a haystack, a ger's roof): its base circle at <paramref name="foot"/>, its point <paramref name="height"/> m up (0: a flat disc).</summary>
        public void Cone(string surface, Vector3 foot, float radius, float height, int sides = 12)
        {
            StoneBuilder b = B(surface);
            Vector3 tip = foot + Vector3.up * height;
            float slant = Mathf.Sqrt(radius * radius + height * height);
            for (int k = 0; k < sides; k++)
            {
                float a0 = Mathf.PI * 2f * k / sides, a1 = Mathf.PI * 2f * (k + 1) / sides, am = (a0 + a1) / 2;
                Vector3 p0 = foot + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius, p1 = foot + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                Vector3 n = height > 1e-3f ? new Vector3(Mathf.Cos(am) * height, radius, Mathf.Sin(am) * height).normalized : Vector3.up;
                b.Triangle(p0, p1, tip, n, new Vector2(radius * a0, 0), new Vector2(radius * a1, 0), new Vector2(radius * am, slant), White);
            }
        }

        /// <summary>
        /// (live11) A rounded lump (a rock, a snow mound or drift, a clipped shrub, a pine's cloud of needles): an ellipsoid <paramref name="radii"/> about
        /// <paramref name="middle"/>, turned <paramref name="yaw"/>, its surface pushed in and out by <paramref name="lumpy"/> of its size (seeded by
        /// <paramref name="seed"/>, so the same lump each time), smooth-shaded; <paramref name="from"/> the share of its height below the middle it is drawn down to
        /// (0: the upper half only, a dome; 1: the whole), the cut closed by a flat underside.
        /// </summary>
        public void Blob(string surface, Vector3 middle, Vector3 radii, float yaw, float lumpy, int seed, float from = 0f, int around = 12, int up = 6)
        {
            StoneBuilder b = B(surface);
            float low = -Mathf.Asin(Mathf.Clamp01(from));
            int rows = up + (from > 0f ? Mathf.CeilToInt(up * -low / (Mathf.PI / 2f)) : 0);
            var pts = new Vector3[rows + 1, around + 1];
            var nrm = new Vector3[rows + 1, around + 1];
            float Noise(float a, float e)
            {
                // (a few lobes of a seeded sum of sines round the lump: smooth, no two alike)
                float h = seed * 0.6180339f;
                return Mathf.Sin(a * 2f + h * 7.1f) * Mathf.Cos(e * 3f + h * 3.3f) * 0.6f + Mathf.Sin(a * 3f + e * 2f + h * 11.7f) * 0.4f;
            }
            for (int i = 0; i <= rows; i++)
            {
                float e = Mathf.Lerp(low, Mathf.PI / 2f, i / (float)rows);
                for (int j = 0; j <= around; j++)
                {
                    float a = Mathf.PI * 2f * (j % around) / around;
                    float k = 1f + lumpy * Noise(a, e) * Mathf.Cos(e);
                    var unit = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
                    pts[i, j] = middle + Turn(new Vector3(unit.x * radii.x * k, unit.y * radii.y * k, unit.z * radii.z * k), yaw);
                    nrm[i, j] = Turn(new Vector3(unit.x / Mathf.Max(0.01f, radii.x), unit.y / Mathf.Max(0.01f, radii.y), unit.z / Mathf.Max(0.01f, radii.z)).normalized, yaw);
                }
            }
            float girth = Mathf.PI * (radii.x + radii.z);
            Vector2 U(int i, int j) => new Vector2(girth * j / around, (radii.y + radii.x) * i / rows);
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < around; j++)
                {
                    b.SmoothTriangle(pts[i, j], pts[i, j + 1], pts[i + 1, j + 1], nrm[i, j], nrm[i, j + 1], nrm[i + 1, j + 1], U(i, j), U(i, j + 1), U(i + 1, j + 1), White);
                    if (i + 1 < rows) b.SmoothTriangle(pts[i, j], pts[i + 1, j + 1], pts[i + 1, j], nrm[i, j], nrm[i + 1, j + 1], nrm[i + 1, j], U(i, j), U(i + 1, j + 1), U(i + 1, j), White);
                }
            Vector3 bottom = middle + Vector3.up * (Mathf.Sin(low) * radii.y);
            for (int j = 0; j < around; j++)
                b.Triangle(pts[0, j], pts[0, j + 1], bottom, Vector3.down, Vector2.zero, Vector2.right, Vector2.up, White);
        }

        /// <summary>A flat level quad (water, a floor, a paved yard) <paramref name="width"/> by <paramref name="length"/> about <paramref name="middle"/>.</summary>
        public void Flat(string surface, Vector3 middle, float width, float length, float yaw)
        {
            StoneBuilder b = B(surface);
            float hx = width / 2, hz = length / 2;
            Vector3 P(float x, float z) => middle + Turn(new Vector3(x, 0, z), yaw);
            b.Quad(P(-hx, -hz), P(-hx, hz), P(hx, hz), P(hx, -hz), Vector3.up, new Vector2(0, 0), new Vector2(0, length), new Vector2(width, length), new Vector2(width, 0), White);
        }

        /// <summary>A sloped quad (a ramp, a bank of seats, a lean-to) from the edge at <paramref name="a0"/>..<paramref name="a1"/> to <paramref name="b1"/>..<paramref name="b0"/>.</summary>
        public void Slab(string surface, Vector3 a0, Vector3 a1, Vector3 b1, Vector3 b0)
        {
            Vector3 n = Vector3.Cross(a1 - a0, b0 - a0);
            if (n.y < 0) n = -n;
            float w = Vector3.Distance(a0, a1), l = Vector3.Distance(a0, b0);
            B(surface).Quad(a0, a1, b1, b0, n, new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, l), new Vector2(0, l), White);
        }

        /// <summary>(desert 4) A quad a, b, c, d facing <paramref name="facing"/> with its uv given (m): one skin over a swept or eroded shape, its scan running on from
        /// quad to quad (Face starts the scan anew at each quad's first corner, and a wall of equal quads shows the same patch on each).</summary>
        public void Patch(string surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            => B(surface).Quad(a, b, c, d, facing, ua, ub, uc, ud, White);

        /// <summary>A quad a, b, c, d facing <paramref name="facing"/> (any way: a wall, an arch's underside), its uv in metres along a to b and a to d.</summary>
        public void Face(string surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
        {
            Vector3 u = b - a, v = d - a;
            float ul = u.magnitude;
            if (ul < 1e-5f) { u = c - d; ul = u.magnitude; }
            if (ul < 1e-5f) return;
            u /= ul;
            Vector3 w = (v - u * Vector3.Dot(v, u)).normalized;
            Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p - a, u), Vector3.Dot(p - a, w));
            B(surface).Quad(a, b, c, d, facing, Uv(a), Uv(b), Uv(c), Uv(d), White);
        }

        /// <summary>A triangle a, b, c facing <paramref name="facing"/> (a gable end), its uv in metres along a to b and up from that edge.</summary>
        public void Tri(string surface, Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
        {
            Vector3 u = b - a;
            if (u.sqrMagnitude < 1e-10f) return;
            u.Normalize();
            Vector3 w = ((c - a) - u * Vector3.Dot(c - a, u)).normalized;
            Vector2 Uv(Vector3 p) => new Vector2(Vector3.Dot(p - a, u), Vector3.Dot(p - a, w));
            B(surface).Triangle(a, b, c, facing, Uv(a), Uv(b), Uv(c), White);
        }

        /// <summary>
        /// A long-straw thatched roof, ridge along local x (turned <paramref name="yaw"/>) (props/rural.js ruralThatchSlab): one slab <paramref name="thickness"/> deep wound round its ridge,
        /// its eaves rounded off in a bullnose, its ends (the verges, <paramref name="verge"/> past the gables) thinned and drooped, the surface lumpy as thatch is. Its underside rests on
        /// the wall tops at +-<paramref name="halfSpan"/>, <paramref name="wallTop"/> up from <paramref name="foot"/> (the middle of the plan). Returns the outer apex's height over the foot.
        /// </summary>
        public float Thatch(string surface, Vector3 foot, float halfLength, float halfSpan, float wallTop, float pitchDegrees, float overhang, float verge, float thickness, float yaw, int seed, float shade = 1f)
        {
            StoneBuilder b = B(surface);
            float pitch = pitchDegrees * Mathf.Deg2Rad, c = Mathf.Cos(pitch), s = Mathf.Sin(pitch);
            float ridgeY = wallTop + halfSpan * Mathf.Tan(pitch);
            float eaveRun = (halfSpan + overhang) / c;
            Vector3 P(float x, float y, float z) => foot + Turn(new Vector3(x, y, z), yaw);

            // the profile's right half (z >= 0) from the outer apex round the eave to the inner apex: (z, y, 1 where the outer face takes the lumps)
            List<Vector3> Half(float T)
            {
                var pts = new List<Vector3>();
                Vector2 inner = new Vector2(eaveRun * c, ridgeY - eaveRun * s), outer = new Vector2(inner.x + s * T, inner.y + c * T);
                const int run = 4;
                for (int k = 0; k <= run; k++) pts.Add(new Vector3(Mathf.Lerp(0f, outer.x, k / (float)run), Mathf.Lerp(ridgeY + T / c, outer.y, k / (float)run), 1f));
                float cz = inner.x + s * T / 2, cy = inner.y + c * T / 2;
                for (int k = 1; k <= 3; k++)
                {
                    float a = Mathf.PI * k / 4f;
                    pts.Add(new Vector3(cz + T / 2 * (Mathf.Cos(a) * s + Mathf.Sin(a) * c), cy + T / 2 * (Mathf.Cos(a) * c - Mathf.Sin(a) * s), 0.5f));
                }
                for (int k = 0; k <= 2; k++) pts.Add(new Vector3(Mathf.Lerp(inner.x, 0f, k / 2f), Mathf.Lerp(inner.y, ridgeY, k / 2f), 0f));
                return pts;
            }
            List<Vector3> Loop(float T)
            {
                List<Vector3> right = Half(T);
                var loop = new List<Vector3>(right);
                for (int k = right.Count - 2; k >= 1; k--) loop.Add(new Vector3(-right[k].x, right[k].y, right[k].z));
                loop.Add(right[0]);
                return loop;
            }

            float X = halfLength + verge;
            // the rings along the ridge: x and a thickness factor (the ends thin to 0.42)
            var rings = new List<Vector2>
            {
                new Vector2(-X, 0.42f), new Vector2(-X + 0.07f, 0.8f), new Vector2(-X + 0.2f, 0.97f)
            };
            int inside = Mathf.Max(2, Mathf.CeilToInt((2 * X - 0.4f) / 0.8f));
            for (int k = 1; k < inside; k++) rings.Add(new Vector2(-X + 0.2f + (2 * X - 0.4f) * k / inside, 1f));
            rings.Add(new Vector2(X - 0.2f, 0.97f)); rings.Add(new Vector2(X - 0.07f, 0.8f)); rings.Add(new Vector2(X, 0.42f));

            var random = new System.Random(seed);
            float p0 = (float)random.NextDouble() * 10f, p1 = (float)random.NextDouble() * 10f, p2 = (float)random.NextDouble() * 10f;
            float Lump(float x, float v) => 0.035f * (Mathf.Sin(x * 2.3f + v * 1.9f + p0) * Mathf.Sin(x * 1.1f - v * 2.7f + p1) + 0.5f * Mathf.Sin(x * 6.1f + v * 4.3f + p2));

            List<Vector3> section = Loop(thickness);
            int n = section.Count;
            var along = new float[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + Mathf.Sqrt((section[i].x - section[i - 1].x) * (section[i].x - section[i - 1].x) + (section[i].y - section[i - 1].y) * (section[i].y - section[i - 1].y));
            var grid = new Vector3[rings.Count][];
            for (int j = 0; j < rings.Count; j++)
            {
                List<Vector3> loop = Loop(thickness * rings[j].y);
                grid[j] = new Vector3[n];
                float f = rings[j].y;
                for (int i = 0; i < n; i++)
                {
                    float z = loop[i].x, y = loop[i].y;
                    float bump = f < 0.5f ? 0f : loop[i].z * Lump(rings[j].x, along[i]) * f;
                    float nz = z == 0f ? 0f : Mathf.Sign(z) * s;
                    float droop = f < 1f ? (1f - f) * 0.08f : 0f;
                    grid[j][i] = P(rings[j].x, y + bump * c - droop, z + bump * nz);
                }
            }
            // the slab's skin, each quad facing away from the section's middle
            Vector3 middle = P(0f, wallTop + (ridgeY - wallTop) * 0.4f, 0f);
            Color32 tone = StoneBuilder.Grey(shade);
            // (live4: the straw aged as a roof ages, in the vertex shade (a Shaded surface): damp and moss darken the eaves and the bullnose, the ridge darker, the
            // rain's streaks run down from the eaves in uneven bands along the roof, the underside in shadow; the straw's courses a little uneven in their light)
            float eaveY = ridgeY - eaveRun * s;
            Color32 Aged(float x, int i, float y)
            {
                float h = Mathf.Clamp01((y - eaveY) / Mathf.Max(0.1f, ridgeY - eaveY));
                bool under = section[i].z < 0.25f, nose = section[i].z > 0.25f && section[i].z < 0.75f;
                float streak = 0.8f + 0.2f * Mathf.Sin(x * 3.1f + p0) * Mathf.Sin(x * 1.3f + p1) + 0.12f * Mathf.Sin(x * 7.7f + p2);
                float t = Mathf.Lerp(1f, streak, 1f - h);
                t *= Mathf.Lerp(0.62f, 1f, Mathf.SmoothStep(0f, 0.35f, h));
                t *= h > 0.92f ? 0.82f : 1f;
                t *= 0.93f + 0.07f * Mathf.Sin(h * 23f + x * 0.4f + p1);
                if (nose) t *= 0.6f;
                if (under) t *= 0.5f;
                return StoneBuilder.Grey(shade * t);
            }
            for (int j = 0; j < rings.Count - 1; j++)
                for (int i = 0; i < n - 1; i++)
                {
                    Vector3 a = grid[j][i], bb = grid[j + 1][i], cc = grid[j + 1][i + 1], d = grid[j][i + 1];
                    Vector3 facing = (a + bb + cc + d) * 0.25f - middle;
                    float x0 = rings[j].x + X, x1 = rings[j + 1].x + X;
                    float ay = Vector3.Dot(a - foot, Vector3.up), by_ = Vector3.Dot(bb - foot, Vector3.up), cy = Vector3.Dot(cc - foot, Vector3.up), dy = Vector3.Dot(d - foot, Vector3.up);
                    b.Quad(a, bb, cc, d, facing, new Vector2(x0, along[i]), new Vector2(x1, along[i]), new Vector2(x1, along[i + 1]), new Vector2(x0, along[i + 1]),
                        Aged(x0, i, ay), Aged(x1, i, by_), Aged(x1, i + 1, cy), Aged(x0, i + 1, dy));
                }
            // the thinned ends, closed
            for (int e = 0; e < 2; e++)
            {
                int j = e == 0 ? 0 : rings.Count - 1;
                Vector3 mid = Vector3.zero;
                for (int i = 0; i < n - 1; i++) mid += grid[j][i];
                mid /= n - 1;
                Vector3 way = Turn(new Vector3(e == 0 ? -1f : 1f, 0f, 0f), yaw);
                // (live4: the ends' straw runs down them (uv the section's own across and up) in the eaves' shade, where a stretched speck of the map drew a bright patch)
                Vector2 midUv = Vector2.zero;
                for (int i = 0; i < n - 1; i++) midUv += new Vector2(section[i].x, section[i].y);
                midUv /= n - 1;
                Color32 end = StoneBuilder.Grey(shade * 0.62f);
                for (int i = 0; i < n - 1; i++) b.Triangle(grid[j][i], grid[j][i + 1], mid, way, new Vector2(section[i].x, section[i].y), new Vector2(section[i + 1].x, section[i + 1].y), midUv, end);
            }
            return ridgeY + thickness / c;
        }

        // ---- standing the pieces

        /// <summary>
        /// (live12) The low pieces (<see cref="Piece.Low"/>: the lanterns, mounds, fences, paths, drifts, the town's rows beyond a wall, which never hide the fight)
        /// gathered by cells this many metres across into one piece a cell, a renderer a surface a cell (0: each its own). The Edo mansion stood 147 pieces in 521
        /// renderers, each drawn again into every shadow cascade, and its battle ran a frame slower than the meadow's at 500 men.
        /// </summary>
        public static float MergeCell = 40f;

        /// <summary>(live12) The low pieces merged by cell (<see cref="MergeCell"/>): their surfaces' shapes appended into one builder a surface a cell.</summary>
        private void MergeLow()
        {
            if (MergeCell <= 0f) return;
            var kept = new List<Piece>(Pieces.Count);
            var cells = new Dictionary<(int, int, bool), Piece>();
            foreach (Piece piece in Pieces)
            {
                if (!piece.Low || piece.Parts.Count == 0) { kept.Add(piece); continue; }
                Vector3 lo = new Vector3(float.MaxValue, 0f, float.MaxValue), hi = new Vector3(float.MinValue, 0f, float.MinValue);
                foreach (StoneBuilder part in piece.Parts.Values)
                    foreach (Vector3 p in part.Positions) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
                if (lo.x > hi.x) { kept.Add(piece); continue; }
                var key = (Mathf.FloorToInt((lo.x + hi.x) * 0.5f / MergeCell), Mathf.FloorToInt((lo.z + hi.z) * 0.5f / MergeCell), piece.Cast);
                if (!cells.TryGetValue(key, out Piece cell))
                {
                    cell = new Piece { Name = "low cell " + key.Item1 + " " + key.Item2, Low = true, Cast = piece.Cast };
                    cells[key] = cell;
                    kept.Add(cell);
                }
                foreach (KeyValuePair<string, StoneBuilder> part in piece.Parts)
                {
                    if (!cell.Parts.TryGetValue(part.Key, out StoneBuilder into)) cell.Parts[part.Key] = into = new StoneBuilder { Tile = part.Value.Tile };
                    int first = into.Positions.Count;
                    into.Positions.AddRange(part.Value.Positions);
                    into.Normals.AddRange(part.Value.Normals);
                    into.Uvs.AddRange(part.Value.Uvs);
                    into.Colours.AddRange(part.Value.Colours);
                    foreach (int i in part.Value.Indices) into.Indices.Add(first + i);
                }
            }
            Pieces.Clear();
            Pieces.AddRange(kept);
        }

        /// <summary>Build every piece under <paramref name="parent"/>: a renderer a surface a piece, on the wood's shader in the scanned maps; returns the pieces built.</summary>
        public int Build(Transform parent)
        {
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            MergeLow();
            var flags = new List<TownMesh.Hung>();
            for (int i = 0; i < Hung.Count; i++) if (Hung[i].Line) HungWash.Hang(parent, Hung[i], MaterialOf(Hung[i].Field, shader), i + 1); else flags.Add(Hung[i]);
            if (flags.Count > 0) HungFlags.Hang(parent, flags);
            int built = 0;
            foreach (Piece piece in Pieces)
            {
                if (piece.Parts.Count == 0) continue;
                var go = new GameObject(piece.Name) { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(parent, false);
                bool first = true;
                foreach (KeyValuePair<string, StoneBuilder> part in piece.Parts)
                {
                    if (part.Value.Triangles == 0) continue;
                    Mesh mesh = part.Value.Build(piece.Name + " " + part.Key);
                    _owned.Add(mesh);
                    Triangles += part.Value.Triangles;
                    var o = new GameObject(part.Key) { hideFlags = HideFlags.DontSave };
                    o.transform.SetParent(go.transform, false);
                    o.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = o.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = MaterialOf(part.Key, shader);
                    bool water = Surfaces.TryGetValue(part.Key, out Surface s) && s.Water;
                    bool contact = s.Contact;
                    renderer.shadowCastingMode = water || contact || !piece.Cast ? ShadowCastingMode.Off : s.TwoSided ? ShadowCastingMode.TwoSided : ShadowCastingMode.On;
                    renderer.receiveShadows = !contact;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    // (live3: every surface takes the sky's reflection, the glass's faint sky and the walls' share of the scene's colour; the matte ones by their roughness)
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                    piece.Renderers.Add(renderer);
                    Renderers++;
                    if (first) { piece.Bounds = renderer.bounds; first = false; } else piece.Bounds.Encapsulate(renderer.bounds);
                }
                built++;
            }
            return built;
        }

        /// <summary>A surface's material, made once: the wood's shader with the scan's colour, normal and arm maps, tinted; water as a smooth dark sheet (URP Lit).</summary>
        /// <summary>(next19) The lit screens' glow times this (PlaceWeatherLook.Glow: the blue hour's paper lamps strong against its blue), set before the kit is built.</summary>
        public float GlowGain = 1f;
        /// <summary>The standing crops' light and how far they are greyed, the weather's (PlaceWeatherLook.CropLight, CropGrey).</summary>
        public float CropLight = 1f, CropGrey;
        private static Color Cropped(Color colour, float light, float grey)
        {
            if (light == 1f && grey <= 0f) return colour;
            Color l = colour.linear;
            float own = 0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b, left = 1f - Mathf.Clamp01(grey);
            return new Color((own + (l.r - own) * left) * light, (own + (l.g - own) * left) * light, (own + (l.b - own) * left) * light, colour.a).gamma;
        }
        /// <summary>(live1) The lit screens' green and blue times this (its square for the blue): under 1 a deeper orange (PlaceWeatherLook.GlowWarm).</summary>
        public float GlowWarm = 1f;

        /// <summary>(live10) The lit screens drawn in their lattice (<see cref="Lattice"/>), a tile <see cref="LatticeTile"/> m (two panes by two).</summary>
        public static bool ShojiLattice = true;
        public static Vector2 LatticeTile = new Vector2(0.62f, 0.56f);
        /// <summary>(live10) The lattice's bars' width (a share of the tile) and their light (a share of the paper's).</summary>
        public static float LatticeBar = 0.045f, LatticeDark = 0.08f;
        private static Texture2D _lattice;

        /// <summary>(live10) The paper in its wooden grid: two panes across and two up a tile, the bars dark, the paper a little uneven (its fibre), made once.</summary>
        public static Texture2D Lattice()
        {
            if (_lattice != null) return _lattice;
            const int n = 128;
            var pixels = new Color32[n * n];
            var rng = new System.Random(1702);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float du = Mathf.Min(Mathf.Abs(Mathf.Repeat(u, 0.5f)), 0.5f - Mathf.Repeat(u, 0.5f)), dv = Mathf.Min(Mathf.Repeat(v, 0.5f), 0.5f - Mathf.Repeat(v, 0.5f));
                    float bar = Mathf.Min(du, dv) < LatticeBar * 0.5f ? 1f : 0f;
                    float paper = 0.9f + 0.1f * (float)rng.NextDouble();
                    // (the paper a touch brighter in each pane's middle: the lamp's light through it)
                    paper *= 0.88f + 0.12f * Mathf.Clamp01(Mathf.Min(du, dv) * 8f);
                    float l = Mathf.Lerp(paper, LatticeDark, bar);
                    byte c = (byte)Mathf.RoundToInt(Mathf.Clamp01(l) * 255f);
                    pixels[y * n + x] = new Color32(c, c, c, 255);
                }
            _lattice = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "PlaceShoji lattice", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            _lattice.SetPixels32(pixels);
            _lattice.Apply(true, false);
            return _lattice;
        }

        /// <summary>(final) A hall's whole screen, m: two sliding leaves of three panes across, a board foot panel and five rows of panes.</summary>
        public static Vector2 ScreenTile = new Vector2(1.86f, 1.75f);
        /// <summary>(final) The screens' light: the paper's at the lamp (ScreenCore) and far from it (ScreenEdge), by variant; the lamp's reach (m).</summary>
        public static float ScreenCore = 1f, ScreenEdge = 0.38f, ScreenReach = 0.62f;
        private static readonly Texture2D[] _screens = new Texture2D[3];

        /// <summary>(final) A whole screen's paper in its frame, lit by a lamp inside: bright near the lamp, deep amber toward the corners; the foot panel and the
        /// bars dark. Variant 0: the lamp mid room; 1: to one side; 2: a room lit from the next (dim and even).</summary>
        public static Texture2D Screen(int variant)
        {
            variant = Mathf.Clamp(variant, 0, 2);
            if (_screens[variant] != null) return _screens[variant];
            const int n = 512;
            var pixels = new Color32[n * n];
            var rng = new System.Random(1702 + variant);
            float[] lampU = { 0.93f, 0.42f, 1.5f }, lampV = { 0.72f, 0.8f, 0.6f }, core = { 1f, 0.9f, 0.5f }, edge = { 1f, 0.9f, 1.3f };
            const float leaf = 0.93f, stile = 0.032f, foot = 0.34f, top = 1.71f;
            float pane = (leaf - 2f * stile) / 3f, row = (top - foot) / 5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * ScreenTile.x, v = (y + 0.5f) / n * ScreenTile.y;
                    float lu = Mathf.Repeat(u, leaf);
                    bool frame = lu < stile || lu > leaf - stile || v > top || v < 0.04f || (v > foot - 0.03f && v < foot);
                    float l;
                    if (frame) l = LatticeDark * 0.6f;
                    else if (v < foot) l = LatticeDark * (0.9f + 0.5f * (float)rng.NextDouble());
                    else
                    {
                        float pu = Mathf.Repeat(lu - stile, pane), pv = Mathf.Repeat(v - foot, row);
                        float du = Mathf.Min(pu, pane - pu), dv = Mathf.Min(pv, row - pv), d = Mathf.Min(du, dv);
                        if (d < 0.006f) l = LatticeDark;
                        else
                        {
                            float a = (u - lampU[variant]) / ScreenReach, b = (v - lampV[variant]) / (ScreenReach * 0.9f);
                            float lamp = Mathf.Lerp(ScreenEdge * edge[variant], ScreenCore * core[variant], Mathf.Exp(-(a * a + b * b)));
                            float paper = 0.93f + 0.07f * (float)rng.NextDouble();
                            // (the bars' soft shadow on the paper beside them)
                            paper *= 0.82f + 0.18f * Mathf.Clamp01((d - 0.006f) * 40f);
                            l = lamp * paper;
                        }
                    }
                    byte c = (byte)Mathf.RoundToInt(Mathf.Clamp01(l) * 255f);
                    pixels[y * n + x] = new Color32(c, c, c, 255);
                }
            var made = new Texture2D(n, n, TextureFormat.RGBA32, true, false) { name = "PlaceShoji screen " + variant, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.DontSave };
            made.SetPixels32(pixels);
            made.Apply(true, false);
            return _screens[variant] = made;
        }

        /// <summary>(12-25) The coals' glow times this, set before the kit is built: a night's finish may ask for more or less of it.</summary>
        public static float EmberGain = 0.084f;   // (0.2 under the burnt night at its old exposure, a stop and a quarter lower)

        /// <summary>A surface drawn in a material of the caller's own, who keeps it (ScotsCrag: a story's rock).</summary>
        public void Use(string surface, Material material) { if (material != null) _materials[surface] = material; }

        public Material MaterialOf(string surface, Shader shader)
        {
            if (_materials.TryGetValue(surface, out Material made)) return made;
            Surface s = Surfaces.TryGetValue(surface, out Surface found) ? found : new Surface("Ground054", Color.white, 3f);
            if (Retint != null) s.Tint = Retinted(surface, s.Tint);
            Material m;
            if (s.Glow > 0f && s.Coal > 0)
            {
                // (12-25: a bed of coals. The saved screen material's variant (URP Lit with _EMISSION, kept in a player build), its maps taken off: black where it is
                // not glowing, the glow the surface's own red. PlaceEmbers swells and sinks it, each phase out of step with the others)
                Material saved = Resources.Load<Material>(ShojiResource);
                m = saved != null ? new Material(saved) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.hideFlags = HideFlags.DontSave; m.name = "Place " + surface;
                m.SetTexture("_BaseMap", null); m.SetTexture("_EmissionMap", null);
                m.SetColor("_BaseColor", new Color(0.02f, 0.015f, 0.012f));
                m.SetFloat("_Smoothness", 0.1f);
                m.EnableKeyword("_EMISSION");
                Color full = s.Tint * s.Glow * EmberGain;
                m.SetColor("_EmissionColor", full);
                PlaceEmbers.Add(m, full, s.Coal);
                _owned.Add(m);
                _materials[surface] = m;
                return m;
            }
            if (s.Glow > 0f)
            {
                // (a paper screen with a lamp behind it: its own warm light, whatever the night's sun does. Round 9: the saved material under Resources
                // (PlaceLookBuilder.BuildShoji), URP Lit with _EMISSION on, so a player build keeps the variant; nothing is made at run time. Not owned: never destroyed)
                Material saved = Resources.Load<Material>(ShojiResource);
                if (saved != null && (GlowGain != 1f || GlowWarm != 1f || ShojiLattice))
                {
                    // (next19: under a weather's finish that asks it (the blue hour's), a copy glowing GlowGain times over: the same variant, the saved asset untouched)
                    var brighter = new Material(saved) { hideFlags = HideFlags.DontSave, name = "Place " + surface + " x" + GlowGain };
                    Color warm = new Color(ShojiColour.r, ShojiColour.g * GlowWarm, ShojiColour.b * GlowWarm * GlowWarm);
                    brighter.SetColor("_EmissionColor", warm * s.Glow * GlowGain);
                    // (live10: the screens' lattice (kumiko), a grid of panes in the paper's light: the lit screens were flat glowing panels where the owner's night
                    // references and the page show the paper in its wooden grid. The box's uv is in metres, so the map is laid a pane pair per tile)
                    if (s.Screen > 0)
                    {
                        Texture2D screen = Screen(s.Screen - 1);
                        brighter.SetTexture("_BaseMap", screen);
                        brighter.SetTexture("_EmissionMap", screen);
                        brighter.SetTextureScale("_BaseMap", new Vector2(1f / ScreenTile.x, 1f / ScreenTile.y));
                    }
                    else if (ShojiLattice)
                    {
                        Texture2D lattice = Lattice();
                        brighter.SetTexture("_BaseMap", lattice);
                        brighter.SetTexture("_EmissionMap", lattice);
                        brighter.SetTextureScale("_BaseMap", new Vector2(1f / LatticeTile.x, 1f / LatticeTile.y));
                    }
                    _owned.Add(brighter);
                    _materials[surface] = brighter;
                    return brighter;
                }
                if (saved != null) { _materials[surface] = saved; return saved; }
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave, name = "Place " + surface };
                m.SetColor("_BaseColor", s.Tint);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", s.Tint * s.Glow);
            }
            else if (s.Contact)
            {
                m = new Material(Shader.Find("Hacs/Showcase/TreeShade")) { hideFlags = HideFlags.DontSave, name = "Place " + surface };
                m.SetColor("_Soil", s.Tint);
            }
            else if (surface == "puddle" && PlaceLandscapeStage.MakeWater(PlaceLandscapeStage.WaterLook.Puddle) is Material puddle)
            {
                // (the meadow's variants: rain standing on a card's mud, the landscape's water and not a smooth dark sheet: soft at its shore, mirroring)
                m = puddle;
            }
            else if (surface == "flagpool" && PlaceLandscapeStage.MakeWater(PlaceLandscapeStage.WaterLook.Flags) is Material pool)
            {
                m = pool;
            }
            else if (s.Water || shader == null || s.Map == null)
            {
                // (12-25: a surface with no scan was a null map further down, and that throw left everything after it in the kit unbuilt: a whole story ground. Drawn in its plain colour, and said)
                if (!s.Water && shader != null) Debug.LogWarning("[places] surface " + surface + " has no scan: drawn in its plain colour");
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave, name = "Place " + surface };
                m.SetColor("_BaseColor", s.Tint);
                m.SetFloat("_Smoothness", 1f - s.Rough);
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_EnvironmentReflections", 1f);
            }
            else
            {
                m = new Material(shader) { hideFlags = HideFlags.DontSave, name = "Place " + surface };
                string root = s.Map.StartsWith("Grass004") || s.Map.StartsWith("Ground054") || s.Map.StartsWith("Rock030") ? "Assets/ThirdParty/AmbientCG/" : ShowcaseForest.Root;
                void Map(string property, string path) { if (ShowcaseForest.Load != null && ShowcaseForest.Load(path, typeof(Texture)) is Texture t) m.SetTexture(property, t); }
                if (root == ShowcaseForest.Root)
                {
                    Map("_BaseMap", root + s.Map + "/" + s.Map + "_diff_2k.jpg");
                    Map("_NormalMap", root + s.Map + "/" + s.Map + "_nor_gl_2k.jpg");
                    Map("_ArmMap", root + s.Map + "/" + s.Map + "_arm_2k.jpg");
                }
                else
                {
                    Map("_BaseMap", root + s.Map + "/" + s.Map + "_2K-JPG_Color.jpg");
                    Map("_NormalMap", root + s.Map + "/" + s.Map + "_2K-JPG_NormalGL.jpg");
                }
                Color tint = Lifted(surface == "plough" ? new Color(PloughRed, PloughGreen, PloughBlue) : s.Tint, m.GetTexture("_BaseMap") as Texture2D, root == ShowcaseForest.Root ? root + s.Map + "/" + s.Map + "_diff_2k.jpg" : root + s.Map + "/" + s.Map + "_2K-JPG_Color.jpg");
                if (surface.StartsWith("rice")) tint = Cropped(tint, CropLight, CropGrey);
                m.SetColor("_Tint", tint); m.SetColor("_Tint2", tint);
                m.SetFloat("_Rough", surface == "plough" ? PloughRough : s.Rough); m.SetFloat("_NormalScale", s.Normal);
                m.SetVector("_Wind", Vector4.zero);
                m.SetFloat("_Cull", s.TwoSided ? 0f : 2f);
                m.SetFloat("_VertexShade", s.Shaded ? 1f : 0f);
                if (s.Through > 0f) m.SetColor("_Translucency", new Color(s.Through, s.Through, s.Through, 2f));
                // (final, Edo pass 3: a pine's and a shrub's lumps lit round by the moon, and by the night's foliage fill (Forest: _Wrap > 0))
                if (surface == "pine" || surface == "shrub") m.SetFloat("_Wrap", 0.5f);
                m.SetFloat("_Age", s.Age * AgeGain);
                if (s.AgeTint.a > 0f) m.SetColor("_AgeTint", s.AgeTint);
                if (s.MossTint.a > 0f) m.SetColor("_MossTint", s.MossTint);
                if (s.DampGain > 0f || s.AgeBroad > 0f || s.Stone > 0f) m.SetVector("_AgeDamp", new Vector4(s.DampGain > 0f ? s.DampFrom : 0.05f, s.DampGain > 0f ? s.DampGain : 3.2f, s.AgeBroad * AgeBroadGain, s.Stone * StoneGain));
            }
            m.enableInstancing = true;
            _materials[surface] = m;
            _owned.Add(m);
            return m;
        }

        /// <summary>(final) Surfaces' tints tried in a built player without a rebuild (a knob: -hacsKnob Places.PlaceKit.Retint=shopwood:0.4;0.3;0.2|wa:0.3;0.3;0.3); null: the table's.</summary>
        public static string Retint;
        /// <summary>(final, the coastal fort) The limestone's weathering (Surface.Stone) times this (a knob).</summary>
        public static float StoneGain = 1f;

        private static Color Retinted(string surface, Color tint)
        {
            foreach (string one in Retint.Split('|'))
            {
                string[] kv = one.Split(':');
                if (kv.Length != 2 || kv[0] != surface) continue;
                string[] c = kv[1].Split(';');
                if (c.Length == 3) return new Color(float.Parse(c[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(c[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture), tint.a);
            }
            return tint;
        }

        /// <summary>The least mean lightness (linear, Rec. 709) a surface's scan is drawn with: the tints are factors written for scans of about this lightness.</summary>
        public const float ScanFloor = 0.25f;

        /// <summary>(live7) Every weathered surface's age times this (a knob: 0 the clean kit of round 6).</summary>
        public static float AgeGain = 1f;
        /// <summary>The ploughed field's clay (the "plough" surface: Agincourt's fought floor): its colour and its roughness. TO TUNE LIVE (the table's until then).</summary>
        public static float PloughRed = 0.6f, PloughGreen = 0.5f, PloughBlue = 0.4f, PloughRough = 0.92f;   // (12-25, seen live: the table's 0.6, 0.55, 0.5 a shade warmer, wet loam; the shine off the clods' tops, 0.8 before)
        /// <summary>(live8) The broad weathering times this (a live knob).</summary>
        public static float AgeBroadGain = 1f;

        /// <summary>
        /// A surface's tint with its scan's darkness taken out: a scan whose mean lightness is under <see cref="ScanFloor"/> has the tint raised by the shortfall (its hue
        /// and grain kept). The tints are factors over the scan (the plaster's near white over a 0.37 scan); Poly Haven's weathered_planks is a dark grey scan, its mean
        /// 0.06, and every surface on it (the timber of the stakes, the beams, the carts' shafts and wheels, the fences, the shutters, the steel, the containers) drew
        /// at 0.4% to 3% albedo: black in every weather. Rock030's roof tiles (0.075) and the grass and planks scans (0.13) come up the same way; the bright scans are
        /// as they were. Unknown mean (no graphics device): the tint as given.
        /// </summary>
        public static Color Lifted(Color tint, Texture2D map, string path)
        {
            Color? mean = map != null ? PlaceGround.MeanOf(path, map) : null;
            if (!(mean is Color m)) return tint;
            float light = 0.2126f * m.r + 0.7152f * m.g + 0.0722f * m.b;
            if (light >= ScanFloor || light <= 1e-4f) return tint;
            Color lin = tint.linear * (ScanFloor / light);
            Color lifted = new Color(lin.r, lin.g, lin.b, 1f).gamma;
            lifted.a = tint.a;
            return lifted;
        }

        /// <summary>
        /// Keep the fight in view: a tall piece whose bounds cross the line from <paramref name="eye"/> to <paramref name="aim"/> (fattened by <paramref name="radius"/>) draws its
        /// shadow only, and so does one within <paramref name="near"/> of the lens (a wall filling the frame's edge); every other piece is drawn. Returns how many are hidden.
        /// </summary>
        public int ClearView(Vector3 eye, Vector3 aim, float radius = 1.2f, float near = 4f, PlaceKit beside = null)
        {
            // (its fellow kit's pieces are judged with it: a place's works and its dressing are two kits, the bastion in one and its sentry box in the other)
            Sweep(eye, aim, radius, near);
            if (beside != null) beside.Sweep(eye, aim, radius, near);
            return Settle(beside) + (beside != null ? beside.Settle(this) : 0);
        }

        private void Sweep(Vector3 eye, Vector3 aim, float radius, float near)
        {
            Vector3 way = aim - eye;
            float length = way.magnitude;
            var ray = new Ray(eye, length > 1e-4f ? way / length : Vector3.forward);
            _blocking.Clear();
            _rest.Clear();
            float level = Mathf.Max(eye.y, aim.y);
            foreach (Piece piece in Pieces)
            {
                if (piece.Renderers.Count == 0) continue;
                bool block = false;
                // (a low piece is never between the lens and the fight; nor is a piece wholly above them (a hall's ceiling, a truss): the 4-metre rule hid the subway's ceiling)
                if (!piece.Low && piece.Bounds.min.y <= level)
                {
                    Bounds fat = piece.Bounds;
                    fat.Expand(radius * 2f);
                    block = fat.Contains(eye) || (fat.IntersectRay(ray, out float at) && at < length) || piece.Bounds.SqrDistance(eye) < near * near;
                }
                (block ? _blocking : _rest).Add(piece);
            }
        }

        /// <summary>
        /// The sweep's verdicts put on the renderers (only where one changed: live12, setting 521 renderers' state every frame cost the Edo mansion's camera).
        /// (final, the coastal fort) What stands on a hidden piece goes with it: a bastion between the lens and the fight was put to its shadow and its sentry boxes,
        /// its guns and its parapet's run-off were left hanging in the air. <paramref name="beside"/>: a fellow kit whose hidden pieces count too.
        /// </summary>
        private int Settle(PlaceKit beside)
        {
            int hidden = 0;
            foreach (Piece piece in _blocking) if (Show(piece, false)) hidden++;
            bool any = _blocking.Count > 0 || (beside != null && beside._blocking.Count > 0);
            foreach (Piece piece in _rest)
                if (Show(piece, !(any && (StandsOn(piece.Bounds, _blocking) || (beside != null && StandsOn(piece.Bounds, beside._blocking)))))) hidden++;
            return hidden;
        }

        private static bool StandsOn(Bounds b, List<Piece> blocking)
        {
            Vector3 c = b.center;
            foreach (Piece under in blocking)
            {
                Bounds u = under.Bounds;
                // (and what lies whole within it, a house's lamp or its shutters in a piece of their own: hung in the air where the wall had gone)
                if (Within(b, u)) return true;
                // (its foot in the hidden piece's upper half or over it, and within its plan: a house beside a hidden one stays, and a hall's ceiling over a hidden pillar)
                if (b.min.y < u.center.y || u.max.y < b.min.y - 1.5f || c.x < u.min.x - 2.5f || c.x > u.max.x + 2.5f || c.z < u.min.z - 2.5f || c.z > u.max.z + 2.5f || b.size.x > u.size.x + 5f || b.size.z > u.size.z + 5f) continue;
                return true;
            }
            return false;
        }

        private const float WithinBy = 0.7f;
        private static bool Within(Bounds b, Bounds u) => b.min.x > u.min.x - WithinBy && b.max.x < u.max.x + WithinBy && b.min.z > u.min.z - WithinBy && b.max.z < u.max.z + WithinBy && b.min.y > u.min.y + 0.3f && b.max.y < u.max.y + WithinBy;

        private readonly List<Piece> _blocking = new List<Piece>(), _rest = new List<Piece>();

        /// <summary>The piece drawn, or put to its shadow only; true when it is hidden.</summary>
        private static bool Show(Piece piece, bool shown)
        {
            bool block = !shown;
            if (block == piece.Hidden) return block;
            piece.Hidden = block;
            foreach (Renderer r in piece.Renderers)
            {
                if (block) { if (r.shadowCastingMode != ShadowCastingMode.Off) r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; else r.enabled = false; }
                else
                {
                    r.enabled = true;
                    if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) r.shadowCastingMode = ShadowCastingMode.On;
                }
            }
            return block;
        }

        public void Dispose()
        {
            foreach (UnityEngine.Object o in _owned) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            _owned.Clear();
            _materials.Clear();
            Pieces.Clear();
        }
    }
}
