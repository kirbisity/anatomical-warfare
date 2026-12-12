// The game's ways in (lane B4c): one entry key for each mode the menu starts, read from a start's `entry` (Game/Host/LiveHost.Bout.cs), and the
// one path that makes its world: a BoutSetup as main.js newBoutSteps writes it (:591-626) for the part of the game it names, then createSim
// (SimSetup.CreateSim) over HACS's content. The modes and what the web calls them (main.js setGame's `state.game`):
//   battle   a battle card (scenarios.js SCENARIOS[key]): game 'level', its cast drawn from the seed, Battle Mode's generals (:623);
//   custom   a custom battle (custombattle.js): a battle file (the saved-setup format, D57) or, with none, firstBattle(); game 'level';
//   versus   a one-on-one or any sides from the rosters (main.js matchSteps, game 'versus');
//   sandbox  the sandbox's ring (game 'sandbox'): its rosters and place;
//   bench    a roster's Test bench (main.js testBench: game 'versus' with the bench's men): E-MODES' (IGameModeRules), a stand-in here;
//   tutorial the training yard (main.js enterTutorialSteps, game 'tutorial'): E-MODES' (IGameModeRules), a stand-in here.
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
    /// One way into the game: `{ mode, key?, red?, blue?, place?, battle? }`. `key`: the battle card's key (battle), the unit benched (bench),
    /// the tutorial's part ('yard', 'battle'). `red`, `blue`: roster keys (versus, sandbox). `place`: a place's key (versus, sandbox). `battle`: a
    /// battle file's object (custom; none: the first visit's battle).
    /// </summary>
    public sealed class GameEntry
    {
        public string Mode;
        public string Key;
        public List<string> Red = new List<string>(), Blue = new List<string>();
        public string Place;
        /// <summary>The custom battle's file (its object), or null.</summary>
        public DataNode Battle;

        /// <summary>An entry from its JSON object. An unknown mode is thrown; an on-hold one reads (and is refused where it would be built).</summary>
        public static GameEntry Read(DataNode node)
        {
            if (node == null || !node.IsObject) throw new ArgumentException("a game entry is an object { mode, ... }");
            var entry = new GameEntry { Mode = Text(node, "mode"), Key = Text(node, "key"), Place = Text(node, "place") };
            if (!GameModes.Known(entry.Mode)) throw new ArgumentException("no game mode '" + entry.Mode + "' (battle, custom, versus, sandbox, bench, tutorial)");
            entry.Red = Keys(node, "red");
            entry.Blue = Keys(node, "blue");
            entry.Battle = node.Has("battle") && node["battle"].IsObject ? node["battle"] : null;
            return entry;
        }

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
        /// <summary>The bench's posts (sim.js standPosts): not ported (SimSetup throws on them), so null until it is.</summary>
        public object Posts;
    }

    /// <summary>
    /// THE SEAM FOR E-MODES (Game/Modes, Game/Tutorial): a mode's own game logic, handed to the host by <see cref="LiveHostData.Modes"/>. The
    /// host makes the world from <see cref="Match"/> and steps it; <see cref="Ended"/> is asked after every tick. The tutorial's steps, the bench's
    /// men and posts and the random fight's draw are E-MODES'; until they register theirs, the host's stand-ins are used (GameEntries).
    /// </summary>
    public interface IGameModeRules
    {
        /// <summary>The bout an entry of this mode fights (null: the host's own reading of the entry).</summary>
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
            var editor = new UnitEditor(t, Cost, new CastMakers(t, CastTables.Load()), UnitEditTables.Load());
            Custom = new CustomBattles(t, Factions, Roster, scenarios, Cost, Themes, Muster, Armies, editor, CustomBattleTables.Load());
            Places = new PlaceArenas(ArenaSizeTables.Load(readData));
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
        /// <summary>The place the viewer dresses.</summary>
        public string Place;
        /// <summary>The bout's title for the recording's header.</summary>
        public string Title;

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
        /// battle card the played side's lead is its general). <paramref name="rules"/>: E-MODES' rules for the entry's mode, or null (the stand-in).
        /// </summary>
        public static GameBout Create(GameEntry entry, double seed, GameContent content, IGameModeRules rules = null, int playAs = -1)
        {
            if (entry == null) throw new ArgumentNullException(nameof(entry));
            if (GameModes.OnHold(entry.Mode)) throw new GameModeOnHoldException(entry.Mode);
            switch (entry.Mode)
            {
                case GameModes.Battle: return BattleCard(entry, seed, content, playAs);
                case GameModes.Custom: return CustomBattle(entry, seed, content);
                case GameModes.Versus: case GameModes.Sandbox: case GameModes.Bench: case GameModes.Tutorial:
                    return MatchBout(entry, rules?.Match(entry, content, seed) ?? StandIn(entry, content), seed, content);
                default: throw new ArgumentException("no game mode '" + entry.Mode + "'");
            }
        }

        /// <summary>
        /// The host's own reading of a match entry. versus and sandbox: the entry's men (roster keys) and place. bench (STAND-IN for E-MODES'
        /// testbench.js unitBench): the unit benched (red) against the roster's next warrior, in the gauntlet's place, no posts. tutorial
        /// (STAND-IN for E-MODES' yard): main.js YARD's two men as the roster has them (the rōnin trainee, the plate knight partner), in the
        /// Colosseum, none of the yard's steps.
        /// </summary>
        public static GameMatch StandIn(GameEntry entry, GameContent content)
        {
            var match = new GameMatch { Place = entry.Place ?? DefaultPlace };
            switch (entry.Mode)
            {
                case GameModes.Bench:
                {
                    string unit = entry.Key ?? (entry.Red.Count > 0 ? entry.Red[0] : null) ?? throw new ArgumentException("a bench entry names its unit (`key`)");
                    match.Red.Add(content.Warrior(unit));
                    match.Blue.Add(content.Warrior(entry.Blue.Count > 0 ? entry.Blue[0] : NextWarrior(content, unit)));
                    return match;
                }
                case GameModes.Tutorial:
                    match.Red.Add(content.Warrior("ronin"));
                    match.Blue.Add(content.Warrior("plate"));
                    return match;
                default:
                    if (entry.Red.Count == 0 || entry.Blue.Count == 0) throw new ArgumentException("a " + entry.Mode + " entry names each side's men (`red`, `blue`: roster keys)");
                    foreach (string key in entry.Red) match.Red.Add(content.Warrior(key)); // js-for-of
                    foreach (string key in entry.Blue) match.Blue.Add(content.Warrior(key)); // js-for-of
                    return match;
            }
        }

        private static string NextWarrior(GameContent content, string unit)
        {
            IReadOnlyList<RosterCard> all = content.Roster.Warriors;
            for (int i = 0; i < all.Count; i++) if (all[i].Key == unit) return all[(i + 1) % all.Count].Key;
            return all[0].Key;
        }

        /// <summary>main.js matchSteps then newBoutSteps: the sides as given, the names told apart (:605-611), no level, the place given.</summary>
        private static GameBout MatchBout(GameEntry entry, GameMatch match, double seed, GameContent content)
        {
            var entries = new List<BoutEntry>();
            foreach (BodyInputs man in match.Red) entries.Add(new BoutEntry { Inputs = man, Corner = "red" }); // js-for-of
            foreach (BodyInputs man in match.Blue) entries.Add(new BoutEntry { Inputs = man, Corner = "blue" }); // js-for-of
            TellNamesApart(entries);
            var setup = new BoutSetup
            {
                Mode = GameModes.GameOf(entry.Mode), Scenario = null, Muster = null, Entries = entries, Seed = seed,
                Place = match.Place, General = null, BattleMode = false, SimQuality = "high", Posts = match.Posts,
            };
            World world = SimSetup.CreateSim(setup, null, content.Places, call => SimWorld.CreateWorld(content.T, call, WorldContent.Load(content.T)));
            return new GameBout { Entry = entry, Setup = setup, World = world, Place = match.Place, Title = TitleOf(entry, entries) };
        }

        /// <summary>
        /// A battle card as main.js starts a level (probes-b6-world0.mjs levelSetup cites the lines): its cast from the seeded stream, each side's
        /// lead (its general, armycost.js), the names told apart, the level's scene its place, the played side's lead the general, Battle Mode.
        /// </summary>
        private static GameBout BattleCard(GameEntry entry, double seed, GameContent content, int playAs)
        {
            if (string.IsNullOrEmpty(entry.Key)) throw new ArgumentException("a battle entry names its battle (`key`)");
            var setup = new BoutSetup { Mode = GameModes.GameOf(entry.Mode), Scenario = entry.Key, Muster = null };
            var level = (SimSetup.ScenarioBoutLevel)SimSetup.SimLevel(setup, content.Scenarios);
            ScenarioLevel scenario = level.Level;
            WorldContent world = WorldContent.Load(content.T);
            var rosters = new OrderedMap<string, List<BodyInputs>> { ["red"] = new List<BodyInputs>(), ["blue"] = new List<BodyInputs>() };
            if (scenario.Cast != null)
            {
                CastSides sides = scenario.Cast(Rng.Seeded(seed));
                rosters["red"] = sides["red"];
                rosters["blue"] = sides["blue"];
            }
            else
                foreach ((BodyInputs inputs, string corner) in content.Scenarios.ScenarioFighters(scenario)) rosters[corner].Add(inputs); // js-for-of
            bool stage = scenario.Stage.Truthy;
            var lead = new OrderedMap<string, int> { ["red"] = 0, ["blue"] = 0 };
            if (scenario.Cast != null && !stage)
            {
                WorldOptions kit = world.Given(new WorldOptions());
                foreach (string corner in new[] { "red", "blue" }) // js-for-of
                {
                    int index = Worlds.DefaultGeneralIndex(kit, rosters[corner]);
                    lead[corner] = index < 0 ? 0 : index;
                }
            }
            var entries = new List<BoutEntry>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
                foreach (BodyInputs man in rosters[corner]) entries.Add(new BoutEntry { Inputs = man, Corner = corner }); // js-for-of
            TellNamesApart(entries);
            string side = playAs == 1 ? "blue" : "red";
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
        /// are the random armies' retainers (randomarmy.js guardRetainer).
        /// </summary>
        private static GameBout CustomBattle(GameEntry entry, double seed, GameContent content)
        {
            CustomBattles custom = content.Custom;
            LevelPlain battle = entry.Battle != null ? custom.SettleBattle(LevelPlain.From(entry.Battle)) : custom.FirstBattle();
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
            var setup = new BoutSetup { Mode = GameModes.GameOf(entry.Mode), Scenario = custom.Key, Muster = muster };
            IBoutLevel level = SimSetup.SimLevel(setup, content.Scenarios, content.Muster, custom);
            ScenarioLevel fought = ((SimSetup.CustomBoutLevel)level).Level;
            var entries = new List<BoutEntry>();
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
                foreach (BodyInputs man in rosters[corner]) entries.Add(new BoutEntry { Inputs = man, Corner = corner }); // js-for-of
            TellNamesApart(entries);
            setup.Entries = entries;
            setup.Seed = seed;
            setup.Place = fought.Scene;
            setup.General = new BoutGeneral { Corner = playSide, Index = lead[playSide] };
            setup.BattleMode = !fought.Stage.Truthy;
            setup.SimQuality = "high";
            AiData ai = content.Ai;
            RandomArmy armies = content.Armies;
            SimSetup.ArmGeneralsCall generals = (made, corner, index, isCustom, guards) =>
                BattleGeneralFns.ArmGenerals(ai, made, corner, index, isCustom, GuardCounts(guards),
                    (inputs, than) => world.Cost.NoBetterKit(made.Memo, inputs, than),
                    isCustom ? (general, n) => armies.GuardRetainer(general, (int)n) : (Func<BodyInputs, double, BodyInputs>)null);
            World bout = SimSetup.CreateSim(setup, level, content.Places, call => SimWorld.CreateWorld(content.T, call, world), generals);
            return new GameBout { Entry = entry, Setup = setup, Level = level, World = bout, Place = fought.Scene, Title = "Custom battle" };
        }

        /// <summary>A level's guards by corner (SimGenerals' reading, which hands no retainer: the custom battle's needs one).</summary>
        private static OrderedMap<string, double> GuardCounts(object guards)
        {
            if (guards == null) return null;
            var counts = new OrderedMap<string, double>(jsObjectKeys: true);
            if (guards is LevelPlain plain)
            {
                if (plain.IsNullish) return null;
                for (int i = 0; i < plain.Keys.Count; i++) counts[plain.Keys[i]] = plain[plain.Keys[i]].Number();
                return counts;
            }
            if (guards is DataNode node)
            {
                if (node.IsNull) return null;
                foreach (KeyValuePair<string, DataNode> member in node.Members) counts[member.Key] = member.Value.Number(); // js-for-of (a read)
                return counts;
            }
            throw new NotPortedException("sim.js:87 armGenerals' `guards` of a " + guards.GetType().Name);
        }

        /// <summary>main.js:605-611: a name used twice gets a number.</summary>
        private static void TellNamesApart(List<BoutEntry> entries)
        {
            var names = new OrderedMap<string, int>();
            for (int i = 0; i < entries.Count; i++)
            {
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
