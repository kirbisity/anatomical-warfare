using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using Hacs.Viewer.Showcase.Fx;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsWalk film -hacsShots FILE [-hacsShotsOut DIR] [-hacsShotsOnly a,b]</c>: a list of shots (ShotList) written as numbered pictures, for our own films. It only records: the
    /// fight is the menu's own duel at a seed, fought to its end by the simulation, then watched again in photo mode's replay with the shot's camera. Time is counted in frames, so the same
    /// list gives the same pictures on any run. A shot's pictures are DIR/SHOT/00001.png on; ffmpeg.txt has the line that joins them.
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
                    yield return Step("the fight of " + shots[0].Name, FilmFight(shots));
                    foreach (Shot shot in shots) yield return Step("shot " + shot.Name, FilmShot(shot, list, folder));
                    BattleHud hud = FindAnyObjectByType<BattleHud>();
                    if (hud != null) hud.Photo = false;
                    Time.captureDeltaTime = 0f;
                    yield return Guard(Home(), "back to the menu's home");
                }
            }
            finally
            {
                LiveGame.Configure = before;
                Time.captureDeltaTime = 0f;
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = target;
            }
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
        private IEnumerator FilmFight(List<Shot> shots)
        {
            Shot first = shots[0];
            GameRequest request;
            if (first.Level != null)
            {
                request = BigBattle.Of(first.Level);
                request.Seed = first.Seed;
            }
            else
            {
                request = GameRequest.Versus(first.Red, first.Blue, first.Place, first.Seed, -1);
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
            foreach (string old in Directory.GetFiles(own, "?????.png")) File.Delete(old);
            hud.PlayShot(shot, shot.Before);
            hud.Quiet();
            double half = 0.5 / list.Fps;
            int frames = shot.Frames(list.Fps), made = 0;
            var end = new WaitForEndOfFrame();
            while (made < frames)
            {
                yield return end;
                if (hud.ReplayShown == null || hud.ReplayShown.Film == null) break;
                if (hud.ReplayShown.FilmAt < -half) continue;
                Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                Expect(picture.width == list.Width && picture.height == list.Height, "the pictures are " + picture.width + "x" + picture.height);
                File.WriteAllBytes(Path.Combine(own, (++made).ToString("00000", CultureInfo.InvariantCulture) + ".png"), picture.EncodeToPNG());
                Destroy(picture);
            }
            File.WriteAllText(Path.Combine(own, "ffmpeg.txt"), "ffmpeg -y -framerate " + list.Fps + " -i \"" + Path.Combine(own, "%05d.png") + "\" -c:v libx264 -crf 16 -preset slow -pix_fmt yuv420p \"" + own + ".mp4\"\n");
            Note(made + " pictures in " + own + ", cloth " + ClothSwitch.Mode + (ClothSwitch.Ready ? " (" + ClothSwitch.Says?.Invoke() + ")" : " (no solver)"));
            Expect(made >= frames - 1, made + " of " + frames + " pictures");
        }
    }
}
