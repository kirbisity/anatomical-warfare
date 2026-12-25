using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Hacs.Menu;
using Hacs.Sim;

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
        private readonly VisualElement _dim, _vignette, _flash, _artFlash, _icons, _deflect, _marks;
        // (slice V2) the overdraft's fade (overdraftview.js, boxer.css .fade), the red "!" of a stroke that cannot be deflected (perilmark.js) and the red point of an execution to be had (executemark.js)
        private readonly RadialFade _fade;
        private readonly List<VisualElement> _perils = new List<VisualElement>(), _executes = new List<VisualElement>();
        private Texture2D _perilMap, _executeMap;
        private double _fadePhase;
        public float FadeNow;
        public int PerilsNow, ExecutesNow;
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
            _fade = new RadialFade { pickingMode = PickingMode.Ignore };
            _fade.AddToClassList("fx-layer");
            _fade.style.display = DisplayStyle.None;
            root.Add(_fade);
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
            var word = new Label(HudWords.Of(LiveTouch.Language(), "touch.deflect").ToUpperInvariant()) { pickingMode = PickingMode.Ignore };
            word.AddToClassList("deflect-word");
            _deflect.Add(word);
            _marks = Layer(root, "fx-icons");
            _marks.style.opacity = 1;
            // (perilmark.js markTexture: a soft red glow, rgba(255, 60, 30, 0.75) at the centre to nothing at the rim; executemark.js dotTexture: a white-hot point in a red glow)
            _perilMap = Disc(new[] { 4f / 32f, 31f / 32f }, new[] { new Color(1f, 60 / 255f, 30 / 255f, 0.75f), new Color(1f, 20 / 255f, 10 / 255f, 0f) });
            _executeMap = Disc(new[] { 2f / 32f, 0.18f, 0.45f, 31f / 32f }, new[] { new Color(1f, 230 / 255f, 220 / 255f, 1f), new Color(1f, 40 / 255f, 25 / 255f, 1f), new Color(1f, 40 / 255f, 25 / 255f, 0.45f), new Color(1f, 40 / 255f, 25 / 255f, 0f) });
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

        // a round gradient: the stops are shares of the way from the centre to the rim
        private static Texture2D Disc(float[] at, Color[] colours)
        {
            const int n = 64;
            var map = new Texture2D(n, n, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, name = "LiveScreenFx disc" };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    Color c = colours[colours.Length - 1];
                    if (r <= at[0]) c = colours[0];
                    else for (int i = 1; i < at.Length; i++) if (r <= at[i]) { c = Color.Lerp(colours[i - 1], colours[i], (r - at[i - 1]) / (at[i] - at[i - 1])); break; }
                    pixels[y * n + x] = c;
                }
            map.SetPixels32(pixels);
            map.Apply(false, true);
            return map;
        }

        /// <summary>
        /// boxer.css .fade::before at --od: radial-gradient(ellipse 70% 70% at 50% 50%, clear at 60% - 56% od, rgba(0, 0, 0, 0.55 + 0.45 od) at 100% - 28% od) over a flat
        /// black of 0.5 od, drawn as rings of a mesh (the ellipse's radii 70% of the picture's width and height).
        /// </summary>
        private sealed class RadialFade : VisualElement
        {
            public float Od;
            public RadialFade() => generateVisualContent += Draw;

            private void Draw(MeshGenerationContext mgc)
            {
                Rect r = contentRect;
                if (r.width <= 0 || r.height <= 0 || Od <= 0f) return;
                const int spokes = 48;
                float r0 = Mathf.Max(0f, 0.60f - 0.56f * Od), r1 = Mathf.Max(r0 + 0.01f, 1f - 0.28f * Od), far = 1.5f;
                float flat = 0.5f * Od, edge = 0.55f + 0.45f * Od;
                // (the gradient over the flat black: the two alphas laid one over the other)
                float Over(float a) => 1f - (1f - a) * (1f - flat);
                float[] radii = { 0f, r0, r1, far };
                float[] alphas = { Over(0f), Over(0f), Over(edge), Over(edge) };
                MeshWriteData mesh = mgc.Allocate(radii.Length * spokes, (radii.Length - 1) * spokes * 6);
                Vector2 centre = r.center;
                for (int ring = 0; ring < radii.Length; ring++)
                    for (int k = 0; k < spokes; k++)
                    {
                        float angle = k * Mathf.PI * 2f / spokes;
                        mesh.SetNextVertex(new Vertex
                        {
                            position = new Vector3(centre.x + Mathf.Cos(angle) * radii[ring] * 0.7f * r.width, centre.y + Mathf.Sin(angle) * radii[ring] * 0.7f * r.height, Vertex.nearZ),
                            tint = new Color(0f, 0f, 0f, alphas[ring]),
                        });
                    }
                for (int ring = 0; ring < radii.Length - 1; ring++)
                    for (int k = 0; k < spokes; k++)
                    {
                        int a = ring * spokes + k, b = ring * spokes + (k + 1) % spokes, c = a + spokes, d = b + spokes;
                        mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)b); mesh.SetNextIndex((ushort)d);
                        mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)d); mesh.SetNextIndex((ushort)c);
                    }
            }
        }

        /// <summary>overdraftview.js pulsedFade: what the heartbeat does to the fade at this strength (WORLD.overdraft.screen.pulse 0.12).</summary>
        public static double PulsedFade(double strength, double beat) => Math.Min(1, strength * (1 - 0.12 * strength * (1 - beat)));

        // (overdraftview.js installFade update: the heartbeat quickens with the depth, pulseHz 1.1 at the start and double at the floor; a sharp swell and a slow fall)
        private float Fade(LookMe me, double dt)
        {
            double strength = me != null ? me.fade : 0;
            if (strength <= 0.002) { _fadePhase = 0; return 0f; }
            _fadePhase += dt * 1.1 * (1 + strength);
            double beat = Math.Pow(Math.Max(0, Math.Sin(_fadePhase * Math.PI * 2)), 3);
            return (float)PulsedFade(strength, beat);
        }

        private VisualElement Mark(List<VisualElement> pool, int index, Texture2D map, string text)
        {
            while (pool.Count <= index)
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                e.AddToClassList("fight-mark");
                e.style.backgroundImage = new StyleBackground(map);
                if (text != null) { var word = new Label(text) { pickingMode = PickingMode.Ignore }; word.AddToClassList("fight-mark-word"); e.Add(word); }
                _marks.Add(e);
                pool.Add(e);
            }
            return pool[index];
        }

        private static bool Place(VisualElement e, Camera cam, Rect panel, Vector3 world, float size, float opacity)
        {
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0 || opacity <= 0.003f) return false;
            e.style.display = DisplayStyle.Flex;
            e.style.width = size; e.style.height = size;
            e.style.left = screen.x / cam.pixelWidth * panel.width - size * 0.5f;
            e.style.top = (cam.pixelHeight - screen.y) / cam.pixelHeight * panel.height - size * 0.5f;
            e.style.opacity = opacity;
            if (e.childCount > 0) e[0].style.fontSize = size * 44f / 64f;
            return true;
        }

        // (perilmark.js update: over the head of each man whose stroke at the man played cannot be deflected, pulsing at 5 Hz; executemark.js update: on the face of a
        // man broken open, blinking slowly at 1.1 Hz and fading as his moment runs out. Both sized as shares of the picture's height, drawn over everything.)
        private void Marks(LookMe me, FrameBuffer drawn, Camera cam, Rect panel, double now)
        {
            int perils = 0, executes = 0;
            if (me != null && drawn != null && cam != null && panel.width > 0 && cam.pixelWidth > 0)
            {
                if (me.peril != null)
                    foreach (int id in me.peril)
                    {
                        if (perils >= 4 || id < 0 || id >= drawn.FighterCount) continue;
                        float pulse = 0.5f + 0.5f * Mathf.Sin((float)(now * Math.PI * 2 * 5));
                        Vector3 at = drawn.Particle(id, P.Head); at.y += 0.65f;
                        if (Place(Mark(_perils, perils, _perilMap, "!"), cam, panel, at, 0.075f * (0.9f + 0.25f * pulse) * panel.height, 0.7f + 0.3f * pulse)) perils++;
                    }
                if (me.execute != null)
                    foreach (LookExecute x in me.execute)
                    {
                        if (executes >= 2 || x.at == null || x.at.Length < 3) continue;
                        float blink = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Cos((float)(now * Math.PI * 2 * 1.1)));
                        var at = new Vector3(x.at[0], x.at[1], Hacs.Sim.SimSpace.Z(x.at[2]));
                        if (Place(Mark(_executes, executes, _executeMap, null), cam, panel, at, 0.06f * (0.85f + 0.3f * blink) * panel.height, blink * (0.25f + 0.75f * (float)x.left))) executes++;
                    }
            }
            for (int i = perils; i < _perils.Count; i++) _perils[i].style.display = DisplayStyle.None;
            for (int i = executes; i < _executes.Count; i++) _executes[i].style.display = DisplayStyle.None;
            PerilsNow = perils; ExecutesNow = executes;
        }

        /// <summary>
        /// Where a man's icons stand (slice V2): each at its own body part, an older one a plate's height above (drama.js updateIcons). Two body parts of one man can come to
        /// the same place on the screen (a man lying down), where the page's plates then lie over each other; here an older plate that would cover a newer one of the same man
        /// is lifted clear of it. The plates' places are given by rank (the newest first) and changed in place.
        /// </summary>
        public static void Declutter(float[] lefts, float[] tops, float[] widths, float height, int count)
        {
            for (int i = 1; i < count; i++)
                for (int pass = 0; pass < count; pass++)
                {
                    bool moved = false;
                    for (int j = 0; j < i; j++)
                    {
                        bool across = Mathf.Abs(lefts[i] - lefts[j]) < (widths[i] + widths[j]) * 0.5f;
                        if (across && Mathf.Abs(tops[i] - tops[j]) < height - 0.01f) { tops[i] = tops[j] - height; moved = true; }
                    }
                    if (!moved) break;
                }
        }

        private readonly float[] _iconLeft = new float[16], _iconTop = new float[16], _iconWidth = new float[16];
        private readonly Label[] _iconLabel = new Label[16];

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
            // (slice V2: the overdraft's fade over the picture and its grey, boxer.css .fade::after: the whole picture at 0.9 od)
            LookMe me = played && watch.Shown != null ? watch.Shown.Me : null;
            float od = Fade(me, Time.unscaledDeltaTime);
            if (Mathf.Abs(od - FadeNow) > 0.002f || (od <= 0f) != (FadeNow <= 0f)) { FadeNow = od; _fade.Od = od; _fade.style.display = od > 0f ? DisplayStyle.Flex : DisplayStyle.None; _fade.MarkDirtyRepaint(); }
            Drain(played ? (float)feel.Screen(now) : 0f, 0.9f * od);
            Marks(me, watch.Viewer != null ? watch.Viewer.Drawn : null, watch.Viewer != null ? watch.Viewer.ViewCamera : null, panel, now);
            Set(_deflect, DeflectNow = played ? (float)feel.DeflectCue(now) : 0f);

            double captionOpacity = 0;
            string art = played ? feel.ArtCaption(now, out captionOpacity) : null;
            if (art != null)
            {
                string title = Titles.TryGetValue(art, out string named) ? named : "Weapon art";
                if (LiveLaunch.Words != null) title = LiveLaunch.Words.Name(title);
                if (_caption.text != title) _caption.text = title;
                _caption.style.display = DisplayStyle.Flex;
                _caption.style.opacity = (float)captionOpacity;
            }
            else if (_caption.style.display != DisplayStyle.None) _caption.style.display = DisplayStyle.None;

            // the icons over their body parts, rising and fading (drama.js updateIcons)
            List<LiveFeel.Icon> icons = feel.IconsNow(now);
            Camera cam = watch.Viewer != null ? watch.Viewer.ViewCamera : null;
            FrameBuffer drawn = watch.Viewer != null ? watch.Viewer.Drawn : null;
            int used = 0, others = 0;
            // (a battle's marks are few, small and fade with the distance: MarkRules; a duel's are the page's)
            LiveJsFrames bout = watch.Shown;
            bool battle = bout != null && bout.FighterCount > 2;
            int locked = bout != null && bout.Status != null ? bout.Status.Lock : -1;
            Lang lang = LiveTouch.Language();
            if (cam != null && drawn != null && panel.width > 0 && cam.pixelWidth > 0)
            {
                for (int i = icons.Count - 1; i >= 0; i--)
                {
                    LiveFeel.Icon icon = icons[i];
                    if (icon.Fighter < 0 || icon.Fighter >= drawn.FighterCount) continue;
                    double age = (now - icon.Start) / LiveFeel.IconSeconds;
                    Vector3 at = drawn.Particle(icon.Fighter, icon.Particle);
                    at.y += 0.25f + (float)age * 0.25f;
                    Vector3 screen = cam.WorldToScreenPoint(at);
                    float opacity = screen.z > 0 ? (float)LiveFeel.IconOpacity(age, icon.Rank) : 0f;
                    if (opacity <= 0.001f) continue;
                    if (battle)
                    {
                        bool mine = played && icon.Fighter == watch.Pad.Player, target = played && icon.Fighter == locked, general = bout.Hud.IsGeneral(icon.Fighter);
                        float strength = MarkRules.Strength(icon.Kind, true, mine, target, general, screen.z, others);
                        if (strength <= 0f) continue;
                        if (!mine && !target && !general) others++;
                        opacity *= strength;
                    }
                    if (used == _labels.Count)
                    {
                        var made = new Label { pickingMode = PickingMode.Ignore };
                        made.AddToClassList("event-icon");
                        _icons.Add(made);
                        _labels.Add(made);
                    }
                    Label label = _labels[used++];
                    string tone = LiveFeel.Icons[icon.Kind].tone, word = HudWords.Of(lang, DramaKey(icon.Kind));
                    label.EnableInClassList("small", battle);
                    if (label.text != word) label.text = word;
                    label.EnableInClassList("ko", tone == "ko");
                    label.EnableInClassList("down", tone == "down");
                    label.EnableInClassList("bone", tone == "bone");
                    label.style.display = DisplayStyle.Flex;
                    int slot = used - 1;
                    float px = screen.x / cam.pixelWidth * panel.width, py = (cam.pixelHeight - screen.y) / cam.pixelHeight * panel.height;
                    if (ProofShift.TryGetValue(icon.Fighter, out Vector2 shift)) { px += shift.x; py += shift.y; }
                    if (slot < 16)
                    {
                        _iconLabel[slot] = label;
                        _iconLeft[slot] = px;
                        _iconTop[slot] = py - icon.Rank * LiveFeel.IconStep;
                        float wide = label.resolvedStyle.width;
                        _iconWidth[slot] = float.IsNaN(wide) || wide <= 0 ? 14f + word.Length * 9.5f : wide;
                        _iconMan[slot] = icon.Fighter; _iconRank[slot] = icon.Rank;
                    }
                    label.style.left = px;
                    label.style.top = py - icon.Rank * LiveFeel.IconStep;
                    label.style.opacity = opacity;
                    float scale = (float)LiveFeel.IconScale(age);
                    label.style.scale = new Scale(new Vector3(scale, scale, 1f));
                }
            }
            Spread(Mathf.Min(used, 16));
            KeepOff(Mathf.Min(used, 16), panel);
            for (int i = used; i < _labels.Count; i++) if (_labels[i].style.display != DisplayStyle.None) _labels[i].style.display = DisplayStyle.None;
            IconsNow = used;
        }

        private static readonly Dictionary<string, string> DramaKeys = new Dictionary<string, string>();
        private static string DramaKey(string kind) => DramaKeys.TryGetValue(kind, out string key) ? key : DramaKeys[kind] = "drama." + kind;

        private readonly int[] _iconMan = new int[16], _iconRank = new int[16];
        private readonly float[] _l = new float[16], _t = new float[16], _w = new float[16];
        private readonly int[] _order = new int[16];
        /// <summary>Plates lifted clear of another this frame (the proof reads it).</summary>
        public int IconsLifted;

        // each man's plates taken newest first and kept off each other (Declutter)
        private void Spread(int shown)
        {
            IconsLifted = 0;
            for (int a = 0; a < shown; a++)
            {
                int man = _iconMan[a], n = 0;
                bool first = true;
                for (int b = 0; b < a; b++) if (_iconMan[b] == man) first = false;
                if (!first) continue;
                for (int rank = 0; rank < LiveFeel.IconsShown; rank++)
                    for (int b = a; b < shown; b++) if (_iconMan[b] == man && _iconRank[b] == rank) { _order[n] = b; _l[n] = _iconLeft[b]; _t[n] = _iconTop[b]; _w[n] = _iconWidth[b]; n++; }
                if (n < 2) continue;
                Declutter(_l, _t, _w, LiveFeel.IconStep, n);
                for (int k = 1; k < n; k++) if (_t[k] != _iconTop[_order[k]]) { _iconLabel[_order[k]].style.top = _t[k]; _iconTop[_order[k]] = _t[k]; IconsLifted++; }
            }
        }

        /// <summary>(mac/hud-legible, proof only: HudShots -hudBadges) a man's badges drawn this far (panel units) from his body part, to stand them on a HUD panel; empty in play.</summary>
        public readonly Dictionary<int, Vector2> ProofShift = new Dictionary<int, Vector2>();

        private readonly List<Rect> _keepOut = new List<Rect>();
        /// <summary>(mac/hud-legible) Plates moved off the HUD's panels or onto the screen this frame (the tests and the proof read it).</summary>
        public int IconsKeptOff;

        // (mac/hud-legible) each plate kept on the screen and off the HUD's panels (HudKeepOut): its box is its anchor's bottom centre (translate -50% -100%)
        private void KeepOff(int shown, Rect panel)
        {
            IconsKeptOff = 0;
            if (shown == 0) return;
            HudKeepOut.Collect(_keepOut);
            HudKeepOut.ToPanel(_keepOut, panel.width, panel.height);
            var screen = new Rect(0, 0, panel.width, panel.height);
            for (int i = 0; i < shown; i++)
            {
                float high = _iconLabel[i].resolvedStyle.height;
                if (float.IsNaN(high) || high <= 0) high = 22f;
                _boxes[i] = new Rect(_iconLeft[i] - _iconWidth[i] / 2, _iconTop[i] - high, _iconWidth[i], high);
            }
            HudKeepOut.PlaceAll(_boxes, shown, screen, _keepOut, _placed);
            for (int i = 0; i < shown; i++)
            {
                Rect at = _placed[i];
                if (at.position == _boxes[i].position) continue;
                _iconLabel[i].style.left = _iconLeft[i] = at.center.x;
                _iconLabel[i].style.top = _iconTop[i] = at.yMax;
                IconsKeptOff++;
            }
        }

        private readonly Rect[] _boxes = new Rect[16], _placed = new Rect[16];

        private void Clear()
        {
            if (FadeNow > 0f) { FadeNow = 0f; _fade.Od = 0f; _fade.style.display = DisplayStyle.None; }
            for (int i = 0; i < _perils.Count; i++) _perils[i].style.display = DisplayStyle.None;
            for (int i = 0; i < _executes.Count; i++) _executes[i].style.display = DisplayStyle.None;
            PerilsNow = 0; ExecutesNow = 0; _fadePhase = 0;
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

        private void Drain(float amount, float whole = 0f)
        {
            DrainNow = amount;
            if (amount <= 0.003f && whole <= 0.003f) { if (_volume != null) _volume.weight = 0f; return; }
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
            _volume.weight = Mathf.Clamp01(Mathf.Max(amount * DrainShare, whole));
        }

        public void Destroy()
        {
            if (_volumeObject != null) UnityEngine.Object.Destroy(_volumeObject);
            if (_profile != null) UnityEngine.Object.Destroy(_profile);
            if (_vignetteMap != null) UnityEngine.Object.Destroy(_vignetteMap);
            if (_glareMap != null) UnityEngine.Object.Destroy(_glareMap);
            if (_deflectMap != null) UnityEngine.Object.Destroy(_deflectMap);
            if (_perilMap != null) UnityEngine.Object.Destroy(_perilMap);
            if (_executeMap != null) UnityEngine.Object.Destroy(_executeMap);
            _volumeObject = null; _volume = null; _profile = null;
        }
    }
}
