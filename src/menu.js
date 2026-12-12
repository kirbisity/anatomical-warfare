// The way in: a home screen, and from it (in this order) Career (to come), Story,
// Battle Mode, Level Mode, The Last Gate, Deadliest Warrior and the Sandbox; and a character
// creator that goes one plain
// question at a time. The menus only choose fighters and places; the
// fights themselves are the same world as everywhere else (main.js does
// the starting, through the hooks it hands over).

import { normaliseInputs, PRESETS } from './body.js';
import { randomCharacter } from './cast.js';
import { STYLE_KEYS, STYLES } from './moves.js';
import { CLOTH_COLORS, FACTION_KEYS, FACTIONS, factionOf, finishOptions, firstDesignOf, HEADGEAR, headgearOptions, helmChoicesByTier, helmSlotOf, armChoicesByTier, armSlotOf, armSlotOpen, setArmSlot, outfitOf, outfitSets, OUTFITS, randomColors, setHelmSlot, withFinish, wornCard } from './outfits.js';
import { setCardElement } from './setcard.js';
import { openArmourRoster } from './armourrosterview.js';
import { openWeaponRoster } from './weaponrosterview.js';
import { openUnitRoster } from './unitrosterview.js';
import { armourBench, unitBench, weaponBench } from './testbench.js';
import { unitRoster } from './unitroster.js';
import { openInfoPop, withInfo } from './infopop.js';
import { originOf, REGION_ORIGINS, regionName, regionTone, setShade, settleOrigin, skinShadeOf, toneSpan } from './faceregions.js';
import { photoFaceRegions } from './photoface.js';
import { battleOf, SCENARIOS } from './scenarios.js';
import { addBattleThumb, battleThumbUrl } from './battlethumbs.js';
import { battleBranches } from './battlebranches.js';
import { tutorialDone } from './tutorial.js';
import { musterScreen } from './musterview.js';
import { customBattleScreen } from './custombattleview.js';
import { CUSTOM_BATTLE, kitKindsOf } from './custombattle.js';
import { POLITIES, politiesIn, polityKey, polityOfMan, FACTION_REGIONS, REGION_KEYS } from './factions.js';
import { factionEmblem, regionEmblem } from './emblems.js';
import { CARDS, cardsOf, lineShown, ratingOf, starsOf, styleName } from './roster.js';
import { WEAPONS } from './weapons.js';
import { STYLE_NOTES } from './stylenotes.js';
import { randomPair } from './randomfight.js';
import { firstOptions, resolveArms, secondOptions, thirdOptions } from './loadout.js';
import { boltedOn, breedOf, canRide, mountOf } from './horses.js';
import { shadeGradient, shadeTone, toneShade } from './skintones.js';
import { FIGHT_UI_DESIGNS, fightUiChoose, fightUiPreferred } from './fightui/index.js';
import { fightUiLegend } from './fightui/kit.js';
import { STAGE_LIST } from './levelmode/story.js';
import { audioMixer } from './audio/controls.js';
import { hitFeelPanel } from './hitfeelview.js';
import { getLang, LANG_NAMES, LANGS, onLangChange, pick, SEP, setLang, t, tname } from './i18n.js';
import { LAST_GATE, LAST_GATE_MODES, LAST_GATE_MODE_KEYS, lastGateClock } from './lastgate.js';
import { lastGateBoardList, lastStandBuilder } from './lastgateview.js';
import { lastStandLevel } from './squad.js';
import { uiIcon, withIcon } from './uiicons.js';
import { hairStyleKey, hairStylesFor } from './hairmass.js';
import { faceCustomScreen } from './faceui/view.js';
import { unitEditor } from './musterpanel.js';
import { portraitPrint } from './portraits.js';
import { deleteSetup, fighterCode, fighterFromCode, savedFighters, saveFighter } from './savedsetups.js';
import { manCost } from './armycost.js';
import { armOf, armourChoices, boutFighter, draftCode, editFighter, soundInputs } from './unitedit.js';
import { readFaceStore, wearKeptFace } from './faceui/state.js';

// What the character creator offers in each kind of fight.
// Passive is the sandbox's: nobody makes a fighter who will not fight.
const UNARMED = STYLE_KEYS.filter((key) => !STYLES[key].weapon && !STYLES[key].passive);
const ARMED = STYLE_KEYS.filter((key) => STYLES[key].weapon);
const HAIR = { black: '#120d0a', 'dark brown': '#2a1a10', brown: '#6b4a2a', blond: '#c9a25e', red: '#8a3a1c', grey: '#8d8d8d' };
// Every hair style, each sex's own first (hairmass.js: any style can be chosen for anyone).
const HAIR_STYLES = { male: hairStylesFor('male'), female: hairStylesFor('female') };
/** A style's name, and its weapon when the name does not already say it. */
const words = (key) => key.replace(/([A-Z])/g, ' $1').toLowerCase();
// The creator's chips and swatches (hair, eyes, beards, skin, the cloth colours, a horse's barding), in either language.
const OPTION_WORDS = {
  cleanShort: { en: 'clean short', zh: '利落短发' }, fade: { en: 'fade', zh: '渐变' }, buzz: { en: 'buzz', zh: '寸头' }, spiky: { en: 'spiky', zh: '刺头' },
  cornrows: { en: 'cornrows', zh: '脏辫' }, midLong: { en: 'mid long', zh: '中长发' }, long: { en: 'long', zh: '长发' }, dreads: { en: 'dreads', zh: '雷鬼辫' },
  topknot: { en: 'topknot', zh: '发髻' }, sakayaki: { en: 'sakayaki', zh: '月代头' }, bald: { en: 'bald', zh: '光头' }, bun: { en: 'bun', zh: '盘发' }, ponytail: { en: 'ponytail', zh: '马尾' },
  none: { en: 'none', zh: '无' }, stubble: { en: 'stubble', zh: '胡茬' }, mustache: { en: 'mustache', zh: '八字胡' }, beard: { en: 'beard', zh: '络腮胡' },
  brown: { en: 'brown', zh: '棕' }, hazel: { en: 'hazel', zh: '榛色' }, blue: { en: 'blue', zh: '蓝' }, green: { en: 'green', zh: '绿' }, grey: { en: 'grey', zh: '灰' },
  amber: { en: 'amber', zh: '琥珀' }, black: { en: 'black', zh: '黑' }, 'dark brown': { en: 'dark brown', zh: '深棕' }, blond: { en: 'blond', zh: '金' }, red: { en: 'red', zh: '红' },
  porcelain: { en: 'porcelain', zh: '瓷白' }, light: { en: 'light', zh: '白皙' }, lightTan: { en: 'light tan', zh: '浅麦色' }, medium: { en: 'medium', zh: '中等' },
  tan: { en: 'tan', zh: '小麦色' }, deep: { en: 'deep', zh: '深色' },
  "kit's own": { en: "kit's own", zh: '套装原色' }, navy: { en: 'navy', zh: '藏青' }, maroon: { en: 'maroon', zh: '栗红' }, charcoal: { en: 'charcoal', zh: '炭灰' },
  white: { en: 'white', zh: '白' }, olive: { en: 'olive', zh: '橄榄绿' }, denim: { en: 'denim', zh: '牛仔蓝' }, sand: { en: 'sand', zh: '沙色' }, sky: { en: 'sky', zh: '天蓝' },
  forest: { en: 'forest', zh: '墨绿' }, yellow: { en: 'yellow', zh: '黄' }, ochre: { en: 'ochre', zh: '赭黄' }, orange: { en: 'orange', zh: '橙' }, rust: { en: 'rust', zh: '铁锈红' },
  wine: { en: 'wine', zh: '酒红' }, purple: { en: 'purple', zh: '紫' }, slate: { en: 'slate', zh: '石板灰' }, linen: { en: 'linen', zh: '亚麻' }, undyed: { en: 'undyed', zh: '本色' },
  cream: { en: 'cream', zh: '米白' }, plate: { en: 'plate', zh: '板甲' }, lamellar: { en: 'lamellar', zh: '札甲' }, brigandine: { en: 'brigandine', zh: '布面甲' }, mingFront: { en: 'front barding', zh: '马面帘与胸甲' },
  mail: { en: 'mail', zh: '锁子甲' }, leather: { en: 'leather', zh: '皮甲' }, scale: { en: 'scale', zh: '鳞甲' }, felt: { en: 'felt', zh: '毡甲' },
};
/** An option's words in the language in force (its English words when there is no entry). */
const optionWords = (key) => (OPTION_WORDS[key] ? pick(OPTION_WORDS[key]) : words(key));
/** A line of names joined by ' · ' ("Longsword · Gothic harness"), each part in the language in force. */
const nameLine = (line) => String(line ?? '').split(SEP).map(tname).join(SEP);

// (`icon`: the name of the drawn icon in front of its words, uiicons.js.)
const el = (tag, { icon, ...props } = {}, ...children) => {
  const node = Object.assign(document.createElement(tag), props);
  node.append(...children.filter((child) => child !== null && child !== undefined));
  return icon ? withIcon(node, icon) : node;
};

/** A screen: title, subtitle, body, and a back button. */
function screen(id, title, subtitle, onBack) {
  const root = document.getElementById(id);
  root.replaceChildren();
  root.className = 'screen';
  const head = el('header', { className: 'screen-head' });
  if (onBack) head.append(el('button', { className: 'back', type: 'button', textContent: t('common.back'), onclick: onBack }));
  head.append(el('div', { className: 'titles' }, el('h1', { textContent: title }), subtitle ? el('p', { className: 'lede', textContent: subtitle }) : null));
  const body = el('div', { className: 'screen-body' });
  root.append(head, body);
  return body;
}

/**
 * A choice: glyph (the name of its drawn icon), kicker and title, kept small (its line of text is its tooltip, and a battle's whole story is behind
 * its info button: `withStory`). Without `onClick`, not open yet: shown, dimmed, and saying so.
 */
function choice({ glyph, kicker, title, text, onClick, tone = '', quiet = false }) {
  const open = Boolean(onClick);
  return el('button', { className: `choice ${tone}${open ? '' : ' soon'}`, type: 'button', title: text ?? '', onclick: onClick ?? null, ariaDisabled: open ? null : 'true' },
    uiIcon(glyph),
    el('span', { className: 'words' }, kicker ? el('em', { textContent: kicker }) : null, el('b', { textContent: title }), text && !quiet ? el('span', { className: 'note', textContent: text }) : null));
}

/** A choice with its story (`title`, `kicker`, the paragraphs of `lines`) a tap away behind its info button (infopop.js). */
const withStory = (card, { title, kicker, lines }) => withInfo(card, () => el('div', { className: 'story-info' },
  kicker ? el('em', { textContent: kicker }) : null, el('b', { textContent: title }), ...lines.filter(Boolean).map((line) => el('p', { textContent: line }))), t('menu.story', { title }));

/** Each style's faction, by the character who fights in it (ring if none does): for grouping styles. */
const STYLE_FACTION = (key) => {
  const character = Object.values(PRESETS).find((preset) => preset.style === key);
  return character ? factionOf(character) : 'ring';
};

/** Install the menus. `game` is the set of hooks main.js provides. */
export function installMenus(game) {
  // The screen open now, drawn again in the new language when it changes (each screen sets it; null: nothing to redraw).
  let redraw = null;
  onLangChange(() => {
    if (redraw && document.body.dataset.overlay) redraw();
  });
  const show = (id) => {
    if (!id) redraw = null;
    for (const other of ['home', 'lastgate-screen', 'levels-screen', 'muster-screen', 'custom-screen', 'stages-screen', 'versus', 'wizard', 'settings-screen', 'face-screen']) document.getElementById(other).hidden = other !== id;
    document.body.dataset.overlay = id ?? '';
  };
  const close = () => show(null);

  // ---- Home ------------------------------------------------------------
  // The four ways to play, in order, and below them small links: the tutorial, the battle tutorial, the sandbox and Settings.
  // The rest (the faces, the attack controls, the intro, Level Mode) lives in Settings (settings(), below).
  function home() {
    game.attract();
    redraw = home;
    const body = screen('home', t('game.title'), t('menu.home.lede'), null);
    body.parentElement.classList.add('home');
    body.append(el('div', { className: 'choices home-choices' },
      // Story mode: the stories, each played its own way for now (stories(), below).
      choice({ glyph: 'book', kicker: t('menu.home.story.kicker'), title: t('menu.home.story.title'), text: t('menu.home.story.text'), onClick: () => stories(), tone: 'gold' }),
      choice({ glyph: 'banner', kicker: t('menu.home.battle.kicker'), title: t('menu.home.battle.title'), text: t('menu.home.battle.text'), onClick: levels, tone: 'gold' }),
      choice({ glyph: 'skull', kicker: t('menu.home.versus.kicker'), title: t('menu.home.versus.title'), text: t('menu.home.versus.text'), onClick: versus }),
      choice({ glyph: 'shield', kicker: t('menu.home.gate.kicker'), title: tname(LAST_GATE.title), text: t('menu.home.gate.text'), onClick: () => lastGate(), tone: 'mist' })),
      // The tutorial (the yard, then the battle), the battle part alone, and the sandbox: small links beside Settings.
      el('div', { className: 'home-links' },
        el('button', { className: 'replay-intro', type: 'button', icon: 'target', textContent: t('menu.home.tutorial'), onclick: () => { close(); game.tutorial(); } }),
        el('button', { className: 'replay-intro', type: 'button', icon: 'banner', textContent: t('menu.home.battleTutorial'), onclick: () => { close(); game.battleTutorial(); } }),
        el('button', { className: 'replay-intro', type: 'button', icon: 'flask', textContent: t('menu.home.sandbox.title'), title: t('menu.home.sandbox.text'), onclick: () => { close(); game.sandbox(); } }),
        // The rosters (rosterview.js): every armour set, weapon and unit, its story, figures and price.
        // Each entry's pop-up has a Test button (testbench.js): a bench fought as the player, Back from it the home screen.
        el('button', { className: 'replay-intro', type: 'button', icon: 'shield', textContent: t('roster.armour.title'), onclick: () => openArmourRoster({ portrait: game.setPortrait, onTest: (entry) => { close(); game.testBench(armourBench(entry)); } }) }),
        el('button', { className: 'replay-intro', type: 'button', icon: 'swords', textContent: t('roster.weapons.title'), onclick: () => openWeaponRoster({ onTest: (entry) => { close(); game.testBench(weaponBench(entry)); } }) }),
        el('button', { className: 'replay-intro', type: 'button', icon: 'figure', textContent: t('roster.units.title'), onclick: () => openUnitRoster({ portrait: game.portrait, onTest: (entry) => {
          // (Each press a new opponent, never the last one again.)
          let last = null;
          const again = () => {
            const bench = unitBench(entry, unitRoster(), Math.random, last);
            last = bench.foe;
            return bench;
          };
          close();
          game.testBench(again(), again);
        } }) }),
        el('button', { className: 'replay-intro', type: 'button', icon: 'cog', textContent: t('menu.home.settings'), onclick: settings })));
    show('home');
  }

  // ---- The face customizer (faceui/view.js) ------------------------------------------------------------------------
  // Opened from Settings (the face kept and, if ticked, worn by the Deadliest Warrior creator's fighter) and from the creator's Look
  // step (`onUse`: the face put on the fighter being made, as `look.faceCustom`). It redraws itself on a switch of language.
  function faceScreen(options) {
    redraw = null;
    show('face-screen');
    faceCustomScreen(document.getElementById('face-screen'), options);
  }

  /**
   * The face customizer's Copy to a new fighter: the character creator from a dealt man of the face's sex wearing it (and its
   * hair), and the one made kept in My fighters and put in Deadliest Warrior's red corner as his own; Back from the creator is back to the face.
   */
  function fighterOfFace(face, hair) {
    let start = randomCharacter();
    for (let tries = 0; tries < 24 && start.sex !== face.sex; tries += 1) start = randomCharacter();
    start = { ...start, sex: face.sex, look: { ...start.look, faceCustom: face, ...(hair ? { hairStyle: hair, hairDealt: false } : {}) } };
    wizard({
      event: 'any', start, finish: () => t('menu.versus.use'),
      onDone: (inputs) => { saveFighter({ inputs, title: inputs.name, faction: polityOfMan(inputs), mounted: false }); game.attract(); versus({ custom: { red: { key: `custom-red-${Date.now()}`, title: inputs.name, line: styleName(STYLES[inputs.style]), inputs }, blue: null } }); },
      onBack: () => { game.attract(); faceScreen({ face, hair, onBack: settings, onCopy: fighterOfFace }); },
    });
  }

  // ---- Settings ----------------------------------------------------------
  // The sound's mixer (audio/controls.js), kept in this browser, and the way to the sound bench (audio/bench.js).
  function settings() {
    redraw = settings;
    const body = screen('settings-screen', t('settings.title'), t('settings.lede'), home);
    const panel = el('div', { className: 'settings-panel' });
    // The language (src/i18n.js): the whole game's, kept in this browser; a tap switches every screen at once.
    const langRow = el('section', { className: 'audio-mixer lang-row', ariaLabel: t('settings.language') }, el('h2', { textContent: t('settings.language') }),
      el('div', { className: 'seg lang-seg', role: 'radiogroup' }, ...LANGS.map((code) => {
        const on = code === getLang();
        const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: LANG_NAMES[code], role: 'radio', ariaChecked: String(on), lang: code === 'zh' ? 'zh-CN' : 'en' });
        button.dataset.lang = code;
        button.onclick = () => setLang(code);
        return button;
      })));
    panel.append(langRow);
    // The picture's quality (levelmode/quality.js), on a phone as on a desk: auto lets the frame rate choose, ultra holds everything on, low the cheapest picture.
    if (game.quality) {
      const note = el('p', { className: 'quality-note' });
      const seg = el('div', { className: 'seg quality-seg', role: 'radiogroup' });
      const draw = () => {
        const held = game.quality.get();
        note.textContent = t(`settings.quality.${held}.text`);
        seg.replaceChildren(...game.quality.modes.map((mode) => {
          const on = mode === held;
          const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: t(`settings.quality.${mode}`), role: 'radio', ariaChecked: String(on) });
          button.dataset.quality = mode;
          button.onclick = () => { game.quality.set(mode); draw(); };
          return button;
        }));
      };
      draw();
      panel.append(el('section', { className: 'audio-mixer quality-row', ariaLabel: t('settings.quality') }, el('h2', { textContent: t('settings.quality') }), seg, note));
    }
    // Adaptive resolution (adaptres.js): on, the picture is drawn with fewer pixels while the graphics card cannot keep up; off, always the full pixels.
    if (game.dynamicResolution) {
      const note = el('p', { className: 'quality-note' });
      const seg = el('div', { className: 'seg dynres-seg', role: 'radiogroup' });
      const draw = () => {
        const held = game.dynamicResolution.get();
        note.textContent = t(`settings.dynres.${held ? 'on' : 'off'}.text`);
        seg.replaceChildren(...[true, false].map((value) => {
          const on = value === held;
          const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: t(`settings.dynres.${value ? 'on' : 'off'}`), role: 'radio', ariaChecked: String(on) });
          button.dataset.dynres = value ? 'on' : 'off';
          button.onclick = () => { game.dynamicResolution.set(value); draw(); };
          return button;
        }));
      };
      draw();
      panel.append(el('section', { className: 'audio-mixer quality-row dynres-row', ariaLabel: t('settings.dynres') }, el('h2', { textContent: t('settings.dynres') }), seg, note));
    }
    // The camera's shutter (motionblur.js): off, subtle or cinematic; and its breath, on or off. Each kept in this browser.
    if (game.motionBlur) {
      const note = el('p', { className: 'quality-note' });
      const seg = el('div', { className: 'seg motionblur-seg', role: 'radiogroup' });
      const draw = () => {
        const held = game.motionBlur.get();
        note.textContent = t(`settings.motionblur.${held}.text`);
        seg.replaceChildren(...game.motionBlur.levels.map((level) => {
          const on = level === held;
          const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: t(`settings.motionblur.${level}`), role: 'radio', ariaChecked: String(on) });
          button.dataset.motionblur = level;
          button.onclick = () => { game.motionBlur.set(level); draw(); };
          return button;
        }));
      };
      draw();
      panel.append(el('section', { className: 'audio-mixer quality-row motionblur-row', ariaLabel: t('settings.motionblur') }, el('h2', { textContent: t('settings.motionblur') }), seg, note));
    }
    if (game.cameraBreath) {
      const note = el('p', { className: 'quality-note' });
      const seg = el('div', { className: 'seg breath-seg', role: 'radiogroup' });
      const draw = () => {
        const held = game.cameraBreath.get();
        note.textContent = t(`settings.breath.${held ? 'on' : 'off'}.text`);
        seg.replaceChildren(...[true, false].map((value) => {
          const on = value === held;
          const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: t(`settings.breath.${value ? 'on' : 'off'}`), role: 'radio', ariaChecked: String(on) });
          button.dataset.breath = value ? 'on' : 'off';
          button.onclick = () => { game.cameraBreath.set(value); draw(); };
          return button;
        }));
      };
      draw();
      panel.append(el('section', { className: 'audio-mixer quality-row breath-row', ariaLabel: t('settings.breath') }, el('h2', { textContent: t('settings.breath') }), seg, note));
    }
    // The follow camera's viewpoint (followcam.js): he on the left of the picture (as it always was), straight behind him, or on the right.
    if (game.cameraView) {
      const note = el('p', { className: 'quality-note' });
      const seg = el('div', { className: 'seg controls-seg view-seg', role: 'radiogroup' });
      const draw = () => {
        const held = game.cameraView.get();
        note.textContent = t(`settings.view.${held}.text`);
        seg.replaceChildren(...game.cameraView.views.map((id) => {
          const on = id === held;
          const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: t(`settings.view.${id}`), role: 'radio', ariaChecked: String(on) });
          button.dataset.view = id;
          button.onclick = () => { game.cameraView.set(id); draw(); };
          return button;
        }));
      };
      draw();
      panel.append(el('section', { className: 'audio-mixer quality-row view-row', ariaLabel: t('settings.view') }, el('h2', { textContent: t('settings.view') }), seg, note));
    }
    // How the player attacks (fightui/): tapping his man or the buttons, kept in this browser; and the colours of the blows (only here, not in the fight).
    const attackNames = { target: t('menu.controls.body'), buttons: t('menu.controls.buttons') };
    const controlsSeg = el('div', { className: 'seg controls-seg', role: 'radiogroup' });
    const drawControls = () => controlsSeg.replaceChildren(...Object.keys(FIGHT_UI_DESIGNS).map((id) => {
      const on = id === fightUiPreferred();
      const button = el('button', { type: 'button', className: on ? 'on' : '', textContent: attackNames[id] ?? FIGHT_UI_DESIGNS[id].name, role: 'radio', ariaChecked: String(on) });
      button.dataset.controls = id;
      button.onclick = () => { fightUiChoose(id); drawControls(); };
      return button;
    }));
    drawControls();
    panel.append(el('section', { className: 'audio-mixer controls-row', ariaLabel: t('settings.controls') }, el('h2', { textContent: t('settings.controls') }), controlsSeg, el('p', { className: 'quality-note', textContent: t('menu.controls.title') }),
      el('h3', { className: 'fu-legend-head', textContent: t('menu.controls.legend') }), el('div', { className: 'fu-legend fu-legend-settings', innerHTML: fightUiLegend() })));
    // The face customizer (faceui/): the face the Deadliest Warrior creator's fighter wears, kept in this browser.
    panel.append(el('section', { className: 'audio-mixer faces-row', ariaLabel: t('face.home') }, el('h2', { textContent: t('face.home') }),
      el('p', { className: 'quality-note', textContent: t('face.homeTitle') }),
      el('button', { className: 'replay-intro', type: 'button', icon: 'palette', textContent: t('face.home'), onclick: () => faceScreen({ onBack: settings, onCopy: fighterOfFace }) })));
    if (game.audio) panel.append(audioMixer(game.audio));
    if (game.hitFeel) panel.append(hitFeelPanel(game.hitFeel.settings, game.hitFeel.save));
    panel.append(el('button', { className: 'bench-open', type: 'button', icon: 'headset', textContent: t('settings.bench'), onclick: () => game.soundBench?.() }));
    // More: what is built but is not one of the four ways to play. Level Mode is the Dunnottar stage, which is listed with the
    // stories, so it opens that list (its Back to Settings again); the intro starts as it always did.
    panel.append(el('section', { className: 'audio-mixer more-row', ariaLabel: t('settings.more') }, el('h2', { textContent: t('settings.more') }),
      el('div', { className: 'more-links' },
        el('button', { className: 'replay-intro', type: 'button', icon: 'banner', textContent: t('settings.more.level'), title: t('settings.more.levelText'), onclick: () => stories(settings) }),
        // The intro (intro.js) again: the legends, then back to the menu.
        el('button', { className: 'replay-intro', type: 'button', textContent: t('menu.home.intro'), onclick: () => { close(); game.intro(home); } }))));
    body.append(panel);
    show('settings-screen');
  }

  // ---- Last Stand Squad: a level, the squad, its places, and in (lastgate.js, squad.js) ----------------------------
  // The levels as cards (the hero's look, the level and its land, the hero and his weapon, what he is good for, the horde he
  // faces, the level's best); a tap opens its squad builder (lastgateview.js), then the squad's placing before the gate
  // (musterview.js, locked), then the run. The best runs in this browser, a board for each, behind a button. `key`: straight
  // to that level's builder (the end card's Squad).
  function lastGate(key = null) {
    if (key in LAST_GATE_MODES) return lastStandSquad(key);
    redraw = () => lastGate();
    const body = screen('lastgate-screen', tname(LAST_GATE.title), t('menu.gate.lede'), home);
    body.parentElement.classList.add('lg-pick');
    const cards = el('div', { className: 'lg-heroes' }, ...LAST_GATE_MODE_KEYS.map((mode) => {
      const spec = LAST_GATE_MODES[mode];
      const image = el('img', { alt: '', draggable: false });
      game.portrait?.(`lastgate-${mode}`, spec.hero()).then((url) => { image.src = url; });
      const best = game.lastGateBoard?.best?.(mode);
      return el('button', { className: 'lg-hero', type: 'button', onclick: () => lastStandSquad(mode) },
        el('span', { className: 'lg-hero-look' }, image),
        el('span', { className: 'lg-hero-words' },
          el('em', { textContent: t('menu.gate.level', { level: spec.level, region: tname(pick(spec.region)) }) }),
          el('b', { icon: spec.glyph, textContent: tname(spec.title) }),
          el('em', { textContent: `${tname(spec.label)} · ${tname(spec.weapon)}` }),
          el('span', { textContent: pick(spec.strength) }),
          el('small', { textContent: pick(spec.blurb) }),
          best ? el('i', { className: 'lg-hero-best', textContent: t('menu.gate.best', { kills: best.kills, clock: lastGateClock(best.seconds) }) }) : null));
    }));
    const board = el('div', { className: 'lg-menu-board', hidden: true }, el('h2', { textContent: t('menu.gate.board') }),
      ...LAST_GATE_MODE_KEYS.map((mode) => el('section', { className: 'lg-menu-board-mode' },
        el('h3', { icon: LAST_GATE_MODES[mode].glyph, textContent: tname(LAST_GATE_MODES[mode].title) }),
        lastGateBoardList(game.lastGateBoard?.list(mode) ?? []))));
    const toggle = el('button', { type: 'button', className: 'lg-board-toggle', icon: 'trophy', textContent: t('menu.gate.boardButton'), onclick: () => {
      board.hidden = !board.hidden;
      cards.hidden = !board.hidden;
      toggle.dataset.icon = board.hidden ? 'trophy' : '';
      toggle.textContent = board.hidden ? t('menu.gate.boardButton') : t('menu.gate.levels');
    } });
    body.append(cards, board, toggle);
    show('lastgate-screen');
  }

  /** A level's squad builder, then its placing; started, the run with that squad where it was put (main.js enterLastGate). */
  function lastStandSquad(mode) {
    const root = document.getElementById('lastgate-screen');
    const spec = LAST_GATE_MODES[mode];
    show('lastgate-screen');
    // (The squad builder and its placing draw their own words: lastgateview.js, musterview.js.)
    redraw = null;
    lastStandBuilder(root, {
      mode,
      portrait: game.portrait?.(`lastgate-${mode}`, spec.hero()) ?? null,
      onBack: () => lastGate(),
      onNext: (men) => {
        const level = lastStandLevel(mode, men);
        musterScreen(root, {
          key: `laststand-${mode}`, level, locked: true, corners: ['red'], formations: { red: 'level' }, lead: { corner: 'red', index: 0 },
          backLabel: t('menu.gate.back'), resetLabel: t('menu.gate.reset'), startLabel: t('menu.gate.start'), lede: t('menu.gate.muster'),
          onBack: () => lastStandSquad(mode),
          onStart: (setup) => {
            close();
            game.lastGate(mode, { men: setup.cast.red.slice(1), places: setup.places.red ?? level.places.red });
          },
        });
      },
    });
  }

  // ---- Story mode: the stories ---------------------------------------------------
  // Two stories with two ways of playing, kept apart for now and meant to grow together: one Ming conscript's life (src/story/,
  // its own screen, storyview.js, opened over the fight behind the menus) and the Dunnottar stage (src/levelmode/, started through
  // `game.onStage(key)`, which main.js wires; unwired, its card does nothing). Stages not open yet are left off.
  // `back` the screen its Back returns to: home, or Settings when it was opened from Settings' More (Level Mode).
  function stories(back = home) {
    redraw = () => stories(back);
    const body = screen('stages-screen', t('menu.home.story.title'), t('menu.stories.lede'), back);
    // Its picture is the Hun River battle (Sarhu, 1619) the life ends in.
    const lifeCard = addBattleThumb(choice({ glyph: 'book', kicker: t('menu.stories.life.kicker'), title: t('menu.stories.life.title'), text: t('menu.stories.life.text'), onClick: () => { close(); game.story?.(); }, tone: 'gold' }), 'sarhu');
    const life = withStory(lifeCard, { title: t('menu.stories.life.title'), kicker: t('menu.stories.life.kicker'), lines: [t('menu.stories.life.text')] });
    const stageCards = STAGE_LIST.filter((stage) => stage.ready).map((stage) => {
      const card = choice({
        glyph: stage.glyph, kicker: pick(stage.kicker), title: pick(stage.title), text: pick(stage.blurb), tone: 'storm',
        onClick: () => { if (!game.onStage) return; close(); game.onStage(stage.key); },
      });
      addBattleThumb(card, stage.key);
      return withStory(card, { title: pick(stage.title), kicker: pick(stage.kicker), lines: [pick(stage.blurb)] });
    });
    body.append(el('div', { className: 'choices levels stages' }, life, ...stageCards));
    show('stages-screen');
  }

  // ---- Battle Mode: the levels --------------------------------------------------
  // Two levels: the wars (battlebranches.js), below the custom battle and the tutorial, and a war's battles. A battle is one tap from
  // there as the level has it; its Set up button opens the setup (musterview.js): the armies, their order, the man played; behind its
  // info button its story. The custom battle first (custombattleview.js): the player's own ground, sides and men.
  // The war open last is kept for the session (and, as a nicety, in this browser), so Battle Mode opens on it again after a battle.
  const BRANCH_KEY = 'anatomical-warfare.battleBranch';
  let openBranch = (() => { try { return globalThis.localStorage?.getItem(BRANCH_KEY) ?? null; } catch { return null; } })();
  const keepBranch = (key) => {
    openBranch = key;
    try { if (key) globalThis.localStorage?.setItem(BRANCH_KEY, key); else globalThis.localStorage?.removeItem(BRANCH_KEY); } catch { /* kept for the session only */ }
  };
  // The tutorial's part picked on its card: the yard (every control) until it is done, then the battle (a company to lead).
  let tutorialPart = null;

  function levels() {
    const branch = battleBranches().find((each) => each.key === openBranch);
    if (branch) return branchScreen(branch);
    keepBranch(null);
    redraw = levels;
    const body = screen('levels-screen', t('menu.home.battle.title'), t('menu.levels.lede'), home);
    const custom = addBattleThumb(choice({ glyph: 'swords', kicker: t('menu.levels.custom.kicker'), title: tname(CUSTOM_BATTLE.title), text: t('menu.levels.custom.text'), onClick: customBattle, tone: 'gold', quiet: true }), CUSTOM_BATTLE.key);
    const tutorial = tutorialCard();
    body.append(el('div', { className: 'choices levels levels-top' }, custom, tutorial), el('div', { className: 'choices levels branches' }, ...battleBranches().map(branchCard)));
    show('levels-screen');
  }

  /** The tutorial as one card: a switch between its two parts, the yard and the battle, and one Start. */
  function tutorialCard() {
    tutorialPart ??= tutorialDone() ? 'battle' : 'yard';
    const PARTS = {
      yard: { glyph: 'target', kicker: 'menu.levels.yard.kicker', text: 'menu.levels.yard.text', start: () => game.tutorial() },
      battle: { glyph: 'banner', kicker: 'menu.levels.battleTutorial.title', text: 'menu.levels.battleTutorial.text', start: () => game.battleTutorial() },
    };
    const card = el('div', { className: 'choice gold levels-tutorial' });
    const draw = () => {
      const part = PARTS[tutorialPart];
      const tab = (key) => el('button', { type: 'button', className: `tutorial-part${key === tutorialPart ? ' on' : ''}`, ariaPressed: String(key === tutorialPart), textContent: t(`menu.levels.tutorial.${key}`), onclick: () => { tutorialPart = key; draw(); } });
      card.replaceChildren(
        uiIcon(part.glyph),
        el('span', { className: 'words' }, el('em', { textContent: t(part.kicker) }), el('b', { textContent: t('menu.levels.yard.title') }), el('span', { className: 'note', textContent: t(part.text) })),
        el('div', { className: 'tutorial-foot' },
          el('div', { className: 'seg tutorial-switch', role: 'group' }, tab('yard'), tab('battle')),
          el('button', { type: 'button', className: 'tutorial-start', textContent: t('menu.levels.tutorial.start'), onclick: () => { close(); part.start(); } })));
    };
    draw();
    return card;
  }

  /** A war's card: its title, years and number of battles, its sides' emblems, and its first battle's poster (or the next one that has one). */
  function branchCard(branch) {
    const count = t(branch.battles.length === 1 ? 'menu.levels.count.one' : 'menu.levels.count', { n: branch.battles.length });
    const years = pick(branch.years);
    const card = choice({ glyph: 'banner', kicker: years || count, title: pick(branch.title), text: pick(branch.blurb), onClick: () => { keepBranch(branch.key); branchScreen(branch); }, quiet: true });
    card.classList.add('branch-card');
    const shown = [...branch.battles, branch.poster].filter((key) => key && battleThumbUrl(key));
    if (shown.length) {
      addBattleThumb(card, shown[0]);
      const image = card.children[0];
      let at = 0;
      if (image?.className === 'thumb') image.onerror = () => {
        at += 1;
        if (at < shown.length) image.src = battleThumbUrl(shown[at]);
        else { card.classList.remove('has-thumb'); image.remove(); }
      };
    }
    card.append(el('span', { className: 'branch-emblems' }, ...branch.emblems.map((key) => factionEmblem(key))), el('span', { className: 'branch-count', textContent: count }));
    return card;
  }

  /** A war's battles, each as its card (its poster, its story behind the info button, Set up for a battle of armies); Back to the wars. */
  function branchScreen(branch) {
    redraw = levels;
    const body = screen('levels-screen', pick(branch.title), pick(branch.blurb), () => { keepBranch(null); levels(); });
    const card = (key) => {
      const level = SCENARIOS[key];
      const play = choice({ glyph: { rebellion: 'wheat', pride: 'glove', port: 'ship', agincourt: 'bow', cerignola: 'flame', pavia: 'flame', otumba: 'sun', canton: 'flame', sanyuanli: 'rain', mohi: 'horse', ainJalut: 'moon', tumu: 'horse', nagashino: 'gun', sekigahara: 'torii', pyongyang: 'pagoda', byeokjegwan: 'horse', ronin47: 'snowflake', shiroyama: 'blade', cajamarca: 'sun', zeelandia: 'anchor', nanjing: 'pagoda', wokou: 'pennon', qiJiguang: 'shield', rhodes: 'moon', hattin: 'sun', thirty: 'swords', malta: 'castle' }[key] ?? 'banner', kicker: tname(pick(level.place)).split(' · ').pop(), title: tname(level.title), text: pick(level.blurb), onClick: () => { close(); game.level(key); }, quiet: true });
      addBattleThumb(play, key);
      const told = withStory(play, { title: tname(level.title), kicker: tname(pick(level.place)), lines: [pick(level.blurb), pick(level.roster)] });
      // (The card's kicker is the date alone, to fit one line; the info button has the place too.) A battle of armies (a `cast`) can be set up; a duel cannot.
      if (!level.cast) return told;
      return el('div', { className: 'level-card' }, told, el('button', { className: 'level-setup', type: 'button', icon: 'cog', textContent: t('menu.levels.setup'), title: t('menu.levels.setupTitle', { title: tname(level.title) }), onclick: () => muster(key) }));
    };
    body.append(el('div', { className: 'choices levels branch-battles' }, ...branch.battles.map(card)));
    show('levels-screen');
  }

  /** A battle's setup screen (musterview.js); started, the battle as set up (main.js enterLevel). */
  function muster(key) {
    show('muster-screen');
    redraw = null;
    musterScreen(document.getElementById('muster-screen'), { key, level: battleOf(key), onBack: levels, onStart: (setup) => { close(); game.level(key, setup); } });
  }

  /** The custom battle: its ground and sides, then its men placed (custombattleview.js); fought as any set-up battle is. */
  function customBattle() {
    show('custom-screen');
    redraw = null;
    customBattleScreen(document.getElementById('custom-screen'), { onBack: levels, onFight: (setup) => { close(); game.level(CUSTOM_BATTLE.key, setup); }, portrait: game.portrait ?? null });
  }

  // ---- Deadliest Warrior -------------------------------------------------------
  // (`kept`: the picks of the screen as it was, when it is drawn again in another language.)
  function versus(kept = null) {
    // Each side picks a region, then a faction in it (factions.js), then turns its carousel through that faction's cards
    // (roster.js CARDS: its fighters, a shared unit in the faction's own look).
    const faction = kept?.faction ?? { red: 'england', blue: 'japanese' };
    const custom = kept?.custom ?? { red: null, blue: null };
    // On horseback (each side's pick; only a man whose kit rides can: horses.js).
    const mounted = kept?.mounted ?? { red: false, blue: false };
    const body = screen('versus', t('menu.home.versus.title'), null, home);
    body.parentElement.classList.add('dw');
    const roster = (corner) => cardsOf(faction[corner]);
    // The regions and factions with cards to pick.
    const shownFactions = (region) => politiesIn(region).filter((key) => cardsOf(key).length);
    const shownRegions = REGION_KEYS.filter((region) => shownFactions(region).length);
    // A faction opens on its flagship (`flagship` in the roster), else on its first.
    const opening = (corner) => Math.max(0, roster(corner).findIndex((warrior) => warrior.flagship));
    const at = kept?.at ?? { red: opening('red'), blue: opening('blue') };
    redraw = () => versus({ faction, custom, mounted, at });
    const entry = (corner) => custom[corner] ?? roster(corner)[at[corner]];
    // The unit editor's sheet (musterpanel.js unitEditor), over the screen for whichever side is being adjusted.
    const sheet = el('div', { className: 'setup-sheet setup-editor dw-editor', hidden: true, role: 'dialog' });
    const closeSheet = () => { sheet.hidden = true; sheet.replaceChildren(); };
    const sides = {};
    for (const corner of ['red', 'blue']) {
      const pickFaction = (key) => {
        faction[corner] = key;
        at[corner] = opening(corner);
        custom[corner] = null;
        build(corner);
      };
      // The regions' row (a region opens on its first faction), and under it the chosen region's factions.
      const regions = el('div', { className: 'dw-tabs dw-regions', role: 'tablist' }, ...shownRegions.map((key) => {
        const tab = el('button', { type: 'button', className: 'dw-tab', role: 'tab', title: pick(FACTION_REGIONS[key].blurb) }, regionEmblem(key) ?? uiIcon(FACTION_REGIONS[key].glyph), el('b', { textContent: tname(FACTION_REGIONS[key].label) }));
        tab.dataset.region = key;
        tab.style.setProperty('--faction', FACTION_REGIONS[key].colour);
        tab.onclick = () => { if (POLITIES[faction[corner]].region !== key) pickFaction(shownFactions(key)[0]); };
        return tab;
      }));
      const tabs = el('div', { className: 'dw-tabs dw-factions', role: 'tablist' });
      // A mouse wheel turns into a sideways scroll on a row (a trackpad's own sideways swipe passes through).
      for (const row of [regions, tabs]) {
        row.addEventListener('wheel', (wheel) => {
          if (row.scrollWidth <= row.clientWidth || Math.abs(wheel.deltaX) > Math.abs(wheel.deltaY)) return;
          row.scrollLeft += wheel.deltaY;
          wheel.preventDefault();
        }, { passive: false });
      }
      const stage = el('div', { className: 'dw-stage' });
      const title = el('div', { className: 'dw-name' });
      const prev = el('button', { className: 'dw-arrow prev', type: 'button', ariaLabel: t('menu.versus.prev'), textContent: '‹', onclick: () => turn(corner, -1) });
      const next = el('button', { className: 'dw-arrow next', type: 'button', ariaLabel: t('menu.versus.next'), textContent: '›', onclick: () => turn(corner, 1) });
      // The character creator, from a dealt man (Make your own) or from the man shown (Copy: his body, style, kit and look as
      // they are, to change); either way the one made stands on this side as his own.
      // The one made is kept in My fighters too (savedsetups.js saveFighter).
      const create = (start) => makeFighter(start, (inputs) => { custom[corner] = { key: `custom-${corner}-${Date.now()}`, title: inputs.name, line: styleName(STYLES[inputs.style]), inputs }; draw(corner); });
      const own = el('button', { className: 'dw-own', type: 'button', icon: 'pencil', textContent: t('menu.versus.own'), onclick: () => create(wearKeptFace(randomCharacter())) });
      const copy = el('button', { className: 'dw-mount dw-copy', type: 'button', icon: 'copy', textContent: t('menu.versus.copy'), title: t('menu.versus.copyTitle'), onclick: () => create(entry(corner).inputs) });
      const adjust = el('button', { className: 'dw-mount dw-adjust', type: 'button', icon: 'sliders', textContent: t('menu.versus.edit'), title: t('menu.versus.editTitle'), onclick: () => openAdjust(corner) });
      // An adjusted, pasted or self-made fighter stands in the middle on a card of his own, drawn live from his inputs
      // (his print is not the pre-drawn sheet's, portraits.js), over the roster's man he was made from.
      const mineImage = el('img', { alt: '', draggable: false });
      const mine = el('div', { className: 'dw-card chosen dw-mine', hidden: true }, mineImage);
      mine.dataset.slot = '0';
      const portraits = new Map();
      // Swipe across the stage to turn it.
      let downAt = null;
      stage.addEventListener('pointerdown', (press) => { downAt = press.clientX; });
      // A swipe ends in a click on the card it started on: that click is the swipe's, not a pick.
      let swiped = false;
      stage.addEventListener('pointerup', (lift) => {
        if (downAt === null) return;
        const moved = lift.clientX - downAt;
        downAt = null;
        swiped = Math.abs(moved) > 36;
        if (swiped) turn(corner, moved < 0 ? 1 : -1);
      });
      stage.addEventListener('click', (click) => {
        if (!swiped) return;
        swiped = false;
        click.stopPropagation();
      }, true);
      const section = el('section', { className: `dw-side ${corner}` }, el('span', { className: 'dw-corner', textContent: corner === 'red' ? t('menu.versus.red') : t('menu.versus.blue') }), regions, tabs, prev, stage, next, title);
      sides[corner] = { section, cards: [], title, stage, regions, tabs, portraits, own, copy, adjust, mine, mineImage, pickFaction };
    }
    // The faction's warriors as cards on the stage (each portrait made once, kept).
    function build(corner) {
      const side = sides[corner];
      side.stage.replaceChildren();
      side.cards = roster(corner).map((warrior, index) => {
        const image = side.portraits.get(warrior.key) ?? el('img', { alt: '', draggable: false });
        side.portraits.set(warrior.key, image);
        const card = el('button', { className: 'dw-card', type: 'button', tabIndex: -1, onclick: () => { const offset = index - at[corner]; if (offset) turn(corner, offset); } }, image);
        card.dataset.index = String(index);
        side.stage.append(card);
        return { card, image, warrior };
      });
      side.stage.append(side.mine);
      const region = POLITIES[faction[corner]].region;
      for (const tab of side.regions.children) tab.classList.toggle('on', tab.dataset.region === region);
      side.tabs.replaceChildren(...shownFactions(region).map((key) => {
        const tab = el('button', { type: 'button', className: 'dw-tab', role: 'tab', title: pick(POLITIES[key].blurb) }, factionEmblem(key) ?? uiIcon(POLITIES[key].glyph), el('b', { textContent: tname(POLITIES[key].label) }));
        tab.dataset.faction = key;
        tab.style.setProperty('--faction', POLITIES[key].colour);
        tab.classList.toggle('on', key === faction[corner]);
        tab.onclick = () => side.pickFaction(key);
        return tab;
      }));
      // A row scrolls when its tabs don't fit: bring the chosen one into view (the row only, not the page).
      for (const row of [side.regions, side.tabs]) {
        const chosen = row.querySelector('.dw-tab.on');
        if (chosen && row.scrollWidth > row.clientWidth) row.scrollTo({ left: chosen.offsetLeft - (row.clientWidth - chosen.offsetWidth) / 2, behavior: 'smooth' });
      }
      draw(corner);
    }
    function turn(corner, by) {
      const count = roster(corner).length;
      custom[corner] = null;
      at[corner] = (at[corner] + by + count) % count;
      draw(corner);
    }
    function draw(corner) {
      const side = sides[corner];
      const count = side.cards.length;
      for (const { card, image, warrior } of side.cards) {
        let offset = Number(card.dataset.index) - at[corner];
        if (offset > count / 2) offset -= count;
        if (offset < -count / 2) offset += count;
        // The chosen in the middle; the next two coming in on the right, smaller and turned; one behind on the left.
        card.dataset.slot = String(Math.max(-2, Math.min(3, offset)));
        card.classList.toggle('chosen', offset === 0 && !custom[corner]);
        // Only the one in the middle takes a press; the arrows and a swipe turn to the others.
        card.inert = offset !== 0;
        if (offset >= -1 && offset <= 2 && !image.src) game.portrait(warrior.key, warrior.inputs).then((url) => { image.src = url; });
      }
      const shown = entry(corner);
      side.mine.hidden = !custom[corner];
      if (custom[corner] && side.mine.dataset.key !== shown.key) {
        side.mine.dataset.key = shown.key;
        side.mineImage.removeAttribute('src');
        const key = shown.key;
        game.portrait(key, shown.inputs).then((url) => { if (side.mine.dataset.key === key) side.mineImage.src = url; }).catch(() => {});
      }
      // His strength in stars (roster.js), the rating behind them on hover.
      const stars = starsOf(shown.inputs);
      const starLine = el('span', { className: 'dw-stars', textContent: stars ? '★'.repeat(stars) + '☆'.repeat(5 - stars) : '', title: stars ? t('menu.versus.rating', { rating: ratingOf(shown.inputs) }) : '' });
      // Mounted or on foot: offered to a man who rides, with his horse and its armour.
      const rides = canRide(shown.inputs);
      const kit = rides ? mountOf(shown.inputs) : null;
      // (A robot dog is its own legs: boltedOn, never on foot.)
      const bolted = rides && boltedOn(shown.inputs);
      const mount = el('button', { type: 'button', className: `dw-mount${rides && (mounted[corner] || bolted) ? ' on' : ''}`, disabled: !rides || bolted, icon: bolted ? 'robot' : rides ? 'horse' : 'walker', textContent: bolted ? tname(breedOf(kit.breed).label) : rides ? (mounted[corner] ? `${t('menu.versus.mounted', { breed: tname(breedOf(kit.breed).label) })}${kit.barding === 'bare' ? '' : t('menu.versus.barding', { barding: optionWords(kit.barding) })}` : t('menu.versus.onFoot')) : t('menu.versus.footOnly'), title: bolted ? t('menu.versus.robot') : rides ? t('menu.versus.rideTitle') : t('menu.versus.noRide') });
      mount.onclick = () => {
        mounted[corner] = !mounted[corner];
        draw(corner);
      };
      // His armour: its card (setcard.js) in a pop-up (infopop.js), its words selectable.
      const loreButton = el('button', { type: 'button', className: 'dw-mount', icon: 'armour', textContent: t('menu.versus.armour'), title: t('menu.versus.armourTitle') });
      loreButton.onclick = () => openInfoPop(setCardElement(wornCard(shown.inputs), () => game.portrait(shown.key ?? `lore:${shown.title}`, shown.inputs)), { label: t('menu.versus.armourLabel', { name: tname(shown.title) }) });
      // Under his name: on horseback or not, his armour, and making your own instead, side by side.
      // (A faction's card says its period too, factions.js: the Iron Pagoda the Jin's of 1115-1234, the banners the Later Jin's.)
      const period = !custom[corner] && POLITIES[shown.faction]?.periods.find((each) => each.key === shown.period);
      const periodLine = period ? el('span', { className: 'dw-period' }, ...(period.emblem ? [factionEmblem(shown.faction, { period: period.key })] : []), `${tname(period.label)}${period.years ? ` ${period.years}` : ''}`) : null;
      side.title.replaceChildren(el('b', { textContent: tname(shown.title) }), starLine, el('span', { textContent: custom[corner] && !shown.edited ? nameLine(shown.line) : lineShown(shown.inputs) }), ...(periodLine ? [periodLine] : []), el('div', { className: 'dw-buttons' }, mount, loreButton, side.adjust, side.copy, side.own));
      if (custom[corner]) side.title.prepend(el('em', { textContent: t(shown.edited && !shown.mine ? 'menu.versus.edited' : 'menu.versus.yours') }));
    }
    /** A corner given a fighter adjusted or pasted: kept as his own card (`edited`: his kit as given, not re-dressed for the bout). */
    /**
     * A fighter read from a code or from My fighters ({ inputs, title, faction, mounted }) put on a side; false where he will not
     * stand. A code is whatever was pasted: its numbers checked, and the drawing guarded, so a forged one is refused, not thrown.
     */
    function putFighter(corner, pasted, { mine = false } = {}) {
      const inputs = soundInputs(pasted.inputs);
      const before = { fighter: custom[corner], mounted: mounted[corner] };
      try {
        if (!inputs) throw new Error('forged code');
        mounted[corner] = pasted.mounted;
        setFighter(corner, { inputs, title: pasted.title, faction: polityKey(pasted.faction) ?? polityOfMan(inputs), mine });
        return true;
      } catch {
        custom[corner] = before.fighter;
        mounted[corner] = before.mounted;
        try { draw(corner); } catch { /* the side was drawn from this before: it draws again */ }
        return false;
      }
    }
    /**
     * The character creator from `start`; the one made kept in My fighters, `then(inputs)` run back on this screen, and `note`
     * (My fighters' words) told under what name he was kept. Back from the creator: this screen as it was.
     */
    function makeFighter(start, then, { reopen = false } = {}) {
      const back = () => { show('versus'); redraw = () => versus({ faction, custom, mounted, at }); };
      wizard({ event: 'any', start, finish: () => t('menu.versus.use'), onBack: () => { back(); if (reopen) openMine(); }, onDone: (inputs) => {
        const name = saveFighter({ inputs, title: inputs.name, faction: polityOfMan(inputs), mounted: false });
        game.attract();
        back();
        then(inputs);
        if (reopen) openMine(name ? t('menu.versus.kept', { name }) : t('muster.set.cantSave'));
      } });
    }
    /**
     * My fighters (the bottom bar's button): make a new one, keep either side's fighter as shown, and every one kept in this
     * browser (savedsetups.js savedFighters), each put on the red or the blue side, or forgotten.
     */
    function openMine(said = '') {
      const words = el('p', { className: 'note', ariaLive: 'polite', textContent: said });
      const list = el('div', { className: 'setup-list dw-mine-list' });
      const keep = (corner) => {
        const shown = entry(corner);
        const name = saveFighter({ inputs: shown.inputs, title: shown.title, faction: polityKey(shown.faction) ?? polityOfMan(shown.inputs), mounted: mounted[corner] });
        words.textContent = name ? t('menu.versus.kept', { name }) : t('muster.set.cantSave');
        drawList();
      };
      const drawList = () => {
        const kept = savedFighters();
        list.replaceChildren(...(kept.length ? kept.map(({ name, fighter }) => el('div', { className: 'setup-kept' },
          el('div', { className: 'words' }, el('b', {}, ...[factionEmblem(polityKey(fighter.faction))].filter(Boolean), name), el('span', { textContent: lineShown(fighter.inputs) })),
          ...['red', 'blue'].map((corner) => el('button', { type: 'button', className: `dw-put ${corner}`, textContent: t(`menu.versus.${corner}`), title: t('menu.versus.putOn', { name, side: t(`menu.versus.${corner}`) }), onclick: () => {
            if (putFighter(corner, fighter, { mine: true })) closeSheet();
            else words.textContent = t('menu.versus.badCode');
          } })),
          el('button', { type: 'button', className: 'icon', title: t('muster.set.delete', { name }), ariaLabel: t('muster.set.delete', { name }), onclick: () => { deleteSetup(name); drawList(); } }, uiIcon('trash'))))
          : [el('p', { className: 'note', textContent: t('menu.versus.mineNone') })]));
      };
      drawList();
      sheet.replaceChildren(
        el('header', { className: 'dw-mine-head' }, el('h2', { textContent: t('menu.versus.mine') }), el('button', { type: 'button', className: 'back', textContent: t('common.back'), onclick: closeSheet })),
        el('div', { className: 'dw-mine-tools' },
          el('button', { type: 'button', className: 'primary', icon: 'pencil', textContent: t('menu.versus.make'), onclick: () => { closeSheet(); makeFighter(wearKeptFace(randomCharacter()), () => {}, { reopen: true }); } }),
          el('button', { type: 'button', icon: 'save', textContent: t('menu.versus.keepRed'), onclick: () => keep('red') }),
          el('button', { type: 'button', icon: 'save', textContent: t('menu.versus.keepBlue'), onclick: () => keep('blue') })),
        words, list);
      delete sheet.dataset.corner;
      sheet.hidden = false;
    }
    // (`mine`: one of My fighters, called his own, Yours, not Adjusted.)
    function setFighter(corner, { inputs, title, faction: own, mine = false }) {
      custom[corner] = { key: `edited-${corner}-${portraitPrint(inputs)}`, title, inputs, faction: own, edited: true, mine };
      draw(corner);
    }
    /**
     * The chosen fighter's editor (spec goal 14): the setup screen's unit editor for one man (his food, armour among his
     * faction's kits, man or woman as the same slider with two stops), his cost as it moves, and his code to copy, or a
     * code pasted to put that fighter on this side.
     */
    function openAdjust(corner) {
      const shown = entry(corner);
      const own = polityKey(shown.faction) ?? polityOfMan(shown.inputs);
      const sample = shown.inputs;
      const words = el('p', { className: 'note', ariaLive: 'polite', textContent: t('menu.versus.editNote') });
      const code = el('textarea', { readOnly: true, rows: 2, className: 'setup-code', hidden: true, ariaLabel: t('muster.set.code') });
      const paste = el('textarea', { rows: 2, placeholder: t('muster.set.paste'), ariaLabel: t('muster.set.paste') });
      const codeRow = (_current, draft) => {
        // (The fighter as set here, Apply or not: what the player sees in the editor is what he copies.)
        const copy = () => {
          code.value = draftCode(sample, draft, { title: shown.title, faction: own, mounted: mounted[corner] });
          code.hidden = false;
          code.select();
          const written = globalThis.navigator?.clipboard?.writeText?.(code.value);
          if (written) written.then(() => { words.textContent = t('muster.set.copied'); }, () => { words.textContent = t('muster.set.copyBy'); });
          else words.textContent = t('muster.set.copyBy');
        };
        const load = () => {
          const pasted = fighterFromCode(paste.value);
          if (!pasted) {
            words.textContent = t('menu.versus.badCode');
            return;
          }
          if (!putFighter(corner, pasted)) {
            words.textContent = t('menu.versus.badCode');
            return;
          }
          closeSheet();
        };
        return [el('div', { className: 'row' }, el('div', { className: 'row-head' }, el('span', { textContent: t('muster.set.code') })),
          el('div', { className: 'setup-codes' }, el('button', { type: 'button', icon: 'copy', textContent: t('muster.set.copy'), onclick: copy }), code),
          el('div', { className: 'setup-codes' }, paste, el('button', { type: 'button', textContent: t('muster.set.loadCode'), onclick: load })),
          words)];
      };
      sheet.replaceChildren(...unitEditor({
        sample, single: true, kits: armourChoices(kitKindsOf(own), sample), name: tname(shown.title),
        sub: t('menu.versus.editSub', { arm: t(`muster.arm.${armOf(sample)}`), faction: tname(POLITIES[own]?.label ?? '') }),
        paint: (pic) => game.portrait(shown.key ?? `lore:${shown.title}`, sample).then((url) => { pic.style.backgroundImage = `url("${url}")`; }).catch(() => {}),
        womenNow: sample.sex === 'female' ? 1 : 0,
        extra: codeRow, onCancel: closeSheet,
        onApply: (draft) => {
          closeSheet();
          if (!Object.keys(draft).length) return;
          setFighter(corner, { inputs: editFighter(sample, draft), title: shown.title, faction: own });
        },
      }));
      sheet.dataset.corner = corner;
      sheet.hidden = false;
    }
    const fightButton = el('button', { className: 'primary big dw-fight', type: 'button', textContent: t('menu.versus.fight') });
    fightButton.onclick = () => {
      // A character in armour comes in one of its picked designs; one adjusted or pasted in the kit he was given, and one in
      // a faction's look (factions.js `looks`) in that look.
      const red = boutFighter(entry('red').inputs, { mounted: mounted.red, ownKit: Boolean(entry('red').edited || entry('red').look) });
      const blue = boutFighter(entry('blue').inputs, { mounted: mounted.blue, ownKit: Boolean(entry('blue').edited || entry('blue').look) });
      const armed = [red, blue].some((inputs) => STYLES[inputs.style]?.weapon);
      // Horsemen fight on the open field: room to charge and wheel round.
      const place = red.mounted || blue.mounted ? 'field' : armed ? 'colosseum' : 'ring';
      close();
      const fight = () => game.match({ red: [red], blue: [blue], place, game: 'versus', label: t('menu.home.versus.title'), next: { text: t('menu.versus.rematch'), retry: true, run: fight } });
      fight();
    };
    // Random fight (spec goal 15, randomfight.js): both corners are given the two drawn, by faction and carousel place, so the
    // screen shows who fights, and the bout starts at once as any Deadliest Warrior bout does.
    const randomButton = el('button', { className: 'dw-random', type: 'button', icon: 'die', textContent: t('menu.versus.random'), title: t('menu.versus.randomTitle') });
    randomButton.onclick = () => {
      const picked = randomPair(Math.random, CARDS);
      ['red', 'blue'].forEach((corner, index) => {
        faction[corner] = picked[index].faction;
        at[corner] = Math.max(0, roster(corner).findIndex((warrior) => warrior.key === picked[index].key));
        custom[corner] = null;
        mounted[corner] = false;
        build(corner);
      });
      fightButton.onclick();
    };
    const mineButton = el('button', { className: 'dw-random dw-mine-open', type: 'button', icon: 'figure', textContent: t('menu.versus.mine'), title: t('menu.versus.mineTitle'), onclick: () => openMine() });
    body.append(sides.red.section, el('div', { className: 'dw-middle' }, el('span', { className: 'dw-vs', textContent: t('menu.versus.vs') }), fightButton, randomButton, mineButton), sides.blue.section, sheet);
    build('red');
    build('blue');
    show('versus');
  }

  // ---- The character creator ---------------------------------------------------
  /**
   * One question at a time, with the fighter shown beside it as it changes.
   * `event`: 'boxing' (unarmed, in gloves), 'gladiator' (armed), or 'any'.
   */
  function wizard({ event, start, finish, onDone, onBack }) {
    const inputs = normaliseInputs(structuredClone(start));
    if (event === 'boxing') Object.assign(inputs, { outfit: { kind: 'boxing', design: 0 }, accessories: [] });
    let gearTouched = false;
    // Whether the gear step's finishes and colours are unfolded (kept while he is made).
    let gearMoreOpen = false;
    const styles = event === 'boxing' ? UNARMED : event === 'gladiator' ? ARMED : STYLE_KEYS.filter((key) => !STYLES[key].passive);
    // (Each title a getter: read as the step is drawn, in the language in force.)
    // (Each step about a phone's screen of controls: eating apart from training, the weapons apart from the armour, the
    // hair apart from the face, and the styles one faction at a time.)
    const steps = [
      { key: 'who', get title() { return t('wizard.who'); }, render: stepWho },
      { key: 'body', get title() { return t('wizard.body'); }, render: stepBody },
      { key: 'eating', get title() { return t('wizard.training'); }, render: stepEating },
      { key: 'training', get title() { return t('wizard.trainingStep'); }, render: stepTraining },
      { key: 'style', get title() { return t('wizard.style'); }, render: stepStyle },
      ...(event === 'boxing' ? [] : [
        { key: 'arms', get title() { return t('wizard.weaponsStep'); }, render: stepArms },
        { key: 'gear', get title() { return t('wizard.gear'); }, render: stepGear },
      ]),
      { key: 'look', get title() { return t('wizard.look'); }, render: stepLook },
      { key: 'hair', get title() { return t('wizard.hairStep'); }, render: stepHair },
      { key: 'ready', get title() { return t('wizard.ready'); }, render: stepReady },
    ];
    // (`finish`: the last button's words, or a function giving them in the language in force.)
    const finishLabel = () => (typeof finish === 'function' ? finish() : finish);
    let index = 0;
    const root = document.getElementById('wizard');
    root.className = 'wizard';
    const panel = el('div', { className: 'wizard-panel', role: 'dialog', ariaLabel: t('wizard.label') });
    root.replaceChildren(panel);
    let previewTimer = null;
    const preview = () => {
      clearTimeout(previewTimer);
      previewTimer = setTimeout(() => game.preview(inputs, event), 60);
    };

    function draw() {
      redraw = draw;
      panel.ariaLabel = t('wizard.label');
      const step = steps[index];
      const dots = el('ol', { className: 'steps', ariaLabel: t('wizard.steps') }, ...steps.map((each, at) => {
        const dot = el('li', { className: at === index ? 'now' : at < index ? 'done' : '' }, el('button', { type: 'button', textContent: String(at + 1), title: each.title, onclick: () => { index = at; draw(); } }));
        return dot;
      }));
      const content = el('div', { className: 'step-body' });
      step.render(content);
      const back = el('button', { type: 'button', textContent: index === 0 ? t('wizard.cancel') : t('common.back'), onclick: () => { if (index === 0) { game.attract(); onBack(); } else { index -= 1; draw(); } } });
      const nextLabel = index === steps.length - 1 ? finishLabel() : t('common.next');
      const next = el('button', { type: 'button', className: 'primary', textContent: nextLabel, onclick: () => {
        if (index === steps.length - 1) {
          onDone(normaliseInputs(structuredClone(inputs)));
        } else {
          index += 1;
          draw();
        }
      } });
      panel.replaceChildren(
        el('div', { className: 'wizard-bar' }, el('p', { className: 'step-count', textContent: t('wizard.step', { at: index + 1, of: steps.length }) }), costBar()),
        copyNote,
        el('h1', { textContent: step.title }),
        dots, content,
        el('div', { className: 'wizard-nav' }, back, next),
      );
      next.focus({ preventScroll: true });
      preview();
    }

    // On every step, beside the step's count: what he costs (armycost.js, the silver Battle Mode's setup shows for a man,
    // as he now stands) and Copy (his fighter code, savedsetups.js, as Deadliest Warrior's Copy code gives it). Where the
    // clipboard will not take it, the code is shown selected under the bar for the system's own copy.
    const costWords = el('b', { className: 'wizard-cost', title: t('muster.ppp') });
    const copyNote = el('div', { className: 'wizard-copied', hidden: true, ariaLive: 'polite' });
    const refreshCost = () => {
      try {
        costWords.textContent = t('wizard.cost', { n: Math.round(manCost(normaliseInputs(structuredClone(inputs))).total).toLocaleString() });
      } catch {
        costWords.textContent = '';
      }
    };
    const copyBuild = () => {
      const made = normaliseInputs(structuredClone(inputs));
      const code = fighterCode({ inputs: made, title: made.name, faction: polityOfMan(made), mounted: false });
      const said = el('span', { textContent: t('muster.set.copied') });
      copyNote.replaceChildren(said);
      copyNote.hidden = false;
      const byHand = () => {
        const box = el('textarea', { readOnly: true, rows: 2, className: 'setup-code', value: code, ariaLabel: t('muster.set.code') });
        said.textContent = t('wizard.copyBy');
        copyNote.append(box);
        box.select();
      };
      const written = globalThis.navigator?.clipboard?.writeText?.(code);
      if (written) written.then(() => {}, byHand);
      else byHand();
    };
    const costBar = () => {
      copyNote.hidden = true;
      copyNote.replaceChildren();
      refreshCost();
      return el('span', { className: 'wizard-cost-copy' }, costWords,
        el('button', { type: 'button', className: 'wizard-copy', icon: 'copy', textContent: t('wizard.copy'), title: t('wizard.copyTitle'), onclick: copyBuild }));
    };

    // Controls, each one plain and big.
    const buttons = (options, current, onPick, describe = (option) => optionWords(option)) => el('div', { className: 'chips', role: 'radiogroup' }, ...options.map((option) => {
      const button = el('button', { type: 'button', className: option === current() ? 'chip on' : 'chip', textContent: describe(option), role: 'radio', ariaChecked: String(option === current()) });
      button.onclick = () => { onPick(option); draw(); };
      return button;
    }));
    // (`track`: a CSS background for the slider's track, the Skin's shades.)
    // (`scale`: a slider whose travel is not its value's, { positions, toValue, toPosition }: the Eating slider's.)
    const slider = ({ label, min, max, step, get, set, show: shown, track = null, scale = null }) => {
      const value = el('output', { textContent: shown(get()) });
      const input = scale
        ? el('input', { type: 'range', min: 0, max: scale.positions, step: 1, value: scale.toPosition(get()), ariaLabel: label })
        : el('input', { type: 'range', min, max, step, value: get(), ariaLabel: label });
      if (track) input.style.setProperty('--tone-track', track);
      input.oninput = () => {
        set(scale ? scale.toValue(Number(input.value)) : Number(input.value));
        value.textContent = shown(get());
        refreshStats();
        refreshCost();
        preview();
      };
      return el('label', { className: track ? 'slider tone' : 'slider' }, el('span', { className: 'slider-head' }, el('b', { textContent: label }), value), input);
    };
    let statsBox = null;
    const refreshStats = () => {
      if (!statsBox) return;
      const stats = game.stats(inputs);
      statsBox.replaceChildren(...[
        [t('wizard.weight'), `${stats.weight.toFixed(0)} kg`], [t('wizard.bodyFat'), `${Math.round(stats.bodyFat * 100)}%`],
        [t('wizard.bench'), `${Math.round(stats.bench)} kg`], [t('wizard.sprint'), `${stats.sprint.toFixed(2)} s`],
      ].map(([name, text]) => el('div', { className: 'stat' }, el('span', { textContent: name }), el('b', { textContent: text }))));
      drawTrainingCurve();
    };
    // Strength against training at this diet (game.trainingCurve): training builds muscle until it burns more than is
    // eaten; then the fat goes, and past the fat a fed body keeps the muscle goes too. The part past the peak is shaded.
    let curveBox = null;
    let curveKey = '';
    let curvePoints = [];
    let curveTimer = 0;
    const drawTrainingCurve = () => {
      if (!curveBox || !game.trainingCurve) return;
      const { exercise, ...rest } = inputs;
      const key = JSON.stringify([rest.sex, rest.heightCm, rest.frame, rest.age, rest.calories]);
      if (key !== curveKey) {
        // Twenty-one bodies a curve: once the slider rests, not on every step of a drag.
        clearTimeout(curveTimer);
        curveTimer = setTimeout(() => { curveKey = key; curvePoints = game.trainingCurve(inputs); paintTrainingCurve(); }, curvePoints.length ? 90 : 0);
      }
      paintTrainingCurve();
    };
    const paintTrainingCurve = () => {
      if (!curveBox || !curvePoints.length) return;
      const svgNs = 'http://www.w3.org/2000/svg';
      const node = (tag, attributes = {}, text = '') => {
        const made = document.createElementNS(svgNs, tag);
        for (const [name, value] of Object.entries(attributes)) made.setAttribute(name, value);
        if (text) made.textContent = text;
        return made;
      };
      const width = 320; const height = 150; const left = 34; const right = 34; const top = 14; const bottom = 26;
      const plotW = width - left - right; const plotH = height - top - bottom;
      const topBench = Math.max(20, ...curvePoints.map((point) => point.bench)) * 1.1;
      const topFat = Math.max(0.1, ...curvePoints.map((point) => point.bodyFat)) * 1.1;
      const x = (exercise) => left + exercise * plotW;
      const yBench = (bench) => top + plotH * (1 - Math.max(0, bench) / topBench);
      const yFat = (fat) => top + plotH * (1 - fat / topFat);
      const path = (pick, y) => curvePoints.map((point, at) => `${at ? 'L' : 'M'}${x(point.exercise).toFixed(1)},${y(pick(point)).toFixed(1)}`).join('');
      const peak = curvePoints.reduce((best, point) => (point.bench > best.bench ? point : best), curvePoints[0]);
      const svg = node('svg', { viewBox: `0 0 ${width} ${height}`, class: 'curve-svg', role: 'img', 'aria-label': t('wizard.curve.aria', { hours: Math.round(game.hours(peak.exercise)) }) });
      // Past the peak: more training, less strength.
      if (peak.exercise < 0.999) {
        svg.append(node('rect', { x: x(peak.exercise), y: top, width: x(1) - x(peak.exercise), height: plotH, class: 'curve-past' }));
      }
      svg.append(node('line', { x1: left, y1: top + plotH, x2: x(1), y2: top + plotH, class: 'curve-axis' }));
      for (const hours of [0, 5, 10, 15, 20, 25]) {
        const level = (hours / 25) ** (1 / 1.3);
        svg.append(node('text', { x: x(level), y: height - 10, 'text-anchor': 'middle', class: 'curve-tick' }, String(hours)));
      }
      svg.append(node('text', { x: x(1), y: height - 1, 'text-anchor': 'end', class: 'curve-tick' }, t('wizard.curve.hours')));
      svg.append(node('path', { d: path((point) => point.bodyFat, yFat), class: 'curve-fat' }));
      svg.append(node('path', { d: path((point) => point.bench, yBench), class: 'curve-bench' }));
      svg.append(node('text', { x: 4, y: yBench(curvePoints[0].bench) + 4, class: 'curve-label bench' }, `${Math.round(curvePoints[0].bench)}`));
      svg.append(node('text', { x: width - 4, y: yFat(curvePoints[curvePoints.length - 1].bodyFat) + 4, 'text-anchor': 'end', class: 'curve-label fat' }, `${Math.round(curvePoints[curvePoints.length - 1].bodyFat * 100)}%`));
      svg.append(node('circle', { cx: x(peak.exercise), cy: yBench(peak.bench), r: 3.5, class: 'curve-peak' }));
      svg.append(node('text', { x: Math.min(x(peak.exercise), width - right - 30), y: yBench(peak.bench) - 6, 'text-anchor': 'middle', class: 'curve-label bench' }, `${Math.round(peak.bench)} kg`));
      // Where they are now, read off the curve between its two nearest points.
      const at = Math.max(0, Math.min(1, inputs.exercise));
      const after = curvePoints.findIndex((point) => point.exercise >= at - 1e-9);
      const [a, b] = after <= 0 ? [curvePoints[0], curvePoints[0]] : [curvePoints[after - 1], curvePoints[after]];
      const u = b.exercise === a.exercise ? 0 : (at - a.exercise) / (b.exercise - a.exercise);
      const benchNow = a.bench + (b.bench - a.bench) * u;
      svg.append(node('line', { x1: x(at), y1: top, x2: x(at), y2: top + plotH, class: 'curve-now' }));
      svg.append(node('circle', { cx: x(at), cy: yBench(benchNow), r: 4.5, class: 'curve-dot' }));
      const legend = el('div', { className: 'curve-legend' },
        el('span', { className: 'key bench', textContent: t('wizard.curve.bench') }),
        el('span', { className: 'key fat', textContent: t('wizard.curve.fat') }),
        el('span', { className: 'key past', textContent: t('wizard.curve.past') }));
      const past = inputs.exercise > peak.exercise + 0.02;
      curveBox.replaceChildren(el('b', { className: 'curve-title', textContent: t('wizard.curve.title') }), svg, legend,
        el('p', { className: past ? 'hint curve-warn' : 'hint', textContent: past ? t('wizard.curve.over', { hours: Math.round(game.hours(peak.exercise)) }) : t('wizard.curve.under') }));
    };
    const trainingCurve = () => {
      curveBox = el('div', { className: 'curve', ariaLive: 'polite' });
      curveKey = '';
      curvePoints = [];
      drawTrainingCurve();
      return curveBox;
    };
    const stats = () => {
      curveBox = null;
      statsBox = el('div', { className: 'stats', ariaLive: 'polite' });
      refreshStats();
      return statsBox;
    };
    const swatches = (palette, current, onPick) => el('div', { className: 'swatches', role: 'radiogroup' }, ...Object.entries(palette).map(([name, hex]) => {
      const button = el('button', { type: 'button', className: hex === current() ? 'swatch on' : 'swatch', title: optionWords(name), ariaLabel: optionWords(name) });
      button.style.background = hex;
      button.onclick = () => { onPick(hex); draw(); };
      return button;
    }));

    function stepWho(content) {
      const name = el('input', { type: 'text', value: inputs.name, maxLength: 32, ariaLabel: t('wizard.name') });
      name.oninput = () => { inputs.name = name.value || 'Fighter'; };
      content.append(
        el('label', { className: 'field' }, el('b', { textContent: t('wizard.name') }), name),
        el('div', { className: 'field' }, el('b', { textContent: t('wizard.sex') }), buttons(['male', 'female'], () => inputs.sex, (sex) => {
          inputs.sex = sex;
          if (!HAIR_STYLES[sex].includes(hairStyleKey(inputs.look.hairStyle))) inputs.look.hairStyle = HAIR_STYLES[sex][0];
          if (sex === 'female') inputs.look.facialHair = 'none';
          // An origin chosen with no composite of this sex: the nearest that has one, the skin kept within its range.
          settleOrigin(inputs.look, photoFaceRegions(sex));
        }, (sex) => (sex === 'male' ? t('wizard.man') : t('wizard.woman')))),
        slider({ label: t('wizard.age'), min: 18, max: 100, step: 1, get: () => inputs.age, set: (value) => { inputs.age = value; }, show: (value) => t('wizard.years', { n: value }) }),
        // The unit roster as a picker (unitrosterview.js): a unit's build copied into him, as Deadliest Warrior's Copy starts
        // the creator from a man (only those who fight in this kind of fight's styles).
        el('button', { className: 'browse-armour', type: 'button', textContent: t('roster.units.browse'), onclick: () => openUnitRoster({
          portrait: game.portrait, only: (entry) => styles.includes(entry.style),
          onPick: (entry) => {
            for (const key of Object.keys(inputs)) delete inputs[key];
            Object.assign(inputs, normaliseInputs(structuredClone(entry.inputs)));
            if (event === 'boxing') Object.assign(inputs, { outfit: { kind: 'boxing', design: 0 }, accessories: [] });
            gearTouched = true;
            draw();
          },
        }) }),
      );
    }
    function stepBody(content) {
      content.append(
        slider({ label: t('wizard.height'), min: 150, max: 210, step: 1, get: () => inputs.heightCm, set: (value) => { inputs.heightCm = value; }, show: (value) => `${value} cm` }),
        el('div', { className: 'field' }, el('b', { textContent: t('wizard.frame') }), buttons(['small', 'medium', 'large'], () => inputs.frame, (frame) => { inputs.frame = frame; refreshStats(); }, (frame) => ({ small: t('wizard.frame.small'), medium: t('wizard.frame.medium'), large: t('wizard.frame.large') })[frame])),
        stats(),
      );
    }
    // The Eating slider's travel, geometric between its ends (the user's call, 2026-11-24: finer on the left): each step
    // of travel the same share more food, so the everyday 1,500–3,500 kcal take half the bar, not a third.
    function eatingScale(low, high) {
      const from = Math.floor(low / 10) * 10;
      const to = Math.ceil(high / 10) * 10;
      const positions = 400;
      const ratio = Math.log(to / from);
      return {
        positions,
        toValue: (position) => Math.round((from * Math.exp((ratio * position) / positions)) / 10) * 10,
        toPosition: (kcal) => Math.round((positions * Math.log(Math.max(from, Math.min(to, kcal)) / from)) / ratio),
      };
    }
    // What they eat (and what it makes of them); then how hard they train, against the strength it buys at that diet.
    function stepEating(content) {
      const [low, high] = game.calorieRange(inputs);
      content.append(
        el('p', { className: 'hint', textContent: t('wizard.fatHint') }),
        slider({ label: t('wizard.eating'), get: () => inputs.calories, set: (value) => { inputs.calories = value; }, scale: eatingScale(low, high), show: (value) => t('wizard.kcal', { n: Math.round(value).toLocaleString(getLang() === 'zh' ? 'zh-CN' : 'en') }) }),
        stats(),
      );
    }
    function stepTraining(content) {
      content.append(
        slider({ label: t('wizard.training.label'), min: 0, max: 1, step: 0.01, get: () => inputs.exercise, set: (value) => { inputs.exercise = value; }, show: (value) => t('wizard.hours', { n: Math.round(game.hours(value)) }) }),
        trainingCurve(),
      );
    }
    // The styles one faction at a time (a list of the factions above them), the faction of the style worn first.
    let styleFaction = null;
    function stepStyle(content) {
      const groups = FACTION_KEYS.map((faction) => [faction, styles.filter((key) => STYLE_FACTION(key) === faction)]).filter(([, keys]) => keys.length);
      if (!groups.some(([faction]) => faction === styleFaction)) styleFaction = (groups.find(([faction]) => faction === STYLE_FACTION(inputs.style)) ?? groups[0])[0];
      const select = el('select', { ariaLabel: t('builder.faction') }, ...groups.map(([faction, keys]) => el('option', { value: faction, textContent: `${tname(FACTIONS[faction].label)} (${keys.length})` })));
      select.value = styleFaction;
      select.onchange = () => { styleFaction = select.value; draw(); };
      // (A people that is a faction shows its emblem by the list: emblems.js.)
      const keys = groups.find(([key]) => key === styleFaction)[1];
      content.append(el('label', { className: 'field' }, el('b', { className: 'style-faction' }, ...(POLITIES[styleFaction] ? [factionEmblem(styleFaction)] : []), t('builder.faction')), select),
        el('div', { className: 'cards compact' }, ...keys.map(styleCard)));
    }
    function styleCard(key) {
      {
        const style = STYLES[key];
        // Its name only; what it is, in its pop-up (the info button, a long press or a right-click).
        const card = el('button', { type: 'button', className: inputs.style === key ? 'card-choice on' : 'card-choice' }, el('b', { textContent: tname(style.label) }));
        card.onclick = () => {
          inputs.style = key;
          // Dressed for it, unless they have already chosen what to wear.
          const character = Object.values(PRESETS).find((preset) => preset.style === key);
          if (!gearTouched && event !== 'boxing' && character?.outfit) {
            inputs.outfit = { ...character.outfit, colors: randomColors(character.outfit.kind) };
            inputs.accessories = [...(character.accessories ?? [])];
          }
          draw();
        };
        return withInfo(card, () => el('div', { className: 'style-info' }, el('b', { textContent: tname(style.label) }), el('p', { textContent: pick(STYLE_NOTES[key]) })), t('wizard.styleInfo', { name: tname(style.label) }));
      }
    }
    // His second weapon (at his belt) and his third (at his saddle, for a kit that rides), each from what his kit carried
    // (loadout.js); nothing at all is a choice too.
    function armsFields() {
      const weaponWord = (kind) => (kind === 'none' ? t('wizard.nothing') : tname(WEAPONS[kind].label));
      const fields = [];
      // His main weapon from what his kit's men fought with (loadout.js KIT_FIRST): the style changes, the kit stays.
      const first = event === 'boxing' ? [] : firstOptions(inputs).filter((key) => styles.includes(key));
      // The weapon roster as a picker (weaponrosterview.js): a weapon tapped there is taken up as if its choice were tapped here.
      const browse = (only, chosen, onPick) => el('button', { className: 'browse-armour', type: 'button', textContent: t('roster.weapons.browse'),
        onclick: () => openWeaponRoster({ only, chosen, onPick: (entry) => { onPick(entry.key); draw(); } }) });
      // His main weapon: the kit's choices where it has them, else every style of this kind of fight; a weapon picked is
      // fought with in the first of them that holds it.
      const firstPool = first.length > 1 ? first : styles;
      const firstStyle = (weapon) => (STYLES[inputs.style]?.weapon === weapon && firstPool.includes(inputs.style) ? inputs.style : firstPool.find((key) => STYLES[key].weapon === weapon));
      const firstWeapons = [...new Set(firstPool.map((key) => STYLES[key].weapon).filter(Boolean))];
      if (first.length > 1) {
        fields.push(el('div', { className: 'field' }, el('b', { textContent: t('wizard.first') }), buttons(first, () => inputs.style, (key) => {
          inputs.style = key;
        }, (key) => tname(STYLES[key].label))));
      }
      if (event !== 'boxing' && firstWeapons.length > 1) {
        fields.push(el('div', { className: 'field browse-weapons' }, ...(first.length > 1 ? [] : [el('b', { textContent: t('wizard.first') })]),
          browse(firstWeapons, STYLES[inputs.style]?.weapon ?? null, (weapon) => { inputs.style = firstStyle(weapon); })));
      }
      const second = secondOptions(inputs);
      const pickSecond = (kind) => {
        gearTouched = true;
        inputs.arms = { ...inputs.arms, second: kind };
        delete inputs.sidearm;
      };
      if (second.length) {
        fields.push(el('div', { className: 'field' }, el('b', { textContent: t('wizard.second') }), buttons(['none', ...second], () => resolveArms(inputs).second ?? 'none', pickSecond, weaponWord),
          ...(second.length > 1 ? [browse(second, resolveArms(inputs).second ?? null, pickSecond)] : [])));
      }
      const riding = { ...inputs, mounted: true };
      const third = canRide(inputs) ? thirdOptions(riding) : [];
      if (third.length) {
        fields.push(el('div', { className: 'field' }, el('b', { textContent: t('wizard.third') }), buttons(['none', ...third], () => resolveArms(riding).third ?? 'none', (kind) => {
          gearTouched = true;
          inputs.arms = { ...inputs.arms, third: kind };
        }, weaponWord)));
      }
      return fields;
    }
    // The weapons (armsFields), a step of their own before the armour.
    function stepArms(content) {
      const fields = armsFields();
      content.append(...(fields.length ? fields : [el('p', { className: 'hint', textContent: t('wizard.weaponsNone') })]));
    }
    // Outfit sets (outfitsets.js) under their factions, each a small tile (its picture and name), its description and stats in
    // a pop-up; the one worn above them (a tap: its card), with its finishes (colours, crests: the same stats).
    function stepGear(content) {
      const outfit = inputs.outfit ?? { kind: 'boxing', design: 0 };
      const worn = outfitOf(inputs);
      const set = outfitSets(worn.kind).find((each) => each.key === worn.set);
      const designs = set.designs.map((at) => [OUTFITS[worn.kind].designs[at], at]).filter(([design]) => !design.levelOnly);
      const pickSet = (kind, key) => {
        gearTouched = true;
        const changed = kind !== outfit.kind;
        // (The helmet slot kept: a helm chosen stays on over whatever set is worn.)
        inputs.outfit = { kind, design: firstDesignOf(kind, key), colors: changed ? randomColors(kind) : outfit.colors, ...(outfit.helm ? { helm: outfit.helm } : {}), ...(outfit.bareHead ? { bareHead: true } : {}), ...(outfit.arms ? { arms: outfit.arms } : {}), ...(outfit.bareArms ? { bareArms: true } : {}) };
        if (changed) inputs.accessories = headgearOptions(kind).includes(inputs.accessories?.[0]) ? inputs.accessories : [];
        draw();
      };
      const full = (card, kind, key) => () => setCardElement(card, () => game.setPortrait?.(kind, key));
      const wornTile = setCardElement(wornCard(inputs), () => game.setPortrait?.(worn.kind, worn.set), { tile: true, tag: 'button' });
      const wornPick = withInfo(wornTile, full(wornCard(inputs), worn.kind, worn.set), t('wizard.wornInfo'));
      wornPick.classList.add('worn');
      wornTile.onclick = wornPick.openInfo;
      // The finishes, the clothes' colours and the headgear: folded away under one line, so the step is the set, its slots and the roster.
      const more = [
        ...(designs.length < 2 ? [] : [el('div', { className: 'field' }, el('b', { textContent: t('wizard.finish') }), buttons(designs.map(([, at]) => String(at)), () => String(outfit.design ?? 0), (at) => { gearTouched = true; inputs.outfit = { ...outfit, design: Number(at) }; }, (at) => tname(OUTFITS[outfit.kind].designs[at].label)))]),
        // The metal's steel and its decoration, where the kit offers them (outfits.js finishOptions).
        ...Object.entries(finishOptions(worn.kind)).filter(([, choices]) => choices).map(([field, choices]) => el('div', { className: 'field' }, el('b', { textContent: field === 'steel' ? t('wizard.steel') : t('wizard.decoration') }),
          buttons(choices.map(([value]) => value), () => inputs.outfit?.[field] ?? choices[0][0], (value) => { gearTouched = true; inputs.outfit = withFinish(inputs.outfit, field, value); }, (value) => tname(choices.find(([key]) => key === value)[1])))),
        ...(['top', 'bottom'].some((part) => worn.look[part]) ? [
          el('div', { className: 'field' }, el('b', { textContent: t('wizard.top') }), clothPicker('top')),
          el('div', { className: 'field' }, el('b', { textContent: t('wizard.legs') }), clothPicker('bottom')),
        ] : []),
        el('div', { className: 'field' }, el('b', { textContent: t('wizard.head') }), buttons(headgearOptions(outfit.kind), () => inputs.accessories?.[0] ?? 'none', (item) => { gearTouched = true; inputs.accessories = item === 'none' ? [] : [item]; }, (item) => (item === 'none' ? t('wizard.nothing') : tname(HEADGEAR[item].label)))),
      ];
      const folded = el('details', { className: 'gear-more', open: gearMoreOpen }, el('summary', { textContent: t('wizard.gearMore') }), ...more);
      folded.addEventListener('toggle', () => { gearMoreOpen = folded.open; });
      content.append(
        wornPick,
        el('div', { className: 'field' }, el('b', { textContent: t('wizard.helmet') }), helmPicker()),
        ...(armSlotOpen(worn.kind, worn.design) ? [el('div', { className: 'field' }, el('b', { textContent: t('wizard.arms') }), armPicker())] : []),
        // The sets themselves are picked on the armour roster (armourrosterview.js), its filters by tier and people.
        el('button', { className: 'browse-armour', type: 'button', textContent: t('roster.armour.browse'), onclick: () => openArmourRoster({ portrait: game.setPortrait, chosen: `${worn.kind}/${worn.set}`, onPick: (entry) => pickSet(entry.kind, entry.key) }) }),
        folded,
        // How armour's protection is worked out (assets/armour.html, made by tools/armour-page.mjs), in the language in force.
        el('a', { className: 'armour-how', href: `assets/armour.html#${getLang() === 'zh' ? 'zh' : 'en'}`, target: '_blank', rel: 'noopener', textContent: t('wizard.armourHow') }),
      );
    }
    // The helmet slot: the set's own helm, none, or another kit's (outfits.js helmChoicesByTier), by tier, lightest first.
    function helmPicker() {
      const select = el('select', { ariaLabel: t('wizard.helmet') }, el('option', { value: 'own', textContent: t('wizard.helmet.own') }), el('option', { value: 'none', textContent: t('wizard.helmet.none') }),
        ...helmChoicesByTier().map(([tier, group]) => el('optgroup', { label: t(`builder.tier.${tier}`) },
          ...group.map((helm) => el('option', { value: helm.key, textContent: `${tname(helm.name)} (${helm.kg.toFixed(1)} kg)` })))));
      select.value = helmSlotOf(inputs);
      select.onchange = () => { gearTouched = true; setHelmSlot(inputs, select.value); draw(); };
      return select;
    }
    // The arm slot: the set's own arm guard, none, or another kit's (outfits.js armChoices), by tier, lightest first.
    function armPicker() {
      const select = el('select', { ariaLabel: t('wizard.arms') }, el('option', { value: 'own', textContent: t('wizard.arms.own') }), el('option', { value: 'none', textContent: t('wizard.arms.none') }),
        ...armChoicesByTier().map(([tier, group]) => el('optgroup', { label: t(`builder.tier.${tier}`) },
          ...group.map((arms) => el('option', { value: arms.key, textContent: `${tname(arms.name)} (${arms.kg.toFixed(1)} kg)` })))));
      select.value = armSlotOf(inputs);
      select.onchange = () => { gearTouched = true; setArmSlot(inputs, select.value); draw(); };
      return select;
    }
    // The colour of the clothes under the kit (`outfit.colors`): its own, or one picked from the cloth colours.
    function clothPicker(part) {
      const own = '#000001';
      const palette = { "kit's own": own, ...CLOTH_COLORS };
      const picker = swatches(palette, () => inputs.outfit?.colors?.[part] ?? own, (hex) => {
        gearTouched = true;
        const colors = { ...inputs.outfit?.colors };
        if (hex === own) delete colors[part];
        else colors[part] = hex;
        // (Picked by hand: an army's colours never paint over it, armythemes.js.)
        inputs.outfit = { ...inputs.outfit, colors, handColors: true };
      });
      picker.firstChild.classList.add('own');
      return picker;
    }
    // Where they are from (faceregions.js REGION_ORIGINS): the photo faces of their sex, by continent, whatever they wear or
    // fight with. Untouched it shows their kit's own (originOf) and writes nothing, so they are cast as that kit's men are;
    // chosen, it is `look.faceRegion`, and the skin goes back to the origin's own tone. The Skin slider then moves the shade
    // smoothly within the origin's range only (toneSpan); moving it settles the origin shown, since the shade is reckoned from it.
    // (Drawn faces, #faces=off, have no origin: the slider runs the whole ladder, as the swatches did.)
    const originNow = () => {
      const regions = photoFaceRegions(inputs.sex);
      return regions ? originOf(inputs, regions, outfitOf(inputs).faceRegion) : null;
    };
    function originPicker(origin) {
      const regions = photoFaceRegions(inputs.sex);
      const select = el('select', { ariaLabel: t('wizard.origin') }, ...REGION_ORIGINS.map((group) => {
        const offered = Object.keys(group.regions).filter((region) => regions.includes(region));
        return offered.length ? el('optgroup', { label: tname(group.label) }, ...offered.map((region) => el('option', { value: region, textContent: tname(group.regions[region]), selected: region === origin }))) : null;
      }));
      select.value = origin;
      select.onchange = () => {
        inputs.look.faceRegion = select.value;
        setShade(inputs.look, toneShade(regionTone(select.value)));
        draw();
      };
      return select;
    }
    function skinSlider(origin) {
      const look = inputs.look;
      const [low, high] = toneSpan(origin);
      // The shade seen: his own once the origin is his, else (cast from his kit) the composite's, which is the origin's tone.
      const shade = () => (!origin || look.faceRegion ? skinShadeOf(origin, look) : toneShade(regionTone(origin)));
      return slider({ label: t('wizard.skin'), min: low, max: high, step: 0.05, get: shade, track: shadeGradient(low, high), show: (value) => optionWords(shadeTone(value)), set: (value) => {
        setShade(look, value);
        if (origin) look.faceRegion ??= origin;
      } });
    }
    function stepLook(content) {
      const look = inputs.look;
      const origin = originNow();
      // His face shaped bone by bone (faceui/): the customizer, back here with the face on him as `look.faceCustom`.
      const shapeFace = () => faceScreen({
        face: look.faceCustom ?? readFaceStore()?.face ?? null, sex: inputs.sex, hair: look.hairStyle ?? null,
        onBack: () => { show('wizard'); draw(); },
        // (The hair chosen there is his own: not dealt by his people's custom, haircustoms.js.)
        onUse: (face, hair) => { look.faceCustom = face; if (hair) Object.assign(look, { hairStyle: hair, hairDealt: false }); show('wizard'); draw(); },
      });
      content.append(...[
        el('div', { className: 'field face-field' }, el('b', { textContent: t('face.title') }), el('div', { className: 'chips' },
          el('button', { type: 'button', className: look.faceCustom ? 'chip on' : 'chip', icon: 'palette', textContent: look.faceCustom ? t('face.customOn') : t('face.custom'), onclick: shapeFace }),
          look.faceCustom ? el('button', { type: 'button', className: 'chip', textContent: t('face.customOff'), onclick: () => { delete look.faceCustom; draw(); } }) : null)),
        origin ? el('div', { className: 'field' }, el('b', { textContent: t('wizard.origin') }), originPicker(origin)) : null,
        skinSlider(origin),
        el('div', { className: 'field' }, el('b', { textContent: t('wizard.eyes') }), buttons(['brown', 'hazel', 'blue', 'green', 'grey', 'amber'], () => look.eyeColor, (eye) => { look.eyeColor = eye; })),
      ].filter(Boolean));
    }
    // The hair styles in one native list (as the origin's), so the step fits a phone; each pick shown on him at once.
    function hairPicker() {
      const look = inputs.look;
      const select = el('select', { ariaLabel: t('wizard.hair') }, ...(HAIR_STYLES[inputs.sex] ?? HAIR_STYLES.male).map((style) => el('option', { value: style, textContent: t(`builder.hair.${style}`) })));
      select.value = hairStyleKey(look.hairStyle);
      select.onchange = () => { Object.assign(look, { hairStyle: select.value, hairDealt: false }); draw(); };
      return select;
    }
    function stepHair(content) {
      const look = inputs.look;
      content.append(...[
        el('label', { className: 'field' }, el('b', { textContent: t('wizard.hair') }), hairPicker()),
        el('div', { className: 'field' }, el('b', { textContent: t('wizard.hairColour') }), swatches(HAIR, () => look.hairColor, (hex) => { look.hairColor = hex; })),
        inputs.sex === 'male' ? el('div', { className: 'field' }, el('b', { textContent: t('wizard.facialHair') }), buttons(['none', 'stubble', 'mustache', 'beard'], () => look.facialHair, (hair) => { look.facialHair = hair; })) : null,
      ].filter(Boolean));
    }
    function stepReady(content) {
      const style = STYLES[inputs.style];
      const stat = game.stats(inputs);
      content.append(el('dl', { className: 'summary' }, ...[
        [t('wizard.name'), inputs.name], [t('wizard.style.label'), nameLine(styleName(style))],
        [t('wizard.body.label'), t('wizard.bodyLine', { sex: inputs.sex === 'male' ? t('wizard.man') : t('wizard.woman'), age: inputs.age, height: inputs.heightCm, weight: stat.weight.toFixed(0), fat: Math.round(stat.bodyFat * 100) })],
        ...(originNow() ? [[t('wizard.origin'), tname(regionName(originNow()))]] : []),
        [t('wizard.wearing'), `${tname(OUTFITS[inputs.outfit?.kind ?? 'boxing'].label)}${inputs.accessories?.[0] ? `${getLang() === 'zh' ? '，' : ', '}${getLang() === 'zh' ? tname(HEADGEAR[inputs.accessories[0]].label) : HEADGEAR[inputs.accessories[0]].label.toLowerCase()}` : ''}`],
      ].flatMap(([name, text]) => [el('dt', { textContent: name }), el('dd', { textContent: text })])));
    }

    show('wizard');
    draw();
  }

  // Back to the menu from a fight.
  game.onMenu(home);
  return { lastGate, home, levels, stories, versus, customBattle, faces: faceScreen, close };
}
