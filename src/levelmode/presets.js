// Level Mode's cast (Stage 1, Dunnottar): the operative, the garrison c. 1500, the prisoners, the
// civilians and Lord Vaelen. They live apart from body.js's PRESETS so that nothing which deals
// from it (the roster, Deadliest Warrior, a quick battle, a random character) can ever pick one.
// Same shape as a PRESET; `levelPreset(key)` hands out a normalised copy for the stage to build.
//
// Weapons stand in where the game has no exact piece (all in the one simulation, nothing special-cased):
// - the Forger's arming sword and buckler is the hidden style `armingBuckler` (moves.js);
// - the guard's halberd and the knight's and Vaelen's poleaxe are the `warhammer` style (a two-hander
//   with a long shaft, a hammer face and a spike; Vaelen swings it wide: hammerSide, hammerOverhead);
// - the miner's pick is the same war hammer; the turnkey's club is the baton.
//
// Vaelen's phase 2 (at half health the helm comes off and he moves faster) is runtime logic, for the
// stage: strip `head` from his outfit look and scale his `movement`; nothing here knows about it.

import { normaliseInputs } from '../body.js';

export const LEVEL_PRESETS = {
  // The player: fixed. Athletic and well taught (skill 0.75), quick and quiet in a gambeson.
  // The player (since 2026-11-15): the fighter Rodelero, as built in the game's builder, in place of the man with the arming
  // sword and buckler; the key stays 'forger', the stage's and the story's operative of the Forgers).
  forger: {
    name: 'Rodelero', style: 'longsword', sex: 'female', heightCm: 169, frame: 'small', age: 28, exercise: 0.67, calories: 2630, skill: 0.5,
    outfit: { kind: 'footman', design: 4, colors: { top: '#1c1c20', bottom: '#1c1c20' }, bareHead: true }, accessories: [],
    look: { skinTone: 'porcelain', hairStyle: 'long', hairColor: '#6b4a2a', facialHair: 'none', eyeColor: 'brown', faceShape: null, faceRegion: 'french', skinShade: 0.25, hairNatural: '#6b4a2a' },
  },

  // ---- The garrison, c. 1500 -----------------------------------------------------------------
  // Tuned with tools/dunnottar.js (a bot plays the stage; see its header): the fights are a full simulation, where the
  // operative's sword and buckler beat a spear or a poleaxe only about as often as they lose, so the garrison is a hungry,
  // half-drilled one: low `exercise` (calories chosen to keep each man's body mass: weak, not fat) and low `skill`. A fight
  // against a guard is still lost one time in six or seven: that is the sim, not the number. Plate is not beaten by an edge at
  // all (the man-at-arms is for a poleaxe taken from a fallen guard, about even).
  // Tier 1: levy spearmen, little armour, little drill (underfed conscripts, 62 kg: the operative wins nearly every duel with one).
  dunnottarSoldier: {
    name: 'Dunnottar levy', style: 'spear', sex: 'male', heightCm: 170, frame: 'small', age: 27, exercise: 0.06, calories: 2030, skill: 0.04,
    outfit: { kind: 'levy', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#5a4a3a', facialHair: 'stubble', eyeColor: 'blue' },
  },
  // Tier 2: brigandine, a poleaxe (the halberd's stand-in).
  dunnottarGuard: {
    name: 'Dunnottar guard', style: 'warhammer', sex: 'male', heightCm: 177, frame: 'large', age: 32, exercise: 0.1, calories: 2681, skill: 0.25,
    outfit: { kind: 'footman', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#4a3020', facialHair: 'beard', eyeColor: 'brown' },
  },
  dunnottarCrossbow: {
    name: 'Dunnottar crossbowman', style: 'crossbow', sex: 'male', heightCm: 171, frame: 'medium', age: 30, exercise: 0.3, calories: 2770, skill: 0.2,
    outfit: { kind: 'footman', design: 2 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'cleanShort', hairColor: '#2a1a10', facialHair: 'mustache', eyeColor: 'brown' },
  },
  // The archer on the walls (a long bow): he looses from a post he does not leave (the barbican's platform over the drawbridge), at a
  // man on the bridge and its head; the operative has no way up to him. Drilled no better than the crossbowman.
  dunnottarArcher: {
    name: 'Dunnottar archer', style: 'bow', sex: 'male', heightCm: 172, frame: 'medium', age: 26, exercise: 0.3, calories: 2770, skill: 0.2,
    outfit: { kind: 'footman', design: 2 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#5a3a20', facialHair: 'stubble', eyeColor: 'blue' },
  },
  // His powder is damp: the stage makes him misfire (matchlock misfire and hang-fire chances are level config).
  dunnottarMatchlock: {
    name: 'Dunnottar matchlock', style: 'matchlock', sex: 'male', heightCm: 174, frame: 'medium', age: 34, exercise: 0.3, calories: 2836, skill: 0.2,
    outfit: { kind: 'footman', design: 4 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'cleanShort', hairColor: '#6b4a2a', facialHair: 'stubble', eyeColor: 'green' },
  },
  // Tier 3: a man-at-arms in the blackened plate, the sword and heater. (A level may swap the style
  // to `longsword` or `warhammer` for a poleaxe man: it is only the style key.)
  dunnottarKnight: {
    name: 'Dunnottar man-at-arms', style: 'templar', sex: 'male', heightCm: 182, frame: 'large', age: 33, exercise: 0.5, calories: 4047, skill: 0.5,
    outfit: { kind: 'knight', design: 2 }, accessories: ['plume'],
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#2a1a10', facialHair: 'beard', eyeColor: 'grey' },
  },
  // Sir Alasdair, who holds the ledge at the front gate: the same full blackened plate, sword and heater as the man-at-arms, but a stiffer, less practised
  // fighter (skill 0.25 for 0.5; the sword does nothing to plate either way: what wins is a thrust that finds a gap, and the comrades drawing his blows).
  // Tuned with tools/dunnottar.js `knights` (120 duels from the gorge brazier, the stage awake, two comrades, the operative's sword and gambeson): at skill 0.5 the
  // operative wins 18 in 120, at 0.35 27, at 0.25 32, at 0.2 43. In a whole run the bot (careful, a death a try) wins about one try in five.
  // No damage multiplier anywhere: armour, weapon and skill, as elsewhere.
  dunnottarPlateKnight: {
    name: 'Dunnottar plate knight', style: 'templar', sex: 'male', heightCm: 182, frame: 'large', age: 33, exercise: 0.5, calories: 4047, skill: 0.25,
    outfit: { kind: 'knight', design: 2 }, accessories: ['plume'],
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#2a1a10', facialHair: 'beard', eyeColor: 'grey' },
  },
  // The questioner's man in the torture chamber: a levy's body with a whip (the lorarius's thong, weapons.js WHIP), who lays it on a prisoner chained
  // to the wall until he sees the operative (levelmode/awareness.js `torment`); then he fights with it, as a man with a whip fights.
  dunnottarLasher: {
    name: 'Dunnottar lasher', style: 'whip', sex: 'male', heightCm: 174, frame: 'medium', age: 36, exercise: 0.2, calories: 2600, skill: 0.3,
    outfit: { kind: 'levy', design: 0 }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'bald', hairColor: '#3a2a1c', facialHair: 'beard', eyeColor: 'brown' },
  },
  // The jailer of Whigs' Vault: heavy, a club, a ring of keys.
  turnkey: {
    name: 'The Turnkey', style: 'baton', sex: 'male', heightCm: 181, frame: 'large', age: 45, exercise: 0.35, calories: 3941, skill: 0.4,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#4a3a2a', bottom: '#26231f' } }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'bald', hairColor: '#3a2a1c', facialHair: 'beard', eyeColor: 'brown' },
  },

  // ---- Prisoners of the vault (the Forgers free them) --------------------------------------
  // Ragged, underfed, a pick or what came to hand.
  cabyMiner: {
    name: 'Caby miner', style: 'warhammer', sex: 'male', heightCm: 170, frame: 'medium', age: 38, exercise: 0.6, calories: 2955, skill: 0.35,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#7a6f5c', bottom: '#3a332a' } }, accessories: ['headWrap'],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#2a1a10', facialHair: 'beard', eyeColor: 'brown' },
  },
  cabySoldier: {
    name: 'Caby soldier', style: 'spear', sex: 'male', heightCm: 176, frame: 'medium', age: 29, exercise: 0.5, calories: 2973, skill: 0.5,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#5a2a2a', bottom: '#33302b' } }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'cleanShort', hairColor: '#1c130c', facialHair: 'stubble', eyeColor: 'hazel' },
  },
  // The vault's prisoners who are no fighters any more: starved, in rags torn open at the back, nothing in their hands (the style that covers
  // up). They kneel where they are kept and weep (levelmode/awareness.js `mourn`), and one is chained to the wall and whipped (`torment`).
  vaultPrisoner: {
    name: 'Prisoner', style: 'passive', sex: 'male', heightCm: 171, frame: 'medium', age: 34, exercise: 0.15, calories: 1770, skill: 0.1,
    outfit: { kind: 'rags', design: 0, tear: { seed: 5, amount: 0.8, sleeve: 'r' } }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#3a2a1c', facialHair: 'beard', eyeColor: 'brown' },
  },
  vaultPrisonerWoman: {
    name: 'Prisoner', style: 'passive', sex: 'female', heightCm: 160, frame: 'small', age: 41, exercise: 0.15, calories: 1500, skill: 0.1,
    outfit: { kind: 'rags', design: 0, tear: { seed: 9, amount: 0.5, sleeve: 'l' } }, accessories: ['headWrap'],
    look: { skinTone: 'light', hairStyle: 'bun', hairColor: '#5a4030', facialHair: 'none', eyeColor: 'grey' },
  },
  // The Prince of Caby: young, gaunt, nothing in his hands (the style that covers up and gets away).
  cabyPrince: {
    name: 'Prince of Caby', style: 'passive', sex: 'male', heightCm: 172, frame: 'small', age: 17, exercise: 0.05, calories: 1770, skill: 0.1,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#8a8470', bottom: '#4a4538' } }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#8a6a3a', facialHair: 'none', eyeColor: 'blue' },
  },

  // A starving rebel with his hay fork, for the levels to come (no stage places him yet): body.js's Starved Rebel (BMI 15, a
  // levy's drill, his rags torn open over the ribs). Tier 1, the levy's; he needs no rule of his own to run: a man that weak
  // is outmatched by nearly anyone (ai.js confidence), and fear and his wounds break him (ai.js `panic`) as they do a levy.
  // A stage that wants a crowd of them deals each from cast.js `starvedRebel` and sets it as the spawn's `inputs`.
  starvedRebel: {
    name: 'Starved rebel', style: 'pitchfork', sex: 'male', heightCm: 171, frame: 'medium', age: 26, exercise: 0.2, calories: 1690, skill: 0.12,
    outfit: { kind: 'rags', design: 0, tear: { seed: 3, amount: 0.85, sleeve: 'l' } }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'midLong', hairColor: '#4a3a2a', facialHair: 'beard', eyeColor: 'grey' },
  },

  // ---- The team: two Forger comrades who start beside the operative -------------------------------------------------
  // Resistance fighters of the same cell, weaker than the operative in every way that counts: a short sword each, plain clothes
  // and no armour at all (not the Forgers' quilted gambeson either: outfits.js `forger` turns a good part of an edge, so it is
  // armour), no helmet, and less drilled (skill 0.5 and 0.4 against his 0.75). Maren is the younger and the quicker, Old Tobin
  // is past fifty. Bodies in range for their frames (calories chosen with physiology.js caloriesForWeight: 62 and 80 kg).
  forgerMaren: {
    name: 'Forger swordswoman', style: 'shortSword', sex: 'female', heightCm: 168, frame: 'medium', age: 26, exercise: 0.55, calories: 2646, skill: 0.5,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#4a4f52', bottom: '#2b2a28' } }, accessories: ['headWrap'],
    look: { skinTone: 'light', hairStyle: 'bun', hairColor: '#2a1a10', facialHair: 'none', eyeColor: 'green' },
  },
  forgerTobin: {
    name: 'Forger swordsman', style: 'shortSword', sex: 'male', heightCm: 172, frame: 'large', age: 52, exercise: 0.4, calories: 3236, skill: 0.4,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#6a6048', bottom: '#33302b' } }, accessories: [],
    look: { skinTone: 'tan', hairStyle: 'buzz', hairColor: '#8d8d8d', facialHair: 'beard', eyeColor: 'brown' },
  },

  // ---- Civilians: they flee or cower, and fight with whatever they can only if cornered ------
  dunnottarServant: {
    name: 'Castle servant', style: 'passive', sex: 'female', heightCm: 160, frame: 'small', age: 34, exercise: 0.3, calories: 1901,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#8c7a5a', bottom: '#4a3a30' } }, accessories: ['headWrap'],
    look: { skinTone: 'light', hairStyle: 'bun', hairColor: '#4a3020', facialHair: 'none', eyeColor: 'brown' },
  },
  dunnottarPriest: {
    name: 'Castle priest', style: 'passive', sex: 'male', heightCm: 174, frame: 'medium', age: 58, exercise: 0.15, calories: 2302,
    outfit: { kind: 'commoner', design: 0, colors: { top: '#1c1c20', bottom: '#1c1c20' } }, accessories: [],
    look: { skinTone: 'light', hairStyle: 'bald', hairColor: '#8d8d8d', facialHair: 'none', eyeColor: 'grey' },
  },

  // ---- The thing in the cesspool -----------------------------------------------------------------
  // Noname, the one man in the old drain: he waits in the sludge of the cesspool under the inner cell (dunnottar-sewer.js `noname`). Astacius's kit (body.js
  // PRESETS.scissor: the scale shirt, the smooth egg of a helmet, the steel tube on the left forearm, the greaves) but a long sword in both hands (the
  // longsword style, moves.js: no shield; the tube is armour). A young man, thin in the face and hard in the body: 24, 178 cm, 80 kg of a fit gladiator
  // (exercise 0.88; calories for that weight: the kit is another 38 % on top), well taught (skill 0.9). He knows no fear (`outfit.courage` 1: he never
  // breaks and runs, ai.js fearTarget) and fights to the death, planted in the sludge (`outfit.balance` 2.5: hard to knock off his feet, as Vaelen's
  // own hook) and working long, in bursts (`temperament`, level.js giveTemper). When he dies his helmet comes off and lies by the body
  // (`helmetOffOnDeath`, level.js dropHelmets), and the face under it is the prince's: pale, long dark hair, no beard.
  // Tuned with tools/dunnottar.js `noname` (the careful operative and his two comrades from the smugglers' brazier, one death a try): the operative wins
  // 32 tries in 80 (40 %). As first built (49 kg of body, his calories a starving man's: the long sword was struck from his weak hands in every fight, the
  // grip is the hand's strength) he lost 3 in 4; skill moved nothing measurable (0.7 to 1), his body and his footing did. Nothing is multiplied.
  // Made a little harder since (the miniboss now has a bar and a rest a long walk away, so his fight is meant to weigh more): exercise 0.8 to 0.88 and
  // calories 4500 to 4800 (the same 80 kg, but 37.5 kg of muscle for 36, 5 kg of fat for 7: harder hands, a firmer grip on the sword) and skill 0.85 to 0.9.
  // Body, training and drill only: no damage or health multiplier. Not re-run with the `noname` tool (the 40 % above is the figure before this change; expect
  // the operative's share to fall by a few points).
  // Relentless (`relentless`, ai.js AI.relentless: he never backs off, gives no ground to a blow and steps out of a corner rather than be pinned in
  // it), with the wind of a man who has lived on his feet in the sludge (`aerobic` 2: his effort costs half what an ordinary fit man's does and his
  // breath comes back twice as fast; body.js), standing low and braced into his man (`outfit.poise` 0.6: more of him behind each part struck).
  // His body's, not a multiplier on anything he does to anyone.
  noname: {
    name: 'Noname', style: 'longsword', sex: 'male', heightCm: 178, frame: 'medium', age: 24, exercise: 0.88, calories: 4800, skill: 0.9,
    outfit: { kind: 'scissor', design: 4, courage: 1, balance: 2.5, poise: 0.6 }, accessories: [], helmetOffOnDeath: true, relentless: true, aerobic: 2,
    temperament: { work: 1.4, burst: 1.3 },
    look: { skinTone: 'porcelain', hairStyle: 'long', hairColor: '#16110d', facialHair: 'none', eyeColor: 'grey' },
  },

  // ---- The boss -------------------------------------------------------------------------------
  // Lord Vaelen, the Queen's chief jailer: 210 cm, a body of 150 kg (a big man gone soft in the Queen's service:
  // little drilled, `exercise` 0.2, so his strength is a giant's, not a strongman's) in a jousting harness (the
  // Stechzeug and its helm), ~25 kg since all armour was cut to 0.55 of its weight (`outfit.extraMass` 0.165 of his
  // body, was 0.3: ~45 kg; the kit's own 0.44 would make it 66 kg), ~175 kg in all, with the poleaxe in both hands. Slow in the harness, hard
  // to knock down (`poise`); skill 0.8 of which the helm leaves him three quarters (skillFactor).
  // Tuned (tools/dunnottar.js): a rested operative with the sword and buckler beats him about one time in four.
  // Relentless as Noname is (ai.js AI.relentless: no backing off, no room made for the poleaxe, out of a corner along the wall), with a big man's
  // deep wind (`aerobic` 1.8) and his weight set low behind the harness (`outfit.poise` 0.5).
  vaelen: {
    name: 'Lord Vaelen', style: 'warhammer', sex: 'male', heightCm: 210, frame: 'large', age: 38, exercise: 0.35, calories: 5515, skill: 0.9,
    outfit: { kind: 'tournament', design: 1, extraMass: 0.165, balance: 1.5, poise: 0.5 }, accessories: [], relentless: true, aerobic: 1.8,
    look: { skinTone: 'light', hairStyle: 'buzz', hairColor: '#1c1c20', facialHair: 'beard', eyeColor: 'grey' },
  },

  // ---- Pyongyang, the last night (February 1593: the story's interlude before chapter 3) ------------------------------
  // The patrols of Konishi's garrison: an ōdachi champion's build (the user's call, 2026-12-04: 197 cm, medium frame, 34, a
  // samurai's life of drill, `exercise` 0.68, and the calories of a man that size, 6370), far past the period's men (about
  // 157 cm): the biggest man of a garrison, the one a starving townsman remembers. With the ōdachi, in the tōsei gusoku all in
  // black (outfits.js samuraiTosei's last design: black lacquer, black lacing, black buffalo horns, the menpō in the bowl's
  // black; its red eyes a switch, helmstyle.js `eyes`, dark by default). The kit's own skill, courage and protection; nothing
  // here makes him a monster but his size and what he meets.
  // Merciless (`merciless`, ai.js merciless; the user's call, 2026-12-04: the sword or the torch, not holding a man down): in
  // a sacked town the rounds take no one alive, so he never kneels with a knife over a fallen man or holds him down; he cuts him
  // where he lies, and runs a man who flees down and strikes on the run (levelmode/awareness.js AWARE.mercilessAway). Behaviour
  // only: his body, his speed and his blows are his own.
  demonOdachi: {
    name: 'Night patrol samurai', style: 'odachi', sex: 'male', heightCm: 197, frame: 'medium', age: 34, exercise: 0.68, calories: 6370, merciless: true,
    outfit: { kind: 'samuraiTosei', design: 9 }, accessories: ['crest'],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // The same man of the rounds with a torch (the owner's: "some samurai, they are holding a torch light"): demonOdachi's body
  // and black kit, the katana in his right hand and a pitch-pine torch in his left (moves.js torchSword, weapons.js torch) in
  // place of the ōdachi, which wants both hands. His torch lights the ground round him (flameview.js) and sets alight the
  // clothes its flames touch (physics/flame.js FLAME.torch); nothing else about him is changed. Merciless as he is: a man down is
  // struck with the katana or has the torch thrust into him where he lies (its touch sets him alight, as on his feet).
  torchSamurai: {
    name: 'Night patrol samurai with a torch', style: 'torchSword', sex: 'male', heightCm: 197, frame: 'medium', age: 34, exercise: 0.68, calories: 6370, merciless: true,
    outfit: { kind: 'samuraiTosei', design: 9 }, accessories: ['crest'],
    look: { skinTone: 'lightTan', hairStyle: 'topknot', hairColor: '#120d0a', facialHair: 'beard', eyeColor: 'brown' },
  },
  // The father and the daughter, the chapter's two who can be played (outfits.js joseonCivilian: the hanbok, sooted; straw
  // shoes over cotton socks), nothing in their hands (the untrained man's style: a punch is all the body gives). Starved by
  // the occupation (six months of it, the town's grain taken for the garrison): their weight set and their calories the ones
  // that settle there (physiology.js caloriesForWeight), so the starving is the body's (thin limbs, the bones showing, a third
  // of the strength gone with the fat: aging.js starvation), not a number on what they do. Each always the same face
  // (`faceId`, of the Korean set: of its four, the father's the most worn, the daughter's the softest; the set has no
  // child's face, so hers is a young woman's).
  // - The father: a yangban who kept the county's grain books (the story's), never a soldier. His body
  //   (the user's call, 2026-12-04): 173 cm, a medium frame, 49, `exercise` 0.34 (a scholar who walked his county), 1910 kcal
  //   a day (a man that size going hungry). His topknot (sangtu) loosened (hairmass.js sangtuLoose), greying (photoface.js greys the hair
  //   from 42), a thin beard.
  pyFather: {
    name: 'The father', style: 'unskilled', sex: 'male', heightCm: 173, frame: 'medium', age: 49, exercise: 0.34, calories: 1910,
    outfit: { kind: 'joseonCivilian', design: 0 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'sangtuLoose', hairColor: '#1a1512', facialHair: 'goatee', eyeColor: 'brown', faceId: 'korean-m1' },
  },
  // - The daughter: unmarried (the single braid, hairmass.js daenggi). Her body (the user's call, 2026-12-04): 22, 160 cm, a
  //   small frame, `exercise` 0.33 (a household's work), 1120 kcal a day (starving: the least of the three).
  pyDaughter: {
    name: 'The daughter', style: 'unskilled', sex: 'female', heightCm: 160, frame: 'small', age: 22, exercise: 0.33, calories: 1120,
    outfit: { kind: 'joseonCivilian', design: 1 }, accessories: [],
    look: { skinTone: 'lightTan', hairStyle: 'daenggi', hairColor: '#16110e', facialHair: 'none', eyeColor: 'brown', faceId: 'korean-w1' },
  },
};

/** The ids of the cast, in the order above. */
export const LEVEL_PRESET_KEYS = Object.keys(LEVEL_PRESETS);

/** A character of the stage, completed and safe to change (a copy). */
export function levelPreset(key) {
  const preset = LEVEL_PRESETS[key];
  if (!preset) throw new Error(`no level preset named ${key}`);
  return normaliseInputs(structuredClone(preset));
}
