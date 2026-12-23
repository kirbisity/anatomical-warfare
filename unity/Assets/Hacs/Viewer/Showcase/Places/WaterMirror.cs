using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (final, the canal town) A water that mirrors the frame (Water.shader _Mirror) needs the camera's opaque colour kept, which no other scene pays for: while one stands, every
    /// game camera that draws is asked for it and the shader is told so (_HacsMirror); when it goes they are as they were. On the water's own object, so it lives and dies with it.
    /// </summary>
    public sealed class WaterMirror : MonoBehaviour
    {
        /// <summary>The mirror wanted at all (a knob, and a low tier's off switch): off, the water keeps the probe's sky.</summary>
        public static bool Wanted = true;

        private static readonly int Id = Shader.PropertyToID("_HacsMirror");
        private readonly Dictionary<UniversalAdditionalCameraData, CameraOverrideOption> _asked = new Dictionary<UniversalAdditionalCameraData, CameraOverrideOption>();

        private void OnEnable() { RenderPipelineManager.beginCameraRendering += Ask; }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Ask;
            foreach (KeyValuePair<UniversalAdditionalCameraData, CameraOverrideOption> was in _asked) if (was.Key != null) was.Key.requiresColorOption = was.Value;
            _asked.Clear();
            Shader.SetGlobalFloat(Id, 0f);
        }

        private void Ask(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || !camera.TryGetComponent(out UniversalAdditionalCameraData data)) return;
            bool on = Wanted && data.renderType == CameraRenderType.Base;
            if (on && !_asked.ContainsKey(data)) { _asked[data] = data.requiresColorOption; data.requiresColorOption = CameraOverrideOption.On; }
            if (!on && _asked.TryGetValue(data, out CameraOverrideOption was)) { data.requiresColorOption = was; _asked.Remove(data); }
            Shader.SetGlobalFloat(Id, on && data.requiresColorTexture ? 1f : 0f);
        }
    }
}
