// The page's keyboard on the live world (slice B4a): unity/Tools~/live/pad.mjs, line for line (it is src/main.js's keydown 3166-3239, keyup
// 3250-3264, blur 3241-3249, boutCommand 1066-1091, floorAxes 1136-1141, KEYS 3122-3125 and command() 3148-3163, segmented('#modes') 2772-2786,
// and touch.js's buttons, written out over the source's own functions). Raw keys with their times on the player's clock, as Unity's Input
// System reads them, made into the step's command, the player's orders and his actions exactly as the page makes them from its key events.
// Its source: control.js (MOVE_KEYS, keyThrottle, breakRun, contextAction, lockCandidate, horseAction: Game/Control), sim.js (WALK_KEYS, the
// actions: Game/SimStep.cs), touch.js TOUCH.guardTap and command.js's order keys (HostSpec), moves.js MOVES (Tables.Moves), command.js
// canCommand and hasShot (AI/CommandFns), deflect.js deflectsWith, weaponarts.js artPrimed, physics.js opponentFor, sidearmSwapReady, jumpNow
// and point, body.js P. In a duel nobody commands, so the side's orders (H, Z, X, B, the digits, ', [ and ]) do nothing, as on the page; past
// canCommand they are sent: command.js chosenGroup (CommandFns.ChosenGroup) and finalChargeMade (FinalChargeFns.FinalChargeMade) are ported (B5),
// and OrderSide, ToggleFire, OrderFinalCharge and ChooseOrderGroup hand the step the actions order, fire, finalCharge and group (SimStep.ApplyAction).
using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    /// <summary>A key event (pad.mjs: `{ key, down, t }`): the page's key name (KeyboardEvent.key), pressed or let go, on the player's clock (s).</summary>
    public sealed class PadKey
    {
        public string Key;
        public bool Down;
        public double T;
    }

    /// <summary>The camera's view as Unity gives it, in JS axes: `{ eye: [x, z], at: [x, z], half }`.</summary>
    public sealed class PadView
    {
        public double[] Eye;
        public double[] At;
        public double Half;
    }

    /// <summary>pad.mjs state 296-317: what the follow camera and the HUD read of the man played.</summary>
    public sealed class PadState
    {
        public int Id;
        public double[] Me;
        public double Facing;
        public bool Down;
        public double[] Foe;
        public bool Running;
        public double[] Velocity;
        public bool Moving;
        public double[] Intent;
        public bool Walking;
        public bool Crawling;
        public bool Guard;
        public bool AimBody;
        public bool ArtPrimed;
        public bool SwapReady;
        public bool CanJump;
        public bool CanStepOut;
        public bool Deflects;
        public string Action;
    }

    /// <summary>
    /// The last aimed attack the pad asked for (a tap or click key, or an armed man's hand key): the move picked, its zone (head, body, legs), the
    /// screen's side it was asked on (-1 left, 0 middle, 1 right), its group (FightUiMove.Group) and the world time it was asked. Immutable; the
    /// viewer reads it in-process (HostPad.LastAsk), it is in no packet.
    /// </summary>
    public sealed class HostAsk
    {
        public readonly string Move;
        public readonly string Zone;
        public readonly int ScreenSide;
        public readonly string Group;
        public readonly double At;
        /// <summary>A quick second press (kit.js throwMove `again`, the 'combo' signal rather than 'tap'): the same place, or the same fan button, within FightUi.AgainWithin.</summary>
        public readonly bool Again;

        public HostAsk(string move, string zone, int screenSide, string group, double at, bool again = false)
        {
            Again = again;
            Move = move;
            Zone = zone;
            ScreenSide = screenSide;
            Group = group;
            At = at;
        }
    }

    /// <summary>pad.mjs command 278-285: the command's view, stick and walk from the keys.</summary>
    public sealed class PadCommand
    {
        public View View;
        public SimStick Stick;
        public SimWalk Walk;
    }

    /// <summary>The pad of one bout (pad.mjs createPad 93-320): the page's state between its key events, over the bout's world and orders.</summary>
    public sealed class HostPad
    {
        // main.js 3122-3125: punches on the right hand's home row, kicks and knees above and below, defences on the left hand; KeyOrder their
        // keys in order, KeyMove each one's move.
        private const string KeyOrder = "jkhuloinm,crqezxbyg";
        private const int KeyCount = 19;

        private static string KeyAt(int i) => KeyOrder.Substring(i, 1);

        private static string KeyMove(string key)
        {
            switch (key)
            {
                case "j": return "jab";
                case "k": return "cross";
                case "h": return "hook";
                case "u": return "uppercut";
                case "l": return "roundhouse";
                case "o": return "lowKick";
                case "i": return "teep";
                case "n": return "knee";
                case "m": return "elbow";
                case ",": return "upElbow";
                case "c": return "clinch";
                case "r": return "rush";
                case "q": return "roll";
                case "e": return "parry";
                case "z": return "leanBack";
                case "x": return "check";
                case "b": return "body";
                case "y": return "rHook";
                case "g": return "collarTie";
                default: return null;
            }
        }
        // main.js 3131, 3133
        private const string GuardKey = "t";
        private const string ArtKey = "p";
        // main.js 3134-3139: a move's name on a button.
        private static string Label(string move)
        {
            switch (move)
            {
                case "jab": return "Jab";
                case "cross": return "Cross";
                case "hook": return "Hook";
                case "uppercut": return "Upper";
                case "roundhouse": return "Kick";
                case "lowKick": return "Low kick";
                case "teep": return "Teep";
                case "knee": return "Knee";
                case "elbow": return "Elbow";
                case "upElbow": return "Up elbow";
                case "clinch": return "Clinch";
                case "rush": return "Charge";
                case "guard": return "Guard";
                case "slip": return "Slip";
                case "roll": return "Roll";
                case "parry": return "Parry";
                case "leanBack": return "Lean back";
                case "check": return "Check";
                case "stepBack": return "Step back";
                case "body": return "Body";
                case "shoot": return "Shot";
                case "rHook": return "Rear hook";
                case "collarTie": return "Collar tie";
                case "clubR": return "Club";
                case "clubL": return "Left club";
                case "swipeR": return "Swipe";
                case "swipeL": return "Left swipe";
                default: return null;
            }
        }

        // The keys a duel answers besides the attack keys (main.js keydown 3171-3217), in the words of their buttons: key, label, what.
        private const int OtherKeyCount = 11;

        private static void OtherKey(int i, out string key, out string label, out string what)
        {
            switch (i)
            {
                case 0: key = "w a s d"; label = "Move"; what = "move"; return;
                case 1: key = "shift"; label = "Run (held)"; what = "run"; return;
                case 2: key = GuardKey; label = "Guard (held); a tap dodges or deflects"; what = "guard"; return;
                case 3: key = "tab"; label = "Lock on"; what = "lock"; return;
                case 4: key = "e"; label = "Step out"; what = "stepOut"; return;
                case 5: key = " "; label = "Jump"; what = "jump"; return;
                case 6: key = "c"; label = "Crawl / stand"; what = "crawl"; return;
                case 7: key = "f"; label = "Special action"; what = "action"; return;
                case 8: key = ArtKey; label = "Weapon art"; what = "art"; return;
                case 9: key = "."; label = "Sidearm"; what = "swap"; return;
                default: key = "v"; label = "Walk mode"; what = "walk"; return;
            }
        }

        private readonly ControlPlay _k;
        private readonly World _world;
        private readonly ControlOrders _orders;
        private readonly Func<int?> _player;
        private readonly Action<SimAction, string> _act;
        private readonly OrderedSet<string> _fightKeys = new OrderedSet<string>();
        private readonly OrderedSet<string> _walkHeld = new OrderedSet<string>();
        private bool _walkRunning;
        private double? _runHeldSince;
        private bool _aimBody;
        private double? _guardKeyDown;
        private double[] _viewEye, _viewAhead, _viewAt, _viewRight, _viewLook;
        private double _viewHalf;
        private bool _hasView;

        /// <summary>
        /// The pad of a bout: <paramref name="player"/> the command's player now, <paramref name="act"/> an action applied and recorded (livesim.mjs
        /// act), handed the action and its JSON text (the page's action object, structuredClone'd into the recording).
        /// </summary>
        public HostPad(ControlPlay k, World world, ControlOrders orders, Func<int?> player, Action<SimAction, string> act)
        {
            _k = k;
            _world = world;
            _orders = orders;
            _player = player;
            _act = act;
        }

        public bool AimBody => _aimBody;

        /// <summary>A view was given (pad.mjs `engaged`: the command is then the pad's).</summary>
        public bool Engaged => _hasView;

        private Fighter Me()
        {
            int? id = _player();
            return id == null || id.Value < 0 || id.Value >= _world.Fighters.Count ? null : _world.Fighters[id.Value];
        }

        private MoveSpec Spec(string name) => name != null && _world.Tables.Moves.All.TryGetValue(name, out MoveSpec spec) ? spec : null;

        // ---- the actions, as the page builds them (their key order is the recording's) -----------------------------------------------------

        private void Act(string kind, int fighter, string move = null, string zone = null)
        {
            var j = new JsJson().Open().Value("kind", kind).Value("fighter", fighter);
            if (move != null) j.Value("move", move);
            if (zone != null) j.Value("zone", zone);
            _act(new SimAction { Kind = kind, Fighter = fighter, Move = move, Zone = zone }, j.Close().Text);
        }

        /// <summary>main.js setWalking 1149-1154: into walk mode, or back into the fight.</summary>
        private void SetWalking(bool on)
        {
            Fighter fighter = Me();
            if (fighter == null) return;
            _act(new SimAction { Kind = "walking", Fighter = fighter.Id, On = on }, new JsJson().Open().Value("kind", "walking").Value("fighter", fighter.Id).Value("on", on).Close().Text);
            if (!on) _walkHeld.Clear();
        }

        /// <summary>main.js command 3148-3163: a move from an attack key.</summary>
        private void Command(string name)
        {
            if (Me()?.Walking == true) SetWalking(false);
            if (Spec(name)?.Kind != "strike") ControlFns.BreakRun(_orders);
            if (name == "body")
            {
                _aimBody = !_aimBody;
                return;
            }
            MoveSpec spec = Spec(name);
            if (spec?.Kind == "strike")
            {
                string zone = Array.IndexOf(spec.Zones, "legs") >= 0 ? "legs" : _aimBody ? "body" : "head";
                Act("swing", Me().Id, name, zone);
            }
            else Act("perform", Me().Id, name);
        }

        /// <summary>touch.js toggleLock 457-472: on the man he is on (opponentFor off a stage), else the nearest; or off.</summary>
        private void ToggleLock()
        {
            if (_orders.Lock != null)
            {
                _orders.Lock = null;
                return;
            }
            Fighter fighter = Me();
            Fighter target = ControlFns.LockCandidate(_k.C, _world, fighter, Arms.OpponentFor(_world, fighter));
            if (target == null) return;
            _orders.Lock = target.Id;
        }

        private static bool TakenFirst(ControlTables c, string key)
        {
            switch (key)
            {
                case "v": case "c": case "e": case " ": case "shift": case GuardKey: case "tab": case "f": case ".": case "/": case ArtKey: case "g": case "[": case "]":
                    return true;
            }
            if (key == HostSpec.FireOrderKey || key == HostSpec.FinalChargeKey || c.MoveKeys.ContainsKey(key)) return true;
            return OrderKind(key) != null;
        }

        /// <summary>main.js 3127: the side's orders by their keys (command.js COMMAND_ORDERS).</summary>
        private static string OrderKind(string key)
        {
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) if (HostSpec.CommandOrderKey(i) == key) return HostSpec.CommandOrderKind(i);
            return null;
        }

        /// <summary>main.js keydown 3166-3239 (its `typing` and `press.repeat` filters are Unity's: a key comes once, on its press).</summary>
        private void KeyDown(string key, double t)
        {
            // (duel-feel) A blow asked for by a key that is still down counts as pressed until the key comes up (ControlRequest.Held).
            int asked = _orders.Requests.Count;
            KeyPressed(key, t);
            if (_orders.Requests.Count > asked && _orders.Requests.Count > 0)
            {
                ControlRequest request = _orders.Requests[_orders.Requests.Count - 1];
                request.Held = true;
                request.HeldBy = key;
            }
        }

        /// <summary>(duel-feel) The blows asked for by `key` (every key's, null) are no longer held: the key is up.</summary>
        private void LetGo(string key)
        {
            for (int i = 0; i < _orders.Requests.Count; i++)
            {
                ControlRequest request = _orders.Requests[i];
                if (request.Held && (key == null || request.HeldBy == key)) request.Held = false;
            }
        }

        private void KeyPressed(string key, double t)
        {
            Fighter fighter = Me();
            if (fighter == null) return;
            if (key == "v")
            {
                SetWalking(fighter.Walking != true);
                return;
            }
            // C: down on his knees to crawl, or up (touch.js pressCrawl 443-452: through the action, recorded).
            if (key == "c")
            {
                Act("crawl", fighter.Id);
                return;
            }
            // E: step out of the blow's way (touch.js askStepOut 431-434).
            if (key == "e")
            {
                _orders.StepOut = true;
                return;
            }
            // Space: a jump (touch.js askJump 437-440).
            if (key == " ")
            {
                _orders.Jump = true;
                return;
            }
            if (fighter.Walking == true)
            {
                if (key == "shift" && !_walkRunning) { _walkRunning = true; _runHeldSince = t; }
                if (SimStep.WalkKey(key) != null)
                {
                    _walkHeld.Add(key);
                    return;
                }
            }
            if (key == "shift" && !_walkRunning) { _walkRunning = true; _runHeldSince = t; }
            if (_k.C.MoveKeys.ContainsKey(key)) _fightKeys.Add(key);
            else if (key == GuardKey)
            {
                // Held, the guard stays up; tapped, a dodge (as the Guard button).
                _orders.Guard = true;
                _guardKeyDown = t;
            }
            else if (key == "tab") ToggleLock();
            else if (key == "f")
            {
                string action = ControlFns.ContextAction(_k, _world, fighter);
                if (!string.IsNullOrEmpty(action)) (_orders.Actions ?? (_orders.Actions = new List<string>())).Add(action);
            }
            else if (key == ".")
            {
                // touch.js 695 swapWeapon, askKit 413-419.
                if (Hands.SidearmSwapReady(_world.Tables, fighter)) (_orders.Actions ?? (_orders.Actions = new List<string>())).Add("swapWeapon");
            }
            else if (key == "/")
            {
                string name = ControlFns.HorseAction(_world, fighter);
                if (!string.IsNullOrEmpty(name)) (_orders.Actions ?? (_orders.Actions = new List<string>())).Add(name);
            }
            else if (key == ArtKey)
            {
                // touch.js askArt 422-428: if it is charged.
                if (WeaponArtsFns.ArtPrimed(_k.Arts, _world.Tables, fighter)) (_orders.Actions ?? (_orders.Actions = new List<string>())).Add("art");
            }
            else if (key == "g")
            {
                // (the formations opened or closed on the order bar: the page's UI, touch.js toggleFormation; nothing reaches the world)
            }
            else if (key == HostSpec.FireOrderKey) ToggleFire();
            else if (key == HostSpec.FinalChargeKey && CanFinalCharge(fighter)) OrderFinalCharge();
            else if (OrderKind(key) != null) OrderSide(OrderKind(key));
            else if (key == "[" || key == "]") ChooseOrderGroup(key == "]" ? 1 : -1);
            else if (key.StartsWith(OrderPrefix, StringComparison.Ordinal)) OrderPlaced(key.Substring(OrderPrefix.Length));
            else if (key.StartsWith(ClickPrefix, StringComparison.Ordinal)) Click(key);
            else if (key.StartsWith(AskPrefix, StringComparison.Ordinal)) AskMove(key.Substring(AskPrefix.Length), false);
            else if (key.StartsWith(AskAgainPrefix, StringComparison.Ordinal)) AskMove(key.Substring(AskAgainPrefix.Length), true);
            else if (key == ShoveKey) Shove(fighter, null);
            else if (key.StartsWith(ShovePrefix, StringComparison.Ordinal)) Shove(fighter, ParseRay(key.Substring(ShovePrefix.Length)));
            else if (KeyMove(key) != null && !ArmedKey(fighter, key)) Command(KeyMove(key));
        }

        // ---- the armed man's attack keys and the mouse's click (P-INPUT) -------------------------------------------------------------------
        //
        // The page's attack keys (KEYS, main.js 3122) are the fists' and the kicks'; its weapon's blows are thrown by a tap on the man (touch.js, fightui
        // target.js strikeAt), which picks the move of his style that answers the place tapped (FightUi.Target) and asks for it (kit.js throwMove: a
        // request on the orders). A man with a weapon in his hands asks for his weapon's blows on the hand keys the same way: J a thrust at his body, K a
        // cut from above at his head, U a cut at his head from his right and Y one from his left (the screen's sides); the kicks, the knees and the
        // elbows stay theirs. A click of the mouse is the page's tap: the viewer sends the place it landed as a key `click-<zone>-<l|m|r>`.

        private const string OrderPrefix = "order-";

        /// <summary>
        /// The key of an order given with its own way and place, as the screen's order wheel sends one drawn on the ground: `order-line@dx,dz,x,z` (the sim's axes). The page has
        /// no such order: there a shape stands about the man who gives it and faces the way he looks, which is what the order's own key still does.
        /// </summary>
        public static string OrderKey(string kind, double dx, double dz, double x, double z) =>
            OrderPrefix + kind + "@" + Js.NumberToString(dx) + "," + Js.NumberToString(dz) + "," + Js.NumberToString(x) + "," + Js.NumberToString(z);

        private void OrderPlaced(string text)
        {
            int at = text.IndexOf('@');
            if (at <= 0) return;
            string kind = text.Substring(0, at);
            string[] parts = text.Substring(at + 1).Split(',');
            if (parts.Length != 4) return;
            var n = new double[4];
            for (int i = 0; i < 4; i++)
            {
                try { n[i] = Js.ParseNumber(parts[i]); }
                catch (FormatException) { return; }
                if (double.IsNaN(n[i]) || double.IsInfinity(n[i])) return;
            }
            Fighter fighter = Me();
            if (!CanCommand(fighter) || Array.IndexOf(_k.Ai.Command.OrderShapes, kind) < 0) return;
            string group = CommandFns.ChosenGroup(_k.Ai, _world, fighter);
            var dir = new[] { n[0], n[1] };
            var place = new[] { n[2], n[3] };
            _act(new SimAction { Kind = "order", Fighter = fighter.Id, Order = kind, Dir = dir, At = place, Group = group },
                new JsJson().Open().Value("kind", "order").Value("fighter", fighter.Id).Value("order", kind).Value("dir", dir).Value("at", place).Value("group", group).Close().Text);
        }

        private const string ClickPrefix = "click-";
        private const string AskPrefix = "ask-";
        private const string AskAgainPrefix = "askagain-";

        /// <summary>The key a press held sends (touch.js: a hold is `orders.holds.push(aim)`): a man down near is held down, else a shove (control.js pressHeld).</summary>
        public const string ShoveKey = "shove";

        /// <summary>A press held with the finger's ray: `shove@ox,oy,oz,dx,dy,dz` (the ray the camera casts through the touch, touch.js hooks.ray; invariant numbers).</summary>
        public const string ShovePrefix = "shove@";

        /// <summary>touch.js TOUCH.manWithin: a man is pressed if the finger's ray passes this near his body (m).</summary>
        private const double ShoveManWithin = 0.35;

        /// <summary>touch.js TOUCH.airReach: with no man to press, the air this share of his reach before him.</summary>
        private const double ShoveAirReach = 0.9;

        /// <summary>The name of the key that asks for the move <paramref name="move"/> by name (the Buttons fan's: kit.js throwMove). Keys are lower-cased on the way, so it is matched without case.</summary>
        public static string AskKey(string move) => AskPrefix + move;

        /// <summary>The key of a fan button pressed again within FightUi.AgainWithin of its last press (buttons.js pressButton `again`: kit.js signals 'combo', not 'tap').</summary>
        public static string AskAgainKey(string move) => AskAgainPrefix + move;

        /// <summary>
        /// A man with a weapon strikes with it on the hand keys (J K U Y). Off, the keys are the page's table as it is, which the recorded key logs (the
        /// sidecar's sessions, started as a named fight) were made with and must replay to: LiveHost turns it on for a game's start (an `entry`).
        /// </summary>
        public bool WeaponKeys;

        /// <summary>The name of the key a click on <paramref name="zone"/> (head, body, legs) and the screen's <paramref name="side"/> (-1, 0, 1) goes out under.</summary>
        public static string ClickKey(string zone, int side) => ClickPrefix + zone + (side < 0 ? "-l" : side > 0 ? "-r" : "-m");

        /// <summary>A man's strike under way: the move's name (JS `fighter.punch.type` when `punch.spec.kind === 'strike'`), else null.</summary>
        public static string StrikeOf(Fighter fighter)
        {
            Punch punch = fighter.Punch;
            return punch != null && punch.Spec != null && punch.Spec.Kind == "strike" ? punch.TypeValue : null;
        }

        /// <summary>The last attack asked for (null: none yet). Set whole in Ask, so another thread reads a complete one.</summary>
        public HostAsk LastAsk { get; private set; }

        private string _askZone;
        private int _askSide, _askAgain;
        private double _askAt;
        private string _strikesStyle;
        private List<FightUiMove> _strikes, _styleMoves;

        /// <summary>The played man's style's moves as the controls list them (logic.js fightUiMoves; every kind, in the pad's order); empty with nobody played. Cached by style.</summary>
        public List<FightUiMove> StyleMoves()
        {
            Fighter fighter = Me();
            if (fighter == null) return new List<FightUiMove>();
            if (_styleMoves == null || _strikesStyle != fighter.Style)
            {
                _strikesStyle = fighter.Style;
                _styleMoves = FightUi.Moves(_k.C, _world.Tables, fighter.Style);
                _strikes = new List<FightUiMove>();
                for (int i = 0; i < _styleMoves.Count; i++) if (Spec(_styleMoves[i].Move)?.Kind == "strike") _strikes.Add(_styleMoves[i]);
            }
            return _styleMoves;
        }

        /// <summary>The place an armed man's hand key asks for: its zone and the screen's side (false: the key is the page's own).</summary>
        private static bool PlaceOfKey(string key, out string zone, out int side)
        {
            zone = null;
            side = 0;
            switch (key)
            {
                case "j": zone = "body"; return true;
                case "k": zone = "head"; return true;
                case "u": zone = "head"; side = 1; return true;
                case "y": zone = "head"; side = -1; return true;
                default: return false;
            }
        }

        /// <summary>An attack key of a man with a weapon in his hands, asked as a tap on his man is (true if it was asked).</summary>
        private bool ArmedKey(Fighter fighter, string key)
        {
            if (!WeaponKeys || fighter.Weapon == null || !fighter.Weapon.Held) return false;
            return PlaceOfKey(key, out string zone, out int side) && Ask(zone, side);
        }

        private void Click(string key)
        {
            string[] parts = key.Split('-');
            if (parts.Length != 3 || !FightParts.Has(parts[1])) return;
            Ask(parts[1], parts[2] == "l" ? -1 : parts[2] == "r" ? 1 : 0);
        }

        /// <summary>fightui/kit.js viewSign: 1 if his +z side, his left, is on the screen's right (he faces the view), -1 if on its left (the view behind him: SimSpace), as it is side-on.</summary>
        private double ViewSign(Fighter fighter)
        {
            if (!_hasView) return -SimSpace.Side;
            double across = JsMath.Sin(fighter.Yaw) * _viewRight[0] + JsMath.Cos(fighter.Yaw) * _viewRight[1];
            return Math.Abs(across) < 0.05 ? -SimSpace.Side : across < 0 ? -1 : 1;
        }

        /// <summary>fightui/target.js strikeAt over kit.js throwMove: a tap on a zone of his man, on a side of the screen: the style's best move for it, asked for.</summary>
        private bool Ask(string zone, int screenSide)
        {
            Fighter fighter = Me();
            if (fighter == null) return false;
            StyleMoves();
            double now = _world.Time;
            int again = _askZone == zone && _askSide == screenSide && now - _askAt < FightUi.AgainWithin ? _askAgain + 1 : 0;
            FightUiPick pick = FightUi.Target(_strikes, zone, screenSide * ViewSign(fighter), again);
            if (pick == null) return false;
            _askZone = zone;
            _askSide = screenSide;
            _askAt = now;
            _askAgain = again;
            string group = null;
            for (int i = 0; i < _strikes.Count; i++) if (_strikes[i].Move == pick.Move) { group = _strikes[i].Group; break; }
            Throw(fighter, pick.Move, pick.Zone, screenSide, group, now, again > 0);
            return true;
        }

        private void Throw(Fighter fighter, string move, string zone, int screenSide, string group, double now, bool again = false)
        {
            LastAsk = new HostAsk(move, zone, screenSide, group, now, again);
            if (fighter.Walking == true) SetWalking(false);
            _orders.Requests.Add(new ControlRequest { Move = move, Zone = zone, Strength = "quick", At = now });
        }

        /// <summary>
        /// fightui/buttons.js pressButton over kit.js throwMove: the move <paramref name="name"/> (of the style's list, any case) asked for at the zone its own
        /// height on the pad goes at (fightUiZoneOf), from the side of the screen it comes from (screenSide). False if his style has no such move.
        /// </summary>
        private bool AskMove(string name, bool again)
        {
            Fighter fighter = Me();
            if (fighter == null) return false;
            List<FightUiMove> moves = StyleMoves();
            for (int i = 0; i < moves.Count; i++)
            {
                if (!string.Equals(moves[i].Move, name, StringComparison.OrdinalIgnoreCase)) continue;
                double across = moves[i].Side * ViewSign(fighter);
                int side = across < -0.5 ? -1 : across > 0.5 ? 1 : 0;
                Throw(fighter, moves[i].Move, FightUi.ZoneOf(moves[i]), side, moves[i].Group, _world.Time, again);
                _askZone = null;
                return true;
            }
            return false;
        }

        /// <summary>
        /// touch.js handle 'hold': a press held pushes its aim on `orders.holds`, which control.js pressHeld takes: a man down near it is held down, else a
        /// shove. The page aims it along the finger's ray, on the man it passes by, else in the air before him; with no ray here it is on the man he faces
        /// (the lock, else his opponent: the chest, as pressHeld's shove goes into it), else the air before him within his reach (TOUCH.airReach), the way the view looks.
        /// </summary>
        /// <summary>Where the last press held was aimed (the point pushed on `orders.holds`), null before any; the viewer and the tests read it, it is in no packet.</summary>
        public double[] LastShove { get; private set; }

        private bool Shove(Fighter fighter, double[][] ray)
        {
            double[] at = null;
            if (ray != null) at = AimAt(fighter, ray[0], ray[1]);
            if (at == null)
            {
                Fighter locked = _orders.Lock != null && _orders.Lock.Value >= 0 && _orders.Lock.Value < _world.Fighters.Count ? _world.Fighters[_orders.Lock.Value] : null;
                Fighter foe = locked != null && IntentFns.InFight(locked) ? locked : Arms.OpponentFor(_world, fighter);
                if (foe != null && foe != fighter) at = V3.Lerp(Fighters.Point(foe.X, P.Pelvis), Fighters.Point(foe.X, P.Head), 0.6);
                else if (_hasView)
                {
                    double[] hips = Fighters.Point(fighter.X, P.Pelvis);
                    double radius = Wounding.ReachOf(fighter) * ShoveAirReach;
                    at = new[] { hips[0] + _viewAhead[0] * radius, hips[1], hips[2] + _viewAhead[1] * radius };
                }
            }
            if (at == null) return false;
            LastShove = at;
            (_orders.Holds ?? (_orders.Holds = new List<double[]>())).Add(at);
            return true;
        }

        /// <summary>The ray of a shove key (origin then direction, six numbers); null if it is not one.</summary>
        private static double[][] ParseRay(string text)
        {
            string[] parts = text.Split(',');
            if (parts.Length != 6) return null;
            double[] n = new double[6];
            for (int i = 0; i < 6; i++)
            {
                string part = parts[i];
                if (part.Length == 0) return null;
                for (int c = 0; c < part.Length; c++)
                    if (!(part[c] >= '0' && part[c] <= '9') && part[c] != '-' && part[c] != '+' && part[c] != '.' && part[c] != 'e') return null;
                try { n[i] = Js.ParseNumber(part); }
                catch (FormatException) { return null; }
                if (double.IsNaN(n[i]) || double.IsInfinity(n[i])) return null;
            }
            return new[] { new[] { n[0], n[1], n[2] }, new[] { n[3], n[4], n[5] } };
        }

        /// <summary>
        /// touch.js aimAt: the place in the world a point on the screen means (its line of sight, `origin` + t * `dir`): on a man if the line passes within
        /// ShoveManWithin of his body (pelvis to head), else in the air at striking distance before the player, where the line of sight crosses it.
        /// </summary>
        private double[] AimAt(Fighter me, double[] origin, double[] dir)
        {
            double[] best = null;
            double bestDistance = ShoveManWithin;
            for (int i = 0; i < _world.Fighters.Count; i++)
            {
                Fighter other = _world.Fighters[i];
                if (other == me || !IntentFns.InFight(other)) continue;
                double distance = RayToSegment(origin, dir, Fighters.Point(other.X, P.Pelvis), Fighters.Point(other.X, P.Head), out double[] onSegment);
                if (distance < bestDistance) { bestDistance = distance; best = onSegment; }
            }
            if (best != null) return best;
            double[] hips = Fighters.Point(me.X, P.Pelvis);
            double radius = Wounding.ReachOf(me) * ShoveAirReach;
            double flatLength = Js.Or(JsMath.Hypot(dir[0], dir[2]), 1e-6);
            double ux = dir[0] / flatLength, uz = dir[2] / flatLength;
            double along = (hips[0] - origin[0]) * ux + (hips[2] - origin[2]) * uz;
            double across = JsMath.Hypot(origin[0] + ux * along - hips[0], origin[2] + uz * along - hips[2]);
            double beyond = JsMath.Sqrt(Js.Max(0, radius * radius - across * across));
            double run = Js.Max(0, along + beyond) / flatLength;
            double[] at = { origin[0] + dir[0] * run, origin[1] + dir[1] * run, origin[2] + dir[2] * run };
            // A press off past the edge of his reach is still within it.
            double offX = at[0] - hips[0], offZ = at[2] - hips[2];
            double offLength = Js.Or(JsMath.Hypot(offX, offZ), 1);
            double scale = Js.Min(1, radius / offLength);
            double top = me.X[P.Head * 3 + 1] + 0.1;
            return new[] { hips[0] + offX * scale, Js.Max(0.15, Js.Min(top, at[1])), hips[2] + offZ * scale };
        }

        /// <summary>touch.js rayToSegment: the nearest approach of a line of sight (t >= 0) to a segment a-b: how far, and the point on the segment.</summary>
        private static double RayToSegment(double[] origin, double[] u, double[] a, double[] b, out double[] onSegment)
        {
            double[] v = V3.Sub(b, a), w = V3.Sub(origin, a);
            double uu = V3.Dot(u, u), uv = V3.Dot(u, v), vv = Js.Or(V3.Dot(v, v), 1e-9), uw = V3.Dot(u, w), vw = V3.Dot(v, w);
            double denominator = uu * vv - uv * uv;
            double s = denominator > 1e-9 ? (uv * vw - vv * uw) / denominator : 0;
            s = Js.Max(0, s);
            double t = Js.Max(0, Js.Min(1, (vw + s * uv) / vv));
            double[] onRay = V3.Add(origin, V3.Scale(u, s));
            onSegment = V3.Add(a, V3.Scale(v, t));
            return JsMath.Hypot(onRay[0] - onSegment[0], onRay[1] - onSegment[1], onRay[2] - onSegment[2]);
        }

        private bool CanCommand(Fighter fighter) => CommandFns.CanCommand(_k.Ai, _world, fighter);

        /// <summary>command.js:669 canFinalCharge: he commands his side and its last charge is not made (B5r: CommandFns.CanFinalCharge).</summary>
        private bool CanFinalCharge(Fighter by) => CommandFns.CanFinalCharge(_k.Ai, _world, by);

        /// <summary>main.js chooseOrderGroup 455-459.</summary>
        private void ChooseOrderGroup(int step)
        {
            Fighter fighter = Me();
            if (!CanCommand(fighter)) return;
            _act(new SimAction { Kind = "group", Fighter = fighter.Id, StepBy = step }, new JsJson().Open().Value("kind", "group").Value("fighter", fighter.Id).Value("step", step).Close().Text);
        }

        /// <summary>
        /// main.js orderSide 462-474 (pad.mjs:199): an order to his side (the arm chosen, command.js chosenGroup); a charge goes the way the camera
        /// looks (`view.ahead`), or at the man he is locked on. No view and no lock: nothing.
        /// </summary>
        private void OrderSide(string kind)
        {
            Fighter fighter = Me();
            if (!CanCommand(fighter)) return;
            Fighter locked = _orders.Lock != null && _orders.Lock.Value >= 0 && _orders.Lock.Value < _world.Fighters.Count ? _world.Fighters[_orders.Lock.Value] : null;
            double[] dir = locked != null
                ? new[] { locked.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], locked.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2] }
                : _hasView ? (double[])_viewAhead.Clone() : null;
            if (dir == null) return;
            string group = CommandFns.ChosenGroup(_k.Ai, _world, fighter);
            _act(new SimAction { Kind = "order", Fighter = fighter.Id, Order = kind, Dir = dir, Group = group },
                new JsJson().Open().Value("kind", "order").Value("fighter", fighter.Id).Value("order", kind).Value("dir", dir).Value("group", group).Close().Text);
        }

        /// <summary>main.js toggleFire 477-481.</summary>
        private void ToggleFire()
        {
            Fighter fighter = Me();
            if (!CanCommand(fighter) || !CommandFns.HasShot(_world, fighter)) return;
            bool hold = !CommandFns.HoldingFire(_world, fighter.Corner);
            _act(new SimAction { Kind = "fire", Fighter = fighter.Id, Hold = hold }, new JsJson().Open().Value("kind", "fire").Value("fighter", fighter.Id).Value("hold", hold).Close().Text);
        }

        /// <summary>main.js orderFinalCharge 484-488.</summary>
        private void OrderFinalCharge()
        {
            Fighter fighter = Me();
            if (!CanFinalCharge(fighter)) return;
            Act("finalCharge", fighter.Id);
        }

        /// <summary>main.js keyup 3250-3264.</summary>
        private void KeyUp(string key, double t)
        {
            LetGo(key);
            _walkHeld.Remove(key);
            _fightKeys.Remove(key);
            if (key == "shift") _walkRunning = false;
            if (key == GuardKey)
            {
                _orders.Guard = false;
                // (With a weapon in hand the guard is the deflect, physics/deflect.js: a tap is a deflect, not a dodge.)
                Fighter fighter = Me();
                if (_guardKeyDown != null && t - _guardKeyDown.Value < HostSpec.GuardTap && fighter != null && !Deflect.DeflectsWith(fighter)) (_orders.Evasions ?? (_orders.Evasions = new List<double>())).Add(1);
                _guardKeyDown = null;
            }
        }

        /// <summary>One key event { key, down, t } (its name lower-cased as the page's).</summary>
        public void Key(PadKey e)
        {
            string name = e.Key.ToLowerInvariant();
            if (e.Down) KeyDown(name, e.T);
            else KeyUp(name, e.T);
        }

        /// <summary>main.js's window blur 3241-3249: every held key and button let go.</summary>
        public void Blur()
        {
            _walkHeld.Clear();
            _fightKeys.Clear();
            // (duel-feel) And what was asked for and not yet made is forgotten with them: a blow asked for (a key held counts as pressed, and the
            // key is no longer his: the window lost the focus, the pad was pulled out) must not be made when he comes back, nor a guard owed.
            _orders.Requests.Clear();
            _orders.GuardOwed = null;
            _walkRunning = false;
            Fighter fighter = Me();
            if (fighter != null) Act("stop", fighter.Id);
            _orders.KeyStick = null;
            _orders.Guard = false;
            _guardKeyDown = null;
        }

        /// <summary>
        /// Watch or Play switched (main.js segmented('#modes') 2772-2786): walk mode left, the orders new (<paramref name="renew"/>: the orders made
        /// to read as newOrders()), the movement keys let go, the side's orders taken back.
        /// </summary>
        /// <param name="wake">The man played fell and the player wakes as this one (main.js keepHandOff): the side's orders are not taken back (the fallen giver's lapse of themselves, and its shot still holds its fire).</param>
        public void Mode(Action<int?> setPlayer, int? player, Action renew, bool wake = false)
        {
            if (Me()?.Walking == true) SetWalking(false);
            setPlayer(player);
            renew();
            _fightKeys.Clear();
            if (!wake) _act(new SimAction { Kind = "clearOrders" }, "{\"kind\":\"clearOrders\"}");
            // (a side whose general has fallen is not silenced for good: the man played now takes the command, where nobody holds it)
            Fighter now = Me();
            if (now != null && AiFns.BattleModeOf(_world) && _world.Commanders != null && _world.Commanders.TryGetValue(now.Corner, out double? held) && held == null) Act("inherit", now.Id);
        }

        /// <summary>
        /// The touch stick (touch.js handle 224-231): a throw of (dx, dy) on the screen (right, down) at <paramref name="amount"/> (0..1) is
        /// `orders.stick = amount > 0 ? { dir: floorWay(dx, dy), amount } : null`; floorWay (touch.js:204) is right * dx - ahead * dy, made a unit,
        /// of the camera's floor axes. Control then paces it (stickPace, walkPace, runShare) as for any stick. With no view yet there are no axes:
        /// nothing is taken.
        /// </summary>
        public void Touch(double dx, double dy, double amount)
        {
            if (!_hasView) return;
            if (!(amount > 0)) { _orders.Stick = null; return; }
            double wx = _viewRight[0] * dx - _viewAhead[0] * dy, wz = _viewRight[1] * dx - _viewAhead[1] * dy;
            double length = Js.Or(JsMath.Hypot(wx, wz), 1);
            _orders.Stick = new ControlStickInput { Dir = new[] { wx / length, wz / length }, Amount = amount };
        }

        /// <summary>The camera's view now (Unity's, in JS axes); its ahead made as main.js floorAxes makes it.</summary>
        public void SetView(PadView given)
        {
            double[] look = { given.At[0] - given.Eye[0], given.At[1] - given.Eye[1] };
            double length = Js.Or(JsMath.Hypot(look[0], look[1]), 1);
            double[] ahead = { look[0] / length, look[1] / length };
            _viewEye = (double[])given.Eye.Clone();
            _viewAhead = ahead;
            _viewHalf = given.Half;
            _viewAt = (double[])given.At.Clone();
            _viewRight = new[] { SimSpace.Side * ahead[1], -SimSpace.Side * ahead[0] };
            _viewLook = look;
            _hasView = true;
        }

        /// <summary>The camera's view as the command carries it (null: none placed yet); a watched battle's too.</summary>
        public View ViewNow() =>
            !_hasView ? null : new View { Eye = (double[])_viewEye.Clone(), Ahead = (double[])_viewAhead.Clone(), Half = _viewHalf, At = (double[])_viewAt.Clone() };

        /// <summary>The command's fields from the keys (main.js boutCommand 1066-1091, with a man played); null with no view or nobody played.</summary>
        public PadCommand CommandNow(double realNow)
        {
            if (!_hasView || Me() == null) return null;
            View view = ViewNow();
            var keys = new List<string>();
            foreach (string key in _fightKeys) keys.Add(key); // js-for-of ([...fightKeys]: a copy)
            var walk = new List<string>();
            foreach (string key in _walkHeld) walk.Add(key); // js-for-of
            return new PadCommand
            {
                View = view,
                Stick = new SimStick { Keys = keys, Ahead = (double[])_viewAhead.Clone(), Right = (double[])_viewRight.Clone(), Running = _walkRunning, Throttle = ControlFns.KeyThrottle(_k.C, realNow - (_runHeldSince ?? realNow)) },
                Walk = new SimWalk
                {
                    Keys = walk, Look = (double[])_viewLook.Clone(), Running = _walkRunning,
                    // (a stick thrown while he walks with his steel up: its way and its pace; none from the keys alone, as ever)
                    Stick = _orders.Stick != null && Me().Walking == true && _orders.Stick.Amount >= _k.C.Control.Stick.DeadZone ? (double[])_orders.Stick.Dir.Clone() : null,
                    Pace = _orders.Stick != null && Me().Walking == true && _orders.Stick.Amount >= _k.C.Control.Stick.DeadZone && !_walkRunning ? ControlFns.WalkPace(_k.C, _world, Me(), _orders.Stick.Amount) : (double?)null,
                },
            };
        }

        /// <summary>What the follow camera and the HUD read of the man played (main.js followCamera 1894-1913, touch.js update 553-597); null with nobody played.</summary>
        public PadState State()
        {
            Fighter fighter = Me();
            if (fighter == null) return null;
            Fighter locked = _orders.Lock != null && _orders.Lock.Value >= 0 && _orders.Lock.Value < _world.Fighters.Count ? _world.Fighters[_orders.Lock.Value] : null;
            ControlStickInput stick = _orders.Stick ?? _orders.KeyStick;
            // (In a jump's gather and flight the view keeps the height he jumped from: the hop is seen, not followed.)
            double[] me = fighter.Jump != null && fighter.Jump.Phase != "land"
                ? new[] { fighter.X[P.Pelvis * 3], fighter.Jump.From, fighter.X[P.Pelvis * 3 + 2] }
                : Fighters.Point(fighter.X, P.Pelvis);
            return new PadState
            {
                Id = fighter.Id,
                Me = me,
                Facing = fighter.Yaw,
                Down = fighter.State != "up",
                Foe = locked != null ? Fighters.Point(locked.X, P.Pelvis) : null,
                Running = fighter.RunMode == true,
                Velocity = new[] { fighter.RootVelocity[0], fighter.RootVelocity[1] },
                Moving = fighter.Walking == true || ((_orders.Stick != null || _orders.KeyStick != null) && _orders.Lock == null),
                Intent = stick?.Dir,
                Walking = fighter.Walking == true,
                Crawling = fighter.Crawling == true,
                Guard = _orders.Guard,
                AimBody = _aimBody,
                ArtPrimed = WeaponArtsFns.ArtPrimed(_k.Arts, _world.Tables, fighter),
                SwapReady = Hands.SidearmSwapReady(_world.Tables, fighter),
                CanJump = !JsTruth.Of(Feet.JumpNow(_world, fighter).Blocked),
                CanStepOut = !(fighter.State != "up" || fighter.Mount != null || (fighter.Committed ?? 0) > 0),
                Deflects = Deflect.DeflectsWith(fighter),
                Action = ControlFns.ContextAction(_k, _world, fighter) ?? "",
            };
        }

        // ---- the key map (pad.mjs keyMap 82-86, takenFirst 67-72, moveLabel 75-79) ---------------------------------------------------------

        /// <summary>A move's name on a button (main.js moveLabel 3142-3146).</summary>
        private static string MoveLabel(string name)
        {
            string label = Label(name);
            if (label != null) return label;
            string words = "";
            for (int i = 0; i < name.Length; i++) words += (name[i] >= 'A' && name[i] <= 'Z' ? " " : "") + name[i];
            string lower = words.ToLowerInvariant();
            return lower.Substring(0, 1).ToUpperInvariant() + lower.Substring(1);
        }

        /// <summary>The keys the page answers, for the HUD (livesim.mjs's hello): `JSON.stringify(keyMap())`.</summary>
        public static string KeyMapJson(ControlTables c, Tables t)
        {
            var j = new JsJson().Open();
            j.Key("attacks").OpenArray();
            for (int i = 0; i < KeyCount; i++)
            {
                string key = KeyAt(i);
                string move = KeyMove(key);
                if (TakenFirst(c, key)) continue;
                string kind = t.Moves.All.TryGetValue(move, out MoveSpec spec) && spec.Kind != null ? spec.Kind : move == "body" ? "aim" : "";
                j.Open().Value("key", key).Value("move", move).Value("label", MoveLabel(move)).Value("kind", kind).Close();
            }
            j.CloseArray();
            j.Key("others").OpenArray();
            for (int i = 0; i < OtherKeyCount; i++)
            {
                OtherKey(i, out string key, out string label, out string what);
                j.Open().Value("key", key).Value("label", label).Value("what", what).Close();
            }
            j.CloseArray();
            return j.Value("guardTap", HostSpec.GuardTap).Close().Text;
        }
    }
}
