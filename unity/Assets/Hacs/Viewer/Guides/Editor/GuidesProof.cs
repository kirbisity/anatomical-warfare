using System;
using System.IO;
using Hacs.Game.Tutorial;
using Hacs.Menu;
using Hacs.Menu.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Hacs.Viewer.Guides.Editor
{
    /// <summary>
    /// (mac/tutorial-guides) Stills of the battle tutorial's ground guides in the live game, in a batch editor with graphics: the menu opened and Play
    /// entered, the battle part of the tutorial started as the menu starts it, its steps skipped to the fire step, and the volley loosed at once
    /// (H: Fire at will, the spearmen still far off), so the run stops on its own 'earlyFire' mistake and the range ring is drawn; that guide's still
    /// from the battle camera. Then the mistake put away, the steps skipped to the charge, and the flank road drawn (forced:
    /// riding into an unbroken line is not scripted here) and its stills. Each camera that draws to the screen draws into a target instead (a batch
    /// editor has none).
    /// <c>Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Guides.Editor.GuidesProof.Run -guidesProof DIR</c>
    /// </summary>
    [InitializeOnLoad]
    public static class GuidesProof
    {
        private const string Flag = "hacs.guides.proof", StartedKey = "hacs.guides.proof.started";
        private const string MenuScene = "Assets/Hacs/Menu/Scenes/Menu.unity";
        private static RenderTexture _target;
        private static int _phase;
        private static double _phaseAt = -1;
        private static string _log = "";
        private static bool _released;

        static GuidesProof()
        {
            if (SessionState.GetBool(Flag, false)) EditorApplication.update += Tick;
        }

        private static string Dir
        {
            get
            {
                string[] args = global::Hacs.Prefs.EditorArgs.Get();
                int at = Array.IndexOf(args, "-guidesProof");
                return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            }
        }

        public static void Run()
        {
            string dir = Dir ?? throw new ArgumentException("-guidesProof <dir> is required");
            Directory.CreateDirectory(dir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(MenuScene);
            SessionState.SetBool(Flag, true);
            SessionState.SetFloat(StartedKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.EnterPlaymode();
        }

        private static void Say(string line)
        {
            Debug.Log("[guidesproof] " + line);
            _log += line + "\n";
            File.WriteAllText(Path.Combine(Dir, "proof.txt"), _log);
        }

        private static void Next() { _phase++; _phaseAt = EditorApplication.timeSinceStartup; }

        private static double Since => EditorApplication.timeSinceStartup - _phaseAt;

        private static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(StartedKey, 0f) > 600) { Say("timed out in phase " + _phase); Finish(1); return; }
                if (!Application.isPlaying) return;
                if (_phaseAt < 0) _phaseAt = EditorApplication.timeSinceStartup;
                Aim();
                LiveWatch live = UnityEngine.Object.FindAnyObjectByType<LiveWatch>();
                TutorialLink link = live != null ? CSharpSim.Data.Tutorial : null;
                TutorialView view = link?.Current;
                switch (_phase)
                {
                    case 0:
                        if (UnityEngine.Object.FindAnyObjectByType<MenuRouter>() == null || Since < 2) return;
                        Say("starting the tutorial's battle part: " + MenuRouter.StartGame(GameRequest.Tutorial("battle")));
                        Next();
                        return;
                    case 1:
                        if (live == null || live.Shown == null || view == null || view.Part != TutorialGuide.Battle || Since < 3) return;
                        Say("live: " + live.Shown.FighterCount + " men, step " + view.Key);
                        Next();
                        return;
                    case 2:
                        // (the steps skipped to the fire step, one a second)
                        if (view.Key == "fire") { Say("at the fire step"); Next(); return; }
                        if (Since > 1.2) { link.RequestSkip(); _phaseAt = EditorApplication.timeSinceStartup; }
                        return;
                    case 3:
                        if (Since < 2) return;
                        live.Pad.Keys.Press("h", live.Now);
                        Say("H pressed (Fire at will), the spearmen far off");
                        Next();
                        return;
                    case 4:
                        if (!_released && Since > 0.15) { live.Pad.Keys.Release("h", live.Now); _released = true; }
                        if (view.Mistake != null) { Say("the run's mistake: " + view.Mistake); Next(); return; }
                        if (Since > 12) { Say("no mistake came: the range guide forced"); TutorialGuides.Force = GuidePlan.Range; Next(); }
                        return;
                    case 5:
                        if (Since < 2) return;
                        Shoot("range", live);
                        Next();
                        return;
                    case 6:
                        if (Since < 0.5) return;
                        link.RequestDismiss();
                        Next();
                        return;
                    case 7:
                        // (on to the charge)
                        if (view.Key == "charge") { Say("at the charge step"); TutorialGuides.Force = GuidePlan.Flank; Next(); return; }
                        if (Since > 1.2) { if (view.Mistake != null) link.RequestDismiss(); else link.RequestSkip(); _phaseAt = EditorApplication.timeSinceStartup; }
                        return;
                    case 8:
                        if (Since < 3) return;
                        Shoot("flank", live);
                        TutorialGuides.Force = null;
                        Next();
                        return;
                    default:
                        if (Since < 1) return;
                        Finish(0);
                        return;
                }
            }
            catch (Exception e)
            {
                Say("failed: " + e);
                Finish(1);
            }
        }

        private static void Shoot(string name, LiveWatch live)
        {
            TutorialGuides guides = UnityEngine.Object.FindAnyObjectByType<TutorialGuides>();
            Say(name + ": guide shown " + (guides != null ? guides.Shown : "(no guides object)")
                + (guides != null && guides.Shown == GuidePlan.Range ? ", ring at " + guides.RingCentre + " r " + guides.RingRadius + ", line to " + guides.LineEnd : "")
                + (guides != null && guides.Shown == GuidePlan.Flank && guides.Road != null ? ", road " + string.Join(" ", Array.ConvertAll(guides.Road, p => p.ToString("F1"))) : ""));
            Save(_target, name + "-battle-camera");
        }

        private static void Save(RenderTexture target, string name)
        {
            if (target == null) return;
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = was;
            string path = Path.Combine(Dir, name + ".jpg");
            File.WriteAllBytes(path, picture.EncodeToJPG(88));
            UnityEngine.Object.DestroyImmediate(picture);
            Say("wrote " + path);
        }

        /// <summary>Each camera that draws to the screen draws into the target.</summary>
        private static void Aim()
        {
            if (_target == null) _target = new RenderTexture(1600, 900, 24) { name = "guides proof" };
            foreach (Camera camera in Camera.allCameras)
                if (camera.targetTexture == null && camera.cameraType == CameraType.Game
                    && (!camera.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalCameraData data) || data.renderType == UnityEngine.Rendering.Universal.CameraRenderType.Base))
                    camera.targetTexture = _target;
        }

        private static void Finish(int code)
        {
            SessionState.SetBool(Flag, false);
            EditorApplication.update -= Tick;
            if (Application.isBatchMode) global::Hacs.Prefs.EditorArgs.Exit(code);
            else EditorApplication.isPlaying = false;
        }
    }
}
