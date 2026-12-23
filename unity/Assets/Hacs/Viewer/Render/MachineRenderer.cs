using System;
using System.Collections.Generic;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// Draws what is not a man's skin of the machines (<see cref="MachineLook"/>), lit as the props are (<c>Hacs/Props</c>):
    /// <list type="bullet">
    /// <item>a humanoid machine's shells on his bones (<see cref="RobotShell"/>; <see cref="BodyRenderer"/> draws no skin for him), and an exoframe's on a
    /// man in one (<see cref="ExoFrame"/>), each piece placed as a hand is, on its bone's frame at its particle;</item>
    /// <item>a robot dog (<see cref="RobotDog"/>) in place of G1's capsules and of its load, who is never drawn as a man: its body laid on the physics'
    /// body capsules (so it pitches, rolls and settles with them), each leg's two links from hip to knee to foot, and what it carries from that load's pose
    /// (Spot's arm along his right arm to the gripper at his hand; the Vision 60's turret on his seat, turned along the gun's line).</item>
    /// </list>
    /// Meshes are made once a fight (a dog's body on its first frame, from its capsules' size); nothing is allocated per frame.
    /// </summary>
    public sealed class MachineRenderer : IDisposable
    {
        private sealed class Piece
        {
            public int Bone, At;
            public Mesh Mesh;
        }

        private sealed class Dog
        {
            public string Breed;
            public RobotDog.Paint Paint;
            public Mesh Body, Upper, Lower, Knee, Foot, Turret, Mount, ArmUpper, ArmLower, Wrist, Jaw;
            public float LegRadius;
        }

        private sealed class Man
        {
            public MachineKind Kind;
            public Piece[] Pieces = Array.Empty<Piece>();
            public Dog Dog;
        }

        private readonly Material _material;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly List<Mesh> _made = new List<Mesh>();
        private Man[] _men = Array.Empty<Man>();

        /// <summary>Meshes drawn in the last frame, and meshes made for this fight.</summary>
        public int Instances { get; private set; }
        public int Made => _made.Count;

        public MachineRenderer(Material props)
        {
            long lap = LoadLap.Now;
            _material = props;
            LoadLap.Add("prepare: machines renderer", lap);
        }

        /// <summary>Whether fighter <paramref name="i"/> is drawn here (a machine, an exoframe or a robot dog).</summary>
        public bool Draws(int i) => i < _men.Length && _men[i] != null;
        public MachineKind KindOf(int i) => Draws(i) ? _men[i].Kind : MachineKind.None;
        /// <summary>The pieces' meshes of fighter <paramref name="i"/> (for tests).</summary>
        public IEnumerable<Mesh> PieceMeshes(int i) { if (Draws(i)) foreach (Piece p in _men[i].Pieces) yield return p.Mesh; }

        public void Build(IFrameSource source, BodyRenderer bodies)
        {
            using (LoadLap.Time("machines")) BuildMen(source, bodies);
        }

        private void BuildMen(IFrameSource source, BodyRenderer bodies)
        {
            Release();
            _men = new Man[source.FighterCount];
            for (int i = 0; i < _men.Length; i++)
            {
                MachineKind kind = bodies.Machine(i);
                FighterInfo info = source.Fighter(i);
                if (kind == MachineKind.None && !(info.Horse != null && info.Horse.Robot))
                {
                    // a man in the o-yoroi: his body and limb armour as any man's, its box, skirt and shoulder boards rigid on his bones (OyoroiKit)
                    List<RobotShell.Piece> great = GreatArmour(info);
                    if (great == null) continue;
                    var armoured = new Man { Kind = MachineKind.None, Pieces = new Piece[great.Count] };
                    for (int p = 0; p < great.Count; p++)
                        armoured.Pieces[p] = new Piece { Bone = great[p].Bone, At = great[p].At, Mesh = Keep(great[p].Parts.Make(info.Name + " " + great[p].Name)) };
                    _men[i] = armoured;
                    continue;
                }
                var man = new Man { Kind = kind };
                if (kind == MachineKind.Dog || (info.Horse != null && info.Horse.Robot))
                {
                    man.Kind = MachineKind.Dog;
                    man.Dog = new Dog { Breed = info.Horse?.Breed ?? "", Paint = RobotDog.PaintOf(info.Horse?.Breed ?? "") };
                }
                else if (info.Body != null)
                {
                    MachineLook look;
                    try { look = MachineLook.Of(info); }
                    catch (Exception) { continue; }
                    List<RobotShell.Piece> pieces = kind == MachineKind.Robot ? RobotShell.Build(info.Body, look) : kind == MachineKind.Exo ? ExoFrame.Build(info.Body, look.Exo) : null;
                    if (pieces == null) continue;
                    man.Pieces = new Piece[pieces.Count];
                    for (int p = 0; p < pieces.Count; p++)
                        man.Pieces[p] = new Piece { Bone = pieces[p].Bone, At = pieces[p].At, Mesh = Keep(pieces[p].Parts.Make(info.Name + " " + pieces[p].Name)) };
                }
                _men[i] = man;
            }
        }

        private static List<RobotShell.Piece> GreatArmour(FighterInfo info)
        {
            if (info == null || info.Body == null) return null;
            try
            {
                MachineLook look = MachineLook.Of(info);
                List<RobotShell.Piece> made = OyoroiKit.Is(look.Armor) ? OyoroiKit.Build(info.Body, look.Armor) : null;
                // the side's badge (a surcoat's cross) and sash, which the web draws on every man and the Sim already writes into his outfit
                // (the badge is sewn on what he wears, HacsBadge.hlsl, but over an o-yoroi)
                DressValue badge = SignsKit.OnBoard(look.Armor) ? info.Dress?.Badge : null;
                if (info.Dress != null && SignsKit.Has(badge, info.Dress.Sash))
                {
                    made = made ?? new List<RobotShell.Piece>();
                    made.AddRange(SignsKit.Build(info.Body, badge, info.Dress.Sash));
                }
                return made;
            }
            catch (Exception) { return null; }
        }

        private Mesh Keep(Mesh mesh)
        {
            _made.Add(mesh);
            return mesh;
        }

        /// <summary>Draw the machines of the last posed frame (<paramref name="posed"/>: <see cref="BodyRenderer.Posed"/>).</summary>
        public void Draw(IFrameSource source, FrameBuffer posed, BodyRenderer bodies)
        {
            Instances = 0;
            if (posed == null) return;
            for (int i = 0; i < _men.Length && i < posed.FighterCount; i++)
            {
                Man man = _men[i];
                if (man == null || bodies.OffScreen(i)) continue;
                if (man.Kind == MachineKind.Dog) { DrawDog(source, posed, man.Dog, i); continue; }
                BoneFrame[] frames = bodies.FramesOf(i);
                if (frames == null) continue;
                foreach (Piece piece in man.Pieces) Draw(piece.Mesh, OnBone(in frames[piece.Bone], posed.Particle(i, piece.At)));
            }
        }

        /// <summary>A bone frame's matrix (the JS's x, y, z and origin in Unity's axes, the z mirrored: as the hands are placed).</summary>
        public static Matrix4x4 OnBone(in BoneFrame frame, Vector3 at)
        {
            var m = new Matrix4x4();
            m.SetColumn(0, new Vector4((float)frame.X.X, (float)frame.X.Y, -(float)frame.X.Z, 0));
            m.SetColumn(1, new Vector4((float)frame.Y.X, (float)frame.Y.Y, -(float)frame.Y.Z, 0));
            m.SetColumn(2, new Vector4(-(float)frame.Z.X, -(float)frame.Z.Y, (float)frame.Z.Z, 0));
            m.SetColumn(3, new Vector4(at.x, at.y, at.z, 1));
            return m;
        }

        /// <summary>
        /// A frame for a part built in the JS's axes (and made mirrored in z, <see cref="MachineParts.Make"/>): its x along <paramref name="x"/>, its y as
        /// near <paramref name="up"/> as is square to x (Unity's axes), its z the third that keeps the part's faces outward.
        /// </summary>
        public static Matrix4x4 Frame(Vector3 at, Vector3 x, Vector3 up)
        {
            x = x.sqrMagnitude > 1e-10f ? x.normalized : Vector3.right;
            Vector3 y = up - x * Vector3.Dot(up, x);
            if (y.sqrMagnitude < 1e-8f) y = Mathf.Abs(x.y) < 0.9f ? Vector3.up - x * x.y : Vector3.forward - x * x.z;
            y.Normalize();
            // (the mesh is mirrored once in z; a matrix of determinant -1 mirrors it back: z = -(x × y))
            Vector3 z = -Vector3.Cross(x, y);
            var m = new Matrix4x4();
            m.SetColumn(0, x);
            m.SetColumn(1, y);
            m.SetColumn(2, z);
            m.SetColumn(3, new Vector4(at.x, at.y, at.z, 1));
            return m;
        }

        private void Draw(Mesh mesh, Matrix4x4 m)
        {
            if (mesh == null) return;
            Instances++;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || _material == null) return;
            if (DrawParts.Kit) Graphics.DrawMesh(mesh, m, _material, 0, null, 0, _block, ShadowCastingMode.On, true);
        }

        private static Vector3 At(float[] a, int i) => new Vector3(a[i], a[i + 1], a[i + 2]);

        // ---- the robot dog

        private void DrawDog(IFrameSource source, FrameBuffer f, Dog dog, int i)
        {
            HorseInfo horse = source.Fighter(i).Horse;
            if (horse == null || horse.Capsules < 2 || horse.Legs < 2) return;
            int at = f.HorseOffset[i];
            // the body's line: the hind capsule's back end to the chest capsule's front, their joint its middle
            Vector3 chestA = At(f.Horse, at), chestB = At(f.Horse, at + 3), back = At(f.Horse, at + 6);
            int legs = at + horse.Capsules * 6;
            Vector3 lRoot = At(f.Horse, legs), rRoot = At(f.Horse, legs + 9);
            Vector3 forward = chestB - back;
            Vector3 left = lRoot - rRoot;
            Vector3 up = Vector3.Cross(left, forward);
            if (up.y < 0) up = -up;
            float legRadius = 0.06f * horse.Withers;
            if (dog.Body == null) MakeDog(dog, horse, forward.magnitude, left.magnitude, f, legs, chestA, forward, up, legRadius);
            Draw(dog.Body, Frame(chestA, forward, up));
            for (int l = 0; l < horse.Legs; l++)
            {
                Vector3 root = At(f.Horse, legs + l * 9), knee = At(f.Horse, legs + l * 9 + 3), hoof = At(f.Horse, legs + l * 9 + 6);
                hoof.y = Mathf.Max(hoof.y, legRadius * 0.9f);
                DrawLink(dog.Upper, root, knee);
                DrawLink(dog.Lower, knee, hoof);
                Draw(dog.Knee, Matrix4x4.Translate(knee));
                Draw(dog.Foot, Matrix4x4.Translate(hoof));
            }
            // what it carries, from its load's pose
            Vector3 seat = f.Particle(i, P.Pelvis);
            if (dog.Breed == "spot")
            {
                Vector3 shoulder = f.Particle(i, P.RShoulder), elbow = f.Particle(i, P.RElbow), hand = f.Particle(i, P.RHand);
                var armBase = new Vector3(shoulder.x, Mathf.Min(shoulder.y, seat.y + 0.06f), shoulder.z);
                Draw(dog.Mount, Frame(armBase, forward, up));
                DrawLink(dog.ArmUpper, armBase, elbow);
                DrawLink(dog.ArmLower, elbow, hand);
                Draw(dog.Wrist, Matrix4x4.Translate(hand));
                Vector3 dir = (hand - elbow).sqrMagnitude > 1e-8f ? (hand - elbow).normalized : forward.normalized;
                Draw(dog.Jaw, Frame(hand + dir * 0.06f, dir, up));
            }
            else if (dog.Breed == "vision60")
            {
                byte flags = f.Flags[i];
                Vector3 aim = forward.normalized;
                if (FrameFlags.HasMain(flags))
                {
                    Vector3 line = new Vector3(f.Main[i * 6 + 3] - f.Main[i * 6], f.Main[i * 6 + 4] - f.Main[i * 6 + 1], f.Main[i * 6 + 5] - f.Main[i * 6 + 2]);
                    if (line.sqrMagnitude > 1e-8f) aim = line.normalized;
                }
                var flat = new Vector3(aim.x, 0, aim.z);
                Draw(dog.Mount, Frame(seat, flat.sqrMagnitude > 1e-8f ? flat : forward, Vector3.up));
                Draw(dog.Turret, Frame(seat + Vector3.up * 0.1f, aim, Vector3.up));
            }
        }

        // (a unit link stretched from a to b: its mesh is round, so a plain turn carries it)
        private void DrawLink(Mesh mesh, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a;
            float length = d.magnitude;
            if (mesh == null || length < 1e-5f) return;
            Draw(mesh, Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, d / length), new Vector3(1, length, 1)));
        }

        private void MakeDog(Dog dog, HorseInfo horse, float length, float span, FrameBuffer f, int legs, Vector3 centre, Vector3 forward, Vector3 up, float legRadius)
        {
            float r = horse.CapsuleRadii != null && horse.CapsuleRadii.Length > 0 ? horse.CapsuleRadii[0] : 0.1f;
            MachineParts body = RobotDog.Body(dog.Breed, length, r, span * 0.78f, dog.Paint);
            // the hip motors at each leg's root, in the body's frame (JS axes: x forward, y up, z left)
            Matrix4x4 toLocal = Frame(centre, forward, up).inverse;
            for (int l = 0; l < horse.Legs; l++)
            {
                Vector3 local = toLocal.MultiplyPoint3x4(At(f.Horse, legs + l * 9));
                // (the frame mirrors z: the JS's z is the local's negated)
                RobotDog.HipMotor(body, new Vector3(local.x, local.y, -local.z), legRadius, dog.Paint);
            }
            dog.Body = Keep(body.Make(dog.Breed + " body"));
            dog.LegRadius = legRadius;
            var shell = new MachineParts.Finish(dog.Paint.Shell, 0.55f, 0f);
            var frame = new MachineParts.Finish(dog.Paint.Frame, 0.4f, 0.1f);
            var foot = new MachineParts.Finish(dog.Paint.Foot, 0.15f, 0f);
            dog.Upper = Keep(RobotDog.UnitLink(dog.Breed == "vision60" ? frame : shell, legRadius * 1.25f, 0.75f).Make(dog.Breed + " thigh"));
            dog.Lower = Keep(RobotDog.UnitLink(frame, legRadius * 0.7f, 0.8f).Make(dog.Breed + " shank"));
            dog.Knee = Keep(RobotDog.Knob(frame, legRadius * 0.85f).Make(dog.Breed + " knee"));
            dog.Foot = Keep(RobotDog.Knob(foot, legRadius * 0.95f).Make(dog.Breed + " foot"));
            if (dog.Breed == "spot")
            {
                var g = new MachineParts();
                g.Drum(frame, 0.07f, 0.08f, Vector3.zero, 'y');
                dog.Mount = Keep(g.Make("spot arm base"));
                dog.ArmUpper = Keep(RobotDog.UnitLink(shell, 0.04f, 0.9f).Make("spot arm upper"));
                dog.ArmLower = Keep(RobotDog.UnitLink(frame, 0.032f, 0.8f).Make("spot arm lower"));
                dog.Wrist = Keep(RobotDog.Knob(frame, 0.04f).Make("spot wrist"));
                dog.Jaw = Keep(RobotDog.Jaw(dog.Paint).Make("spot jaw"));
            }
            else if (dog.Breed == "vision60")
            {
                dog.Mount = Keep(RobotDog.TurretMount(0.1f).Make("turret mount"));
                dog.Turret = Keep(RobotDog.Turret().Make("turret"));
            }
        }

        private void Release()
        {
            foreach (Mesh mesh in _made)
            {
                if (mesh == null) continue;
                if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
                else UnityEngine.Object.DestroyImmediate(mesh);
            }
            _made.Clear();
            _men = Array.Empty<Man>();
        }

        public void Dispose() => Release();
    }
}
