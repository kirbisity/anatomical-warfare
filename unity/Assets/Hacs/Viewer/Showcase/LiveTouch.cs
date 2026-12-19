using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Hacs.Game.Host;
using Hacs.Menu;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The played duel's touch controls (lane 6, first pass), beside <see cref="LiveKeyboard"/>: they send the page's key names into the same
    /// <see cref="LiveKeys"/>, through <see cref="TouchControls"/>' one table. The scheme is the Settings screen's fight controls
    /// (PrefKeys.FightControls through DisplaySettings.Controls): "target" (the default) strikes where a tap lands on the opponent's drawn body (head,
    /// body, legs: the aim set and the strike thrown), "buttons" has a button for each strike. Both have a stick (w a s d) on the left and Guard, Run,
    /// Lock and Jump on the right. Shown only while a man is played, on a touch screen (a phone, or -hacsTouch on the command line).
    /// </summary>
    public sealed class LiveTouch : MonoBehaviour
    {
        public LiveWatch Watch;
        /// <summary>The scheme drawn ("target" or "buttons"); read from the setting when the controls open.</summary>
        public string Scheme { get; private set; } = TouchControls.Target;
        /// <summary>The last tap's part (the tests and the proof read it).</summary>
        public TouchZone LastZone { get; private set; }
        public VisualElement Root => _root;

        /// <summary>The controls are wanted on this device: a mobile player, a touch screen, or -hacsTouch.</summary>
        public static bool Wanted =>
            Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-hacsTouch") >= 0
#if ENABLE_INPUT_SYSTEM
            || UnityEngine.InputSystem.Touchscreen.current != null
#endif
            ;

        /// <summary>
        /// (mac/ui-fit) The smallest side of a control, in the panel's units (a button's height): the finger target HudPanelScale holds at a third of an
        /// inch or more (Apple's 44 pt and up), whatever the screen-height rule does to the rest of the HUD.
        /// </summary>
        public const float LeastTarget = ButtonHeight;

        private static LiveTouch _active;
        private readonly List<FightAction> _taps = new List<FightAction>();
        private readonly HashSet<FightAction> _held = new HashSet<FightAction>(), _sent = new HashSet<FightAction>();
        private readonly List<FightAction> _stick = new List<FightAction>();
        private object _bout;
        private UIDocument _doc;
        private VisualElement _host;
        private VisualElement _root, _surface, _stickBase, _stickKnob, _attacks;
        private Label _hint;
        private Vector2 _stickAt;
        private int _stickPointer = -1;
        private readonly Vector2[] _screen = new Vector2[15];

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

        private void OnEnable()
        {
            _active = this;
            _doc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            // (round 31: its scale kept by HudPanelScale; mac/ui-fit: its smallest control held at a finger's size or more)
            _doc.panelSettings = HudPanelScale.Load(gameObject, LeastTarget);
            _doc.sortingOrder = 11;
            Build(KeptScheme());
        }

        private void OnDisable()
        {
            if (_active == this) _active = null;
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

        /// <summary>The panel point (top-left origin) of the opponent's particle <paramref name="particle"/> as drawn now, or null (the capture's proof tap).</summary>
        public Vector2? FoePoint(int particle)
        {
            if (Watch == null || Watch.Viewer == null || _root == null) return null;
            Camera cam = Watch.Viewer.ViewCamera;
            FrameBuffer frame = Watch.Viewer.Drawn;
            int foe = Foe();
            if (cam == null || frame == null || foe < 0 || foe >= frame.FighterCount) return null;
            Rect panel = _root.layout;
            Vector3 s = cam.WorldToScreenPoint(frame.Particle(foe, particle));
            if (s.z <= 0 || panel.width <= 0) return null;
            return new Vector2(s.x / cam.pixelWidth * panel.width, (cam.pixelHeight - s.y) / cam.pixelHeight * panel.height);
        }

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
                // (the document's root is laid out by its content: a panel with nothing in the flow gave it no height, and the stick and buttons,
                // set from the bottom, were drawn above the screen. The root and ours fill the panel)
                top.style.flexGrow = 1;
            }
            _root = new VisualElement { name = "touch-root", pickingMode = PickingMode.Ignore };
            _root.style.position = Position.Absolute;
            _root.style.left = 0; _root.style.right = 0; _root.style.top = 0; _root.style.bottom = 0;
            top.Add(_root);

            // the tap surface (target): the whole screen under the buttons
            _surface = new VisualElement { name = "touch-surface", pickingMode = Scheme == TouchControls.Target ? PickingMode.Position : PickingMode.Ignore };
            _surface.style.position = Position.Absolute;
            _surface.style.left = 0; _surface.style.right = 0; _surface.style.top = 0; _surface.style.bottom = 0;
            _surface.RegisterCallback<PointerDownEvent>(OnSurfaceDown);
            _root.Add(_surface);

            _hint = new Label(Scheme == TouchControls.Target ? Hint(Language()) : "");
            _hint.pickingMode = PickingMode.Ignore;
            _hint.style.position = Position.Absolute;
            _hint.style.top = 80; _hint.style.left = 0; _hint.style.right = 0;
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            _hint.style.color = new Color(1f, 1f, 1f, 0.75f);
            _hint.style.fontSize = 13;
            _root.Add(_hint);

            // the stick, bottom left
            _stickBase = Disc("touch-stick", StickSize, new Color(1f, 1f, 1f, 0.12f));
            _stickBase.style.left = 24; _stickBase.style.bottom = Bottom;
            _stickKnob = Disc("touch-knob", KnobSize, new Color(1f, 1f, 1f, 0.35f));
            _stickKnob.pickingMode = PickingMode.Ignore;
            _stickKnob.style.left = KnobRest; _stickKnob.style.top = KnobRest;
            _stickBase.Add(_stickKnob);
            _stickBase.RegisterCallback<PointerDownEvent>(e => { _stickPointer = e.pointerId; _stickBase.CapturePointer(e.pointerId); MoveStick(e.localPosition); });
            _stickBase.RegisterCallback<PointerMoveEvent>(e => { if (e.pointerId == _stickPointer) MoveStick(e.localPosition); });
            _stickBase.RegisterCallback<PointerUpEvent>(e => { if (e.pointerId == _stickPointer) EndStick(); });
            _stickBase.RegisterCallback<PointerCaptureOutEvent>(e => EndStick());
            _root.Add(_stickBase);

            // Guard, Run, Lock, Jump: bottom right
            var common = Column("touch-common");
            common.style.right = 16; common.style.bottom = Bottom;
            Lang lang = Language();
            foreach (FightAction action in TouchControls.CommonButtons) common.Add(MakeButton(TouchControls.Label(action, lang), action, CommonWidth));
            _root.Add(common);

            // the strikes (buttons): two rows above the right cluster
            _attacks = new VisualElement { name = "touch-attacks", pickingMode = PickingMode.Ignore };
            _attacks.style.position = Position.Absolute;
            // (five a row, left of the right cluster, clear of the stick)
            _attacks.style.right = 16 + CommonWidth + 8 + 12; _attacks.style.bottom = Bottom;
            _attacks.style.width = 5 * (AttackWidth + 8) + 4;
            _attacks.style.flexDirection = FlexDirection.Row;
            _attacks.style.flexWrap = Wrap.Wrap;
            if (Scheme == TouchControls.Buttons)
                foreach (FightAction action in TouchControls.AttackButtons) _attacks.Add(MakeButton(TouchControls.Label(action, lang), action, AttackWidth));
            _root.Add(_attacks);
            // (mac/hud-legible: the hit badges are kept off the stick and the buttons)
            HudKeepOut.Set(this, new HudKeepOut.Zone(_stickBase), new HudKeepOut.Zone(common), new HudKeepOut.Zone(_attacks, true));
        }

        // (in the HUD panel's units: about 740 x 415 on a 16:9 screen, the panel scaled up to the screen; the bottom clear of the HUD's speed bar)
        private const float AttackWidth = 76, CommonWidth = 84, ButtonHeight = 48, Bottom = 52, StickSize = 140, KnobSize = 60, KnobRest = (StickSize - KnobSize) / 2;

        private static VisualElement Disc(string name, float size, Color colour)
        {
            var e = new VisualElement { name = name };
            e.style.position = Position.Absolute;
            e.style.width = size; e.style.height = size;
            e.style.backgroundColor = colour;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = size / 2;
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 2;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = new Color(1f, 1f, 1f, 0.4f);
            return e;
        }

        private static VisualElement Column(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.flexDirection = FlexDirection.ColumnReverse;
            return e;
        }

        /// <summary>The target scheme's line: each part's word (HudWords "part.*") and the strike a tap there throws.</summary>
        public static string Hint(Lang lang)
        {
            var parts = new List<string>();
            foreach (TouchZone zone in new[] { TouchZone.Head, TouchZone.Body, TouchZone.Legs })
                parts.Add(TouchControls.Word(zone, lang) + ": " + TouchControls.Label(TouchControls.StrikeFor(zone), lang));
            // (a middle dot between the parts: the label's runs of spaces collapse to one)
            return string.Join("  \u00B7  ", parts);
        }

        /// <summary>The language the controls are labelled in, set by a capture (null: the game's).</summary>
        public static Lang? LanguageOverride;

        /// <summary>The game's language as the menu keeps it (PrefKeys.Lang), else the system's.</summary>
        public static Lang Language() => LanguageOverride ?? LangChoice.Initial(PlayerPrefs.GetString(LangChoice.StorageKey, ""), Application.systemLanguage.ToString());

        private VisualElement MakeButton(string label, FightAction action, float width)
        {
            bool held = FightKeys.IsHeld(action);
            var b = new Label(label) { name = "touch-" + action };
            b.style.width = width; b.style.height = ButtonHeight;
            b.style.marginTop = b.style.marginBottom = b.style.marginLeft = b.style.marginRight = 4;
            b.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.style.fontSize = TouchControls.FontSizeFor(label, width);   // (shrunk to fit: "Roundhouse", a long ZH word)
            b.style.whiteSpace = WhiteSpace.NoWrap;
            b.style.color = Color.white;
            b.style.backgroundColor = new Color(0.08f, 0.08f, 0.1f, 0.55f);
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 12;
            b.style.borderTopWidth = b.style.borderBottomWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 2;
            b.style.borderTopColor = b.style.borderBottomColor = b.style.borderLeftColor = b.style.borderRightColor = new Color(0.85f, 0.7f, 0.37f, 0.8f);
            b.RegisterCallback<PointerDownEvent>(e =>
            {
                e.StopPropagation();
                if (held) { _held.Add(action); b.CapturePointer(e.pointerId); }
                else Tap(action);
                b.style.backgroundColor = new Color(0.85f, 0.7f, 0.37f, 0.6f);
            });
            b.RegisterCallback<PointerUpEvent>(e => { if (held) _held.Remove(action); b.style.backgroundColor = new Color(0.08f, 0.08f, 0.1f, 0.55f); });
            b.RegisterCallback<PointerCaptureOutEvent>(e => { if (held) _held.Remove(action); });
            return b;
        }

        /// <summary>An action pressed and let go at the next poll (a strike, Lock, Jump).</summary>
        public void Tap(FightAction action)
        {
            if (action != FightAction.None) _taps.Add(action);
        }

        /// <summary>A tap on the opponent's part (target): the strike that goes there (<see cref="TouchControls.StrikeFor"/>).</summary>
        public void TapZone(TouchZone zone)
        {
            LastZone = zone;
            Tap(TouchControls.StrikeFor(zone));
        }

        private void OnSurfaceDown(PointerDownEvent e)
        {
            if (e.target != _surface || Scheme != TouchControls.Target) return;
            TouchZone zone = ZoneAtPanel(e.position);
            if (zone != TouchZone.None) TapZone(zone);
            else LastZone = TouchZone.None;
        }

        /// <summary>The opponent's part under a panel point (top-left origin), from the drawn frame's particles through the view camera.</summary>
        public TouchZone ZoneAtPanel(Vector2 panelPoint)
        {
            if (Watch == null || Watch.Viewer == null || _root == null) return TouchZone.None;
            Camera cam = Watch.Viewer.ViewCamera;
            FrameBuffer frame = Watch.Viewer.Drawn;
            int foe = Foe();
            if (cam == null || frame == null || foe < 0 || foe >= frame.FighterCount) return TouchZone.None;
            Rect panel = _root.layout;
            if (panel.width <= 0 || cam.pixelWidth <= 0) return TouchZone.None;
            for (int p = 0; p < _screen.Length; p++)
            {
                Vector3 s = cam.WorldToScreenPoint(frame.Particle(foe, p));
                if (s.z <= 0) return TouchZone.None;
                _screen[p] = new Vector2(s.x / cam.pixelWidth * panel.width, (cam.pixelHeight - s.y) / cam.pixelHeight * panel.height);
            }
            return TouchControls.ZoneAt(panelPoint, _screen, panel.height * 0.06f);
        }

        /// <summary>The man struck at: the lock's, else in a duel the one not played.</summary>
        private int Foe()
        {
            LiveJsFrames bout = Watch.Shown;
            int me = Watch.Pad.Player;
            if (bout?.Status != null && bout.Status.Lock >= 0 && bout.Status.Lock != me) return bout.Status.Lock;
            return bout != null && bout.FighterCount == 2 && me >= 0 ? 1 - me : -1;
        }

        private void MoveStick(Vector2 local)
        {
            float half = _stickBase.layout.width > 0 ? _stickBase.layout.width / 2 : StickSize / 2;
            Vector2 d = local - new Vector2(half, half);
            if (d.magnitude > half) d = d.normalized * half;
            _stickKnob.style.left = half + d.x - KnobSize / 2; _stickKnob.style.top = half + d.y - KnobSize / 2;
            _stickAt = new Vector2(d.x, -d.y);   // (y up)
            _stick.Clear();
            _stick.AddRange(TouchControls.StickHeld(_stickAt, half * 0.25f));
        }

        private void EndStick()
        {
            _stickPointer = -1;
            _stickAt = Vector2.zero;
            _stick.Clear();
            if (_stickKnob != null) { _stickKnob.style.left = KnobRest; _stickKnob.style.top = KnobRest; }
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveTouch.LateUpdate");

        private void LateUpdate()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_root == null || Watch == null) return;
            bool played = Watch.Played && Watch.Shown != null;
            _root.style.display = played ? DisplayStyle.Flex : DisplayStyle.None;
            if (!ReferenceEquals(_bout, Watch.Shown)) _bout = Watch.Shown;
            if (!played) { _taps.Clear(); _held.Clear(); EndStick(); }
        }

        /// <summary>This frame's touches into <paramref name="keys"/> as named actions: the taps pressed and let go, the held buttons and the stick pressed or let go as they changed.</summary>
        public void Poll(LiveKeys keys, double now)
        {
            foreach (FightAction action in _taps) { keys.PressAction(action, now); keys.ReleaseAction(action, now); }
            _taps.Clear();
            var want = new HashSet<FightAction>(_held);
            foreach (FightAction action in _stick) want.Add(action);
            foreach (FightAction action in new List<FightAction>(_sent)) if (!want.Contains(action)) { keys.ReleaseAction(action, now); _sent.Remove(action); }
            foreach (FightAction action in want) if (_sent.Add(action)) keys.PressAction(action, now);
        }
    }
}
