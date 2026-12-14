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
        /// <summary>The states' file for a graphics API and a kind of device (pipeline states are the GPU's own; a Mac and an iPhone are both Metal):
        /// fx-states-Metal-mac, fx-states-Metal-ios and so on.</summary>
        public static string StatesName(GraphicsDeviceType device, RuntimePlatform platform) => "fx-states-" + device + "-" + KindOf(platform);
        public static string StatesName() => StatesName(SystemInfo.graphicsDeviceType, Application.platform);

        public static string KindOf(RuntimePlatform platform)
        {
            switch (platform)
            {
                case RuntimePlatform.IPhonePlayer: return "ios";
                case RuntimePlatform.Android: return "android";
                case RuntimePlatform.OSXEditor: case RuntimePlatform.OSXPlayer: return "mac";
                case RuntimePlatform.WindowsEditor: case RuntimePlatform.WindowsPlayer: return "windows";
                default: return platform.ToString().ToLowerInvariant();
            }
        }

        /// <summary>
        /// Round 6: "-fxWarmTrace" on the command line (on an iPhone, Xcode's scheme: Arguments Passed On Launch) traces the pipeline states the game makes
        /// and writes them, when the app loses focus (goes to the background) or quits, to the app's documents as <see cref="StatesName()"/>.graphicsstate:
        /// the device's own file, copied into Resources/FxWarm.
        /// </summary>
        public static bool Tracing => _trace != null;
        private static GraphicsStateCollection _trace;

        /// <summary>Off: nothing warmed (FxBench's "-nowarm", the before).</summary>
        public static bool On = true;
        public static int Variants { get; private set; }
        public static int States { get; private set; }
        private static GraphicsStateCollection _states;
        private static bool _begun;

        public static bool Ready => _states == null || _states.isWarmedUp;

        public static void Begin()
        {
            if (_trace == null && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fxWarmTrace") >= 0) BeginTrace();
            if (!On || _begun) return;
            _begun = true;
            var variants = Resources.Load<ShaderVariantCollection>(Folder + "/" + VariantsName);
            if (variants != null) { variants.WarmUp(); Variants = variants.variantCount; }
            _states = Resources.Load<GraphicsStateCollection>(Folder + "/" + StatesName());
            if (_states != null && _states.graphicsDeviceType == SystemInfo.graphicsDeviceType)
            {
                _states.WarmUp(default);
                States = _states.totalGraphicsStateCount;
            }
            else _states = null;
        }
    
        private static void BeginTrace()
        {
            _trace = new GraphicsStateCollection();
            _trace.BeginTrace();
            Application.focusChanged += focused => { if (!focused) SaveTrace(); };
            Application.quitting += SaveTrace;
            Debug.Log("[fxwarm] tracing the pipeline states for " + StatesName());
        }

        private static void SaveTrace()
        {
            if (_trace == null) return;
            string path = System.IO.Path.Combine(Application.persistentDataPath, StatesName() + ".graphicsstate");
            _trace.SaveToFile(path);
            Debug.Log($"[fxwarm] saved {_trace.totalGraphicsStateCount} pipeline states to {path}");
        }
    }
}
