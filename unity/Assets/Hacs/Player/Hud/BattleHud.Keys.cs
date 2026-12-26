using System;
using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using PadKey = Hacs.Menu.PadKey;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Hacs.Player
{
    /// <summary>
    /// The player's hands: the keyboard through the player's own keys (<see cref="KeyBook"/>) into the page's, and the gamepad. A pad's stick is the touch stick's throw
    /// (LiveKeys.Stick: walking to running by how far it is pushed), its buttons the page's keys, its four faces the four places a blow can come from, asked as a click on the man
    /// is. Both feed the one queue the sim reads (LiveKeys), so a fight played with a pad is recorded and replayed as any other.
    /// </summary>
    public sealed partial class BattleHud
    {
        private static KeyBook _book;

        /// <summary>The player's keys.</summary>
        public static KeyBook Book => _book ??= KeyBook.Load(PlayerPrefs.GetString(PrefKeys.Keys, ""));

        /// <summary>The keys as changed, kept.</summary>
        public static void KeepBook() => PlayerPrefs.SetString(PrefKeys.Keys, Book.Save());

        /// <summary>The last hand used was a pad's (the caps are its buttons' pictures).</summary>
        private static bool _onPad => PadDevice.Using;

        /// <summary>The cap for an action beside a word: the pad's button drawn, or the key on its cap.</summary>
        private void AddCap(VisualElement row, string id)
        {
            if (!_onPad) { HudKit.Text(row, "cap", id == "strike" ? W("hint.click") : KeyBook.Cap(Book.KeyOf(id), _lang)); return; }
            if (id != "strike") { row.Add(new PadGlyph(PadDevice.Book.KeyOf(id), PadDevice.Family)); return; }
            foreach (string way in new[] { "fromLeft", "head", "fromRight", "body" }) row.Add(new PadGlyph(PadDevice.Book.KeyOf(way), PadDevice.Family));
        }

        /// <summary>The buttons over a fight watched say the pad's own button while the pad is in hand, and the key's while the keys are.</summary>
        private void PadCaps()
        {
            if (_root == null || _take == null) return;
            _root.EnableInClassList("onpad", _onPad);   // (the strip's keys mean nothing to a pad: its wheel has the orders)
            bool played = Watch != null && Watch.Played;
            _concludePlayed = played;
            PadCap(_take, PadKey.A);
            PadCap(_wide, PadKey.Y);
            PadCap(_speed, PadKey.X);
            // (a man played has a use for every button: the pause has it too)
            PadCap(_conclude, played ? PadKey.Menu : PadKey.B);
        }

        private bool _concludePlayed;

        private static void PadCap(Button b, PadKey key)
        {
            Label cap = b.Q<Label>(className: "cap");
            if (cap != null) HudKit.Show(cap, !_onPad);
            PadGlyph glyph = b.Q<PadGlyph>();
            if (!_onPad) { glyph?.RemoveFromHierarchy(); return; }
            if (glyph != null) { glyph.Set(key, PadDevice.Family); return; }
            glyph = new PadGlyph(key, PadDevice.Family, 20f);
            glyph.style.marginLeft = 8;
            glyph.style.marginRight = 0;
            b.Add(glyph);
        }

        private void PadChanged()
        {
            _hintsDrawn = null;
            _comingCap = null;
            PadCaps();
            if (_pauseOpen && _root != null) FillSide(_settingsTab);
        }

        // The pad gone while he fights: the fight waits.
        private void PadGone() { if (Watch != null && Watch.Played && GameSession.Current.Phase == GamePhase.Playing) PauseOpen = true; }

#if ENABLE_INPUT_SYSTEM
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            ShowcaseDirector.PadLook = PadCamera;
            ShowcaseDirector.PadStep = PadFollow;
            LiveKeyboard.Route = (key, down) => Running != null ? Running.Route(key, down) : key == "ctrl" || key == "alt" ? null : key;
            Action<LiveKeys, double> before = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = (keys, now) => { before?.Invoke(keys, now); if (Running != null) { Running.PadPoll(keys, now); Running.QuietPoll(keys); } };
        }

        /// <summary>
        /// A key pressed or let go while a man is played: the page's key it goes to the fight as, or null (the screen's own, or none). While the pause is open or he is falling
        /// nothing goes to the fight.
        /// </summary>
        private string Route(string key, bool down)
        {
            if (!down && (PauseOpen || _handOff.Falling)) { _finalKey = false; _finalSince = double.NaN; }
            if (PauseOpen || Photo || _handOff.Falling) return null;
            KeyAction action = Book.ActionOf(key);
            if (action == null) return Book.Route(key);
            if (action.Id == "wheel") { WheelHeld(down); return null; }
            if (action.Id == "quiet") { _quietKey = down; return null; }
            if (action.Id == "finalCharge") { _finalKey = down; if (!down) _finalSince = double.NaN; return null; }   // (held, not tapped: HoldFinal)
            if (!down) return action.Sends;
            Did(action.Id);
            if (action.Id == "formation") { ShapesOpen = !ShapesOpen; return null; }
            if (action.Id.StartsWith("arm", StringComparison.Ordinal)) { ChooseArmAt(action.Id[3] - '1'); return null; }
            if (action.Group == "orders") ShapesOpen = false;
            return action.Sends;
        }

        // ---- the quiet step ------------------------------------------------------------------------------------------------------------------

        /// <summary>The throw the quiet step walks at: a pad's stick pushed half way (0.5 of its walk's 0.58), about half his easy walk.</summary>
        public const double QuietThrow = 0.29;
        /// <summary>A proof's own hold of the quiet step.</summary>
        public static bool QuietAsked;
        /// <summary>The quiet step is held now, by its key or a proof (a story hears it: a deed done while it is held is done slowly).</summary>
        public static bool QuietHeld { get; private set; }

        private bool _quietKey, _quietStick;

        // The quiet step, held: the move keys go as a stick pushed half way (the fight paces a stick by its throw: ControlFns.WalkPace), so he sets his feet
        // down slowly; a pad has it by its stick alone. Let go: the keys are the keys again.
        private void QuietPoll(LiveKeys keys)
        {
            LiveWatch watch = Watch;
            bool on = (_quietKey || QuietAsked) && watch != null && watch.Played && !PauseOpen && !Photo && !_handOff.Falling && Application.isFocused;
            QuietHeld = on;
            if (_padStick) { _quietStick = false; return; }
            double dx = 0, dy = 0;
            if (on)
                foreach (string key in keys.Held)
                    switch (key)
                    {
                        case "w": case "arrowup": dy -= 1; break;
                        case "s": case "arrowdown": dy += 1; break;
                        case "a": case "arrowleft": dx -= 1; break;
                        case "d": case "arrowright": dx += 1; break;
                    }
            if (dx != 0 || dy != 0) { keys.Stick(dx, dy, QuietThrow); _quietStick = true; }
            else if (_quietStick) { keys.StickEnd(); _quietStick = false; }
        }

        // ---- the gamepad ----------------------------------------------------------------------------------------------------------

        /// <summary>The look's speed (rad/s at full throw, across and up) at 100%, and how long the special button is held for a shove.</summary>
        private const float PadYaw = 3.0f, PadPitch = 1.6f, PadHold = 0.35f;

        /// <summary>A mode's own use of a pad action pressed (its id): true, and the fight does not get it (a story: the sidearm's button puts the steel up).</summary>
        public static Func<string, bool> PadTakes;

        private bool _padStick, _padGuard, _padRun, _padWheel, _padUpDown, _padShoved;
        private float _padUpAt;

        private static void Tap(LiveKeys keys, string key, double now)
        {
            keys.Press(key, now);
            keys.Release(key, now);
        }

        private static void Hold(LiveKeys keys, string key, bool want, ref bool held, double now)
        {
            if (want == held) return;
            held = want;
            if (want) keys.Press(key, now); else keys.Release(key, now);
        }

        /// <summary>The pad this frame, into the fight's keys (called while a man is played, with the keyboard's poll): each action by the player's own button for it.</summary>
        private void PadPoll(LiveKeys keys, double now)
        {
            PadDevice.Poll();
            LiveWatch watch = Watch;
            PadReader pad = PadDevice.Reader;
            PadBook book = PadDevice.Book;
            bool Down(string id) => pad.Held(book.KeyOf(id));
            // (the press that closed a panel or took command is not a blow)
            bool fresh = Time.frameCount - PadScreens.PressedAt > 1;
            bool Hit(string id) => fresh && pad.Pressed(book.KeyOf(id)) && !(PadTakes != null && PadTakes(id));
            if (!PadDevice.Present || watch == null || !watch.Played)
            {
                Hold(keys, "t", false, ref _padGuard, now);
                Hold(keys, "shift", false, ref _padRun, now);
                if (_padStick) keys.StickEnd();
                _padStick = _padWheel = false;
                return;
            }
            float dead = PadDevice.Dead;
            (float mx, float my, float thrown) = PadStick.Shape(pad.Now.LeftX, pad.Now.LeftY, dead);
            (float lx, float ly, float _) = PadStick.Shape(pad.Now.RightX, pad.Now.RightY, dead);
            bool off = PauseOpen || Photo || _handOff.Falling || !Application.isFocused || PadPanel != null || Hacs.Player.Tutorial.TutorialOverlay.Running?.PadPanel != null;
            // (what was held is let go when the fight stops hearing him)
            Hold(keys, "t", !off && Down("guard"), ref _padGuard, now);
            Hold(keys, "shift", !off && Down("run"), ref _padRun, now);
            bool walks = !off && thrown > 0f;
            if (walks) keys.Stick(mx, -my, thrown * (_padRun ? 1f : 0.58f));   // (under the run's threshold until its button is held)
            else if (_padStick) keys.StickEnd();
            _padStick = walks;
            bool wheel = !off && Down("wheel");
            if (wheel != _padWheel) { _padWheel = wheel; WheelHeld(wheel); }
            if (!wheel && _padFinal) { _padFinal = _finalKey = false; _finalSince = double.NaN; }
            if (off) { _padUpDown = false; return; }
            if (WheelOpen)
            {
                if (new Vector2(lx, ly).magnitude > 0.35f) WheelAim(new Vector2(lx, -ly));
                if (pad.Pressed(PadKey.LB)) StepArm(-1);
                if (pad.Pressed(PadKey.RB)) StepArm(1);
                if (pad.Pressed(PadKey.Up)) WheelShape(-1);
                if (pad.Pressed(PadKey.Down)) WheelShape(1);
                if (pad.Pressed(PadKey.B)) WheelCancel();
                // (the last charge, once a battle: held, as its key is)
                bool final = pad.Held(PadKey.X);
                if (final != _padFinal) { _padFinal = _finalKey = final; if (!final) _finalSince = double.NaN; }
                return;
            }
            if (_padFinal) { _padFinal = _finalKey = false; _finalSince = double.NaN; }
            if (Hit("guard")) Did("guard");
            float dt = Time.unscaledDeltaTime, speed = PadDevice.Settings.Look / 100f;
            if (lx != 0f || ly != 0f) watch.Pad.Follow.Look(PadStick.Curve(lx) * PadYaw * speed * dt, (PadDevice.Settings.Invert ? 1f : -1f) * PadStick.Curve(ly) * PadPitch * speed * dt, now);
            void Blow(string id, string part, int side) { if (!Hit(id)) return; Tap(keys, HostPad.ClickKey(part, side), now); Did("strike"); }
            Blow("body", FightParts.Body, 0);
            Blow("head", FightParts.Head, 0);
            Blow("fromLeft", FightParts.Body, -1);
            Blow("fromRight", FightParts.Body, 1);
            Blow("legs", FightParts.Legs, 0);
            if (Hit("stepOut")) { Tap(keys, "e", now); Did("stepOut"); }
            if (Hit("jump")) Tap(keys, " ", now);
            if (Hit("lock")) { Tap(keys, "tab", now); Did("lock"); }
            if (Hit("crawl")) Tap(keys, "c", now);
            if (Hit("art")) { Tap(keys, "p", now); Did("art"); }
            if (Hit("sidearm")) Tap(keys, ".", now);
            // (the special button: what can be done here, else up on or down from the horse; held, a shove)
            if (Hit("special")) { _padUpDown = true; _padShoved = false; _padUpAt = Time.unscaledTime; }
            if (!_padUpDown) return;
            if (!_padShoved && Down("special") && Time.unscaledTime - _padUpAt > PadHold) { _padShoved = true; Tap(keys, HostPad.ShoveKey, now); }
            if (Down("special")) return;
            _padUpDown = false;
            if (_padShoved) return;
            LivePlayer me = _bout != null ? _bout.Player : null;
            Tap(keys, me != null && !string.IsNullOrEmpty(me.Action) ? "f" : "/", now);
        }

        private bool _padFinal;

        // ---- the pad outside the fight itself -------------------------------------------------------------------------------------

        /// <summary>The panel a pad works now (PadScreens): the pause, or the end; null while the fight is watched or played.</summary>
        public VisualElement PadPanel => _root == null || _root.style.display == DisplayStyle.None || _photo ? null : PauseOpen ? _pause : _end != null && _end.style.display == DisplayStyle.Flex ? _end : null;

        /// <summary>Menu opens and closes the pause; watching, A takes command, Y stands back, View opens the list of what happened, the
        /// sticks turn the camera.</summary>
        private void PadPanels(LiveWatch watch)
        {
            if (!PadDevice.Present || !Application.isFocused || KeySettingsRows.Waiting) return;
            PadReader pad = PadDevice.Reader;
            if (pad.Touched) _activeAt = Mathf.Max(_activeAt, Time.unscaledTime);
            if (_photo) return;
            if (pad.Pressed(PadKey.Menu))
            {
                // (on the end too it is the pause: a battle begun again by the button that means "stop" was a surprise)
                PauseOpen = !PauseOpen;
                return;
            }
            if (PadPanel != null || watch.Played) return;
            if (pad.Pressed(PadKey.A) && _camera.style.display == DisplayStyle.Flex && _take.style.display != DisplayStyle.None) { PadScreens.PressedAt = Time.frameCount; TakeCommand(); }
            else if (pad.Pressed(PadKey.B) && _conclude.style.display == DisplayStyle.Flex) watch.Pad.Keys.Conclude();
            else if (pad.Pressed(PadKey.Y) && _wide.style.display != DisplayStyle.None) _live?.FrameAll?.Invoke();
            else if (pad.Pressed(PadKey.X) && _camera.style.display == DisplayStyle.Flex && _speed.style.display == DisplayStyle.Flex) NextSpeed();
            else if (pad.Pressed(PadKey.View)) LogOpen = !LogOpen;
        }

        /// <summary>Watching, the cross's left and right follow the man before and the next.</summary>
        private static int PadFollow()
        {
            BattleHud hud = Running;
            if (hud == null || !PadDevice.Using || !Application.isFocused || hud._photo || Watch == null || Watch.Played || hud.PadPanel != null) return 0;
            return PadDevice.Reader.Pressed(PadKey.Right) ? 1 : PadDevice.Reader.Pressed(PadKey.Left) ? -1 : 0;
        }

        /// <summary>The watching camera moved by the pad (drawn as a mouse's drag, px, and its wheel): the right stick turns it, the triggers go in and out. Nothing while a man is played.</summary>
        private static Vector3 PadCamera()
        {
            BattleHud hud = Running;
            if (hud == null || hud._photo || !PadDevice.Using || !Application.isFocused || Watch == null || Watch.Played || hud.PadPanel != null) return Vector3.zero;
            PadInput now = PadDevice.Reader.Now;
            (float x, float y, float _) = PadStick.Shape(now.RightX, now.RightY, PadDevice.Dead);
            float dt = Time.unscaledDeltaTime, speed = 620f * PadDevice.Settings.Look / 100f * (Screen.height / 1080f);
            float zoom = (now.Has(PadKey.LT) ? 1f : 0f) - (now.Has(PadKey.RT) ? 1f : 0f);
            return new Vector3(-PadStick.Curve(x) * speed * dt, (PadDevice.Settings.Invert ? -1f : 1f) * -PadStick.Curve(y) * speed * dt, zoom * 420f * dt);
        }

#else
        private void PadPanels(LiveWatch watch) { }
#endif

        /// <summary>The orders go to the arm at <paramref name="index"/> of the cards (0 the whole side).</summary>
        private void ChooseArmAt(int index)
        {
            if (_read != null && _read.CanCommand && index >= 0 && index < _read.Arms.Length) ChooseArm(_read.Arms[index].Key);
        }

        private void StepArm(int step)
        {
            if (_read != null && _read.CanCommand && _read.Arms.Length > 1) SendKey(step > 0 ? "]" : "[");
        }
    }
}
