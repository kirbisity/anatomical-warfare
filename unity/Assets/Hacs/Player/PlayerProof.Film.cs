using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsWalk film -hacsShots FILE [-hacsShotsOut DIR] [-hacsShotsOnly a,b] [-hacsShotsEvery N] [-hacsShotsHold] [-hacsShotsJpg [QUALITY]] [-hacsShotsSound]</c>: a list of shots (ShotList) written as numbered pictures, for our own films. It only records: the
    /// fight is the menu's own duel at a seed, fought to its end by the simulation, then watched again in photo mode's replay with the shot's camera. Time is counted in frames, so the same
    /// list gives the same fight and camera on any run. Every N: only each Nth picture (a look at the cameras). Hold: the fight kept after the last shot, and a shot whose words change in FILE
    /// taken again at once, till DIR/stop is there. Sound: what the game sounds like as the shot is watched, as long as its pictures to the sample (DIR/SHOT/sound.wav), and nothing from the
    /// speakers. A shot's pictures are DIR/SHOT/00001.png on; ffmpeg.txt has the line that joins them.
    /// </summary>
    public sealed partial class PlayerProof
    {
        private IEnumerator WalkFilm()
        {
            string file = Argument("-hacsShots");
            ShotList list = null;
            string wrong = file == null ? "-hacsShots FILE is missing" : null;
            if (wrong == null)
                try { list = ShotList.Parse(File.ReadAllText(file)); }
                catch (Exception e) { wrong = file + ": " + e.Message; }
            yield return Step("the list of shots", Say(wrong, list == null ? null : list.Shots.Count + " shots, " + list.Width + "x" + list.Height + " at " + list.Fps));
            if (list == null) yield break;
            string folder = Path.GetFullPath(Argument("-hacsShotsOut") ?? Path.Combine(_dir, "film"));
            string only = Argument("-hacsShotsOnly");
            var fights = new List<List<Shot>>();
            foreach (Shot shot in list.Shots)
            {
                if (only != null && Array.IndexOf(only.Split(','), shot.Name) < 0) continue;
                List<Shot> same = fights.Find(f => f[0].Fight == shot.Fight);
                if (same == null) fights.Add(same = new List<Shot>());
                same.Add(shot);
            }
            Screen.SetResolution(list.Width, list.Height, FullScreenMode.Windowed);
            int vsync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            Action<LiveWatch> before = LiveGame.Configure;
            float dt = 1f / list.Fps;
            LiveGame.Configure = live =>
            {
                before?.Invoke(live);
                live.FixedDt = dt;
                live.Lockstep = true;
                live.ClockFree = true;
                // (a picture takes long to write: the resolution must not follow that time)
                QualityChoice choice = ShowcaseQuality.Choice;
                choice.DynamicResolution = false;
                ShowcaseQuality.Choice = choice;
            };
            try
            {
                foreach (List<Shot> shots in fights)
                {
                    yield return Step("the fight of " + shots[0].Name, FilmFight(shots, Path.GetDirectoryName(Path.GetFullPath(file))));
                    foreach (Shot shot in shots) yield return Step("shot " + shot.Name, FilmShot(shot, list, folder));
                    if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShotsHold") >= 0) yield return FilmHold(file, shots, folder);
                    BattleHud hud = FindAnyObjectByType<BattleHud>();
                    if (hud != null) hud.Photo = false;
                    Time.captureDeltaTime = 0f;
                    yield return Guard(Home(), "back to the menu's home");
                }
            }
            finally
            {
                if (_filmSound != null) Destroy(_filmSound.gameObject);
                LiveGame.Configure = before;
                Time.captureDeltaTime = 0f;
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = target;
            }
        }

        private IEnumerator FilmHold(string file, List<Shot> shots, string folder)
        {
            string stop = Path.Combine(folder, "stop"), done = Path.Combine(folder, "held.txt"), fight = shots[0].Fight;
            var taken = new Dictionary<string, string>();
            foreach (Shot shot in shots) taken[shot.Name] = shot.Text();
            DateTime read = File.GetLastWriteTimeUtc(file);
            File.WriteAllText(done, "ready\n");
            while (!File.Exists(stop))
            {
                yield return new WaitForSecondsRealtime(0.25f);
                DateTime now = File.GetLastWriteTimeUtc(file);
                if (now == read) continue;
                read = now;
                ShotList list = null;
                string wrong = null;
                try { list = ShotList.Parse(File.ReadAllText(file)); }
                catch (Exception e) { wrong = e.Message; }
                if (wrong != null) { File.AppendAllText(done, "wrong: " + wrong + "\n"); continue; }
                foreach (Shot shot in list.Shots)
                {
                    if (taken.TryGetValue(shot.Name, out string was) && was == shot.Text()) continue;
                    taken[shot.Name] = shot.Text();
                    if (shot.Fight != fight) { File.AppendAllText(done, shot.Name + " is another fight's\n"); continue; }
                    yield return Step("shot " + shot.Name + " again", FilmShot(shot, list, folder));
                    File.AppendAllText(done, "taken " + shot.Name + "\n");
                }
            }
        }

        /// <summary>
        /// <c>-hacsWalk pick [-pickLast 60] [-pickShots FILE,FILE] [-pickOut DIR]</c>: which seeds of the Pyongyang duel are worth filming (DuelPick), fought on another thread with no picture;
        /// without files, the game's own lists. DIR (else the proof's) has the lists filled in and pick.txt.
        /// </summary>
        private IEnumerator WalkPick() { yield return Step("sixty duels fought, the best three", PickSeeds()); }

        private IEnumerator PickSeeds()
        {
            string film = Path.Combine(Application.streamingAssetsPath, "Film"), folder = Path.GetFullPath(Argument("-pickOut") ?? _dir), data = CSharpSim.DataDir;
            string[] lists = Argument("-pickShots")?.Split(',') ?? new[] { Path.Combine(film, "pyongyang-duel.txt"), Path.Combine(film, "pyongyang-take.txt") };
            int last = int.TryParse(Argument("-pickLast"), out int asked) ? asked : 60;
            // (a player's pack is under its data path, which only this thread may ask for)
            string pack = Path.Combine(Application.dataPath, "Hacs", "Pack"), assets = Application.isEditor ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "assets")) : pack;
            var said = new System.Text.StringBuilder();
            float began = Time.realtimeSinceStartup;
            Task task = Task.Run(() =>
            {
                CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
                var host = new Hacs.Game.Host.LiveHostData(name => File.ReadAllText(Path.Combine(data, name)), path => File.ReadAllText(File.Exists(Path.Combine(pack, path)) ? Path.Combine(pack, path) : Path.Combine(assets, path)));
                DuelPick.Pick(host, "mingGuandao", "ronin", "pyongyang", 0, 2, last, lists, folder, line => said.Append(line).Append('\n'));
            });
            while (!task.IsCompleted) yield return null;
            File.WriteAllText(Path.Combine(folder, "pick.txt"), said.ToString());
            Expect(!task.IsFaulted, task.Exception?.InnerException?.ToString());
            Note((Time.realtimeSinceStartup - began).ToString("F0", CultureInfo.InvariantCulture) + " s; " + string.Join("; ", Array.FindAll(said.ToString().Split('\n'), l => l.StartsWith("choice", StringComparison.Ordinal) || l.StartsWith("no clean", StringComparison.Ordinal))));
        }

        private static string Argument(string name)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private IEnumerator Say(string wrong, string note)
        {
            Expect(wrong == null, wrong);
            Note(note);
            yield break;
        }

        // The duel as Deadliest Warrior's screen asks for it (VersusStage.Request), watched, and fought past the last moment the shots show.
        private IEnumerator FilmFight(List<Shot> shots, string beside)
        {
            Shot first = shots[0];
            GameRequest request;
            if (first.Battle != null)
            {
                // (a custom battle as the setup screen keeps it, its general played: he gives his order by its key)
                request = GameRequest.Custom(File.ReadAllText(Path.Combine(beside, first.Battle)), first.Seed, 0);
                request.Still = first.Still;
            }
            else if (first.Level != null)
            {
                request = BigBattle.Of(first.Level);
                request.Seed = first.Seed;
            }
            else
            {
                request = (first.Red + first.Blue).IndexOf('.') >= 0 ? VersusOf(first.Red, first.Blue, first.Place, first.Seed, first.Red + "-" + first.Blue)
                    : GameRequest.Versus(first.Red, first.Blue, first.Place, first.Seed, -1);
                request.FaceOff = Hacs.Menu.Setup.VersusStage.FaceOff;
                Hacs.Prefs.BattleSky.PickWeather(first.Place, first.Weather);
                Hacs.Prefs.BattleSky.Pick(first.Place, first.Hour);
            }
            Expect(MenuRouter.StartGame(request), "the fight was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            LiveWatch live = LiveGameFlow.Running.Watch;
            Expect(live.FixedDt > 0f, "the fight does not run on the frames' own time");
            Time.captureDeltaTime = live.FixedDt;
            if (first.Order != null)
            {
                yield return Until(() => live.Shown != null && live.Shown.FrameCount * live.Shown.FrameSeconds >= first.OrderAt, 60, "the moment of the order");
                string key = null;
                for (int i = 0; i < Hacs.Game.Host.HostSpec.CommandOrderCount; i++) if (Hacs.Game.Host.HostSpec.CommandOrderKind(i) == first.Order) key = Hacs.Game.Host.HostSpec.CommandOrderKey(i);
                Expect(key != null, "no key gives " + first.Order);
                // (An order nobody can give is refused, not filmed as if it had been: a side of fewer than four, WORLD.standard.minSide, has no commander.)
                Expect(CSharpSim.Data.Battle != null && CSharpSim.Data.Battle.CanCommand, "the man played cannot give the order " + first.Order + ": " + CSharpSim.Data.Battle?.Barred);
                live.Pad.Keys.Press(key, live.Now);
                yield return null;
                yield return null;
                live.Pad.Keys.Release(key, live.Now);
            }
            double last = 0;
            foreach (Shot shot in shots) last = Math.Max(last, shot.FightAt(shot.Length));
            // (a second past the end keeps the last man standing in it; a fight shorter than its shots is said below)
            double Held() => live.Shown == null ? 0 : (live.Shown.FrameCount - 1) * (double)live.Shown.FrameSeconds;
            yield return Until(() => Held() >= last + 1, 1200, "the fight to its last shot");
            LiveBanner banner = live.Shown.Banner;
            Note("seed " + first.Seed + ", " + Held().ToString("F1", CultureInfo.InvariantCulture) + " s held, " + (LiveGameFlow.Decided(banner) ? banner.text : "not decided yet"));
            BattleHud hud = FindAnyObjectByType<BattleHud>();
            Expect(hud != null, "no battle screen");
            hud.Photo = true;
            Expect(hud.Replay(true), "the fight cannot be watched again");
        }

        private IEnumerator FilmShot(Shot shot, ShotList list, string folder)
        {
            BattleHud hud = FindAnyObjectByType<BattleHud>();
            Expect(hud != null && hud.ReplayShown != null, "no replay");
            string own = Path.Combine(folder, shot.Name);
            Directory.CreateDirectory(own);
            foreach (string old in Directory.GetFiles(own)) if (old.EndsWith(".png", StringComparison.Ordinal) || old.EndsWith(".jpg", StringComparison.Ordinal)) File.Delete(old);
            int jpg = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShotsJpg") < 0 ? 0 : int.TryParse(Argument("-hacsShotsJpg"), out int asked) ? Mathf.Clamp(asked, 1, 100) : 96;
            string kind = jpg > 0 ? ".jpg" : ".png";
            hud.PlayShot(shot, shot.Before);
            hud.Quiet();
            double half = 0.5 / list.Fps;
            bool sound = Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShotsSound") >= 0;
            if (sound)
            {
                if (_filmSound == null) _filmSound = new GameObject("Film sound").AddComponent<FilmSound>();
                _filmSound.Begin(() => hud != null && hud.ReplayShown != null && hud.ReplayShown.Film != null && hud.ReplayShown.FilmAt >= -half, shot.Frames(list.Fps));
            }
            int frames = shot.Frames(list.Fps), made = 0, every = int.TryParse(Argument("-hacsShotsEvery"), out int n) && n > 1 ? n : 1;
            // (the live bridge's editor is a batch run: no frame's end comes there, and the cameras are drawn into a texture)
            bool batch = Application.isBatchMode;
            var end = new WaitForEndOfFrame();
            var writer = new FilmWriter(jpg);
            var clock = new System.Diagnostics.Stopwatch();
            while (made < frames)
            {
                if (batch) yield return null; else yield return end;
                if (hud.ReplayShown == null || hud.ReplayShown.Film == null) break;
                if (hud.ReplayShown.FilmAt < -half) continue;
                string to = Path.Combine(own, (++made).ToString("00000", CultureInfo.InvariantCulture) + (batch ? ".png" : kind));
                clock.Start();
                if ((made - 1) % every != 0) continue;
                if (batch) { BatchShot(to, list.Width, list.Height); continue; }
                Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                Expect(picture.width == list.Width && picture.height == list.Height, "the pictures are " + picture.width + "x" + picture.height);
                writer.Write(to, picture);
                Destroy(picture);
            }
            while (!writer.Done) yield return null;
            clock.Stop();
            Expect(writer.Wrong == null, writer.Wrong);
            if (sound) Note(_filmSound.Write(Path.Combine(own, "sound.wav")));
            File.WriteAllText(Path.Combine(own, "ffmpeg.txt"), "ffmpeg -y -framerate " + list.Fps + " -i \"" + Path.Combine(own, "%05d" + kind) + "\"" + (sound ? " -i \"" + Path.Combine(own, "sound.wav") + "\" -c:a aac -b:a 256k" : "") + " -c:v libx264 -crf 16 -preset slow -pix_fmt yuv420p \"" + own + ".mp4\"\n");
            double took = Math.Max(0.001, clock.Elapsed.TotalSeconds);
            Note(made + " pictures in " + own + ", " + (made / took).ToString("F1", CultureInfo.InvariantCulture) + " a second (" + took.ToString("F0", CultureInfo.InvariantCulture) + " s, " + writer.Waited.ToString("F0", CultureInfo.InvariantCulture) + " of them waiting for the " + kind.Substring(1) + "s to be written), cloth " + ClothSwitch.Mode + (ClothSwitch.Ready ? " (" + ClothSwitch.Says?.Invoke() + ")" : " (no solver)"));
            Expect(made >= frames - 1, made + " of " + frames + " pictures");
        }

        private FilmSound _filmSound;

        /// <summary>
        /// What the listener hears, made frame by frame with the pictures (Unity's AudioRenderer: each captured frame's own length of sound, however long the frame took), kept while a shot runs.
        /// Nothing goes to the speakers while it is up, so the game's own mute is lifted for it.
        /// </summary>
        private sealed class FilmSound : MonoBehaviour
        {
            private readonly List<float> _heard = new List<float>();
            private Func<bool> _on;
            private int _left, _channels = 2, _rate;
            // (what came of each drawn frame, said with the sound: none asked for, refused, not the shot's)
            private int _none, _refused, _outside, _kept;
            private double _owed;
            private float _volume;
            private bool _muted, _up;

            public void Begin(Func<bool> on, int frames)
            {
                _on = on;
                _left = frames;
                _heard.Clear();
                _none = _refused = _outside = _kept = 0;
                if (_up) return;
                _channels = Channels(AudioSettings.speakerMode);
                _rate = AudioSettings.outputSampleRate;
                _up = AudioRenderer.Start();
                Expect(_up, "the sound cannot be made with the pictures here");
                _volume = AudioListener.volume;
                AudioListener.volume = 1f;
                var audio = Hacs.Viewer.Audio.HacsAudio.Current;
                if (audio == null) return;
                _muted = audio.Settings.Muted;
                audio.Settings.Muted = false;
            }

            private void LateUpdate()
            {
                if (!_up) return;
                int samples = AudioRenderer.GetSampleCountForCaptureFrame();
                // (where Unity says none, the frame's own length counted here)
                _owed += _rate * (double)Time.captureDeltaTime;
                int due = (int)_owed;
                _owed -= due;
                if (samples <= 0) { _none++; samples = due; }
                if (samples <= 0) return;
                using (var made = new Unity.Collections.NativeArray<float>(samples * _channels, Unity.Collections.Allocator.Temp))
                {
                    if (!AudioRenderer.Render(made)) { _refused++; return; }
                    if (_left <= 0 || _on == null || !_on()) { _outside++; return; }
                    _left--;
                    _kept++;
                    for (int i = 0; i < made.Length; i++) _heard.Add(made[i]);
                }
            }

            private static int Channels(AudioSpeakerMode mode)
            {
                switch (mode)
                {
                    case AudioSpeakerMode.Mono: return 1;
                    case AudioSpeakerMode.Quad: return 4;
                    case AudioSpeakerMode.Surround: return 5;
                    case AudioSpeakerMode.Mode5point1: return 6;
                    case AudioSpeakerMode.Mode7point1: return 8;
                    default: return 2;
                }
            }

            /// <summary>The shot's sound as a 16-bit file; what it is, in words. A film whose sound is empty is a fault, and says where it was lost.</summary>
            public string Write(string path)
            {
                string frames = _kept + " frames of sound; " + _none + " Unity gave no length for, " + _refused + " it would not make, " + _outside + " outside the shot, " + _left + " wanting; frame "
                    + Time.captureDeltaTime.ToString("F4", CultureInfo.InvariantCulture) + " s, " + AudioSettings.speakerMode + ", listener at " + AudioListener.volume.ToString("F1", CultureInfo.InvariantCulture) + (AudioListener.pause ? " and paused" : "");
                Expect(_heard.Count > 0, "no sound: " + frames);
                double sum = 0;
                float peak = 0;
                using (var w = new BinaryWriter(File.Create(path)))
                {
                    void Mark(string four) => w.Write(System.Text.Encoding.ASCII.GetBytes(four));
                    int bytes = _heard.Count * 2;
                    Mark("RIFF"); w.Write(36 + bytes); Mark("WAVE"); Mark("fmt ");
                    w.Write(16); w.Write((short)1); w.Write((short)_channels); w.Write(_rate); w.Write(_rate * _channels * 2); w.Write((short)(_channels * 2)); w.Write((short)16);
                    Mark("data"); w.Write(bytes);
                    foreach (float v in _heard) { w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f)); sum += v * v; peak = Mathf.Max(peak, Mathf.Abs(v)); }
                }
                return string.Format(CultureInfo.InvariantCulture, "sound {0:F2} s at {1} Hz, rms {2:F4}, peak {3:F3}", _heard.Count / (double)_channels / _rate, _rate, Math.Sqrt(sum / _heard.Count), peak) + " (" + frames + ")" + (peak <= 0f ? ": SILENT" : "");
            }

            private void OnDestroy()
            {
                if (!_up) return;
                AudioRenderer.Stop();
                AudioListener.volume = _volume;
                var audio = Hacs.Viewer.Audio.HacsAudio.Current;
                if (audio != null) audio.Settings.Muted = _muted;
            }
        }

        /// <summary>The film's pictures packed and written on other threads, a few at a time; the game waits where they fall behind, so none is lost.</summary>
        private sealed class FilmWriter
        {
            private const int AtOnce = 6;
            private readonly SemaphoreSlim _room = new SemaphoreSlim(AtOnce);
            private readonly System.Collections.Concurrent.ConcurrentBag<byte[]> _spare = new System.Collections.Concurrent.ConcurrentBag<byte[]>();
            private readonly int _jpg;
            private int _going;
            private volatile string _wrong;

            public FilmWriter(int jpg) { _jpg = jpg; }
            public double Waited { get; private set; }
            public string Wrong => _wrong;
            public bool Done => Volatile.Read(ref _going) == 0;

            public void Write(string path, Texture2D picture)
            {
                var wait = System.Diagnostics.Stopwatch.StartNew();
                _room.Wait();
                Waited += wait.Elapsed.TotalSeconds;
                Unity.Collections.NativeArray<byte> raw = picture.GetRawTextureData<byte>();
                if (!_spare.TryTake(out byte[] bytes) || bytes.Length != raw.Length) bytes = new byte[raw.Length];
                raw.CopyTo(bytes);
                UnityEngine.Experimental.Rendering.GraphicsFormat format = picture.graphicsFormat;
                uint width = (uint)picture.width, height = (uint)picture.height;
                Interlocked.Increment(ref _going);
                Task.Run(() =>
                {
                    try { File.WriteAllBytes(path, _jpg > 0 ? ImageConversion.EncodeArrayToJPG(bytes, format, width, height, 0, _jpg) : ImageConversion.EncodeArrayToPNG(bytes, format, width, height)); }
                    catch (Exception e) { _wrong = e.ToString(); }
                    finally { _spare.Add(bytes); _room.Release(); Interlocked.Decrement(ref _going); }
                });
            }
        }
    }
}
