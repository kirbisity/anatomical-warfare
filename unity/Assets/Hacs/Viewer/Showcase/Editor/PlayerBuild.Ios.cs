using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The iPhone player (lane 6): the menu scene, then the showcase scene, as an Xcode project outside the repo. Run it from the menu (Hacs / Build iOS Xcode project)
    /// or in batch mode, best launched straight into the iOS target so the editor does not switch in-process:
    /// <c>Unity -batchmode -quit -buildTarget iOS -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildIos -logFile ...</c>
    /// (-hacsOut &lt;dir&gt; for the Xcode project, -hacsSimulator for the simulator's SDK, -hacsBundleId &lt;id&gt;). The default output is
    /// ~/Documents/unix_workspace/aw-logs/ios/xcode, and the build report's summary (size, biggest assets, by type) is written beside it as build-report.md.
    /// What it shares with the Windows player: the Poly Haven tables, the variant keep, the always-included shaders, the decal feature (here on the iPhone tier's
    /// renderer) and the data files the code reads from Application.dataPath (on iOS the bundle's Data folder, a folder reference of the Xcode project).
    /// The iPhone tier's URP asset is the player's default pipeline (the Phone quality level has none of its own; QualitySettings keeps only Phone for iPhone).
    /// Every player setting it changes is put back after; signing is left to Xcode (the owner's step: needs/mac-iphone.md).
    /// </summary>
    public static partial class PlayerBuild
    {
        public const string DefaultBundleId = "com.kirbisity.anatomicalwarfare";
        public const string IosMinimumVersion = "16.0";
        public const string PhonePipelinePath = ShowcaseBuilder.Root + "/Pipeline/ShowcasePhoneURP.asset";

        /// <summary>~/Documents/unix_workspace/aw-logs/ios: the Xcode project goes in xcode/, the report beside it.</summary>
        public static string IosLogs => Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "~", "Documents", "unix_workspace", "aw-logs", "ios");
        public static string IosDefaultOut => Path.Combine(IosLogs, "xcode");

        [MenuItem("Hacs/Build iOS Xcode project")]
        public static void BuildIosFromMenu() => BuildIos(IosDefaultOut, false, DefaultBundleId);

        /// <summary>-executeMethod: exits non-zero on failure (and at once if the editor has no iOS Build Support).</summary>
        public static void BuildIos()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            string Arg(string name, string fallback) { int at = Array.IndexOf(args, name); return at >= 0 && at + 1 < args.Length ? args[at + 1] : fallback; }
            try
            {
                if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                    throw new InvalidOperationException("this editor has no iOS Build Support (Unity Hub > Installs > " + Application.unityVersion + " > Add modules > iOS Build Support)");
                BuildIos(Arg("-hacsOut", IosDefaultOut), Array.IndexOf(args, "-hacsSimulator") >= 0, Arg("-hacsBundleId", DefaultBundleId));
            }
            catch (Exception e)
            {
                Debug.LogError("[build] iOS failed: " + e);
                global::Hacs.Prefs.EditorArgs.Exit(1);
            }
        }

        public static void BuildIos(string output, bool simulator, string bundleId)
        {
            output = Path.GetFullPath(output);
            string repo = Repo;
            if (IsInside(output, repo)) throw new InvalidOperationException("the build goes outside the repo: " + output);
            Directory.CreateDirectory(output);

            NamedBuildTarget target = NamedBuildTarget.iOS;
            // the settings the player needs, put back after (ProjectSettings stays as the repo has it)
            string idBefore = PlayerSettings.GetApplicationIdentifier(target);
            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(target);
            iOSSdkVersion sdk = PlayerSettings.iOS.sdkVersion;
            string osBefore = PlayerSettings.iOS.targetOSVersionString;
            UIOrientation orientation = PlayerSettings.defaultInterfaceOrientation;
            bool portrait = PlayerSettings.allowedAutorotateToPortrait, upside = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
            bool left = PlayerSettings.allowedAutorotateToLandscapeLeft, right = PlayerSettings.allowedAutorotateToLandscapeRight;
            bool statusBar = PlayerSettings.statusBarHidden;
            string tables = PolyHavenTables;
            RenderPipelineAsset pipelineBefore = GraphicsSettings.defaultRenderPipeline;
            List<UnityEngine.Object> shadersBefore = AlwaysIncluded();
            var phoneRenderer = RendererOf(PhonePipelinePath) ?? throw new InvalidOperationException("the iPhone tier's renderer is not found at " + PhonePipelinePath + " (run PlaceLookBuilder.Build)");
            ScriptableRendererFeature decals = null;
            int instancing = -1;
            string spatializer = AudioPlugin("m_SpatializerPlugin", null);
            var iconsBefore = new Dictionary<PlatformIconKind, Texture2D[][]>();
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(target))
                iconsBefore[kind] = PlayerSettings.GetPlatformIcons(target, kind).Select(i => i.GetTextures()).ToArray();
            var launchBefore = LaunchScreen(null);
            BuildReport report;
            try
            {
                GraphicsSettings.defaultRenderPipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(PhonePipelinePath);
                MakeTables(tables);
                MakeKeep(KeepAsset);
                IncludeShaders();
                decals = AddDecals(phoneRenderer);
                instancing = KeepInstancing(2);
                // (the hub's ruling, 2026-12-13: Steam Audio stays out of the iPhone build for the first demo: its assembly and native libraries exclude iOS,
                // and the player gets Unity's own spatialisation, no spatializer plugin)
                AudioPlugin("m_SpatializerPlugin", "");
                PlayerSettings.SetApplicationIdentifier(target, bundleId);
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
                PlayerSettings.iOS.sdkVersion = simulator ? iOSSdkVersion.SimulatorSDK : iOSSdkVersion.DeviceSDK;
                PlayerSettings.iOS.targetOSVersionString = IosMinimumVersion;
                // (orientation, mac/phone-controls 2026-12-18: the owner overruled the hub's landscape lock on the first device run: "the screen it's
                // horizontal instead of vertical, so it's completely wrong". An upright phone is the main way to hold it, as on the web; on its side is
                // allowed too, as the web lays out both. Portrait first in UISupportedInterfaceOrientations, so the app opens upright; it turns with the
                // phone, either way up. For the build only, put back below, ProjectSettings untouched)
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToPortrait = true;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
                PlayerSettings.statusBarHidden = true;
                SetIconAndLaunch(target);
                IosShaderStrip.Reset();
                var options = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = output,
                    target = BuildTarget.iOS,
                    targetGroup = BuildTargetGroup.iOS,
                    options = BuildOptions.DetailedBuildReport | BuildOptions.CompressWithLz4HC,   // (the data LZ4HC-compressed: the meshes kept as .bytes shrink most; read back fast)
                };
                report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("the iOS build " + report.summary.result + ": " + report.summary.totalErrors + " errors");
                Debug.Log("[build] iOS Xcode project: " + output + " (" + (simulator ? "simulator" : "device") + " SDK, " + report.summary.totalSize / 1048576 + " MB, " + report.summary.totalTime.TotalSeconds.ToString("F0") + " s)");
            }
            finally
            {
                RemoveDecals(decals, phoneRenderer);
                if (spatializer != null) AudioPlugin("m_SpatializerPlugin", spatializer);
                if (instancing >= 0) KeepInstancing(instancing);
                AssetDatabase.DeleteAsset(tables);
                AssetDatabase.DeleteAsset(KeepAsset);
                AssetDatabase.DeleteAsset("Assets/Hacs/Player/Resources");
                GraphicsSettings.defaultRenderPipeline = pipelineBefore;
                RestoreShaders(shadersBefore);
                PlayerSettings.SetApplicationIdentifier(target, idBefore);
                PlayerSettings.SetScriptingBackend(target, backend);
                PlayerSettings.iOS.sdkVersion = sdk;
                PlayerSettings.iOS.targetOSVersionString = osBefore;
                PlayerSettings.defaultInterfaceOrientation = orientation;
                PlayerSettings.allowedAutorotateToPortrait = portrait;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = upside;
                PlayerSettings.allowedAutorotateToLandscapeLeft = left;
                PlayerSettings.allowedAutorotateToLandscapeRight = right;
                PlayerSettings.statusBarHidden = statusBar;
                foreach (var kept in iconsBefore)
                {
                    PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kept.Key);
                    for (int i = 0; i < icons.Length && i < kept.Value.Length; i++) icons[i].SetTextures(kept.Value[i]);
                    PlayerSettings.SetPlatformIcons(target, kept.Key, icons);
                }
                LaunchScreen(launchBefore);
            }

            // (Application.dataPath on iOS is the bundle's Data folder: the Xcode project's Data, a folder reference, goes into the app as it is)
            PutData(repo, Path.Combine(output, "Data"));
            string logs = Path.GetDirectoryName(output);
            IosShaderStrip.WriteStats(Path.Combine(logs, "shader-variants.tsv"));
            File.WriteAllText(Path.Combine(logs, "build-report.md"), ReportSummary(report, output, simulator));
            Debug.Log("[build] iOS done: " + output + "; report " + Path.Combine(logs, "build-report.md"));
        }

        /// <summary>The app's icon (an in-game render: the murmillo and the retiarius in the Colosseum, round 5's first pass) and its landscape launch picture.</summary>
        public const string IconPath = "Assets/Hacs/Viewer/Showcase/Ios/AppIcon.png", LaunchPath = "Assets/Hacs/Viewer/Showcase/Ios/LaunchLandscape.png";

        /// <summary>
        /// Puts the icon in every iOS application slot and the launch picture on the iPhone's landscape launch screen, the picture filling it over black
        /// (set for the build only and put back after, so ProjectSettings stays as the repo has it).
        /// </summary>
        public static void SetIconAndLaunch(NamedBuildTarget target)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath) ?? throw new InvalidOperationException("the app icon is not found at " + IconPath);
            var launch = AssetDatabase.LoadAssetAtPath<Texture2D>(LaunchPath) ?? throw new InvalidOperationException("the launch picture is not found at " + LaunchPath);
            // (every kind the iPhone has, the App Store's 1024 marketing icon included: the old IconKind.Application call filled only the five home-screen slots)
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(target))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (PlatformIcon slot in icons) slot.SetTexture(icon);
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
            // (the launch screen through its stored fields: PlayerSettings.iOS.SetLaunchScreenImage left the build's pictures 1 x 1. The picture goes in both
            // iPhone slots: Unity's iPhone storyboard draws the portrait one, and the game only turns landscape)
            LaunchScreen(new LaunchFields { Type = (int)iOSLaunchScreenType.ImageAndBackgroundRelative, Portrait = launch, Landscape = launch });
        }

        /// <summary>The iPhone launch screen's stored fields in ProjectSettings/ProjectSettings.asset.</summary>
        public sealed class LaunchFields { public int Type; public UnityEngine.Object Portrait, Landscape; }

        /// <summary>Sets the launch screen's fields unless <paramref name="value"/> is null; gives back what they were (null if the settings are not found).</summary>
        private static LaunchFields LaunchScreen(LaunchFields value)
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (all.Length == 0) return null;
            var settings = new SerializedObject(all[0]);
            SerializedProperty type = settings.FindProperty("iOSLaunchScreenType"), portrait = settings.FindProperty("iOSLaunchScreenPortrait"), landscape = settings.FindProperty("iOSLaunchScreenLandscape");
            if (type == null || portrait == null || landscape == null) return null;
            var before = new LaunchFields { Type = type.intValue, Portrait = portrait.objectReferenceValue, Landscape = landscape.objectReferenceValue };
            if (value != null)
            {
                type.intValue = value.Type;
                portrait.objectReferenceValue = value.Portrait;
                landscape.objectReferenceValue = value.Landscape;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            return before;
        }

        /// <summary>An audio plugin's name in ProjectSettings/AudioManager.asset (<paramref name="property"/>): set to <paramref name="value"/> unless it is null; gives back what it was.</summary>
        private static string AudioPlugin(string property, string value)
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (all.Length == 0) return null;
            var audio = new SerializedObject(all[0]);
            SerializedProperty p = audio.FindProperty(property);
            if (p == null) return null;
            string before = p.stringValue;
            if (value != null && value != before) { p.stringValue = value; audio.ApplyModifiedPropertiesWithoutUndo(); }
            return before;
        }

        /// <summary>Is <paramref name="path"/> the folder <paramref name="root"/> or under it?</summary>
        public static bool IsInside(string path, string root)
        {
            // Path.GetFullPath keeps a mix of separators on Windows (Application.dataPath uses '/'), so compare with one separator.
            string p = Path.GetFullPath(path).Replace('\\', '/').TrimEnd('/') + "/", r = Path.GetFullPath(root).Replace('\\', '/').TrimEnd('/') + "/";
            return p.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The build report as markdown: the total, the size by asset type, the 40 biggest source assets, the scenes, the steps' times.</summary>
        public static string ReportSummary(BuildReport report, string output, bool simulator)
        {
            var text = new StringBuilder();
            BuildSummary s = report.summary;
            text.AppendLine("# iOS build report (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ")");
            text.AppendLine();
            text.AppendLine("- Result: " + s.result + ", " + (simulator ? "simulator" : "device") + " SDK, Unity " + Application.unityVersion);
            text.AppendLine("- Output: " + output);
            text.AppendLine("- Report total size: " + Mb(s.totalSize) + " (Unity's count of the player's data: the scenes, resources and shared assets)");
            text.AppendLine("- Data folder on disk: " + Mb(FolderSize(Path.Combine(output, "Data"))) + "; Xcode project on disk: " + Mb(FolderSize(output)));
            text.AppendLine("- Time: " + s.totalTime.TotalMinutes.ToString("F1") + " min; warnings " + s.totalWarnings + ", errors " + s.totalErrors);
            text.AppendLine();
            var byPath = new Dictionary<string, (ulong size, string type)>();
            var byType = new Dictionary<string, ulong>();
            foreach (PackedAssets packed in report.packedAssets)
                foreach (PackedAssetInfo info in packed.contents)
                {
                    string path = string.IsNullOrEmpty(info.sourceAssetPath) ? "(built-in / generated)" : info.sourceAssetPath;
                    string type = info.type != null ? info.type.Name : "?";
                    byPath[path] = byPath.TryGetValue(path, out var had) ? (had.size + info.packedSize, had.type) : (info.packedSize, type);
                    byType[type] = (byType.TryGetValue(type, out ulong t) ? t : 0) + info.packedSize;
                }
            text.AppendLine("## By type");
            text.AppendLine();
            text.AppendLine("| Type | Size |");
            text.AppendLine("|---|---|");
            foreach (var kv in byType.OrderByDescending(k => k.Value).Take(20)) text.AppendLine("| " + kv.Key + " | " + Mb(kv.Value) + " |");
            text.AppendLine();
            text.AppendLine("## The 40 biggest assets");
            text.AppendLine();
            text.AppendLine("| Asset | Type | Size |");
            text.AppendLine("|---|---|---|");
            foreach (var kv in byPath.OrderByDescending(k => k.Value.size).Take(40)) text.AppendLine("| " + kv.Key + " | " + kv.Value.type + " | " + Mb(kv.Value.size) + " |");
            text.AppendLine();
            text.AppendLine("## By folder (top 25)");
            text.AppendLine();
            text.AppendLine("| Folder | Size |");
            text.AppendLine("|---|---|");
            var byFolder = new Dictionary<string, ulong>();
            foreach (var kv in byPath)
            {
                string[] parts = kv.Key.Split('/');
                string folder = parts.Length > 3 ? string.Join("/", parts.Take(Math.Min(4, parts.Length - 1))) : kv.Key;
                byFolder[folder] = (byFolder.TryGetValue(folder, out ulong f) ? f : 0) + kv.Value.size;
            }
            foreach (var kv in byFolder.OrderByDescending(k => k.Value).Take(25)) text.AppendLine("| " + kv.Key + " | " + Mb(kv.Value) + " |");
            text.AppendLine();
            text.AppendLine("## Steps");
            text.AppendLine();
            foreach (BuildStep step in report.steps) if (step.depth <= 1) text.AppendLine("- " + new string(' ', step.depth * 2) + step.name + ": " + step.duration.TotalSeconds.ToString("F0") + " s");
            return text.ToString();
        }

        private static string Mb(ulong bytes) => (bytes / 1048576.0).ToString("F1") + " MB";

        private static ulong FolderSize(string folder)
        {
            if (!Directory.Exists(folder)) return 0;
            ulong total = 0;
            foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                try { total += (ulong)new FileInfo(file).Length; } catch (IOException) { }
            }
            return total;
        }
    }
}
