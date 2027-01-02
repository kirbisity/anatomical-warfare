using System;
using System.Collections.Generic;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (next18) The showcase's finish of a weather of the one weather system (WeatherPresets: a place picks a weather, it builds none of its own): what Unity draws over
    /// the open air's sky, cloud and haze for it, shared by every place under that weather, each place tuning only its colour and light (<see cref="Tune"/>). The grade
    /// (stops, contrast and saturation in URP's units added, the filter's red and blue scaled), the dome's light, the land's haze (a share of the page's for the place's
    /// visibility, in the page's horizon colour times <see cref="HazeLight"/>), the meter's turn toward the sun, the clouds' shadows on the land (the sun's cookie: a
    /// tile <see cref="CloudSize"/> m across, <see cref="CloudLit"/> of it in sun, <see cref="CloudShade"/> of the sun left under the cloud, drifting at
    /// <see cref="CloudDrift"/> m/s) and the shafts the volumetric march draws through the gaps (<see cref="Shafts"/>: the march's air thickened by it). Pure (no UnityEngine).
    /// </summary>
    public sealed partial class PlaceWeatherLook
    {
        public string Name;
        /// <summary>Stops, contrast and saturation added to the grade (URP's units).</summary>
        public float Exposure, Contrast, Saturation;
        /// <summary>(final, the canal town) The frame's saturation under this finish no lower than this (-100: no floor): a card's mist greyed the wet town to a monochrome.</summary>
        public float SaturationLeast = -100f;
        /// <summary>(final, the canal town) And its contrast no higher than this (100: no cap): the same mist's grade stood the town's oiled timber black.</summary>
        public float ContrastMost = 100f;
        /// <summary>(final, the canal town) Under a battle card's own mist (the weather "mist": EnvPlaces.Mist), the sun's and the sky's light times these over
        /// <see cref="SunGain"/> and <see cref="FillGain"/>: a card's mist lit the town by a hard sun with a tenth of the sky under it, its shade near black.</summary>
        public float MistSun = 1f, MistFill = 1f;
        /// <summary>(final, the canal town) The fog on the men and the staged houses times this under the place's own days (a card's mist is its own), and in the dome's horizon colour (the family's own otherwise).</summary>
        public float OwnFogShare = 1f;
        public bool HorizonFog;
        public float Red = 1f, Blue = 1f, Dome = 1f, Haze, HazeLight = 1f, Meter = 1f;
        public float CloudSize, CloudLit, CloudShade = 1f, CloudSoft = 0.1f, CloudDrift;
        /// <summary>(live5) The cloud shadows' grain (ShowcaseGobo: 0 many small patches, 1 fewer larger pools; under 0 the gobo's own default).</summary>
        public float CloudBroad = -1f;
        /// <summary>
        /// (final) The fight opens at a sunlit pool's near edge (ShowcaseGobo.ApplyClouds): the sun on the floor and for about three times <see cref="CloudOpen"/> m
        /// ahead of it (ahead: <see cref="CloudOpenTurn"/> degrees from Unity +z toward +x, the way the opening cameras look), cloud shade behind. 0: wherever the tile falls.
        /// </summary>
        public float CloudOpen, CloudOpenTurn;
        public float Shafts = 1f;
        /// <summary>(next19) The place's own lamps (PlaceDressing's: lanterns, fires) times this: a night's warm pools against its blue.</summary>
        public float Lamps = 1f;
        /// <summary>(live11) The torches round the fight (ShowcaseDirector's night torches) times this, their reach by its root.</summary>
        public float Torches = 1f;
        /// <summary>(final) How far a torch's light reaches, times its own; 0: the square root of <see cref="Torches"/>, as it was. A wide, soft pool that does not burn out at its foot.</summary>
        public float TorchReach;
        /// <summary>(next19) The lit paper screens' glow times this (PlaceKit.GlowGain).</summary>
        public float Glow = 1f;
        /// <summary>(final) The lit screens' and lanterns' light thrown on the ground (PlaceDressing.Spill and Pool), times the paper's own; 0: the glow where it is over 1, else none.</summary>
        public float Spill;

        /// <summary>
        /// (next20) The ground's own warmth, red and blue scaled on the land's colours (the terrain's layers, the blades, the pebbles), where the grade's
        /// <see cref="Red"/> and <see cref="Blue"/> tint the whole frame, sky and men too: the steppe's dun earth under a pale sky.
        /// </summary>
        public float GroundRed = 1f, GroundBlue = 1f;
        /// <summary>(live10) The ground's own light, its colours times this (1: the land's): the steppe's pale sand under a high sun, not a dark gravel.</summary>
        public float GroundLight = 1f;
        /// <summary>(next20) The land's haze's colour, red and blue scaled (the dust's warm air, the plain's blue-grey distance).</summary>
        public float HazeRed = 1f, HazeBlue = 1f;
        /// <summary>(next20) The dome's colour, red and blue scaled.</summary>
        public float SkyRed = 1f, SkyBlue = 1f;
        /// <summary>
        /// (next20) A night dome re-hued (0: as the sky table draws it): its light kept, its colour <see cref="NightHorizon"/> at the horizon to <see cref="NightZenith"/>
        /// overhead (sRGB hex), and at least <see cref="NightFloor"/> of the zenith colour's light, so it never goes black. The page's night table, its horizon glow a
        /// yellow-green under a blue night light, drew a green band under a black sky.
        /// </summary>
        public int NightZenith, NightHorizon;
        public float NightFloor;
        /// <summary>(next20) The dry ground's grass in tussocks: the blades stood only in clumps this many metres apart (0: an even sward, or none where the place has none).</summary>
        public float Tussocks;
        /// <summary>(next20) Pebbles and stones a square metre over the near ground (0: none).</summary>
        public float Pebbles;
        /// <summary>
        /// (next20) The sun's shafts drawn in the screen (ShowcaseShafts: the sky's bright break blurred out from the sun's place): their strength (0: none), and the break in
        /// the cloud round the sun (<see cref="Break"/>: its width, the cos of its angle off the sun; 0 none).
        /// </summary>
        public float ScreenShafts, Break;

        /// <summary>
        /// (live1) The finish's HDR and shading, over the family's post (ShowcaseDirector.ApplyFinishPost, a volume over the look's): the tone curve (<see cref="Tone"/>: 0
        /// the look's, 1 ACES, 2 Neutral); the bloom (<see cref="Bloom"/> its intensity, threshold and scatter; under 0: the look's); the colour grade in HDR before the
        /// curve (<see cref="Lift"/>, <see cref="Gamma"/>, <see cref="Gain"/>: offsets of LiftGammaGain's w; <see cref="ShadowsCool"/>: the shadows tinted toward blue
        /// and <see cref="HighlightsWarm"/> the highlights toward the sun's warmth, ShadowsMidtonesHighlights); the ambient occlusion (<see cref="Ao"/> SSAO's intensity
        /// and radius; under 0: the profile's); the sun's shadows (<see cref="ShadowSoft"/>: the light's angular size in degrees for the soft filter, 0 the default).
        /// </summary>
        public int Tone;
        public float Bloom = -1f, BloomThreshold = -1f, BloomScatter = -1f;
        public float Lift, Gamma, Gain, ShadowsCool, HighlightsWarm;
        /// <summary>
        /// How much of <see cref="HighlightsWarm"/> is kept where no lit air is marched (the phone, a PC at Low). The snow finishes' warmth was set through the march's grey veil, which holds the snow
        /// under the highlights' range; without it the whole field stands in the range and turned orange (measured at Pyongyang: red over blue 1.40 on the phone, 1.1 on the PC's brightest snow).
        /// </summary>
        public float WarmUnveiled = 1f;
        /// <summary>
        /// (final) The shade's colour muted and the sunlit colour kept (URP's saturation-by-luminance curve): saturation falls to 1 - <see cref="ShadeMute"/> at black and is
        /// whole from the luminance <see cref="ShadeMuteTo"/> up. The owner's storm-break reference has a muted olive land with colour only in the pools of sun. 0: off.
        /// </summary>
        public float ShadeMute, ShadeMuteTo = 0.3f;
        public float Ao = -1f, AoRadius;
        /// <summary>(live1) The straw's colour (the ground's dry layer, the dry blades) moved this share toward the grass's (0: the land's own).</summary>
        public float DryGreen;
        /// <summary>
        /// (1-2, the Pearl River's storm) The standing crops (the paddies' rice) as the weather leaves them, as <see cref="BladeRoot"/> and <see cref="BladeGrey"/> leave the
        /// sward, whose shader they do not share: their light times <see cref="CropLight"/>, and their colour taken toward its own grey by <see cref="CropGrey"/>. The rice is the web's
        /// bright young green, three times the sward's own: under the storm's fill, with none of the sward's shade, it glowed.
        /// </summary>
        public float CropLight = 1f, CropGrey;
        /// <summary>(1-2) A soaked paving's sheen under this weather (PlaceDress.WetSheen; 0: the place's own): a storm's film of water on the flags, in which the lanterns stand.</summary>
        public float PavedSheen;
        /// <summary>(live1) The sun's light and the sky's fill times these in the open air: the lit land against its shade (the storm's break: a bright sun, a dark fill).</summary>
        public float SunGain = 1f, FillGain = 1f;
        /// <summary>(final) The sky's fill on the figures against the land's (HacsUrpForward's _HacsFigureFillMore): over 1 the men in shade keep their shape.</summary>
        public float FigureFill = 1f;
        /// <summary>(final, Edo pass 3) The sky's fill on needles, leaves and snow-laden trees against the land's (Forest's _HacsFoliageFillMore): over 1 a
        /// night's pines keep their green where the sky alone left them black. 1: as the land.</summary>
        public float FoliageFill = 1f;
        /// <summary>(final, Edo pass 3) A cool rim on the men where they face the sky (HacsUrpForward's _HacsNightRim, linear): black cloth parts from
        /// dark ground. Black: none.</summary>
        public float RimR, RimG, RimB;
        /// <summary>The share of that rim a steel surface takes (0: none, a harness then stands by its mirror alone): a moon's edge along a helmet.</summary>
        public float RimSteel;
        /// <summary>(final) The low broad leaves' colour (PlacePlants: shrubs, dock, bracken) kept this much (1 whole; under 1 toward an olive grey and darker).</summary>
        public float LowLeafGain = 1f;
        /// <summary>(live1) The ground's scans' tiles times this (1: the scans' own): the steppe's sand from high up repeated in a grid at 5 m.</summary>
        public float GroundTile = 1f;
        /// <summary>(round 2) The ground's scans' normal maps times this (over PlaceGround.NormalScale): the battle's own ground, which the sim holds flat, catches a low
        /// sun in its small bumps.</summary>
        public float GroundNormal = 1f;
        /// <summary>(live1) A night's own sky's light (its zenith's and horizon's colours times this), where the page's dome is not drawn.</summary>
        public float NightSky = 1f;
        /// <summary>(12-25, the storm by night; the coordinator: "there is no light behind the clouds, so gaps are the darkest thing") Where the page's dome IS
        /// drawn by night, its open sky's light and the haze's looked up through times this (0: as they are; HacsSkyEnv.shader uHacsNightDome). The dome's night
        /// keeps the sky table's light under its re-hue, which <see cref="NightSky"/> and the two colours do not reach. The cloud has <see cref="DeckShade"/>.</summary>
        public float NightDome;
        /// <summary>(final) By night, the haze's light as a multiple of <see cref="NightHorizon"/>'s own (0: the day's haze light kept, in the night's hue: Edo's, with no far land to haze).</summary>
        public float NightHazeLight;
        /// <summary>(12-25) A night's own fog and far colour (0: the look's day one): a story's black wet night, where the day's pale fog stood a bright band at the sea's line.</summary>
        public int NightFog;
        /// <summary>(live1) The finish's own white balance over the family's (its temperature and tint), where <see cref="OwnBalance"/>: the golden hour's warm green-ward balance
        /// (+5, +6) turned the blue hour's sky teal.</summary>
        public bool OwnBalance;
        /// <summary>(live1) The lit paper screens' warmth (PlaceKit.GlowWarm: their green and blue scaled; 1 the saved colour's).</summary>
        public float GlowWarm = 1f;
        public float Temperature, Tint;
        /// <summary>(round 2) The day's sun turned this many degrees round the up axis (EnvRig.SunTurn; the place's <see cref="Tune.SunTurn"/> adds): 0 the page's.</summary>
        public float SunTurn;
        /// <summary>
        /// (round 2) The storm's own deck on the dome (HacsSkyEnv, over the page's sheet; <see cref="DeckCover"/> 0: none): its cover, its shade (the page's dark cloud
        /// times it), the sky's light through the break (<see cref="BreakLight"/>, times the dome's toward the sun) and the light on the torn edges (<see cref="DeckRims"/>).
        /// </summary>
        public float DeckCover, DeckShade = 1f, BreakLight = 1f, DeckRims;
        /// <summary>(round 2) The deck's lumps: their scale on the page's sheet, their warp (the billows' twist), the relief's light (their sunward sides lit), the share of the haze looked up through over it.</summary>
        public float DeckScale = 0.3f, DeckWarp = 2.5f, DeckRelief = 6f, DeckHaze = 1f;
        /// <summary>(round 2) The sky's light in the deck's gaps away from the break (cooled a little).</summary>
        public float DeckGap = 1f;
        /// <summary>(round 2) The sun's beams under the break in the world (ShowcaseBeams): their light, a share of the sun's (0: none), and how many.</summary>
        public float Beams;
        public int BeamCount = 40;
        /// <summary>
        /// (live3) The land's aerial perspective (ShowcaseAerial, in place of Unity's one-colour fog on the land): the page's haze's extinction times <see cref="Aerial"/>
        /// (0: none, the fog as before), thinning with height, blue first (the clear air's times <see cref="AerialAir"/>), filled with the sky's horizon light that way
        /// times <see cref="AerialLight"/>; <see cref="AerialShare"/> of the sun on the air; the dome's horizon washed <see cref="AerialSky"/> toward it, falling off upward at <see cref="AerialSkyRise"/>. A mist in the
        /// hollows: <see cref="Mist"/> its extinction (1/m) at <see cref="MistFloor"/> m over the field's ground, thinning over <see cref="MistHeight"/> m.
        /// </summary>
        public float Aerial, AerialAir = 1f, AerialLight = 1f, AerialShare = 0.7f, AerialSky, AerialSkyRise = 12f;
        public float Mist, MistHeight = 20f, MistFloor;
        /// <summary>(live3) The deck's edges' softness (1: as round 2's; more: wider, softer edges, less a cut-out).</summary>
        public float DeckSoft = 1f;
        /// <summary>(live4) The deck's volume (HacsSkyEnv; 0: round 3's flat deck): torn soft edges, each lump shaded by its slope to the sun, grey hearts and lit rims, a
        /// lower layer of scud under it, the sky darker toward the top of the frame.</summary>
        public float DeckVolume;
        /// <summary>(live5) The deck's billows (HacsSkyEnv; 0: round 4's noise): rounded puffs over its masses, <see cref="DeckCells"/> times the deck's scale
        /// across, the sun's light marched through them (<see cref="DeckMarch"/>: their sunward sides and rims lit, hearts and far sides grey), boiling at
        /// <see cref="DeckBoil"/>.</summary>
        public float DeckBillow, DeckCells = 4f, DeckMarch, DeckBoil = 0.05f;
        /// <summary>(live3) The blades' light let through toward the sun and their gloss taken down by this share (0: the page's): a low sun ahead glittered on every tip.</summary>
        public float BladeCalm;
        /// <summary>(live3) The sward shaded in itself (PlaceBlades): the blades darkened at their roots by <see cref="BladeRoot"/>, the clumps' hearts by <see cref="BladeClump"/>.</summary>
        public float BladeRoot, BladeClump;
        /// <summary>(live5) The sward's colour taken this share toward its own grey (<see cref="BladeGrey"/>: a lawn's saturation down to a meadow's), and varied over
        /// a few metres to tens (<see cref="BladeVary"/>: darker, cooler patches and lighter, warmer ones), where it stood one even green near the camera.</summary>
        public float BladeGrey, BladeVary;
        /// <summary>(12-25, the storm by night) The level light the exposure's key is taken from, held between these (0: free): a stormy night stays dark whatever the
        /// probe sees of its sky, and its grain with it (the key at 7.2 on the open meadow bleached the land; 5.9 was the picture wanted, at a level light of 0.033).</summary>
        public float KeyLightLeast, KeyLightMost;
        /// <summary>(live6) A short lawn of blades between the near map's swards (PlaceBlades: <see cref="BladeLawn"/> of the slots, <see cref="BladeLawnHeight"/> of the sward's
        /// height; 0: bare between them, a flat texture to the camera's feet), none on the paths, the floors and the water.</summary>
        public float BladeLawn, BladeLawnHeight = 0.4f;
        /// <summary>
        /// (live6) A photographed sky over the deck (HacsSkyEnv; null: the deck alone): an equirectangular HDR picture under Assets/ThirdParty (<see cref="SkyMapPath"/>),
        /// <see cref="SkyMapShare"/> of the dome's cloud, turned so its sun (<see cref="SkyMapSunU"/> across the picture, <see cref="SkyMapSunEl"/> degrees up) stands
        /// at the day's sun (its elevation warped to match), times <see cref="SkyMapGain"/>, its light a power <see cref="SkyMapContrast"/> about
        /// <see cref="SkyMapPivot"/> (its light eased under <see cref="SkyMapMost"/>: the sun is the Light's, and the probe's ambient takes the dome), its saturation <see cref="SkyMapSaturation"/>, the sun's glow <see cref="SkyMapGlow"/> added round the break. The haze, the
        /// horizon and the dome's grade stay the shader's own; the probe takes the dome, so the ambient and the reflections are the picture's.
        /// </summary>
        public string SkyMapPath;
        public float SkyMapShare = 1f, SkyMapGain = 1f, SkyMapContrast = 1f, SkyMapPivot = 0.5f, SkyMapSaturation = 1f, SkyMapGlow, SkyMapSunU = 0.5f, SkyMapSunEl = 22f, SkyMapMirror = 1f, SkyMapMost = 4f;
        /// <summary>(live6) The haze looked up through over the photographed sky: whole at the horizon (it meets the land's), <see cref="SkyMapHaze"/> of it above <see cref="SkyMapHazeRise"/> (the sine of the height).</summary>
        public float SkyMapHaze = 0.1f, SkyMapHazeRise = 0.15f;
        /// <summary>(live6) The photographed clouds drift with their shadows on the land (ShowcaseGobo.CloudGround) as a layer <see cref="SkyMapHeight"/> m up; a picture
        /// cannot drift for ever, so two takes of it a half cycle apart cross-fade over <see cref="SkyMapCycle"/> s, each moved at most half a cycle's drift off its home
        /// (the break stays round the sun).</summary>
        public float SkyMapHeight = 1500f, SkyMapCycle = 120f;

        /// <summary>
        /// (live10) A clear day's sky toward the sun (HacsSkyEnv): the haze looked up through, whole at the horizon, <see cref="SkyHaze"/> of it above
        /// <see cref="SkyHazeRise"/> (the sine of the height; <see cref="SkyHaze"/> 0: the page's haze all the way up), so the sky goes blue overhead over a milky
        /// horizon; the sun's disc and its glare drawn through the haze at <see cref="SunGlow"/> (0: the haze hides them), the glare's width a power
        /// <see cref="SunGlowTight"/> of the cos off the sun (smaller: wider). The steppe facing its sun drew a flat cream sky with no sun in it.
        /// </summary>
        public float SkyHaze, SkyHazeRise = 0.3f, SunGlow, SunGlowTight = 300f;
        /// <summary>(live10) The dome's colour overhead, red and blue scaled (1: as it is), reached at <see cref="SkyHighRise"/> (the sine of the height) and eased round the sun: the steppe's cream dome toward its low sun cooled to a pale blue above.</summary>
        public float SkyHighRed = 1f, SkyHighBlue = 1f, SkyHighRise = 0.5f;
        /// <summary>(live10) The day's sun stood at this height (degrees; 0: the page's): the steppe's low sun and its long shadows. The cloud's cover times <see cref="CloudGain"/>.</summary>
        public float SunHeight, CloudGain = 1f;
        /// <summary>(live10) The blades' green taken this share toward the straw's (a dry steppe's tussocks golden, not green; 0: the land's own grass).</summary>
        public float BladeDry;
        /// <summary>(live10) The blades' own red and blue scaled (linear, over the ground's warmth): the steppe's straw golden, not lime.</summary>
        public float BladeRed = 1f, BladeBlue = 1f;
        /// <summary>(final) The share of the ground's warmth (<see cref="GroundRed"/>, <see cref="GroundBlue"/>) laid on the bare earth's layer (1: as on the
        /// grass): the meadow's yellow-green warmth turned its brown soil orange, rust blotches over the land from high up.</summary>
        public float SoilWarm = 1f;
        /// <summary>(final) The meadow flowers' drifts over the land (PlaceFlowerDrifts: one drift field for the blades' petals near and the pale patches of
        /// flower heads seen from far): heads' clusters a square metre inside a drift (0: none, and the blades' flowers in their own noise as before).</summary>
        public float Flowers;

        /// <summary>
        /// The storm breaking (ENV_WEATHER heavy: a dark deck at 0.72 cover, gloom 0.85): a storm-grey sky, the sun through its gaps in broad moving patches over the land, lit
        /// slopes beside dark hollows, shafts in the haze, far hills blue-grey. Judged against the owner's reference for the meadow (next18/ref/meadow-target.png) and the
        /// page's stills at the battle's three poses.
        /// </summary>
        public static PlaceWeatherLook StormBreak = new PlaceWeatherLook
        {
            // (next18 m3 and a10, against the owner's reference and the page: ground luma 58 / 77 / 78 at the three poses, the reference's near land 52, mid 81; the sky a dark deck
            // over the fixed view (top luma 82), the break's glow and shafts toward the sun; a cloud under 700 m at a quarter of the sun put a whole view in its shade)
            // (live1, judged live in the kept editor against the reference and the page at the three poses, some forty stills: the march's air at 6 drew a cream wall
            // toward the sun (wide2 luma 154 in the middle distance against the reference's 109): at 1.5 with the land's haze 1.4, blue-grey, the far ridges stand
            // behind each other. The straw's yellow camouflage moved most of the way to the grass (DryGreen); the green warmed toward the reference's yellow-green;
            // the sun brighter over a darker fill, the trees' long shadows across the slopes (the shadows' reach was the fault there); the highlights warm and the
            // shade cool in the grade, a soft bloom; the break opened round the sun, the sky toward it bright as the reference's (luma 150 against 147).
            // The screen shafts stay off: from every pose the sun stands above the frame (22 degrees up), and their streaks only veiled the view)
            Name = "heavy", Exposure = 1.3f, Contrast = 42f, Saturation = -11f, Red = 1.08f, Blue = 0.88f, Dome = 0.2f, Haze = 1.4f, HazeLight = 0.5f, Meter = 0f,
            HazeRed = 1f, HazeBlue = 1f, GroundRed = 1.22f, GroundBlue = 0.72f, DryGreen = 0.6f, GroundNormal = 1.8f,
            // (live7, the reference's sunlit pools on the hills between the clouds' shadows: the shadows' edges harder (0.1), a little more of the land under cloud
            // and less sun left there, the sun brighter over a darker fill, so a pool in the sun stands out of the shade round it; the sky as it was)
            // (final, against the reference's land: mostly dark (ground median luma 60) with a few bright yellow-green pools (p95 133), where ours stood an even
            // lawn (median 93, p95 127): a third of the land in sun, in smaller pools (a tile 1000 m, the weight back on the finer masses, so the near field
            // holds two or three pools and not one cloud's edge), the fill lower, a tenth of a stop more for the pools)
            CloudSize = 1000f, CloudLit = 0.33f, CloudShade = 0.14f, CloudSoft = 0.1f, CloudDrift = 1.5f, CloudBroad = 0.3f, CloudOpen = 45f, CloudOpenTurn = 30f, Shafts = 0.6f,
            SoilWarm = 0.35f, Flowers = 0.9f,
            ScreenShafts = 0f, Break = 0.95f,
            SunGain = 4.6f, FillGain = 0.45f, FigureFill = 1.7f, LowLeafGain = 0.45f, HighlightsWarm = 0.4f, ShadowsCool = 0.12f, ShadeMute = 0.45f, ShadeMuteTo = 0.25f, Bloom = 0.35f, BloomThreshold = 0.9f, BloomScatter = 0.7f,
            // (round 2, judged live against the reference at the fixed pose: the page's sheet under the haze drew a flat grey with darker blobs, and the break round a
            // sun behind the camera was never seen (the meadow's tune turns its day to face the views). The deck its own: near-solid, dark slate, its lumps lit on
            // their sunward sides and their thin edges silver toward the sun, seen through a quarter of the haze; the break narrow (18 degrees), its gaps bright, the
            // gaps elsewhere a cool dim sky. A 32-degree break, a cream wall over the top of the frame. The rays the screen's shafts could not draw (a soft cream glow
            // over the whole top, at any strength) are sheets of lit air in the world under the break (Beams). The land dappled harder: the cloud's shade 0.12 of the
            // sun, the sun twice the look's over half its fill, a quarter stop of exposure back; the march's air thinner (0.6), its cream veil off the middle distance; the ground's warmth toward the reference's olive, the highlights warmer)
            // (live3, against the owner's "the web still has better depth and fog; the light looks artificial and deliberate": the land hazed as the page hazes it
            // (ShowcaseAerial: thick low down, blue first, in the sky's own horizon light, the dome's horizon washed to meet it), where Unity's one-colour fog at half
            // the sky's light stood a flat wall under a brighter horizon; ground luma at wide1 from the near to the far band 59 to 90 against the page's 60 to 91.
            // The light toward weather: the sun 1.6 over 0.7 of its fill (was 2 over 0.5) and four tenths of a stop of exposure off, the beams half, the deck's
            // edges twice as soft and their silver a third, the cloud's shadows on the land softer; the blades' glitter toward a low sun calmed, the sward
            // shaded in itself (dark roots and clump hearts), the ambient occlusion up so the men, the trees and the walls sit in the grass)
            // (live4, against the owner's reference after round 3 went dim and olive (wide1 ground 75 at saturation 0.52, the reference's 76 at 0.65): the land greener
            // and brighter, its red and blue back toward the grass's own (net red 1.46, blue 0.58), the sun brighter over the same fill (2.6 over 0.7) and a sixth
            // of a stop of exposure back, the grade's saturation given back (-8); the beams moderate again; the blades' tips a soft sheen, not a glitter.
            // Then, with the trees' shadows over the whole land (PlaceTreeShade) and the deck's volume, against the reference at wide1: exposure 0.42, saturation -11,
            // the ground yellow-green (net red 1.59, blue 0.48), the straw most of the way to the grass, the clouds' patches on the land smaller and crisper, the
            // beams a little stronger and the deck darker: wide1 sky / middle / ground luma 144 / 106 / 77 against the reference's 147 / 109 / 76)
            // (live5, against the reference at the three poses: the deck's streaks turned to billows (rounded puffs over its masses, lit by a short march toward the
            // sun: their sunward sides and the rims round the break bright, hearts and far sides slate); the clouds' shadows on the land fewer and larger (the
            // cookie's weight on its broad masses, a tile 2400 m across, 0.42 in sun) and the sun harder over a lower fill (3.4 over 0.5), a third of a stop of
            // exposure more and the dome held back: sunlit pools against dark shade, as the reference's; the beams wider and softer, a few more visible; the land's
            // haze about half (the reference's middle distance is clear and green, only its far ridges hazed), the far hills' relief and the far woods now read;
            // the sward greyer and varied in patches. wide1 sky / middle / ground 113-127 / 76-95 / 48-75 against the reference's 121-128 / 85-93 / 43-81)
            // (live6, the owner: "the light looks artificial and deliberate". The procedural deck read as marbled smoke: a photographed sky over it (SkyMap: ambientCG's
            // DaySkyHDRI021B, a stratocumulus deck with the sun through a thin patch at 32 degrees, CC0), its sun turned onto ours and its height warped to our 22, its
            // light a power 1.8 about 1 (a dark deck, a bright break) eased under 3; the haze whole at the horizon and a tenth above. Its rival, DaySkyHDRI060B (a blue
            // break in a white deck), read as fair weather. The haze's blue and red back to 1 and the land's airlight 0.8: away from the sun (wide2) the horizon stood a
            // navy band, the page's a grey mist. The beams half: under a real sky the fans read as an effect. wide1 sky 139 / 124 / 124 against the reference's 113-128)
            // (live8, the land under the break lit as the reference's: the director keys its exposure to the light on the level (KeyFor: the sun and the fill),
            // so the sun's gain alone moves nothing (4.6 to 9: the land's luma the same to a unit, the key two thirds of a stop down); the land stood dim olive
            // because the frame's exposure was held back for the sky. Exposure up 0.45 of a stop with the dome down as much (the sky's top bands as round 7's or
            // darker), the land's air thinner and darker (the middle distance clear, the far ridges blue-grey, not a milky veil), the fill a little up and a
            // little sun left under the cloud (the near sward in a cloud's shade read black-green, luma 22 at the foot of the fixed view, now 33), the sward's
            // own shading and grey eased (its shade read blue). Judged at the three poses with the drift held at 0 and running: wide1 land 58-101 against the
            // reference's 43-85, the sunlit pools yellow-green against the cloud's shade; then a quarter stop back, exposure 1 and the dome 0.2: with the drift
            // running and the near field in sun the land stood at 78-111, a lawn)
            Beams = 0.06f, BeamCount = 20,
            Aerial = 0.55f, AerialLight = 0.65f, AerialSky = 1f, AerialSkyRise = 5f,
            BladeCalm = 0.9f, BladeRoot = 0.2f, BladeClump = 0.2f, BladeGrey = 0.25f, BladeVary = 0.6f, BladeLawn = 1f, BladeLawnHeight = 0.35f, DeckSoft = 2f, DeckVolume = 1f, DeckBillow = 1f, DeckCells = 6f, DeckMarch = 2.5f, Ao = 1.2f, AoRadius = 0.8f,
            DeckCover = 1f, DeckShade = 0.25f, BreakLight = 1f, DeckRims = 1f, DeckScale = 0.15f, DeckWarp = 0.3f, DeckRelief = 3f, DeckHaze = 0.25f, DeckGap = 0.6f,
            SkyMapPath = "Assets/ThirdParty/AmbientCG/DaySkyHDRI021B/DaySkyHDRI021B_4K_HDR.exr", SkyMapSunU = 0.503f, SkyMapSunEl = 32f, SkyMapShare = 1f,
            SkyMapGain = 0.72f, SkyMapContrast = 1.5f, SkyMapPivot = 1f, SkyMapMost = 3f, SkyMapSaturation = 0.85f, SkyMapHaze = 0.1f, SkyMapHazeRise = 0.12f,
            // (live9, the sky's mood against the reference: the deck read pale and a little green, wide1's top bands 146 / 151 / 148 against its 113 / 121 / 128.
            // Most of that was the horizon's haze laid up to a quarter of the way up the dome over the deck: its rise halved (0.12) and the picture's light 0.72
            // with a gentler power (1.5), so the deck's body darkens without the dark side's slate going black (a steeper power about a higher pivot drew the
            // sky away from the sun near-black navy, closeup e), the dome a touch cooler (red 0.98, blue 1.04). The land's exposure is keyed to the ground's
            // light, so the land holds (wide1 ground 75 to 74); wide1 now 120 / 118 / 130 at the top, wide2's horizon a grey mist, no navy band)
            SkyRed = 0.98f, SkyBlue = 1.04f,
        };

        /// <summary>
        /// (live5) The shared ground kit for an open-air place with no weather finish of its own (<see cref="KitFor"/>): the land's aerial perspective in place of
        /// Unity's one-colour fog, the sward shaded in itself, greyed and varied, its tips calmed, and the ambient occlusion. The meadow's gains (rounds 3 to 5) sat in
        /// StormBreak alone, so Sanyuanli's rain and Catalaunian's clear day kept the flat fog wall and the lawn's even saturated green. Only these fields are read
        /// from it; the grade, the dome and the sun stay the place's look as tuned.
        /// </summary>
        public static PlaceWeatherLook Kit = new PlaceWeatherLook
        {
            Name = "kit", Aerial = 1f, AerialLight = 0.8f,   // (no wash on the dome: a clear day's blue went lavender)
            BladeCalm = 0.6f, BladeRoot = 0.45f, BladeClump = 0.3f, BladeGrey = 0.35f, BladeVary = 0.5f, Ao = 1.1f, AoRadius = 0.8f, BladeLawn = 1f, BladeLawnHeight = 0.35f,
        };
        public static bool KitOn = true;

        /// <summary>(live5) The ground kit's air lighter under these weathers (a mist is lit through: at the kit's 0.8 Pavia's white mist went a dark blue-grey).</summary>
        public static readonly Dictionary<string, float> KitAirLight = new Dictionary<string, float> { ["mist"] = 1.25f, ["fog"] = 1.25f };

        /// <summary>(live5) The ground kit at <paramref name="place"/> under <paramref name="weatherName"/>: <see cref="Kit"/> with the place's tune's
        /// <see cref="Tune.Aerial"/> and <see cref="Tune.Grey"/>, its air's light by <see cref="KitAirLight"/>.</summary>
        public static PlaceWeatherLook KitFor(string place, string weatherName = null)
        {
            if (!KitOn) return null;
            bool tuned = place != null && Tunes.ContainsKey(place), lit = weatherName != null && KitAirLight.ContainsKey(weatherName);
            if (!tuned && !lit) return Kit;
            PlaceWeatherLook kit = (PlaceWeatherLook)Kit.MemberwiseClone();
            if (tuned) { Tune tune = Tunes[place]; kit.Aerial *= tune.Aerial; kit.BladeGrey = Math.Min(1f, kit.BladeGrey * tune.Grey); }
            if (lit) kit.AerialLight *= KitAirLight[weatherName];
            return kit;
        }

        /// <summary>Any other weather a place has of its own, unlike its root's (Agincourt's overcast): the grade and the haze, no break in the cloud.</summary>
        public static PlaceWeatherLook Own = new PlaceWeatherLook
        {
            Name = "own", Exposure = -0.2f, Contrast = 24f, Saturation = -30f, Red = 1.05f, Blue = 1f, Dome = 0.42f, Haze = 1.2f, HazeLight = 0.8f, Meter = 0f,
            // (live11, against the page's Agincourt still: a soaked October plough, dark brown mud under a grey sky with the pools mirroring it, where Unity's
            // was a pale grey day over a green lawn: the grade's contrast up (24), the field's ground browner and its blades greyer. Ground 49 (brown) against the page's 51, before 58 (green))
            GroundRed = 1.3f, GroundBlue = 0.8f, BladeGrey = 0.7f,
            // (live6, judged at Agincourt's fixed and wide views: the ground kit's air (WithKitGround) in place of Unity's fog, which stood a beige wall on the far land
            // under the grey overcast; at the kit's 1 the far woods stood dark against the sky, at 3.5 the near field went into a fog; an overcast's air thicker)
            Aerial = 2f, AerialLight = 0.8f,
        };

        /// <summary>
        /// The Pearl River's own day (Canton, May). It had no finish, the page's balance alone: three quarters of its light a sun the men did not show, the sky's
        /// fill a ninth of it and the dome at 0.18, so no face under a shako could be read, the grass near black under a mid-grey sky, darker than Sanyuanli's
        /// thunderstorm on the same ground. A soft, even day (tuned live at Canton's fixed view and among the men, with Sanyuanli beside it, which stays the darker):
        /// the sky's fill two and a half times, the sun eased, the dome up and the frame a third of a stop. Its other numbers are a finish's defaults, which the
        /// look report showed to be the place's own before (exposure, contrast, saturation, dome gain the same to the last figure).
        /// </summary>
        public static PlaceWeatherLook PearlDay = PearlDayLook();
        private static PlaceWeatherLook PearlDayLook()
        {
            return new PlaceWeatherLook { Name = "pearl day", Exposure = 0.3f, FillGain = 2.5f, SunGain = 0.7f, Dome = 1.4f, BladeGrey = 0.6f };
        }

        /// <summary>
        /// (next19) Clear, hazy and dry: the steppe under a high pale sky (the owner's references next18/ref/steppe-sun-behind.png and steppe-facing-sun.png): the sky washed
        /// out toward a milky horizon, the dust's haze over a low flat skyline, the dun ground warm but grey (no sepia, no lawn), the low sun's shadows long and its dust lit
        /// when the view faces it. Shared by every open-air place on a dry ground (planned in the Dust family: Tumu, the Gobi, Carrhae) and by the places that pick it
        /// (<see cref="Picks"/>: the plain); each tunes only its colour and light (<see cref="Tunes"/>).
        /// </summary>
        public static PlaceWeatherLook Steppe = new PlaceWeatherLook
        {
            // (next19 k1, against the references and the page at the fixed pose: Tumu's ground luma 135 against the page's 130 and the reference's 133, its saturation 0.52
            // against the reference's 0.46 (the page's grey 0.18); at -22 and a 1.8 haze it stood washed white, luma 164 under a 195 sky)
            // (next20 k1: Tumu's ground 169, 134, 97 against the reference's 170, 132, 93; the Gobi's saturation 0.41 against 0.45; the far land paler in a thicker
            // neutral haze, 181, 155, 123 against 199, 178, 156)
            // (next20: the warmth moved off the frame onto the ground and its dust: the frame's red 1.08 and blue 0.86 drew Tumu's and the Gobi's sky sepia (179, 163,
            // 147) where the references' is a pale washed blue (193, 196, 200), and the men with it)
            // (live1, judged live against both references at Tumu's fixed, wide and sun-facing views: the sand's tile in a grid from high up (tiles times 4, the gravel
            // still fine at the fixed view); the dome brighter, the pale washed sky of the references (luma 208 against 203, was 166); more and taller tussocks, more stones)
            Name = "steppe", Contrast = 25f, Saturation = 10f, Red = 1f, Blue = 1f, Dome = 1.5f, HazeLight = 1f, Meter = 0.5f,
            // (live11, the sun-behind reference's pale sand with its gravel near the eye, where Unity's near ground read a dark gravel (luma 71-98 against 120-136):
            // the scans' bumps eased (0.4: at the low sun every pebble's shade side darkened the near ground), half the stones; the far dunes a pink band where
            // the reference's distance melts into a pale grey-blue: the dust's haze thicker and cooler (2.2, red 0.88, blue 1.1). Near ground 110-150)
            Shafts = 1.6f, HazeRed = 0.88f, HazeBlue = 1.1f, Haze = 2.2f, Tussocks = 1.4f, Pebbles = 1f, GroundTile = 4f, GroundNormal = 0.4f,
            // (live10, judged live at Tumu against both references from their own eyes (a man's height, the sun 18 degrees right of the view and the sun behind),
            // round 9's untuned sheet: facing the sun the sky stood a flat cream with no sun in it, the tussocks green. The haze looked up through thinned toward
            // the sun overhead (0.4 of it) and the dome cooled above (red 0.75, blue 1.12), so it goes a pale blue over a milky horizon; the sun's blown disc and
            // its glare drawn through the haze; no cloud; the blades all straw, warmed golden and let glow against the sun (calm 0.05); the dun ground lighter and
            // warmer (the sun-behind reference's pale sand, luma 120-150), a stop and two thirds less exposure for the brighter land and sky, a softer, wider bloom.
            // Facing the sun: sky bands 185-229 against the reference's 176-239; sun behind: ground 112-173 against 120-138)
            Exposure = -0.65f, GroundRed = 1.35f, GroundBlue = 0.88f, GroundLight = 1.35f, BladeDry = 1f, BladeRed = 1.15f, BladeBlue = 0.9f, BladeCalm = 0.05f,
            SkyHaze = 0.4f, SkyHazeRise = 0.25f, SkyHighRed = 0.75f, SkyHighBlue = 1.12f, SkyHighRise = 0.35f, SunGlow = 6.5f, SunGlowTight = 800f, CloudGain = 0f,
            Bloom = 0.5f, BloomThreshold = 1f, BloomScatter = 0.75f,
        };

        /// <summary>
        /// (next19) The blue hour at night with warm local lights (the owner's next18/ref/night-mansion.jpg and night-street-lantern.jpg): a deep blue sky, never black; the
        /// shade a cool blue; the lanterns' pools and the lit shoji strong and warm against it. Every open-air night (the Edo mansion under its snow).
        /// </summary>
        public static PlaceWeatherLook BlueHour = new PlaceWeatherLook
        {
            // (next19 n1/n2: the Edo mansion's snow at luma 70 and saturation 0.66, twice the page's 32 and the reference's 31; a stop and more down it was a flat navy with
            // the lamps' pools lost, so less down, the blue's saturation taken out of the snow and the lamps raised)
            // (next20: the frame's blue 0.92 and the page's night table's yellow-green horizon drew a green band under a black sky: the dome re-hued to the blue hour's
            // (the owner's reference's sky 11, 15, 24 overhead), the haze blue with it)
            // (live1, judged live at the Edo mansion against both night references: where the page's dome is not drawn Unity's procedural sky after sunset drew the
            // green band: the blue hour's own gradient sky (NightSky); the golden hour's warm green-ward white balance off (it turned the blue teal); the saturation
            // the family took out given back, a deep blue sky (sky 9, 22, 45) over blue snow; the screens a deeper orange, the lamps blooming warm)
            Name = "night", Exposure = 0f, Red = 1f, Blue = 1f, Dome = 1.6f, HazeLight = 1f, Meter = 0f,
            // (live10, against both night references and the page at the mansion: the screens flat glowing panels, red-orange in the player, the snow in front
            // of them unlit. The paper in its lattice (PlaceKit.Lattice), an amber nearer the references' (GlowWarm 0.7: their paper amber to cream, not red), its
            // light thrown on the verandah's boards and out over the snow in front of each screen (PlaceDressing.Spill). In the player at 0.7 the paper read
            // 211, 114, 66 against the mansion reference's amber 153-173, 96-100, 41-57 with cream hot spots: a touch more yellow, 0.8)
            // (live11, judged against both night references, mostly black with warm pools: the night too blue and too bright (snow luma 40-45, a saturated navy
            // sky, the far trees and land glowing blue). The moon at 0.7 and the sky's fill at 0.45 (a faint cool light, the silhouettes still read), the dome
            // near black with a faint grey-blue rise to the horizon (14 times 05070f to 1a2238, was 9 times 0a1230 to 2a3a66), the night's haze and its lit
            // march thinned (0.12 and 0.25: they glowed the far land and the horizon blue), the contrast eased so the shade stays a dim grey-blue and not crushed, its shadows
            // cooled a touch. Snow luma 7-10 under a sky of 3-10; the screens, the spill and the lanterns carry the frame)
            // (live11, the lead's review: overshot into a uniform navy murk, the men lost in it. Black and warm, not navy: the shade's blue taken down
            // (saturation -12, the fill 0.4, the shadows barely cooled), the moon up a little for the snow's and the roofs' edges (0.95), the sky darker
            // (10); the torches round the fight twice as strong and wider, so the men near them are warmly lit)
            // (live11, the lead's second review: the darkness and the men right, but the landscape asked for gone in it: the moonlit snow the brightest unlit
            // surface, as the lit stones in the reference are. The exposure's key meters the moon (more moon only darkened the frame), so the finish's
            // exposure up 2.2 EV and what rose with it held back: the sky's fill (0.12: the shade stays black), the torches, lamps and paper. Snow 20-35,
            // the garden, the roofs' snow and the town round the walls read at the fixed view and wide1; the sky's glow a quarter (2.5: the player drew it bluer than the editor) above a faint rim)
            // (live12, the lead: wide1's horizon a bright blue band (luma 59, blue 106) where the lantern reference's far hills are dark and only faintly cool.
            // The night's haze is what lit it, added over the far land in the horizon's blue: a quarter of it (0.03) and the horizon's hue greyer (1c2029):
            // the far land 30 at saturation 0.53, level with the near snow, no band; the near views unchanged to a unit)
            // (final, Edo pass 1, by measure on the real card (ronin47) against both night references (95th percentile of luma 112 and 141, never white; the
            // shade a neutral near-black, saturation 0.23 at the lantern street): the paper and every lamp's pool clipped to white (95th percentile 175 to
            // 221), the snow's shade a violet-blue (saturation 0.5 to 0.6), the rōnin's black cloth and the pines flat black. The neutral tone curve (ACES
            // bleaches a bright orange to pink-white); the grade's contrast off (15 over the look's own crushed the shade and burnt the pools); the paper
            // at a third of its glow (in the player 213, 161, 123: amber, where it was 255, 249, 245), the lamps at half, the torches' pools wide and under the clip (TorchReach, as the siege's night); the
            // shade's colour muted and the lit colour kept (ShadeMute: the blue out of the snow's shade, the amber whole), a little green-ward and warm
            // in the balance against the violet; the sky's light on the men two and a half times the land's (FigureFill: black cloth keeps its folds),
            // the land's fill at 0.3. In the editor: 95th percentile 105 to 131, shade saturation 0.26 at the garden and the fight)
            // (final, Edo pass 2, the lead: pass 1 had lost the mood, grey-brown and flat. The night a clear deep blue again (a blue sky paler toward the horizon,
            // the balance cooled, the shade's mute down to 0.3), a little contrast back, and the screens glowing: each room's lamp a bright core in its paper
            // (PlaceKit.Screen), measured in the player 255, 240, 199 at the core at a glow of 1.1, so 1.0; the torches 1.6 (their pools' middles clipped at 2.2))
            Shafts = 0.25f, Haze = 0.03f, Contrast = 8f, SunGain = 0.95f, FillGain = 0.3f, FigureFill = 2.5f, ShadowsCool = 0.15f, Saturation = -12f, FoliageFill = 2.5f, RimR = 0.035f, RimG = 0.05f, RimB = 0.085f, Torches = 1.6f, TorchReach = 3.5f,
            Lamps = 1f, Glow = 1f, Spill = 1.6f, NightZenith = 0x030f18, NightHorizon = 0x0e2e44, NightFloor = 1f, NightSky = 2.5f, OwnBalance = true, GlowWarm = 1.25f,
            Bloom = 0.8f, BloomThreshold = 0.6f, BloomScatter = 0.75f, HighlightsWarm = 0.6f, Tone = 2, ShadeMute = 0.45f, ShadeMuteTo = 0.3f, Temperature = -18f, Tint = -40f,
        };

        /// <summary>
        /// (final, Edo pass 1) The blue hour as the siege's and the lamplit town's nights were tuned over it (seen and closed out before the Edo mansion's night was
        /// measured against its references): their copies start here, so the mansion's tuning does not move them.
        /// </summary>
        public static PlaceWeatherLook BlueHourBefore()
        {
            PlaceWeatherLook night = BlueHour.Copy();
            night.Exposure = 1f; night.Contrast = 15f; night.FillGain = 0.12f; night.FigureFill = 1f; night.ShadowsCool = 0.05f; night.Saturation = -25f; night.Torches = 2f; night.TorchReach = 0f;
            night.Lamps = 2f; night.Glow = 1.4f; night.Spill = 0f; night.GlowWarm = 0.8f; night.HighlightsWarm = 0.3f; night.Tone = 0; night.ShadeMute = 0f; night.Temperature = 0f; night.Tint = 0f; night.NightZenith = 0x05070f; night.NightHorizon = 0x1c2029; night.FoliageFill = 1f; night.RimR = night.RimG = night.RimB = 0f;
            return night;
        }

        /// <summary>
        /// (next20) The land's haze in this finish's colour (linear rgb in, out): its red and blue scaled, and by night the blue hour's horizon hue at the haze's own light
        /// (the page's night table's horizon is a yellow-green: the men's fog and the march's air lit by it drew a green band over the land's edge).
        /// </summary>
        public void HazeColour(ref float r, ref float g, ref float b)
        {
            r *= HazeRed; b *= HazeBlue;
            if (NightHorizon == 0) return;
            float hr = Lin((NightHorizon >> 16) & 255), hg = Lin((NightHorizon >> 8) & 255), hb = Lin(NightHorizon & 255);
            float light = 0.2126f * r + 0.7152f * g + 0.0722f * b, hue = 0.2126f * hr + 0.7152f * hg + 0.0722f * hb;
            // (final: or its own light, where the finish says so: the day's haze light re-hued stood Pyongyang's far mountains a pale blue wall brighter than the night's sky)
            float k = NightHazeLight > 0f ? NightHazeLight : hue > 1e-6f ? light / hue : 0f;
            r = hr * k; g = hg * k; b = hb * k;
        }

        private static float Lin(int c) { float s = c / 255f; return s <= 0.04045f ? s / 12.92f : (float)System.Math.Pow((s + 0.055f) / 1.055f, 2.4); }

        /// <summary>
        /// (desert 4) The steppe's edge on a clear day (Tumu): the steppe's finish under a photographed sky, high cirrus over a dust-hazed horizon (Poly Haven's
        /// wasteland_clouds_puresky, CC0: its sun 0.600 across and 7 degrees up, turned and raised onto ours). The steppe's own dome was the Dust family's clear scan,
        /// whose few small clouds read as odd blobs in an empty sky. The scan's sunset yellow eased (its saturation 0.7), its light under the steppe's, the haze whole
        /// at the horizon only. The other dry places keep <see cref="Steppe"/> as it was judged.
        /// </summary>
        public static PlaceWeatherLook SteppeEdge = Edge();
        private static PlaceWeatherLook Edge()
        {
            PlaceWeatherLook look = (PlaceWeatherLook)Steppe.MemberwiseClone();
            look.Name = "steppe edge";
            look.SkyMapPath = "Assets/ThirdParty/PolyHaven/wasteland_clouds_puresky/wasteland_clouds_puresky_4k.hdr";
            look.SkyMapSunU = 0.6f; look.SkyMapSunEl = 7f; look.SkyMapShare = 1f;
            // (desert 4, seen: toward the sun the cloud was one white; its light eased under 2.2 and the contrast up, so the cloud keeps its shape there)
            look.LowLeafGain = 0.2f;   // (the few leafy plants among the dry scrub are dry too)
            look.SkyMapGain = 0.78f; look.SkyMapContrast = 1.3f; look.SkyMapPivot = 0.6f; look.SkyMapMost = 2.2f; look.SkyMapSaturation = 0.7f; look.SkyMapHaze = 0.15f; look.SkyMapHazeRise = 0.1f;
            return look;
        }

        /// <summary>
        /// (owner, 12-25: the shared weather's storm, by day) The asked storm's finish (the rainstorm): the meadow's storm deck with no break in it (the sun stays
        /// behind it: no gold), a stop and a half under the plain rain, the grass losing its green, the far land gone in the rain's veil. FIRST VALUES, written
        /// offline: to tune live at the meadow and at Dunnottar's gate.
        /// </summary>
        public static PlaceWeatherLook Storm = StormLook();
        private static PlaceWeatherLook StormLook()
        {
            PlaceWeatherLook look = StormBreak.Copy();
            look.Name = "storm";
            look.Break = 0.9995f; look.BreakLight = 0.5f; look.DeckRims = 0.25f; look.DeckShade = 0.16f; look.Beams = 0f; look.BeamCount = 0; look.Shafts = 0f; look.ScreenShafts = 0f;
            look.Exposure = StormBreak.Exposure - 1.35f; look.SunGain = 0.6f; look.FillGain = 2.4f; look.Red = 0.96f; look.Blue = 1.04f; look.Saturation = -38f; look.Contrast = 30f;
            look.GroundRed = 1f; look.GroundBlue = 1f; look.BladeGrey = 0.25f; look.HighlightsWarm = 0f; look.Flowers = 0.4f;   // (seen live 12-25 evening: the fill 2.2 and the blades' grey 0.25: the near grass reads, a little green left, the men's faces not yet pale; at 3 they are)
            // (12-25, the coordinator after the second look: the near grass a hole in the picture, two thirds of a stop up with a little green left (the fill up,
            // the grey down); the hills lost in the veil is the rainstorm's visibility, WeatherPresets). UNSEEN)
            look.Haze = 3f; look.Aerial = 1.6f; look.CloudDrift = 4f;
            look.CropLight = 0.38f; look.CropGrey = 0.4f;   // (by the still of 1-1: the rice 144 beside a sward of 74; about 85 to 90 asked. UNSEEN)
            return look;
        }

        /// <summary>
        /// (12-25) The storm by night: black, not blue; men are seen by torches and by the flash. The blue hour with its blue taken out, its sky near black, the
        /// storm's deck over it for the lightning to light. FIRST VALUES, written offline.
        /// </summary>
        public static PlaceWeatherLook StormNight = StormNightLook();
        /// <summary>
        /// Dunnottar's storm by night (the story's; judged live, 1 January 2027): the shared storm's deck over the sea, closed and grey, so that the rock and the walls stand dark against it;
        /// the land's fill up until a man sees where he sets his foot; the lightning (the story's own strength of it) shows the whole castle for a moment.
        /// </summary>
        public static PlaceWeatherLook SeaSiege = SeaSiegeLook();
        private static PlaceWeatherLook SeaSiegeLook()
        {
            PlaceWeatherLook storm = StormNightLook();
            storm.FillGain = 4.5f; storm.Exposure = -1.5f; storm.Saturation = -25f;
            storm.NightSky = 1.2f; storm.NightHorizon = 0x252d3c; storm.NightZenith = 0x101824;
            storm.DeckCover = 3f; storm.DeckShade = 1f; storm.DeckRelief = 0.9f; storm.DeckHaze = 0.07f; storm.NightDome = 0.74f; storm.Haze = 0.004f; storm.NightFog = 0x0b0e12; storm.NightHazeLight = 1f; storm.BreakLight = 0.6f;
            storm.RimR = 0.03f; storm.RimG = 0.045f; storm.RimB = 0.065f; storm.RimSteel = 0.5f;
            return storm;
        }
        /// <summary>A place's own storm by night, in the shared one's stead (a story played in the dark, where a man must see his footing and the rock stands against the cloud), by its key.</summary>
        public static readonly Dictionary<string, PlaceWeatherLook> StormNights = new Dictionary<string, PlaceWeatherLook>();
        private static PlaceWeatherLook StormNightLook()
        {
            PlaceWeatherLook look = BlueHour.Copy();
            look.Name = "storm night";
            look.NightZenith = 0x020306; look.NightHorizon = 0x05080d; look.NightSky = 0.5f; look.NightDome = 0.06f; look.Saturation = -45f; look.Temperature = 0f; look.Tint = 0f;
            look.SunGain = 0.15f; look.FillGain = 0.12f; look.Exposure = -0.8f; look.RimR = 0.02f; look.RimG = 0.022f; look.RimB = 0.026f;
            look.DeckCover = 1.5f; look.DeckShade = 0.02f; look.BreakLight = 0.3f; look.DeckRims = 0f; look.DeckScale = 0.15f; look.DeckWarp = 0.3f; look.DeckRelief = 3f; look.DeckHaze = 0.03f; look.BladeBlue = 0.67f; look.BladeRed = 0.85f; look.KeyLightLeast = 0.031f; look.KeyLightMost = 0.036f;   // (seen live 12-25 evening: the light of the night's sky was the open sky in the deck's gaps and the haze over it, which NightSky and the dome's colours did not reach: the deck closed (3) and its haze a fifth, the sky a dark blue-grey a little over the black land; a pale band stays along the horizon)   // (seen 12-25: the sky an even grey-violet, lighter than the land; shade and haze halved and more, UNSEEN)
             look.DeckGap = 0.6f;
            look.DeckSoft = 2f; look.DeckVolume = 1f; look.Break = 0.9995f;
            look.CropLight = 0.38f; look.CropGrey = 0.4f;
            return look;
        }

        /// <summary>The weathers with a finish of their own, by the weather's name (or "place:weather": that weather at one place only).</summary>
        public static readonly Dictionary<string, PlaceWeatherLook> Named = new Dictionary<string, PlaceWeatherLook> { ["heavy"] = StormBreak, ["steppe"] = Steppe, ["night"] = BlueHour, ["mobei:clear"] = SteppeEdge, ["pearlRiver:clear"] = PearlDay };

        /// <summary>(next19) The places that pick a finish by name over a clear sky of their own (the plain's open grassland under the steppe's dry haze).</summary>
        public static readonly Dictionary<string, string> Picks = new Dictionary<string, string> { ["plain"] = "steppe" };

        /// <summary>(next19) The weathers a dry ground (<see cref="For"/>'s dry) is finished as the steppe under.</summary>
        public static readonly string[] DryWeathers = { "clear", "dust" };

        /// <summary>A place's own colour and light over its weather's finish: stops, saturation added, red and blue scaled.</summary>
        public sealed class Tune
        {
            public float Exposure, Saturation, Red = 1f, Blue = 1f;
            /// <summary>(next20) The ground's and the haze's warmth scaled (over the finish's <see cref="GroundRed"/>, <see cref="HazeRed"/> and their blues).</summary>
            public float GroundRed = 1f, GroundBlue = 1f, HazeRed = 1f, HazeBlue = 1f;
            /// <summary>(next20) The land's haze times this (its share of the page's).</summary>
            public float Haze = 1f;
            /// <summary>(12-25) The sky's fill times this (over the finish's <see cref="PlaceWeatherLook.FillGain"/>): the shadows' light.</summary>
            public float Fill = 1f;
            /// <summary>(live1) The page's dome's light times this (over the finish's <see cref="Dome"/>).</summary>
            public float Dome = 1f;
            /// <summary>(next20) The ground's tussocks and pebbles kept (1) or not (0): an open grassland under the steppe's air has a sward, not tussocks.</summary>
            public float Dry = 1f;
            /// <summary>(round 2) Degrees the day's sun is turned (over the finish's <see cref="PlaceWeatherLook.SunTurn"/>).</summary>
            public float SunTurn;
            /// <summary>(live10) The day's sun's height (degrees; 0: the finish's): the steppe's low sun at Tumu, where Carrhae keeps its noon.</summary>
            public float SunHeight;
            /// <summary>(live5) The ground kit's aerial perspective and the sward's grey times these (<see cref="KitFor"/>, a place with no finish).</summary>
            public float Aerial = 1f, Grey = 1f;
        }

        /// <summary>The places' tunes, by place key.</summary>
        public static readonly Dictionary<string, Tune> Tunes = new Dictionary<string, Tune>
        {
            // (next19: the plain's olive grassland under the steppe's air: its warmth taken back to the page's olive (the steppe's red and blue on its grass drew a saturated
            // yellow, blue channel 22 of 255))
            // (next20: the warmth on the ground now, not the frame: the plain's own grass olive under the steppe's dun (net red 0.95, blue 1.03), its far land
            // in a blue-grey haze as the page's (net red 0.9, blue 1.08); a sward, no tussocks)
            // (live1: its far hills still sand-tan under the dust's warm air (the page's are olive and blue-grey): the haze bluer (net red 0.72, blue 1.28), the grass a little greener)
            // (live10: the steppe's exposure a third of a stop down for its lighter sand; the plain's grass, which keeps its own light, given it back)
            // (live11: the steppe's haze cooler and thicker; the plain's own held as it was (net red 0.72, blue 1.28, 2.5 of the page's))
            ["plain"] = new Tune { Exposure = 0.3f, Saturation = -25f, GroundRed = 0.7f, GroundBlue = 1.06f, HazeRed = 0.82f, HazeBlue = 1.16f, Haze = 1.13f, Dry = 0f },
            // (Carrhae's high noon sun metered a stop under the page's pale Harran plain: luma 71 against 170)
            // (live1: under the steppe's brighter dome a quarter stop back: ground luma 130 against the reference's 136)
            // (round 2: the meadow's day turned to face its battle's views (the fixed and the first wide pose), the owner's reference's backlit storm break: the break and
            // its rays over the land in front, the trees' shadows toward the eye, where the page's sun stood behind the camera and its break was never seen)
            ["meadow"] = new Tune { SunTurn = 160f, GroundRed = 1.3f, GroundBlue = 0.8f, Saturation = -6f },
            ["carrhae"] = new Tune { Exposure = 0.75f, Saturation = -10f },
            // (live10: the steppe's references' low sun and long shadows: Tumu's and Mobei's sun at 19 degrees (the page's 34), the sun in the view toward it)
            // (final: measured against the two steppe references: the ground a quarter stop down (the sun-behind median 165 against 146))
            ["mobei"] = new Tune { SunHeight = 19f, Exposure = -0.25f, Dome = 1.2f },
            // (final, the coasts: Zeelandia's and the village's pale strand read as snow under the fair day's cool white sun: the sand warmer, the frame a little down)
            ["coastFort"] = new Tune { GroundRed = 1.03f, GroundBlue = 0.95f, Exposure = -0.2f, Saturation = -8f },
            ["coastVillage"] = new Tune { GroundRed = 1.03f, GroundBlue = 0.95f, Exposure = -0.2f, Saturation = -8f, Dome = 1.25f },   // (the dome: the sky away from the sun stood navy)
        };

        /// <summary>(live1) The weathers' tunes over the finish, by weather name, before the place's own.</summary>
        public static readonly Dictionary<string, Tune> WeatherTunes = new Dictionary<string, Tune>
        {
            // (live1: a dust storm (Mobei) under the steppe's brighter dome went white (sky and middle luma 216/219 against the reference's 203/180): dome and haze held back)
            ["dust"] = new Tune { Dome = 0.8f, Haze = 0.69f },
        };

        /// <summary>
        /// The finish for a place under <paramref name="weatherName"/>: the night's at <paramref name="night"/>; the weather's own where it has one (whether the place
        /// brought it or has it of its own); the steppe's on a <paramref name="dry"/> ground under a clear or dusty sky; the one the place picks (<see cref="Picks"/>);
        /// else <see cref="Own"/> where <paramref name="ownWeather"/>, else null (the place's look as tuned). The place's <see cref="Tune"/> laid over it.
        /// </summary>
        /// <summary>Whether <paramref name="look"/> is a night's own finish (the blue hour's, a place's night, the snowfall's), by its name: a finish tuned over one keeps it.</summary>
        public static bool IsNight(PlaceWeatherLook look)
        {
            if (look == null) return false;
            if (look.Name == BlueHour.Name || look.Name == SnowfallNight.Name || look.Name == StormNight.Name) return true;
            foreach (PlaceWeatherLook n in Nights.Values) if (n.Name == look.Name) return true;
            return false;
        }

        public static PlaceWeatherLook For(string place, string weatherName, bool ownWeather, bool dry = false, bool night = false, bool hour = false)
        {
            PlaceWeatherLook look = night && weatherName == "heavysnow" ? SnowfallNight : night && weatherName == "rainstorm" ? (place != null && StormNights.TryGetValue(place, out PlaceWeatherLook stormed) ? stormed : StormNight) : night ? (place != null && Nights.TryGetValue(place, out PlaceWeatherLook own) ? own : BlueHour)
                : place != null && weatherName != null && Named.TryGetValue(place + ":" + weatherName, out PlaceWeatherLook here) ? here   // (a weather's finish at one place only: "sarhu:mist")
                : weatherName != null && Named.TryGetValue(weatherName, out PlaceWeatherLook named) ? named
                : dry && weatherName != null && System.Array.IndexOf(DryWeathers, weatherName) >= 0 ? Steppe
                : place != null && Picks.TryGetValue(place, out string pick) && Named.TryGetValue(pick, out PlaceWeatherLook picked) ? picked
                : ownWeather ? Own : null;
            if (look == null) return look;
            // (12-25, Dunnottar: under the storm a place's own night is not read, but the cold edge it gives its men against a black land must stay, or they sink
            // into the ground: the place's rim alone carried into the storm's night, where it has one)
            if (look == StormNight && place != null && Nights.TryGetValue(place, out PlaceWeatherLook rimmed) && (rimmed.RimR > 0f || rimmed.RimG > 0f || rimmed.RimB > 0f || rimmed.RimSteel > 0f))
            {
                look = StormNight.Copy();
                look.RimR = rimmed.RimR; look.RimG = rimmed.RimG; look.RimB = rimmed.RimB; look.RimSteel = rimmed.RimSteel;
            }
            if (KitOn && (look == Own || look == Steppe || look == SteppeEdge)) look = WithKitGround(look, look == Own);
            if (weatherName != null && WeatherTunes.TryGetValue(weatherName, out Tune weather)) look = Tuned(look, weather);
            // (pass 3: the strands' tune is their fair day's (pale sand under a white sun, the frame down): under the sea's storm it left the village near black)
            if (place != null && look != SeaStorm && Tunes.TryGetValue(place, out Tune tune)) look = Tuned(look, tune, hour || PlaceHours.Hour != null);
            return look;
        }

        /// <summary>
        /// (live6) The ground kit's gains (<see cref="Kit"/>: the aerial perspective, the sward shaded in itself and calmed, the ambient occlusion) laid on a finish that
        /// has none of its own: Agincourt's and the other own weathers' (<see cref="Own"/>) and the steppe's, which kept Unity's one-colour fog and the even sward when
        /// the kit reached only the places with no finish. <paramref name="green"/>: a green ground's too (its air, its grey and its short lawn); the steppe keeps its
        /// own dust haze (under the kit's air its far mountains stood a sharp mauve band where the references' melt into a milky horizon), its dun colour, no lawn.
        /// </summary>
        public static PlaceWeatherLook WithKitGround(PlaceWeatherLook look, bool green)
        {
            PlaceWeatherLook kit = (PlaceWeatherLook)look.MemberwiseClone();
            if (green && kit.Aerial <= 0f) { kit.Aerial = Kit.Aerial; kit.AerialLight = Kit.AerialLight; }
            if (kit.BladeCalm <= 0f) kit.BladeCalm = Kit.BladeCalm;
            if (kit.BladeRoot <= 0f) kit.BladeRoot = Kit.BladeRoot;
            if (kit.BladeClump <= 0f) kit.BladeClump = Kit.BladeClump;
            if (kit.BladeVary <= 0f) kit.BladeVary = Kit.BladeVary;
            if (kit.Ao < 0f) { kit.Ao = Kit.Ao; kit.AoRadius = Kit.AoRadius; }
            if (green && kit.BladeGrey <= 0f) kit.BladeGrey = Kit.BladeGrey;
            if (green && kit.BladeLawn <= 0f) { kit.BladeLawn = Kit.BladeLawn; kit.BladeLawnHeight = Kit.BladeLawnHeight; }
            return kit;
        }

        /// <summary>
        /// (12-25) A battle card's own tune over its place's finish, by day: cards that share a place under different weathers (Pavia is the field under a thick
        /// February mist). Pavia: the coordinator, "far too dark; men and hedge must read; about one stop up in the shadows, by the place's own light": the
        /// sky's fill doubled and the figures' with it, the sun and the frame as they were. UNSEEN.
        /// </summary>
        public static readonly Dictionary<string, Tune> LevelTunes = new Dictionary<string, Tune> { ["pavia"] = new Tune { Fill = 2f } };

        /// <summary>The finish <paramref name="look"/> under the card <paramref name="level"/>'s own tune (null, or a card with none: as it is).</summary>
        public static PlaceWeatherLook ForLevel(PlaceWeatherLook look, string level) =>
            look != null && level != null && LevelTunes.TryGetValue(level, out Tune tune) ? Tuned(look, tune) : look;

        private static PlaceWeatherLook Tuned(PlaceWeatherLook look, Tune tune, bool hour = false)
        {
            PlaceWeatherLook tuned = (PlaceWeatherLook)look.MemberwiseClone();
            tuned.Exposure += tune.Exposure;
            tuned.FillGain *= tune.Fill;
            tuned.Saturation += tune.Saturation;
            tuned.Red *= tune.Red;
            tuned.Blue *= tune.Blue;
            tuned.GroundRed *= tune.GroundRed;
            tuned.GroundBlue *= tune.GroundBlue;
            tuned.HazeRed *= tune.HazeRed;
            tuned.HazeBlue *= tune.HazeBlue;
            tuned.Haze *= tune.Haze;
            tuned.Dome *= tune.Dome;
            tuned.Tussocks *= tune.Dry;
            tuned.Pebbles *= tune.Dry;
            // (live10: the dry ground's straw blades, their gold and the sand's light kept where it is dry; an open grassland keeps its own green sward and light)
            tuned.BladeDry *= tune.Dry;
            tuned.BladeRed = 1f + (tuned.BladeRed - 1f) * tune.Dry;
            tuned.BladeBlue = 1f + (tuned.BladeBlue - 1f) * tune.Dry;
            tuned.GroundLight = 1f + (tuned.GroundLight - 1f) * tune.Dry;
            tuned.SunTurn += tune.SunTurn;
            // (slot 3: the place's own sun height is its battle's hour's; under an asked hour (the tuner's or the picker's: a dusk, a dawn) the hour sets the sun. Tumu at
            // dusk kept its 19 degrees under the dusk's air, the dome was scaled up 38 times and the frame drew as one grey sheet)
            if (tune.SunHeight > 0f && !hour) tuned.SunHeight = tune.SunHeight;
            return tuned;
        }
    }
}
