using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The Colosseum's values (slice C1), each reached by the live loop as <c>colosseum.Name</c> (the plan's as <c>colosseum.Plan.Name</c>; see <see cref="ShowcaseTuning"/>).
    /// The kept ones are <c>Looks/colosseum-look.json</c>.
    /// </summary>
    [Serializable]
    public sealed class ColosseumLook
    {
        public ColosseumPlan Plan = new ColosseumPlan();
        /// <summary>The gladiators' kit (GladiatorKit).</summary>
        public KitLook Kit = new KitLook();
        /// <summary>The sand's dust (ColosseumDust).</summary>
        public DustLook Dust = new DustLook();
        public int Seed = 80;

        // ---- the scanned surfaces (Poly Haven ids under Assets/ThirdParty/PolyHaven; THIRD-PARTY.md)
        /// <summary>The travertine of the walls and seats, the podium's facing, the plaster inside the galleries, the awning's cloth, the gates' and masts' wood.</summary>
        public string StoneMap = "large_sandstone_blocks_01", PodiumMap = "sandstone_cracks", GalleryMap = "rough_plaster_broken", LinenMap = "rough_linen", WoodMap = "weathered_planks";
        /// <summary>The sand raked smooth, and the sand churned and pebbly where the men have fought.</summary>
        // (final rounds: Poly Haven's sand_01 is a mottled olive ground that drew the arena as cracked marble; the fine warm sandy_gravel_02 is the raked sand,
        // the pebbly gravelly_sand what shows where the crust is broken)
        public string SandMap = "sandy_gravel_02", ChurnedMap = "gravelly_sand";
        /// <summary>Metres a tile of each covers.</summary>
        public float StoneTile = 3f, PodiumTile = 3f, LinenTile = 2f, WoodTile = 1.2f, SandTile = 2.2f, ChurnedTile = 1.6f;
        public Color StoneTint = new Color(0.86f, 0.80f, 0.70f), StoneTint2 = new Color(0.78f, 0.71f, 0.60f);
        public Color PodiumTint = new Color(0.90f, 0.86f, 0.78f), GalleryTint = new Color(0.40f, 0.36f, 0.30f);
        // (final rounds: with ArenaSand the tints are the sand's own colours, each scan divided by its mean (SandMean, ChurnedMean): the page's sand is #c9a675,
        // the references' paler and dustier)
        public Color SandTint = new Color(0.80f, 0.69f, 0.53f), ChurnedTint = new Color(0.62f, 0.50f, 0.36f);
        public Color SandMean = new Color(0.60f, 0.447f, 0.318f), ChurnedMean = new Color(0.569f, 0.431f, 0.298f);
        /// <summary>The sand's slow change of light and of warmth over metres (shares), the wear everywhere before the fight (patches of broken crust), the churned
        /// scan's normal, the pits' depth where churned, the slow swell.</summary>
        public float SandVary = 0.16f, SandWarm = 0.06f, SandUsed = 0.5f, ChurnedNormal = 1.4f, SandPits = 0.8f, SandSwell = 0.25f;
        /// <summary>The old stone (the Forest shader's weathering): how aged, the broad discolouring seen from afar, the grime's colour over the stone's, the dust
        /// at a wall's foot (its colour, the vertex shade it starts under and how fast it comes on).</summary>
        public float StoneAge = 0.8f, StoneBroad = 0.7f, FootFrom = 0.03f, FootGain = 3.2f;
        public Color StoneGrime = new Color(0.62f, 0.56f, 0.47f, 1f), StoneFoot = new Color(0.80f, 0.68f, 0.50f, 1f);
        public Color WoodTint = new Color(0.62f, 0.52f, 0.42f), IronTint = new Color(0.22f, 0.20f, 0.17f);
        public float StoneRough = 1f, StoneNormal = 1f, SandRough = 1f, SandNormal = 1.2f;

        /// <summary>The balustrade's slabs (KitPaint.Inscribed): the marble, its stain and how dirty, the letters' red paint, and how many times the three slabs go round.</summary>
        public Color Slab = new Color(0.80f, 0.77f, 0.70f), SlabStain = new Color(0.42f, 0.36f, 0.28f), Rubric = new Color(0.45f, 0.10f, 0.07f);
        public float SlabDirt = 0.7f;
        public int SlabRepeats = 16;

        // ---- the awning
        /// <summary>Alternate widths plain and dyed (the page: 0.98 0.95 0.88 and 0.86 0.62 0.42; the references: all unbleached linen, stained).</summary>
        public Color LinenTint = new Color(0.93f, 0.87f, 0.74f), LinenTint2 = new Color(0.84f, 0.74f, 0.58f);
        /// <summary>The sun let through the cloth (rgb) and how tightly toward the sun (a): the widths glow from below.</summary>
        public Color LinenThrough = new Color(1.0f, 0.82f, 0.55f, 2f);
        /// <summary>The awning as the sun's cookie (<see cref="ColosseumGobo"/>): half a tile's side (m), the light left under a width, the gaps' edge (m), and the light left
        /// under the wall's own rim (outside the awning).</summary>
        public float GoboHalf = 60f, SailShade = 0.3f, GoboSoft = 0.35f, RimShade = 0.15f;
        /// <summary>The air's share of the cookie under a width (the march's: darker than the surfaces', so the shafts between the widths are cut clean).</summary>
        public float SailAir = 0.08f;
        /// <summary>The lit air's share under the open middle: the one great column of lit dust, held down so that the shafts between the widths read against it.</summary>
        public float OculusAir = 0.35f;
        /// <summary>The sand's dust under the men (ImpactFx's ground dust): its thickness, size and life over the rule's own, and its colour.</summary>
        public float DustGain = 2.4f, DustWide = 1.5f, DustLong = 1.8f;
        public Color DustColour = new Color(0.80f, 0.72f, 0.58f, 0.5f);

        // ---- the sky
        public bool HdriSky = true;
        public string SkyMap = "kloofendal_43d_clear_puresky";
        public float SkyTurn = 0f, SkyExposure = 1f;
        public Color SkyTint = new Color(0.5f, 0.5f, 0.5f);

        // ---- the crowd (decorative only, D30: the page seats nobody)
        /// <summary>The share of the seats taken, a seat's width (m), the share of the seated who have stood up, and of those standing who have an arm up.</summary>
        public float Crowd = 0.9f, Seat = 0.56f, Standing = 0.3f, Cheering = 0.5f;
        /// <summary>How tall a spectator is drawn (m, standing), and how much each one's size varies.</summary>
        public float CrowdTall = 1.66f, CrowdVary = 0.1f, CrowdSkin = 1f;
        /// <summary>The cheer: how far an arm swings (rad), how fast (1/s), and the wave that runs round the bowl (its speed, rad/s; 0 none).</summary>
        public float CheerSwing = 0.5f, CheerRate = 5f, CheerWave = 0.6f;
        /// <summary>Roman tunics: undyed wool, ochre, madder red, woad blue, and the share of each (the rest undyed); the senators' rows (the first two) in white.</summary>
        public Color Undyed = new Color(0.86f, 0.80f, 0.68f), Ochre = new Color(0.78f, 0.58f, 0.26f), Madder = new Color(0.60f, 0.20f, 0.16f), Woad = new Color(0.26f, 0.36f, 0.52f), Toga = new Color(0.94f, 0.92f, 0.86f);
        public float OchreShare = 0.2f, MadderShare = 0.14f, WoadShare = 0.1f;
        /// <summary>The share of the first two rows in the toga (the rest of them dressed as everyone is).</summary>
        public float TogaShare = 0.4f;
        /// <summary>Spectators nearer the sand's middle than this (m) are drawn whole; farther, as their plainer selves.</summary>
        public float CrowdNear = 30f;
        /// <summary>Lane 4: inside this (m from the sand's middle) the spectators are the game's own body (SeatedSpectator, about 560 triangles each); the phone's nearer.</summary>
        // (Lane 6, the phone bench of 2026-12-13 at 2045x943, Phone tier, M1 Pro: 20 m 1.01M triangles 13.4 ms a frame, 17 m 0.79M 12.6 ms, 0 m 0.65M
        // 12.3 ms. 17 keeps the podium rows whole for about two thirds of the bodies' cost saved.)
        public float BodyNear = 24f, BodyNearPhone = 17f;

        // ---- the sand's wear (the forest's Wear on sand: where the record's men stand and plant their feet the raked sand is churned)
        public float Tread = 0.5f, Scuff = 2.6f, TreadWide = 1.2f, ScuffWide = 0.36f, Path = 0.25f, Patches = 0.5f, BareSpots = 0.3f;
        /// <summary>The rake's lines: their spacing (m) and depth (the normal's tilt), gone where the sand is trodden.</summary>
        public float BloodShade = 0.45f, BloodBrown = 0.6f;
        public float RakeSpacing = 0.11f, RakeDepth = 0.5f, RakeWander = 0.25f, RakeShade = 0.06f;
    }
}
