using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    public sealed partial class PlayerProof
    {
        /// <summary>
        /// <c>-hacsWalk posters -hacsShots FILE [-hacsShotsOut DIR] [-hacsShotsOnly NAME,NAME]</c>: the menu's pictures of the battles and the grounds, taken from the game as it is
        /// (unity/Tools~/cards/cards.txt). A shot is a battle or a custom battle's ground, fought at its seed on the pictures' own time; each of its keys is one picture, NAME-1, NAME-2, taken with the
        /// fight stopped at the shot's start and the key's moment. Its frame: pair, where the two lines are nearest each other, ahead from the red to the blue; man; world, or in the world
        /// <c>eye N 0 0</c>, the ground's own view N (LiveHold: 0 the field, 1 and 2 the wide ones). unity/Tools~/cards/cards.py makes the cards of the ones chosen.
        /// </summary>
        private IEnumerator WalkPosters()
        {
            string file = Argument("-hacsShots");
            ShotList list = null;
            string wrong = file == null ? "-hacsShots FILE is missing" : null;
            if (wrong == null)
                try { list = ShotList.Parse(File.ReadAllText(file)); }
                catch (Exception e) { wrong = file + ": " + e.Message; }
            yield return Step("the list of cards", Say(wrong, list == null ? null : list.Shots.Count + " cards"));
            if (list == null) yield break;
            string folder = Path.GetFullPath(Argument("-hacsShotsOut") ?? Path.Combine(_dir, "cards")), only = Argument("-hacsShotsOnly");
            Directory.CreateDirectory(folder);
            Action<LiveWatch> before = LiveGame.Configure;
            float dt = 1f / list.Fps;
            LiveGame.Configure = live => { before?.Invoke(live); live.FixedDt = dt; live.Lockstep = true; live.ClockFree = true; };
            Screen.SetResolution(list.Width, list.Height, FullScreenMode.Windowed);
            try
            {
                foreach (Shot shot in list.Shots)
                {
                    if (only != null && Array.IndexOf(only.Split(','), shot.Name) < 0) continue;
                    yield return Step("card " + shot.Name, Bare(Poster(shot, folder)));
                    Time.captureDeltaTime = 0f;
                    yield return Guard(Home(), "back to the menu's home");
                }
            }
            finally { LiveGame.Configure = before; Time.captureDeltaTime = 0f; }
        }

        private IEnumerator Poster(Shot shot, string folder)
        {
            string on = shot.Sides == null ? null : shot.Level.Substring(shot.Level.IndexOf('-') + 1);
            GameRequest request = on != null ? Peopled(on, shot) : shot.Level != null ? BigBattle.Of(shot.Level) : GameRequest.Versus(shot.Red, shot.Blue, shot.Place, shot.Seed, -1);
            request.Seed = shot.Seed;
            int at = shot.Level?.IndexOf('@') ?? -1;
            string ground = at > 0 ? shot.Level.Substring(at + 1) : shot.Level != null && shot.Level.StartsWith("ground-", StringComparison.Ordinal) ? shot.Level.Substring(7) : shot.Place;
            if (ground != null) { Hacs.Prefs.BattleSky.PickWeather(ground, shot.Weather); Hacs.Prefs.BattleSky.Pick(ground, shot.Hour); }
            Expect(MenuRouter.StartGame(request), "the fight was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            LiveWatch live = LiveGameFlow.Running.Watch;
            foreach (UnityEngine.UIElements.UIDocument screen in Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None))
                if (screen.rootVisualElement != null) screen.rootVisualElement.style.display = UnityEngine.UIElements.DisplayStyle.None;
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(director != null && live != null, "no view of the fight");
            double Held() => live.Shown == null ? 0 : (live.Shown.FrameCount - 1) * (double)live.Shown.FrameSeconds;
            int n = 0;
            foreach (ShotKey key in shot.Keys)
            {
                Time.captureDeltaTime = live.FixedDt;
                live.Viewer.Playback.Playing = true;
                double when = shot.Start + key.T;
                yield return Until(() => Held() >= when || session.Phase != GamePhase.Playing, 600, "the moment " + when.ToString("F1", CultureInfo.InvariantCulture));
                live.Viewer.Playback.Playing = false;
                Time.captureDeltaTime = 0f;
                Pose(shot, key, live, out Vector3 eye, out Vector3 aim, out float fov);
                Hold(eye, aim, fov);
                yield return new WaitForSecondsRealtime(1f);
                yield return new WaitForEndOfFrame();
                Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, shot.Name + "-" + (++n) + ".png"), picture.EncodeToPNG());
                Destroy(picture);
                director.Holding = false;
            }
            Note(shot.Keys.Count + " pictures, " + live.Shown.FighterCount + " men, " + LiveHold.Place);
        }

        /// <summary>The ground <paramref name="map"/> with the armies of the two peoples the shot names ("ming", or "ming:qi" for one army of theirs), drawn up as the setup screen draws them.</summary>
        private static GameRequest Peopled(string map, Shot shot)
        {
            string[] sides = shot.Sides.Split(' ');
            var desk = Hacs.Menu.Setup.SetupDesk.Open(ReadSimData);
            Hacs.Menu.Setup.MusterSheet sheet = desk.Custom(map, sides[0].Split(':')[0], sides[1].Split(':')[0]);
            // (a people's rolled army is of all its wars at once, under one general for them all: where the shot names an army, its own men alone, some of each kind, and no general)
            for (int c = 0; c < 2; c++)
            {
                string corner = c == 0 ? "red" : "blue";
                if (!sides[c].Contains(":")) { sheet.RemoveAt(corner, sheet.General(corner)); continue; }
                string army = sides[c].Split(':')[1] + ".";
                List<string> units = sheet.Units(corner).Select(unit => unit.Key).Where(id => id.StartsWith(army, StringComparison.Ordinal)).ToList();
                Expect(units.Count > 0, "no army " + sides[c]);
                sheet.Clear(corner);
                foreach (string unit in units) sheet.AddMany(corner, unit, Math.Max(1, 24 / units.Count));
                sheet.DrawUp(corner, "line");
            }
            GameRequest request = sheet.Request(shot.Seed);
            request.PlayAs = -1;
            return request;
        }

        private static void Pose(Shot shot, ShotKey key, LiveWatch live, out Vector3 eye, out Vector3 aim, out float fov)
        {
            fov = (float)key.Fov;
            BattleViewer v = live.Viewer;
            Vector3 middle = Vector3.zero, ahead = Vector3.forward;
            if (shot.Frame == "world")
            {
                if (!shot.Turned && key.B == 0 && key.C == 0)
                {
                    LiveHold.Pose own = LiveHold.At(LiveHold.Place, (int)key.A);
                    eye = own.Eye; aim = own.Aim; fov = own.Fov;
                    return;
                }
            }
            else if (shot.Frame == "pair" || shot.Frame == "both") Lines(v, out middle, out ahead);
            else
            {
                int man = 0;
                string[] w = shot.Man.Split(' ');
                if (w[0] == "number") man = int.Parse(w[1], CultureInfo.InvariantCulture);
                else if (w[0] == "first") { while (man + 1 < v.Source.FighterCount && v.Source.Fighter(man).Corner != (w[1] == "red" ? 0 : 1)) man++; }
                middle = At(v, man, Hacs.Sim.P.Pelvis);
                if (shot.Frame != "with") ahead = Facing(v, man);
            }
            if (shot.Frame != "world") middle.y = ShowcaseDirector.GroundAt(middle);
            Vector3 right = Vector3.Cross(Vector3.up, ahead), origin = middle, way = ahead;
            Vector3 Place(double x, double y, double z) => origin + right * (float)x + Vector3.up * (float)y + way * (float)z;
            eye = shot.Turned ? middle + Quaternion.AngleAxis((float)key.A, Vector3.up) * ahead * (float)key.B + Vector3.up * (float)key.C : Place(key.A, key.B, key.C);
            aim = Place(key.AimX, key.AimY, key.AimZ);
            eye.y = Mathf.Max(eye.y, ShowcaseDirector.GroundAt(eye) + 0.6f);
        }

        /// <summary>Where the two sides are nearest each other (the middle of the eight nearest pairs of men on their feet), and the way from the red to the blue.</summary>
        private static void Lines(BattleViewer v, out Vector3 middle, out Vector3 ahead)
        {
            var near = new List<(float Far, Vector3 Between)>();
            Vector3 red = Vector3.zero, blue = Vector3.zero;
            int reds = 0, blues = 0, men = v.Source.FighterCount;
            for (int i = 0; i < men; i++)
            {
                if (FrameFlags.State(v.Drawn.Flags[i]) == FrameFlags.Out) continue;
                Vector3 at = At(v, i, Hacs.Sim.P.Pelvis);
                if (v.Source.Fighter(i).Corner != 0) { blue += at; blues++; continue; }
                red += at; reds++;
                float least = float.MaxValue;
                Vector3 between = at;
                for (int j = 0; j < men; j++)
                {
                    if (v.Source.Fighter(j).Corner == 0 || FrameFlags.State(v.Drawn.Flags[j]) == FrameFlags.Out) continue;
                    Vector3 other = At(v, j, Hacs.Sim.P.Pelvis);
                    float far = (other - at).sqrMagnitude;
                    if (far < least) { least = far; between = (other + at) * 0.5f; }
                }
                near.Add((least, between));
            }
            near.Sort((a, b) => a.Far.CompareTo(b.Far));
            middle = Vector3.zero;
            int count = Math.Min(8, near.Count);
            for (int i = 0; i < count; i++) middle += near[i].Between / count;
            ahead = blue / Math.Max(1, blues) - red / Math.Max(1, reds);
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude > 0.01f ? ahead.normalized : Vector3.right;
        }
    }
}
