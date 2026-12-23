using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (round 31) The live battle's HUD panels (LiveHud, LiveTouch, the Battle Mode HUD: copies of LiveHud/LiveHudPanel) at a constant physical
    /// size without the panel asking the screen's dpi every frame. A ConstantPhysicalSize panel resolves its scale each frame through Screen.dpi,
    /// which in the editor goes through the game view (EditorScreen.dpi): 1.8 ms of UI Toolkit's 2 ms UpdatePanels in a custom500 battle. Each copy
    /// is made a ConstantPixelSize panel whose scale is the one ConstantPhysicalSize gives (the dpi over the reference dpi, times the asset's scale;
    /// the fallback dpi when the screen reports none), and the dpi is read again once a second and when the screen's size changes (a window moved to
    /// another display), not every frame.
    /// (mac/ui-fit) That scale then grows with the screen's height above the reference height (1080: a 1440p screen at 100% draws the HUD at
    /// 1.33x, a 2160p one at 2x), never shrinks below the dpi's own scale, and is capped so the HUD always has at least the room it has on a
    /// 1080p screen at 150% (1280x720 of its own pixels): <see cref="Fitted"/>. The rule is in proportions only, no table of resolutions. The touch
    /// controls (LiveTouch) are finger targets: whatever that rule gives, their smallest is held at a third of an inch or more (<see cref="ScaleFor"/>).
    /// </summary>
    public sealed class HudPanelScale : MonoBehaviour
    {
        /// <summary>(mac/phone-controls) A dpi the web-scaled panels take instead of the screen's (the proofs: -hudDpi 460, an iPhone's); 0 none.</summary>
        public static float DpiOverride;

        /// <summary>The player's own size for the HUD (1 as designed): Settings' battle screen size. The touch controls and a phone keep the web's sizes, a finger's.</summary>
        public static float UserScale = 1f;
        private float _user = 1f;

        /// <summary>Seconds between the dpi's readings.</summary>
        public const float Every = 1f;

        /// <summary>The screen height the HUD is drawn 1:1 at (times the dpi's scale).</summary>
        public const float ReferenceHeight = 1080f;

        /// <summary>The least room the HUD has, in its own pixels: a 1080p screen at Windows' 150% (1920/1.5 by 1080/1.5).</summary>
        public const float LeastWidth = 1280f, LeastHeight = 720f;

        private sealed class Kept { public PanelSettings Settings; public float ReferenceDpi, FallbackDpi, Scale, LeastTarget; public bool Web; }
        private readonly List<Kept> _kept = new List<Kept>();
        private float _dpi = float.NaN, _next;
        private int _width, _height;

        /// <summary>
        /// The least side of a finger target, in inches: a third of an inch, Apple's 44 pt where a point is largest (a 2x iPad at 264 ppi: 88 px), 48 pt on a
        /// 3x iPhone at 460 ppi (153 px), above Android's 48 dp (0.3 in). In proportion to the dpi only, as the rest of the rule.
        /// </summary>
        public const float LeastTargetInches = 1f / 3f;

        /// <summary>
        /// A copy of LiveHud/LiveHudPanel for a document on <paramref name="host"/>, its scale kept here (<see cref="ScaleFor"/>). <paramref name="leastTarget"/>:
        /// the smallest finger target the document draws, in its own units (the touch controls), held at <see cref="LeastTargetInches"/> or more
        /// whatever the screen-height rule gives the HUD; 0 for none.
        /// </summary>
        public static PanelSettings Load(GameObject host, float leastTarget = 0f, bool web = false)
        {
            PanelSettings settings = Instantiate(Resources.Load<PanelSettings>("LiveHud/LiveHudPanel"));
            if (!host.TryGetComponent(out HudPanelScale keeper)) keeper = host.AddComponent<HudPanelScale>();
            keeper.Keep(settings, leastTarget, web);
            return settings;
        }

        /// <summary>
        /// (mac/phone-controls) A phone: the HUD's panels are drawn at the web's CSS px (<see cref="WebScale"/>), as the web game on the phone is, so
        /// they lay out as its phone layouts do (an iPhone 16 Pro: 393 by 852 upright), not the desktop's 1280 by 720 squeezed onto it. A mobile
        /// player, or -hacsPhone (the proofs at a phone's size in the editor).
        /// </summary>
        public static bool Phone => Application.isMobilePlatform || System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsPhone") >= 0;

        /// <summary>
        /// The panel scale that makes one of its units the web's CSS px on a screen of <paramref name="dpi"/>: on a phone its device pixel ratio
        /// (the dpi over 160, whole: an iPhone's 460 ppi 3, 326 ppi 2, an iPad's 264 ppi 2); on a desk the dpi over 96. No dpi: 3 on a phone, 1 on a desk.
        /// </summary>
        public static float WebScale(float dpi, bool phone)
        {
            if (phone) return dpi > 0f ? Mathf.Clamp(Mathf.Round(dpi / 160f), 1f, 4f) : 3f;
            return dpi > 0f ? Mathf.Max(1f, dpi / 96f) : 1f;
        }

        /// <summary>
        /// The scale a kept panel takes on a <paramref name="width"/> by <paramref name="height"/> screen of <paramref name="dpi"/>: <see cref="Fitted"/>, and
        /// with a <paramref name="leastTarget"/> (finger targets) at least the scale that draws it <see cref="LeastTargetInches"/> across.
        /// </summary>
        public static float ScaleFor(float dpi, float fallbackDpi, float referenceDpi, float scale, float width, float height, float leastTarget = 0f)
        {
            float fitted = Fitted(PixelScale(dpi, fallbackDpi, referenceDpi, scale), scale, width, height);
            float d = dpi == 0f ? fallbackDpi : dpi;
            return leastTarget > 0f && d > 0f ? Mathf.Max(fitted, LeastTargetInches * d / leastTarget) : fitted;
        }

        /// <summary>The ConstantPixelSize scale that draws as ConstantPhysicalSize does at <paramref name="dpi"/> (0: the screen reports none).</summary>
        public static float PixelScale(float dpi, float fallbackDpi, float referenceDpi, float scale)
        {
            float d = dpi == 0f ? fallbackDpi : dpi;
            return d == 0f || referenceDpi == 0f ? scale : scale / (referenceDpi / d);
        }

        /// <summary>
        /// The HUD's scale on a <paramref name="width"/> by <paramref name="height"/> screen from the dpi's scale (<see cref="PixelScale"/>): the dpi's
        /// scale times the height over <see cref="ReferenceHeight"/> (not below 1), then capped so the panel keeps <see cref="LeastWidth"/> by
        /// <see cref="LeastHeight"/> of its own pixels (times the asset's scale, <paramref name="assetScale"/>). A screen of no size: the dpi's scale.
        /// </summary>
        public static float Fitted(float dpiScale, float assetScale, float width, float height)
        {
            if (width <= 0f || height <= 0f) return dpiScale;
            float grown = dpiScale * Mathf.Max(1f, height / ReferenceHeight);
            float cap = assetScale * Mathf.Min(width / LeastWidth, height / LeastHeight);
            return Mathf.Min(grown, cap);
        }

        private void Keep(PanelSettings settings, float leastTarget, bool web = false)
        {
            _kept.RemoveAll(k => k.Settings == null);
            if (settings == null || settings.scaleMode != PanelScaleMode.ConstantPhysicalSize) return;
            var kept = new Kept { Settings = settings, ReferenceDpi = settings.referenceDpi, FallbackDpi = settings.fallbackDpi, Scale = settings.scale, LeastTarget = leastTarget, Web = web };
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _kept.Add(kept);
            Apply(kept, Screen.dpi);
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.HudPanelScale.LateUpdate");

        private void LateUpdate()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_kept.Count == 0 || Time.unscaledTime < _next && Screen.width == _width && Screen.height == _height && _user == UserScale) return;
            _next = Time.unscaledTime + Every;
            bool resized = Screen.width != _width || Screen.height != _height || _user != UserScale;
            _user = UserScale;
            _width = Screen.width;
            _height = Screen.height;
            float dpi = Screen.dpi;
            if (dpi == _dpi && !resized) return;
            _dpi = dpi;
            for (int i = _kept.Count - 1; i >= 0; i--)
            {
                if (_kept[i].Settings == null) { _kept.RemoveAt(i); continue; }
                Apply(_kept[i], dpi);
            }
        }

        private static void Apply(Kept kept, float dpi)
        {
            float scale = kept.Web || Phone ? WebScale(DpiOverride > 0f ? DpiOverride : dpi, Phone)
                : ScaleFor(dpi, kept.FallbackDpi, kept.ReferenceDpi, kept.Scale, Screen.width, Screen.height, kept.LeastTarget) * UserScale;
            if (kept.Settings.scale != scale) kept.Settings.scale = scale;
        }
    }
}
