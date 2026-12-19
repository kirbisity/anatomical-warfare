using System;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// (round 35, the long frames' rest: the hub's D3D12 probe put them in GfxDeviceD3D12.ReserveScratchMemory, 14-37 ms inside the culling, the device's
    /// scratch and upload heaps grown in the battle as more men come into view) A live battle's first frames drawn from where the whole army is seen,
    /// before the player sees one: the army from afar (every man far or tiny), from half as far, and from among its middle (the near ones), two frames
    /// each, into a texture of the screen's size, so the culling's, the draws' and the constant buffers' heaps reach the army's size at the load. The
    /// camera is put back where the rig and the director put it at the next frame. Off with <c>-noWarmRender</c>.
    /// </summary>
    public sealed class WarmRender
    {
        public static readonly bool Off = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-noWarmRender") >= 0;

        /// <summary>The frames drawn: each pose twice (a man's lazy parts are made at his first draw and drawn at the next).</summary>
        public const int Frames = 6;

        private int _frame = -1;
        private bool _done;
        private RenderTexture _target, _was;
        private Vector3[] _from, _at;
        private readonly Stopwatch _clock = new Stopwatch();

        /// <summary>(round 36) Whether this frame is a warm one, and a point in its view: the effects that first draw in the fight (the blood's drops and
        /// decals) draw there once too, so their first-time shader variants are made at the load (a cold driver's cache: 30-240 ms in the fight).</summary>
        public static bool Warming { get; private set; }
        public static Vector3 WarmAt { get; private set; }

        /// <summary>The warm frames' wall time (ms) and what was counted at each pose, once done.</summary>
        public double Ms { get; private set; }
        public bool Done => _done;

        /// <summary>Each frame, after the camera is placed and before anything is drawn: a warm frame's pose, or the camera given back after the last.</summary>
        public void Place(BattleViewer viewer, IFrameSource source, FrameBuffer frame)
        {
            RenderProbe.Viewer = viewer;
            if (_done || Off) return;
            Camera camera = viewer.ViewCamera;
            if (camera == null || source == null || !source.Live || source.FrameCount <= 0 || frame == null || source.FighterCount == 0) return;
            if (_frame < 0) Start(camera, source, frame);
            if (_frame >= Frames)
            {
                Warming = false;
                camera.targetTexture = _was;
                if (_target != null) { _target.Release(); UnityEngine.Object.Destroy(_target); _target = null; }
                _done = true;
                _clock.Stop();
                Ms = _clock.Elapsed.TotalMilliseconds;
                Debug.Log("[warm render] " + Frames + " frames from 3 poses, " + Ms.ToString("F0", System.Globalization.CultureInfo.InvariantCulture) + " ms" + (RenderProbe.On ? "; " + RenderProbe.Counts(viewer) : ""));
                return;
            }
            if (_frame > 0 && RenderProbe.On) Debug.Log("[warm render] pose " + ((_frame - 1) / 2) + ", frame " + ((_frame - 1) % 2) + ": " + RenderProbe.Counts(viewer));
            int pose = _frame / 2;
            camera.transform.position = _from[pose];
            camera.transform.rotation = Quaternion.LookRotation(_at[pose] - _from[pose], Vector3.up);
            camera.targetTexture = _target;
            _frame++;
            Warming = true;
        }

        private void Start(Camera camera, IFrameSource source, FrameBuffer frame)
        {
            _clock.Start();
            _frame = 0;
            _was = camera.targetTexture;
            int w = _was != null ? _was.width : Math.Max(64, Screen.width), h = _was != null ? _was.height : Math.Max(64, Screen.height);
            _target = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "Hacs warm render" };
            int men = source.FighterCount;
            Vector3 centre = Vector3.zero;
            for (int i = 0; i < men; i++) centre += frame.Particle(i, Hacs.Sim.P.Pelvis);
            centre /= men;
            float reach = 1f;
            for (int i = 0; i < men; i++)
            {
                Vector3 d = frame.Particle(i, Hacs.Sim.P.Pelvis) - centre;
                d.y = 0;
                reach = Mathf.Max(reach, d.magnitude);
            }
            // (from behind where the camera looks now, along the ground)
            Vector3 back = -camera.transform.forward;
            back.y = 0;
            if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
            back.Normalize();
            float far = reach / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            _from = new[] { centre + back * far + Vector3.up * far * 0.45f, centre + back * far * 0.4f + Vector3.up * far * 0.18f, centre + back * 6f + Vector3.up * 2.2f };
            _at = new[] { centre, centre, centre + Vector3.up * 1.2f };
            WarmAt = centre;
        }
    }
}
