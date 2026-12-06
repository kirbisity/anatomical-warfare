# The live sidecar's protocol (slices LS1 and LS4), version 1

`livesim.mjs` is the game's own JS simulation, stepped live in a Node 22 child process for the Unity viewer (route B, the lead's call
of 2026-12-05). Unity starts it, writes packets to its stdin and reads packets from its stdout. Every step comes back as an HRPL v12
frame, written by the replay's own encoder (`../hrpl.mjs`), so a live fight is read as a replay is read. `protocol.mjs` holds the
framing and the kinds; `live-check.mjs` is the headless driver and the proof.

```
node unity/Tools~/live/livesim.mjs          (cwd anywhere; the pinned Node 22.23.5, as the goldens)
```

- **stdout** carries packets only. Logs and Node's own errors go to **stderr**.
- **It exits when stdin ends** (Unity closed the pipe, quit or died). A broken stdout also ends it.
- **One tick in flight** (simhost.js). Unity sends a tick, then waits for that tick's `status` before sending the next one, summing
  the frame times in between into it. A slow fight then runs slower than real time rather than queuing ticks.
- **Load:** about 0.6 s before `hello`. Packets sent before then wait in the pipe.
- **Play (LS4), additions a reader of LS1's ignores (the version stays 1):** the keys form of a tick (the player's raw keys and the camera's view, made into the command, the orders and the
  actions by `pad.mjs` as the page's keyboard makes them), the `player` packet before each status while a man is played, and the page's key
  map at the end of `hello`. The older forms of a tick are unchanged.

## Framing

Every packet, both ways, little-endian, no padding:

```
u32 length     the bytes after this field: the kind and the payload
u8  kind       0x01-0x7f in (Unity to the sidecar), 0x80-0xff out
...            payload (length - 1 bytes)
```

`str` is u8 length then UTF-8, as in HRPL. JSON payloads are UTF-8 with no length of their own (the packet's length bounds them).

## In (Unity to the sidecar)

### 0x01 start: a new bout

Payload: JSON. A bout running is ended first, and its `recording` goes out before the new bout's `ready`.

| Field | |
|---|---|
| `fight` | A named setup: `"duel-sengoku"`, the replay's duel (the roster's plate knight, red, against its Tosei samurai, blue, in the sengoku clearing, seed 7). Or give `setup`. |
| `setup` | A createSim setup (sim.js): `{ mode, scenario, muster, entries: [{ inputs, corner }], seed, place, general, battleMode, simQuality, posts? }`, as main.js newBoutSteps makes it. |
| `seed` | Overrides the setup's seed (Restart: the page bumps it for every bout). |
| `title`, `key` | The HRPL header's title and key (defaults: the named fight's, else "Live: ..." and "live"). |
| `place` | The place the viewer draws (HRPL v5 `place`); defaults to the fight's or the setup's. |
| `command` | Fields over `newCommand()` (sim.js), whose `mode` is the setup's `mode`. Watch: nothing (`player: null`). Play: `{ player: id, view, stick }`. |
| `orders` | Fields over `newOrders()` (control.js). |
| `hashEvery` | The recording's hash interval in steps (60). |

Answer: `ready`, `header`, then frame 0 (its `table` entries, `events`, `frame`, `wounds`), then `status`.

### 0x02 tick: a frame's seconds

```
f64 dt        the frame's real seconds (summed since the last tick sent)
f64 speed     the page's speed: 0.25, 1, 4 (0: paused; or send no tick). LS3 multiplies in the page's fightPace here.
f64 realNow   the player's clock, s (LS4's keys are timed by it: tap or hold); unused in LS1
u8  flags     1: write the next frame as a keyframe (absolute channels)
...           JSON, or nothing: { command?, orders?, actions? }
```

- `command`: fields laid over the bout's command, which persists from tick to tick. `detailShare: null` means undefined, as in a
  recording. The view and the stick are in **JS axes** (x forward, y up, z to the left: Unity's z negated):
  `view: { eye: [x, z], ahead: [x, z], half: rad, at: [x, z] }`;
  `stick: { keys: ['w', ...], axes: { ahead: [x, z], right: [x, z] }, running, throttle }`.
- `watch` (slice P1b): a watched bout's camera, `{ eye: [x, z], at: [x, z], half: rad }` in JS axes. Read only with nobody played and in a
  large battle (tableduel.js tableOn), where the page hands the sim its camera's view too (main.js boutCommand); it becomes the command's
  `view`, its `ahead` made as main.js floorAxes makes it. Anywhere else it is dropped, as the page hands no view there.
- `steps` (slice P1b): the tick makes exactly this many steps, whatever its seconds, its speed and the budget, and leaves the accumulator
  alone. The player's proof sends 1 with every tick (lockstep: the battle judged after each step, the page at a steady 60 frames a second);
  battle-check.mjs `--replay` sends a recording's own `ticks`.
- `orders`: keys of the player's orders, each a whole value (simworker.js patchOrders), e.g. `{ guard: true }`, `{ lock: 1 }`,
  `{ lock: null }`.
- `actions`: sim.js SIM_ACTIONS, applied in order before the steps, e.g. `{ kind: 'swing', fighter: 0, move: 'jab', zone: 'head' }`,
  `{ kind: 'breakRun' }`, `{ kind: 'perform', fighter: 0, move: 'parry' }`, `{ kind: 'crawl', fighter: 0 }`. What an action returns
  is not sent back yet (a side's charge arrow: LS5). An action that throws is answered with an `error` packet and the tick goes on,
  as simworker.js does; a recording holding it would throw on replay.

**The keys form (LS4, play).** The JSON may also hold, taken after the fields above and in this order:

| Field | |
|---|---|
| `play` | Watch or Play switched mid-bout: `{ player: id }` or `{ player: null }` (main.js segmented('#modes'): walk mode left, the orders new, the movement keys let go, the side's orders taken back; the command's player set). A bout played from its start gives `command: { player }` in its `start` instead. |
| `view` | The camera's view now, in JS axes: `{ eye: [x, z], at: [x, z], half }` (main.js cameraView: where the camera stands, what it looks at, half the picture's width, rad). Its `ahead` and the stick's floor axes are made from it as main.js floorAxes makes them. The first `view` engages the pad for the bout: from then on every tick's command has the view, the stick and the walk the keys make (main.js boutCommand), the last view kept if a tick gives none. |
| `keys` | The keys pressed and let go since the last tick, in order: `[{ key, down, t }]`. `key` is the page's name, KeyboardEvent.key lower-cased (`'w'`, `'arrowup'`, `'shift'`, `'tab'`, `' '`, `','`, `'.'`); `down` true for a press; `t` the player's clock (`realNow`'s), on which a tap of the guard and the run's throttle are timed. Each is taken as main.js's keydown and keyup take it (pad.mjs). A key comes once on its press: no repeats. |
| `blur` | `true`: the window lost the focus (main.js's blur: every held key let go, he stops). |

What the keys do (pad.mjs; main.js keydown 3166-3239, keyup 3250-3264, in the page's order of precedence): W A S D and the arrows move him
the way the camera looks, Shift held runs (its throttle grows as it is held); T held guards, and a tap under `TOUCH.guardTap` (0.18 s) is an
evasion with no weapon in hand (with one, a deflect: the guard up and down); Tab locks on the man he is on, or lets go; E steps out; Space
jumps; C crawls or stands; F the special action of the moment; P the weapon art, when charged; `.` the sidearm; `/` the horse; V walk mode;
the attack keys J K U L O I N M `,` R Q Y are `swing` (a strike, at the head, or the legs for a low kick) or `perform` (a defence, which
stops a run first). H is the fire order and Z X B side orders, taken before the attack keys as on the page (no hook, lean back, check or body
aim from a key); they, 5-9, 0, `-`, `;`, `=`, `[` `]` and `'` give a battle's orders and do nothing where nobody commands.

What a tick does (simworker.js workerTick):
1. It lays the command, the orders and the actions over the bout.
2. It adds `min(SIM_HOST.mostOwed, dt × speed)` to the accumulator. SIM_HOST.mostOwed is 0.25 s.
3. It steps fixed `SIM_STEP` (1/60 s) steps: `floor(accumulator / SIM_STEP)` of them, at most `SIM_WORKER.mostSteps` (6). Past
   `SIM_WORKER.budgetMs` (45 ms, recording included) it stops and the time left is dropped.
4. Each step is `stepSim(world, command, orders)`, recorded (`createRecorder`) and written as the next frame.
5. Then `judgeBattle(world)`, as the page judges after each tick.

Answer: for each step, its frame's packets; then `status`.

### 0x03 stop: the bout ends

No payload. Answer: `recording`. The sidecar keeps running, ready for another `start`.

## Out (the sidecar to Unity)

### 0x81 hello: once, when the source has loaded

```
u16 protocol (1)   u16 hrpl (12)   f64 loadMs   str node   str v8
...                JSON to the end (LS4; absent before it): the page's key map for the HUD (pad.mjs keyMap):
                   { attacks: [{ key, move, label, kind }], others: [{ key, label, what }], guardTap }
```

### 0x82 ready: a bout made

```
u32 bout       1, 2, ... in this process
u32 hash       sim.js worldHash of the world as made (the hex string's value)
u16 fighters
f64 step       SIM_STEP, s
```

### 0x83 header: the bout's HRPL header

```
u32 tablesAt   the offset in `bytes` of the WEAPONS count byte
...            bytes: an HRPL v12 header, from "HRPL" to the end of the FIGHTERS block
```

`bytes` is exactly what `replay.mjs` writes, except for two things. `frames` (offset 14) is 0, since a live fight has no end
known. The WEAPONS and SHIELDS tables are empty (`u8 0`, `u8 0` at `tablesAt`): their entries come as `table` packets. A reader of
HRPL headers (RecordedJsFrames) reads it as it stands. To make a file, splice the tables in at `tablesAt` and set `frames`.

### 0x84 table: an entry first seen

```
u8  table      0 weapon, 1 shield, 2 event kind, 3 string (the events' text)
u16 index      the index it gets; each table grows by one in order. Strings start at 1: index 0 is '' and is never sent.
u32 frame      the frame that first uses it
...            the entry, as HRPL writes it:
                 weapon: str kind, f32 radius, f32 length, u32 ARGB colour
                 shield: str kind, u32 paint ARGB
                 kind:   str
                 string: str
```

An entry always comes before the `events` or `frame` packet that uses it.

### 0x85 frame: one step

```
u32 frame      0, 1, 2 ...: the world after `frame` steps of the bout
u8  flags      1: keyframe, the channels are i32 absolute (as frame 0's always are); else i16 deltas from the frame before
...            the HRPL v12 frame: for each fighter, u8 flags, u8 mainKind, u8 offKind, i8 shieldNormal[3], i8 shieldUp[3],
               u8 shieldHalfWidth, u8 shieldHalfHeight, then his channels; then the EXPR block (replay.mjs FRAMES says every field)
```

A keyframe after frame 0 comes when a tick asks for one, or when a delta does not fit an i16 (a jump of over 32 m, such as a
respawn). A file would refuse it (`replay.mjs` throws there); live, the frame is written absolute instead.

### 0x86 events: the kept events first shown by a frame

```
u16 count
count x EVENTS record (23 bytes): u32 frame, u8 kind, i16 a, i16 b, u16 text, i32 point[3] (quantum units)
count x IMPACT record (37 bytes): impactrecord.mjs (u8 flags, f32 impulse, edge, harm, normal[3], slide[3])
```

It is sent before its `frame` packet, with the same frame number in each record. Only HRPL's kept kinds are included (the
ticker's: replay.mjs KEPT). `kind` and `text` index the kind and string tables.

### 0x87 wounds: what a frame changed of the blood and the severed pieces (WNDS v1's records, woundrecord.mjs)

```
u32 frame
u8  flags      1: start (frame 0)
(start) u16 fighters, then f64 bloodMl for each (maiming.js bloodMl: the blood he has, ml)
u16 lost       the men whose bloodLost changed (all at frame 0), each: u16 fighter, f64 bloodLost (a share of his blood)
u16 events     each a WNDS event record: u32 frame, str kind, i16 a, i16 b, f64 point[3], u8 flags, str target, f64 numbers[7],
               u8 vectors, f64[3] each present, (severed) str joint, str side, u16 debris
u16 pieces     the 'piece' debris in the world now, each:
                 u8 fresh (1: first seen),
                 fresh: u16 id, u16 owner, str joint, str side, f64 radius, f64 cut[3]; else u16 id
                 then f64 x[3], f64 q[4] (where it is now)
```

It is sent after its `frame` packet: always for frame 0, otherwise only when something changed. A man's `bloodLost` holds until a
packet changes it. Every number is the JS's own double, in JS axes.

### 0x88 status: the end of a start or a tick

```
u32 frames       frames sent in this bout; the newest is frames - 1
u16 steps        this tick's steps
u8  flags        1 the budget cut the tick (time dropped), 2 the fight has its verdict
f32 since        the share of a step the clock is past the newest frame (accumulator / SIM_STEP): draw at newest - 1 + since,
                 blending frames newest - 1 and newest (the page's one frame of latency, simhost.js)
f32 ms           the tick's own time in the sidecar
f32 simMs        of which stepping (stepSim and the recording's bookkeeping)
f32 recMs        of which writing the frames (the HRPL and wound encoders)
f32 rss          the sidecar's resident memory, MB
f64 time         world.time, s
u32 hash         sim.js worldHash now
u8  winner       the verdict (battleend.js judgeBattle): 0 none yet, 1 red, 2 blue, 3 a draw
str how          'last', 'collapsed', 'time' ('' none)
f64 verdictSince when the defeat was first called (s; 0 none)
i16 lock         orders.lock: the man the player is locked on (-1 none)
u16 fighters, each, the page's HUD numbers (main.js updateHud, healthbar.js):
  u8  state      0 up (or rising), 1 down, 2 out
  u8  flags      1 played, 2 panicked, 4 dazed, 8 reeling (stagger), 16 bleeding fast (maiming.js bleedingFast)
  u8  knockdowns
  f32 health     1 - ai.js hurtShare
  f32 healthDue  1 - ai.js hurtDueShare (the bar's ghost)
  f32 stamina
  f32 brain      concussion / physics.js concussionCapacity
  f32 blood      bloodLost / physics.js collapseAt()
  f32 fear, f32 adrenaline, f32 confidence (aiConfidence), f32 handSpeed (stats.lastHandSpeed, m/s)
```

### 0x8a player: the man played (LS4), before each status while one is played

What the follow camera (main.js followCamera's input to followcam.js) and the HUD (touch.js's buttons) read of him, from pad.mjs `state`:

```
u16 fighter      command.player
u8  flags        1 down (state not 'up'), 2 running (runMode), 4 moving (walking, or the stick or keys held with no lock), 8 locked on (foe
                 given), 16 walk mode, 32 crawling, 64 the guard held (orders.guard), 128 aiming at the body
u8  more         1 the art charged (weaponarts.js artPrimed), 2 the sidearm can be swapped, 4 he can jump (physics.js jumpNow), 8 he can step
                 out, 16 a tap of the guard is a deflect (physics/deflect.js deflectsWith)
f64 me[3]        his pelvis; in a jump's gather and flight its height is the jump's from (the hop seen, not followed)
f64 facing       his yaw
f64 velocity[2]  rootVelocity on the floor (x, z), m/s
f64 intent[2]    the way the stick or the keys ask him to go ((orders.stick ?? orders.keyStick).dir), NaN NaN for none
f64 foe[3]       the pelvis of the man locked on, NaN if none
str action       the special action F would do now (control.js contextAction), '' none
```

All in JS axes, the JS's own doubles.

### 0x8b banner: the fight's end as the page's banner says it (LS4), once, before the status that first has the verdict

Payload: JSON `{ winner, battle, kind, name, text }` (main.js 1499-1516): `winner` the verdict's ('red', 'blue'); `kind` how it ended, the
last ending event ('severed', 'killed', 'bledOut', 'drowned', 'knockout', 'stopped', 'pinned') of a man of the losing side ('knockout' if
none); `name` the winner's (or his team's); `text` the banner, `t('fight.wins')` in English: "Killed — Sir Hugh wins". A battle (more
than one man a side) has `battle: true` and no text (its summary is LS5's). The page shows it once its drama moment has played (LS3).

### 0x89 recording: the bout's own recording

Payload: JSON, sim.js `createRecorder(...).finish(world)`:
`{ version: 1, setup, steps, hash, stream: [{ o }, { a }, { s }, { h }...] }`. `replayRecording` fights it again headless, and
`node tools/replay.js <file>` does the same from a file. LS6's instant replay is made from it.
Beside sim.js's fields it holds `ticks` (slice P1b): the steps each tick made, in order. A battle is judged after a tick, so a battle's fight is
its steps and where its ticks fell; `node unity/Tools~/live/battle-check.mjs --replay <file>` fights it again on that schedule, each step
handed the view it was recorded with, and compares every hash.

### 0x8f error

Payload: UTF-8 text, an exception's stack. If it came from a start or a tick, that bout is over: its `recording` follows, as far as
it got. A tick with no bout is an error too.

## Order of packets

```
(load)   hello
start -> [recording of the bout before]  ready  header  {table*  events?  frame  wounds}(frame 0)  player?  status
tick  -> {table*  events?  frame  wounds?}(each step)  banner?  player?  status
stop  -> recording
```

## What LS1 leaves to later slices

- The page's pace (drama.js and hitfeel.js `fightPace`) and the drama moment: LS3 computes them here and multiplies them into the
  tick's seconds.
- Action results back (a side's charge arrow): LS5.
- A battle's hand-off of a fallen man (main.js keepHandOff) and the touch stick and attack pad (touch.js): later slices.
- Sound, and level mode's UI messages, are not carried.
