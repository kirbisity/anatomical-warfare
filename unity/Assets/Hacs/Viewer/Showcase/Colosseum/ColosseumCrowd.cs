using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The spectators (slice C1; decorative only, D30: the page's stands are empty, the user's references are packed). Thousands of plain figures drawn instanced from one
    /// buffer of their places on the graphics card (as the wood's grass is: Shaders/Forest's procedural instancing), a batch for each pose and tunic colour: seated,
    /// standing, standing with an arm up. Seats are every <see cref="ColosseumLook.Seat"/> m along each row; people stand in the lower arcade's mouths too.
    /// PHASE 2: Shaders/Crowd (skin and hair by vertex colour, the raised arm swung in the vertex shader on the fight's clock, a wave round the bowl); until then the
    /// Forest shader draws them in their tunic's colour whole.
    /// </summary>
    public sealed class ColosseumCrowd
    {
        public const int Poses = 3, Tunics = 5, Kinds = 4;
        // (Rome's crowd: sun-browned skins and dark heads, a grey one among them)
        private static readonly Color32[] Skins = { new Color32(176, 122, 86, 0), new Color32(142, 96, 66, 0), new Color32(196, 146, 108, 0), new Color32(118, 78, 54, 0) };
        private static readonly Color32[] Hairs = { new Color32(26, 20, 16, 0), new Color32(58, 40, 26, 0), new Color32(18, 15, 13, 0), new Color32(122, 118, 110, 0) };
        private sealed class Batch { public Mesh Mesh; public Material Material; public int Count; public MaterialPropertyBlock Block; }
        private readonly List<Batch> _batches = new List<Batch>();
        private readonly List<Object> _owned = new List<Object>();
        private GraphicsBuffer _places;
        private Bounds _bounds;
        public int People { get; private set; }
        public long Triangles { get; private set; }

        /// <summary>Where everyone is: a list of places for each pose and tunic (pose * Tunics + tunic), each a matrix (facing the sand's middle).</summary>
        public static List<Matrix4x4>[] Seat(ColosseumLook look)
        {
            ColosseumPlan p = look.Plan;
            var random = new System.Random(look.Seed + 17);
            float Next() => (float)random.NextDouble();
            var lists = new List<Matrix4x4>[Poses * Tunics];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<Matrix4x4>();
            void Person(float s, float t, float y, float outward, bool mayStand, bool senator)
            {
                Vector3 at = p.At(s, t, y) + p.Out(s, t) * outward;
                at += p.Along(s, t) * ((Next() - 0.5f) * 0.12f);
                float yaw = Mathf.Atan2(-at.x, -at.z) * Mathf.Rad2Deg + (Next() - 0.5f) * 30f;
                float size = look.CrowdTall / 1.66f * (1f + (Next() - 0.5f) * 2f * look.CrowdVary);
                int pose = mayStand && Next() < look.Standing ? (Next() < look.Cheering ? 2 : 1) : 0;
                float pick = Next();
                int tunic = senator && Next() < look.TogaShare ? 4 : pick < look.OchreShare ? 1 : pick < look.OchreShare + look.MadderShare ? 2 : pick < look.OchreShare + look.MadderShare + look.WoadShare ? 3 : 0;
                lists[pose * Tunics + tunic].Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), new Vector3(size, size, size)));
            }
            void Row(float s0, float y, bool senator)
            {
                // (a seat's middle is a little back from the tread's front edge)
                float s = s0 + p.Step * 0.55f;
                var path = new EllipsePath(s * p.Rx, s * p.Rz, 1024);
                int seats = Mathf.FloorToInt(path.Length / look.Seat);
                for (int k = 0; k < seats; k++)
                {
                    if (Next() > look.Crowd) continue;
                    Person(s, path.AngleAt((k + 0.5f) * path.Length / seats), y, 0f, true, senator);
                }
            }
            for (int row = 0; row < p.LowerRows; row++) Row(p.TreadIn(row), p.LowerY(row), row < 2);
            for (int row = 0; row < p.UpperRows; row++) Row(p.UpperIn(row), p.UpperY(row), false);
            // those standing in the lower arcade's mouths, two or three to an arch
            var wall = new EllipsePath(p.LowWallS * p.Rx, p.LowWallS * p.Rz, 1024);
            float bay = wall.Length / p.Bays;
            for (int i = 0; i < p.Bays; i++)
                for (int k = 0; k < 3; k++)
                {
                    if (Next() > look.Crowd * 0.8f) continue;
                    float u = (i + 0.5f) * bay + (k - 1) * p.LowArch * 0.6f;
                    Person(p.LowWallS, wall.AngleAt(u), p.LowWallY, 0.3f + Next() * 0.5f, false, false);
                }
            return lists;
        }

        /// <summary>
        /// A spectator (m, feet at the origin, facing +z): pose 0 seated, 1 standing, 2 standing and cheering. (Slice V3: the figures were straight poles and read as
        /// pegs in the close shots. Now each part is a rounded tube with smooth normals: a trunk wider at the shoulders than it is deep, leaning as a seated or a shouting
        /// person does, a tunic to the knee, a head with its hair, arms bent at the elbow, and by <paramref name="kind"/> another bearing: hands on the knees, the chin
        /// in a hand, both arms up, arms folded.) <paramref name="plain"/>: its far self, fewer sides.
        /// </summary>
        public static Mesh Figure(int pose, bool plain, int kind = 0, Color? dyed = null)
        {
            var b = new StoneBuilder { Tile = 1f };
            Color32 tunic = new Color32(255, 255, 255, 255), skin = Undye(Skins[kind % Kinds], dyed), hair = Undye(Hairs[kind % Kinds], dyed);
            // (the tunic's shaded folds: a darker band under the belt and at the hem)
            Color32 fold = new Color32(205, 205, 205, 255);
            int sides = plain ? 5 : 10;
            // a tube through `path`, each ring `wide` (across, deep) and its colour; smooth normals
            void Tube(Vector3[] path, Vector2[] wide, Color32[] colour, Vector3 across)
            {
                int first = b.Positions.Count, rings = path.Length;
                for (int r = 0; r < rings; r++)
                {
                    Vector3 axis = (path[Mathf.Min(r + 1, rings - 1)] - path[Mathf.Max(r - 1, 0)]).normalized;
                    Vector3 side = Vector3.Cross(axis, Vector3.Cross(across, axis));
                    side = side.sqrMagnitude < 1e-4f ? Vector3.Cross(axis, Vector3.up).normalized : side.normalized;
                    Vector3 other = Vector3.Cross(axis, side);
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = Mathf.PI * 2f * k / sides, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                        b.Positions.Add(path[r] + side * (c * wide[r].x) + other * (sn * wide[r].y));
                        b.Normals.Add((side * (c / Mathf.Max(0.01f, wide[r].x)) + other * (sn / Mathf.Max(0.01f, wide[r].y))).normalized);
                        b.Uvs.Add(new Vector2((float)k / sides, (float)r / rings));
                        b.Colours.Add(colour[r]);
                    }
                }
                for (int r = 0; r + 1 < rings; r++)
                    for (int k = 0; k < sides; k++)
                    {
                        int p0 = first + r * (sides + 1) + k, p1 = p0 + 1, q0 = p0 + sides + 1, q1 = q0 + 1;
                        Vector3 n = Vector3.Cross(b.Positions[q0] - b.Positions[p0], b.Positions[p1] - b.Positions[p0]);
                        // (Unity's front face is clockwise, as StoneBuilder.Triangle puts its corners: cross(b - a, c - a) faces out)
                        bool swap = Vector3.Dot(n, b.Normals[p0] + b.Normals[q1]) < 0f;
                        if (swap) { b.Indices.Add(p0); b.Indices.Add(p1); b.Indices.Add(q0); b.Indices.Add(p1); b.Indices.Add(q1); b.Indices.Add(q0); }
                        else { b.Indices.Add(p0); b.Indices.Add(q0); b.Indices.Add(p1); b.Indices.Add(p1); b.Indices.Add(q0); b.Indices.Add(q1); }
                    }
            }
            void Limb(Vector3 from, Vector3 mid, Vector3 to, float r0, float r1, float r2, Color32 c0, Color32 c1)
            {
                Tube(new[] { from - (mid - from).normalized * (r0 * 0.5f), from, Vector3.Lerp(from, mid, 0.55f), mid, Vector3.Lerp(mid, to, 0.5f), to, to + (to - mid).normalized * (r2 * 1.3f) },
                    new[] { V(r0 * 0.6f), V(r0), V((r0 + r1) * 0.52f), V(r1), V((r1 + r2) * 0.5f), V(r2), V(r2 * 0.75f) },
                    new[] { c0, c0, c0, c1, c1, c1, c1 }, Vector3.forward);
            }
            bool seated = pose == 0, cheer = pose == 2;
            // how he holds himself: a seated man leans to the sand, a cheering one back; each kind a little its own way
            float lean = seated ? 0.10f + 0.05f * (kind % 3) : cheer ? -0.04f : 0.03f * (kind % 2);
            float turn = (kind - 1.5f) * 0.03f;
            float hip = seated ? 0.47f : 0.92f;
            Vector3 pelvis = new Vector3(0f, hip, 0f), chest = pelvis + new Vector3(turn, 0.34f, lean), neck = chest + new Vector3(turn * 0.5f, 0.2f, lean * 0.6f);
            // the trunk in its tunic: hips, the belt's waist, the chest, the shoulders, the neck's base
            Tube(new[] { pelvis + Vector3.down * 0.1f, pelvis, Vector3.Lerp(pelvis, chest, 0.45f), chest, Vector3.Lerp(chest, neck, 0.7f), neck, neck + Vector3.up * 0.03f },
                new[] { new Vector2(0.15f, 0.11f), new Vector2(0.18f, 0.13f), new Vector2(0.165f, 0.12f), new Vector2(0.2f, 0.13f), new Vector2(0.215f, 0.115f), new Vector2(0.11f, 0.085f), new Vector2(0.05f, 0.05f) },
                new[] { fold, tunic, fold, tunic, tunic, tunic, tunic }, Vector3.right);
            // the neck and the head (chin, cheeks, brow, crown), the hair over the top and the back of it
            Vector3 head = neck + new Vector3(0f, 0.17f, lean * 0.3f + 0.015f);
            Tube(new[] { neck, neck + Vector3.up * 0.06f }, new[] { V(0.05f), V(0.048f) }, new[] { skin, skin }, Vector3.right);
            Tube(new[] { head + Vector3.down * 0.115f, head + Vector3.down * 0.085f, head + Vector3.down * 0.03f, head + Vector3.up * 0.03f, head + Vector3.up * 0.065f, head + Vector3.up * 0.105f, head + Vector3.up * 0.125f },
                new[] { new Vector2(0.03f, 0.035f), new Vector2(0.062f, 0.075f), new Vector2(0.08f, 0.096f), new Vector2(0.084f, 0.1f), new Vector2(0.08f, 0.098f), new Vector2(0.052f, 0.066f), new Vector2(0.012f, 0.016f) },
                new[] { skin, skin, skin, skin, hair, hair, hair }, Vector3.right);
            if (!plain)
                Tube(new[] { head + new Vector3(0f, -0.05f, -0.05f), head + new Vector3(0f, 0.02f, -0.045f), head + new Vector3(0f, 0.08f, -0.03f) }, new[] { new Vector2(0.07f, 0.06f), new Vector2(0.086f, 0.07f), new Vector2(0.06f, 0.05f) }, new[] { hair, hair, hair }, Vector3.right);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.095f;
                if (seated)
                {
                    // thighs forward under the tunic, the knees a little apart, shins down to the tread below
                    Vector3 knee = new Vector3(x * 1.5f, hip + 0.02f, 0.43f);
                    Limb(new Vector3(x, hip - 0.02f, 0.02f), Vector3.Lerp(new Vector3(x, hip, 0f), knee, 0.6f), knee, 0.1f, 0.09f, 0.07f, tunic, fold);
                    Limb(knee, new Vector3(x * 1.5f, 0.24f, 0.45f), new Vector3(x * 1.4f, 0.04f, 0.43f + 0.03f * side * (kind % 2)), 0.062f, 0.052f, 0.04f, skin, skin);
                }
                else
                {
                    // the tunic's skirt to the knee, the leg below it; the weight on one leg
                    Vector3 knee = new Vector3(x * (1f + 0.3f * side * (kind % 2)), 0.5f, 0.02f * side);
                    Limb(new Vector3(x, hip - 0.04f, 0f), Vector3.Lerp(new Vector3(x, hip, 0f), knee, 0.6f), knee, 0.105f, 0.1f, 0.095f, tunic, fold);
                    Limb(knee, new Vector3(knee.x, 0.27f, knee.z - 0.01f), new Vector3(knee.x, 0.03f, knee.z + 0.03f), 0.058f, 0.052f, 0.04f, skin, skin);
                }
                // the arms: a short sleeve, then skin; what each does goes by his pose and kind
                Vector3 top = chest + new Vector3(side * 0.21f, 0.17f, lean * 0.5f);
                Vector3 elbow, hand;
                bool up = cheer && (side == 1 || kind % 2 == 0);
                if (up)
                {
                    // an arm thrown up (both, for every other one), the fist over the head
                    elbow = top + new Vector3(side * (0.1f + 0.04f * kind), 0.2f + 0.03f * (kind % 3), 0.1f);
                    hand = elbow + new Vector3(-side * 0.04f * (kind % 3), 0.26f, 0.06f + 0.05f * (kind % 2));
                }
                else if (seated && kind % 4 == 1 && side == 1)
                {
                    // the chin in a hand, its elbow on the knee
                    elbow = new Vector3(x * 1.6f, hip + 0.12f, 0.3f);
                    hand = head + new Vector3(side * 0.03f, -0.13f, 0.07f);
                }
                else if (seated)
                {
                    // hands on the knees, or in the lap
                    elbow = top + new Vector3(side * 0.06f, -0.25f, 0.06f + 0.04f * (kind % 2));
                    hand = kind % 4 == 2 ? new Vector3(side * 0.04f, hip + 0.1f, 0.2f) : new Vector3(x * 1.5f, hip + 0.1f, 0.36f);
                }
                else if (kind % 4 == 3)
                {
                    // arms folded
                    elbow = top + new Vector3(side * 0.05f, -0.26f, 0.08f);
                    hand = chest + new Vector3(-side * 0.08f, -0.1f, 0.16f);
                }
                else
                {
                    // hanging, or a hand at the mouth to shout
                    elbow = top + new Vector3(side * 0.05f, -0.27f, 0.0f);
                    hand = cheer ? head + new Vector3(side * 0.09f, -0.07f, 0.12f) : elbow + new Vector3(-side * 0.02f, -0.24f, 0.07f);
                }
                Limb(top, elbow, hand, 0.058f, 0.045f, 0.036f, tunic, skin);
            }
            return b.Build(plain ? "Spectator far " + pose : "Spectator " + pose);
        }

        private static Vector2 V(float r) => new Vector2(r, r);

        // (the shader multiplies the vertex's colour by the batch's tunic dye: the skin and the hair are divided by it first, as far as a colour goes, so a face
        // over a madder tunic is a face and not madder)
        private static Color32 Undye(Color32 c, Color? dyed)
        {
            if (dyed == null) return c;
            Color d = dyed.Value;
            float r = c.r / 255f / Mathf.Max(0.05f, d.r), g = c.g / 255f / Mathf.Max(0.05f, d.g), b = c.b / 255f / Mathf.Max(0.05f, d.b);
            float most = Mathf.Max(1f, Mathf.Max(r, Mathf.Max(g, b)));
            return new Color(r / most, g / most, b / most, 1f);
        }

        public ColosseumCrowd(ColosseumLook look, Shader shader)
        {
            if (shader == null) return;
            List<Matrix4x4>[] lists = Seat(look);
            var all = new List<Matrix4x4>();
            Color[] tunics = { look.Undyed, look.Ochre, look.Madder, look.Woad, look.Toga };
            ColosseumPlan p = look.Plan;
            _bounds = new Bounds(new Vector3(0f, p.RimY * 0.5f, 0f), new Vector3(p.OuterS * p.Rx * 2f + 4f, p.RimY + 4f, p.OuterS * p.Rz * 2f + 4f));
            for (int pose = 0; pose < Poses; pose++)
            {
                for (int tunic = 0; tunic < Tunics; tunic++)
                for (int kind = 0; kind < Kinds; kind++)
                {
                    Mesh near = Figure(pose, false, kind, tunics[tunic]), far = Figure(pose, true, kind, tunics[tunic]);
                    _owned.Add(near); _owned.Add(far);
                    int of = kind;
                    var material = new Material(shader) { hideFlags = HideFlags.DontSave, enableInstancing = true };
                    _owned.Add(material);
                    material.SetColor("_Tint", tunics[tunic]); material.SetColor("_Tint2", tunics[tunic] * 0.78f);
                    material.SetFloat("_Rough", 1f); material.SetVector("_Wind", Vector4.zero);
                    material.SetFloat("_Paint", 1f);
                    // (near and far by how far each sits from the sand's middle: the cameras stay on the sand)
                    for (int level = 0; level < 2; level++)
                    {
                        List<Matrix4x4> seats = lists[pose * Tunics + tunic];
                        var list = new List<Matrix4x4>();
                        for (int s = 0; s < seats.Count; s++) if ((s * 7 + s / 5) % Kinds == of && (new Vector2(seats[s].m03, seats[s].m23).magnitude < look.CrowdNear) == (level == 0)) list.Add(seats[s]);
                        if (list.Count == 0) continue;
                        var block = new MaterialPropertyBlock();
                        block.SetInt("_HacsTuftBase", all.Count);
                        Mesh mesh = level == 0 ? near : far;
                        _batches.Add(new Batch { Mesh = mesh, Material = material, Count = list.Count, Block = block });
                        all.AddRange(list);
                        Triangles += (long)list.Count * (mesh.triangles.Length / 3);
                    }
                }
            }
            People = all.Count;
            if (all.Count == 0) return;
            _places = new GraphicsBuffer(GraphicsBuffer.Target.Structured, all.Count, 64);
            _places.SetData(all);
            foreach (Batch b in _batches) b.Block.SetBuffer("_HacsTufts", _places);
        }

        /// <summary>Queue the crowd for this frame. They cast no shadow of their own (the stands' shade and the awning's cover them).</summary>
        public void Draw()
        {
            foreach (Batch b in _batches)
                Graphics.DrawMeshInstancedProcedural(b.Mesh, 0, b.Material, _bounds, b.Count, b.Block, ShadowCastingMode.Off, true, 0, null, LightProbeUsage.Off);
        }

        public void Destroy()
        {
            _batches.Clear();
            _places?.Release(); _places = null;
            foreach (Object o in _owned) if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            _owned.Clear();
        }
    }
}
