// The battle tutorial's guides drawn on the ground of the live game (the gap TutorialGuide.cs leaves to the viewer: "the ground guides"). When the run
// stops on a mistake (the card's TutorialView.Mistake), the mistake's guide is drawn: 'range' (a volley too soon or too late) a gold ring round his
// gunners at the matchlock's range with a gold line out to it toward the spearmen; 'flank' (a charge too soon or into their faces) the gold road from
// his horse round the end of his line, out past their flank and in behind them, its chevrons crawling the way to go and a gold arrowhead into their
// backs. The guide stays a while after the mistake is put away (battleguide.js / main.js BATTLE_GUIDE_SECONDS), then goes. One mesh, unlit, its
// colours in its vertices, laid on the ground's height and lifted clear of it; rebuilt from the men as drawn twice a second (the road's crawl each frame).
using System;
using System.Collections.Generic;
using Hacs.Game.Tutorial;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Guides
{
    /// <summary>Which guide a card calls for, and how long it stays.</summary>
    public static class GuidePlan
    {
        public const string Range = "range", Flank = "flank";
        /// <summary>main.js BATTLE_GUIDE_SECONDS: the guide is still drawn this long (s) after the mistake is put away.</summary>
        public const float LingerSeconds = 9f;

        private static Dictionary<string, string> _guides;

        /// <summary>The guide a mistake draws (BattleSteps.Mistakes' Guide: 'range' or 'flank'), null for none.</summary>
        public static string GuideOf(string mistake)
        {
            if (string.IsNullOrEmpty(mistake)) return null;
            if (_guides == null)
            {
                var guides = new Dictionary<string, string>();
                foreach (KeyValuePair<string, BattleMistake> entry in BattleSteps.Mistakes) guides[entry.Key] = entry.Value.Guide;
                _guides = guides;
            }
            return _guides.TryGetValue(mistake, out string guide) ? guide : null;
        }

        /// <summary>The guide a card calls for: its own <see cref="TutorialView.Guide"/>, else (a mistake held with none said) the mistake's by BattleSteps.Mistakes.</summary>
        public static string GuideOf(TutorialView view)
        {
            if (view == null || view.Mistake == null) return null;
            return view.Guide ?? GuideOf(view.Mistake);
        }

        /// <summary>
        /// The guide to draw now: the mistake's while it is held, then the last one's till <paramref name="until"/>; none outside the battle part or after
        /// its end. <paramref name="held"/> is the card the guide was called by (its snapshot of the field), kept while the guide lingers.
        /// </summary>
        public static string Now(TutorialView view, double now, ref string last, ref double until, ref TutorialView held)
        {
            if (view == null || view.Part != TutorialGuide.Battle || view.Finished) { last = null; until = double.NegativeInfinity; held = null; return null; }
            string guide = GuideOf(view);
            if (guide != null)
            {
                last = guide;
                until = now + LingerSeconds;
                held = view;
                return guide;
            }
            if (last != null && now <= until) return last;
            held = null;
            return null;
        }

        public static string Now(TutorialView view, double now, ref string last, ref double until)
        {
            TutorialView held = null;
            return Now(view, now, ref last, ref until, ref held);
        }

        /// <summary>The ring's radius: the card's <see cref="TutorialView.GuideRange"/> when it says one (above 0), else <paramref name="fallback"/>.</summary>
        public static float RangeOf(TutorialView held, float fallback) =>
            held != null && held.GuideRange > 0 && !double.IsNaN(held.GuideRange) && !double.IsInfinity(held.GuideRange) ? (float)held.GuideRange : fallback;

        /// <summary>A sim [x, z] as a Unity ground point (z as drawn); false for none.</summary>
        public static bool Point(double[] xz, out Vector2 at)
        {
            at = default;
            if (xz == null || xz.Length < 2 || double.IsNaN(xz[0]) || double.IsNaN(xz[1])) return false;
            at = new Vector2((float)xz[0], Hacs.Sim.SimSpace.Z((float)xz[1]));
            return true;
        }

        /// <summary>
        /// The field the guide is laid from: the card's snapshot (the sim's own centres and facing, from the tick the mistake came) wherever it gives one,
        /// the men as drawn for the rest (a centre the card leaves null, and the general, who is always the live one).
        /// </summary>
        public static GuideField Merge(GuideField drawn, TutorialView held)
        {
            if (held == null) return drawn;
            GuideField field = drawn;
            if (Point(held.GuideShotCentre, out Vector2 shot)) { field.HasShot = true; field.ShotCentre = shot; }
            if (Point(held.GuideEnemyCentre, out Vector2 enemy)) { field.HasEnemy = true; field.EnemyCentre = enemy; }
            if (Point(held.GuideEnemyFacing, out Vector2 facing) && facing.sqrMagnitude > 1e-8f) field.EnemyFacing = facing.normalized;
            return field;
        }
    }

    /// <summary>The guides in the live scene: made by the tutorial's card (Player/Tutorial) for a tutorial run; reads the card and the men as drawn.</summary>
    public sealed class TutorialGuides : MonoBehaviour
    {
        /// <summary>
        /// The matchlock's effective range (m) the ring is drawn at while the card does not say it (BattleWatch.Range: ai.js effectiveRange, DRILL.holdFire
        /// halfBreadth 0.2 m over a matchlock's ~0.014 rad spread; the fire step's "about fourteen paces").
        /// </summary>
        public const float FallbackRange = 14f;
        /// <summary>The guide's shape is laid again from the men this often (s).</summary>
        public const float RelaySeconds = 0.5f;

        /// <summary>The card now (default: the sim's TutorialLink). Tests and the proof set it.</summary>
        public Func<TutorialView> Feed;
        /// <summary>A guide drawn whatever the card says ('range' or 'flank'): the proof's.</summary>
        public static string Force;
        /// <summary>The live watch whose men and ground are read (found when null).</summary>
        public LiveWatch Watch;

        public string Shown { get; private set; }
        /// <summary>The ring's centre and radius, the range line's ends, the road (Unity x, z) as last laid.</summary>
        public Vector2 RingCentre { get; private set; }
        public float RingRadius { get; private set; }
        public Vector2 LineStart { get; private set; }
        public Vector2 LineEnd { get; private set; }
        public Vector2[] Road { get; private set; }

        private string _last;
        private TutorialView _held;
        private double _until = double.NegativeInfinity, _laidAt = double.NegativeInfinity;
        private string _laidFor;
        private bool _laid, _dirty;
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private readonly GuideMeshData _data = new GuideMeshData();
        private readonly List<PathSample> _scratch = new List<PathSample>();
        private readonly List<GuideMan> _men = new List<GuideMan>();
        private FrameBuffer _frame;
        private float _findAt;

        private void Awake()
        {
            var drawn = new GameObject("Anatomical Warfare tutorial ground guide");
            drawn.transform.SetParent(transform, false);
            _mesh = new Mesh { name = "tutorial guide" };
            _mesh.MarkDynamic();
            drawn.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = drawn.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _material = MakeMaterial();
            _renderer.sharedMaterial = _material;
            _renderer.enabled = false;
        }

        /// <summary>Unlit, its colour the vertices', blended, no depth written, both faces (Sprites/Default: always in the player, FoundByName).</summary>
        public static Material MakeMaterial()
        {
            Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var material = new Material(shader) { name = "tutorial guide", hideFlags = HideFlags.DontSave };
            // (over the ground and the grass, under the HUD: drawn late among the see-through things)
            material.renderQueue = (int)RenderQueue.Transparent + 50;
            return material;
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
        }

        private static TutorialView Linked()
        {
            try { return Hacs.Viewer.CSharpSim.Data.Tutorial.Current; }
            catch (Exception) { return null; }
        }

        private void Update()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            string guide = Force ?? GuidePlan.Now((Feed ?? Linked)(), now, ref _last, ref _until, ref _held);
            if (guide == null)
            {
                if (_renderer.enabled) _renderer.enabled = false;
                Shown = null;
                _laid = false;
                return;
            }
            if (Watch == null && Time.unscaledTime >= _findAt)
            {
                Watch = FindAnyObjectByType<LiveWatch>();
                _findAt = Time.unscaledTime + 1f;
            }
            if (!_laid || guide != _laidFor || now - _laidAt >= RelaySeconds)
            {
                if (Lay(guide)) { _laid = true; _laidFor = guide; _dirty = true; }
                _laidAt = now;
            }
            if (!_laid) { _renderer.enabled = false; return; }
            Shown = guide;
            // (the ring and line made again only when laid again; the road each frame, its chevrons crawling)
            if (_dirty || guide == GuidePlan.Flank) Draw(guide, (float)now);
            _dirty = false;
            // (the pulse: battleguide.js update)
            float pulse = 0.7f + 0.3f * Mathf.Cos((float)now * Mathf.PI * 2f * GuideLook.PulseHz);
            _material.color = new Color(1f, 1f, 1f, 0.7f + 0.3f * pulse);
            _renderer.enabled = true;
        }

        private Func<float, float, float> Ground()
        {
            Func<Vector3, float> ground = Watch != null ? Watch.Pad.Ground : null;
            if (ground == null) return null;
            return (x, z) => ground(new Vector3(x, 0f, z));
        }

        /// <summary>
        /// The guide's shape: the card's snapshot of the field where it gives one (the ring sits where his guns stood when the mistake came), the men as
        /// drawn now for the rest; false with nothing to lay it from.
        /// </summary>
        private bool Lay(string guide)
        {
            BattleViewer viewer = Watch != null ? Watch.Viewer : null;
            IFrameSource source = viewer != null ? viewer.Source : null;
            FrameBuffer drawn = viewer != null ? viewer.Drawn : null;
            GuideField field = default;
            field.Half = 2f;
            field.EnemyFacing = new Vector2(-1, 0);
            if (source != null && drawn != null)
            {
                GuideScene.Men(drawn, source.Fighter, source.FighterCount, _men);
                field = GuideScene.Read(_men, Watch.Pad.Played ? Watch.Pad.Player : -1);
            }
            return LayFrom(guide, GuidePlan.Merge(field, _held), GuidePlan.RangeOf(_held, FallbackRange));
        }

        /// <summary>The guide's shape from a field (the tests' way in): the ring and line round his gunners, or the road from him round their flank.</summary>
        public bool LayFrom(string guide, GuideField field, float range)
        {
            if (guide == GuidePlan.Range)
            {
                if (!field.HasShot && !field.HasGeneral) return false;
                RingCentre = field.HasShot ? field.ShotCentre : field.General;
                RingRadius = range;
                (Vector2 start, Vector2 end) = GuideGeometry.RangeLine(RingCentre, field.TowardEnemy, range);
                LineStart = start;
                LineEnd = end;
                return true;
            }
            if (guide == GuidePlan.Flank)
            {
                if (!field.HasEnemy || !field.HasGeneral) return false;
                Road = GuideGeometry.FlankRoad(field.General, field.EnemyCentre, field.EnemyFacing, field.Half);
                return true;
            }
            return false;
        }

        private void Draw(string guide, float now)
        {
            _data.Clear();
            Func<float, float, float> ground = Ground();
            if (guide == GuidePlan.Range)
            {
                GuideGeometry.RingMesh(_data, RingCentre, RingRadius, ground, _scratch);
                GuideGeometry.RangeLineMesh(_data, LineStart, LineEnd, ground, _scratch);
            }
            else GuideGeometry.RoadMesh(_data, Road, ground, now * GuideLook.Crawl, _scratch);
            _mesh.Clear();
            _mesh.indexFormat = _data.Vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            _mesh.SetVertices(_data.Vertices);
            _mesh.SetColors(_data.Colours);
            _mesh.SetTriangles(_data.Triangles, 0, false);
            // (the bounds wide, so a guide half off the screen is never culled whole)
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        }
    }
}
