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
    /// </summary>
    public sealed class HudPanelScale : MonoBehaviour
    {
        /// <summary>Seconds between the dpi's readings.</summary>
        public const float Every = 1f;

        private sealed class Kept { public PanelSettings Settings; public float ReferenceDpi, FallbackDpi, Scale; }
        private readonly List<Kept> _kept = new List<Kept>();
        private float _dpi = float.NaN, _next;
        private int _width, _height;

        /// <summary>A copy of LiveHud/LiveHudPanel for a document on <paramref name="host"/>, its scale kept here.</summary>
        public static PanelSettings Load(GameObject host)
        {
            PanelSettings settings = Instantiate(Resources.Load<PanelSettings>("LiveHud/LiveHudPanel"));
            if (!host.TryGetComponent(out HudPanelScale keeper)) keeper = host.AddComponent<HudPanelScale>();
            keeper.Keep(settings);
            return settings;
        }

        /// <summary>The ConstantPixelSize scale that draws as ConstantPhysicalSize does at <paramref name="dpi"/> (0: the screen reports none).</summary>
        public static float PixelScale(float dpi, float fallbackDpi, float referenceDpi, float scale)
        {
            float d = dpi == 0f ? fallbackDpi : dpi;
            return d == 0f || referenceDpi == 0f ? scale : scale / (referenceDpi / d);
        }

        private void Keep(PanelSettings settings)
        {
            _kept.RemoveAll(k => k.Settings == null);
            if (settings == null || settings.scaleMode != PanelScaleMode.ConstantPhysicalSize) return;
            var kept = new Kept { Settings = settings, ReferenceDpi = settings.referenceDpi, FallbackDpi = settings.fallbackDpi, Scale = settings.scale };
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            _kept.Add(kept);
            Apply(kept, Screen.dpi);
        }

        private static readonly Unity.Profiling.ProfilerMarker HacsUpdateMarker = new Unity.Profiling.ProfilerMarker("Hacs.HudPanelScale.LateUpdate");

        private void LateUpdate()
        {
            using var hacsMarker = HacsUpdateMarker.Auto();   // (round 36 probe: RenderProbe reads it in a development player)
            if (_kept.Count == 0 || Time.unscaledTime < _next && Screen.width == _width && Screen.height == _height) return;
            _next = Time.unscaledTime + Every;
            _width = Screen.width;
            _height = Screen.height;
            float dpi = Screen.dpi;
            if (dpi == _dpi) return;
            _dpi = dpi;
            for (int i = _kept.Count - 1; i >= 0; i--)
            {
                if (_kept[i].Settings == null) { _kept.RemoveAt(i); continue; }
                Apply(_kept[i], dpi);
            }
        }

        private static void Apply(Kept kept, float dpi)
        {
            float scale = PixelScale(dpi, kept.FallbackDpi, kept.ReferenceDpi, kept.Scale);
            if (kept.Settings.scale != scale) kept.Settings.scale = scale;
        }
    }
}
