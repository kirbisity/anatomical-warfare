// The story in the game (owner 12-25: the hold lifted for Dunnottar's first night, in the making). Story on the menu starts a run of the
// story mode whose fight is a stage's start (`{"stage":{"story":id,"save":text|null}}`: the simulation's host hands it to the story's game,
// Hacs.Story StoryGame, through its seam Game/Host/StageGame.cs). The battle's host, watch, camera, controls, HUD, pause and loading card
// run it as they run a battle; this file is the door (the request, the save's file), what is set while a story is played (the night, the
// rain, the coast its ground stands on) and what is stood in the live scene for it (StoryGround, StoryScreen).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Menu;
using Hacs.Sim.Foundation;
using Hacs.Story;
using Hacs.Viewer;
using Hacs.Viewer.Audio;
using Hacs.Viewer.Showcase;
using Hacs.Viewer.Showcase.Places;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hacs.Player
{
    public static class StoryHost
    {
        /// <summary>The story the menu opens.</summary>
        public const string First = "dunnottar";
        /// <summary>
        /// The place the viewer dresses round the story's ground: the coastal fort's key, for its shared hours, weathers, sea and spray (the battle's "dunnottar" is a stage
        /// look of its own with one storm and no night). The land is the story's own (CoastPlace.StoryCoast), the fort's walls are not built on it.
        /// </summary>
        public const string DunnottarPlace = "hospitallerFort";

        /// <summary>
        /// Every story's setting on the screen, by its id: how a second story comes in. A story is its data (StreamingAssets/Content/stories/&lt;id&gt;: level.json,
        /// words.json, place.json) and one row here, added by a file of its own (StoryHost.&lt;Story&gt;.cs, a partial of this class: see StoryHost.Dunnottar's row below).
        /// Nothing else of the host, the ground or the screen names a story.
        /// </summary>
        public static readonly Dictionary<string, StorySetting> Settings = new Dictionary<string, StorySetting>();

        static StoryHost()
        {
            Settings["dunnottar"] = new StorySetting
            {
                Place = DunnottarPlace, Hour = "night", Weather = "storm", RainNight = 0.45f, Coast = StorySea.Coast, Night = Night, StormNight = PlaceWeatherLook.SeaSiege, Flash = 6f, SkyFlash = 2f, Ground = Ground,
                Name = new Localized("Dunnottar", "邓诺特城堡"), When = new Localized("March 1652 · Dunnottar Castle, Scotland", "一六五二年三月 · 苏格兰，邓诺特城堡"), Picture = "dunnottar",
                About = new Localized("The last castle in Scotland still holding for the King, on its rock in the winter sea. The army around it has one more night of rain to keep watch in.",
                    "苏格兰最后一座仍为国王坚守的城堡，矗立在冬日海中的岩石上。围城的军队还要在雨中守望一夜。"),
                Title = "Dunnottar", Line = "March 1652. The last castle holding for the King. The first night.",
            };
        }

        /// <summary>The setting of a story: its row, or a plain one (the place its level names is the viewer's to find).</summary>
        public static StorySetting Setting(string id) => id != null && Settings.TryGetValue(id, out StorySetting s) ? s : new StorySetting();

        // The place of the story armed now (its overrides are taken off by this key at the menu).
        private static string Place;

        /// <summary>The story's card and the player's presses, between the host's thread and the screen's.</summary>
        public static readonly StoryWire Wire = new StoryWire();

        /// <summary>The story being played (null: none).</summary>
        public static string Playing { get; private set; }
        /// <summary>The run under way began from a save.</summary>
        public static bool Continued { get; private set; }

        /// <summary>The next run begins the story from its start, whatever is saved (Begin again sets it; one run).</summary>
        public static bool Fresh;

        private static string _hour, _weather;
        private static float _flash, _skyFlash;
        private static bool _armed;

        /// <summary>What a story stood is taken down: its ground, lights, screen, sounds and water hang on one root, kept from the scene's save, which in the editor outlives the play it was made in.</summary>
        private static void Strike()
        {
            foreach (GameObject old in Resources.FindObjectsOfTypeAll<GameObject>()) if (old != null && old.name == "Anatomical Warfare story" && old.transform.parent == null) UnityEngine.Object.DestroyImmediate(old);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            // (nothing of a story outlives it: a play ended in the editor without the menu left the castle standing in the next battle's meadow)
            Strike();
            Application.quitting -= Strike;
            Application.quitting += Strike;
            // (12-25: shut to a player until the first night has been seen and stands: its night draws as a white day, its men as no man of 1652. -hacsStory opens it)
            if (Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get(), "-hacsStory") >= 0) 
            {
                // (-hacsStory ID opens that story's door, where it has a row; else the first)
                string[] args = global::Hacs.Prefs.EditorArgs.Get();
                int at = Array.IndexOf(args, "-hacsStory");
                string asked = at + 1 < args.Length && Settings.ContainsKey(args[at + 1]) ? args[at + 1] : First;
                GameModeKeys.StoryDoor = () => Request(asked, false);
            }
            GameSession.Current.Changed -= Phase;
            GameSession.Current.Changed += Phase;
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }

        /// <summary>Where a story's save is kept: one file a story, the last fire's.</summary>
        public static string SavePath(string id) => Path.Combine(Application.persistentDataPath, "story-" + id + ".json");

        /// <summary>A night of this story is on the disk and cannot be read (neither the last save nor the one before): Continue begins anew and says so.</summary>
        public static bool SaveLost(string id) => StorySaveFile.Read(SavePath(id), StoryRun.Reads).Lost;

        /// <summary>This run began anew because its kept night could not be read.</summary>
        public static bool LostNight { get; private set; }

        public static string SavedText(string id)
        {
            return StorySaveFile.Read(SavePath(id), StoryRun.Reads).Text;
        }

        /// <summary>Saves are written (a proof's run keeps none: it must not write over the player's night).</summary>
        public static bool Keeps = true;

        public static void Keep(string id, string save)
        {
            if (!Keeps) return;
            try { StorySaveFile.Write(SavePath(id), save, StoryRun.Reads); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogError("[story] the save was not written: " + e.Message); }
        }

        public static void Forget(string id)
        {
            if (!Keeps) return;
            try { StorySaveFile.Forget(SavePath(id)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogError("[story] the save was not removed: " + e.Message); }
        }

        /// <summary>The run a press of Story starts: the story from its save where there is one (<paramref name="fresh"/>: from its beginning).</summary>
        /// <summary>(a proof's only: -hacsFrom SECONDS) A fresh night is begun this many seconds in (StoryGame "from"). 0: at its beginning, as every game.</summary>
        public static double From;

        public static GameRequest Request(string id, bool fresh)
        {
            string save = fresh ? null : SavedText(id);
            Strings words = LiveLaunch.Words;
            string Word(string key, string english) { string w = words?.T(key); return w == null || w == key ? english : w; }
            StorySetting setting = Setting(id);
            return new GameRequest
            {
                Mode = GameModeKeys.Story, Key = "story-" + id, Seed = 1, PlayAs = 0, Place = setting.Place,
                Fight = "{\"stage\":{\"story\":" + Quote(id) + ",\"save\":" + (save == null ? "null" : Quote(save))
                    + (From > 0 ? ",\"from\":" + From.ToString(System.Globalization.CultureInfo.InvariantCulture) : "") + "}}",
                Title = Word("story." + id + ".title", setting.Title ?? id), Kicker = Word("story." + id + ".kicker", setting.Kicker),
                Line = Word("story." + id + ".line", setting.Line ?? ""),
            };
        }

        /// <summary>The story of a request (its key is "story-" and the id), or null.</summary>
        public static string StoryOf(GameRequest request) =>
            request != null && request.Mode == GameModeKeys.Story && request.Key != null && request.Key.StartsWith("story-", StringComparison.Ordinal) ? request.Key.Substring(6) : null;

        // A story's run begins: the night and the rain over the place, the coast its ground stands on, the story's game handed to the host.
        // Back at the menu: all of it put back, so the battles at Dunnottar are as they were.
        private static void Phase(GamePhase phase)
        {
            string id = StoryOf(GameSession.Current.Request);
            if (phase == GamePhase.Loading && id != null)
            {
                if (!_armed) { _hour = PlaceHours.Hour; _weather = PlaceHours.Weather; }
                _armed = true;
                Playing = id;
                // (the last fire's save as it is now, whoever asks: the menu, the pause's Restart, which returns him to the last fire; none after Begin again)
                LostNight = !Fresh && SaveLost(id);
                GameSession.Current.Request.Fight = Request(id, Fresh).Fight;
                Fresh = false;
                Continued = GameSession.Current.Request.Fight.Contains("\"save\":\"");
                Wire.Publish(null);
                StorySetting setting = Setting(id);
                Place = setting.Place;
                PlaceHours.Hour = setting.Hour;
                PlaceHours.Weather = setting.Weather;
                setting.On?.Invoke();
                // (the places' dress table reads each coast's own bare ground as it is first made: made now, before the story's coast stands in)
                if (Place != null) PlaceDress.For(Place);
                CoastPlace.StoryCoast = setting.Coast?.Invoke();
                PlaceSea.StoryFloor = setting.Coast != null ? StorySea.Floor(StoryPlace.Load(DataFolder.Content(), id)) : null;
                BattleHud.FoeShown = Shown;
                PlaceDress dress = setting.Ground;
                PlaceWeatherLook night = setting.Night;
                string place = Place;
                PlaceDress.Over = dress == null ? null : key => key == place ? dress : null;
                if (night != null && Place != null) PlaceWeatherLook.Nights[Place] = night;
                if (setting.StormNight != null && Place != null) PlaceWeatherLook.StormNights[Place] = setting.StormNight;
                if (setting.Flash > 0f) { if (_flash <= 0f) { _flash = ShowcaseDirector.FlashGain; _skyFlash = ShowcaseDirector.SkyFlashGain; } ShowcaseDirector.FlashGain = setting.Flash; ShowcaseDirector.SkyFlashGain = setting.SkyFlash; }
                Hacs.Viewer.Showcase.Fx.WeatherFx.RainNight = setting.RainNight;
                StoryPlace roofs = null;
                Hacs.Viewer.Showcase.Fx.WeatherFx.Sheltered = eye => (roofs ??= StoryPlace.Load(DataFolder.Content(), id)).CoveredAt(eye.x, Hacs.Sim.SimSpace.Z(eye.z), eye.y);
                HacsAudio.Steps = StepCarries;
                // (on a pad the sidearm's button puts the steel up and draws it: a story's man carries one blade)
                BattleHud.PadTakes = action => { if (action != "sidearm") return false; Wire.RequestSteel(); return true; };
                ShowcaseDirector.PlaceCameraWorld = () => StoryCameraWorld.Of(StoryPlace.Load(DataFolder.Content(), id));
                CSharpSim.Data.Stage = new StoryGame(CSharpSim.Data.T, DataFolder.Content(), Wire);
            }
            else if (phase == GamePhase.Menu && _armed)
            {
                _armed = false;
                // (what the story stood goes with it: its screens held a later battle, and its floors and sounds went on for it)
                Strike();
                bool lit = Setting(Playing).Night != null;
                Setting(Playing).Off?.Invoke();
                Playing = null;
                PlaceHours.Hour = _hour;
                PlaceHours.Weather = _weather;
                CoastPlace.StoryCoast = null;
                PlaceSea.StoryFloor = null;
                BattleHud.FoeShown = null;
                PlaceDress.Over = null;
                // (only the night this story lent the place: one that had its own there has put it back itself)
                if (Place != null && lit) PlaceWeatherLook.Nights.Remove(Place);
                if (Place != null) PlaceWeatherLook.StormNights.Remove(Place);
                if (_flash > 0f) { ShowcaseDirector.FlashGain = _flash; ShowcaseDirector.SkyFlashGain = _skyFlash; _flash = 0f; }
                Hacs.Viewer.Showcase.Fx.WeatherFx.RainNight = 1f;
                Hacs.Viewer.Showcase.Fx.WeatherFx.Sheltered = null;
                HacsAudio.Steps = null;
                BattleHud.PadTakes = null;
                ShowcaseDirector.PlaceCameraWorld = null;
                // (and the wire says nothing, no stage game stands: a battle after it is a battle)
                Wire.Publish(null);
                CSharpSim.Data.Stage = null;
            }
        }

        // Dunnottar's ground under the coastal fort's key: dark wet turf on the mainland, the rock's own brown-red pudding stone, no sand.
        private static readonly PlaceDress Ground = new PlaceDress
        {
            // (the coordinator, of the low land beyond the neck: "flat pale green with a cliff of paper: the fort's sea and a dark shore are enough, for it
            // is night". Everything east of the hill's plateau bare, and every colour down to wet stone and black turf. NOT SEEN: written with no editor)
            Key = DunnottarPlace, Grass = 0x222b1c, Dry = 0x2f2e21, Soil = 0x27211e, SoilMap = "Ground054", Rock = 0x362a26, Cover = 0.9f, BladeLow = 0.1, BladeHigh = 0.35,
            Bare = (x, z) => x > -94 ? 1 : 0, NoRiver = true,
        };

        // The first night: the blue hour's finish under a closed, raining sky: the dome a quarter of it, the land's fill up a little so the turf and the rock keep their shapes.
        public static readonly PlaceWeatherLook Night = StoryNight();

        private static PlaceWeatherLook StoryNight()
        {
            PlaceWeatherLook night = PlaceWeatherLook.BlueHour.Copy();
            night.Dome = 0.3f;
            night.NightSky = 0.8f;
            night.FillGain = 2.8f;   // (a stop up: a player must see where he sets his foot; the sky is not lifted)
            night.Haze = 0.01f;
            night.FigureFill = 1.2f;   // (the blue hour lifts the figures 2.5 times over the land: here a face shone like a lamp over black turf. Not seen; up to 1.6 if he sinks)
            night.NightFog = 0x0b0e12; night.NightHorizon = 0x1e262f; night.NightZenith = 0x070a0e; night.NightHazeLight = 1f;
            // (seen in the player: "the light falls on the companion's pale apron only; Ewan, whom one follows all night, sinks into the ground". A thin cold
            // edge on the men where they face the sky, the sea's grey; the ground gets none of it. First values, NOT SEEN)
            night.RimR = 0.03f; night.RimG = 0.045f; night.RimB = 0.065f; night.RimSteel = 0.5f;
            return night;
        }

        // A man's plate is shown once the player has him in sight, and not through a wall.
        private static bool Shown(int who)
        {
            StoryView view = Wire.Current;
            return view?.Seen != null && Array.IndexOf(view.Seen, who) >= 0;
        }

        /// <summary>
        /// How far a man's step carries to the player now, as the watch's ears and his own have it (StoryMinds.Step: pace, harness, ground, rain, half through a wall): the player's by
        /// what he gives away, a guard's while it reaches him, none otherwise.
        /// </summary>
        private static double StepCarries(int who, out string surface, out string ground)
        {
            surface = ground = null;
            StoryView view = Wire.Current;
            if (view == null) return 0;
            StoryStep step = view.Own != null && view.Own.Fighter == who ? view.Own : view.Steps == null ? null : Array.Find(view.Steps, s => s.Fighter == who);
            if (step == null) return 0;
            ground = step.Ground;
            surface = StoryScore.Foot(ground);
            return step.Reach;
        }

        /// <summary>The steps so far, by whose and on what ground: how many came, how many were heard, how many sounded and how loud at the ear in the mean; null before any.</summary>
        public static string StepsLine()
        {
            HacsAudioDirector director = HacsAudio.Current != null ? HacsAudio.Current.Director : null;
            if (director == null || director.StepCounts.Count == 0) return null;
            var o = new StringBuilder("[story] steps");
            foreach (System.Collections.Generic.KeyValuePair<string, HacsAudioDirector.StepCount> row in director.StepCounts)
            {
                HacsAudioDirector.StepCount n = row.Value;
                o.Append("; ").Append(row.Key).Append(": ").Append(n.Came).Append(" came, ").Append(n.Heard).Append(" heard, ").Append(n.Sounded).Append(" sounded");
                if (n.Sounded > 0) o.Append(" at ").Append((n.Levels / n.Sounded).ToString("F0", System.Globalization.CultureInfo.InvariantCulture)).Append(" dB");
            }
            return o.ToString();
        }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != LiveLaunch.LiveScene || Playing == null || GameSession.Current.Phase != GamePhase.Loading) return;
            // (in the editor a ground from a play before outlives it, being kept from the scene's save: two grounds drew over each other, the older one's stones and lights on top)
            Strike();
            var stood = new GameObject("Anatomical Warfare story") { hideFlags = HideFlags.DontSave };
            stood.AddComponent<StoryGround>().Story = Playing;
            stood.AddComponent<StoryScreen>().Story = Playing;
            if (Setting(Playing).Cards) stood.AddComponent<StoryCards>().Story = Playing;
            stood.AddComponent<StoryAudio>().Story = Playing;
            stood.AddComponent<StoryWater>().Story = Playing;
        }

        internal static string Quote(string s)
        {
            var o = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': o.Append("\\\""); break;
                    case '\\': o.Append("\\\\"); break;
                    case '\n': o.Append("\\n"); break;
                    case '\r': o.Append("\\r"); break;
                    case '\t': o.Append("\\t"); break;
                    default:
                        if (c < 0x20) o.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        else o.Append(c);
                        break;
                }
            }
            return o.Append('"').ToString();
        }
    }
}
