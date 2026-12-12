using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The picture behind the menus (menubackdrop.js, boxer.css .mb-*): the posters of the screen's group one after another, full
    /// screen, each drifting in and across and crossfading into the next, under a dark ground and the veil. The timing is
    /// posters.json's; the motion is BackdropTimeline's. Driven by Seek(seconds), so a frame can be asked for at any moment.
    /// Its box and layers are styled here, not in USS: the grounds are baked textures and the drift is a value per frame.
    /// </summary>
    public sealed class MenuBackdrop : VisualElement, System.IDisposable
    {
        private readonly List<Texture2D> _baked = new List<Texture2D>();    // the gradients, freed with the backdrop
        private readonly Posters _posters;
        private readonly IReadOnlyDictionary<string, Texture2D> _textures;   // by the poster file's name, without its extension
        private readonly System.Random _random;
        private readonly VisualElement[] _slides = new VisualElement[2];     // the poster of turn n is in slide n % 2

        private string _group = "home";
        private string _current;      // the poster in front
        private int _turn;            // the front poster's turn: 1 for the first, as the source counts
        private float _frontStart, _backStart;
        private float _now;
        private float _nextTick = -1; // when the timer advances next; -1 until the first screen is up
        private bool _reduced;        // prefers-reduced-motion: one still poster, no drift, no fade, no embers, no timer
        private readonly VisualElement[] _embers = new VisualElement[Embers.Count];
        private VisualElement _emberLayer;

        /// <param name="textures">The poster images by file name without extension (agincourt.png -> "agincourt"). A poster without one is never picked.</param>
        /// <param name="seed">Seeds the random pick, so a run can be repeated (captures).</param>
        /// <param name="reduced">Motion is reduced (<see cref="Motion.IsReduced"/>): the page then draws one still poster and no embers.</param>
        public MenuBackdrop(Posters posters, IReadOnlyDictionary<string, Texture2D> textures, int seed, bool reduced = false)
        {
            _reduced = reduced;
            _posters = posters;
            _textures = textures;
            _random = new System.Random(seed);

            pickingMode = PickingMode.Ignore;
            Fill(this);
            style.overflow = Overflow.Hidden;
            // #menu-backdrop: radial-gradient(ellipse at 50% 38%, #2b2218 0%, #16120d 55%, #0a0907 100%), farthest-corner
            style.backgroundImage = Bake(Gradients.Radial(0.5f, 0.38f, 0.5f * Mathf.Sqrt(2f), 0.62f * Mathf.Sqrt(2f),
                new[] { (0f, Hex(0x2b, 0x22, 0x18)), (0.55f, Hex(0x16, 0x12, 0x0d)), (1f, Hex(0x0a, 0x09, 0x07)) }));

            for (int i = 0; i < _slides.Length; i++)
            {
                _slides[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                Fill(_slides[i]);
                _slides[i].style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);   // object-fit: cover
                _slides[i].style.opacity = 0f;
                Add(_slides[i]);
            }

            // .mb-veil: the radial layer over the linear one
            AddVeil(Gradients.Vertical(new[] { (0f, Rgba(74, 46, 18, 0.34f)), (0.45f, Rgba(60, 36, 14, 0.2f)), (1f, Rgba(12, 9, 6, 0.5f)) }));
            AddVeil(Gradients.Radial(0.5f, 0.46f, 0.9f, 0.8f,
                new[] { (0f, Rgba(12, 9, 6, 0f)), (0.6f, Rgba(12, 9, 6, 0.25f)), (1f, Rgba(8, 6, 4, 0.8f)) }));
            BuildEmbers();
        }

        /// <summary>Motion reduced or not, at once (the settings screen): the embers are made or taken away, and the posters stop or start turning.</summary>
        public void SetReduced(bool reduced)
        {
            if (_reduced == reduced) return;
            _reduced = reduced;
            if (!reduced && _nextTick >= 0) _nextTick = _now + _posters.Pace.Hold;
            BuildEmbers();
        }

        // .mb-embers: the page makes them only when motion is not reduced. Each is a small glowing dot (radial-gradient(circle, rgba(255, 206, 128, 0.95), rgba(216, 150, 70, 0) 70%)).
        private void BuildEmbers()
        {
            if (_emberLayer != null) { _emberLayer.RemoveFromHierarchy(); _emberLayer = null; }
            if (_reduced) return;
            _emberLayer = new VisualElement { pickingMode = PickingMode.Ignore };
            Fill(_emberLayer);
            _emberLayer.style.overflow = Overflow.Hidden;
            Texture2D glow = Bake(Gradients.Radial(0.5f, 0.5f, 0.5f / 0.7f, 0.5f / 0.7f,
                new[] { (0f, Rgba(255, 206, 128, 0.95f)), (1f, Rgba(216, 150, 70, 0f)) }));
            for (int i = 0; i < Embers.Count; i++)
            {
                var ember = new VisualElement { pickingMode = PickingMode.Ignore };
                ember.style.position = Position.Absolute;
                ember.style.left = Length.Percent(Embers.LeftPercent(i));
                ember.style.width = ember.style.height = Embers.SizePixels(i);
                ember.style.backgroundImage = glow;
                ember.style.opacity = 0f;
                _emberLayer.Add(ember);
                _embers[i] = ember;
            }
            Add(_emberLayer);
        }

        /// <summary>The screen up now draws from this group of posters (menuPosters); one of them at once unless the one shown is in it already.</summary>
        public void SetGroup(string group)
        {
            _group = group;
            if (_nextTick < 0) _nextTick = _now + _posters.Pace.Hold;
            if (_current == null || !_posters.Group(_group).Contains(_current)) Advance(_now);
        }

        /// <summary>Draws the frame `seconds` after the backdrop's start: the timer's advances up to then, then each poster's fade and drift.</summary>
        public void Seek(float seconds)
        {
            _now = seconds;
            while (!_reduced && _nextTick >= 0 && _nextTick <= seconds)
            {
                Advance(_nextTick);
                _nextTick += _posters.Pace.Hold;
            }
            if (_emberLayer != null && layout.height > 0f)
                for (int i = 0; i < Embers.Count; i++)
                {
                    EmberState state = Embers.At(i, seconds, layout.height);
                    VisualElement ember = _embers[i];
                    ember.style.opacity = state.Alpha;
                    // bottom: -12px: its foot is 12px below the backdrop; it rises by `Rise` and sways by `Sway`
                    ember.style.top = layout.height + Embers.Below - state.Size - state.Rise;
                    ember.style.translate = new Translate(state.Sway, 0f);
                }
            if (_turn == 0) return;
            Apply(_slides[_turn % 2], _reduced ? BackdropTimeline.Still(seconds - _frontStart, -1f) : BackdropTimeline.Slide(_turn, seconds - _frontStart, -1f, _posters.Pace));
            if (_turn > 1)
                Apply(_slides[(_turn - 1) % 2], _reduced ? BackdropTimeline.Still(seconds - _backStart, seconds - _frontStart)
                    : BackdropTimeline.Slide(_turn - 1, seconds - _backStart, seconds - _frontStart, _posters.Pace));
        }

        // The next poster in front, at `start`: a random one of the group other than the one shown (and with an image), if there is one.
        private void Advance(float start)
        {
            var choices = new List<string>();
            foreach (string key in _posters.Group(_group))
                if (key != _current && Image(key) != null) choices.Add(key);
            if (choices.Count == 0) return;

            _current = choices[_random.Next(choices.Count)];
            _backStart = _frontStart;
            _frontStart = start;
            _turn++;
            _slides[_turn % 2].style.backgroundImage = Image(_current);
        }

        private Texture2D Image(string key)
        {
            string file = _posters.File(key);
            return file != null && _textures.TryGetValue(Path.GetFileNameWithoutExtension(file), out Texture2D image) ? image : null;
        }

        // The drift is `scale(s) translate(x%, y%)`: the translation is scaled with the poster, so it is s * x percent of its size.
        private static void Apply(VisualElement slide, SlideState state)
        {
            slide.style.opacity = state.Alpha;
            slide.style.scale = new Scale(new Vector3(state.Scale, state.Scale, 1f));
            slide.style.translate = new Translate(Length.Percent(state.X * state.Scale), Length.Percent(state.Y * state.Scale));
        }

        private void AddVeil(Texture2D layer)
        {
            var veil = new VisualElement { pickingMode = PickingMode.Ignore };
            Fill(veil);
            veil.style.backgroundImage = Bake(layer);
            Add(veil);
        }

        private Texture2D Bake(Texture2D gradient)
        {
            _baked.Add(gradient);
            return gradient;
        }

        /// <summary>Frees the gradient textures; the backdrop is not used after.</summary>
        public void Dispose()
        {
            foreach (Texture2D texture in _baked) Gradients.Release(texture);
            _baked.Clear();
        }

        private static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
        }

        private static Color Hex(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

        private static Color Rgba(int r, int g, int b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);
    }
}
