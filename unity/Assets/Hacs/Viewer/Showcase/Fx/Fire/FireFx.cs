using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// The torches' fire (lane 5, round 2): each of the director's torch lights stands on a pole with a burning head, a Particle System flame (additive
    /// tongues, white-yellow to orange to red), embers that rise and wink out, and at Medium and High a thin smoke; the light flickers with the flame
    /// (<see cref="FireRules.Flicker"/>) and casts shadows by step (the nearest first). Stepped by the fight's time.
    /// <see cref="AddBlaze"/> puts a bigger fire anywhere (a burning house: the places' fire points are the place lane's, needs/mac-fx.md FX5).
    /// </summary>
    public sealed class FireFx
    {
        private sealed class Fire
        {
            public Transform Root, Pole, Head;
            public ParticleSystem Flame, Core, Embers, Smoke, Column, Glow, Foot;
            public float Size = 1f;
            /// <summary>(12-25) A low bank of smoke: stood and stepped only while the eye is within <see cref="BankRange"/> of it. Away: has it been put away.</summary>
            public bool Bank, Away;
            /// <summary>(12-25) How much of its flame is drawn for its nearness to the eye (1: all): <see cref="NearFrom"/>.</summary>
            public float Near = 1f;
        }

        private readonly GameObject _root;
        private readonly Material _flame, _ember, _smoke, _wood, _pitch;
        private readonly Mesh _poleMesh;
        private readonly List<Fire> _torches = new List<Fire>(), _blazes = new List<Fire>(), _place = new List<Fire>(), _carried = new List<Fire>();
        private FireSpec _spec = FireRules.For(LookQuality.High);
        private double _last = double.NaN;
        private readonly List<(float, int)> _rank = new List<(float, int)>();

        public FireFx(Transform parent)
        {
            _root = new GameObject("Fire") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _flame = ImpactFx.ParticleMaterial(FxParts.Tongue(64), true, Color.white, true);
            _ember = ImpactFx.ParticleMaterial(FxParts.Soft(16), true, Color.white, true);
            _smoke = ImpactFx.ParticleMaterial(FxParts.Soft(64), false, Color.white, true);
            _wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.DontSave };
            _wood.SetColor("_BaseColor", new Color(0.16f, 0.11f, 0.07f));
            _wood.SetFloat("_Smoothness", 0.2f);
            // (round 4: the torch's head, pitch-soaked rag round the pole's top, a dull ember red: unlit, as its own light a hand away would blow a lit one white)
            _pitch = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };
            _pitch.SetColor("_BaseColor", new Color(0.16f, 0.05f, 0.02f));
            var cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _poleMesh = cylinder.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(cylinder);
        }

        /// <summary>Off: no fire drawn, the lights left as the director flickers them (the capture's "before").</summary>
        public bool On = true;
        public int Torches => _torches.Count;
        public int Blazes => _blazes.Count;
        public FireSpec Spec => _spec;
        /// <summary>The particles alive now (the capture's log).</summary>
        public int Alive
        {
            get
            {
                int n = 0;
                foreach (Fire f in _torches) n += Count(f);
                foreach (Fire f in _blazes) n += Count(f);
                foreach (Fire f in _carried) n += Count(f);
                foreach (Fire f in _place) n += Count(f) + (f.Column != null ? f.Column.particleCount : 0);
                return n;
            }
        }

        private static int Count(Fire f) => (f.Flame != null ? f.Flame.particleCount : 0) + (f.Core != null ? f.Core.particleCount : 0) + (f.Embers != null ? f.Embers.particleCount : 0) + (f.Smoke != null ? f.Smoke.particleCount : 0);

        public void SetQualityIfChanged(LookQuality q)
        {
            if (q != _spec.Quality || !_rated) { _rated = true; SetQuality(q); }
        }

        private bool _rated;

        public void SetQuality(LookQuality q)
        {
            _spec = FireRules.For(q);
            foreach (Fire f in _place) Rates(f);
            foreach (Fire f in _torches) Rates(f);
            foreach (Fire f in _carried) Rates(f);
            foreach (Fire f in _blazes) Rates(f);
        }

        /// <summary>A bigger fire at <paramref name="at"/> (its foot), <paramref name="size"/> times a torch's (a burning house: 6 to 12).</summary>
        public void AddBlaze(Vector3 at, float size)
        {
            Fire f = Make("Blaze " + _blazes.Count, size, false);
            f.Root.position = at;
            _blazes.Add(f);
            _last = double.NaN;
        }

        /// <summary>
        /// (final, Pyongyang's siege) A fire of the place's own, no fight's: at <paramref name="at"/> (its foot) a blaze <paramref name="fire"/> times a torch's (0: none),
        /// and over it a column of smoke <paramref name="column"/> times a house fire's (0: none), <paramref name="smoke"/> its colour under the hour's light
        /// (the particles are unlit: grey by day, near black by night). Kept apart from the fight's blazes, which come and go with its source.
        /// </summary>
        public void AddPlace(Vector3 at, float fire, float column, Color smoke, float glow = 0f, float thick = 0f)
        {
            Fire f;
            if (fire > 0f) f = Make("Place fire " + _place.Count, fire, false);
            else
            {
                f = new Fire { Size = 1f };
                var o = new GameObject("Place smoke " + _place.Count) { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(_root.transform, false);
                f.Root = o.transform;
            }
            f.Root.position = at;
            if (column > 0f)
            {
                f.Column = FxParts.Make(f.Root, "Column", _smoke, Mathf.RoundToInt(90 * (1f + 2f * thick)), -0.002f);
                Rising(f.Column, column, smoke, thick);
            }
            if (fire > 0f && glow > 0f)
            {
                // (the fire's light in the smoke and the air round it: a few soft discs, added, that breathe; what a far fire is seen by at night)
                f.Glow = FxParts.Make(f.Root, "Glow", _ember, 8, 0f);
                var main = f.Glow.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(2.2f * fire, 3.4f * fire);
                main.startColor = new Color(1f, 0.42f, 0.1f, 0.2f * glow);
                var e = f.Glow.emission; e.enabled = true; e.rateOverTime = 2f;
                var shape = f.Glow.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.12f * fire; shape.position = new Vector3(0, 0.35f * fire, 0);
                FxParts.FadeOut(f.Glow, 0.5f);
                f.Glow.GetComponent<ParticleSystemRenderer>().sortingFudge = 3f;
            }
            _place.Add(f);
            _last = double.NaN;
        }

        /// <summary>
        /// (12-25, The Last Night) Smoke lying low: a bank that fills the box about <paramref name="centre"/> and drifts through it with the place's light air, thick enough
        /// that a man <paramref name="sight"/> metres into it is hidden. No column: what a bed of coals gives off on a still cold night, held down between walls.
        /// <paramref name="glow"/>: red in its foot (it lies over coals), this strong. Its puffs are few and large; their alpha is worked from the sight asked.
        /// <paramref name="lit"/>: the smoke's colour where the coals' light is on it. Unlit smoke before an unlit night is nothing at all (the first banks were in no
        /// still): with a glow the puffs are mixed between the dark and this, and a layer of smaller ones in this colour lies in the bank's lowest metre, so the bank is
        /// seen from below upward as smoke over a bed is, dull red at the foot and going out into the dark above.
        /// </summary>
        public void AddBank(Vector3 centre, Vector3 size, float sight, Color smoke, float glow = 0f, Color? lit = null)
        {
            Color warm = lit ?? smoke;
            var f = new Fire { Size = 1f };
            var o = new GameObject("Place bank " + _place.Count) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            f.Root = o.transform;
            f.Root.position = centre;
            // (cheap from the start: few puffs and none huge, as every one is a screen-filling see-through disc when the eye stands in it)
            float volume = Mathf.Max(1f, size.x * size.y * size.z), radius = Mathf.Clamp(0.35f * size.y + 0.3f, 0.7f, 1.3f);
            int most = Mathf.Clamp(Mathf.RoundToInt(volume / 12f), 8, 28);
            f.Bank = true;
            // (what hides a man at `sight`: e^-3 of him left. The puffs' share of a metre's path is their number in a cubic metre times a puff's disc times its alpha,
            // a soft disc being about 0.4 of a hard one)
            float alpha = Mathf.Clamp(3f / Mathf.Max(2f, sight) * volume / (most * Mathf.PI * radius * radius * 0.4f) * BankThick, 0.03f, 0.6f);
            f.Column = FxParts.Make(f.Root, "Bank", Soft(), most + 6, 0f);
            var main = f.Column.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(18f, 26f);
            main.startSize = new ParticleSystem.MinMaxCurve(radius * 1.6f, radius * 2.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            Color mixed = Color.Lerp(smoke, warm, Mathf.Clamp01(0.55f * glow));
            main.startColor = glow > 0f ? new ParticleSystem.MinMaxGradient(new Color(smoke.r, smoke.g, smoke.b, alpha), new Color(mixed.r, mixed.g, mixed.b, alpha)) : new Color(smoke.r, smoke.g, smoke.b, alpha);
            var e = f.Column.emission; e.enabled = true; e.rateOverTime = most / 22f;
            var shape = f.Column.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box;
            // (no puff is born nearer the box's floor than most of its own radius: a soft disc cut by the ground shows a hard line, and its last tenth does not)
            float foot = Mathf.Min(0.9f * radius, 0.45f * size.y), high = Mathf.Max(0.2f, size.y - foot);
            shape.scale = new Vector3(Mathf.Max(0.5f, size.x - radius), high, Mathf.Max(0.5f, size.z - radius));
            shape.position = new Vector3(0, -0.5f * size.y + foot + 0.5f * high, 0);
            var v = f.Column.velocityOverLifetime;
            v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(ColumnLean.x * 0.06f * BankDrift, ColumnLean.x * 0.14f * BankDrift);
            v.y = new ParticleSystem.MinMaxCurve(0.0f, 0.05f);
            v.z = new ParticleSystem.MinMaxCurve(ColumnLean.y * 0.06f * BankDrift, ColumnLean.y * 0.14f * BankDrift);
            var z = f.Column.sizeOverLifetime;
            z.enabled = true; z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(1f, 1.35f)));
            var c = f.Column.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            var r = f.Column.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            var n = f.Column.noise; n.enabled = true; n.strength = 0.18f; n.frequency = 0.12f; n.scrollSpeed = 0.04f;
            f.Column.GetComponent<ParticleSystemRenderer>().sortingFudge = 4f;
            if (glow > 0f && lit != null)
            {
                // (the lit smoke itself: thin, in the lowest metre, drifting with the rest and a little quicker, thinning as it goes up)
                int low = Mathf.Clamp(most / 2, 5, 12);
                float small = Mathf.Min(radius, 0.9f), layer = Mathf.Min(1.1f, size.y * 0.4f);
                f.Foot = FxParts.Make(f.Root, "Lit smoke", Soft(), low + 3, 0f);
                var fm = f.Foot.main;
                fm.startLifetime = new ParticleSystem.MinMaxCurve(12f, 18f);
                fm.startSize = new ParticleSystem.MinMaxCurve(small * 1.4f, small * 2.2f);
                fm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                float seen = Mathf.Clamp(BankLit * glow, 0f, 0.5f);
                fm.startColor = new ParticleSystem.MinMaxGradient(new Color(warm.r, warm.g, warm.b, seen * 0.5f), new Color(warm.r, warm.g, warm.b, seen));
                var fe = f.Foot.emission; fe.enabled = true; fe.rateOverTime = low / 15f;
                var fs = f.Foot.shape;
                fs.enabled = true; fs.shapeType = ParticleSystemShapeType.Box;
                fs.scale = new Vector3(Mathf.Max(0.5f, size.x - small), layer * 0.5f, Mathf.Max(0.5f, size.z - small));
                fs.position = new Vector3(0, -0.5f * size.y + 0.8f * small + 0.25f * layer, 0);
                var fv = f.Foot.velocityOverLifetime;
                fv.enabled = true; fv.space = ParticleSystemSimulationSpace.World;
                fv.x = new ParticleSystem.MinMaxCurve(ColumnLean.x * 0.08f * BankDrift, ColumnLean.x * 0.18f * BankDrift);
                fv.y = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
                fv.z = new ParticleSystem.MinMaxCurve(ColumnLean.y * 0.08f * BankDrift, ColumnLean.y * 0.18f * BankDrift);
                var fz = f.Foot.sizeOverLifetime;
                fz.enabled = true; fz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.3f)));
                var fc = f.Foot.colorOverLifetime;
                fc.enabled = true;
                var fg = new Gradient();
                // (it goes dark as it leaves the coals: red at birth, the bank's own dark by its end)
                fg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 0.35f), new GradientColorKey(new Color(0.35f, 0.3f, 0.3f), 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
                fc.color = fg;
                var fn = f.Foot.noise; fn.enabled = true; fn.strength = 0.22f; fn.frequency = 0.15f; fn.scrollSpeed = 0.05f;
                f.Foot.GetComponent<ParticleSystemRenderer>().sortingFudge = 3.5f;
            }
            if (glow >= 1f && lit != null && BankAsh > 0f)
            {
                // (what a bed of coals sends up: flecks of ash, grey in the coals' light, lifted a little and carried off with the smoke; and now and then one that
                // still glows, red, climbing quicker and going out within a man's height. Over the bed only)
                f.Smoke = FxParts.Make(f.Root, "Ash", _smoke, 40, 0.004f);
                var am = f.Smoke.main;
                am.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
                am.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.03f);
                am.startColor = new ParticleSystem.MinMaxGradient(new Color(0.32f, 0.27f, 0.25f, 0.85f), new Color(0.5f, 0.42f, 0.38f, 0.85f));
                var ae = f.Smoke.emission; ae.enabled = true; ae.rateOverTime = 4f * BankAsh;
                var ashShape = f.Smoke.shape; ashShape.enabled = true; ashShape.shapeType = ParticleSystemShapeType.Box; ashShape.scale = new Vector3(size.x * 0.4f, 0.2f, size.z * 0.4f); ashShape.position = new Vector3(0, -size.y * 0.5f + 0.3f, 0);
                var av = f.Smoke.velocityOverLifetime;
                av.enabled = true; av.space = ParticleSystemSimulationSpace.World;
                av.x = new ParticleSystem.MinMaxCurve(ColumnLean.x * 0.08f * BankDrift, ColumnLean.x * 0.2f * BankDrift);
                av.y = new ParticleSystem.MinMaxCurve(0.08f, 0.32f);
                av.z = new ParticleSystem.MinMaxCurve(ColumnLean.y * 0.08f * BankDrift, ColumnLean.y * 0.2f * BankDrift);
                var an = f.Smoke.noise; an.enabled = true; an.strength = 0.35f; an.frequency = 0.5f; an.scrollSpeed = 0.3f;
                FxParts.FadeOut(f.Smoke, 0.6f);
                f.Embers = FxParts.Make(f.Root, "Ash aglow", _ember, 6, -0.01f);
                var em = f.Embers.main;
                em.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 3.2f);
                em.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.04f);
                em.startColor = new ParticleSystem.MinMaxGradient(new Color(AshLight, 0.28f * AshLight, 0.06f * AshLight, 0.9f), new Color(AshLight, 0.45f * AshLight, 0.12f * AshLight, 0.9f));
                var ee = f.Embers.emission; ee.enabled = true; ee.rateOverTime = 0.25f * BankAsh;
                var es = f.Embers.shape; es.enabled = true; es.shapeType = ParticleSystemShapeType.Box; es.scale = new Vector3(size.x * 0.3f, 0.1f, size.z * 0.3f); es.position = new Vector3(0, -size.y * 0.5f + 0.25f, 0);
                var ev = f.Embers.velocityOverLifetime;
                ev.enabled = true; ev.space = ParticleSystemSimulationSpace.World;
                ev.x = new ParticleSystem.MinMaxCurve(ColumnLean.x * 0.1f * BankDrift, ColumnLean.x * 0.25f * BankDrift);
                ev.y = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                ev.z = new ParticleSystem.MinMaxCurve(ColumnLean.y * 0.1f * BankDrift, ColumnLean.y * 0.25f * BankDrift);
                var en = f.Embers.noise; en.enabled = true; en.strength = 0.3f; en.frequency = 0.6f; en.scrollSpeed = 0.4f;
                FxParts.FadeOut(f.Embers, 0.3f);
            }
            if (glow > 0f)
            {
                // (the coals' red in the smoke's foot: a few soft discs, added, low; the bank over a bed is lit from under and by nothing else)
                f.Glow = FxParts.Make(f.Root, "Glow", _ember, 8, 0f);
                var gm = f.Glow.main;
                gm.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
                gm.startSize = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
                gm.startColor = new Color(1f, 0.2f, 0.04f, BankGlow * glow);
                var ge = f.Glow.emission; ge.enabled = true; ge.rateOverTime = 1.2f;
                var gs = f.Glow.shape; gs.enabled = true; gs.shapeType = ParticleSystemShapeType.Box; gs.scale = new Vector3(size.x * 0.3f, 0.3f, size.z * 0.3f); gs.position = new Vector3(0, -size.y * 0.5f + 0.5f, 0);
                FxParts.FadeOut(f.Glow, 0.4f);
                f.Glow.GetComponent<ParticleSystemRenderer>().sortingFudge = 3f;
            }
            _place.Add(f);
            _last = double.NaN;
        }

        /// <summary>
        /// (12-25) A bank's drift against the place's light air (1: 0.06 to 0.14 of the lean, which in a still stood still), how strongly the lit smoke in its foot is
        /// seen (a puff's most alpha at a glow of 1) and the added red under it (the same). Live knobs: they take at the next bank stood.
        /// </summary>
        public static float BankDrift = 1.5f, BankLit = 0.2f, BankGlow = 0.042f;   // (the glow 0.1 until the burnt night's exposure went from 1.25 to 2.5: every emitted light held back by 0.42)
        /// <summary>(12-25) The glowing ash fleck's own light (1: as first made; 0.42 with the burnt night's exposure at 2.5, its only user).</summary>
        public static float AshLight = 0.42f;
        /// <summary>(12-25) The ash a bed sends up into its bank (1: four grey flecks a second and a glowing one every four seconds; 0: none).</summary>
        public static float BankAsh = 1f;
        /// <summary>A bank's thickness against what its sight asks (1: as worked). A live knob.</summary>
        public static float BankThick = 1f;
        /// <summary>How far from the eye (m) a bank is stood and stepped at all: past it the night's own haze has closed over it. A live knob.</summary>
        public static float BankRange = 38f;
        /// <summary>Over how many metres a bank's puff fades into what it meets (a wall, the ground; URP's soft particles, which want the camera's depth texture). 0: off, the plain smoke material.</summary>
        public static float BankSoft = 1.2f;

        private Material _bank;
        // the banks' own material: the smoke's, fading where a puff meets a wall or the ground instead of cutting it in a line
        private Material Soft()
        {
            if (BankSoft <= 0f) return _smoke;
            if (_bank != null) return _bank;
            _bank = ImpactFx.ParticleMaterial(FxParts.Soft(64), false, Color.white, true);
            _bank.SetFloat("_SoftParticlesEnabled", 1f);
            _bank.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / BankSoft, 0f, 0f));
            _bank.EnableKeyword("_SOFTPARTICLES_ON");
            return _bank;
        }

        public void ClearPlace()
        {
            foreach (Fire f in _place) if (f.Root != null) Object.DestroyImmediate(f.Root.gameObject);
            _place.Clear();
            Cleared++;
        }

        /// <summary>
        /// How often the place's fires and smoke have been taken away (the director does it whenever the place's dressing is another, its first frame included). Who
        /// stands things here from outside the dressing (a story's banks and fires) stands them again when this has moved: the Last Night's banks were stood a frame
        /// before the first clearing, and were in no still.
        /// </summary>
        public int Cleared { get; private set; }

        public int PlaceFires => _place.Count;

        /// <summary>
        /// The torches men carry, now: a torch's flame, no pole and no light of its own, at each burning head. Call it whenever they have moved, with none to put them all
        /// out; the flames are stepped with the rest, and what has left the head stays behind a man who runs.
        /// </summary>
        public void Carry(IReadOnlyList<Vector3> heads)
        {
            int n = heads == null ? 0 : heads.Count;
            while (_carried.Count < n) { _carried.Add(Make("Carried torch " + _carried.Count, CarriedSize, false)); _carried[_carried.Count - 1].Root.gameObject.SetActive(false); }
            for (int i = 0; i < _carried.Count; i++)
            {
                Transform root = _carried[i].Root;
                bool lit = i < n && !root.gameObject.activeSelf;
                if (root.gameObject.activeSelf != i < n) root.gameObject.SetActive(i < n);
                if (i >= n) continue;
                root.position = heads[i];
                if (lit) Step(_carried[i], true, 0f);
            }
        }

        /// <summary>A carried torch's flame against a planted one's (its head is 0.2 m of wrapped stave).</summary>
        public const float CarriedSize = 0.8f;

        // a siege's smoke: slow, wide, leaning with the wind as it climbs and thinning into the haze
        private static void Rising(ParticleSystem s, float size, Color colour, float thick = 0f)
        {
            float k = Mathf.Sqrt(size);
            var main = s.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(20f, 28f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.4f * size, 4f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            // (desert 4, thick: a signal fire's one column: more puffs, each fainter, born close and all carried the same way, so they overlap into one leaning body)
            float tight = Mathf.Clamp01(thick);
            main.startColor = thick > 0f ? new Color(colour.r, colour.g, colour.b, colour.a / (1f + 0.6f * thick)) : colour;
            var e = s.emission; e.enabled = true; e.rateOverTime = 2f * (1f + 2f * thick);
            var shape = s.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Lerp(0.6f, 0.3f, tight) * size;
            shape.position = new Vector3(0, 0.6f * size, 0);
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            float lo = Mathf.Lerp(0.7f, 0.92f, tight), hi = Mathf.Lerp(1.2f, 1.04f, tight);
            v.x = new ParticleSystem.MinMaxCurve(ColumnLean.x * lo * k, ColumnLean.x * hi * k);
            v.y = new ParticleSystem.MinMaxCurve(Mathf.Lerp(1.5f, 1.75f, tight) * k, Mathf.Lerp(2.1f, 1.9f, tight) * k);
            v.z = new ParticleSystem.MinMaxCurve(ColumnLean.y * lo * k, ColumnLean.y * hi * k);
            var z = s.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1.5f), new Keyframe(1f, 3.6f)));
            var c = s.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(0.5f, 0.47f, 0.45f), 0f), new GradientColorKey(new Color(0.85f, 0.85f, 0.85f), 0.3f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.05f), new GradientAlphaKey(0.6f, 0.35f), new GradientAlphaKey(0.3f, 0.7f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            var r = s.rotationOverLifetime;
            r.enabled = true;
            r.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            var n = s.noise;
            n.enabled = true;
            n.strength = Mathf.Lerp(1.1f, 0.5f, tight) * k;
            n.frequency = 0.08f;
            n.scrollSpeed = 0.05f;
            s.GetComponent<ParticleSystemRenderer>().sortingFudge = 4f;
            if (size < 0.5f)
            {
                // (final: a stove's or a cook fire's smoke: a thin wisp, close-set and soft, that climbs a dozen metres and is gone)
                main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
                main.startSize = new ParticleSystem.MinMaxCurve(1.6f * size, 2.6f * size);
                e.rateOverTime = 5f;
                v.x = new ParticleSystem.MinMaxCurve(ColumnLean.x * 0.3f, ColumnLean.x * 0.42f);
                v.y = new ParticleSystem.MinMaxCurve(0.85f, 1.05f);
                v.z = new ParticleSystem.MinMaxCurve(ColumnLean.y * 0.3f, ColumnLean.y * 0.42f);
                n.strength = 0.22f;
                shape.radius = 0.08f; shape.position = Vector3.zero;
            }
        }

        /// <summary>The way a column of smoke leans as it climbs (m/s east, north): the place's light air. A live knob.</summary>
        public static Vector2 ColumnLean = new Vector2(1.5f, 0.5f);

        public void ClearBlazes()
        {
            foreach (Fire f in _blazes) Object.DestroyImmediate(f.Root.gameObject);
            _blazes.Clear();
        }

        private Fire Make(string name, float size, bool pole)
        {
            var f = new Fire { Size = size };
            var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
            o.transform.SetParent(_root.transform, false);
            f.Root = o.transform;
            if (pole)
            {
                var p = new GameObject("Pole") { hideFlags = HideFlags.DontSave };
                p.transform.SetParent(f.Root, false);
                p.AddComponent<MeshFilter>().sharedMesh = _poleMesh;
                var r = p.AddComponent<MeshRenderer>();
                r.sharedMaterial = _wood;
                f.Pole = p.transform;
                var head = new GameObject("Head") { hideFlags = HideFlags.DontSave };
                head.transform.SetParent(f.Root, false);
                head.AddComponent<MeshFilter>().sharedMesh = _poleMesh;
                // (final, Edo pass 3: the torch's own light stands over its head and pole: their shadow fell straight down, a dark disc at its foot)
                { var hr = head.AddComponent<MeshRenderer>(); hr.sharedMaterial = _pitch; hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                head.transform.localScale = new Vector3(0.085f, 0.09f, 0.085f);
                head.transform.localPosition = new Vector3(0f, -0.06f, 0f);
                f.Head = head.transform;
            }
            f.Flame = FxParts.Make(f.Root, "Flame", _flame, 400, -0.05f);
            Flame(f.Flame, size);
            // (round 4: a bright core inside the tongues, so a torch reads as hot as a brazier: the stand-ins as the place's own fires)
            f.Core = FxParts.Make(f.Root, "Core", _flame, 200, -0.04f);
            Core(f.Core, size);
            f.Embers = FxParts.Make(f.Root, "Embers", _ember, 200, -0.02f);
            Embers(f.Embers, size);
            f.Smoke = FxParts.Make(f.Root, "Smoke", _smoke, 120, -0.01f);
            Smoke(f.Smoke, size);
            Rates(f);
            return f;
        }

        private void Rates(Fire f)
        {
            if (f.Flame == null) return;
            float s = Mathf.Sqrt(f.Size);
            var e = f.Flame.emission; e.enabled = true; e.rateOverTime = _spec.Flames * s;
            var c = f.Core.emission; c.enabled = true; c.rateOverTime = _spec.Flames * 0.6f * s;
            var m = f.Embers.emission; m.enabled = _spec.Embers > 0; m.rateOverTime = _spec.Embers * s;
            var k = f.Smoke.emission; k.enabled = _spec.Smoke > 0; k.rateOverTime = _spec.Smoke * s;
        }

        private static void Flame(ParticleSystem s, float size)
        {
            var main = s.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f * size, 0.3f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.startColor = new Color(1f, 0.85f, 0.55f, 0.85f);
            var shape = s.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f * size;
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            v.y = new ParticleSystem.MinMaxCurve(0.7f * Mathf.Sqrt(size), 1.1f * Mathf.Sqrt(size));
            v.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            var c = s.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(1f, 0.62f, 0.2f), 0.35f), new GradientColorKey(new Color(0.85f, 0.22f, 0.05f), 0.8f), new GradientColorKey(new Color(0.4f, 0.08f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.1f), new GradientAlphaKey(0.55f, 0.55f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            var z = s.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.35f)));
            var n = s.noise;
            n.enabled = true;
            n.strength = 0.18f;
            n.frequency = 2.2f;
            n.scrollSpeed = 1.2f;
            var r = s.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = -2f;
        }

        private static void Core(ParticleSystem s, float size)
        {
            var main = s.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f * size, 0.14f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            main.startColor = new Color(1f, 0.93f, 0.7f, 1f);
            var shape = s.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.035f * size;
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            v.y = new ParticleSystem.MinMaxCurve(0.45f * Mathf.Sqrt(size), 0.75f * Mathf.Sqrt(size));
            v.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            var c = s.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 1f, 0.9f), 0f), new GradientColorKey(new Color(1f, 0.8f, 0.4f), 0.6f), new GradientColorKey(new Color(1f, 0.5f, 0.15f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            var z = s.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.4f)));
            var n = s.noise;
            n.enabled = true;
            n.strength = 0.08f;
            n.frequency = 3f;
            n.scrollSpeed = 1.5f;
            var r = s.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = -3f;
        }

        private static void Embers(ParticleSystem s, float size)
        {
            var main = s.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.028f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.3f, 1f), new Color(1f, 0.45f, 0.12f, 1f));
            var shape = s.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f * size;
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            v.y = new ParticleSystem.MinMaxCurve(0.9f, 1.8f);
            v.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            var n = s.noise;
            n.enabled = true;
            n.strength = 0.6f;
            n.frequency = 0.8f;
            FxParts.FadeOut(s, 0.5f);
        }

        private static void Smoke(ParticleSystem s, float size)
        {
            var main = s.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 3.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f * size, 0.4f * size);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.16f, 0.15f, 0.14f, 0.22f);
            var shape = s.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f * size;
            shape.position = new Vector3(0, 0.35f * size, 0);
            var v = s.velocityOverLifetime;
            v.enabled = true;
            v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f);
            v.y = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            v.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            var z = s.sizeOverLifetime;
            z.enabled = true;
            z.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3f));
            var c = s.colorOverLifetime;
            c.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            c.color = g;
            s.GetComponent<ParticleSystemRenderer>().sortingFudge = 2f;
        }

        /// <summary>
        /// Stand a fire under each enabled torch light (the head just under the light), step them to <paramref name="seconds"/> (the fight's time), flicker the
        /// lights round <paramref name="intensity"/> (no more than the eye takes at <paramref name="exposure"/> stops, <see cref="FireRules.FlameMost"/>), and give the nearest <see cref="FireSpec.ShadowedLights"/> their shadows.
        /// </summary>
        public void Update(IReadOnlyList<Light> lights, double seconds, Vector3 eye, float intensity = FireRules.TorchIntensity, float reach = 1f, float exposure = -99f, float snow = 1f, IReadOnlyList<Vector3> men = null)
        {
            _root.SetActive(On);
            if (!On) return;
            int on = 0;
            for (int i = 0; i < lights.Count; i++) if (lights[i] != null && lights[i].enabled) on++;
            while (_torches.Count < on) _torches.Add(Make("Torch " + _torches.Count, 1f, true));
            _rank.Clear();
            int t = 0;
            for (int i = 0; i < lights.Count; i++)
            {
                Light l = lights[i];
                if (l == null || !l.enabled) continue;
                Fire f = _torches[t++];
                f.Root.gameObject.SetActive(true);
                Vector3 head = l.transform.position - new Vector3(0, 0.12f, 0);
                f.Root.position = head;
                if (f.Pole != null)
                {
                    float h = Mathf.Max(0.3f, head.y - Ground(head));
                    f.Pole.localScale = new Vector3(0.05f, h * 0.5f, 0.05f);
                    f.Pole.localPosition = new Vector3(0, -h * 0.5f, 0);
                }
                Color warm = l.color.linear;
                l.intensity = Mathf.Min(intensity, FireRules.FlameMost(exposure, l.transform.position.y - Ground(l.transform.position), warm.maxColorComponent, FireRules.GroundWhite(snow))) * FireRules.Flicker(seconds, i);
                l.range = _spec.LightRange * reach;
                // (a torch whose shadows nobody would see casts none: FireRules.ShadowSeen. It is put behind every torch that would)
                // (12-25, the hunt's reading: the light's place was read from Unity twice for every man, every frame, also for a torch beyond the eye's reach whose
                // answer is known. Read once; no man looked at past the eye's reach; the first man near enough ends the search)
                Vector3 at = l.transform.position;
                float toEye = (at - eye).magnitude, toMan = float.PositiveInfinity;
                bool inEye = FireRules.ShadowEye <= 0f || toEye <= FireRules.ShadowEye;
                for (int m = 0; inEye && men != null && m < men.Count; m++)
                {
                    float dx = men[m].x - at.x, dz = men[m].z - at.z, d = dx * dx + dz * dz;
                    if (d < toMan) toMan = d;
                    if (FireRules.ShadowMan > 0f && d <= FireRules.ShadowMan * FireRules.ShadowMan) break;
                }
                toMan = Mathf.Sqrt(toMan);
                _rank.Add((FireRules.ShadowSeen(toEye, men != null ? toMan : 0f) ? toEye * toEye : float.PositiveInfinity, i));
            }
            for (int k = t; k < _torches.Count; k++) _torches[k].Root.gameObject.SetActive(false);
            _rank.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            for (int r = 0; r < _rank.Count; r++) lights[_rank[r].Item2].shadows = FireRules.Shadowed(_spec, r) && !float.IsPositiveInfinity(_rank[r].Item1) ? _spec.Shadows : LightShadows.None;

            for (int k = 0; k < t; k++) Nearness(_torches[k], eye);
            foreach (Fire f in _blazes) Nearness(f, eye);
            foreach (Fire f in _carried) if (f.Root.gameObject.activeSelf) Nearness(f, eye);
            foreach (Fire f in _place) if (!f.Bank) Nearness(f, eye);
            double dt = double.IsNaN(_last) ? double.PositiveInfinity : seconds - _last;
            bool seek = dt < 0 || dt > 0.5;
            for (int k = 0; k < t; k++) Step(_torches[k], seek, (float)dt);
            foreach (Fire f in _blazes) Step(f, seek, (float)dt);
            foreach (Fire f in _carried) if (f.Root.gameObject.activeSelf) Step(f, seek, (float)dt);
            foreach (Fire f in _place)
            {
                if (f.Bank)
                {
                    // (a bank far from the eye is neither drawn nor stepped; one come back into range is filled as if it had lain there all the while)
                    Vector3 to = f.Root.position - eye;
                    bool away = to.x * to.x + to.z * to.z > BankRange * BankRange;
                    if (away != f.Away || f.Root.gameObject.activeSelf == away) { f.Root.gameObject.SetActive(!away); if (!away) { f.Column.Simulate(30f, false, true, false); if (f.Glow != null) f.Glow.Simulate(3.5f, false, true, false); if (f.Foot != null) f.Foot.Simulate(20f, false, true, false); } f.Away = away; if (!away) continue; }
                    if (away) continue;
                }
                Step(f, seek, (float)dt);
                // (a column has been climbing for as long as it lives)
                Step(f.Glow, seek, (float)dt);
                if (f.Column != null) { if (seek) f.Column.Simulate(30f, false, true, false); else if (dt > 0) f.Column.Simulate((float)dt, false, false, false); }
                if (f.Foot != null) { if (seek) f.Foot.Simulate(20f, false, true, false); else if (dt > 0) f.Foot.Simulate((float)dt, false, false, false); }
            }
            _last = seconds;
        }

        /// <summary>
        /// (12-25) A flame by the lens: from <see cref="NearTo"/> metres inward its tongues, core, sparks and glow thin out, and at <see cref="NearFrom"/> none is drawn.
        /// A torch dropped at the camera's foot, or carried past it, drew its added sprites screen-high, one over another, into flat white coins. Done here on each
        /// fire's own renderers and not in the particle shader's camera fade, whose variant a player build does not keep for a material made in code. Live knobs.
        /// </summary>
        // (lastnight-5: thinned evenly from 3.2 m in, a flame a metre off fell apart into single cones. It stays whole to 1.4 m; only at the lens it goes. UNSEEN)
        public static float NearFrom = 0.45f, NearTo = 1.4f;
        private static readonly int BaseColour = Shader.PropertyToID("_BaseColor");
        private MaterialPropertyBlock _block;

        private void Nearness(Fire f, Vector3 eye)
        {
            float d = (f.Root.position - eye).magnitude, near = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NearFrom, NearTo, d));
            if (Mathf.Abs(near - f.Near) < 0.01f && !(near <= 0f && f.Near > 0f) && !(near >= 1f && f.Near < 1f)) return;
            f.Near = near;
            if (_block == null) _block = new MaterialPropertyBlock();
            _block.SetColor(BaseColour, new Color(near, near, near, near));
            Thin(f.Flame, near); Thin(f.Core, near); Thin(f.Embers, near); Thin(f.Glow, near);
        }

        private void Thin(ParticleSystem s, float near)
        {
            if (s == null) return;
            var r = s.GetComponent<ParticleSystemRenderer>();
            if (near >= 1f) r.SetPropertyBlock(null); else r.SetPropertyBlock(_block);
        }

        /// <summary>The ground under a torch (the director's ground: 0 where it has none).</summary>
        public System.Func<Vector3, float> GroundAt;
        private float Ground(Vector3 at) => GroundAt != null ? GroundAt(at) : 0f;

        private static void Step(Fire f, bool seek, float dt)
        {
            // (round 4: no array a frame)
            Step(f.Flame, seek, dt); Step(f.Core, seek, dt); Step(f.Embers, seek, dt); Step(f.Smoke, seek, dt);
        }

        private static void Step(ParticleSystem s, bool seek, float dt)
        {
            if (s == null) return;
            // a seek or the first frame: the fire has been burning; fill it as if for a few seconds
            if (seek) s.Simulate(3.5f, false, true, false);
            else if (dt > 0f) s.Simulate(dt, false, false, false);
        }

        public void Hide()
        {
            foreach (Fire f in _torches) f.Root.gameObject.SetActive(false);
        }

        public void Destroy()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            FxParts.Lose(_flame);
            FxParts.Lose(_ember);
            FxParts.Lose(_smoke);
            if (_bank != null) FxParts.Lose(_bank);
            Object.DestroyImmediate(_wood);
            Object.DestroyImmediate(_pitch);
        }
    }
}
