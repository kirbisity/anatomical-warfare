using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The pair of scabbards an outfit's daisho is (wardrobe.js, extras: the katana's and the wakizashi's), thrust through the sash at the left hip, edge up, mouths before the
    /// belly and ends behind, lacquered, a cord knotted round each; and in each the hilt of its sword while it is there: not in his hand, and not
    /// lying where he lost it. A live fight drew none: the helmets' file has only a
    /// recorded duel's. Rigid on the hips. Only near the camera.
    /// </summary>
    public sealed class Sheaths
    {
        /// <summary>As far from the camera as they are drawn (m).</summary>
        public const float Reach = 25f;
        /// <summary>Of a man 1.8 m tall (m): its length, how high over the hips' middle, how much it slopes down behind, how far in from the outer one.</summary>
        private static readonly (string Blade, float Length, float Lift, float Slope, float In)[] Pair = { ("katana", 0.74f, 0.05f, 0.36f, 0f), ("wakizashi", 0.5f, 0.075f, 0.2f, 0.03f) };
        private const float Aside = 0.165f, AsideArmoured = 0.19f, Before = 0.2f, Curve = 0.016f;

        private struct Worn { public bool Has; public Color32 Lacquer, Cord; public float Scale, Aside; }

        private readonly Material _material;
        private readonly bool _shadows;
        private Worn[] _men = Array.Empty<Worn>();
        // (the first frame each sword of a pair was seen in his hands, by man and blade: the fight may be wound back before it)
        private int[] _drawn = Array.Empty<int>();
        /// <summary>A sword lying this near a man who has drawn one such is his (m).</summary>
        private const float Lost = 8f;
        // (made once, kept for every battle)
        private static Mesh _sayaMesh, _cordMesh, _hiltMesh;
        private InstanceBatch _saya, _cord, _hilt;

        public Sheaths(Material material, bool shadows) { _material = material; _shadows = shadows; }

        /// <summary>Who of the source's men wears a pair, and its colours.</summary>
        public void Bind(IFrameSource source)
        {
            _men = new Worn[source.FighterCount];
            _drawn = new int[source.FighterCount * Pair.Length];
            Array.Fill(_drawn, int.MaxValue);
            for (int i = 0; i < _men.Length; i++)
            {
                FighterInfo info = source.Fighter(i);
                if (info?.Dress == null || info.Body == null) continue;
                DressValue extras = ArmourPipeline.LookOf(info.Dress).Get("extras");
                for (int k = 0; extras.IsArray && k < extras.Count; k++)
                {
                    if (extras[k].Get("kind").AsString() != "daisho") continue;
                    Color32 lacquer = Of(extras[k].Get("color").AsString(), new Color32(21, 21, 26, 255));
                    _men[i] = new Worn
                    {
                        Has = true, Lacquer = lacquer, Cord = Of(extras[k].Get("cord").AsString(), lacquer), Scale = (float)(info.Body.HeightM / 1.8), Aside = info.Armour.a > 0 ? AsideArmoured : Aside,
                    };
                }
            }
        }

        private static Color32 Of(string hex, Color32 otherwise) => hex != null && ColorUtility.TryParseHtmlString(hex, out Color c) ? (Color32)c : otherwise;

        public void Add(IFrameSource source, FrameBuffer f, int i, Vector3 eye, List<InstanceBatch> used)
        {
            if (i >= _men.Length || !_men[i].Has) return;
            Vector3 pelvis = f.Particle(i, P.Pelvis);
            if ((pelvis - eye).sqrMagnitude > Reach * Reach) return;
            Vector3 up = f.Particle(i, P.Neck) - pelvis, left = f.Particle(i, P.LHip) - f.Particle(i, P.RHip);
            if (up.sqrMagnitude < 1e-6f || left.sqrMagnitude < 1e-6f) return;
            // (the hips' own upright: part of the way to the trunk's lean, square to the line of the hips)
            left.Normalize();
            up = Vector3.Lerp(Vector3.up, up.normalized, 0.5f);
            up = (up - left * Vector3.Dot(up, left)).normalized;
            Vector3 ahead = SimDrawn.Cross(left, up);
            if (_saya == null)
            {
                _saya = new InstanceBatch(_sayaMesh != null ? _sayaMesh : _sayaMesh = Saya(), _material, _shadows);
                _cord = new InstanceBatch(_cordMesh != null ? _cordMesh : _cordMesh = Cord(), _material, _shadows);
                _hilt = new InstanceBatch(_hiltMesh != null ? _hiltMesh : _hiltMesh = Hilt(), _material, _shadows);
                used.Add(_saya); used.Add(_cord); used.Add(_hilt);
            }
            Worn man = _men[i];
            byte flags = f.Flags[i];
            string main = FrameFlags.HasMain(flags) && f.MainKind[i] < source.Weapons.Count ? source.Weapons[f.MainKind[i]].Kind : null;
            string off = FrameFlags.HasOff(flags) && f.OffKind[i] < source.Weapons.Count ? source.Weapons[f.OffKind[i]].Kind : null;
            int which = -1;
            foreach ((string blade, float length, float lift, float slope, float inward) in Pair)
            {
                int drawn = i * Pair.Length + ++which;
                Vector3 back = (-ahead - up * slope + left * 0.12f).normalized;
                // (its edge up: the curve's hollow is over it)
                Vector3 hollow = (up - back * Vector3.Dot(up, back)).normalized;
                Vector3 middle = pelvis + (up * lift + left * (man.Aside - inward) + back * (length * (0.5f - Before))) * man.Scale;
                Quaternion turn = Quaternion.LookRotation(hollow, back);
                var size = new Vector3(man.Scale, length * man.Scale, man.Scale);
                _saya.Add(Matrix4x4.TRS(middle, turn, size), man.Lacquer);
                _cord.Add(Matrix4x4.TRS(middle - (back * (length * 0.24f) + hollow * (Curve * 0.7f)) * man.Scale, turn, Vector3.one * man.Scale), man.Cord);
                if (main == blade || off == blade) { _drawn[drawn] = Math.Min(_drawn[drawn], f.Frame); continue; }
                if (f.Frame > _drawn[drawn] && (FrameFlags.State(flags) == FrameFlags.Out || LiesNear(source, blade, pelvis))) continue;
                _hilt.Add(Matrix4x4.TRS(middle - back * (length * 0.5f * man.Scale), turn, new Vector3(man.Scale, (blade == "katana" ? 1f : 0.68f) * man.Scale, man.Scale)), new Color32(255, 255, 255, 255));
            }
        }

        private static bool LiesNear(IFrameSource source, string blade, Vector3 man)
        {
            IReadOnlyList<LooseWeapon> loose = (source as LiveJsFrames)?.Loose;
            for (int k = 0; loose != null && k < loose.Count; k++)
                if (loose[k].Kind == blade && (new Vector3(loose[k].Arms[0], loose[k].Arms[1], loose[k].Arms[2]) - man).sqrMagnitude < Lost * Lost) return true;
            return false;
        }

        // ---- the meshes: y along, from the mouth (-) to the end (+), z the hollow of the curve

        private sealed class Tube
        {
            public readonly List<Vector3> Points = new List<Vector3>(), Normals = new List<Vector3>();
            public readonly List<Color32> Colours = new List<Color32>();
            public readonly List<Vector2> Finish = new List<Vector2>();
            public readonly List<int> Triangles = new List<int>();
            public const int Round = 12;

            /// <summary>A length of an oval bar through its rings (along, across x, across z, z's offset), its two ends closed.</summary>
            public void Bar((float Y, float X, float Z, float Off)[] rings, Color32 colour, float smooth, float metal)
            {
                int first = Points.Count;
                foreach ((float y, float x, float z, float off) in rings)
                    for (int s = 0; s < Round; s++)
                    {
                        float a = Mathf.PI * 2f * s / Round;
                        Put(new Vector3(Mathf.Cos(a) * x, y, Mathf.Sin(a) * z + off), new Vector3(Mathf.Cos(a) / x, 0f, Mathf.Sin(a) / z).normalized, colour, smooth, metal);
                    }
                for (int r = 0; r + 1 < rings.Length; r++)
                    for (int s = 0; s < Round; s++)
                    {
                        int a = first + r * Round + s, b = first + r * Round + (s + 1) % Round;
                        Face(a, b, b + Round); Face(a, b + Round, a + Round);
                    }
                foreach (int r in new[] { 0, rings.Length - 1 })
                {
                    Vector3 way = r == 0 ? Vector3.down : Vector3.up;
                    int middle = Points.Count;
                    Put(new Vector3(0f, rings[r].Y, rings[r].Off), way, colour, smooth, metal);
                    for (int s = 0; s < Round; s++) Put(Points[first + r * Round + s], way, colour, smooth, metal);
                    for (int s = 0; s < Round; s++) Face(middle, middle + 1 + s, middle + 1 + (s + 1) % Round);
                }
            }

            private void Put(Vector3 at, Vector3 normal, Color32 colour, float smooth, float metal) { Points.Add(at); Normals.Add(normal); Colours.Add(colour); Finish.Add(new Vector2(smooth, metal)); }

            private void Face(int a, int b, int c)
            {
                bool turned = Vector3.Dot(Vector3.Cross(Points[b] - Points[a], Points[c] - Points[a]), Normals[a] + Normals[b] + Normals[c]) < 0f;
                Triangles.Add(a); Triangles.Add(turned ? c : b); Triangles.Add(turned ? b : c);
            }

            public Mesh Made(string name)
            {
                var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                mesh.SetVertices(Points);
                mesh.SetNormals(Normals);
                mesh.SetColors(Colours);
                mesh.SetUVs(0, Finish);
                mesh.SetTriangles(Triangles, 0);
                return mesh;
            }
        }

        // (alpha 255: the instance's colour; 0: its own)
        private static readonly Color32 Tinted = new Color32(255, 255, 255, 255), Iron = new Color32(46, 44, 42, 0), Ray = new Color32(206, 198, 176, 0), Wrap = new Color32(30, 32, 44, 0), Horn = new Color32(28, 24, 20, 0);

        private static float Bow(float y) => -Curve * (1f - 4f * y * y);

        private static Mesh Saya()
        {
            var tube = new Tube();
            const int steps = 12;
            var rings = new (float, float, float, float)[steps + 1];
            for (int k = 0; k <= steps; k++) { float y = k / (float)steps - 0.5f; rings[k] = (y, Mathf.Lerp(0.0115f, 0.0095f, y + 0.5f), Mathf.Lerp(0.0195f, 0.0165f, y + 0.5f), Bow(y)); }
            tube.Bar(rings, Tinted, 0.78f, 0f);
            // the horn at its mouth, the cap on its end
            tube.Bar(new[] { (-0.505f, 0.0125f, 0.0205f, Bow(-0.5f)), (-0.485f, 0.0125f, 0.0205f, Bow(-0.485f)) }, Horn, 0.5f, 0f);
            tube.Bar(new[] { (0.47f, 0.0105f, 0.0175f, Bow(0.47f)), (0.506f, 0.0095f, 0.0155f, Bow(0.5f)) }, Horn, 0.5f, 0f);
            return tube.Made("saya");
        }

        private static Mesh Cord()
        {
            var tube = new Tube();
            for (int k = 0; k < 3; k++) { float y = -0.012f + 0.0085f * k; tube.Bar(new[] { (y - 0.004f, 0.0125f, 0.021f, 0f), (y - 0.002f, 0.0155f, 0.024f, 0f), (y + 0.002f, 0.0155f, 0.024f, 0f), (y + 0.004f, 0.0125f, 0.021f, 0f) }, Tinted, 0.15f, 0f); }
            return tube.Made("sageo");
        }

        private static Mesh Hilt()
        {
            var tube = new Tube();
            tube.Bar(new[] { (-0.006f, 0.034f, 0.038f, 0f), (-0.001f, 0.034f, 0.038f, 0f) }, Iron, 0.45f, 0.7f);
            const int bands = 9;
            for (int k = 0; k < bands; k++)
            {
                float a = -0.012f - 0.235f * k / bands, b = -0.012f - 0.235f * (k + 0.72f) / bands, c = -0.012f - 0.235f * (k + 1f) / bands;
                tube.Bar(new[] { (b, 0.0135f, 0.0185f, 0.004f * k / bands), (a, 0.0135f, 0.0185f, 0.004f * k / bands) }, Wrap, 0.15f, 0f);
                tube.Bar(new[] { (c, 0.0118f, 0.0165f, 0.004f * k / bands), (b, 0.0118f, 0.0165f, 0.004f * k / bands) }, Ray, 0.3f, 0f);
            }
            tube.Bar(new[] { (-0.262f, 0.0125f, 0.0175f, 0.004f), (-0.246f, 0.0145f, 0.0195f, 0.004f) }, Iron, 0.45f, 0.7f);
            return tube.Made("tsuka");
        }
    }
}
