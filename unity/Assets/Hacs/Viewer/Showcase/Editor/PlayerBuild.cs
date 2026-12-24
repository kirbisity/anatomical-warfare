using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Viewer;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The Windows player (slice LS7): the menu scene, then the showcase scene, as a Windows x64 Mono player the user starts by double-clicking its exe, with no
    /// Unity editor and no Node install. Run it from the menu (Hacs / Build Windows player) or in batch mode:
    /// <c>Unity.exe -batchmode -quit -projectPath unity -executeMethod Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows -logFile ...</c>
    /// (-hacsOut &lt;dir&gt; to build elsewhere). The default output is C:\Users\zyn_z\workspace\hacs-builds\windows, outside the repo.
    /// IL2CPP is used only if its Windows module is installed in the editor (this one has Mono only), otherwise the player is Mono.
    /// The fight runs in the player's process (slice B4: CSharpSim, the C# live host; its sim data and the face manifest are copied beside the player's data).
    /// After the player is built the sidecar is put beside its data, for the debug producers (-hacsProducer node|twin) (StreamingAssets/sidecar: the install's node.exe, its licence, the sidecar's scripts
    /// and every file of src/ and tools/ they import, as listed in Tools~/build/sidecar-files.txt plus all of src's .js: the "~" of Tools~ cannot be a folder of
    /// Assets, so it is copied as Tools), and the third-party notes are written next to the exe.
    /// </summary>
    public static partial class PlayerBuild
    {
        public const string DefaultOut = @"C:\Users\zyn_z\workspace\hacs-builds\windows";
        public const string ExeName = "Anatomical Warfare.exe";
        private static readonly string[] Scenes = { "Assets/Hacs/Menu/Scenes/Menu.unity", "Assets/Hacs/Viewer/Showcase/Showcase.unity" };

        private static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        private static string Unity => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

        [MenuItem("Hacs/Build Windows player")]
        public static void BuildFromMenu() => Build(DefaultOut);

        /// <summary>-executeMethod: exits non-zero on failure.</summary>
        public static void BuildWindows()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsOut");
            string output = at >= 0 && at + 1 < args.Length ? args[at + 1] : DefaultOut;
            try { Build(output); }
            catch (Exception e)
            {
                Debug.LogError("[build] failed: " + e);
                global::Hacs.Prefs.EditorArgs.Exit(1);
            }
        }

        /// <summary>
        /// (w4p) -executeMethod with -hacsOut <folder>: a macOS player (Mono, no sidecar: the C# plays the fight), for measuring on the Mac
        /// (PlayerProof's -hacsBattle with -slowProbe). The data files go into the app's Contents, Application.dataPath there. Exits non-zero on failure.
        /// </summary>
        public static void BuildMac()
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, "-hacsOut");
            try
            {
                if (at < 0 || at + 1 >= args.Length) throw new ArgumentException("-hacsOut <folder> is needed for the Mac player");
                Build(args[at + 1], BuildTarget.StandaloneOSX);
            }
            catch (Exception e)
            {
                Debug.LogError("[build] failed: " + e);
                global::Hacs.Prefs.EditorArgs.Exit(1);
            }
        }

        /// <summary>
        /// (w4p) The macOS plugin bundles with no binary in them (the repo keeps SteamAudio's macOS bundles empty): left out of the Mac player for its
        /// build (the code signing step stops on a bundle without its executable), put back after. The game plays without Steam Audio there.
        /// </summary>
        private static List<PluginImporter> HollowMacPlugins()
        {
            var hollow = new List<PluginImporter>();
            foreach (PluginImporter plugin in PluginImporter.GetAllImporters())
            {
                string path = plugin.assetPath;
                if (!path.EndsWith(".bundle", StringComparison.OrdinalIgnoreCase) || !plugin.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX)) continue;
                string binaries = Path.Combine(Unity, path, "Contents", "MacOS");
                if (Directory.Exists(binaries) && Directory.GetFiles(binaries).Length > 0) continue;
                plugin.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, false);
                plugin.SaveAndReimport();
                hollow.Add(plugin);
                Debug.Log("[build] left out of the Mac player, no binary in it: " + path);
            }
            return hollow;
        }

        /// <summary>
        /// -executeMethod, before a build in a worktree whose Library was copied from another (slice B4, after V3e's finding): the game's assets and
        /// Steam Audio imported again, forced, so the build gathers their scripts (a copied Library's builds had 13 "script is missing" lines and a
        /// silent player until one forced reimport). Exits non-zero on failure.
        /// </summary>
        public static void ReimportCopiedLibrary()
        {
            try
            {
                foreach (string folder in new[] { "Assets/Hacs/GameAssets", "Assets/Plugins/SteamAudio" })
                {
                    if (!AssetDatabase.IsValidFolder(folder)) { Debug.Log("[build] no " + folder + " to reimport"); continue; }
                    AssetDatabase.ImportAsset(folder, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceSynchronousImport);
                    Debug.Log("[build] reimported " + folder);
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[build] reimport failed: " + e);
                global::Hacs.Prefs.EditorArgs.Exit(1);
            }
        }

        /// <summary>Is the IL2CPP module of the Windows player installed?</summary>
        public static bool Il2CppInstalled()
        {
            string variations = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "windowsstandalonesupport", "Variations");
            if (!Directory.Exists(variations)) return false;
            foreach (string dir in Directory.GetDirectories(variations)) if (Path.GetFileName(dir).Contains("il2cpp")) return Il2CppToolchain();
            return false;
        }

        /// <summary>Can IL2CPP compile its C++ here: a Visual Studio with MSVC and a Windows 10 SDK (10.0.19041 or newer)? Without them the module alone fails the build, so Mono is kept.</summary>
        private static bool Il2CppToolchain()
        {
            bool msvc = false;
            foreach (string root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) })
            {
                string vs = Path.Combine(root, "Microsoft Visual Studio");
                if (!Directory.Exists(vs)) continue;
                foreach (string year in Directory.GetDirectories(vs))
                    foreach (string edition in Directory.GetDirectories(year))
                        if (Directory.Exists(Path.Combine(edition, "VC", "Tools", "MSVC"))) msvc = true;
            }
            bool sdk = false;
            string include = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Include");
            if (Directory.Exists(include))
                foreach (string dir in Directory.GetDirectories(include))
                    if (Version.TryParse(Path.GetFileName(dir), out Version v) && v >= new Version(10, 0, 19041, 0)) sdk = true;
            if (!(msvc && sdk)) Debug.Log("[build] IL2CPP module is installed but its C++ toolchain is not (MSVC " + msvc + ", Windows SDK " + sdk + "): building with Mono");
            return msvc && sdk;
        }

        public static void Build(string output) => Build(output, BuildTarget.StandaloneWindows64);

        public static void Build(string output, BuildTarget platform)
        {
            bool mac = platform == BuildTarget.StandaloneOSX;
            output = Path.GetFullPath(output);
            string repo = Repo;
            if (output.StartsWith(repo, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("the build goes outside the repo: " + output);
            Directory.CreateDirectory(output);
            string exe = Path.Combine(output, mac ? Path.GetFileNameWithoutExtension(ExeName) + ".app" : ExeName);

            // the settings the player needs, put back after (ProjectSettings stays as the repo has it)
            NamedBuildTarget target = NamedBuildTarget.Standalone;
            ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(target);
            FullScreenMode fullScreen = PlayerSettings.fullScreenMode;
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            bool resizable = PlayerSettings.resizableWindow, background = PlayerSettings.runInBackground;
            // (-hacsMono: a Mono player though IL2CPP is installed: no il2cpp.exe and no C++ compile, for pictures when memory is short. Never for frame times)
            bool il2cpp = !mac && Il2CppInstalled() && Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsMono") < 0;
            string tables = PolyHavenTables;
            RenderPipelineAsset pipelineBefore = GraphicsSettings.defaultRenderPipeline;
            List<UnityEngine.Object> shadersBefore = AlwaysIncluded();
            ScriptableRendererFeature decals = null;
            int instancing = -1;
            List<PluginImporter> hollow = mac ? HollowMacPlugins() : new List<PluginImporter>();
            (bool Default, UnityEngine.Rendering.GraphicsDeviceType[] Apis)? apisWere = null;
            bool? logShaders = null;
            try
            {
                // (the build refuses quality levels and a default pipeline of different kinds: the showcase level's URP is the default of the player, as the Showcase scene's own level sets it)
                GraphicsSettings.defaultRenderPipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(ShowcaseBuilder.PipelinePath);
                MakeTables(tables);
                MakeKeep(KeepAsset);
                IncludeShaders();
                decals = AddDecals();
                instancing = KeepInstancing(2);
                PlayerSettings.SetScriptingBackend(target, il2cpp ? ScriptingImplementation.IL2CPP : ScriptingImplementation.Mono2x);
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.defaultScreenWidth = 1600;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = true;
                // (round 35, the hub's Windows runs: D3D12 grew its scratch heaps in the battle, 14-37 ms inside the culling (ReserveScratchMemory); D3D11 had
                // most of those frames gone and ran a little faster. The Windows player asks for Direct3D 11 first, then 12. Set for the build, as the window's
                // size is; the project's own list is put back after the build.)
                if (platform == BuildTarget.StandaloneWindows64)
                {
                    apisWere = (PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64), PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64));
                    PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
                    PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11, UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 });
                    Debug.Log("[build] Windows graphics APIs: " + string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.StandaloneWindows64)));
                }
                // (round 34: a development player times its GPU frames, FrameTimingManager, for RenderProbe)
                if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsDevelopment") >= 0)
                {
                    PlayerSettings.enableFrameTimingStats = true;
                    // (round 36: the development player logs each shader variant it compiles, "Compiled shader: ...", so a battle's first-time variants are named)
                    logShaders = GraphicsSettings.logWhenShaderIsCompiled;
                    GraphicsSettings.logWhenShaderIsCompiled = true;
                }
                var options = new BuildPlayerOptions
                {
                    scenes = Scenes,
                    locationPathName = exe,
                    target = platform,
                    // (round 34: -hacsDevelopment builds a development player, its profiler markers readable by ProfilerRecorder: RenderProbe's -renderProbe)
                    options = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsDevelopment") >= 0 ? BuildOptions.Development : BuildOptions.None,
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("the player build " + report.summary.result + ": " + report.summary.totalErrors + " errors");
                Debug.Log("[build] player built: " + exe + " (" + (il2cpp ? "IL2CPP" : "Mono") + ", " + report.summary.totalSize / 1048576 + " MB, " + report.summary.totalTime.TotalSeconds.ToString("F0") + " s)");
            }
            finally
            {
                if (logShaders.HasValue) GraphicsSettings.logWhenShaderIsCompiled = logShaders.Value;
                if (apisWere.HasValue)
                {
                    if (apisWere.Value.Apis.Length > 0) PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, apisWere.Value.Apis);
                    PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, apisWere.Value.Default);
                }
                foreach (PluginImporter plugin in hollow) { plugin.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true); plugin.SaveAndReimport(); }
                RemoveDecals(decals);
                if (instancing >= 0) KeepInstancing(instancing);
                AssetDatabase.DeleteAsset(tables);
                AssetDatabase.DeleteAsset(KeepAsset);
                RemoveOwnResources();
                GraphicsSettings.defaultRenderPipeline = pipelineBefore;
                RestoreShaders(shadersBefore);
                PlayerSettings.SetScriptingBackend(target, backend);
                PlayerSettings.fullScreenMode = fullScreen;
                PlayerSettings.defaultScreenWidth = width;
                PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.resizableWindow = resizable;
                PlayerSettings.runInBackground = background;
            }

            string data = mac ? Path.Combine(exe, "Contents") : Path.Combine(output, Path.GetFileNameWithoutExtension(ExeName) + "_Data");
            string sidecar = Path.Combine(data, "StreamingAssets", "sidecar");
            // (slice B4: -hacsNoSidecar builds the player with no node.exe and no sidecar scripts, so a sidecar start in it could only fail: the
            // proof that the C# plays with no node, by absence)
            bool withSidecar = !mac && Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsNoSidecar") < 0;
            if (withSidecar) PutSidecar(repo, sidecar);
            else
            {
                if (Directory.Exists(sidecar)) Directory.Delete(sidecar, true);
                Debug.Log("[build] no sidecar (-hacsNoSidecar): no node.exe in the player");
            }
            PutData(repo, data);
            PutNotes(repo, output, il2cpp, withSidecar);
            Debug.Log("[build] done: " + exe);
        }

        /// <summary>The folder the build puts its own tables in goes when it is empty: anything else in it is someone's (12-23: a build deleted the battle screen's sheet).</summary>
        internal static void RemoveOwnResources()
        {
            const string folder = "Assets/Hacs/Player/Resources";
            if (AssetDatabase.IsValidFolder(folder) && AssetDatabase.FindAssets("", new[] { folder }).Length == 0) AssetDatabase.DeleteAsset(folder);
        }

        // ---- what the editor finds by its project path and a player has not

        private const string PolyHavenTables = "Assets/Hacs/Player/Resources/" + PolyHavenTable.ResourcesFolder;

        /// <summary>One <see cref="PolyHavenTable"/> per scanned folder (Poly Haven's and ambientCG's: PolyHavenTable.Roots), under Resources, from the same loader the editor's looks use (the importer's settings put right as it does).</summary>
        private static void MakeTables(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
            Directory.CreateDirectory(Path.Combine(Unity, folder));
            AssetDatabase.Refresh();
            int objects = 0, folders = 0;
            foreach (string root in PolyHavenTable.Roots)
            foreach (string dir in Directory.Exists(Path.Combine(Unity, root.TrimEnd('/'))) ? Directory.GetDirectories(Path.Combine(Unity, root.TrimEnd('/'))) : Array.Empty<string>())
            {
                string id = Path.GetFileName(dir);
                var paths = new List<string>();
                var found = new List<UnityEngine.Object>();
                foreach (string file in Directory.GetFiles(dir))
                {
                    if (file.EndsWith(".meta", StringComparison.Ordinal)) continue;
                    string path = root + id + "/" + Path.GetFileName(file);
                    Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
                    if (type == null) continue;
                    UnityEngine.Object asset = LiveLook.LoadAsset(path, type);
                    if (asset == null) continue;
                    paths.Add(path);
                    found.Add(asset);
                }
                if (paths.Count == 0) continue;
                var table = ScriptableObject.CreateInstance<PolyHavenTable>();
                table.Paths = paths.ToArray();
                table.Objects = found.ToArray();
                AssetDatabase.CreateAsset(table, folder + "/" + id + ".asset");
                objects += paths.Count;
                folders++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[build] Poly Haven tables: " + objects + " assets in " + folders + " folders");
        }

        // (slice V1) The blood's decals in the player. URP strips a decal shader's screen-space passes (and the feature's own shaders) from a build none of whose renderers has a
        // decal feature; the showcase adds its feature at run time (ShowcaseBlood.EnsureFeature), so LS7's player drew every stain, pool and mark magenta. The feature is put on
        // the showcase's renderer for the build (the player's renderer then has it, and ShowcaseBlood finds it there) and taken off after: the project's asset stays as it was.
        private static UniversalRendererData ShowcaseRenderer() => RendererOf(ShowcaseBuilder.PipelinePath);

        /// <summary>The first renderer of the URP asset at <paramref name="pipelinePath"/> (the showcase's, or the iPhone tier's for the iOS build).</summary>
        private static UniversalRendererData RendererOf(string pipelinePath)
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            return asset != null && asset.rendererDataList.Length > 0 ? asset.rendererDataList[0] as UniversalRendererData : null;
        }

        private static ScriptableRendererFeature AddDecals() => AddDecals(ShowcaseRenderer());

        private static ScriptableRendererFeature AddDecals(UniversalRendererData data)
        {
            if (data == null) throw new InvalidOperationException("the showcase's renderer is not found: the blood's decals would be stripped");
            if (data.TryGetRendererFeature(out DecalRendererFeature _)) return null;
            DecalRendererFeature feature = global::Hacs.Viewer.Showcase.Blood.ShowcaseBlood.NewDecalFeature();
            AssetDatabase.AddObjectToAsset(feature, data);
            data.rendererFeatures.Add(feature);
            // (the data's map of its features' ids, kept by its own validation)
            typeof(ScriptableRendererData).GetMethod("OnValidate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(data, null);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log("[build] decal feature on " + AssetDatabase.GetAssetPath(data) + " for the build");
            return feature;
        }

        private static void RemoveDecals(ScriptableRendererFeature feature) => RemoveDecals(feature, ShowcaseRenderer());

        private static void RemoveDecals(ScriptableRendererFeature feature, UniversalRendererData data)
        {
            if (feature == null) return;
            if (data != null)
            {
                data.rendererFeatures.Remove(feature);
                typeof(ScriptableRendererData).GetMethod("OnValidate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(data, null);
                EditorUtility.SetDirty(data);
            }
            AssetDatabase.RemoveObjectFromAsset(feature);
            UnityEngine.Object.DestroyImmediate(feature, true);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Graphics settings' instancing variants: 2 keeps them all in the build (0 strips the unused, 1 strips all); gives back what it was.</summary>
        private static int KeepInstancing(int mode)
        {
            var graphics = new SerializedObject(GraphicsSettingsObject());
            SerializedProperty p = graphics.FindProperty("m_InstancingStripping");
            if (p == null) { Debug.LogWarning("[build] no m_InstancingStripping in the graphics settings"); return -1; }
            int before = p.intValue;
            p.intValue = mode;
            graphics.ApplyModifiedPropertiesWithoutUndo();
            return before;
        }

        private const string KeepAsset = "Assets/Hacs/Player/Resources/" + VariantKeep.ResourcesName + ".asset";

        /// <summary>Materials with the shader keywords the code turns on at run time, held in a <see cref="VariantKeep"/> so that the build keeps their variants.</summary>
        private static void MakeKeep(string path)
        {
            var keep = ScriptableObject.CreateInstance<VariantKeep>();
            AssetDatabase.CreateAsset(keep, path);
            var made = new List<Material>();
            void Add(string shaderName, bool instancing, params string[] keywords)
            {
                Shader shader = Shader.Find(shaderName);
                if (shader == null) { Debug.LogWarning("[build] variant keep: no shader " + shaderName); return; }
                var m = new Material(shader) { name = shaderName + " [" + string.Join(" ", keywords) + "]" + (instancing ? " instanced" : ""), enableInstancing = instancing };
                foreach (string keyword in keywords) m.EnableKeyword(keyword);
                AssetDatabase.AddObjectToAsset(m, keep);
                made.Add(m);
            }
            const string particles = "Universal Render Pipeline/Particles/Unlit", lit = "Universal Render Pipeline/Lit";
            foreach (bool instanced in new[] { false, true })
            {
                Add(particles, instanced, "_SURFACE_TYPE_TRANSPARENT");
                Add(particles, instanced, "_SURFACE_TYPE_TRANSPARENT", "_BLENDMODE_ADD");
                Add(lit, instanced);
                Add(lit, instanced, "_NORMALMAP");
                Add(lit, instanced, "_OCCLUSIONMAP");
                Add(lit, instanced, "_NORMALMAP", "_OCCLUSIONMAP");
                Add(lit, instanced, "_METALLICSPECGLOSSMAP", "_NORMALMAP");
                Add("Hacs/Showcase/Leaf", instanced, "_GLOW");
                Add("Hacs/Showcase/Leaf", instanced);
            }
            // (slice V1: every shader of the game's own, plain and instanced. The men's bodies, their lofted armour and their helmets are drawn by Graphics.RenderMeshInstanced with
            // materials made at run time; the build strips the instancing variants of a shader no built material uses instanced, and LS7's player drew the men as heads, hands
            // and swords with nothing between them)
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Hacs" }))
            {
                var own = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (own == null || own.name.StartsWith("Hidden/", StringComparison.Ordinal) || own.name == "Hacs/Showcase/Leaf" || own.name == "Shader Graphs/BloodDecal") continue;
                Add(own.name, true);
                Add(own.name, false);
            }
            Add("Shader Graphs/BloodDecal", true);
            Add("Shader Graphs/BloodDecal", false);
            keep.Materials = made.ToArray();
            EditorUtility.SetDirty(keep);
            AssetDatabase.SaveAssets();
            Debug.Log("[build] variant keep: " + made.Count + " materials");
        }

        // The shaders the code finds by name (Shader.Find) would be left out of the player when no material in a scene holds them.
        private static readonly string[] FoundByName =
        {
            "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Simple Lit",
            "Skybox/Panoramic", ShowcaseForest.SkyShaderName, "Skybox/Procedural", "Shader Graphs/BloodDecal", "Hidden/Universal Render Pipeline/Blit", "Sprites/Default", "UI/Default",
            // (the terrain engine's own: an instanced Terrain makes its normal map on the GPU with these. No scene of the build holds a Terrain (the stages are made
            // at run time), so the player had none: every stage's ground drew with no normal, unlit, near black (Carrhae's sand dark brown, Agincourt's field black)
            // while the editor's was right)
            "Hidden/TerrainEngine/GenerateNormalmap", "Hidden/TerrainEngine/HeightBlitCopy", "Hidden/TerrainEngine/CrossBlendNeighbors", "Hidden/TerrainEngine/TerrainLayerUtils",
            "Hidden/TerrainEngine/TerrainBlitCopyZWrite",
        };

        private static List<UnityEngine.Object> AlwaysIncluded()
        {
            var list = new List<UnityEngine.Object>();
            SerializedProperty array = new SerializedObject(GraphicsSettingsObject()).FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < array.arraySize; i++) list.Add(array.GetArrayElementAtIndex(i).objectReferenceValue);
            return list;
        }

        private static UnityEngine.Object GraphicsSettingsObject()
        {
            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (all.Length == 0) throw new InvalidOperationException("ProjectSettings/GraphicsSettings.asset did not load");
            return all[0];
        }

        private static void IncludeShaders()
        {
            var graphics = new SerializedObject(GraphicsSettingsObject());
            SerializedProperty array = graphics.FindProperty("m_AlwaysIncludedShaders");
            var have = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < array.arraySize; i++) have.Add(array.GetArrayElementAtIndex(i).objectReferenceValue);
            var add = new List<Shader>();
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Hacs" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                if (shader != null && !shader.name.StartsWith("Hidden/", StringComparison.Ordinal)) add.Add(shader);
            }
            foreach (string name in FoundByName) { Shader shader = Shader.Find(name); if (shader != null) add.Add(shader); else Debug.LogWarning("[build] no shader " + name + " to include"); }
            foreach (Shader shader in add)
            {
                if (have.Contains(shader)) continue;
                array.arraySize++;
                array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = shader;
                have.Add(shader);
            }
            graphics.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[build] shaders always included: " + array.arraySize);
        }

        private static void RestoreShaders(List<UnityEngine.Object> before)
        {
            var graphics = new SerializedObject(GraphicsSettingsObject());
            SerializedProperty array = graphics.FindProperty("m_AlwaysIncludedShaders");
            array.arraySize = before.Count;
            for (int i = 0; i < before.Count; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = before[i];
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The files the code reads from the data folder (Application.dataPath/Hacs/...), where the editor has them as project files: the sim's tables, the kept looks, the asset manifest.</summary>
        private static void PutData(string repo, string data)
        {
            int count = 0;
            foreach (string relative in new[] { "Hacs/Sim/Data", "Hacs/Viewer/Showcase/Looks", "Hacs/GameAssets" })
            {
                foreach (string file in Directory.GetFiles(Path.Combine(repo, "unity", "Assets", relative), "*.json"))
                {
                    Copy(file, Path.Combine(data, relative, Path.GetFileName(file)));
                    count++;
                }
            }
            // (slice B4: the C# live host, CSharpSim, reads the face manifest from the game's pack. The pack's own copy is the one the port keeps
            // current (v13: Guan Yu's photo cast, face colours); the web's assets/faces/manifest.json is only a fallback for a branch without it.)
            Copy(FaceManifest(repo), Path.Combine(data, "Hacs", "Pack", "faces", "manifest.json"));
            count++;
            Debug.Log("[build] data files: " + count + " in " + data);
        }

        /// <summary>The face manifest a build ships: the pack's (unity/Assets/Hacs/Pack/faces), or the web's if the pack has none.</summary>
        public static string FaceManifest(string repo)
        {
            string pack = Path.Combine(repo, "unity", "Assets", "Hacs", "Pack", "faces", "manifest.json");
            if (File.Exists(pack)) return pack;
            Debug.LogWarning("[build] no " + pack + "; shipping the web's assets/faces/manifest.json");
            return Path.Combine(repo, "assets", "faces", "manifest.json");
        }

        private static void Copy(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(from, to, true);
        }

        /// <summary>node.exe, its licence, the sidecar's scripts and what they import, under <paramref name="sidecar"/> (Tools~ becomes Tools).</summary>
        public static int PutSidecar(string repo, string sidecar)
        {
            string node = Environment.GetEnvironmentVariable("HACS_NODE");
            if (string.IsNullOrEmpty(node) || !File.Exists(node)) node = @"C:\Program Files\nodejs\node.exe";
            if (!File.Exists(node)) throw new FileNotFoundException("no node.exe to ship (install Node 22, or set HACS_NODE)", node);
            if (Directory.Exists(sidecar)) Directory.Delete(sidecar, true);
            Directory.CreateDirectory(sidecar);
            Copy(node, Path.Combine(sidecar, "node.exe"));
            Copy(Path.Combine(repo, "unity", "Tools~", "build", "NODE-LICENSE.txt"), Path.Combine(sidecar, "NODE-LICENSE.txt"));
            Copy(Path.Combine(repo, "package.json"), Path.Combine(sidecar, "package.json"));
            int count = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(repo, "src"), "*.js", SearchOption.AllDirectories))
            {
                Copy(file, Path.Combine(sidecar, Path.GetRelativePath(repo, file)));
                count++;
            }
            foreach (string line in File.ReadAllLines(Path.Combine(repo, "unity", "Tools~", "build", "sidecar-files.txt")))
            {
                string relative = line.Trim();
                if (relative.Length == 0) continue;
                Copy(Path.Combine(repo, relative), Path.Combine(sidecar, relative.Replace("unity/Tools~/", "unity/Tools/")));
                count++;
            }
            Debug.Log("[build] sidecar: node.exe and " + count + " files in " + sidecar);
            return count;
        }

        private static void PutNotes(string repo, string output, bool il2cpp, bool withSidecar)
        {
            string polyHaven = File.ReadAllText(Path.Combine(repo, "unity", "THIRD-PARTY.md"));
            var text = new StringBuilder();
            text.AppendLine("HACS - third-party notes");
            text.AppendLine("========================");
            text.AppendLine();
            if (withSidecar)
            {
                text.AppendLine("Node.js (MIT licence; V8 BSD-3-Clause and the other notices Node's licence lists)");
                text.AppendLine("--------------------------------------------------------------------------------");
                text.AppendLine("The simulation runs in the game's own process. A Node.js 22 sidecar is shipped for the debug producers (-hacsProducer node or twin),");
                text.AppendLine("a process the game then starts and closes itself: Anatomical Warfare_Data/StreamingAssets/sidecar/node.exe, unmodified, from the official Windows");
                text.AppendLine("build (https://nodejs.org). Node's own licence, with the licences of everything it carries, is NODE-LICENSE.txt beside this file");
                text.AppendLine("(and in that folder).");
                text.AppendLine();
            }
            text.AppendLine("Poly Haven assets (CC0 1.0, public domain: no credit is required, given here for the record)");
            text.AppendLine("--------------------------------------------------------------------------------------------");
            text.AppendLine("The forest's trees, plants, rocks and ground, and the Colosseum's sand, stone and sky, are from Poly Haven (https://polyhaven.com),");
            text.AppendLine("made by its artists and released under CC0. The list follows, as the project keeps it.");
            text.AppendLine();
            text.AppendLine(polyHaven);
            text.AppendLine();
            string sound = Path.Combine(repo, "unity", "Assets", "Hacs", "Viewer", "Audio", "THIRD-PARTY-AUDIO.md");
            if (File.Exists(sound)) { text.AppendLine(File.ReadAllText(sound)); text.AppendLine(); }
            text.AppendLine("Unity");
            text.AppendLine("-----");
            text.AppendLine("The player is made with Unity " + Application.unityVersion + " (" + (il2cpp ? "IL2CPP" : "Mono") + " scripting) and its Universal Render Pipeline and Input System packages, under the Unity licence terms of the build's maker.");
            File.WriteAllText(Path.Combine(output, "THIRD-PARTY.txt"), text.ToString());
            if (withSidecar) Copy(Path.Combine(repo, "unity", "Tools~", "build", "NODE-LICENSE.txt"), Path.Combine(output, "NODE-LICENSE.txt"));
            string readme = Path.Combine(repo, "unity", "Tools~", "build", "README-PLAYER.txt");
            if (File.Exists(readme)) Copy(readme, Path.Combine(output, "README.txt"));
        }
    }
}
