using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The amphitheatre's stone, cloth and timber as meshes (slice C1), each kind on a builder of its own (a material each): the podium and its gates, the two bands of
    /// seats, the two arcades, the attic, the masts and the awning. From <see cref="ColosseumPlan"/>'s numbers alone: no Unity object but the meshes' lists.
    /// </summary>
    public sealed class ColosseumStone
    {
        public readonly StoneBuilder Travertine = new StoneBuilder(), Podium = new StoneBuilder(), Inscribed = new StoneBuilder(), Gallery = new StoneBuilder();
        public readonly StoneBuilder Wood = new StoneBuilder(), Iron = new StoneBuilder(), Linen = new StoneBuilder(), LinenDyed = new StoneBuilder(), Sand = new StoneBuilder();
        /// <summary>The eight gates' middles round the podium (angle; the first two the great gates on the long axis).</summary>
        public static readonly float[] Gates = { 0f, Mathf.PI, Mathf.PI / 2f, -Mathf.PI / 2f, Mathf.PI / 4f, -Mathf.PI / 4f, Mathf.PI * 3f / 4f, -Mathf.PI * 3f / 4f };

        private readonly ColosseumPlan _p;
        private readonly RingShapes _r;
        private readonly System.Random _random;

        public ColosseumStone(ColosseumLook look)
        {
            _p = look.Plan;
            _r = new RingShapes(_p);
            _random = new System.Random(look.Seed);
            Travertine.Tile = look.StoneTile; Gallery.Tile = look.StoneTile; Podium.Tile = look.PodiumTile; Inscribed.Tile = 1f;
            Wood.Tile = look.WoodTile; Linen.Tile = look.LinenTile; LinenDyed.Tile = look.LinenTile; Sand.Tile = look.SandTile;
            BuildSand();
            BuildPodium();
            BuildSeats(0, _p.LowerRows, _p.TreadIn, _p.LowerY, true);
            BuildArcade(_p.LowWallS, _p.LowWallY, _p.LowStorey, _p.LowArch, _p.LowImpost, _p.LowEntablature, 0f, true);
            BuildSeats(0, _p.UpperRows, _p.UpperIn, _p.UpperY, false);
            BuildArcade(_p.TopWallS, _p.TopWallY, _p.Storey, _p.Arch, _p.Impost, _p.Entablature, 0.45f, false);
            BuildAttic();
            BuildAwning();
        }

        private float Next() => (float)_random.NextDouble();

        // the sand: rings of quads out to the podium, finer toward the middle where the fight is
        private void BuildSand()
        {
            const int rings = 28, round = 96;
            for (int i = 0; i < rings; i++)
            {
                float s0 = Mathf.Pow(i / (float)rings, 1.4f), s1 = Mathf.Pow((i + 1) / (float)rings, 1.4f);
                for (int k = 0; k < round; k++)
                {
                    float t0 = Mathf.PI * 2f * k / round, t1 = Mathf.PI * 2f * (k + 1) / round;
                    Vector3 a = _p.At(s0, t0, 0f), b = _p.At(s1, t0, 0f), c = _p.At(s1, t1, 0f), d = _p.At(s0, t1, 0f);
                    Sand.Quad(a, b, c, d, Vector3.up, new Vector2(a.x, a.z), new Vector2(b.x, b.z), new Vector2(c.x, c.z), new Vector2(d.x, d.z), StoneBuilder.Grey(1f));
                }
            }
        }

        // arena.js: the podium's wall between the gates, each gate an arch through it with its passage, the cornice, the inscribed balustrade and the marble deck behind
        private void BuildPodium()
        {
            EllipsePath path = _r.Path(1f);
            var gates = new List<(float u, float width, float height, bool big)>();
            for (int i = 0; i < Gates.Length; i++)
            {
                bool big = i < 2;
                gates.Add((path.LengthAt(Mathf.Repeat(Gates[i], Mathf.PI * 2f)), big ? _p.GateBig : _p.GateSmall, big ? _p.GateBigHigh : _p.GateSmallHigh, big));
            }
            gates.Sort((a, b) => a.u.CompareTo(b.u));
            for (int i = 0; i < gates.Count; i++)
            {
                var gate = gates[i]; var next = gates[(i + 1) % gates.Count];
                float span = gate.width + 1.2f, nextSpan = next.width + 1.2f;
                float from = gate.u + span * 0.5f, to = next.u - nextSpan * 0.5f + (i == gates.Count - 1 ? path.Length : 0f);
                // the wall: dirt kicked up its foot, darker under the cornice (arena.js podiumFace)
                float t0 = path.AngleAt(from), t1 = path.AngleAt(to);
                var section = new[] { new RingPoint(1f, 0f), new RingPoint(1f, 0.4f), new RingPoint(1f, 1.3f), new RingPoint(1f, _p.Podium - 0.25f) };
                _r.Sweep(Podium, section, t0, t1, Mathf.Max(4, Mathf.CeilToInt((to - from) / 0.6f)), new Vector2(1f, 0f), q => 0.9f * (0.7f + 0.3f * Mathf.SmoothStep(0f, 1.3f, q.y)));
                // the gate: its surround in travertine, the passage dark behind it
                float radius = gate.width * 0.5f, spring = gate.height - radius;
                _r.ArchBay(Travertine, 1f, gate.u, span, 0f, _p.Podium - 0.25f, radius, spring, _p.WallDepth + _p.Passage, 0f, 0.95f, 14);
                Vector3 inward = -_p.Out(1f, path.AngleAt(gate.u));
                float back = -(_p.WallDepth + _p.Passage);
                Gallery.Quad(_r.Bend(1f, gate.u, -radius, 0f, back), _r.Bend(1f, gate.u, -radius, gate.height, back), _r.Bend(1f, gate.u, radius, gate.height, back), _r.Bend(1f, gate.u, radius, 0f, back), inward,
                    new Vector2(0, 0), new Vector2(0, gate.height), new Vector2(gate.width, gate.height), new Vector2(gate.width, 0), StoneBuilder.Grey(0.05f));
                Gallery.Quad(_r.Bend(1f, gate.u, -radius, 0.01f, 0f), _r.Bend(1f, gate.u, -radius, 0.01f, back), _r.Bend(1f, gate.u, radius, 0.01f, back), _r.Bend(1f, gate.u, radius, 0.01f, 0f), Vector3.up,
                    new Vector2(0, 0), new Vector2(0, -back), new Vector2(gate.width, -back), new Vector2(gate.width, 0), StoneBuilder.Grey(0.4f));
                if (gate.big)
                {
                    // the great gates: an iron grille, round bars and three flat ones across, set in the reveal
                    for (float x = -radius + 0.09f; x < radius - 0.05f; x += 0.16f)
                    {
                        float high = spring + Mathf.Sqrt(Mathf.Max(0f, radius * radius - x * x)) - 0.03f;
                        RingShapes.Pole(Iron, _r.Bend(1f, gate.u, x, 0f, -0.32f), _r.Bend(1f, gate.u, x, high, -0.32f), 0.022f, 0.022f, 0.75f + Next() * 0.4f, 5);
                    }
                    foreach (float y in new[] { 0.3f, 0.95f, 1.6f })
                    {
                        float reach = Mathf.Sqrt(Mathf.Max(0f, radius * radius - Mathf.Max(0f, y - spring) * Mathf.Max(0f, y - spring))) - 0.02f;
                        _r.Box(Iron, 1f, gate.u, -reach, reach, y - 0.03f, y + 0.03f, -0.31f, -0.28f, 0.8f, 3);
                    }
                }
                else
                {
                    // the lesser gates: doors of boards set back in the reveal, iron straps across them
                    _r.Box(Wood, 1f, gate.u, -radius, radius, 0f, gate.height - radius * 0.3f, -0.43f, -0.36f, 0.9f, 2);
                    foreach (float y in new[] { 0.3f, spring * 0.5f + 0.15f, spring - 0.05f }) _r.Box(Iron, 1f, gate.u, -radius + 0.06f, radius - 0.06f, y - 0.035f, y + 0.035f, -0.36f, -0.345f, 0.55f, 2);
                }
            }
            // the cornice along the whole podium, the balustrade's inscribed face and its coping, the deck behind
            float top = _p.Podium;
            _r.Sweep(Podium, new[] { new RingPoint(1f, top - 0.25f, -0.04f), new RingPoint(1f, top - 0.18f, -0.04f), new RingPoint(1f, top - 0.07f, -0.15f), new RingPoint(1f, top, -0.15f), new RingPoint(1f, top, -0.02f) }, 0f, Mathf.PI * 2f, 320, null, q => 0.95f, moulded: true);
            _r.Sweep(Inscribed, new[] { new RingPoint(1f, top, -0.02f), new RingPoint(1f, top + _p.Balustrade, -0.02f) }, 0f, Mathf.PI * 2f, 320, new Vector2(1f, 0f), q => 0.93f);
            _r.Sweep(Podium, new[] { new RingPoint(1f, top + _p.Balustrade, -0.05f), new RingPoint(1f, top + _p.Balustrade + 0.1f, -0.03f), new RingPoint(1f, top + _p.Balustrade + 0.1f, 0.22f), new RingPoint(1f, _p.DeckY, 0.22f) }, 0f, Mathf.PI * 2f, 320, null, q => 0.98f, moulded: true);
            _r.Sweep(Podium, new[] { new RingPoint(1f, _p.DeckY, 0.22f), new RingPoint(_p.FirstTread, _p.DeckY) }, 0f, Mathf.PI * 2f, 320, new Vector2(0f, 1f), q => 0.9f);
        }

        // arena.js: stepped treads, each band's first two rows paler (the senators'), every other a little darker, the corner where tread meets riser grimed
        private void BuildSeats(int from, int rows, System.Func<int, float> treadIn, System.Func<int, float> treadY, bool lower)
        {
            for (int row = from; row < rows; row++)
            {
                float s0 = treadIn(row), s1 = s0 + _p.Step, y = treadY(row);
                float tone = lower && row < 2 ? 0.98f : 0.86f - (row % 2) * 0.03f;
                if (row > 0) _r.Sweep(Travertine, new[] { new RingPoint(s0, y - _p.Rise), new RingPoint(s0, y) }, 0f, Mathf.PI * 2f, 240, new Vector2(1f, 0f), q => tone * 0.86f);
                _r.Sweep(Travertine, new[] { new RingPoint(s0, y), new RingPoint(s1, y) }, 0f, Mathf.PI * 2f, 240, new Vector2(0f, 1f), q => tone);
            }
            // the walk behind the band's last row, up to the arcade's foot
            float last = treadIn(rows), wall = lower ? _p.LowWallS : _p.TopWallS, high = treadY(rows - 1);
            _r.Sweep(Travertine, new[] { new RingPoint(last, high), new RingPoint(wall, high) }, 0f, Mathf.PI * 2f, 240, new Vector2(0f, 1f), q => 0.8f);
            if (!lower)
            {
                // the upper band's front: the first arcade's cornice carries a low parapet
                float s = _p.UpperS0, y0 = _p.UpperY0;
                _r.Sweep(Travertine, new[] { new RingPoint(s, y0, -0.38f), new RingPoint(s, y0 + 0.8f, -0.38f), new RingPoint(s, y0 + 0.8f, -0.16f) }, 0f, Mathf.PI * 2f, 240, null, q => 0.9f, moulded: true);
            }
        }

        // arena.js: a bay is a pier each side and the arch between, an engaged half column on each pier, the entablature above; behind the lower arcade a gallery in shade, behind the top one the sky
        private void BuildArcade(float s, float y0, float storey, float arch, float impost, float entablature, float sill, bool gallery)
        {
            EllipsePath path = _r.Path(s);
            float bay = path.Length / _p.Bays;
            const float depth = 0.55f;
            for (int i = 0; i < _p.Bays; i++)
            {
                float u = (i + 0.5f) * bay, pier = i * bay;
                float shade = 0.9f + Next() * 0.14f - (Next() < 0.2f ? 0.12f : 0f);
                _r.ArchBay(Travertine, s, u, bay, y0, entablature, arch, impost, depth, sill, shade);
                // the impost's moulding across the pier, the keystone, the half column with its base and capital
                _r.Box(Travertine, s, pier, -(bay * 0.5f - arch) - 0.12f, bay * 0.5f - arch + 0.12f, y0 + impost - 0.1f, y0 + impost, 0f, 0.06f, shade, 2);
                _r.Box(Travertine, s, u, -0.085f, 0.085f, y0 + impost + arch - 0.06f, y0 + impost + arch + 0.18f, 0f, 0.09f, shade);
                _r.Box(Travertine, s, pier, -0.27f, 0.27f, y0 + sill, y0 + sill + 0.08f, 0f, 0.3f, shade);
                _r.HalfColumn(Travertine, s, pier, y0 + sill + 0.08f, y0 + entablature - 0.2f, 0.21f, 0.19f, shade);
                _r.HalfColumn(Travertine, s, pier, y0 + entablature - 0.2f, y0 + entablature - 0.08f, 0.19f, 0.26f, shade);
                _r.Box(Travertine, s, pier, -0.28f, 0.28f, y0 + entablature - 0.08f, y0 + entablature, 0f, 0.3f, shade);
                if (sill > 0f) _r.Box(Travertine, s, pier, -0.29f, 0.29f, y0, y0 + sill, 0f, 0.32f, shade);
            }
            // the entablature all the way round: architrave, frieze, the cornice standing out
            float e = y0 + entablature, top = y0 + storey;
            _r.Sweep(Travertine, new[] { new RingPoint(s, e, 0f), new RingPoint(s, e, -0.26f), new RingPoint(s, e + 0.17f, -0.26f), new RingPoint(s, e + 0.17f, -0.22f), new RingPoint(s, e + 0.34f, -0.22f), new RingPoint(s, e + 0.45f, -0.39f), new RingPoint(s, top, -0.39f), new RingPoint(s, top, 0f) }, 0f, Mathf.PI * 2f, 320, null, q => 0.94f, moulded: true);
            if (gallery)
            {
                // the gallery behind the arches: its floor, its back wall and its vault, in shade
                _r.Sweep(Gallery, new[] { new RingPoint(s, y0, depth), new RingPoint(s, y0, _p.Gallery) }, 0f, Mathf.PI * 2f, 160, new Vector2(0f, 1f), q => 0.5f);
                _r.Sweep(Gallery, new[] { new RingPoint(s, y0, _p.Gallery), new RingPoint(s, e, _p.Gallery) }, 0f, Mathf.PI * 2f, 160, new Vector2(1f, 0f), q => 0.42f);
                _r.Sweep(Gallery, new[] { new RingPoint(s, e, depth), new RingPoint(s, e, _p.Gallery) }, 0f, Mathf.PI * 2f, 160, new Vector2(0f, -1f), q => 0.3f);
            }
            else
            {
                // the top arcade stands against the sky: a narrow floor behind it and nothing more
                _r.Sweep(Travertine, new[] { new RingPoint(s, y0, depth), new RingPoint(s, y0, 1.4f) }, 0f, Mathf.PI * 2f, 160, new Vector2(0f, 1f), q => 0.7f);
            }
        }

        // arena.js: the attic, a solid wall with Corinthian pilasters and corbels for the awning's masts, a mast on each corbel up through the cornice
        private void BuildAttic()
        {
            float s = _p.TopWallS, y0 = _p.AtticY, y1 = _p.RimY;
            EllipsePath path = _r.Path(s);
            float bay = path.Length / _p.Bays;
            _r.Sweep(Travertine, new[] { new RingPoint(s, y0, 0f), new RingPoint(s, y1, 0f) }, 0f, Mathf.PI * 2f, 320, new Vector2(1f, 0f), q => 0.88f + 0.06f * Mathf.PerlinNoise(q.x * 0.21f, q.z * 0.21f));
            _r.Sweep(Travertine, new[] { new RingPoint(s, y1, 0f), new RingPoint(s, y1, -0.12f), new RingPoint(s, y1 + 0.12f, -0.3f), new RingPoint(s, y1 + 0.42f, -0.3f), new RingPoint(s, y1 + 0.42f, 0.45f) }, 0f, Mathf.PI * 2f, 320, null, q => 0.9f, moulded: true);
            for (int i = 0; i < _p.Bays; i++)
            {
                float pier = i * bay;
                _r.Box(Travertine, s, pier, -0.17f, 0.17f, y0, y1 - 0.24f, 0f, 0.11f, 0.92f);
                _r.Box(Travertine, s, pier, -0.23f, 0.23f, y1 - 0.24f, y1 - 0.02f, 0f, 0.15f, 0.95f);
                for (int k = 0; k < 2; k++)
                {
                    float at = pier + bay * (k + 0.5f) / 2f;
                    _r.Box(Travertine, s, at, -0.075f, 0.075f, y1 - 1.1f, y1 - 0.88f, 0f, 0.2f, 0.9f);
                    RingShapes.Pole(Wood, _r.Bend(s, at, 0f, y1 - 0.9f, 0.12f), _r.Bend(s, at, 0f, _p.MastY, 0.12f), 0.075f, 0.06f, 0.8f + Next() * 0.25f, 7);
                }
            }
        }

        // arena.js: the awning drawn out over the seats all round on ropes from the masts, in widths with the sky between them, the middle left open to the sun
        private void BuildAwning()
        {
            float turn = Mathf.PI * 2f / _p.Sails;
            float outer = _p.OuterS, ring = _p.Oculus, high = _p.MastY - 0.4f, low = _p.RimY - 0.6f;
            const int across = 6, along = 10;
            Vector3 SailAt(float t, float f) => _p.At(Mathf.Lerp(outer, ring, f), t, SailHeight(_p, f));
            for (int i = 0; i < _p.Sails; i++)
            {
                float t0 = i * turn, t1 = t0 + turn * (1f - _p.SailGap);
                StoneBuilder cloth = i % 2 == 0 ? Linen : LinenDyed;
                Color32 shade = StoneBuilder.Grey(0.9f + Next() * 0.1f);
                for (int a = 0; a < across; a++)
                    for (int b = 0; b < along; b++)
                    {
                        float ta = Mathf.Lerp(t0, t1, a / (float)across), tb = Mathf.Lerp(t0, t1, (a + 1) / (float)across), fa = b / (float)along, fb = (b + 1) / (float)along;
                        // (each width bellies a little between its two ropes)
                        float Belly(float x) => -0.18f * Mathf.Sin(Mathf.PI * x);
                        Vector3 p00 = SailAt(ta, fa) + Vector3.up * Belly(a / (float)across), p01 = SailAt(ta, fb) + Vector3.up * Belly(a / (float)across);
                        Vector3 p10 = SailAt(tb, fa) + Vector3.up * Belly((a + 1) / (float)across), p11 = SailAt(tb, fb) + Vector3.up * Belly((a + 1) / (float)across);
                        float width = Vector3.Distance(SailAt(t0, 0.5f), SailAt(t1, 0.5f)), length = Vector3.Distance(SailAt(t0, 0f), SailAt(t0, 1f));
                        cloth.Quad(p00, p01, p11, p10, Vector3.down, new Vector2(width * a / across, length * fa), new Vector2(width * a / across, length * fb), new Vector2(width * (a + 1) / across, length * fb), new Vector2(width * (a + 1) / across, length * fa), shade);
                    }
                // each width hangs between two ropes, mast to the ring over the sand
                foreach (float t in new[] { t0, t1 })
                    RingShapes.Pole(Wood, _p.At(outer, t, _p.MastY), _p.At(ring, t, low - 0.1f), 0.022f, 0.022f, 0.55f, 4);
            }
            // the ring the widths are drawn out to
            const int links = 120;
            for (int k = 0; k < links; k++)
                RingShapes.Pole(Wood, _p.At(ring, Mathf.PI * 2f * k / links, low - 0.1f), _p.At(ring, Mathf.PI * 2f * (k + 1) / links, low - 0.1f), 0.03f, 0.03f, 0.5f, 4);
        }

        /// <summary>The awning's height at share f of the way from the wall (0) to its inner ring (1): mast to ring, sagging between (arena.js sailProfile).</summary>
        public static float SailHeight(ColosseumPlan p, float f)
        {
            float high = p.MastY - 0.4f, low = p.RimY - 0.6f;
            return Mathf.Lerp(high, low, f) - p.SailSag * Mathf.Sin(Mathf.PI * f);
        }
    }
}
