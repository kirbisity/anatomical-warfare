using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// The bones a man has past the rig's 17, and the modelled kits that ride them. A man's block of the bone buffer is his 17, then the eight his lofted skirts hang on
    /// (<see cref="LoftSkirts"/>, its switch on), then, for a wearer of a kit (<see cref="KitShelf"/>, its switch on), the kit's own block: his four colours and
    /// what of it he has lost (<see cref="KitHeader"/>), the 17 fitted from the kit's body to him, and the kit's bones (<see cref="KitBones"/>). With
    /// both switches off a man's block is his 17 as ever. Nothing is allocated a frame.
    /// </summary>
    public sealed partial class BodyRenderer
    {
        /// <summary>The bones the armour's shader has a swing for: the rig's and the skirts' (whose swing is their own: none here).</summary>
        private const int SwayBones = Rig.BoneCount + SkirtBones.Count;
        /// <summary>The head of a kit's block, in bones of three rows: the four colours, then the parts hidden (bits) and his badge.</summary>
        private const int KitHeader = 2;
        /// <summary>The wind's push at full strength, a share of the piece's weight: cloth's, and a plated panel's.</summary>
        private const double ClothPush = 0.5, PlatePush = 0.2;

        /// <summary>The lofted skirts on bones of their own (<see cref="LoftSkirts.On"/>), unless <c>-hacsNoSkirtBones</c>.</summary>
        private static readonly bool SkirtsAsked = LoftSkirts.On &= Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoSkirtBones") < 0;

        /// <summary>A man's kit: the fit of it to him, his colours, and the level he is drawn at.</summary>
        private sealed class Worn
        {
            public KitSet Set;
            public KitWearer Wearer;
            public Vector4[] Tints;
            /// <summary>His own block's first bone, and the one he is drawn from now (a near slot's, for a crowd man near).</summary>
            public int Own, At;
            public int Level = KitLevels.Crowd;
            public double PosedAt = double.NaN;
            /// <summary>His kit's place among the fight's, and the parts of it he goes without at each level (bits).</summary>
            public int SetAt;
            public int[] Less;
            /// <summary>How dark his lacquer is, where his kit's is red (KitZone.RedTint).</summary>
            public float DarkRed;
            /// <summary>How much of the field is on his legs (<see cref="KitRecipes.Mud"/>).</summary>
            public float Mud, MudInField;
            /// <summary>His harness's borders and rivets, 0xRRGGBB (KitZone.EdgeTint).</summary>
            public float Edge;
            /// <summary>His side's badge (<see cref="SignsKit.Sewn"/>).</summary>
            public Vector4 Badge;
            public KitSwing Near, Crowd;
            public bool HelmetOff, HandsOff, Hold;
            /// <summary>The level he is fading out of (-1 none), whose pieces stand in a fade's block meanwhile, and how much of his new level is drawn.</summary>
            public int Leaving = -1, Fade = -1;
            public float Share = 1;
            /// <summary>His kit was fading as this frame began: he is posed this frame whatever his beat, so the share drawn is the share counted.</summary>
            public bool Due;
        }

        /// <summary>How many men's kits may be fading at once between the near level and the crowd's; one more changes at once.</summary>
        private const int KitFades = 4;
        private readonly int[] _fadeAt = new int[KitFades], _fadeMan = new int[KitFades];

        private readonly KitLevels _kitLevels = new KitLevels();
        private readonly List<KitSet> _kitSets = new List<KitSet>();
        private readonly int[] _slotAt = new int[KitLevels.NearMost];
        private readonly KitStop[] _mounts = new KitStop[3];
        private int[] _kitMen = Array.Empty<int>();
        // (each wearer's call this frame, and how many are in each: a kit, a level, and near with a shadow, further with one, or with none)
        private int[] _kitCall = Array.Empty<int>(), _kitIn = Array.Empty<int>();
        private Affine[] _boneMaps = Array.Empty<Affine>();
        private MaterialPropertyBlock _kitBlock;

        /// <summary>Men in a kit drawn in the last <see cref="Draw"/>, the calls they took, and the crowd's whose pieces were worked out afresh.</summary>
        public int KitMen { get; private set; }
        public int KitCalls { get; private set; }
        public int KitSolves { get; private set; }
        /// <summary>(a measure, <see cref="KitTimed"/>) The time (ms) the last <see cref="Draw"/> spent on the kits: their men's pieces, and their calls.</summary>
        public double KitPoseMs { get; private set; }
        public double KitDrawMs { get; private set; }
        public static bool KitTimed;
        private long _kitTicks;

        /// <summary>Whether the man's kit has a helmet, or footwear, of its own: the game's is not drawn on him.</summary>
        public bool KitHead(int i) => i < _men.Length && _men[i]?.Kit != null && _men[i].Kit.Set.Takes("head");
        public bool KitFeet(int i) => i < _men.Length && _men[i]?.Kit != null && _men[i].Kit.Set.Takes("feet");
        /// <summary>Whether his kit has sleeves of its own, over the hand's wrist.</summary>
        public bool KitSleeves(int i) => i < _men.Length && _men[i]?.Kit != null && _men[i].Kit.Set.Takes("top") && !(KitRecipes.All.TryGetValue(_men[i].Kit.Set.Name, out KitRecipe recipe) && recipe.Bare);
        /// <summary>At the hands' build: what the game's own jointed hands wear in the place of his kit's (<see cref="KitShelf.HandsOf"/>), which are then not drawn; null: his kit has none.</summary>
        public string KitHands(int i)
        {
            Worn kit = i < _men.Length ? _men[i]?.Kit : null;
            string worn = kit == null ? null : KitShelf.HandsOf(kit.Set.Name);
            if (kit != null) kit.HandsOff = worn != null;
            return worn;
        }
        /// <summary>A crowd man's: what his close hands wear in the place of his kit's (null: his kit has none), and whether they are drawn now, so that his kit's are not.</summary>
        public string KitHandsOf(int i) => i < _men.Length && _men[i]?.Kit != null ? KitShelf.HandsOf(_men[i].Kit.Set.Name) : null;
        /// <summary>His harness's borders, 0xRRGGBB, where its steel is in his own finish (<see cref="KitRecipe.Finished"/>); -1: he has no such harness.</summary>
        public int KitEdge(int i) => i < _men.Length && _men[i]?.Kit != null && KitRecipes.All.TryGetValue(_men[i].Kit.Set.Name, out KitRecipe recipe) && recipe.Finished ? (int)_men[i].Kit.Edge : -1;
        public void KitHandsOff(int i, bool off) { if (i < _men.Length && _men[i]?.Kit != null) _men[i].Kit.HandsOff = off; }
        /// <summary>Whether his kit's own hands are drawn (a crowd man's: gauntlets, or fists in its sleeves).</summary>
        public bool KitFists(int i) => i < _men.Length && _men[i]?.Kit != null && !_men[i].Kit.HandsOff && !HandCut(i) && _men[i].Kit.Set.Levels[_men[i].Kit.Level].HandBits != 0;
        /// <summary>The level (<see cref="KitLevels"/>) the man's kit is drawn at, -1 without one.</summary>
        public int KitLevelOf(int i) => i < _men.Length && _men[i]?.Kit != null ? _men[i].Kit.Level : -1;
        /// <summary>Whether a part (<paramref name="part"/>) is among what his kit's recipe has him wear.</summary>
        public bool KitWears(int i, string part) =>
            i < _men.Length && _men[i]?.Kit != null && KitRecipes.All.TryGetValue(_men[i].Kit.Set.Name, out KitRecipe recipe) && Array.IndexOf(recipe.Parts, part) >= 0;
        /// <summary>His kit's helmet is knocked off (or on).</summary>
        public void KitHelmetOff(int i, bool off) { if (i < _men.Length && _men[i]?.Kit != null) _men[i].Kit.HelmetOff = off; }

        /// <summary>At <see cref="Build"/>, once the men and the crowd's groups are known: the kits fitted to their wearers, and every man's block of the bone buffer; returns the bones of them all.</summary>
        private int PlanBones(IFrameSource source)
        {
            _ = SkirtsAsked;
            if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoRoll") >= 0) Rig.RollOn = false;
            _kitSets.Clear();
            _kitLevels.Clear();
            var wearers = new List<int>();
            var tints = new Dictionary<string, Vector4[]>();
            int at = 0, most = SwayBones, near = 0;
            bool crowd = false;
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man != null) { man.Block = at; man.CutBody = source.Fighter(i).Body; }
                at += LoftSkirts.On ? SwayBones : Rig.BoneCount;
                KitSet set = man == null ? null : KitOf(source, i, man);
                if (set == null) continue;
                wearers.Add(i);
                if (!_kitSets.Contains(set)) _kitSets.Add(set);
                man.Kit = Wear(source, i, man, set, tints);
                man.Kit.SetAt = _kitSets.IndexOf(set);
                man.Kit.Own = man.Kit.At = at;
                int full = set.Levels[KitLevels.Near].Bones.Count, few = Math.Max(set.Levels[KitLevels.Crowd].Bones.Count, set.Levels[KitLevels.Far].Bones.Count);
                at += KitHeader + (man.Crowd ? few : Math.Max(few, full));
                near = Math.Max(near, full);
                most = Math.Max(most, Math.Max(full, few));
                crowd |= man.Crowd;
            }
            for (int slot = 0; slot < _slotAt.Length; slot++)
            {
                _slotAt[slot] = at;
                if (crowd) at += KitHeader + near;
            }
            for (int fade = 0; fade < KitFades; fade++)
            {
                _fadeMan[fade] = -1;
                _fadeAt[fade] = at;
                if (wearers.Count > 0) at += KitHeader + most;
            }
            _kitMen = wearers.ToArray();
            _kitCall = new int[_kitMen.Length];
            _kitIn = new int[_kitSets.Count * 9];
            _boneMaps = new Affine[most];
            return at;
        }

        private KitSet KitOf(IFrameSource source, int i, Man man)
        {
            if (!KitShelf.On || man.Machine != MachineKind.None) return null;
            if (man.Crowd) return man.DressGroup >= 0 ? _groups[man.DressGroup].Dress?.Kit : null;
            return man.Armour != null ? KitShelf.Of(source.Fighter(i).Dress) : null;
        }

        /// <summary>Whether the fight's ground is a field of mud (Agincourt's), not a puddle in it.</summary>
        private bool Muddy(IFrameSource source)
        {
            // (a live fight's ground comes after its men are dressed: asked every frame, read once)
            Hacs.Sim.Engine.PlaceFxView ground = source.PlaceFx;
            if (ReferenceEquals(ground, _ground)) return _muddy;
            _ground = ground;
            _muddy = false;
            for (int s = 0; s < ground.Soft.Count; s++)
            {
                Hacs.Sim.Engine.SoftGroundView soft = ground.Soft[s];
                if (soft.Surface == "mud" && (soft.MaxX - soft.MinX) * (soft.MaxZ - soft.MinZ) > 200) _muddy = true;
            }
            return _muddy;
        }
        private Hacs.Sim.Engine.PlaceFxView _ground;
        private bool _muddy;

        private Worn Wear(IFrameSource source, int i, Man man, KitSet set, Dictionary<string, Vector4[]> tints)
        {
            FighterInfo info = source.Fighter(i);
            DressGroup group = man.Crowd ? _groups[man.DressGroup] : null;
            BoneFrame[] own = man.Full?.BindFrames;
            if (group != null)
            {
                own = new BoneFrame[Rig.BoneCount];
                BindFramesOf(info.Body, group.Rig, group.Body.Base, own);
            }
            string colours = info.Corner + "|" + info.Dress.Kind + "|" + info.Dress.Design + "|" + ColourKey(info.Dress);
            if (!tints.TryGetValue(colours, out Vector4[] his)) tints[colours] = his = TintsOf(info, group?.Dress ?? ArmourPipeline.DressOf(info.Dress), KitShelf.RolesOf(set.Name, info.Dress), KitShelf.LiftOf(set.Name));
            if (KitShelf.WearOf(set.Name, info.Dress, 0) != 1f)
            {
                his = (Vector4[])his.Clone();        // (his own: no two of a rank in the same faded cloth)
                for (int t = 0; t < his.Length; t++) if (t != 2) 
                    {
                        float worn = KitShelf.WearOf(set.Name, info.Dress, t);
                        (float r, float g, float b) = KitRecipes.Unbleached(KitRecipes.All[set.Name], his[t].x, his[t].y, his[t].z);
                        his[t] = new Vector4(his[t].x * worn * r, his[t].y * worn * g, his[t].z * worn * b, his[t].w);
                    }
            }
            string[] less = KitShelf.LessOf(info.Dress);
            string other = KitRecipes.Without(set.Name, i);
            if (other != null) less = less == null ? new[] { other } : new List<string>(less) { other }.ToArray();
            return new Worn
            {
                Badge = SignsKit.Sewn(info.Dress), DarkRed = KitRecipes.DarkRed(i), Mud = KitShelf.MudOf(set.Name, info.Dress, false), MudInField = KitShelf.MudOf(set.Name, info.Dress, true), Edge = EdgeOf(group?.Dress ?? ArmourPipeline.DressOf(info.Dress)),
                Less = new[] { set.Levels[0].BitsOf(less), set.Levels[1].BitsOf(less), set.Levels[2].BitsOf(less) },
                Set = set, Tints = his, Level = man.Crowd ? KitLevels.Crowd : KitLevels.Near,
                Wearer = KitWearer.Fit(set.Bind, own, KitBodies.GirthOf(info.Body, set.Girths), info.Body.Lengths[BodyRecord.HeadRadius] / set.HeadRadius, set.Most),
                Near = new KitSwing(set.Levels[KitLevels.Near].Bones.Hinges, true),
                Crowd = new KitSwing(set.Levels[KitLevels.Crowd].Bones.Hinges, false),
            };
        }

        /// <summary>The kit's four colours on a man, by the roles his lofted armour would have been painted in (<see cref="KitShelf.RolesOf"/>).</summary>
        private static Vector4[] TintsOf(FighterInfo info, ArmourDress dress, string[] roles, float lift)
        {
            RolePalette palette = dress?.Worn == null ? null
                : ArmourSkins.Plan(info.Dress, new ArmourDress { Look = dress.Worn, Faction = dress.Faction, Outfit = dress.Outfit }, HexOf(MachineLook.SkinOf(info)), HexOf(info.CornerColour))?.Palette;
            var tints = new Vector4[roles.Length];
            for (int t = 0; t < roles.Length; t++)
            {
                // ("cloth*0.45": a role's colour in that share of its light)
                int by = roles[t].IndexOf('*');
                float share = by < 0 ? 1f : float.Parse(roles[t].Substring(by + 1), System.Globalization.CultureInfo.InvariantCulture);
                R128Color c = palette?.Get(by < 0 ? roles[t] : roles[t].Substring(0, by));
                // ("#cfc6ae": a colour of the kit's own, whoever wears it)
                if (roles[t][0] == '#' && ColorUtility.TryParseHtmlString(roles[t], out Color own)) { tints[t] = LookColor.ToLinear((Vector4)own); continue; }
                tints[t] = roles[t] == "corner" ? LookColor.ToLinear((Vector4)(Color)info.CornerColour) : c == null ? Vector4.one : LookColor.ToLinear(new Vector4((float)c.R, (float)c.G, (float)c.B, 1f));
                if (by >= 0 && c != null) tints[t] = new Vector4(tints[t].x * share, tints[t].y * share, tints[t].z * share, tints[t].w);
            }
            tints[0] = new Vector4(Mathf.Min(1f, tints[0].x * lift), Mathf.Min(1f, tints[0].y * lift), Mathf.Min(1f, tints[0].z * lift), Gilt(dress) ? 1f : 0f);
            return tints;
        }

        /// <summary>
        /// What a harness's borders and rivets are: the gold of its decoration (brass borders, etched or embossed gilding: their gold, not yet their patterns), and without one the plate's own steel
        /// filed bright, which on a blackened harness is a pale line.
        /// </summary>
        private static float EdgeOf(ArmourDress dress)
        {
            DressValue armour = dress?.Worn == null ? null : dress.Worn.Get("armor");
            if (armour == null || !armour.IsObject) return 0xc9a23a;
            string gold = armour.Get("decor").Get("gold").AsString() ?? armour.Get("gold").AsString();
            if (armour.Get("decor").IsObject && gold != null && ColorUtility.TryParseHtmlString(gold, out Color c)) return Hex(c);
            return ColorUtility.TryParseHtmlString(armour.Get("color").AsString("#b7bcc4"), out Color steel) ? Hex(Color.Lerp(steel, new Color(0.77f, 0.79f, 0.82f), 0.8f)) : 0xc4c9d0;
        }

        private static float Hex(Color c) => Mathf.RoundToInt(c.r * 255f) * 65536 + Mathf.RoundToInt(c.g * 255f) * 256 + Mathf.RoundToInt(c.b * 255f);

        /// <summary>Whether his armour's fittings are gilt (its <c>gold</c>), or white metal where that is a grey.</summary>
        private static bool Gilt(ArmourDress dress)
        {
            string gold = dress == null ? null : dress.Look.Get("armor").Get("gold").AsString();
            if (gold == null || !ColorUtility.TryParseHtmlString(gold, out Color c)) return true;
            return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.12f;
        }

        /// <summary>Once a frame, before the men are posed: which of the crowd's wearers are near, and how many of the rest have their pieces worked out afresh.</summary>
        private void KitFrameBegin(FrameBuffer frame, Vector3 eye, double scale)
        {
            KitMen = KitCalls = KitSolves = 0;
            _kitTicks = 0;
            KitPoseMs = KitDrawMs = 0;
            if (_kitMen.Length == 0) return;
            _kitLevels.Begin();
            for (int k = 0; k < _kitMen.Length; k++)
            {
                int i = _kitMen[k];
                Man man = _men[i];
                if (man.Draw.Culled) EndFade(man.Kit);
                if (!man.Crowd) continue;
                Vector3 pelvis = frame.Particle(i, P.Pelvis);
                double px = i == _played || i == _lockedOn ? CloseMen.Always : CrowdLod.ScreenPx(scale, man.HeightM, (pelvis - eye).magnitude);
                if (InView(pelvis, (float)CrowdLod.CullRadius)) _kitLevels.Count(i, px, man.Kit.Level == KitLevels.Near);
            }
            _kitLevels.Settle();
        }

        /// <summary>A man whose kit fades is posed every frame of the fade (the old way, on his beat alone: <c>-hacsKnob Hacs.Viewer.BodyRenderer.FadePosed=false</c>).</summary>
        public static bool FadePosed = true;

        /// <summary>The level a wearer is drawn at now; a man who changes it is posed at once.</summary>
        private void KitLevel(Man man, int i, double px)
        {
            Worn kit = man.Kit;
            int slot = man.Crowd ? _kitLevels.SlotOf(i) : -1, level = !man.Crowd ? ClothHas(i) ? KitLevels.Near : KitLevels.LeadLevelOf(px, kit.Level) : slot >= 0 ? KitLevels.Near : KitLevels.LevelOf(px, kit.Level), at = slot >= 0 ? _slotAt[slot] : kit.Own;
            // (12-25, dots standing on men at a battle's end: a fade's share reaches the shader only in the man's bones, written when he is posed, and a crowd man is
            // posed on his beat alone, a fallen one seldom: he kept a half share after his fade was over. While his kit fades, and the frame it ends, he is posed)
            kit.Due = FadePosed && kit.Fade >= 0;
            if (_cut || man.Stale || kit.Fade >= 0 && level == KitLevels.Far) EndFade(kit);
            else if (level != kit.Level && level != KitLevels.Far && kit.Level != KitLevels.Far) BeginFade(kit, i);
            if (kit.Fade >= 0 && (kit.Share = Math.Max(0.01f, CloseMen.Faded(kit.Share, true, false, _fadeSeconds))) >= 1) EndFade(kit);
            if (level != kit.Level || at != kit.At)
            {
                (level == KitLevels.Near ? kit.Near : kit.Crowd).Reset();
                man.Stale = true;
            }
            kit.Level = level;
            kit.At = at;
            kit.Hold = man.Crowd && level == KitLevels.Crowd && _kitLevels.Holds(i, px, _viewFrame);
        }

        /// <summary>The level he leaves kept in a block of its own while the next fades in; back the way he came, the fade turned about.</summary>
        private void BeginFade(Worn kit, int i)
        {
            if (kit.Fade < 0)
            {
                kit.Fade = Array.IndexOf(_fadeMan, -1);
                if (kit.Fade < 0) return;
                _fadeMan[kit.Fade] = i;
                kit.Share = 0;
            }
            else kit.Share = 1 - kit.Share;
            kit.Leaving = kit.Level;
        }

        private void EndFade(Worn kit)
        {
            if (kit.Fade >= 0) _fadeMan[kit.Fade] = -1;
            kit.Fade = kit.Leaving = -1;
            kit.Share = 1;
        }

        /// <summary>The man's bones past the rig's, right after <see cref="Pose"/> (his rig's maps still in the shared arrays): his lofted skirts', and his kit's.</summary>
        private void PoseMore(Man man, FrameBuffer frame, IFrameSource source, int i)
        {
            SkirtBones skirt = man.Tiny ? null : man.Crowd ? man.Dressed ? _groups[man.DressGroup].Skirt : null : man.Armour?.Paint.Final.Skirt;
            Worn kit = man.Kit;
            if (skirt == null && kit == null) return;
            var air = new KitAir { GroundY = GroundUnder(man, frame, i) };
            double wind = ClothWind.Strength * ClothWind.Strength;
            if (skirt != null)
            {
                for (int bone = 0; bone < Rig.BoneCount; bone++) _boneMaps[bone] = Affine.Of(_matrices, bone * Skinning.Floats);
                man.SkirtSwing ??= new KitSwing(SkirtBones.Count, !man.Crowd);
                air.Wind = new D3(ClothWind.WayX * wind * ClothPush, 0, Hacs.Sim.SimSpace.Plan(ClothWind.WayZ) * wind * ClothPush);
                skirt.Pose(man.Frames, air, man.SkirtSwing, DrawnClock.Since(ref man.SkirtAt, DrawnAt(frame)), _boneMaps);
                for (int bone = Rig.BoneCount; bone < SwayBones; bone++) WriteRows(_boneMaps[bone], man.Block + bone);
            }
            if (kit == null) return;
            long began = KitTimed ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            double dt = DrawnClock.Since(ref kit.PosedAt, DrawnAt(frame));
            PoseKit(man, frame, source, i, air, dt, kit.Level, kit.At, kit.Share);
            if (kit.Fade >= 0) PoseKit(man, frame, source, i, air, dt, kit.Leaving, _fadeAt[kit.Fade], -kit.Share);
            if (KitTimed) _kitTicks += System.Diagnostics.Stopwatch.GetTimestamp() - began;
        }

        /// <summary>A man's kit at a level written into a block: its bones, his colours, what of it he has lost, and how much of him is drawn from there (<paramref name="share"/>; the rest of him, where less than none).</summary>
        private void PoseKit(Man man, FrameBuffer frame, IFrameSource source, int i, KitAir air, double dt, int level, int block, float share)
        {
            Worn kit = man.Kit;
            KitModel model = kit.Set.Levels[level];
            double wind = ClothWind.Strength * ClothWind.Strength;
            KitBones.RigInto(kit.Wearer, man.Frames, _boneMaps);
            KitSwing swing = level == KitLevels.Near ? kit.Near : kit.Crowd;
            // (a far level drawn from a nearer one's file has its bones too, its pieces as they hang)
            if (model.Bones.Bones.Length > 0)
            {
                if (swing.Slid.Length != model.Bones.Hinges) swing = kit.Crowd = new KitSwing(model.Bones.Hinges, false);
                air.Wind = new D3(ClothWind.WayX * wind * PlatePush, 0, Hacs.Sim.SimSpace.Plan(ClothWind.WayZ) * wind * PlatePush);
                Mount(source.Fighter(i).Horse, frame, i, ref air);
                if (level != KitLevels.Near && !kit.Hold) KitSolves++;
                model.Bones.Pose(man.Frames, kit.Wearer.Girth, kit.Wearer.Size, air, swing, dt, kit.Hold, _boneMaps);
            }
            for (int bone = 0; bone < model.Bones.Count; bone++) WriteRows(_boneMaps[bone], block + KitHeader + bone);
            int to = block * 12;
            bool muddy = Muddy(source);
            for (int t = 0; t < 4; t++)
            {
                _boneRows[to++] = kit.Tints[t].x;
                _boneRows[to++] = kit.Tints[t].y;
                _boneRows[to++] = kit.Tints[t].z;
                // (the first's: how gilt his studs are; the second's: how dark his red lacquer; the third's: how much of the field is on his legs)
                _boneRows[to++] = t == 0 ? kit.Tints[t].w : t == 1 ? kit.DarkRed : t == 2 ? muddy ? kit.MudInField : kit.Mud : 1f;
            }
            _boneRows[to] = (kit.HelmetOff ? model.HelmetBits : 0) | (kit.HandsOff || HandCut(i) ? model.HandBits : 0) | kit.Less[level];
            _boneRows[to + 1] = kit.Badge.x;
            _boneRows[to + 2] = kit.Badge.y;
            _boneRows[to + 3] = kit.Badge.z;
            _boneRows[to + 4] = share;
            _boneRows[to + 5] = kit.Edge;
        }

        /// <summary>The moment of the fight the men of this frame are drawn at (<see cref="DrawnClock"/>).</summary>
        private double DrawnAt(FrameBuffer frame) => DrawnClock.At(frame.Frame, _frameSeconds, FightSeconds);

        /// <summary>A bone's map into the buffer's three rows, in Unity's axes (as <see cref="Pose"/>'s: S M S, S the z mirror).</summary>
        private void WriteRows(in Affine m, int bone)
        {
            float[] rows = _boneRows;
            int to = bone * 12;
            rows[to] = (float)m.X.X; rows[to + 1] = (float)m.Y.X; rows[to + 2] = (float)SimDrawn.Z(m.Z.X); rows[to + 3] = (float)m.T.X;
            rows[to + 4] = (float)m.X.Y; rows[to + 5] = (float)m.Y.Y; rows[to + 6] = (float)SimDrawn.Z(m.Z.Y); rows[to + 7] = (float)m.T.Y;
            rows[to + 8] = (float)SimDrawn.Z(m.X.Z); rows[to + 9] = (float)SimDrawn.Z(m.Y.Z); rows[to + 10] = (float)m.Z.Z; rows[to + 11] = (float)SimDrawn.Z(m.T.Z);
        }

        /// <summary>The ground under a man: under the lower of his feet, or the lowest of him lying down; none under a rider.</summary>
        private static double GroundUnder(Man man, FrameBuffer frame, int i)
        {
            if (FrameFlags.Mounted(frame.Flags[i])) return double.NegativeInfinity;
            float low = Mathf.Min(frame.Particle(i, P.LFoot).y, frame.Particle(i, P.RFoot).y);
            if (FrameFlags.State(frame.Flags[i]) != FrameFlags.Up) low = Mathf.Min(low, Mathf.Min(frame.Particle(i, P.Pelvis).y, frame.Particle(i, P.Neck).y));
            return low - 0.039 * man.HeightM;
        }

        /// <summary>A rider's horse, for his hung pieces to lie on: its barrel (the frame's second capsule), and the saddle on it under him.</summary>
        private void Mount(HorseInfo horse, FrameBuffer frame, int i, ref KitAir air)
        {
            if (horse == null || horse.Capsules < 2 || !FrameFlags.Mounted(frame.Flags[i])) return;
            float[] h = frame.Horse;
            int at = frame.HorseOffset[i] + 6;
            D3 a = new D3(h[at], h[at + 1], SimDrawn.Z(h[at + 2])), b = new D3(h[at + 3], h[at + 4], SimDrawn.Z(h[at + 5])), along = D3.Normalize(D3.Sub(b, a));
            double r = horse.CapsuleRadii[1];
            _mounts[0] = new KitStop { A = a, B = b, Ra = r, Rb = r };
            Vector3 p = frame.Particle(i, P.Pelvis);
            var seat = new D3(p.x, p.y - 0.17, SimDrawn.Z(p.z));
            _mounts[1] = new KitStop { A = D3.Add(seat, D3.Scale(along, 0.22)), B = D3.Add(seat, D3.Scale(along, -0.22)), Ra = 0.13, Rb = 0.13 };
            // (the saddle's cantle, across behind him, a war saddle's 11.5 cm over the seat: the back of a coat falls over it)
            D3 across = D3.Normalize(D3.Cross(along, D3.UnitY)), up = D3.Cross(across, along);
            if (up.Y < 0) up = D3.Scale(up, -1);
            // (behind by his own hips: the barrel's capsule may run either way)
            double behind = D3.Dot(_men[i].Frames[Rig.Pelvis].X, along) >= 0 ? -0.14 : 0.14;
            var cantle = D3.Add(new D3(p.x, p.y, SimDrawn.Z(p.z)), D3.Add(D3.Scale(along, behind), D3.Scale(up, -0.025)));
            _mounts[2] = new KitStop { A = D3.Add(cantle, D3.Scale(across, 0.08)), B = D3.Add(cantle, D3.Scale(across, -0.08)), Ra = 0.05, Rb = 0.05 };
            air.Mounts = _mounts;
            air.MountCount = 3;
        }

        /// <summary>Beyond how far from the eye (m) the men who throw a shadow are a call of their own, in bounds of their own: the sun's nearest cascade, which draws finest, leaves them out.</summary>
        private const float KitSplit = 8f;

        /// <summary>The wearers drawn: a call a kit, a level and a shadow, those with one in two by how far off they are.</summary>
        private void DrawKits(Vector3 eye)
        {
            if (_kitMen.Length == 0 || _bones == null) return;
            long began = KitTimed ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            _kitBlock ??= new MaterialPropertyBlock();
            _kitBlock.SetBuffer(BonesId, _bones);
            ClothNone(_kitBlock);
            Array.Clear(_kitIn, 0, _kitIn.Length);
            for (int k = 0; k < _kitMen.Length; k++)
            {
                int i = _kitMen[k];
                Man man = _men[i];
                _kitCall[k] = -1;
                if (_culled[i]) continue;
                if (man.Kit.Fade >= 0 || WarmRender.Warming && man.Kit.Level == KitLevels.Near)
                {
                    DrawFading(man, i);
                    if (man.Kit.Fade >= 0) continue;
                }
                // (a man whose kit's cloth is simulated is a call of his own: his cloth's points are his alone)
                if (man.Kit.Level == KitLevels.Near && ClothBind(_kitBlock, i, kit: true))
                {
                    _bases[0] = man.Kit.At;
                    _kitBlock.SetFloatArray(BoneBaseId, _bases);
                    DrawKit(man.Kit.Set.Levels[man.Kit.Level], 1, man.Draw.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, new Bounds(_posed.Particle(i, P.Pelvis), Vector3.one * (KitReach * 2)));
                    KitMen++;
                    ClothNone(_kitBlock);
                    continue;
                }
                int call = man.Kit.SetAt * 9 + man.Kit.Level * 3 + (!man.Draw.Shadow ? 2 : KitBounds && (_posed.Particle(i, P.Pelvis) - eye).sqrMagnitude > KitSplit * KitSplit ? 1 : 0);
                _kitCall[k] = call;
                _kitIn[call]++;
            }
            for (int call = 0; call < _kitIn.Length; call++)
            {
                if (_kitIn[call] == 0) continue;
                KitSet set = _kitSets[call / 9];
                int level = call / 3 % 3, count = 0;
                bool shadow = call % 3 != 2;
                Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
                for (int k = 0; k < _kitMen.Length; k++)
                {
                    if (_kitCall[k] != call) continue;
                    if (count == InstanceBatch.MaxPerCall) { FlushKit(set, level, count, shadow, low, high); count = 0; }
                    _bases[count++] = _men[_kitMen[k]].Kit.At;
                    Vector3 pelvis = _posed.Particle(_kitMen[k], P.Pelvis);
                    low = Vector3.Min(low, pelvis);
                    high = Vector3.Max(high, pelvis);
                }
                FlushKit(set, level, count, shadow, low, high);
            }
            if (!KitTimed) return;
            KitPoseMs = _kitTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            KitDrawMs = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        }

        /// <summary>How far from his hips (m) anything of a man's kit can be.</summary>
        private const float KitReach = 2.2f;
        /// <summary>The kits drawn within the bounds of the men in them, so that the camera and each of the sun's cascades leave out those it has none of (off, for a measure: drawn everywhere, in one call).</summary>
        public static bool KitBounds = true;
        /// <summary>
        /// The crowd level's shadow thrown by the far level's body, a quarter of its triangles, posed by the same bones. Off until it is seen: where the one body stands out past the other
        /// a plate may be darkened by its own shadow.
        /// </summary>
        public static bool KitShadowsFar;

        private void FlushKit(KitSet set, int level, int count, bool shadow, Vector3 low, Vector3 high)
        {
            if (count == 0) return;
            KitModel model = set.Levels[level];
            if (DrawTap.Sink != null) for (int k = 0; k < count; k++) DrawTap.Sink.Skinned(model.Mesh, 0, _boneRows, (int)_bases[k] + KitHeader, "kit:" + model.File.Kit);
            _kitBlock.SetFloatArray(BoneBaseId, _bases);
            Bounds bounds = KitBounds ? new Bounds((low + high) / 2, high - low + Vector3.one * (KitReach * 2)) : model.Mesh.bounds;
            bool apart = shadow && KitShadowsFar && level == KitLevels.Crowd && set.FarOnCrowd;
            DrawKit(model, count, apart || !shadow ? ShadowCastingMode.Off : ShadowCastingMode.On, bounds);
            if (apart) DrawKit(set.Levels[KitLevels.Far], count, ShadowCastingMode.ShadowsOnly, bounds);
            KitMen += count;
        }

        /// <summary>A man between two levels: both of them, each its share of the pixels, the shadow the one's he comes to.</summary>
        private void DrawFading(Man man, int i)
        {
            Worn kit = man.Kit;
            var bounds = new Bounds(_posed.Particle(i, P.Pelvis), Vector3.one * (KitReach * 2));
            _bases[0] = kit.At;
            _kitBlock.SetFloatArray(BoneBaseId, _bases);
            DrawKit(kit.Set.Levels[kit.Level], 1, man.Draw.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off, bounds, fading: true);
            if (kit.Fade < 0) return;
            KitMen++;
            _bases[0] = _fadeAt[kit.Fade];
            _kitBlock.SetFloatArray(BoneBaseId, _bases);
            DrawKit(kit.Set.Levels[kit.Leaving], 1, ShadowCastingMode.Off, bounds, fading: true);
        }

        private void DrawKit(KitModel model, int count, ShadowCastingMode shadows, in Bounds bounds, bool fading = false)
        {
            KitCalls++;
            if (!DrawParts.Armour || !DrawParts.Kits || model.Material == null) return;
            var how = new RenderParams(fading ? model.Fading : model.Material) { matProps = _kitBlock, receiveShadows = true, shadowCastingMode = shadows, lightProbeUsage = LightProbeUsage.BlendProbes, worldBounds = bounds };
            Graphics.RenderMeshInstanced(how, model.Mesh, 0, _identity, count);
        }

        /// <summary>A seek: every hung piece laid again where it hangs.</summary>
        private static void LayAgain(Man man)
        {
            man.SkirtSwing?.Reset();
            man.SkirtAt = double.NaN;
            if (man.Kit == null) return;
            man.Kit.Near.Reset();
            man.Kit.Crowd?.Reset();
            man.Kit.PosedAt = double.NaN;
        }
    }
}
