// The open air of a place, described once and drawn by one system (src/env/): the sun and the sky it lights, the
// haze between the eye and the hills, the wind, the weather, the land beyond the fighting floor, what grows on it
// and what drifts in the air over it.
//
// A place says what it is (PLACE_ENV below); nothing here or in the other env modules names a place. Converting
// another place is writing its description. A weather (ENV_WEATHER) is a change to the same description: more
// cloud, thicker air, a harder wind, rain or snow falling, the ground wet. `envSetWeather` (index.js) puts one on.
//
// Units are metres, seconds, radians unless a name says otherwise. Colours are the game's display values (the
// renderer does no colour management: looks.js), so every light sum is done in display space, and may pass 1:
// the frame is ended by a camera's last steps (post.js: the sums are decoded to light, exposed, bent by one
// filmic curve and graded), so the sun can be several times the sky and neither clips.
//
// Where a figure is physical it says what it is and how it was reached. None of them was looked up for this work:
// those marked "approximate" are commonly quoted values written from memory, to be checked before anything is
// built on their exactness. The rest are set by eye against the reference frames, and say so.

export const ENV = {
  // ---- the air --------------------------------------------------------------------------------------------
  air: {
    // Rayleigh optical depth of the whole atmosphere looking straight up, for red, green and blue light:
    // the scattering coefficients at sea level (approximate: 5.8, 13.5, 33.1 per 10^6 m at 680, 550, 440 nm)
    // times a scale height of about 8.4 km. Blue is scattered 5.7 times as much as red: the blue sky, the red sun.
    rayleighDepth: [0.049, 0.113, 0.278],
    // The same coefficients per metre at the ground, for the haze over the land: a hill 10 km off has lost
    // 6, 13 and 28 % of its red, green and blue to the air and gained the sky's in their place, which is why
    // far ridges go blue before they go pale.
    rayleighPerMetre: [5.8e-6, 13.5e-6, 33.1e-6],
    // Koschmieder: the eye loses a dark thing against the sky when its contrast falls to 2 %, so
    // visibility V = ln(1 / 0.02) / extinction = 3.912 / extinction. The haze's extinction per metre is this over V.
    // The same haze looked straight up through is that extinction times the height it thins over (its optical
    // depth: a place's 40 km and 1000 m give 0.1; approximate figures for comparison: clean country air 0.05 to
    // 0.1, a hazy summer day 0.3), and that depth is what whitens the sky and dims the sun: one haze, not two.
    koschmieder: 3.912,
    // Air masses toward the horizon: 1 / (cos z + 0.50572 (96.07995 - z)^-1.6364), z in degrees (the Kasten-Young
    // form, constants from memory; it gives 38 air masses at the horizon and 1 at the zenith, the known ends).
    airMass: [0.50572, 96.07995, 1.6364],
    // How forward the haze throws light (Henyey-Greenstein g): 0.76 is the usual figure for haze, approximate.
    // It is what makes the glow round a low sun.
    hazeForward: 0.76,
    // Thick haze glows on every side, not only round the sun: the light it throws wide of the beam (1 - g^2 of
    // its depth along the sun's path, the share that dims the sun on the ground) is scattered again and again
    // and comes from everywhere. As a source beside the sun's beam (whose phase function averages 1): the flux
    // strewn, sun x sin(elevation) x (1 - exp(-wide depth)), spread over the sphere is 4 / pi x pi = 4 times
    // itself in those units, of which about half is still in the layer and not gone out of its top or into the
    // ground (approximate; the half is a guess at a layer one or two depths thick). Without it a mist seen away
    // from a low sun was near black beside a white glow, where a real one is pale grey all round and brighter
    // sunward. On a clear day the term is a tenth of the sun and whitens the low sky a little.
    hazeStrewn: 2,
    // The haze's light is tabled along the horizon only (the sky table's lowest row), but the sun stands over
    // it: a sight line nearer the sun than the level line under it is brighter by the ratio of the phase
    // function at the two angles, which is the bright patch of mist round a low sun. `aureole`: the share of
    // the haze's light that follows that ratio (light scattered once; the rest has been scattered about and
    // comes evenly). By eye against the second reference, where the mist toward the sun burns white.
    aureole: 0.45,
    // The share of the sun's own dimming that the light scattered into the sky has also suffered, looking along
    // the horizon and straight up: light seen overhead was scattered high, where the sun's path through the
    // air was short, so the zenith stays blue over an amber horizon at sunset. 1 would be the ground's own sun
    // colour everywhere (a brown zenith at dusk), 0 none. By eye.
    skyPathShare: [0.6, 0.16],
    // Light scattered more than once fills the sky in: this share of the single-scattered light, without the
    // sun's direction in it and as blue as the air scatters. By eye, so the sky opposite a low sun is not black.
    multiScatter: 0.3,
    // The sun's light before the air (display units; the light sums are display space), and how the sky's
    // radiance becomes a display value: (1 - exp(-skyExposure x radiance)) ^ (1 / skyGamma). A plain gamma of
    // 2.2 and an exposure of 4 give the sky the eye sees at noon, pale to the horizon; the reference frames hold
    // their skies down as a film grade does (deep blue from 15 degrees up, the horizon grey-blue and not white),
    // and 2.2 with 1.1 lands there: a late-afternoon sky 0x5a89b6 at 15 degrees, 0x29477f overhead. Both by eye.
    sunPower: 1.0,
    skyExposure: 2.2,
    skyGamma: 1.1,
    // The sky's light on the ground beside its picture's brightness. 1: the ground is lit by the sky that is
    // drawn, no more (it was 1.6 while the frame had no exposure of its own, to hold the shade up by hand). With
    // `sunGain` this sets how much stronger sunlit ground is than shaded ground: measured outdoors under a clear
    // sky the whole light on level ground is about 5 times the sky's alone with the sun at 30 degrees and 6 to 8
    // near noon (approximate figures from memory: direct sun about 100 klx square-on, the clear sky's own 10 to
    // 20 klx). What these two give here, as luminance (the display sum to the 2.2 power): 5.1 at the meadow's
    // 30 degrees, 5.6 at the field's 34, 2.4 under the 15 degree sun of the sengoku place (the light probe's figures).
    skyFill: 1.0,
    // A cloud's shaded base beside the sky's light on the ground (by eye: the slate-blue bases of the references).
    cloudBase: 0.6,
    // The most a sunlit cloud top is drawn (display; over 1 it is rolled off by the frame's curve and spreads a
    // little in the lens: a cumulus in the sun is the brightest thing in a landscape but the sun). By eye.
    cloudMost: 1.6,
    // Under a full overcast the lid's thick parts are this share darker and its thin parts as much lighter
    // than its mean (by eye: a stratus base is nearly even).
    lidGrain: 0.1,
    // Red, green and blue light (nm), for what depends on wavelength, and how haze dims by it: extinction goes as
    // wavelength ^ -fine. A weather says how fine its haze is (ENV_WEATHER `fine`): about 1.3 for the fine dry
    // haze of clear country air (the Angstrom exponent, approximate), 0 for droplets (mist, rain, snow dim every
    // colour alike, which is why fog is white and distant hills on a fine day are blue).
    wavelengths: [680, 550, 440],
    // The sun's light on the ground: its colour through the air (per channel, to the 1 / 2.2 power, as a
    // display value) times this. Set with `skyFill` against the sun-to-sky ratio above.
    sunGain: 1.25,
    // The ground's share of light thrown back up (grass and soil reflect about a fifth of what falls on them,
    // approximate): it lights the underside of things.
    bounce: 0.2,
    // The same over lying snow (new snow throws back eight or nine tenths, approximate): what lights a face in
    // shade on a snowfield. A place may say what it stands on (`ground.albedo` in its description).
    snowBounce: 0.85,
    // What the open air cannot dress (air.js envDressAll: a line, a sprite, a shader of its own that reads the renderer's
    // fog, a glow in the display's measure) is hazed by the renderer's own fog, which is exponential-squared where the haze here is exponential: the two
    // are made to agree at this distance (m), about the far side of a fighting floor. (The fighters and their kit had it
    // until 2026-12-04: on the Last Night's 16 m a man 15 m off showed a quarter of himself and a wall beside him 7 %.)
    fogMatch: 40,
    // Shade in the air. The light a stretch of air sends the eye is the sun's on that stretch, so air in the shade
    // of a cloud, a crown or a trunk sends less: land under cloud goes dark together with the air before it, and
    // mist is bright only where the sun gets down into it, in shafts, with what stands sunward cut out of them
    // (air.js envAirShare, which walks each sight line on the high tier; below it the frame has one share, that
    // of the air before the camera). `shadeBeam`: of the air's light across the sun's way, the share that is the
    // beam scattered once, which shade takes away; the rest has been scattered about first and fills the shade
    // (toward the sun the once-scattered share rises to all of what the aureole adds). In thin haze nearly all
    // the light is scattered once, in fog well under half: 0.7 is by eye against the second reference, whose
    // shaded mist is about a third as bright as its shafts. Approximate, not from a measurement.
    shadeBeam: 0.7,
    // Steps along a sight line: for a pixel of the land, the sky or a place's own material; for what is worked
    // once a corner or once a fleck (trees, what falls and drifts); for a blade of grass, where each blade takes
    // its one step at its own depth and the sward averages them (three steps a blade were half the walk's whole
    // cost, 3 ms of 6 at 1600 x 900 in mist on the bench machine, a blade having many corners and a field many blades).
    shadeSteps: [8, 4, 1],
    // Where the frame can be drawn through passes (post.js) the lines are not walked in the materials at all:
    // one pass at half the frame's size walks the line of every point of the picture from its depth, this
    // many steps, and the light the shade takes is taken off the picture. It is the same walk over the same
    // cover, but once a point of the picture and not once a corner of a tree or a blade, so a shaft stands
    // before a far wood as it does before the ground (worked once a corner, the air before the trees had no
    // shafts in it: a glow only); and it is a quarter of the points, so it has the steps to spare. 14: the
    // least at which a trunk's band of shade in the air is not broken into grain at 20 m, by eye.
    frameSteps: 14,
    // Fewer steps where the haze has taken little by then (the share of the light behind it that it has put its
    // own in place of): under `shadeFrom` one step. On a clear day that is all the land within a few hundred
    // metres; in mist everything past a few metres is walked in full. (At 1600 x 900 the full walk on every pixel
    // cost 5 to 6 ms a frame on the bench machine; set so no step is seen in the picture. A middle tier of half
    // the steps, from shadeFrom to 0.25, is gone: it drew its threshold's depth as a dark line on lit crowns.)
    shadeFrom: 0.04,
    // The share of a step's stretch of the line that its read of the shade is spread over (a round on the
    // ground, where the true mean is along the line only: the whole stretch would take away the shafts seen
    // end on, toward the sun, with the grain). By eye: the least at which the far land seen through the wood in
    // mist shows no grain; a shaft 10 m off is softened by about a third of a metre, which mist's own
    // scattering of the light about does to a real one.
    shadeSpread: 0.3,
    // Looking up out of mist: the layer above the eye is `height` thick (e-folding), so the sky shows through
    // exp(-extinction x height / sin(elevation)): blue overhead, white at the horizon.
    // (No number here: it is the same integral as the land's haze taken to infinity.)
  },

  // ---- the last steps: exposure, one filmic curve, a grade (post.js) -------------------------------------------
  tone: {
    // The frame's display sums are decoded to light (x ^ 2.2), multiplied by the exposure and bent by
    //   y = gain L^n / (L^n + sigma^n)
    // (Naka and Rushton's curve, an S on a logarithmic scale of light: how film and the retina both answer it),
    // with sigma and gain solved so that `grey` stays where it is and light `white` times a white card's reaches
    // the display's ceiling. n is the grade's `contrast`: at 1 it is Reinhard's curve; above 1 the darks go
    // down faster than the lights come up (a toe). Mid-grey is 0.18 of a white card's light (the photographic
    // convention), so colours near the middle keep their authored values and only the ends are bent.
    grey: 0.18,
    // The fill on a face's ambient light (photoface.js PHOTO_FACES.fill, 1.8) was set against places whose
    // ambient is a fraction of what a sky gives and whose frame has no exposure: under this sky, metered, 1.8
    // bleached a pale face under overcast (its middle at 0.78 of the display). This is the fill while an open-air
    // place is shown: by eye against close-ups under clear sky and overcast, between a pale face bleaching under
    // overcast (above) and a face turned from a clear sun going grey, a man's eye sockets a brown band (below).
    // 1 since the body's skin is lit as the face is (photoface.js PHOTO_FACES.fill, skinScatter): at 1.5 the face stood
    // 1.4 times as bright as the chest under it in the field.
    faceFill: 1,
    // The exposure is metered as a camera does it (post.js envMeter), off what the view holds: the land (a grey
    // card's worth of the light falling on level ground, sun x sin elevation + sky, as luminance) and, through
    // thick air, the haze's own light the way the camera looks, by the share of a sight line `view` m long that
    // the haze fills (60 by eye: about the depth of a view across a floor to the trees; on a clear day that
    // share is under 1 % and the land alone is metered). `meter`: how many times mid-grey that metered light is
    // placed at (1 would put a grey card in the sun at mid-grey, where a light meter puts it; grass and earth are
    // darker than a grey card and the references hold their pictures' middle near 0.3 to 0.4 of full scale,
    // which 1.7 reaches: by eye). `adapt`: how much of the difference between one light and another the
    // exposure takes up. At 1 every weather would come out as bright as every other; at 0 an overcast would be
    // as dark as its light is. 0.7 by eye: a grey day is still a grey day.
    meter: 1.7,
    adapt: 0.7,
    view: 60,
    // The meter averages what the frame holds, and about this share of a frame is the ground itself. Where the
    // ground is far from a grey card (lying snow, at ENV.air.snowBounce; a place's own `meter.albedo`) the
    // metered light moves that share of the way from the card's to the ground's, so a snowfield closes the
    // camera about a stop and sunlit snow sits under the curve's shoulder with its shadows told from it. (A
    // meter that took the snow whole would draw it grey, which is why a photographer opens up over snow: a half
    // leaves it white. By eye.) A place among walls says how much of the sky its ground sees (`meter.sky`).
    groundSeen: 0.5,
    // The haze's light is metered at no more than this many times the land's. Looking up the sun through mist
    // the air itself is some twenty times the land's light (measured in the Sengoku valley's mist: 0.9 against
    // 0.044), and an exposure set off it left a fighter nine metres off a murky shape, two stops under the same
    // fighter seen with the sun behind the camera. A camera's operator holds a backlit mist up and lets the air
    // round the sun burn out, as the wood-in-mist reference does. By eye on that view, between the fighters
    // going under (8 and over) and the whole frame going milky (3).
    hazeMost: 5,
    // The sky in the frame. `skyOver`: how many times the land's light the sky toward the view (the sky
    // table's horizon row) may be before the meter counts it. An ordinary day's sky is 3 to 6 times the
    // metered land (measured here: the meadow's broken cloud 3.3 to 5.6 off the sun, 8 at it) and the curve's
    // shoulder holds that with its structure; a 7 degree sun's is 11 at a right angle to the sun and 35 toward
    // it, which an exposure set by the land burnt to one yellow-white. `skyShare`: the share of a level frame
    // the sky fills, about a quarter to a third at the heights the camera works at (approximate): the excess
    // is metered by it, so toward an evening sun the camera closes one to two stops and the land goes to
    // silhouette under a sky that keeps its glow and cloud bars. Through thick air the haze's own term above
    // stands for the sky, and this one fades by the haze's share. A place shut in by walls or a wood says how
    // much of its level frame is sky (`meter.frame`).
    skyOver: 8,
    skyShare: 0.25,
    // The grade, where a weather does not say otherwise (ENV_WEATHER `grade`): `ev` stops over the metered
    // exposure, `contrast` the curve's n, `saturation` (1 as the curve leaves it), `white` the light (in white
    // cards) that just reaches the ceiling, `warmth` moved from blue to red (0.02: 2 % each way). All by eye
    // against the two reference frames' tone ranges (their darkest 5 % under 0.13 of full scale, their median
    // near 0.3 to 0.4, measured from the files), and so that a fighter in shade is never under about 0.15.
    // `split`: the lights warmed and the darks cooled by this share at the ends (post.js), 0 unless a weather says.
    grade: { ev: 0, contrast: 1.28, saturation: 1.06, white: 6, warmth: 0, split: 0 },
  },

  // ---- light past the lens: glare, shafts, the lens's own falloff (post.js) -----------------------------------
  post: {
    // Bloom: light over `bloomFrom` white cards (after exposure) spreads as a lens and the eye spread it, over
    // `bloomLevels` halvings of the picture, each added back at `bloomSpread` of the one above; `bloom` of the
    // sum is added to the frame. Only the sun, its glare, sunlit cloud edges, wet ground toward the sun and
    // steel pass the threshold: a sunlit white wall is about 1 and does not. By eye.
    bloomFrom: 1.15,
    // (No light counts for more than `bloomMost` cards: a glint a pixel wide would otherwise flare and flicker.)
    bloomMost: 24,
    bloomLevels: 5,
    bloomSpread: 0.85,
    bloom: 0.11,
    // Sun shafts: the picture's bright parts over `shaftFrom` white cards are drawn out along the lines from
    // the sun's place on (or beyond) the screen, over `shaftReach` of the way to it in `shaftSteps` samples,
    // fading by exp(-distance x shaftFade) (distance in picture heights). They are light scattered toward the eye
    // by lit air, so their strength is the share of light the haze scatters over `shaftPath` m,
    // 1 - exp(-extinction x path), times the weather's share of sun: 0.6 in the mist, under 0.01 on a clear day.
    // They are drawn on every tier that has the passes, the one that walks the air's shade sight line by sight
    // line too: the walk reads the crowns' cover from a map of the ground and gives the shade its place in depth,
    // but its shafts are soft and were lost in the mist's own light, and what is seen looking up a low sun
    // through a wood is these, fanned from the sun's place between the trunks. So that they do not lie as streaks
    // across what stands in front, each point takes them by the air before it (`shaftAir`).
    // The path is by eye (about the depth of a view through the trees); the rest follows from the air.
    shaftFrom: 0.55,
    shaftReach: 0.85,
    shaftSteps: 28,
    shaftFade: 1.5,
    shaftPath: 60,
    shafts: 1.3,
    // The air a thing must stand behind for 63 % of the shafts to lie before it (m): they are light in the air
    // on the way to it, so a trunk at arm's length is dark against them and a wood 30 m off is veiled. By eye.
    shaftAir: 10,
    // The same measure for what throws them: a bright thing nearer than about this (m) is the thing itself, not
    // lit air behind it (the sun's glint on wet mud at the feet drew a fan of streaks down the picture). By eye.
    shaftSource: 22,
    // The shafts fade as the sun leaves the picture and are gone with it this many half-pictures from the middle.
    shaftOff: 2.6,
    // A simple lens lights the film's corners less than its middle, by cos^4 of the angle off its axis (the
    // cos-fourth law); real lenses correct most of it. This share of that falloff is drawn, by the camera's
    // own field of view, so a wide view darkens more at the corners than a close-up. By eye.
    vignette: 0.3,
  },

  // Sunlight through an opening into a dark space (particles.js envBuildBeams): a gate's mouth seen from inside
  // the passage, a gap between eaves, a smoke hole. The air the sun reaches through the opening is lit and the
  // air beside it is not; what is seen is the lit air's own scattering, so the beam is as bright as the air is
  // thick: next to nothing on a clear day, plain in mist, in falling snow, and in the dust of a trodden passage.
  beams: {
    // A beam too thick to see through, seen from the side, as a share of the sun's light on a white card: the
    // haze throws most of its light forward (air.hazeForward), little sideways. By eye.
    side: 0.4,
    // Looking up a beam toward the sun it is brighter by the haze's forward lobe, by no more than this many
    // times (the lobe's own peak is a glare the bloom already draws).
    most: 5,
    // Dust hanging in still, sheltered, trodden air, as extinction per metre, for an opening that does not give
    // its own: 0.012 is a visibility of about 330 m. By eye.
    dust: 0.012,
    // No beam is drawn longer than this (m): past it the opening's light is a patch on the ground, not a shaft.
    reach: 40,
    // A beam is not drawn where the haze between it and the eye leaves less than this share of its light (times
    // the opening's own gain): a hundredth is under one step of the display in the brightest beam. In clear air
    // every beam is drawn; in a night's smoke with 16 m of sight only those within some 25 m, which is what lets a
    // town have a beam at every gap of its walls for the cost of the few near the camera.
    least: 0.01,
  },

  // ---- shadows ---------------------------------------------------------------------------------------------------
  shadow: {
    // The sun is a disc, not a point: 1.39 million km across at 149.6 million km, 0.0093 rad. A shadow's edge is
    // that wide per metre between what casts it and what it falls on: sharp at a foot, 3 cm soft from a head on
    // level ground under a 30 degree sun. `soften` times that is drawn (2 by eye: the shadow map's own texels,
    // 9 mm, would otherwise show at the sharp end), never narrower than `least` nor wider than `most` texels
    // (the filter is 17 taps: wider than that and they show as steps).
    sunWidth: 0.0093,
    soften: 2,
    least: 0.9,
    most: 4.5,
    // How far (texels) the map is searched for what stands between a point and the sun.
    search: 5,
    // The figures in it (looks/kit.js FIGURE_SHADE): `mirror`, what is left of the picture a metal mirrors when it
    // stands in full shade (a plate under an awning still mirrors the open sky above the rim, and below it the
    // shaded sand and the men round it in place of sunlit ones: about half, by eye; unmeasured); `off`, how far
    // (the map's texels) a point is moved off its surface before it is looked up, so a body does not shade itself
    // in stripes; `every`, frames between looks through the scene for bodies made since.
    figure: { mirror: 0.5, off: 1.5, every: 30 },
    // The finer map round the fight (a place's `shadowNear`): how many of its texels of depth a point is taken
    // toward the sun before it is looked up. By eye, the least that leaves no stripes on a cloak or a banner
    // (the things drawn into a shadow map from both sides).
    // Every open-air place has it unless it says otherwise (`shadowNear: null`, or its own { half, size }): `half`
    // m each way round the fight, `size` texels a side on every tier; not under a weather that leaves less than
    // `nearSun` of the sun (a lid, rain, snow: there is no shadow's edge to draw, and the second map's cost is
    // saved). 1024: a texel of 16 mm, where the wide map's is 3 to 7 cm. At 2048 (8 mm) the edge at a foot is a
    // little crisper in a close-up and nothing more, and the map four times the memory; neither size could be told
    // from the other in frame time on the bench machine (the cost is the second pass's draws, not its texels: about
    // 0.2 to 0.4 ms a frame in a duel, 0.1 ms in a battle of seventy at 3200 by 1800).
    near: { half: 8, size: 1024 },
    nearSun: 0.2,
    // Where a point goes over from the finer map to the wide one (shares of the finer box's half side, terrain.js
    // envInstallFinerShadow): the finer alone inside the first, the two mixed out to the second, the wide alone past
    // it. A tenth of the box to mix over hides the seam where the two maps' texels differ. What casts only inside the
    // first, less the wide map's reach (`wideReach`), is left out of the wide map (index.js envFinerSkip): no point
    // that reads the wide map can see it there.
    finerBlend: [0.86, 0.98],
    // How far (the wide map's texels) a look-up into the wide map reaches off the point it is for: the widest edge
    // (`most`), the search for what stands between (`search`), a figure's step off its surface (`figure.off`) and
    // one for the texel's own width. Kept generous: it only decides what is left out of a map no one reads there.
    wideReach: 12,
    // How far (m) a man's pieces may stand from his first particle, for passing over at once the men too far from the
    // finer map to have any piece left out of the wide one: a body's reach, lying or with arms out (a long weapon's
    // end past it is only kept in the wide map, as everything was before).
    skipReach: 3,
    // A skinned body's bound is not kept true by three (it is the bind pose's): it is judged instead by its man's
    // particles, the sphere round them grown by this (m) for what hangs off the frame they make (a skirt's hem, a
    // coat's tail, hair, a helmet's crest: 35 cm covers the longest of them standing or swung out at a run). A crowd
    // man fighting in the middle of the finer box was drawn into both maps, a draw call in each.
    skinReach: 0.35,
    finerBias: 1.5,
    // How many looks its filter takes at an edge (terrain.js): twelve on a turned spiral leave a grain finer than
    // the sand's own; at eight the grain showed on a pale floor. By eye.
    finerLooks: 12,
    // Tree shade: under a crown the near map's shade is broken into flecks of sun the size of the gaps between
    // leaves' masses (`dapple` m), moving as the crown sways (the gust where it stands, `dappleSway` m per m/s).
    // The flecks are sharp where the shade is thin and close up as it deepens. By eye.
    dapple: 0.55,
    dappleSway: 0.06,
    // A crown is leaf in masses, a bough's worth each, with sky between them: `boughs` m the size of a mass
    // and of the gap beside it (a bough of a tree 10 to 20 m tall carries leaf 2 to 3 m across: approximate, by
    // eye off the crowns drawn here), `boughShare` how much of the pattern of sun and shade under a crown is the
    // boughs' and how much the leaves' own (`dapple`). The leaves' flecks are lost a few metres below the
    // crown, the sun being half a degree wide (a fleck half a metre across is all penumbra 60 m down its ray);
    // the boughs' gaps are not, so they are what the air shows: the shafts in mist are the gaps between
    // boughs, and each comes down on a patch of sunlit ground (air.js envSunwardOver, terrain.js envCover).
    boughs: 2.4,
    boughShare: 0.5,
    // A trunk's shade in the air ends at the trunk: the near map keeps, with each band on the ground, how high the
    // line to the sun has climbed where it meets the trunk (8 bits over `reachMost` m: 0.13 m a step, and above
    // any bare trunk here), and the air over the band is shaded below that height only (`reachSoft` m to fade
    // over, about a trunk's width). Without it a band also darkened the air sunward of its trunk, up to the crowns:
    // dark bars across the mist that nothing cast.
    reachMost: 32,
    reachSoft: 0.6,
    // A crown's shadow on the near map is three rounds up its height, each taking `crown` of the sun at its
    // middle: a tree in leaf lets a tenth or less of the direct sun through its whole depth (approximate; canopy
    // gap fractions of 5 to 15 per cent are the usual figures quoted), which three rounds of 0.55 one behind
    // another leave (0.45^3 = 0.09). `slantMost`: a shadow is drawn no longer than this many times the height
    // of what casts it (a sun under 7 degrees), so a setting sun does not shade the whole map from one tree.
    crown: 0.55,
    slantMost: 8,
    // What stands over the ground (crowns, trunks, walls) is kept `coverFine` times finer than the near map
    // itself: 0.375 m a texel, so the shadow of a trunk half a metre through is a band and not a smear.
    coverFine: 2,
    // The sky's light under a crown, beside open ground (a broadleaf canopy passes a few per cent of the light
    // over it; a single tree's shade still sees the sky to its sides: 0.45 by eye), and at the foot of a wall
    // or a stack, which hides half the sky from the ground beside it (a plane's form factor: exactly one half at
    // the foot of a tall wall, fading over about the wall's reach; `wallReach` m by eye).
    underCrown: 0.45,
    atWall: 0.5,
    wallReach: 1.4,
    // What a body hides of the sky from the ground it stands on: each foot and the hips as a sphere of this
    // radius (m), hiding (r / d)^2 cos(angle from straight up) of the sky's light from a point d away (the form
    // factor of a small sphere, exact while it is clear of the horizon). `contact` times that: the legs and the
    // trunk between the spheres hide as much again (by eye).
    bodies: [0.11, 0.22, 0.2, 0.11],
    contact: 1.6,
    // `bodies`' third and fourth: the chest (at the neck's joint) and the head, which hide the sky from the
    // ground only when a man is down on it (standing, they are a metre and a half up and count for nothing).
    // How many spheres the shaders take: five a fighter, the four fighters nearest the camera.
    bodyCount: 20,
    // How far from the farthest of them the shaders still count them (m): 2.5 m from the hips' sphere a metre up
    // hides 0.22^2 x 1 / 2.5^3 x contact = half a hundredth of the sky, under what an eye sees; the rest of the
    // field skips the count, which at a million blades was a third of the frame.
    bodyReach: 2.5,
    // Grass under a foot: blades within `tread` m of one are pressed over, away from it.
    tread: 0.3,
  },

  // ---- the sky's picture: a table every part of the system reads ---------------------------------------------
  sky: {
    // The sky's colour by direction, baked from the model above whenever the sun or the weather changes:
    // `across` steps of angle from the sun round the horizon (0..pi, the sky is mirror-symmetric about the sun),
    // `up` steps of elevation, crowded toward the horizon (row = sqrt(sin elevation)) where the colour changes fastest.
    // The dome draws it, the haze takes its horizon row, the light probe is its sum: they cannot disagree.
    across: 64,
    up: 32,
    // The brightest the table holds (a display value; its 8 bits are spread over 0..most). Toward a low sun
    // the sky is brighter than anything on the ground, and a table that stopped at 1 was one flat white there:
    // with the range kept, the last pass's curve rolls it off and the brightening toward the sun is drawn.
    most: 2,
    // The sun's disc: 0.27 degrees in radius (its real size), drawn `discGain` times the sky's ceiling so the
    // shoulder curve holds it as a glare; and a tight glow round it `glowGain` at 1 degree, falling off as a
    // power of the angle (lens and eye flare, by eye).
    discRadius: 0.0047,
    discGain: 6,
    glowGain: 0.35,
    // A full overcast overhead, before the weather's `gloom` and the lid's own grey (air.js; a display value,
    // 1 the ceiling): the lid is the brightest thing in the picture, as it is to a camera set for the ground
    // under it (by eye; at 0.82 the lid was darker than the grass it lights).
    overcast: 1.15,
  },

  // ---- night: a place's `night` (air.js envNightOf), laid over these ---------------------------------------------
  // The moon is worked as the sun is (its light is the sun's off grey rock, near enough the same colour) and then
  // the frame is put down to night as the eye and film see one: `light`, the moon's light on the land, cooled
  // (by eye: the eye's rods take a moonlit night as blue, and film paints it so); `fill`, the sky's light in the
  // shade, kept near what the moon's sky gives (it is the same blue sky, a million times dimmer, and the
  // meter opens for both alike) but bluer; `sky`, the sky as looked at, put down far below the land it lights so
  // it reads deep blue going to black overhead, as a camera exposed for moonlit snow draws it (by eye: at a
  // tenth the sky still read as dusk); `clouds`, the cloud sheet under the moon, grey on the dark. The moon:
  // `phase` 0 new, 0.5 full; `size` its radius as drawn (rad; three times its real 0.26 degrees, as the eye makes a
  // low moon large and the frame is small); `bright` its face, times the sky's ceiling. `stars`: their brightness.
  night: {
    light: [0.62, 0.8, 1.15],
    fill: [0.7, 0.85, 1.25],
    sky: [0.07, 0.1, 0.22],
    clouds: 0.3,
    moon: { phase: 0.5, size: 0.013, bright: 8 },
    stars: 1,
  },

  // ---- clouds: one sheet of noise, drifting with the wind ------------------------------------------------------
  clouds: {
    // The sheet's height (m) and the size of its largest masses (m). Fair-weather cumulus base is 600-2000 m and a
    // cumulus or a roll of stratocumulus is one to two kilometres across (both approximate). At 2600 m one shadow
    // covered everything a view takes in and the light never changed inside a round; at 1500 a view holds lit and
    // shaded land together and the patches are seen to cross it.
    height: 1500,
    scale: 1500,
    // How much of the sheet's shape is small lumps (of about a third of `scale`) and how much the broad masses:
    // 0.32 by eye for a field of cumulus, which is all lumps.
    ragged: 0.32,
    // The lumps stand in fields with clear lanes between (cloud streets, the back of a front): how much a second,
    // slower reading of the noise (features about 3 km across at `scale`) adds to or takes from the lumps. It is
    // also what keeps the sky from repeating: the noise picture alone comes round every 12 km and the sheet is
    // seen for 16 km each way. 0.3 by eye: at 0.5 a view was all cloud or none for minutes on end.
    fields: 0.3,
    // A deck of stratocumulus is another form of the same sheet: broad soft slabs. A weather's `deck` (0 a field
    // of cumulus, 1 a deck) takes `ragged` down to `deck` of itself (few small lumps), `baseAt` to `deckBase` of
    // itself (a slab is deep nearly to its edge, so slate from below almost all over) and makes the edge itself
    // `deckEdge` times wider (it trails off in a veil the sky's light comes through, where a cumulus has an
    // outline). By eye against the first reference, whose sky is soft graded slate with a bright break: with a
    // cumulus's narrow edge the deck read as a two-tone cut-out, and with the base dark only in the middle
    // (deckBase 1.7) as an even pale grey.
    deck: 0.35,
    deckBase: 0.9,
    deckEdge: 3,
    // A cumulus is as deep as it is broad or less (fair-weather ones a few hundred metres to a kilometre:
    // approximate). The sheet is drawn at `levels` heights from its base to `deep` m over it, each level's
    // clouds narrower by `taper` of the noise (a cloud's top is smaller than its base). By eye.
    deep: 700,
    levels: 3,
    // Up close (the sheet nearer than `nearFrom` m along the sight line, fully by half that): a finer reading of
    // the noise, `nearDetail[0]` times the sheet's scale (lumps of some 20 m at 1500 m), adding `nearDetail[1]` of
    // the lumps' own share to the cloud's depth and as much to its grain. By eye overhead with a long lens.
    nearFrom: 4000,
    nearDetail: [4.3, 0.3],
    taper: 0.09,
    // The wind aloft is stronger than at the ground and the clouds ride it: this many times the ground wind
    // (approximate: the power-law profile u ~ z^0.14 over grass gives about 2 at 1500 m from 2 m; 2.5 by eye,
    // so the drift is seen within a round).
    aloft: 2.5,
    // How far (in the sheet's own units) the density is read toward the sun to shade a cloud by its own depth.
    selfShadow: 0.035,
    // How far inside a cloud (in the sheet's noise, 0 its edge, about 0.35 the middle of a large one) its base is
    // wholly dark: seen from below a cumulus is a grey base with bright edges. 0.2 by eye against the references.
    baseAt: 0.2,
    // A cloud's shadow on the land: how much of the sun the thickest cloud takes. A cumulus a few hundred metres
    // deep passes next to none of the direct beam (its optical depth is in the tens: approximate, from memory of
    // the textbooks, not checked); what it does pass comes down as sky light, which the land keeps (uEnvSkyLight).
    // The few per cent left here are the thin veil such a cloud trails. At 0.75 the shaded land was three quarters
    // as bright as the lit and a broken sky read as an even one.
    shadow: 0.95,
    // Below this elevation (sine) the sheet fades into the haze: no cloud is seen edge-on at the horizon.
    horizonFade: 0.09,
  },

  // ---- the wind over the ground --------------------------------------------------------------------------------
  wind: {
    // Gusts are parcels of faster air carried along by the wind itself (Taylor's frozen-turbulence picture):
    // the pattern below is fixed and moves downwind at the wind's own speed, so a gust is seen to cross the
    // field at the pace the air does. Two sizes of parcel: `long` m (a gust front, seconds apart at 5 m/s)
    // and `short` m (the cat's paws inside it). By eye against the reference clips: fronts 60 m apart, paws 14 m.
    long: 60,
    short: 14,
    // A front is wider across the wind than along it: its pattern is stretched this much across.
    across: 2.2,
    // The local speed is the mean times 1 + `depth` x gustiness x (pattern - 0.5) x 2: at a place's gust of
    // 0.5 the air between fronts falls to half and a front doubles it, about the 1.4-1.8 gust factors near
    // the ground the flame code (wind.js) already works to.
    depth: 1.1,
    // A stem bends by the drag on it, which goes as the square of the air's speed: this is the speed (m/s) at
    // which tall grass lies half over (45 degrees). By eye: a fresh breeze (8 m/s) flattens a hay meadow in gusts.
    grassFlat: 9,
    // A crown's sway: the tip of a 10 m tree moves this far (m) per (m/s)^2 of wind; real trees sway a few cm
    // in a breeze and half a metre in a gale (approximate), which is 0.004 at 10 m/s.
    treeSway: 0.004,
    // Leaves flutter at these rates (Hz) with an amplitude (m) per m/s of local wind.
    flutter: [2.3, 3.7],
    flutterReach: 0.012,
  },

  // ---- the land ------------------------------------------------------------------------------------------------
  terrain: {
    // The land is one disc of `rings` x `sectors` quads out to `reach` m, the rings growing by a constant
    // ratio from `inner` m, so a quad is about as wide as it is deep everywhere and about 8 % of its distance:
    // 2.4 m at 30 m, 80 m at 1 km. (56 000 triangles.)
    rings: 110,
    sectors: 256,
    inner: 2,
    reach: 9000,
    // The fighting floor is flat at y = 0 (the physics stands on it) out to the place's `keepOut` and this
    // much further (m); only beyond that does the land begin to rise or fall, with no slope where it starts.
    flatMargin: 3,
    // The near land's height, shade and cover, baked to one texture the grass and the ground shader read:
    // `mapHalf` m each way from the centre, `mapSize` texels across (0.75 m a texel).
    mapHalf: 192,
    mapSize: 512,
    // Baked sun shadow of the land on itself: a ray toward the sun is walked `shadowSteps` steps of
    // growing length to `shadowReach` m; `shadowSoft` is the penumbra's width as a share of the distance walked.
    shadowSteps: 20,
    shadowReach: 2400,
    shadowSoft: 0.06,
    // Ground steeper than `rockFrom` (slope, rise over run) shows rock, wholly by `rockTo`.
    rockFrom: 0.55,
    rockTo: 0.95,
    // Wet ground: soil darkens to about this share of its dry colour (approximate: wet soil albedo is
    // roughly half of dry), and takes a sheen of the sky at grazing angles.
    wetDarken: 0.58,
    wetSheen: 0.25,
    // Water stands where the worn ground's hollows lie under this level (of a smooth noise, 0..1: under 0.4 is
    // about a third of the ground; by eye, against a trodden ring after rain: separate pools, not a sheet. With
    // every worn patch one pool and a sheen of 0.5 a rained-on floor was a single dark mirror).
    puddles: 0.4,
    // Loose dry ground (a place's `ground.loose`): wind ripples `ripple` m from crest to crest (sand ripples run 5
    // to 15 cm apart: approximate), and a print pressed into it, [how far its walls turn the light against snow's,
    // how much darker its bed]: a third of snow's depth (ground/painted.js draws an arena's sand at the same figures).
    ripple: 0.11,
    loosePrint: [1.0, 0.2],
    // What standing water mirrors: the sky only above what stands round the floor (trees.js envBuildSkyline:
    // `skyline` texels round the compass, tangents up to `skylineMost`, 63 degrees); below that line the wood,
    // at `mirrorWood` of the sky's light on its colour (a crown seen from below and the side is mostly its own
    // shade: by eye). The line is the one seen from the centre, used out to `mirrorNear` m and let go by
    // `mirrorFar`. (Without it a rained-on floor in a wood mirrored the bright horizon behind the trunks and
    // came out a white sheet.)
    skyline: 32,
    skylineMost: 2,
    mirrorWood: 0.5,
    mirrorNear: 25,
    mirrorFar: 70,
    // A wet built surface (stone, tile, planks: air.js envDress) is this share as rough as dry: the film of
    // water fills its grain and mirrors the sky. By eye.
    wetRough: 0.4,
    // Snow lying, as a display colour in full light: new snow throws back eight or nine tenths of what falls on it
    // (approximate), a little more of the blue. One figure for the land and for a place's own surfaces
    // (air.js envDress), so a drift against a wall and the ground it lies on agree.
    snowColour: [0.9, 0.92, 0.96],
    // How fast the ground takes and loses its wet where the rain comes and goes (seconds to cover 63 % of the
    // way): a shower darkens stone and earth in well under a minute; drying takes a good part of an hour in
    // life and is shortened here to a few minutes so that a fight sees the ground lighten (by eye). Under a gap
    // the ground dries no further than `dryTo` of the weather's wet.
    wetIn: 25,
    dryOut: 240,
    dryTo: 0.45,
    // What counts as standing on the ground (a post, a hut, a rack: no grass through it, no tree on it): a mesh
    // that reaches the ground, at least `standTall` m high and no more than `standWide` m half across (a wider
    // one is ground or a backdrop).
    standTall: 0.25,
    standWide: 8,
  },

  // ---- grass ----------------------------------------------------------------------------------------------------
  grass: {
    // Rings of blades that follow the camera, each a square tile `tile` m wide of `count` blades wrapped round
    // the eye, each blade `width` m at the root and `segments` quads up its length. Nearest: single blades (a
    // grass leaf is 5 to 20 mm wide; 18 holds a pixel at the floor's far side). Further: the same blade drawn
    // wider and fewer, a tuft standing for the many it hides, over ground coloured as the grass is.
    // `root`: the root's share of the tip's brightness. Near, a blade is seen down to its root in its
    // neighbours' shade; far off only the top of the sward is seen, the tips of the blades in front hiding the
    // roots of those behind, so a tuft that stands for many is shaded less (by eye, until the rings stopped
    // showing as bands of different green from above).
    layers: [
      { tile: 16, count: 110000, width: 0.018, segments: 3, tall: 1, root: 0.3 },
      { tile: 46, count: 130000, width: 0.04, segments: 2, tall: 1, root: 0.5 },
      { tile: 150, count: 90000, width: 0.15, segments: 1, tall: 1.08, root: 0.75 },
      { tile: 460, count: 50000, width: 0.55, segments: 1, tall: 1.2, root: 0.9 },
    ],
    // The shade on the air before a blade is read at a point of its sight line that is the blade's own out to
    // the first of these (m), and the line's middle for every blade past the second (grass.js): the second and
    // third rings' tufts are few and wide, and each with its own point showed as a fleck against lit mist.
    shadeOwn: [10, 30],
    // The order blades are drawn in (grass.js envGrassCells): [cells, runs]. 16 x 16 cells to a tile hold 400 to
    // 500 of the nearest ring's blades each, so the vertex stage meets a cell out of view whole; 20 runs, each an
    // even sprinkle over the tile, so the tiers' shares (ENV.quality `grass`: 1, 0.5, 0.2) are whole runs.
    cells: [16, 20],
    // A blade's lean at rest (rad, random way) and how much each differs in height (share).
    lean: 0.32,
    vary: 0.45,
    // A blade seen against the sun glows by `through` (light through the leaf: by eye against the backlit
    // grass of the references).
    through: 0.55,
    // Under standing grass the ground is in the blades' shade: this share of the open ground's light at the
    // place's full height (by eye; without it the blades have nothing darker to stand against). Only as far
    // as the eye sees down between the blades (the nearest ring's reach, gone by the second's): beyond, the
    // ground stands for the top of the sward and is lit as it.
    underShade: 0.5,
    // A bent blade turns its glossy face to the sky: this much of the sky's light is added at full bend.
    // It is what makes a gust visible from far off (the pale wave crossing a hayfield).
    sheen: 0.38,
    // No sward is even: this `share` of the ground carries rank tussocks about `size` m across (ungrazed
    // patches, wetter hollows), `taller` by this share of the place's grass and `darker` (greener, less gone
    // to straw). By eye against the first reference's mixed long grass.
    rank: { size: 3.4, share: 0.3, taller: 0.55, darker: 0.14 },
    // How the land is used (terrain.js envBuildNearMap), the same rule over the whole place, the fought ground
    // included. A grazed or trodden sward is a mosaic: lawns kept short among patches left rank, each `mosaic` m
    // across (a place's `grass.grazed` is the lawns' share of the land, `grass.kept` their height). Where people
    // walk (a place's `ground.paths` and `ground.worn`) the sward is shorter still and the earth shows: a path's
    // or a yard's edge is ragged by `ragged` of its width, never a line.
    mosaic: 11,
    ragged: 0.8,
  },

  // ---- trees ----------------------------------------------------------------------------------------------------
  trees: {
    // What grows no higher than this (m) is trodden through and stands on the fought ground as anywhere; a taller
    // plant, a bush or a tree would stand in the fight with no solid in the physics, and is kept off the level ground.
    underfoot: 0.4,
    // A crown is a cloud of leaf cards; how many by distance band (m from the centre): full near, fewer and
    // larger far off, the far woods a handful each.
    // `limbs`: the limbs under the crown are drawn too (near, where they are seen between the leaves).
    // (The full count only out to 70 m: past that a card is under ten pixels of a 900-line picture and a third
    // as many, larger, draw the same crown, which is what lets a wood stand as close as a wood does.)
    // `wood`: [sides, rings] of each trunk's and limb's tube. A trunk 0.4 m through is 30 pixels wide at 15 m
    // and 6 at 70 m (900 lines, 50 degree lens): six sides near and four past that leave its outline round to a
    // pixel, and its shading is by the smooth normal either way. At eight and five sides with four rings each
    // the valley's wood (17 boughs to a pine) was 612 thousand triangles, a quarter of the place's frame.
    // A battle's wood edge (trees.js envPlantWoodEdges): `rows` of trees behind its line, the first `first` m back,
    // `depth` m between rows, one about every `every` m along, `scatter` m off their places; the undergrowth on the
    // line one every `under` m; of the place's kinds planted nearer than `near` m. (A wood's edge stands closer than
    // its inside: the light gets in, and saplings and brambles fill it.)
    woodEdge: { rows: 3, first: 0.8, depth: 2.4, every: 3.2, scatter: 1.0, under: 1.1, near: 40 },
    bands: [
      { to: 70, cards: 340, trunk: true, limbs: true, wood: [6, 3] },
      { to: 140, cards: 120, trunk: true, limbs: true, wood: [4, 2] },
      { to: 520, cards: 44, trunk: true, limbs: false, wood: [4, 2] },
      { to: 2600, cards: 6, trunk: false, limbs: false },
    ],
    // The leaf-card picture: `atlas` x `atlas` tiles of `tile` px (two sprays of broad leaves, two of needles, two
    // plants of the ground: a rosette of broad blades and a fan of fronds, two twigs seen leaf by leaf, one spare),
    // and how many leaves a spray holds: a card on a 13 m tree is 1.7 m across, so a leaf drawn 7 % of it is 12 cm.
    atlas: 3,
    tile: 512,
    leaves: 130,
    // Up close a crown's outside is twigs whose leaves are seen one by one: this share of the outer cards of the
    // nearest band's broadleaves carry the twig pictures (a dozen leaves each, three times the size of a spray's:
    // a card 1.7 m across then shows 0.3 m of leaf, large for an oak's 0.1 m; by eye, and what a stylised crown
    // bears). Further off the picture is shrunk past telling them apart, so only the nearest band has them.
    twigs: 0.3,
    // The share of a spray's opacity below which a pixel of a card is open air, one for each band above: half
    // near, where a card is seen leaf by leaf; lower far off, where the picture is shrunk to a blur of leaf and
    // gap and a crown must still close (by eye: at a half the hill woods fell to tatters).
    cut: [0.5, 0.42, 0.3, 0.2],
    // A conifer's boughs (trees.js envCrownPoint): its sprays fan `fan` of the bough's length to either side at its
    // tip (narrower than the gap to the next bough, so sky shows between tiers), each turned up to `vary` rad from
    // the bough's own way, the sprays under the bough darker by `under`, and the near bands' cards `near` of the
    // kind's size (smaller sprays, more of an edge). By eye against the second reference's airy wood: at 0.7, 0,
    // 0 and 1 the cedars read as stacks of rounded blocks lit flat. (Sprays start at 0.05 of the bough, so a cedar
    // seen from under it has no empty ring round its trunk.)
    bough: { fan: 0.45, vary: 0.9, under: 0.45, near: 0.75 },
    // Shading inside a crown: the inside and the underside are darker (leaves shade leaves) by up to this share.
    inner: 0.55,
    // Light through the leaves when the sun is behind the crown.
    through: 0.6,
  },

  // ---- rocks ----------------------------------------------------------------------------------------------------
  // Boulders and outcrop: a few lumps of the country's rock standing out of the grass, the dark near things a
  // wide view sits behind. Each is one of `forms`, made once: a ball pushed about by three slow waves (`lump` of
  // its radius each) and then cut flat by `cuts` planes `keep` (and up to a quarter more) of the radius out from
  // its middle, which is what gives rock its faces and edges; `scale` its width, height and depth beside its
  // size. A block, a weathered round, a slab lying flat and a shard on end. By eye throughout.
  rocks: {
    forms: [
      { cuts: 7, keep: 0.62, lump: 0.1, scale: [1, 0.72, 0.82] },
      { cuts: 3, keep: 0.8, lump: 0.14, scale: [1, 0.62, 0.9] },
      { cuts: 6, keep: 0.58, lump: 0.08, scale: [1.5, 0.3, 1.15] },
      { cuts: 6, keep: 0.56, lump: 0.1, scale: [0.7, 1.05, 0.56] },
    ],
    // The ball each form is pushed from: an icosahedron subdivided `detail` times (2: 320 faces), enough for a boulder's
    // faces and edges at arm's length. A stone under `stone.below` m (half its width) is made from a coarser ball
    // (`stone.detail` 1: 80 faces) with the same waves and cuts: the field's hundreds of pebbles, 2 to 13 cm, were most of
    // a place's rock triangles (mobei's 98 000) at 1 800 to 3 000 a square metre, where a 10 cm stone is 15 pixels across
    // at 10 m on a screen 1080 rows high and its cut faces read the same from 80.
    detail: 2,
    stone: { below: 0.15, detail: 1 },
    // How much of its height is in the ground (a boulder sits in the soil, it does not rest on the grass).
    sink: 0.3,
    // Its colour, the lichen that blotches it and the moss on its top (display values). A grey gneiss or granite
    // throws back 0.1 to 0.3 of the light (approximate, from memory, not checked); 0x5e5a52 squares to 0.10.
    colour: 0x5e5a52,
    lichen: 0x9a9880,
    moss: 0x34481f,
    // At its foot the grass and the ground hide the sky from it: the sky's light there is this share.
    foot: 0.45,
    // A stone no bigger than this (m, half its width) is set in the turf and stepped over: it lies on the fought
    // ground as anywhere. A larger one would trip a man and has no solid in the physics: kept off the level ground.
    underfoot: 0.13,
  },

  // ---- what falls and drifts --------------------------------------------------------------------------------------
  particles: {
    // Each kind lives in a box round the camera and wraps at its faces, carried by the same wind travel as
    // the gusts. `fall` m/s is the terminal speed (approximate: 2 mm raindrops about 6.5, large ones 9;
    // snowflakes 1 to 1.5; a leaf 1 to 2), `ride` the share of the wind it takes up, `size` m,
    // `streak` s of exposure a falling drop is smeared over (1/40 s: a drop at 8 m/s draws 0.2 m long).
    // `gusts`: [the share of the kind in the air whatever the wind, then the wind where it is (m/s, or with
    // `ofMean` as a multiple of the mean wind) at which the rest begin to come and at which all of it is there]:
    // the rest ride the gust pattern, so a gust is seen arriving as a thicker curtain of it.
    rain: { box: [28, 16, 28], count: 9000, fall: 8, ride: 1, size: 0.012, streak: 0.028, wander: 0 },
    // Snow is smeared over a shorter exposure than rain (1/90 s, a camera stopped down for the snow's glare): at
    // its own fall it stays a flake, on a 10 m/s wind it draws a hand long, a flake still and not a dash. Six tenths of a snowfall comes in the gusts (by eye, against how a
    // squall is seen crossing open ground: the fall itself is no thicker there, but the wind brings its curtains
    // and what it has lifted with them).
    snow: { box: [26, 14, 26], count: 7000, fall: 1.2, ride: 1, size: 0.024, streak: 0.011, wander: 0.35, gusts: [0.4, 0.85, 1.45], ofMean: true },
    // Snow lifted off where it lies: loose dry snow begins to drift along the ground at about 5 m/s and blows
    // in sheets by 9 or 10 (approximate, from memory of the figures for dry new snow; wet or crusted snow needs
    // much more). Drawn wherever a weather leaves snow lying (particles.js envParticlesSet).
    spindrift: { box: [44, 3.2, 44], count: 1100, fall: 0.25, ride: 1, size: 0.6, streak: 0, wander: 0.4, gusts: [0, 5, 9.5] },
    // Ash coming down out of smoke: flakes of burnt thatch and paper, a few mm to a cm across, light enough to sink at
    // a hand's width a second and wander on every stir of the air (approximate; by eye). Few of them: they are seen
    // one at a time close to the eye, which is what makes the air read as thick.
    ash: { box: [18, 7, 18], count: 700, fall: 0.3, ride: 1, size: 0.016, streak: 0, wander: 0.8 },
    leaves: { box: [40, 12, 40], count: 260, fall: 0.9, ride: 0.9, size: 0.07, streak: 0, wander: 0.9 },
    petals: { box: [34, 9, 34], count: 420, fall: 0.5, ride: 0.95, size: 0.028, streak: 0, wander: 0.7 },
    motes: { box: [22, 7, 22], count: 900, fall: 0.02, ride: 1, size: 0.008, streak: 0, wander: 0.25 },
    dust: { box: [50, 9, 50], count: 1400, fall: 0.05, ride: 1, size: 0.5, streak: 0, wander: 0.5 },
    // What lies on the ground until the wind lifts it (dead leaves, chaff, torn grass). `lift`: the wind where
    // it lies (m/s) at which the lightest piece stirs and at which it is flying, how high it is carried (m) and
    // how far downwind (m). Beaufort's own marks: at force 3 (3.4-5.4 m/s) leaves are in constant motion, at
    // force 4 (5.5-7.9) dust and loose paper are raised (approximate, from memory of the scale). `ride` is here
    // the share of the wind's pace at which the litter creeps along the ground between gusts. Heights by eye.
    litter: { box: [36, 3, 36], count: 700, fall: 0, ride: 0.06, size: 0.06, streak: 0, wander: 0.5, lift: [4.2, 7.5, 1.7, 3.2] },
  },

  // ---- what metal mirrors -------------------------------------------------------------------------------------------
  // The map plate, mail, lacquer and helmets mirror in an open-air place (index.js envSteelSky): `size` [width,
  // height] of the picture before it is prefiltered (the sky table it is read from has 64 x 32 cells, two texels a cell; finer
  // holds nothing more), and `cloudLit` the share of a cloud's lit flank in its mean as seen from below (the rest
  // its shaded base): from below most of a cloud is base. By eye, approximate.
  // `again`: how far the cloud's share of the sun on the fight may move before the map is made again (its
  // ground lies in that cloud's shade; a tenth, by eye: a change the plate shows, made no more than as often as
  // a cloud's edge crosses the fight).
  steel: { size: [128, 64], cloudLit: 0.3, again: 0.1 },
  // What metal mirrors once the place stands (index.js envSteelShot): the place itself, pictured on the six faces of
  // a cube from where the fight is, so plate turned up shows the sky, turned level the stands, the wood or the wall
  // as the sun leaves them, and turned down the ground in its own colour. `side`: a face's side in texels at each
  // tier (a plate's reflection is spread over tens of degrees: more would not show); `eye`: m over the ground the
  // picture is taken from, a breastplate's height; `first`: the frames after a place is lit at which it is taken
  // (the sun's shadow map is drawn by the first, late pieces of a place by the second); `moved`: m the fight must
  // have gone from where the last was taken for another, and `rest`: the seconds between two at the least.
  mirror: { side: { high: 128, medium: 96, low: 64 }, eye: 1.3, first: [3, 90], moved: 10, rest: 1.5 },

  // ---- what a weak device drops ---------------------------------------------------------------------------------------
  // The share of each thing drawn at each quality tier (levelmode/quality.js names them; adaptres.js steps
  // down when frames run long). Blades and cards are shuffled when built, so drawing a share leaves an even
  // sprinkle; grass blades widen by 1 / sqrt(share) so the ground stays covered.
  // `post`: the camera's last passes (post.js): 2 glare and shafts, 1 glare alone, 0 none: the frame is drawn
  // straight to the screen and each material bends its own light by the same curve at the weather's exposure,
  // with the default grade (no glare, no shafts, no vignette, and edges smoothed by the screen's own samples).
  quality: {
    high: { grass: 1, far: 1, cards: 1, particles: 1, cloudShadow: true, post: 2, airShade: true },
    // (The middle tier, where a phone starts, has the sun's shafts too: they are drawn at a quarter of the picture's
    // size from the bloom's own half-size copy, a tenth of a millisecond at 3200 by 1800 on the machine this was
    // measured on, and a wood's morning or an arena's dust without them is a different picture. It has most of what
    // drifts and falls as well: a mote or a flake is a few pixels, and a thinned snowfall reads as a lighter one.
    // What it still leaves to the top tier is the walk of the air's shade along every sight line, which is the dear part.)
    medium: { grass: 0.5, far: 0.7, cards: 0.6, particles: 0.85, cloudShadow: true, post: 2 },
    // `shadowNear`: the side of the finer shadow map round the fight (ENV.shadow.near, 1024) as a share of the place's
    // own. Half on the low tier: a texel of 3 cm over the same 16 m, a quarter of the texels drawn and kept each frame; on
    // a phone's picture (some 585 rows) a man's shadow seen from a battle's camera is a few rows long, and from close
    // the edge's own softening (ENV.shadow.soften, never under 0.9 texel) hides the texel.
    low: { grass: 0.2, far: 0.4, cards: 0.3, particles: 0.35, cloudShadow: false, post: 0, shadowNear: 0.5 },
  },

  // ---- choosing the tier ---------------------------------------------------------------------------------------------
  // index.js envAdapt, each frame. The thresholds are adaptres.js's own (a frame over `slowMs` is a missed 60 Hz
  // frame, under `fastMs` one made with room), but it waits longer than adaptres's 0.8 s before stepping down, so
  // a dense screen first gives up pixels (which costs nothing to look at) and only then grass.
  adapt: {
    tiers: ['high', 'medium', 'low'],
    slowMs: 21,
    fastMs: 17.6,
    // The weight of each new frame in the running interval, and the interval (ms) past which a frame is a stall.
    smoothing: 0.08,
    stallMs: 250,
    // s of long frames before a step down; s of short ones before a step up (doubled after a step up that failed).
    slowSeconds: 1.5,
    fastSeconds: 12,
    // The tier a touch device (coarse pointer: a phone, a tablet) starts at.
    touchStart: 'medium',
  },
};

// ---- kinds of tree ---------------------------------------------------------------------------------------------------
// `height` m (least, most), `crown` the crown's half-width and half-height as shares of the tree's height and where
// its middle stands, `shape` how the crown is built (trees.js envCrownMasses: 'round' masses of foliage on spreading
// limbs, 'boughs' a spire of flat boughs), `limbs` how many masses or boughs, `fork` how far below the crown's middle
// (in crown half-heights) the trunk divides, `card` a leaf card's size as a share of the height, `leaf` and `bark`
// colours (display), `trunk` the trunk's radius at the foot as a share of the height, `picture` which leaf-card drawing.
export const ENV_TREES = {
  // An English oak or ash in a hedgerow: 12-20 m, as broad as it is tall, the trunk dividing a third of the way up
  // (a field oak 15 m high is about 0.8 m through at the foot: approximate).
  broadleaf: { height: [9, 17], crown: { wide: 0.44, tall: 0.36, at: 0.62 }, shape: 'round', limbs: 7, fork: 0.85, card: 0.125, leaf: [0x3a5a26, 0x4f7030, 0x2a4520], bark: 0x4b3d2c, trunk: 0.027, picture: 'leaf' },
  // Japanese cedar and red pine on a valley side: 15-25 m, a narrow dark spire of boughs, bare at the foot.
  // `vary`: no two of a stand have one crown (trees.js envTreeCrown). A cedar's crown is a narrow spire, from three
  // fifths to nearly all of its height (`tall` times 0.85 to 1.15 of the kind's), a fifth to a quarter as wide as
  // the tree is tall (`wide` 0.8 to 1.05); a red pine among them (`other`, 0.3 of the trees) has shed its lower
  // boughs with age and carries a broad, flat-topped crown high on a bare stem (`otherTall`, `otherWide`), its
  // boughs nearly as long at the top as low down (`taper`: the power the bough's reach falls off with up the
  // spire, the kind's own 0.8; [cedar least, most, red pine least, most]). The stand's crowns are as wide and as
  // long on the whole as the kind's: the wood is as closed as before, only no two trees are alike. Proportions by
  // eye against photographs of Japanese cedar and red pine stands remembered, not measured: approximate.
  pine: { height: [12, 22], crown: { wide: 0.21, tall: 0.37, at: 0.61 }, shape: 'boughs', limbs: 17, fork: 0, card: 0.085, leaf: [0x25402c, 0x335034, 0x1b3022], bark: 0x4a3626, trunk: 0.018, picture: 'needle',
    vary: { tall: [0.9, 1.2], wide: [0.8, 1.05], other: 0.3, otherTall: [0.65, 0.85], otherWide: [1.1, 1.35], taper: [0.65, 1.05, 0.25, 0.45] } },
  // What grows at a wood's edge and along a fence where nothing grazes it: hawthorn, bramble, hazel, a few
  // metres high and as broad, leafy to the ground.
  shrub: { height: [1.3, 3.4], crown: { wide: 0.6, tall: 0.46, at: 0.5 }, shape: 'round', limbs: 4, fork: 1.0, card: 0.3, leaf: [0x41602a, 0x56702e, 0x2e4a22], bark: 0x40352a, trunk: 0.02, picture: 'leaf' },
  // The big-leaved plants of a damp bank and a wood's floor, a metre or so high and as wide, a handful of leaves each
  // (`cards`: how many leaf cards one plant has in the nearest band, where a tree has the band's own count). Dock and
  // burdock in an English meadow, butterbur (fuki) under Japanese cedar: blades 0.3-0.6 m long (approximate).
  dock: { height: [0.6, 1.2], crown: { wide: 0.5, tall: 0.42, at: 0.48 }, shape: 'tuft', limbs: 1, fork: 1.0, card: 0.95, cards: 7, leaf: [0x33501f, 0x44642a, 0x26401c], bark: 0x3a4a26, trunk: 0.012, picture: 'blade' },
  // The weeds of a grazed or trodden sward, a rosette of broad leaves flat to the ground that beasts leave and
  // feet do not kill (plantain, dandelion, young dock and thistle: a hand to a forearm across, approximate). Low
  // enough to be trodden through (ENV.trees.underfoot), so it grows on the fought ground as anywhere.
  rosette: { height: [0.14, 0.34], crown: { wide: 0.8, tall: 0.4, at: 0.42 }, shape: 'tuft', limbs: 1, fork: 1.0, card: 1.1, cards: 6, leaf: [0x3a5a22, 0x4a6a2c, 0x2c481e], bark: 0x3a4a26, trunk: 0.02, picture: 'blade' },
  // What grows on dry open ground, each plant by itself with bare ground between: a bunch of steppe grass gone to
  // straw, a hand or two high (needlegrass and fescue on the Gobi's edge), and camelthorn, a low grey-green spiny
  // bush to a man's knee (Alhagi, on the Jazira's plain). Sizes approximate; colours by eye, dry leaf.
  bunch: { height: [0.16, 0.36], crown: { wide: 0.6, tall: 0.5, at: 0.5 }, shape: 'tuft', limbs: 1, fork: 1.0, card: 1.0, cards: 9, leaf: [0xa89a60, 0x8e8a56, 0xb8a870], bark: 0x7a6e48, trunk: 0.01, picture: 'blade' },
  thorn: { height: [0.3, 0.6], crown: { wide: 0.7, tall: 0.45, at: 0.5 }, shape: 'tuft', limbs: 1, fork: 1.0, card: 0.7, cards: 10, leaf: [0x7a8458, 0x8a9066, 0x6a744c], bark: 0x6e6648, trunk: 0.012, picture: 'frond' },
  // Bracken and fern: fronds fanning from the foot, to a man's waist or chest.
  bracken: { height: [0.7, 1.5], crown: { wide: 0.55, tall: 0.45, at: 0.5 }, shape: 'tuft', limbs: 1, fork: 1.0, card: 0.9, cards: 8, leaf: [0x3a5622, 0x4c6a2a, 0x2c441e], bark: 0x3a4a26, trunk: 0.01, picture: 'frond' },
  // An olive in an Apulian grove: 4 to 7 m, a broad low crown of small grey-green leaves on a short thick trunk that
  // divides low (old trees are a metre through at the foot: approximate).
  olive: { height: [4, 7], crown: { wide: 0.5, tall: 0.34, at: 0.64 }, shape: 'round', limbs: 6, fork: 1.1, card: 0.15, leaf: [0x6e7c5c, 0x8a9678, 0x566448], bark: 0x5a5042, trunk: 0.05, picture: 'leaf' },
  // South China's village trees (approximate, by eye against photographs). A banyan (Ficus microcarpa) by a village's
  // pond or temple: 10-18 m, a crown far broader than tall on long low limbs, small dark glossy leaves, a grey trunk
  // thick with the aerial roots grown into it. A camphor (Cinnamomum camphora): 12-20 m, a rounder, brighter crown.
  banyan: { height: [10, 18], crown: { wide: 0.68, tall: 0.3, at: 0.6 }, shape: 'round', limbs: 9, fork: 1.3, card: 0.1, leaf: [0x2a4a1e, 0x365a24, 0x203c18], bark: 0x6a665c, trunk: 0.06, picture: 'leaf' },
  camphor: { height: [12, 20], crown: { wide: 0.46, tall: 0.38, at: 0.6 }, shape: 'round', limbs: 8, fork: 0.9, card: 0.12, leaf: [0x3e6a26, 0x527e30, 0x2e5420], bark: 0x4a3e30, trunk: 0.035, picture: 'leaf' },
  // A clump of bamboo (Bambusa) at a village's edge: 6-12 m of culms arching out from one foot, a feathery plume of
  // fine leaf sprays the whole way up (drawn as a spire of boughs nearly as long at the top as low down).
  bamboo: { height: [6, 12], crown: { wide: 0.26, tall: 0.42, at: 0.56 }, shape: 'boughs', limbs: 16, fork: 0, card: 0.1, leaf: [0x5a8a34, 0x6a9a3c, 0x46742a], bark: 0x7a8a3e, trunk: 0.008, picture: 'leaf',
    vary: { tall: [0.9, 1.1], wide: [0.85, 1.15], other: 0, otherTall: [1, 1], otherWide: [1, 1], taper: [0.2, 0.4, 0.3, 0.3] } },
  // Autumn broadleaf among the pines (maple, zelkova): the valley's colour in October.
  autumn: { height: [8, 14], crown: { wide: 0.42, tall: 0.34, at: 0.62 }, shape: 'round', limbs: 6, fork: 0.85, card: 0.125, leaf: [0xa8642a, 0xb8862e, 0x8a3a22], bark: 0x43352a, trunk: 0.027, picture: 'leaf' },
};

// ---- weathers --------------------------------------------------------------------------------------------------------
// Each is laid over the place's own description. `cover` 0..1 of the sky in cloud, `gloom` how dark the cloud's
// underside (0 white cumulus .. 1 slate), `deck` 0..1 from a field of cumulus to a deck of slabs (ENV.clouds.deck;
// none: 0), `sun` the share of direct sun reaching the ground, `visibility` m (null:
// the place's own), `hazeHeight` m the haze thins by 1/e (null: the place's),
// `fine` how fine the haze is (ENV.air.wavelengths),
// `wind` times the place's speed and `gust` added to its gustiness, `wet` 0..1 of the ground, `fall` what falls
// (a kind in ENV.particles) and how much of its count, `snow` 0..1 of the ground whitened, `tint` the haze's own
// colour where it has one (dust). A `fall` with `under` [from, to] comes only out of thick cloud: none where the
// sheet overhead (the one drawn, and the one that shades the land) is thinner than `from`, all of it by `to`
// (air.js envCloudDepth's measure: 0 a cloud's edge, about 0.3 its middle), so it starts and stops as the cloud
// passes; `least` is the share that falls even under a gap, and `thick` the visibility in the thick of it (m).
// (Sampled over an hour of drift at covers near 0.65, the depth over one spot has a median near 0.1 and is past
// 0.25 a tenth of the time: `under` [0.09, 0.17] falls a little under half the time, in spells of one to five
// minutes at a 9 to 15 m/s wind aloft, which is what a showery day does: approximate.)
// `beam` [r, g, b], left out on all but a night: the direct light's colour as a multiple of the sun's own there,
// where the light that stands at the place's `sun` is not the sun (a moon).
// `grade` what the weather's picture differs by from ENV.tone.grade (all by eye:
// a clear day a little warm and full; a lid flat light, so the curve is steepened to keep a picture, and cooler
// and greyer; mist bright and pale, held up half a stop as a camera's meter is fooled by fog, its darks left in).
// `glare` [strength, half-width in degrees], left out on most: the glow round the sun that the sky table cannot
// hold. The table keeps display values, so the haze's forward lobe toward the sun stops at the sky's own white,
// where the light scattered a few degrees forward by ice crystals, snow grains and fog droplets is many times the
// sky's (the aureole: the larger the particles, the brighter and tighter). `strength` is that light at the sun's
// own place as a share of the sun on the ground, falling to half at `half` degrees; it is drawn in the sky and in
// the haze before the land (air.js envAirlightIn), where shade takes it as it takes the rest of the beam, so what
// stands between the eye and the sun cuts shafts in it. A third value, `side` (0 where left out): the share of that
// strength the lit air throws to every side alike, in the haze only and not in the sky. Smoke and fine haze throw a
// good part of their light wide of the beam (for a lobe of asymmetry 0.5 to 0.6, about a tenth as much at a right
// angle as straight on: approximate), which is what shows a shaft of light from beside it and from behind; ice
// crystals and droplets throw next to none, so a snow haze's shafts are seen only toward the sun.
export const ENV_WEATHER = {
  clear: { label: 'Clear', grade: { warmth: 0.015 }, fine: 1.3, cover: null, gloom: 0, sun: 1, visibility: null, hazeHeight: null, wind: 1, gust: 0, wet: 0, fall: null, snow: 0 },
  // Broken cloud racing over: the light comes and goes.
  cloudy: { label: 'Broken cloud', grade: { contrast: 1.32 }, fine: 1.3, cover: 0.62, gloom: 0.35, sun: 0.9, visibility: null, hazeHeight: null, wind: 1.3, gust: 0.1, wet: 0, fall: null, snow: 0 },
  // Heavy broken cloud: a deck of stratocumulus in broad slate slabs (`deck`) with a few breaks, the land
  // in its shade with patches of sun crossing it. `cover` is the sheet's threshold, not an area: 0.72 leaves about
  // a tenth of the sky open, and is just short of where the sky turns to a lid (air.js). The air under such a deck
  // is damp and shallow: a visibility of 4.5 km in a layer 300 m deep (both approximate, in the range given for
  // moist haze) dissolves the ridges one behind another into blue, a wood at 2 km already a silhouette, yet
  // leaves the sky above 10 degrees clear of it, so the cloud keeps its form; a deep layer of the same air
  // turned the whole sky one flat slate, and 7 km left the far land green and crisp to the skyline. The picture is a
  // low-key one: the curve is left nearly straight (a steep one drove the shaded land to black under a mid-grey
  // sky) and the frame held up half a stop, so the land sits at a third of the way up and the breaks are
  // the brightest thing in it; cooled, as light through deep cloud and blue air is, and as a camera left on
  // its daylight balance under it draws it. All against the first reference's measured values (luminance
  // percentiles, sky top, horizon, mid-ground, foreground; its mean saturation 0.45 and its greens at a hue of
  // 110 degrees, where a warmth of -0.04 and a saturation of 0.96 gave 0.31 and 102, and these 0.44 to 0.47
  // and 110 to 112 over three views).
  heavy: { label: 'Heavy cloud', grade: { contrast: 1.08, saturation: 1.25, warmth: -0.27, ev: 0.5 }, fine: 1.1, cover: 0.72, deck: 1, gloom: 0.85, sun: 1, visibility: 4500, hazeHeight: 300, wind: 1.25, gust: 0.12, wet: 0, fall: null, snow: 0 },
  // A low grey lid: no shadows, flat light (the sun's share is what gets through thick stratus, a few per cent direct).
  overcast: { label: 'Overcast', grade: { contrast: 1.4, saturation: 0.94, warmth: -0.015, ev: -0.3 }, fine: 0.8, cover: 1, gloom: 0.4, sun: 0.06, visibility: 12000, hazeHeight: null, wind: 1.2, gust: 0.05, wet: 0, fall: null, snow: 0 },
  // Steady rain: visibility a few km (approximate for moderate rain), everything wet. (`ev`: a third of a stop
  // under, by eye; at half a stop, with the ground wet and the lid's gloom, a wood in rain measured a median
  // of 0.12 of full scale and its fighters were lost.)
  rain: { label: 'Rain', grade: { contrast: 1.42, saturation: 0.86, warmth: -0.03, ev: -0.3 }, fine: 0, cover: 1, gloom: 0.65, sun: 0.03, visibility: 2600, hazeHeight: 900, wind: 1.5, gust: 0.15, wet: 1, fall: { kind: 'rain', share: 1 }, snow: 0 },
  // Ground mist at dawn: a layer some tens of metres deep, the sun and the sky above it clear, the air near still.
  // (Mist is by definition visibility over 1 km and fog under; a valley's dawn fog is 100-400 m. 150, set against
  // a wood: at 260 trees 40 and 120 m off stood at nearly one tone and the wood read as a wash; at 150 each
  // rank of trunks steps a clear tone back from the one before, and the far side of the floor is still plain.)
  // The grade: under a warm low sun a camera balanced for the mist's light draws the shade cool and the greens
  // quiet (saturation and warmth by measurement against a reference frame of a misted wood: mean saturation
  // 0.19 there, 0.32 here at 0.9 and 0.25 at 0.8).
  mist: { label: 'Mist', grade: { contrast: 1.36, saturation: 0.8, warmth: -0.03 }, fine: 0.15, cover: 0.2, gloom: 0, sun: 0.85, visibility: 150, hazeHeight: 26, wind: 0.3, gust: 0, wet: 0.35, fall: null, snow: 0 },
  // Snow driving on a hard wind: visibility under a km in moderate snow (approximate), the ground white.
  snow: { label: 'Snow', grade: { contrast: 1.3, saturation: 0.85, warmth: -0.02, ev: 0.3 }, fine: 0, cover: 1, gloom: 0.25, sun: 0.05, visibility: 700, hazeHeight: 600, wind: 1.6, gust: 0.15, wet: 0, fall: { kind: 'snow', share: 1 }, snow: 0.85 },
  // Showers: heavy cloud with gaps, rain out of the thick of it and sun through the gaps, the ground wet between.
  showers: { label: 'Showers', grade: { contrast: 1.36, saturation: 0.94, ev: 0.1 }, fine: 0.6, cover: 0.66, gloom: 0.6, sun: 0.9, visibility: 14000, hazeHeight: null, wind: 1.4, gust: 0.2, wet: 1, fall: { kind: 'rain', share: 1, under: [0.09, 0.17], least: 0, thick: 3200 }, snow: 0 },
  // Snow showers on a cold wind: flurries out of each cloud that passes, the sun between them on new snow.
  flurries: { label: 'Snow showers', grade: { contrast: 1.3, saturation: 0.9, warmth: -0.01, ev: 0.15 }, fine: 0.3, cover: 0.64, gloom: 0.4, sun: 0.85, visibility: 9000, hazeHeight: 900, wind: 1.5, gust: 0.2, wet: 0, fall: { kind: 'snow', share: 1, under: [0.04, 0.16], least: 0.12, thick: 900 }, snow: 0.85 },
  // Dust lifted off dry ground by a hard wind: an ochre haze near the ground.
  dust: { label: 'Dust', grade: { saturation: 0.95, warmth: 0.03 }, fine: 0.3, cover: 0.15, gloom: 0, sun: 0.7, visibility: 1200, hazeHeight: 120, wind: 1.8, gust: 0.2, wet: 0, fall: { kind: 'dust', share: 1 }, snow: 0, tint: 0xc9ab7a },
};

// ---- places ----------------------------------------------------------------------------------------------------------
// weather: its own, an ENV_WEATHER name; `weatherHere`: any of that weather's entries as they are on this place
//   (its mist thinner, its cloud lower), laid over it while the place's own weather is the one shown and not
//   where the same weather is picked by name.
// other: a place whose own day is a mood (a low sun, a set sky) says how it stands under any other weather:
//   { than: its own weather's name, and any of sun, air, clouds, meter }. A weather picked by name, or brought
//   by a battle, then looks like itself there (snow under a snow sky, not an evening with snow in it); under
//   `than` the place is its own day. Left out: the place has one sun for every weather.
// days: a place's own day for a named weather, { [ENV_WEATHER name]: any of sun, air, clouds, meter }, laid over its
//   description while that weather is on it (before `other`): one place seen at several hours, each hour a weather
//   of its own (the walls of Pyongyang's morning and evening).
// variants: a place as a battle fought in it saw it, { [name]: any of the description's own keys }, laid over it (after
//   `days` and `other`) where a level's weather names one (scenarios.js `weather.variant`): the field at dawn, the
//   valley in summer without its autumn leaves. The place is not built again for it; its open air is.
// sun: `azimuth` rad round from +x toward +z (scenery.js's convention: -pi/2 is the far side of the floor),
//   `elevation` degrees above the horizon.
// air: `visibility` m on this place's clear day, `hazeHeight` m.
// clouds: `cover` 0..1 on its clear day.
// terrain: `seed`; `fall` the floor stands on a height and the land drops `drop` m between `from` and `to` m out;
//   `layers` of relief, each { from, full: where it begins and is whole (m from the floor's edge), height, length
//   (m: the size of a hill), shape: 'roll' (soft) | 'ridge' (crested) }, added together.
// ground: `grass` and `dry` the two colours grass varies between, `soil`, `rock`; `wear` 0..1 how much of the
//   land is bare earth in patches, everywhere on the place (0: a patch here and there; 1: mostly earth); where
//   people walk, by rule: `paths` [{ points: [[x, z], ...], width (m), by 0..1 }] trodden lines, and `worn`
//   [{ x, z, rx, rz, turn, by }] trodden yards, both ragged-edged and broken by the ground's own patches.
//   Nothing is cleared for the fight: the fought ground is the same land as the rest.
// grass: `height` m (least, most) where it is left to grow, `grazed` 0..1 the share of the land kept short (by
//   beasts, a scythe or feet) in lawns among the rank patches, `kept` m its height there and where it is trodden,
//   `dry` 0..1 share gone to straw, `flowers` 0..1 share of far tufts in flower and their colours.
//   (Before the fought ground was made one with the land these were `ground.floor` and `grass.floorHeight`, the
//   wear and the height of a cleared floor: still read where the new ones are left out.)
// trees: stands of ENV_TREES kinds, each { kind, count, from, to (m from the centre), clump 0..1 }.
// rocks: stands of boulders, each { count, from, to (m from the middle), clump 0..1, size: [least, most] (m, half a
// rock's width) }, laid as trees are planted; outcrops: knots of rock at a point, each { at: [x, z], radius (m),
// rocks, plants (how many of each), size, kinds (the plants: ENV_TREES names; dock and bracken if left out) }.
// rides: lanes through the trees from the floor outward, each { azimuth (rad, as the sun's), width, length (m),
//   standards, kind }: no tree stands in one but its `standards`, that many tall trees of `kind` (pine if not
//   given) left standing in it where they fall. Where the sun comes down a ride the floor at its end is lit and the
//   wood either side is not; the standards' trunks are what bands that light, on the ground and in the air.
// grass.share (left out: 1): the share of the blades drawn, each widened to cover the same ground: a desert's few
//   patches of sward are coarse tufts and most of its blades would stand on bare ground at no height.
// ground.albedo (left out: ENV.air.bounce, grass and soil), ground.cast (left out: none): what the ground throws back
//   of the light on it, to light the underside and the shaded side of what stands on it, and that light's colour
//   over grey ([r, g, b] about 1).
// ground.loose, ground.ripple (left out: 0): how loose the bare ground is, 0..1 (dry sand 1: it takes a print), and how
//   steep the wind's ripples stand on it (a slope; 0 on gravel).
// woods: 0..1 of the far hills wooded (drawn as colour on the land beyond the last tree), and its colour.
// drift: what is in the air on its clear day: [{ kind (ENV.particles), share of its count, colours }].
//
// A place that draws itself (a town, a length of wall, a yard between halls) joins with `own: true`, at run time
// (index.js envRegisterPlace(name, description)): no land, grass or trees are built for it and nothing of it is
// hidden; it is given the sky, the sun and its shadow, the haze, the camera's last passes, the wind, the weather,
// and what falls and drifts. It may leave out everything but what differs from ENV_PLACE_PLAIN, and may add
//   height: (x, z) => m, its own ground (what lies on the ground lies on it; level at 0 if left out);
//   shadowBox: { half, depth } (m): the sun's shadow box is carried with the camera, `half` each way round the
//     ground it looks at and `depth` deep, for a place whose fighters may stand anywhere on it (left out: the
//     look's own box round the middle of the floor); `size`: the shadow map's side in texels at the top tier (left
//     out: the look's own);
//   far: m, the camera's far plane (left out: as the place's own lighting set it);
//   (any place, not only one that draws itself) shadowNear: { half, size }: the second, finer map of the sun's
//     shadow carried with the fight, `half` m each way and `size` texels a side, for the fighters' own shadows where the sun's one map is spread over a whole arena or a field
//     (index.js envCarryFiner). Left out: ENV.shadow.near; null: the sun has its one map;
//   wind: { toward: [x, z], speed m/s, gust 0..1 }, its own wind where wind.js PLACE_WIND has none for it;
//   cover: what stands over the ground (roofs, a vault, a bridge), so nothing falls through it and blown snow
//     starts from its top: { at: (x, z) => m, the top of the highest thing over the point, min: [x, z], size:
//     [w, d], texel: m } sampled here, or a texture the place has baked: { texture, min, size, scale: m per
//     unit of the texel, base: m at 0, channel: 0..3 };
//   openings: where the sun comes into a dark space, each { at: [x, y, z] a corner, a: [x, y, z], b: [x, y, z]
//     the two edges from it (m), floor: m the ground the light lands on, dust: extinction per metre of the air
//     inside (left out: ENV.beams.dust), gain: times the beam's light (left out: 1; for a place whose air is
//     far thicker than its light is strong, a night's smoke under a moon, where the beam as worked would be lost
//     in the haze before it) }; the light passes the way of a x b (the other way: no beam).
//   sunMap: the place's own shadow map of the sun, where it casts its own shadows: { matrix: a THREE.Matrix4,
//     world to the map's [0, 1] cube (the light's shadow.matrix, kept up by three.js), texture: the map's
//     texture or a function giving it (a light's is made at its first frame), bias: depth, left out 0.002 }.
//     The air's walk and what falls through the air then take the place's walls and roofs for shade as they
//     take crowns (air.js envPlaceSun). A map packed as three.js packs depth (not VSM).
//   meter: { sky: the share of the sky its ground sees, frame: the share of a level frame that is sky }.
//   litAt: [x, y, z], where the sun's strength past the land is judged (left out: [0, 1, 0], the floor's middle),
//     clear of what the place has built into its own heights.
// Its own materials take the haze, the wet and the snow through air.js envDress.
export const ENV_PLACE_PLAIN = {
  weather: 'clear',
  sun: { azimuth: -2.3, elevation: 35 },
  air: { visibility: 30000, hazeHeight: 900 },
  clouds: { cover: 0.4 },
  // (Nothing is drawn from these two for a place that draws itself: the near map is laid out from them.)
  ground: { grass: 0x55802c, dry: 0x9a9248, soil: 0x74603e, rock: 0x7d7a70, wear: 0, paths: [], worn: [] },
  grass: { height: [0.3, 0.6], grazed: 0, kept: 0.3, dry: 0, flowers: 0, flowerColours: [] },
  trees: [],
  drift: [],
};

export const PLACE_ENV = {
  // The amphitheatre at noon (it draws itself: props/arena.js): a high clear sun over the far-left rim, so the awning's
  // shadow lies in bars across part of the sand and the fight is seen a little against the light. The picture is a
  // hard noon's as a camera holds it (the user's call, 2026-11-24, against frames of a sunlit sand yard): exposed
  // for the pale sand, which sits bright and unclipped at about two thirds of full scale; one crisp dark shadow
  // to a man; the balance neutral, the shade cool from the sky and filled a little from the sand; glare only on
  // what is truly bright (steel, not the sand). Measured against those frames, sunlit sand there 177, 159, 144 of
  // 255 and a man's shadow on it 30 to 36, a ratio of 20 to 40 in light: here 172, 161, 144 and 37, about 17 (the
  // shade is left a little fuller than theirs: half this floor lies under the awning and is fought on).
  // `weatherHere`: the bowl's dust is a thin veil (a visibility of 1100 m in a layer about the cavea's height: the
  // far seats a little paler than the near, the sun's shafts faint), pale as the sand and not ochre; it was 340 m,
  // which laid a yellow veil over everything past the podium and took the picture's contrast with it. `ev`: under
  // the meter by a third of a stop (a meter fooled by pale ground is already told of it, `meter.albedo`).
  // `contrast` 1.42 with `meter.sky` 0.75 (the seats in the sun stand in for some of the sky they hide) set that
  // ratio of sun to shade. `bloom` from one white card up: sunlit sand is a third of one and throws none.
  // All by eye and by those measurements; a figure for the air of a real arena is not known to me.
  colosseum: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'dust',
    weatherHere: { visibility: 1100, hazeHeight: 26, wind: 0.25, gust: 0.05, sun: 1, cover: 0, shafts: 1.6, tint: 0xcabfae, fall: { kind: 'dust', share: 0.35 }, grade: { contrast: 1.42, white: 6, saturation: 1.0, warmth: -0.01, split: 0.12, ev: -0.3, bloom: 1.2, bloomFrom: 1.0 } },
    sun: { azimuth: -2.6, elevation: 54 },
    air: { visibility: 20000, hazeHeight: 900 },
    clouds: { cover: 0.12 },
    // (The sand: it throws back two fifths of the light on it, a little warm, `cast`: display values over their
    // mean, of the sand as it is painted, ground/painted.js sandRaked. That light from below is most of what the
    // podium, the lower seats and a man's shaded side are lit by under a high sun.)
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.4, cast: [1.09, 0.98, 0.9] },
    shadowBox: { half: 34, depth: 110, size: 2048 },
    far: 400,
    meter: { sky: 0.75, frame: 0.1, albedo: 0.4 },
    litAt: [0, 45, 0],
    drift: [{ kind: 'motes', share: 1, colours: [0xf2dcae, 0xe6c890] }],
  },
  // Fort Zeelandia on its sandbank (it draws itself: render.js buildCoast): the open field's light on a tropical
  // shore, an hour before sunset over the strait. The fort looked west over the roadstead (Tayouan, by Tainan), so
  // the sun stands low over the sea to the right of a fight as it is first watched, the brick curtains take it
  // warm and whole, the men throw long shadows up the beach and the sea glitters toward it. The field's evening is
  // at 7 degrees in dry air; here a little higher (11) and clearer of cloud, the air a sea haze (14 km: approximate,
  // a humid coast) that pales the ships and the far shore, and the camera's grade a little richer and warmer than
  // the field's for brick, sand and blue water against it (by eye).
  coastFort: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'clear',
    weatherHere: { grade: { contrast: 1.4, saturation: 1.08, warmth: 0.05, split: 0.12, bloom: 1.5 } },
    sun: { azimuth: -0.5, elevation: 11 },
    air: { visibility: 14000, hazeHeight: 700 },
    clouds: { cover: 0.3, deck: 1 },
    // (Dry beach sand, pale as the arena's and metered as pale ground is: PLACE_ENV.colosseum `ground`, `meter`.)
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.4, cast: [1.09, 0.98, 0.9] },
    meter: { albedo: 0.4 },
    shadowBox: { half: 34, depth: 110, size: 2048 },
    far: 9000,
    drift: [{ kind: 'motes', share: 0.3, colours: [0xf2e8d0] }],
  },
  // The breach in the Order of St John's walls (render.js buildHospitallerFort, props/hospitaller.js): Rhodes on 24 September
  // 1522 and Senglea on 7 August 1565, both general assaults that went in at first light. A dry, clear Mediterranean dawn: the
  // sun 12 degrees up (an hour or so after sunrise), raking across the limestone so its courses and the rubble stand out; the
  // air clear but for a pale sea haze (18 km: by eye), no cloud to speak of; the grade warm on the honey stone, the sea blue.
  hospitallerFort: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'clear',
    weatherHere: { grade: { contrast: 1.35, saturation: 1.06, warmth: 0.05, split: 0.1, bloom: 1.4 } },
    sun: { azimuth: 0.9, elevation: 12 },
    air: { visibility: 18000, hazeHeight: 700 },
    clouds: { cover: 0.15, deck: 1 },
    // (Pale dry earth and limestone rubble: metered as pale ground is, PLACE_ENV.coastFort.)
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.36, cast: [1.07, 0.99, 0.92] },
    meter: { albedo: 0.36 },
    shadowBox: { half: 36, depth: 110, size: 2048 },
    far: 9000,
    drift: [{ kind: 'motes', share: 0.4, colours: [0xf0e4c8] }, { kind: 'litter', share: 0.2, colours: [0xa89858] }],
  },
  // The fishing village on the Zhejiang shore (render.js buildCoast, the wokou's landing): Zeelandia's beach and sea
  // in a morning's light, the sun 26 degrees up over the water to the right of a fight as it is first watched (the
  // coast faces east), a sea haze on the junks and the far headlands, the whitewash of the houses taking the sun.
  coastVillage: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'clear',
    weatherHere: { grade: { contrast: 1.35, saturation: 1.04, warmth: 0.02, split: 0.1, bloom: 1.3 } },
    sun: { azimuth: -0.6, elevation: 26 },
    air: { visibility: 12000, hazeHeight: 600 },
    clouds: { cover: 0.4 },
    // (Dry beach sand, pale as the arena's and metered as pale ground is: PLACE_ENV.colosseum `ground`, `meter`.)
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.4, cast: [1.09, 0.98, 0.9] },
    meter: { albedo: 0.4 },
    shadowBox: { half: 34, depth: 110, size: 2048 },
    far: 9000,
    drift: [{ kind: 'motes', share: 0.3, colours: [0xf2ecd8] }],
  },
  // The market square (render.js buildTown, props/town.js): a walled town's morning in late summer, the sun 36
  // degrees up over the roofs ahead and to the left, so the east side's gables lay their shadow half across the
  // cobbles and the jetties shade the shop fronts; woodsmoke and the dust of the market in the air (9 km, by eye),
  // enough that the sun shows in it where it comes between the houses. The floor sees about three fifths of the sky
  // over houses of two and three storeys round a square 25 m across (approximate, as the wood's clearing).
  town: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'clear',
    weatherHere: { visibility: 9000, hazeHeight: 300, shafts: 1.3, grade: { contrast: 1.4, saturation: 1.02, warmth: 0.03, split: 0.12, bloom: 1.4 } },
    sun: { azimuth: -2.5, elevation: 36 },
    air: { visibility: 9000, hazeHeight: 300 },
    clouds: { cover: 0.35 },
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.22 },
    shadowBox: { half: 34, depth: 110, size: 2048 },
    far: 4000,
    meter: { sky: 0.6, frame: 0.12 },
    litAt: [0, 30, 0],
    drift: [{ kind: 'motes', share: 0.8, colours: [0xf2e6c8, 0xe6d8b0] }],
  },
  // The water town's square (render.js buildJiangnan, props/jiangnan.js): Jiangnan's damp air in the forenoon, the
  // sun 32 degrees up through a thin high overcast that softens every shadow, the far bank's houses and the hills
  // behind them paled by a haze a few kilometres thick (7 km: approximate, that country's summer air), the canal
  // taking the sky.
  jiangnan: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'clear',
    weatherHere: { visibility: 7000, hazeHeight: 300, sun: 0.8, grade: { contrast: 1.3, saturation: 0.95, warmth: 0.0, split: 0.1, bloom: 1.2 } },
    sun: { azimuth: -2.4, elevation: 32 },
    air: { visibility: 7000, hazeHeight: 300 },
    clouds: { cover: 0.55 },
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.25 },
    shadowBox: { half: 34, depth: 110, size: 2048 },
    far: 6500,
    meter: { sky: 0.75, frame: 0.2 },
    litAt: [0, 30, 0],
    drift: [{ kind: 'motes', share: 0.4, colours: [0xeef0e6] }],
  },
  // The square of Cajamarca late on 16 November 1532 (render.js buildCajamarca, props/cajamarca.js): the Inca came
  // into the square near sunset. A high valley's thin clear air (2,700 m: the sky deep, the far ranges sharp), the
  // sun 17 degrees up to the right of a fight as it is first watched, low across the square so every man throws a long
  // shadow and the halls' fronts take it warm, building cloud over the cordillera (the rains begin that month).
  cajamarca: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'clear',
    weatherHere: { grade: { contrast: 1.45, saturation: 1.06, warmth: 0.05, split: 0.14, bloom: 1.5 } },
    sun: { azimuth: -0.5, elevation: 17 },
    air: { visibility: 60000, hazeHeight: 1200 },
    clouds: { cover: 0.45 },
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.28, cast: [1.06, 0.99, 0.92] },
    shadowBox: { half: 40, depth: 130, size: 2048 },
    far: 11000,
    meter: { sky: 0.85, frame: 0.2 },
    litAt: [0, 30, 0],
    drift: [{ kind: 'motes', share: 0.5, colours: [0xf2e2c0] }],
  },
  // Kira's mansion at Honjo before dawn on 30 January 1703 (render.js buildEdoMansion, props/edomansion.js): the
  // rōnin came in the dark after a day of snow, the moon up (the twelfth month's fourteenth night, about full).
  // A night (ENV.night): the moon high to the left of the fight as it is first watched, cold and weak through thin
  // cloud, the sky deep blue going black with stars in the gaps, the frame held down and cooled so the snow reads
  // moonlit blue, the shadows soft but there, and the warm lanterns and lit screens the brightest things in it (by
  // eye). A light snow still falling, a third of the snow weather's flakes; snow lying on everything.
  edoMansion: {
    ...ENV_PLACE_PLAIN,
    own: true,
    weather: 'snow',
    weatherHere: { grade: { contrast: 1.3, saturation: 0.85, warmth: -0.04, ev: -2.8, bloom: 1.4 }, cover: 0.32, gloom: 0.2, sun: 0.55, visibility: 1600, hazeHeight: 300, wind: 0.6, gust: 0.1, fall: { kind: 'snow', share: 0.35 }, snow: 1 },
    night: { moon: { azimuth: -2.2, elevation: 34, phase: 0.47 } },
    air: { visibility: 8000, hazeHeight: 400 },
    clouds: { cover: 0.5 },
    ground: { ...ENV_PLACE_PLAIN.ground, albedo: 0.7, cast: [0.96, 0.98, 1.04] },
    shadowBox: { half: 34, depth: 80, size: 2048 },
    far: 900,
    meter: { sky: 0.8, frame: 0.15 },
    litAt: [0, 30, 0],
    drift: [],
  },
  // A village green on the brow of a down late on a summer afternoon under heavy broken cloud, the sun low over the
  // left shoulder: the grass uncut beyond the fence, the land in shade with light crossing it and falling away to
  // wooded hills that fade ridge behind ridge into the haze (the first reference).
  // (Grass colours, here and below: green vegetation reflects about a tenth of visible light, some 0.05 in the red,
  // 0.10 to 0.15 in the green and 0.04 in the blue; straw about a quarter. Approximate, from memory of published
  // reflectance curves and not checked against one. The colours are display values that square to those, a
  // luminance of 0.09 to 0.10 for green; they were 0.14 to 0.18, which is why a lawn in full sun glared.)
  meadow: {
    weather: 'heavy',
    sun: { azimuth: 2.75, elevation: 22 },
    air: { visibility: 42000, hazeHeight: 1000 },
    clouds: { cover: 0.42 },
    terrain: {
      seed: 11,
      fall: { from: 30, to: 420, drop: 46 },
      layers: [
        { from: 0, full: 60, height: 1.6, length: 46, shape: 'roll' },
        // Hummocks: a pasture never grazed level, ant hills and tussock bases a hand or two high a few metres apart
        // (by eye, against walks over old grassland; not measured). Beyond the fought ground they grow to their
        // whole height over 15 m, so the land has no seam where the fight's gentler ground ends.
        { from: 0, full: 15, height: 0.22, length: 5, shape: 'roll' },
        { from: 120, full: 500, height: 55, length: 520, shape: 'roll' },
        { from: 700, full: 2000, height: 190, length: 1500, shape: 'ridge' },
        { from: 2600, full: 5200, height: 520, length: 3600, shape: 'ridge' },
      ],
    },
    // A pasture: about half of it grazed to a lawn a hand high among rank patches the beasts leave (round dung
    // and in the wet), earth showing where they tread it, and a footpath across it that the fight happens to
    // stand on: nothing is cleared for the fight. (The lawn's height is set where a boot's top still shows in
    // it, so a planted foot and a man down are read; in the rank patches he parts the grass instead.)
    ground: { grass: 0x425c2c, dry: 0x86843e, soil: 0x6b5638, rock: 0x7d7a70, wear: 0.2, paths: [{ points: [[-90, 15], [-34, 8], [-10, 4.6], [10, 3.2], [40, -3], [100, -9]], width: 1.1, by: 0.8 }], worn: [] },
    grass: { height: [0.3, 0.62], grazed: 0.5, kept: 0.1, dry: 0.2, flowers: 0.1, flowerColours: [0xf2efe0, 0xe8c83a, 0xc58ad0] },
    // Stones lie about a chalk-and-flint down thinly; on the brow to the east the rock comes out of the turf,
    // with dock and bracken in its cracks: the near things the long view over the vale sits behind.
    rocks: [{ count: 16, from: 30, to: 320, clump: 0.5, size: [0.3, 1.4] }, { count: 260, from: 0, to: 70, clump: 0.5, size: [0.03, 0.12] }],
    outcrops: [{ at: [87, 13], radius: 6, rocks: 9, plants: 12, size: [0.4, 1.7] }],
    trees: [
      { kind: 'dock', count: 34, from: 13, to: 120, clump: 0.5 },
      { kind: 'bracken', count: 26, from: 20, to: 140, clump: 0.6 },
      { kind: 'broadleaf', count: 26, from: 24, to: 120, clump: 0.6 },
      { kind: 'shrub', count: 16, from: 24, to: 110, clump: 0.75 },
      { kind: 'broadleaf', count: 260, from: 120, to: 520, clump: 0.95 },
      { kind: 'broadleaf', count: 9000, from: 480, to: 2600, clump: 0.995 },
      { kind: 'broadleaf', count: 900, from: 260, to: 640, clump: 0.995 },
      { kind: 'rosette', count: 150, from: 0, to: 60, clump: 0.5 },
    ],
    // The far slopes are wooded: the land is painted the wood's colour wherever trees may stand (`cover` 1) and
    // the trees keep to it (`clump` above), so a hillside reads as a dark wood with a broken edge. At 0.6 with a
    // fifth of the trees in the open the vale was green down with single dark crowns dotted over it. Its colour
    // is a canopy's seen from outside, which is the leaf's (ENV_TREES.broadleaf) in the shade of the crowns'
    // own depth: about 0.6 of it. Painted the leaf's own colour the wood was as light as the grass round it and
    // the crowns standing on it showed as dots.
    woods: { cover: 1, colour: 0x24381a },
    drift: [{ kind: 'motes', share: 1, colours: [0xfff4d0] }, { kind: 'petals', share: 0.5, colours: [0xf4f0e2, 0xe8d77a] }, { kind: 'litter', share: 0.5, colours: [0x8a7a3a, 0x6a6a2c, 0x9a8a52] }],
  },
  // Open pasture for horsemen half an hour before sunset: a wide level floor, long low swells, a scarp far off,
  // the grass running in waves before a breeze. The sun stands 7 degrees up in a sky with a few soft bars of
  // evening cloud (`deck`: the place's own cloud takes the slab form), so the light is warm and comes in level:
  // the blades glow against it, every figure throws a shadow eight times its height, and the day's dust (18 km:
  // approximate, a dry summer evening) hangs gold toward the sun. Under broken cloud at 12 degrees, the earlier
  // setting, the sun seldom reached the floor and the place was an evenly lit green lawn under a white sky.
  field: {
    weather: 'clear',
    sun: { azimuth: -2.3, elevation: 7 },
    air: { visibility: 18000, hazeHeight: 900 },
    clouds: { cover: 0.36, deck: 1 },
    // The evening is the field's own day, and only that: under any weather picked by name the sun stands at
    // mid-afternoon height on the same bearing, so that the weather's own light is what is seen (at 7 degrees
    // every weather was amber, and a low sun's long cloud shadows cut mist and flurries into a lit half and a
    // dark half).
    other: { than: 'clear', sun: { azimuth: -2.3, elevation: 34 }, clouds: { cover: 0.4 } },
    terrain: {
      seed: 23,
      layers: [
        { from: 0, full: 90, height: 2.4, length: 90, shape: 'roll' },
        // Hummocks and hoof-poached hollows of horse pasture (by eye, as the meadow's).
        { from: 0, full: 15, height: 0.2, length: 6, shape: 'roll' },
        { from: 200, full: 900, height: 38, length: 800, shape: 'roll' },
        { from: 1500, full: 4200, height: 440, length: 3000, shape: 'ridge' },
      ],
    },
    // Horse pasture at the end of summer: grazed close over a little more than half of it, the rest standing
    // in seed and gone to straw, and a ridden track across it worn to the earth by hooves.
    ground: { grass: 0x48622e, dry: 0x8e8844, soil: 0x74603e, rock: 0x7d7a70, wear: 0.16, paths: [{ points: [[-170, 16], [-60, 1], [-14, -4.4], [26, -6], [90, -7], [180, -24]], width: 1.8, by: 0.65 }], worn: [] },
    grass: { height: [0.32, 0.7], grazed: 0.55, kept: 0.11, dry: 0.4, flowers: 0.03, flowerColours: [0xf2efe0, 0xe8c83a] },
    rocks: [{ count: 6, from: 30, to: 200, clump: 0.3, size: [0.3, 0.8] }, { count: 160, from: 0, to: 80, clump: 0.4, size: [0.03, 0.1] }],
    trees: [
      { kind: 'dock', count: 24, from: 14, to: 120, clump: 0.5 },
      { kind: 'broadleaf', count: 34, from: 62, to: 240, clump: 0.85 },
      { kind: 'shrub', count: 14, from: 40, to: 200, clump: 0.85 },
      { kind: 'broadleaf', count: 300, from: 240, to: 700, clump: 0.9 },
      { kind: 'broadleaf', count: 1800, from: 650, to: 2600, clump: 0.97 },
      { kind: 'rosette', count: 110, from: 0, to: 70, clump: 0.5 },
    ],
    woods: { cover: 0.4, colour: 0x38522c },
    drift: [{ kind: 'motes', share: 0.4, colours: [0xe8e4d0] }, { kind: 'litter', share: 0.8, colours: [0xb0a060, 0x8a7a3a, 0xa09050] }],
  },
  // Sekigahara at first light, 21 October 1600: a valley floor shut in by steep wooded mountains, the night's fog
  // still lying in it (the battle opened in fog), the sun low through the pines (the second reference). The floor
  // is a clearing at the end of a ride the sun comes down: the fighters stand in its light with the dark of the
  // wood behind them, and the wood either side is shade cut by the shafts that get between the crowns. The sun
  // stands well to the right of where a fight is first watched from (the camera looks along -z, azimuth -1.57), so
  // the fighters are lit from the side and their shadows and the trunks' lie across the picture; with the sun
  // nearly ahead (-1.15) they were two dark shapes on bright mist at any exposure. The reference's own view, into
  // the sun past black trunks, is the one from the wood behind the floor looking up the ride.
  sengoku: {
    weather: 'mist',
    // A wood's morning mist is thin and lies low: the sun comes into it under the crowns nearly whole, so trunks
    // lay bands of shade across the ground and through the air, and the gaps between crowns are shafts (the
    // second reference). At 200 m in a layer 16 m deep the sun at 15 degrees crosses an optical depth of
    // 3.9 / 200 x 16 / sin 15 = 1.2 of mist and keeps exp(-0.42 x 1.2) = 0.6 of its key on the ground
    // (ENV.air.hazeForward: most of what the mist scatters still goes on down the beam); in the weather's
    // own 150 m and 26 m it keeps 0.33 and the bands were lost in the mist's own light. By eye between the two.
    // (The camera's grade for it: the wood's green kept, where the open air's mist is greyed, and the split
    // that holds the shafts warm against the shade's green-blue. By eye against the reference wood.)
    weatherHere: { visibility: 200, hazeHeight: 16, grade: { contrast: 1.5, saturation: 1.0, warmth: 0.0, split: 0.14 } },
    sun: { azimuth: -0.4, elevation: 15 },
    air: { visibility: 24000, hazeHeight: 800 },
    clouds: { cover: 0.25 },
    // The floor is a clearing some 16 m across each way in a wood 20 m tall: a solid wall of that height would
    // leave its middle 0.4 to 0.6 of the sky's light (the cosine-weighted share above 40 to 50 degrees), and
    // crowns pass some and the ride is open, so about three quarters (approximate). The meter is told, and
    // opens up under a lid of cloud, where the fighters stood near black against a black wood. `frame`: the
    // share of a level frame that is sky (ENV.tone.skyShare where a place does not say): none here, the wood
    // standing 40 to 50 degrees up all round, so a bright lid over it does not close the camera on the wood.
    meter: { sky: 0.75, frame: 0 },
    terrain: {
      seed: 37,
      layers: [
        // (The hills that shut the valley in stand 200 to 300 m over its floor a kilometre or two off, and the
        // mountain to the north over a thousand at about ten: approximate, from memory of the map.)
        { from: 0, full: 50, height: 1.2, length: 40, shape: 'roll' },
        // Hummocks of the valley floor's rough grazing (by eye, as the meadow's).
        { from: 0, full: 15, height: 0.18, length: 6, shape: 'roll' },
        { from: 70, full: 520, height: 170, length: 620, shape: 'ridge' },
        { from: 500, full: 2200, height: 560, length: 2000, shape: 'ridge' },
        { from: 2600, full: 7000, height: 1250, length: 4600, shape: 'ridge' },
      ],
    },
    // A camp, not a ring: nothing is grazed, and what is short is what the camp treads. The way between the two
    // curtained camps (they stand at either end, along x), the way out through the palisade toward the wood,
    // and the middle, where men gather: worn by rule, ragged at the edges, grass standing in what nobody crosses.
    ground: {
      grass: 0x3e5a2a, dry: 0x8a7c40, soil: 0x5a4832, rock: 0x77756e, wear: 0.24,
      paths: [
        { points: [[-46, 5], [-15, 0.8], [0, 0], [15, -0.8], [46, -6]], width: 3.4, by: 0.9 },
        { points: [[0, 0], [1.5, -9.5], [5, -22], [3, -42]], width: 1.8, by: 0.75 },
        { points: [[-1, 0], [-3, 9.5], [-9, 30]], width: 1.4, by: 0.6 },
      ],
      worn: [{ x: 0, z: 0, rx: 7.5, rz: 4.5, turn: 0.1, by: 0.45 }],
    },
    // (Little dry grass: a damp valley floor in a wood's shade stays green; at 0.2 the lit grass measured a
    // hue of 73 degrees, olive, against 88 in the reference wood; at 0.06, 78.)
    grass: { height: [0.35, 0.8], grazed: 0.2, kept: 0.08, dry: 0.06, flowers: 0, flowerColours: [] },
    // The valley's own rock shows through the wood's floor, mossed; butterbur and fern grow under the cedars.
    rocks: [{ count: 36, from: 16, to: 120, clump: 0.5, size: [0.3, 1.4] }, { count: 380, from: 0, to: 60, clump: 0.5, size: [0.03, 0.13] }],
    // The wood stands close: 490 stems between 19 and 90 m is about 200 to the hectare, against several hundred
    // in a planted cedar wood and one to three hundred in old mixed forest (both approximate), so trunks rank
    // behind trunks into the mist; thinner past 90 m, where the mist has taken the gaps anyway. The ride is the
    // one opening, cut toward the default sun so the low light comes down it.
    trees: [
      { kind: 'dock', count: 70, from: 12, to: 100, clump: 0.45 },
      { kind: 'bracken', count: 60, from: 13, to: 110, clump: 0.5 },
      { kind: 'pine', count: 330, from: 19, to: 90, clump: 0.4 },
      { kind: 'broadleaf', count: 130, from: 19, to: 90, clump: 0.4 },
      { kind: 'autumn', count: 26, from: 22, to: 110, clump: 0.3 },
      { kind: 'shrub', count: 30, from: 20, to: 110, clump: 0.4 },
      { kind: 'pine', count: 300, from: 90, to: 150, clump: 0.5 },
      { kind: 'pine', count: 420, from: 150, to: 520, clump: 0.6 },
      { kind: 'pine', count: 2600, from: 480, to: 2400, clump: 0.5 },
      { kind: 'rosette', count: 160, from: 0, to: 50, clump: 0.5 },
    ],
    rides: [{ azimuth: -0.4, width: 12, length: 130, standards: 7 }],
    woods: { cover: 0.9, colour: 0x2c4430 },
    drift: [{ kind: 'leaves', share: 1, colours: [0xa8642a, 0xb8862e, 0x8a3a22, 0x6a5a2a] }, { kind: 'motes', share: 0.6, colours: [0xfff0c8] }, { kind: 'litter', share: 1, colours: [0xa8642a, 0xb8862e, 0x8a3a22, 0x6a5a2a] }],
  },
};

// The wooded valley out of autumn (a level's `weather.variant`: Nagashino in the rainy season, Shiroyama in a Kagoshima
// September): the maples and zelkova green among the pines, no leaves falling, the litter in the air brown and green.
PLACE_ENV.sengoku.variants = {
  summer: {
    trees: PLACE_ENV.sengoku.trees.map((stand) => (stand.kind === 'autumn' ? { ...stand, kind: 'broadleaf' } : stand)),
    drift: [{ kind: 'motes', share: 0.6, colours: [0xfff0c8] }, { kind: 'litter', share: 0.6, colours: [0x6a5a2a, 0x5a6a30, 0x7a6a3a] }],
  },
};

// The field at first light (a level's `weather.variant`: Mohi and Nanjing were fought from dawn): the sun just up on the
// far side of the floor's left, low through the mist the level brings, no evening in it. `spring`: Mohi in April, the
// pasture fresh and green, short, nothing gone to straw yet, the hedges and woods in new leaf.
PLACE_ENV.field.variants = {
  dawn: { sun: { azimuth: -1.0, elevation: 6 }, clouds: { cover: 0.3 } },
  spring: {
    sun: { azimuth: -1.0, elevation: 6 },
    clouds: { cover: 0.3 },
    ground: { ...PLACE_ENV.field.ground, grass: 0x4c6e2c, dry: 0x7a8040, soil: 0x5e4c34, wear: 0.12 },
    grass: { height: [0.14, 0.34], grazed: 0.35, kept: 0.08, dry: 0.05, flowers: 0.05, flowerColours: [0xf2efe0, 0xe8c83a] },
    woods: { cover: 0.4, colour: 0x44622e },
    drift: [{ kind: 'motes', share: 0.4, colours: [0xe8e4d0] }],
  },
};

// Agincourt, 25 October 1415 (render.js buildAgincourt): a flat open field of fresh plough between the woods of
// Agincourt and Tramecourt, soaked by the night's rain, under a low grey sky on a cold morning. The fought ground is
// flat (its mud is the works' and lies level: lie.js); the woods' edges along it are the works' (trees.js
// envPlantWoodEdges), oak and ash with hazel under them, and more of the same beyond; low bare downs far off. The
// battle was joined in the morning after the armies had stood for hours: the sun barely shows through the cloud.
PLACE_ENV.agincourt = {
  weather: 'overcast',
  weatherHere: { visibility: 5000, hazeHeight: 300, wet: 1, gloom: 0.5, wind: 1.1, grade: { contrast: 1.38, saturation: 0.82, warmth: -0.03, ev: -0.2 } },
  sun: { azimuth: -2.0, elevation: 14 },
  air: { visibility: 9000, hazeHeight: 500 },
  clouds: { cover: 1, deck: 1 },
  terrain: {
    seed: 141,
    layers: [
      { from: 1, full: 60, height: 0.8, length: 90, shape: 'roll' },
      { from: 1, full: 15, height: 0.1, length: 6, shape: 'roll' },
      { from: 200, full: 1200, height: 18, length: 900, shape: 'roll' },
      { from: 1800, full: 5000, height: 60, length: 2600, shape: 'roll' },
    ],
  },
  // Ploughland: dark wet earth over most of it, last summer's stubble and weeds in what the plough missed.
  ground: { grass: 0x4a5a2c, dry: 0x7a6e44, soil: 0x4a3c2c, rock: 0x6e6a62, wear: 0.9, paths: [], worn: [] },
  grass: { height: [0.15, 0.4], grazed: 0.2, kept: 0.08, dry: 0.5, flowers: 0, flowerColours: [], share: 0.5 },
  rocks: [{ count: 140, from: 0, to: 60, clump: 0.4, size: [0.03, 0.09] }],
  trees: [
    { kind: 'shrub', count: 40, from: 14, to: 110, clump: 0.6 },
    { kind: 'dock', count: 30, from: 12, to: 90, clump: 0.5 },
    { kind: 'broadleaf', count: 160, from: 60, to: 220, clump: 0.85 },
    { kind: 'broadleaf', count: 900, from: 220, to: 900, clump: 0.95 },
    { kind: 'broadleaf', count: 1600, from: 900, to: 2600, clump: 0.97 },
  ],
  woods: { cover: 0.45, colour: 0x3a4a2c },
  drift: [{ kind: 'litter', share: 0.5, colours: [0x6a5a3a, 0x8a7a4a, 0x5a4a2a] }],
};

// The Gobi's northern edge (Mobei, 119 BC; render.js OPEN_PLAINS.mobei): a gravel plain, level where the armies met and
// lying in long low swells that rise to dark bare ridges, thin steppe grass in clumps and nothing taller. Its day is the
// battle's: late in the afternoon a great wind got up and drove sand and gravel into the men's faces until neither
// army could see the other (Shiji 111; the hour and the wind are the source's, their figures are not: by eye).
// So the sun stands 22 degrees up ahead and to the left of a fight as it is first watched, through blown dust that
// hides the ridges; the picture's grade is the arena's (PLACE_ENV.colosseum), a little less closed down for a low
// sun on darker ground.
PLACE_ENV.mobei = {
  weather: 'dust',
  // (The storm stays: a low sun through blown dust, the ridges hidden. Its picture follows the arena's rules: the
  // balance neutral and the dust pale, not ochre, where a warm grade and an ochre veil had laid one yellow over
  // gravel, men and sky; the frame exposed for pale ground; the glare kept to what is truly bright. A visibility
  // of 1500 m in a layer 70 m deep takes about a quarter of a 22 degree sun's beam, so shadows are still cast,
  // long and plain: the dust dims the sun, it does not put it out.)
  weatherHere: { visibility: 1500, hazeHeight: 70, wind: 1.6, gust: 0.3, sun: 0.85, cover: 0.12, shafts: 1.3, tint: 0xcabfae, fall: { kind: 'dust', share: 0.8 }, grade: { contrast: 1.42, white: 6, saturation: 1.0, warmth: 0.03, split: 0.06, ev: -0.15, bloom: 1.2, bloomFrom: 1.0 } },
  sun: { azimuth: -2.2, elevation: 22 },
  air: { visibility: 22000, hazeHeight: 900 },
  meter: { albedo: 0.3 },
  clouds: { cover: 0.15 },
  // (Under any other weather the sun of a clear mid-afternoon, as the field's.)
  other: { than: 'dust', sun: { azimuth: -2.2, elevation: 34 }, clouds: { cover: 0.35 } },
  terrain: {
    seed: 51,
    layers: [
      // (The swells run on under the armies, gentler there: lie.js. A gravel plain is never a table; over the 90 m
      // of the floor it rises and falls by about a metre, which hides a horse's legs at its far side and no more.)
      { from: 0, full: 120, height: 2.2, length: 150, shape: 'roll' },
      { from: 0, full: 15, height: 0.12, length: 7, shape: 'roll' },
      { from: 260, full: 1400, height: 34, length: 1100, shape: 'roll' },
      { from: 2400, full: 6000, height: 420, length: 3400, shape: 'ridge' },
    ],
  },
  // Grey-brown gravel and grit with sand blown between the stones: bare over most of it (`wear`), a little loose.
  // (Colours: display values of dry gravel, about a quarter of the light thrown back; approximate.)
  ground: { grass: 0x8a8658, dry: 0xa39a66, soil: 0xa8967c, rock: 0x6a6258, albedo: 0.3, cast: [1.06, 0.99, 0.92], wear: 1.15, loose: 0.6, ripple: 0.12, paths: [{ points: [[-160, 9], [-50, 2], [0, -3], [60, -5], [170, -16]], width: 2.2, by: 0.9 }], worn: [] },
  grass: { height: [0.1, 0.2], grazed: 0, kept: 0.3, dry: 0.75, flowers: 0, flowerColours: [], share: 0.15 },
  rocks: [{ count: 22, from: 28, to: 260, clump: 0.4, size: [0.25, 0.9] }, { count: 520, from: 0, to: 80, clump: 0.3, size: [0.03, 0.11] }],
  trees: [{ kind: 'bunch', count: 900, from: 0, to: 110, clump: 0.55 }, { kind: 'bunch', count: 1400, from: 110, to: 420, clump: 0.6 }, { kind: 'thorn', count: 40, from: 14, to: 160, clump: 0.4 }],
  woods: { cover: 0, colour: 0x6e664e },
  drift: [{ kind: 'motes', share: 1, colours: [0xe8d2a4, 0xd8c090] }, { kind: 'litter', share: 0.6, colours: [0xa09058, 0x8a7a4a] }],
};

// The plain below Harran (Carrhae, June 53 BC; OPEN_PLAINS.carrhae): pale sand and flint gravel, level, treeless and
// waterless, camelthorn in grey tufts, a few bare hills far off. The legions were brought to battle after noon in
// the heat, and the Parthian horse raised dust until the Romans could neither see nor speak plainly (Plutarch,
// Crassus 24 to 25; the hour is his, the figures here by eye): a high sun on pale ground, the arena's light and
// sand in the open (the colosseum's grade whole), the dust a veil a few kilometres thick toward the horizon, so
// the hills are a paler band and the sky near the ground is the ground's colour.
PLACE_ENV.carrhae = {
  weather: 'dust',
  // (The arena's noon in the open, PLACE_ENV.colosseum: the frame exposed for pale sand in a hard sun, its balance
  // neutral, its shade deep and cool, the glare kept to what is truly bright; the dust a paler veil than it was.)
  weatherHere: { visibility: 4200, hazeHeight: 60, wind: 0.9, gust: 0.15, sun: 1, cover: 0, shafts: 1.2, tint: 0xcabfae, fall: { kind: 'dust', share: 0.4 }, grade: { contrast: 1.42, white: 6, saturation: 1.0, warmth: 0, split: 0.08, ev: -0.3, bloom: 1.2, bloomFrom: 1.0 } },
  sun: { azimuth: -2.5, elevation: 52 },
  air: { visibility: 20000, hazeHeight: 900 },
  clouds: { cover: 0 },
  other: { than: 'dust', sun: { azimuth: -2.5, elevation: 40 }, clouds: { cover: 0.35 } },
  terrain: {
    seed: 67,
    layers: [
      // (Long low swells of blown sand under the fight too, lie.js: about three quarters of a metre over the floor.)
      { from: 0, full: 140, height: 1.6, length: 170, shape: 'roll' },
      { from: 0, full: 15, height: 0.1, length: 8, shape: 'roll' },
      { from: 500, full: 2600, height: 60, length: 1800, shape: 'roll' },
      { from: 4200, full: 8000, height: 260, length: 4200, shape: 'ridge' },
    ],
  },
  // (Pale and nearly neutral, as dry sand is: about two fifths of the light thrown back, the arena's `ground`.)
  ground: { grass: 0x7a8458, dry: 0x969268, soil: 0xc8ab92, rock: 0xa39a8c, wear: 1.3, loose: 1, ripple: 0.22, paths: [], worn: [], albedo: 0.4, cast: [1.09, 0.98, 0.9] },
  meter: { albedo: 0.4 },
  grass: { height: [0.16, 0.26], grazed: 0, kept: 0.3, dry: 0.5, flowers: 0, flowerColours: [], share: 0.08 },
  rocks: [{ count: 10, from: 30, to: 240, clump: 0.3, size: [0.2, 0.7] }, { count: 360, from: 0, to: 80, clump: 0.3, size: [0.02, 0.08] }],
  trees: [{ kind: 'thorn', count: 260, from: 0, to: 120, clump: 0.35 }, { kind: 'thorn', count: 500, from: 120, to: 460, clump: 0.4 }, { kind: 'bunch', count: 160, from: 0, to: 110, clump: 0.5 }],
  woods: { cover: 0, colour: 0xa8906a },
  drift: [{ kind: 'motes', share: 1, colours: [0xf2dcae, 0xe6c890] }],
};

// The hills by the Hun River (Sarhu, 1619; the story's Liaodong battles of 1593 to 1621): the open field as it is, its
// land, grass, trees, sky and light, without its rail (the rail is the field's own build, render.js buildField; this
// place is built by buildOpenPlain and has none). One thing differs: the fought ground is level. The field's near
// rolls (its layers that begin at the floor, `from: 0`) run on under the fighters (lie.js), and the fights fought here
// were made on level ground; here they begin a metre past the floor's level margin and grow to their whole height
// over the same distance, so the floor is flat (envLieOf finds no near rolls and the physics is as it was) and the
// land rolls beyond it.
// Its land is its own, not the field's late summer: early spring in Liaodong (April 1619), the ground thawing to mud
// under last year's dead grass, the hillsides pine and larch (the larch still bare: drawn as the pines, darker), the
// air colder. Its day stays the field's April dusk (the story's Hun River is fought in it): the sun 7 degrees up.
PLACE_ENV.sarhu = {
  ...PLACE_ENV.field,
  weatherHere: { grade: { contrast: 1.36, saturation: 0.9, warmth: -0.02 } },
  air: { visibility: 16000, hazeHeight: 800 },
  clouds: { cover: 0.5, deck: 1 },
  terrain: { ...PLACE_ENV.field.terrain, layers: PLACE_ENV.field.terrain.layers.map((layer) => (layer.from === 0 ? { ...layer, from: 1 } : layer)) },
  ground: { grass: 0x6a6a3c, dry: 0x8e7c52, soil: 0x5a4a36, rock: 0x7a7870, wear: 0.3, paths: PLACE_ENV.field.ground.paths, worn: [] },
  grass: { height: [0.2, 0.45], grazed: 0.2, kept: 0.1, dry: 0.85, flowers: 0, flowerColours: [] },
  trees: [
    { kind: 'shrub', count: 14, from: 40, to: 200, clump: 0.85 },
    { kind: 'pine', count: 40, from: 62, to: 240, clump: 0.85 },
    { kind: 'pine', count: 360, from: 240, to: 700, clump: 0.9 },
    { kind: 'pine', count: 1800, from: 650, to: 2600, clump: 0.97 },
  ],
  woods: { cover: 0.45, colour: 0x2c3a2c },
  drift: [{ kind: 'litter', share: 0.5, colours: [0x8e7c52, 0x6a5a3a] }],
};

// The Catalaunian Plains (20 June 451; OPEN_PLAINS.catalaunian): the chalk downs of Champagne at midsummer, open and
// treeless where the armies met, the grass in seed and going gold with poppies and cornflower in it, woods along
// the far valleys. The fight was for rising ground (Jordanes, Getica 38: the field rose to a ridge both sides
// raced for), so the downs roll under the armies too, about a metre and a half over the floor, and more beyond.
// The battle was joined about the ninth hour (Jordanes): mid-afternoon, the sun high to the left of the fight as it
// is first watched, under fair-weather cumulus. (The sun's height at that hour and latitude is about 45 degrees.)
PLACE_ENV.catalaunian = {
  weather: 'clear',
  sun: { azimuth: -2.5, elevation: 44 },
  air: { visibility: 28000, hazeHeight: 900 },
  clouds: { cover: 0.4 },
  terrain: {
    seed: 83,
    layers: [
      { from: 0, full: 110, height: 3.0, length: 120, shape: 'roll' },
      { from: 0, full: 15, height: 0.16, length: 6, shape: 'roll' },
      { from: 160, full: 800, height: 30, length: 760, shape: 'roll' },
      { from: 1400, full: 4200, height: 110, length: 2800, shape: 'ridge' },
    ],
  },
  // Chalk grassland, ungrazed that summer: thin pale soil with flint in it where it shows.
  ground: { grass: 0x4e642c, dry: 0x9a9048, soil: 0x8e8468, rock: 0xb4b0a2, wear: 0.08, paths: [{ points: [[-170, -20], [-60, -6], [0, 2], [70, 5], [180, 18]], width: 1.6, by: 0.6 }], worn: [] },
  grass: { height: [0.35, 0.8], grazed: 0.15, kept: 0.12, dry: 0.55, flowers: 0.07, flowerColours: [0xc8322a, 0xf2efe0, 0x4a62c0, 0xe8c83a] },
  rocks: [{ count: 8, from: 30, to: 220, clump: 0.3, size: [0.2, 0.6] }, { count: 200, from: 0, to: 80, clump: 0.4, size: [0.03, 0.09] }],
  trees: [
    { kind: 'dock', count: 20, from: 14, to: 120, clump: 0.5 },
    { kind: 'shrub', count: 22, from: 50, to: 220, clump: 0.8 },
    { kind: 'broadleaf', count: 18, from: 90, to: 260, clump: 0.9 },
    { kind: 'broadleaf', count: 380, from: 260, to: 800, clump: 0.95 },
    { kind: 'broadleaf', count: 2200, from: 700, to: 2600, clump: 0.98 },
    { kind: 'rosette', count: 120, from: 0, to: 70, clump: 0.5 },
  ],
  woods: { cover: 0.35, colour: 0x34502a },
  drift: [{ kind: 'motes', share: 0.6, colours: [0xf2ecd0] }, { kind: 'petals', share: 0.25, colours: [0xc8322a, 0xf2efe0] }, { kind: 'litter', share: 0.6, colours: [0xb0a060, 0x9a8a48] }],
};

// A dry upland plain (render.js buildPlain: the legion's what-if battle, and the story's river flats and village
// ground): short bunch grass gone to straw over pale earth, stones, a line of mountains far off. The fought ground
// is level here, as Sarhu's is and for the same reason: the story's scenes are set on it by hand (their figures and
// what lies about them stand at the floor's height), so the rolls begin a metre past the floor.
PLACE_ENV.plain = {
  weather: 'clear',
  sun: { azimuth: -2.4, elevation: 38 },
  air: { visibility: 34000, hazeHeight: 1000 },
  clouds: { cover: 0.3 },
  terrain: {
    seed: 97,
    layers: [
      { from: 1, full: 90, height: 1.8, length: 110, shape: 'roll' },
      { from: 1, full: 15, height: 0.14, length: 6, shape: 'roll' },
      { from: 220, full: 1200, height: 40, length: 1000, shape: 'roll' },
      { from: 2400, full: 6500, height: 620, length: 3600, shape: 'ridge' },
    ],
  },
  ground: { grass: 0x66702e, dry: 0x9c9250, soil: 0x86734c, rock: 0x6a6258, albedo: 0.25, cast: [1.06, 1.0, 0.9], wear: 0.45, paths: [{ points: [[-120, 10], [-30, 3], [0, 0], [40, -4], [130, -14]], width: 1.6, by: 0.8 }], worn: [] },
  grass: { height: [0.18, 0.4], grazed: 0.3, kept: 0.14, dry: 0.7, flowers: 0.01, flowerColours: [0xe8c83a], share: 0.7 },
  rocks: [{ count: 18, from: 20, to: 240, clump: 0.4, size: [0.25, 0.9] }, { count: 320, from: 0, to: 70, clump: 0.4, size: [0.03, 0.1] }],
  trees: [
    { kind: 'bunch', count: 500, from: 0, to: 100, clump: 0.5 },
    { kind: 'thorn', count: 60, from: 12, to: 160, clump: 0.5 },
    { kind: 'shrub', count: 26, from: 40, to: 260, clump: 0.8 },
    { kind: 'broadleaf', count: 40, from: 120, to: 600, clump: 0.9 },
  ],
  woods: { cover: 0.12, colour: 0x4a5a34 },
  drift: [{ kind: 'motes', share: 0.6, colours: [0xeadfc0] }, { kind: 'litter', share: 0.5, colours: [0xa89858, 0x8a7a48] }],
};

// Cerignola at dusk, 28 April 1503 (render.js buildCerignola): the foot of an Apulian slope, vines on their stakes and
// olives behind the Spanish line, the town on its hill beyond. The battle began an hour or so before sunset and was
// over in the dusk: the sun stands 8 degrees up, ahead and to the left of the fight as it is first watched, warm
// on the stone and the dust the horse raise. The fought ground is level: the Spanish ditch and its bank are cut
// across it (the level's works, drawn and stood on as they are dug), and the slope begins behind them.
PLACE_ENV.cerignola = {
  weather: 'clear',
  weatherHere: { grade: { contrast: 1.4, saturation: 1.05, warmth: 0.06, split: 0.14, bloom: 1.5 } },
  sun: { azimuth: -2.5, elevation: 8 },
  air: { visibility: 16000, hazeHeight: 800 },
  clouds: { cover: 0.3, deck: 1 },
  other: { than: 'clear', sun: { azimuth: -2.5, elevation: 30 }, clouds: { cover: 0.4 } },
  terrain: {
    seed: 109,
    layers: [
      { from: 1, full: 80, height: 2.6, length: 100, shape: 'roll' },
      { from: 1, full: 15, height: 0.14, length: 6, shape: 'roll' },
      { from: 150, full: 900, height: 44, length: 700, shape: 'roll' },
      { from: 1800, full: 5000, height: 240, length: 3000, shape: 'ridge' },
    ],
  },
  // Spring on the Tavoliere: the grass still green, the tilled earth between the vines red-brown and bare.
  ground: { grass: 0x55692e, dry: 0x8e8848, soil: 0x7e5e40, rock: 0xa89c84, wear: 0.4, paths: [{ points: [[-140, 6], [-40, 2], [0, 0], [30, -2]], width: 2.0, by: 0.8 }], worn: [] },
  grass: { height: [0.25, 0.55], grazed: 0.3, kept: 0.12, dry: 0.2, flowers: 0.06, flowerColours: [0xc8322a, 0xe8c83a, 0xf2efe0] },
  rocks: [{ count: 14, from: 20, to: 200, clump: 0.4, size: [0.2, 0.7] }, { count: 240, from: 0, to: 70, clump: 0.4, size: [0.03, 0.1] }],
  trees: [
    { kind: 'olive', count: 60, from: 20, to: 150, clump: 0.6 },
    { kind: 'olive', count: 500, from: 150, to: 700, clump: 0.8 },
    { kind: 'shrub', count: 20, from: 24, to: 160, clump: 0.7 },
    { kind: 'dock', count: 20, from: 13, to: 90, clump: 0.5 },
    { kind: 'broadleaf', count: 600, from: 600, to: 2400, clump: 0.95 },
    { kind: 'rosette', count: 100, from: 0, to: 60, clump: 0.5 },
  ],
  woods: { cover: 0.3, colour: 0x4a5a3a },
  drift: [{ kind: 'motes', share: 1, colours: [0xf6e2b8, 0xeed0a0] }, { kind: 'litter', share: 0.4, colours: [0x9a8a52, 0x7a6a3a] }],
};

// The field before the Last Gate (render.js buildLastGateField, lastgate.js): trodden wet earth between close woods
// in a cold dawn mist, the castle's gate behind the squad. The level brings its own mist (its foes come out of it);
// the place's own day is that mist with the sun barely up behind the wood. The floor is level: the gate, its wall
// and the standing water are the level's works, built and stood on at the floor's height.
PLACE_ENV.lastgate = {
  weather: 'mist',
  weatherHere: { grade: { contrast: 1.35, saturation: 0.8, warmth: -0.04, split: 0.1 } },
  sun: { azimuth: -0.7, elevation: 9 },
  air: { visibility: 12000, hazeHeight: 600 },
  clouds: { cover: 0.7 },
  meter: { sky: 0.7, frame: 0.05 },
  terrain: {
    seed: 127,
    layers: [
      { from: 1, full: 50, height: 1.0, length: 44, shape: 'roll' },
      { from: 1, full: 15, height: 0.16, length: 5, shape: 'roll' },
      { from: 80, full: 600, height: 60, length: 520, shape: 'ridge' },
      { from: 800, full: 3000, height: 260, length: 2200, shape: 'ridge' },
    ],
  },
  ground: { grass: 0x3c5228, dry: 0x70683a, soil: 0x443828, rock: 0x6a6860, wear: 0.75, paths: [{ points: [[-12, 0], [10, 0.5], [40, -2], [110, 4]], width: 3.2, by: 0.95 }], worn: [{ x: -2, z: 0, rx: 14, rz: 9, turn: 0, by: 0.8 }] },
  grass: { height: [0.25, 0.6], grazed: 0.2, kept: 0.1, dry: 0.15, flowers: 0, flowerColours: [], share: 0.6 },
  rocks: [{ count: 20, from: 14, to: 120, clump: 0.5, size: [0.25, 1.0] }, { count: 260, from: 0, to: 60, clump: 0.5, size: [0.03, 0.12] }],
  trees: [
    { kind: 'bracken', count: 50, from: 12, to: 100, clump: 0.5 },
    { kind: 'dock', count: 40, from: 12, to: 90, clump: 0.5 },
    { kind: 'broadleaf', count: 240, from: 22, to: 110, clump: 0.5 },
    { kind: 'pine', count: 120, from: 26, to: 120, clump: 0.5 },
    { kind: 'shrub', count: 40, from: 20, to: 110, clump: 0.5 },
    { kind: 'broadleaf', count: 500, from: 110, to: 520, clump: 0.6 },
    { kind: 'pine', count: 1800, from: 480, to: 2400, clump: 0.6 },
  ],
  woods: { cover: 0.85, colour: 0x283c26 },
  drift: [{ kind: 'leaves', share: 0.5, colours: [0x6a5a2a, 0x7a6a3a, 0x5a4a22] }, { kind: 'litter', share: 0.6, colours: [0x6a5a2a, 0x5a4a22] }],
};

// The low hills north of Canton in late May (props/pearlriver.js: Canton's heights, 25 May 1841, and Sanyuanli's paddies,
// 30 May): subtropical South China at 23 degrees north, a few weeks before the summer solstice. Rounded hills of red
// laterite under grass and scrub, the White Cloud hills (Baiyun Shan, some 380 m) beyond, banyan, camphor and bamboo
// about the villages. A hot humid forenoon: the sun already high (about 60 degrees at ten in the morning: approximate),
// the air thick with water, so the far hills go grey-green at a few kilometres and the near ones keep their colour;
// cumulus building. The fight stands on the land as it lies, gently (as on Sengoku's, where these levels were fought
// before). Sanyuanli's storm is the level's (scenarios.js SANYUANLI_WEATHER `env`: the open air's rain).
PLACE_ENV.pearlRiver = {
  weather: 'clear',
  weatherHere: { grade: { contrast: 1.32, saturation: 1.04, warmth: 0.02, split: 0.08, bloom: 1.3 } },
  sun: { azimuth: -2.2, elevation: 58 },
  air: { visibility: 9000, hazeHeight: 800 },
  clouds: { cover: 0.38 },
  terrain: {
    seed: 141,
    layers: [
      { from: 0, full: 50, height: 1.0, length: 44, shape: 'roll' },
      { from: 0, full: 15, height: 0.14, length: 6, shape: 'roll' },
      { from: 60, full: 320, height: 34, length: 240, shape: 'roll' },
      { from: 700, full: 2600, height: 330, length: 1800, shape: 'roll' },
    ],
  },
  // Red earth (laterite) where the grass is worn through; wet green grass and scrub elsewhere.
  ground: {
    grass: 0x3c6a24, dry: 0x7a8a3a, soil: 0x9a4a2c, rock: 0x8a5a44, wear: 0.28, cast: [1.06, 0.98, 0.92],
    paths: [{ points: [[-140, 30], [-40, 8], [0, 2], [60, -2], [160, -20]], width: 1.8, by: 0.85 }],
    worn: [{ x: 0, z: 0, rx: 18, rz: 8, turn: 0, by: 0.45 }],
  },
  grass: { height: [0.3, 0.75], grazed: 0.25, kept: 0.14, dry: 0.06, flowers: 0.02, flowerColours: [0xf2efe0, 0xe8c83a] },
  rocks: [{ count: 10, from: 24, to: 200, clump: 0.5, size: [0.2, 0.6] }, { count: 160, from: 0, to: 60, clump: 0.4, size: [0.03, 0.09] }],
  trees: [
    { kind: 'rosette', count: 120, from: 0, to: 60, clump: 0.5 },
    { kind: 'dock', count: 40, from: 14, to: 90, clump: 0.6 },
    { kind: 'shrub', count: 60, from: 22, to: 200, clump: 0.7 },
    { kind: 'bamboo', count: 50, from: 30, to: 160, clump: 0.85 },
    { kind: 'banyan', count: 10, from: 34, to: 160, clump: 0.7 },
    { kind: 'camphor', count: 30, from: 40, to: 300, clump: 0.8 },
    { kind: 'camphor', count: 700, from: 300, to: 1600, clump: 0.95 },
    { kind: 'shrub', count: 600, from: 200, to: 1200, clump: 0.9 },
  ],
  woods: { cover: 0.45, colour: 0x2e5426 },
  drift: [{ kind: 'motes', share: 0.6, colours: [0xf2ecd0] }],
};
