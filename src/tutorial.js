// The tutorial: the training yard, one control at a time. A card says what
// to do, in the words of the hand in use (a finger, or a mouse and keys);
// the step is done when the player has done it, and the next comes. The
// steps and their progress are plain data and functions (tested in Node);
// installTutorial draws the card. main.js stages the yard: the player with
// a katana, a training partner in plate who stands still and, at the guard
// step, swings a staff at him; the sword knocked from his hands for the
// special button.

import { getLang, onLangChange, t } from './i18n.js';
import { uiIconHtml } from './uiicons.js';

// What the card must not cover: the order bar and the arm row of a commanded battle, the fight's own buttons, the clock.
const TUTORIAL_KEEP_CLEAR = '.fu-orders, .fu-arms, .fight-button, .fu-buttons .fu-btn, footer.controls, #clock';

export const TUTORIAL = {
  clearGap: 8, // px between the card and the buttons it drops under (keepClear)
  // s a step's card shows as a box before the box fades and only its words stay over the fight (a mistake's and the
  // finish's cards keep theirs: they wait on a button).
  fadeAfter: 4,
  // rad of view turned to finish looking about.
  lookFor: 1.6,
  // m walked, and within how far of the partner (m), to finish moving.
  walkFor: 1,
  nearFrom: 2.6,
  // Different attacks made to finish striking.
  strikes: 3,
  // s with the guard held (if no blow has been met on it).
  guardFor: 4,
  // s a done step's card shows its tick before the next.
  doneSeconds: 0.9,
  // s the closing card stays before the menu.
  finishSeconds: 7,
  // s between the partner's swings at the guard step.
  swingEvery: 2.2,
  // m run (the run held, on his feet) to finish the jump and run.
  runFor: 3,
  // Arrows loosed, if none has gone into Edric, to finish shooting: the step is to hit him, but a player who cannot is not
  // stuck there (no dead end); six, not three, so three wild shots do not pass for it.
  arrows: 6,
  // Blows landed bare-handed (or a hold taken) to finish the brawl.
  brawlHits: 2,
  // The step the yard starts again from when the player dies (or the knight dies other than by the execution): the knight's first.
  restartFrom: 'deflect',
  // s of world time an execution's blow and his going out may lie apart and still be one thing (the blow is counted a sim step
  // or two after it has gone in: finisher.js), and the time the yard waits on a death before calling it something else.
  executionGrace: 0.25,
  // Where a visitor's having been through the yard (finished, skipped or left) is kept.
  storageKey: 'anatomical-warfare.tutorialDone',
};

// ---- Been through it --------------------------------------------------------------
// A first visit opens in the yard; once finished, skipped or left, the home
// screen. localStorage may be missing or refuse (a private window, blocked
// storage): then it is remembered for this page load only.

const tutorialMemory = { done: false };

/** Whether this visitor has been through the yard (`storage`: localStorage, or a stand-in). */
export function tutorialDone(storage = globalThis.localStorage) {
  try {
    return tutorialMemory.done || storage?.getItem(TUTORIAL.storageKey) === '1';
  } catch {
    return tutorialMemory.done;
  }
}

/** Remember that he has been through it. */
export function markTutorialDone(storage = globalThis.localStorage) {
  tutorialMemory.done = true;
  try {
    storage?.setItem(TUTORIAL.storageKey, '1');
  } catch {
    // Remembered for this page only.
  }
}

/** Open the page in the yard? Only the first time, and not for an automated browser (tests). */
export function tutorialWanted(storage = globalThis.localStorage, agent = globalThis.navigator) {
  return !tutorialDone(storage) && !agent?.webdriver;
}

/** Test hook: forget this page's memory of it (the storage is the caller's). */
export function forgetTutorial() {
  tutorialMemory.done = false;
}

/**
 * The steps, in order: a title, what to do by touch and by mouse and keys,
 * and when it is done (from the step's progress: see createTutorialRun).
 * `stage` names what the yard does as the step begins (main.js).
 */
export const TUTORIAL_STEPS = [
  {
    key: 'look', title: 'Look around',
    touch: 'Drag <b>anywhere</b> off the stick and the buttons to turn the view. Pinch with two fingers to zoom.',
    mouse: 'Drag with the <b>right mouse button</b> (or the left, anywhere off the stick) to turn the view. The wheel zooms.',
    done: (progress) => progress.look >= TUTORIAL.lookFor,
  },
  {
    key: 'move', title: 'Move',
    touch: 'Drag the <b>stick</b> at the bottom left. Push it to the edge to run while you hold it there (weapon down, no guard). Walk up to Edric.',
    mouse: '<b>W A S D</b> or the <b>arrow keys</b> walk the way the camera looks; <b>Shift</b> runs while held (weapon down, no guard). Walk up to Edric.',
    done: (progress) => progress.walked >= TUTORIAL.walkFor && progress.near,
  },
  {
    key: 'lock', title: 'Lock on',
    touch: 'Tap <b>Lock</b> (the target sight, left of Crawl). You face Edric as you move, and the camera keeps you both in view.',
    mouse: 'Press <b>Tab</b> to lock on. You face Edric as you move, and the camera keeps you both in view.',
    done: (progress) => progress.locked,
  },
  {
    key: 'strike', title: 'Strike',
    touch: '<b>Tap Edric where to cut</b>: head, body or legs, left or right (with the Buttons controls, a coloured button). Each colour is a kind of blow. Make <b>three different</b> cuts.',
    mouse: '<b>Click Edric where to cut</b>: head, body or legs, left or right (with the Buttons controls, a coloured button or keys 1–6). Make <b>three different</b> cuts.',
    done: (progress) => progress.kinds.size >= TUTORIAL.strikes,
    stage: 'teachPad',
  },
  {
    key: 'combo', title: 'Combination',
    touch: '<b>Tap the same place twice, quickly</b>: the cut, then the next one after it, a combination.',
    mouse: '<b>Click the same place twice, quickly</b>: the cut, then the next one after it, a combination.',
    done: (progress) => progress.combos >= 1,
  },
  {
    key: 'shove', title: 'Shove',
    touch: '<b>Press and hold</b> anywhere to shove him back. On a man who is down, it holds him down.',
    mouse: '<b>Press and hold</b> the mouse button to shove him back. On a man who is down, it holds him down.',
    done: (progress) => progress.holds >= 1,
  },
  {
    key: 'guard', title: 'Guard',
    touch: 'Edric swings at you now. <b>Hold Guard {icon:shield}</b> to block with your sword. A quick tap of it dodges instead.',
    mouse: 'Edric swings at you now. <b>Hold T</b> to block with your sword. A quick tap of it dodges instead.',
    done: (progress) => progress.blocked >= 1 || progress.guarded >= TUTORIAL.guardFor,
    stage: 'swing',
  },
  {
    // (Step out, not the Guard tap: with a sword in hand a tap of Guard is the deflect, physics/deflect.js.)
    key: 'evade', title: 'Evade',
    touch: 'Edric swings again. Tap <b>Step out</b> (right edge) as the blow comes: your whole body goes out of its way. Then <b>run at him</b> (the stick to its edge) and tap Step out: going forward that fast, you <b>dive into a roll</b>.',
    mouse: 'Edric swings again. Press <b>E</b> (Step out) as the blow comes: your whole body goes out of its way. Then <b>run at him</b> (Shift and W) and press E: going forward that fast, you <b>dive into a roll</b>.',
    done: (progress) => progress.evaded >= 1 && progress.rolled >= 1,
    stage: 'swing',
  },
  {
    key: 'pickUp', title: 'The special button',
    touch: 'Your sword is knocked from your hands. The <b>special button</b> (top of the right edge) changes with the moment: now it says <b>Pick up {icon:hand}</b>. Tap it.',
    mouse: 'Your sword is knocked from your hands. The <b>special action</b> changes with the moment: now it is <b>Pick up {icon:hand}</b>. Press <b>F</b>.',
    done: (progress) => progress.armed,
    stage: 'disarm',
  },
  {
    key: 'unlock', title: 'Let go',
    touch: 'Tap the lit <b>Lock</b> again to let go of Edric. The camera follows behind you again.',
    mouse: 'Press <b>Tab</b> again to let go of Edric. The camera follows behind you again.',
    done: (progress) => !progress.locked,
  },
  {
    key: 'jumpRun', title: 'Jump and run',
    touch: 'Push the <b>stick</b> to its edge and hold it there to <b>run</b> a few strides, and tap <b>Jump</b> (right edge, over Guard). How high you go is your body: legs, weight, armour, how tired.',
    mouse: 'Hold <b>Shift</b> as you walk to <b>run</b> a few strides, and press <b>Space</b> to jump. How high you go is your body: legs, weight, armour, how tired.',
    done: (progress) => progress.ran >= TUTORIAL.runFor && progress.landed >= 1,
  },
  {
    key: 'bow', title: 'The bow',
    touch: 'A <b>bow</b> lies on the sand, lit in gold. Walk to it: the special button says <b>Pick up {icon:hand}</b>. Tap it (your sword is left on the sand).',
    mouse: 'A <b>bow</b> lies on the sand, lit in gold. Walk to it: the special action is <b>Pick up {icon:hand}</b>. Press <b>F</b> (your sword is left on the sand).',
    done: (progress) => progress.bow,
    stage: 'bow',
  },
  {
    key: 'shoot', title: 'Shoot',
    touch: 'Face Edric (Lock helps) and tap the special button, now <b>Fire {icon:target}</b>: you draw and loose. Put an arrow into him, or loose six.',
    mouse: 'Face Edric (Tab helps) and press <b>F</b>, now <b>Fire {icon:target}</b>: you draw and loose. Put an arrow into him, or loose six.',
    done: (progress) => progress.arrowHits >= 1 || progress.loosed >= TUTORIAL.arrows,
  },
  {
    key: 'sidearm', title: 'The sidearm',
    touch: 'Up close a bow is no use. Tap <b>Sidearm {icon:blade}</b> (by the special button): the bow goes over your back and the short sword comes out. Tap it again later to take the bow up.',
    mouse: 'Up close a bow is no use. Press <b>.</b> (Sidearm): the bow goes over your back and the short sword comes out. Press it again later to take the bow up.',
    done: (progress) => progress.sidearm,
  },
  {
    key: 'brawl', title: 'Brawl',
    touch: 'Edric lets his staff fall and comes at you with his fists. Up close, the special button says <b>Wrestle {icon:hold}</b>: tap it to let your blade fall too, then <b>land two blows</b> on him, or take hold of him.',
    mouse: 'Edric lets his staff fall and comes at you with his fists. Up close, the special action is <b>Wrestle {icon:hold}</b>: press <b>F</b> to let your blade fall too, then <b>land two blows</b> on him, or take hold of him.',
    done: (progress) => progress.unarmed && progress.hits >= TUTORIAL.brawlHits,
    stage: 'brawl',
  },
  {
    key: 'armour', title: 'Armour',
    touch: 'A samurai\'s <b>armour</b> stands on its frame in the yard, lit in gold: a tōsei gusoku, helmet and all. Walk to it and tap the special button, <b>Put on {icon:armour}</b>. Your swords come with it.',
    mouse: 'A samurai\'s <b>armour</b> stands on its frame in the yard, lit in gold: a tōsei gusoku, helmet and all. Walk to it and press <b>F</b>, <b>Put on {icon:armour}</b>. Your swords come with it.',
    done: (progress) => progress.armoured,
    stage: 'armour',
  },
  // The knight: no lesson staged for him, he fights as any man does (the AI), and can kill the player; a death starts the
  // yard again here (TUTORIAL.restartFrom). He dies only of what the player does to him.
  {
    key: 'deflect', title: 'Deflect',
    touch: 'A knight comes at you with a sword, for real. As his blow comes, <b>tap Deflect {icon:shield}</b> (the Guard button, with a blade in hand): your blade meets it in the guard\'s first moment and turns it aside. <b>Deflect one blow.</b>',
    mouse: 'A knight comes at you with a sword, for real. As his blow comes, <b>tap T</b>: your blade meets it in the guard\'s first moment and turns it aside. <b>Deflect one blow.</b>',
    done: (progress) => progress.deflected >= 1,
    stage: 'knight',
  },
  {
    key: 'bigDeflect', title: 'The big deflect',
    touch: 'Now wait for it: tap Deflect <b>at the very last moment</b>, just as his blow is about to land. Timed that late, the deflect throws him wide open: his guard gone, a red point on his helm.',
    mouse: 'Now wait for it: tap <b>T at the very last moment</b>, just as his blow is about to land. Timed that late, the deflect throws him wide open: his guard gone, a red point on his helm.',
    done: (progress) => progress.bigDeflected >= 1,
  },
  {
    key: 'execute', title: 'Execute',
    touch: 'While the <b>red point</b> shows on him, <b>tap him</b> (or the special button, <b>Finish him {icon:knife}</b>): your point goes in through the sights of his helm. If the moment passes, big-deflect him again.',
    mouse: 'While the <b>red point</b> shows on him, <b>click him</b> (or press <b>F</b>, <b>Finish him</b>): your point goes in through the sights of his helm. If the moment passes, big-deflect him again.',
    // Only his death by the execution ends it: a knight who lives through it fights on, and the step stays.
    done: (progress) => progress.executed && progress.foeOut,
    // (The knight executed in any of his steps ends the finale here: a first deflect can be a big one, and he can be executed
    // before the big deflect's lesson has come: createTutorialRun.)
    finale: true,
  },
];

/** The steps' words in Chinese, by step (the English stays on the step itself, where the tests read it). */
export const TUTORIAL_STEPS_ZH = {
  look: {
    title: '看看四周',
    touch: '在摇杆和按键以外的<b>任意位置</b>拖动，转动视角。双指捏合缩放。',
    mouse: '按住<b>鼠标右键</b>拖动（或左键，在摇杆以外的任意位置）转动视角。滚轮缩放。',
  },
  move: {
    title: '移动',
    touch: '拖动左下角的<b>摇杆</b>。推到边上并按住就是奔跑（兵器放低，没有格挡）。走到埃德里克跟前。',
    mouse: '<b>W A S D</b> 或<b>方向键</b>朝镜头方向走；按住 <b>Shift</b> 奔跑（兵器放低，没有格挡）。走到埃德里克跟前。',
  },
  lock: {
    title: '锁定',
    touch: '点<b>锁定</b>（准星图标，在“爬行”左边）。移动时你会一直面朝埃德里克，镜头把你们俩都框在画面里。',
    mouse: '按 <b>Tab</b> 锁定。移动时你会一直面朝埃德里克，镜头把你们俩都框在画面里。',
  },
  strike: {
    title: '出招',
    touch: '<b>在埃德里克身上点你要砍的地方</b>：头、身子或腿，左边或右边（用“按键”操作时，点彩色按键）。每种颜色是一种招式。砍出<b>三种不同</b>的招。',
    mouse: '<b>在埃德里克身上点你要砍的地方</b>：头、身子或腿，左边或右边（用“按键”操作时，点彩色按键或按 1–6）。砍出<b>三种不同</b>的招。',
  },
  combo: {
    title: '连招',
    touch: '<b>在同一个地方快速连点两下</b>：一刀下去，紧跟着下一刀，这就是连招。',
    mouse: '<b>在同一个地方快速连点两下</b>：一刀下去，紧跟着下一刀，这就是连招。',
  },
  shove: {
    title: '推搡',
    touch: '在任意位置<b>按住不放</b>，把他推开。对方倒地时，这一下能把他按住。',
    mouse: '<b>按住</b>鼠标键不放，把他推开。对方倒地时，这一下能把他按住。',
  },
  guard: {
    title: '格挡',
    touch: '埃德里克要朝你挥过来了。<b>按住格挡 {icon:shield}</b>，用剑架住。轻点一下则是闪避。',
    mouse: '埃德里克要朝你挥过来了。<b>按住 T</b>，用剑架住。轻点一下则是闪避。',
  },
  pickUp: {
    title: '特殊键',
    touch: '你的剑被打飞了。<b>特殊键</b>（右侧最上方）会随情况变化：现在它写着<b>捡起 {icon:hand}</b>。点它。',
    mouse: '你的剑被打飞了。<b>特殊动作</b>会随情况变化：现在是<b>捡起 {icon:hand}</b>。按 <b>F</b>。',
  },
  unlock: {
    title: '解除锁定',
    touch: '再点一下亮着的<b>锁定</b>，放开埃德里克。镜头又回到你身后。',
    mouse: '再按一下 <b>Tab</b>，放开埃德里克。镜头又回到你身后。',
  },
  evade: {
    title: '闪避',
    touch: '埃德里克又挥过来了。趁那一下打来时点<b>闪身</b>（右侧）：整个人让开这一击。然后<b>朝他跑过去</b>（摇杆推到边）再点闪身：冲得这么快，你会<b>扑地前滚</b>。',
    mouse: '埃德里克又挥过来了。趁那一下打来时按 <b>E</b>（闪身）：整个人让开这一击。然后<b>朝他跑过去</b>（Shift 加 W）再按 E：冲得这么快，你会<b>扑地前滚</b>。',
  },
  jumpRun: {
    title: '跑与跳',
    touch: '把<b>摇杆</b>推到边上按住，<b>跑</b>上几步，再点<b>跳跃</b>（右侧，格挡上方）。跳多高全看你这副身子：腿力、体重、盔甲、累不累。',
    mouse: '走的时候按住 <b>Shift</b>，<b>跑</b>上几步，再按<b>空格</b>跳跃。跳多高全看你这副身子：腿力、体重、盔甲、累不累。',
  },
  bow: {
    title: '弓',
    touch: '沙地上放着一张<b>弓</b>，金光闪闪。走过去：特殊键写着<b>捡起 {icon:hand}</b>。点它（你的刀就留在沙地上）。',
    mouse: '沙地上放着一张<b>弓</b>，金光闪闪。走过去：特殊动作是<b>捡起 {icon:hand}</b>。按 <b>F</b>（你的刀就留在沙地上）。',
  },
  shoot: {
    title: '射箭',
    touch: '面朝埃德里克（锁定更方便），点特殊键，现在是<b>开火 {icon:target}</b>：开弓放箭。射中他一箭，或者射出六箭。',
    mouse: '面朝埃德里克（按 Tab 更方便），按 <b>F</b>，现在是<b>开火 {icon:target}</b>：开弓放箭。射中他一箭，或者射出六箭。',
  },
  sidearm: {
    title: '副武器',
    touch: '贴身了，弓就没用了。点<b>副武器 {icon:blade}</b>（特殊键旁边）：弓背到身后，拔出短刀。以后再点一下，又把弓拿起来。',
    mouse: '贴身了，弓就没用了。按 <b>.</b>（副武器）：弓背到身后，拔出短刀。以后再按一下，又把弓拿起来。',
  },
  brawl: {
    title: '徒手搏斗',
    touch: '埃德里克扔下棍子，挥拳朝你过来。贴近了，特殊键写着<b>弃械角力 {icon:hold}</b>：点它，你也扔下刀，然后<b>打中他两下</b>，或者抱住他。',
    mouse: '埃德里克扔下棍子，挥拳朝你过来。贴近了，特殊动作是<b>弃械角力 {icon:hold}</b>：按 <b>F</b>，你也扔下刀，然后<b>打中他两下</b>，或者抱住他。',
  },
  armour: {
    title: '披甲',
    touch: '院子里的甲架上立着一副武士的<b>铠甲</b>，金光闪闪：当世具足，连头盔在内。走过去点特殊键，<b>穿上 {icon:armour}</b>。两口刀也一并佩上。',
    mouse: '院子里的甲架上立着一副武士的<b>铠甲</b>，金光闪闪：当世具足，连头盔在内。走过去按 <b>F</b>，<b>穿上 {icon:armour}</b>。两口刀也一并佩上。',
  },
  deflect: {
    title: '弹刀',
    touch: '一名骑士提剑朝你杀来，动真格的。他那一剑打来时，<b>轻点弹反 {icon:shield}</b>（手里有刀时，格挡键就是弹反）：你的刀在架起的头一刹那迎上去，把它拨开。<b>弹开一剑。</b>',
    mouse: '一名骑士提剑朝你杀来，动真格的。他那一剑打来时，<b>轻点 T</b>：你的刀在架起的头一刹那迎上去，把它拨开。<b>弹开一剑。</b>',
  },
  bigDeflect: {
    title: '大弹刀',
    touch: '这回要沉住气：在他那一剑<b>就要落下的最后一刻</b>才点弹反。时机卡得这么晚，弹刀会把他整个人震开：门户大开，头盔上亮起一个红点。',
    mouse: '这回要沉住气：在他那一剑<b>就要落下的最后一刻</b>才按 <b>T</b>。时机卡得这么晚，弹刀会把他整个人震开：门户大开，头盔上亮起一个红点。',
  },
  execute: {
    title: '处决',
    touch: '他身上亮着<b>红点</b>时，<b>点他</b>（或点特殊键，<b>补刀 {icon:knife}</b>）：刀尖从他头盔的眼缝刺进去。时机错过了，就再大弹刀一次。',
    mouse: '他身上亮着<b>红点</b>时，<b>点他</b>（或按 <b>F</b>，<b>补刀</b>）：刀尖从他头盔的眼缝刺进去。时机错过了，就再大弹刀一次。',
  },
};

/** A step's words (`title`, `touch`, `mouse`) in the language in force: its English, or its `zh` (TUTORIAL_STEPS_ZH). */
// A step's words with their `{icon:name}` marks drawn (uiicons.js): the button's own picture, as it shows on the button.
const withDrawnIcons = (html) => String(html).replace(/\{icon:(\w+)\}/g, (_, name) => uiIconHtml(name));
const tutorialWords = (step, field, zh = TUTORIAL_STEPS_ZH) => (getLang() === 'zh' && zh[step.key]?.[field]) || step[field];

/** A step's progress, from nothing. */
const freshProgress = () => ({
  look: 0, walked: 0, near: false, locked: false, kinds: new Set(), combos: 0, holds: 0, blocked: 0, guarded: 0, armed: false, landed: 0,
  evaded: 0, rolled: 0, ran: 0, bow: false, loosed: 0, arrowHits: 0, sidearm: false, unarmed: false, hits: 0, armoured: false,
  deflected: 0, bigDeflected: 0, executed: false, foeOut: false,
});

/**
 * One run through the steps. `signal(kind, detail)` takes what the controls
 * report ('look' rad, 'move', 'strike' move, 'combo', 'hold', 'action',
 * 'lock', 'unlock', 'evade'); `observe(state, dt)` the yard each frame
 * ({ walked m this frame, near, locked, guarding, blocked (blows met this frame), armed, landed (jumps landed this frame),
 * evaded and rolled (steps out and forward rolls this frame), ran (m run this frame), bow (a bow in his hands), loosed and
 * arrowHits (arrows loosed, and into the partner, this frame), sidearm (the bow slung, the sidearm out), unarmed, hits (blows
 * landed or holds taken bare-handed this frame), armoured (the yard's harness on him), deflected and bigDeflected (the knight's
 * blows turned this frame), executed (the knight given the execution's blow), foeOut (the knight out) }).
 * Returns { step, index, finished, done, signal, observe, next, restartAt, progress }.
 */
export function createTutorialRun(steps = TUTORIAL_STEPS) {
  const run = { index: 0, progress: freshProgress(), done: false, finished: false };
  const step = () => steps[run.index] ?? null;
  const check = () => {
    if (!run.done && step()?.done(run.progress)) run.done = true;
  };
  return {
    get index() { return run.index; },
    get step() { return step(); },
    get finished() { return run.finished; },
    /** Done, and waiting for the next step to be called up. */
    get done() { return run.done; },
    get progress() { return run.progress; },
    signal(kind, detail) {
      if (run.finished || run.done) return;
      const progress = run.progress;
      if (kind === 'look') progress.look += detail ?? 0;
      else if (kind === 'strike') progress.kinds.add(detail);
      else if (kind === 'combo') progress.combos += 1;
      else if (kind === 'hold') progress.holds += 1;
      else if (kind === 'lock') progress.locked = true;
      else if (kind === 'unlock') progress.locked = false;
      check();
    },
    observe(state, dt) {
      if (run.finished || run.done) return;
      const progress = run.progress;
      progress.walked += state.walked ?? 0;
      progress.near = Boolean(state.near);
      progress.locked = Boolean(state.locked);
      progress.armed = Boolean(state.armed);
      progress.blocked += state.blocked ?? 0;
      progress.landed += state.landed ?? 0;
      progress.evaded += state.evaded ?? 0;
      progress.rolled += state.rolled ?? 0;
      progress.ran += state.ran ?? 0;
      progress.bow = Boolean(state.bow);
      progress.loosed += state.loosed ?? 0;
      progress.arrowHits += state.arrowHits ?? 0;
      progress.sidearm = Boolean(state.sidearm);
      progress.unarmed = Boolean(state.unarmed);
      // (Blows count once his hands are empty: a cut with the short sword is not the brawl.)
      if (state.unarmed) progress.hits += state.hits ?? 0;
      progress.armoured = Boolean(state.armoured);
      progress.deflected += state.deflected ?? 0;
      progress.bigDeflected += state.bigDeflected ?? 0;
      progress.executed = Boolean(state.executed);
      progress.foeOut = Boolean(state.foeOut);
      // The knight dead of the execution before his last step: on to it (its progress kept, so it is done at once).
      const finale = steps.findIndex((each) => each.finale);
      const from = steps.findIndex((each) => each.key === TUTORIAL.restartFrom);
      if (progress.executed && progress.foeOut && finale > run.index && from >= 0 && run.index >= from) run.index = finale;
      if (state.guarding) progress.guarded += dt;
      check();
    },
    /** On to the next step (done or skipped): its progress from nothing. Returns the new step, or null at the end. */
    next() {
      if (run.finished) return null;
      run.index += 1;
      run.progress = freshProgress();
      run.done = false;
      if (run.index >= steps.length) run.finished = true;
      return step();
    },
    /** Back (or on) to the step of `key`, its progress from nothing (the player died in the knight's steps). Returns it, or null if none. */
    restartAt(key) {
      const at = steps.findIndex((each) => each.key === key);
      if (at < 0) return null;
      Object.assign(run, { index: at, progress: freshProgress(), done: false, finished: false });
      return step();
    },
  };
}

/**
 * What the yard makes of the knight's end, frame by frame: `see({ time, blows, foeOut, foeUp, playerOut })` (world time s; the
 * times of execution blows by the player on him seen this frame) returns 'executed' (he went out after an execution's blow
 * without standing again in between, or within TUTORIAL.executionGrace before it was counted), 'restart' (the player out; or the knight out with no such blow, once the grace
 * has passed with none) or null (nothing yet, or waiting out the grace). A blow he lives through (seen standing after the
 * grace) is forgotten: a later death of something else is not the execution's.
 */
export function createKnightWatch(grace = TUTORIAL.executionGrace) {
  let blowAt = null;
  let outAt = null;
  return {
    see({ time, blows = [], foeOut = false, foeUp = false, playerOut = false }) {
      if (playerOut) return 'restart';
      for (const at of blows) blowAt = at;
      if (blowAt !== null && foeUp && !foeOut && time - blowAt > grace) blowAt = null;
      if (!foeOut) {
        outAt = null;
        return null;
      }
      outAt ??= time;
      // (Out after the blow without having stood again since, or out a moment before it was counted home.)
      if (blowAt !== null && outAt >= blowAt - grace) return 'executed';
      return time - outAt > grace ? 'restart' : null;
    },
  };
}

const cardElement = (tag, className, html) => Object.assign(document.createElement(tag), { className, ...(html ? { innerHTML: html } : {}) });

/**
 * A part of the tutorial, as the card runs it: the yard (the default) or another (the battle: battletutorial.js, main.js).
 * `steps` and their Chinese `zh`; `createRun()` a run through them; `label`, the count's key (i18n, `{at}`/`{of}`) and the
 * finished card's title and text keys; `hooks` (any of now, stage, observe, exit, again, as installTutorial's) over the
 * card's own; `next` ({ label, run }): a button on the finished card to the part after (the yard offers the battle), and
 * then no going to the menu by itself; `mistakeWords(kind)` ({ title, text }) for a run that stops on a mistake (its
 * `mistake`, cleared by `clearMistake()`), shown with a Try again button that calls `hooks.retry(kind)`.
 */
export const YARD_PART = {
  key: 'yard', steps: TUTORIAL_STEPS, zh: TUTORIAL_STEPS_ZH, createRun: () => createTutorialRun(),
  label: 'tutorial.yard', count: 'tutorial.count', welldone: 'tutorial.welldone', finished: 'tutorial.finished',
};

/**
 * The tutorial's card over the fight, and a Skip tutorial button in the top
 * corner. `hooks`: now() (s), stage(key) (the yard does what a step needs as
 * it begins), observe() (the yard's state for the run, each frame), exit()
 * (back to the menu), again() (from the start). A part (YARD_PART, or another
 * handed to `start`) may bring hooks of its own.
 * Returns { start, stop, update, signal, setDevice, run, part }.
 */
export function installTutorial(root, baseHooks) {
  const card = root.appendChild(cardElement('section', 'tutorial-card'));
  card.hidden = true;
  card.setAttribute('aria-live', 'polite');
  card.innerHTML = '<div class="head"><em class="count"></em><b class="title"></b><span class="tick">✓</span></div><p class="text"></p>'
    + `<div class="actions"><button type="button" class="retry" hidden></button><button type="button" class="skip">${t('tutorial.skipStep')}</button><button type="button" class="exit" hidden>${t('tutorial.menu')}</button><button type="button" class="next" hidden></button></div>`;
  // Out of the whole yard to the home screen, at any moment: big, in the corner, always there.
  const skipAll = root.appendChild(cardElement('button', 'tutorial-skip', t('tutorial.skipAll')));
  skipAll.type = 'button';
  skipAll.hidden = true;
  skipAll.setAttribute('aria-label', t('tutorial.skipAllLabel'));
  skipAll.addEventListener('click', () => hooks.exit());
  // The card in the new language when it changes (src/i18n.js), mid-step too.
  onLangChange(() => {
    card.querySelector('.exit').textContent = t('tutorial.menu');
    skipAll.innerHTML = t('tutorial.skipAll');
    skipAll.setAttribute('aria-label', t('tutorial.skipAllLabel'));
    if (run) show();
  });
  let part = YARD_PART;
  let hooks = baseHooks;
  let run = null;
  let device = 'touch';
  let doneAt = null;
  let finishedAt = null;
  let last = null;
  // The mistake on the card now (the run's), or null.
  let mistakeShown = null;
  let shownAt = null;

  function show() {
    const step = run?.step;
    card.classList.remove('faded');
    shownAt = hooks.now();
    card.classList.toggle('finished', !step);
    card.classList.remove('done');
    card.classList.toggle('mistake', Boolean(mistakeShown));
    const retry = card.querySelector('.retry');
    const next = card.querySelector('.next');
    retry.hidden = !mistakeShown;
    next.hidden = true;
    if (mistakeShown) {
      const words = part.mistakeWords?.(mistakeShown) ?? { title: '', text: '' };
      card.querySelector('.count').textContent = t(part.label);
      card.querySelector('.title').textContent = words.title;
      card.querySelector('.text').innerHTML = withDrawnIcons(words.text);
      retry.textContent = t('tutorial.tryAgain');
      card.querySelector('.skip').hidden = true;
      card.querySelector('.exit').hidden = true;
      skipAll.hidden = false;
      return;
    }
    card.querySelector('.skip').hidden = false;
    if (!step) {
      card.querySelector('.count').textContent = t(part.label);
      card.querySelector('.title').textContent = t(part.welldone);
      card.querySelector('.text').innerHTML = t(part.finished);
      card.querySelector('.skip').textContent = t('tutorial.again');
      card.querySelector('.exit').hidden = false;
      if (part.next) {
        next.hidden = false;
        next.textContent = t(part.next.label);
      }
      skipAll.hidden = true;
      return;
    }
    card.querySelector('.count').textContent = t(part.count, { at: run.index + 1, of: part.steps.length });
    card.querySelector('.title').textContent = tutorialWords(step, 'title', part.zh);
    card.querySelector('.text').innerHTML = withDrawnIcons(tutorialWords(step, device === 'mouse' ? 'mouse' : 'touch', part.zh));
    card.querySelector('.skip').textContent = t('tutorial.skipStep');
    card.querySelector('.exit').hidden = true;
    skipAll.hidden = false;
  }

  function begin(step) {
    if (step?.stage) hooks.stage(step.stage);
    hooks.stage(step ? `step:${step.key}` : 'finished');
    show();
  }

  function advance() {
    doneAt = null;
    const step = run.next();
    if (!step) finishedAt = hooks.now();
    begin(step);
  }

  card.querySelector('.skip').addEventListener('click', () => {
    if (!run) return;
    if (run.finished) hooks.again();
    else advance();
  });
  card.querySelector('.exit').addEventListener('click', () => hooks.exit());
  card.querySelector('.next').addEventListener('click', () => part.next?.run());
  card.querySelector('.retry').addEventListener('click', () => {
    if (!run || !mistakeShown) return;
    const kind = mistakeShown;
    mistakeShown = null;
    run.clearMistake?.();
    hooks.retry?.(kind);
    show();
  });

  // The card kept off the fight's buttons (the order bar and arm row grow with a side's orders and wrap on a phone): from
  // its place in the stylesheet it moves to the nearest place, down beside or under one of them, where it covers none and
  // stays on the screen; where none is clear, the place that covers least. Measured only when their boxes change.
  let clearKey = '';
  const keepClear = () => {
    if (typeof document === 'undefined' || !card.getBoundingClientRect) return;
    const boxes = [...document.querySelectorAll(TUTORIAL_KEEP_CLEAR)].filter((el) => el.offsetParent).map((el) => el.getBoundingClientRect()).filter((box) => box.width && box.height);
    const key = boxes.map((box) => `${box.left | 0},${box.top | 0},${box.right | 0},${box.bottom | 0}`).join(';') + `|${innerWidth}x${innerHeight}|${card.className}|${card.textContent}`;
    if (key === clearKey) return;
    clearKey = key;
    card.style.top = card.style.left = card.style.translate = card.style.width = '';
    const gap = TUTORIAL.clearGap;
    const placeFor = (across = true) => {
      const own = card.getBoundingClientRect();
      const covered = (left, top) => boxes.reduce((sum, box) => sum
        + Math.max(0, Math.min(left + own.width, box.right) - Math.max(left, box.left)) * Math.max(0, Math.min(top + own.height, box.bottom) - Math.max(top, box.top)), 0);
      const here = { left: own.left, top: own.top, cover: covered(own.left, own.top), moved: 0, own };
      if (here.cover === 0) return here;
      const tops = [own.top, ...boxes.map((box) => Math.ceil(box.bottom) + gap)].filter((top) => top >= own.top && top + own.height <= innerHeight);
      const lefts = !across ? [own.left] : [own.left, ...boxes.flatMap((box) => [Math.ceil(box.right) + gap, Math.floor(box.left) - gap - own.width])]
        .filter((left) => left >= gap && left + own.width <= innerWidth - gap);
      let best = here;
      for (const top of tops) {
        for (const left of lefts) {
          const place = { left, top, cover: covered(left, top), moved: Math.abs(left - own.left) + 2 * (top - own.top), own };
          if (place.cover < best.cover || (place.cover === best.cover && place.moved < best.moved)) best = place;
        }
      }
      return best;
    };
    let best = placeFor();
    // No clear place at its width (a phone held upright, the card the screen's width): narrowed to leave the right-hand
    // column of buttons free (at its own left, moved only down), if that covers less.
    if (best.cover > 0) {
      const own = best.own;
      const column = boxes.filter((box) => box.left > own.left + own.width / 2 && box.left < own.right && box.top < best.top + own.height && box.bottom > best.top).map((box) => box.left);
      if (column.length) {
        card.style.width = `${Math.floor(Math.min(...column) - gap - own.left)}px`;
        card.style.left = `${own.left}px`;
        card.style.translate = '0 0';
        const narrowed = placeFor(false);
        if (narrowed.cover < best.cover) best = narrowed;
        else card.style.width = card.style.left = card.style.translate = '';
      }
    }
    if (best.moved === 0 && !card.style.width) return;
    card.style.top = `${best.top}px`;
    card.style.left = `${best.left}px`;
    card.style.translate = '0 0';
  };

  return {
    /** The part begun at its first step (the yard, unless another is handed in). */
    start(newPart = YARD_PART) {
      part = newPart;
      hooks = { ...baseHooks, ...(part.hooks ?? {}) };
      run = part.createRun();
      doneAt = null;
      finishedAt = null;
      mistakeShown = null;
      last = hooks.now();
      card.hidden = false;
      card.dataset.part = part.key;
      skipAll.dataset.part = part.key;
      begin(run.step);
    },
    stop() {
      run = null;
      mistakeShown = null;
      card.hidden = true;
      skipAll.hidden = true;
    },
    /** Each frame: the yard observed, a done step ticked and then the next; a mistake (a part's run that has them) put on the card. */
    update() {
      if (!run) return;
      const now = hooks.now();
      const dt = Math.min(0.1, now - (last ?? now));
      last = now;
      keepClear();
      if (run.step && !run.finished && !mistakeShown && shownAt !== null && now - shownAt > TUTORIAL.fadeAfter) card.classList.add('faded');
      if (run.finished) {
        // (A part that offers the next waits on the player: the button is the point of the card.)
        if (!part.next && now - finishedAt > TUTORIAL.finishSeconds) hooks.exit();
        return;
      }
      if (mistakeShown) return;
      run.observe(hooks.observe(), dt);
      if (run.mistake) {
        mistakeShown = run.mistake;
        doneAt = null;
        hooks.mistake?.(mistakeShown);
        show();
        return;
      }
      if (run.done && doneAt === null) {
        doneAt = now;
        card.classList.add('done');
        navigator.vibrate?.(20);
      }
      if (doneAt !== null && now - doneAt > TUTORIAL.doneSeconds) advance();
    },
    signal(kind, detail) {
      run?.signal?.(kind, detail);
    },
    /** The run back at the step of `key`, staged again as it begins (the yard begun again after a death). */
    restartAt(key) {
      if (!run) return;
      doneAt = null;
      finishedAt = null;
      mistakeShown = null;
      const step = run.restartAt(key);
      if (step) begin(step);
    },
    setDevice(kind) {
      if (kind === device) return;
      device = kind;
      if (run) show();
    },
    get run() { return run; },
    get part() { return run ? part : null; },
    get active() { return Boolean(run); },
  };
}
