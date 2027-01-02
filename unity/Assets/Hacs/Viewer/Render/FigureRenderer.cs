using Hacs.Sim;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws every fighter of a frame as limbs, balls and slabs, instanced: no GameObject per limb, one draw call per 1023 of each kind.
    /// A man whose lofted skin <see cref="BodyRenderer"/> draws (slice G2) is given here only what that skin is not: the head with its helmet, the
    /// hands, the feet, his weapons and shield, his horse (later slices: the JS's head, hands, boots, kit and horse). A man without one (a source
    /// with no bodies, HRPL v1) is drawn whole as G1 drew him: in the body's own skin radii (FighterInfo.Radii), a tapered limb between each pair
    /// of joints, a ball at each joint, the outfit's colours (cloth, legs, armour) and the corner's on the shoulders.
    /// The weapon is a rod, the shield a slab, the horse capsules and legs.
    /// </summary>
    public sealed class FigureRenderer
    {
        private static readonly Color32 Steel = new Color32(190, 196, 204, 255);
        private static readonly Color32 Wood = new Color32(122, 90, 58, 255);
        private static readonly Color32 Boot = new Color32(52, 42, 36, 255);

        private readonly InstanceBatch _limbs, _balls, _discs, _boxes;
        /// <summary>The JS meshes of the weapons and shields (slice G6), where the source has the arms; null: G1's rods and slabs.</summary>
        private readonly WeaponRenderer _arms;
        /// <summary>The photo heads (slice G5a), where the source records the casts: a man whose head it draws has no ball here (the helmet's ellipsoid and a crowd's bobble stay).</summary>
        private HeadRenderer _heads;

        /// <summary>Instances drawn in the last <see cref="Draw"/>, and the draw calls they took.</summary>
        public int Instances => _limbs.Drawn + _balls.Drawn + _discs.Drawn + _boxes.Drawn + (_arms?.Instances ?? 0) + (HandsFeet?.Instances ?? 0);
        public int Calls => _limbs.Calls + _balls.Calls + _discs.Calls + _boxes.Calls + (_arms?.Calls ?? 0) + (HandsFeet?.Calls ?? 0);

        /// <summary>The hands and feet of the men drawn in full, as the page draws them (slice G4-W3); where it draws a man's, G1's ball and foot are left out.</summary>
        public HandsFeetRenderer HandsFeet;

        /// <summary>The page's helmets (slice G4-W2): a lofted man it draws a helmet for gets no G1 helm ellipsoid.</summary>
        public HelmetDresser Helmets;
        private bool _helmDrawn, _machine, _fists;

        public FigureRenderer(Material material, bool castShadows = true, WeaponRenderer arms = null)
        {
            long lap = LoadLap.Now;
            _arms = arms;
            _limbs = new InstanceBatch(ViewerMeshes.Limb(), material, castShadows);
            _balls = new InstanceBatch(ViewerMeshes.Ball(), material, castShadows);
            _discs = new InstanceBatch(ViewerMeshes.Disc(), material, castShadows);
            _boxes = new InstanceBatch(ViewerMeshes.Box(), material, castShadows);
            LoadLap.Add("prepare: figures renderer", lap);
        }

        /// <summary>
        /// Draw the frame's fighters. <paramref name="bodies"/> (may be null): the men whose skins it draws get only their head, hands, feet, kit
        /// and horse here, and a man it left out (a crowd man off screen) nothing.
        /// </summary>
        /// <summary>The battle is over: what the weapons' renderer kept (the flags' cloths) freed.</summary>
        public void Free() => _arms?.Free();

        private static readonly Color32 RawFlesh = new Color32(104, 16, 14, 255);

        public void Draw(IFrameSource source, FrameBuffer frame, BodyRenderer bodies = null, HorseRenderer horses = null, HeadRenderer heads = null)
        {
            _heads = heads;
            _limbs.ResetStats(); _balls.ResetStats(); _discs.ResetStats(); _boxes.ResetStats();
            bool crowd = source.FighterCount > 6;
            bool arms = _arms != null && source.HasArms;
            if (arms) { _arms.Bind(source); _arms.Begin(); }
            HandsFeet?.Begin();
            for (int i = 0; i < frame.FighterCount; i++)
            {
                if (bodies != null && bodies.Culled(i)) continue;
                FighterInfo info = source.Fighter(i);
                if (info.Horse != null && !(horses != null && horses.Draws(i))) DrawHorse(info, frame, i);
                _helmDrawn = Helmets != null && bodies != null && bodies.Lofted(i) && Helmets.Draws(source, i, bodies);
                _machine = bodies != null && bodies.Machine(i) == MachineKind.Robot;
                _fists = bodies != null && bodies.KitFists(i);
                DrawMan(info, frame, i, crowd, bodies != null && bodies.Lofted(i), bodies != null && bodies.CrowdMan(i));
                if (bodies != null && bodies.Lofted(i)) HandsFeet?.Add(source, frame, bodies, i);
                DrawWeapons(source, frame, i, arms);
                DrawShield(info, frame, i, arms);
                if (arms) _arms.Add(frame, i);
            }
            if (arms) _arms.AddLoose(source);
            if (arms) _arms.End();
            HandsFeet?.End();
            // (the raw flesh of a cut through, over where the skin was drawn in to it)
            if (bodies != null) foreach (BodyRenderer.CutFace cut in bodies.Cuts) _balls.Add(Matrix4x4.TRS(cut.At, Quaternion.LookRotation(cut.Out), new Vector3(cut.Radius, cut.Radius, cut.Radius * 0.3f)), RawFlesh);
            _limbs.Flush(); _balls.Flush(); _discs.Flush(); _boxes.Flush();
        }

        // ---- the man

        private void DrawMan(FighterInfo info, FrameBuffer f, int i, bool crowd, bool lofted, bool crowdMan)
        {
            float[] r = info.Radii;
            float head = r[0], trunk = r[1], upperArm = r[2], forearm = r[3], thigh = r[4], shank = r[5], hand = r[6], foot = r[7], neckR = r[8];
            bool armoured = info.Armour.a > 0;
            Color32 shirt = info.Cloth.a > 0 ? info.Cloth : armoured ? info.Armour : info.CornerColour;
            Color32 torso = armoured ? info.Armour : shirt;
            Color32 sleeve = info.Cloth.a > 0 ? info.Cloth : armoured ? info.Armour : info.CornerColour;
            Color32 pants = info.Legs.a > 0 ? info.Legs : armoured ? Scale(info.Armour, 0.8f) : Scale(info.CornerColour, 0.7f);
            Color32 skin = MachineLook.SkinOf(info), corner = info.CornerColour, boot = Boot;
            // (G1's mark of a man out: his figure darkened. The lofted skin is his own colour, as the JS draws it, and his head and hands with it.)
            if (FrameFlags.State(f.Flags[i]) == FrameFlags.Out && !lofted)
            {
                torso = Scale(torso, 0.55f); sleeve = Scale(sleeve, 0.55f); pants = Scale(pants, 0.55f); skin = Scale(skin, 0.6f); corner = Scale(corner, 0.5f); boot = Scale(boot, 0.7f);
            }
            Vector3 headP = f.Particle(i, P.Head), neck = f.Particle(i, P.Neck), pelvis = f.Particle(i, P.Pelvis);
            Vector3 lSh = f.Particle(i, P.LShoulder), rSh = f.Particle(i, P.RShoulder);
            Vector3 lEl = f.Particle(i, P.LElbow), rEl = f.Particle(i, P.RElbow), lHa = f.Particle(i, P.LHand), rHa = f.Particle(i, P.RHand);
            Vector3 lHip = f.Particle(i, P.LHip), rHip = f.Particle(i, P.RHip), lKn = f.Particle(i, P.LKnee), rKn = f.Particle(i, P.RKnee);
            Vector3 lFo = f.Particle(i, P.LFoot), rFo = f.Particle(i, P.RFoot);

            if (lofted)
            {
                // the skin is the lofted body's: the head (and helmet), the hands and the feet are still G1's; the head is the photo head's (G5a) where it has one
                // (a machine's head is its helmet, robotHead: no skin ball under it)
                if (_machine && _helmDrawn) { }
                else if (!(_heads != null && _heads.Draws(i))) Ball(headP, head, skin);
                // (a closed helm hides the face because its helmet covers the head, render.js CLOSED_HELMS: where no helmet is baked for him, a custom
                // battle's man, G1's ball in the helm's colour stands for it, else he stands headless under G1's crown floating over his collar)
                else if (_heads.Closed(i) && !_helmDrawn) Ball(headP, head, info.Helm.a > 0 ? info.Helm : armoured ? info.Armour : skin);
                if (info.Helm.a > 0 && !_helmDrawn) _balls.Add(Matrix4x4.TRS(headP + Vector3.up * (head * 0.38f), Quaternion.identity, new Vector3(head * 1.14f, head * 0.78f, head * 1.14f)), info.Helm);
                // (no corner bobble over a lofted man, crowd or not: the page's crowd men are baked bodies with none over them, the bobble is only G1's stick
                // figure's. live8: kept over the crowd's lofted men it stood as a glossy red ball floating over the heads of the red side's hatless men in
                // every close view)
                if (HandsFeet != null && HandsFeet.HandShare(i) is float hands && hands > 0 && hands < 1 && !_fists)
                {
                    Color32 going = HandsFeet.FistOf(i, skin);
                    _balls.AddFading(Fist(f.Particle(i, P.LElbow), lHa, hand), going, -hands);
                    _balls.AddFading(Fist(f.Particle(i, P.RElbow), rHa, hand), going, -hands);
                }
                if (!_fists && HandsFeet != null && HandsFeet.Gloved(i, out Color32 glove)) { Glove(f.Particle(i, P.LElbow), lHa, hand, glove, -1f); Glove(f.Particle(i, P.RElbow), rHa, hand, glove, 1f); }
                else if (!_fists && !(HandsFeet != null && HandsFeet.DrawsHands(i))) { Color32 fist = HandsFeet != null ? HandsFeet.FistOf(i, skin) : skin; _balls.Add(Fist(f.Particle(i, P.LElbow), lHa, hand), fist); _balls.Add(Fist(f.Particle(i, P.RElbow), rHa, hand), fist); }
                if (!(HandsFeet != null && HandsFeet.DrawsFeet(i))) Feet(lHip, rHip, lFo, rFo, foot, boot);
                return;
            }

            // trunk: wide at the chest, narrower at the waist (a limb drawn neck to pelvis); the neck; the head
            Limb(neck, pelvis, trunk * 1.08f, torso);
            Ball(pelvis, trunk * 0.92f, pants);
            Limb(neck, headP, neckR, skin);
            Ball(headP, head, skin);
            if (info.Helm.a > 0)
            {
                Vector3 up = Vector3.up;
                _balls.Add(Matrix4x4.TRS(headP + up * (head * 0.38f), Quaternion.identity, new Vector3(head * 1.14f, head * 0.78f, head * 1.14f)), info.Helm);
            }
            // the corner's colour: on the shoulders, and (in a crowd, where a man is a few pixels) a bobble over the head
            Limb(neck, lSh, upperArm * 1.0f, corner);
            Limb(neck, rSh, upperArm * 1.0f, corner);
            if (crowd) Ball(headP + Vector3.up * (head * 1.9f), head * 0.5f, corner);

            Ball(lSh, upperArm * 1.12f, sleeve); Ball(rSh, upperArm * 1.12f, sleeve);
            Limb(lSh, lEl, upperArm, sleeve); Limb(rSh, rEl, upperArm, sleeve);
            Ball(lEl, forearm * 1.02f, sleeve); Ball(rEl, forearm * 1.02f, sleeve);
            Limb(lEl, lHa, forearm * 1.05f, sleeve); Limb(rEl, rHa, forearm * 1.05f, sleeve);
            Ball(lHa, hand, skin); Ball(rHa, hand, skin);

            Limb(pelvis, lHip, thigh * 1.0f, pants); Limb(pelvis, rHip, thigh * 1.0f, pants);
            Limb(lHip, lKn, thigh, pants); Limb(rHip, rKn, thigh, pants);
            Ball(lKn, shank * 1.05f, pants); Ball(rKn, shank * 1.05f, pants);
            Limb(lKn, lFo, shank * 1.05f, pants); Limb(rKn, rFo, shank * 1.05f, pants);
            Feet(lHip, rHip, lFo, rFo, foot, boot);
        }

        private void Feet(Vector3 lHip, Vector3 rHip, Vector3 lFo, Vector3 rFo, float foot, Color32 boot)
        {
            // feet point where he faces: up x (left hip - right hip), the JS body's own frame (x forward, z left): in Unity axes, forward = (lHip - rHip) x up
            Vector3 face = SimDrawn.Cross(lHip - rHip, Vector3.up);
            face.y = 0;
            face = face.sqrMagnitude > 1e-6f ? face.normalized : Vector3.forward;
            Limb(lFo, lFo + face * 0.16f, foot * 1.1f, boot); Limb(rFo, rFo + face * 0.16f, foot * 1.1f, boot);
        }

        // ---- weapons and shields

        private void DrawWeapons(IFrameSource source, FrameBuffer f, int i, bool arms)
        {
            byte flags = f.Flags[i];
            // (a weapon the JS meshes draw is left to WeaponRenderer; one it has no mesh for keeps G1's rod)
            if (FrameFlags.HasMain(flags) && !(arms && _arms.Draws(f.MainKind[i]))) Weapon(source, f.MainKind[i], f.Main, i);
            if (FrameFlags.HasOff(flags) && !(arms && _arms.Draws(f.OffKind[i]))) Weapon(source, f.OffKind[i], f.Off, i);
        }

        private void Weapon(IFrameSource source, int kind, float[] segment, int i)
        {
            if (kind >= source.Weapons.Count) return;
            WeaponInfo info = source.Weapons[kind];
            Vector3 tail = new Vector3(segment[i * 6], segment[i * 6 + 1], segment[i * 6 + 2]);
            Vector3 tip = new Vector3(segment[i * 6 + 3], segment[i * 6 + 4], segment[i * 6 + 5]);
            Vector3 along = tip - tail;
            float length = along.magnitude;
            if (length < 1e-4f) return;
            float radius = Mathf.Max(info.Radius, 0.012f);
            Color32 metal = info.Colour.a > 0 ? info.Colour : Steel;
            // a handle (wood) then the steel; a polearm's is its shaft, the steel its last 30 cm
            float grip = length > 1.6f ? length - 0.3f : Mathf.Min(0.22f, length * 0.3f);
            Vector3 split = tail + along * (grip / length);
            Limb(tail, split, radius, info.Colour.a > 0 ? info.Colour : Wood);
            Limb(split, tip, length > 1.6f ? radius * 1.6f : radius * 1.3f, metal);
        }

        private void DrawShield(FighterInfo info, FrameBuffer f, int i, bool arms)
        {
            byte flags = f.Flags[i];
            if (!FrameFlags.HasShield(flags)) return;
            if (arms && _arms.DrawsShield(f.ShieldKind[i])) return;
            var centre = new Vector3(f.ShieldCentre[i * 3], f.ShieldCentre[i * 3 + 1], f.ShieldCentre[i * 3 + 2]);
            var normal = new Vector3(f.ShieldNormal[i * 3], f.ShieldNormal[i * 3 + 1], f.ShieldNormal[i * 3 + 2]);
            var up = new Vector3(f.ShieldUp[i * 3], f.ShieldUp[i * 3 + 1], f.ShieldUp[i * 3 + 2]);
            if (normal.sqrMagnitude < 1e-4f) return;
            Quaternion rotation = Quaternion.LookRotation(normal.normalized, up.sqrMagnitude > 1e-4f ? up.normalized : Vector3.up);
            float hw = f.ShieldHalf[i * 2], hh = f.ShieldHalf[i * 2 + 1];
            Color32 paint = FrameFlags.State(flags) == FrameFlags.Out ? Scale(info.CornerColour, 0.5f) : info.CornerColour;
            if (FrameFlags.ShieldIsRect(flags)) _boxes.Add(Matrix4x4.TRS(centre, rotation, new Vector3(hw * 2f, hh * 2f, 0.035f)), paint);
            else _discs.Add(Matrix4x4.TRS(centre, rotation, new Vector3(hw, hh, 0.035f)), paint);
            Ball(centre + normal.normalized * 0.03f, Mathf.Min(hw, hh) * 0.22f, Steel);
        }

        // ---- the horse

        private void DrawHorse(FighterInfo info, FrameBuffer f, int i)
        {
            HorseInfo horse = info.Horse;
            int at = f.HorseOffset[i];
            Color32 coat = FrameFlags.HorseNotUp(f.Flags[i]) ? Scale(horse.Coat, 0.7f) : horse.Coat;
            for (int c = 0; c < horse.Capsules; c++)
            {
                Vector3 a = At(f.Horse, at + c * 6), b = At(f.Horse, at + c * 6 + 3);
                float r = horse.CapsuleRadii[c];
                Limb(a, b, r, coat);
                Ball(a, r, coat);
                Ball(b, r * 0.8f, coat);
                // the corner's cloth over the barrel (the second capsule)
                if (c == 1 && !FrameFlags.HorseNotUp(f.Flags[i]))
                {
                    Vector3 axis = b - a;
                    Vector3 flat = new Vector3(axis.x, 0, axis.z);
                    if (flat.sqrMagnitude > 1e-6f)
                        _boxes.Add(Matrix4x4.TRS((a + b) * 0.5f + Vector3.up * (r * 0.92f), Quaternion.LookRotation(flat.normalized, Vector3.up), new Vector3(r * 1.7f, 0.05f, axis.magnitude + 0.4f)), info.CornerColour);
                }
            }
            int legs = at + horse.Capsules * 6;
            float legR = 0.05f * horse.Withers;
            for (int l = 0; l < horse.Legs; l++)
            {
                Vector3 root = At(f.Horse, legs + l * 9), knee = At(f.Horse, legs + l * 9 + 3), hoof = At(f.Horse, legs + l * 9 + 6);
                Limb(root, knee, legR * 1.15f, coat);
                Limb(knee, hoof, legR * 0.85f, coat);
                Ball(knee, legR * 0.9f, coat);
                Ball(hoof, legR * 0.9f, Boot);
            }
        }

        // ---- pieces

        private static Vector3 At(float[] a, int i) => new Vector3(a[i], a[i + 1], a[i + 2]);

        private void Limb(Vector3 a, Vector3 b, float radius, Color32 colour)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (length < 1e-5f) return;
            _limbs.Add(Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d / length), new Vector3(radius, length, radius)), colour);
        }

        /// <summary>A hand far off: a closed fist's bulk on the end of the forearm, longer than deep and narrower than either; a ball there read as a drumstick. It reaches
        /// back into the wrist: the sleeve's forearm ends a palm's length before the hand's point, and a fist about that point alone floated 5 cm before a bare wrist.</summary>
        private static Matrix4x4 Fist(Vector3 elbow, Vector3 hand, float radius)
        {
            Vector3 way = hand - elbow;
            Quaternion turn = way.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(way, Mathf.Abs(way.normalized.y) > 0.95f ? Vector3.forward : Vector3.up) : Quaternion.identity;
            return Matrix4x4.TRS(hand + turn * new Vector3(0f, 0f, -0.2f * radius), turn, new Vector3(0.58f * radius, 0.86f * radius, 1.7f * radius));
        }

        /// <summary>A boxing glove: the padded fist, its thumb, and the white cuff over the wrist (render.js makes it of the same three).</summary>
        private void Glove(Vector3 elbow, Vector3 hand, float radius, Color32 colour, float side)
        {
            Vector3 way = (hand - elbow).normalized;
            Quaternion turn = way.sqrMagnitude > 0.5f ? Quaternion.LookRotation(way, Mathf.Abs(way.y) > 0.95f ? Vector3.forward : Vector3.up) : Quaternion.identity;
            _balls.Add(Matrix4x4.TRS(hand, turn, new Vector3(1.06f * radius, 1.12f * radius, 1.29f * radius)), colour);
            _balls.Add(Matrix4x4.TRS(hand + turn * new Vector3(-0.66f * side * radius, 0.5f * radius, 0.05f * radius), turn, new Vector3(0.42f, 0.42f, 0.62f) * radius), colour);
            _limbs.Add(Matrix4x4.TRS(hand - way * (1.95f * radius), Quaternion.FromToRotation(Vector3.up, way), new Vector3(0.84f * radius, 1.15f * radius, 0.84f * radius)), new Color32(0xf2, 0xf2, 0xf2, 255));
        }

        private void Ball(Vector3 centre, float radius, Color32 colour) =>
            _balls.Add(Matrix4x4.TRS(centre, Quaternion.identity, new Vector3(radius, radius, radius)), colour);

        private static Color32 Scale(Color32 c, float k) => new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), c.a);
    }
}
