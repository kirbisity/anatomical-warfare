using System;
using Hacs.Prefs;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Hacs.Menu
{
    /// <summary>
    /// The modes the menu starts (lane B4c), by the keys the host reads in a start's `entry` (Hacs.Game.Host.GameModes: the same strings). Last Stand
    /// Squad and story mode are ON HOLD (PARITY D53, D55): their keys exist so the menu can name them, and a request for either is refused.
    /// </summary>
    public static class GameModeKeys
    {
        public const string Battle = "battle", Custom = "custom", Versus = "versus", Sandbox = "sandbox", Bench = "bench", Tutorial = "tutorial";
        /// <summary>ON HOLD (D55).</summary>
        public const string LastGate = "lastgate";
        /// <summary>ON HOLD (D53).</summary>
        public const string Story = "story";
        /// <summary>A named duel of the live game (the flagship duels: Duels), not an entry.</summary>
        public const string Duel = "duel";

        public static bool OnHold(string mode) => mode == LastGate || mode == Story;

        /// <summary>
        /// The story's door while the story is in the making (owner 12-25: the hold lifted for Dunnottar's first night): the game's story host
        /// (Hacs.Player StoryHost) sets what a press of Story on the menu starts. With none the story is on hold as before; a story request
        /// that names its stage (<see cref="GameRequest.Fight"/>) is let through, any other is still refused.
        /// </summary>
        public static System.Func<GameRequest> StoryDoor;

        /// <summary>A story's run the door lets through: the mode on hold, begun with its stage named while the door is set.</summary>
        public static bool StoryOpen(GameRequest request) => request != null && request.Mode == Story && request.Fight != null && StoryDoor != null;

        public static bool Playable(string mode) =>
            mode == Battle || mode == Custom || mode == Versus || mode == Sandbox || mode == Bench || mode == Tutorial || mode == Duel;
    }

    /// <summary>
    /// What the player asked to play: a mode and what it needs (a battle's key, the sides' roster keys and place, a battle file, the unit benched,
    /// the tutorial's part), the seed and the side played (0 red, 1 blue, -1 watched). Plain data: it is what a save keeps of the run besides its
    /// world (<see cref="ToJson"/>).
    /// </summary>
    public sealed class GameRequest
    {
        public string Mode;
        public string Key;
        public List<string> Red = new List<string>(), Blue = new List<string>();
        public string Place;
        /// <summary>A custom battle's file (its JSON object), or null (the first visit's battle).</summary>
        public string BattleJson;
        /// <summary>
        /// A battle card as the player set it up (its JSON object: `{ cast: { red, blue }, places?: { red, blue }, lead?: { corner, index } }`, the
        /// setup screen's hand-back, muster.js), or null (the card's own armies). Battle mode only; the host reads it (Hacs.Game.Host.GameMusters).
        /// </summary>
        public string MusterJson;
        /// <summary>
        /// The sandbox's own choices (its JSON object: `{ mounted?: bool, still?: "red" | "blue" | "crawl:red" | "crawl:blue" }`, the setup screen's
        /// hand-back), or null (everyone as the roster has him, nobody still). Sandbox mode only; the host reads it (GameEntry.Sandbox).
        /// </summary>
        public string SandboxJson;
        /// <summary>
        /// Fighters given as their own inputs, not roster keys (a saved or pasted fighter): `{ red?: [inputs], blue?: [inputs] }` as JSON. A side listed here
        /// fights with those men and its roster keys are not read. Versus and sandbox only; the host reads it (GameEntry.Fighters).
        /// </summary>
        public string FightersJson;
        /// <summary>
        /// What each versus side's fighter brings (its JSON object: `{ red?: { mounted?: bool, armour?: { kind, key } }, blue?: { ... } }`, a choice per side
        /// on foot or mounted and in what armour), or null (each as he is). Versus only; the host reads it (GameEntry.Kits).
        /// </summary>
        public string KitsJson;
        /// <summary>
        /// The faces fighters made wear (each fighter's own `look.faceCustom`, which his inputs do not carry into the fight): `{ red?: [face|null], blue?: [face|null] }`,
        /// a face per man of the side in order (null: his people's own). Versus and sandbox only; the host reads it (GameEntry.Faces).
        /// </summary>
        public string FacesJson;
        /// The player's own made face (its JSON object: the face customiser's hand-back, CustomFace.ToJson), worn by the man played, or null (every face as
        /// the casting deals it). The router sets it from the face kept when the player has chosen to wear it; the host reads it (GameEntry.Face).
        /// </summary>
        public string FaceJson;
        /// <summary>A named duel's fight (livesim NAMED), for <see cref="GameModeKeys.Duel"/>.</summary>
        public string Fight;
        public int Seed = 1;
        public int PlayAs = -1;
        /// <summary>A duel's opening (s): the two stand in their guards and look at each other before either may strike (GameEntry.FaceOff), or till the player's first key; 0: none.</summary>
        public double FaceOff;
        /// <summary>A custom battle's side that stands still ("red", "blue"; null: neither): GameEntry.Still.</summary>
        public string Still;
        /// <summary>What the loading screen and the run's line call it.</summary>
        public string Title;
        /// <summary>The loading card's lines under the title (a battle's place and date, its blurb), or null (main.js levelLoadInfo). Not part of the host's entry; kept for a rematch.</summary>
        public string Kicker, Line;

        public static GameRequest Battle(string key, int seed = 1, int playAs = 0, string musterJson = null) =>
            new GameRequest { Mode = GameModeKeys.Battle, Key = key, Seed = seed, PlayAs = playAs, Title = key, MusterJson = musterJson };

        public static GameRequest Custom(string battleJson = null, int seed = 1, int playAs = 0) => new GameRequest { Mode = GameModeKeys.Custom, BattleJson = battleJson, Seed = seed, PlayAs = playAs, Title = "Custom battle" };

        public static GameRequest Versus(string red, string blue, string place = null, int seed = 1, int playAs = 0) =>
            new GameRequest { Mode = GameModeKeys.Versus, Red = new List<string> { red }, Blue = new List<string> { blue }, Place = place, Seed = seed, PlayAs = playAs, Title = red + " against " + blue };

        public static GameRequest Sandbox(IEnumerable<string> red, IEnumerable<string> blue, string place = null, int seed = 1, int playAs = -1, bool? mounted = null, string still = null)
        {
            var choices = new StringBuilder();
            if (mounted.HasValue) choices.Append("\"mounted\":").Append(mounted.Value ? "true" : "false");
            if (!string.IsNullOrEmpty(still)) choices.Append(choices.Length > 0 ? "," : "").Append("\"still\":").Append(Quote(still));
            return new GameRequest
            {
                Mode = GameModeKeys.Sandbox, Red = new List<string>(red), Blue = new List<string>(blue), Place = place, Seed = seed, PlayAs = playAs, Title = "Sandbox",
                SandboxJson = choices.Length > 0 ? "{" + choices + "}" : null,
            };
        }

        public static GameRequest Bench(string unit, int seed = 1) => new GameRequest { Mode = GameModeKeys.Bench, Key = unit, Seed = seed, PlayAs = 0, Title = "Test bench: " + unit };

        public static GameRequest Tutorial(string part = NewcomerPath.Basics, int seed = 1) => new GameRequest { Mode = GameModeKeys.Tutorial, Key = part, Seed = seed, PlayAs = 0, Title = "Tutorial" };

        public static GameRequest OfDuel(Duel duel, int playAs) => new GameRequest { Mode = GameModeKeys.Duel, Key = duel.Key, Fight = duel.Fight, Seed = duel.Seed, PlayAs = playAs, Title = duel.Title };

        /// <summary>The host's entry (`{ mode, key?, red?, blue?, place?, battle?, muster?, sandbox? }`); null for a named duel.</summary>
        public string EntryJson()
        {
            if (Mode == GameModeKeys.Duel) return null;
            var o = new StringBuilder("{\"mode\":").Append(Quote(Mode));
            if (Key != null) o.Append(",\"key\":").Append(Quote(Key));
            if (Red.Count > 0) o.Append(",\"red\":").Append(List(Red));
            if (Blue.Count > 0) o.Append(",\"blue\":").Append(List(Blue));
            if (Place != null) o.Append(",\"place\":").Append(Quote(Place));
            if (BattleJson != null)
            {
                Json.Object(Json.Parse(BattleJson), "a battle file");
                o.Append(",\"battle\":").Append(BattleJson);
            }
            if (MusterJson != null)
            {
                Json.Object(Json.Parse(MusterJson), "a muster");
                o.Append(",\"muster\":").Append(MusterJson);
            }
            if (SandboxJson != null)
            {
                Json.Object(Json.Parse(SandboxJson), "the sandbox's choices");
                o.Append(",\"sandbox\":").Append(SandboxJson);
            }
            if (FightersJson != null)
            {
                Json.Object(Json.Parse(FightersJson), "the fighters");
                o.Append(",\"fighters\":").Append(FightersJson);
            }
            if (KitsJson != null)
            {
                Json.Object(Json.Parse(KitsJson), "the fighters' kits");
                o.Append(",\"kits\":").Append(KitsJson);
            }
            if (FaceOff > 0) o.Append(",\"faceOff\":").Append(FaceOff.ToString(CultureInfo.InvariantCulture));
            if (Still != null) o.Append(",\"still\":").Append(Quote(Still));
            if (FacesJson != null)
            {
                Json.Object(Json.Parse(FacesJson), "the fighters' faces");
                o.Append(",\"faces\":").Append(FacesJson);
            }
            if (FaceJson != null)
            {
                Json.Object(Json.Parse(FaceJson), "the player's face");
                o.Append(",\"face\":").Append(FaceJson);
            }
            return o.Append('}').ToString();
        }

        /// <summary>
        /// What the live watch hands the producer as the fight (LiveWatch.Fight): a named duel's key, or the entry's JSON object (the watch starts
        /// an entry with `{ entry, seed, playAs }`).
        /// </summary>
        public string FightOrEntry => Mode == GameModeKeys.Duel || Mode == GameModeKeys.Story ? Fight : EntryJson();

        public string ToJson()
        {
            var o = new StringBuilder("{\"mode\":").Append(Quote(Mode));
            if (Key != null) o.Append(",\"key\":").Append(Quote(Key));
            o.Append(",\"red\":").Append(List(Red)).Append(",\"blue\":").Append(List(Blue));
            if (Place != null) o.Append(",\"place\":").Append(Quote(Place));
            if (BattleJson != null) o.Append(",\"battle\":").Append(BattleJson);
            if (MusterJson != null) o.Append(",\"muster\":").Append(MusterJson);
            if (SandboxJson != null) o.Append(",\"sandbox\":").Append(SandboxJson);
            if (FightersJson != null) o.Append(",\"fighters\":").Append(FightersJson);
            if (KitsJson != null) o.Append(",\"kits\":").Append(KitsJson);
            if (FacesJson != null) o.Append(",\"faces\":").Append(FacesJson);
            if (FaceOff > 0) o.Append(",\"faceOff\":").Append(FaceOff.ToString(CultureInfo.InvariantCulture));
            if (Still != null) o.Append(",\"still\":").Append(Quote(Still));
            if (FaceJson != null) o.Append(",\"face\":").Append(FaceJson);
            if (Fight != null) o.Append(",\"fight\":").Append(Quote(Fight));
            o.Append(",\"seed\":").Append(Seed.ToString(CultureInfo.InvariantCulture)).Append(",\"playAs\":").Append(PlayAs.ToString(CultureInfo.InvariantCulture));
            if (Title != null) o.Append(",\"title\":").Append(Quote(Title));
            if (Kicker != null) o.Append(",\"kicker\":").Append(Quote(Kicker));
            if (Line != null) o.Append(",\"line\":").Append(Quote(Line));
            return o.Append('}').ToString();
        }

        internal static GameRequest Read(Dictionary<string, object> o)
        {
            var r = new GameRequest
            {
                Mode = Text(o, "mode"), Key = Text(o, "key"), Place = Text(o, "place"), Fight = Text(o, "fight"), Title = Text(o, "title"), Kicker = Text(o, "kicker"), Line = Text(o, "line"),
                Seed = o.TryGetValue("seed", out object seed) && seed is double s ? (int)s : 1,
                PlayAs = o.TryGetValue("playAs", out object play) && play is double p ? (int)p : -1,
            };
            if (o.TryGetValue("red", out object red)) foreach (object k in Json.Array(red, "red")) r.Red.Add(Json.String(k, "a red key"));
            if (o.TryGetValue("blue", out object blue)) foreach (object k in Json.Array(blue, "blue")) r.Blue.Add(Json.String(k, "a blue key"));
            if (o.TryGetValue("battle", out object battle) && battle != null) r.BattleJson = Write(battle);
            if (o.TryGetValue("muster", out object muster) && muster != null) r.MusterJson = Write(muster);
            if (o.TryGetValue("sandbox", out object sandbox) && sandbox != null) r.SandboxJson = Write(sandbox);
            if (o.TryGetValue("fighters", out object fighters) && fighters != null) r.FightersJson = Write(fighters);
            if (o.TryGetValue("kits", out object kits) && kits != null) r.KitsJson = Write(kits);
            if (o.TryGetValue("still", out object still) && still is string stands) r.Still = stands;
            if (o.TryGetValue("faceOff", out object faceOff) && faceOff is double wait) r.FaceOff = wait;
            if (o.TryGetValue("faces", out object faces) && faces != null) r.FacesJson = Write(faces);
            if (o.TryGetValue("face", out object face) && face != null) r.FaceJson = Write(face);
            return r;
        }

        public static GameRequest FromJson(string json) => Read(Json.Object(Json.Parse(json), "a game request"));

        /// <summary>
        /// The same fight again with a new seed (a rematch): every pick, place, side and choice as this request has them, only the dice differ. A
        /// copy; this request is not changed.
        /// </summary>
        public GameRequest Rematch(int seed)
        {
            GameRequest again = FromJson(ToJson());
            again.Seed = seed;
            return again;
        }

        private static string Text(Dictionary<string, object> o, string key) => o.TryGetValue(key, out object v) ? v as string : null;

        private static string List(List<string> keys)
        {
            var o = new StringBuilder("[");
            for (int i = 0; i < keys.Count; i++) o.Append(i > 0 ? "," : "").Append(Quote(keys[i]));
            return o.Append(']').ToString();
        }

        /// <summary>A parsed JSON value written back (its object keys in the order read).</summary>
        internal static string Write(object value)
        {
            switch (value)
            {
                case null: return "null";
                case bool b: return b ? "true" : "false";
                case double d: return d.ToString("R", CultureInfo.InvariantCulture);
                case string s: return Quote(s);
                case List<object> list:
                {
                    var o = new StringBuilder("[");
                    for (int i = 0; i < list.Count; i++) o.Append(i > 0 ? "," : "").Append(Write(list[i]));
                    return o.Append(']').ToString();
                }
                case Dictionary<string, object> map:
                {
                    var o = new StringBuilder("{");
                    bool first = true;
                    foreach (KeyValuePair<string, object> member in map)
                    {
                        o.Append(first ? "" : ",").Append(Quote(member.Key)).Append(':').Append(Write(member.Value));
                        first = false;
                    }
                    return o.Append('}').ToString();
                }
                default: throw new FormatException("not a JSON value: " + value.GetType().Name);
            }
        }

        internal static string Quote(string s)
        {
            if (s == null) return "null";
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
                        if (c < 0x20) o.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else o.Append(c);
                        break;
                }
            }
            return o.Append('"').ToString();
        }
    }

    /// <summary>Where the game is: at the menu, loading a mode, playing it, or at its end (its banner up, the way back to the menu open).</summary>
    public enum GamePhase { Menu, Loading, Playing, Ended }

    /// <summary>
    /// The run of the game, from the menu through a mode and back (lane B4c): Menu, then Loading (the request taken, the world being made and its
    /// first frame not yet drawn), Playing, Ended (the mode's end: the verdict, or the mode's own), and back to Menu from any of them. One run at a
    /// time. It is plain data (<see cref="ToJson"/>), so a save keeps it beside the world's snapshot; it holds no Unity object and no sim object.
    /// <see cref="Current"/> is the application's one session, as <see cref="LiveLaunch"/> is the hand-over between the menu's scene and the live
    /// one (the two scenes share no object).
    /// </summary>
    public sealed class GameSession
    {
        /// <summary>The application's session (the menu, the live scene and the player's proof read it).</summary>
        public static GameSession Current { get; } = new GameSession();

        /// <summary>Set by a sandbox run's HUD Setup button (the web's sandbox panel stays up while it runs): the menu opened next shows the sandbox's setup, not Home.</summary>
        public static bool SandboxSetupPending;

        public GamePhase Phase { get; private set; } = GamePhase.Menu;
        /// <summary>The run's request (null at the menu).</summary>
        public GameRequest Request { get; private set; }
        /// <summary>How the run ended (the verdict's "red wins (knockout)", or the mode's own end), null before its end.</summary>
        public string Outcome { get; private set; }
        /// <summary>Runs begun in this session, and runs that reached their end.</summary>
        public int Runs { get; private set; }
        public int Ended { get; private set; }
        /// <summary>Every phase taken, in order (the proof reads it).</summary>
        public event Action<GamePhase> Changed;

        /// <summary>
        /// A run begun from the menu (Menu or Ended: a new run or the next bout): Loading. False, with <paramref name="refusal"/>, for a mode on hold
        /// or one the game does not have, or while a run is loading or playing.
        /// </summary>
        public bool Begin(GameRequest request, out string refusal)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            refusal = GameModeKeys.StoryOpen(request) ? (Phase == GamePhase.Loading || Phase == GamePhase.Playing ? "A run is under way (" + Phase + ")." : null)
                : GameModeKeys.OnHold(request.Mode) ? "The " + (request.Mode == GameModeKeys.Story ? "story" : "Last Stand Squad") + " is on hold: it waits for the game's scripting module."
                : !GameModeKeys.Playable(request.Mode) ? "There is no '" + request.Mode + "' mode."
                : Phase == GamePhase.Loading || Phase == GamePhase.Playing ? "A run is under way (" + Phase + ")."
                : null;
            if (refusal != null) return false;
            Request = request;
            Outcome = null;
            Runs += 1;
            Set(GamePhase.Loading);
            return true;
        }

        /// <summary>The mode's first frame is drawn: Playing. Only from Loading (else nothing).</summary>
        public void Loaded()
        {
            if (Phase == GamePhase.Loading) Set(GamePhase.Playing);
        }

        /// <summary>The mode's end: Ended, with how. Only from Playing (else nothing: an end seen twice is one end).</summary>
        public void End(string outcome)
        {
            if (Phase != GamePhase.Playing) return;
            Outcome = outcome ?? "ended";
            Ended += 1;
            Set(GamePhase.Ended);
        }

        /// <summary>Back at the menu, from any phase (the menu's scene is up): the request let go.</summary>
        public void BackToMenu()
        {
            Request = null;
            if (Phase != GamePhase.Menu) Set(GamePhase.Menu);
        }

        private void Set(GamePhase phase)
        {
            Phase = phase;
            Changed?.Invoke(phase);
        }

        /// <summary>The session as JSON: its phase, request, outcome and counts.</summary>
        public string ToJson()
        {
            var o = new StringBuilder("{\"phase\":").Append(GameRequest.Quote(Phase.ToString()));
            o.Append(",\"request\":").Append(Request != null ? Request.ToJson() : "null");
            o.Append(",\"outcome\":").Append(GameRequest.Quote(Outcome));
            o.Append(",\"runs\":").Append(Runs.ToString(CultureInfo.InvariantCulture)).Append(",\"ended\":").Append(Ended.ToString(CultureInfo.InvariantCulture));
            return o.Append('}').ToString();
        }

        /// <summary>A session from its JSON (a save's): the phase, request, outcome and counts as written.</summary>
        public static GameSession FromJson(string json)
        {
            Dictionary<string, object> o = Json.Object(Json.Parse(json), "a game session");
            var session = new GameSession
            {
                Phase = (GamePhase)Enum.Parse(typeof(GamePhase), Json.String(o["phase"], "phase")),
                Request = o.TryGetValue("request", out object r) && r != null ? GameRequest.Read(Json.Object(r, "request")) : null,
                Outcome = o.TryGetValue("outcome", out object outcome) ? outcome as string : null,
                Runs = o.TryGetValue("runs", out object runs) && runs is double n ? (int)n : 0,
                Ended = o.TryGetValue("ended", out object ended) && ended is double e ? (int)e : 0,
            };
            return session;
        }
    }
}
