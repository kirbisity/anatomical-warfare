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
    /// <c>-hacsWalk film -hacsShots FILE [-hacsShotsOut DIR] [-hacsShotsOnly a,b] [-hacsShotsEvery N] [-hacsShotsHold] [-hacsShotsJpg [QUALITY]] [-hacsShotsSound [-hacsShotsTone] [-hacsShotsNoClock]]</c>: a list of shots (ShotList) written as numbered pictures, for our own films. It only records: the
    /// fight is the menu's own duel at a seed, fought to its end by the simulation, then watched again in photo mode's replay with the shot's camera. Time is counted in frames, so the same
    /// list gives the same fight and camera on any run. Every N: only each Nth picture (a look at the cameras). Hold: the fight kept after the last shot, and a shot whose words change in FILE
    /// taken again at once, till DIR/stop is there. Sound: what the game sounds like as the shot is watched, as long as its pictures to the sample (DIR/SHOT/sound.wav), and nothing from the
    /// speakers; a shot whose sound is silent is a fault. Tone: a plain tone of 440 Hz under the first shot, to tell a dead recorder from sounds of ours that do not play. A shot the renderer leaves silent is watched again in real time, this program muted meanwhile in Windows' own mixer (WindowsQuiet); NoClock: it is not. A shot's pictures are DIR/SHOT/00001.png on; ffmpeg.txt has the line that joins them.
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
        /// <summary><c>-hacsWalk quiet</c>: whether this player can mute itself in Windows' own mixer and gets its voice back. The game's own volume is at nothing all the while, so it is silent either way.</summary>
        private IEnumerator WalkQuiet() { yield return Step("the player muted in Windows' mixer", Quieted()); }

        private IEnumerator Quieted()
        {
            AudioListener.volume = 0f;
            (int Streams, int Muted) Ask(bool? mute) => Task.Run(() => WindowsQuiet.Of(mute)).GetAwaiter().GetResult();
            (int streams, int muted) before = Ask(null);
            double limit = Time.realtimeSinceStartupAsDouble + 10;
            while (before.streams == 0 && Time.realtimeSinceStartupAsDouble < limit) { yield return new WaitForSecondsRealtime(0.25f); before = Ask(null); }
            Expect(before.streams > 0, "Windows' mixer has no stream of this program");
            bool was = before.muted == before.streams;
            if (!was) QuietMark.Put();
            var said = new List<string>();
            bool held = true;
            for (int i = 0; i < 9; i++)
            {
                (int streams, int muted) now = Ask(i == 0 ? true : (bool?)null);
                said.Add(now.muted + "/" + now.streams);
                held &= now.streams > 0 && now.muted == now.streams;
                yield return new WaitForSecondsRealtime(0.25f);
            }
            (int streams, int muted) after = Ask(was);
            if (!was && after.streams > 0 && after.muted == 0) QuietMark.Take();
            Note("before " + before.muted + "/" + before.streams + " streams muted, asked " + string.Join(" ", said) + ", given back " + after.muted + "/" + after.streams);
            Expect(held, "a stream was not muted while it was asked to be");
            Expect(after.streams > 0 && after.muted == (was ? after.streams : 0), "its voice was not given back");
        }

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
            Hacs.Viewer.Showcase.Places.PlaceHours.Weather = null;
            GameRequest request;
            if (first.Battle != null)
            {
                // (a custom battle as the setup screen keeps it, its general played: he gives his order by its key)
                string kept = File.ReadAllText(Path.Combine(beside, first.Battle));
                request = GameRequest.Custom(kept, first.Seed, 0);
                request.Still = first.Still;
                // (the shot's own weather and hour over the file's, as the setup screen's picks are)
                string map = System.Text.RegularExpressions.Regex.Match(kept, "\"map\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
                Hacs.Viewer.Showcase.Places.PlaceHours.Weather = first.Weather;
                Hacs.Prefs.BattleSky.Pick(map, first.Hour);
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
                _filmSound.Begin(!_toned && Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShotsTone") >= 0, () => hud != null && hud.ReplayShown != null && hud.ReplayShown.Film != null && hud.ReplayShown.FilmAt >= -half, shot.Frames(list.Fps));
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
            string silent = null;
            if (sound)
            {
                _toned = true;
                string wav = Path.Combine(own, "sound.wav");
                Note("with the pictures: " + _filmSound.Write(wav, out bool heard));
                if (!heard && Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsShotsNoClock") >= 0) silent = "the shot is silent with its pictures, and was not watched by the clock (-hacsShotsNoClock)";
                else if (!heard)
                {
                    // (the renderer gave nothing: the shot is watched once more by the clock, as a player watches it in photo mode, and what the listener hears is kept)
                    yield return FilmHeard(shot, list, hud);
                    Note("by the clock: " + _filmSound.Write(wav, out heard));
                    if (!heard) silent = "the shot is silent both ways";
                }
            }
            File.WriteAllText(Path.Combine(own, "ffmpeg.txt"), "ffmpeg -y -framerate " + list.Fps + " -i \"" + Path.Combine(own, "%05d" + kind) + "\"" + (sound ? " -i \"" + Path.Combine(own, "sound.wav") + "\" -c:a aac -b:a 256k" : "") + " -c:v libx264 -crf 16 -preset slow -pix_fmt yuv420p \"" + own + ".mp4\"\n");
            double took = Math.Max(0.001, clock.Elapsed.TotalSeconds);
            Note(made + " pictures in " + own + ", " + (made / took).ToString("F1", CultureInfo.InvariantCulture) + " a second (" + took.ToString("F0", CultureInfo.InvariantCulture) + " s, " + writer.Waited.ToString("F0", CultureInfo.InvariantCulture) + " of them waiting for the " + kind.Substring(1) + "s to be written), cloth " + ClothSwitch.Mode + (ClothSwitch.Ready ? " (" + ClothSwitch.Says?.Invoke() + ")" : " (no solver)"));
            Expect(made >= frames - 1, made + " of " + frames + " pictures");
            Expect(silent == null, silent);
        }

        private FilmSound _filmSound;
        private bool _toned;

        /// <summary>The shot watched again in real time for its sound alone: the replay goes by the clock, and nothing reaches the speakers.</summary>
        private IEnumerator FilmHeard(Shot shot, ShotList list, BattleHud hud)
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            float dt = live.FixedDt, capture = Time.captureDeltaTime;
            int target = Application.targetFrameRate;
            // (no sample goes to the device before Windows has this program muted; where it cannot be, the pass is not made)
            _filmSound.ByClock();
            double asked = Time.realtimeSinceStartupAsDouble + 5;
            while (!_filmSound.Hush() && Time.realtimeSinceStartupAsDouble < asked) yield return null;
            if (!_filmSound.Quiet) { _filmSound.ByFrames(); Expect(false, "the shot is silent with its pictures, and Windows would not mute this program to watch it by the clock: " + _filmSound.Mixer); }
            _filmSound.Open();
            try
            {
                live.FixedDt = 0f;
                Time.captureDeltaTime = 0f;
                Application.targetFrameRate = Mathf.RoundToInt((float)list.Fps);
                hud.PlayShot(shot, Math.Max(0.5, shot.Before));
                bool begun = false;
                double limit = Time.realtimeSinceStartupAsDouble + shot.Before + shot.Length * 3 + 30;
                while (hud != null && hud.ReplayShown != null && hud.ReplayShown.Film != null && Time.realtimeSinceStartupAsDouble < limit)
                {
                    if (!begun && hud.ReplayShown.FilmAt >= 0) { begun = true; _filmSound.From(AudioSettings.dspTime - hud.ReplayShown.FilmAt); }
                    yield return null;
                    _filmSound.Watch();
                    Expect(_filmSound.Quiet, "Windows no longer has this program muted: " + _filmSound.Mixer);
                }
                double tail = Time.realtimeSinceStartupAsDouble + 0.3;
                while (Time.realtimeSinceStartupAsDouble < tail) yield return null;
                _filmSound.Take(shot.Length);
            }
            finally
            {
                _filmSound.ByFrames();
                live.FixedDt = dt;
                Time.captureDeltaTime = capture;
                Application.targetFrameRate = target;
            }
        }

        /// <summary>
        /// What the listener hears, made frame by frame with the pictures (Unity's AudioRenderer: each captured frame's own length of sound, however long the frame took), kept while a shot runs.
        /// Nothing goes to the speakers while it is up, so the game's own mute is lifted for it.
        /// </summary>
        private sealed class FilmSound : MonoBehaviour
        {
            private const float ToneHz = 440f, ToneLevel = 0.1f;
            private readonly List<float> _heard = new List<float>();
            private Func<bool> _on;
            private int _left, _channels = 2, _rate;
            // (what came of each drawn frame, said with the sound: none asked for, refused, not the shot's)
            private int _none, _refused, _outside, _kept;
            // (what the game's own sound did meanwhile: the audio clock, the takes and thuds started, the most sources playing at once)
            private double _owed, _dsp;
            private int _takes, _thuds, _clipless, _most;
            private float _volume;
            private bool _muted, _up, _held, _byClock;
            private AudioSource _tone;
            private Tap _tap;
            private double _from;

            private static Hacs.Viewer.Audio.HacsAudio Game => Hacs.Viewer.Audio.HacsAudio.Current;

            public void Begin(bool tone, Func<bool> on, int frames)
            {
                _on = on;
                _left = frames;
                _byClock = false;
                if (!_held)
                {
                    _held = true;
                    _volume = AudioListener.volume;
                    if (Game != null) _muted = Game.Settings.Muted;
                }
                _channels = Channels(AudioSettings.speakerMode);
                _rate = AudioSettings.outputSampleRate;
                ByFrames();
                Expect(_up, "the sound cannot be made with the pictures here");
                AudioListener.volume = 1f;
                Tone(tone);
                Clear();
            }

            private void Clear()
            {
                // (every shot: a fight's sound made anew has read the command line's mute again)
                if (Game != null) Game.Settings.Muted = false;
                _heard.Clear();
                _none = _refused = _outside = _kept = _most = 0;
                _dsp = AudioSettings.dspTime;
                if (Game != null) { _takes = Game.TakesStarted; _thuds = Game.ThudsStarted; _clipless = Game.NoClip; }
            }

            private void Tone(bool on)
            {
                if (_tone != null) { Destroy(_tone.gameObject); _tone = null; }
                if (!on) return;
                var wave = new float[_rate];
                for (int i = 0; i < wave.Length; i++) wave[i] = ToneLevel * Mathf.Sin(2f * Mathf.PI * ToneHz * i / _rate);
                AudioClip clip = AudioClip.Create("a known tone", wave.Length, 1, _rate, false);
                clip.SetData(wave, 0);
                _tone = new GameObject("A known tone").AddComponent<AudioSource>();
                _tone.clip = clip;
                _tone.loop = true;
                _tone.spatialBlend = 0f;
                _tone.bypassReverbZones = true;
                _tone.priority = 0;
                _tone.Play();
            }

            // ---- by the clock: what the listener hears, taken as it plays and kept from the speakers

            private sealed class Tap : MonoBehaviour
            {
                public readonly List<float> Heard = new List<float>();
                public double First = double.NaN;
                public int Channels = 2;

                private void OnAudioFilterRead(float[] data, int channels)
                {
                    lock (Heard)
                    {
                        if (double.IsNaN(First)) First = AudioSettings.dspTime;
                        Channels = channels;
                        Heard.AddRange(data);
                    }
                    Array.Clear(data, 0, data.Length);
                }
            }

            /// <summary>Whether Windows has every stream of this program muted, as last read back; what it said.</summary>
            public bool Quiet { get; private set; }
            public string Mixer { get; private set; } = "";
            private bool _wasMuted, _hushed;
            private int _streams;
            private double _look;
            private string _quiet;

            private static (int Streams, int Muted) Windows(bool? mute) => Task.Run(() => WindowsQuiet.Of(mute)).GetAwaiter().GetResult();

            private void Read(bool? mute)
            {
                try
                {
                    (int streams, int muted) = Windows(mute);
                    _streams = streams;
                    Mixer = muted + " of " + streams + " streams muted";
                    Quiet = streams > 0 && muted == streams;
                }
                catch (Exception e) { Quiet = false; _streams = 0; Mixer = e.Message; }
            }

            /// <summary>Mutes this program in Windows' mixer; false while it has no stream there yet, or where Windows does not say it is muted.</summary>
            public bool Hush()
            {
                if (!_hushed)
                {
                    Read(null);
                    if (_streams == 0) return false;
                    _wasMuted = Quiet;
                    if (!_wasMuted) QuietMark.Put();
                    _hushed = true;
                }
                Read(true);
                return Quiet;
            }

            /// <summary>Four times a second: a stream opened since (another device taken up) is muted as the first was.</summary>
            public void Watch()
            {
                if (Time.realtimeSinceStartupAsDouble < _look) return;
                _look = Time.realtimeSinceStartupAsDouble + 0.25;
                Read(null);
                if (!Quiet) Read(true);
            }

            /// <summary>The game heard again, now that only the tap hears it.</summary>
            public void Open()
            {
                AudioListener.volume = 1f;
                Clear();
                _left = 0;
            }

            private void Shut()
            {
                AudioListener.volume = 0f;
                if (Game != null) Game.Settings.Muted = true;
            }

            // (Windows keeps a program's mute from run to run: it is given back as it was, and the mark says so if we never came to it)
            private void GiveBack()
            {
                if (!_hushed) return;
                _hushed = false;
                _quiet = Mixer;
                if (!_wasMuted) { Read(false); if (_streams > 0 && Mixer.StartsWith("0 of ", StringComparison.Ordinal)) QuietMark.Take(); else Debug.LogWarning("[film] the game may still be muted in Windows' mixer: " + Mixer); }
                Quiet = false;
            }

            public void ByClock()
            {
                // (the game's own volumes at nothing till Windows has it muted)
                Shut();
                foreach (AudioListener ear in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude)) if (ear.enabled) { _tap = ear.gameObject.AddComponent<Tap>(); break; }
                Expect(_tap != null, "nobody listens");
                if (_up) { AudioRenderer.Stop(); _up = false; }
                _byClock = true;
                _left = 0;
                _from = double.NaN;
            }

            public void From(double dsp) => _from = dsp;

            public void Take(double seconds)
            {
                if (_tap == null || double.IsNaN(_from)) return;
                lock (_tap.Heard)
                {
                    if (double.IsNaN(_tap.First)) return;
                    _channels = _tap.Channels;
                    int first = (int)Math.Round((_from - _tap.First) * _rate) * _channels, count = (int)Math.Round(seconds * _rate) * _channels;
                    for (int i = first; i < first + count; i++) _heard.Add(i >= 0 && i < _tap.Heard.Count ? _tap.Heard[i] : 0f);
                }
            }

            /// <summary>The renderer up (again); the tap goes only once nothing can reach the speakers.</summary>
            public void ByFrames()
            {
                if (!_up)
                {
                    Shut();
                    _up = AudioRenderer.Start();
                    if (_up) AudioListener.volume = 1f;
                }
                GiveBack();
                if (_tap != null) { Destroy(_tap); _tap = null; }
            }

            private void LateUpdate()
            {
                if (Game != null) _most = Math.Max(_most, Game.Playing);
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

            /// <summary>The shot's sound as a 16-bit file; what it is, in words, and whether the game is heard in it (the known tone does not count).</summary>
            public string Write(string path, out bool heard)
            {
                CultureInfo c = CultureInfo.InvariantCulture;
                string said = _byClock ? "in Windows' mixer " + _quiet + " all the while, " + Mixer + " after; " : _kept + " frames of sound; " + _none + " Unity gave no length for, " + _refused + " it would not make, " + _outside + " outside the shot, " + _left + " wanting; frame " + Time.captureDeltaTime.ToString("F4", c) + " s; ";
                said += AudioSettings.speakerMode + ", listener at " + AudioListener.volume.ToString("F1", c) + (AudioListener.pause ? " and paused" : "") + "; the audio clock went " + (AudioSettings.dspTime - _dsp).ToString("F2", c) + " s";
                said += Game == null ? "; the game has no sound" : string.Format(c, "; the game's own: {0} takes and {1} thuds started, {2} with no clip, {3} sources playing at most, out at {4:F2}{5}", Game.TakesStarted - _takes, Game.ThudsStarted - _thuds,
                    Game.NoClip - _clipless, _most, Game.Settings.Out, Game.Settings.Muted ? ", muted" : "");
                double sum = 0, sin = 0, cos = 0;
                float peak = 0;
                using (var w = new BinaryWriter(File.Create(path)))
                {
                    void Mark(string four) => w.Write(System.Text.Encoding.ASCII.GetBytes(four));
                    int bytes = _heard.Count * 2;
                    Mark("RIFF"); w.Write(36 + bytes); Mark("WAVE"); Mark("fmt ");
                    w.Write(16); w.Write((short)1); w.Write((short)_channels); w.Write(_rate); w.Write(_rate * _channels * 2); w.Write((short)(_channels * 2)); w.Write((short)16);
                    Mark("data"); w.Write(bytes);
                    for (int i = 0; i < _heard.Count; i++)
                    {
                        float v = _heard[i];
                        w.Write((short)Mathf.RoundToInt(Mathf.Clamp(v, -1f, 1f) * 32767f));
                        sum += v * v;
                        peak = Mathf.Max(peak, Mathf.Abs(v));
                        double turn = 2 * Math.PI * ToneHz * (i / _channels) / _rate;
                        sin += v * Math.Sin(turn);
                        cos += v * Math.Cos(turn);
                    }
                }
                double power = _heard.Count == 0 ? 0 : sum / _heard.Count, level = _heard.Count == 0 ? 0 : 2 * Math.Sqrt(sin * sin + cos * cos) / _heard.Count;
                double own = _tone == null ? Math.Sqrt(power) : Math.Sqrt(Math.Max(0, power - level * level / 2));
                // (a tone's own trace, where a clip's loop or the limiter bends it, is well under a hundredth of a loud blow)
                heard = own > (_tone == null ? 1e-5 : 2e-3);
                string tone = _tone == null ? "" : string.Format(c, "; the known tone {0} ({1:F3} of {2:F3} asked), without it rms {3:F4}", level > ToneLevel * 0.1 ? "is heard" : "is NOT heard", level, ToneLevel, own);
                return string.Format(c, "sound {0:F2} s at {1} Hz, rms {2:F4}, peak {3:F3}", _heard.Count / (double)_channels / _rate, _rate, Math.Sqrt(power), peak) + tone + " (" + said + ")" + (heard ? "" : ": SILENT");
            }

            private void OnDestroy()
            {
                Tone(false);
                // (broken off in the pass by the clock: quiet by the game's own volumes before Windows gives it back)
                if (!_up) Shut();
                GiveBack();
                if (_held)
                {
                    AudioListener.volume = _volume;
                    if (Game != null) Game.Settings.Muted = _muted;
                }
                if (_up) AudioRenderer.Stop();
            }
        }

        /// <summary>A file beside the prefs while this program is muted in Windows' mixer: a run that broke off there left the game mute, and its next start gives its voice back.</summary>
        private static class QuietMark
        {
            private static string At => Path.Combine(Application.persistentDataPath, "muted-by-a-film.txt");
            public static void Put() => File.WriteAllText(At, "muted for a film's sound; the next start takes it off\n");
            public static void Take() { if (File.Exists(At)) File.Delete(At); }

            [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
            private static void Mend()
            {
                if (!File.Exists(At)) return;
                try
                {
                    (int streams, int muted) = Task.Run(() => WindowsQuiet.Of(false)).GetAwaiter().GetResult();
                    if (streams > 0 && muted == 0) Take();
                }
                catch (Exception e) { Debug.LogWarning("[film] the game may be muted in Windows' mixer since a film broke off: " + e.Message); }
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
