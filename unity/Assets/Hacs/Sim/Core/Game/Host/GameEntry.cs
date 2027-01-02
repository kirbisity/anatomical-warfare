// The game's ways in (lane B4c): one entry key for each mode the menu starts, read from a start's `entry` (Game/Host/LiveHost.Bout.cs), and the
// one path that makes its world: a BoutSetup as main.js newBoutSteps writes it (:591-626) for the part of the game it names, then createSim
// (SimSetup.CreateSim) over HACS's content. The modes and what the web calls them (main.js setGame's `state.game`):
//   battle   a battle card (scenarios.js SCENARIOS[key]): game 'level', its cast drawn from the seed, Battle Mode's generals (:623);
//   custom   a custom battle (custombattle.js): a battle file (the saved-setup format, D57) or, with none, firstBattle(); game 'level';
//   versus   a one-on-one or any sides from the rosters (main.js matchSteps, game 'versus');
//   sandbox  the sandbox's ring (game 'sandbox'): its rosters and place;
//   bench    a roster's Test bench (main.js testBench: game 'versus' with the bench's men): Game/Modes' rules (IGameModeRules, ModeRules);
//   tutorial the training yard (main.js enterTutorialSteps, game 'tutorial') or the battle tutorial (a custom battle, game 'level'): likewise.
//   lastgate, story: ON HOLD (D53, D55). Their keys are known and refused (GameModeOnHoldException); nothing is built for them.
// The entry is plain data (JSON in, JSON out), so a run is saved as its entry and seed and its world as the snapshot codec writes it (D56 (3)):
// nothing here keeps a static or a Unity object.
using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    /// <summary>The modes' keys (an entry's `mode`).</summary>
    public static class GameModes
    {
        public const string Battle = "battle", Custom = "custom", Versus = "versus", Sandbox = "sandbox", Bench = "bench", Tutorial = "tutorial";
        /// <summary>ON HOLD (D55): Last Stand Squad. Refused.</summary>
        public const string LastGate = "lastgate";
        /// <summary>ON HOLD (D53): story mode. Refused.</summary>
        public const string Story = "story";

        /// <summary>A mode the game knows (the on-hold ones too).</summary>
        public static bool Known(string mode) => Playable(mode) || OnHold(mode);

        /// <summary>A mode the host starts.</summary>
        public static bool Playable(string mode) =>
            mode == Battle || mode == Custom || mode == Versus || mode == Sandbox || mode == Bench || mode == Tutorial;

        /// <summary>A mode waiting on the game's scripting module (D53, D55, D56 (2)).</summary>
        public static bool OnHold(string mode) => mode == LastGate || mode == Story;

        /// <summary>The page's `state.game` for a mode: the command's `mode` and the setup's (main.js:598).</summary>
        public static string GameOf(string mode)
        {
            switch (mode)
            {
                case Battle: case Custom: return "level";
                case Versus: case Bench: return "versus";
                case Sandbox: return "sandbox";
                case Tutorial: return "tutorial";
                default: throw new ArgumentException("no game mode '" + mode + "'");
            }
        }
    }

    /// <summary>A mode on hold (D53, D55): its entry is known and refused, never half-built.</summary>
    public sealed class GameModeOnHoldException : Exception
    {
        public GameModeOnHoldException(string mode) : base("the " + mode + " mode is on hold (PARITY D53, D55): it waits for the game's scripting module (D56 (2))") { }
    }

    /// <summary>
    /// One way into the game: `{ mode, key?, red?, blue?, place?, battle?, muster? }`. `key`: the battle card's key (battle), the unit benched (bench),
    /// the tutorial's part ('basics', 'arms', 'battle', or 'yard' for both halves of the yard). `red`, `blue`: roster keys (versus, sandbox). `place`: a place's key (versus, sandbox). `battle`: a
    /// battle file's object (custom; none: the first visit's battle). `muster`: a battle card as the player set it up (battle only; main.js
    /// chooseLevel's `setup`, muster.js: `{ cast: { red, blue }, places?: { red, blue }, lead?: { corner, index } }`, read by GameMusters).
    /// </summary>
    public sealed class GameEntry
    {
        public string Mode;
        public string Key;
        public List<string> Red = new List<string>(), Blue = new List<string>();
        public string Place;
        /// <summary>The custom battle's file (its object), or null.</summary>
        public DataNode Battle;
        /// <summary>A battle card as set up (its object, GameMusters), or null: the card's own armies, drawn from the seed.</summary>
        public DataNode Muster;
        /// <summary>
        /// The sandbox's own choices (its object `{ mounted?: bool, still?: "" | "red" | "blue" | "crawl:red" | "crawl:blue" }`: everyone who can
        /// ride rides; that side stands still or crawls, the step's standStill), or null. Sandbox only.
        /// </summary>
        public DataNode Sandbox;
        /// <summary>
        /// Fighters given as their own inputs, not roster keys (a saved or pasted fighter; versus and sandbox): `{ red?: [inputs], blue?: [inputs] }`.
        /// A side with men here fights with them (the entry's `red`/`blue` keys for that side are then not read), else with its keys. Or null.
        /// </summary>
        public DataNode Fighters;
        /// <summary>
        /// What each versus side's fighter brings (a choice per side, <see cref="KitChoice"/>): `{ red?: { mounted?: bool, armour?: { kind, key } }, blue?: { ... } }`,
        /// applied to his first man when the bout is made (versus only). Or null (each as he is).
        /// </summary>
        public DataNode Kits;
        /// The player's own made face (its object `{ faceId, skin?, hair?, eyeColor?, facialHair?, hairStyle?, width?, eyeRow?, mouthRow?, stubble?,
        /// freckles?, moles?, redness?, wrinkles? }`: GameFaces), worn by the man the player plays (his entry's `Face`, and the look keys beside it), or
        /// null (everyone's face as the casting deals it). Looks only: the fight is fought the same.
        /// </summary>
        public DataNode Face;
        /// <summary>
        /// The faces fighters made wear, a face per man of a side (versus and sandbox): `{ red?: [face|null], blue?: [face|null] }`, each face as <see cref="Face"/>. A man's own
        /// face stands over the player's face. Or null. Looks only: the fight is fought the same.
        /// </summary>
        public DataNode Faces;

        /// <summary>An entry from its JSON object. An unknown mode is thrown; an on-hold one reads (and is refused where it would be built).</summary>
        public static GameEntry Read(DataNode node)
        {
            if (node == null || !node.IsObject) throw new ArgumentException("a game entry is an object { mode, ... }");
            var entry = new GameEntry { Mode = Text(node, "mode"), Key = Text(node, "key"), Place = Text(node, "place") };
            if (!GameModes.Known(entry.Mode)) throw new ArgumentException("no game mode '" + entry.Mode + "' (battle, custom, versus, sandbox, bench, tutorial)");
            entry.Red = Keys(node, "red");
            entry.Blue = Keys(node, "blue");
            entry.Battle = node.Has("battle") && node["battle"].IsObject ? node["battle"] : null;
            entry.Muster = node.Has("muster") && node["muster"].IsObject ? node["muster"] : null;
            entry.Sandbox = node.Has("sandbox") && node["sandbox"].IsObject ? node["sandbox"] : null;
            entry.Fighters = node.Has("fighters") && node["fighters"].IsObject ? node["fighters"] : null;
            entry.Kits = node.Has("kits") && node["kits"].IsObject ? node["kits"] : null;
            entry.Face = node.Has("face") && node["face"].IsObject ? node["face"] : null;
            entry.Faces = node.Has("faces") && node["faces"].IsObject ? node["faces"] : null;
            string still = Text(node, "still");
            entry.Still = still == "red" || still == "blue" ? still : null;
            entry.FaceOff = node.Has("faceOff") && node["faceOff"].IsNumber ? Js.Max(0, Js.Min(MostFaceOff, node["faceOff"].Number())) : 0;
            return entry;
        }

        /// <summary>
        /// A duel's opening (Unity's own rule of Deadliest Warrior): seconds of the fight in which the two stand in their guards and look at each other before either may strike or step,
        /// the player's man too; 0: they begin at once, as the page's.
        /// </summary>
        public double FaceOff;
        /// <summary>A custom battle's side that stands and does nothing ("red", "blue"; null: neither), as the sandbox's Stand still: to march, form up or look at an army with no fight coming.</summary>
        public string Still;
        public const double MostFaceOff = 10;

        public static GameEntry Parse(string json) => Read(Data.ParseJson(json, "entry"));

        private static string Text(DataNode node, string key) => node.Has(key) && node[key].IsString ? node[key].Text() : null;

        private static List<string> Keys(DataNode node, string key)
        {
            var keys = new List<string>();
            if (!node.Has(key) || !node[key].IsArray) return keys;
            foreach (DataNode item in node[key].Items) keys.Add(item.Text()); // js-for-of (a read)
            return keys;
        }

        /// <summary>The entry as JSON (its keys in a fixed order; empty and null ones left out): what a save keeps.</summary>
        public string Json()
        {
            var o = new JsJson().Open().Value("mode", Mode);
            if (Key != null) o.Value("key", Key);
            if (Red.Count > 0) { o.Key("red").OpenArray(); foreach (string k in Red) o.String(k); o.CloseArray(); } // js-for-of
            if (Blue.Count > 0) { o.Key("blue").OpenArray(); foreach (string k in Blue) o.String(k); o.CloseArray(); } // js-for-of
            if (Place != null) o.Value("place", Place);
            if (Battle != null) { o.Key("battle"); Write(o, Battle); }
            if (Muster != null) { o.Key("muster"); Write(o, Muster); }
            if (Sandbox != null) { o.Key("sandbox"); Write(o, Sandbox); }
            if (Fighters != null) { o.Key("fighters"); Write(o, Fighters); }
            if (Kits != null) { o.Key("kits"); Write(o, Kits); }
            if (Faces != null) { o.Key("faces"); Write(o, Faces); }
            if (FaceOff > 0) o.Key("faceOff").Number(FaceOff);
            if (Still != null) o.Value("still", Still);
            if (Face != null) { o.Key("face"); Write(o, Face); }
            return o.Close().Text;
        }

        private static void Write(JsJson o, DataNode value)
        {
            if (value.IsNull) o.Null();
            else if (value.IsBool) o.Bool(value.Bool());
            else if (value.IsNumber) o.Number(value.Number());
            else if (value.IsString) o.String(value.Text());
            else if (value.IsArray)
            {
                o.OpenArray();
                foreach (DataNode item in value.Items) Write(o, item); // js-for-of
                o.CloseArray();
            }
            else
            {
                o.Open();
                foreach (KeyValuePair<string, DataNode> member in value.Members) // js-for-of
                {
                    o.Key(member.Key);
                    Write(o, member.Value);
                }
                o.Close();
            }
        }
    }

    /// <summary>Who fights where, as main.js matchSteps is handed it: the sides' men (roster keys or inputs) and the place.</summary>
    public sealed class GameMatch
    {
        public List<BodyInputs> Red = new List<BodyInputs>(), Blue = new List<BodyInputs>();
        public string Place;
        /// <summary>The bench's posts (sim.js standPosts: a Modes.StandPosts), or null.</summary>
        public object Posts;
        /// <summary>
        /// A custom battle to fight instead of the men above (the battle tutorial: battletutorial.js tutorialBattle, already settled), fought as a
        /// custom battle is (game 'level'); or null.
        /// </summary>
        public LevelPlain Battle;
    }

    /// <summary>
    /// THE SEAM FOR E-MODES (Game/Modes, Game/Tutorial): a mode's own game logic, handed to the host by <see cref="LiveHostData.Modes"/>. The
    /// host makes the world from <see cref="Match"/> and steps it; <see cref="Ended"/> is asked after every tick. The tutorial's steps, the bench's
    /// men and posts and the random fight's draw are Game/Modes' (Modes.ModeRules registers the bench's and the tutorial's on every LiveHostData).
    /// </summary>
    public interface IGameModeRules
    {
        /// <summary>The bout an entry of this mode fights (null: the host's own reading of the entry, versus and sandbox only).</summary>
        GameMatch Match(GameEntry entry, GameContent content, double seed);

        /// <summary>The mode's own end after a tick (the yard finished), or null while it goes on. The verdict ends every mode besides.</summary>
        string Ended(World world);
    }

    /// <summary>The modes' rules the host was handed, by mode key (an instance the caller owns: no static registry).</summary>
    public sealed class GameModeRules
    {
        private readonly OrderedMap<string, IGameModeRules> _rules = new OrderedMap<string, IGameModeRules>();

        public GameModeRules With(string mode, IGameModeRules rules)
        {
            if (!GameModes.Playable(mode)) throw new ArgumentException("rules for a mode the host does not start: '" + mode + "'");
            _rules[mode] = rules ?? throw new ArgumentNullException(nameof(rules));
            return this;
        }

        public IGameModeRules Of(string mode) => mode != null && _rules.TryGetValue(mode, out IGameModeRules rules) ? rules : null;
    }

    /// <summary>The content the modes are made from, built once from the host's data (as the source's modules load once a page).</summary>
    public sealed class GameContent
    {
        public readonly Tables T;
        public readonly AiData Ai;
        public readonly Func<string, string> ReadData;
        public readonly Scenarios Scenarios;
        public readonly FactionBook Factions;
        public readonly RosterCards Roster;
        public readonly ArmyThemes Themes;
        public readonly ArmyCost Cost;
        public readonly Muster Muster;
        public readonly RandomArmy Armies;
        public readonly CustomBattles Custom;
        public readonly PlaceArenas Places;
        /// <summary>The sandbox's opening, its places and its cap (the content pack's tables/sandbox.json).</summary>
        public readonly SandboxDefaults Sandbox;
        /// <summary>The setup editor (a man's food, armour and sex): what a fighter's armour choices are read and applied through.</summary>
        public readonly UnitEditor Editor;
        private FighterKits _kits;

        /// <summary>What a fighter brings (mount, armour, weapons): the readers over this content.</summary>
        public FighterKits Kits => _kits ??= new FighterKits(this);

        public GameContent(Tables t, AiData ai, Func<string, string> readData, Scenarios scenarios)
        {
            T = t ?? throw new ArgumentNullException(nameof(t));
            Ai = ai ?? throw new ArgumentNullException(nameof(ai));
            ReadData = readData ?? throw new ArgumentNullException(nameof(readData));
            Scenarios = scenarios ?? throw new ArgumentNullException(nameof(scenarios));
            Factions = new FactionBook(t, FactionsTables.Load());
            Roster = new RosterCards(t, Factions, RosterCardsTables.Load(), readData);
            Themes = new ArmyThemes(t, ArmyThemesTables.Load());
            Cost = new ArmyCost(t, ArmyCostTables.Load());
            Muster = new Muster(t, Factions, scenarios, Themes, MusterTables.Load());
            Armies = new RandomArmy(t, Factions, Roster, scenarios, Cost, Themes, Muster, RandomArmyTables.Load());
            Editor = new UnitEditor(t, Cost, new CastMakers(t, CastTables.Load()), UnitEditTables.Load());
            Custom = new CustomBattles(t, Factions, Roster, scenarios, Cost, Themes, Muster, Armies, Editor, CustomBattleTables.Load());
            Places = new PlaceArenas(ArenaSizeTables.Load(readData));
            Sandbox = SandboxDefaults.Load(Roster);
        }

        /// <summary>
        /// The content made from the sim's data files alone (<paramref name="readData"/>: a file of Sim/Data by its name), as the live host makes it
        /// (LiveHostData): the menu's screens read the content before any bout has made it (lane U-S1).
        /// </summary>
        public static GameContent FromData(Func<string, string> readData)
        {
            if (readData == null) throw new ArgumentNullException(nameof(readData));
            Tables t = HacsPack.LoadTables(readData);
            AiData ai = AiData.Load(readData);
            var scenarios = new Scenarios(t, new CastMakers(t, CastTables.Load()), ScenariosTables.Load(), new ArmyThemes(t, ArmyThemesTables.Load()), BakedFloors.Load());
            return new GameContent(t, ai, readData, scenarios);
        }

        /// <summary>The content made from the sim's data files alone (the S7 name of <see cref="FromData"/>).</summary>
        public static GameContent Load(Func<string, string> readData) => FromData(readData);

        /// <summary>The content made from the sim's data files alone (the sandbox's name of <see cref="FromData"/>).</summary>
        public static GameContent Open(Func<string, string> readData) => FromData(readData);

        // (The setup screens' reckoning: what a unit or a side costs, asked of the content so that a screen names no body or engine type.)
        private readonly MemoTables _memo = new MemoTables();

        /// <summary>factions.js polityKey: the faction a key names, or what an old key stands for now (null for neither). The saved setups' codes read through it.</summary>
        public string PolityKey(string key) => Cost.PolityKey(key);

        /// <summary>Whether a key is a fighting style (a key of moves.js STYLES): a fighter's code is read only where it is.</summary>
        public bool IsStyle(string key) => key != null && T.Moves.Styles.ContainsKey(key);

        /// <summary>What one man of <paramref name="unit"/> costs (armycost.js manCost(...).total): the man it makes (seeded 1; a custom battle's, its first).</summary>
        public double UnitCost(SetupUnit unit)
        {
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            BodyInputs man = unit.MakeWith != null ? unit.MakeWith(Rng.Seeded(1)) : unit.MakeAt(0);
            return Cost.ManCostOf(_memo, man).Total;
        }

        /// <summary>What a side of <paramref name="cast"/> costs (armycost.js armyCost: its men's costs summed in order); a side the cast lacks costs nothing.</summary>
        public double SideCost(CastSides cast, string corner)
        {
            if (cast == null) throw new ArgumentNullException(nameof(cast));
            List<BodyInputs> men = cast[corner];
            return men == null ? 0 : Cost.ArmyCostOf(_memo, men);
        }

        private Hacs.Game.Modes.Rosters _rosters;

        /// <summary>The armour, weapon and unit rosters (Game/Modes), made from this content the first time they are asked for (the roster pages': lane U-S1).</summary>
        public Hacs.Game.Modes.Rosters Rosters => _rosters ??= new Hacs.Game.Modes.Rosters(T, Cost, Roster, Custom, Factions);

        /// <summary>Whether a man of the roster's <paramref name="key"/> can ride (horses.js canRide): the sandbox offers its Mounted choice for him.</summary>
        public bool CanRide(string key) => HorsesFns.CanRide(T, _memo, Warrior(key));

        /// <summary>horses.js mountAll(roster, on): the men who can ride are set to ride (or to fight on foot); the rest are left. Returns how many can ride.</summary>
        public double MountAll(IReadOnlyList<BodyInputs> men, bool on) => HorsesFns.MountAll(T, _memo, men, on);

        /// <summary>horses.js isMounted(inputs): whether the man rides (a saved fighter keeps it).</summary>
        public bool IsMounted(BodyInputs inputs) => HorsesFns.IsMounted(T, _memo, inputs);

        // (The versus screen's reckoning: a fighter's rating and cost, and the Random fight's draw.)
        private Hacs.Game.Modes.RandomFight _randomFight;

        /// <summary>A roster warrior's fighting rating (roster.js ratingOf; Maximus is 100), null if his type was never rated.</summary>
        public double? WarriorRating(string key) => Roster.RatingOf(Warrior(key));

        /// <summary>What a roster warrior costs (armycost.js manCost(...).total).</summary>
        public double WarriorCost(string key) => Cost.ManCostOf(_memo, Warrior(key)).Total;

        /// <summary>
        /// randomfight.js randomPair: the keys of two roster warriors of about the same cost and the same period, drawn by weight (never two of one unit),
        /// in a random order; null for a roster with no fair pair. <paramref name="random"/> gives a number in [0, 1), so a seed gives the same draw.
        /// </summary>
        public string[] RandomFightPair(Func<double> random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            _randomFight ??= new Hacs.Game.Modes.RandomFight(T, Cost, Roster, _memo);
            RosterCard[] pair = _randomFight.RandomPair(random);
            return pair == null ? null : new[] { pair[0].Key, pair[1].Key };
        }

        /// <summary>`structuredClone(WARRIOR.get(key).inputs)` (roster.js); an unknown key is thrown, naming it.</summary>
        public BodyInputs Warrior(string key)
        {
            RosterCard card = Roster.Warrior(key) ?? Roster.CardByKey(key);
            if (card == null) throw new ArgumentException("no roster warrior '" + key + "'");
            return BodyInputsClone.Of(card.Inputs);
        }
    }

    /// <summary>A bout made from an entry: its setup, its level (null in the ring) and its world as made.</summary>
    public sealed class GameBout
    {
        public GameEntry Entry;
        public BoutSetup Setup;
        public IBoutLevel Level;
        public World World;
        /// <summary>The side that stands still or crawls (the sandbox's choice, the step's standStill: "red", "blue", "crawl:red", "crawl:blue"), else "".</summary>
        public string StandStill = "";
        /// <summary>The place the viewer dresses.</summary>
        public string Place;
        /// <summary>The bout's title for the recording's header.</summary>
        public string Title;
        /// <summary>The weather a custom battle's player chose (level.Data["weather"]["town"]["name"]); null for any other bout, or a custom one with none. Not recorded or sent: read in-process by the viewer.</summary>
        public string WeatherKey;

        /// <summary>
        /// The fighter's id played for <paramref name="playAs"/> (0 red, 1 blue; -1: watched, -1 back): in a battle the setup's general (his
        /// corner's index-th man), else the side's first man.
        /// </summary>
        public int PlayerOf(int playAs)
        {
            if (playAs < 0) return -1;
            string corner = Setup.General?.Corner ?? (playAs == 1 ? "blue" : "red");
            int index = Setup.General != null ? (int)Setup.General.Index : 0;
            foreach (Fighter f in World.Fighters) // js-for-of
                if (f.Corner == corner && index-- == 0) return f.Id;
            return -1;
        }
    }

    /// <summary>The one path from an entry to its world (main.js newBoutSteps, then sim.js createSim).</summary>
    public static class GameEntries
    {
        /// <summary>The place a versus or sandbox bout is fought in with none given (the Colosseum: the yard's and the gauntlet's, main.js YARD, testbench.js GAUNTLET).</summary>
        public const string DefaultPlace = "colosseum";

        /// <summary>
        /// The bout of <paramref name="entry"/> at <paramref name="seed"/>, the side <paramref name="playAs"/> played (0 red, 1 blue, -1 watched; in a
        /// battle card the played side's lead is its general). <paramref name="rules"/>: the entry's mode's rules (Game/Modes), or null: the host's
        /// own reading (versus, sandbox; a bench or tutorial entry with no rules is refused).
        /// </summary>
        public static GameBout Create(GameEntry entry, double seed, GameContent content, IGameModeRules rules = null, int playAs = -1)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (GameModes.OnHold(entry.Mode)) throw new GameModeOnHoldException(entry.Mode);
            if (entry.Muster != null && entry.Mode != GameModes.Battle) throw new ArgumentException("a muster sets up a battle card (the battle mode), not a " + entry.Mode + " entry");
            if (entry.Kits != null && entry.Mode != GameModes.Versus) throw new ArgumentException("kits belong to the versus mode, not a " + entry.Mode + " entry");
            if (entry.Fighters != null && entry.Mode != GameModes.Versus && entry.Mode != GameModes.Sandbox) throw new ArgumentException("fighters given as inputs belong to the versus and sandbox modes, not a " + entry.Mode + " entry");
            if (entry.Sandbox != null && entry.Mode != GameModes.Sandbox) throw new ArgumentException("sandbox choices belong to the sandbox mode, not a " + entry.Mode + " entry");
            switch (entry.Mode)
            {
                case GameModes.Battle: return BattleCard(entry, seed, content, playAs);
                case GameModes.Custom:
                {
                    GameBout made = CustomBattle(entry, entry.Battle != null ? content.Custom.SettleBattle(LevelPlain.From(entry.Battle)) : content.Custom.FirstBattle(), seed, content);
                    made.StandStill = entry.Still ?? "";
                    return made;
                }
                case GameModes.Versus: case GameModes.Sandbox: case GameModes.Bench: case GameModes.Tutorial:
                {
                    GameMatch match = rules?.Match(entry, content, seed) ?? Read(entry, content, seed);
                    if (match.Battle != null) return CustomBattle(entry, match.Battle, seed, content);
                    string still = SandboxStill(entry);
                    if (entry.Mode == GameModes.Sandbox && entry.Sandbox != null && entry.Sandbox.Has("mounted") && entry.Sandbox["mounted"].IsBool)
                    {
                        bool on = entry.Sandbox["mounted"].Bool();
                        content.MountAll(match.Red, on);
                        content.MountAll(match.Blue, on);
                    }
                    GameBout made = MatchBout(entry, match, seed, content, playAs);
                    made.StandStill = still;
                    return made;
                }
                default: throw new ArgumentException("no game mode '" + entry.Mode + "'");
            }
        }

        /// <summary>The sandbox's still side (`sandbox.still`): "", "red", "blue", "crawl:red" or "crawl:blue"; anything else is thrown.</summary>
        public static string SandboxStill(GameEntry entry)
        {
            if (entry.Sandbox == null || !entry.Sandbox.Has("still") || entry.Sandbox["still"].IsNull) return "";
            if (!entry.Sandbox["still"].IsString) throw new ArgumentException("a sandbox's `still` is \"\", \"red\", \"blue\", \"crawl:red\" or \"crawl:blue\"");
            string still = entry.Sandbox["still"].Text();
            if (still != "" && still != "red" && still != "blue" && still != "crawl:red" && still != "crawl:blue")
                throw new ArgumentException("a sandbox's `still` is \"\", \"red\", \"blue\", \"crawl:red\" or \"crawl:blue\", not \"" + still + "\"");
            return still;
        }

        /// <summary>
        /// The host's own reading of a versus or sandbox entry: its men (roster keys) and place. A bench or a tutorial is its rules' (Game/Modes,
        /// ModeRules): with none it is refused, naming the mode.
        /// </summary>
        public static GameMatch Read(GameEntry entry, GameContent content, double seed = 1)
        {
            if (entry.Mode != GameModes.Versus && entry.Mode != GameModes.Sandbox)
                throw new ArgumentException("the " + entry.Mode + " mode has no rules on this host (Game/Modes ModeRules.Register)");
            var match = new GameMatch { Place = entry.Place ?? DefaultPlace };
            string[] corners = { "red", "blue" };
            for (int c = 0; c < 2; c++)
            {
                List<string> keys = c == 0 ? entry.Red : entry.Blue;
                List<BodyInputs> into = c == 0 ? match.Red : match.Blue;
                DataNode given = entry.Fighters != null && entry.Fighters.Has(corners[c]) && entry.Fighters[corners[c]].IsArray ? entry.Fighters[corners[c]] : null;
                if (given != null && given.Count > 0) { foreach (DataNode man in given.Items) into.Add(BodyInputs.Read(man, new TableLinks())); } // js-for-of (a read)
                else if (keys.Count > 0) { foreach (string key in keys) into.Add(Dressed(entry, content, content.Warrior(key), seed, c, into.Count)); } // js-for-of
                else throw new ArgumentException("a " + entry.Mode + " entry names each side's men (`red`, `blue`: roster keys, or `fighters`: their inputs)");
            }
            if (entry.Kits != null) ApplyKits(entry, content, match);
            return match;
        }

        /// <summary>
        /// A versus roster man as he goes in (menu.js:826 boutFighter, unitedit.js:143): in one of his kit's designs picked by the bout's dice (the seed, the
        /// corner and his place in his side, mixed so that the next seed is not this one's stream shifted), standing or riding as the roster made him. One given as
        /// inputs (a saved or pasted man) is never read here: he keeps his own kit. A sandbox keeps its men as they are.
        /// </summary>
        private static BodyInputs Dressed(GameEntry entry, GameContent content, BodyInputs man, double seed, int corner, int place)
        {
            if (entry.Mode != GameModes.Versus) return man;
            uint x = unchecked((uint)(long)seed * 2654435761u + (uint)(corner * 2 + place) * 40503u + 0x9e3779b9u);
            x ^= x >> 15;
            x = unchecked(x * 2246822519u);
            x ^= x >> 13;
            return content.Editor.BoutFighter(man, content.IsMounted(man), false, new Rng(x));
        }

        /// <summary>A versus side's chosen kit (`kits.red`, `kits.blue`) put on the side's first man: his armour, and on a horse or on foot.</summary>
        private static void ApplyKits(GameEntry entry, GameContent content, GameMatch match)
        {
            string[] corners = { "red", "blue" };
            for (int c = 0; c < 2; c++)
            {
                if (!entry.Kits.Has(corners[c])) continue;
                KitChoice choice = KitChoice.Read(entry.Kits[corners[c]]);
                List<BodyInputs> men = c == 0 ? match.Red : match.Blue;
                if (choice != null && men.Count > 0) men[0] = content.Kits.Apply(men[0], choice);
            }
        }

        /// <summary>main.js matchSteps then newBoutSteps: the sides as given, the names told apart (:605-611), no level, the place given.</summary>
        private static GameBout MatchBout(GameEntry entry, GameMatch match, double seed, GameContent content, int playAs)
        {
            var entries = new List<BoutEntry>();
            foreach (BodyInputs man in match.Red) entries.Add(new BoutEntry { Inputs = man, Corner = "red" }); // js-for-of
            foreach (BodyInputs man in match.Blue) entries.Add(new BoutEntry { Inputs = man, Corner = "blue" }); // js-for-of
            TellNamesApart(entries);
            GameFaces.Wear(entry.Face, entries, playAs == 1 ? "blue" : "red", 0);
            GameFaces.WearEach(entry.Faces, entries);
            Arena floor = content.Custom.DuelFloor(match.Place, out double middle);
            var setup = new BoutSetup
            {
                Floor = floor, Mode = GameModes.GameOf(entry.Mode), Scenario = null, Muster = null, Entries = entries, Seed = seed,
                Place = match.Place, General = null, BattleMode = false, SimQuality = "high", Posts = match.Posts,
            };
            World world = SimSetup.CreateSim(setup, null, content.Places, call => SimWorld.CreateWorld(content.T, call, WorldContent.Load(content.T)));
            // (the sides made about the floor's origin, then stood about where its two sides meet, each on the ground there)
            if (floor != null && match.Posts == null)
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter man = world.Fighters[i];
                    double yaw = man.Corner == "red" ? 0 : Math.PI;
                    if (man.Mount != null) { Mounted.PlaceMounted(world, man, man.Mount.At[0] + middle, man.Mount.At[1], yaw); continue; }
                    double x = man.Root[0] + middle, z = man.Root[1];
                    GridWorks works = FieldWorks.WorksOf(world.Memo, world.Arena);
                    Fighters.PlaceOnFloor(man, x, z, works != null ? FieldWorks.ReliefAt(works, x, z) : 0, yaw);
                }
            return new GameBout { Entry = entry, Setup = setup, World = world, Place = match.Place, Title = TitleOf(entry, entries) };
        }

        /// <summary>
        /// A battle card as main.js starts a level (probes-b6-world0.mjs levelSetup cites the lines): its cast from the seeded stream, each side's
        /// lead (its general, armycost.js), the names told apart, the level's scene its place, the played side's lead the general, Battle Mode.
        /// A card as the player set it up (<see cref="GameEntry.Muster"/>, main.js chooseLevelSteps with a setup): the level mustered (sim.js:65
        /// musterLevel), its men the muster's cast as given (`structuredClone(muster.cast)`), the man played the muster's lead where it names one
        /// (his side the one played, enterLevelSteps: takeSide(setup.lead.corner)), the other side's lead its general.
        /// </summary>
        private static GameBout BattleCard(GameEntry entry, double seed, GameContent content, int playAs)
        {
            if (string.IsNullOrEmpty(entry.Key)) throw new ArgumentException("a battle entry names its battle (`key`)");
            MusterSetup muster = entry.Muster != null ? GameMusters.Read(entry.Muster) : null;
            var setup = new BoutSetup { Mode = GameModes.GameOf(entry.Mode), Scenario = entry.Key, Muster = muster };
            var level = (SimSetup.ScenarioBoutLevel)SimSetup.SimLevel(setup, content.Scenarios, content.Muster, null);
            ScenarioLevel scenario = level.Level;
            WorldContent world = WorldContent.Load(content.T);
            var rosters = new OrderedMap<string, List<BodyInputs>> { ["red"] = new List<BodyInputs>(), ["blue"] = new List<BodyInputs>() };
            if (muster != null)
            {
                rosters["red"] = muster.Cast["red"].ConvertAll(BodyInputsClone.Of);
                rosters["blue"] = muster.Cast["blue"].ConvertAll(BodyInputsClone.Of);
            }
            else if (scenario.Cast != null)
            {
                CastSides sides = scenario.Cast(Rng.Seeded(seed));
                rosters["red"] = sides["red"];
                rosters["blue"] = sides["blue"];
            }
            else
                foreach ((BodyInputs inputs, string corner) in content.Scenarios.ScenarioFighters(scenario)) rosters[corner].Add(inputs); // js-for-of
            bool stage = scenario.Stage.Truthy;
            bool named = muster != null && muster.Lead.Truthy;
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            if (named) lead[muster.Lead["corner"].Text()] = (int)muster.Lead["index"].Number();
            if (scenario.Cast != null && !stage)
            {
                WorldOptions kit = world.Given(new WorldOptions());
                foreach (string corner in new[] { "red", "blue" }) // js-for-of
                {
                    if (named && muster.Lead["corner"].Text() == corner) continue;
                    int index = Worlds.DefaultGeneralIndex(kit, rosters[corner]);
                    lead[corner] = index < 0 ? 0 : index;
                }
            }
            var entries = new List<BoutEntry>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
                foreach (BodyInputs man in rosters[corner]) entries.Add(new BoutEntry { Inputs = man, Corner = corner }); // js-for-of
            TellNamesApart(entries);
            string side = named ? muster.Lead["corner"].Text() : playAs == 1 ? "blue" : "red";
            GameFaces.Wear(entry.Face, entries, side, lead[side]);
            setup.Entries = entries;
            setup.Seed = seed;
            setup.Place = scenario.Scene;
            setup.General = new BoutGeneral { Corner = side, Index = lead[side] };
            setup.BattleMode = !stage;
            setup.SimQuality = "high";
            World made = SimSetup.CreateSim(setup, level, content.Places, call => SimWorld.CreateWorld(content.T, call, world), SimGenerals.Of(content.Ai, world));
            return new GameBout { Entry = entry, Setup = setup, Level = level, World = made, Place = scenario.Scene, Title = "Battle: " + entry.Key };
        }

        /// <summary>
        /// A custom battle as main.js starts one (probes-b6d-world0.mjs customBattleSetup cites the lines): the battle file settled (or the first
        /// visit's), its setup (customSetup: every man placed), the played side's lead, the other side's general, Battle Mode; the generals' guards
        /// are the random armies' retainers (randomarmy.js guardRetainer). <paramref name="battle"/>: the battle, settled.
        /// </summary>
        /// <summary>The weather key a level's data carries (custombattle.js :303 `weather: { town: { name } }`), read defensively: null where any step is missing or not a string.</summary>
        public static string WeatherKeyOf(LevelPlain data)
        {
            if (data == null) return null;
            LevelPlain name = data["weather"]["town"]["name"];
            return name.Kind == LevelPlain.Kinds.String ? name.Text() : null;
        }

        private static GameBout CustomBattle(GameEntry entry, LevelPlain battle, double seed, GameContent content)
        {
            CustomBattles custom = content.Custom;
            MusterSetup muster = custom.CustomSetup(battle);
            string playSide = muster.Lead.Truthy ? muster.Lead["corner"].Text() : "red";
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            if (muster.Lead.Truthy) lead[playSide] = (int)muster.Lead["index"].Number();
            ScenarioLevel scenario = custom.CustomLevelOf(muster.Battle).Level;
            var rosters = new OrderedMap<string, List<BodyInputs>>();
            foreach (string corner in new[] { "red", "blue" }) rosters[corner] = muster.Cast[corner].ConvertAll(BodyInputsClone.Of); // js-for-of
            WorldContent world = WorldContent.Load(content.T);
            if (scenario.Cast != null && !scenario.Stage.Truthy)
            {
                WorldOptions kit = world.Given(new WorldOptions());
                foreach (string corner in new[] { "red", "blue" }) // js-for-of
                {
                    if (muster.Lead.Truthy && playSide == corner) continue;
                    int index = Worlds.DefaultGeneralIndex(kit, rosters[corner]);
                    lead[corner] = index < 0 ? 0 : index;
                }
            }
            var setup = new BoutSetup { Mode = "level", Scenario = custom.Key, Muster = muster };
            IBoutLevel level = SimSetup.SimLevel(setup, content.Scenarios, content.Muster, custom);
            ScenarioLevel fought = ((SimSetup.CustomBoutLevel)level).Level;
            var entries = new List<BoutEntry>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
                foreach (BodyInputs man in rosters[corner]) entries.Add(new BoutEntry { Inputs = man, Corner = corner }); // js-for-of
            TellNamesApart(entries);
            GameFaces.Wear(entry.Face, entries, playSide, lead[playSide]);
            // (a face shaped for one man of this battle, over the player's own)
            GameFaces.WearBuilt(muster.Battle, entries);
            setup.Entries = entries;
            setup.Seed = seed;
            setup.Place = fought.Scene;
            setup.General = new BoutGeneral { Corner = playSide, Index = lead[playSide] };
            setup.BattleMode = !fought.Stage.Truthy;
            setup.SimQuality = "high";
            World bout = SimSetup.CreateSim(setup, level, content.Places, call => SimWorld.CreateWorld(content.T, call, world),
                SimGenerals.Of(content.Ai, world, content.Armies.GuardRetainer));
            return new GameBout { Entry = entry, Setup = setup, Level = level, World = bout, Place = fought.Scene, Title = "Custom battle", WeatherKey = entry.Mode == GameModes.Custom ? WeatherKeyOf(fought.Data) : null };
        }

        /// <summary>main.js:605-611: a name used twice gets a number. The man who leads keeps his own, wherever he stands in the order (Unity: Batu was "Batu 2").</summary>
        private static void TellNamesApart(List<BoutEntry> entries)
        {
            var names = new OrderedMap<string, int>();
            for (int i = 0; i < entries.Count; i++) if (entries[i].Inputs.Leads == true) names[entries[i].Inputs.Name] = 1;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i].Inputs.Leads == true) continue;
                string name = entries[i].Inputs.Name;
                int count = (names.TryGetValue(name, out int had) ? had : 0) + 1;
                names[name] = count;
                if (count > 1) entries[i].Inputs = BodyInputs.JsWith(entries[i].Inputs, ("name", name.Split(' ')[0] + " " + count));
            }
        }

        private static string TitleOf(GameEntry entry, List<BoutEntry> entries)
        {
            string red = entries.Count > 0 ? entries[0].Inputs.Name : "?";
            string blue = "?";
            foreach (BoutEntry e in entries) if (e.Corner == "blue") { blue = e.Inputs.Name; break; } // js-for-of
            return entry.Mode + ": " + red + " against " + blue;
        }

        /// <summary>
        /// Whether the bout is over: the mode's own end (E-MODES' rules) or the verdict (battleend.js, as the host judges it after each tick).
        /// Null while it goes on.
        /// </summary>
        public static string EndOf(World world, IGameModeRules rules)
        {
            string own = rules?.Ended(world);
            if (own != null) return own;
            return world.Verdict != null ? "verdict" : null;
        }
    }
}
