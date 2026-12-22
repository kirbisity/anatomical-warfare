using Exception = System.Exception;
using Math = System.Math;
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
        /// <summary>The most triangles of a near spectator made from the game's body (0: none made).</summary>
        public int BodyTriangles { get; private set; }
        /// <summary>How many sit in the game's body (the nearest band).</summary>
        public int BodyPeople { get; private set; }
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

        /// <summary>A plain figure (m, feet at the origin, facing +z): pose 0 seated, 1 standing, 2 standing with the right arm up. About 110 triangles; <paramref name="plain"/>: its far self, a third of that.</summary>
        public static Mesh Figure(int pose, bool plain, int kind = 0, bool draped = false)
        {
            var b = new StoneBuilder { Tile = 1f };
            Color32 tunic = new Color32(255, 255, 255, 255), skin = Skins[kind % Kinds], hair = Hairs[kind % Kinds];
            int sides = plain ? 5 : 7;
            void Limb(Vector3 from, Vector3 to, float r0, float r1, Color32 c)
            {
                int first = b.Colours.Count;
                RingShapes.Pole(b, from, to, r0, r1, 1f, sides);
                for (int i = first; i < b.Colours.Count; i++) b.Colours[i] = new Color32(c.r, c.g, c.b, 255);
            }
            bool seated = pose == 0;
            float hip = seated ? 0.45f : 0.9f, shoulder = hip + 0.52f;
            // the tunic: hips to shoulders; the legs (seated: thighs forward, shins down), the head, the arms
            Limb(new Vector3(0, hip - 0.12f, 0), new Vector3(0, shoulder, 0), 0.19f, 0.2f, tunic);
            Limb(new Vector3(0, shoulder, 0), new Vector3(0, shoulder + 0.07f, 0), 0.2f, 0.07f, tunic);
            Limb(new Vector3(0, shoulder + 0.05f, 0), new Vector3(0, shoulder + 0.14f, 0), 0.055f, 0.055f, skin);
            Limb(new Vector3(0, shoulder + 0.12f, 0), new Vector3(0, shoulder + 0.25f, 0), 0.1f, 0.105f, skin);
            Limb(new Vector3(0, shoulder + 0.25f, 0), new Vector3(0, shoulder + 0.33f, 0), 0.105f, 0.05f, hair);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.1f;
                if (seated)
                {
                    Limb(new Vector3(x, hip, 0), new Vector3(x, hip, 0.42f), 0.085f, 0.07f, tunic);
                    Limb(new Vector3(x, hip, 0.42f), new Vector3(x, 0.02f, 0.44f), 0.06f, 0.045f, skin);
                }
                else Limb(new Vector3(x, hip, 0), new Vector3(x, 0.02f, 0.02f), 0.085f, 0.05f, skin);
                var top = new Vector3(side * 0.23f, shoulder - 0.03f, 0);
                bool up = pose == 2 && side == 1;
                Vector3 elbow = up ? top + new Vector3(0.1f, 0.26f, 0.06f) : top + new Vector3(side * 0.04f, -0.28f, seated ? 0.1f : 0.02f);
                Vector3 hand = up ? elbow + new Vector3(0.02f, 0.27f, 0.04f) : elbow + new Vector3(-side * 0.03f, seated ? -0.12f : -0.25f, seated ? 0.22f : 0.06f);
                Limb(top, elbow, 0.055f, 0.045f, plain ? skin : tunic);
                if (!plain || up) Limb(elbow, hand, 0.042f, 0.035f, skin);
            }
            if (draped)
            {
                // (lane 4: the toga or palla: a fold of cloth across the chest from the left shoulder to the right hip, its end hung over the left forearm)
                Limb(new Vector3(0.16f, hip - 0.04f, 0.03f), new Vector3(-0.16f, shoulder + 0.03f, 0.01f), 0.2f, 0.13f, tunic);
                if (!plain) Limb(new Vector3(-0.25f, shoulder - 0.02f, 0.02f), new Vector3(-0.27f, hip - (seated ? 0.05f : 0.3f), seated ? 0.16f : 0.06f), 0.08f, 0.1f, tunic);
            }
            return b.Build((plain ? "Spectator far " : "Spectator ") + pose + (draped ? " draped" : ""));
        }

        /// <summary>
        /// The crowd: <paramref name="like"/> (a body record of the fight's, or null) makes the near spectators the game's own body, lofted, posed seated or standing
        /// and dressed by a palette (<see cref="SeatedSpectator"/>, lane 4); without it, and past <see cref="ColosseumLook.CrowdNear"/>, the plain figures.
        /// </summary>
        public ColosseumCrowd(ColosseumLook look, Shader shader, BodyRecord like = null)
        {
            if (shader == null) return;
            var bodies = new Dictionary<int, Mesh>();
            Mesh Body(int pose, int kind, bool draped)
            {
                int key = (pose * Kinds + kind) * 2 + (draped ? 1 : 0);
                if (bodies.TryGetValue(key, out Mesh known)) return known;
                Mesh made = null;
                try
                {
                    // the four kinds: a man, a woman, a heavier man, a slighter woman
                    bool female = kind % 2 == 1;
                    double scale = (female ? 0.93 : 1.0) * (kind == 2 ? 1.03 : kind == 3 ? 0.97 : 1.0), girth = kind == 2 ? 1.25 : kind == 3 ? 0.9 : 1.05;
                    BodyRecord body = SeatedSpectator.BodyLike(like, female, scale * 1.7 / Math.Max(1.0, like.HeightM), girth);
                    int posed = pose == 0 ? SeatedSpectator.Seated : pose == 2 ? SeatedSpectator.Cheering : SeatedSpectator.Standing;
                    made = SeatedSpectator.Build(body, posed, draped, "Spectator body " + pose + "." + kind + (draped ? " draped" : ""));
                    _owned.Add(made);
                    BodyTriangles = Math.Max(BodyTriangles, made.triangles.Length / 3);
                }
                catch (Exception e) { Debug.LogWarning("[colosseum] spectator body: " + e.Message); }
                bodies[key] = made;
                return made;
            }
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
                    // (the toga's white and the undyed wool drape; the dyed tunics go bare-armed)
                    bool draped = tunic == 4 || (tunic == 0 && kind % 2 == 0);
                    Mesh near = Figure(pose, false, kind, draped), far = Figure(pose, true, kind, draped);
                    _owned.Add(near); _owned.Add(far);
                    Mesh body = like != null ? Body(pose, kind, draped) : null;
                    Material bodyMaterial = null;
                    if (body != null)
                    {
                        bodyMaterial = new Material(shader) { hideFlags = HideFlags.DontSave, enableInstancing = true };
                        _owned.Add(bodyMaterial);
                        Texture2D palette = SeatedSpectator.Palette(tunics[tunic], (Color)Skins[kind % Kinds], (Color)Hairs[kind % Kinds], new Color(0.25f, 0.18f, 0.12f));
                        _owned.Add(palette);
                        bodyMaterial.SetTexture("_BaseMap", palette);
                        bodyMaterial.SetColor("_Tint", Color.white); bodyMaterial.SetColor("_Tint2", new Color(0.86f, 0.84f, 0.8f));
                        bodyMaterial.SetFloat("_Rough", 1f); bodyMaterial.SetFloat("_Cull", 0f);
                        bodyMaterial.SetVector("_Wind", new Vector4(pose == 0 ? 0.004f : 0.01f, pose == 2 ? 0.07f : pose == 1 ? 0.03f : 0.02f, 2.0f, 0f));
                    }
                    int of = kind;
                    var material = new Material(shader) { hideFlags = HideFlags.DontSave, enableInstancing = true };
                    _owned.Add(material);
                    material.SetColor("_Tint", tunics[tunic]); material.SetColor("_Tint2", tunics[tunic] * 0.78f);
                    material.SetFloat("_Rough", 1f);
                    // (the plain figure's skin and hair darken its tunic's colour by their red (Shaders/Forest's vertex shade): heads read dark, limbs browned, not a mannequin of one cloth)
                    material.SetFloat("_VertexShade", look.CrowdSkin);
                    // (lane 4: the crowd stirs: the Forest shader's flutter on the raised arms and heads (more the higher and farther out), a little sway; the Colosseum's
                    // _HacsWind carries the fight's clock, so a frame of the clip is the same every time)
                    material.SetVector("_Wind", new Vector4(pose == 0 ? 0.004f : 0.01f, pose == 2 ? 0.07f : pose == 1 ? 0.03f : 0.02f, 2.0f, 0f));
                    // (near and far by how far each sits from the sand's middle: the cameras stay on the sand)
                    // (lane 4: three bands by how far each sits from the sand's middle: the game's body nearest (inside BodyNear, the phone's nearer),
                    // the plain figure to CrowdNear, its far self past it)
                    float bodyNear = body != null ? (Places.PlaceLookApplier.Tier == Places.PlaceTier.Phone ? look.BodyNearPhone : look.BodyNear) : 0f;
                    for (int level = 0; level < 3; level++)
                    {
                        List<Matrix4x4> seats = lists[pose * Tunics + tunic];
                        var list = new List<Matrix4x4>();
                        for (int s = 0; s < seats.Count; s++)
                        {
                            if ((s * 7 + s / 5) % Kinds != of) continue;
                            float d = new Vector2(seats[s].m03, seats[s].m23).magnitude;
                            int band = d < bodyNear ? 0 : d < look.CrowdNear ? 1 : 2;
                            if (band == level) list.Add(seats[s]);
                        }
                        if (list.Count == 0) continue;
                        var block = new MaterialPropertyBlock();
                        block.SetInt("_HacsTuftBase", all.Count);
                        Mesh mesh = level == 0 ? body : level == 1 ? near : far;
                        _batches.Add(new Batch { Mesh = mesh, Material = level == 0 ? bodyMaterial : material, Count = list.Count, Block = block });
                        if (level == 0) BodyPeople += list.Count;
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
