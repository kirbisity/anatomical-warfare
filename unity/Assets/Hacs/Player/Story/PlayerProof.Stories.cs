// -hacsWalk stories: the stories through the real menus. Without -hacsStories: none is listed and the press of Story starts nothing. With it: each one begun by its card, walked by W, rested at its first fire, left by the
// pause, continued from its card at the same place, and the dark one begun anew from its pause; then the two battles that stand on the stories' ground, and nothing of a story left in them, by state:
// the same battles are opened before the stories, and what they had is what they must have. The player's own nights are put by first and given back. No line of it says what a story hides.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Prefs;
using Hacs.Story;
using Hacs.Viewer;
using Hacs.Viewer.Audio;
using Hacs.Viewer.Showcase;
using Hacs.Viewer.Showcase.Fx;
using Hacs.Viewer.Showcase.Places;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    public sealed partial class PlayerProof
    {
        // The battles after the stories: the town one story stands in, the coast the other stands on, and that castle's own ground.
        private static readonly string[] AfterStories = { "pyongyang", "dunnottar", "hospitallerFort" };
        private static readonly string[] Nights = { "dunnottar", "lastnight" };

        private static string Num(double v, string as_ = "F2") => v.ToString(as_, CultureInfo.InvariantCulture);

        private IEnumerator WalkStories()
        {
            if (!StoryShelf.Open)
            {
                yield return Step("without -hacsStories: no story is listed, and the press of Story starts nothing", NoStories(), "00-no-stories");
                yield break;
            }
            string asked = PlayerPrefs.GetString(PrefKeys.BrightnessAsked, "");
            PutByNights();
            PlayerPrefs.DeleteKey(PrefKeys.BrightnessAsked);
            try
            {
                var before = new Dictionary<string, Dictionary<string, string>>();
                // (what moves by itself from battle to battle is no story's doing)
                Dictionary<string, string> first = Statics();
                var moves = new HashSet<string>();
                foreach (string battle in AfterStories)
                {
                    string b = battle;
                    yield return Step(b + " before the stories: as it is", BattleState(b, state => before[b] = state), "01-" + b + "-before");
                    yield return Home();
                    foreach (KeyValuePair<string, string> now in Statics()) if (first.TryGetValue(now.Key, out string was) && was != now.Value) moves.Add(now.Key);
                }
                Dictionary<string, string> menu = Statics();
                foreach (string one in moves) menu.Remove(one);
                Line("  " + menu.Count + " settings of the viewer watched, " + moves.Count + " that move by themselves left out");
                yield return Step("both stories are listed, neither with a kept night", Listed(), "02-listed");
                yield return Home();
                foreach (string id in Nights)
                {
                    string s = id;
                    double[] left = new double[3];
                    string area = null;
                    yield return Step(s + ": begun from its card", BeginStory(s), "03-" + s + "-begun");
                    yield return Step(s + ": walked by W", WalkAFew(s, 5f), "04-" + s + "-walked");
                    yield return Step(s + ": rested at its first fire", RestAtFire(s), "05-" + s + "-rested");
                    yield return Step(s + ": walked on from the fire", WalkAFew(s, 2f), null);
                    yield return Step(s + ": left by the pause, the night kept", LeaveStory(s, (at, where) => { left = at; area = where; }), "06-" + s + "-menu");
                    yield return Step(s + ": its card offers Continue", CardSaved(s), "07-" + s + "-card");
                    yield return Step(s + ": continued at the same place", ContinueStory(s, () => left, () => area), "08-" + s + "-continued");
                    if (s == "lastnight") yield return Step(s + ": begun anew from the pause", AnewFromPause(s), "09-" + s + "-anew");
                    yield return Home();
                    yield return Step(s + ": nothing of it left at the menu", Gone(menu, s), null);
                }
                foreach (string battle in AfterStories)
                {
                    string b = battle;
                    yield return Step(b + " after both stories: weather, light, sea, hands, HUD and controls as before them", BattleState(b, state => Same(before.TryGetValue(b, out var was) ? was : null, state)), "10-" + b + "-after");
                    yield return Home();
                }
                Hacs.Viewer.Showcase.Fx.FireSoot.On();
                yield return Step("the fugitives' coats", CoatsOf(FugitiveDuel("noon"), "11-coats"), null);
                Hacs.Viewer.Showcase.Fx.FireSoot.Off();
                yield return Home();
                yield return Step("the great armour's printed leather", CoatsOf(GreatArmours(), "12-printed-leather"), null);
                yield return Home();
            }
            finally
            {
                Hacs.Viewer.Showcase.Fx.FireSoot.Off();
                PlayerPrefs.SetString(PrefKeys.BrightnessAsked, asked);
                if (asked.Length == 0) PlayerPrefs.DeleteKey(PrefKeys.BrightnessAsked);
                PlayerPrefs.Save();
                GiveBackNights();
            }
        }

        // ---- the player's own nights, put by while the walk plays and given back (a walk that was killed: given back as the next begins) ----

        private const string PutBy = ".walk-kept";

        private static IEnumerable<string> NightFiles() => Nights.Select(StoryHost.SavePath).SelectMany(p => new[] { p, StorySaveFile.Before(p), StorySaveFile.Next(p) });

        private void PutByNights()
        {
            if (NightFiles().Any(f => File.Exists(f + PutBy))) GiveBackNights();
            foreach (string file in NightFiles()) if (File.Exists(file)) { File.Move(file, file + PutBy); Line("  put by: " + Path.GetFileName(file)); }
        }

        private void GiveBackNights()
        {
            foreach (string file in NightFiles())
            {
                if (File.Exists(file)) File.Delete(file);   // (the walk's own night)
                if (File.Exists(file + PutBy)) { File.Move(file + PutBy, file); Line("  given back: " + Path.GetFileName(file)); }
            }
        }

        // ---- the menu ----

        private IEnumerator NoStories()
        {
            Expect(StoryShelf.Cards == null && GameModeKeys.StoryDoor == null, "no shelf and no door");
            Router.OnHomeChosen(HomeAction.Story);
            yield return new WaitForSecondsRealtime(1f);
            Expect(MenuRoot.Q("stories") == null, "the Story screen opened");
            Expect(GameSession.Current.Phase == GamePhase.Menu, "a run began: " + GameSession.Current.Phase);
        }

        private IEnumerator OpenShelf()
        {
            Router.OnHomeChosen(HomeAction.Story);
            yield return Until(() => MenuRoot.Q("stories") != null, 10, "the Story screen");
            yield return new WaitForSecondsRealtime(0.5f);
        }

        private IEnumerator Listed()
        {
            yield return OpenShelf();
            foreach (string id in Nights)
            {
                Expect(Named("new-" + id, MenuRoot) != null, id + " has a card with New");
                Expect(Named("continue-" + id, MenuRoot) == null, id + " offers Continue with no night kept");
            }
            Note("cards: " + StoryShelf.Cards().Count);
        }

        private static StoryView Told => StoryHost.Wire.Current;
        private static StoryRun Now => (CSharpSim.Data.Stage as StoryGame)?.Run;
        private static LivePlayer Him => LiveGameFlow.Running?.Watch?.Shown?.Player;

        private IEnumerator UntilStory(string id)
        {
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 20, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 600, "loading the story");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            yield return Until(() => Told != null && Told.Story == id && Him != null, 30, "the story's card from its game");
            Expect(LiveGameFlow.Running.Watch.Failure == null, "the run failed: " + LiveGameFlow.Running.Watch.Failure);
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator BeginStory(string id)
        {
            yield return OpenShelf();
            yield return PressNamed("new-" + id, MenuRoot);
            if (StoryHost.Setting(id).Dark)
            {
                yield return Until(() => MenuRoot.Q("brightness-screen") != null, 5, "the brightness asked for before a dark story");
                yield return Shot(_walkPath + "-03-" + id + "-brightness");
                yield return PressNamed("begin", MenuRoot.Q("brightness-screen"));
            }
            yield return UntilStory(id);
            Expect(!StoryHost.Continued, "begun anew, not continued");
            yield return ChooseWho(id);
            // (its opening in the dark, where it has one: the man can be walked once the picture is there)
            yield return Until(() => Told.Dark < 0.1, 90, "the picture out of the dark");
            yield return new WaitForSecondsRealtime(1f);
        }

        // The card's pages and its question, by Enter as a player has it; with no focus (the keys then go nowhere) by the wire, and said.
        private IEnumerator ChooseWho(string id)
        {
            if (Told.Choose == null) yield break;
            yield return Shot(_walkPath + "-03-" + id + "-who");
            for (int i = 0; i < 20 && Told.Choose != null && Application.isFocused; i++) { yield return EnterKey(); yield return new WaitForSecondsRealtime(0.6f); }
            if (Told.Choose != null) { Note("no Enter reached the card (focus " + Application.isFocused + "): chosen by the wire"); StoryHost.Wire.RequestWho(Told.Choose[0]); }
            yield return Until(() => Told != null && Told.Choose == null, 60, "the night made anew as the one chosen");
            yield return new WaitForSecondsRealtime(1.5f);
        }

        private IEnumerator EnterKey()
        {
#if ENABLE_INPUT_SYSTEM
            var board = UnityEngine.InputSystem.Keyboard.current;
            if (board == null) yield break;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.Enter));
            yield return new WaitForSecondsRealtime(0.1f);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(board, new UnityEngine.InputSystem.LowLevel.KeyboardState());
#endif
            yield return null;
        }

        private IEnumerator WalkAFew(string id, float seconds)
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            double x = Him.MeX, z = Him.MeZ;
            live.Pad.Keys.Press("w", Time.realtimeSinceStartupAsDouble);
            yield return new WaitForSecondsRealtime(seconds);
            live.Pad.Keys.Release("w", Time.realtimeSinceStartupAsDouble);
            yield return new WaitForSecondsRealtime(0.8f);
            double gone = Math.Sqrt((Him.MeX - x) * (Him.MeX - x) + (Him.MeZ - z) * (Him.MeZ - z));
            Note("gone " + Num(gone) + " m in " + Num(seconds, "F0") + " s" + (Told.Low ? ", creeping" : ""));
            Expect(gone > 0.15, "W did not move him");
            Expect(!Told.Down, "he is down");
        }

        // (He is stood beside the fire, not walked there: the way is the night's own, and no line here tells it.)
        private IEnumerator RestAtFire(string id)
        {
            StorySpot fire = Fire(id);
            Expect(fire != null, "a place to rest");
            var terrain = Now.Stage.World.Arena.Terrain;
            bool offered = false;
            foreach (double off in new[] { 0.8, -0.8, 0 })
            {
                double x = fire.At[0] + off, z = fire.At[1], floor = Hacs.Sim.Physics.Terrain.FloorAt(terrain, x, z, fire.Y != null ? fire.Y.Value + 0.5 : 48);
                StoryHost.Wire.RequestPut(new[] { x, z, floor, 0 });
                for (float t = 0; t < 4f && !offered; t += 0.25f) { yield return new WaitForSecondsRealtime(0.25f); offered = Told.Prompt != null && Told.Prompt[0] == "act.rest"; }
                if (offered) break;
            }
            Expect(offered, "the rest is offered beside the fire (hunted " + Told.Hunted + ", down " + Told.Down + ")");
            int bouts = Told.Bouts;
            if (Application.isFocused) { yield return EnterKey(); yield return new WaitForSecondsRealtime(3f); }
            if (Told.Bouts == bouts) { Note("no Enter reached the hand (focus " + Application.isFocused + "): rested by the wire"); StoryHost.Wire.RequestAct(); }
            yield return Until(() => Told != null && Told.Bouts > bouts, 30, "the world made anew by the rest");
            yield return new WaitForSecondsRealtime(3f);
            Expect(Told.Why == "rest", "the bout begun by a rest: " + Told.Why);
            Expect(StoryHost.SavedText(id) != null, "the rest wrote the night to the disk");
            Note("stood beside it, rested by the hand; the night is on the disk");
        }

        private static StorySpot Fire(string id) =>
            Now?.Stage?.Place.Spots.Where(s => s.Kind == "rest").OrderBy(s => id == "dunnottar" ? (s.Id == "moor" ? 0 : 1) : 0).FirstOrDefault();

        private IEnumerator LeaveStory(string id, Action<double[], string> where)
        {
            int asked = Told.LeftAsked;
            BattleHud.Running.PauseOpen = true;
            yield return Until(() => Told.LeftAsked > asked, 10, "the night as it stands, asked for by the pause");
            yield return new WaitForSecondsRealtime(0.7f);
            Expect(Told.Left != null, "the night as it stands is kept (hunted " + Told.Hunted + ")");
            yield return Shot(_walkPath + "-06-" + id + "-pause");
            where(new[] { Him.MeX, Him.MeY, Him.MeZ }, Told.Area);
            yield return Press(BattleHud.Running.InPause("hud-menu") as Button, "Leave");
            yield return Until(() => AtMenu() && GameSession.Current.Phase == GamePhase.Menu, 90, "the menu");
            yield return new WaitForSecondsRealtime(1f);
            Expect(StoryHost.SavedText(id) != null, "the night is on the disk");
        }

        private IEnumerator CardSaved(string id)
        {
            yield return OpenShelf();
            Expect(Named("continue-" + id, MenuRoot) != null, "Continue on the card");
        }

        private IEnumerator ContinueStory(string id, Func<double[]> left, Func<string> area)
        {
            yield return PressNamed("continue-" + id, MenuRoot);
            yield return UntilStory(id);
            double[] was = left();
            double apart = Math.Sqrt((Him.MeX - was[0]) * (Him.MeX - was[0]) + (Him.MeZ - was[2]) * (Him.MeZ - was[2])), up = Math.Abs(Him.MeY - was[1]);
            Note(Num(apart) + " m from where he was left, " + Num(up) + " m in height");
            Expect(StoryHost.Continued && !Told.Lost && !Told.Remade, "continued from the kept night (continued " + StoryHost.Continued + ", lost " + Told.Lost + ", remade " + Told.Remade + ")");
            Expect(Told.Choose == null, "nobody is asked again who goes");
            Expect(Told.Area == area(), "the same part of the ground");
            Expect(apart < 1 && up < 0.6, "at the same place");
        }

        // (From the pause straight into a new night, with no menu between: what the story switches is switched twice and must be put back once.)
        private IEnumerator AnewFromPause(string id)
        {
            BattleHud.Running.PauseOpen = true;
            yield return new WaitForSecondsRealtime(1f);
            yield return Press(BattleHud.Running.InPause("story-anew") as Button, "Begin anew");
            yield return Press(Named("story-anew-yes"), "yes, anew");
            yield return Until(() => GameSession.Current.Phase == GamePhase.Loading || Told == null, 20, "the new night loading");
            yield return UntilStory(id);
            Expect(!StoryHost.Continued, "begun anew");
        }

        // ---- what a story switches, as it stands now ----

        private static string There(object o) => o == null ? "none" : "there";

        /// <summary>What both stories lend the game, by name.</summary>
        private static Dictionary<string, string> Lent(string place)
        {
            var s = new Dictionary<string, string>
            {
                ["the hour"] = PlaceHours.Hour ?? "-", ["the weather"] = PlaceHours.Weather ?? "-", ["a closed sky"] = PlaceHours.ClosedSky.ToString(),
                ["the story's stage"] = There(CSharpSim.Data.Stage), ["the story played"] = StoryHost.Playing ?? "none", ["its card"] = There(StoryHost.Wire.Current),
                ["its things in the scene"] = There(GameObject.Find("Anatomical Warfare story")), ["its coast"] = There(CoastPlace.StoryCoast), ["its sea floor"] = There(PlaceSea.StoryFloor), ["its ground's dress"] = There(PlaceDress.Over),
                ["its roofs"] = There(WeatherFx.Sheltered), ["rain by night"] = Num(WeatherFx.RainNight), ["flakes by night"] = Num(WeatherFx.NightLight, "F3") + " " + Num(WeatherFx.BigShare) + " " + Num(WeatherFx.FarShare) + " " + Num(WeatherFx.NearShare) + " " + WeatherFx.NightAdded,
                ["lightning"] = Num(ShowcaseDirector.FlashGain) + " " + Num(ShowcaseDirector.SkyFlashGain), ["the sky by night"] = Num(ShowcaseDirector.NightGlareOff) + " " + Num(ShowcaseDirector.NightSkyMost, "F3") + " " + Num(ShowcaseDirector.NightSkyOver) + " " + Num(ShowcaseDirector.NightCloudLow),
                ["the probe"] = Num(ShowcaseDirector.ProbeOver) + " " + ShowcaseDirector.ProbeMan, ["its walls for the camera"] = There(ShowcaseDirector.PlaceCameraWorld), ["the camera"] = ReferenceEquals(FollowCam.Now, FollowCam.Battle) ? "the battle's" : "a story's",
                ["the eye within him"] = FollowCam.WithinHim.ToString(), ["bare feet"] = There(GroundTracks.Unshod), ["tracks"] = Num(GroundTracks.Shade) + " " + Num(GroundTracks.Relief) + " " + Num(GroundTracks.Cool), ["leaves kept off"] = ShowcaseLeaves.None.ToString(),
                ["frost in cloth"] = Num(FlagCloths.Frost), ["soot"] = Num(Shader.GetGlobalFloat("_HacsHairSoot")), ["steps heard by its rule"] = There(HacsAudio.Steps), ["foes hidden"] = There(BattleHud.FoeShown), ["the pad's sidearm taken"] = There(BattleHud.PadTakes),
                ["the place's night"] = place != null && PlaceWeatherLook.Nights.TryGetValue(place, out PlaceWeatherLook night) ? night.Name + " " + Num(night.Exposure) : "its own", ["the place's storm by night"] = place != null && PlaceWeatherLook.StormNights.TryGetValue(place, out PlaceWeatherLook storm) ? storm.Name : "its own",
            };
            return s;
        }

        private IEnumerator BattleState(string key, Action<Dictionary<string, string>> take)
        {
            GameRequest request = key == "pyongyang" ? GameRequest.Battle(key) : GameRequest.Versus("plate", "tosei", key, seed: 3, playAs: 0);
            request.Seed = 3;
            request.PlayAs = 0;
            Expect(MenuRouter.StartGame(request), "the battle was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Expect(live != null, "a live watch");
            yield return new WaitForSecondsRealtime(4f);
            string place = live.Viewer != null ? ShowcaseLooks.PlaceOf(live.Viewer.Source) : null;
            Dictionary<string, string> s = Lent(place);
            // the controls: W walks him, and the HUD's own parts are there
            Expect(live.Pad.Played && Him != null, "a man is played");
            double x = Him.MeX, z = Him.MeZ;
            live.Pad.Keys.Press("w", Time.realtimeSinceStartupAsDouble);
            yield return new WaitForSecondsRealtime(1.5f);
            live.Pad.Keys.Release("w", Time.realtimeSinceStartupAsDouble);
            s["W moves him"] = (Math.Abs(Him.MeX - x) + Math.Abs(Him.MeZ - z) > 0.2).ToString();
            BattleHud hud = BattleHud.Running;
            hud.PauseOpen = true;
            yield return new WaitForSecondsRealtime(0.5f);
            s["the pause's buttons"] = string.Join(" ", new[] { "hud-restart", "hud-watch", "hud-menu", "story-fire", "story-anew" }.Where(n => hud.InPause(n) != null));
            hud.PauseOpen = false;
            yield return new WaitForSecondsRealtime(4f);
            s["his hands hold"] = HeldNow(live);
            Light sun = RenderSettings.sun;
            s["~sun"] = sun != null ? Num(sun.intensity, "F3") : "0";
            s["~sun high"] = sun != null ? Num(-sun.transform.forward.y, "F3") : "0";
            s["~fog"] = Num(RenderSettings.fogDensity, "F5");
            s["~sky light"] = Num(RenderSettings.ambientIntensity, "F3");
            s["~exposure"] = Num(ShowcaseDirector.ExposureNow, "F3");
            s["a sea"] = (Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Any(r => r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.EndsWith("Water", StringComparison.Ordinal))).ToString();
            s["the field of view"] = live.Viewer?.ViewCamera != null ? Num(live.Viewer.ViewCamera.fieldOfView, "F0") : "-";
            Note("place " + place + ", hour " + s["the hour"] + ", weather " + s["the weather"] + ", sun " + s["~sun"] + ", fog " + s["~fog"] + ", exposure " + s["~exposure"]);
            Expect(live.Failure == null, "the run failed: " + live.Failure);
            take(s);
        }

        private static string HeldNow(LiveWatch live)
        {
            FighterInfo me = live.Viewer?.Source?.Fighter(0);
            return me == null ? "-" : me.Dress?.Kind + "/" + me.Dress?.Design + (me.Dress?.Raw("style").AsString("") is string style && style.Length > 0 ? " " + style : "");
        }

        // The state after the stories against the state before them. (~: a number measured in the running picture, a tenth either way.)
        private void Same(Dictionary<string, string> before, Dictionary<string, string> after)
        {
            Expect(before != null, "nothing to lay it beside: the battle before the stories did not come");
            var off = new List<string>();
            foreach (KeyValuePair<string, string> now in after)
            {
                if (!before.TryGetValue(now.Key, out string was)) { off.Add(now.Key + " is new"); continue; }
                bool same = was == now.Value;
                if (!same && now.Key[0] == '~' && double.TryParse(was, NumberStyles.Float, CultureInfo.InvariantCulture, out double a) && double.TryParse(now.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double c))
                    same = Math.Abs(a - c) <= Math.Max(now.Key == "~exposure" ? 0.25 : 0.02, 0.1 * Math.Abs(a));
                if (!same) off.Add(now.Key.TrimStart('~') + ": " + was + " -> " + now.Value);
            }
            Note(after.Count + " things compared");
            Expect(off.Count == 0, "not put back: " + string.Join("; ", off));
        }

        // At the menu, after a story: what it lent is given back, by name; and every open setting of the viewer, whoever lent it (said, and failed, but for what only tells of the run).
        private IEnumerator Gone(Dictionary<string, string> menu, string id)
        {
            yield return new WaitForSecondsRealtime(1f);
            Dictionary<string, string> s = Lent(null);
            foreach (string none in new[] { "the story's stage", "the story played", "its card", "its things in the scene", "its coast", "its sea floor", "its ground's dress", "its roofs", "its walls for the camera", "bare feet", "steps heard by its rule", "foes hidden", "the pad's sidearm taken" })
                Expect(s[none] == "none", none + " is still there");
            Expect(s["the camera"] == "the battle's", "the camera is a story's still");
            List<string> moved = Statics().Where(now => menu.TryGetValue(now.Key, out string was) && was != now.Value).Select(now => now.Key + ": " + menu[now.Key] + " -> " + now.Value).ToList();
            foreach (string one in moved) Line("  moved by " + id + ": " + one);
            Expect(moved.Count == 0, moved.Count + " settings of the viewer moved (listed above): " + string.Join(", ", moved.Take(4)));
        }

        /// <summary>Every public setting (a static number, word or colour that can be written) of the viewer's own types, as it stands.</summary>
        private static Dictionary<string, string> Statics()
        {
            var all = new Dictionary<string, string>();
            foreach (Assembly each in new[] { typeof(BattleViewer).Assembly, typeof(ShowcaseDirector).Assembly }.Distinct())
                foreach (Type type in each.GetTypes())
                {
                    // (Counters and what the last run was: they tell of the run and set nothing.)
                    if (type.ContainsGenericParameters || type.Name.EndsWith("Cost", StringComparison.Ordinal) || type.Name.EndsWith("Check", StringComparison.Ordinal) || type == typeof(LiveHold)) continue;
                    foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    {
                        if (field.IsInitOnly || field.IsLiteral) continue;
                        Type of = field.FieldType;
                        if (of != typeof(float) && of != typeof(double) && of != typeof(bool) && of != typeof(Color) && of != typeof(Vector3) && of != typeof(Vector4)) continue;
                        all[type.Name + "." + field.Name] = Convert.ToString(field.GetValue(null), CultureInfo.InvariantCulture);
                    }
                }
            return all;
        }

        // ---- two stills of cloth ----

        private IEnumerator GreatArmours()
        {
            Expect(MenuRouter.StartGame(GameRequest.Versus("oyoroi", "tametomo", "colosseum", seed: 3, playAs: -1)), "the duel was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
        }

        private IEnumerator CoatsOf(IEnumerator opened, string name)
        {
            yield return opened;
            yield return new WaitForSecondsRealtime(2f);
            yield return Bare(Coats(name));
        }

        private IEnumerator Coats(string name)
        {
            BattleViewer viewer = Watched;
            Expect(viewer != null, "nobody to look at");
            viewer.Playback.Playing = false;
            int worn = 0;
            for (int n = 0; n < 2 && KitCheck.TryPick(KitCheck.Who.Wearer); n++)
            {
                worn++;
                foreach (bool near in new[] { false, true })
                {
                    if (near) KitCheck.Near(); else KitCheck.Whole();
                    KitCheck.Look(25);
                    yield return KitShot(_walkPath + "-" + name + "-man" + n + (near ? "-near" : ""));
                }
            }
            Expect(worn > 0, "nobody wears a kit here");
        }
    }
}
