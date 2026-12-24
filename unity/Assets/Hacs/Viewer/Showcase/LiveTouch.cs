using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Hacs.Game.Host;
using Hacs.Menu;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The played fight's touch controls, as the web game's on a phone (mac/phone-controls, 2026-12-18: the owner's ask for parity; src/touch.js,
    /// gesture.js, fightui/ and their CSS). They send the page's keys into the same <see cref="LiveKeys"/> the keyboard does, so the sim's input path
    /// is the keyboard's:
    /// - the game surface (<see cref="TouchGestures"/>, gesture.js): a fixed stick low at the left, drawn faintly at rest, which a drag begun on it
    ///   moves (eight ways; past the web's run threshold, 0.6 of its throw, Shift, the run); a drag anywhere else turns the view, two fingers zoom;
    ///   a tap strikes where it lands on his man (Body, the default: <see cref="TouchAim"/>, the mouse's click's own aim, HostPad's click key);
    /// - the attack controls the player chose (Settings' fight controls, PrefKeys.FightControls): Body, the tap on the man, with a faint ring on his
    ///   chest that lights and pulses (fightui/target.js), or Buttons, a fan of coloured buttons round the Guard (fightui/buttons.js);
    /// - a big Guard (held, the block; tapped, an evasion: the pad's guard key), Crawl (Stand) under it, Lock to the left of the two, Jump over the
    ///   Guard, Step out beside the stick, one special action in a fixed place, the weapon art's button while it is charged, Sidearm and Horse while
    ///   they can be pressed; their places are the web's (<see cref="TouchLayout"/>), upright and on its side;
    /// - the player's status low at the left, the marker over his man's head (his name, his health, fading when nothing happens), the word of each
    ///   blow and how it went beside him, the look and move hints that fade once used.
    /// Shown only while a man is played, on a touch screen (a phone, or -hacsTouch on the command line).
    /// </summary>
    public sealed class LiveTouch : MonoBehaviour
    {
        public LiveWatch Watch;
        /// <summary>The attack controls drawn ("target", Body, or "buttons"); read from the setting when the controls open.</summary>
        public string Scheme { get; private set; } = TouchControls.Target;
        /// <summary>The last tap's place on the man (null: off him) and the key it sent (the tests and the proof read them).</summary>
        public FightUiPlace LastPlace { get; private set; }
        public string LastKey { get; private set; }
        public VisualElement Root => _root;
        /// <summary>
        /// (hud-rest) The mouse's version, as the web draws these controls on a PC (boxer.css .fight-ui[data-device="mouse"]): the buttons, each with its key beside
        /// it (Tab, Space, E, C, P, ., /, and 1-6 on the fan), but no stick, no look hints and no surface to catch the mouse: the keyboard and LiveMouse play as ever.
        /// </summary>
        public bool Pc { get; private set; }

        /// <summary>The game's own battle screen is up: on a PC it has the man's plate, the marker and the keys, so of these only the Buttons scheme's fan is drawn.</summary>
        public bool Quiet;
        /// <summary>Not drawn at all for now (paused, photo mode).</summary>
        public bool Away;
        /// <summary>The order wheel is open over them: not seen, the stick and the fight as they are.</summary>
        public bool Veiled;
        private Lang _builtIn;

        /// <summary>Draw the controls for a mouse and keyboard (a PC), rebuilt now.</summary>
        public void UsePc() { Pc = true; Build(KeptScheme()); }

        /// <summary>The controls are wanted on this device: a mobile player, a touch screen, or -hacsTouch.</summary>
        public static bool Wanted =>
            Application.isMobilePlatform || Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsTouch") >= 0
#if ENABLE_INPUT_SYSTEM
            || UnityEngine.InputSystem.Touchscreen.current != null
#endif
            ;

        /// <summary>The smallest side of a control, in the panel's units (the web's CSS px): Apple's 44 pt.</summary>
        public const float LeastTarget = TouchLayout.Least;

        // touch.js TOUCH
        public const float MarkerIdle = 0.3f, MarkerAwake = 2.5f, MarkSeconds = 0.35f, LookYaw = 0.008f, LookPitch = 0.005f, IncomingSeconds = 0.7f, HintFade = 1.5f;
        /// <summary>control.js CONTROL.stick: the dead zone, and the run's threshold (a share of the stick's throw).</summary>
        public const float DeadZone = 0.12f, RunFrom = 0.6f;
        /// <summary>fightui/target.js FIGHT_UI_TAP.litFor; kit.js FIGHT_UI_KIT.callSeconds and afterOutcome.</summary>
        public const float LitFor = 0.9f, CallSeconds = 0.9f, AfterOutcome = 0.6f;

        /// <summary>The safe area's insets in the panel's units, instead of the screen's (a proof at a phone's size); null: the screen's.</summary>
        public static TouchLayout.Insets? SafeOverride;

        // fightui/logic.js FIGHT_UI.colours (Okabe and Ito's colour-blind-safe set)
        private static readonly Dictionary<string, Color> GroupColour = new Dictionary<string, Color>
        {
            ["straight"] = Hex(0x56b4e9), ["side"] = Hex(0xe69f00), ["down"] = Hex(0xcc79a7), ["rising"] = Hex(0x2bc48a), ["low"] = Hex(0xf0e442), ["push"] = Hex(0xe3622b),
        };
        private static readonly Color Gold = Hex(0xd8b25e), Lock = Hex(0xff5c7a), Ink = Color.white, Pit = new Color(0.05f, 0.04f, 0.035f);

        private static LiveTouch _active;
        private readonly List<FightAction> _taps = new List<FightAction>();
        private readonly List<string> _keyTaps = new List<string>();
        private readonly HashSet<FightAction> _held = new HashSet<FightAction>(), _sent = new HashSet<FightAction>();
        // the stick's throw as the web sends it (touch.js: stick dx, dy, amount): LiveKeys.Stick each poll while held, StickEnd once when let go
        private Vector2 _stickDelta;
        private float _stickAmount;
        private bool _stickHeld, _stickSent;
        // the player's blow as the sim named it at the press (CSharpSim.LastAsk), the foe's blow under way (CSharpSim.StrikeOf)
        private HostAsk _askSeen;
        private bool _askKnown;
        private string _incomingMove;
        private Color _askColour = Gold;
        private List<FightUiMove> _fanMoves;
        private readonly FanButton[] _fan = new FanButton[6];
        private readonly TouchGestures _gestures = new TouchGestures();
        private readonly HashSet<int> _pointers = new HashSet<int>();
        private readonly Vector2[] _figure = new Vector2[5];
        private int _stickId = -1;
        private UIDocument _doc;
        private VisualElement _host;
        private VisualElement _root, _surface, _stickRing, _knob, _tapMark, _reticle, _zoneMark, _marker, _markerHealth, _toast, _status, _statusHealth, _statusStamina, _statusAdrenaline;
        private Label _lookHint, _moveHint, _markerName, _incoming, _toastName, _toastOutcome, _statusName, _statusTag;
        private readonly Dictionary<TouchPart, VisualElement> _parts = new Dictionary<TouchPart, VisualElement>();
        private readonly Dictionary<TouchPart, Label> _words = new Dictionary<TouchPart, Label>();
        private bool _usedLook, _usedMove;
        private float _usedAt = -1f, _markAt = -100f, _litUntil = -100f, _nudgeAt = -100f, _toastAt = -100f, _toastUntil = -100f, _incomingAt = -100f;
        private readonly Dictionary<int, float> _awake = new Dictionary<int, float>();
        private LiveFeel _feel;
        private Vector2 _layoutFor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void Register()
        {
            Action<LiveKeys, double> keyboard = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = (keys, now) => { keyboard?.Invoke(keys, now); _active?.Poll(keys, now); };
        }

        /// <summary>The setting's scheme, as kept (PlayerPrefs under DisplaySettings.Controls' key), else the default.</summary>
        public static string KeptScheme()
        {
            var setting = Hacs.Menu.DisplaySettings.Controls;
            string kept = PlayerPrefs.GetString(setting.PrefKey, setting.Fallback);
            return TouchControls.Scheme(setting.Has(kept) ? kept : setting.Fallback);
        }

        /// <summary>The player's choice, remembered on this device (fightui/index.js fightUiChoose) and drawn at once.</summary>
        public void Choose(string scheme)
        {
            PlayerPrefs.SetString(Hacs.Menu.DisplaySettings.Controls.PrefKey, TouchControls.Scheme(scheme));
            Build(scheme);
        }

        private void OnEnable()
        {
            _active = this;
            _doc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            // (mac/phone-controls: the panel at the web's CSS px, so the web's layouts apply as they are)
            _doc.panelSettings = HudPanelScale.Load(gameObject, LeastTarget, web: true);
            _doc.sortingOrder = 11;
            Build(KeptScheme());
        }

        private void OnDisable()
        {
            if (_active == this) _active = null;
            if (_feel != null) { _feel.Heard -= Heard; _feel = null; }
            HudKeepOut.Clear(this);
            if (_host != null) { _root?.RemoveFromHierarchy(); _root = null; }
            if (_doc != null) { Destroy(_doc.panelSettings); Destroy(_doc); }
            _doc = null;
            _root = null;
        }

        /// <summary>Draw the controls into <paramref name="target"/> over what the HUD's panel drew there (no clear): the capture lays that texture over its frames.</summary>
        public void RenderInto(RenderTexture target)
        {
            if (_doc == null) return;
            _doc.panelSettings.targetTexture = target;
            _doc.panelSettings.clearColor = false;
        }

        /// <summary>Draw the controls inside <paramref name="host"/> (the HUD's root) instead of on their own panel: the capture, whose frames take the HUD's panel only.</summary>
        public void HostIn(VisualElement host)
        {
            _root?.RemoveFromHierarchy();
            if (_doc != null) { Destroy(_doc.panelSettings); Destroy(_doc); _doc = null; }
            _host = host;
            Build(Scheme);
        }

        // ---- building ---------------------------------------------------------------------------------------------------------------------------

        /// <summary>Draw the controls of <paramref name="scheme"/> (a test or the Settings screen changing it mid-bout).</summary>
        public void Build(string scheme)
        {
            Scheme = TouchControls.Scheme(scheme);
            VisualElement top = _host ?? _doc?.rootVisualElement;
            if (top == null) return;
            if (_host != null) _root?.RemoveFromHierarchy();
            else
            {
                top.Clear();
                top.pickingMode = PickingMode.Ignore;
                // (the document's root is laid out by its content: a panel with nothing in the flow gave it no height. The root and ours fill the panel)
                top.style.flexGrow = 1;
            }
            _parts.Clear();
            _words.Clear();
            _root = Fill(new VisualElement { name = "touch-root", pickingMode = PickingMode.Ignore });
            top.Add(_root);
            Lang lang = _builtIn = Language();

            // the game surface: the whole screen under the controls (touch.js .touch-surface)
            _surface = Fill(new VisualElement { name = "touch-surface", pickingMode = Pc ? PickingMode.Ignore : PickingMode.Position });
            _surface.RegisterCallback<PointerDownEvent>(OnDown);
            _surface.RegisterCallback<PointerMoveEvent>(OnMove);
            _surface.RegisterCallback<PointerUpEvent>(OnUp);
            _surface.RegisterCallback<PointerCancelEvent>(e => Drop(e.pointerId));
            _surface.RegisterCallback<PointerCaptureOutEvent>(e => Drop(e.pointerId));
            _root.Add(_surface);

            // the stick: a ring and its knob, faint at rest; MOVE under the knob until the hints fade (boxer.css .stick)
            _stickRing = Ring("touch-stick", new Color(1f, 1f, 1f, 0.2f), 2f, new Color(1f, 1f, 1f, 0.04f));
            _knob = Ring("touch-knob", new Color(0, 0, 0, 0), 0f, new Color(1f, 1f, 1f, 0.22f));
            _stickRing.Add(_knob);
            _moveHint = Words(HudWords.Of(lang, "touch.moveTouch").ToUpperInvariant(), 10f, new Color(1f, 1f, 1f, 0.55f));
            _moveHint.style.position = Position.Absolute;
            _moveHint.style.left = 0; _moveHint.style.right = 0; _moveHint.style.bottom = 12;
            _moveHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _stickRing.Add(_moveHint);
            _root.Add(_stickRing);
            _parts[TouchPart.Stick] = _stickRing;

            // the look hint, under the clock
            _lookHint = Words(HudWords.Of(lang, "touch.lookTouch").ToUpperInvariant(), 10f, new Color(1f, 1f, 1f, 0.6f));
            _lookHint.style.position = Position.Absolute;
            _lookHint.style.left = 0; _lookHint.style.right = 0;
            _lookHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _root.Add(_lookHint);

            // Body: the faint ring on his chest, the zone's highlight; the tap's mark (fightui/target.js, touch.js .tap-mark)
            _reticle = Ring("touch-reticle", new Color(1f, 1f, 1f, 0.22f), 2f, new Color(0, 0, 0, 0));
            _zoneMark = Ring("touch-zone", Gold, 3f, new Color(Gold.r, Gold.g, Gold.b, 0.12f));
            _tapMark = Ring("touch-mark", new Color(1f, 1f, 1f, 0.8f), 3f, new Color(0, 0, 0, 0));
            foreach (VisualElement e in new[] { _reticle, _zoneMark, _tapMark }) { e.style.display = DisplayStyle.None; _root.Add(e); }

            // the marker over his man (touch.js .target-marker): the attack he begins, his name, his health
            _marker = new VisualElement { name = "touch-marker", pickingMode = PickingMode.Ignore };
            _marker.style.position = Position.Absolute;
            _marker.style.width = 92;
            _marker.style.alignItems = Align.Center;
            _incoming = Words("", 10f, Gold);
            _markerName = Words("", 12f, Ink);
            _markerHealth = Bar(_marker, 5f, out _);
            _marker.Insert(0, _markerName);
            _marker.Insert(0, _incoming);
            _root.Add(_marker);

            // the word of his blow and how it went, beside his man (fightui/kit.js .fu-toast)
            _toast = new VisualElement { name = "touch-toast", pickingMode = PickingMode.Ignore };
            _toast.style.position = Position.Absolute;
            _toast.style.flexDirection = FlexDirection.Row;
            _toast.style.alignItems = Align.Center;
            _toast.style.paddingLeft = _toast.style.paddingRight = 8; _toast.style.paddingTop = _toast.style.paddingBottom = 4;
            _toast.style.backgroundColor = new Color(Pit.r, Pit.g, Pit.b, 0.86f);
            Border(_toast, 1.5f, Ink);
            _toastName = Words("", 15f, Ink);
            _toastOutcome = Words("", 11f, Ink);
            _toastOutcome.style.marginLeft = 8;
            _toast.Add(_toastName); _toast.Add(_toastOutcome);
            _toast.style.display = DisplayStyle.None;
            _root.Add(_toast);

            // the player's own status, low at the left (touch.js .player-status)
            _status = new VisualElement { name = "touch-status", pickingMode = PickingMode.Ignore };
            _status.style.position = Position.Absolute;
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.justifyContent = Justify.SpaceBetween;
            _statusName = Words("", 13f, Ink);
            _statusTag = Words("", 13f, Gold);
            head.Add(_statusName); head.Add(_statusTag);
            _status.Add(head);
            _statusHealth = Bar(_status, 6f, out _);
            _statusStamina = Bar(_status, 4f, out _);
            _statusAdrenaline = Bar(_status, 2f, out _);
            _statusStamina.style.backgroundColor = Hex(0x6fb3d9);
            _statusAdrenaline.style.backgroundColor = Hex(0xff8a3d);
            _root.Add(_status);
            _parts[TouchPart.Status] = _status;

            // the buttons
            Button(TouchPart.Guard, HudWords.Of(lang, "touch.guard"), () => _held.Add(FightAction.Guard), () => _held.Remove(FightAction.Guard));
            Button(TouchPart.Crawl, HudWords.Of(lang, "touch.crawl"), () => Tap(FightAction.Crawl));
            Button(TouchPart.Lock, HudWords.Of(lang, "touch.lock"), () => Tap(FightAction.LockOn));
            Button(TouchPart.Jump, HudWords.Of(lang, "touch.jump"), () => Tap(FightAction.Jump));
            Button(TouchPart.StepOut, HudWords.Of(lang, "touch.stepOut"), () => Tap(FightAction.StepOut));
            Button(TouchPart.Action, HudWords.Of(lang, "touch.action"), () => Tap(FightAction.ContextAction));
            Button(TouchPart.Art, HudWords.Of(lang, "touch.art"), () => Tap(FightAction.WeaponArt));
            Button(TouchPart.Swap, HudWords.Of(lang, "touch.sidearm"), () => Tap(FightAction.SwapSidearm));
            Button(TouchPart.Horse, HudWords.Of(lang, "touch.horse"), () => Tap(FightAction.MountAction));
            StyleButton(TouchPart.Lock, Lock, new Color(48 / 255f, 8 / 255f, 18 / 255f, 0.5f), Hex(0xffd3dc));
            StyleButton(TouchPart.Art, Hex(0xff8a3d), new Color(90 / 255f, 24 / 255f, 6 / 255f, 0.6f), Hex(0xffd2a8));
            // (the fan: one button per kind of blow the style has, labelled and coloured from its moves each frame: FanPaint)
            _fanMoves = null;
            if (Scheme == TouchControls.Buttons)
                for (int i = 0; i < _fan.Length; i++)
                {
                    int slot = i;
                    TouchPart part = TouchPart.Strike0 + i;
                    Button(part, "", () => Strike(slot));
                    StyleButton(part, Ink, new Color(Pit.r, Pit.g, Pit.b, 0.5f), Ink);
                    _parts[part].style.borderTopWidth = _parts[part].style.borderBottomWidth = _parts[part].style.borderLeftWidth = _parts[part].style.borderRightWidth = 3;
                    _parts[part].style.display = DisplayStyle.None;
                }

            if (Pc)
            {
                // (the key beside each button, as the web's kbd: touch.js lines 113-139)
                Kbd(TouchPart.Lock, "Tab"); Kbd(TouchPart.Jump, "Space"); Kbd(TouchPart.StepOut, "E"); Kbd(TouchPart.Crawl, "C");
                Kbd(TouchPart.Art, "P"); Kbd(TouchPart.Swap, "."); Kbd(TouchPart.Horse, "/");
                for (int i = 0; i < _fan.Length; i++) Kbd(TouchPart.Strike0 + i, (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach (VisualElement e in new VisualElement[] { _stickRing, _lookHint, _status }) e.style.display = DisplayStyle.None;
            }
            _gestures.StickPad = () =>
            {
                Rect r = _stickRing.layout;
                if (_stickRing.resolvedStyle.display == DisplayStyle.None || !(r.width > 0)) return null;
                return (r.center, r.width / 2f);
            };
            _layoutFor = Vector2.zero;
            _root.RegisterCallback<GeometryChangedEvent>(e => Relayout());
            Relayout();
            var zones = new List<HudKeepOut.Zone>();
            foreach (VisualElement e in _parts.Values) zones.Add(new HudKeepOut.Zone(e));
            HudKeepOut.Set(this, zones.ToArray());
        }

        /// <summary>
        /// The Buttons scheme's fan (fightui/buttons.js: one button per kind of blow round the Guard, each throwing the style's moves of its kind in
        /// turn): the kind it is, the moves of it, which is next and when it was pressed.
        /// </summary>
        private struct FanButton { public FightUiGroup Group; public int Next; public float PressedAt; }

        /// <summary>fightui/buttons.js pressButton: the move the button shows is asked for by name (the pad's `ask-` key: kit.js throwMove), and the button moves on to the next of its kind.</summary>
        private void Strike(int slot)
        {
            FanButton button = _fan[slot];
            if (button.Group == null) return;
            FightUiMove entry = button.Group.Moves[button.Next % button.Group.Moves.Count];
            // (buttons.js: pressed again within the window of its last press, the next blow of a combination)
            string key = Now - button.PressedAt < (float)FightUi.AgainWithin ? HostPad.AskAgainKey(entry.Move) : HostPad.AskKey(entry.Move);
            _keyTaps.Add(key);
            LastKey = key;
            _fan[slot].Next = (button.Next + 1) % button.Group.Moves.Count;
            _fan[slot].PressedAt = Now;
            Wake(CurrentFoe());
            FanShow(slot);
        }

        /// <summary>The fan's buttons from the played man's style's moves (the sim's list, in the pad's order): its kinds in the web's order, the first six at the web's slots.</summary>
        private void FanPaint()
        {
            List<FightUiMove> moves = (Watch?.Sim as CSharpSim)?.PlayerMoves;
            if (!ReferenceEquals(moves, _fanMoves))
            {
                _fanMoves = moves;
                List<FightUiGroup> groups = moves != null ? FightUi.Buttons(moves) : new List<FightUiGroup>();
                for (int i = 0; i < _fan.Length; i++)
                {
                    _fan[i] = new FanButton { Group = i < groups.Count ? groups[i] : null, PressedAt = -100f };
                    FanShow(i);
                }
            }
            for (int i = 0; i < _fan.Length; i++)
                if (_fan[i].Group != null && _parts.TryGetValue(TouchPart.Strike0 + i, out VisualElement b)) b.style.opacity = Now - _fan[i].PressedAt < 0.25f ? 0.7f : 1f;
        }

        private void FanShow(int slot)
        {
            if (!_parts.TryGetValue(TouchPart.Strike0 + slot, out VisualElement b)) return;
            FanButton button = _fan[slot];
            b.style.display = button.Group != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (button.Group == null) return;
            FightUiMove entry = button.Group.Moves[button.Next % button.Group.Moves.Count];
            _words[TouchPart.Strike0 + slot].text = MoveWords(entry.Move, Language()).ToUpperInvariant() + (button.Group.Moves.Count > 1 ? "\n" + Dots(button.Next % button.Group.Moves.Count, button.Group.Moves.Count) : "");
            Border(b, 3f, GroupColour[button.Group.Group]);
        }

        private static string Dots(int on, int count)
        {
            var dots = new System.Text.StringBuilder();
            for (int i = 0; i < count; i++) dots.Append(i == on ? '\u25cf' : '\u25cb');
            return dots.ToString();
        }

        private static VisualElement Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
            return e;
        }

        private static VisualElement Ring(string name, Color border, float width, Color fill)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.backgroundColor = fill;
            Border(e, width, border);
            return e;
        }

        private static void Border(VisualElement e, float width, Color colour)
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = colour;
        }

        private static void Round(VisualElement e, float size)
        {
            e.style.width = size; e.style.height = size;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = size / 2f;
        }

        private static Label Words(string text, float size, Color colour)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = colour;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.unityTextOutlineWidth = 0.6f;
            l.style.unityTextOutlineColor = new Color(0, 0, 0, 0.7f);
            return l;
        }

        private static VisualElement Bar(VisualElement parent, float height, out VisualElement track)
        {
            track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.style.height = height;
            track.style.width = Length.Percent(100);
            track.style.marginTop = 3;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.16f);
            var fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.style.height = Length.Percent(100);
            fill.style.width = Length.Percent(100);
            fill.style.backgroundColor = Hex(0x57d68d);
            track.Add(fill);
            parent.Add(track);
            return fill;
        }

        /// <summary>A round fight button (boxer.css .fight-button): pressed, <paramref name="down"/>; let go, <paramref name="up"/>.</summary>
        private void Button(TouchPart part, string label, Action down, Action up = null)
        {
            var b = new VisualElement { name = "touch-" + part, pickingMode = PickingMode.Position };
            b.style.position = Position.Absolute;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.backgroundColor = new Color(Pit.r, Pit.g, Pit.b, 0.35f);
            Border(b, 2f, new Color(1f, 1f, 1f, 0.35f));
            Label word = Words(label.ToUpperInvariant(), 11f, Ink);
            word.style.unityTextAlign = TextAnchor.MiddleCenter;
            word.style.whiteSpace = WhiteSpace.Normal;
            b.Add(word);
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                b.CapturePointer(e.pointerId);
                b.AddToClassList("on");
                b.style.scale = new Scale(new Vector3(0.94f, 0.94f, 1f));
                down?.Invoke();
            });
            b.RegisterCallback<PointerUpEvent>(e => { if (b.HasPointerCapture(e.pointerId)) b.ReleasePointer(e.pointerId); else { b.RemoveFromClassList("on"); b.style.scale = StyleKeyword.Null; up?.Invoke(); } });
            b.RegisterCallback<PointerCaptureOutEvent>(e => { b.RemoveFromClassList("on"); b.style.scale = StyleKeyword.Null; up?.Invoke(); });
            _root.Add(b);
            _parts[part] = b;
            _words[part] = word;
        }

        /// <summary>A key's hint on a button's corner (boxer.css kbd: a small dark tab at the top left).</summary>
        private void Kbd(TouchPart part, string key)
        {
            if (!_parts.TryGetValue(part, out VisualElement b)) return;
            Label k = Words(key, 9f, new Color(0.78f, 0.78f, 0.74f));
            k.pickingMode = PickingMode.Ignore;
            k.style.position = Position.Absolute;
            k.style.left = -4; k.style.top = -4;
            k.style.minWidth = 16;
            k.style.unityTextAlign = TextAnchor.MiddleCenter;
            k.style.paddingLeft = k.style.paddingRight = 3; k.style.paddingTop = k.style.paddingBottom = 1;
            k.style.backgroundColor = new Color(Pit.r, Pit.g, Pit.b, 0.85f);
            Border(k, 1f, new Color(1f, 1f, 1f, 0.3f));
            k.name = "touch-kbd";
            b.Add(k);
        }

        private void StyleButton(TouchPart part, Color border, Color fill, Color text)
        {
            if (!_parts.TryGetValue(part, out VisualElement b)) return;
            Border(b, 2f, border);
            b.style.backgroundColor = fill;
            _words[part].style.color = text;
        }

        /// <summary>Every part at its web place for the panel's size now (upright, on its side), its words sized to it.</summary>
        private void Relayout()
        {
            if (_root == null) return;
            Rect panel = _root.layout;
            if (!(panel.width > 0) || !(panel.height > 0)) return;
            var size = new Vector2(panel.width, panel.height);
            if (size == _layoutFor) return;
            _layoutFor = size;
            TouchLayout.Insets safe = SafeOverride ?? TouchLayout.FromSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height), size);
            Dictionary<TouchPart, Rect> at = TouchLayout.Place(size.x, size.y, safe, Scheme == TouchControls.Buttons);
            foreach (KeyValuePair<TouchPart, VisualElement> kv in _parts)
            {
                if (!at.TryGetValue(kv.Key, out Rect r)) continue;
                VisualElement e = kv.Value;
                e.style.left = r.x; e.style.top = r.y;
                if (kv.Key == TouchPart.Status) { e.style.width = r.width; continue; }
                Round(e, r.width);
                if (_words.TryGetValue(kv.Key, out Label word))
                {
                    word.style.fontSize = TouchControls.FontSizeFor(word.text, r.width - 6f, kv.Key == TouchPart.Guard ? 13f : 11f, 7f);
                    word.style.maxWidth = r.width - 6f;
                }
            }
            Rect stick = at[TouchPart.Stick];
            float knob = Mathf.Round(stick.width * 52f / 140f);
            Round(_knob, knob);
            RestKnob();
            Vector2 hint = TouchLayout.LookHint(size.x, size.y, safe);
            bool side = size.y <= 480f;
            _lookHint.style.top = hint.y;
            _lookHint.style.left = hint.x;
            _lookHint.style.right = side ? new StyleLength(StyleKeyword.Auto) : new StyleLength(0f);
            _lookHint.style.unityTextAlign = side ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
        }

        // ---- the surface's gestures ---------------------------------------------------------------------------------------------------------------

        private static float Now => Time.unscaledTime;

        private void OnDown(PointerDownEvent e)
        {
            if (!Live()) return;
            Vector2 at = e.localPosition;
            // (a mouse is LiveMouse's and the camera's own (round 21): the surface takes only its press on the stick)
            if (e.pointerType == UnityEngine.UIElements.PointerType.mouse)
            {
                var pad = _gestures.StickPad?.Invoke();
                if (!pad.HasValue || !TouchGestures.OnStick(at, pad.Value.Centre, pad.Value.Radius)) return;
            }
            _surface.CapturePointer(e.pointerId);
            _pointers.Add(e.pointerId);
            Handle(_gestures.Down(e.pointerId, at, Now));
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (_pointers.Contains(e.pointerId)) Handle(_gestures.Move(e.pointerId, e.localPosition));
        }

        private void OnUp(PointerUpEvent e)
        {
            if (!_pointers.Remove(e.pointerId)) return;
            if (_surface.HasPointerCapture(e.pointerId)) _surface.ReleasePointer(e.pointerId);
            Handle(_gestures.Up(e.pointerId, Now));
        }

        private void Drop(int id)
        {
            if (_pointers.Remove(id)) Handle(_gestures.Cancel(id));
        }

        /// <summary>A gesture as the page's handle(): the stick, the look, the zoom, the tap on his man, the press.</summary>
        public void Handle(List<TouchGesture> events)
        {
            for (int i = 0; i < events.Count; i++)
            {
                TouchGesture g = events[i];
                switch (g.Kind)
                {
                    case TouchGestureKind.Stick:
                        if (_stickId < 0) _stickId = g.Id;
                        if (_stickId != g.Id) break;
                        SetStick(g.Delta, g.Amount);
                        Used(ref _usedMove);
                        break;
                    case TouchGestureKind.StickEnd:
                        if (_stickId != g.Id) break;
                        EndStick();
                        break;
                    case TouchGestureKind.Look:
                        // (the follow camera's own Look, as the mouse's drag: MouseCamera's signs)
                        if (Watch != null && Watch.Played) Watch.Pad.Follow.Look(-g.Delta.x * LookYaw, -g.Delta.y * LookPitch, Watch.Now);
                        Used(ref _usedLook);
                        break;
                    case TouchGestureKind.Zoom:
                        if (Watch != null && Watch.Played) Watch.Pad.Follow.Zoom(g.Amount);
                        break;
                    case TouchGestureKind.Tap:
                        // (Body: a tap on his man strikes there; Buttons: the buttons strike, a tap only wakes his marker)
                        if (Scheme == TouchControls.Target) TapAt(g.Origin);
                        Wake(CurrentFoe());
                        break;
                    case TouchGestureKind.Hold:
                        // (the page's press, touch.js: a shove, or a man held down on the floor: the pad's shove key, control.js pressHeld)
                        // (aimed along the finger's ray, touch.js aimAt: the camera's ray through the touch, sent with the key; no camera, no ray)
                        string shove = ShoveKeyAt(g.Origin);
                        _keyTaps.Add(shove);
                        LastKey = shove;
                        Mark(g.Origin, true);
                        Wake(CurrentFoe());
                        break;
                }
            }
        }

        /// <summary>The shove key for a press at <paramref name="panelPoint"/>: the ray the view camera casts through it, or the bare key with none.</summary>
        private string ShoveKeyAt(Vector2 panelPoint)
        {
            Camera cam = Watch != null && Watch.Viewer != null ? Watch.Viewer.ViewCamera : null;
            Rect panel = _root != null ? _root.layout : default;
            if (cam == null || panel.width <= 0f || panel.height <= 0f || cam.pixelWidth <= 0 || cam.pixelHeight <= 0) return HostPad.ShoveKey;
            Ray ray = cam.ScreenPointToRay(new Vector3(panelPoint.x / panel.width * cam.pixelWidth, (1f - panelPoint.y / panel.height) * cam.pixelHeight, 0f));
            return ShoveKeyOf(ray.origin, ray.direction);
        }

        /// <summary>The shove key of a ray (the frames' axes are the sim's).</summary>
        public static string ShoveKeyOf(Vector3 origin, Vector3 dir)
        {
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return HostPad.ShovePrefix + origin.x.ToString("R", c) + "," + origin.y.ToString("R", c) + "," + origin.z.ToString("R", c) + ","
                + dir.x.ToString("R", c) + "," + dir.y.ToString("R", c) + "," + dir.z.ToString("R", c);
        }

        private void Used(ref bool used)
        {
            if (used) return;
            used = true;
            if (_usedLook && _usedMove) _usedAt = Now;
        }

        /// <summary>
        /// The stick's throw <paramref name="delta"/> (panel units, y down) at <paramref name="amount"/> of its full throw: the knob follows the thumb to
        /// the ring; the throw itself goes to the sim as the web's stick (<see cref="LiveKeys.Stick"/>, on the next poll), which paces it as control.js does: a walk, then a run
        /// that comes of holding it out (the knob shows gold from <see cref="RunFrom"/>).
        /// </summary>
        public void SetStick(Vector2 delta, float amount)
        {
            _stickHeld = amount > 0f;
            _stickDelta = delta;
            _stickAmount = amount;
            if (_knob == null || _stickRing == null) return;
            float radius = _stickRing.layout.width > 0 ? _stickRing.layout.width / 2f : 70f;
            Vector2 d = delta.magnitude > radius ? delta.normalized * radius : delta;
            float k = _knob.resolvedStyle.width > 0 ? _knob.resolvedStyle.width : 52f;
            _knob.style.left = radius + d.x - k / 2f - 2f;
            _knob.style.top = radius + d.y - k / 2f - 2f;
            bool running = amount >= RunFrom;
            _knob.style.backgroundColor = running ? Gold : new Color(1f, 1f, 1f, 0.6f);
            Border(_stickRing, 2f, running ? Gold : new Color(1f, 1f, 1f, 0.4f));
        }

        private void EndStick()
        {
            _stickId = -1;
            _stickHeld = false;
            _stickAmount = 0f;
            RestKnob();
        }

        private void RestKnob()
        {
            if (_knob == null || _stickRing == null) return;
            float ring = _stickRing.style.width.value.value > 0 ? _stickRing.style.width.value.value : 140f;
            float k = _knob.style.width.value.value > 0 ? _knob.style.width.value.value : 52f;
            _knob.style.left = (ring - k) / 2f - 2f;
            _knob.style.top = (ring - k) / 2f - 2f;
            _knob.style.backgroundColor = new Color(1f, 1f, 1f, 0.22f);
            Border(_stickRing, 2f, new Color(1f, 1f, 1f, 0.2f));
        }

        // ---- the tap on his man -------------------------------------------------------------------------------------------------------------------

        private bool Live() => _root != null && Watch != null && Watch.Played && Watch.Shown != null;

        private int CurrentFoe()
        {
            if (Watch == null || Watch.Viewer == null) return -1;
            return TouchAim.Foe(Watch.Shown, Watch.Viewer.Drawn, Watch.Pad.Player, Watch.Viewer.ViewCamera);
        }

        /// <summary>His man's figure drawn now, in the panel's units; false if there is none on the screen.</summary>
        private bool FoeFigure(out int foe)
        {
            foe = CurrentFoe();
            if (foe < 0 || _root == null) return false;
            Rect panel = _root.layout;
            return panel.width > 0 && TouchAim.Figure(Watch.Viewer.ViewCamera, Watch.Viewer.Drawn, foe, new Vector2(panel.width, panel.height), _figure);
        }

        /// <summary>
        /// A tap at <paramref name="panelPoint"/> (the panel's units, top-left origin), as fightui/target.js tapInWorld: on his man, the place it landed
        /// asked for (the click key); off him, his ring pulses to show where to tap and no blow is thrown.
        /// </summary>
        public void TapAt(Vector2 panelPoint)
        {
            Mark(panelPoint, false);
            if (!FoeFigure(out int foe)) { LastPlace = null; return; }
            FightUiPlace place = TouchAim.Place(panelPoint, _figure);
            LastPlace = place;
            if (place == null) { _nudgeAt = Now; return; }
            string key = TouchAim.KeyOf(place);
            _keyTaps.Add(key);
            LastKey = key;
            _litUntil = Now + LitFor;
            Vector2 zone = TouchAim.ZoneAt(place, _figure);
            float size = Mathf.Clamp((Mathf.Max(_figure[3].y, _figure[4].y) - _figure[0].y) * (place.Zone == FightParts.Head ? 0.16f : 0.24f), 26f, 70f);
            Place(_zoneMark, zone, size);
            _zoneMark.style.display = DisplayStyle.Flex;
            Wake(foe);
        }

        /// <summary>The panel point (top-left origin) of the opponent's particle <paramref name="particle"/> as drawn now, or null (the capture's proof tap).</summary>
        public Vector2? FoePoint(int particle)
        {
            if (Watch == null || Watch.Viewer == null || _root == null) return null;
            Camera cam = Watch.Viewer.ViewCamera;
            FrameBuffer frame = Watch.Viewer.Drawn;
            int foe = CurrentFoe();
            if (cam == null || frame == null || foe < 0 || foe >= frame.FighterCount) return null;
            Rect panel = _root.layout;
            Vector3 s = cam.WorldToScreenPoint(frame.Particle(foe, particle));
            if (s.z <= 0 || panel.width <= 0) return null;
            return new Vector2(s.x / cam.pixelWidth * panel.width, (cam.pixelHeight - s.y) / cam.pixelHeight * panel.height);
        }

        /// <summary>The click key a tap at <paramref name="panelPoint"/> would send now ("" off him): the capture's report.</summary>
        public string KeyAtPanel(Vector2 panelPoint) => FoeFigure(out _) ? TouchAim.KeyOf(TouchAim.Place(panelPoint, _figure)) ?? "" : "";

        private void Mark(Vector2 at, bool press)
        {
            if (_tapMark == null) return;
            float size = press ? 64f : 46f;
            Round(_tapMark, size);
            _tapMark.style.left = at.x - size / 2f; _tapMark.style.top = at.y - size / 2f;
            Border(_tapMark, 3f, press ? Gold : new Color(1f, 1f, 1f, 0.8f));
            _tapMark.style.display = DisplayStyle.Flex;
            _markAt = Now;
        }

        private static void Place(VisualElement e, Vector2 centre, float size)
        {
            Round(e, size);
            e.style.left = centre.x - size / 2f;
            e.style.top = centre.y - size / 2f;
        }

        private void Wake(int man) { if (man >= 0) _awake[man] = Now; }

        // ---- the word of a blow -----------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// A feel event (LiveFeel.Heard): a blow of the player's and how it went is told beside his man (fightui/kit.js fightUiOutcomeOf: landed a hit,
        /// glanced, blocked, his blade parried); anything to either man wakes the marker.
        /// </summary>
        private void Heard(FeelEvent e)
        {
            if (Watch == null || !Watch.Played) return;
            int me = Watch.Pad.Player;
            if (e.attacker >= 0) Wake(e.attacker);
            if (e.defender >= 0) Wake(e.defender);
            string outcome = OutcomeOf(e, me);
            if (outcome == null) return;
            Lang lang = Language();
            _toastName.text = MoveWords(e.punch, lang).ToUpperInvariant();
            _toastOutcome.text = HudWords.Of(lang, "fightui.outcome." + outcome).ToUpperInvariant();
            Color c = outcome == "hit" ? Ink : outcome == "glance" ? Hex(0xffe9a8) : outcome == "miss" ? Hex(0x8a93a6) : Hex(0xb7c3d0);
            _toastOutcome.style.color = c;
            Border(_toast, 1.5f, c);
            _toastAt = Now;
            _toastUntil = Now + CallSeconds + AfterOutcome;
        }

        /// <summary>kit.js fightUiOutcomeOf over a feel event of the player's blow (<paramref name="me"/> the man played): null if it is not one.</summary>
        public static string OutcomeOf(FeelEvent e, int me)
        {
            if (e == null || me < 0) return null;
            if (e.kind == "bladeBlock") return e.defender == me ? "parried" : null;
            if (e.attacker != me) return null;
            switch (e.kind)
            {
                case "landed": return "hit";
                case "glance": return "glance";
                case "blocked": return "blocked";
                case "parry": return "parried";
                case "shot": return e.defender < 0 ? "miss" : "hit";
                default: return null;
            }
        }

        /// <summary>A move's word: the touch table's for the fists' keys (HudWords action.*), else its key in words ("hammerOverhead": "Hammer overhead").</summary>
        public static string MoveWords(string move, Lang lang)
        {
            if (string.IsNullOrEmpty(move)) return "";
            // (the web's name for it: control.js MOVE_NAMES)
            string named = MoveNames.Of(move, lang);
            if (named != null) return LiveLaunch.Words != null && lang == Lang.Zh ? LiveLaunch.Words.Name(named) : named;
            string key = move == "lowKick" ? "action.LowKick" : move == "upElbow" ? "action.UpElbow" : move == "rHook" ? "action.RearHook" : "action." + char.ToUpperInvariant(move[0]) + move.Substring(1);
            string word = HudWords.Of(lang, key);
            if (word != key) return word;
            var words = new System.Text.StringBuilder();
            for (int i = 0; i < move.Length; i++)
            {
                if (char.IsUpper(move[i])) words.Append(' ');
                words.Append(i == 0 ? char.ToUpperInvariant(move[i]) : char.ToLowerInvariant(move[i]));
            }
            return words.ToString();
        }

        /// <summary>The foe's attack as it begins, small over his head (touch.js callIncoming): the hub's in-process strike name feeds it.</summary>
        public void ShowIncoming(string move)
        {
            if (_incoming == null) return;
            _incoming.text = MoveWords(move, Language()).ToUpperInvariant();
            _incomingAt = Now;
        }

        /// <summary>The language the controls are labelled in, set by a capture (null: the game's).</summary>
        public static Lang? LanguageOverride;

        /// <summary>The game's language as the menu keeps it (PrefKeys.Lang), else the system's.</summary>
        public static Lang Language() => LanguageOverride ?? LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString());

        // ---- each frame -------------------------------------------------------------------------------------------------------------------------

        /// <summary>An action pressed and let go at the next poll (Lock, Jump, Crawl).</summary>
        public void Tap(FightAction action)
        {
            if (action != FightAction.None) _taps.Add(action);
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveTouch.LateUpdate");

        private void LateUpdate()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            FrameBytes.Mark("between the parts");
            Refresh();
            FrameBytes.Mark("touch hud");
        }

        private void Refresh()
        {
            if (_root == null || Watch == null) return;
            if (_feel != Watch.Feel) { if (_feel != null) _feel.Heard -= Heard; _feel = Watch.Feel; if (_feel != null) _feel.Heard += Heard; }
            // (the language changed on the pause: the stick's, the jump's and the rest's words are set as they are built)
            if (_builtIn != Language()) { Build(KeptScheme()); return; }
            bool played = Live();
            _root.style.opacity = Veiled ? 0f : 1f;
            _root.style.display = played && !Away && !(Quiet && Pc && Scheme != TouchControls.Buttons) ? DisplayStyle.Flex : DisplayStyle.None;
            if (!played || Away) { _taps.Clear(); _keyTaps.Clear(); _held.Clear(); EndStick(); _gestures.Reset(); _pointers.Clear(); _askKnown = false; _askSeen = null; _incomingMove = null; return; }
            Relayout();
            float now = Now;
            Handle(_gestures.Tick(now));
            Paint(now);
        }

        // (words put together, kept until what they say changes)
        private string _actionOf, _actionSaid, _lockOf, _lockSaid;
        private Lang _actionIn, _lockIn;

        private void Paint(float now)
        {
            LiveJsFrames bout = Watch.Shown;
            LivePlayer me = bout.Player;
            LiveStatus status = bout.Status;
            int mine = Watch.Pad.Player;
            Lang lang = Language();

            // the hints fade once both the stick and the look have been used
            bool faded = _usedAt >= 0 && now - _usedAt > HintFade;
            _lookHint.style.opacity = faded || Quiet ? 0f : _usedLook ? 0.6f : 1f;   // (the battle screen's bar and arms stand where it would)
            _moveHint.style.opacity = faded ? 0f : _usedMove ? 0.6f : 1f;
            float mark = (now - _markAt) / MarkSeconds;
            _tapMark.style.display = mark < 1f ? DisplayStyle.Flex : DisplayStyle.None;
            if (mark < 1f) { _tapMark.style.opacity = 1f - mark; _tapMark.style.scale = new Scale(Vector3.one * Mathf.Lerp(0.6f, 1.25f, mark)); }

            // the buttons follow the fight
            if (me != null)
            {
                bool deflects = me.Can(LivePlayer.Deflects);
                _words[TouchPart.Guard].text = HudCase.Upper(HudWords.Of(lang, deflects ? "touch.deflect" : "touch.guard"));
                SetOn(TouchPart.Guard, _held.Contains(FightAction.Guard) || me.Is(LivePlayer.Guard), new Color(120 / 255f, 190 / 255f, 1f, 0.4f));
                _parts[TouchPart.Guard].style.opacity = me.Is(LivePlayer.Running) ? 0.45f : 1f;
                bool crawling = me.Is(LivePlayer.Crawling);
                _words[TouchPart.Crawl].text = HudCase.Upper(HudWords.Of(lang, crawling ? "touch.stand" : "touch.crawl"));
                SetOn(TouchPart.Crawl, crawling, new Color(127 / 255f, 224 / 255f, 192 / 255f, 0.42f));
                _parts[TouchPart.Crawl].style.opacity = status != null && status.Lock >= 0 && !crawling ? 0.4f : 1f;
                _parts[TouchPart.Jump].style.opacity = me.Can(LivePlayer.Jump) ? 1f : 0.4f;
                _parts[TouchPart.StepOut].style.opacity = me.Can(LivePlayer.StepOut) ? 1f : 0.45f;
                bool action = !string.IsNullOrEmpty(me.Action);
                if (action && (me.Action != _actionOf || lang != _actionIn)) { _actionOf = me.Action; _actionIn = lang; _actionSaid = ActionWords(me.Action, lang).ToUpperInvariant(); }
                _words[TouchPart.Action].text = action ? _actionSaid : HudCase.Upper(HudWords.Of(lang, "touch.action"));
                _parts[TouchPart.Action].style.opacity = action ? 1f : 0.3f;
                Border(_parts[TouchPart.Action], 2f, action ? Gold : new Color(1f, 1f, 1f, 0.35f));
                Show(TouchPart.Art, me.Can(LivePlayer.Art));
                Show(TouchPart.Swap, me.Can(LivePlayer.Swap));
                FrameBuffer drawn = Watch.Viewer != null ? Watch.Viewer.Drawn : null;
                bool mounted = drawn != null && mine >= 0 && mine < drawn.FighterCount && FrameFlags.Mounted(drawn.Flags[mine]);
                Show(TouchPart.Horse, mounted || me.Action == "mount");
            }
            bool locked = status != null && status.Lock >= 0 && status.Lock < bout.FighterCount;
            string lockedOn = locked ? bout.Fighter(status.Lock).Name : null;
            if (_lockSaid == null || lockedOn != _lockOf || lang != _lockIn)
            {
                _lockOf = lockedOn;
                _lockIn = lang;
                _lockSaid = (HudWords.Of(lang, locked ? "touch.locked" : "touch.lock") + (locked ? "\n" + FirstName(lockedOn) : "")).ToUpperInvariant();
            }
            _words[TouchPart.Lock].text = _lockSaid;
            SetOn(TouchPart.Lock, locked, Lock);
            _words[TouchPart.Lock].style.color = locked ? Ink : Hex(0xffd3dc);

            // the player's status
            if (status != null && mine >= 0 && mine < status.Men.Length && mine < bout.FighterCount)
            {
                LiveMan man = status.Men[mine];
                _statusName.text = HudCase.Upper(FirstName(bout.Fighter(mine).Name));
                string tag = man.State != 0 ? "touch.tag.down" : (man.Flags & LiveMan.Dazed) != 0 ? "touch.tag.dazed" : (man.Flags & LiveMan.Reeling) != 0 ? "touch.tag.reeling" : (man.Flags & LiveMan.BleedingFast) != 0 ? "touch.tag.bleeding" : null;
                _statusTag.text = tag != null ? HudWords.Of(lang, tag) : "";
                Fill(_statusHealth, man.Health, true);
                Fill(_statusStamina, man.Stamina, false);
                Fill(_statusAdrenaline, man.Adrenaline, false);
            }

            // his man: the ring on his chest (Body), the marker over his head, the word of the blow beside him
            bool seen = FoeFigure(out int foe);
            CSharpSim sim = Watch.Sim as CSharpSim;
            if (Scheme == TouchControls.Buttons) FanPaint();
            Asked(sim?.LastAsk, seen, now);
            // (the foe's blow as it begins, small over his head: touch.js callIncoming, the sim's own name for it)
            string coming = sim != null && foe >= 0 ? sim.StrikeOf(foe) : null;
            if (coming != null && coming != _incomingMove) ShowIncoming(coming);
            _incomingMove = coming;
            if (seen && Scheme == TouchControls.Target)
            {
                Place(_reticle, TouchAim.RingAt(_figure), TouchAim.RingSize(_figure));
                bool lit = now < _litUntil;
                float nudge = Mathf.Clamp01((now - _nudgeAt) / 0.6f);
                Border(_reticle, lit ? 3f : 2f, lit ? _askColour : new Color(1f, 1f, 1f, nudge < 1f ? 0.7f : 0.22f));
                _reticle.style.scale = new Scale(Vector3.one * (nudge < 1f ? Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((nudge - 0.6f) / 0.4f)) : 1f));
                _reticle.style.display = DisplayStyle.Flex;
            }
            else _reticle.style.display = DisplayStyle.None;
            if (now >= _litUntil) _zoneMark.style.display = DisplayStyle.None;
            else _zoneMark.style.opacity = Mathf.Clamp01((_litUntil - now) / 0.45f);

            bool markerShown = false;
            if (foe >= 0 && Watch.Viewer != null && Watch.Viewer.ViewCamera != null && Watch.Viewer.Drawn != null && foe < Watch.Viewer.Drawn.FighterCount)
            {
                Camera cam = Watch.Viewer.ViewCamera;
                Vector3 head = Watch.Viewer.Drawn.Particle(foe, Hacs.Sim.P.Head) + Vector3.up * 0.42f;
                Vector3 s = cam.WorldToScreenPoint(head);
                Rect panel = _root.layout;
                if (s.z > 0 && panel.width > 0 && cam.pixelWidth > 0)
                {
                    markerShown = true;
                    var at = new Vector2(s.x / cam.pixelWidth * panel.width, (cam.pixelHeight - s.y) / cam.pixelHeight * panel.height);
                    _marker.style.left = at.x - 46f;
                    _marker.style.top = at.y - 44f;
                    _markerName.text = HudCase.Upper(FirstName(bout.Fighter(foe).Name));
                    _markerName.style.color = locked && status.Lock == foe ? Lock : Ink;
                    if (status != null && foe < status.Men.Length) Fill(_markerHealth, status.Men[foe].Health, true);
                    bool fresh = _awake.TryGetValue(foe, out float woke) && now - woke < MarkerAwake;
                    _marker.style.opacity = (locked && status.Lock == foe) || fresh ? 1f : MarkerIdle;
                    _incoming.style.opacity = now - _incomingAt < IncomingSeconds ? 1f : 0f;
                    // (the toast beside him, on the side with more room)
                    bool right = at.x < panel.width * 0.5f;
                    _toast.style.left = right ? new StyleLength(at.x + 54f) : new StyleLength(StyleKeyword.Auto);
                    _toast.style.right = right ? new StyleLength(StyleKeyword.Auto) : new StyleLength(panel.width - at.x + 54f);
                    _toast.style.top = Mathf.Max(70f, at.y);
                }
            }
            _marker.style.display = markerShown ? DisplayStyle.Flex : DisplayStyle.None;
            bool toast = now < _toastUntil;
            _toast.style.display = toast ? DisplayStyle.Flex : DisplayStyle.None;
            if (toast) _toast.style.opacity = Mathf.Clamp01((_toastUntil - now) / 0.3f);
            // (a PC: the marker, the toast and the rings are the mouse's own, LiveMouse's, not drawn here)
            if (Pc) _marker.style.display = _toast.style.display = _reticle.style.display = _zoneMark.style.display = _tapMark.style.display = DisplayStyle.None;
            if (Pc && Quiet) foreach (KeyValuePair<TouchPart, VisualElement> part in _parts) if (part.Key < TouchPart.Strike0) part.Value.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// The player's blow as it is asked for (fightui/kit.js throwMove and marker.js markAim, from the sim's HostPad.LastAsk): the word of the blow at once,
        /// the ring and the place marked on his man in its kind's colour. How it went (the toast's outcome) is the feel event's, <see cref="Heard"/>.
        /// </summary>
        private void Asked(HostAsk ask, bool seen, float now)
        {
            if (!_askKnown) { _askKnown = true; _askSeen = ask; return; }
            if (ReferenceEquals(ask, _askSeen)) return;
            _askSeen = ask;
            if (ask == null) return;
            Color colour = ask.Group != null && GroupColour.TryGetValue(ask.Group, out Color c) ? c : Gold;
            _askColour = colour;
            _litUntil = now + LitFor;
            if (seen)
            {
                var place = new FightUiPlace { Zone = ask.Zone, Side = ask.ScreenSide };
                Vector2 zone = TouchAim.ZoneAt(place, _figure);
                float size = Mathf.Clamp((Mathf.Max(_figure[3].y, _figure[4].y) - _figure[0].y) * (ask.Zone == FightParts.Head ? 0.16f : 0.24f), 26f, 70f);
                Place(_zoneMark, zone, size);
                Border(_zoneMark, 3f, colour);
                _zoneMark.style.backgroundColor = new Color(colour.r, colour.g, colour.b, 0.12f);
                _zoneMark.style.opacity = 1f;
                _zoneMark.style.display = DisplayStyle.Flex;
            }
            _toastName.text = MoveWords(ask.Move, Language()).ToUpperInvariant();
            _toastOutcome.text = "";
            Border(_toast, 1.5f, colour);
            _toastAt = now;
            _toastUntil = now + CallSeconds + AfterOutcome;
            Wake(CurrentFoe());
        }

        private void SetOn(TouchPart part, bool on, Color colour)
        {
            if (!_parts.TryGetValue(part, out VisualElement b)) return;
            if (part == TouchPart.Lock) { b.style.backgroundColor = on ? colour : new Color(48 / 255f, 8 / 255f, 18 / 255f, 0.5f); Border(b, on ? 3f : 2f, on ? Hex(0xffd3dc) : Lock); return; }
            b.style.backgroundColor = on ? colour : new Color(Pit.r, Pit.g, Pit.b, 0.35f);
        }

        private void Show(TouchPart part, bool on)
        {
            if (_parts.TryGetValue(part, out VisualElement b)) b.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Fill(VisualElement fill, float share, bool health)
        {
            share = Mathf.Clamp01(share);
            fill.style.width = Length.Percent(share * 100f);
            if (health) fill.style.backgroundColor = share > 0.45f ? Color.Lerp(Gold, Hex(0x57d68d), (share - 0.45f) / 0.55f) : Color.Lerp(Hex(0xe0353b), Gold, share / 0.45f);
        }

        /// <summary>The special action's word (touch.js: t(`action.${name}`)): the touch table's where it has one, else the name in words.</summary>
        private static string ActionWords(string name, Lang lang)
        {
            string word = HudWords.Of(lang, "touch.action." + name);
            return word != "touch.action." + name ? word : MoveWords(name, lang);
        }

        /// <summary>touch.js firstNameOf: a man's first name; a rank or title gives way to the name after it; "The" keeps its word.</summary>
        public static string FirstName(string full)
        {
            if (string.IsNullOrEmpty(full)) return "";
            if (FirstNames.TryGetValue(full, out string kept)) return kept;
            if (FirstNames.Count >= 2048) FirstNames.Clear();
            return FirstNames[full] = MakeFirstName(full);
        }

        // (each made once: the HUDs ask for the same few names every frame)
        private static readonly Dictionary<string, string> FirstNames = new Dictionary<string, string>();

        private static string MakeFirstName(string full)
        {
            string[] words = full.Split(' ');
            if (words[0] == "The" && words.Length > 1) return "The " + words[1];
            return (words[0].EndsWith(".") || words[0] == "Sir" || words[0] == "Officer") && words.Length > 1 ? words[1] : words[0];
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        /// <summary>This frame's touches into <paramref name="keys"/>: the taps and the click keys pressed and let go, the held buttons and the stick pressed or let go as they changed.</summary>
        public void Poll(LiveKeys keys, double now)
        {
            foreach (string key in _keyTaps) { keys.Press(key, now); keys.Release(key, now); }
            _keyTaps.Clear();
            foreach (FightAction action in _taps) { keys.PressAction(action, now); keys.ReleaseAction(action, now); }
            _taps.Clear();
            // (the stick as the page's stick event: its throw while held, its end once)
            if (_stickHeld) { keys.Stick(_stickDelta.x, _stickDelta.y, _stickAmount); _stickSent = true; }
            else if (_stickSent) { keys.StickEnd(); _stickSent = false; }
            var want = new HashSet<FightAction>(_held);
            foreach (FightAction action in new List<FightAction>(_sent)) if (!want.Contains(action)) { keys.ReleaseAction(action, now); _sent.Remove(action); }
            foreach (FightAction action in want) if (_sent.Add(action)) keys.PressAction(action, now);
        }
    }
}
