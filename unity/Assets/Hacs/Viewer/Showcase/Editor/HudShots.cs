using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (round 31) Stills of the live battle's HUD and of the menu it goes back to, for before-and-after proof of a UI change, in BigBattleProof's batch
    /// editor (<c>-hudShots DIR</c>): a batch editor draws no screen, so each UI document is drawn into a texture of its own (a copy of its panel
    /// settings pointed at it; the asset is not changed), and each still is the camera's frame with the documents laid over it in their order (and
    /// each document's own layer apart, for an exact comparison). The HUD's buttons are pressed as a player presses them (a submit on the button):
    /// the battle (1), Pause (2), Resume (3), Menu (4: the menu scene, after it opens). Then the editor quits.
    /// </summary>
    public static class HudShots
    {
        private static string _dir;
        private static double _start = -1;
        private static int _step;
        private static readonly Dictionary<UIDocument, RenderTexture> Layers = new Dictionary<UIDocument, RenderTexture>();
        private static readonly List<PanelSettings> Copies = new List<PanelSettings>();

        public static bool On => _dir != null;
        public static bool Done { get; private set; }

        public static void Configure() => _dir = ShowcaseCapture.Argument("-hudShots");

        private static float Dpi => float.TryParse(ShowcaseCapture.Argument("-hudDpi"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d) ? d : 0f;

        /// <summary>Each editor tick in Play; <paramref name="frame"/> is the target the cameras draw into.</summary>
        public static void Tick(RenderTexture frame)
        {
            if (!On || Done || frame == null) return;
            Aim(frame);
            ShowTouch();
            if (_start < 0)
            {
                LiveWatch live = Object.FindAnyObjectByType<LiveWatch>();
                if (live == null || live.Shown == null || live.Shown.Status == null || live.Shown.Status.Frames <= 0) return;
                _start = EditorApplication.timeSinceStartup;
                Directory.CreateDirectory(_dir);
                return;
            }
            double t = EditorApplication.timeSinceStartup - _start;
            switch (_step)
            {
                case 0: if (Badged && !_badged && t > 5.5) { _badged = true; Badges(frame); } if (t > 6) { Shot("1-battle", frame); _step++; } break;
                case 1: if (t > 7) { Press("Pause"); _step++; } break;
                case 2: if (t > 8) { Shot("2-paused", frame); _step++; } break;
                case 3: if (t > 9) { Press("Resume"); _step++; } break;
                case 4: if (t > 10) { Shot("3-resumed", frame); _step++; } break;
                case 5: if (t > 11) { Press("Menu"); _step++; } break;
                case 6: if (t > 18 && SceneManager.GetActiveScene().name != "Showcase") { Shot("4-menu", frame); _step++; Done = true; } else if (t > 40) { Debug.LogError("[hudshots] the menu did not open"); Done = true; } break;
            }
        }

        // (mac/ui-fit, -hudTouch: the touch controls (LiveTouch, there with -hacsTouch) drawn with every button, as when a man is played: the proof's
        // battles are watched, where the controls hide. Their watch is let go so they stay shown; the battle goes on without them)
        private static bool _touchShown;

        private static void ShowTouch()
        {
            if (_touchShown || System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hudTouch") < 0) return;
            LiveTouch touch = Object.FindAnyObjectByType<LiveTouch>();
            if (touch == null || !touch.TryGetComponent(out UIDocument doc) || !Layers.ContainsKey(doc)) return;
            // (built again here with the buttons scheme: every control)
            touch.Watch = null;
            touch.Build(TouchControls.Buttons);
            if (touch.Root == null) return;
            touch.Root.style.display = DisplayStyle.Flex;
            _touchShown = true;
            Debug.Log("[hudshots] touch controls shown");
        }

        /// <summary>Each UI document drawn into a texture of its own, as it comes.</summary>
        private static void Aim(RenderTexture frame)
        {
            foreach (UIDocument doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (Layers.ContainsKey(doc) || doc.panelSettings == null) continue;
                var layer = new RenderTexture(frame.width, frame.height, 24, RenderTextureFormat.ARGB32) { name = "hud shots " + doc.name };
                bool touch = doc.TryGetComponent(out LiveTouch _);
                // (the touch controls' document is pointed at the texture in place, as LiveTouch.RenderInto does: its settings are LiveTouch's own
                // copy, not the asset, and LiveTouch destroys them when it ends)
                PanelSettings settings = touch ? doc.panelSettings : Object.Instantiate(doc.panelSettings);
                if (!touch) settings.name = doc.panelSettings.name + " (hud shots)";
                settings.targetTexture = layer;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0, 0, 0, 0);
                if (!touch) { doc.panelSettings = settings; Copies.Add(settings); }
                Scaled.Add((settings, touch));
                Debug.Log("[hudshots] layer " + doc.name + (touch ? " (the touch controls)" : ""));
                Layers[doc] = layer;
            }
            // (the panel's own scale rule kept: HudPanelScale's copies are ConstantPixelSize at the screen's dpi already; mac/ui-fit -hudDpi N: the
            // scale they take on a screen of N dpi and the still's size, as Windows reports its display scaling: 96 at 100%, 120 at 125%, 144 at 150%;
            // set each tick, over HudPanelScale's own keeping of the touch controls' settings)
            if (Dpi <= 0f) return;
            PanelSettings asset = Resources.Load<PanelSettings>("LiveHud/LiveHudPanel");
            foreach (var (settings, touch) in Scaled)
            {
                if (settings == null || settings.scaleMode != PanelScaleMode.ConstantPixelSize || !settings.name.StartsWith("LiveHudPanel")) continue;
                // (mac/phone-controls: a phone's panels, and the touch controls anywhere, are drawn at the web's CSS px)
                settings.scale = HudPanelScale.Phone || touch ? HudPanelScale.WebScale(Dpi, HudPanelScale.Phone)
                    : HudPanelScale.ScaleFor(Dpi, asset.fallbackDpi, asset.referenceDpi, asset.scale, frame.width, frame.height, 0f);
            }
        }

        // (mac/hud-legible, -hudBadges: two hit badges (KNOCKED OFF, DOWN) put on one man and two on another just before the first still, as the moments
        // would put them, each pair stood on a HUD panel (LiveScreenFx.ProofShift): one on the speed and Menu strip, one on the strength bar. Without
        // the clamp they are drawn over the panels; with it, lifted off them)
        private static bool _badged;
        private static bool Badged => System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hudBadges") >= 0;

        private static void Badges(RenderTexture frame)
        {
            LiveWatch live = Object.FindAnyObjectByType<LiveWatch>();
            LiveHud hud = Object.FindAnyObjectByType<LiveHud>();
            Camera cam = live != null && live.Viewer != null ? live.Viewer.ViewCamera : null;
            FrameBuffer drawn = live != null && live.Viewer != null ? live.Viewer.Drawn : null;
            if (cam == null || drawn == null || hud == null || hud.Fx == null || hud.Root == null) { Debug.LogWarning("[hudshots] no camera or HUD for the badges"); return; }
            Rect panel = hud.Root.layout;
            // (the targets in the panel's units: the bottom-centre of a badge on the Pause button, and on the strength bar's right half)
            var targets = new[] { new Vector2(panel.width * 0.5f + 10f, panel.height - 16f), new Vector2(panel.width * 0.62f, 100f) };
            int placed = 0;
            for (int f = 0; f < drawn.FighterCount && placed < targets.Length; f++)
            {
                Vector3 at = drawn.Particle(f, 0);
                at.y += 0.25f;
                Vector3 s = cam.WorldToScreenPoint(at);
                if (s.z <= 0) continue;
                var point = new Vector2(s.x / cam.pixelWidth * panel.width, (cam.pixelHeight - s.y) / cam.pixelHeight * panel.height);
                hud.Fx.ProofShift[f] = targets[placed] - point;
                double now = live.Now - 0.5;
                live.Feel.IconList.Add(new LiveFeel.Icon { Kind = "accessory", Fighter = f, Particle = 0, Start = now });
                live.Feel.IconList.Add(new LiveFeel.Icon { Kind = "knockdown", Fighter = f, Particle = 0, Start = now + 0.01 });
                Debug.Log("[hudshots] badges on man " + f + " stood at " + targets[placed]);
                placed++;
            }
        }

        private static readonly List<(PanelSettings Settings, bool Touch)> Scaled = new List<(PanelSettings, bool)>();

        private static void Press(string text)
        {
            foreach (UIDocument doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                foreach (Button b in doc.rootVisualElement.Query<Button>().ToList())
                {
                    if (b.text != text || b.resolvedStyle.display == DisplayStyle.None || !b.enabledInHierarchy) continue;
                    using (NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
                    Debug.Log("[hudshots] pressed " + text + " on " + doc.name);
                    return;
                }
            Debug.LogWarning("[hudshots] no shown button " + text);
        }

        private static void Shot(string name, RenderTexture frame)
        {
            Texture2D image = Read(frame);
            Color32[] under = image.GetPixels32();
            var docs = new List<UIDocument>();
            foreach (var kv in Layers) if (kv.Key != null && kv.Key.isActiveAndEnabled) docs.Add(kv.Key);
            docs.Sort((a, b) => a.panelSettings.sortingOrder.CompareTo(b.panelSettings.sortingOrder));
            var fit = new System.Text.StringBuilder();
            foreach (UIDocument doc in docs)
            {
                // (mac/ui-fit: each shown text that does not fit its frame, named in fit.txt)
                List<string> cut = UiFit.Check(doc.rootVisualElement);
                fit.Append("== ").Append(name).Append(' ').Append(doc.name).Append(" (scale ").Append(doc.panelSettings.scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)).Append("): ").Append(cut.Count).Append(" not fitting\n");
                foreach (string line in cut) fit.Append("  ").Append(line).Append('\n');
                Texture2D layer = Read(Layers[doc]);
                File.WriteAllBytes(Path.Combine(_dir, name + "-layer-" + doc.name.Replace(' ', '_') + ".png"), layer.EncodeToPNG());
                Color32[] over = layer.GetPixels32();
                for (int i = 0; i < under.Length; i++)
                {
                    int a = over[i].a;
                    if (a == 0) continue;
                    // (UI Toolkit's colours in a texture are premultiplied by their alpha)
                    under[i] = new Color32((byte)Mathf.Min(255, over[i].r + under[i].r * (255 - a) / 255), (byte)Mathf.Min(255, over[i].g + under[i].g * (255 - a) / 255),
                        (byte)Mathf.Min(255, over[i].b + under[i].b * (255 - a) / 255), 255);
                }
                Object.DestroyImmediate(layer);
            }
            File.AppendAllText(Path.Combine(_dir, "fit.txt"), fit.ToString());
            image.SetPixels32(under);
            File.WriteAllBytes(Path.Combine(_dir, name + ".png"), image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Debug.Log("[hudshots] " + name + " (" + docs.Count + " documents)");
        }

        private static Texture2D Read(RenderTexture rt)
        {
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply(false);
            RenderTexture.active = was;
            return t;
        }
    }
}
