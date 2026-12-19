using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// (v13 proof) The mounted pilot fight's rider from the side, his horse with its stirrups and then remade without them (HorseInfo.Stirrups false, through
    /// <see cref="FighterRebuilder.RebuildFighter"/>, the v14 rebuild path):
    ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.V13Proof.Stirrups -captureOut DIR [-man 0] [-frame 300]
    /// Needs graphics (no -nographics). Writes stirrups-with.png and stirrups-without.png.
    /// </summary>
    public static class V13Proof
    {
        private const int Width = 1200, Height = 900;

        public static void Stirrups()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            int man = int.Parse(Argument("-man") ?? "0"), frame = int.Parse(Argument("-frame") ?? "300");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer");
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = Width / (float)Height;
            int tick = 0;
            void Shoot(string name)
            {
                if (!viewer.Bodies.HeadFrame(man, out BoneFrame f)) throw new InvalidOperationException("fighter " + man + " has no lofted body");
                var forward = new Vector2((float)f.X.X, (float)f.X.Z);
                viewer.Rig.Follow = false;
                viewer.Rig.Target = new Vector3((float)f.Origin.X, (float)f.Origin.Y - 1.2f, (float)f.Origin.Z);
                // from his left side, a little ahead
                viewer.Rig.Yaw = Mathf.Atan2(forward.y, forward.x) + Mathf.Deg2Rad * float.Parse(Argument("-yaw") ?? "70");
                viewer.Rig.Pitch = 0.12f;
                viewer.Rig.Distance = float.Parse(Argument("-distance") ?? "2.6");
                viewer.Rig.Zoom = 1f;
                viewer.DrawFrame();
                viewer.ViewCamera.Render();
                var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                RenderTexture.active = null;
                string path = Path.Combine(outDir, name + ".png");
                File.WriteAllBytes(path, image.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(image);
                Debug.Log("[v13proof] " + path + ": " + viewer.Source.Fighter(man).Name + ", stirrups " + viewer.Source.Fighter(man).Horse?.Stirrups);
            }
            void Tick()
            {
                try
                {
                    switch (tick++)
                    {
                        case 0:
                            int index = -1;
                            for (int i = 0; i < viewer.ReplayCount; i++) if (viewer.ReplayName(i) == "mounted") index = i;
                            if (index < 0) throw new InvalidOperationException("no mounted replay");
                            viewer.Open(index);
                            viewer.Playback.Playing = false;
                            viewer.Playback.SeekFrame(frame);
                            viewer.Rig.Follow = true;
                            viewer.SnapCamera();
                            viewer.DrawFrame();
                            return;
                        case 1:
                            Shoot("stirrups-with");
                            for (int i = 0; i < viewer.Source.FighterCount; i++)
                                if (viewer.Source.Fighter(i).Horse != null) viewer.Source.Fighter(i).Horse.Stirrups = false;
                            viewer.Rebuilder.RebuildFighter(viewer.Source, man);
                            viewer.DrawFrame();
                            return;
                        case 2:
                            viewer.DrawFrame();
                            return;
                        default:
                            Shoot("stirrups-without");
                            EditorApplication.update -= Tick;
                            viewer.ViewCamera.targetTexture = null;
                            target.Release();
                            global::Hacs.Prefs.EditorArgs.Exit(0);
                            return;
                    }
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[v13proof] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        /// <summary>A recorded bout with Guan Yu's v13 face colour on his record and, for the bruise shot, his face read as struck hard on his own left (EraExpr side 1).</summary>
        private sealed class Struck : IFrameSource
        {
            private readonly IFrameSource _inner;
            private readonly int _man;
            private readonly bool _bruised;
            public Struck(IFrameSource inner, int man, bool bruised) { _inner = inner; _man = man; _bruised = bruised; }
            public string Title => _inner.Title;
            public string Key => _inner.Key + (_bruised ? "-struck" : "");
            public int FrameCount => _inner.FrameCount;
            public bool Live => _inner.Live;
            public int FighterCount => _inner.FighterCount;
            public float FrameSeconds => _inner.FrameSeconds;
            public ArenaInfo Arena => _inner.Arena;
            public FighterInfo Fighter(int index) => _inner.Fighter(index);
            public IReadOnlyList<WeaponInfo> Weapons => _inner.Weapons;
            public IReadOnlyList<FightEvent> Events => _inner.Events;
            public bool HasArms => _inner.HasArms;
            public bool HasExprFor(int fighter) => fighter == _man || _inner.HasExprFor(fighter);
            public bool ReadExpr(int frame, int fighter, FaceExprFrame into)
            {
                bool read = _inner.ReadExpr(frame, fighter, into);
                if (fighter != _man) return read;
                if (!read) { Array.Clear(into.Weights, 0, 10); into.Weights[4] = 1; into.Lid = 0; into.Mouth = 0; into.Brow = 0; into.Flush = 0; }
                into.Damage = _bruised ? 1 : 0;
                return true;
            }
            public EraExpr ReadEraExpr(int frame, int fighter) => fighter == _man && _bruised ? new EraExpr(EraExpr.SideLeft, 0) : _inner.ReadEraExpr(frame, fighter);
            public IReadOnlyList<ShieldInfo> Shields => _inner.Shields;
            public double DrawAt => _inner.DrawAt;
            public FrameBuffer CreateBuffer() => _inner.CreateBuffer();
            public void ReadFrame(int frame, FrameBuffer into) => _inner.ReadFrame(frame, into);
        }

        /// <summary>
        /// (v13 proof) Guan Yu, recorded by the C# sim from the roster (on foot against a knight), with his face colour as v13 carries it (set on the read record: the
        /// recorder writes v12): a three-quarter close-up of his face and neck (neck.png), and a wider shot with his face struck on his left (struck-a.png, struck-b.png,
        /// the camera 45 degrees either side of his face), his left hand, left elbow and head marked in marks.txt (pixel x, y from the top left):
        ///   Unity -batchmode -projectPath unity -executeMethod Hacs.Viewer.Editor.V13Proof.GuanYu -captureOut DIR [-frame 60]
        /// </summary>
        public static void GuanYu()
        {
            string outDir = Argument("-captureOut") ?? throw new ArgumentException("-captureOut <dir> is required");
            int frame = int.Parse(Argument("-frame") ?? "60");
            Directory.CreateDirectory(outDir);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene(ViewerSceneBuilder.ScenePath);
            var viewer = UnityEngine.Object.FindAnyObjectByType<BattleViewer>() ?? throw new InvalidOperationException("no BattleViewer");
            var data = CSharpSim.Data;
            DataNode roster = Hacs.Sim.Foundation.Data.ParseJson(data.ReadData("roster.json"), "roster");
            var entries = new StringBuilder();
            foreach (DataNode unit in roster["tables"]["WARRIORS"].Items)
            {
                string key = unit["key"].Text();
                if (key != "guanYu" && key != "kirbis") continue;
                string inputs = HostRecorder.Json(unit["inputs"]);
                if (entries.Length > 0) entries.Append(',');
                entries.Append("{\"inputs\":").Append(inputs).Append(",\"corner\":\"").Append(key == "kirbis" ? "blue" : "red").Append("\"}");
            }
            string setup = "{\"mode\":\"sandbox\",\"scenario\":null,\"muster\":null,\"entries\":[" + entries + "],\"seed\":3,\"place\":null}";
            var none = new OrderedSet<double>();
            var start = new BattleStart
            {
                Key = "v13-guanyu", Title = "v13 Guan Yu", Made = "createSim", Driver = "replay",
                Make = () => LiveSetup.CreateSim(LiveSetup.Read(Hacs.Sim.Foundation.Data.ParseJson(setup, "v13"), null), data.T, data.Ai, data.ReadData),
                Step = w => { Hacs.Game.SimStep.ThinkAll(data.Ai, w, 1.0 / 60, none); Hacs.Sim.Engine.Stepping.Step(w, 1.0 / 60); },
            };
            byte[] bytes = BattleRecorder.RecordBytes(data.T, data.Faces, start, new BattleRun { Steps = frame + 30, Stride = 1 }, out _);
            RecordedJsFrames record = RecordedJsFrames.FromBytes(bytes);
            int man = -1;
            for (int i = 0; i < record.FighterCount; i++) if (record.Fighter(i).Name == "Guan Yu") man = i;
            if (man < 0) throw new InvalidOperationException("no Guan Yu in the record");
            record.Fighter(man).FaceColor = 0xffb06c48;
            const int W = 1200, H = 900;
            var target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            viewer.ViewCamera.targetTexture = target;
            viewer.ViewCamera.aspect = W / (float)H;
            var marks = new StringBuilder();
            var shots = new Queue<(string Name, bool Bruised, float Yaw, float Distance, float Down)>();
            shots.Enqueue(("neck-plain", false, 35f, 0.6f, 0.16f));
            shots.Enqueue(("neck", false, 35f, 0.6f, 0.16f));
            shots.Enqueue(("struck-a", true, 45f, 1.7f, 0.35f));
            shots.Enqueue(("struck-b", true, -45f, 1.7f, 0.35f));
            (string Name, bool Bruised, float Yaw, float Distance, float Down)? current = null;
            string opened = null;
            void Tick()
            {
                try
                {
                    if (current == null)
                    {
                        if (shots.Count == 0)
                        {
                            File.WriteAllText(Path.Combine(outDir, "marks.txt"), marks.ToString());
                            EditorApplication.update -= Tick;
                            viewer.ViewCamera.targetTexture = null;
                            target.Release();
                            global::Hacs.Prefs.EditorArgs.Exit(0);
                            return;
                        }
                        var next = shots.Dequeue();
                        // (the untinted control first: his record without the face colour)
                        record.Fighter(man).FaceColor = next.Name == "neck-plain" ? 0u : 0xffb06c48;
                        string open = next.Bruised + "/" + record.Fighter(man).FaceColor;
                        if (opened != open)
                        {
                            viewer.Open(new Struck(record, man, next.Bruised));
                            viewer.Playback.Playing = false;
                            opened = open;
                        }
                        viewer.Playback.SeekFrame(frame);
                        viewer.Rig.Follow = true;
                        viewer.SnapCamera();
                        viewer.DrawFrame();
                        current = next;
                        return;
                    }
                    var now = current.Value;
                    current = null;
                    if (!viewer.Bodies.HeadFrame(man, out BoneFrame f)) throw new InvalidOperationException("Guan Yu has no lofted body");
                    var forward = new Vector2((float)f.X.X, (float)f.X.Z);
                    viewer.Rig.Follow = false;
                    viewer.Rig.Target = new Vector3((float)f.Origin.X, (float)f.Origin.Y - now.Down, (float)f.Origin.Z);
                    viewer.Rig.Yaw = Mathf.Atan2(forward.y, forward.x) + Mathf.Deg2Rad * now.Yaw;
                    viewer.Rig.Pitch = now.Name.StartsWith("neck") ? -0.05f : 0.08f;
                    viewer.Rig.Distance = now.Distance;
                    viewer.Rig.Zoom = 1f;
                    viewer.DrawFrame();
                    viewer.ViewCamera.Render();
                    var image = new Texture2D(W, H, TextureFormat.RGB24, false);
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                    RenderTexture.active = null;
                    File.WriteAllBytes(Path.Combine(outDir, now.Name + ".png"), image.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(image);
                    float[] p = viewer.Bodies.Posed.Particles;
                    foreach ((string label, int at) in new[] { ("lHand", Hacs.Sim.P.LHand), ("lElbow", Hacs.Sim.P.LElbow), ("rHand", Hacs.Sim.P.RHand), ("head", Hacs.Sim.P.Head) })
                    {
                        int k = man * FrameBuffer.ParticleFloats + at * 3;
                        Vector3 s = viewer.ViewCamera.WorldToScreenPoint(new Vector3(p[k], p[k + 1], p[k + 2]));
                        marks.Append(now.Name).Append('\t').Append(label).Append('\t').Append(Mathf.RoundToInt(s.x)).Append('\t').Append(Mathf.RoundToInt(H - s.y)).Append('\t').Append(s.z.ToString("0.00")).Append('\n');
                    }
                    Debug.Log("[v13proof] " + now.Name + ": Guan Yu (fighter " + man + "), face colour " + record.Fighter(man).FaceColor.ToString("x8") + ", bruised " + now.Bruised);
                }
                catch (Exception e)
                {
                    EditorApplication.update -= Tick;
                    Debug.LogError("[v13proof] " + e);
                    global::Hacs.Prefs.EditorArgs.Exit(1);
                }
            }
            EditorApplication.update += Tick;
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }
    }
}
