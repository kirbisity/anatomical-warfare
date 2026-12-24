using System;
using System.Globalization;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Profiling;

namespace Hacs.Viewer
{
    /// <summary>
    /// The simulated cloth (<see cref="ClothPiece"/>) of the one or two men who have it (<see cref="ClothSwitch"/>: off, one man, two): the man played, the man he is locked on, and where
    /// nobody is played the men nearest the eye. A man takes a slot and keeps it (<see cref="ClothHold"/>) so the cloth does not pass from man to man; taken, his cloth is laid on him as he
    /// stands and runs unseen a moment, then fades in over today's cloth, which every vertex still has under it (the shader's <c>_ClothShare</c>) and goes back to the frame a point breaks.
    /// What hangs loose is read from each body mesh's own record (a loft's looseness, a kit's sway), so any outfit that has loose cloth has it simulated; nothing here names an outfit.
    /// Drawing only. The cost is the two slots', whatever the battle.
    /// </summary>
    public sealed partial class BodyRenderer
    {
        /// <summary>How long (s) a man keeps a slot at the least, how long another must have been the better choice before he gives it up, how long his cloth runs unseen, and how long it fades.</summary>
        public const double ClothHold = 2.0, ClothChallenge = 0.4, ClothWarm = 0.0, ClothFade = 0.3;
        /// <summary>The cloth of a modelled kit's soft parts too (off: only the lofted clothes').</summary>
        public static bool ClothKits = true;
        /// <summary>Off: the simulated cloth goes on stepping but the body's own is drawn (a check's two stills of one moment, with and without).</summary>
        public static bool ClothShown = true;
        /// <summary><c>-hacsClothParts all</c>: the cloth round the legs simulated too (<see cref="ClothGarment.Spec.Parts"/>); <c>sleeves</c>: not, as it is made.</summary>
        private static readonly bool ClothPartsAsked = ClothPartsRead();

        private static bool ClothPartsRead()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? Array.Empty<string>();
            int at = Array.IndexOf(args, "-hacsClothParts");
            if (at < 0 || at + 1 >= args.Length) return false;
            ClothGarment.Spec.Parts = args[at + 1] == "all" ? 1 : 0;
            return true;
        }

        /// <summary>A line in the log every so many seconds (0: none); <c>-hacsClothLog</c> sets 5.</summary>
        public static double ClothLogEvery = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? Array.Empty<string>(), "-hacsClothLog") >= 0 ? 5 : 0;

        /// <summary>The fight's own time at the frame drawn (s, with the share between two frames), set by the viewer before <see cref="Draw"/>; NaN: the frame's number times its length.</summary>
        public double FightSeconds = double.NaN;

        private static readonly int ClothOutId = Shader.PropertyToID("_ClothOut"), ClothStatId = Shader.PropertyToID("_ClothStat"), ClothShareId = Shader.PropertyToID("_ClothShare");
        private static ComputeBuffer _clothNone, _clothNoStat;

        private sealed class ClothMan
        {
            public ClothPiece Loft, Kit;
            public bool Built;
            public float Share;
            public int BreaksSeen;
            public readonly float[] Radius = new float[9];
        }

        private ClothMan[] _cloth = Array.Empty<ClothMan>();
        private readonly int[] _clothSlot = { -1, -1 };
        private readonly double[] _clothHeld = new double[2], _clothOut = new double[2], _clothWarmed = new double[2];
        private readonly bool[] _clothLeaving = new bool[2];
        private ComputeShader _clothCs;
        private bool _clothAsked, _clothHeard;
        private double _clothAt = double.NaN, _clothLogged, _clothSaid;
        private string _clothSays = "";
        private CustomSampler _clothSampler;
        private Recorder _clothRecorder;

        /// <summary>The last frame's: milliseconds of the processor spent stepping the cloth, of the graphics card (0 where it is not told), dispatches, points, men.</summary>
        public double ClothCpuMs, ClothGpuMs;
        public int ClothDispatches, ClothPoints, ClothMen, ClothTicks;
        /// <summary>The same of the last frame in which the cloth stepped (a paused frame only skins and checks), and the most since the men were made.</summary>
        public double ClothStepGpuMs, ClothStepCpuMs, ClothMostGpuMs, ClothMostCpuMs;
        public int ClothStepDispatches, ClothStepTicks, ClothMostDispatches;

        /// <summary>What the shaders read where nobody's cloth is bound: nothing, and no share of it.</summary>
        private static void ClothGlobals()
        {
            if (_clothNone != null && _clothNone.IsValid()) return;
            _clothNone?.Release(); _clothNoStat?.Release();
            _clothNone = new ComputeBuffer(2, 16);
            _clothNone.SetData(new Vector4[2]);
            _clothNoStat = new ComputeBuffer(4, 4);
            _clothNoStat.SetData(new uint[] { 1, 0, 0, 0 });
            Shader.SetGlobalBuffer(ClothOutId, _clothNone);
            Shader.SetGlobalBuffer(ClothStatId, _clothNoStat);
            Shader.SetGlobalFloat(ClothShareId, 0f);
        }

        private void ClothStart()
        {
            ClothGlobals();
            if (!_clothHeard && _clothCs != null) { _clothHeard = true; ClothSwitch.Changed += ClothLayAll; }
            if (_clothAsked) return;
            _clothAsked = true;
            if (!SystemInfo.supportsComputeShaders) return;
            _clothCs = Resources.Load<ComputeShader>("HacsCloth");
            if (_clothCs == null) return;
            _clothSampler = CustomSampler.Create("Hacs.Cloth", true);
            _clothRecorder = _clothSampler.GetRecorder();
            _clothRecorder.enabled = true;
            ClothSwitch.Ready = true;
            ClothSwitch.Says = () => _clothSays;
            if (!_clothHeard) { _clothHeard = true; ClothSwitch.Changed += ClothLayAll; }
        }

        private void ClothLayAll(int mode)
        {
            foreach (ClothMan man in _cloth) { man?.Loft?.Lay(); man?.Kit?.Lay(); }
        }

        /// <summary>Every man's cloth made again from its record at the next frame (a figure of <see cref="ClothGarment.Spec"/> was changed).</summary>
        public void ClothRemake() => ClothForget();

        /// <summary>The men are made anew (<see cref="Build"/>): their cloth with them.</summary>
        private void ClothForget()
        {
            foreach (ClothMan man in _cloth) { man?.Loft?.Dispose(); man?.Kit?.Dispose(); }
            _cloth = new ClothMan[_men.Length];
            _clothSlot[0] = _clothSlot[1] = -1;
            _clothAt = double.NaN;
        }

        private void ClothRelease()
        {
            foreach (ClothMan man in _cloth) { man?.Loft?.Dispose(); man?.Kit?.Dispose(); }
            _cloth = Array.Empty<ClothMan>();
            // (the next renderer makes them again: ClothGlobals)
            _clothNone?.Release(); _clothNoStat?.Release();
            _clothNone = _clothNoStat = null;
            if (_clothHeard) { ClothSwitch.Changed -= ClothLayAll; _clothHeard = false; }
            _clothSlot[0] = _clothSlot[1] = -1;
        }

        /// <summary>Whether a man is drawn in a body whose cloth can be simulated: a mesh of his own (a lead's loft), or a kit at its near level.</summary>
        private bool ClothCan(int i)
        {
            Man man = _men[i];
            if (man == null || _culled[i] || man.Tiny || man.Draw.Far || man.Machine != MachineKind.None) return false;
            if (i < _cloth.Length && _cloth[i] != null && _cloth[i].Built && _cloth[i].Loft == null && _cloth[i].Kit == null) return false;
            return man.Armour != null && !man.Crowd || ClothKits && man.Kit != null && (!man.Crowd || man.Kit.Level == KitLevels.Near);
        }

        /// <summary>Whether a man has one of the slots: his kit is then drawn at its near level however small he is in the view (his cloth's points are that level's).</summary>
        private bool ClothHas(int i) => i == _clothSlot[0] || i == _clothSlot[1];

        /// <summary>A frame: who has the slots, their cloth stepped by the fight's time since the last, their shares moved. After the bones are in their buffer.</summary>
        private void ClothFrame(IFrameSource source, FrameBuffer frame, Vector3 eye)
        {
            ClothCpuMs = 0;
            ClothDispatches = ClothPoints = ClothMen = ClothTicks = 0;
            // (no graphics device: nothing is drawn, and there is no buffer to make)
            if (_bones == null) return;
            ClothStart();
            if (_clothCs == null) return;
            if (_cloth.Length != _men.Length) ClothForget();
            double now = double.IsNaN(FightSeconds) ? frame.Frame * _frameSeconds : FightSeconds;
            double dt = double.IsNaN(_clothAt) ? 0 : now - _clothAt;
            _clothAt = now;
            double real = Math.Min(0.1, Math.Max(0, Time.deltaTime));
            int mode = ClothSwitch.On ? ClothSwitch.Mode : 0;

            // ---- who should have a slot: the man played, the man he is locked on, then the nearest
            int first = -1, second = -1;
            double firstScore = 0, secondScore = 0;
            if (mode > 0)
                for (int i = 0; i < _men.Length; i++)
                {
                    if (!ClothCan(i)) continue;
                    double score = i == _played ? 1e9 : i == _lockedOn ? 1e8 : 1e4 / (1 + (_posed.Particle(i, P.Pelvis) - eye).magnitude);
                    // (a man who has a slot keeps it against one little better)
                    if (i == _clothSlot[0] || i == _clothSlot[1]) score *= 1.5;
                    if (score > firstScore) { second = first; secondScore = firstScore; first = i; firstScore = score; }
                    else if (score > secondScore) { second = i; secondScore = score; }
                }
            if (mode < 2) second = -1;
            for (int s = 0; s < 2; s++)
            {
                int i = _clothSlot[s];
                if (i < 0) continue;
                _clothHeld[s] += real;
                bool wanted = mode > 0 && (i == first || i == second) && i < _men.Length && ClothCan(i);
                _clothOut[s] = wanted ? 0 : _clothOut[s] + real;
                // (the mode turned off, or the man gone: at once; another the better choice: once he has been for a while, and this one has had his time)
                if (mode == 0 || i >= _men.Length || !ClothCan(i) || !wanted && _clothOut[s] >= ClothChallenge && _clothHeld[s] >= ClothHold) _clothLeaving[s] = true;
                else if (wanted) _clothLeaving[s] = false;
            }
            for (int pick = 0; pick < 2; pick++)
            {
                int i = pick == 0 ? first : second;
                if (i < 0 || i == _clothSlot[0] || i == _clothSlot[1]) continue;
                int s = _clothSlot[0] < 0 ? 0 : _clothSlot[1] < 0 ? 1 : -1;
                if (s < 0) continue;
                if (!ClothMake(source, i)) continue;
                _clothSlot[s] = i;
                _clothHeld[s] = _clothOut[s] = _clothWarmed[s] = 0;
                _clothLeaving[s] = false;
                _cloth[i].Share = 0;
                _cloth[i].Loft?.Lay();
                _cloth[i].Kit?.Lay();
            }

            // ---- their cloth stepped
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            _clothSampler.Begin();
            var wind = new Vector4((float)ClothWind.AirX * ClothPiece.Spec.Wind, 0f, (float)-ClothWind.AirZ * ClothPiece.Spec.Wind, 0f);
            for (int s = 0; s < 2; s++)
            {
                int i = _clothSlot[s];
                if (i < 0) continue;
                ClothMan cloth = _cloth[i];
                Man man = _men[i];
                bool there = i < _men.Length && man != null && !_culled[i];
                // (a point broke: the shader drew the body's own cloth from that frame; laid anew, it comes back as it first came, unseen a moment and then faded in)
                int breaks = (cloth.Loft != null ? cloth.Loft.Breaks : 0) + (cloth.Kit != null ? cloth.Kit.Breaks : 0);
                if (breaks != cloth.BreaksSeen) { cloth.BreaksSeen = breaks; cloth.Share = 0; _clothWarmed[s] = 0; }
                _clothWarmed[s] += Math.Max(0, Math.Min(dt, 0.05));
                bool settled = (cloth.Loft == null || cloth.Loft.Settled) && (cloth.Kit == null || man?.Kit == null || man.Kit.Level != KitLevels.Near || cloth.Kit.Settled);
                float to = !_clothLeaving[s] && there && settled && _clothWarmed[s] >= ClothWarm ? 1f : 0f;
                if (!settled) cloth.Share = 0;
                cloth.Share = Mathf.MoveTowards(cloth.Share, to, (float)(real / ClothFade));
                if (_clothLeaving[s] && cloth.Share <= 0f || !there && _clothLeaving[s])
                {
                    cloth.Share = 0;
                    _clothSlot[s] = -1;
                    continue;
                }
                if (!there) continue;
                float ground = (float)Math.Max(-1e4, GroundUnder(man, frame, i));
                if (cloth.Loft != null)
                {
                    ClothCapsules(man, cloth, cloth.Loft);
                    cloth.Loft.Step(_bones, man.Block * 3, dt, now, ground, wind);
                    ClothDispatches += cloth.Loft.Dispatches;
                    ClothTicks = Math.Max(ClothTicks, cloth.Loft.Ticks);
                    ClothPoints += cloth.Loft.Garment.Count;
                }
                if (cloth.Kit != null && man.Kit != null && man.Kit.Level == KitLevels.Near)
                {
                    ClothCapsules(man, cloth, cloth.Kit);
                    cloth.Kit.Step(_bones, (man.Kit.At + KitHeader) * 3, dt, now, ground, wind);
                    ClothDispatches += cloth.Kit.Dispatches;
                    ClothTicks = Math.Max(ClothTicks, cloth.Kit.Ticks);
                    ClothPoints += cloth.Kit.Garment.Count;
                }
                ClothMen++;
            }
            _clothSampler.End();
            ClothCpuMs = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            ClothGpuMs = _clothRecorder.gpuElapsedNanoseconds * 1e-6;
            if (ClothTicks > 0)
            {
                ClothStepGpuMs = ClothGpuMs; ClothStepCpuMs = ClothCpuMs; ClothStepDispatches = ClothDispatches; ClothStepTicks = ClothTicks;
                ClothMostGpuMs = Math.Max(ClothMostGpuMs, ClothGpuMs); ClothMostCpuMs = Math.Max(ClothMostCpuMs, ClothCpuMs); ClothMostDispatches = Math.Max(ClothMostDispatches, ClothDispatches);
            }
            ClothTell(real);
        }

        /// <summary>The man's cloth made, once: the garments of his lofted mesh and of his kit that hang loose. False where he has none.</summary>
        private bool ClothMake(IFrameSource source, int i)
        {
            ClothMan cloth = _cloth[i] ??= new ClothMan();
            if (cloth.Built) return cloth.Loft != null || cloth.Kit != null;
            cloth.Built = true;
            Man man = _men[i];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            BodyRecord body = source.Fighter(i).Body;
            for (int segment = 0; segment < 9; segment++) cloth.Radius[segment] = body != null ? (float)body.SkinRadius(segment) : segment == 0 ? 0.15f : segment < 5 ? 0.045f : 0.07f;
            string name = source.Fighter(i).Name;
            if (man.Armour != null && !man.Crowd)
            {
                FitFinal f = man.Armour.Paint.Final;
                ClothGarment garment = f.Sway == null ? null : ClothGarment.Of(ClothLoft(f, name + " (loft)"));
                if (garment != null) cloth.Loft = new ClothPiece(_clothCs, garment, f.Vertices);
                Debug.Log("[cloth] " + (garment != null ? garment.Says() : name + " (loft): nothing hangs loose"));
            }
            if (ClothKits && man.Kit != null)
            {
                KitFile file = man.Kit.Set.Levels[KitLevels.Near].File;
                ClothGarment garment = ClothGarment.Of(ClothInputs.OfKit(file, man.HeightM, name + " (kit " + file.Kit + ")"));
                if (garment != null) cloth.Kit = new ClothPiece(_clothCs, garment, file.Vertices);
                Debug.Log("[cloth] " + (garment != null ? garment.Says() : name + " (kit " + file.Kit + "): nothing hangs loose"));
            }
            Debug.Log("[cloth] " + name + " made in " + clock.ElapsedMilliseconds + " ms");
            return cloth.Loft != null || cloth.Kit != null;
        }

        private static ClothInput ClothLoft(FitFinal f, string name)
        {
            return new ClothInput { Lower = ClothInputs.LowerOfRig(), Name = name, Vertices = f.Vertices, Indices = f.Indices, SkinIndex = f.SkinIndex, SkinWeight = f.SkinWeight, Loose = f.Sway, Positions = ClothInputs.Mirrored(f.Positions), Normals = ClothInputs.Mirrored(f.Normals) };
        }

        /// <summary>The body under the cloth as capsules, from his bones as posed (Unity's axes) and his own record's radii: hips, trunk, shoulders, arms, legs, feet.</summary>
        /// <summary>How far down the shin its capsule goes.</summary>
        public const double ShinShare = 0.78;

        private static void ClothCapsules(Man man, ClothMan cloth, ClothPiece piece)
        {
            BoneFrame[] f = man.Frames;
            float[] r = cloth.Radius;
            int n = 0;
            void Add(in D3 a, in D3 b, float ra, float rb)
            {
                piece.CapA[n] = new Vector4((float)a.X, (float)a.Y, (float)-a.Z, ra);
                piece.CapB[n] = new Vector4((float)b.X, (float)b.Y, (float)-b.Z, rb);
                n++;
            }
            float trunk = r[BodyRecord.TrunkSegment], thigh = (r[BodyRecord.LThighSegment] + r[BodyRecord.RThighSegment]) / 2, arm = (r[BodyRecord.LUpperArmSegment] + r[BodyRecord.RUpperArmSegment]) / 2;
            Add(f[Rig.LThigh].Origin, f[Rig.RThigh].Origin, thigh * 1.05f, thigh * 1.05f);
            Add(f[Rig.Spine].Origin, f[Rig.Chest].End, trunk * 0.8f, trunk * 0.8f);
            Add(f[Rig.LUpperArm].Origin, f[Rig.RUpperArm].Origin, arm * 1.2f, arm * 1.2f);
            Add(f[Rig.LUpperArm].Origin, f[Rig.LUpperArm].End, r[BodyRecord.LUpperArmSegment] * 1.05f, r[BodyRecord.LUpperArmSegment] * 0.9f);
            Add(f[Rig.RUpperArm].Origin, f[Rig.RUpperArm].End, r[BodyRecord.RUpperArmSegment] * 1.05f, r[BodyRecord.RUpperArmSegment] * 0.9f);
            Add(f[Rig.LForearm].Origin, f[Rig.LForearm].End, r[BodyRecord.LForearmSegment], r[BodyRecord.LForearmSegment] * 0.72f);
            Add(f[Rig.RForearm].Origin, f[Rig.RForearm].End, r[BodyRecord.RForearmSegment], r[BodyRecord.RForearmSegment] * 0.72f);
            Add(f[Rig.LThigh].Origin, f[Rig.LThigh].End, r[BodyRecord.LThighSegment], r[BodyRecord.LThighSegment] * 0.74f);
            Add(f[Rig.RThigh].Origin, f[Rig.RThigh].End, r[BodyRecord.RThighSegment], r[BodyRecord.RThighSegment] * 0.74f);
            // (the shin's stops a hand above the ankle and the foot has none: a hem falls over the foot, it does not stand on it)
            Add(f[Rig.LShin].Origin, D3.Add(f[Rig.LShin].Origin, D3.Scale(D3.Sub(f[Rig.LShin].End, f[Rig.LShin].Origin), ShinShare)), r[BodyRecord.LShankSegment] * 1.05f, r[BodyRecord.LShankSegment] * 0.72f);
            Add(f[Rig.RShin].Origin, D3.Add(f[Rig.RShin].Origin, D3.Scale(D3.Sub(f[Rig.RShin].End, f[Rig.RShin].Origin), ShinShare)), r[BodyRecord.RShankSegment] * 1.05f, r[BodyRecord.RShankSegment] * 0.72f);
            piece.Caps = n;
        }

        /// <summary>The body's own cloth for whoever is drawn next with this block: no share of anybody's simulated cloth.</summary>
        private static void ClothNone(MaterialPropertyBlock block)
        {
            block.SetFloat(ClothShareId, 0f);
            if (_clothNone == null) return;
            block.SetBuffer(ClothOutId, _clothNone);
            block.SetBuffer(ClothStatId, _clothNoStat);
        }

        /// <summary>Man <paramref name="i"/>'s simulated cloth for the draw of his lofted mesh (<paramref name="kit"/>: of his kit); false, and nothing set, where he has none in a slot.</summary>
        private bool ClothBind(MaterialPropertyBlock block, int i, bool kit)
        {
            if (!ClothShown || i >= _cloth.Length || _cloth[i] == null || _cloth[i].Share <= 0f || i != _clothSlot[0] && i != _clothSlot[1]) return false;
            ClothPiece piece = kit ? _cloth[i].Kit : _cloth[i].Loft;
            if (piece == null) return false;
            block.SetFloat(ClothShareId, _cloth[i].Share);
            block.SetBuffer(ClothOutId, piece.Out);
            block.SetBuffer(ClothStatId, piece.Stat);
            return true;
        }

        /// <summary>The label's line once a second, and the log's every <see cref="ClothLogEvery"/>.</summary>
        private void ClothTell(double real)
        {
            _clothSaid += real;
            _clothLogged += real;
            bool log = ClothLogEvery > 0 && _clothLogged >= ClothLogEvery;
            if (_clothSaid < 1 && !log) return;
            _clothSaid = 0;
            int broken = 0, inside = 0, breaks = 0, whole = 0;
            for (int s = 0; s < 2; s++)
            {
                if (_clothSlot[s] < 0) continue;
                ClothMan cloth = _cloth[_clothSlot[s]];
                foreach (ClothPiece piece in new[] { cloth.Loft, cloth.Kit })
                {
                    if (piece == null) continue;
                    broken += piece.Broken; inside += piece.Inside; breaks += piece.Breaks; whole += piece.Whole;
                }
            }
            _clothSays = ClothMen == 0 ? "today's cloth" : string.Format(CultureInfo.InvariantCulture, "{0} {1}, {2:F2} ms gpu", ClothMen, ClothMen == 1 ? "man" : "men", ClothGpuMs);
            if (!log) return;
            _clothLogged = 0;
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "[cloth] mode {0}, {1} men, {2} points, {3} steps of 1/{12:F0} s x {4} passes, {5} dispatches, gpu {6:F3} ms, cpu {7:F3} ms, in the body {8} of {9} points, broken now {10} (not a number or flown off), laid anew {11} times",
                ClothSwitch.Mode, ClothMen, ClothPoints, ClothTicks, ClothPiece.Spec.Passes, ClothDispatches, ClothGpuMs, ClothCpuMs, inside, whole, broken, breaks, 1f / ClothPiece.Spec.Tick));
        }

        /// <summary>What the cloth is doing now, for a check from outside (Showcase/ClothCheck.cs).</summary>
        public string ClothReport()
        {
            var text = new System.Text.StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture, "mode {0} (ready {1}), {2} men, {3} points, {4} dispatches, gpu {5:F3} ms, cpu {6:F3} ms", ClothSwitch.Mode, ClothSwitch.Ready, ClothMen, ClothPoints, ClothDispatches, ClothGpuMs, ClothCpuMs);
            text.AppendFormat(CultureInfo.InvariantCulture, "\n  last stepping frame: {0} steps, {1} dispatches, gpu {2:F3} ms, cpu {3:F3} ms; most: {4} dispatches, gpu {5:F3} ms, cpu {6:F3} ms", ClothStepTicks, ClothStepDispatches, ClothStepGpuMs, ClothStepCpuMs, ClothMostDispatches, ClothMostGpuMs, ClothMostCpuMs);
            for (int s = 0; s < 2; s++)
            {
                int i = _clothSlot[s];
                if (i < 0) continue;
                ClothMan cloth = _cloth[i];
                Vector3 at = _posed != null ? _posed.Particle(i, P.Pelvis) : Vector3.zero;
                text.AppendFormat(CultureInfo.InvariantCulture, "\n  slot {0}: man {1} at ({5:F2}, {6:F2}, {7:F2}), share {2:F2}, held {3:F1} s{4}", s, i, cloth.Share, _clothHeld[s], _clothLeaving[s] ? ", leaving" : "", at.x, at.y, at.z);
                foreach (ClothPiece piece in new[] { cloth.Loft, cloth.Kit })
                    if (piece != null) text.AppendFormat(CultureInfo.InvariantCulture, "\n    {0}\n    in the body {1} of {2}, on it {3}, broken {4}, laid anew {5} times, capsules {6}", piece.Garment.Says(), piece.Inside, piece.Whole, piece.Touching, piece.Broken, piece.Breaks, piece.Caps);
            }
            return text.ToString();
        }
    }
}
