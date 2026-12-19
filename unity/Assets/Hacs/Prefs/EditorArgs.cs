using System;
using System.IO;
using System.Text;

namespace Hacs.Prefs
{
    /// <summary>
    /// The one place a tool reads its command-line arguments from (the live bridge's shim). A kept-open editor has no command line of its own for a job, so the bridge
    /// (Viewer/Showcase/Editor/LiveBridge.cs) puts the job's arguments in a process environment variable, which survives the domain reloads that Play and a compile bring,
    /// and <see cref="Get"/> returns those while a bridge job runs and the real command line otherwise (a batch run, a built player: nothing changes for them).
    /// <see cref="Exit"/> is the same for a batch tool's quit: the editor's own exit in a batch run, a recorded exit code under the bridge (the editor stays open).
    /// </summary>
    public static class EditorArgs
    {
        public const string ArgsVar = "HACS_BRIDGE_ARGS", ExitVar = "HACS_BRIDGE_EXIT";
        private const char Sep = '\u001f';

        /// <summary>The arguments as a program was started with them: the bridge's job arguments while one runs, else <see cref="Environment.GetCommandLineArgs"/>.</summary>
        public static string[] Get()
        {
            string packed = Environment.GetEnvironmentVariable(ArgsVar);
            return string.IsNullOrEmpty(packed) ? Environment.GetCommandLineArgs() : Parse(packed);
        }

        /// <summary>Whether a bridge job is running (its arguments are set).</summary>
        public static bool Bridged => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(ArgsVar));

        /// <summary>The job's arguments as the variable holds them, null when no job runs.</summary>
        public static string Packed => Environment.GetEnvironmentVariable(ArgsVar);

        /// <summary>The job's arguments in one string (a marker first, so that no arguments at all is still a value).</summary>
        public static string Pack(string[] args)
        {
            var sb = new StringBuilder();
            sb.Append(Sep);
            if (args != null) for (int i = 0; i < args.Length; i++) { if (i > 0) sb.Append(Sep); sb.Append(args[i]); }
            return sb.ToString();
        }

        /// <summary>The arguments of a packed string, with the program's name first as a command line has it.</summary>
        public static string[] Parse(string packed)
        {
            string body = packed.Length > 0 && packed[0] == Sep ? packed.Substring(1) : packed;
            string[] items = body.Length == 0 ? new string[0] : body.Split(Sep);
            var all = new string[items.Length + 1];
            all[0] = "Unity";
            Array.Copy(items, 0, all, 1, items.Length);
            return all;
        }

        /// <summary>Begin a bridge job: its arguments set, and the file its exit code is written to (an earlier one removed).</summary>
        public static void Begin(string[] args, string exitFile)
        {
            try { if (File.Exists(exitFile)) File.Delete(exitFile); } catch (IOException) { }
            Resume(Pack(args), exitFile);
        }

        /// <summary>Set the job's arguments as <see cref="Packed"/> returned them (a job a reload interrupted).</summary>
        public static void Resume(string packed, string exitFile)
        {
            Environment.SetEnvironmentVariable(ExitVar, exitFile);
            Environment.SetEnvironmentVariable(ArgsVar, packed);
        }

        public static void End()
        {
            Environment.SetEnvironmentVariable(ArgsVar, null);
            Environment.SetEnvironmentVariable(ExitVar, null);
        }

        /// <summary>The exit code a bridge job has asked for, or null while it has not.</summary>
        public static int? ExitCode(string exitFile)
        {
            try { return File.Exists(exitFile) && int.TryParse(File.ReadAllText(exitFile).Trim(), out int code) ? code : (int?)null; }
            catch (IOException) { return null; }
        }

        /// <summary>
        /// A batch tool's quit. Under the bridge the code is only written down (the editor stays open and the bridge answers the job); otherwise
        /// <c>EditorApplication.Exit(code)</c> (called by name, as this assembly has no engine reference).
        /// </summary>
        public static void Exit(int code)
        {
            string file = Environment.GetEnvironmentVariable(ExitVar);
            if (Bridged && !string.IsNullOrEmpty(file))
            {
                try { File.WriteAllText(file, code.ToString()); } catch (IOException) { }
                return;
            }
            Type editor = Type.GetType("UnityEditor.EditorApplication, UnityEditor");
            System.Reflection.MethodInfo exit = editor?.GetMethod("Exit", new[] { typeof(int) });
            if (exit == null) throw new InvalidOperationException("EditorArgs.Exit(" + code + ") outside the editor");
            exit.Invoke(null, new object[] { code });
        }
    }
}
