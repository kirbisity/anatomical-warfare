using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// The live loop's tests (slice LS2): EditMode tests run in the one editor kept open, no second Unity. Write <c>unity/Live/tests.json</c> as
    /// <c>{"id":"x","filter":"Hacs.Viewer.Tests.LiveFramesTests"}</c> (a test, fixture or namespace name; several with '|'); the results go to
    /// <c>unity/Live/tests.txt</c>, its first line "id passed/failed/skipped", then each failure's message. Batch mode only with -hacsLive.
    /// </summary>
    [InitializeOnLoad]
    public static class LiveTests
    {
        private static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Live"));
        private static double _next;
        private static bool _running;

        [Serializable] private class Ask { public string id = "", filter = ""; }

        static LiveTests()
        {
            if (Application.isBatchMode && Array.IndexOf(Environment.GetCommandLineArgs(), "-hacsLive") < 0) return;
            EditorApplication.update += Tick;
        }

        private static void Tick()
        {
            if (_running || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.25;
            string file = Path.Combine(Folder, "tests.json");
            if (!File.Exists(file)) return;
            string stamp = File.GetLastWriteTimeUtc(file).Ticks.ToString();
            if (SessionState.GetString("hacs.live.tests", "") == stamp) return;
            SessionState.SetString("hacs.live.tests", stamp);
            var ask = JsonUtility.FromJson<Ask>(File.ReadAllText(file));
            _running = true;
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var report = new Report(ask.id, Path.Combine(Folder, "tests.txt"), () => _running = false);
            api.RegisterCallbacks(report);
            var filter = new Filter { testMode = TestMode.EditMode };
            if (!string.IsNullOrEmpty(ask.filter)) filter.groupNames = new[] { "^(" + ask.filter.Replace(".", "[.]") + ")" };
            api.Execute(new ExecutionSettings(filter) { runSynchronously = true });
        }

        private sealed class Report : ICallbacks
        {
            private readonly string _id, _path;
            private readonly Action _done;
            private readonly StringBuilder _failures = new StringBuilder();
            private readonly System.Diagnostics.Stopwatch _watch = System.Diagnostics.Stopwatch.StartNew();

            public Report(string id, string path, Action done) { _id = id; _path = path; _done = done; }

            public void RunStarted(ITestAdaptor testsToRun) { }

            public void RunFinished(ITestResultAdaptor result)
            {
                File.WriteAllText(_path, _id + " " + result.PassCount + " passed, " + result.FailCount + " failed, " + result.SkipCount + " skipped, " + result.InconclusiveCount + " inconclusive in " + _watch.Elapsed.TotalSeconds.ToString("0.0") + " s\n" + _failures);
                _done();
            }

            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.HasChildren) return;
                if (result.TestStatus == TestStatus.Failed) _failures.Append("FAILED ").Append(result.FullName).Append(": ").Append(result.Message).Append('\n').Append(result.StackTrace).Append('\n');
                if (!string.IsNullOrEmpty(result.Output)) _failures.Append(result.Name).Append(": ").Append(result.Output.Trim()).Append('\n');
            }
        }
    }
}
