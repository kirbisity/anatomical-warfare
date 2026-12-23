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
            // (final rounds) old stone: the builder's own shades drawn (the dirt up a wall's foot, the dark under a cornice, a bay paler or darker than the next, the
            // senators' rows: baked in the vertices since C1 and never read, the shader's _VertexShade being 0), and the kit's weathering over it (the Forest shader's
            // _Age: grime in patches, rain runs from the cornices, the broad discolouring that reads from across the bowl, the dust's tide line at the sand)
            Material Old(Material m, float age, float broad)
            {
                m.SetFloat("_VertexShade", 1f);
                m.SetFloat("_Age", age);
                m.SetColor("_AgeTint", look.StoneGrime);
                m.SetColor("_MossTint", look.StoneFoot);
                m.SetVector("_AgeDamp", new Vector4(look.FootFrom, look.FootGain, broad, 0f));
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

            // (final rounds) the sand: an arena's sand of its own (Hacs/Places/ArenaSand: raked, trodden, churned where the men fight); without the shader, the scan as before
            Shader sandShader = Shader.Find("Hacs/Places/ArenaSand");
            if (sandShader != null)
            {
                _sand = new Material(sandShader) { hideFlags = HideFlags.DontSave };
                _owned.Add(_sand);
                void Scan(string property, string id, string kind) { if (ShowcaseForest.Load != null && ShowcaseForest.Load(Root + id + "/" + id + "_" + kind + "_2k.jpg", typeof(Texture)) is Texture t) _sand.SetTexture(property, t); }
                Scan("_BaseMap", look.SandMap, "diff"); Scan("_NormalMap", look.SandMap, "nor_gl"); Scan("_CoarseMap", look.ChurnedMap, "diff"); Scan("_CoarseNormal", look.ChurnedMap, "nor_gl");
                TuneSand(look);
            }
            else _sand = Surface(look.SandMap, look.SandTint, look.SandTint, look.SandRough, look.SandNormal);
            Stand("Colosseum sand", stone.Sand, _sand, ShadowCastingMode.Off);
            Stand("Colosseum travertine", stone.Travertine, Old(Surface(look.StoneMap, look.StoneTint, look.StoneTint2, look.StoneRough, look.StoneNormal), look.StoneAge, look.StoneBroad), ShadowCastingMode.TwoSided);
            Stand("Colosseum podium", stone.Podium, Old(Surface(look.PodiumMap, look.PodiumTint, look.PodiumTint, look.StoneRough, look.StoneNormal), look.StoneAge, look.StoneBroad), ShadowCastingMode.TwoSided);
            // the balustrade: the page's inscriptions cut in marble slabs (the wall's uv runs right to left seen from the sand: the picture is turned to read)
            Material slab = Surface(look.PodiumMap, Color.white, Color.white, look.StoneRough * 0.8f, 1f);
            (Texture2D slabColour, Texture2D slabRelief) = KitPaint.Inscribed(look, 0f);
            _owned.Add(slabColour); _owned.Add(slabRelief);
            slab.SetTexture("_BaseMap", slabColour); slab.SetTexture("_NormalMap", slabRelief);
            slab.SetTextureScale("_BaseMap", new Vector2(-look.SlabRepeats / (Mathf.PI * (look.Plan.Rx + look.Plan.Rz)), 1f / look.Plan.Balustrade));
            Stand("Colosseum balustrade", stone.Inscribed, slab, ShadowCastingMode.Off);
            Stand("Colosseum galleries", stone.Gallery, Old(Surface(look.GalleryMap, look.GalleryTint, look.GalleryTint, 1f, 1f), look.StoneAge, 0f), ShadowCastingMode.Off);
            Stand("Colosseum timber", stone.Wood, Old(Surface(look.WoodMap, look.WoodTint, look.WoodTint, 1f, 1f), 0f, 0f), ShadowCastingMode.Off);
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
            if (sandShader != null) { _sand.SetTexture("_WearMap", Wear.Map); _wearHalf = Wear.Half; TuneSand(look); }

            _viewer = viewer;
            _kit = new GladiatorKit(viewer != null ? viewer.Source : null, look.Kit);
            _dust = new ColosseumDust(viewer != null ? viewer.Source : null, look.Dust);
            // (lane 4: the near spectators lofted from the fight's first man's body: the game's own skin, posed on the bench)
            BodyRecord like = null;
            try { if (viewer != null && viewer.Source != null && viewer.Source.FighterCount > 0) like = viewer.Source.Fighter(0).Body; } catch (System.Exception) { like = null; }
            _crowd = new ColosseumCrowd(look, shader, like);
            Debug.Log("[colosseum] crowd: " + _crowd.People + " people, " + _crowd.Triangles + " triangles, " + _crowd.BodyPeople + " in the game's body (" + _crowd.BodyTriangles + " triangles each)");
            Triangles += _crowd.Triangles;

            if (look.HdriSky && ShowcaseForest.Load != null && ShowcaseForest.Load(Root + look.SkyMap + "/" + look.SkyMap + "_4k.hdr", typeof(Texture)) is Texture hdri)
            {
                _sky = new Material(ShowcaseForest.SkyShader()) { hideFlags = HideFlags.DontSave };
                _owned.Add(_sky);
                _sky.SetTexture("_MainTex", hdri);
                Retune(look);
            }
        }

        private float _wearHalf;
        /// <summary>The sand's numbers on its material (ArenaSand).</summary>
        private void TuneSand(ColosseumLook look)
        {
            if (_sand == null || !_sand.HasProperty("_Rake")) return;
            _sand.SetColor("_Tint", look.SandTint); _sand.SetColor("_Churned", look.ChurnedTint);
            _sand.SetColor("_MeanFine", look.SandMean); _sand.SetColor("_MeanCoarse", look.ChurnedMean);
            _sand.SetVector("_Tiles", new Vector4(look.SandTile, look.SandTile * 2.53f, look.ChurnedTile, 0f));
            _sand.SetVector("_WearArea", new Vector4(_wearHalf > 0f ? 0.5f / _wearHalf : 0f, 0f, look.SandUsed, 0f));
            _sand.SetVector("_Rake", new Vector4(look.RakeSpacing, look.RakeDepth, look.RakeWander, look.RakeShade));
            _sand.SetVector("_Relief", new Vector4(look.SandNormal, look.ChurnedNormal, look.SandPits, look.SandSwell));
            _sand.SetVector("_Vary", new Vector4(look.SandVary, look.SandWarm, look.SandRough, 0f));
        }

        /// <summary>The values that need no building again: the sky's.</summary>
        public void Retune(ColosseumLook look)
        {
            TuneSand(look);
            if (_sky == null) return;
            _sky.SetFloat("_Rotation", Mathf.Repeat(look.SkyTurn, 360f));
            _sky.SetFloat("_Exposure", look.SkyExposure);
            _sky.SetColor("_Tint", look.SkyTint);
        }

        /// <summary>
        /// The viewer's own floor and features for a place it does not know (its green slab and field box) are not drawn while the amphitheatre stands. The viewer destroys and
        /// rebuilds the Arena's children at every open (a rematch is a second open of the same place, under a stand kept as it was), so this is asked at each open and each frame:
        /// it hides whatever renderers stand now that are not hidden yet.
        /// </summary>
        public void HideViewerArena()
        {
            // (his own viewer's: another scene open beside it may have one of that name too)
            if (_arenaHidden == null && _viewer != null && _viewer.transform.Find("Arena") is Transform own) _arenaHidden = own.gameObject;
            if (_arenaHidden == null) _arenaHidden = GameObject.Find("Arena");
            if (_arenaHidden == null) return;
            int count = _arenaHidden.transform.childCount;
            if (count == _arenaChildren && _arenaFirst == (count > 0 ? _arenaHidden.transform.GetChild(0) : null)) return;
            foreach (Renderer r in _arenaHidden.GetComponentsInChildren<Renderer>()) r.enabled = false;
            _arenaChildren = count;
            _arenaFirst = count > 0 ? _arenaHidden.transform.GetChild(0) : null;
        }
        private int _arenaChildren = -1;
        private Transform _arenaFirst;

        /// <summary>Queue the crowd for this frame; the clock is the fight's (a frame of the clip is the same every time).</summary>
        public void Draw(float seconds, ColosseumLook look)
        {
            Shader.SetGlobalVector("_HacsWind", new Vector4(0.94f, seconds, 0.34f, 1f));  // (w: the strength; only the crowd here asks the wind (lane 4): the stone, cloth and sand keep _Wind 0)
            HideViewerArena();
            _crowd?.Draw();
            _kit?.Draw(_viewer);
            // (the arena's sun on the men's skin: the shared surface's tan, nothing where no place sets it)
            // (D61, lane 5 round 2: the tan is a multiple of the skin's sRGB colour; the shader multiplies the linear albedo, so it gets the multiple's linear power, as the hands and feet
            // do through LookColor; before the linear-colour merge the bodies took it raw and matched the hands)
            Shader.SetGlobalVector("_HacsTan", look.Kit.On ? Hacs.Viewer.LookColor.Multiple((Vector4)look.Kit.Tan) : Vector4.zero);
            if (_viewer != null && _viewer.Figures != null && _viewer.Figures.HandsFeet != null) _viewer.Figures.HandsFeet.SkinTint = look.Kit.On ? Color.Lerp(Color.white, look.Kit.Tan, look.Kit.Tan.a) : Color.white;
        }

        /// <summary>Queue the dust, once the frame's camera is where it will be drawn from.</summary>
        public void DrawAir(float seconds, Camera camera, Light sun, ColosseumLook look) => _dust?.Draw(seconds, camera, sun, look);

        public void Destroy()
        {
            _crowd?.Destroy();
            _kit?.Destroy();
            _dust?.Destroy();
            Shader.SetGlobalVector("_HacsTan", Vector4.zero);
            if (_viewer != null && _viewer.Figures != null && _viewer.Figures.HandsFeet != null) _viewer.Figures.HandsFeet.SkinTint = Color.white;
            if (_arenaHidden != null) foreach (Renderer r in _arenaHidden.GetComponentsInChildren<Renderer>()) r.enabled = true;
            _arenaHidden = null;
            foreach (Object o in _owned) if (o != null) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
            _owned.Clear();
            if (_root != null) { if (Application.isPlaying) Object.Destroy(_root); else Object.DestroyImmediate(_root); }
        }
    }
}
