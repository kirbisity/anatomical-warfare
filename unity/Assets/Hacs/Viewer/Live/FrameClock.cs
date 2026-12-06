using System;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A frame's two edges in Play (slice LS2, for the editor's live recorder and bench): <see cref="Started"/> before any other script's Update (the
    /// live watch's and the viewer's), <see cref="Drawn"/> in LateUpdate, when the viewer has drawn the frame (its draws are queued for this frame's
    /// render: a camera rendered here has the men in it).
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class FrameClock : MonoBehaviour
    {
        public static event Action Started, Drawn;

        private void Update() => Started?.Invoke();
        private void LateUpdate() => Drawn?.Invoke();
    }
}
