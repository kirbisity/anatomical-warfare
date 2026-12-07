using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Colosseum
{
    /// <summary>
    /// The second flagship's place (slice C1): the amphitheatre stood round a duel on the Colosseum's sand. The stone, cloth and timber are <see cref="ColosseumStone"/>'s
    /// meshes in scanned surfaces (Poly Haven, CC0), the awning the sun's cookie (<see cref="ColosseumGobo"/>), the stands filled (<see cref="ColosseumCrowd"/>), the sand
    /// worn where the record's men fight (the forest's <see cref="ShowcaseForest.Wear"/>). The men and their kit are untouched (the sim's own).
    /// PHASE 2 wires it into ShowcaseDirector beside the wood (StandForest's twin for arena.Place == "colosseum"; Draw each frame; Retune; the gobo in ApplyLook).
    /// </summary>
    public sealed class ShowcaseColosseum
    {
        public const string Root = ShowcaseForest.Root;
        private readonly GameObject _root;
        private readonly List<Object> _owned = new List<Object>();
        private readonly ColosseumCrowd _crowd;
        private Material _sky, _sand;
        private GameObject _arenaHidden;
        private readonly GladiatorKit _kit;
        private readonly ColosseumDust _dust;
        public ColosseumDust Dust => _dust;
        /// <summary>The amphitheatre's own objects (one a surface: sand, travertine, podium, balustrade, galleries, timber, iron, awning), for the sound's geometry (slice V3).</summary>
        public GameObject Stones => _root;
        private readonly BattleViewer _viewer;
        public GladiatorKit Kit => _kit;
        public Material Sky => _sky;
        public ColosseumCrowd Crowd => _crowd;
        public ShowcaseForest.Wear Wear { get; }
        public long Triangles { get; private set; }

        public static bool Available => ShowcaseForest.Load != null && ShowcaseForest.Load(Root + "sand_01/sand_01_diff_2k.jpg", typeof(Texture)) != null;

        public ShowcaseColosseum(Transform parent, BattleViewer viewer, ColosseumLook look)
        {
            _root = new GameObject("Showcase colosseum") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            Shader shader = Shader.Find("Hacs/Showcase/Forest");
            var stone = new ColosseumStone(look);

            Material Surface(string id, Color tint, Color tint2, float rough, float normal)
            {
                var m = new Material(shader) { hideFlags = HideFlags.DontSave };
                _owned.Add(m);
                void Map(string property, string kind) { if (ShowcaseForest.Load != null && ShowcaseForest.Load(Root + id + "/" + id + "_" + kind + "_2k.jpg", typeof(Texture)) is Texture t) m.SetTexture(property, t); }
                Map("_BaseMap", "diff"); Map("_NormalMap", "nor_gl"); Map("_ArmMap", "arm");
                m.SetColor("_Tint", tint); m.SetColor("_Tint2", tint2); m.SetFloat("_Rough", rough); m.SetFloat("_NormalScale", normal);
                m.SetVector("_Wind", Vector4.zero); m.SetFloat("_Cull", 2f);
                return m;
            }
            void Stand(string name, StoneBuilder builder, Material material, ShadowCastingMode shadows)
            {
                if (builder.Triangles == 0) return;
                Mesh mesh = builder.Build(name);
                _owned.Add(mesh);
                Triangles += builder.Triangles;
                var o = new GameObject(name) { hideFlags = HideFlags.DontSave };
                o.transform.SetParent(_root.transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = o.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = shadows;
                renderer.lightProbeUsage = LightProbeUsage.Off;
            }

            _sand = Surface(look.SandMap, look.SandTint, look.SandTint, look.SandRough, look.SandNormal);
            Stand("Colosseum sand", stone.Sand, _sand, ShadowCastingMode.Off);
            Stand("Colosseum travertine", stone.Travertine, Surface(look.StoneMap, look.StoneTint, look.StoneTint2, look.StoneRough, look.StoneNormal), ShadowCastingMode.TwoSided);
            Stand("Colosseum podium", stone.Podium, Surface(look.PodiumMap, look.PodiumTint, look.PodiumTint, look.StoneRough, look.StoneNormal), ShadowCastingMode.TwoSided);
            // the balustrade: the page's inscriptions cut in marble slabs (the wall's uv runs right to left seen from the sand: the picture is turned to read)
            Material slab = Surface(look.PodiumMap, Color.white, Color.white, look.StoneRough * 0.8f, 1f);
            (Texture2D slabColour, Texture2D slabRelief) = KitPaint.Inscribed(look, 0f);
            _owned.Add(slabColour); _owned.Add(slabRelief);
            slab.SetTexture("_BaseMap", slabColour); slab.SetTexture("_NormalMap", slabRelief);
            slab.SetTextureScale("_BaseMap", new Vector2(-look.SlabRepeats / (Mathf.PI * (look.Plan.Rx + look.Plan.Rz)), 1f / look.Plan.Balustrade));
            Stand("Colosseum balustrade", stone.Inscribed, slab, ShadowCastingMode.Off);
            Stand("Colosseum galleries", stone.Gallery, Surface(look.GalleryMap, look.GalleryTint, look.GalleryTint, 1f, 1f), ShadowCastingMode.Off);
            Stand("Colosseum timber", stone.Wood, Surface(look.WoodMap, look.WoodTint, look.WoodTint, 1f, 1f), ShadowCastingMode.Off);
            Material iron = Surface(look.WoodMap, look.IronTint, look.IronTint, 0.6f, 0.3f);
            Stand("Colosseum iron", stone.Iron, iron, ShadowCastingMode.Off);
            // the awning: both faces drawn, the sun let through the cloth (the surfaces under it are shaded by the cookie, not by its mesh: no shadow cast twice)
            foreach (var (name, builder, tint) in new[] { ("Colosseum awning", stone.Linen, look.LinenTint), ("Colosseum awning dyed", stone.LinenDyed, look.LinenTint2) })
            {
                Material linen = Surface(look.LinenMap, tint, tint, 1f, 0.6f);
                linen.SetFloat("_Cull", 0f); linen.SetFloat("_Foliage", 0.15f); linen.SetColor("_Translucency", look.LinenThrough);
                Stand(name, builder, linen, ShadowCastingMode.Off);
            }

            // the sand's wear from the record: the forest's own, with the sand's numbers
            var arena = viewer != null ? viewer.Source?.Arena : null;
            float halfX = arena != null ? (float)arena.HalfX : 13f, halfZ = arena != null ? (float)arena.HalfZ : 8f;
            var worn = new ForestLook { Tread = look.Tread, Scuff = look.Scuff, TreadWide = look.TreadWide, ScuffWide = look.ScuffWide, Path = look.Path, Patches = look.Patches, BareSpots = look.BareSpots, MudMargin = 3f };
            Wear = new ShowcaseForest.Wear(viewer != null ? viewer.Source : null, worn, _ => 0f, halfX, halfZ);
            _owned.Add(Wear.Map);

            _viewer = viewer;
            _kit = new GladiatorKit(viewer != null ? viewer.Source : null, look.Kit);
            _dust = new ColosseumDust(viewer != null ? viewer.Source : null, look.Dust);
            _crowd = new ColosseumCrowd(look, shader);
            Triangles += _crowd.Triangles;

            if (look.HdriSky && ShowcaseForest.Load != null && ShowcaseForest.Load(Root + look.SkyMap + "/" + look.SkyMap + "_4k.hdr", typeof(Texture)) is Texture hdri)
            {
                _sky = new Material(Shader.Find("Skybox/Panoramic")) { hideFlags = HideFlags.DontSave };
                _owned.Add(_sky);
                _sky.SetTexture("_MainTex", hdri);
                Retune(look);
            }
        }

        /// <summary>The values that need no building again: the sky's.</summary>
        public void Retune(ColosseumLook look)
        {
            if (_sky == null) return;
            _sky.SetFloat("_Rotation", Mathf.Repeat(look.SkyTurn, 360f));
            _sky.SetFloat("_Exposure", look.SkyExposure);
            _sky.SetColor("_Tint", look.SkyTint);
        }

        /// <summary>Queue the crowd for this frame; the clock is the fight's (a frame of the clip is the same every time).</summary>
        public void Draw(float seconds, ColosseumLook look)
        {
            Shader.SetGlobalVector("_HacsWind", new Vector4(0.94f, seconds, 0.34f, 0f));
            // (the viewer's own floor and features for a place it does not know: not drawn while the amphitheatre stands)
            if (_arenaHidden == null)
            {
                _arenaHidden = GameObject.Find("Arena");
                if (_arenaHidden != null) foreach (Renderer r in _arenaHidden.GetComponentsInChildren<Renderer>()) r.enabled = false;
            }
            _crowd?.Draw();
            _kit?.Draw(_viewer);
            Relief(look);
            // (the arena's sun on the men's skin: the shared surface's tan, nothing where no place sets it)
            Shader.SetGlobalVector("_HacsTan", look.Kit.On ? (Vector4)look.Kit.Tan : Vector4.zero);
            if (_viewer != null && _viewer.Figures != null && _viewer.Figures.HandsFeet != null) _viewer.Figures.HandsFeet.SkinTint = look.Kit.On ? Color.Lerp(Color.white, look.Kit.Tan, look.Kit.Tan.a) : Color.white;
        }

        // (slice V3d) the bare skin's muscle relief: each man's mesh sharpened once, when it is first seen (a new bout makes new meshes), and the shade's values each frame
        private static readonly Dictionary<Mesh, (Vector3[] normals, float gain, int passes, float neck)> Sharpened = new Dictionary<Mesh, (Vector3[] normals, float gain, int passes, float neck)>();
        /// <summary>Skin vertices sharpened so far (the proof's count).</summary>
        public int ReliefVertices { get; private set; }
        private void Relief(ColosseumLook look)
        {
            bool on = look.Kit.On && look.Kit.Relief > 0f;
            Shader.SetGlobalVector("_HacsSkinFeel", look.Kit.On ? (Vector4)look.Kit.SkinFeel : Vector4.zero);
            Shader.SetGlobalVector("_HacsRelief", on ? new Vector4(look.Kit.ReliefShade.r, look.Kit.ReliefShade.g, look.Kit.ReliefShade.b, 0f) : Vector4.zero);
            BodyRenderer bodies = _viewer != null ? _viewer.Bodies : null;
            if (!on || bodies == null || _viewer.Source == null) return;
            for (int i = 0; i < _viewer.Source.FighterCount; i++)
            {
                ArmourSkin skin = bodies.ArmourOf(i);
                if (skin == null || skin.Split == null || skin.Split.Mesh == null) continue;
                Mesh mesh = skin.Split.Mesh;
                // (the mesh's own normals are kept: a look retuned sharpens them again from the model's, never a sharpened mesh a second time)
                if (Sharpened.TryGetValue(mesh, out var done))
                {
                    if (done.gain == look.Kit.Relief && done.passes == look.Kit.ReliefPasses && done.neck == look.Kit.ReliefNeck) continue;
                    mesh.normals = done.normals;
                }
                else
                {
                    // (a bout over, its meshes destroyed: their kept normals let go)
                    if (Sharpened.Count >= 16) { var dead = new List<Mesh>(); foreach (Mesh m in Sharpened.Keys) if (m == null) dead.Add(m); foreach (Mesh m in dead) Sharpened.Remove(m); }
                    done.normals = mesh.normals;
                }
                Sharpened[mesh] = (done.normals, look.Kit.Relief, look.Kit.ReliefPasses, look.Kit.ReliefNeck);
                foreach (SplitPart part in skin.Split.Parts)
                    if (part.Role == SplitRole.Body) ReliefVertices += SkinRelief.Sharpen(skin.Split.Mesh, part.Submesh, look.Kit.Relief, look.Kit.ReliefPasses, look.Kit.ReliefNeck);
            }
        }

        /// <summary>Queue the dust, once the frame's camera is where it will be drawn from.</summary>
        public void DrawAir(float seconds, Camera camera, Light sun, ColosseumLook look) => _dust?.Draw(seconds, camera, sun, look);

        public void Destroy()
        {
            _crowd?.Destroy();
            _kit?.Destroy();
            _dust?.Destroy();
            Shader.SetGlobalVector("_HacsTan", Vector4.zero);
            Shader.SetGlobalVector("_HacsRelief", Vector4.zero);
            Shader.SetGlobalVector("_HacsSkinFeel", Vector4.zero);
            if (_viewer != null && _viewer.Figures != null && _viewer.Figures.HandsFeet != null) _viewer.Figures.HandsFeet.SkinTint = Color.white;
            if (_arenaHidden != null) foreach (Renderer r in _arenaHidden.GetComponentsInChildren<Renderer>()) r.enabled = true;
            _arenaHidden = null;
            foreach (Object o in _owned) if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            _owned.Clear();
            if (_root != null) { if (Application.isPlaying) Object.Destroy(_root); else Object.DestroyImmediate(_root); }
        }
    }
}
