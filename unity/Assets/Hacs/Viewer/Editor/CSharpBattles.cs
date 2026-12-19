using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// Slice G10: the battles the C# simulation fought (unity/Tools~/battles: `record` writes &lt;battle&gt;/cs.bytes and cs.json; jsbattle.mjs the JS's
    /// js.bytes and js.json beside them) played in the Battle scene in a batch editor, each to the end of its record (its verdict and the tail after it):
    ///   Unity.exe -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.CSharpBattles.Run -battles DIR -captureOut DIR -ffmpeg EXE
    ///       [-only a,b] [-clipFps 30] [-clipWidth 1280] [-clipHeight 720]
    /// For each battle: the record's men and sides against the C# world's (cs.json, written from the world as made: a mismatch fails the run);
    /// every frame at the clip's rate (<c>-clipFps</c>, 30: every other frame of a 60 Hz record, each of a stride-2 one) drawn as the viewer draws it, timed (DrawFrame, the camera's render and a pixel read back, as ViewerCapture.Bench
    /// times a frame) and piped to ffmpeg as the clip (clip.mp4, real time); then stills of the C# record and of the JS's at the same times (the
    /// start, a quarter, a half and three quarters of the C#'s verdict time, then each run's own verdict and end), put side by side by ffmpeg
    /// (sheet.jpg: the C# above, the JS below), and frames.json with the frame times (median, p99). One draw an editor tick (DrawMeshInstanced
    /// queues until the tick's end: ViewerCapture's rule). Needs a graphics device (no -nographics); exits the editor itself.
    /// </summary>
    public static class CSharpBattles
    {
        [Serializable] private class VerdictJson { public string winner; public string how; public double time; public int step; }
        [Serializable] private class StopJson { public string type; public string message; public string site; public int step; }
        [Serializable] private class RunJson
        {
            public string fight, title, made, driver, tree;
            public int men, red, blue, riders, steps, frames, stride, events;
            public VerdictJson verdict;
            public StopJson stop;
        }

        [Serializable] private class WatchFound { public string kind, corner, what; public int fighter, step; public double x, z; }
        [Serializable] private class WatchJson { public int steps; public string said; public WatchFound[] found; }

        private sealed class Battle
        {
            public string Key, Dir, OutDir;
            public RunJson Cs, Js;
            public WatchJson Watch;
            public RecordedJsFrames Record, JsRecord;
            public Process Ffmpeg;
            public Stream Pipe;
            public int Next, Every;
            public readonly List<double> Ms = new List<double>();
            public readonly List<(string File, string Label)> Stills = new List<(string, string)>();
            /// <summary>The first of each kind record --watch found (Tools~/battles/Watch.cs), each a still at its step: watch.jpg.</summary>
            public readonly List<(string File, string Label)> WatchStills = new List<(string, string)>();
            /// <summary>After the clip: one draw (or the end's work) a tick.</summary>
            public readonly Queue<Action> Work = new Queue<Action>();
            public bool Clipped;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static string F(double x, string format = "0.00") => x.ToString(format, CultureInfo.InvariantCulture);

        private static bool Verdicted(RunJson run) => run?.verdict != null && run.verdict.step > 0;

        private static string VerdictSaid(RunJson run) =>
            run == null ? "-" : Verdicted(run) ? (run.verdict.winner ?? "draw") + " (" + run.verdict.how + ") at step " + run.verdict.step
            : run.stop != null && !string.IsNullOrEmpty(run.stop.type) ? "stopped at step " + run.stop.step : "none in " + run.steps + " steps";

        /// <summary>The Battle scene opened with its shaders compiled before the first draw (ViewerCapture's way).</summary>
        private static BattleViewer OpenScene()
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            BattleViewer viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer in " + ViewerSceneBuilder.ScenePath);
            foreach (string name in new[] { BattleViewer.InstancedShader, BattleViewer.SkinnedShader, "Hacs/SkyEnv", "Hacs/EnvPost", "Hacs/SteelCube", "Hacs/Grass", "Hacs/Crowns", "Hacs/Trunks", "Hacs/Rocks", "Hacs/Land" })
            {
                Shader shader = Shader.Find(name) ?? throw new InvalidOperationException("shader " + name + " is missing");
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("shader " + name + " does not compile");
            }
            return viewer;
        }

        public static void Run()
        {
            string battlesDir = Argument("-battles") ?? throw new ArgumentException("-battles <dir> is required");
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            string ffmpeg = Argument("-ffmpeg") ?? "ffmpeg";
            double clipFps = double.Parse(Argument("-clipFps") ?? "30", CultureInfo.InvariantCulture);
            int width = int.Parse(Argument("-clipWidth") ?? "1280", CultureInfo.InvariantCulture), height = int.Parse(Argument("-clipHeight") ?? "720", CultureInfo.InvariantCulture);
            string[] only = Argument("-only")?.Split(',');
            var queue = new Queue<string>();
            var dirs = new List<string>(Directory.GetDirectories(battlesDir));
            dirs.Sort(StringComparer.Ordinal);
            foreach (string dir in dirs) // js-for-of
            {
                if (only != null && Array.IndexOf(only, Path.GetFileName(dir)) < 0) continue;
                if (File.Exists(Path.Combine(dir, "cs.bytes")) && File.Exists(Path.Combine(dir, "cs.json"))) queue.Enqueue(dir);
            }
            Directory.CreateDirectory(outDir);
            BattleViewer viewer = OpenScene();
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = width / (float)height;
            var shot = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var raw = new byte[width * height * 4];
            var table = new StringBuilder("| Battle | Men (red, blue) | Steps | Frames drawn | Frame ms median | p99 | mean | max | C# verdict | JS verdict | Watch |\n|---|---|---:|---:|---:|---:|---:|---:|---|---|---|\n");
            Battle battle = null;
            int failures = 0;

            // a still: the record at the frame, the camera put on the fight at once, drawn and saved
            void Still(Battle b, RecordedJsFrames record, string who, string what, int frame, List<(string File, string Label)> into = null)
            {
                if (viewer.Source != record) viewer.Open(record);
                viewer.Playback.Playing = false;
                frame = Math.Clamp(frame, 0, record.FrameCount - 1);
                viewer.Playback.SeekFrame(frame);
                viewer.SnapCamera();
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                RenderTexture.active = target;
                shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                RenderTexture.active = null;
                into ??= b.Stills;
                string file = Path.Combine(b.OutDir, (into == b.Stills ? "still-" : "watch-") + (who == "C#" ? "cs" : "js") + "-" + into.Count + "-" + what + "-f" + frame + ".png");
                File.WriteAllBytes(file, shot.EncodeToPNG());
                into.Add((file, who + " " + what + " " + F(frame * record.FrameSeconds, "0.0") + " s"));
            }

            void Done(Battle b)
            {
                Sheet(ffmpeg, b.Key, b.Stills, Path.Combine(b.OutDir, "sheet.jpg"), 6, b.JsRecord != null ? 2 : 1);
                if (b.WatchStills.Count > 0) Sheet(ffmpeg, b.Key, b.WatchStills, Path.Combine(b.OutDir, "watch.jpg"), b.WatchStills.Count, 1);
                b.Ms.Sort();
                int n = b.Ms.Count;
                double mean = 0;
                foreach (double ms in b.Ms) mean += ms; // js-for-of
                mean /= Math.Max(1, n);
                double median = n == 0 ? 0 : b.Ms[n / 2], p99 = n == 0 ? 0 : b.Ms[Math.Min(n - 1, (int)Math.Ceiling(n * 0.99) - 1)], max = n == 0 ? 0 : b.Ms[n - 1];
                string json = "{\"battle\":\"" + b.Key + "\",\"men\":" + b.Record.FighterCount + ",\"red\":" + b.Cs.red + ",\"blue\":" + b.Cs.blue + ",\"frames\":" + b.Record.FrameCount + ",\"drawn\":" + n
                    + ",\"clipEvery\":" + b.Every + ",\"width\":" + width + ",\"height\":" + height + ",\"msMedian\":" + F(median, "0.000") + ",\"msP99\":" + F(p99, "0.000") + ",\"msMean\":" + F(mean, "0.000") + ",\"msMax\":" + F(max, "0.000")
                    + ",\"gpu\":\"" + SystemInfo.graphicsDeviceName.Replace("\"", "'") + "\",\"look\":\"" + (viewer.Official ? "official" : "classic") + "\"}\n";
                File.WriteAllText(Path.Combine(b.OutDir, "frames.json"), json);
                table.Append("| ").Append(b.Key).Append(" | ").Append(b.Record.FighterCount).Append(" (").Append(b.Cs.red).Append(", ").Append(b.Cs.blue).Append(") | ").Append(b.Cs.steps).Append(" | ").Append(n)
                    .Append(" | ").Append(F(median)).Append(" | ").Append(F(p99)).Append(" | ").Append(F(mean)).Append(" | ").Append(F(max)).Append(" | ").Append(VerdictSaid(b.Cs)).Append(" | ").Append(VerdictSaid(b.Js)).Append(" | ").Append(b.Watch == null ? "-" : string.IsNullOrEmpty(b.Watch.said) ? "nothing" : b.Watch.said).Append(" |\n");
                Debug.Log("[g10] " + b.Key + ": " + json.Trim());
            }

            // the clip closed, then the stills a tick each, then the sheet and the numbers
            void AfterClip(Battle b)
            {
                b.Pipe.Close();
                b.Ffmpeg.WaitForExit();
                if (b.Ffmpeg.ExitCode != 0) throw new InvalidOperationException(b.Key + ": ffmpeg (the clip) exited " + b.Ffmpeg.ExitCode);
                viewer.CameraDt = null;
                int verdictFrame = Verdicted(b.Cs) ? b.Cs.verdict.step / Math.Max(1, b.Cs.stride) : b.Record.FrameCount - 1;
                int[] at = { 0, verdictFrame / 4, verdictFrame / 2, verdictFrame * 3 / 4 };
                string[] names = { "start", "quarter", "half", "three-quarters" };
                string csOwn = Verdicted(b.Cs) ? "verdict-" + (b.Cs.verdict.winner ?? "draw") : "no-verdict";
                for (int i = 0; i < at.Length; i++)
                {
                    int frame = at[i];
                    string name = names[i];
                    b.Work.Enqueue(() => Still(b, b.Record, "C#", name, frame));
                }
                b.Work.Enqueue(() => Still(b, b.Record, "C#", csOwn, verdictFrame));
                b.Work.Enqueue(() => Still(b, b.Record, "C#", "end", b.Record.FrameCount - 1));
                string jsBytes = Path.Combine(b.Dir, "js.bytes");
                if (b.Js != null && File.Exists(jsBytes))
                {
                    b.JsRecord = RecordedJsFrames.FromFile(jsBytes);
                    int jsVerdict = Verdicted(b.Js) ? b.Js.verdict.step / Math.Max(1, b.Js.stride) : b.JsRecord.FrameCount - 1;
                    string jsOwn = Verdicted(b.Js) ? "verdict-" + (b.Js.verdict.winner ?? "draw") : "no-verdict";
                    for (int i = 0; i < at.Length; i++)
                    {
                        int frame = at[i];
                        string name = names[i];
                        b.Work.Enqueue(() => Still(b, b.JsRecord, "JS", name, frame));
                    }
                    b.Work.Enqueue(() => Still(b, b.JsRecord, "JS", jsOwn, jsVerdict));
                    b.Work.Enqueue(() => Still(b, b.JsRecord, "JS", "end", b.JsRecord.FrameCount - 1));
                }
                if (b.Watch?.found != null)
                {
                    // the first of each kind, at its step (frozen and floating name the man; still, the end)
                    var kinds = new List<string>();
                    foreach (WatchFound found in b.Watch.found) // js-for-of
                    {
                        if (kinds.Contains(found.kind) || kinds.Count >= 4) continue;
                        kinds.Add(found.kind);
                        int frame = found.step / Math.Max(1, b.Cs.stride);
                        string what = found.kind + "-man" + found.fighter + "-step" + found.step;
                        b.Work.Enqueue(() => Still(b, b.Record, "C#", what, frame, b.WatchStills));
                    }
                }
                b.Work.Enqueue(() => Done(b));
            }

            void Begin(string dir)
            {
                var b = new Battle { Key = Path.GetFileName(dir), Dir = dir, OutDir = Path.Combine(outDir, Path.GetFileName(dir)) };
                Directory.CreateDirectory(b.OutDir);
                b.Cs = JsonUtility.FromJson<RunJson>(File.ReadAllText(Path.Combine(dir, "cs.json")));
                string jsJson = Path.Combine(dir, "js.json");
                if (File.Exists(jsJson)) b.Js = JsonUtility.FromJson<RunJson>(File.ReadAllText(jsJson));
                string watchJson = Path.Combine(dir, "watch.json");
                if (File.Exists(watchJson)) b.Watch = JsonUtility.FromJson<WatchJson>(File.ReadAllText(watchJson));
                b.Record = RecordedJsFrames.FromFile(Path.Combine(dir, "cs.bytes"));
                // the record's men and sides are the C# world's (cs.json: the world as made), and its frames the run's
                int red = 0, blue = 0;
                for (int i = 0; i < b.Record.FighterCount; i++)
                {
                    if (b.Record.Fighter(i).Corner == 0) red++;
                    else blue++;
                }
                if (b.Record.FighterCount != b.Cs.men || red != b.Cs.red || blue != b.Cs.blue || b.Record.FrameCount != b.Cs.frames)
                {
                    Debug.LogError("[g10] " + b.Key + ": the record holds " + b.Record.FighterCount + " men (" + red + " red, " + blue + " blue) and " + b.Record.FrameCount + " frames; the C# world "
                        + b.Cs.men + " (" + b.Cs.red + ", " + b.Cs.blue + "), " + b.Cs.frames);
                    failures++;
                    return;
                }
                viewer.Open(b.Record);
                viewer.Playback.Playing = false;
                b.Every = Math.Max(1, (int)Math.Round(1.0 / (clipFps * b.Record.FrameSeconds)));
                viewer.CameraDt = b.Every * b.Record.FrameSeconds;
                string clip = Path.Combine(b.OutDir, "clip.mp4");
                float fps = 1f / (b.Every * b.Record.FrameSeconds);
                var info = new ProcessStartInfo(ffmpeg, "-loglevel error -y -f rawvideo -pix_fmt rgba -s " + width + "x" + height + " -r " + F(fps, "0.###") + " -i - -vf vflip -c:v libx264 -preset veryfast -crf 22 -pix_fmt yuv420p \"" + clip + "\"")
                {
                    UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true,
                };
                b.Ffmpeg = Process.Start(info);
                b.Pipe = b.Ffmpeg.StandardInput.BaseStream;
                battle = b;
                Debug.Log("[g10] " + b.Key + ": " + b.Record.FighterCount + " men (" + red + " red, " + blue + " blue, as the C# world), " + b.Record.FrameCount + " frames; the clip at " + F(fps, "0.#") + " fps");
            }

            void Tick()
            {
                try
                {
                    if (battle == null)
                    {
                        while (battle == null && queue.Count > 0) Begin(queue.Dequeue());
                        if (battle != null) return;
                        EditorApplication.update -= Tick;
                        File.WriteAllText(Path.Combine(outDir, "battles.md"), table.ToString());
                        viewer.ViewCamera.targetTexture = null;
                        target.Release();
                        global::Hacs.Prefs.EditorArgs.Exit(failures == 0 ? 0 : 1);
                        return;
                    }
                    Battle b = battle;
                    int last = b.Record.FrameCount - 1;
                    if (b.Next <= last)
                    {
                        // a clip frame: drawn, rendered and a pixel read back (timed), then the whole picture read for the clip
                        int frame = b.Next;
                        viewer.Playback.SeekFrame(frame);
                        if (frame == 0) viewer.SnapCamera();
                        var clock = Stopwatch.StartNew();
                        viewer.DrawFrame();
                        viewer.ViewCamera.Render();
                        RenderTexture.active = target;
                        pixel.ReadPixels(new Rect(width / 2, height / 2, 1, 1), 0, 0);
                        double ms = clock.Elapsed.TotalMilliseconds;
                        shot.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                        RenderTexture.active = null;
                        // (the first ten drawn are not counted: shaders and meshes made on first use)
                        if (frame >= 10 * b.Every) b.Ms.Add(ms);
                        shot.GetRawTextureData<byte>().CopyTo(raw);
                        b.Pipe.Write(raw, 0, raw.Length);
                        b.Next = frame == last ? last + 1 : Math.Min(last, frame + b.Every);
                        return;
                    }
                    if (!b.Clipped)
                    {
                        b.Clipped = true;
                        AfterClip(b);
                        return;
                    }
                    if (b.Work.Count > 0) b.Work.Dequeue()();
                    if (b.Work.Count == 0) battle = null;
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[g10] " + (battle?.Key ?? "") + ": " + e);
                    try { battle?.Pipe?.Close(); } catch (Exception) { }
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>The stills side by side (ffmpeg: each 640x360 with its label, a row a run): sheet.jpg.</summary>
        private static void Sheet(string ffmpeg, string key, List<(string File, string Label)> stills, string sheet, int columns, int rows)
        {
            var args = new StringBuilder("-loglevel error -y");
            foreach ((string file, string _) in stills) args.Append(" -i \"").Append(file).Append('"'); // js-for-of
            var graph = new StringBuilder();
            for (int i = 0; i < stills.Count; i++)
            {
                string label = stills[i].Label.Replace(":", " ").Replace("'", " ").Replace(",", " ");
                graph.Append('[').Append(i).Append(":v]scale=640:360,drawtext=fontfile='C\\:/Windows/Fonts/arial.ttf':text='").Append(label)
                    .Append("':x=12:y=12:fontsize=26:fontcolor=white:box=1:boxcolor=black@0.55:boxborderw=6[v").Append(i).Append("];");
            }
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++) graph.Append("[v").Append(r * columns + c).Append(']');
                // (hstack takes two or more: one still alone passes through)
                graph.Append(columns > 1 ? "hstack=inputs=" + columns : "null").Append("[r").Append(r).Append(']').Append(r + 1 < rows ? ";" : "");
            }
            string output = "[r0]";
            if (rows > 1)
            {
                graph.Append(';');
                for (int r = 0; r < rows; r++) graph.Append("[r").Append(r).Append(']');
                graph.Append("vstack=inputs=").Append(rows).Append("[out]");
                output = "[out]";
            }
            args.Append(" -filter_complex \"").Append(graph).Append("\" -map \"").Append(output).Append("\" -frames:v 1 -q:v 3 \"").Append(sheet).Append('"');
            var info = new ProcessStartInfo(ffmpeg, args.ToString()) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            using Process process = Process.Start(info);
            string errors = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0) throw new InvalidOperationException(key + ": ffmpeg (the sheet) exited " + process.ExitCode + ": " + errors);
        }
    }
}
