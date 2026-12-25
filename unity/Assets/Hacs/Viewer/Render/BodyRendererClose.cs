using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer
{
    /// <summary>
    /// The crowd's close men (<see cref="CloseMen"/>): the tallest on the screen, the man played and the man he is locked on, each drawn in his outfit's loft at a lead's own detail. An outfit's
    /// close body is built when a man of it first comes near (<see cref="CloseAhead"/>), on a worker while the battle runs on the crowd's body, over the same body and the same bones, so a man changes
    /// from one to the other by the mesh alone, with the two fading into each other on the way. An outfit none of whose men comes near costs nothing.
    /// </summary>
    public sealed partial class BodyRenderer
    {
        /// <summary>How many crowd men at most are drawn close, <c>-hacsClose N</c> (0: none, and no close body is built), and from how tall on the screen (px), <c>-hacsClosePx PX</c>.</summary>
        public static int CloseMost = (int)CloseAsked("-hacsClose", CloseMen.UsualMost);
        public static double ClosePx = CloseAsked("-hacsClosePx", CloseMen.UsualPx);
        /// <summary>And no farther off than this (m), <c>-hacsCloseNear M</c>; 0: by the height alone, which on a tall screen reaches twice as far as on the one it was set for.</summary>
        public static double CloseNear = CloseAsked("-hacsCloseNear", 0);
        /// <summary>Close men by name only, the man played and the man he is locked on, whoever else stands near: <c>-hacsCloseNamed</c>.</summary>
        public static bool CloseNamed = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsCloseNamed") >= 0;
        /// <summary>The phone's tier: no close men there.</summary>
        public static bool Phone = Application.isMobilePlatform;
        public static bool CloseOn => CloseMost > 0 && !Phone;

        private static bool CloseLofts => CloseOn && Detail != null;

        /// <summary>An outfit's close body is wanted from this share of the height its men are drawn close at: a man walking up finds it made.</summary>
        private const double CloseAhead = 0.6;
        /// <summary>Close bodies built at once.</summary>
        public static int CloseWorkers = Math.Max(1, Math.Min(2, SystemInfo.processorCount / 6));
        private int _closeRunning;

        /// <summary>What a worker makes of an outfit's close body: each paint's mesh, packed, with what its materials are chosen by; and its wrists.</summary>
        private sealed class CloseMade
        {
            public SplitMeshes.PackedSplit[] Split;
            public ArmourPaint[] Paint;
            public HandForm.WristFitResult[] Wrists;
            public double Ms;
        }

        /// <summary>Outfits wanted close and not made yet.</summary>
        public int CloseWaiting
        {
            get
            {
                int waiting = 0;
                foreach (DressGroup g in _groups) if (g.Close == null && !g.CloseFailed && (g.CloseWant > 0 || g.CloseTask != null)) waiting++;
                return waiting;
            }
        }

        /// <summary>(a proof) The close bodies made: how many outfits, their paints, a build's time on a worker and the longest of a paint on the main thread (ms).</summary>
        public string CloseSummary()
        {
            int paints = 0;
            foreach (DressGroup g in _groups) if (g.Close != null) paints += g.Close.Length;
            return string.Format(CultureInfo.InvariantCulture, "close bodies: {0} of {1} outfits, {2} paints, {3:F0} MB; build {4:F0} ms on a worker, a paint's upload {5:F1} ms at most", _closeOutfits, _groups.Count, paints, _closeBytes / 1048576.0,
                _closeOutfits > 0 ? _closeBuildMs / _closeOutfits : 0, _closeUploadMs);
        }

        private int _closeOutfits;
        /// <summary>(a proof) Close paints made into meshes so far, and what the last took of the main thread (ms).</summary>
        public int ClosePaints { get; private set; }
        public double CloseUploadLast { get; private set; }
        private long _closeBytes;
        private double _closeBuildMs, _closeUploadMs;

        /// <summary>Once a frame: one paint of a finished close body made into its mesh, and the free workers given the wanted outfits, that of the tallest man first.</summary>
        private void PumpClose()
        {
            foreach (DressGroup g in _groups)
            {
                if (g.CloseTask == null || !g.CloseTask.IsCompleted) continue;
                if (g.CloseTask.IsFaulted)
                {
                    g.CloseFailed = true;
                    g.Note = "no close body: " + g.CloseTask.Exception.GetBaseException().Message;
                    CloseEnds(g);
                    continue;
                }
                CloseMade made = g.CloseTask.Result;
                long from = System.Diagnostics.Stopwatch.GetTimestamp();
                int k = g.CloseDone++;
                g.CloseMaking ??= new Skin[made.Split.Length];
                ArmourSkin close = ArmourSkins.Make(made.Paint[k], _armourShader, SplitMeshes.Upload(made.Split[k]));
                g.CloseMaking[k] = new Skin { Near = close.Split.Mesh, Materials = close.Materials, Men = g.Variants[k].Men.ToArray(), Dress = true, Badge = BadgeOf(g.Info) };
                _closeBytes += made.Split[k].Vertices.LongLength * (System.Runtime.InteropServices.Marshal.SizeOf<SplitMeshes.PackedVertex>() + 8) + made.Split[k].Indices.LongLength * 4;
                made.Split[k] = null;
                ClosePaints++;
                CloseUploadLast = (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                _closeUploadMs = Math.Max(_closeUploadMs, CloseUploadLast);
                if (g.CloseDone < made.Split.Length) return;
                g.CloseWrists = made.Wrists;
                g.Close = g.CloseMaking;
                _closeOutfits++;
                _closeBuildMs += made.Ms;
                CloseEnds(g);
                return;
            }
            while (_closeRunning < CloseWorkers)
            {
                DressGroup next = null;
                foreach (DressGroup g in _groups)
                    if (g.CloseWant > 0 && g.Close == null && g.CloseTask == null && !g.CloseFailed && g.Skin >= 0 && (next == null || g.CloseWant > next.CloseWant)) next = g;
                if (next == null) return;
                next.CloseTask = System.Threading.Tasks.Task.Factory.StartNew(() =>
                {
                    System.Threading.Thread.CurrentThread.Priority = System.Threading.ThreadPriority.Lowest;
                    return MakeClose(next);
                }, System.Threading.CancellationToken.None, System.Threading.Tasks.TaskCreationOptions.LongRunning, System.Threading.Tasks.TaskScheduler.Default);
                _closeRunning++;
            }
        }

        private void CloseEnds(DressGroup g)
        {
            g.CloseTask = null;
            _closeRunning--;
            foreach (Variant v in g.Variants) v.Plan = null;
        }

        /// <summary>A worker's job: the outfit lofted at a lead's detail, each paint packed, and nothing else of the build kept.</summary>
        private static CloseMade MakeClose(DressGroup g)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Made[] of = Work(g, null, far: false);
            var made = new CloseMade { Split = new SplitMeshes.PackedSplit[of.Length], Paint = new ArmourPaint[of.Length], Wrists = new HandForm.WristFitResult[2] };
            for (int k = 0; k < of.Length; k++)
            {
                ArmourPaint p = of[k].Paint;
                made.Split[k] = SplitMeshes.Pack(of[k].Split, k > 0 && of[k].Split.Points == of[0].Split.Points ? made.Split[0] : null);
                made.Paint[k] = new ArmourPaint { Palette = p.Palette, Matte = p.Matte, Lacquer = p.Lacquer, Cord = p.Cord, Kind = p.Kind };
            }
            FitFinal built = of[0].Paint.Final;
            BodyRecord body = g.Body;
            D3[] joints = BaseBody.BindJointsOf(g.Rig, Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
            for (int s = 0; s < 2; s++)
            {
                int bone = s == 0 ? Rig.LForearm : Rig.RForearm;
                made.Wrists[s] = HandForm.WristFit(built.Positions, in g.BindFrames[bone], joints[s == 0 ? P.LHand : P.RHand], body.Base.WristToFist, body.HeightM / 1.8,
                    v => HandsFeetRenderer.OnBone(built.SkinIndex, built.SkinWeight, v, bone), v => built.Regions == null || built.Regions[v] == "skin");
            }
            made.Ms = clock.Elapsed.TotalMilliseconds;
            return made;
        }

        private static double CloseAsked(string name, double otherwise)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length && double.TryParse(args[at + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : otherwise;
        }

        /// <summary>(a proof) How much of every close man's close body is drawn, held there; less than none: as they fade.</summary>
        public static float CloseHeld = -1f;

        private const string FadeKeyword = "_HACS_FADE";
        /// <summary>How far (m) the eye goes in one frame when it has not moved but cut.</summary>
        private const float CutReach = 2f;

        private readonly CloseMen _close = new CloseMen();
        // (the men with any of their close body drawn this frame)
        private readonly List<int> _closeDrawn = new List<int>(2 * CloseMen.Room);
        private int _played = -1, _lockedOn = -1;
        private Vector3 _eyeWas = Vector3.positiveInfinity;
        private bool _cut;
        private double _fadeSeconds;

        /// <summary>Crowd men drawn close in the last <see cref="Draw"/>, and the calls their bodies took.</summary>
        public int CloseDrawn => _closeDrawn.Count;
        public int CloseCalls { get; private set; }

        /// <summary>Whether crowd man <paramref name="i"/> is drawn close: his hands are a lead's then.</summary>
        public bool CloseMan(int i) => CloseShareOf(i) > 0;
        /// <summary>How much of him is drawn close (0 none, 1 all).</summary>
        public float CloseShareOf(int i) => Lofted(i) && _men[i].Crowd ? _men[i].CloseShare : 0f;

        /// <summary>The close body crowd man <paramref name="i"/>'s hands meet, his outfit's: its record, its two wrists as measured, and which outfit; false: none is made.</summary>
        public bool CloseBody(int i, out BodyRecord body, out HandForm.WristFitResult[] wrists, out int outfit)
        {
            body = null; wrists = null; outfit = -1;
            if (!Lofted(i) || _men[i].DressGroup < 0) return false;
            DressGroup g = _groups[outfit = _men[i].DressGroup];
            body = g.Body; wrists = g.CloseWrists;
            return wrists != null;
        }

        /// <summary>Once a frame, before the men are chosen: who is close, and whether the camera has cut.</summary>
        private void CloseFrameBegin(IFrameSource source, FrameBuffer frame, Vector3 eye, double scale)
        {
            _closeDrawn.Clear();
            CloseCalls = 0;
            _cut = !((eye - _eyeWas).sqrMagnitude < CutReach * CutReach);
            _eyeWas = eye;
            _fadeSeconds = Time.unscaledDeltaTime;
            Named(source, frame);
            _close.Most = CloseOn ? CloseMost : 0;
            double least = CloseNear > 0 ? Math.Max(ClosePx, CrowdLod.ScreenPx(scale, 1.7, CloseNear)) : ClosePx;
            _close.Px = least;
            _close.Begin();
            if (_close.Most == 0) return;
            foreach (DressGroup g in _groups) g.CloseWant = 0;
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man == null || man.DressGroup < 0 || CloseNamed && i != _played && i != _lockedOn) continue;
                DressGroup group = _groups[man.DressGroup];
                Vector3 pelvis = frame.Particle(i, P.Pelvis);
                double px = i == _played || i == _lockedOn ? CloseMen.Always : CrowdLod.ScreenPx(scale, man.HeightM, (pelvis - eye).magnitude);
                if (group.Close == null)
                {
                    if (CloseLofts && !WarmRender.Warming && px >= least * CloseAhead && px > group.CloseWant) group.CloseWant = px;
                    continue;
                }
                if (px < least * (1 - CloseMen.Hysteresis) || !InView(pelvis, (float)CrowdLod.CullRadius)) continue;
                _close.Add(i, px);
            }
            if (CloseLofts) PumpClose();
        }

        /// <summary>The man played, and the man he is locked on (the packet says only where that one stands).</summary>
        private void Named(IFrameSource source, FrameBuffer frame)
        {
            LivePlayer me = (source as LiveJsFrames)?.Player;
            _played = me != null && me.Fighter < _men.Length ? me.Fighter : -1;
            if (_played < 0 || !me.HasFoe || !me.Is(LivePlayer.Locked)) { _lockedOn = -1; return; }
            var foe = new Vector3((float)me.FoeX, (float)me.FoeY, Hacs.Sim.SimSpace.Z((float)me.FoeZ));
            // (he is where he was a tick ago, so the man locked on keeps the name while he is about there)
            if (_lockedOn >= 0 && _lockedOn < _men.Length && (frame.Particle(_lockedOn, P.Pelvis) - foe).sqrMagnitude < 0.25f) return;
            _lockedOn = -1;
            float best = 1f;
            for (int i = 0; i < _men.Length; i++)
            {
                float off = i == _played ? 1f : (frame.Particle(i, P.Pelvis) - foe).sqrMagnitude;
                if (off < best) { best = off; _lockedOn = i; }
            }
        }

        /// <summary>How much of crowd man <paramref name="i"/>'s close body is drawn this frame.</summary>
        private void CloseStep(Man man, int i)
        {
            bool close = _close.Has(i);
            if (!close && man.CloseShare <= 0) return;
            man.CloseShare = CloseHeld >= 0 && close ? CloseHeld : CloseMen.Faded(man.CloseShare, close, _cut || man.Stale, _fadeSeconds);
            if (man.CloseShare <= 0) return;
            man.Draw.Far = false;
            _closeDrawn.Add(i);
        }

        /// <summary>The close men's bodies: those of an outfit and paint whole in one call a part, and each man fading both ways, alone.</summary>
        private void DrawClose()
        {
            // (the load's warm frames draw each outfit's crowd body part faded once, for no close body is made yet: the fade's shaders are made then)
            if (WarmRender.Warming && CloseLofts)
                foreach (DressGroup g in _groups)
                {
                    if (g.Skin < 0 || g.Men.Count == 0) continue;
                    _bases[0] = _men[g.Men[0]].Block;
                    _colours[0] = new Vector4(1, 1, 1, 0.5f);
                    DrawDress(_skins[g.Skin], 1, ShadowCastingMode.On, fading: true);
                }
            for (int a = 0; a < _closeDrawn.Count; a++)
            {
                Man man = _men[_closeDrawn[a]];
                if (!man.Dressed) continue;
                DressGroup group = _groups[man.DressGroup];
                Skin close = group.Close[man.DressLot], crowd = _skins[group.Skin + man.DressLot];
                ShadowCastingMode shadow = man.Draw.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (man.CloseShare < 1)
                {
                    _bases[0] = man.Block;
                    // (the shadow is the body's that is coming)
                    bool coming = _close.Has(_closeDrawn[a]);
                    _colours[0] = new Vector4(1, 1, 1, man.CloseShare);
                    DrawDress(close, 1, coming ? shadow : ShadowCastingMode.Off, fading: true);
                    _colours[0] = new Vector4(1, 1, 1, -man.CloseShare);
                    DrawDress(crowd, 1, coming ? ShadowCastingMode.Off : shadow, fading: true);
                    continue;
                }
                bool first = true;
                for (int b = 0; b < a && first; b++) first = !SameDress(_men[_closeDrawn[b]], man);
                if (!first) continue;
                int count = 0;
                for (int b = a; b < _closeDrawn.Count; b++)
                {
                    Man other = _men[_closeDrawn[b]];
                    if (!SameDress(other, man)) continue;
                    _bases[count] = other.Block;
                    _colours[count++] = Vector4.one;
                }
                DrawDress(close, count, shadow, fading: false);
            }
        }

        private static bool SameDress(Man a, Man b) => a.Dressed && a.CloseShare >= 1 && a.DressGroup == b.DressGroup && a.DressLot == b.DressLot;

        /// <summary>The first <paramref name="count"/> of the bases and colours drawn in a dress's own parts.</summary>
        private void DrawDress(Skin skin, int count, ShadowCastingMode shadows, bool fading)
        {
            Instances += count;
            if (_bones == null || !DrawParts.Armour) return;
            _block.SetFloatArray(BoneBaseId, _bases);
            _block.SetVectorArray(ColourId, _colours);
            _block.SetVector(BadgeId, skin.Badge);
            Still();
            if (DrawTap.Sink != null && !(fading && _colours[0].w < 0))
                for (int k = 0; k < count; k++)
                    for (int s = 0; s < skin.Materials.Length; s++) DrawTap.Sink.Skinned(skin.Near, s, _boneRows, (int)_bases[k], "armour:" + skin.Materials[s].name);
            Material[] materials = fading ? skin.Fading ??= Fades(skin.Materials) : skin.Materials;
            for (int s = 0; s < materials.Length; s++) Graphics.DrawMeshInstanced(skin.Near, s, materials[s], _identity, count, _block, shadows, true);
            Calls += materials.Length;
            CloseCalls += materials.Length;
        }

        /// <summary>No swing of its own on the next call's cloth (a crowd man's).</summary>
        private void Still()
        {
            _block.SetVectorArray(SwingId, NoSwing);
            _block.SetVectorArray(HemId, NoSwing);
            _block.SetFloat(ClockId, 0f);
            _block.SetFloat(SoftId, 0f);
            _block.SetFloat(WetId, 0f);
        }

        private static Material[] Fades(Material[] of)
        {
            var fades = new Material[of.Length];
            for (int m = 0; m < of.Length; m++) fades[m] = FadeOf(of[m]);
            return fades;
        }

        /// <summary>A copy of a material whose pixels are shared out by the instance (HacsUrp.hlsl HacsFade): a body only while it fades, so the rest keep their early depth test.</summary>
        internal static Material FadeOf(Material of)
        {
            var fade = new Material(of) { name = of.name + ", fading", hideFlags = of.hideFlags };
            fade.EnableKeyword(FadeKeyword);
            return fade;
        }
    }
}
