using System;
using System.Globalization;

using UnityEngine;
using UnityEngine.UIElements;
using Hacs.Menu;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The live duel's HUD (slice LS4), in UI Toolkit with the page's look (index.html header.hud and banner, boxer.css; the design system's
    /// variables from Menu/UI/Theme.uss): each corner's card (his name, how he stands, health with the ghost of the harm still to come for the
    /// man played, stamina), the clock, the lock-on's name over the man it is on, the keys the page answers, the end's banner with Next bout, and the
    /// controls: ¼× 1× 4×, Pause, Restart (a new bout at the next seed), Watch / Play red / Play blue. Watching, only the mode strip shows (the
    /// viewer's own controls are up); playing, all of it, and the viewer's controls give way.
    /// </summary>
    public sealed class LiveHud : MonoBehaviour
    {
        public LiveWatch Watch;
        /// <summary>The live game (slice LS5), started from the menu: both cards and the clock show watching too, who plays is picked at the start (no Watch / Play strip), the banner's buttons are Again and Menu, and Menu is among the controls.</summary>
        public bool Game;
        /// <summary>Menu was pressed (the controls' button, or the banner's): the way back to the menu.</summary>
        public Action MenuRequested;
        /// <summary>The key legend is open (slice LS5): folded by default, the Keys button and F1 open it.</summary>
        public bool LegendOpen;
        /// <summary>The HUD's tree (the tests press its buttons: hud-again, hud-menu, hud-keys).</summary>
        public VisualElement Root => _root;

        private UIDocument _doc;
        private VisualElement _root, _hud, _keys, _banner, _controls, _loading, _again, _bannerMenu;
        private readonly Card[] _cards = new Card[2];
        private Label _clock, _lock, _bannerText, _pausedMark;
        private Button _pause, _keysButton, _menuButton;
        private VisualElement[] _modeStrip;
        private readonly Button[] _speeds = new Button[3], _modes = new Button[3];
        private static readonly float[] SpeedValues = { 0.25f, 1f, 4f };
        private string _keysFor;
        private static string W(string key) => HudWords.Of(LiveTouch.Language(), key);

        private sealed class Card
        {
            public VisualElement Root;
            public Label Name, Kd, You;
            public GradientFill Health;
            public VisualElement Due, Stamina, HealthBar, StaminaBar, Debt;
        }

        /// <summary>The page's screen effects (slice V1): the flash, the icons, the dark edges, the art's glare and name.</summary>
        public LiveScreenFx Fx => _fx;
        private LiveScreenFx _fx;

        private void OnEnable()
        {
            _doc = gameObject.GetComponent<UIDocument>() ?? gameObject.AddComponent<UIDocument>();
            // (a copy: the clip points it at a texture, and the asset is not to be changed by Play)
            _doc.panelSettings = HudPanelScale.Load(gameObject);   // (round 31: its scale kept by HudPanelScale, not asked of the screen every frame)
            _doc.sortingOrder = 10;
            Build();
        }

        private void OnDisable()
        {
            if (_doc != null) { Destroy(_doc.panelSettings); Destroy(_doc); }
            HudKeepOut.Clear(this);
            _fx?.Destroy(); _fx = null;
            _doc = null;
        }

        /// <summary>Draw the HUD into <paramref name="target"/> (cleared to nothing each frame) instead of over the screen: the clip lays it over its frames.</summary>
        public void RenderInto(RenderTexture target)
        {
            if (_doc == null) return;
            PanelSettings settings = _doc.panelSettings;
            settings.targetTexture = target;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0, 0, 0, 0);
        }

        private void Build()
        {
            VisualElement top = _doc.rootVisualElement;
            top.Clear();
            var sheet = Resources.Load<StyleSheet>("LiveHud/LiveHud");
            if (sheet != null) top.styleSheets.Add(sheet);
            top.pickingMode = PickingMode.Ignore;
            _root = Add(top, "hud-root");
            _root.pickingMode = PickingMode.Ignore;
            // (slice V1: the page's screen effects, under the cards)
            _fx?.Destroy();
            _fx = new LiveScreenFx(_root);

            _hud = Add(_root, "hud");
            _cards[0] = MakeCard(_hud, "red");
            _clock = new Label("0:00");
            _clock.AddToClassList("clock");
            _hud.Add(_clock);
            _cards[1] = MakeCard(_hud, "blue");

            _lock = new Label();
            _lock.AddToClassList("lock");
            _lock.pickingMode = PickingMode.Ignore;
            _root.Add(_lock);

            _keys = Add(_root, "keys");

            _pausedMark = new Label("PAUSED");
            _pausedMark.AddToClassList("paused-mark");
            _root.Add(_pausedMark);

            _banner = Add(_root, "banner");
            _bannerText = new Label();
            _bannerText.AddToClassList("banner-text");
            _banner.Add(_bannerText);
            VisualElement actions = Add(_banner, "banner-actions");
            // (main.js #banner-again: the same men, the next seed; #banner-menu: home)
            Button again = MakeButton(W("rematch"), Again, "primary");
            again.name = "hud-again";
            actions.Add(again);
            Button bannerMenu = MakeButton(W("menu"), RequestMenu);
            bannerMenu.name = "hud-banner-menu";
            actions.Add(bannerMenu);
            _bannerMenu = bannerMenu;
            _again = again;

            _loading = Add(_root, "loading");
            var loadingText = new Label(W("loadingDuel").ToUpperInvariant());
            loadingText.AddToClassList("loading-text");
            _loading.Add(loadingText);
            Show(_loading, false);

            _controls = Add(_root, "controls");
            VisualElement speeds = Add(_controls, "seg");
            string[] speedLabels = { "¼×", "1×", "4×" };
            for (int i = 0; i < 3; i++)
            {
                float speed = SpeedValues[i];
                speeds.Add(_speeds[i] = MakeButton(speedLabels[i], () => Watch?.Viewer?.Playback.SetSpeed(speed)));
            }
            VisualElement transport = Add(_controls, "seg");
            transport.Add(_pause = MakeButton("Pause", TogglePause));
            transport.Add(MakeButton(W("restart"), Again));
            VisualElement modes = Add(_controls, "seg");
            VisualElement go = Add(_controls, "seg");
            go.Add(_keysButton = MakeButton("Keys (F1)", () => LegendOpen = !LegendOpen));
            _keysButton.name = "hud-keys";
            go.Add(_menuButton = MakeButton(W("menu"), RequestMenu));
            _menuButton.name = "hud-menu";
            _modeStrip = new[] { modes, go };
            string[] modeLabels = { "Watch", "Play red", "Play blue" };
            for (int i = 0; i < 3; i++)
            {
                int player = i - 1;
                modes.Add(_modes[i] = MakeButton(modeLabels[i], () => Watch?.Play(player)));
            }
            // (mac/hud-legible: the hit badges are kept off the cards, the clock, the controls' strip and the key legend)
            HudKeepOut.Set(this, new HudKeepOut.Zone(_cards[0].Root), new HudKeepOut.Zone(_cards[1].Root), new HudKeepOut.Zone(_clock),
                new HudKeepOut.Zone(_controls, true), new HudKeepOut.Zone(_keys));
        }

        private static VisualElement Add(VisualElement parent, string cls)
        {
            var e = new VisualElement();
            e.AddToClassList(cls);
            parent.Add(e);
            return e;
        }

        private static Button MakeButton(string text, Action click, string extra = null)
        {
            var b = new Button(click) { text = text, focusable = false };
            b.AddToClassList("hud-button");
            if (extra != null) b.AddToClassList(extra);
            return b;
        }

        private static Card MakeCard(VisualElement parent, string corner)
        {
            var c = new Card { Root = Add(parent, "card") };
            c.Root.AddToClassList(corner);
            c.Root.pickingMode = PickingMode.Ignore;
            VisualElement top = Add(c.Root, "card-top");
            c.Name = new Label(); c.Name.AddToClassList("card-name"); top.Add(c.Name);
            c.Kd = new Label(); c.Kd.AddToClassList("card-kd"); top.Add(c.Kd);
            VisualElement health = Add(c.Root, "bar");
            health.AddToClassList("health");
            c.Health = new GradientFill();
            c.Health.AddToClassList("bar-fill");
            health.Add(c.Health);
            c.Due = Add(health, "bar-due");
            c.HealthBar = health;
            VisualElement stamina = Add(c.Root, "bar");
            stamina.AddToClassList("stamina");
            c.Stamina = Add(stamina, "bar-fill");
            c.StaminaBar = stamina;
            c.Debt = Add(stamina, "bar-debt");
            c.Debt.style.display = DisplayStyle.None;
            c.You = new Label("YOU"); c.You.AddToClassList("card-you"); c.Root.Add(c.You);
            return c;
        }

        /// <summary>Another bout of the same men at the next seed (main.js newBoutSteps; the man played stays).</summary>
        public void Again() => Watch?.NewBout(Watch.Seed + 1);

        /// <summary>Back to the menu: the sidecar is closed, then the menu scene is loaded.</summary>
        public void RequestMenu()
        {
            if (MenuRequested != null) MenuRequested();
            else Watch?.Stop();
        }

        private void TogglePause()
        {
            if (Watch?.Viewer == null) return;
            Watch.Viewer.Playback.Playing = !Watch.Viewer.Playback.Playing;
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.LiveHud.LateUpdate");

        private void LateUpdate()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_root == null || Watch == null) return;
            FrameCost.Skip();
            LiveJsFrames bout = Watch.Shown;
            bool played = Watch.Played;
            bool open = bout != null && bout.Status != null;
            // (slice LS5: in the game the cards, the speeds and Pause show watching too)
            bool full = played || Game;
            _fx?.Update(Watch, open, _root.layout);
#if ENABLE_INPUT_SYSTEM
            if (played && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame) LegendOpen = !LegendOpen;
#endif
            Show(_hud, open && full);
            // (mac/phone-controls: on a touch screen the web's phone HUD: no key legend, no Keys (F1), no speeds; while a man is played his status is
            // low at the left (LiveTouch) and the corner cards give way (boxer.css body.playing .hud .card); the footer of Menu, Pause and Restart and the
            // clock kept clear of the safe area)
            bool touch = Touch;
            TouchFit(touch);
            for (int i = 0; i < 2; i++) _cards[i].Root.style.display = touch && played ? DisplayStyle.None : DisplayStyle.Flex;
            Show(_keys, open && played && LegendOpen && !touch);
            Show(_controls, open);
            Show(_loading, Game && !open);
            _controls.EnableInClassList("watching", !full);
            for (int i = 0; i < 3; i++) _speeds[i].parent.style.display = full && !touch ? DisplayStyle.Flex : DisplayStyle.None;
            _pause.parent.style.display = full ? DisplayStyle.Flex : DisplayStyle.None;
            _modeStrip[0].style.display = Game ? DisplayStyle.None : DisplayStyle.Flex;
            _modeStrip[1].style.display = Game ? DisplayStyle.Flex : DisplayStyle.None;
            _keysButton.style.display = played && !touch ? DisplayStyle.Flex : DisplayStyle.None;
            _keysButton.EnableInClassList("on", LegendOpen);
            _bannerMenu.style.display = Game ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < 3; i++) _modes[i].EnableInClassList("on", Watch.Pad.Player == i - 1);
            if (!open) { Show(_banner, false); Show(_lock, false); Show(_pausedMark, false); return; }
            Playback playback = Watch.Viewer.Playback;
            for (int i = 0; i < 3; i++) _speeds[i].EnableInClassList("on", Mathf.Abs(playback.Speed - SpeedValues[i]) < 1e-4f);
            _pause.text = playback.Playing ? "Pause" : "Resume";
            Show(_pausedMark, full && !playback.Playing);

            LiveStatus status = bout.Status;
            _clock.text = Clock(status.Time);
            for (int i = 0; i < 2 && i < status.Men.Length && i < bout.FighterCount; i++) Paint(_cards[i], bout, status, i);
            if (played && _keysFor != Watch.Sim?.KeyMapJson) FillKeys(Watch.Sim?.KeyMapJson);

            // the lock-on's name over the man it is on
            LivePlayer me = bout.Player;
            bool locked = played && me != null && me.HasFoe && status.Lock >= 0 && status.Lock < bout.FighterCount && Watch.Viewer.ViewCamera != null;
            if (locked)
            {
                Camera cam = Watch.Viewer.ViewCamera;
                var head = new Vector3((float)me.FoeX, (float)me.FoeY + 1.05f, (float)-me.FoeZ);
                Vector3 screen = cam.WorldToScreenPoint(head);
                Rect panel = _root.layout;
                locked = screen.z > 0 && panel.width > 0 && cam.pixelWidth > 0;
                if (locked)
                {
                    // (the camera's pixels to the panel's units: the screen's, or the clip's texture's)
                    _lock.style.left = screen.x / cam.pixelWidth * panel.width;
                    _lock.style.top = (cam.pixelHeight - screen.y) / cam.pixelHeight * panel.height;
                    _lock.text = bout.Fighter(status.Lock).Name.ToUpperInvariant();
                }
            }
            Show(_lock, locked);

            LiveBanner banner = bout.Banner;
            bool ended = banner != null && !string.IsNullOrEmpty(banner.text) && !Watch.MomentPlaying;   // (main.js: the result waits for the moment playing out)
            if (ended) _bannerText.text = HudWords.Wins(LiveTouch.Language(), banner.kind, banner.name).ToUpperInvariant();
            Show(_banner, ended);
        }

        /// <summary>(mac/phone-controls) The HUD is the touch screen's: LiveTouch's controls are drawn (a phone, -hacsTouch); a test may set it.</summary>
        public bool Touch { get => _touchSet ?? LiveTouch.Wanted; set => _touchSet = value; }
        private bool? _touchSet;
        private bool _touchFitted;

        /// <summary>On a touch screen: the clock under the safe area's top, the footer over its bottom, its buttons a finger tall (44 pt).</summary>
        private void TouchFit(bool touch)
        {
            if (!touch) { if (_touchFitted) { _hud.style.top = StyleKeyword.Null; _controls.style.bottom = StyleKeyword.Null; _touchFitted = false; } return; }
            Rect panel = _root.layout;
            if (!(panel.width > 0) || !(panel.height > 0)) return;
            TouchLayout.Insets safe = LiveTouch.SafeOverride ?? TouchLayout.FromSafeArea(Screen.safeArea, new Vector2(Screen.width, Screen.height), new Vector2(panel.width, panel.height));
            _hud.style.top = 10f + safe.Top;
            _controls.style.bottom = 6f + safe.Bottom;
            if (_touchFitted) return;
            _touchFitted = true;
            foreach (Button b in _controls.Query<Button>().ToList()) { b.style.minHeight = TouchLayout.Least; b.style.minWidth = TouchLayout.Least; }
        }

        /// <summary>Slice V2: whose health bar bleeds now, and the pulse of its edge (0..1): the tests and the proof read them.</summary>
        public readonly bool[] Bleeding = new bool[2];
        public float BleedPulse;

        private void Paint(Card card, LiveJsFrames bout, LiveStatus status, int i)
        {
            LiveMan man = status.Men[i];
            card.Name.text = bout.Fighter(i).Name.ToUpperInvariant();
            // (main.js updateHud: the card's corner words, healthbar.js the bars)
            card.Kd.text = man.State == 2 ? "OUT" : man.State == 1 ? "DOWN" : (man.Flags & LiveMan.Panicked) != 0 ? "PANIC" : (man.Flags & LiveMan.Dazed) != 0 ? "DAZED"
                : (man.Flags & LiveMan.Reeling) != 0 ? "REELING" : "KD " + man.Knockdowns;
            float now = Mathf.Clamp01(man.Health);
            card.Health.style.width = Length.Percent(Mathf.Round(now * 100));
            card.Health.Share = now;
            bool own = Watch.Pad.Player == i;
            float to = own ? Mathf.Clamp01(man.HealthDue) : now;
            bool ghost = now - to >= 0.005f;
            card.Due.style.display = ghost ? DisplayStyle.Flex : DisplayStyle.None;
            card.Due.style.left = Length.Percent(to * 100);
            card.Due.style.width = Length.Percent(Mathf.Max(0, now - to) * 100);
            card.Stamina.style.width = Length.Percent(Mathf.Clamp01(man.Stamina) * 100);
            // (slice V2, overdraftview.js paintStamina: in the overdraft the bar goes dark red, a red segment growing from the left for how deep the man played is)
            LookMe me = own ? bout.Me : null;
            float debt = me != null ? Mathf.Clamp01((float)me.debt) : 0f;
            card.StaminaBar.EnableInClassList("overdrawn", debt > 0f);
            card.Debt.style.display = debt > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            if (debt > 0f) card.Debt.style.width = Length.Percent(Mathf.Round(debt * 100));
            // (slice V2, main.js 2537 and boxer.css 422-425: bleeding fast, the bar's blood runs out of it: red streaks draining left 40 px in 0.6 s, the bar's edge pulsing over 0.9 s)
            bool bleeding = (man.Flags & LiveMan.BleedingFast) != 0;
            if (bleeding != card.Health.Bleeding) { card.Health.Bleeding = bleeding; card.Health.MarkDirtyRepaint(); if (!bleeding) card.HealthBar.style.borderTopColor = card.HealthBar.style.borderBottomColor = card.HealthBar.style.borderLeftColor = card.HealthBar.style.borderRightColor = StyleKeyword.Null; }
            if (bleeding)
            {
                double t = Time.unscaledTimeAsDouble;
                card.Health.Drain = (float)(t / 0.6 % 1.0);
                card.Health.MarkDirtyRepaint();
                // (ease-in-out between the two keyframes: a 1 px edge of rgba(255, 40, 60, 0.4) to 0.95; the 9 px glow of the peak is not drawn: UI Toolkit has no box shadow)
                float pulse = 0.5f - 0.5f * Mathf.Cos((float)(t / 0.9 * 2 * Math.PI));
                var edge = new Color(1f, 40 / 255f, 60 / 255f, Mathf.Lerp(0.4f, 0.95f, pulse));
                card.HealthBar.style.borderTopColor = card.HealthBar.style.borderBottomColor = card.HealthBar.style.borderLeftColor = card.HealthBar.style.borderRightColor = edge;
                BleedPulse = pulse;
            }
            Bleeding[i] = bleeding;
            card.You.style.display = own ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static string Clock(double seconds)
        {
            int s = Math.Max(0, (int)Math.Floor(seconds));
            return (s / 60).ToString(CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        [Serializable] private class KeyMap { public KeyMapAttack[] attacks; public KeyMapOther[] others; public double guardTap; }
        [Serializable] private class KeyMapAttack { public string key, move, label, kind; }
        [Serializable] private class KeyMapOther { public string key, label, what; }

        // (the keys the page answers: pad.mjs keyMap, sent at the end of the sidecar's hello)
        private void FillKeys(string json)
        {
            _keysFor = json;
            _keys.Clear();
            if (string.IsNullOrEmpty(json)) return;
            KeyMap map;
            try { map = JsonUtility.FromJson<KeyMap>(json); } catch (Exception) { return; }
            if (map.others != null) foreach (KeyMapOther o in map.others) AddKey(Cap(o.key), o.label);
            if (map.attacks != null) foreach (KeyMapAttack a in map.attacks) AddKey(Cap(a.key), a.label);
            // (slice P-INPUT: a man holding a weapon strikes with it on these hand keys, as a tap on him does (HostPad.ArmedKey); the click is the page's tap)
            // (round 21: the two rows in the game's language, as the HUD's other words: HudWords)
            Lang lang = LiveTouch.Language();
            AddKey("J K U Y", HudWords.Of(lang, "keys.armed"));
            AddKey(HudWords.Of(lang, "keys.clickCap"), HudWords.Of(lang, "keys.click"));
        }

        private void AddKey(string cap, string label)
        {
            VisualElement row = Add(_keys, "keys-row");
            var k = new Label(cap); k.AddToClassList("key-cap"); row.Add(k);
            var l = new Label(label); l.AddToClassList("key-label"); row.Add(l);
        }

        private static string Cap(string key) => key == " " ? "Space" : key == "tab" ? "Tab" : key == "shift" ? "Shift" : key.ToUpperInvariant();

        private static void Show(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The health bar's fill: boxer.css 416's linear-gradient(90deg, #e0353b, gold 45%, #57d68d) over the fill's own width, drawn as two quads.</summary>
        private sealed class GradientFill : VisualElement
        {
            public float Share = 1f;
            /// <summary>Bleeding fast (boxer.css 423): the fill is red streaks, 10 px of #b3121e and 10 of #e0353b, moving left by <see cref="Drain"/> of 40 px.</summary>
            public bool Bleeding;
            public float Drain;
            private static readonly Color Dark = new Color32(0xb3, 0x12, 0x1e, 0xff);
            private static readonly Color Red = new Color32(0xe0, 0x35, 0x3b, 0xff), Gold = new Color32(0xd8, 0xb2, 0x5e, 0xff), Green = new Color32(0x57, 0xd6, 0x8d, 0xff);

            public GradientFill() => generateVisualContent += Draw;

            private void Draw(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 0 || r.height <= 0) return;
                if (Bleeding)
                {
                    // (repeating-linear-gradient(90deg, #b3121e 0 10px, #e0353b 10px 20px), its position moved left)
                    float start = r.xMin - Drain * 40f;
                    int first = Mathf.FloorToInt((r.xMin - start) / 10f), last = Mathf.CeilToInt((r.xMax - start) / 10f);
                    int bands = Mathf.Clamp(last - first, 1, 80);
                    MeshWriteData stripes = mgc.Allocate(bands * 4, bands * 6);
                    for (int b = 0; b < bands; b++)
                    {
                        float x0 = Mathf.Max(r.xMin, start + (first + b) * 10f), x1 = Mathf.Min(r.xMax, start + (first + b + 1) * 10f);
                        Color c = ((first + b) & 1) == 0 ? Dark : Red;
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x0, r.yMin, Vertex.nearZ), tint = c });
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x1, r.yMin, Vertex.nearZ), tint = c });
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x1, r.yMax, Vertex.nearZ), tint = c });
                        stripes.SetNextVertex(new Vertex { position = new Vector3(x0, r.yMax, Vertex.nearZ), tint = c });
                        int n = b * 4;
                        stripes.SetNextIndex((ushort)n); stripes.SetNextIndex((ushort)(n + 1)); stripes.SetNextIndex((ushort)(n + 2));
                        stripes.SetNextIndex((ushort)n); stripes.SetNextIndex((ushort)(n + 2)); stripes.SetNextIndex((ushort)(n + 3));
                    }
                    return;
                }
                MeshWriteData mesh = mgc.Allocate(6, 12);
                float mid = r.xMin + r.width * 0.45f;
                Vertex V(float x, float y, Color c) => new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = c };
                mesh.SetAllVertices(new[]
                {
                    V(r.xMin, r.yMin, Red), V(mid, r.yMin, Gold), V(r.xMax, r.yMin, Green),
                    V(r.xMin, r.yMax, Red), V(mid, r.yMax, Gold), V(r.xMax, r.yMax, Green),
                });
                mesh.SetAllIndices(new ushort[] { 0, 1, 4, 0, 4, 3, 1, 2, 5, 1, 5, 4 });
            }
        }
    }
}
