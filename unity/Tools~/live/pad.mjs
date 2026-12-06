// The page's keyboard on the live world (slice LS4): raw keys with their times, as Unity's Input System reads them, made into the step's
// command, the player's orders and his actions exactly as the page makes them from its own key events. Node 22, no change to src/.
//
// The page's keys are handled in src/main.js (keydown 3166-3239, keyup 3250-3264, the window's blur 3241-3249, the step's command
// boutCommand 1066-1091, the camera's floor axes floorAxes 1136-1141 and its view cameraView 1129-1133, the attack keys KEYS 3122-3125 and
// command() 3148-3163, the Watch / Play switch segmented('#modes') 2772-2786), and by the buttons they press in src/touch.js (toggleLock 457-472,
// askJump 437-440, askStepOut 431-434, pressCrawl 443-452, askArt 422-428, askKit 413-419, swapWeapon and horse 695). main.js and touch.js's
// installFightControls want a page, so what they do is written out here, line for line, over the source's own functions, which import without
// one: control.js (MOVE_KEYS, keyThrottle, breakRun, contextAction, lockCandidate, horseAction), sim.js (WALK_KEYS, the actions), touch.js
// (TOUCH.guardTap), moves.js (MOVES), command.js (COMMAND_ORDERS, FIRE_ORDER_KEY, FINAL_CHARGE_KEY, canCommand, hasShot, holdingFire,
// canFinalCharge, chosenGroup), physics/deflect.js (deflectsWith), weaponarts.js (artPrimed), physics.js (opponentFor, sidearmSwapReady, jumpNow,
// point), body.js (P).
//
// The page's order of precedence is kept: a key the keydown takes before the attack keys never reaches them. So H is the fire order
// (command.js FIRE_ORDER_KEY, main.js 3223), and Z, X and B are side orders (command.js COMMAND_ORDERS, main.js 3229): in a duel, where nobody
// commands, they do nothing, as on the page, and the hook, lean back, check and the body aim are not on any key. G opens the formations on the
// order bar (main.js 3219: the page's UI only, nothing reaches the world).
//
// What it leaves to later slices: the charge's arrow (main.js orderSide's answer: LS5's Battle Mode), the hand-off of a fallen man in a
// battle (main.js keepHandOff 1546, handOffHolds 1586: Battle Mode only), a stage's opponent (main.js levelOpponent for world.stage.level), the
// touch stick and the attack pad (touch.js handle, fightui/), the mouse's drag of the camera (the camera's own, in Unity).
//
// The key names are the page's: KeyboardEvent.key lower-cased ('w', 'arrowup', 'shift', 'tab', ' ', ',', '.', '/'). A key event is
// { key, down, t }: t the player's clock (realNow, s), on which a tap of the guard (TOUCH.guardTap) and the run's throttle (CONTROL.keys) are
// timed. Every key event of a tick is taken in order before the tick's steps, as the page takes the events that came between two frames
// before the frame's steps; the command is then the page's for each of those steps.

/** The page's own modules, imported once the source is loaded (livesim.mjs: after hrpl.mjs loadSource). */
export async function loadPad() {
  const control = await import('../../../src/control.js');
  const sim = await import('../../../src/sim.js');
  const { TOUCH } = await import('../../../src/touch.js');
  const { MOVES } = await import('../../../src/moves.js');
  const { deflectsWith } = await import('../../../src/physics/deflect.js');
  const { artPrimed } = await import('../../../src/weaponarts.js');
  const physics = await import('../../../src/physics.js');
  const { P } = await import('../../../src/body.js');
  const command = await import('../../../src/command.js');
  const src = { ...control, WALK_KEYS: sim.WALK_KEYS, TOUCH, MOVES, deflectsWith, artPrimed, opponentFor: physics.opponentFor, sidearmSwapReady: physics.sidearmSwapReady, jumpNow: physics.jumpNow, point: physics.point, P, command };
  return { createPad: (hooks) => createPad(src, hooks), keyMap: () => keyMap(src) };
}

// main.js 3122-3125: punches on the right hand's home row, kicks and knees above and below, defences on the left hand. (c, e, g, h, z, x and b
// are taken first, by the crawl, the step out, the formations, the fire order and the side's orders: main.js 3172, 3174, 3219, 3223, 3229.)
const KEYS = {
  j: 'jab', k: 'cross', h: 'hook', u: 'uppercut', l: 'roundhouse', o: 'lowKick', i: 'teep', n: 'knee', m: 'elbow', ',': 'upElbow',
  c: 'clinch', r: 'rush', q: 'roll', e: 'parry', z: 'leanBack', x: 'check', b: 'body', y: 'rHook', g: 'collarTie',
};
// main.js 3131, 3133
const GUARD_KEY = 't';
const ART_KEY = 'p';
// main.js 3134-3139: a move's name on a button.
const LABELS = {
  jab: 'Jab', cross: 'Cross', hook: 'Hook', uppercut: 'Upper', roundhouse: 'Kick', lowKick: 'Low kick', teep: 'Teep', knee: 'Knee',
  elbow: 'Elbow', upElbow: 'Up elbow', clinch: 'Clinch', rush: 'Charge', guard: 'Guard', slip: 'Slip', roll: 'Roll', parry: 'Parry',
  leanBack: 'Lean back', check: 'Check', stepBack: 'Step back', body: 'Body', shoot: 'Shot', rHook: 'Rear hook', collarTie: 'Collar tie',
  clubR: 'Club', clubL: 'Left club', swipeR: 'Swipe', swipeL: 'Left swipe',
};
/** The keys a duel answers besides the attack keys (main.js keydown 3171-3217), in the words of their buttons (touch.js, the page's hints). */
const OTHER_KEYS = [
  ['w a s d', 'Move', 'move'], ['shift', 'Run (held)', 'run'], [GUARD_KEY, 'Guard (held); a tap dodges or deflects', 'guard'], ['tab', 'Lock on', 'lock'],
  ['e', 'Step out', 'stepOut'], [' ', 'Jump', 'jump'], ['c', 'Crawl / stand', 'crawl'], ['f', 'Special action', 'action'], [ART_KEY, 'Weapon art', 'art'],
  ['.', 'Sidearm', 'swap'], ['v', 'Walk mode', 'walk'],
];

/** The keys main.js's keydown takes before its attack keys (3170-3235): an attack key among them is never thrown from the keyboard. */
function takenFirst(src) {
  const taken = new Set(['v', 'c', 'e', ' ', 'shift', GUARD_KEY, 'tab', 'f', '.', '/', ART_KEY, 'g', src.command.FIRE_ORDER_KEY, src.command.FINAL_CHARGE_KEY, '[', ']']);
  for (const key of Object.keys(src.MOVE_KEYS)) taken.add(key);
  for (const entry of src.command.COMMAND_ORDERS) taken.add(entry.key);
  return taken;
}

/** A move's name on a button (main.js moveLabel 3142-3146). */
function moveLabel(name) {
  if (LABELS[name]) return LABELS[name];
  const words = name.replace(/([A-Z])/g, ' $1').toLowerCase();
  return words[0].toUpperCase() + words.slice(1);
}

/** The keys the page answers, for the HUD: the attack keys (KEYS, reachable ones) with their moves and labels, then the others. */
function keyMap(src) {
  const taken = takenFirst(src);
  const attacks = Object.entries(KEYS).filter(([key]) => !taken.has(key)).map(([key, move]) => ({ key, move, label: moveLabel(move), kind: src.MOVES[move]?.kind ?? (move === 'body' ? 'aim' : '') }));
  return { attacks, others: OTHER_KEYS.map(([key, label, what]) => ({ key, label, what })), guardTap: src.TOUCH.guardTap };
}

/**
 * The pad of one bout: `hooks` { world, orders, player: () => his id or null, act: (action) => applyAction recorded (livesim.mjs) }. The page's
 * state that lives between its key events (main.js state.walkRunning, state.runHeldSince, state.aimBody, fightKeys, walkHeld, guardKeyDown) is
 * held here.
 */
function createPad(src, hooks) {
  const { world, orders, act } = hooks;
  const fightKeys = new Set();
  const walkHeld = new Set();
  let walkRunning = false;
  let runHeldSince = null;
  let aimBody = false;
  let guardKeyDown = null;
  let view = null;
  const me = () => {
    const id = hooks.player();
    return id === null || id === undefined ? null : world.fighters[id] ?? null;
  };

  /** main.js setWalking 1149-1154: into walk mode, or back into the fight. */
  function setWalking(on) {
    const fighter = me();
    if (!fighter) return;
    act({ kind: 'walking', fighter: fighter.id, on });
    if (!on) walkHeld.clear();
  }

  /** main.js command 3148-3163: a move from an attack key. */
  function command(name) {
    if (me()?.walking) setWalking(false);
    if (src.MOVES[name]?.kind !== 'strike') src.breakRun(orders);
    if (name === 'body') {
      aimBody = !aimBody;
      return;
    }
    const spec = src.MOVES[name];
    if (spec?.kind === 'strike') {
      const zone = spec.zones.includes('legs') ? 'legs' : aimBody ? 'body' : 'head';
      act({ kind: 'swing', fighter: me().id, move: name, zone });
    } else act({ kind: 'perform', fighter: me().id, move: name });
  }

  /** touch.js toggleLock 457-472: on the man he is on (main.js's opponent hook, 406: opponentFor off a stage), else the nearest; or off. */
  function toggleLock() {
    if (orders.lock !== null) {
      orders.lock = null;
      return;
    }
    const fighter = me();
    const target = src.lockCandidate(world, fighter, src.opponentFor(world, fighter));
    if (!target) return;
    orders.lock = target.id;
  }

  /** main.js keydown 3166-3239 (its `typing` and `press.repeat` filters are Unity's: a key comes once, on its press). */
  function keyDown(key, t) {
    const fighter = me();
    if (!fighter) return;
    if (key === 'v') return setWalking(!fighter.walking);
    // C: down on his knees to crawl, or up (touch.js pressCrawl 443-452: through the action, recorded).
    if (key === 'c') return void act({ kind: 'crawl', fighter: fighter.id });
    // E: step out of the blow's way (touch.js askStepOut 431-434).
    if (key === 'e') return void (orders.stepOut = true);
    // Space: a jump (touch.js askJump 437-440).
    if (key === ' ') return void (orders.jump = true);
    if (fighter.walking) {
      if (key === 'shift' && !walkRunning) { walkRunning = true; runHeldSince = t; }
      if (src.WALK_KEYS[key]) {
        walkHeld.add(key);
        return;
      }
    }
    if (key === 'shift' && !walkRunning) { walkRunning = true; runHeldSince = t; }
    if (src.MOVE_KEYS[key]) fightKeys.add(key);
    else if (key === GUARD_KEY) {
      // Held, the guard stays up; tapped, a dodge (as the Guard button).
      orders.guard = true;
      guardKeyDown = t;
    } else if (key === 'tab') toggleLock();
    else if (key === 'f') {
      const action = src.contextAction(world, fighter);
      if (action) (orders.actions ??= []).push(action);
    } else if (key === '.') {
      // touch.js 695 swapWeapon, askKit 413-419.
      if (src.sidearmSwapReady(fighter)) (orders.actions ??= []).push('swapWeapon');
    } else if (key === '/') {
      const name = src.horseAction(world, fighter);
      if (name) (orders.actions ??= []).push(name);
    } else if (key === ART_KEY) {
      // touch.js askArt 422-428: if it is charged.
      if (src.artPrimed(fighter)) (orders.actions ??= []).push('art');
    } else if (key === 'g') {
      // (the formations opened or closed on the order bar: the page's UI, touch.js toggleFormation; nothing reaches the world)
    } else if (key === src.command.FIRE_ORDER_KEY) toggleFire();
    else if (key === src.command.FINAL_CHARGE_KEY && src.command.canFinalCharge(world, fighter)) orderFinalCharge();
    else if (orderKeys[key]) orderSide(orderKeys[key]);
    else if (key === '[' || key === ']') chooseOrderGroup(key === ']' ? 1 : -1);
    else if (KEYS[key]) command(KEYS[key]);
  }

  // main.js 3127: the side's orders by their keys (command.js COMMAND_ORDERS).
  const orderKeys = Object.fromEntries(src.command.COMMAND_ORDERS.map((entry) => [entry.key, entry.kind]));

  /** main.js chooseOrderGroup 455-459. */
  function chooseOrderGroup(step) {
    const fighter = me();
    if (!src.command.canCommand(world, fighter)) return;
    act({ kind: 'group', fighter: fighter.id, step });
  }

  /** main.js orderSide 462-474: an order to his side (the arm chosen); a charge goes the way the camera looks, or at the man he is locked on. */
  function orderSide(kind) {
    const fighter = me();
    if (!src.command.canCommand(world, fighter)) return;
    const locked = orders.lock !== null ? world.fighters[orders.lock] ?? null : null;
    const { P } = src;
    const dir = locked ? [locked.x[P.pelvis * 3] - fighter.x[P.pelvis * 3], locked.x[P.pelvis * 3 + 2] - fighter.x[P.pelvis * 3 + 2]] : view?.ahead.slice();
    if (!dir) return;
    act({ kind: 'order', fighter: fighter.id, order: kind, dir, group: src.command.chosenGroup(world, fighter) });
  }

  /** main.js toggleFire 477-481. */
  function toggleFire() {
    const fighter = me();
    if (!src.command.canCommand(world, fighter) || !src.command.hasShot(world, fighter)) return;
    act({ kind: 'fire', fighter: fighter.id, hold: !src.command.holdingFire(world, fighter.corner) });
  }

  /** main.js orderFinalCharge 484-488. */
  function orderFinalCharge() {
    const fighter = me();
    if (!src.command.canFinalCharge(world, fighter)) return;
    act({ kind: 'finalCharge', fighter: fighter.id });
  }

  /** main.js keyup 3250-3264. */
  function keyUp(key, t) {
    walkHeld.delete(key);
    fightKeys.delete(key);
    if (key === 'shift') walkRunning = false;
    if (key === GUARD_KEY) {
      orders.guard = false;
      // (With a weapon in hand the guard is the deflect, physics/deflect.js: a tap is a deflect, not a dodge.)
      const fighter = me();
      if (guardKeyDown !== null && t - guardKeyDown < src.TOUCH.guardTap && fighter && !src.deflectsWith(fighter)) (orders.evasions ??= []).push(1);
      guardKeyDown = null;
    }
  }

  return {
    get aimBody() { return aimBody; },
    get engaged() { return view !== null; },
    /** One key event { key, down, t }. */
    key({ key, down, t }) {
      const name = String(key).toLowerCase();
      if (down) keyDown(name, t);
      else keyUp(name, t);
    },
    /** main.js's window blur 3241-3249: every held key and button let go. */
    blur() {
      walkHeld.clear();
      fightKeys.clear();
      walkRunning = false;
      const fighter = me();
      if (fighter) act({ kind: 'stop', fighter: fighter.id });
      orders.keyStick = null;
      orders.guard = false;
      guardKeyDown = null;
    },
    /**
     * Watch or Play switched (main.js segmented('#modes') 2772-2786): walk mode left, the orders new, the movement keys let go, the side's orders
     * taken back. `setPlayer(id)` makes the command's player the man played (or null), between those steps as the page's state.mode does.
     */
    mode(setPlayer, player) {
      if (me()?.walking) setWalking(false);
      setPlayer(player);
      const fresh = src.newOrders();
      for (const key of Object.keys(orders)) if (!(key in fresh)) delete orders[key];
      Object.assign(orders, fresh);
      fightKeys.clear();
      act({ kind: 'clearOrders' });
    },
    /** The camera's view now (Unity's, in JS axes): { eye: [x, z], at: [x, z], half }; its ahead is made as main.js floorAxes makes it. */
    setView(given) {
      const look = [given.at[0] - given.eye[0], given.at[1] - given.eye[1]];
      const length = Math.hypot(look[0], look[1]) || 1;
      const ahead = [look[0] / length, look[1] / length];
      view = { eye: given.eye.slice(), ahead, half: given.half, at: given.at.slice(), right: [-ahead[1], ahead[0]], look };
    },
    /** The command's fields from the keys (main.js boutCommand 1066-1091, with a man played): its view, the stick and walk mode's steering. */
    command(realNow) {
      if (!view || !me()) return null;
      return {
        view: { eye: view.eye.slice(), ahead: view.ahead.slice(), half: view.half, at: view.at.slice() },
        stick: { keys: [...fightKeys], axes: { ahead: view.ahead.slice(), right: view.right.slice() }, running: walkRunning, throttle: src.keyThrottle(realNow - (runHeldSince ?? realNow)) },
        walk: { keys: [...walkHeld], look: view.look.slice(), running: walkRunning },
      };
    },
    /**
     * What the follow camera and the HUD read of the man played (main.js followCamera 1894-1913, lockedTarget 1891; touch.js update's buttons
     * 553-597): null with nobody played.
     */
    state() {
      const fighter = me();
      if (!fighter) return null;
      const { P, point } = src;
      const locked = orders.lock !== null ? world.fighters[orders.lock] ?? null : null;
      const stick = orders.stick ?? orders.keyStick;
      return {
        id: fighter.id,
        // (In a jump's gather and flight the view keeps the height he jumped from: the hop is seen, not followed.)
        me: fighter.jump && fighter.jump.phase !== 'land' ? [fighter.x[P.pelvis * 3], fighter.jump.from, fighter.x[P.pelvis * 3 + 2]] : point(fighter.x, P.pelvis),
        facing: fighter.yaw,
        down: fighter.state !== 'up',
        foe: locked ? point(locked.x, P.pelvis) : null,
        running: Boolean(fighter.runMode),
        velocity: [fighter.rootVelocity[0], fighter.rootVelocity[1]],
        moving: Boolean(fighter.walking || ((orders.stick || orders.keyStick) && orders.lock === null)),
        intent: stick?.dir ?? null,
        walking: Boolean(fighter.walking),
        crawling: Boolean(fighter.crawling),
        guard: Boolean(orders.guard),
        aimBody,
        artPrimed: src.artPrimed(fighter),
        swapReady: src.sidearmSwapReady(fighter),
        canJump: !src.jumpNow(world, fighter).blocked,
        canStepOut: !(fighter.state !== 'up' || Boolean(fighter.mount) || fighter.committed > 0),
        deflects: src.deflectsWith(fighter),
        action: src.contextAction(world, fighter) ?? '',
      };
    },
  };
}
