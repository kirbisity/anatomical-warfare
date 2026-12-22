using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The live loop's first half (slice F4): one GUI editor is kept open, and an agent that has changed a script or a shader touches <c>unity/Live/refresh</c>; the
    /// editor, which looks for changed files by itself only when its window is given the focus, then imports and compiles. What the compiler said is written to
    /// <c>unity/Live/compile.txt</c> (its last line "ok" or "failed"), so nobody reads the editor's log for it. In batch mode only with -hacsLive.
    /// </summary>
    [InitializeOnLoad]
    public static class LiveRefresh
    {
        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Live"));
        /// <summary>
        /// The live loop runs in a GUI editor, and in a batch-mode one started with -hacsLive (kept open, no -quit). The editor's own command line, not EditorArgs.Get():
        /// under a bridge job that is the job's args, and the reload Play brings then left the bridge unhooked, its heartbeat stopped for good (live1).
        /// </summary>
        public static bool Active => !Application.isBatchMode || Array.IndexOf(Environment.GetCommandLineArgs(), "-hacsLive") >= 0;
        private static double _next;
        private static readonly StringBuilder Said = new StringBuilder();

        static LiveRefresh()
        {
            if (!Active) return;
            EditorApplication.update += Tick;
            CompilationPipeline.compilationStarted += _ => Said.Clear();
            CompilationPipeline.assemblyCompilationFinished += (assembly, messages) =>
            {
                foreach (CompilerMessage m in messages) if (m.type == CompilerMessageType.Error) Said.Append(m.message).Append('\n');
            };
            CompilationPipeline.compilationFinished += _ => Write(Said.Length > 0 ? Said + "failed" : "compiled");
            // (a reload that came through: the assemblies now loaded are the files' own)
            if (Directory.Exists(Folder) && !EditorUtility.scriptCompilationFailed) Write("ok " + DateTime.Now.ToString("HH:mm:ss"));
        }

        private static void Write(string text)
        {
            try { if (Directory.Exists(Folder)) File.WriteAllText(Path.Combine(Folder, "compile.txt"), text + "\n"); } catch (IOException) { }
        }

        // (slice V1) Live/build (its text: an id) builds the Windows player from the editor kept open (PlayerBuild.Build, the default folder) and answers in Live/build.txt:
        // the machine runs one Unity process, so the build is not a second one.
        private static void Build()
        {
            string file = Path.Combine(Folder, "build");
            if (!File.Exists(file) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            string stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString();
            if (SessionState.GetString("hacs.live.build", "") == stamp) return;
            SessionState.SetString("hacs.live.build", stamp);
            string id = File.ReadAllText(file).Trim();
            string answer = Path.Combine(Folder, "build.txt");
            File.WriteAllText(answer, id + " building\n");
            try { PlayerBuild.Build(PlayerBuild.DefaultOut); File.WriteAllText(answer, id + " ok " + DateTime.Now.ToString("HH:mm:ss") + "\n"); }
            catch (Exception e) { File.WriteAllText(answer, id + " failed: " + e + "\n"); }
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.2;
            Build();
            string file = Path.Combine(Folder, "refresh");
            if (!File.Exists(file)) return;
            string stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString();
            if (SessionState.GetString("hacs.live.refresh", "") == stamp) return;
            SessionState.SetString("hacs.live.refresh", stamp);
            if (EditorApplication.isCompiling) return;
            Write("refreshing");
            AssetDatabase.Refresh();
            LiveLook.Rerun();
            if (!EditorApplication.isCompiling) Write((EditorUtility.scriptCompilationFailed ? "failed" : "ok ") + DateTime.Now.ToString("HH:mm:ss"));
        }
    }
}
