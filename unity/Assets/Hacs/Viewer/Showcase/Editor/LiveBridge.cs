using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.SceneManagement;
using UnityEngine;
using Hacs.Prefs;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The live bridge: one editor kept open does every Unity job on command, so that no check pays the minutes of a fresh batch start (and the machine, which holds one
    /// Unity process, never runs two). A client (<c>unity/Tools~/live/bridge.sh</c>) drops one file per command in <c>unity/Live/cmd/</c>; this class runs them one at a time,
    /// oldest first, and writes <c>unity/Live/res/ID.json</c> when each is done. The queue is on disk and the running command's state is in <c>Live/state.json</c>, so a domain
    /// reload in the middle of a command (a compile, Play) resumes it, and a restart of the editor fails it cleanly. See <c>unity/Docs~/lead/live-bridge.md</c>.
    ///
    /// A command is JSON with "id" and "op" (the client makes the id), and:
    ///   "ping"    : answers at once, even when a job runs (the job is named).
    ///   "exec"    : "method": "Full.Type.Name.Method" (a static method without parameters, the kind -executeMethod runs), "args": ["-uiFitOut", "C:/x", ...] (what the tool reads
    ///               through <see cref="EditorArgs.Get"/>; a quit it asks for through <see cref="EditorArgs.Exit"/> is only recorded), "wait": "auto" (default) | "return" | "exit".
    ///               "exit": the job is over when it asks to exit (the async capture tools); "return": when the method returned and the editor is idle (the sync ones). "auto": "exit"
    ///               when the method (or what it calls in its own class, lambdas included) hooks into the editor's update or Play, else "return"; a method that asked to exit is over then either way.
    ///   "refresh" : AssetDatabase.Refresh and the compile it brings; the compile's error lines (CS...) are the result's log and make it an error.
    ///   "play"    : "args": the player's arguments ("-hacsDuel", "duel-colosseum", "-hacsProof", "C:/dir"), "scene" (default the menu scene). Enters Play muted and answers when Play ends;
    ///               with -hacsProof, ok means the dir has proof.ok (PlayerProof leaves Play by itself when it is done).
    ///   "look"    : "look": { ... } is written as Live/look.json for <see cref="LiveLook"/> (its "id" is the command's) and the answer is its done.txt.
    ///   "build"   : <see cref="PlayerBuild.BuildWindows"/> with "args" (-hacsOut, -hacsNoSidecar ...).
    ///   "quit"    : the editor quits (after the answer is written).
    /// Every command may carry "timeout" (seconds).
    /// </summary>
    [InitializeOnLoad]
    public static class LiveBridge
    {
        private const string CsKey = "hacs.bridge.cs";
        private const int LogKeepHead = 150, LogKeepMax = 400, LogLine = 600;
        private static readonly string Folder = LiveRefresh.Folder;
        private static string CmdDir => Path.Combine(Folder, "cmd");
        private static string ResDir => Path.Combine(Folder, "res");
        private static string StateFile => Path.Combine(Folder, "state.json");
        private static string ExitFile => Path.Combine(Folder, "exit.txt");
        private static string BeatFile => Path.Combine(Folder, "bridge.json");

        [Serializable]
        private sealed class Cmd
        {
            public string id = "", op = "", method = "", wait = "auto", scene = "";
            public string[] args = new string[0];
            public int timeout;
        }

        [Serializable]
        private sealed class State
        {
            public string id = "", op = "", method = "", wait = "auto", scene = "", packedArgs = "", look = "", phase = "", error = "";
            public string[] args = new string[0];
            public int timeout, pid;
            public long startTicks, phaseTicks;
            public bool reloaded, sawPlaying, seenBusy, async;
            public List<string> log = new List<string>();
        }

        private static State _state;
        private static double _next, _beat;
        private static bool _quit;

        static LiveBridge()
        {
            if (!LiveRefresh.Active) return;
            Directory.CreateDirectory(CmdDir);
            Directory.CreateDirectory(ResDir);
            EditorApplication.update += Tick;
            Application.logMessageReceived += OnLog;
            AssemblyReloadEvents.beforeAssemblyReload += SaveState;
            CompilationPipeline.compilationStarted += _ => SessionState.SetString(CsKey, "");
            CompilationPipeline.assemblyCompilationFinished += (assembly, messages) =>
            {
                var sb = new StringBuilder(SessionState.GetString(CsKey, ""));
                foreach (CompilerMessage m in messages)
                    if (m.type == CompilerMessageType.Error) sb.Append(m.file).Append('(').Append(m.line).Append("): ").Append(m.message).Append('\n');
                SessionState.SetString(CsKey, sb.ToString());
            };
            Resume();
            // (a look.json left by a look command that is not running now, the editor restarted or reloaded after it: set aside, never applied again)
            if (_state == null || _state.op != "look") LiveLook.Consume();
        }

        // ---- the running command's state, kept across reloads ---------------------------------------------------------------------

        private static void SaveState()
        {
            try { if (_state != null) File.WriteAllText(StateFile, JsonUtility.ToJson(_state)); } catch (IOException) { }
        }

        private static void Resume()
        {
            try
            {
                if (!File.Exists(StateFile)) return;
                var state = new State();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(StateFile), state);
                if (state.id.Length == 0) { File.Delete(StateFile); return; }
                _state = state;
                if (state.pid != Process.GetCurrentProcess().Id)
                {
                    Finish("the editor was restarted while the command ran", true);
                    return;
                }
                state.reloaded = true;
                if (state.packedArgs.Length > 0) EditorArgs.Resume(state.packedArgs, ExitFile);
                state.phaseTicks = DateTime.UtcNow.Ticks;
            }
            catch (Exception e) { Debug.LogWarning("[bridge] state not read: " + e.Message); try { File.Delete(StateFile); } catch (IOException) { } }
        }

        private static void OnLog(string text, string stack, LogType type)
        {
            State s = _state;
            if (s == null) return;
            string prefix = type == LogType.Log ? "" : type == LogType.Warning ? "W: " : "E: ";
            string line = prefix + text;
            if (line.Length > LogLine) line = line.Substring(0, LogLine) + "...";
            if (s.log.Count >= LogKeepMax) s.log.RemoveAt(LogKeepHead);
            s.log.Add(line);
        }

        // ---- the queue -------------------------------------------------------------------------------------------------------------

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_quit || now < _next) return;
            _next = now + 0.2;
            try
            {
                if (now >= _beat) { _beat = now + 2; File.WriteAllText(BeatFile, "{\"pid\":" + Process.GetCurrentProcess().Id + ",\"utc\":\"" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\"}"); }
                AnswerPings();
                if (_state != null)
                {
                    Step();
                    return;
                }
                if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
                string next = Next();
                if (next != null) Begin(next);
            }
            catch (Exception e) { Debug.LogError("[bridge] " + e); if (_state != null) Finish("bridge error: " + e.Message, true); }
        }

        // the oldest command file (by time, then name)
        private static string Next()
        {
            if (!Directory.Exists(CmdDir)) return null;
            string best = null; DateTime bestTime = DateTime.MaxValue;
            foreach (string file in Directory.GetFiles(CmdDir, "*.json"))
            {
                DateTime t = File.GetLastWriteTimeUtc(file);
                if (best == null || t < bestTime || (t == bestTime && string.CompareOrdinal(file, best) < 0)) { best = file; bestTime = t; }
            }
            return best;
        }

        private static void AnswerPings()
        {
            if (!Directory.Exists(CmdDir)) return;
            foreach (string file in Directory.GetFiles(CmdDir, "*.json"))
            {
                string text = ReadStable(file);
                if (text == null || !text.Contains("\"ping\"")) continue;
                Cmd cmd = ParseCmd(text);
                if (cmd == null || cmd.op != "ping") continue;
                File.Delete(file);
                string busy = _state != null ? "busy: " + _state.op + " " + _state.id + " (" + _state.phase + ")" : EditorApplication.isCompiling ? "busy: compiling" : EditorApplication.isUpdating ? "busy: importing" : "idle";
                WriteRes(cmd.id, "ping", true, "", 0, new List<string> { busy, "pid " + Process.GetCurrentProcess().Id + ", unity " + Application.unityVersion + ", playing " + EditorApplication.isPlaying }, null);
            }
        }

        private static string ReadStable(string file)
        {
            try { return File.ReadAllText(file); } catch (IOException) { return null; }
        }

        private static Cmd ParseCmd(string text)
        {
            try { var c = JsonUtility.FromJson<Cmd>(text); return c != null && !string.IsNullOrEmpty(c.id) ? c : null; }
            catch (Exception) { return null; }
        }

        private static void Begin(string file)
        {
            string text = ReadStable(file);
            if (text == null) return;
            Cmd cmd = ParseCmd(text);
            File.Delete(file);
            if (cmd == null)
            {
                string bad = Path.GetFileNameWithoutExtension(file);
                WriteRes(bad, "?", false, "the command file is not JSON with an id", 0, new List<string>(), null);
                return;
            }
            var s = new State
            {
                id = cmd.id, op = cmd.op, method = cmd.method ?? "", wait = string.IsNullOrEmpty(cmd.wait) ? "auto" : cmd.wait, scene = cmd.scene ?? "", args = cmd.args ?? new string[0],
                timeout = cmd.timeout, pid = Process.GetCurrentProcess().Id, startTicks = DateTime.UtcNow.Ticks, phaseTicks = DateTime.UtcNow.Ticks, phase = "begin",
            };
            _state = s;
            try
            {
                switch (cmd.op)
                {
                    case "exec": BeginExec(s); break;
                    case "build": s.method = "Hacs.Viewer.Showcase.Editor.PlayerBuild.BuildWindows"; if (s.timeout <= 0) s.timeout = 3600; BeginExec(s); break;
                    case "refresh":
                        s.phase = "refresh";
                        SaveState();
                        AssetDatabase.Refresh();
                        break;
                    case "play": BeginPlay(s); break;
                    case "look": BeginLook(s, text); break;
                    case "quit":
                        s.phase = "quit";
                        Finish("", false);
                        _quit = true;
                        EditorApplication.delayCall += () => EditorApplication.Exit(0);
                        break;
                    default: Finish("unknown op '" + cmd.op + "' (ping, exec, refresh, play, look, build, quit)", true); break;
                }
            }
            catch (Exception e) { if (_state != null) Finish(Flat(e), true); }
        }

        // ---- exec and build ---------------------------------------------------------------------------------------------------------

        private static MethodInfo Find(string full)
        {
            int dot = full.LastIndexOf('.');
            if (dot <= 0) throw new ArgumentException("method must be Full.Type.Name.Method, not '" + full + "'");
            string typeName = full.Substring(0, dot), name = full.Substring(dot + 1);
            foreach (System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = a.GetType(typeName, false);
                MethodInfo m = t?.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (m != null) return m;
            }
            throw new MissingMethodException("no static parameterless method " + full + " in the loaded assemblies");
        }

        private static void BeginExec(State s)
        {
            MethodInfo method = Find(s.method);
            s.async = s.wait == "exit" || (s.wait == "auto" && HooksIntoEditor(method));
            EditorArgs.Begin(s.args, ExitFile);
            s.packedArgs = EditorArgs.Packed;
            s.phase = "invoked";
            SaveState();
            try { method.Invoke(null, null); }
            catch (TargetInvocationException e) { Finish(Flat(e.InnerException ?? e), true); return; }
            s.phase = "wait";
            s.phaseTicks = DateTime.UtcNow.Ticks;
            SaveState();
        }

        // whether a method starts work that goes on after it returns: it (or what it calls in its own class, lambdas included) adds to EditorApplication.update, delayCall or
        // playModeStateChanged, or enters Play. Read from the method bodies' IL.
        private static bool HooksIntoEditor(MethodBase method) => Hooks(method, method.DeclaringType, new HashSet<MethodBase>(), 0);

        private static bool Hooks(MethodBase m, Type root, HashSet<MethodBase> seen, int depth)
        {
            if (m == null || depth > 8 || !seen.Add(m)) return false;
            byte[] il;
            try { il = m.GetMethodBody()?.GetILAsByteArray(); } catch (Exception) { return false; }
            if (il == null) return false;
            Module module = m.Module;
            for (int i = 0; i + 4 < il.Length; i++)
            {
                int at = -1;
                if (il[i] == 0x28 || il[i] == 0x6F || il[i] == 0x73) at = i + 1;      // call, callvirt, newobj
                else if (il[i] == 0xFE && il[i + 1] == 0x06 && i + 5 < il.Length) at = i + 2; // ldftn: a lambda or a method group
                if (at < 0) continue;
                MethodBase callee;
                try { callee = module.ResolveMethod(BitConverter.ToInt32(il, at)); }
                catch (Exception) { continue; }
                Type owner = callee?.DeclaringType;
                if (owner == null) continue;
                if (owner == typeof(EditorApplication))
                {
                    string n = callee.Name;
                    if (n == "add_update" || n == "add_delayCall" || n == "add_playModeStateChanged" || n == "EnterPlaymode" || n == "set_isPlaying") return true;
                }
                else if (owner == root || owner.DeclaringType == root || owner == root.DeclaringType)
                {
                    if (Hooks(callee, root, seen, depth + 1)) return true;
                }
            }
            return false;
        }

        private static void StepExec(State s)
        {
            int? code = EditorArgs.ExitCode(ExitFile);
            if (code.HasValue) { Finish(code.Value == 0 ? "" : "the tool exited with code " + code.Value, code.Value != 0); return; }
            bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode;
            if (!s.async && !busy && Seconds(s.phaseTicks) > 0.4) Finish("", false);
        }

        // ---- refresh ------------------------------------------------------------------------------------------------------------------

        private static void StepRefresh(State s)
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { s.seenBusy = true; return; }
            if (!s.seenBusy && !s.reloaded && Seconds(s.phaseTicks) < 1.5) return;
            string errors = SessionState.GetString(CsKey, "");
            if (errors.Length > 0)
            {
                foreach (string line in errors.Split('\n')) if (line.Length > 0) s.log.Add(line);
                Finish("compile failed: " + errors.Split('\n')[0], true);
            }
            else if (EditorUtility.scriptCompilationFailed) Finish("script compilation has failed (see the editor's console)", true);
            else Finish("", false);
        }

        // ---- play ---------------------------------------------------------------------------------------------------------------------

        private static void BeginPlay(State s)
        {
            string scenePath = s.scene.Length > 0 ? s.scene : "Assets/Hacs/Menu/Scenes/Menu.unity";
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
            if (scene == null) throw new ArgumentException("no scene at " + scenePath);
            EditorArgs.Begin(s.args, ExitFile);
            s.packedArgs = EditorArgs.Packed;
            // (no sound in automated runs: the editor's master mute where this version has it, and PlayerProof's own silence)
            typeof(EditorUtility).GetProperty("audioMasterMute", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(null, true);
            EditorSceneManager.playModeStartScene = scene;
            s.phase = "play";
            SaveState();
            EditorApplication.EnterPlaymode();
        }

        private static string ArgAfter(State s, string name)
        {
            int at = Array.IndexOf(s.args, name);
            return at >= 0 && at + 1 < s.args.Length ? s.args[at + 1] : null;
        }

        private static void StepPlay(State s)
        {
            bool inPlay = EditorApplication.isPlayingOrWillChangePlaymode;
            if (EditorApplication.isPlaying) s.sawPlaying = true;
            double since = Seconds(s.startTicks);
            if (s.phase == "stopping")
            {
                if (!inPlay) Finish(s.error, true);
                return;
            }
            if (inPlay && since > Limit(s, 1800)) { s.error = "play ran over its " + Limit(s, 1800) + " s"; s.phase = "stopping"; EditorApplication.isPlaying = false; return; }
            if (inPlay) return;
            if (!s.sawPlaying && since < 30) return;     // the editor is still on its way into Play (a reload in between)
            if (!s.sawPlaying) { Finish("Play was never entered", true); return; }
            string proof = ArgAfter(s, "-hacsProof");
            if (proof == null) { Finish("", false); return; }
            if (File.Exists(Path.Combine(proof, "proof.ok"))) Finish("", false);
            else if (File.Exists(Path.Combine(proof, "proof.failed"))) Finish("the proof failed (see proof.txt in " + proof + ")", true);
            else Finish("Play ended with no proof.ok in " + proof, true);
        }

        // ---- look -----------------------------------------------------------------------------------------------------------------------

        private static void BeginLook(State s, string text)
        {
            string body = RawObject(text, "look") ?? "{}";
            // (LiveLook echoes the "id" in done.txt; the command's own replaces any given)
            string stripped = System.Text.RegularExpressions.Regex.Replace(body, "\"id\"\\s*:\\s*\"[^\"]*\"\\s*,?", "");
            string rest = stripped.Substring(stripped.IndexOf('{') + 1);
            body = "{\"id\":\"" + s.id + "\"" + (rest.TrimStart().StartsWith("}", StringComparison.Ordinal) ? "" : ",") + rest;
            s.look = s.id;
            s.phase = "look";
            SaveState();
            File.WriteAllText(Path.Combine(Folder, "look.json"), body);
        }

        private static void StepLook(State s)
        {
            string file = Path.Combine(Folder, "done.txt");
            if (!File.Exists(file)) return;
            string text = ReadStable(file);
            if (text == null || !text.StartsWith(s.id + " ", StringComparison.Ordinal)) return;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length && s.log.Count < LogKeepMax; i++) if (lines[i].Length > 0) s.log.Add(lines[i].Length > LogLine ? lines[i].Substring(0, LogLine) : lines[i]);
            string head = lines[0].Substring(s.id.Length + 1);
            bool bad = head.StartsWith("error", StringComparison.Ordinal);
            Finish(bad ? head : "", bad);
        }

        // the text of the JSON object under a key, braces balanced and strings skipped; null when there is none
        internal static string RawObject(string json, string key)
        {
            int k = json.IndexOf("\"" + key + "\"", StringComparison.Ordinal);
            if (k < 0) return null;
            int open = json.IndexOf('{', k);
            if (open < 0) return null;
            int depth = 0;
            bool inString = false;
            for (int i = open; i < json.Length; i++)
            {
                char c = json[i];
                if (inString) { if (c == '\\') i++; else if (c == '"') inString = false; continue; }
                if (c == '"') inString = true;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return json.Substring(open, i - open + 1);
            }
            return null;
        }

        // ---- the steps and the answer ------------------------------------------------------------------------------------------------

        private static double Seconds(long ticks) => (DateTime.UtcNow.Ticks - ticks) / (double)TimeSpan.TicksPerSecond;

        private static int Limit(State s, int fallback) => s.timeout > 0 ? s.timeout : fallback;

        private static void Step()
        {
            State s = _state;
            if (s == null || _quit) return;
            int fallback = s.op == "refresh" ? 900 : s.op == "look" ? 600 : 1800;
            if (s.op != "play" && Seconds(s.startTicks) > Limit(s, fallback)) { Finish("timed out after " + Limit(s, fallback) + " s", true); return; }
            switch (s.op)
            {
                case "exec":
                case "build":
                    if (s.phase == "wait" || s.phase == "invoked") StepExec(s);
                    break;
                case "refresh": StepRefresh(s); break;
                case "play": StepPlay(s); break;
                case "look": StepLook(s); break;
                default: Finish("lost state for op " + s.op, true); break;
            }
        }

        private static void Finish(string error, bool failed)
        {
            State s = _state;
            if (s == null) return;
            _state = null;
            double ms = (DateTime.UtcNow.Ticks - s.startTicks) / (double)TimeSpan.TicksPerMillisecond;
            if (s.packedArgs.Length > 0) EditorArgs.End();
            if (s.op == "play") { EditorSceneManager.playModeStartScene = null; }
            // (a look is consumed once: its file set aside and its showcase closed, so the next job draws without it)
            if (s.op == "look") LiveLook.Consume();
            try { if (File.Exists(StateFile)) File.Delete(StateFile); } catch (IOException) { }
            WriteRes(s.id, s.op, !failed, error, ms, s.log, s.method.Length > 0 ? s.method : null);
        }

        private static void WriteRes(string id, string op, bool ok, string error, double ms, List<string> log, string method)
        {
            Directory.CreateDirectory(ResDir);
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("\"id\": ").Append(Quote(id)).Append(",\n");
            sb.Append("\"op\": ").Append(Quote(op)).Append(",\n");
            sb.Append("\"ok\": ").Append(ok ? "true" : "false").Append(",\n");
            sb.Append("\"ms\": ").Append(((long)ms).ToString(CultureInfo.InvariantCulture)).Append(",\n");
            sb.Append("\"error\": ").Append(Quote(error ?? "")).Append(",\n");
            if (method != null) sb.Append("\"method\": ").Append(Quote(method)).Append(",\n");
            sb.Append("\"log\": [");
            for (int i = 0; i < log.Count; i++) sb.Append(i == 0 ? "\n" : ",\n").Append(Quote(log[i]));
            sb.Append(log.Count > 0 ? "\n]\n}\n" : "]\n}\n");
            string tmp = Path.Combine(ResDir, id + ".tmp"), res = Path.Combine(ResDir, id + ".json");
            File.WriteAllText(tmp, sb.ToString());
            if (File.Exists(res)) File.Delete(res);
            File.Move(tmp, res);
        }

        internal static string Quote(string text)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in text)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        private static string Flat(Exception e)
        {
            string text = e.GetType().Name + ": " + e.Message;
            return text.Length > 1500 ? text.Substring(0, 1500) : text;
        }
    }
}
