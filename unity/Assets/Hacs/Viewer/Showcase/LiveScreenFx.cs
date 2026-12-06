using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The page's screen effects of a live duel (slice V1), laid under the HUD's cards: what the page draws as layers over its canvas (index.html #flash,
    /// #hit-dim, #hit-vignette, #hit-screen, #art-flash, #art-name, #icons; boxer.css 209-235, 2000-2009), each at the opacity the page's own clocks give
    /// (<see cref="LiveFeel"/>: drama.js drawFlash and updateIcons, hitfeel.js vignette, dim and screen, artdrama.js flash and caption), in real seconds.
    /// Watched: the moment's flash and the icons (KO, DOWN, BLED OUT ...). With a man played: also the dark edges of a heavy blow, the dimming of a blow
    /// he takes, the colour drained on the biggest moments, the art's glare and its name, and the gold shine and word of his deflect (fightui.css .deflect-cue; the word in Latin letters only).
    /// What differs from the page: the colour is drained by a volume over the whole picture at the layer's mean share (UI Toolkit has no saturation blend),
    /// the art's glare is laid over in plain alpha (no screen blend), and an icon is its word on its plate without the drawn glyph.
    /// </summary>
    public sealed class LiveScreenFx
    {
        private readonly VisualElement _dim, _vignette, _flash, _artFlash, _icons, _deflect;
        private Texture2D _deflectMap;
        private readonly Label _caption;
        private readonly List<Label> _labels = new List<Label>();
        private Texture2D _vignetteMap, _glareMap;
        private GameObject _volumeObject;
        private Volume _volume;
        private VolumeProfile _profile;
        /// <summary>What was drawn last (the tests and the proof read them).</summary>
        public float FlashNow, VignetteNow, DimNow, DrainNow, ArtFlashNow, DeflectNow;
        public int IconsNow;

        // (artdrama.js ARTDRAMA.titles)
        private static readonly Dictionary<string, string> Titles = new Dictionary<string, string>
        {
            ["artIai"] = "Iai", ["artPommel"] = "Knaufschlag", ["artDrawCut"] = "Drawing cut", ["artWheel"] = "Wheel cut", ["artCrush"] = "Crushing blow",
            ["artCrushClub"] = "Crushing blow", ["artCrushOne"] = "Crushing blow", ["artSpear"] = "Lunge",
        };

        public LiveScreenFx(VisualElement root)
        {
            _dim = Layer(root, "fx-dim");
            _vignette = Layer(root, "fx-vignette");
            // (#hit-vignette: radial-gradient(ellipse at 50% 48%, transparent 48%, rgba(14, 8, 6, 0.55) 82%, rgba(8, 4, 3, 0.85) 100%))
            _vignetteMap = Radial(0.48f, new[] { 0.48f, 0.82f, 1f }, new[] { new Color(14 / 255f, 8 / 255f, 6 / 255f, 0f), new Color(14 / 255f, 8 / 255f, 6 / 255f, 0.55f), new Color(8 / 255f, 4 / 255f, 3 / 255f, 0.85f) });
            _vignette.style.backgroundImage = new StyleBackground(_vignetteMap);
            _flash = Layer(root, "fx-flash");
            _artFlash = Layer(root, "fx-art-flash");
            // (#art-flash: radial-gradient(ellipse at 50% 45%, rgba(255, 244, 226, 0.95), rgba(255, 214, 170, 0.55) 45%, rgba(255, 190, 140, 0.15) 100%))
            _glareMap = Radial(0.45f, new[] { 0f, 0.45f, 1f }, new[] { new Color(1f, 244 / 255f, 226 / 255f, 0.95f), new Color(1f, 214 / 255f, 170 / 255f, 0.55f), new Color(1f, 190 / 255f, 140 / 255f, 0.15f) });
            _artFlash.style.backgroundImage = new StyleBackground(_glareMap);
            // (fightui.css .deflect-cue: linear-gradient(to bottom, rgba(255, 196, 90, 0.7), rgba(255, 170, 60, 0.18) 14%, transparent 26%), and its word)
            _deflect = Layer(root, "fx-deflect");
            _deflectMap = new Texture2D(1, 128, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, name = "LiveScreenFx deflect" };
            var column = new Color32[128];
            Color top = new Color(1f, 196 / 255f, 90 / 255f, 0.7f), mid = new Color(1f, 170 / 255f, 60 / 255f, 0.18f), none = new Color(1f, 170 / 255f, 60 / 255f, 0f);
            for (int y = 0; y < 128; y++)
            {
                float down = 1 - (y + 0.5f) / 128f;
                column[y] = down < 0.14f ? Color.Lerp(top, mid, down / 0.14f) : down < 0.26f ? Color.Lerp(mid, none, (down - 0.14f) / 0.12f) : none;
            }
            _deflectMap.SetPixels32(column);
            _deflectMap.Apply(false, true);
            _deflect.style.backgroundImage = new StyleBackground(_deflectMap);
            var word = new Label("DEFLECT") { pickingMode = PickingMode.Ignore };
            word.AddToClassList("deflect-word");
            _deflect.Add(word);
            _icons = Layer(root, "fx-icons");
            _icons.style.opacity = 1;
            _caption = new Label { pickingMode = PickingMode.Ignore };
            _caption.AddToClassList("art-name");
            _caption.style.display = DisplayStyle.None;
            root.Add(_caption);
        }

        private static VisualElement Layer(VisualElement root, string cls)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("fx-layer");
            e.AddToClassList(cls);
            e.style.opacity = 0;
            root.Add(e);
            return e;
        }

        // an ellipse's gradient as the page's CSS draws it: the stops are shares of the way from the centre (50%, cy) to the farthest corner
        private static Texture2D Radial(float cy, float[] at, Color[] colours)
        {
            const int w = 256, h = 144;
            var map = new Texture2D(w, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, name = "LiveScreenFx radial" };
            var pixels = new Color32[w * h];
            float fy = Mathf.Max(cy, 1 - cy);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // (texture rows run upward; the page's y downward)
                    float u = ((x + 0.5f) / w - 0.5f) / 0.5f, v = (1 - (y + 0.5f) / h - cy) / fy;
                    float r = Mathf.Sqrt(u * u + v * v) / Mathf.Sqrt(2f);
                    Color c = colours[colours.Length - 1];
                    if (r <= at[0]) c = colours[0];
                    else for (int i = 1; i < at.Length; i++) if (r <= at[i]) { c = Color.Lerp(colours[i - 1], colours[i], (r - at[i - 1]) / (at[i] - at[i - 1])); break; }
                    pixels[y * w + x] = c;
                }
            map.SetPixels32(pixels);
            map.Apply(false, true);
            return map;
        }

        /// <summary>Each frame: the layers at the page's opacities now; nothing while no bout is open.</summary>
        public void Update(LiveWatch watch, bool open, Rect panel)
        {
            LiveFeel feel = watch != null ? watch.Feel : null;
            if (!open || feel == null) { Clear(); return; }
            double now = watch.Now;
            bool played = watch.Played;
            Set(_flash, FlashNow = (float)feel.Flash(now));
            Set(_vignette, VignetteNow = played ? (float)feel.Vignette(now) : 0f);
            Set(_dim, DimNow = played ? (float)feel.Dim(now) : 0f);
            Set(_artFlash, ArtFlashNow = played ? (float)feel.ArtFlash(now) : 0f);
            Drain(played ? (float)feel.Screen(now) : 0f);
            Set(_deflect, DeflectNow = played ? (float)feel.DeflectCue(now) : 0f);

            double captionOpacity = 0;
            string art = played ? feel.ArtCaption(now, out captionOpacity) : null;
            if (art != null)
            {
                string title = Titles.TryGetValue(art, out string named) ? named : "Weapon art";
                if (_caption.text != title) _caption.text = title;
                _caption.style.display = DisplayStyle.Flex;
                _caption.style.opacity = (float)captionOpacity;
            }
            else if (_caption.style.display != DisplayStyle.None) _caption.style.display = DisplayStyle.None;

            // the icons over their body parts, rising and fading (drama.js updateIcons)
            List<LiveFeel.Icon> icons = feel.IconsNow(now);
            Camera cam = watch.Viewer != null ? watch.Viewer.ViewCamera : null;
            FrameBuffer drawn = watch.Viewer != null ? watch.Viewer.Drawn : null;
            int used = 0;
            if (cam != null && drawn != null && panel.width > 0 && cam.pixelWidth > 0)
            {
                for (int i = 0; i < icons.Count; i++)
                {
                    LiveFeel.Icon icon = icons[i];
                    if (icon.Fighter < 0 || icon.Fighter >= drawn.FighterCount) continue;
                    double age = (now - icon.Start) / LiveFeel.IconSeconds;
                    Vector3 at = drawn.Particle(icon.Fighter, icon.Particle);
                    at.y += 0.25f + (float)age * 0.25f;
                    Vector3 screen = cam.WorldToScreenPoint(at);
                    float opacity = screen.z > 0 ? (float)LiveFeel.IconOpacity(age, icon.Rank) : 0f;
                    if (opacity <= 0.001f) continue;
                    if (used == _labels.Count)
                    {
                        var made = new Label { pickingMode = PickingMode.Ignore };
                        made.AddToClassList("event-icon");
                        _icons.Add(made);
                        _labels.Add(made);
                    }
                    Label label = _labels[used++];
                    (string word, string tone) = LiveFeel.Icons[icon.Kind];
                    if (label.text != word) label.text = word;
                    label.EnableInClassList("ko", tone == "ko");
                    label.EnableInClassList("down", tone == "down");
                    label.EnableInClassList("bone", tone == "bone");
                    label.style.display = DisplayStyle.Flex;
                    label.style.left = screen.x / cam.pixelWidth * panel.width;
                    label.style.top = (cam.pixelHeight - screen.y) / cam.pixelHeight * panel.height - icon.Rank * LiveFeel.IconStep;
                    label.style.opacity = opacity;
                    float scale = (float)LiveFeel.IconScale(age);
                    label.style.scale = new Scale(new Vector3(scale, scale, 1f));
                }
            }
            for (int i = used; i < _labels.Count; i++) if (_labels[i].style.display != DisplayStyle.None) _labels[i].style.display = DisplayStyle.None;
            IconsNow = used;
        }

        private void Clear()
        {
            Set(_flash, FlashNow = 0); Set(_vignette, VignetteNow = 0); Set(_dim, DimNow = 0); Set(_artFlash, ArtFlashNow = 0); Set(_deflect, DeflectNow = 0);
            Drain(0);
            _caption.style.display = DisplayStyle.None;
            for (int i = 0; i < _labels.Count; i++) _labels[i].style.display = DisplayStyle.None;
            IconsNow = 0;
        }

        private static void Set(VisualElement e, float opacity)
        {
            bool on = opacity > 0.003f;
            e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on) e.style.opacity = opacity;
        }

        // (#hit-screen: grey from nothing at 34% of the way out to 0.92 at the corners, blended as saturation: its mean share over a 16:9 picture is about a half)
        private const float DrainShare = 0.5f;

        private void Drain(float amount)
        {
            DrainNow = amount;
            if (amount <= 0.003f) { if (_volume != null) _volume.weight = 0f; return; }
            if (_volume == null)
            {
                _volumeObject = new GameObject("LiveScreenFx drain") { hideFlags = HideFlags.DontSave };
                _volume = _volumeObject.AddComponent<Volume>();
                _volume.isGlobal = true;
                _volume.priority = 50f;
                _profile = ScriptableObject.CreateInstance<VolumeProfile>();
                _profile.hideFlags = HideFlags.DontSave;
                _profile.Add<ColorAdjustments>(false).saturation.Override(-100f);
                _volume.sharedProfile = _profile;
            }
            _volume.weight = Mathf.Clamp01(amount * DrainShare);
        }

        public void Destroy()
        {
            if (_volumeObject != null) Object.Destroy(_volumeObject);
            if (_profile != null) Object.Destroy(_profile);
            if (_vignetteMap != null) Object.Destroy(_vignetteMap);
            if (_glareMap != null) Object.Destroy(_glareMap);
            if (_deflectMap != null) Object.Destroy(_deflectMap);
            _volumeObject = null; _volume = null; _profile = null;
        }
    }
}
