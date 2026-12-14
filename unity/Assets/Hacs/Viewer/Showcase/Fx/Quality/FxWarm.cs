using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Lane 5, round 5: the shaders and the GPU's pipeline states the battle view draws, made at load instead of the first frame that draws them (the first
    /// pool, the first wound: about 9 ms once a run on the Mac, a cost an IL2CPP device pays too). Recorded from a Colosseum and a sarhu60 run by the editor's
    /// FxWarmRecord into Resources/FxWarm: a ShaderVariantCollection (the variants) and a GraphicsStateCollection (the pipeline states, for the device it was
    /// traced on). <see cref="Begin"/> warms both when the showcase is built; <see cref="Ready"/> when the states are made.
    /// </summary>
    public static class FxWarm
    {
        public const string Folder = "FxWarm";
        public const string VariantsName = "fx-variants";
        /// <summary>The states' file for a device (pipeline states are the device's own): fx-states-Metal and so on.</summary>
        public static string StatesName(GraphicsDeviceType device) => "fx-states-" + device;

        /// <summary>Off: nothing warmed (FxBench's "-nowarm", the before).</summary>
        public static bool On = true;
        public static int Variants { get; private set; }
        public static int States { get; private set; }
        private static GraphicsStateCollection _states;
        private static bool _begun;

        public static bool Ready => _states == null || _states.isWarmedUp;

        public static void Begin()
        {
            if (!On || _begun) return;
            _begun = true;
            var variants = Resources.Load<ShaderVariantCollection>(Folder + "/" + VariantsName);
            if (variants != null) { variants.WarmUp(); Variants = variants.variantCount; }
            _states = Resources.Load<GraphicsStateCollection>(Folder + "/" + StatesName(SystemInfo.graphicsDeviceType));
            if (_states != null && _states.graphicsDeviceType == SystemInfo.graphicsDeviceType)
            {
                _states.WarmUp(default);
                States = _states.totalGraphicsStateCount;
            }
            else _states = null;
        }
    }
}
