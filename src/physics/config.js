// Tuning: every physical constant of the fight world, with what it is set
// against. The simulation reads these; nothing else defines its numbers.

export const WORLD = {
  gravity: 9.81,
  substeps: 8,
  // Footwork with worn joints (body.joints 0): this share of a young man's.
  jointFootwork: 0.55,
  // Half the inside of a 20 ft ring (6.1 m), less a margin for the ropes.
  ringHalf: 2.85,
  gloveRadius: 0.065,
  teamSpacing: 1.1, // m between team-mates at the start of a team fight
  teamRowSpacing: 0.9, // m between rows of a side too big to stand abreast
  sidestepShare: 0.7, // sidestep speed as a share of footwork speed
  // A clean power shot lands at about this share of the limb's top speed.
  threatSpeedShare: 0.6,
  // Fists, gloved and bare. A 10 oz glove spreads a punch over ~11 ms; a
  // bare fist lands sooner on a smaller, harder knuckle — peak force some
  // 20–40% higher for the same impulse — so skin splits, and the hand's own
  // bones break at a lower load (the boxer's fracture of street fights).
  fists: {
    gloved: { radius: 0.065, contactSeconds: 0.011, handFracture: 1, cutForce: Infinity },
    bare: { radius: 0.042, contactSeconds: 0.008, handFracture: 0.9, cutForce: 2100 },
  },
  // Things worn that come off: a headset is knocked away by the first clean
  // shot to the head (or when its wearer goes down). Free, it flies with the
  // head's new speed and the blow's direction, tumbles, and settles on the floor.
  // cutHeadDeltaV: how hard a crest cut away flies, as if the head had been knocked this hard (m/s).
  props: { radius: 0.06, cutHeadDeltaV: 1.5, flySpeedPerHeadDeltaV: 1.6, flyBase: 1.2, flyUp: 1.5, restitution: 0.35, slide: 0.75, spinMin: 8, spinRange: 8 },
  contactStep: 0.012, // m a strike contact may separate per substep
  // Both hands on a weapon turn it this much more stiffly than one wrist.
  twoHandWrist: 1.7,
  // Wrists turn a weapon no faster than this (rad/s): real cuts peak near 20–30.
  weaponTurnLimit: 25,
  // And a weapon heavier in the swing turns slower (physics.js turnLimit): its peak turn about the hand falls with its
  // moment of inertia there, as (inertia / I)^power, from `rate` (rad/s) at `inertia` (kg·m²) — a swung implement's
  // speed falls as I^-0.27 above ~0.03 kg·m², whatever its mass at the same I (Cross & Bower 2006, J. Sports Sci. 24:
  // 23-30: rods swung by men; 0.25 for softball bats, 0.26 for golf clubs). Anchored on a sabre's blade (I ~0.1 about the
  // hand: the dao, the sabre), which turns at ~20 rad/s at its blows here and puts its tip at ~18-20 m/s with the hand's
  // speed, as elite sabre fencers' tips do (17.5-19.5 m/s, 240 fps video of the vertical cut, Emerging Investigators
  // 21-230, 2022). A longsword then peaks at ~17 rad/s, a mace ~11, a naginata ~10, a guandao ~9, a war hammer or a
  // kanabo ~8, a langxian ~6: the polearm's long lever no longer outruns the sword's tip (it was ~15 rad/s for all,
  // the spring's pace, the inertia not counted: a guandao's tip at 24-32 m/s, its blows at 240-340 J, 2026-11-11).
  // `slowest`: the least pace (a share of the move's own) a stroke so held back runs at (physics.js updateWeapon turnPace).
  weaponTurn: { rate: 20, inertia: 0.1, power: 0.27, slowest: 0.3 },
  // A blade fending off a strike drives out this far (share of the line to the strike) past where they meet.
  fendDrive: 0.25,
  // Where along it a blade meets a strike it is set across (share of its
  // length from the hand): the first blade by its middle; the off hand's
  // short one (two blades) further out, its hand kept off the line the
  // strike comes in on (the wakizashi is half a katana: met by its middle,
  // the hand would be a hand's breadth from the incoming edge).
  meetAlong: 0.45, offMeetAlong: 0.7,
  gripStep: 0.006, // m the off hand is drawn onto a two-handed grip per substep
  // A polearm's front hand slides along the shaft: no closer to the rear
  // hand than this share of its usual spacing, and this far short of the head (m).
  grip: { shortest: 0.4, headClear: 0.08 },
  // The hand that changes its hold to the half-sword (weapons.js `halfSword`) or back takes it again once it is within `retake`
  // m of its new place on the weapon (a hand's width: closed round the blade there); till then it is off the weapon, reaching
  // for that place by its own arm, and the sword is in the one hand (physics.js updateWeapon). How long the change takes is
  // the arm's own speed, not a set time.
  halfGrip: { retake: 0.1 },
  // A weapon's haft, from the hands out to where its head strikes from (`strikeFrom`): wood (or an iron-bound
  // shaft) that meets a man who has come inside the head, or that the head carries past him. It strikes as
  // any part of a rigid weapon does, at its own speed (the line from the hand's to the tip's: slow near the
  // hands, the swing's ω × r) and its own effective mass there (weapons.js effectiveMassAt), so the head is
  // the hardest place by the physics, not by a factor. What it adds is only its profile: round wood, no edge
  // and no point, the staff's (`blunt` and `contactSeconds`, WEAPONS.staff), no head's weight to drive a blow
  // through plate (no `crush`). `from` (m beyond the main hand): the fist round the grip is its own striker;
  // `shortest` (m): a hilt shorter than this (a sword's, a knife's: the grip is in the hand) is no haft;
  // `radius` (m): a spear or polearm shaft of ~3.5 cm, never thicker than the head.
  // `slides`: a haft meeting him moving along its length by more than this share (cosine) of its speed
  // there (a thrust going on past an arm) slides on, and the head can still land; met across, it stops the stroke.
  haft: { from: 0.1, shortest: 0.25, radius: 0.017, blunt: 1, contactSeconds: 0.007, slides: 0.5 },
  contactRange: 2.6, // m between hips beyond which two fighters cannot touch
  // A big fight looks for near pairs once a step, out to this much beyond
  // contactRange (more than two men can close in one step), and checks the
  // exact distance each substep.
  contactMargin: 0.6,
  bodyReach: 1.3, // m from the hips that any part of a body (standing or lying) can be
  // A strike from more than this far off the defender's facing (rad) is
  // unseen; the head moves this much further for it.
  blindsideAngle: Math.PI / 3,
  blindsideFactor: 1.6,
  // A head locked to the trunk (a jousting helm bolted to the breast): he
  // sees out of the sight's slit only `sight` rad either side of his facing
  // (a blow from further round comes unseen: not answered, and blindsiding),
  // turns his body to follow his man at `turn` of the usual rate (the eyes
  // and head lead a turn, and his cannot), and with no style of his own to
  // say, the head sits for a trunk leaning `restLean` rad.
  headLock: { sight: Math.PI / 5, turn: 0.55, restLean: 0.12 },
  // Head movement in range: how far past both reaches it starts (m), how
  // quickly it eases in (/s), its rhythm (Hz), its side-to-side size as a
  // share of height (~8 cm on a 1.8 m boxer) and the knee bend as it crosses.
  // Slip and roll targets, as shares of height.
  headMovement: { slip: { across: 0.14, down: 0.06 }, roll: { across: 0.14, down: 0.04 } },
  weave: { range: 0.35, easeRate: 4, hz: 0.75, size: 0.045, kneeDip: 0.03 },
  // Each muscle group is a spring-damper towards its target: natural
  // frequency ω (rad/s) and damping ratio ζ. Below ζ = 1 a part overshoots a
  // little and settles, which is what inertia looks like; the force cap from
  // the muscle bounds it, so a heavy, weak part lags and a light, strong one
  // snaps. Hands are stiff so the cap, not the spring, sets punch speed.
  motor: {
    hand: { omega: 60, zeta: 0.6 },
    elbow: { omega: 34, zeta: 0.75 },
    // The neck holds the head steady and on the opponent (stiff, well
    // damped: it does not bob); a blow still snaps it back before the
    // reflex delay is up.
    head: { omega: 20, zeta: 0.85 },
    trunk: { omega: 13, zeta: 0.5 },
    pelvis: { omega: 12, zeta: 0.5 },
    knee: { omega: 22, zeta: 0.7 },
    foot: { omega: 36, zeta: 0.9 },
  },
  // Muscles react to a blow after a reflex delay (~60–90 ms for a startle
  // response; less when braced), then ramp back to full force. Until then
  // only passive tone holds (the floor): the share of force a relaxed
  // muscle and its tendons still give.
  reflex: { latency: 0.095, trainedSaving: 0.03, bracedSaving: 0.035, ramp: 0.14, floor: 0.12 },
  // Per-second velocity damping: joints and tissue lose energy; a limp body
  // less so, which is why it falls rather than sinks.
  damping: { up: 0.8, down: 0.5 },
  groundFriction: 14,
  braceCompliance: 5e-4, // m/N: torso braces give a little so the trunk can twist
  diagonalCompliance: 3e-3,
  // Joint limits for the ragdoll: knees bend only forward; the head stays
  // within this angle of the trunk's axis; elbows and knees cannot fold flat.
  headCone: 1.2,
  // The spine's twist: how far the hips may turn against the shoulders
  // about the trunk (rad). Without it a limp body's hips spin round under
  // its chest and the legs turn inside out.
  spineTwist: 1.3,
  // A body down and limp is a ragdoll: no muscle drive, only the tone of
  // relaxed muscle damping how its parts move against each other (per s),
  // its ligaments' tighter range (cones in rad), its limbs kept out of its
  // own trunk (share of trunk radius), and rest once it lies still.
  ragdoll: {
    toneDamping: 7, spineTwist: 0.8, hipCone: 2.0, headCone: 0.9, shoulderCone: 2.8, bodyClearance: 0.85,
    sleepSpeed: 0.12, sleepSeconds: 0.25, hingeSlack: 0.03,
    // A part coming to rest against a limit slower than this (m/s) is
    // stopped there, all of it near rest, less the faster it comes; a blow
    // faster than it is only repositioned (physics.js stopAtLimits).
    restAgainst: 0.5,
  },
  minFold: { arm: 0.13, leg: 0.16 },
  // Held firmly: up to this far corrected per substep (more is stable now
  // that corrections are shared by mass).
  limitStep: 0.006, // m
  limitStepLimp: 0.03, // m: firmer corrections inject speed of their own
  // The stance on the floor: how fast he turns to face (per s), how fast the
  // stance follows hips pushed off it (per s), how near the arena's edge (m) it may stand.
  // Helmets (outfits.js HELMETS). `paddingStretch`: full padding (1) draws a
  // blow's contact out this many times longer again (an arming cap and liner
  // turn a ~3 ms steel-on-skull knock into ~10 ms). `glance`: on a fully
  // curved bowl, the share of a blow that skids off as it turns from square
  // to grazing; `slide`: the share of its twist that slides off instead of
  // turning the head. `glancedBelow`: a blow keeping less than this is told as glancing.
  helmet: { paddingStretch: 2.5, glance: 0.9, slide: 0.8, glancedBelow: 0.75 },
  // A rigid shell over the body (plate that turns a blade: `deflects`) does as a helmet does: a blow on it moves the whole
  // plate into what is worn under it, and that draws the blow's contact out (helmet.paddingStretch) where flexible armour
  // (brigandine's small plates, lamellar, mail) gives under the blow where it lands and keeps the weapon's own contact.
  // `padding`: the arming doublet under a harness, quilted fustian and linen ("How a Man Shall Be Armed", Hastings MS,
  // c. 1450), taken as a bascinet's arming cap (HELMETS.bascinet 0.65). A spear's 50-100 J jab stopped on a breastplate
  // then lands at ~2-3 kN spread over the chest, under what breaks a rib, as it did not in plate's surviving fights (the
  // harnessed man was beaten down or brought to the ground and stabbed in the gaps); a club's or a hammer's 100 J+ and a
  // couched charge still break them.
  shell: { padding: 0.65 },
  // What a blow's arms, body and horse are joined to the weapon by (physics.js blowPeak): the joints, a spring of this
  // stiffness (N/m). A braced arm's stiffness at the hand is ~0.3-3 kN/m (Mussa-Ivaldi, Hogan & Bizzi 1985; more with the
  // muscles set). 2.2 kN/m puts a two-handed spear thrust's push (~9 kg of arms and body behind the shaft, at the measured
  // mean 4.65 m/s) at the measured mean peak, ~0.66 kN (Milks, Champion, Cowper, Pope & Carr 2016: 362-1120 N).
  joints: { stiffness: 2200 },
  // A helmet knocked off by a blow (physics.js knockHelmetOff). The blow snaps the head along; the helmet, held on only by
  // what fastens it, is carried along with it or goes on alone: it slips with the head's speed change (headDeltaV) times
  // `catch` (where the blow lands on it), and its kinetic energy in that slip, ½·mass·(Δv·catch)² (J), against what its hold
  // takes up before it lets go (`holds`, J, by HELMETS `hold`: a chin strap; cords, a bevor or a mask tied on; a helm closed
  // round the head and riveted or laced to its gorget, or a harness), comes off or stays. `ease`: the one dial: every hold
  // divided by it (2: helmets come off twice as easily in energy; 0: never). `catch` by the contact's height on the head
  // (h: −1 the chin, 0 the brow's level, 1 the crown): `base` anywhere; up to `rim` more where the blow catches the
  // rim or brim (h near `rimAt`, within `rimWidth`); less above it, a blow on the crown driving the bowl down onto the
  // head (`seat` per unit of height above the rim); a blow from below (h < 0) lifts it by `lift` per unit of depth.
  // A helmet is made and strapped for its weight (a heavier bowl sits deeper, its strap stouter): its hold grows with its
  // mass as (mass / `refKg`)^`fit`, a little slower than the load does, so a heavy helmet still comes off a little sooner.
  // Calibrated by tools/helmet-off.js: knockouts by heavy head blows take an open helmet off about half the time, a
  // half-enclosed one about a fifth, an enclosed one almost never (10 seeds, 2026-11-04: open 49.8% of 2647 knockouts,
  // half 19.4% of 1802, enclosed 0.2% of 1688). Again after the brain's share through a rigid shell (physics.js
  // brainShare) left far fewer knockouts through a helmet, and only the hardest blows (6 seeds, 2026-11-11): open 14 J,
  // was 6.6 (the median slip of its knockouts, ~50% of 105; it was 72%); half-enclosed none knocked out in 6 seeds, its
  // hold left at 31; enclosed 0% of 16 at 100.
  helmetOff: { ease: 1, holds: { open: 14, half: 31, enclosed: 100 }, refKg: 2, fit: 0.9, catch: { base: 1, rim: 0.6, rimAt: 0.3, rimWidth: 0.25, seat: 0.8, lift: 0.3 } },
  // Dazed: a head blow past `from` of the chin (short of a knockdown) leaves
  // him dazed for `minSeconds`–`maxSeconds` by how near the knockdown it
  // came: slower to react (`reaction` s), his muscles at (1 − `strength`),
  // covering up, reeling sooner (`staggerMore`× the blow), the head lolling.
  daze: { from: 0.5, minSeconds: 1.5, maxSeconds: 6, reaction: 0.2, strength: 0.3, staggerMore: 0.5, sway: 0.03 },
  // A strike thrown at a place is aimed at a man of the other side standing within this (m) of it.
  aimedAtWithin: 0.7,
  // A man who is no enemy (a civilian, a team-mate, one lying out) counts this much (m) further off when the player aims at a place: an enemy there is struck first.
  aimedAtOthers: 0.2,
  footing: { turnRate: 6, followPushed: 2.5, edgeMargin: 0.3 },
  // A drop edge (an arena's `drop`: a subway platform over the track bed):
  // hips more than `footing` m past it and his feet are gone from under him;
  // hips below `outBelow` (m, the platform's top at 0; a man lying on the
  // track bed has them at about −1.1) and he is down on the tracks, out.
  drop: { footing: 0.12, outBelow: -0.45 },
  joint: {
    hipCone: 2.4, // rad from straight down: room for a head kick, not the splits
    // How far the upper arm can point behind the trunk's coronal plane (rad), by its elevation (joints.js
    // shoulderBehindLimit): hanging, the shoulder's extension (~50-60 degrees in a man, clinical goniometry); out at the
    // side, horizontal abduction behind the back (~30-45 degrees); raised overhead, little (the arm is near the end of
    // its flexion there). Every standing body is held to it (physics.js holdShoulder), so no grip, blow or swing carries
    // an arm round behind the back further than the joint goes. A build with other shoulders (an ape's) gives its own
    // (`inputs.build.shoulder`, joints.js shoulderRangeOf).
    shoulder: { hanging: 1.0, level: 0.7, overhead: 0.26 },
    // Forced this far past its range in an instant, a joint breaks.
    breakAngle: 0.8, // rad past the limit
    // The neck is braced by the whole shoulder girdle: it takes far more.
    breakAngles: { neck: 1.5 },
    straightAllowance: 0.01, // m a hinge may pass straight before it is held
    // ...held there: rad·s of strain past the break angle before it gives,
    // and how fast strain leaks away (per s) once the joint is back in range.
    strainToBreak: 0.05,
    strainLeak: 6,
    // A leg or neck broken: down this long (s) at most before he is out.
    brokenDownSeconds: 2,
  },
  // Turning a limb about its own length (src/joints.js). The way an elbow or
  // knee bends is set by how far the shoulder or hip has turned the upper
  // bone, measured from the rig's bind pose swung to where the bone points
  // (rad, inward = the forearm or shin across the body). The shoulder: hanging,
  // ~70° in from the hand-forward neutral plus the hand behind the back, ~90°
  // out (forearm bent back past the side is out of reach); raised, its range
  // opens until little is (Codman's paradox: an arm overhead reaches its hand
  // behind the head or before the face). Elevation (rad above the trunk's
  // across) sets it, `low` at and below `lowAt`, `high` at and above `highAt`.
  // The hip turns the knee ~45° out (the shin across, as sitting
  // cross-legged) and ~40° in (the foot out), whatever the thigh does, and a
  // bent knee lets the shin turn ~30° more each way on the thigh. Resistance
  // starts `softBand` short of a limit and is full at it; strain past it
  // breaks the elbow or knee (joint.breakAngle). Bent less than `from`, a
  // limb has no defined twist. `wristBack`: the most a weapon can point back
  // along the forearm that holds it (~80° flexion beyond the grip's right
  // angle, rounded up for the handle's angle in the fist).
  limbTwist: {
    arm: { low: { inward: 1.95, outward: 1.55 }, high: { inward: 2.8, outward: 2.6 }, lowAt: -0.8, highAt: 0.8 },
    leg: { low: { inward: 1.3, outward: 1.2 }, high: { inward: 1.3, outward: 1.2 }, lowAt: -0.8, highAt: 0.8 },
    softBand: 0.35,
    // On his feet, his muscles hold a limb in range and the band where the
    // ligaments resist is this narrow (rad): a swing goes as it is thrown.
    standingBand: 0.05,
    // Of a turn out of range, the share taken off each substep (all of it, at
    // the limit, within a few substeps: a firm stop without ringing); past the
    // limit, turned back at this many rad/s per rad over, up to `restoreMax` rad/s.
    resistShare: 0.3,
    // A limp limb left past its limit is turned back this far (rad) a
    // substep (~1 rad/s, as a limb sags back): faster fought the trunk and floor.
    limpHold: 0.002,
    // Strain counts while the limb is still being wrenched out past its limit
    // faster than this (m/s at the hand or foot: a wrench, not a body
    // settling onto a folded limb), not while it lies there.
    wrenchSpeed: 1,
    // A turn breaks this much (rad) further past its limit than a hinge
    // does (joint.breakAngle): the measured turn of a limb folded under a
    // falling body reads up to ~1 rad past its limit without anything giving.
    breakFurther: 0.8,
    restoreRate: 2,
    restoreMax: 0.6,
    from: 0.35,
    // An upper bone pointing within ~45° of straight up from where it hangs
    // (cos of that) has no defined turn: the swing from hanging is singular there.
    reversed: 0.7,
    wristBack: 2.6,
  },
  // Footwork: a planted foot stays put until the stance has drifted this far
  // from it, then steps; one foot at a time.
  step: { threshold: 0.11, seconds: 0.17, lift: 0.05, lead: 0.5 },
  // Footwork speed and how quickly it can change (m/s, m/s²), for a body
  // whose leg drive is typical (legStrengthTypical × its weight); stronger
  // or weaker legs scale both.
  // Boxers move explosively (push-offs of ~8 m/s²), so the trunk visibly
  // lags a step in and sways past the stance when it stops.
  footSpeed: 1.2,
  footAcceleration: 8,
  // - footQuickness: the share of the leg muscle's own speed (gait.js footworkQuickness: fast fibres, bulk, age, the
  //   armour's hold on the joints) that the footwork takes, beside its strength for the weight. 0.5 (was 0: strength
  //   alone, so a lean, fast-fibred man stepped as a strong slow one; 1, his whole sprint's share, slowed every armoured
  //   man by a fifth more): the user's call, 2026-11-09. A step is short, more force than speed; a sprint is speed.
  //   `quicknessTypical`: the leg's quickness that footSpeed was set for, the median of the cast's presets (0.84), so a
  //   typical man steps as before and only the quicker and the slower part from him.
  footQuickness: 0.5,
  quicknessTypical: 0.84,
  legStrengthTypical: 0.8,
  // An impact's contact lasts about this long through a 10–12 oz glove;
  // peak force ≈ (π/2)·impulse / contact time for a half-sine pulse.
  contactSeconds: 0.011,
  restitution: 0.1,
  // How much momentum a blow hands to what it hits, as a restitution: higher
  // than the damage figure above, because the glove and flesh cushion the
  // tissue's strain more than they cushion the push. Raised for a sharper,
  // more visible knockback; damage still uses the cushioned figure.
  transferRestitution: 0.6,
  // A weapon's blow, by what meets the body: a hard blunt head rebounds and
  // shoves (`blunt`); an edge or a point sinks in and does not bounce off
  // (`edge`: a perfectly inelastic contact), so a cut hands over less
  // momentum than a club. Mixed by the blow's blunt and cut-and-pierce shares.
  // A body is no hard ball: flesh, clothing and padding soak a club's rebound, so even a blunt head hands over little more than its momentum.
  weaponTransferRestitution: { blunt: 0.2, edge: 0 },
  // An edge or point that goes in keeps going: the tissue's resistance, not
  // the blade's whole momentum, is what pushes the man. Of the momentum an
  // edge would hand over, this share is spent cutting (scaled by how much of
  // the blow's energy went into the cut or the stab, against armour that
  // stopped it): a sword barely moves a man; a club, whose blow is all blunt,
  // shoves him.
  edgeCarriesOn: 0.85,
  // Poise: armour against being moved by a blow. Its weight is more mass to
  // shift (already in the body's mass); its rigid shell and padding spread
  // the blow over the whole trunk and into braced legs, so the same momentum
  // knocks him less and staggers him less. Poise = 1 + `mass` × (armour kg ÷
  // body kg) + `shell` × (its blunt protection on the trunk); the push his
  // legs must take and a blow's stagger are divided by it. What he carries
  // that is not armour (a flamethrower's tanks, `outfit.packKg`; an exoframe's
  // frame or a robot's battery, its kit's `carriedShare`) counts at `carried`.
  // `mass` 8.6 and `shell` 4.75 (were 2.5 and 2.5) after the armour was made
  // 0.55 of its old weight: armour's poise ~1.9 times what it was (2.5 × 1.9
  // ÷ 0.55 ≈ 8.6 a share; 2.5 × 1.9 = 4.75), loads' as it was.
  poise: { mass: 8.6, shell: 4.75, carried: 2.5 },
  // Skill: how precisely a fighter places his blows (0..1), apart from his
  // body. 0.5 is an ordinary trained man and fights as before: above it the
  // scatter he has (a wild swinger's, a heavy weapon's) narrows, to none at 1;
  // below it a novice's error is added, up to `aimError` (m, each way) at 0,
  // by what he strikes with: points (spear, rapier) need precision most. A
  // gun's or a bow's spread scales by 1 ± `gunSpread` × (0.5 − skill).
  // Skill (0 to 1, an ordinary man 0.5): `aimError` (m) a novice's blows go
  // off the mark at 0; `gunSpread` widens a novice's shots and narrows a
  // master's; `edgeTilt` [least, most] (rad) a novice's blade is turned off
  // true in the stroke at 0 (cos² of it bites; the rest lands as the flat,
  // `flatBlunt` of it as a blow); gaps in armour are found × (0.5 + skill);
  // `draw`: a master draws the edge through and drives the point straight,
  // the cut and the stab biting × (1 + draw) at 1, × (1 − draw) at 0.
  // `artScatter`: a weapon art is laid on its mark with care (measured to his distance, made with his blood up): its scatter × this.
  // `fightScatter`: the share of a novice's error at the point that every man keeps, a master too: his man moves, ducks and
  // turns in the instant the thrust travels, so no point lands on the very spot it was laid for (0.3: ±3 cm; was none at
  // skill 1, and every master's thrust found the middle of the breastplate: the user's call, 2026-11-09). An edge or a
  // head, swung through its arc, is laid as before.
  // `holdAngle` (rad): how true an ordinary trained man (skill 0.5; none at 1, skillScatter's narrowing) holds a weapon's
  // line as he lays its point: ~0.6°, so the point is off ~1 cm a sword's length out of his hand, ~2 cm on a naginata's or a
  // heavy spear's, ~3.5 cm on a pike's (physics.js throwPunch `wander`: a gap is ~5 cm, BLADES.gaps.size). The
  // hold's angular error, not the hand's place, is what a lever magnifies: a held aim's angular wobble is of this order
  // standing still (a rifle's aim point wanders ~1-5 mrad in trained shooters' holds: Mononen, Konttinen, Viitasalo &
  // Era 2007, Scand. J. Med. Sci. Sports 17: 180-185), several times that in a moving thrust (an estimate: no measure of
  // a thrust's held angle found). Against what it was (none for any weapon under 3.2 kg), an ordinary man's sword finds a
  // gap a sixth less often (5 / (5 + 1)), a naginata's a quarter less, a pike's two fifths less.
  skill: { aimError: { hand: 0.04, blunt: 0.08, blade: 0.07, point: 0.1 }, holdAngle: 0.01, fightScatter: 0.3, gunSpread: 1.6, edgeTilt: [0.9, 1.5], flatBlunt: 0.5, draw: 0.25, artScatter: 0.6 },
  rotationLead: 0.45,
  // Stamina regained per second at rest, times aerobic fitness: a fit boxer
  // holds most of it through a round; an unfit one empties in about a minute. 0.06 (was 0.07): a bar back in ~17 s, not 14. Still
  // quick: the bar is the fast-burn reserve, whose real recovery takes minutes (critical-power models' W' recovery), and the
  // game's rounds are short; a little slower is the first step towards that, set so the fights' pace is moved only a little.
  staminaRecovery: 0.06,
  // A side come to the field worn (a level's `formation[corner].worn`, 0..1: a long march, thirst, a night without sleep):
  // each man starts with `stamina` × worn of his bar gone, gets back his wind at (1 - `recovery` × worn) of the usual
  // (physics/heat.js heatRecovery: dehydrated by a few per cent of his weight, a man's endurance falls by a fifth to a third,
  // Cheuvront and Kenefick, "Dehydration: physiology, assessment, and performance effects", 2014), and is `reaction` × worn s
  // slower to see a blow coming (ai.js: a night without sleep slows reaction by about a third, Lim and Dinges, 2008).
  // Nothing else: what he does with what is left is his.
  worn: { stamina: 0.6, recovery: 0.5, reaction: 0.06 },
  // A side taken by surprise (a level's `formation[corner].surprised`, s: a night attack, a camp asleep): each of its men
  // wakes to the fight some time within that many seconds of its start (spread over them by their order, no draw), or at
  // once when struck or when an enemy comes within `near` m of him; till then he does not think, standing where he was
  // (ai.js thinkAll). Kira's household at the rōnin's night attack, the Hungarian camp at Mohi before dawn.
  surprise: { near: 4 },
  // Body heat (physics/heat.js; fighter.heat.core, °C). Work warms him and his kit and the air decide how fast it goes:
  // - core: where a man starts and where he is held at rest (37 °C; the body sheds or keeps heat to stay there, so he never
  //   cools below it here).
  // - heatCapacity: J per kg of body per °C, the body's mean (3.47 kJ/kg/K, the figure used in every heat-balance model):
  //   an 80 kg man takes ~280 kJ to warm one degree.
  // - restWatts: his resting metabolism per kg of body (~1.2 W/kg: ~95 W for 80 kg); all of it heat.
  // - staminaJoules: the metabolic energy a whole bar of stamina is, at aerobic 1: his recovery (staminaRecovery 0.07/s) taken as
  //   a trained man's oxygen ceiling (~4 L/min of O2, ~1.4 kW) less his resting ~0.1 kW: 1.3 kW / 0.07 per s. What he draws
  //   costs this × his aerobic (costs are divided by it: a fitter man draws less of his bar for the same work, not less energy).
  // - efficiency: the share of metabolic energy that becomes work, the rest heat (~20-25%: metabolic heat ~4× the mechanical work).
  // - walk, run: the metabolic cost of moving his own body, J per kg per m (net cost of transport: ~2 walking, ~4 running,
  //   Margaria's 1 kcal/kg/km), the run from `runFrom` m/s; nothing below `still` m/s (shuffling on the spot is in the rest).
  //   Heat only: an unloaded man's walk costs no stamina (it is far under his aerobic ceiling); the player's sprint draws its own.
  // - armourPerKg: what each kg of armour (the kit's mass less any load carried on the back or in a pack) costs to move,
  //   in kg of body: plate is strapped to the limbs, which must be swung every stride, and Askew et al. 2012 (Proc. R. Soc. B,
  //   fifteenth-century harnesses on a treadmill) measured it 1.9× (walking) to 1.7× (running) a back-carried load of the same
  //   mass, and 2.1-2.3× the cost of moving unloaded. `carriedPerKg`: a load on the back or in a pack, at the plain rate
  //   (a flamethrower's tanks are not counted here: they already lower his aerobic, body.js `packed`). Its heat is reckoned in
  //   watts as above; its stamina on the game's own scale for moving a body, so a load costs what the same mass of body would:
  // - loadDraw: stamina a second (before his aerobic) for moving his own body's worth of load at `sprint` m/s, in proportion
  //   to his speed: the run's own cost (control.js CONTROL.run.staminaPerSecond, a sprint's), so 23 kg of plate (~44 kg of
  //   load at 1.9×) on an 85 kg man costs half as much again as the run itself, and a walk a few hundredths of that. Drawn
  //   at any pace, walk or (an AI's) run: his own body's walk costs nothing, the armour's does. Not in the player's sprint
  //   (run mode): CONTROL.run's cost was set against a man in plate already (winded in a little over a minute), and is not counted twice.
  // - area: body surface (m²) by the DuBois formula from his height and body mass; airInsulation (m²K/W): the still layer of
  //   air on the skin (~0.1, moving a little); clo (m²K/W per clo: 0.155). skin: his skin's temperature working hard (~35 °C).
  // - clothes: clo of ordinary clothes (shirt and trousers, a tunic: ~0.6); armour: clo over that from armour that covers
  //   (a full harness over its arming doublet ~2 clo in all; a quilted gambeson alone ~1.5 clo); a region counts as covered by
  //   the armour's own protection there (its blunt or cut, whichever more, 0..1: padding and plate both keep heat in), weighted by
  //   the region's share of the skin (`skin`: head ~9%, trunk ~36%, limbs the rest, the rule of nines).
  // - sweatFrom: core °C where sweating starts; sweatPerDegree: W of sweat evaporated per °C above it (~500-600 W/K, Nadel);
  //   sweatMost: the most a trained man sweats, as W of evaporation (~1.5 L/h × 2.43 kJ/g ≈ 1 kW).
  // - evapBlocked: the share of his sweat that covered skin cannot evaporate (plate is impermeable and the padding under it
  //   soaks; the harness is open at the joints and pumps some air: roughly two thirds is lost, as in heavy protective suits).
  // - The air: the vapour pressure gap between wet skin (at `skin`) and the air drives evaporation (Magnus formula for
  //   saturation). Evaporation runs at its full share in temperate air (`reference`: 20 °C, 50% humidity) and less in damp
  //   heat (a Jiangnan summer), more in dry air. Dry heat goes from skin to air, or the other way in air hotter than skin.
  // - strainFrom/limit: hyperthermia: from `strainFrom` °C (~38.5: heart rate drifts up, the oxygen ceiling falls) his
  //   recovery falls linearly to `recoveryAtLimit` of itself at `limit` (~40 °C, where men stop from heat exhaustion: González-
  //   Alonso et al. 1999); from `weakFrom` (39 °C) his muscles' drive falls to `strengthAtLimit` at the limit (central fatigue:
  //   voluntary force down ~10-20% at 40 °C, Nybo & Nielsen 2001), and no further past it.
  // - breath: armour that hampers breathing (Askew 2012 found the breastplate forced shallow, quick breaths): his recovery ×
  //   `breastplate` in a curved breastplate, × `closedHelm` behind a closed visor (air drawn through the sights and breaths).
  // - climates: each place's air ({ air °C, humidity 0..1 }) for the season its battle was fought in; `temperate` for anywhere
  //   not named (a ring, a hall, a town in spring).
  heat: {
    core: 37, heatCapacity: 3470, restWatts: 1.2, staminaJoules: 18600, efficiency: 0.2,
    walk: 2, run: 4, runFrom: 2.2, still: 0.2, armourPerKg: 1.9, carriedPerKg: 1, loadDraw: 0.02, sprint: 8,
    airInsulation: 0.1, clo: 0.155, skin: 35, clothes: 0.6, armour: 1.6,
    skinShare: { head: 0.09, trunk: 0.36, limb: 0.55 },
    sweatFrom: 36.8, sweatPerDegree: 550, sweatMost: 1000, evapBlocked: 0.65,
    reference: { air: 20, humidity: 0.5 },
    strainFrom: 38.5, weakFrom: 39, limit: 40, recoveryAtLimit: 0.4, strengthAtLimit: 0.8,
    breath: { breastplate: 0.95, closedHelm: 0.93 },
    climates: {
      temperate: { air: 18, humidity: 0.6 },
      // Harran, June 53 BC: the Mesopotamian summer, ~40 °C in the shade, dry.
      carrhae: { air: 40, humidity: 0.2 },
      // The Gobi in early summer (119 BC): hot days, dry air.
      mobei: { air: 30, humidity: 0.25 },
      // A water town of the lower Yangzi in summer: ~32 °C and close to saturated.
      jiangnan: { air: 32, humidity: 0.8 },
      // Cajamarca, November 1532: 2,750 m up in the Andes, mild.
      cajamarca: { air: 17, humidity: 0.55 },
      // Agincourt, 25 October 1415: cold rain on a ploughed field.
      agincourt: { air: 8, humidity: 0.95 },
      // Cerignola, Apulia, 28 April 1503; the Catalaunian plains, 20 June 451; Sarhu, Liaodong, April 1619.
      cerignola: { air: 22, humidity: 0.6 },
      catalaunian: { air: 25, humidity: 0.6 },
      sarhu: { air: 8, humidity: 0.5 },
      // The story's Liaodong battles (src/story/battles/06-08), on the Sarhu hills' scene in their own seasons. Modern normals
      // (China Meteorological Administration 1981-2010) less ~1 °C for the cold 1610s-20s of the Little Ice Age (Ge Quansheng et al.,
      // Chinese temperature reconstructions: the 1620s among the coldest decades of the millennium in eastern China):
      // - liaodong1618: the autumn watch (防秋, the 8th-9th months) by Fushun, late September: Fushun's September mean ~16 °C,
      //   October's ~8; a cool, damp autumn day.
      liaodong1618: { air: 12, humidity: 0.65 },
      // - abdali1619: 三月初五 (18 April 1619) in the hills of Xinbin, ~500 m up: Xinbin's April mean ~7 °C; the spring's late
      //   snow (the Ming columns held by it: zh.wikipedia 薩爾滸之戰), so colder: ~5 °C, the air damp with the thaw.
      abdali1619: { air: 5, humidity: 0.6 },
      // - hunriver1621: 天启元年三月十三 (~3 May 1621) by Shenyang: Shenyang's May mean ~17 °C, the first days of May ~15;
      //   a dry Liaodong spring (relative humidity ~50%).
      hunriver1621: { air: 14, humidity: 0.5 },
      // The arena in a Roman summer, sand under the sun.
      colosseum: { air: 30, humidity: 0.5 },
      // Story mode's Korea (src/story/battles): each the 1991-2020 normals of the nearest station (Wikipedia's climate
      // tables) less ~1 °C for the Little Ice Age's cold 1590s. Pyongyang, 8 February 1593: between January's mean
      // (-5.4 °C) and February's (-2.0), humidity ~67%; the Daedong was frozen hard enough to cross that night.
      pyongyang: { air: -4, humidity: 0.67 },
      // The occupied town's last night (the story's night escape), early February 1593, before the Ming storm: the night's own cold, not
      // the day's mean. Pyongyang's mean daily minimum (1991-2020) is -9.8 °C in January and -6.6 in February, about -8 in the first days
      // of February; less ~1 °C for the Little Ice Age: about -9 °C, its hours before dawn; the Daedong frozen hard. The air damper than
      // the day's ~67% as it cools toward its dew point: ~75%.
      pyongyangNight: { air: -9, humidity: 0.75 },
      // Byeokjegwan, north of Hanseong (Seoul), 27 February 1593: Seoul's February mean 0.7 °C, rising to ~2 by its end;
      // the paddies thawing to mud. Humidity ~55-60%.
      byeokjegwan: { air: 1, humidity: 0.6 },
      // Baxemboy before Fort Zeelandia (Tainan), May 1661: Tainan's May mean ~27 °C, the plum rains coming, humidity ~80%.
      coastFort: { air: 27, humidity: 0.8 },
      // The Order's walls: Rhodes in late September (mean ~23 °C) and Malta in August (~27 °C), dry, at dawn a little cooler.
      hospitallerFort: { air: 23, humidity: 0.6 },
      // Nanjing, 9 September 1659: Nanjing's September mean ~23 °C, its first days ~26, less ~1 °C for the Little Ice Age; humid.
      nanjing1659: { air: 25, humidity: 0.78 },
      // Ulsan, the siege of 29 January - 19 February 1598: Ulsan's January mean 2.4 °C (nights -1.8), humidity ~49%.
      ulsan: { air: 1, humidity: 0.5 },
      // Pavia, 24 February 1525, at first light: the Po valley's February (Pavia's mean ~4 °C, its dawns about freezing) less
      // ~1 °C for the cold 1520s; the river fog that hid the Imperials' advance, the air near saturated.
      pavia: { air: 2, humidity: 0.92 },
      // Otumba, 7 July 1520: ~2,350 m up in the Valley of Mexico in the rains (Mexico City's July mean ~17 °C, its days ~23),
      // a midday fight on the open plain.
      otumba: { air: 21, humidity: 0.6 },
      // The Mongol wars (scenarios.js MOHI, AIN_JALUT, TUMU): modern normals of the nearest station, the morning or the
      // afternoon each was fought in. Mohi, by the Sajó at dawn, 11 April 1241: Miskolc's April mean ~11 °C, a dawn colder,
      // ~8, damp by the river (~80%). Ain Jalut, the valley of Jezreel, 3 September 1260: Afula's September days ~33 °C, a
      // morning's ~29, humidity ~55%. Tumu, by Huailai, 1 September 1449: Huailai's late-August days ~27 °C on the dry
      // upland (~45%), the year's drought (no water in wells two zhang deep).
      mohi: { air: 8, humidity: 0.8 },
      ainJalut: { air: 29, humidity: 0.55 },
      tumu: { air: 27, humidity: 0.45 },
      // The Horns of Hattin, Lower Galilee, 4 July 1187: Tiberias below has July days of ~37 °C; on the plateau ~300 m up,
      // ~34 °C by the late morning, and dry (~35%) under the east wind; the Muslims fired the scrub upwind of the Franks.
      hattin: { air: 34, humidity: 0.35 },
      // Mi-Voie, between Josselin and Ploërmel, Brittany, 26 March 1351: Rennes's March mean ~8 °C, its afternoons ~12; damp.
      josselin: { air: 11, humidity: 0.75 },
      // Japan's battles (scenarios.js), each the nearest station's normals (JMA 1991-2020) less ~1 °C for the Little Ice Age
      // before the 1850s. Nagashino, Mikawa, 29 June 1575: the rainy season, Nagoya's late June ~24 °C, humidity ~80%.
      nagashino: { air: 23, humidity: 0.8 },
      // Edo, 30 January 1703, before dawn, snow lying: Tokyo's January nights ~1 °C, the coldest decades of the period colder.
      edo1703: { air: -2, humidity: 0.7 },
      // Kagoshima, 24 September 1877, at dawn: its September nights ~23 °C, humid.
      kagoshima1877: { air: 23, humidity: 0.8 },
    },
  },
  // The share of that he still gets in the middle of a blow of his own: he does not stop breathing to swing (at 0, as it was,
  // a man swinging at three about him got next to nothing back, and wore out in seconds).
  strikeRecovery: 0.6,
  // The fight's first seconds (s), no man not played loosing an arrow, a bolt or a ball, nor a gun crew firing: time for the
  // player to give Hold fire before the first volley, where he commands a side with shot (command.js keepOrders). The user's call, 2026-11-28.
  openingHold: 2,
  // The guard held up (fighter.guardHeld: the player's guard button, control.js; an AI's block kept up through the blows coming,
  // ai.js keepGuard; both physics.js holdGuard): the block stays up, put back as each one runs out, set to meet the blow coming.
  // Held up, it is work, the same for anyone:
  // - recovery: the shoulders and legs are at work, not resting, so he gets back only this share of his recovery while he holds
  //   it (as a run's WORLD.runMode.recovery): else a fit man's recovery (0.063 a second) would cancel the guard's own cost and
  //   holding it up all day would be free.
  // - staminaPerSecond: what holding it costs (before his aerobic, as the run's; in place of the per-block cost of a dodge,
  //   WORLD.overdraft.defenceCost, which re-raising a held block every 0.45 s used to charge: ~0.027 a second). A weapon or a shield
  //   held up and ready is steady work for the shoulders, a little more than a run's flat out (0.02): with `recovery`, a fit man
  //   (aerobic 0.9) loses ~0.012 a second net, empty after ~80 s of nothing but guarding (at 0.015 and full recovery it was
  //   free: the recovery outran it). It does not take him past empty: a man does not faint holding his guard up (the blows on it can).
  // - perJoule: each blow taken on any block (on the arms or the shield, fended off by the blade, parried; held or not, player or
  //   AI: physics.js payForBlocks) costs this much stamina per joule the collision took up (before his aerobic): the arms and legs
  //   soak what the blow brought. Blows met on a guard take up ~15-130 J (a light jab to a heavyweight's cross or a full cut):
  //   ~0.009-0.08 of the bar each (perJoule 0.0006, was 0.0004: taking a blow on the arms or the shield is dearer than it was),
  //   a dozen hard ones in a quarter of a minute about half of it (overdraft.js drawStamina).
  // - willFrom, willFull: an AI chooses to block by his wind (ai.js): under `willFrom` he does not put his guard up at all (he
  //   dodges, gives ground or takes it), over `willFull` he is as willing as his skill makes him, between the two more so as the bar fills.
  // - spentBelow: stamina under this, he is spent: the block is no longer brought onto the blow's line, only held where it is (and
  //   the arms holding it are weaker anyway: fatigueScale). A guard kept up too long gives.
  // The deflect (physics/deflect.js; the guard button with a weapon in hand, and any man's block with one): a blade brought
  // onto a blow within `window` s of the guard going up (0.45 s for a katana's when the man played presses it: a parry timed
  // by eye; the AI's `aiShare` of its own, below) meets it with the wrist set and turns it (a parry's stop, struck on
  // time: the attacker's blade rebounds, his blow spent on the meeting), and the man who deflects takes none of it. The
  // window is for a blade of the `ref` weapon's moment of inertia about the shoulder (a katana's); any other brings his
  // blade onto the line in √(I / I_ref) of the time (the time to swing a mass through an angle at the same torque), so its
  // window is the base over that: a war hammer's or a guandao's about half, a knife's longer, between `least` and `most`.
  // A guard put up again within `spam` s of the last let down has no window: a blade waved up and down is not set.
  // After its window the guard is a block as before, but kept up it gives: its reading of the blow falls off to nothing at
  // `holdFor` s, when his arms come down whatever he means (a deflect is a beat, not a stance held: 1 s).
  // The deflected man pays the meeting's energy in stamina (WORLD.guardHeld.perJoule, his and not the deflecter's) and his
  // arm is jarred back: he reels for `reel` s (fewer to more, by the meeting's energy over `reelJoules`), not a stagger's
  // seconds: his blade rebounds and must be gathered, a beat in which he can neither strike nor guard well.
  // `arc` (rad either side of where he faces): the man played deflects a blow from within it that lands on him in his window
  // even before his blade has come all the way onto it (physics.js assistedDeflect): the press is his parry. (The AI's blade
  // must meet the blow; its window is `aiShare` of the man played's: a deflect is the player's reward, rare from the AI.)
  // `strikeAt`: where along an attacking weapon a stroke is reckoned to meet the blade, for its mark (physics.js undeflectable):
  // out toward its head, near where a swung weapon strikes hardest.
  // `big`: the big deflect (the user's call, 2026-11-18), the man played's deflect timed closest of all: his guard up within `share`
  // of his weapon's window before the blow (no less than `least` s, no more than `most`: ~0.09 s for the katana's 0.45; about one
  // deflect in five of guards raised anywhere in the window) breaks the striker open: for `open` s he stands, his arms wide, and can
  // neither guard, block, dodge nor strike, his to be executed (finisher.js: the point through the sights of his helm, the one way
  // into any harness, a knight's too).
  deflect: { window: 0.45, ref: 'katana', least: 0.18, most: 0.65, spam: 0.3, holdFor: 1, reel: [0.3, 0.8], reelJoules: 120, strikeAt: 0.8, arc: 1.5, aiShare: 0.3, big: { share: 0.2, least: 0.05, most: 0.12, open: 2 } },
  guardHeld: { recovery: 0.25, staminaPerSecond: 0.025, perJoule: 0.0006, spentBelow: 0, willFrom: 0.12, willFull: 0.45 },
  // Reading the blow (physics.js blowRead): a block made against a blow (its striker as `defence.from`: the player's held guard,
  // an AI's block) is brought onto the blow's line only as well as he is trained to read it (body.skill, 0..1: OUTFITS' tiers).
  // Nothing is multiplied: the block is where his reading puts it, and the blow meets it there or comes round it.
  // - untrainedBelow: under this skill (a commoner, a starved rebel, a levy of a few weeks' drill: 0.1-0.25) he does not read it
  //   at all: the block stays where it was put (the blade across before his head, the shield before his chest, the arms at his
  //   face) and a blow coming round or under it comes in. He tries; he cannot.
  // - from there to 1 his reading (`share`, 0..1) runs [at untrainedBelow, at 1] through:
  //   - delay (s): how long after the blow starts moving before his block starts for its line: a novice watches the hand go
  //     (by then a quick blow is half way: AI.reactionSeconds' ~0.2 s), a master reads the shoulder and the hips before it
  //     moves, so his block goes with it from its start. This is the most of it: measured (samurai, a held guard, 8 × 20 s
  //     against an ordinary swordsman) blows landing went 0.80, 0.55, 0.45, 0.16, 0.07 at skill 0.3, 0.45, 0.6, 0.75, 1 with
  //     this; a master's at 0.03 s left 0.75 at 0.26 (a samurai's blows are on him in ~0.15 s);
  //   - lag (s): the time constant his block trails the blow by once read (where it was, not where it is: the arm chasing the
  //     blade);
  //   - error (of his height): how far off the line he puts it, a new miss for each blow (~11 cm for a 1.8 m man at the threshold,
  //     ~1 cm for a master).
  //   At 0.75 (a samurai's, a knight's: share ~0.64) about 0.09 s, 0.04 s and 4 cm.
  // - linger (s): an AI's answer to a blow is his guard, held up through the blows that follow (as the player's button), with
  //   the chance of his share (a master always, a man just past the threshold seldom; else his style's dodge: ai.js), and let
  //   down this long after the last blow at him (keepGuard).
  // - chance: how often an AI answers a blow with his guard at all (else his style's dodge, or nothing): `most` × his reading's share
  //   raised to `power`. Not every blow can be blocked, even by a master; a half-trained man seldom tries.
  // Reading was made harder (2026-11-02: delay, lag and error up; a master is no longer perfect) so a block is less sure.
  guardRead: { untrainedBelow: 0.3, delay: [0.3, 0.02], lag: [0.11, 0.015], error: [0.08, 0.01], linger: 0.5, chance: { most: 0.85, power: 1.5 },
    // A weapon art comes disguised (weaponarts.js): its wind-up hides where it is going (the blade laid back behind him, the hips
    // turned away), so it is read `delay` s later and `error` times as far off its line, and trails it `lag` times as far.
    art: { delay: 0.1, error: 2.5, lag: 1.8 },
    // A thrust is harder to block than a cut: it comes straight in from a small point with little wind-up to read and no arc to
    // meet, so it is read `delay` s later, `error` times as far off its line, trailing it `lag` times as far, and an AI answers it
    // with his guard `chance` as often (a long point he gets off the line of instead: ai.js). All of it by his skill, as a cut's.
    thrust: { delay: 0.04, error: 1.5, lag: 1.25, chance: 0.75 } },
  // The guard held up with bare arms (physics.js coverArms): the forearm nearer the blow goes onto its line this share of his
  // height out from what it is aimed at (~20 cm for a 1.8 m man: a forearm's length before the face or the ribs, where a boxer's
  // shell meets a punch).
  guardCover: { out: 0.11 },
  // Accumulated brain strain (Σ(Δv − 1.2)²) a fighter absorbs, per unit of
  // chin, before going down. The count is against the total, and after each
  // knockdown only half as much again puts him back down.
  concussionCapacity: 4.1,
  concussionAfterKnockdown: 0.5,
  // Knocked out outright, no count: a head speed change this many times the
  // chin (the chin scales with neck and body), or a blow that moves the whole
  // body faster than this (m/s) — too much force for the mass that took it.
  knockout: { overChin: 1.85, bodyDeltaV: 2.45 },
  // A heavy attack: first loaded (seconds sitting down on the legs, turned
  // away by this share of the strike's own twist), then thrown with more of
  // the body's weight behind the limb, at a higher stamina cost, and leaving
  // the thrower committed (unable to defend) for a moment after.
  heavy: { loadSeconds: 0.2, loadTwist: 0.6, loadDip: 0.045, massFactor: 1.4, costFactor: 2.2, committedSeconds: 0.35 },
  // A weapon stroke that meets nothing (no man, no blade, no shield) is not stopped by what it struck: the arms and the body
  // must brake the weapon themselves, and the heavier it swings the longer it carries him round. Committed for `seconds` ×
  // the square root of the weapon's heft (physics/effort.js strokeHeft: its inertia about the shoulder against a katana's,
  // a thrust's mass against the reference's, at most `cap`): a katana's miss ~0.15 s, an ōdachi's ~0.3, a war hammer's or a
  // kanabō's ~0.5; a thrust's `thrust` of that (a point drawn back along its own line, not braked across it). Unable to
  // strike again or to defend till it is over (WORLD.heavy's `committed`), and the braking costs `breath` of the stroke's own
  // stamina again.
  miss: { seconds: 0.15, cap: 16, thrust: 0.5, breath: 0.4 },
  // Spent in thick water with no mud sinkage of its own (the castle's sludge: levelmode/level.js), the depth he draws his legs out of (m) for his pace's
  // limit (physics.js moveRoot, fieldworks.js spentPace).
  spent: { wadeSunk: 0.3 },
  // Step out (physics.js startEvade, the player's button): the whole body out of the blow's way, by where it comes (evadeKind),
  // costing `costJumps` of what his own jump costs (the legs' work of throwing his body and gear: physics/jump.js). Each kind
  // lasts `seconds`; its legs' burst (× footwork speed, falling off over it) is `step` aside (twice a defence's sidestep) with
  // `back` of a step back, or `step` back with a little aside; a duck drops the hips `dip`, the head `head` of his height
  // and leans in `lean`, under a cut at the head, half a step back; a hop (a low cut) is his jump gathered in `crouch` s, at `up`
  // of its speed, pushed `back` m/s back and `aside` m/s away; `step` the body's lowering and lean into a step aside or back.
  evade: {
    costJumps: 2.5,
    // The legs' acceleration in it, × his footwork's (a charge's 1.6): one leg driving the body off the line.
    accel: 1.9,
    // A blow launched turns after its man at this share of the body's turn (physics.js moveRoot): any blow, any evasion.
    strikeTurn: 0.3,
    // The body's own throw off the line is full this far through it (the feet follow: moveRoot).
    snap: 0.25,
    seconds: { aside: 0.5, back: 0.5, duck: 0.55, hop: 0.5 },
    aside: { step: 3.4, back: 0.6 },
    back: { step: 2.6, aside: 0.5 },
    duck: { dip: 0.16, head: 0.24, lean: 0.35, across: 0.05, back: 0.8 },
    hop: { crouch: 0.07, up: 0.7, back: 3.2, aside: 1.2 },
    step: { dip: 0.1, lower: 0.07, lean: 0.2 },
  },
  // The forward roll (physics/diveroll.js): a dive onto the hands, the tuck, the roll over a shoulder and the back, up onto
  // the feet, all from a small rigid-body model of his own body (mass, limb lengths, muscle, joints, bone, kit). Calibrated on
  // two references (2026-11-24): a roll from a walk (a short dive, near straight over the back of the shoulder, up in ~1.5 s)
  // and one from a run (a dive of about a body length, diagonally over one shoulder, up at once).
  diveRoll: {
    // Who rolls: his step out with the stick forward (`move` past `pushing`), going within `cone` (rad) of where he faces,
    // faster than a step can catch: the capture point (speed × √(centre height / g)) past `catch` of his leg length (a quick
    // step reaches about a third of it in time); under a blow coming at him, `under` of that (he goes down under it).
    pushing: 0.3, cone: 0.8, catch: 0.33, under: 0.6,
    // What it costs: `costJumps` of his own jump's (the legs throw his body and gear, and the arms catch it), above the step out's 2.5.
    costJumps: 3,
    // The gather: this share of the jump's own crouch time (WORLD.jump.crouch, shorter at speed).
    gather: 1,
    // How tightly he folds (diveroll.js tuckFold): `fold` of a full fold × his joints (aging) × his armour's footwork share; less
    // by `fat` per unit of body fat past `fatFrom` (the belly between the thighs and the chest: at 40% fat a third of the fold gone).
    tuck: { fold: 0.95, fatFrom: 0.2, fat: 1.6 },
    // The roll's line across him (rad from straight over the head): `walk` from `from` m/s, to `most` at `run` m/s and over
    // (a slow roll goes over the back of the shoulder, a fast one diagonally across it, from shoulder to opposite hip).
    diagonal: { from: 1, run: 4, walk: 0.35, most: 0.75 },
    // The shapes (diveroll.js): the crouch's trunk `lean` (rad), its legs folded to `legs` of their length, the feet `footAhead`
    // of a thigh forward of his centre of mass; the dive's `arch` (rad, the back), the arms reaching ahead at `hands` (rise over level, in his frame), the legs
    // `legsBack` behind; the tuck's back `curl` (forward share), the head bowed `chin` rad (to the chest), turned `headAside` rad from the rolling
    // shoulder, the hips flexed `hip` rad and the knees `knee` rad from straight at a full fold.
    shape: {
      crouch: { lean: 0.75, legs: 0.62, footAhead: 0 },
      dive: { arch: -0.05, hands: -0.15, legsBack: 0.25 },
      tuck: { curl: 0.6, chin: 1.1, headAside: 0.9, hip: 2.3, knee: 2.4 },
    },
    // The dive: `legs` of the jump's takeoff speed (one leg's push forward, not two straight up), at `angle` (rad) over the level;
    // its forward part less as he already goes towards `legTop` of the speed his feet extend at (jump.js shortening); he pitches
    // forward through `reach` rad (the hands reaching the floor ahead) over the flight, `leastFlight` s at least.
    dive: { legs: 0.5, angle: 0.35, legTop: 0.6, reach: 0.9, leastFlight: 0.14 },
    // The hands: the share of him (`share`) whose fall they take, at `eccentric` × their pushing force (a muscle lengthening
    // holds ~1.5× what it lifts, as the jump's landing), over `give` of the arm's length bent (`jointShare` of it however old
    // he is, the rest as his joints still fold); they stop the fall and lower `take` of the drop onto the shoulder (the rest
    // rolls him on); `keep` of his way on goes through; he pivots over them through `turn` rad
    // (at his way on over the reach, and `least` rad/s however slow) onto the shoulder, the head tucked `headFirst` × as fast as the rest.
    hands: { share: 0.6, eccentric: 1.5, give: 0.45, jointShare: 0.5, take: 0.5, keep: 0.85, turn: 0.9, least: 1.5, headFirst: 3 },
    // The slam: what the arms did not take reaches the floor through the shoulder (m/s). Past `harmFrom` × his bone density it
    // bruises the trunk (`harm` m/s of damage per m/s past), past `fallFrom` × it the roll is lost (he goes down); it brakes his
    // way on by `brake` of its share of the fall.
    slam: { harmFrom: 1.6, fallFrom: 3.2, harm: 1, brake: 0.5 },
    // The roll: rolling resistance `loss` (body weights of drag; a man rolling on grass covers ~1.5 m from 3 m/s), more by
    // `unround` for a back that will not round (the fold short of full) and `plate` for a rigid shell (1 - its footwork share);
    // `knock` of the spin's v² / radius lost to the shoulder, back and hips meeting the floor in turn (a fast roll loses most);
    // the tuck's hump (its centre riding highest as the hips come over the shoulders) spread over `humpWidth` rad;
    // his legs' surplus over his weight rocks him up into the crouch at up to `rock` m/s; a radius of `leastRadius` m at least; the tuck opens to the crouch over the last `open` rad of the turn, and once within
    // `feet` rad of a full turn his feet are under him (stopped there he stands from the crouch); under `stall` m/s the tuck no longer holds its line (it topples off the shoulder): stopped.
    roll: { loss: 0.2, unround: 0.6, plate: 0.8, knock: 0.05, rock: 0.5, humpWidth: 2, leastRadius: 0.18, open: 1.4, feet: 1.0, stall: 0.3 },
    // Up from it: he settles into the crouch (his feet braking what way on is left at `brake` m/s², the hips up to `settled` of
    // the crouch's height, `settleMost` s at most), then the stand (rising.js) starts `carry` of the way through per m/s he came
    // round with, `carryMost` at most.
    rise: { carry: 0.25, carryMost: 0.6, brake: 6, settled: 0.8, settleMost: 0.35 },
    // Lost: his body's centre `breakGap` of his height off the roll's (struck, or stopped by a man or a wall), or still at it after `most` s.
    breakGap: 0.18,
    // A knock across his roll's way past this (m/s of the whole body) throws him out of it (a roll has no feet to catch it).
    knockBreak: 0.8,
    most: 4,
  },
  // A thrust on foot is driven by the body as well as the arms: the step (the rear leg pushing off and bracing),
  // the hips and shoulders turning in behind the shaft. Along the weapon's line that share of the body's mass
  // pushes with the point (physics.js bladeStrike), as a move's own `mass.body` does: the larger of the two.
  // `twoHands`: both hands spread on a shaft lock it to the trunk (the rear hand at the hip), so the trunk's drive
  // comes through to the point; `oneHand`: one arm reaching out alone (a sword's lunge, a spear behind a shield)
  // couples far less of it. Either is the share at a full lunge's step (`fullStep`, × footwork speed, the spear's
  // full thrust); a shorter step puts in proportionally less. Anchored on two-handed thrusts by men trained to the
  // bayonet (Milks, Champion, Cowper, Pope & Carr 2016, J. Archaeol. Sci. Reports 10: 191-203): 2.8-6.3 m/s at
  // impact, mean 4.65; peak force 362-1120 N, mean 661 N; men of ~81 kg. Two-handed thrusts are estimated at
  // ~60-120 J: at 4.65 m/s into a trunk (0.35 of a man's mass) that is a striking mass of ~7-18 kg along the
  // shaft, the spear and both arms (~8 kg) and ~0.1-0.2 of the body. A one-handed stab is near the arm and blade
  // alone: the UK police stab-armour levels (Horsfall et al. 1999, Forensic Sci. Int. 102: 79-89; HOSDB) are
  // 24-43 J, "primarily the combined kinetic energy of the knife and the arm", at 5.8-12 m/s (Horsfall 1999,
  // Chadwick et al. 1999): ~1-3 kg, so one hand couples only a few per cent of the body, at a full lunge. Mounted
  // thrusts are their own (mounted.js mountedBehind) and take nothing from this.
  // These shares are what is coupled; what each brings is paced by its own speed (physics.js bodyPace, armsPaced: the
  // trunk at the step's ~1-3 m/s, the upper arm slower than the hand), so a thrust's energy is the kinetic energy that is
  // really in it: a two-handed spear's 40-110 J at 4-6 m/s, a heavy spear's or a naginata's ~150-220 J only at a 7-9 m/s
  // hand, a knife's 30-70 J (they were 150-470 J when the body's fifth was taken to move at the point's speed, 2026-11-11).
  thrustBody: { twoHands: 0.2, oneHand: 0.03, fullStep: 2.1 },
  // Damage that stays. Head damage and knockdowns weaken the chin; a blow
  // stuns for this many seconds per m/s of head speed change; after getting
  // up a fighter is hurt (muscles at `hurtStrength` rising back to full)
  // for `hurtSeconds` plus `hurtPerKnockdown` per knockdown so far; a beaten
  // trunk recovers stamina slower and beaten arms punch weaker.
  // A blow to the head: share of a blocked blow that still reaches it
  // through the guard; the peak force (N) past which a fist splits the skin.
  head: { blockedShare: 0.2, cutForce: 1800 },
  // A blow's toll on the striking limb: of the speed change it suffers beyond
  // what the same blow on a man its own size would give, `share` counts as
  // damage to its bone (m/s, as a struck part's); a glove passes `gloved` of
  // it; the struck part's blunt armour adds `armour` × its protection. Set
  // so that a light man (~65 kg) beating on a sumo (~150 kg) breaks a hand
  // or a shin in a few dozen full blows, and equal weights never do.
  strikerRecoil: { share: 0.7, gloved: 0.4, armour: 1 },
  hurt: {
    chinPerHeadDamage: 0.35, chinPerKnockdown: 0.1, stunPerDeltaV: 0.6,
    hurtSeconds: 8, hurtPerKnockdown: 4, hurtStrength: 0.65,
    staminaPerTrunkDamage: 0.6, armForcePerDamage: 0.4,
  },
  // The wind a blow takes (physics/overdraft.js takeWind): a hit to the body knocks the breath out for a moment; it is not the long
  // drain of work, so it cannot empty a man. The speed change over his mass (the old cost) is the demand; the loss is that
  // demand soft-capped at `blowCap` of the bar for a blow and `pushCap` for a shove or a bump (a body met on the shoulder or arms
  // takes `pushShare` of the demand: it is a push, not a punch to the belly). Hits alone never take him below `floor` of the bar;
  // only running, swinging and rising go on from there.
  // What a blow knocked out comes back on its own (`returnSeconds`, the time constant: most of it in ~3 of them), swinging or not:
  // a man is winded by a hit, not worn out by it, so blows from three men about him do not add up to an empty bar.
  wind: { blowCap: 0.3, pushCap: 0.12, pushShare: 0.4, floor: 0.25, returnSeconds: 2.5 },
  // The player's stamina overdraft (physics/overdraft.js; only the man flagged `fighter.player`: every other fighter stops at
  // empty, as before). Past empty he goes on, weaker and slumping, down to `floor`, where he faints. `depth` below is how far
  // down he is, 0 at empty to 1 at the floor.
  // - floor: the deepest stamina (it is 0..1 above empty); a blow or a swing that would take him past it makes him faint.
  // - forceAtFloor: the muscles' share at the floor. Above empty it is 0.55 + 0.45 × stamina (0.55 at empty); below, it falls on in a
  //   straight line to this, so a swing at the floor is a quarter of a fresh man's (no separate damage multiplier: the arms are weaker).
  // - recoveryShare: the share of the usual recovery (`staminaRecovery`) while below empty: a man in debt gets his wind back slowly
  //   (~35 s from the floor, ~12 s from the waking point, at 0.07 × aerobic 0.9), the usual from empty on.
  // - faintSeconds: the least time he lies when he faints (the rise itself takes longer: physics/rising.js); wakeStamina: what he has
  //   when he starts to get up (the screen still dim, the arms at ~0.4 of a fresh man's); graceSeconds: from waking, a cost cannot
  //   send him down again (it holds him at the floor), so a faint cannot loop; clearSeconds: the black of the faint clears over this
  //   long once he is getting up.
  // - defenceCost: what a dodge or a block (a defence other than the plain guard held up) takes, in stamina before his fitness.
  // - posture, at full depth (each scaled by depth, smoothly): `stance` is blended towards (blendStance) from the style's guard: the
  //   forward lean (rad), a deeper crouch and `guardHeight` (hands this many heights lower); then `hunch` more trunk
  //   lean (rad), `headDrop` (shares of height) the head sinks, `headForward`, `dip` the hips sink (share of height), `handDrop` the
  //   hands and weapon sag (share of height, for hands set by a weapon or shield).
  // - stagger: from `from` of depth, a sway of the body (`shift`, `head`: shares of height; `roll`: trunk rad) at two incommensurate
  //   rates (`hz`), growing to full over the rest of the depth.
  // - breath: the breathing at full depth is `deepen` times deeper and `quicken` times faster again than the stamina formula gives
  //   (life.js), and the face (face.js) pants and flushes to the full.
  // - screen: the fade is a function of depth alone (overdraftScreen): `curve` the power the depth is raised to (above 1: slow to
  //   start, steep near the floor), `pulseHz` and `pulse` a heartbeat in it (share of its strength) that grows with depth.
  overdraft: {
    floor: -1, forceAtFloor: 0.25, recoveryShare: 0.25,
    faintSeconds: 3.5, wakeStamina: -0.45, graceSeconds: 10, clearSeconds: 5,
    defenceCost: 0.012,
    posture: { stance: { lean: 0.3, crouch: 0.07, guardHeight: -0.17 }, hunch: 0.2, headDrop: 0.045, headForward: 0.02, dip: 0.02, handDrop: 0.14 },
    stagger: { from: 0.7, shift: 0.02, head: 0.03, roll: 0.08, hz: [0.55, 0.83] },
    breath: { deepen: 1.2, quicken: 0.8 },
    screen: { curve: 1.15, pulseHz: 1.1, pulse: 0.12 },
  },
  // Armour (blunt protection from `armouredFrom`) spreads a heavy blow: a
  // man in it reels instead of dropping. A blow of `startAt` or more of what
  // would put him down (head speed change over the chin, or the knock over
  // what his legs take) staggers him for `minSeconds` to `maxSeconds`, more
  // the harder it was; one that would put him down staggers him instead,
  // unless it was overwhelming or he was already reeling. Reeling, his
  // muscles are at `strength`, his blows carry `harm` of their weight and he
  // defends `defend` as often, all recovering as the stagger wears off.
  // A blow's blunt peak force (N) counts as `force` would to put him down;
  // knocked past his feet just after a blow, he stumbles for `catchSeconds`
  // to get them back under him.
  stagger: { armouredFrom: 0.5, startAt: 0.7, overwhelm: 1.6, minSeconds: 2, maxSeconds: 10, strength: 0.7, harm: 0.6, defend: 0.5, force: 5000, catchSeconds: 1, hitWithin: 0.5 },
  rotationalFactor: { jab: 0.85, cross: 1, hook: 1.35, uppercut: 1.25 },
  followThrough: 0.2, // m beyond the target the glove is aimed at
  // A style's lunging stance (STYLES `stance.lunge`) is reached in full by a stroke that carries the body in this far (its move's
  // `shift`, a share of height: the duellist's lunge, 0.22), and in proportion by less (a quick thrust's 0.06 a third of the way).
  // `leanKept`: the share of the lunge's forward lean a man who cannot hold the deep stance gives up with it (he stays more
  // upright, over the feet he can hold himself on).
  lungeStance: { fullShift: 0.2, leanKept: 0.5 },
  // A one-handed blade held out alone (physics.js heldOut): where a sword hand that cannot hold its guard comes back to, local in
  // heights (low before the hip, the point dropped towards `restDir`), and where a free hand that cannot keep its style's
  // guard up hangs (by the hip, a little forward).
  heldOut: { rest: [0.12, 0.5, -0.1], restDir: [1, -0.35, 0], offRest: [0.04, 0.5, 0.14] },
  minImpactSpeed: 2.0,
  getUpSeconds: 1.6,
  // Getting up (physics/rising.js). He starts only once every part moves
  // slower than `restSpeed` (m/s) for `restSeconds`, or `waitMost` s after
  // his time down is up (a man held or jostled still tries). The muscles
  // start at `strengthFrom` and come back over getUpSeconds. Stages (s):
  // limbs drawn in straight, the roll to his front (for a half turn; less
  // for less), up on hands and knees, a foot through, onto that foot and the
  // other knee, standing (about 2.5 s in all, as a fit man takes); on to the next
  // once its time is up and the hips are at `reached` of the height it puts
  // them (`stood` of his standing height, the last). Short of it he strains
  // on while the hips still come up (`gain` m higher than before), until
  // they have not for `patience` s, `strainMost` s past the stage's time at
  // most; then he sinks back beaten (on his feet if not quite straight, he
  // is up). The lifting stages are slower the less his legs and arms can
  // lift beyond his weight with all he wears (rising.js liftMargin, as
  // strong as the fall has left him): none with `easyMargin` of it, as the
  // square root of the margin shrinking, `slowest` times at most. Field
  // plate (25–30 kg) costs a fit man a second or so; a jousting harness on
  // a fit man two; a man whose limbs cannot lift him and it does not get up
  // (Askew et al. 2012: men in field plate rose and remounted unaided).
  // On hands and knees
  // the knees are `kneesBack` of his height behind where he will stand;
  // kneeling, the trunk leans `kneelLean` rad forward; standing from it, the
  // rear foot slides in to stay within `legReach` of the leg's length. A part within
  // `contact` m of the floor is on it: the floor pushes back through it,
  // a hand or knee with at most `pushShare` of its limb's muscle force (the
  // rest holds the limb's own joints: on hands and knees a man lifts about
  // twice his weight, not the sum of every muscle's); a foot under a
  // straightening leg with all of it, aimed at his centre of mass (the hip's
  // extensors turn it there: rising.js supportLimit); a hand within `brace` m of the thigh
  // of a leg standing on its foot pushes down through it as a hand on the
  // floor. Standing up off the knee his hands press on it until the hips
  // are `braceFrom` of the way up, and come off by `braceTo` (or, past the
  // stand's time, once the hips have stalled `braceStall` s that high or
  // higher; stalled lower, they press on: rising.js handsOff).
  //
  // Strength against weight, stage by stage (rising.js riseForces, riseMargins, stagePace): an arm pushes with `pushShare` of
  // its forearm and upper arm's muscle force, a leg with its hip extensors (half the pelvis's), quadriceps (the knee's) and
  // calf (half the foot's), a knee on the floor with `kneeShare` of its leg; each as sound and fresh as it is (physics.js
  // limbShares: nothing through a broken limb, the legs tiring `legFatigue` as much as the arms). Each lifting stage asks
  // a share of his weight with all he wears (`asks`): on his hands, both arms with `legsInPush` of the legs (drawing the
  // knees in); the foot through, the arms and `rearShare` of the lead leg; the kneel and the stand, the lead leg and
  // `rearShare` of the rear (on its knee, then pushing off its toes). A foot bears him while its ankle is within `toes` m
  // of where it stands (the heel lifts as the leg drives, the toes still down). Where the stand's margin is under `braceBelow` he presses his hands
  // on his knee (`braceShare` of both arms helps the kneel and the stand), slower by `braceSlow`; else the hands come off
  // the floor and he stands with the trunk at `kneelLeanFree`. A stage's time is its own (`seconds`, a fit man's) at a
  // margin of `pace.easy` and over, 1 + k (easy - m) / (m - low) times it nearer, `slowest` at most, over his gear's
  // footwork share (OUTFITS movement: a man in plate folds and unfolds more slowly). Straining tires
  // him: stamina `effort` a second over the square root of his aerobic fitness and the margin squared. He comes up on the stronger leg.
  // The roll (`roll`): lying further than `choiceFrom` rad from face down he may roll either way; each way costs its
  // turn (in half turns), `badArm` for rolling onto an arm as weak as broken, `weapon` onto the hand with the weapon, less
  // `limbs` for each share of his height his limbs lie to that side (their weight takes him over). With one arm to push
  // on, its hand goes `oneArmIn` of the way in under his chest.
  // Beaten (not held), he rests before the next try (`rest`): `seconds` × (1 + `perTry` per failed try) over his aerobic
  // fitness, `most` s at most; after `crawlAfter` tries he gives it up: crawling if he got onto his hands and knees
  // (and from his knees he tries again every `most` s, once the stand's margin is `retryMargin`), else lying, out of the
  // fight until he gets up. Up, he is unsteady for a moment (`wobble`, rising.js standWobble): a sway of the trunk (rad)
  // and hips at `hz`, `size` × (least + the sum of strain (the stand's margin under `easyMargin`), tired, dazed, fat
  // (body fat over 18%, × 3) and old (stiff joints) at their weights), for `seconds` × the same.
  rise: {
    restSpeed: 0.3, restSeconds: 0.3, waitMost: 1.5, strengthFrom: 0.4,
    seconds: { gather: 0.25, roll: 0.45, push: 0.35, step: 0.3, kneel: 0.3, stand: 0.45 },
    rollFrom: 0.6, reached: 0.75, stood: 0.97, patience: 1.2, gain: 0.01, strainMost: 6, slowest: 7,
    asks: { push: 0.35, step: 0.5, kneel: 0.6, stand: 0.75 }, legsInPush: 0.15, rearShare: 0.6, kneeShare: 0.6, legFatigue: 0.5,
    braceBelow: 1.3, braceShare: 0.5, braceSlow: 1.4, kneelLeanFree: 0.2,
    pace: { easy: 1.5, low: 0.6, k: 1.5 }, effort: 0.025,
    roll: { choiceFrom: 2.2, badArm: 0.6, weapon: 0.3, limbs: 4 }, oneArmIn: 0.35,
    rest: { seconds: 1.2, perTry: 0.6, most: 6, crawlAfter: 3 }, retryMargin: 1.05,
    wobble: { seconds: 0.9, size: 0.05, least: 0.3, hz: [1.1, 1.7], easyMargin: 1.5, strain: 1, tired: 0.6, dazed: 1.2, fat: 0.6, old: 0.8 },
    kneesBack: 0.1, kneelLean: 0.35, legReach: 0.95, contact: 0.03, toes: 0.06, pushShare: 0.6, brace: 0.06, braceFrom: 0.6, braceTo: 0.9, braceStall: 0.3,
    // A man little hurt (bodyHarm 0) rises sooner and stronger: the count's
    // wait is `freshDown` of a spent man's, he starts the rise with
    // `freshStrength` more of his strength, and each stage takes `freshPace`
    // less time; a badly hurt one as before.
    freshDown: 0.45, freshStrength: 0.3, freshPace: 0.15,
  },
  // Balance: pushed past these, a fighter goes over rather than stepping.
  // Speed of the hips (m/s) and their distance outside the feet, as a share
  // of leg length; both scale with how strong the legs are.
  // The knock speed scales with the transfer above, so the limit does too.
  // massShare: how much of the body's mass resists a body-to-body knock;
  // strikeMassShare the same for a strike, brief enough that the planted
  // legs hold the whole body behind the trunk. legDamageCost: balance lost
  // to a fully damaged pair of legs.
  balance: { speed: 2.1, reach: 0.8, fallSeconds: 1.4, absorbPerSecond: 5, massShare: 0.7, strikeMassShare: 1, legDamageCost: 0.3 },
  // Charging (the rush of a bout, a step or two from his man: not a run, WORLD.gait): top speed as a multiple of footwork speed.
  rush: { speedFactor: 2.6 },
  // Bodies meeting (a man's trunk or head against another's, a horse's barrel,
  // neck or head against a man or another horse): two effective masses at a
  // closing speed, whatever they are (physics.js crashBetween).
  // - Contact: closing faster than `from` m/s (`fromHead` where a head is one
  //   of them: it whips about on its neck) the pair exchange momentum (impulse =
  //   reduced mass x closing x (1 + `restitution`): a body is no ball) and a
  //   pair brushing is one meeting every `cooldown` s. A body is its trunk and
  //   the breadth of its shoulders (a pair's body contacts are one crash);
  //   the crashes of one substep are met in turn, each from the velocities the
  //   last left (a man into three at once shares his momentum among them).
  // - Mass: a part brings what is braced behind it standing (a blow's struck
  //   mass) and, as far as the rest of the body is going into the contact (its
  //   speed towards it, against the closing speed), the whole of it
  //   (`balance.massShare` of the body, a laden horse's, a man and his horse's
  //   through the seat); a body lying on the ground has the ground behind
  //   every part (a part within `lying` m of resting on the floor: a man
  //   still on his way down has only his own weight behind him).
  // - Momentum: two trunks that meet hand over the exchange between the
  //   bodies' whole masses (WORLD.transferRestitution), a charge's or a plain
  //   run-in's alike: the lighter is driven back (and over, past what his legs
  //   take: balance.speed), the heavier slows by his share; what only checks a
  //   man's own run is braking, not a knock to his balance.
  // - Braced: a man going into the crash himself (his part carries half the
  //   closing speed or more) with the other in front of him meets it on his
  //   shoulder, ready: it bruises him as it would, but does not take his wind
  //   (the man he runs into, caught standing, does lose it).
  // - Harm: the energy of the closing speed beyond `tolerance` m/s (a shove
  //   is taken unharmed) is ½ reduced mass x closing² and the impulse over the
  //   reduced masses; each is hurt as a blow hurts, by the speed change that
  //   impulse gives its own part (the lighter more, the heavier hits harder),
  //   through the blunt blow's machinery and its armour (worse where the other
  //   is in hard armour: `hard` per unit of its blunt protection). The
  //   contact lasts `contactSeconds` (the chest gives for a few centimetres,
  //   ~40 mm), so the peak force is (π/2) impulse over it, against the ribs'
  //   (body.fracture.rib): AIS 3+ thoracic injury (3 or more ribs) begins
  //   about 3-4 kN peak. `rotation` the head's turn for a push. A horse's blunt
  //   harm is `horse` of the energy its part took up (a man's harm is in speed
  //   change on a part a dozen times lighter; in joules it is a twentieth of
  //   that to a horse, WORLD.mount.horse thresholds).
  // - Calibrated: a man's trunk is seriously hurt by 8.8 m/s of speed change
  //   and dies of 22 (WORLD.damageCapacity, injury): 22 m/s on its 28 kg is
  //   ~7 kJ, the range of the 'commonly lethal' chest impacts of a vehicle on
  //   a pedestrian (~5 kJ); a horse at the gallop into a man standing gives
  //   his chest ~10 m/s and ~7 kN: ribs broken, in plate a third of the harm.
  // - Brace (physics.js groundBrace): a man standing on both feet holds
  //   against a crash's shove with them, beyond what his mass takes. The most
  //   the ground gives a planted sole sideways is `grip` times his weight
  //   (leather or a bare foot on turf or packed earth, μ 0.6-0.8), for as long
  //   as the shove lasts on him: `seconds`, a tenth (two bodies' flesh giving,
  //   then the push spent), and on a set shield `shieldSeconds` (the board and
  //   the arm locked behind it give under the blow and spread it over twice
  //   as long: what a shield wall is set for). 0.7 × 9.81 × 0.1 ≈ 0.7 m/s held
  //   standing, ≈ 1.4 behind a set shield, against balance.speed's 2.1 that
  //   puts him over. Met front-on he leans into it off his back foot; from the
  //   side or behind, his base narrow and nothing to lean with, `sideOn` of
  //   that. In the air, running (a foot up), mid-blow (the legs drive the
  //   blow, not the brace) or already reeling, there is nothing (or less) to hold with. Against a charge the
  //   charger's feet drive him on with the same grip on his own weight (physics.js braceAgainstCharge): a
  //   heavier man's charge overpowers the brace, a lighter man's is partly held.
  // `ready`: a man going into the crash on his feet, moving into it and facing it (physics.js crashBraced), meets it as a man
  // does who sees it coming: on his shoulder and forearms, his trunk's muscles set. The contact is drawn out `stretch` times
  // longer (the arm and the set muscle give, as a guard's forearm takes a blow: the peak force falls by it), and of what reaches
  // his trunk or head only `share` comes to the part (the rest is taken on the shoulder and the arm in front of it).
  // `boneMass` (kg): the reduced mass of a bare cross on a head (~3.3 kg behind the fist, body.strikeMass; the head's ~8.4 kg
  // effective mass), whose contact is WORLD.fists.bare's: a bony part's give in a crash is a spring set by it (physics.js
  // crashGive), the contact longer as the root of the mass stopped.
  crash: { from: 0.8, tolerance: 1.2, fromHead: 3, restitution: 0.2, contactSeconds: 0.05, boneMass: 2.3, rotation: 1, cooldown: 0.6, hard: 0.5, horse: 0.05, lying: 0.1, brace: { grip: 0.7, seconds: 0.1, shieldSeconds: 0.2, sideOn: 0.4 }, ready: { stretch: 1.8, share: 0.6 } },
  // Static scenery in the physics (physics/terrain.js), only in an arena that
  // carries `terrain`; none of this is read otherwise.
  //   cell, margin: the lookup grid's cell (m), and how far past a solid's edge it is
  //     registered (so a part up to this radius is found from the one cell it is in).
  //   stepUp: the most (m) a foot rises in stride, and a part is lifted by the floor: a tread, a kerb (stairs of risers to about 0.22 m are climbed freely, two treads ahead in a stride); a taller face is a ledge, a wall.
  //   stepDown: how far under the stance a foot dangles with no floor to stand on. reachDown: the most a foot reaches down to the floor below it (a flight
  //     taken at a run puts a foot two or three treads down, with the stance still above them); further, there is no floor to stand
  //     on and he is in the air. airReach: how far under the hips a hanging foot is held. airDamping: the drag (per second) on a body in the air (the floor's is far more: a fall must reach its speed); airborne: how far (m) the hips of a man not on his feet are over the floor for him to be falling. fallingSpeed: a man coming down faster than this (m/s) is in the air until a foot is within `touching` m of the floor.
  //   bodyRadius, bodyHeight: the standing man as the walls see him (the root's push out of a wall).
  //   playerClearance: m more than bodyRadius that the man played is kept off a wall in a stage (the others keep the bare radius, so the garrison still presses up
  //     to a doorway as before). Against a wall at the bare 0.3 the camera's arm started with its ball (cameraarm.js ARM.radius 0.42) already touching it and had to
  //     swing round or climb to find room; 0.3 + 0.14 = 0.44 is a hair more than that ball, so a man at a wall leaves the arm its straight way, and he does not look
  //     stuck to the stone. Doorways and flights are 1.5 m or wider (the ladder 1.5, the slits are solid): this takes 0.28 m of the width at most.
  //   climb, slopeSpan, slopeMost, slopeHeadroom: on a stair or slope he goes only as fast as his feet climb it: the floor's slope along his way
  //     (over slopeSpan m each side; none if it changes more than slopeMost there: a ledge) times his speed is held to `climb` m/s up or down.
  //   leash: {from, to}: his hips outside the base of his feet by more than `from` of what throws him (WORLD.balance.reach) slow him, stopped at `to` of it (the stance must not outrun the steps).
  //   liftRate: how fast (per second) the stance's height follows the floor under the feet. sag: how far (m) under the lower foot's floor the stance is held (a straight leg lifts its planted foot as the hips pass over it, and a stance as tall as the legs reach cannot climb). rise: how fast (m/s) a part run into a higher tread is lifted onto it (a part that comes down on the floor from above stops there).
  //   fall: a man landing on his feet (a part of a man on the floor otherwise takes the ordinary
  //     floor impact past `bodyFrom` m/s, times `body`): at `safe` m/s or less it costs nothing (a drop of about a metre);
  //     past it each leg takes `legs` of the speed beyond as leg damage (against legCapacity); from
  //     `ankleFrom` the ankle may break, surely by `ankleTo` (a man of WORLD.impact.referenceKg: by the load behind the landing, physics.js landingLoad); past `stumble` he cannot stay up; past
  //     `compressFrom` the spine takes `compress` of the speed beyond as trunk injury (WORLD.damageCapacity);
  //     `together` s: two feet landing within it are one landing; `airMin` s: a landing is hurt only if he was in the air at least this long (a 0.2 m drop; a foot coming down onto a lower tread is a step). Speeds: a drop of 1 m lands at
  //     4.4 m/s, 3 m at 7.7, 6 m at 10.8, 10 m at 14.0. Calibrated in test/terrain.test.js.
  terrain: {
    cell: 2, margin: 0.75, stepUp: 0.45, stepDown: 0.45, reachDown: 0.6, airReach: 0.05, airDamping: 0.1, airborne: 0.7, fallingSpeed: 1.5, touching: 0.04, bodyRadius: 0.3, playerClearance: 0.14, bodyHeight: 1.7, liftRate: 16, sag: 0.06, rise: 1.5, climb: 1, slopeSpan: 0.5, slopeMost: 0.6, slopeHeadroom: 0.5, leash: { from: 0.6, to: 0.9 },
    fall: { safe: 5, legs: 1.6, bodyFrom: 4.5, body: 1, stumble: 6.5, airMin: 0.2, ankleFrom: 6.8, ankleTo: 11, compress: 12, compressFrom: 8, together: 0.3, footOver: 1 },
  },
  // A jump (physics/jump.js; asked by the player's Jump: control.js), and the landing after it. The takeoff is worked out from his
  // body; the flight is the particles' own (the stance follows them); the landing is taken by his legs.
  // - force: both legs push `force` × one leg's force over his weight with all he wears (gait.js's leg: hip/2 + knee + ankle/2), as
  //   sound and fresh as his legs are (limbShares) and as strong as he is now (motorScale): a fit man's ~2.5 body weights (a
  //   countermovement jump's peak ground force is 2-3), a man in plate ~1.6, an obese or iron-clad man under 1.4.
  // - push: the hips rise over `push` × his leg length while the feet push (a countermovement's 0.3-0.45 m); `crouch.depth` of
  //   that is the dip before it, taken in `crouch.seconds`; moving, both are cut by his speed over `fast` m/s (to
  //   `running` of them at most: a running takeoff has little dip), and running off the edge as he gathers, he goes then.
  // - speed: his legs cannot extend faster than they shorten (body.topSpeed at the foot: fast fibres, age, joints, armour): the
  //   takeoff speed is the force's speed and `speed` × that, combined as 1/v² = 1/vF² + 1/vS² (the slower one rules).
  //   Calibrated: Leo (24, 75 kg, lean) 0.50 m, the knight in plate 0.20 m, the sumo 0.17 m (tools/jump.js; test/jump.test.js).
  // - least: a jump under this (m) is no jump (his legs cannot get him off the floor). forward: moving, `forward` × the takeoff
  //   speed is added along his way (a jump leans into the step). tuck: in the air the feet come up this share of his leg length.
  //   clear: in the flight a foot comes up onto a ledge only from this far (m) under its top (on foot, a stride's stepUp): so the
  //   highest ledge he can hop onto is his jump + the tuck + this (+ the stance's sag): ~0.85 m for Leo, ~0.6 for the knight.
  //   settle: landed near a ledge's edge, his stance is brought on over it by up to this (m) so neither foot is over the drop.
  //   slideBack: come to rest across a ledge on his hips, the feet under its edge, he slides back off it at this (m/s) and is down.
  // - cost: stamina for the work done (his whole mass × g × the rise of his hips: `workRef` J an 80 kg man's 0.5 m jump), over his
  //   wind (aerobic). wade: in water that holds his legs (level.js wadeGear: `fighter.wading`), the takeoff speed's share.
  // - land: a landing he means: the legs take it over `absorb` × leg length of knee bend and `soft` more of the hips and ankles
  //   folding into a crouch (a drop jump's ~0.5 m; less in stiff armour: × plate + (1 - plate) × gear.foot), pushing back up to
  //   `eccentric` × the force they push with (muscle yields at more than it lifts); the knees carry the whole mass, so the load on
  //   them is also × (mass / massRef)^massExp. The force asked over the force given is the landing's ratio: under `buckle` a soft
  //   landing; past it the knees buckle (a deeper dip, `cost` of stamina per unit over); past `stumble` he stumbles (unsteady for a
  //   moment) and past `bruiseFrom` his legs are jarred: each takes `bruise` × the ratio beyond as leg damage (at most `bruiseMost`,
  //   healing at `heal` per s: landBruise); past `fall` he goes over and his trunk takes `trunk` × the ratio past `trunkFrom` (m/s).
  //   His bones: past `fracture` × his bone density (T-score) a knee may break, more likely by `fractureSpan` of that more (sure
  //   there), with `broken` of leg damage. His legs' own stop takes his way down (no floor spike); the fall's rules (terrain.fall)
  //   and the joints' strain on his legs stand aside for `grace` s after it (`downGrace` while he is down from it).
  //   So a fit man: soft to 1 m, buckling at 1.5, stumbling at 2-2.5, over at 3 unbroken, a leg broken from 4-6 m; heavy, fat,
  //   old and plate a band worse; the Starved Rebel (T -2.2) breaks from 2.5-3 m (tools/jump.js; test/jump.test.js).
  //   The dip goes down `dipMost` of the bend at most and comes back up in `seconds` + `perRatio` × the ratio.
  // - recover: after landing, he can jump again in `base` + `perRatio` × the landing's ratio s, over his legs' share.
  jump: {
    force: 1.38, push: 0.42, speed: 0.2, crouch: { seconds: 0.28, depth: 0.5, fast: 5, running: 0.3 }, least: 0.06, forward: 0.35, tuck: 0.2, clear: 0.15, slideBack: 1.2, settle: 0.7,
    cost: 0.035, workRef: 700, wade: 0.55,
    land: { absorb: 0.3, soft: 0.3, plate: 0.55, eccentric: 1.5, massRef: 80, massExp: 0.5, buckle: 0.9, stumble: 1.1, fall: 1.75, bruiseFrom: 1.1, bruise: 0.8, bruiseMost: 2.5, heal: 0.2, broken: 4, fracture: 2.35, fractureSpan: 0.4, trunk: 1.5, trunkFrom: 1.75, grace: 0.6, downGrace: 5, cost: 0.02, dipMost: 0.55, seconds: 0.22, perRatio: 0.2 },
    recover: { base: 0.2, perRatio: 0.3 },
  },
  // Running (away from a gun, or after one): footwork speed times this.
  run: { speedFactor: 2.3 },
  // The player's run mode (control.js: the stick past its run threshold, or Shift; set as `fighter.runMode`, which
  // no AI ever sets): not a fighter hurrying but a man running, weapon carried low at his side, nothing guarded.
  // - speedFactor: footwork speed times this (the AI's run is `run.speedFactor`). 4.0 × 1.2 m/s × legs and gear: a fit man in a gambeson
  //   sprints at ~4.2 m/s with a sword (an unladen sprinter 7-9, a trot with kit 3-4), a man in plate ~2.5 (his gear's `foot`).
  // - stance: the upright, narrow run (no blade angle, no crouch; the guard stance's are the style's); `stagger` 0: the feet side by side,
  //   not one lead foot ahead of the other as in a guard (a runner's feet pass under him; the guard's 0.26 m stagger made one foot land
  //   0.25 m further than the other); lean: the trunk's forward lean into the run (rad; ~14 degrees with the stance's, where a sprinter has
  //   10-20 and a man at an easy run less); dip: knees a touch bent (share of height); bob: the body rises as the feet part and sinks
  //   as they pass (share of height, 0.045 = 8 cm asked of the hips, ~3 cm got through their muscles; a runner's centre of mass moves 5-8 cm);
  //   ease: how fast (per second) the run pose and the guard trade places (0.17 s to be 63% there).
  // - step: the footwork of a run (WORLD.step is a fighter's): each step takes `seconds`, the next foot goes once the last is `overlap` of the
  //   way, a step lands `lead` step-times ahead of the stance, a foot goes when the stance has drifted `threshold` m, and rises `lift` m.
  //   It was 0.15 s, 0.55, 1.4, 0.2, 0.12: each foot swung for 0.15 s and came back 0.16 s later, six foot-falls a second, a shuffle with the
  //   knees fixed at 60-90 degrees and the feet 5 cm off the floor. Now a swing of 0.42 s with the next foot away at 74% of it (a step every
  //   0.31 s: ~3.2 steps a second, 190 a minute, as a man runs 4.4 m/s; a foot on the floor ~0.2 s, both in the air a short moment), the
  //   landing 0.3 s of travel ahead of the stance (~0.45 m ahead of the hips as the foot lands; the foot lags its aim) and the ankle
  //   rising 0.4 m at the middle of the swing (heel to the seat, the knee driven up and forward to near level). The stride is aimed again
  //   through the swing (`retarget`, until `settle` of the swing has gone: nearly to the end, as a foot is placed as it comes down), so that it lands on the line he is now running, round a bend too.
  // - stairs: on a stair or a slope steeper than `slope` (rise per m) the stride is the old short quick step (`step`'s old values): a foot to
  //   a tread, as a man runs a flight, with no leaping stride to land past its edge or off the tread below.
  // - stance (its feet): `even` 1 sets the feet side by side, the same distance either side of his line (the guard's lead foot is nearer
  //   the middle than the rear one); at `width` 0.4 each foot is 0.0675 × 0.4 of his height off the middle (~4.7 cm at 1.75 m):
  //   a step width of ~9 cm, as a runner's feet land nearly under his line (real: 5-10 cm at a jog, less sprinting). It was
  //   width 0.55 with the guard's uneven feet (5 and 8 cm out, 13 cm apart). The width is now his own, walking or running
  //   (WORLD.gait.pose.track: his hips and thighs), in place of this one.
  // - kneeOut: which way a knee bends in the run: forward, and this much out to his side (the guard's is 0.35: a fighter's
  //   knees turned out over his toes). At 0.35 a run's deeply folded swing leg threw the knee 20-40 cm out from the hips (the
  //   thigh 50-60 degrees out from the body: a bow-legged, splayed run); a runner's knee travels nearly straight fore and aft.
  // - swing: the path of a run's swinging foot, laid out about his hips (physics.js runSwing), not straight from where it left
  //   the floor to where it lands: a cubic (Hermite) curve from the take-off to the landing in the frame moving with him,
  //   leaving with `back` (a share of the ground he covers in the swing) of travel backwards (the foot goes on back a moment
  //   as it comes off the toe and rises) and landing with `pull` of it (swept back under him as it lands rather than slapped
  //   down ahead: a runner's active landing). Laid straight from floor to floor (as it was) the foot hung 0.7 m behind his hips
  //   through the first third of the swing and reached 0.7 m ahead of them through the last: the legs split fore and aft, a lunge.
  // - heel: a planted foot behind his hips comes up on its ball as he goes on past it (physics.js heelRise): the ankle rises
  //   so that the leg is no longer than `reach` of its length (the knee still bent ~20 degrees as the toes leave the floor),
  //   up to `most` of his height (~14 cm: heel up, toes down). Held flat, the push-off foot 0.5 m behind him could only be
  //   reached by the hips coming down to it: they ran 10-13 cm below where the pose had them, a crouching, lunging run.
  // - arms: the arms of a run as a runner holds them (runHand): the upper arm swung fore and aft from the shoulder about `centre`
  //   rad (a little behind the trunk's line), by `swing` + `swingPerSpeed` × speed rad either way, at most `most` (~25 degrees at
  //   a jog, ~45 sprinting: the arms swing against the legs, and more as the legs swing more, keeping the turn of the body about
  //   its spine in balance), the elbow bent `elbow` rad (90 degrees), `elbowSwing` more as the hand comes forward and less as it
  //   goes back (80-100 degrees), the upper arm `abduct` rad out from the side, the hand `inward` (share of height) towards the
  //   middle at the front of its swing. Its phase is the legs': the knees apart fore and aft by `span` of the thigh's length is
  //   the full swing. (They were hand places at hip height, 0.12 of height out from the middle, swung by the feet, with a guard
  //   arm's elbow pole: the elbows 25-40 cm out from the middle, bent 50-95 degrees, the arms half straight and winged.)
  //   `tilt`: a short blade carried in a swinging hand turns this much with it.
  // - carry: what a hand carries in the run (physics.js carryKind). 'waist' (a one-handed weapon, or a two-handed one no longer
  //   than `small.length` m overall and no heavier than `small.mass` kg: a sword, a katana, a club, a pistol): held at the side
  //   of the waist, the upper arm `waist.flex` rad back and `waist.abduct` out, the elbow `waist.elbow` rad bent, swung
  //   `waist.swing` of a free arm's swing, the blade down and back along the thigh (`dir`); a two-handed one in the one hand,
  //   the other arm running free. 'pole' (a spear, a polearm, a staff: `leadAhead`, or longer than `poleFrom` m overall): at the
  //   ready, as a man runs with a spear: the middle of the grip `pole.hand` from his shoulder (shares of height: forward, down
  //   and in, in his trunk's frame, so it leans with him: before his waist, at his side),
  //   the shaft along `pole.dir` (forward and ~27 degrees up, a little across him, the butt trailing low behind), riding with
  //   the trunk. 'shoulder' (a long gun, a flag, a bow longer than `bowFrom` m, a heavy two-hander): up on the shoulder
  //   (`longHand`, `longDir`). `shield`: the shield arm, as `waist` (bent ~85 degrees, the board at his side). `reach`: how far
  //   back past the shoulder a held weapon's hand may go.
  // - recovery: the share of the usual stamina recovery (WORLD.staminaRecovery) he gets while running, so that the cost of running
  //   (CONTROL.run.staminaPerSecond) is a drain over minutes rather than being cancelled by his recovery.
  // - turn: the pose of a turn at a run (`fighter.turn` is the heading's rate in rad/s (of his path, the way his speed points, faster
  //   than `pathFrom` m/s: it lags his facing; of his facing slower), smoothed over `smooth` s, the time a runner takes to feel his
  //   own turn and lean into it; a straight run has none). The lean itself is physics, not a number here: the floor must push him
  //   in towards the curve's centre by v × turn m/s², so the push (through his centre of mass, or he would spin) leans him in by
  //   atan(v × turn / g), his whole body about the feet, and the feet are put out to the outside of it (pose.js `bank`; gait.js
  //   cornering, banking; WORLD.gait.corner for the most he can hold). He leans by his own lag, `lag` s. `lead`: the shoulders
  //   lead the turn by this many rad per rad/s (up to `leadMax`) while the hips lag it by `hipLag` per rad/s (up to `hipLagMax`),
  //   so the trunk winds into the turn and the hips follow the feet; `head`: the share of the lean the head takes back to level
  //   (the righting reflex: the eyes stay near the horizon, so the neck bends back out of the lean by this much of it).
  //   `full`, `gap`: the feet. Each lands on its side of the other with a gap of at least `gap` (a share of height) between them
  //   (a turn must not cross them); the step it takes round the curve is longer on the outer foot's arc and shorter on the
  //   inner, in proportion to its distance from the centre (see turnedStep). `full` is the rate (rad/s) from which the
  //   step is bent at all. (`gap` was 0.035 and 0.07 before 0.08: with the long stride of the flat the inside foot crossed the other in a sharp turn.)
  runMode: {
    speedFactor: 4,
    recovery: 0.25,
    turn: { smooth: 0.1, lag: 0.12, head: 0.6, lead: 0.1, leadMax: 0.25, hipLag: 0.07, hipLagMax: 0.18, full: 0.15, gap: 0.08, pathFrom: 1.5 },
    stance: { blade: 0, crouch: 0, width: 0.4, lean: 0.03, guardHeight: 0, stagger: 0, even: 1 },
    lean: 0.25, dip: 0.02, bob: 0.045, ease: 6,
    kneeOut: 0.06,
    swing: { back: 0.05, pull: 0.1 },
    heel: { reach: 0.98, most: 0.08 },
    arms: { span: 1.3, centre: -0.25, swing: 0.15, swingPerSpeed: 0.06, most: 0.8, elbow: 1.57, elbowSwing: 0.35, abduct: 0.12, inward: 0.025, tilt: 0.25 },
    step: { seconds: 0.42, overlap: 0.74, lead: 1.3, threshold: 0.2, lift: 0.4 },
    settle: 0.95,
    stairs: { slope: 0.15, step: { seconds: 0.15, overlap: 0.55, lead: 1.4, threshold: 0.2, lift: 0.12 } },
    carry: {
      small: { length: 1.25, mass: 1.6 }, poleFrom: 1.6, bowFrom: 1.25,
      waist: { flex: -0.12, abduct: 0.2, elbow: 0.5, swing: 0.25 }, dir: [-0.35, -1, 0.06],
      pole: { hand: [0.17, 0.15, -0.03], dir: [0.8, 0.56, -0.2] },
      longHand: [0.1, 0.62, 0.17], longDir: [0.45, 1, 0.1],
      shield: { flex: 0.05, abduct: 0.28, elbow: 1.45, swing: 0.3 },
      reach: -0.2,
    },
  },
  // Running, for every fighter that runs (physics/gait.js; the pose, carry, turn and stairs are WORLD.runMode's, the look of
  // the player's sprint, now everyone's run). Speeds in m/s, accelerations as shares of g, lengths as shares of leg length.
  // - forceRef, speedRef: the power of a fit young man (one leg's push over his weight, its muscle's top shortening speed
  //   at the foot, m/s): power 1. top: his sprint at power 1 (8.5 m/s: an athletic man; an average one ~6.5, an obese
  //   one ~4, a man in field plate ~4 flat out, his run ~2.5-3). runShare: a run that is not a sprint (an AI man's),
  //   base + aerobic × his aerobic fitness, between least and most of his top (a jog of ~3.4 m/s for an average man).
  //   legFloor: a run on legs worn to nothing (limbShares 0) still goes at this share.
  // - accel, brake: the stance gathers speed at accel × g × power × his kit's share (less as he nears his top speed, to
  //   `least` of it: ~0.75 s to 63% of it, ~1.7 s to 90%) and brakes at brake × g × the same. runFrom: faster than this
  //   (m/s) the feet take a run's strides, not the guard's quick steps. arrive: a man running to a place goes no faster
  //   than he can stop there braking at this share of his brake (he slows as he comes, rather than circling it).
  // - The stride (real runners: ~2.8 steps a second at a 3 m/s jog, ~3.6 at 6.5, ~4.1 at 8.5; contact ~0.28 s at a jog,
  //   ~0.1 s at a sprint): rate + ratePerSpeed × speed steps a second; a foot on the floor while the hips pass over
  //   contact × leg length (no longer than mostContact of a step), longer for a man short of power (his power, no less
  //   than leastPower, to the powerContact), and no longer than the leg reaches (gait.js pushOff: the foot then leaves
  //   behind him, off the toe); the swing is the rest of two steps. The foot lands land + landPerSpeed × speed (× leg
  //   length) ahead of the stance (~0.26 m at a jog, ~0.3 sprinting: a runner lands nearly under his hips; it was 0.35 +
  //   0.02, ~0.45 m, a reach with a straight leg) and rises lift + liftPerSpeed × speed, at most liftMost (~0.31 of the
  //   leg at a jog, 0.42 flat out; it was 0.14 + 0.05 with no cap: 0.57 of the leg sprinting, a heel to the seat his hips
  //   sank 13 cm to follow), less by tiredLift when spent.
  //   slowest: the stride is never laid out for less than this speed. threshold: as WORLD.step's. heelUp: the swing's
  //   height follows sin(pi t^heelUp) of its share t: the foot leaves the floor rising (the heel kicked up towards the
  //   seat), highest a third of the way through, not trailing low behind him.
  // - The lean (rad): lean + leanPerSpeed × speed, accelLean of his acceleration's angle to gravity (smoothed over
  //   accelSmooth s: forward gathering speed, back braking), tiredLean more when spent; within leanMost (back to -0.5, ~29
  //   degrees: a sprinter's hard stop sits well back, the trunk behind the feet; it was -0.3, which cut the lean of any hard brake).
  //   `lean` itself is the run's: walking only its acceleration's share and the speed's (gait.js runLean). accelLean 0.8 (was 0.6):
  //   the trunk carries most of the angle the floor's push makes (a sprint start ~40 degrees forward, a hard stop well back).
  // - corner: a turn at a run is a sideways force on the runner (v × his rate of turning, m/s²), which the stance foot gives him
  //   through the floor, leaning him in by atan(that over g) (so the force goes through his centre of mass). What he can give
  //   is the least of two things. The floor: `grip`, the friction coefficient of a shoe on dry ground (~1: leaning 45 degrees
  //   at the very most; his kit's balance below 1, heels, cuts it); and his leg: `legs` times his power, the sideways push of
  //   a fit man's stance leg over his weight (ankle, hip abductors and the quadriceps working at a slant: 0.7, a lean of 35
  //   degrees, the hard cut of a footballer; a sprint round a track bend asks 0.2). Less as his legs are hurt or tired
  //   (limbShares). Beyond it he cannot turn tighter: his heading turns no faster than that force carries his path (v ×
  //   turn = tan × g), so a sprint swings wide (a radius of v² / (tan × g): ~7 m at 7 m/s) and a jog turns sharper (~1.3 m at 3 m/s),
  //   and no man is asked to lean past what holds him. A runner does not run at a turn he cannot make: he slows for the angle he
  //   has still to turn (the stick's way, or his place's, from his heading) to the pace at which his grip takes him round it in
  //   `room` m of his way (gait.js cornerPace: his next stride or two; ~3 m/s for a right angle, 4 for a half of one, 6 for 20 degrees
  //   and no limit for a gentle bend), so a corridor's corner is taken at a trot, not at his sprint into the wall (4 m left the
  //   walk of Dunnottar's stair at the heavy door swinging into its wall). The forward push shares that grip: gathering speed is cut by the
  //   share of it the turn has used (gait.js cornerShare), so a man at the limit of a turn can only hold his speed.
  //   `roomLeast`: running to a place nearer than `room`, the room is the distance to it (no less than this), so that he is round the turn by there.
  // - limp: a leg weaker than the other by a share shortens its time bearing him by seconds × that share, and the step
  //   by length × it.
  // - walkRun: the Froude number (speed² over g × leg length) at which a man goes from a walk into a run (people: ~0.5;
  //   ~2 m/s for a man's legs): the slowest run (gait.js jogSpeed), the player's at the stick's run threshold.
  gait: {
    forceRef: 0.96, speedRef: 33, top: 8.5, runShare: { base: 0.35, aerobic: 0.3, least: 0.4, most: 0.68 }, legFloor: 0.25,
    accel: 1.15, brake: 0.75, least: 0.12, runFrom: 2.2, arrive: 0.6,
    rate: 2.2, ratePerSpeed: 0.22, contact: 0.95, mostContact: 0.9, leastPower: 0.35, powerContact: 0.5, slowest: 2.5,
    land: 0.25, landPerSpeed: 0.012, lift: 0.14, liftPerSpeed: 0.035, liftMost: 0.42, tiredLift: 0.35, threshold: 0.2, heelUp: 0.6,
    lean: 0.06, leanPerSpeed: 0.02, accelLean: 0.8, accelSmooth: 0.15, tiredLean: 0.15, leanMost: [-0.5, 0.75],
    limp: { seconds: 0.5, length: 0.4 },
    corner: { grip: 1, legs: 0.7, room: 2, roomLeast: 0.6 },
    walkRun: 0.5,
    // - switchBand: the walk-run switch (walkRun's speed on his own leg) holds a share either side of it, so that a man at that very
    //   pace does not flick between the two gaits each step (people go into a run a little faster than they drop back to a walk).
    // - blend: the time (s) the pose takes to go over from the walk's look to the run's and back (about one step).
    // - walkBrakeLean: the stop's sit-back. To brake at a (m/s²) the floor's push must come up through his centre of mass from a foot
    //   planted ahead of it, so the foot is put h × a / g ahead of his hips (h his hip height: `brakeReach` of that) and his hips sink
    //   `brakeDip` of his height for each g (the knees bent under him, sitting back). As hard as his legs brake (gait.js brake), no
    //   harder: a man without the power cannot sit back into a stop, he slows over more steps.
    switchBand: 0.08, blend: 0.22, brakeReach: 1, brakeDip: 0.05,
    // The walk (gait.js walkStride, preferredWalk), one gait with the run, by speed: under the walk-run switch the legs vault over a
    // stiff stance leg with both feet down for a moment each step and no flight; over it they bounce, with a flight.
    // - preferred: the Froude number (v² / g × hip height) of a man's own easy walk (~0.25 for people: 1.45 m/s on a 0.95 m hip),
    //   times his power (gaitBody) to `ability` (an old or heavy man walks slower: ~1.0-1.1 m/s), times his kit's footwork; slowest:
    //   the stick's lightest walk (m/s).
    // - step: the step's length, `step` × hip height × Froude^`stepExp` (Alexander's walking law: stride / h = 2.3 Fr^0.3; 1.25 here,
    //   a step of ~0.75 m at 1.4 m/s for a man, ~1.85 steps a second as people walk), shorter by his power to `stepPower` (a weak or
    //   heavy body takes shorter, more careful steps), and never more than `stepMost` of his leg.
    // - duty: the share of each stride a foot is down (`duty` less `dutyPerFroude` × Fr: ~0.62 at an easy walk, ~0.56 near the switch),
    //   more by `careful` × his want of power (an old man keeps both feet down longer); both feet are down for (2 duty - 1) of a step.
    // - land: the heel lands this share of a step ahead of his hips (they are midway between the feet as it lands). lift: the swing's
    //   ankle rises lift + liftPerFroude × Fr of his leg (the heel up off the toe behind him, the foot low as it passes).
    // - accel: the start and the stop of a walk, chosen (a man does not throw himself into a walk): no more than this share of g, and
    //   no more than his legs give (runChange).
    walk: {
      preferred: 0.25, ability: 0.3, slowest: 0.35,
      step: 1.25, stepExp: 0.3, stepPower: 0.25, stepMost: 1.05,
      duty: 0.66, dutyPerFroude: 0.2, careful: 0.12,
      land: 0.5, lift: 0.1, liftPerFroude: 0.15, threshold: 0.04,
      accel: 0.3,
    },
    // The body over the legs (gait.js gaitPose), walking and running, all of it from his build:
    // - track: each foot lands off his line by the more of `hip` × half his hip joints' span and `thigh` × his thigh's girth (skin
    //   radius: fat thighs must pass each other, so a heavy man's feet go wider, ~15 cm apart, a slight woman's ~10, a man's 12),
    //   narrower by `run` running (a runner's feet land nearly on one line).
    // - vault: walking, his hips rise over the stance leg and sink as the feet part: as far as a straight leg (`reach` of its length)
    //   from the hips to the foot ahead lets them, `vault` of it (the knee and ankle take out the rest: ~4 cm at an easy walk).
    // - sway: on one foot his hips go `sway` of the way out over it (more for a wide track: a heavy man waddles), less by `runSway`
    //   running, settling there as an inverted pendulum does (in sqrt(h / g) × `swayTime` s).
    // - list: the hip of the swinging leg drops `list` rad for hip muscles of a typical strength for his weight (`listRef`, hip
    //   force over weight), more as they are weaker for it (to `listMost`): the stance hip's abductors hold the pelvis up.
    // - pelvis: the pelvis turns with the legs, the hip of the forward leg forward, `pelvis` rad per leg length the feet are apart
    //   fore and aft (~4 degrees walking, ~8 running), at most `pelvisMost`; the shoulders turn `thorax` of it the other way.
    // - head: the head on the neck is a mass on a spring (gait.js headToss): it lags his trunk's speeding up and slowing, and drops
    //   and rebounds at each footfall, `hz` for a typical neck (neck muscle force over head mass, `neckRef`), damped `damping` (a
    //   neck steadies it in a nod or two), never more than `most` of his height; the hips' acceleration is smoothed over `smooth` s.
    // - arms: each arm swings with the opposite leg's thigh, `walk` × its angle walking and `run` × running, more as his legs are
    //   heavy for his arms (the turn of the legs about the spine the arms must answer: legs × leg length² over arms × arm length²,
    //   against `inertiaRef`, the root of it, within `inertiaRange`); the elbow is bent `walkElbow` rad at a slow walk to
    //   + `walkElbowFroude` × Fr, bending more as the hand comes forward (`walkElbowSwing`), and a runner's elbows as WORLD.runMode.arms;
    //   the arms hang off the trunk as his girth makes them (pose.js restArmAngle), no closer than WORLD.runMode.arms.abduct.
    pose: {
      track: { hip: 0.55, thigh: 0.8, run: 0.5 },
      vault: 0.45, reach: 0.98,
      sway: 0.5, runSway: 0.7, swayTime: 0.5,
      list: 0.05, listRef: 4.2, listMost: 0.12,
      pelvis: 0.08, pelvisMost: 0.18, thorax: 0.8,
      head: { hz: 2, neckRef: 50, damping: 0.35, most: 0.025, smooth: 0.03 },
      arms: { walk: 0.9, run: 1.05, inertiaRef: 5, inertiaRange: [0.8, 1.25], walkElbow: 0.2, walkElbowFroude: 0.7, walkElbowSwing: 0.15 },
    },
  },
  // Walking about (the player's walk mode): upright and square, feet under
  // the hips, no guard. Walking, it is the gait's walk (WORLD.gait.walk, gait.js), the arms with the legs; `strideHz` and
  // `runStrideHz` swing the carried hands only of a man running in his guard's pose.
  walk: { stance: { blade: 0, crouch: 0, width: 0.5, lean: 0.03, guardHeight: 0 }, strideHz: 0.9, runStrideHz: 1.5 },
  // Level mode, tending a wound (a bandage going on): the pose, as shares of a full dip and lean (the stoop over the hands at his side).
  tend: { dip: 0.04, lean: 0.12 },
  // The rallying gesture (command.js giveOrder, giveFireOrder; physics.js rallyPose): an order given, its giver raises his
  // weapon overhead for `seconds`, as a commander rallying his men, the hand eased up over `rise` s and back to his guard over
  // the last `fall` s. Held `reach` of his arm's length from the shoulder, `ahead` of that length before it (a little
  // forward of straight up, where the arm is strong and the men before him see it), the blade pointed `dir` (up, tipped forward).
  rally: { seconds: 1, rise: 0.2, fall: 0.3, reach: 0.93, ahead: 0.25, dir: [0.2, 1, 0] },
  // Level mode, a matchlock's damp or sabotaged powder (only in a stage's world; Battle Mode guns keep the shot's own `misfire`).
  // - misfire: the chance, per shot, that the charge does not fire. It is the old redstone-cut powder of the lore: one in
  //   four is bad (the Dunnottar note: "third misfire this week"), a hard but not hopeless gunner.
  // - misfireKinds: what a misfire is, by weight. `click` (the match drops, nothing is spent: he can pull again at once),
  //   `puff` (the pan flashes, the charge is wasted: a whole reload, as the old misfire), `reprime` (the pan is fouled but
  //   the ball is in: he must prime it again, `primeSeconds`, a third of a reload).
  // - hangFire: the chance, per shot that did not misfire, that it hangs: the charge smoulders and goes off after a
  //   delay of hangMin to hangMax s, from the barrel as it points then. One in six, and long enough (half a second to
  //   a second and a half) that a man walks out of the line, or into it, and a gunner may lower the gun, thinking it dead.
  damp: { misfire: 0.25, misfireKinds: { click: 0.3, puff: 0.4, reprime: 0.3 }, primeSeconds: 5, hangFire: 0.17, hangMin: 0.5, hangMax: 1.5 },
  // Out this long (s), a body is left where it lies: no more simulation for it.
  goneSeconds: 20,
  // m/s: faster than this, a man cannot go on loading a gun (he waits).
  reloadMaxSpeed: 0.6,
  // A throw from the hold: `seconds` of the thrower's leg force, the top
  // of the man pulled across and `down`, his hips pushed back (`hipShare`).
  throw: { seconds: 0.3, down: 0.6, hipShare: 0.6 },
  // Trained grappling (physics/grappling.js grapplingOf): a style's `grappling` (0 none, 1 a judoka's or a wrestler's;
  // `untaught` where it says nothing: the rough-and-tumble any fighting man knows) as his skill makes it (× 0.5 + skill).
  // Between two men, `leverage` of the hold's force for each unit one's passes the other's, within [least, most]
  // (grappleEdge): the pinner's weight put where it pins (the cross-face, the hips), the man under him bridging and shrimping
  // out from under a novice's weight; a heavier man's strength still counts as its own.
  grappling: { untaught: 0.3, leverage: 1, least: 0.35, most: 2 },
  // The takedown (a shot at the legs: physics/grappling.js shootStep): a level change and a drive in at the hips from within
  // `from` m (pelvis to pelvis), a rush of `duration` s (MOVES.takedown); meeting his hips within `contact` m, `drop` s or more
  // after it started (the level change and the step in take that long from however close), it is decided.
  // Sprawled (his legs thrown back, his weight on the shooter's head): his grappling × `sprawl`, as fresh as he is, only
  // `underStrike` as often with his own blow out (his weight on his front foot: the shot timed under the punch), less
  // `setup` × the shooter's grappling (a shot set up, a feint first); a stuffed shot leaves the shooter `stuffed` s on his
  // knees under him, his next attempt as long off. Got in on the legs, he is driven over as the shooter's grappling (+ `base`)
  // and their weights (√ of the masses' ratio) say, thrown back at `push` m/s off his feet with his legs gathered in, the
  // shooter on top of him.
  takedown: { from: 1.3, contact: 0.62, drop: 0.2, sprawl: 0.9, underStrike: 0.35, setup: 0.15, stuffed: 0.8, base: 0.1, push: 1.4 },
  // A shoulder throw (judo's seoi nage: physics/grappling.js shoulderThrowOf): the legs bear his own weight and `bear` of the man's
  // on his back, and what they push past that over `lift` m, with the arms' pull (`pullShare` of their push, over `pull` m), throws
  // him, at `angle` rad above level, turning over a lever of `spin` m; a stall leaves the thrower off balance `stallSeconds`. Two of
  // a weight (~75 kg, legs ~2× his weight): thrown at ~3.5 m/s off the shoulder; a man of 45 kg at ~5 m/s, a few metres; one of
  // ~120 kg or more is not lifted at all, unless his balance is broken first: `kuzushi` of the load comes off for each unit the
  // thrower's grappling passes the man's (grappling.js grappleOver: a judoka pulls a boxer onto his toes; the man's own
  // weight goes over with him), as Kanō's small men threw big ones.
  shoulderThrow: { kuzushi: 0.6, bear: 0.7, lift: 0.8, pullShare: 0.5, pull: 0.8, angle: 0.5, spin: 0.7, stallSeconds: 0.6 },
  // Hitting the floor or another body. A part meeting the floor faster than
  // `minSpeed` (m/s) takes the speed beyond it: the head as a blow to the
  // head (`head` of it, the arms and shoulders breaking part of a fall), the
  // rest as damage to the part (`body` of it), less what armour spreads,
  // less again for dense bone. A hand or elbow landing faster than
  // `fractureSpeed` × bone density breaks the joint (two bodies meeting: `crash`),
  // for a body of `referenceKg` (with all he wears); the landing loads the arm as
  // the root of the mass behind it, so a lighter body's holds faster and a
  // heavier one's gives slower (physics.js landingLoad; terrain's ankle too).
  // `referenceKg` is the man the bone's strength is measured against
  // (body.js BODY.bone: 1.75 m, a medium frame) at an ordinary build (~BMI 24.5).
  // A hard blow to the trunk (a fall on it, a collision) is injury to it
  // (WORLD.injury), not bleeding: one fall is a bruise; fall after fall, or
  // trampled in a crush, a man can die of it. (It used to bleed inside, as a
  // wound does, and a man in plate battered without a cut bled out.)
  impact: { minSpeed: 2.2, head: 0.6, body: 1.0, fractureSpeed: 9.5, referenceKg: 75 },
  // Injury piling up, from blows, falls and collisions alike (in each part's
  // damage capacity, uncapped): the trunk past `trunkFatal` and he dies of
  // his injuries; the head past `headFatal`, the skull breaks; an arm or leg
  // past `limbBreak`, it breaks (a leg: down, then crawling). Before that,
  // a battered trunk saps him, as blood loss does (to `shockStrength` of his
  // strength at the fatal mark). These are each part's health (partHealth:
  // 1 at none, 0 at the mark), and his health (bodyHarm, the health bar) is
  // above all the head's and the trunk's: a limb gone or broken costs
  // `limbWeight` of it (he lives without it), and the blood lost its share of
  // what collapses him. Injury, not bleeding, ends most fights with blades.
  // `severed`: a limb cut off is not a limb hurt: the loss of it (the shock, the blood vessels, a part of him gone) weighs on him
  // `base` plus `perMass` times the share of his body's mass that went with it, by the joint it came off at (`share`: Dempster's
  // segment masses: a hand 0.6%, forearm and hand 2.2%, the whole arm 5%; a foot 1.45%, shank and foot 6.1%, the whole leg 16.1%):
  // a hand ~0.27, a forearm ~0.31, an arm ~0.38, a foot ~0.29, a shank ~0.4, a leg ~0.65; the blood it loses on top.
  // `fractured`: a bone broken by a blow is itself an injury (the user's call, 2026-11-09: a man killed only by a limb off
  // or by bleeding, never by a stove-in chest, is not real): the ribs broken add `fractured` of a part's capacity to the
  // trunk's injury, and as much again for each e-fold of the force past what breaks them (body.fracture.rib: more ribs
  // broken and driven in, the lungs and heart behind them: a flail chest); so a lance's ten times the breaking force adds
  // a fifth of what kills (0.5 of trunkFatal's 2.5), a fist's just past it a sixteenth (0.4, then 0.25, were too much: a
  // lance's thrusts on foot into plate killed Sir Edric in two, then three); a limb's long bone broken
  // by the force of one blow breaks it at once (body.fracture by bone, physics.js bluntConsequences), as its injury piling
  // past `limbBreak` does. `chestJoules`: the ribs' injury is as deep as the chest is driven in, by the energy of the blow
  // that reached it past the armour, in full from this (× BODY.toughness): Kroell's 23 kg pendulum at 4.3 m/s, ~216 J, the
  // rib fractures of the chest's tolerance (Kroell et al. 1974); a lance's light jab whose peak force cracks a rib (its
  // contact short and stiff) drives in a few joules and hurts as little.
  // `drainSeconds`: the injury a blow does to the head or the trunk is felt over the seconds after it (physics.js injure,
  // drainInjury), the whole of what kills (trunkFatal, headFatal) in this long, a wound deeper than that the faster (all
  // of it in this long): a man run through the heart or with his chest stove in lives on a few seconds, falls and dies,
  // not on the spot. With the heart stopped the brain keeps
  // consciousness for 5-10 s on the oxygen in it (Rossen, Kabat & Anderson 1943, Arch. Neurol. Psychiatry 50: 510-528:
  // sudden arrest of the cerebral circulation, unconscious in 5-11 s, mean 6.8 s), and a man shot through the heart has
  // 10-15 s of voluntary action (DiMaio, Gunshot Wounds, 2nd ed., 1999); a wound short of that is felt (the shock of it,
  // the blood going) as fast. A point through the brain is at once (physics.js: stabbed through the head), as the head off is.
  // `ribBreath`: with ribs broken, the share of his breath's recovery left (physics.js stamina): the pain splints the chest and
  // he breathes shallow; a man's vital capacity with rib fractures is down by about a third to a half in the first days
  // (studies of rib-fracture patients' spirometry; unverified figure), taken here as the middle of it.
  injury: { ribBreath: 0.6, trunkFatal: 2.5, headFatal: 2.2, limbBreak: 1.8, fractured: 0.15, chestJoules: 216, shockStrength: 0.6, limbWeight: 0.12, drainSeconds: 10,
    severed: { base: 0.25, perMass: 2.5, share: { wrist: 0.006, elbow: 0.022, shoulder: 0.05, ankle: 0.0145, knee: 0.061, hip: 0.161 } } },
  // Firing: the recoil's peak force is its impulse over `seconds` (the
  // gun's kick spread through a braced hand, or a stock into the shoulder).
  // Against the gun hand's strength (N; `reference` an average man's) the
  // aim steadies or shakes (spread × √(reference / strength), between
  // `steadiest` and `shakiest`); past `snapOver` × his strength the arm may
  // snap, the likelier the further past (`snapRise` per share beyond it).
  // Only the frailest: an ordinary man is bruised by a matchlock, not broken.
  // `rockedOver`: a long gun's kick over the shooter's whole mass (m/s) past which it rocks him off balance (a shotgun in a light body); `rocked`: how hard.
  recoil: { seconds: 0.015, longGunSeconds: 0.03, reference: 250, steadiest: 0.75, shakiest: 1.7, snapOver: 3.5, snapRise: 2, rockedOver: 0.24, rocked: 0.9 },
  // Running, nobody within `relaxFrom` m: the hands come down from the
  // guard and swing (`swing`, heights), back up within `guardFrom` m. Running:
  // flagged so by the AI, or faster than `runningSpeed` m/s. Walking forward faster than `walkFrom` of the slowest walk
  // (WORLD.gait.walk.slowest: ~0.3 m/s) with nobody within `relaxFrom`, he walks the gait's walk (physics.js walksFree), not the guard's.
  runCarry: { relaxFrom: 4, guardFrom: 2.6, swing: 0.07, ease: 4, runningSpeed: 2.5, walkFrom: 0.85 },
  // Detail by the size of the fight (fighters in all): up to `full`, every
  // fighter exactly as in a one-on-one; up to `grid`, the same physics, near
  // pairs found through a spatial grid; up to `coarse`, a fighter with no
  // fighter not in an exchange (not striking, struck at, just hit, held or
  // rising) steps once in `stride[3]` substeps; beyond, once in `stride[4]`,
  // and if no enemy is within `engageRange` m and he is standing he is a
  // proxy — no particle physics, his body eased (`proxyFollow` /s) to the
  // pose his muscles want — until he is engaged again. In both, a hand or
  // blade not striking is tested for contact every other substep. The
  // player's fighter (world.keepFull) is always in full.
  // `proxyEvery`: a proxy's pose is worked out every this many steps (spread over them), for that span.
  // `ghostEvery`: the same for a ghost on foot (src/tableduel.js: far off, unperceived, fighting by the table), 10 Hz, as the KB
  // spec's far tiers are; drawn eased from pose to pose as any proxy is (main.js smoothProxies).
  // A rider goes by the same rules (his horse carries him through them: seatRider), but a horse closes on a man some
  // five times as fast as a man on foot does, so the `engageRange` he is measured by is lengthened by `riderLead` s of his
  // horse's pace (a gallop's 10 m/s: 3 m more, the ground it covers while a blow is wound up), and he is in the physics
  // by the time he is on his man, not after.
  // `horse`: in a big fight (tier 3 or 4) a horse with no enemy, man or horse, within `range` m (more `lead` s of its
  // own pace, and of the other horse's: a charge is stepped in full before it arrives), its rider (if any) not in full,
  // standing and on the ground, is 'coarse': it steps on a coarse man's substeps (`stride`, in step with its coarse
  // rider), that much further. Its body is a pose on its legs, its own springs a few Hz (a turn's bank 1 Hz, the seat
  // 1.6), stable and smooth at the 120 Hz that leaves it. A horse near the enemy, charging, falling or in the air, or
  // under a rider in an exchange, is stepped every substep.
  tiers: {
    full: 6, grid: 16, coarse: 32, engageRange: 3, hitMemory: 0.6, stride: { 3: 2, 4: 4 }, proxyFollow: 12, proxyEvery: 2, ghostEvery: 6,
    riderLead: 0.3,
    // range: a lance's length past a horse's (~6 m from its centre to a foe's) and room to turn; lead: a second at its pace.
    horse: { range: 8, lead: 1 },
    // `unseen`: in a big fight (tier 3 or 4) played as one man, an exchange the player does not perceive (ai.js AI.perceive:
    // beyond 8 m and out of his view, or past 25 m), no man within reach of it perceived (a shooter at a man he sees is
    // not at hand: physics.js markSeenExchanges), steps on one substep in `stride`, that
    // much further: 240 Hz, not 480. Detail from the player outward: the exchanges he sees are stepped in full, the ones he
    // cannot are still the same physics (the same bodies, muscles, contacts and blows, in the same order) at half the
    // rate. 2, not the coarse stride's 4: a cut's point goes some 15-25 m/s, a punch's fist ~10, and the contacts are
    // tested where the parts are, not swept, so a substep must not carry a point far past a blade or a forearm it meets
    // (a blade's radius ~1.2 cm, a forearm's ~4: a pair 2.5-8 cm). At 240 Hz a 20 m/s point goes 8 cm a substep, about
    // the depth of a forearm and the blade meeting it; at 120 Hz 17 cm, past either. Stride 2 halves what the pair costs
    // where a big battle's step goes (integrate, constraints, joint limits, the ground, the contacts: most of it to the
    // men in exchanges, the coarse and the poses costing little). Not unseen: a man held, holding or picking something up
    // (the holds pull every substep: physics/grappling.js), on a horse (his seat goes with the horse's), or the player's
    // own (world.keepFull).
    // `far` (m): an exchange he perceives but whose men are both this far from him or further (hips to his hips) steps so
    // too; his own and any within it stay in full. The camera follows him from ~30 m (the story battles' views) with a 40°
    // field (render.js), so a man 15 m off is 30-45 m from it, where a frame 22-33 m high puts the 8 cm a point goes in a
    // 240 Hz substep at 2-4 px of a phone's 800 px: a blade meeting a forearm a substep late is not to be told from one
    // meeting it on time. Within it is the fight he is in and the ones next to it (AI.perceive.close's 8 m and a man's
    // run on), the blows he watches land and may walk into: those in full.
    unseen: { stride: 2, far: 15 },
  },
  // m each side of the centre the sides start: a few steps apart, room to come on (further when someone carries a gun).
  startApart: 1.6,
  // m past the longest weapon's length (and half its grip) the pair starts apart.
  startBeyondReach: 1.0,
  teamStartApart: 1.1,
  gunStartApart: 4.0,
  // The clinch: hands locked behind the neck; it breaks when the defender's
  // strength wins or the time runs out.
  // reachSeconds: time the hands have to get to the neck before the clinch is abandoned.
  // driveShare: of a sumo's leg force (less his man's) that drives his man back in the clinch.
  // `release`: a held hand pulled this far (m) from the neck has lost its grip.
  clinch: { lockDistance: 0.14, range: 0.95, pullDown: 0.08, reachSeconds: 0.6, driveShare: 0.85, release: 0.55 },
  // Leg kicks add up: the speed change each kick gives the struck leg
  // (m/s, summed) until it gives way — some 20 hard low kicks from a heavy
  // man into a lightweight's thigh, many more the other way. After it first
  // gives, it buckles again at each further share of capacity, not at every
  // touch; in between the damaged leg is weaker and the stance less steady.
  legCapacity: 24,
  legGivesAgainEvery: 0.6,
  // Speed change (m/s, summed over blows) a segment takes before it is
  // seriously hurt and shows fully red: a face about a dozen hard shots,
  // a trunk two dozen body shots, a forearm a lot of blocking.
  damageCapacity: { head: 26, trunk: 16, Forearm: 30, UpperArm: 30, Thigh: 12, Shank: 12 },
  // The tissue under a blunt blow is hurt by the stress of the contact, not only by the part's speed change: by how deep
  // it is pressed in (the compression the chest's injury follows, Viano and Lau's viscous criterion; a bruise, a crushed
  // muscle, a cracked bone all go by it). For one impulse a striking face of radius a presses in as 1/√a: on a soft body
  // a flat face's stiffness is ∝ a (Boussinesq), so its peak force is ∝ √a and the depth, force over stiffness, ∝ 1/√a.
  // The capacities above were set by gloved blows and kicks, so a striking face narrower than the glove's (`radius`, m:
  // WORLD.fists.gloved) hurts the part √(radius / a) times its speed change (a bare fist 0.042 m: ~1.24; a mace's head
  // 0.036: ~1.34), to `most` (narrower still, the flesh wraps round it and the patch is the flesh's, not the striker's).
  // A broader face than the glove's is as the glove. The brain's strain (the head's speed change) is not the tissue's:
  // it is left as it is (applyHeadDamage). (A bare fist hurt as a glove did before, and a club's shaft as a cushion.)
  contactStress: { radius: 0.065, most: 1.5 },
  blockedDamageShare: 0.35,
  downSecondsMin: 3,
  downSecondsRange: 4,
  knockdownsToStop: 3,
  // Weapons on the floor and in the hand: a fall or knockdown shakes the
  // grip loose this often (a knockout always); a man without a weapon who
  // reaches one on the floor stoops `pickupSeconds` to take it, and gives
  // up if he has not got his hand to it (within `pickupReach` m) in `pickupGiveUp` s.
  // A weapon heavier than `heavyFrom` kg is slower to raise (against gravity)
  // and to bring back after the blow (its momentum to stop): the windup and
  // the recovery take √(mass / heavyFrom) as long, and each blow costs
  // mass / heavyFrom times the stamina. The swing itself is the muscles'
  // (inertia and Hill already slow it). It is harder to steer, too: its aim
  // wanders `heavyAimJitter` m (each way, per unit of mass over heavyFrom), so
  // a great club finds the head less often than the shoulder.
  // A shield lost: in a fall, most likely (`dropOnFall`: the arm goes out to
  // break the fall and lets go of the grip), or wrenched off the arm by blows on it:
  // each strains the hold by its impulse, more the further from the grip it
  // lands (it twists the shield on the arm: × 1 + offset / the shield's reach),
  // against `wrench` N·s × the shield's `hold` (SHIELDS) × his grip (against
  // the reference); the strain eases at `strainLeak` a second, and past 1 the
  // shield goes. Or with the arm that held it broken or gone. On the floor it
  // is a plate of its own weight; a man of a shield style without his takes it up again.
  // A blow on the shield turns the arm about the shoulder (its impulse × its
  // lever from the shoulder); the arm holds it in line against up to its force
  // at the hand × its length for `holdSeconds` (a heater and arm, ~1 kg·m²
  // about the shoulder, are turned past ~11° (θ = J² / 2IT) by J ~6 N·m·s against
  // the ~100 N·m a shoulder has sideways: ~0.03 s of the ~200 N·m it pushes
  // with), and only `unbraced` of that unless he is blocking, set for the blow.
  // Past that the arm gives: the excess share of the impulse throws the shield
  // arm, the blow drives on past it (thrown back only by what the arm held),
  // and the guard is open, the arm going with the blow, for up to `open` s
  // (the whole of it at half the impulse over).
  // A blow meeting the face at a slant (its closing speed under `glance` of
  // its speed) glances along it and goes on, past the rim if that is where it goes.
  // A blade in it is turned back out about the hand up to `turnStep` rad a substep.
  // `wall` and `roof`: where the shield hand goes (heights) in a testudo
  // (formation.js): square before the chest, or up over the head; `roofTilt`,
  // how far forward a raised shield leans (of its facing).
  shield: { dropOnFall: 0.75, wrench: 60, strainLeak: 1, holdSeconds: 0.03, unbraced: 0.6, open: 0.4, glance: 0.45, turnStep: 0.5, wall: [0.36, 0.7, 0.1], roof: [0.26, 0.96, 0.03], roofTilt: 1.1 },
  weapons: {
    dropOnFall: 0.35, pickupSeconds: 0.45, pickupReach: 0.4, pickupGiveUp: 2, heavyFrom: 3.2, heavyAimJitter: 0.45,
    // What a stroke costs by the weapon (physics/effort.js swingEffort): `share` of a move's cost is the weapon's own work,
    // in proportion to its inertia (swing) or mass (thrust) against the move's reference weapon (`ref`, the katana, unless the
    // move names its `refWeapon`), up to `cap` times it. A light weapon costs less than the sword the move was set for, a
    // heavy one more; past `heavyFrom` the lift above still applies if it is more.
    effort: { share: 0.3, cap: 3, ref: 'katana' },
  },
  // Weapons and shields wear and break from what they meet (physics/wear.js; what they are made of, weapons.js MATERIALS).
  wear: {
    // Of the work of a deep cut, the share that is the edge's own pressure parting the tissue (the rest is the wedge forcing
    // it apart and the flanks' friction, which a dull edge does as well): an edge `w` times its fresh width needs
    // (1 − press) + press·w the force, so goes in as far on 1/that of the blow, the rest landing as the flat. (Knife
    // sharpness testing: a dull edge needs 3-5× the force to start a cut; through flesh a deep one takes ~1.5-2×.)
    press: 0.35,
    // The widest an edge grows (× fresh): a fully rolled and notched edge ~0.3 mm across, a fresh one ~30 µm.
    flat: 10,
    // What dulls an edge on armour goes as its proof against a cut squared (plate 0.9 → 0.8, mail 0.6 → 0.36, quilting
    // 0.3 → 0.09): hard rings and plate turn an edge, cloth and flesh barely touch it. Bone under them: `bone`.
    bone: 0.02,
    // A head set this far (m) or more out from the hands is on a wooden haft (weapons.js buildOf): a spear's, a polearm's.
    shaftFrom: 0.4,
    // The reference blade a material's `blade.strength` is for: an arming sword's (radius m, the blade's section; length m).
    // A blade's strength goes as its section cubed (the bending modulus) over its length (the lever on it): a rapier's
    // slender blade has a quarter of it, a dagger's short one 1.6×.
    blade: { radius: 0.012, length: 0.85 },
    // The reference shaft: the war spear's ~3.6 cm of ash (radius m), the one WORLD.mount.brace.shaft is the strength of.
    // A shaft's strength goes as its radius cubed (bending modulus): a lance's 5 cm three times it, a naginata's 2.8 cm 0.5.
    shaft: 0.018,
    // Driven along its length a shaft is a column, held at the front hand, its head on what stops it: it fails by buckling,
    // Euler's π²EI/L², I = πr⁴/4, over its free wood L, from the front hand to where the head's socket or its langets begin.
    // The war spear's (r 1.8 cm of ash, E ≈ 12 GPa: USDA Wood Handbook, white ash; L its 1.45 m `strikeFrom`) buckles at
    // ~4.6 kN: the brace figure's ~4 kN, so `column` (m) is that reference length. A shaft stockier than it (shorter, or
    // thicker for its length) is as much stronger along it as Euler says, r⁴/L²: a hasta's short 0.9 m 2.3×, a war hammer's
    // 0.8 m of wood below its langets 3.3×. A longer, slenderer one buckles sooner but bows far before its wood snaps (a
    // pike's whip: the bend that breaks it, MOR·S/P, grows as its buckling load falls), so it keeps its section's r³ (above).
    column: 1.45,
    // How far a point's drive is stopped in (m): `flesh` the 0.25 m the brace's 1,000 J is over (a set shaft gives at ~4
    // kN), wherever it goes in (through mail, lamellar or cloth as through skin: it still goes in); on rigid plate that turns
    // it, or armour proof against a point to `proof` or more, it stops dead within `plate`: the 1-2 cm of padding under it
    // and the man knocked back give some 6 cm (a war spear's shaft then bears ~240 J square on plate: a hard two-handed
    // thrust, 150-170 J, snaps the odd weak one); into a shield, `shield`: the point in the board and the arm and the man
    // behind it giving ~12 cm.
    stop: { flesh: 0.25, plate: 0.06, proof: 0.8, shield: 0.12, bone: 0.03 },
    // `bone`: a point that meets bone under the flesh (a rib, the skull, a long bone on its line: physics.js pointOnBone) is
    // stopped there, over the flesh in front of the bone (physics/blunt.js bluntFlesh: a few mm over the skull and the
    // shin, 2-3 cm over the ribs of a lean man) and this much more: the bone's own give, the rib cage's spring and the head
    // or the limb knocked back with it. Through a gap between the ribs it goes on into flesh (`flesh`).
    // The rib cage's bars where a point meets them (m): the ribs ~1.5-2 cm broad, their spaces ~1.5-2 cm (Gray's Anatomy;
    // the intercostal spaces widest in front); a rib is a rounded bar, and a point stops on its crown, the middle ~8 mm of
    // it (`broad`), sliding off its rounded edges into the space beside it: by where it lands, about one square thrust in
    // four into the chest.
    ribs: { pitch: 0.035, broad: 0.008 },
    // A long bone is round as a rib is: a point meets it square only over its crown, this share of its radius either side
    // of the line through its middle (as a rib's ~8 mm crown of its ~18 mm breadth); off it, it skids round the bone into
    // the flesh beside it, as off a breastplate's curve.
    crown: 0.45,
    // What a bone holds a point with before the point breaks into it (N): a rib's thin cortex, cracked as a rib is under a
    // few hundred newtons (isolated human ribs bent fail at ~0.1-0.4 kN: Kemper et al., Stapp Car Crash Journal 49, 2005;
    // from memory, unverified; braced in the cage by its neighbours, the top of that); the skull's vault, which turns knife points and breaks their tips off (forensic stab
    // studies; an estimate of ~2 kN); a long bone's cortex, 5-8 mm of compact bone, ~4 kN. A spear's or a lance's shaft
    // drives at its few kN and goes through them; a rapier's blade bows at a few hundred newtons and is stopped on them.
    bones: { rib: 400, skull: 2000, long: 4000 },
    // A blade driven on its point is a column (physics/wear.js bladeColumn). `section`: the reference sword's
    // (WORLD.wear.blade: an arming sword's) at the middle of its blade, across its flat and through it (m): ~4 cm by 5.5 mm
    // on the Oakeshott type XII and XIV swords measured (Oakeshott, *Records of the Medieval Sword*, 1991); a blade with
    // no section of its own (weapons.js `build.section`) is this scaled by its radius. It bows at ~2 kN, far past any
    // thrust a man makes on it; a rapier's slender blade at a few hundred newtons.
    point: { section: [0.04, 0.0055] },
    // A blow across a shaft breaks it at this share of what it carries along its length: a pole bends between the hands
    // (ash's ~100 MPa over a 3.6 cm section is ~450 N·m: a kN or two at the blow, over the few cm it bows: some hundreds of J).
    across: 0.3,
    // Of a blow on a shield board, the share of each kind of harm that hacks it: an edge's wedge splits it along the grain,
    // a blunt head's crush cracks it less for its joules, a point punches a hole.
    split: { cut: 1, blunt: 0.35, pierce: 0.25 },
  },
  // A long point: a couched lance, or a thrust with a weapon this long (m, shaft and all) or longer
  // (the 3.3 m war lance; not a 2.25 m spear). It comes on a line from far out: a man steps off that
  // line rather than back along it (AI.offLine), and a shield is put on the line to meet it.
  longPoint: 3,
  // A side of `minSide` or more has a leader, the man nearest its middle at
  // the start, and he carries its standard if its faction has one (FACTIONS).
  // Without a banner colour of its own, a side's flag is its corner's.
  // A leader who shoots, whose side is more than `shooters` (a share) men who shoot (bow, crossbow, gun), keeps his
  // weapon and wears the standard on his back (physics.js raiseStandards): he fights the way the bulk of his men do.
  // Set at a majority: the Xiongnu and the Parthians all horse archers but a few spears; a side of mostly hand-to-hand
  // men with some archers (the Visigoths') keeps its standard in its leader's hands.
  standard: { minSide: 4, shooters: 0.5, colours: { red: '#b3161b', blue: '#1f3f8a' } },
  // Holding the last man down. Pinners kneel beside him (hips this share of
  // height lower, leaning in), lock their hands on his chest and hips once
  // within `lockDistance` (m), and press with this share of their weight;
  // the hands let go past `release` m. Held with his trunk below `lowNeck` × his standing neck
  // height for `seconds`, he is beaten. Trying to rise under the hold and
  // failing, he tries again after `retry` s. At most `pinners` at once. The
  // hold presses and holds; it never strikes and adds no harm.
  // A man held down who is not out fights it: he tries to get up `struggleAfter` s into the hold.
  // The grip pulls like a spring of `gripStiffness` N/m, up to `gripShare` of the arm's strike force.
  // Crawling on the knees (a broken leg, or a badly hurt man who has lost
  // his nerve): knees and hands to the floor, a knee-walk of `stride` × height
  // per step at `strideHz` at full pace, the body low (`dip`) and over the
  // hands (`lean`); `speed` × footSpeed at most (~0.35 m/s), gathered
  // at `accel` × footAcceleration. A man crawling is out of the fight. He
  // turns only by stepping round, the outer knee taking the longer stride:
  // at most `turnSpeed` rad/s at full pace, `turnOnSpot` of that shuffling
  // round where he is; `turnStride`: how much longer the outer knee's step.
  // On his knees with the pain (a lash, physics/whip.js): how far the hips drop and the trunk bows.
  pain: { dip: 0.27, lean: 0.35 },
  // The stance on all fours (crawlStance): each knee under the hip joint, and
  // out from it by `thighApart` × the thigh's radius over a lean man's
  // (`leanThigh` m): thick thighs meet and push the knees apart, so a thin man
  // crawls knees nearly together and a heavy one well apart; each foot `footOut` of his height further out, the
  // hands out from the shoulders by `armApart` of the arm's thickness.
  // strike: a blow of the hand from his knees (only the player's: his own crawl, or one he was put to with his weapon still in hand) has this share of the mass
  // behind it, aimed low (in a stage he is seen the later for it: levelmode/awareness.js crawlSight). Crawling costs no stamina
  // (he gets his breath back as he would standing).
  // A man on his feet walking or running into one on the floor (physics.js trodOver): `from` m/s closing the least that counts;
  // `legDrive` the share of his weight behind his leg (the hips and the planted leg driving it on); `restitution` the bounce;
  // a man on his knees shoved `flatFrom` m/s or more is knocked flat; a leg stopped by `tripFrom` m/s or more trips the walker.
  // A walk (~1.4 m/s) into a man his weight trips no one: he is stopped; a heavy man jogging into a light one knocks him flat
  // and keeps his feet; a light man running into a heavy one goes over him.
  trod: { from: 0.8, legDrive: 0.25, restitution: 0.1, flatFrom: 0.5, tripFrom: 2 },
  crawl: { strike: 0.35, speed: 0.3, accel: 0.3, strideHz: 1.1, stride: 0.06, dip: 0.3, lean: 1.1, turnSpeed: 0.7, turnOnSpot: 0.35, turnStride: 0.6, thighApart: 2, leanThigh: 0.06, footOut: 0.008, armApart: 0.8 },
  // Footing on a body (physics/footing.js): a foot or a hoof coming down on a man on the floor. `grip`: the friction
  // of a sole (leather, a hoof's horn) on cloth, flesh and leather over a body, ~0.5 (leather on cloth 0.4-0.6; on
  // wet or polished steel less, on a gambeson more): the leg's line further than atan(grip) (~27°) off the surface's
  // normal slides off it. `least` m: a part no higher off the floor than this where the sole lands is no step (a
  // forearm or a shin lying flat: the sole's give and the ground's own unevenness). `most`: the highest top a stepping
  // sole comes down on, as a share of the stepper's leg (hip to sole): a leg lifted to a high step, the thigh near level
  // (a man's ~0.68 m: a chair's seat is a step, a crawler's back at ~0.6 m a high one, a man getting up, his head at a
  // metre, is no step at all: the leg meets his side, physics.js trodOver).
  // `stepOver`: a man not hurrying (slower than `below` m/s: a walk, a jog, not a run) and not broken watches where he puts his
  // feet and steps over a body lying low, no higher than `height` of his leg (a man lying flat, ~0.25-0.3 m: a long step over
  // him); a crawler (moving under him, his back ~0.6 m) is not stepped over, and a man running or fleeing comes down where his stride lands.
  // `kick`: a man going fast (running, fleeing) whose stride meets a man lying on the floor does not step up onto him: his swinging
  // foot runs into him. The swing foot moves `swing` times his own pace; what meets the body is the leg (its mass, swung from the
  // hip) against the part it strikes (its standing mass, physics.js struckMassOf: the floor behind a lying man takes the rest);
  // the impulse (their reduced mass times the closing speed) is a blunt kick to that part (crashHarm) and shoves the man along,
  // and checks the runner by that impulse over his own mass (WORLD.balance.massShare of him): a light man kicking into a heavy
  // armoured body is checked the most, and trips only past what his legs hold.
  bodyFooting: { grip: 0.5, least: 0.03, most: 0.75, stepOver: { below: 2.2, height: 0.45 }, kick: { swing: 2 } },
  // The press of a crowd (physics/press.js): bodies in contact (pushApart's trunk and shoulder touches) carry force man to man.
  // Each man's feet hold what bears on him up to the ground's grip on his weight (WORLD.crash.brace `grip`, ~0.7, less on a slope
  // the push runs down: μ cos θ − sin θ); a man stepping into the man before him drives instead, `push` of his weight along his
  // way (a man leaning a shoulder into another sustains ~300-500 N, 0.4-0.7 of his weight; set at the middle). What a man neither
  // holds nor passes on to the man before him (the front of the pack, or one pushed with nobody beyond him) drives him as a knock
  // (WORLD.balance: speed beyond `speed` puts him over, as any shove): one man's push is held by a man standing, two lean him
  // back, four or five ranks' worth carries the front man off his feet (Agincourt's front, borne down by those behind).
  // A slope adds his own weight along it (m g sin θ) to what bears on him and passes on, as a crowd on a hill bears down on its foot.
  // - sweeps: the passes a step makes through the pack (Gauss-Seidel: each pass carries a push about one rank on; a deeper pack
  //   takes it the next step, ~0.017 s later, as quick as flesh passes a shove).
  // - blindFrom: a man with this share of his hold already bearing on him is carried, not walking: he cannot pick where his feet
  //   go, and treads on a man lying there (bodyFooting `stepOver` is for a man choosing his steps).
  // - body: m, the half-breadth of a man standing, at the arms (shoulder half-span ~0.2 m and the deltoid over it): what a blade's
  //   sweep meets beside or behind him. A swing (a move's `from` and `to`: the hand, and the blade along `dir`) whose path passes
  //   nearer than this to another man's middle cannot be made where he stands (ai.js swingFouled); a thrust goes out in front.
  press: { push: 0.5, sweeps: 3, blindFrom: 0.5, body: 0.25 },
  // A blow at a man low before him (lowstrike.js: lying, getting up, on his knees): made at a place on his body, not at a standing
  // man's chest in the air above him. The striker bends to it: `stoop` is the share (0 to 1) of the deepest bend he takes, enough
  // that the striking part (the fist; the blade's contact point; the point) meets the place with the arm (or the leg) `fit` of
  // its length out (at full stretch it has nothing left to drive with: 0.85, as a punch lands with the elbow not quite
  // locked); then a cut is pitched down about his shoulder onto it (physics.js strokeTargets, as a rider's down at
  // a man on foot) and a point steered down at it. Nothing is added to the blow: its force is the stroke's, from a lower shoulder.
  // - dip, lean: the deepest bend: the hips down this share of his height (0.26, the pin's kneel: knees to the floor for a
  //   1.8 m man) and the trunk forward this far (rad) past his stance (0.9: chest over thighs, the shoulder ~0.2 m lower and
  //   ~0.35 m further out than upright); kneeling, past `kneelFrom` of it, the knees go down to the floor as the finisher's do.
  // - within: a man low within this (m, hips to hips) is the one a tap goes at (a sword's reach and a step or two).
  // - headBelow: a man on his feet is low when his head is under this share of the striker's standing shoulder height (crouched
  //   to the floor, on his knees): for a 1.72 m man in his guard (shoulder ~1.3 m up) the line is ~1.1 m; a standing man's head
  //   (~1.5 m, ~1.4 ducking a blow) is above it, a man kneeling upright (~1.0 m) below it.
  // - stoopSeconds, recoverSeconds: the bend made (at full depth) before the blow goes, and the straightening after (a crouch to
  //   the floor takes a man ~0.3 s: the finisher's kneel, 0.28 s).
  // - approachMost: the steps in to him (s at most, then the blow goes from where he is); standOff: the nearest (m, hips to the
  //   place) he steps to, his feet off the man's body; approachShare: he steps in to where the blow needs this share of the bend
  //   (so most of the bend is left for a man who moves), midway between the nearest the place may be and the furthest.
  // - handIn: the nearest (m) the striking hand comes in to the shoulder in a blow: a place nearer him than that and the
  //   blade's dead length (a spear's shaft, a naginata's haft: weapon.strikeFrom) meets the haft, not the head, so he steps
  //   back to it. A point starts from its move's hand with the blade's length before it, and `room` (m) short of the place at
  //   least (a spear held at a crawling man's head from 1.2 m had its point already past his head at the guard: the thrust drove
  //   it on past him), so it meets him moving.
  // - headFurther: the place is the nearest of his head, chest and belly; for a weapon the head counted this much (m)
  //   further: it is a small mark (~0.1 m round against the trunk's ~0.15 m by half a metre), and a spear's point steered at
  //   a crawling man's head from 2 m lagged its line by ~0.1 m and passed over it, a cut pitched down at it passed by (one tap
  //   with fists, katana, spear, mace or naginata at a man lying, rising, kneeling or crawling: 107 of 120 met him with the
  //   head the mark of cuts too, 116 with it counted further for them). Not for a fist: at a kneeling man's chest behind his head,
  //   the jab ran into the head on its way and spent itself there.
  // - downFrom: the blow asked for is made if it goes down onto him this well (lowstrike.js downward: a point or a straight
  //   blow 1, an overhead cut's hand falling ~0.4-0.5 of his height through it); else the move of his style that goes down best
  //   (a level sweep pitched down at a man flat on the floor passed over him and beyond as often as not: 4 of 6 met him).
  // - lost: he gives it up with the man further than this (m); a man up on his feet again before it goes is struck as any
  //   man standing.
  lowStrike: { fit: 0.85, dip: 0.26, lean: 0.9, kneelFrom: 0.7, within: 3.2, headBelow: 0.85, stoopSeconds: 0.3, recoverSeconds: 0.3, approachMost: 1.5, standOff: 0.4, approachShare: 0.6, handIn: 0.25, room: 0.15, headFurther: 0.35, downFrom: 0.3, lost: 3.6 },
  pin: { dip: 0.26, lean: 0.5, lockDistance: 0.2, weightShare: 0.6, gripStiffness: 4000, gripShare: 0.6, release: 0.6, lowNeck: 0.4, seconds: 4, retry: 1.2, struggleAfter: 0.8, pinners: 2 },
  // On horseback (physics/mounted.js; the breeds and barding in horses.js).
  // The rider sits his saddle: hips, knees and feet go where the saddle and
  // stirrups put them (no muscles of their own); the trunk, arms and weapon
  // are simulated as on foot, carried by the horse.
  // - startApart: m each side of the middle a mounted pair starts (room to charge).
  // - line: a team in a fight with riders in it starts in one line at `startApart` (the foot in
  //   their rows, abreast at the team spacing, the rows behind); the riders ride on the
  //   foot's flanks, `spacing` m apart across, and those who do not fit across the field
  //   form a rank `rankBack` m behind the last of the foot. Riders only: a line abreast.
  //   `spacing` is the room a horse wants (~2.4 m long, 0.7-0.9 m across, and the
  //   room to wheel without touching its neighbour): 3 m between horses' lines.
  // - seat: the knock (m/s of the trunk, as on foot) a man in a war saddle
  //   (high pommel and cantle) takes before he is thrown: `speed`, against the
  //   2.1 m/s that puts a man on foot over (WORLD.balance.speed); the seat
  //   couples him to the horse, so a share (`horseShare`) of the horse's mass
  //   resists a blow on him with his own (the cantle at his back, the stirrups,
  //   and the knees gripping the barrel: a rider braced on a horse is harder to
  //   unseat than one sitting on it). A horse that goes down slower than
  //   `kickFree` m/s lets its rider step clear: he is carried down with it but not flung
  //   (his speed is `carried` of what it was, he lands as a ragdoll); a faster fall
  //   throws him at the speed his horse lost, less the `grip` share his knees held.
  //   A lance's ~10 ms contact engages only the part of the horse the
  //   saddle's give lets it reach: a tenth, ~50-60 kg. `speed` 4.2 (was 3.8):
  //   riders came off too readily in the melee (the user's call, 2026-11-09, "a
  //   bit" less often): about twice the 2.1 that fells a man afoot, the war saddle's
  //   pommel and cantle and the long stirrup of the knight's seat that keep him on.
  //   The pommel and cantle brace him only fore and aft: a knock across the
  //   horse's line meets his thighs and stirrups alone, and throws him at
  //   `across` of `speed` (0.55: about what puts a man on foot over, 2.3 of
  //   4.2 m/s). A blow from the flank unseats where the same blow head-on
  //   does not (the user's call, 2026-11-09: a T-bone is hard to sit).
  // - coupling: a blow from the saddle has behind it the rider's body and, through
  //   the saddle and stirrups, a share of the horse: the target presses back along the
  //   line of the blow into the blade, the hand, the arm braced against the shoulder,
  //   the trunk and the seat, and the horse carries them all forward. How much of
  //   them takes part in the instant of contact is how rigidly the weapon is coupled
  //   to the body along that line: `forms` the share of the rider's mass by how it is
  //   held (the move's grip and mode; a move's own `coupling` overrides): `couched`
  //   a lance braced in the saddle and the lance rest (0.6, against 0.25 on foot: no
  //   rest, no cantle: a 90 kg man on a 600 kg horse puts ~115 kg behind the point, so
  //   a lance meeting a man at 12 m/s spends ~2 kJ; reconstructions of the joust
  //   measure 1-3 kJ), `twoThrust` a spear held under the arm against the ribs (the
  //   arm and the shaft a column into the trunk), `oneThrust` a point in one hand,
  //   `twoSwing` and `oneSwing` a cut or a swung head, which turns about the wrist and
  //   elbow and has only the locked arm and the shoulder on contact. The share is
  //   `across` at least, and its whole as the blow runs along the horse's own line
  //   (the stirrups and cantle brace the rider fore and aft; across it only his thighs
  //   hold him); the horse's mass takes part as `horse` of the rider's share (0.1 of it
  //   to the rider's 0.6 for the lance).
  // - twist: how far (rad) the rider turns his shoulders off his horse's line.
  // - swingPitch: how far (rad) below the shoulder a cut's mark lies for a man
  //   on foot at a man on foot (~0.3: the chest at arm's and blade's length);
  //   a rider's cut at a mark further down is the same swing turned down to it.
  // - seatHeight: the rider's hip joint above the saddle's seat (m).
  // - pass: m at least to one side of a man on foot the rider aims to pass
  //   him (his weapon side: clear of the horse's barrel), else as far off as
  //   puts the man's body (below him) `passReach` of his reach from the
  //   shoulder; against a rider, `passMounted` m between the horses' lines;
  //   a couched lance `passLance`.
  // - wheelAt: m past his man before he wheels round; `turnSpeed` the pace
  //   (m/s) he turns at; `edge` m from the arena's edge he turns away.
  // - horse: `blood` (share of its mass, ~8%: litres per kg) against a man's
  //   (`manBlood`, kg of a reference man's blood: 5.3 l), so a wound's loss is
  //   that much smaller a share; `heartSeconds` a pierced heart or great
  //   vessel leaves it standing; `legBreak` J of blunt or cut harm through a
  //   leg that cripples it; `headStun` J of blunt harm to the head that drops it;
  //   `trunkFatal` J of blunt harm summed on the body that kills it;
  //   `boltSeconds` a riderless horse runs before it stands.
  // - trample: a horse (and its rider) running into men on foot, a momentum
  //   exchange between the laden horse (~600-800 kg) and the men it meets:
  //   closing faster than `crash.from` it is a blow, the impulse then reduced
  //   mass x closing x (1 + `crash.restitution`) shared across the men's bodies by `legs` (the knees
  //   and feet take that share of what the upper body does: struck at the
  //   chest he is tipped over backwards, a ragdoll). Men standing with hips
  //   within `link` m of each other (close order: a shield wall's frontage,
  //   a pike block's file) take it as one block of up to `most`, the front
  //   (touched) men fully, those packed behind half (`behind`): the block's
  //   whole mass is what the horse has to move, so a dense line stops it. A
  //   man goes over if his own speed change is past `fell` m/s (a man on foot
  //   is put over by ~1.5; a horse's push is broadside across the chest) raised
  //   by `poiseGain` per unit of poise over 1 (armour and a rigid shell spread
  //   the blow into braced legs), and staggers (armoured) from `fell` x
  //   stagger.startAt. The harm to each, the man's trunk and the horse's chest,
  //   is the general crash rule (WORLD.crash), not this module's.
  // - hooves: a hoof coming down on a man on the floor (physics/mounted.js trodOn, physics/footing.js) brings
  //   its stance's share of the laden horse (all of it over the hooves on the ground: 1 / (legs x the gait's
  //   duty)) at the speed its swing comes down (its lift's sine at the end of the swing: ~1 m/s at a walk, ~3.5
  //   at a gallop). No numbers of its own: WORLD.bodyFooting's.
  // - brace: a man on foot standing (slower than `still` m/s) with a thrusting
  //   weapon `length` m or longer, set against a horse's charge, has `share` of his
  //   own mass behind its point as well as his arms (his foot against the butt,
  //   his weight on the shaft).
  // - crash: a laden horse's speed change (m/s: impulse over its mass) from
  //   anything it runs into: past `fall` (its speed change along its line plus
  //   `lateral` of what comes across; the knocks of the last `shockSeconds` add) it goes down and throws its rider. A
  //   horse struck in the flank goes over far sooner than one stopped head-on: its feet stand ~0.35 m apart across
  //   but ~1.4 m fore and aft, and it can drive its legs against its own line but must step to take a shove across it.
  //   `lateral` 1.5 (was 0.5, which had a sidelong crash only shove; 2, the root of 1.4 / 0.35, brought too many
  //   down in a crowded melee: the user's call, 2026-11-09, a horse steps into a shove). Why the polo rules forbid
  //   riding into another's line (the T-bone): it brings horses down. Short of a fall the rider is
  //   knocked by the speed it lost (WORLD.mount.seat). Horses meeting exchange
  //   momentum by their laden masses; a shove across its
  //   line is `shove`, a velocity of its own that dies away in 1/`shoveDecay` s
  //   (its legs find the ground again). The harm to each horse is the general
  //   crash rule's (WORLD.crash `horse`: through its barding). Two horses of
  //   one side meet softly: closing slower than `alliedFrom` m/s they are only
  //   eased apart and their pace evened out (the legs find room; riders carried, no
  //   knock, no fall, no harm); a hard head-on at more is a crash as any other.
  // - stamina: a gallop tires a horse. At full effort (a gallop; effort is 0 at
  //   `easy` of its gallop speed and less) it is spent in `gallopSeconds`; at a walk it
  //   recovers in `restSeconds`; spent, its top speed is `slows` less. Its own wind
  //   (horse.tire), apart from its rider's stamina: its effort is reckoned against its gallop where it is (the mud's hold
  //   on its legs counted: slogging through mud at the most it can is full effort), and a load past a fifth of its weight
  //   blows it the sooner and lets it recover the slower (physics/mounted.js horseTiring, horses.js HORSE_LOAD `tires`).
  //   The player sees it under his horse's bar (touch.js); a rider of the AI gallops only the charge's last stretch on a
  //   horse that has spent it (riding.js RIDING.wind).
  // - motion: the body of a horse rises, falls, pitches and rocks as it goes, from the
  //   same stride phase its legs and the drawn horse use (a gait's blend over `blend`
  //   m/s at the changes of gait). Per gait: `bob` [peak of the withers, rises a
  //   stride, stride phase at the top], `pitch` [rad nose up, phase at nose-up] once a stride,
  //   `rock` [rad leaning to its left, times a stride, phase]. A walk sways slowly, a trot
  //   bounces hard twice a stride (the suspension between diagonals), a canter rocks fore and
  //   aft once a stride in three beats, a gallop is low and smooth. The rider's seat is on
  //   the body, so it rises and falls with the horse. The trunk's lag, the lower back
  //   absorbing it: `seatSpring` (natural frequency `hz`, damping ratio `damping`) on
  //   the height the trunk is carried at; `lean`: forward lean (rad) of the trunk by
  //   gait, followed by a spring (`hz`, `damping`) which takes `follow` of the horse's
  //   pitch and leans back by `surge` rad per m/s² of the horse's acceleration. `bankLag`: a horse
  //   in a turn leans into it as a man does (atan of its sideways acceleration, speed × yaw rate,
  //   over g: its `lateral` is what its legs hold, ~0.6 g), the whole horse about its hooves, the
  //   rider's trunk with it; it takes this many seconds to get there.
  // - reach: leaning out of the saddle (physics/mounted.js saddleReach). Sitting up, a rider's shoulder is ~2.2 m off the
  //   ground on a destrier and his man's head ~1.6 m, a metre or more out from the horse's flank: a sabre or a sword
  //   (0.8-1 m) from a straight arm only brushes him, where a cavalryman leans out and down over his thigh and stirrup to
  //   put the blade on him. Through a blow with a blade (not a couched lance: the rest and the run carry it), his trunk
  //   is tipped over about his hips toward his mark, no further than brings the mark within the distance the stroke is
  //   made at (the arm `easy` out, the blade's contact share of its length beyond it; a thrust's point its length less
  //   its depth: physics/mounted.js strokeDistance), and never past `most` rad (~40°: the
  //   lean of the sabre drills, the hips in the saddle, the outside thigh and the stirrup holding him). A lance or a
  //   long spear already reaches: it needs none; a sabre, a sword, a mace or an axe tens of degrees. He goes over
  //   quickly (a spring of `inHz`) and comes back up slower (`outHz`: lifting the trunk's weight back over the saddle
  //   from the stirrup, the obliques against gravity). While he leans his weight is off the horse's line: the seat
  //   (WORLD.mount.seat `speed`) holds `seat` less at the full lean, in proportion (a knock tips him off more easily).
  //   `easy` is the arm's share out, not straight: in a cut the blade lags the hand, and measured from the saddle
  //   (tools/mounted-reach.js) with the arm 0.85 out the sabre's cuts at men "within" it fell 0.05-0.15 m short and he
  //   hardly ever leaned; at 0.6 he leans for the men a little further out (to ~40° at most) and the cuts meet them.
  mount: {
    startApart: 12,
    // A charge held straight (physics/mounted.js goalFromFootwork): a horse at the gallop is not turned with every side-step of the
    // man it is ridden at (a dodger's weave, a step one way and back), it is set on a line and held on it: the rider's heading
    // eased toward where he looks over `settle` s (a weave of ~1-2 Hz all but lost in it, a man who runs off the line followed),
    // and only in the last moment, the man within `lastMoment` s of the horse's pace, turned onto him at once (`snap` s). From
    // `from` m/s (a canter); slower, the horse goes where he looks.
    chargeSteer: { from: 4, settle: 1.2, lastMoment: 0.8, snap: 0.12 },
    // Getting down and up of his own will (physics/mounted.js dismount, mountHorse; the player's horse button): only with the horse
    // at `speed` m/s or slower (a walk), set down `beside` m off its side; a riderless horse standing within `reach` m is mounted.
    dismount: { speed: 1.8, beside: 0.9, reach: 1.6 },
    line: { spacing: 3, rankBack: 5, margin: 1.5 },
    // seat `speed` 5 (was 4.2; the user's call, 2026-11-13: in a horse-to-horse fight both riders came off even where one won,
    // ~1.5 of 2 riders a bout, tools/mounted-bouts.js): a knight's seat in a war saddle, braced in long stirrups, held men on
    // through lance strikes that broke the lance (the joust's record: most courses broke lances without unhorsing).
    // `pommel`: of a sudden stop along the horse's line (a crash, a horse checked by a braced point), the share the war saddle's high
    // pommel and the rider braced in his stirrups carry him through with the horse rather than over its neck: he is pitched
    // into the pommel, not out of the saddle (a third: the bow of a war saddle stands a hand above the thigh, the legs braced
    // forward against the stirrups take the rest as they can). Across or from behind it holds nothing.
    seat: { speed: 5, pommel: 0.35, across: 0.55, horseShare: 0.2, kickFree: 3, carried: 0.5, grip: 0.25 },
    // reach: leaning out of the saddle to cut at a man below and beside him (physics/mounted.js saddleReach): his trunk tipped
    // over about his hips toward the mark, as far as brings it within the stroke's distance (the arm `easy` out and the
    // blade's contact share), at most `most` rad (~40°); in at `inHz`, back up at `outHz`. Leaned all the way out the seat
    // holds `seat` less (keepSeat). (A lean to 57° was tried, 2026-11-29: ~10 cm more reach, but a sabre's cut at the
    // gallop met a yari man less often, 0.87 a pass against 0.95, and in a mêlée no more blows met: tools/mounted-reach.js.)
    reach: { easy: 0.6, most: 0.7, steps: 14, inHz: 3, outHz: 1.2, damping: 1, seat: 0.35 },
    // closeCut: a cut from the saddle at a man nearer the shoulder than a cut is made at (a man pressed against the horse's
    // flank) has its path drawn in toward him, by as much as he is nearer, to no less than `least` of its sweep (physics.js
    // closeCut): the wrist and the elbow still bring the blade round to speed. (Measured 2026-11-29, tools/mounted-reach.js
    // flank, 8 seeds, a sabre at a yari man 0.5-0.8 m from the horse's middle: 10 of 48 blows met him, 15 drawn in; a
    // katana's, then in two hands, landed 6 of 48, 17; drawn in tighter, to half, the knight's blows at a knight on foot met
    // him 5 of 48 where they had met him 28.)
    closeCut: { least: 0.75 },
    coupling: { forms: { couched: 0.6, twoThrust: 0.35, oneThrust: 0.12, twoSwing: 0.04, oneSwing: 0.03 }, across: 0.4, horse: 0.167 },
    twist: 1.3,
    swingPitch: 0.3,
    seatHeight: 0.1,
    pass: 0.6, passReach: 0.5, passMounted: 1.5, passLance: 0.7,
    wheelAt: 9, turnSpeed: 5, edge: 6,
    // `heartDepth`: a horse's heart and great vessels lie under ~20 cm of chest muscle and breastbone, a man's under ~5: a point
    // must go about this many times as deep, so needs about as many times a man's `lethalPierce` (work against the tissue grows
    // with the depth it goes).
    // `bleedShare`: a horse's wounds bleed this share of what the same wound costs a man for its blood (set slower for play, the
    // user's call 2026-11-06: a horse's thick hide and the muscle over its vessels close a wound's mouth; horses ran on with many
    // wounds), and a heart or great vessel opened drops it in `heartSeconds`.
    // `vital`: of a point deep enough to reach them, the share that lands over the heart and great vessels (their part of the
    // chest's and the neck's flank, seen as the point meets it): the rest goes into muscle and bleeds as any wound.
    // `brainDepth`: a horse's brain lies under the frontal bone (~1.5 cm, a man's skull ~0.7) and the frontal sinus, or the
    // temporal muscle from the side: a point must go about twice as deep as through a man's skull (physics/mounted.js harmHorse).
    horse: { manBlood: 75, bleedShare: 0.3, heartSeconds: 45, heartDepth: 4, brainDepth: 2, vital: { chest: 0.15, neck: 0.1 }, legBreak: 160, headStun: 450, trunkFatal: 2500, boltSeconds: 4 },
    trample: { legs: 0.6, link: 0.9, most: 12, behind: 0.5, fell: 4, poiseGain: 0.15 },
    // `shaft`: what a set point can drive into a horse before its shaft gives (J): an ash shaft bends or snaps past a few kN
    // (~4 kN) over the ~0.25 m the point goes in: past that the energy goes into the shaft breaking and the man thrown back,
    // not into the horse. It is the war spear shaft's strength for every shaft (physics/wear.js driveShaft, at its own
    // thickness and wood): past it the shaft snaps.
    brace: { length: 1.5, still: 0.5, share: 0.5, shaft: 1000 },
    // Set for horse (physics/setpoint.js): a spear or pike whose weapon is marked `setsForHorse`, its butt grounded by the rear
    // foot, the point raised to a horse's breast (`aim` m), the man in a deep lunge behind it. Getting into it takes `into` s and
    // out of it `out` s (the shaft run back through the hands to grip it low, the feet set). In it: no step taken (`drive` 0),
    // the body turned `turn` as fast (the butt is in the ground: he turns it by shifting his feet round it), no dodge, no guard,
    // and of his blows only a short jab (a move no deeper than `jab`). What a horse runs onto goes down the shaft into the ground:
    // the point is stopped by the earth, not by his arms (the shaft's own strength the limit: WORLD.mount.brace `shaft`), and of
    // the blow's recoil only `recoil` reaches his hands. His feet hold a shove `hold` s long (a standing man's 0.1, a set shield's
    // 0.2: the lunge's long base and bent front knee give under it over longer; physics.js groundBrace), front-on as ever: a
    // horse's mass at the gallop on him still puts him down.
    setPoint: { aim: 1.3, into: 0.6, out: 0.5, turn: 0.25, jab: 0.5, recoil: 0.2, hold: 0.25 },
    // crash `fall` 8.5 (was 6; with `lateral` 1.5 a flank blow still fells it at ~5.7): along its own line a horse takes the knock
    // on four braced legs set 1.4 m apart fore and aft, and horses that met head-on mostly stayed up (both shied and took it on
    // the shoulder); at 6 two horses meeting at a canter both went down, so every mounted meeting unhorsed both riders. The T-bone
    // (a horse struck in the flank, its feet only 0.35 m apart across) still brings it down.
    // `shrug` (m/s): what of a blow's knock (its impulse on the laden horse) a horse going on takes in its stride, unchecked and
    // its rider not jarred (physics/mounted.js hitHorse): a hand blow's 0.02-0.1, not a set pike's or a couched lance's ~0.5-1.
    crash: { fall: 8.5, lateral: 1.5, shockSeconds: 0.2, shoveDecay: 3, alliedFrom: 5, shrug: 0.3 },
    // A horse will not run into another horse if it can help it (a herd animal, and a rider rides his line knee to knee, not
    // into his comrade): each horse looks `ahead` s along its way (at least `nearest` m) at the horses of its own side and, where
    // one will come within `clear` m of it (barrel to barrel: two horses' widths and a knee's room), it swerves off by up to
    // `swerve` rad (the more the nearer the miss and the sooner), to the side the other is not, and if the other is in its path
    // ahead goes no faster than it plus `gain` m/s. Looked again every `every` s (a horse sees and answers in a few tenths).
    avoid: { ahead: 1.5, nearest: 3, clear: 1.8, swerve: 0.6, gain: 0.5, every: 0.1 },
    // `arc` (rad either side of the horse's line): what a man in the saddle can strike at and guard against (physics.js
    // inRiderArc). Over the horse's neck and out to just short of square on either side (86°: the man at his stirrup a
    // pace ahead is still his to cut at, leaning out); behind him, or square beside
    // him, his arm cannot come round past his own body and the saddle's cantle, nor his eye follow, so a horse taken in the
    // flank (the T-bone) carries a rider who can neither strike nor parry.
    // `armSide` (rad, 2026-11-29): on his sword arm's own side the arm does not come across his body: his shoulders turned
    // and his trunk leaned out over that side (saddleReach), it goes round to square beside him and a little past, as the
    // cavalry sword exercises taught it (the 1796 drill's cuts at infantry to the right, its right and rear protects): the
    // man at his stirrup is his to cut at and guard against; behind him, and square on his bridle side, still not.
    arc: 1.5,
    armSide: 1.75,
    // The one thing a horse will not be ridden into: a hedge of points (physics/mounted.js hedgeBalk). Looking `look` m ahead (its
    // stopping distance from the gallop to a canter and some: ~11 m at its pulling up, so it sees them in time to check)
    // across `width` m either side of its line, it counts the enemy's levelled long points (a held weapon of `long` m or more
    // that thrusts, its bearer facing it within `facing` rad) in the front of them: from the nearest point back `depth` m (the
    // two or three ranks whose points reach out together; a man further back is not part of the hedge before it). `dense` or
    // more points to the metre of front (a pike or spear block closed up: two or three ranks at ~1 m a file show 2-5; men out
    // of the ranks ~2 m apart, AI.elbowRoom, show under 1) and it will come on no faster than a canter however it is urged (the
    // squares at Waterloo, the Swiss and Flemish pike: horses balked at the points, not at men). Bows, swords, axes and maces,
    // and spears in a loose crowd, are no hedge (`long` 1.2: every spear, the 1.3 m spear and the yari among them, not the
    // pike and the lance alone; a closed spear block stopped horse as pike did, the Ming spear squads, the Saxon wall): a horse ridden at them goes in (the knights at Crécy rode down their own
    // Genoese crossbowmen; Carrhae's cataphracts and the Mongol charge broke loose foot). Looked again every `every` s.
    // `braced`: a point set for horse (physics/setpoint.js: its butt grounded, the man crouched behind it, the point at the
    // horse's breast) counts this many levelled points: the classic thing a horse would not be ridden onto. Still by density: a
    // lone set pike is a hazard, not a hedge; half as many men set make the hedge a closed levelled front does.
    hedge: { look: 20, width: 2.5, depth: 2.5, long: 1.2, facing: 1.0, dense: 1.5, every: 0.25, braced: 2 },
    stamina: { gallopSeconds: 60, restSeconds: 90, slows: 0.3, easy: 0.5 },
    // Gunfire (physics/mounted.js startleHorses): a gun going off within `near` m of a horse (a cannon `cannon` times as far)
    // checks it to a canter for up to `seconds` s, the nearer the longer: the flash and the bang, not the sight of guns (horses
    // had to be schooled to fire; the Ming and Qing manuals' horses drilled to the gun, and still started at a volley).
    gunfire: { near: 10, cannon: 3, seconds: 1.2 },
    // A missile in it (physics/ranged.js missileInHorse): a horse an arrow or a ball goes into (not one its barding turned)
    // falters, checked to a canter as at gunfire, for up to `seconds` s by the energy that went in over `joules` (its square
    // root): the pain of it. Agincourt's and Crécy's wounded horses plunged and turned under the arrows before they reached
    // the line (Monstrelet; Curry, "Agincourt", 2005). Blows in the mêlée do not check it (WORLD.mount.crash `shrug`).
    struck: { seconds: 2, joules: 100 },
    // The horse's turning (physics/mounted.js stepHorse).
    // - into (s): the time it takes to get into its sharpest turn at its pace, or out of it: its yaw rate changes no faster
    //   than that turn rate over `into` (so the push across its legs, v × yaw rate, builds to its `lateral` over `into` at
    //   any pace). Set against its stride (~0.4 s at a gallop, ~0.55 s at a canter): it sets itself onto its inside legs
    //   within about half a stride (a polo pony's or a cutting horse's quickest change of direction). It was instant: the
    //   turn rate snapped round as the reins asked (a slalom's reversal flipped it from +1.1 to −1.1 rad/s in one step), the
    //   saddle was yanked across and the rider's trunk whipped out. No slower: the riding AI's passes, the charge assist and
    //   the player's own line steer by it (0.45 s left them weaving past their man; tools/mounted-reach.js).
    // - settle (/s): how fast it closes the last of a turn onto its heading (the old gain, kept).
    // - bank: its lean into the turn (atan(v·ω/g), as a runner's) reached by a critically damped spring of `hz` (`damping` 1):
    //   ~0.3 s behind its turn (2/ω), its rate never jumping (the saddle, ~1.6 m up, swings across with it: a faster lean
    //   swings it harder, 2 Hz doubled the rider's jerk); it was a first-order lag of 0.25 s, whose rate jumped as a turn began.
    // - bleed (/rad): the speed a horse sheds turning, a share of it for each radian it turns (its legs push across as well as on,
    //   and a galloping horse checks itself into a turn): 0.2 loses ~27% wheeling through a right angle, so a pursuer that turns
    //   after a rider loses ground on him (the feigned flight, the caracole's wheel), and a charge holds its speed only straight.
    turn: { into: 0.3, settle: 4, bank: { hz: 1, damping: 1 }, bleed: 0.2 },
    // The rider's balance in a turn (physics/mounted.js turnBalance): he leans his trunk in toward the turn's centre by the
    // angle that balances gravity against the turn's push across (atan(v·ω/g)), for the turn the horse will be making `lead`
    // s from now (the turn he asked for with the reins, as fast as the horse can come into it: `into`): the lean starts as the
    // reins ask, with the horse's first step into the turn, not after it. The lean he means is eased in over `shift` s (his
    // weight going over: a new turn asked for does not start his trunk with a jolt) and reached by a critically damped
    // spring of `hz`. Each a range [novice, master] over his `skill` (0..1): a master looks ~0.6 s ahead (the reins' cue
    // and the horse gathering under him are felt that early) and gets there fast (2 Hz: ~0.16 s); a novice leans for the
    // turn only once it is made, slower (1 Hz) and short of the balance (`share` 0.6), so the rest of the turn's push is
    // taken by his muscles holding his trunk on the seat, and he sways out (physics.js integrate: a lean of θ carries
    // g·tan θ of the push down his spine).
    balance: { lead: [0, 0.6], hz: [1, 2], share: [0.6, 1], shift: 0.06 },
    motion: {
      blend: 0.5,
      stand: { bob: [0, 2, 0], pitch: [0, 0], rock: [0, 1, 0] },
      walk: { bob: [0.005, 2, 0.12], pitch: [0.025, 0.9], rock: [0.025, 1, 0.25] },
      trot: { bob: [0.024, 2, 0.475], pitch: [0.012, 0.1], rock: [0.012, 2, 0.2] },
      canter: { bob: [0.018, 1, 0.9], pitch: [0.03, 0.15], rock: [0.015, 1, 0.5] },
      gallop: { bob: [0.012, 1, 0.8], pitch: [0.025, 0.1], rock: [0.006, 1, 0.5] },
      seatSpring: { hz: 1.6, damping: 0.7 },
      lean: { walk: 0, trot: 0.03, canter: 0.06, gallop: 0.12, hz: 2, damping: 0.8, follow: 0.7, surge: 0.012 },
    },
  },
};

// How much room men keep from their comrades: one factor over every spacing the game has (the user's call, 2026-12-01:
// "the same number of men spreads wider; cavalry should space out even more"). `foot` multiplies a man's room on foot: the
// AI's elbow room on the move (ai.js keepElbowRoom), the start places of a side's ranks and layouts (physics.js createWorld,
// muster.js drawUp) and the shapes the general orders (command.js). `horse` multiplies a rider's: the miss a horse swerves
// from among its own side's horses (WORLD.mount.avoid `clear`, physics/mounted.js friendlyAvoid: its separation as it
// rides), the wings and lines of horse at the start (formation.js placeWings, physics.js lineUpMounted) and a side drawn up
// mostly of riders. Data stays as each battle wrote it (a pike block's 0.95 m is still tighter than skirmishers' 2.2 m: each
// is scaled alike), and where the floor is too small for the scaled ranks they widen only as far as it holds them.
export const SPACING = { foot: 1.3, horse: 1.6 };
