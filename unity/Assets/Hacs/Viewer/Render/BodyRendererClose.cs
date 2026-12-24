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
    /// close body is built at the load beside its crowd one (<see cref="Work(DressGroup)"/>), over the same body and the same bones, so a man changes from one to the other by the mesh alone, with
    /// the two fading into each other on the way; nothing is made when the camera moves, and nothing is allocated a frame.
    /// </summary>
    public sealed partial class BodyRenderer
    {
        /// <summary>How many crowd men at most are drawn close, <c>-hacsClose N</c> (0: none, and no close body is built), and from how tall on the screen (px), <c>-hacsClosePx PX</c>.</summary>
        public static int CloseMost = (int)CloseAsked("-hacsClose", CloseMen.UsualMost);
        public static double ClosePx = CloseAsked("-hacsClosePx", CloseMen.UsualPx);
        /// <summary>The phone's tier: no close men there.</summary>
        public static bool Phone = Application.isMobilePlatform;
        public static bool CloseOn => CloseMost > 0 && !Phone;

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

        /// <summary>The close body crowd man <paramref name="i"/>'s hands meet, his outfit's: as built (kept until <see cref="CloseFitted"/>), its body, rig and bones at rest, and which outfit; false: none.</summary>
        public bool CloseBody(int i, out FitFinal built, out BodyRecord body, out BaseRig rig, out BoneFrame[] bind, out int outfit)
        {
            built = null; body = null; rig = null; bind = null; outfit = -1;
            if (!Lofted(i) || _men[i].DressGroup < 0) return false;
            DressGroup g = _groups[outfit = _men[i].DressGroup];
            built = g.CloseBuilt; body = g.Body; rig = g.Rig; bind = g.BindFrames;
            return built != null;
        }

        /// <summary>The hands are fitted: the close bodies' arrays let go (their meshes are made).</summary>
        public void CloseFitted() { foreach (DressGroup g in _groups) g.CloseBuilt = null; }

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
            _close.Px = ClosePx;
            _close.Begin();
            if (_close.Most == 0) return;
            for (int i = 0; i < _men.Length; i++)
            {
                Man man = _men[i];
                if (man == null || man.DressGroup < 0 || _groups[man.DressGroup].Close == null) continue;
                Vector3 pelvis = frame.Particle(i, P.Pelvis);
                double px = i == _played || i == _lockedOn ? CloseMen.Always : CrowdLod.ScreenPx(scale, man.HeightM, (pelvis - eye).magnitude);
                if (px < ClosePx * (1 - CloseMen.Hysteresis) || !InView(pelvis, (float)CrowdLod.CullRadius)) continue;
                _close.Add(i, px);
            }
        }

        /// <summary>The man played, and the man he is locked on (the packet says only where that one stands).</summary>
        private void Named(IFrameSource source, FrameBuffer frame)
        {
            LivePlayer me = (source as LiveJsFrames)?.Player;
            _played = me != null && me.Fighter < _men.Length ? me.Fighter : -1;
            if (_played < 0 || !me.HasFoe || !me.Is(LivePlayer.Locked)) { _lockedOn = -1; return; }
            var foe = new Vector3((float)me.FoeX, (float)me.FoeY, -(float)me.FoeZ);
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
            // (the load's warm frames draw every close man part faded, so the fade's shaders are made then)
            man.CloseShare = WarmRender.Warming ? close ? 0.5f : 0f : CloseHeld >= 0 && close ? CloseHeld : CloseMen.Faded(man.CloseShare, close, _cut || man.Stale, _fadeSeconds);
            if (man.CloseShare <= 0) return;
            man.Draw.Far = false;
            _closeDrawn.Add(i);
        }

        /// <summary>The close men's bodies: those of an outfit and paint whole in one call a part, and each man fading both ways, alone.</summary>
        private void DrawClose()
        {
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
