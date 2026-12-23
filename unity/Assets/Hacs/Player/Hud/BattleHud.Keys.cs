using System;
using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Prefs;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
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

        /// <summary>The last hand used was a pad's (the caps say its buttons).</summary>
        private bool _onPad;

        /// <summary>What a pad's button is called for an action of the key book, by the letters most pads carry.</summary>
        private static readonly Dictionary<string, string> PadCaps = new Dictionary<string, string>
        {
            ["guard"] = "LB", ["stepOut"] = "RB", ["run"] = "RT", ["wheel"] = "LT", ["lock"] = "R3", ["jump"] = "L3", ["crawl"] = "pad.view", ["special"] = "pad.up", ["art"] = "pad.right", ["sidearm"] = "pad.down",
        };

        /// <summary>The cap for an action now: the pad's button, or the key it has.</summary>
        private string KeyCap(string id) => _onPad && PadCaps.TryGetValue(id, out string cap) ? HudWords.Of(_lang, cap) : KeyBook.Cap(Book.KeyOf(id), _lang);

#if ENABLE_INPUT_SYSTEM
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            LiveKeyboard.Route = (key, down) => Running != null ? Running.Route(key, down) : key == "ctrl" || key == "alt" ? null : key;
            Action<LiveKeys, double> before = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = (keys, now) => { before?.Invoke(keys, now); if (Running != null) Running.PadPoll(keys, now); };
        }

        /// <summary>
        /// A key pressed or let go while a man is played: the page's key it goes to the fight as, or null (the screen's own, or none). While the pause is open or he is falling
        /// nothing goes to the fight.
        /// </summary>
        private string Route(string key, bool down)
        {
            if (!down && (PauseOpen || _handOff.Falling)) { _finalKey = false; _finalSince = double.NaN; }
            if (_onPad && down) { _onPad = false; _hintsDrawn = null; }
            if (PauseOpen || Photo || _handOff.Falling) return null;
            KeyAction action = Book.ActionOf(key);
            if (action == null) return Book.Route(key);
            if (action.Id == "wheel") { WheelHeld(down); return null; }
            if (action.Id == "finalCharge") { _finalKey = down; if (!down) _finalSince = double.NaN; return null; }   // (held, not tapped: HoldFinal)
            if (!down) return action.Sends;
            Did(action.Id);
            if (action.Id == "formation") { ShapesOpen = !ShapesOpen; return null; }
            if (action.Id.StartsWith("arm", StringComparison.Ordinal)) { ChooseArmAt(action.Id[3] - '1'); return null; }
            if (action.Group == "orders") ShapesOpen = false;
            return action.Sends;
        }

        // ---- the gamepad ----------------------------------------------------------------------------------------------------------

        /// <summary>The stick's dead zone, the trigger's press, the look's speed (rad/s at full throw, across and up), and how long D-pad up is held for a shove.</summary>
        private const float PadDead = 0.14f, PadPress = 0.45f, PadYaw = 3.0f, PadPitch = 1.6f, PadHold = 0.35f;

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

        /// <summary>The pad this frame, into the fight's keys (called while a man is played, with the keyboard's poll).</summary>
        private void PadPoll(LiveKeys keys, double now)
        {
            Gamepad pad = Gamepad.current;
            LiveWatch watch = Watch;
            if (pad == null || watch == null || !watch.Played) { _padStick = _padGuard = _padRun = _padWheel = false; return; }
            Vector2 move = pad.leftStick.ReadValue(), look = pad.rightStick.ReadValue();
            if (!_onPad && (move.magnitude > 0.4f || look.magnitude > 0.4f || AnyButton(pad))) { _onPad = true; _hintsDrawn = null; }
            bool off = PauseOpen || Photo || _handOff.Falling || !Application.isFocused;
            // (what was held is let go when the fight stops hearing him)
            Hold(keys, "t", !off && pad.leftShoulder.isPressed, ref _padGuard, now);
            Hold(keys, "shift", !off && pad.rightTrigger.ReadValue() > PadPress, ref _padRun, now);
            bool walks = !off && move.magnitude > PadDead;
            if (walks) keys.Stick(move.x, -move.y, Mathf.Clamp01((move.magnitude - PadDead) / (1f - PadDead)) * (_padRun ? 1f : 0.58f));   // (under the run's threshold until RT is held)
            else if (_padStick) keys.StickEnd();
            _padStick = walks;
            bool wheel = !off && pad.leftTrigger.ReadValue() > PadPress;
            if (wheel != _padWheel) { _padWheel = wheel; WheelHeld(wheel); }
            if (off) { _padUpDown = false; return; }
            if (pad.leftShoulder.wasPressedThisFrame && !WheelOpen) Did("guard");
            if (WheelOpen)
            {
                if (look.magnitude > 0.35f) WheelAim(new Vector2(look.x, -look.y));
                if (pad.leftShoulder.wasPressedThisFrame) StepArm(-1);
                if (pad.rightShoulder.wasPressedThisFrame) StepArm(1);
                if (pad.dpad.up.wasPressedThisFrame) WheelShape(-1);
                if (pad.dpad.down.wasPressedThisFrame) WheelShape(1);
                if (pad.buttonEast.wasPressedThisFrame) WheelCancel();
                return;
            }
            float dt = Time.unscaledDeltaTime;
            if (look.magnitude > PadDead) watch.Pad.Follow.Look(Curve(look.x) * PadYaw * dt, -Curve(look.y) * PadPitch * dt, now);
            if (pad.buttonSouth.wasPressedThisFrame) Tap(keys, HostPad.ClickKey(FightParts.Body, 0), now);
            if (pad.buttonNorth.wasPressedThisFrame) Tap(keys, HostPad.ClickKey(FightParts.Head, 0), now);
            if (pad.buttonWest.wasPressedThisFrame) Tap(keys, HostPad.ClickKey(FightParts.Body, -1), now);
            if (pad.buttonEast.wasPressedThisFrame) Tap(keys, HostPad.ClickKey(FightParts.Body, 1), now);
            if (pad.dpad.left.wasPressedThisFrame) Tap(keys, HostPad.ClickKey(FightParts.Legs, 0), now);
            if (pad.rightShoulder.wasPressedThisFrame) { Tap(keys, "e", now); Did("stepOut"); }
            if (pad.leftStickButton.wasPressedThisFrame) Tap(keys, " ", now);
            if (pad.rightStickButton.wasPressedThisFrame) { Tap(keys, "tab", now); Did("lock"); }
            if (pad.selectButton.wasPressedThisFrame) Tap(keys, "c", now);
            if (pad.dpad.right.wasPressedThisFrame) Tap(keys, "p", now);
            if (pad.dpad.down.wasPressedThisFrame) Tap(keys, ".", now);
            // (up: what can be done here, else up on or down from the horse; held, a shove)
            if (pad.dpad.up.wasPressedThisFrame) { _padUpDown = true; _padShoved = false; _padUpAt = Time.unscaledTime; }
            if (!_padUpDown) return;
            if (!_padShoved && pad.dpad.up.isPressed && Time.unscaledTime - _padUpAt > PadHold) { _padShoved = true; Tap(keys, HostPad.ShoveKey, now); }
            if (pad.dpad.up.isPressed) return;
            _padUpDown = false;
            if (_padShoved) return;
            LivePlayer me = _bout != null ? _bout.Player : null;
            Tap(keys, me != null && !string.IsNullOrEmpty(me.Action) ? "f" : "/", now);
        }

        private static float Curve(float x) => x * Mathf.Abs(x) * 0.6f + x * 0.4f;

        private static bool AnyButton(Gamepad pad) =>
            pad.buttonSouth.wasPressedThisFrame || pad.buttonNorth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame || pad.leftShoulder.wasPressedThisFrame
            || pad.rightShoulder.wasPressedThisFrame || pad.startButton.wasPressedThisFrame || pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame || pad.leftTrigger.wasPressedThisFrame;

        // ---- the pad on the panels ------------------------------------------------------------------------------------------------

        private int _aimed;
        private VisualElement _aimedIn;

        /// <summary>The pad outside the fight itself: Start opens and closes the pause; on a panel up and down choose a button, A presses it, B goes back; watching, A takes command.</summary>
        private void PadPanels(LiveWatch watch)
        {
            Gamepad pad = Gamepad.current;
            if (pad == null || !Application.isFocused) return;
            if (AnyButton(pad)) _activeAt = Time.unscaledTime;
            if (pad.startButton.wasPressedThisFrame) { PauseOpen = !PauseOpen; return; }
            VisualElement panel = PauseOpen ? _pause : _end.style.display == DisplayStyle.Flex ? _end : null;
            if (panel == null)
            {
                Aim(null, null);
                if (watch.Played) return;
                if (pad.buttonSouth.wasPressedThisFrame && _camera.style.display == DisplayStyle.Flex && _take.style.display != DisplayStyle.None) TakeCommand();
                else if (pad.buttonNorth.wasPressedThisFrame && _wide.style.display != DisplayStyle.None) _live?.FrameAll?.Invoke();
                return;
            }
            List<Button> buttons = panel.Query<Button>().Where(b => b.enabledInHierarchy && b.resolvedStyle.display != DisplayStyle.None && b.worldBound.width > 1f).ToList();
            if (buttons.Count == 0) return;
            if (_aimedIn != panel)
            {
                _aimedIn = panel;
                _aimed = Math.Max(0, buttons.FindIndex(b => b.ClassListContains("primary")));
            }
            else if (_onPad || AnyButton(pad))
            {
                if (pad.dpad.down.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame || pad.leftStick.down.wasPressedThisFrame) _aimed++;
                if (pad.dpad.up.wasPressedThisFrame || pad.dpad.left.wasPressedThisFrame || pad.leftStick.up.wasPressedThisFrame) _aimed--;
            }
            _aimed = (_aimed + buttons.Count) % buttons.Count;
            Aim(panel, buttons);
            if (pad.buttonEast.wasPressedThisFrame) { if (PauseOpen) PauseOpen = false; else ResultClosed = true; return; }
            if (!pad.buttonSouth.wasPressedThisFrame) return;
            using (NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled()) { e.target = buttons[_aimed]; buttons[_aimed].SendEvent(e); }
        }

        private void Aim(VisualElement panel, List<Button> buttons)
        {
            if (panel == null) { _aimedIn = null; return; }
            for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("aimed", i == _aimed);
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
