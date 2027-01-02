using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Sim.Foundation;

namespace Hacs.Menu.Setup
{
    /// <summary>One man on a setup screen's ground: the unit he is of (its key) and where he stands (x, z in the arena's frame, m).</summary>
    public struct PlacedMan
    {
        public string Unit;
        public double X, Z;
    }

    /// <summary>A formation a side may be drawn up in (muster.js formationsOf): its key and label.</summary>
    public sealed class FormationOption
    {
        public readonly string Key, Label;

        public FormationOption(string key, string label)
        {
            Key = key;
            Label = label;
        }
    }

    /// <summary>
    /// A battle being set up (muster.js, musterview.js): the ground's size, each side's zone, units and men as put, what each side costs, and what the
    /// screen does to them: place a man, fill a box, take one away, draw a side up in a formation, clear or reset a side. Plain data and plain calls, no
    /// Unity type and no sim type in its face, so a screen of any kind holds it. <see cref="Request"/> is what Fight sends; <see cref="Save"/> is the
    /// setup as a file (the hook the saved setups slice takes: its text is the muster or the battle file the host reads).
    /// A battle card's sheet starts from the card's own armies; a custom battle's from the armies its map and factions roll.
    /// </summary>
    public sealed class MusterSheet
    {
        private static readonly string[] Corners = { "red", "blue" };

        private readonly GameContent _content;
        private readonly string _battle;           // a battle card's key, or null for a custom battle
        private LevelPlain _file;                 // a custom battle's file as the picker made it (the men are the sheet's)
        private ScenarioLevel _level;
        private readonly List<SetupUnit>[] _units = new List<SetupUnit>[2];
        private readonly List<MusterMan>[] _men = new List<MusterMan>[2];
        private readonly List<MusterMan>[] _start = new List<MusterMan>[2];
        private readonly double[] _cost = new double[2];
        private bool _costed;
        private int _serial = 1000;
        private readonly MusterMan[] _general = new MusterMan[2];   // each side's chosen general (a custom battle's), by the man himself so a take-away does not move him

        private readonly bool[] _generated = new bool[2];       // a side the game rolled (not set up by hand): the enemy's is matched again when the player's changes
        private readonly bool[] _startGenerated = new bool[2];
        private readonly LevelPlain[] _edits = { LevelPlain.Object(), LevelPlain.Object() };   // each side's unit edits ({ unit: { fed?, armour?, women? } }), a custom battle's

        private MusterSheet(GameContent content, string battle, LevelPlain file, ScenarioLevel level, string title)
        {
            _content = content;
            _battle = battle;
            _file = file;
            _level = level;
            Title = title;
            var formations = new List<FormationOption>();
            foreach ((string key, string label, string glyph) in content.Muster.FormationsOf()) formations.Add(new FormationOption(key, label)); // js-for-of
            Formations = formations;
        }

        /// <summary>The battle card's key, or "custom".</summary>
        public string Title { get; }

        public bool IsCustom => _battle == null;

        public IReadOnlyList<FormationOption> Formations { get; }

        /// <summary>The side played: 0 red, 1 blue.</summary>
        /// <summary>The side the player controls: 0 red, 1 blue, or <see cref="Watch"/> (-1) for none (the side pick's Just watch). The request carries it as is.</summary>
        public int PlayAs { get; set; }

        /// <summary>PlayAs for watching the battle without controlling a side.</summary>
        public const int Watch = -1;

        /// <summary>True when no side is the player's.</summary>
        public bool Watching => PlayAs == Watch;

        /// <summary>A custom battle whose enemy (blue, where nobody is played) stands and does nothing, as the sandbox's: to march, form up or look at an army with no fight coming (GameEntry.Still).</summary>
        public bool EnemyStands { get; set; }

        /// <summary>Half the floor's length (x) and width (z), m.</summary>
        public double HalfX => _level.Data["arena"]["halfX"].Number();

        public double HalfZ => _level.Data["arena"]["halfZ"].Number();

        /// <summary>The most men one side may have, and both together (the level's caps; infinity where none).</summary>
        public double SideCap => _content.Muster.CapsOf(_level).Side;

        public double TotalCap => _content.Muster.CapsOf(_level).Total;

        // ---- Making -----------------------------------------------------------------------------------------------------------------------------

        /// <summary>The setup of the battle card <paramref name="battle"/>, each side as the card has it (an unknown key is thrown).</summary>
        public static MusterSheet ForBattle(GameContent content, string battle)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (string.IsNullOrEmpty(battle)) throw new ArgumentException("a setup is of a battle (its key)");
            ScenarioLevel level = content.Scenarios.BattleOf(battle);
            var sheet = new MusterSheet(content, battle, null, level, battle);
            for (int c = 0; c < 2; c++)
            {
                sheet._units[c] = content.Muster.UnitsOf(level, Corners[c]);
                sheet._men[c] = SetupMen.OwnArmy(content, level, Corners[c]);
            }
            return sheet.Started();
        }

        /// <summary>The setup of a custom battle on ground <paramref name="map"/> (a key of <see cref="CustomMaps"/>), the sides of factions <paramref name="red"/> and <paramref name="blue"/> (keys of <see cref="CustomFactions"/>).</summary>
        public static MusterSheet ForCustom(GameContent content, string map, string red, string blue, string weather = null,
            IReadOnlyList<string> redAllies = null, IReadOnlyList<string> blueAllies = null)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            CustomBattles custom = content.Custom;
            if (!custom.HasMap(map)) throw new ArgumentException("no custom ground '" + map + "'");
            var factions = new OrderedMap<string, string>();
            factions["red"] = red;
            factions["blue"] = blue;
            var allies = new OrderedMap<string, List<string>>();
            if (redAllies != null) allies["red"] = new List<string>(redAllies);
            if (blueAllies != null) allies["blue"] = new List<string>(blueAllies);
            LevelPlain file = custom.ChangeBattle(custom.FirstBattle(), LevelPlain.Of(map), factions, allies.Count > 0 ? allies : null, string.IsNullOrEmpty(weather) ? null : LevelPlain.Of(weather));
            // (a side given allies is rolled again, so their men are in it: the army of each of its factions, as the content rolls it)
            for (int c = 0; c < 2; c++)
            {
                string corner = Corners[c];
                if (allies.TryGetValue(corner, out List<string> given) && given.Count > 0) file = custom.RollSide(file, corner);
            }
            return OfCustom(content, file);
        }

        /// <summary>The setup of a custom battle from its file (a saved setup's, or the picker's).</summary>
        public static MusterSheet OfCustom(GameContent content, LevelPlain file)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            CustomLevel level = content.Custom.CustomLevelOf(file);
            var sheet = new MusterSheet(content, null, file, level.Level, "custom");
            for (int c = 0; c < 2; c++)
            {
                sheet._units[c] = level.Units[Corners[c]];
                sheet._men[c] = SetupMen.FileArmy(file, Corners[c]);
                sheet._generated[c] = file["sides"][Corners[c]]["generated"].Truthy;
                sheet._edits[c] = EditsIn(file, Corners[c]);
            }
            // (a file's men past their side's ground stand on the map where the battle will have them)
            for (int c = 0; c < 2; c++) sheet.Bring(c);
            return sheet.Started();
        }

        private static LevelPlain EditsIn(LevelPlain file, string corner)
        {
            LevelPlain edits = file["sides"][corner]["edits"];
            return edits.Kind == LevelPlain.Kinds.Object ? edits : LevelPlain.Object();
        }

        private MusterSheet Started()
        {
            for (int c = 0; c < 2; c++)
            {
                _start[c] = Copy(_men[c]);
                _startGenerated[c] = _generated[c];
            }
            return this;
        }

        // (the men are moved in place by a drawing up, so the start is kept as copies)
        private static List<MusterMan> Copy(List<MusterMan> men)
        {
            var list = new List<MusterMan>(men.Count);
            foreach (MusterMan man in men) list.Add(new MusterMan { Unit = man.Unit, X = man.X, Z = man.Z, Serial = man.Serial, Inputs = man.Inputs, Build = man.Build }); // js-for-of
            return list;
        }

        // ---- Reading ----------------------------------------------------------------------------------------------------------------------------

        private static int Side(string corner)
        {
            if (corner == "red") return 0;
            if (corner == "blue") return 1;
            throw new ArgumentException("a side is 'red' or 'blue', not '" + corner + "'");
        }

        /// <summary>The side's units, in the level's order, each priced.</summary>
        public IReadOnlyList<UnitOption> Units(string corner) => UnitOption.All(_content, _units[Side(corner)]);

        /// <summary>The side's units by the people each is of.</summary>
        public PickList UnitPicks(string corner) => PickBook.Of(_content).Side(_units[Side(corner)]);

        public SideZone Zone(string corner) => SideZone.Of(_content, _level, corner);

        public int Count(string corner) => _men[Side(corner)].Count;

        /// <summary>The side's men as they stand now.</summary>
        public IReadOnlyList<PlacedMan> Men(string corner)
        {
            List<MusterMan> men = _men[Side(corner)];
            var list = new List<PlacedMan>(men.Count);
            for (int i = 0; i < men.Count; i++) list.Add(new PlacedMan { Unit = men[i].Unit, X = men[i].X, Z = men[i].Z });
            return list;
        }

        /// <summary>How many more men the side may have under the caps.</summary>
        public int Room(string corner) => (int)_content.Muster.RoomFor(_level, _men[0].Count, _men[1].Count, corner, 1e9);

        /// <summary>What the side's men cost (armycost.js armyCost), summed as the army is.</summary>
        public SideCost Cost(string corner)
        {
            int side = Side(corner);
            if (!_costed)
            {
                if (IsCustom)
                {
                    LevelPlain file = SetupMen.CustomFile(_content, _file, _men[0], _men[1], redEdits: _edits[0], blueEdits: _edits[1]);
                    for (int c = 0; c < 2; c++) _cost[c] = _men[c].Count == 0 ? 0 : _content.Custom.SideCost(file, Corners[c]);
                }
                else
                {
                    CastSides cast = CastSides.Of(SetupMen.InputsOf(_units[0], _men[0]), SetupMen.InputsOf(_units[1], _men[1]));
                    for (int c = 0; c < 2; c++) _cost[c] = _content.SideCost(cast, Corners[c]);
                }
                _costed = true;
            }
            return new SideCost(corner, _men[side].Count, _cost[side]);
        }

        /// <summary>Both sides have men to fight with.</summary>
        public bool CanFight => _men[0].Count > 0 && _men[1].Count > 0;

        // ---- Doing ------------------------------------------------------------------------------------------------------------------------------

        private SetupUnit Unit(int side, string key)
        {
            foreach (SetupUnit unit in _units[side]) if (unit.Id == key) return unit; // js-for-of
            throw new ArgumentException("no unit '" + key + "' on the " + Corners[side] + " side");
        }

        /// <summary>The nearest place to (x, z) that is on the side's ground: where a man dragged past its edge is held.</summary>
        public (double X, double Z) Held(string corner, double x, double z)
        {
            Side(corner);
            double[] at = _content.Muster.IntoZone(_level, corner, new[] { x, z });
            return (at[0], at[1]);
        }

        private List<bool> Riders(int side, List<MusterMan> men)
        {
            var rides = new List<bool>(men.Count);
            for (int i = 0; i < men.Count; i++) { SetupUnit his = _units[side].Find(unit => unit.Id == men[i].Unit); rides.Add(his != null && his.Mounted); }
            return rides;
        }

        // The side's men where the battle takes them: the whole side moved inside its ground, no two on one spot.
        private void Bring(int side) => Stand(_men[side], _content.Muster.IntoZoneWhole(_level, Corners[side], Places(_men[side]), Riders(side, _men[side])));

        // No two of the side's men on one spot: `last` (or those added last) make room, the others stay.
        private void Apart(int side, MusterMan last = null)
        {
            List<MusterMan> men = _men[side];
            if (last != null) { men = new List<MusterMan>(men); men.Remove(last); men.Add(last); }
            Stand(men, _content.Muster.SetApart(_level, Corners[side], Places(men), Riders(side, men)));
        }

        private static List<double[]> Places(List<MusterMan> men)
        {
            var places = new List<double[]>(men.Count);
            for (int i = 0; i < men.Count; i++) places.Add(new[] { men[i].X, men[i].Z });
            return places;
        }

        private static void Stand(List<MusterMan> men, List<double[]> places)
        {
            for (int i = 0; i < men.Count; i++) { men[i].X = places[i][0]; men[i].Z = places[i][1]; }
        }

        /// <summary>Puts one man of <paramref name="unit"/> at (x, z) on the side's ground; false where it is outside the side's zone or the caps are full.</summary>
        public bool Add(string corner, string unit, double x, double z)
        {
            int side = Side(corner);
            SetupUnit made = Unit(side, unit);
            if (!_content.Muster.InZone(_level, corner, new[] { x, z }) || Room(corner) < 1) return false;
            _men[side].Add(new MusterMan { Unit = made.Id, X = x, Z = z, Serial = _serial++ });
            Apart(side);
            _generated[side] = false;
            _costed = false;
            return true;
        }

        /// <summary>Fills the box dragged from (x0, z0) to (x1, z1) on the side's ground with men of <paramref name="unit"/> (muster.js boxFill); how many were put.</summary>
        public int Fill(string corner, string unit, double x0, double z0, double x1, double z1)
        {
            int side = Side(corner);
            SetupUnit made = Unit(side, unit);
            List<double[]> spots = _content.Muster.BoxFill(_level, corner, new[] { x0, z0 }, new[] { x1, z1 }, made, _men[0].Count, _men[1].Count);
            for (int i = 0; i < spots.Count; i++) _men[side].Add(new MusterMan { Unit = made.Id, X = spots[i][0], Z = spots[i][1], Serial = _serial++ });
            if (spots.Count > 0) { Apart(side); _costed = false; _generated[side] = false; }
            return spots.Count;
        }

        /// <summary>
        /// Puts up to <paramref name="count"/> more men of <paramref name="unit"/> on open ground of the side's zone (the +5 / +50 of a unit's card): the zone filled
        /// at the box's close order, the places a man already holds skipped, the caps held. How many were put.
        /// </summary>
        public int AddMany(string corner, string unit, int count)
        {
            int side = Side(corner);
            SetupUnit made = Unit(side, unit);
            SideZone zone = Zone(corner);
            List<double[]> spots = _content.Muster.BoxFill(_level, corner, new[] { zone.MinX, zone.MinZ }, new[] { zone.MaxX, zone.MaxZ }, made, _men[0].Count, _men[1].Count);
            int put = 0;
            for (int i = 0; i < spots.Count && put < count; i++)
            {
                if (ManAt(corner, spots[i][0], spots[i][1], FreeReach) >= 0) continue;
                _men[side].Add(new MusterMan { Unit = made.Id, X = spots[i][0], Z = spots[i][1], Serial = _serial++ });
                put++;
            }
            if (put > 0) { _costed = false; _generated[side] = false; }
            return put;
        }

        private const double FreeReach = 0.6;

        /// <summary>How many men of <paramref name="unit"/> the side has.</summary>
        public int CountOf(string corner, string unit)
        {
            int n = 0;
            List<MusterMan> men = _men[Side(corner)];
            for (int i = 0; i < men.Count; i++) if (men[i].Unit == unit) n++;
            return n;
        }

        /// <summary>The index of the side's man nearest (x, z) within <paramref name="reach"/> m, or -1 where none is.</summary>
        public int ManAt(string corner, double x, double z, double reach)
        {
            int side = Side(corner);
            int best = -1;
            double nearest = reach * reach;
            for (int i = 0; i < _men[side].Count; i++)
            {
                double dx = _men[side][i].X - x, dz = _men[side][i].Z - z, d = dx * dx + dz * dz;
                if (d <= nearest) { nearest = d; best = i; }
            }
            return best;
        }

        /// <summary>Takes away the man of the side nearest (x, z) within <paramref name="reach"/> m; false where none is.</summary>
        public bool Remove(string corner, double x, double z, double reach)
        {
            int best = ManAt(corner, x, z, reach);
            return best >= 0 && RemoveAt(corner, best);
        }

        /// <summary>Takes away the side's <paramref name="index"/>th man (muster remove); false for an index with no man.</summary>
        public bool RemoveAt(string corner, int index)
        {
            int side = Side(corner);
            if (index < 0 || index >= _men[side].Count) return false;
            _men[side].RemoveAt(index);
            _generated[side] = false;
            _costed = false;
            return true;
        }

        /// <summary>Whether (x, z) is on the side's own ground (the shaded zone), with a little slack as the web's tap has.</summary>
        public bool OnGround(string corner, double x, double z)
        {
            Side(corner);
            return _content.Muster.InZone(_level, corner, new[] { x, z }, 0.5);
        }

        /// <summary>Moves the side's <paramref name="index"/>th man to (x, z) (muster moveHim); false where that is off the side's ground or there is no such man. His unit, edits and generalship stay.</summary>
        public bool MoveMan(string corner, int index, double x, double z)
        {
            int side = Side(corner);
            if (index < 0 || index >= _men[side].Count || !OnGround(corner, x, z)) return false;
            double[] at = _content.Muster.IntoZone(_level, corner, new[] { x, z });
            _men[side][index].X = at[0];
            _men[side][index].Z = at[1];
            Apart(side, _men[side][index]);
            _generated[side] = false;
            return true;
        }

        /// <summary>Whether the game rolled the side (it was not set up by hand): its army is matched again to the player's when that changes.</summary>
        public bool IsGenerated(string corner) => _generated[Side(corner)];

        /// <summary>The side played ("red" or "blue").</summary>
        public string PlayerCorner => PlayAs == 1 ? "blue" : "red";

        /// <summary>The cost the rolled enemy is given: the player's side's cost times <see cref="BudgetScale"/> (silver oz).</summary>
        public double EnemyBudget => Cost(PlayerCorner).Total * BudgetScale;

        /// <summary>Sends every man of the side home.</summary>
        public void Clear(string corner)
        {
            _men[Side(corner)].Clear();
            _generated[Side(corner)] = false;
            _costed = false;
        }

        /// <summary>Puts the side back as the setup began.</summary>
        public void Reset(string corner)
        {
            int side = Side(corner);
            _men[side] = Copy(_start[side]);
            _generated[side] = _startGenerated[side];
            _costed = false;
        }

        /// <summary>Draws the side's men up in the formation <paramref name="key"/> (one of <see cref="Formations"/>), in its zone.</summary>
        public void DrawUp(string corner, string formation)
        {
            int side = Side(corner);
            List<MusterMan> men = _men[side];
            if (men.Count == 0) return;
            List<double[]> places = _content.Muster.DrawUp(_level, corner, SetupMen.InputsOf(_units[side], men), formation);
            for (int i = 0; i < men.Count; i++)
            {
                if (places[i] == null) continue;
                men[i].X = places[i][0];
                men[i].Z = places[i][1];
            }
        }

        // ---- The generals (a custom battle's) ----------------------------------------------------------------------------------------------------

        /// <summary>The side's chosen general: the index of the man who leads it, or -1 where none is chosen (the side's own) or he has been taken away.</summary>
        public int General(string corner)
        {
            int side = Side(corner);
            return _general[side] == null ? -1 : _men[side].IndexOf(_general[side]);
        }

        /// <summary>Makes the side's <paramref name="index"/>th man its general (a custom battle only); -1 takes the choice back. False for a battle card or an index with no man.</summary>
        public bool SetGeneral(string corner, int index)
        {
            int side = Side(corner);
            if (!IsCustom) return false;
            if (index < 0) { _general[side] = null; return true; }
            if (index >= _men[side].Count) return false;
            _general[side] = _men[side][index];
            return true;
        }

        // ---- What the side pick and the loading card say of the sides ---------------------------------------------------------------------------

        /// <summary>
        /// The side as the side pick names it (main.js labelSides): who leads it (the chosen general, else its first man), his faction and how many men
        /// it has. The words are the data's own English, for <see cref="Strings.Name(string)"/> to put in the language in force.
        /// </summary>
        public SideBrief Brief(string corner)
        {
            int side = Side(corner);
            int lead = IsCustom ? General(corner) : -1;
            if (lead < 0) lead = 0;
            string leadName = "", faction = "", people = "";
            if (lead < _men[side].Count)
            {
                string unit = _men[side][lead].Unit;
                foreach (SetupUnit each in _units[side])
                {
                    if (each.Id != unit) continue;
                    leadName = each.Label ?? "";
                    var spec = _content.Factions.Polity(_content.Factions.PolityKey(each.Faction));
                    people = _content.Factions.PolityKey(each.Faction) ?? "";
                    faction = spec != null && spec.Has("label") ? spec["label"].Text() : "";
                    break;
                }
            }
            return new SideBrief(leadName, faction, _men[side].Count, people);
        }

        /// <summary>A custom battle's ground as the loading card names it (customLevel's `place`), or null for a battle card (the catalog has its place).</summary>
        public string PlaceName => IsCustom && _level.Data["place"].Kind == LevelPlain.Kinds.String ? _level.Data["place"].Text() : null;

        /// <summary>A custom battle's own line (customLevel's `blurb`: the armies against each other, on the ground), in both languages; empty for a battle card.</summary>
        public Hacs.Menu.Localized Blurb
        {
            get
            {
                LevelPlain blurb = _level.Data["blurb"];
                if (!IsCustom || blurb.Kind != LevelPlain.Kinds.Object) return default;
                return new Hacs.Menu.Localized(blurb["en"].Kind == LevelPlain.Kinds.String ? blurb["en"].Text() : null, blurb["zh"].Kind == LevelPlain.Kinds.String ? blurb["zh"].Text() : null);
            }
        }

        // ---- The man played (a custom battle's; apart from the general: the web's view.lead and `leader` are two things) ----------------------------------------

        private MusterMan _played;   // the man the player chose to play, by the man himself; null: the general, else the side's first

        /// <summary>The index of the man played on the player's side (the one chosen, else its general, else the first); -1 for another side or one with no men.</summary>
        public int Played(string corner)
        {
            int side = Side(corner);
            if (corner != PlayerCorner || _men[side].Count == 0) return -1;
            int chosen = _played == null ? -1 : _men[side].IndexOf(_played);
            if (chosen >= 0) return chosen;
            int general = IsCustom ? General(corner) : -1;
            return general >= 0 ? general : 0;
        }

        /// <summary>Plays as the side's <paramref name="index"/>th man: the side becomes the player's and he the man played; his generalship is not touched. False for an index with no man.</summary>
        public bool SetPlayed(string corner, int index)
        {
            int side = Side(corner);
            if (index < 0 || index >= _men[side].Count) return false;
            _played = _men[side][index];
            PlayAs = side;
            return true;
        }

        // ---- Handing back -----------------------------------------------------------------------------------------------------------------------

        /// <summary>The setup as text: a battle card's muster (`{ cast, places, lead? }`) or a custom battle's file, as the host reads them. The saved setups' hook.</summary>
        public string Save() => IsCustom ? CustomFile().Json() : MusterJson();

        private string MusterJson() => SetupMen.MusterJson(_units[0], _men[0], _units[1], _men[1], null);

        // The man played is his side's chosen general where it has one (the first man else); a red lead with none chosen is the file's default, as ever.
        private LevelPlain CustomFile()
        {
            int red = General("red"), blue = General("blue"), played = Played(PlayerCorner);
            bool chosen = _played != null && PlayAs >= 0 && _men[PlayAs].IndexOf(_played) >= 0;
            string lead = PlayAs == 1 ? "blue" : chosen || red >= 0 ? "red" : null;
            return SetupMen.CustomFile(_content, _file, _men[0], _men[1], lead, played < 0 ? 0 : played, red, blue, _edits[0], _edits[1], _generated[0], _generated[1]);
        }

        // ---- Weather, allies, a random army, unit edits (a custom battle's) ---------------------------------------------------------------------

        /// <summary>The weathers the ground offers (none for a battle card or a ground without weathers of its own); the first is the content's default.</summary>
        public CustomWeathers Weathers => IsCustom ? CustomWeathers.Of(_content, _file["map"].Text()) : CustomWeathers.Of(_content, "");

        /// <summary>The weather the battle is fought in (a key of <see cref="Weathers"/>), or null for none.</summary>
        public string Weather => IsCustom && _file["weather"].Kind == LevelPlain.Kinds.String ? _file["weather"].Text() : null;

        /// <summary>Fights the battle in <paramref name="key"/> (one of <see cref="Weathers"/>); false for any other.</summary>
        public bool SetWeather(string key)
        {
            if (!IsCustom || !Weathers.Has(key)) return false;
            _file = _file.With(("weather", LevelPlain.Of(key)));
            _level = _content.Custom.CustomLevelOf(_file).Level;
            return true;
        }

        /// <summary>The factions fighting beside the side's own (a custom battle's allies), in the order given.</summary>
        public IReadOnlyList<string> Allies(string corner)
        {
            var list = new List<string>();
            Side(corner);
            if (IsCustom && _file["allies"][corner].Kind == LevelPlain.Kinds.Array)
                foreach (LevelPlain ally in _file["allies"][corner].Items) if (ally.Kind == LevelPlain.Kinds.String) list.Add(ally.Text()); // js-for-of
            return list;
        }

        /// <summary>The tier of the armies the game rolls (0 levies to 1 elite), and the share of the player's cost the rolled enemy is given (BudgetRange).</summary>
        public double Tier => IsCustom && _file["tier"].Kind == LevelPlain.Kinds.Number ? _file["tier"].Number() : 0;

        public double BudgetScale => IsCustom && _file["budgetScale"].Kind == LevelPlain.Kinds.Number ? _file["budgetScale"].Number() : 1;

        /// <summary>The least and most of the budget scale the content allows.</summary>
        public (double Min, double Max) BudgetRange => (_content.Custom.C["budget"][0].Number(), _content.Custom.C["budget"][1].Number());

        public void SetTier(double tier)
        {
            if (IsCustom) _file = _file.With(("tier", LevelPlain.Of(Math.Max(0, Math.Min(1, tier)))));
        }

        public void SetBudgetScale(double scale)
        {
            (double min, double max) = BudgetRange;
            if (IsCustom) _file = _file.With(("budgetScale", LevelPlain.Of(Math.Max(min, Math.Min(max, scale)))));
        }

        /// <summary>
        /// Rolls the side afresh as a random army of its factions at <see cref="Tier"/> (custombattle.js rollSide): the player's side as many men as it has, its
        /// general the man played; the enemy rolled to cost what the player's side costs times <see cref="BudgetScale"/> (also when the player's is rolled and the
        /// enemy was the game's own, not set up by hand). False for a battle card.
        /// </summary>
        public bool Roll(string corner)
        {
            Side(corner);
            if (!IsCustom) return false;
            Adopt(_content.Custom.RollSide(CustomFile(), corner));
            return true;
        }

        // The sheet from a file the content made (a roll): its units, men, edits and generals, the man played, all as the file has them; a roll is where Reset goes back to.
        private void Adopt(LevelPlain file)
        {
            CustomLevel level = _content.Custom.CustomLevelOf(file);
            _file = file;
            _level = level.Level;
            for (int c = 0; c < 2; c++)
            {
                string corner = Corners[c];
                _units[c] = level.Units[corner];
                _men[c] = SetupMen.FileArmy(file, corner);
                _generated[c] = file["sides"][corner]["generated"].Truthy;
                _edits[c] = EditsIn(file, corner);
                _general[c] = null;
                LevelPlain men = file["sides"][corner]["men"];
                for (int i = 0; i < men.Count && i < _men[c].Count; i++) if (men[i]["leads"].Truthy) { _general[c] = _men[c][i]; break; }
            }
            LevelPlain lead = file["lead"];
            if (lead.Truthy && lead["corner"].Kind == LevelPlain.Kinds.String) PlayAs = lead["corner"].Text() == "blue" ? 1 : 0;
            _costed = false;
            Started();
        }

        /// <summary>
        /// What the unit editor shows of <paramref name="unit"/> on the side as it stands now (its men as edited so far); null for a battle card, a unit the side lacks
        /// or one with no man on the field (there is no man to read it from).
        /// </summary>
        public UnitEditView EditView(string corner, string unit)
        {
            int side = Side(corner);
            if (!IsCustom || !HasUnit(side, unit)) return null;
            LevelPlain file = CustomFile();
            var made = _content.Custom.CustomLevelOf(file).Cast()[corner];
            var view = new UnitEditView { Unit = unit };
            var men = made.GetRange(0, 0); // (the unit's men, made as the battle makes them)
            for (int i = 0; i < _men[side].Count && i < made.Count; i++) if (_men[side][i].Unit == unit) men.Add(made[i]); // js-for-of
            if (men.Count == 0) return null;
            var sample = men[0];
            double[] range = _content.Editor.FedRange();
            view.OnField = men.Count;
            view.FedMin = range[0];
            view.FedMax = range[1];
            view.Fed = _content.Editor.FedOf(sample);
            view.Women = UnitEditor.WomenOf(men);
            ArmourSet worn = _content.Editor.KitArmourOf(sample);
            view.ArmourKind = worn.Kind;
            view.ArmourKey = worn.Key;
            var choices = new List<UnitArmour>();
            foreach (ArmourSet set in _content.Editor.ArmourChoices(_content.Custom.KitKindsOf(CustomBattles.SideFactions(file, corner)), sample)) // js-for-of
                choices.Add(new UnitArmour(set.Kind, set.Key, set.Name, set.Kit));
            view.Armours = choices;
            view.Edited = _edits[side].Has(unit);
            return view;
        }

        /// <summary>
        /// Edits every man of <paramref name="unit"/> on the side (unitedit.js): <paramref name="fed"/> where he stands on the fed slider, <paramref name="armour"/> the kit he
        /// wears, <paramref name="women"/> the share of them who are women (0 to 1); what is left null stays as the unit's edit had it. False for a battle card or a unit
        /// the side lacks. The side's cost changes with it.
        /// </summary>
        public bool SetEdit(string corner, string unit, double? fed = null, UnitArmour armour = null, double? women = null)
        {
            int side = Side(corner);
            if (!IsCustom || !HasUnit(side, unit)) return false;
            LevelPlain was = _edits[side][unit];
            var one = new List<(string, LevelPlain)>();
            double? fedNow = fed ?? was["fed"].NumberOrNull, womenNow = women ?? was["women"].NumberOrNull;
            if (fedNow != null) one.Add(("fed", LevelPlain.Of(fedNow.Value)));
            if (armour != null) one.Add(("armour", LevelPlain.Object(("kind", LevelPlain.Of(armour.Kind)), ("key", LevelPlain.Of(armour.Key)))));
            else if (was["armour"].Kind == LevelPlain.Kinds.Object) one.Add(("armour", was["armour"]));
            if (womenNow != null) one.Add(("women", LevelPlain.Of(womenNow.Value)));
            if (ManBuild.Is(was[ManBuild.Key])) one.Add((ManBuild.Key, was[ManBuild.Key]));
            _edits[side] = _edits[side].With((unit, LevelPlain.Object(one.ToArray())));
            _costed = false;
            return true;
        }

        /// <summary>Puts the unit back as it was made.</summary>
        public void ClearEdit(string corner, string unit)
        {
            int side = Side(corner);
            var kept = new List<(string, LevelPlain)>();
            foreach (string key in _edits[side].Keys) if (key != unit) kept.Add((key, _edits[side][key])); // js-for-of
            _edits[side] = LevelPlain.Object(kept.ToArray());
            _costed = false;
        }

        // ---- A man built over (the setup's fighter editor) --------------------------------------------------------------------------------------

        /// <summary>The man the editor opens on: the first of those named, or of the unit (one it would field, where it has none), as the battle makes him now. Null for a battle card or no such man.</summary>
        public FighterPick BuildOf(string corner, string unit, IReadOnlyList<int> men = null)
        {
            int side = Side(corner);
            if (!IsCustom || !HasUnit(side, unit)) return null;
            List<MusterMan> had = _men[side];
            int at = men != null && men.Count > 0 ? men[0] : had.FindIndex(man => man.Unit == unit);
            if (men != null && (at < 0 || at >= had.Count)) return null;
            var file = CustomFile();
            if (at < 0)
            {
                // (none stands yet: the first the unit would field)
                var one = new List<MusterMan> { new MusterMan { Unit = unit } };
                file = SetupMen.CustomFile(_content, _file, side == 0 ? one : new List<MusterMan>(), side == 1 ? one : new List<MusterMan>(), redEdits: _edits[0], blueEdits: _edits[1]);
                at = 0;
            }
            var made = _content.Custom.CustomLevelOf(file).Made(corner);
            if (at >= made.Count) return null;
            SetupValue inputs = SavedFighters.ValueOf(made[at]);
            inputs.Members.Remove("leads");
            // (the face shaped for him, which the battle keeps beside him: one man's only)
            if (men != null && men.Count == 1 && ManBuild.FaceOf(had[at].Build) is LevelPlain face)
            {
                SetupValue look = inputs.Get("look");
                if (look == null || !look.IsPlain) { look = SetupValue.NewObject(); inputs.Set("look", look); }
                look.Set("faceCustom", SetupValue.Parse(face.Json()));
            }
            SetupUnit his = Unit(side, unit);
            return FighterPick.Kept(new SavedFighter { Inputs = inputs, Title = his.Label, Faction = his.Faction, Mounted = his.Mounted });
        }

        /// <summary>
        /// Puts what was changed between <paramref name="was"/> (<see cref="BuildOf"/>'s man as the editor took him up) and <paramref name="now"/> on the men named, or on every
        /// man of the unit, those put later too (<paramref name="men"/> null); <paramref name="said"/>: <see cref="FighterCreator.Said"/>. What was not changed stays each man's own; the preset is not touched. False where nothing was.
        /// </summary>
        public bool Rebuild(string corner, string unit, IReadOnlyList<int> men, FighterPick was, FighterPick now, IReadOnlyCollection<string> said = null)
        {
            int side = Side(corner);
            if (!IsCustom || !HasUnit(side, unit)) return false;
            LevelPlain change = ManBuild.Between(SavedFighters.Plain(was.Saved.Inputs), SavedFighters.Plain(now.Saved.Inputs), said);
            if (men != null && men.Count == 1)
            {
                string faceWas = SavedFighters.FaceOf(was.Saved.Inputs)?.Stringify(), faceNow = SavedFighters.FaceOf(now.Saved.Inputs)?.Stringify();
                if (faceWas != faceNow) change = ManBuild.WithFace(change, faceNow == null ? null : LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(faceNow, "a shaped face")));
            }
            if (change == null) return false;
            if (men != null)
            {
                foreach (int at in men) if (at >= 0 && at < _men[side].Count) _men[side][at].Build = ManBuild.Then(_men[side][at].Build, change); // js-for-of
            }
            else
            {
                LevelPlain edit = _edits[side][unit], had = UnitBuild(side, unit);
                _edits[side] = _edits[side].With((unit, (edit.Kind == LevelPlain.Kinds.Object ? edit : LevelPlain.Object()).With((ManBuild.Key, ManBuild.Then(had, change)))));
                foreach (MusterMan man in _men[side]) if (man.Unit == unit && man.Build != null) man.Build = ManBuild.Then(man.Build, change); // js-for-of
            }
            _costed = false;
            return true;
        }

        private LevelPlain UnitBuild(int side, string unit) => ManBuild.Is(_edits[side][unit][ManBuild.Key]) ? _edits[side][unit][ManBuild.Key] : null;

        /// <summary>Whether any of the men (or the unit) is not as his preset has him.</summary>
        public bool IsRebuilt(string corner, string unit, IReadOnlyList<int> men = null)
        {
            int side = Side(corner);
            if (men == null && _edits[side].Has(unit)) return true;
            for (int i = 0; i < _men[side].Count; i++)
                if (men == null ? _men[side][i].Unit == unit && _men[side][i].Build != null : Holds(men, i) && (_men[side][i].Build != null || UnitBuild(side, _men[side][i].Unit) != null)) return true;
            return false;
        }

        /// <summary>Puts the men named, or the whole unit, back as made. What the unit of a man named was given stays with the unit's other men.</summary>
        public void AsMade(string corner, string unit, IReadOnlyList<int> men = null)
        {
            int side = Side(corner);
            if (men == null)
            {
                ClearEdit(corner, unit);
                foreach (MusterMan man in _men[side]) if (man.Unit == unit) man.Build = null; // js-for-of
                return;
            }
            foreach (int at in men) // js-for-of
            {
                if (at < 0 || at >= _men[side].Count) continue;
                string his = _men[side][at].Unit;
                LevelPlain given = UnitBuild(side, his);
                if (given == null) continue;
                foreach (MusterMan man in _men[side]) if (man.Unit == his) man.Build = ManBuild.Then(given, man.Build); // js-for-of
                var rest = new List<(string, LevelPlain)>();
                foreach (string key in _edits[side][his].Keys) if (key != ManBuild.Key) rest.Add((key, _edits[side][his][key])); // js-for-of
                if (rest.Count == 0) ClearEdit(corner, his);
                else _edits[side] = _edits[side].With((his, LevelPlain.Object(rest.ToArray())));
            }
            foreach (int at in men) if (at >= 0 && at < _men[side].Count) _men[side][at].Build = null; // js-for-of
            _costed = false;
        }

        private static bool Holds(IReadOnlyList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == value) return true;
            return false;
        }

        // ---- Saved sides (the saved setups slice) -----------------------------------------------------------------------------------------------

        /// <summary>
        /// The side as a saved setup holds it: each man with his own inputs (JSON), his place as his side sees it (AtBack: metres behind the zone's front
        /// edge, the edge nearest the enemy; AtAcross: z), the faction (a custom battle's; else the battle's key) and allies (a custom battle's).
        /// </summary>
        public SetupSide SideSetup(string corner)
        {
            int side = Side(corner);
            var saved = new SetupSide { Faction = Faction(corner) };
            if (IsCustom && _file["allies"][corner].Kind == LevelPlain.Kinds.Array)
                foreach (LevelPlain ally in _file["allies"][corner].Items) if (ally.Kind == LevelPlain.Kinds.String) saved.Allies.Add(ally.Text()); // js-for-of
            List<SetupValue> inputs = SavedFighters.ValuesOf(_units[side], _men[side]);
            double front = Front(corner);
            double sign = Muster.Sign(corner);
            for (int i = 0; i < _men[side].Count; i++)
            {
                MusterMan man = _men[side][i];
                saved.Men.Add(new SetupMan
                {
                    Unit = man.Unit, Inputs = inputs[i], AtBack = (man.X - front) * sign, AtAcross = man.Z, Leads = i == 0 && PlayAs == side,
                    Build = man.Build == null ? null : SetupValue.Parse(man.Build.Json()),
                });
            }
            if (_edits[side].Keys.Count > 0) saved.Edits = SetupValue.Parse(_edits[side].Json());
            return saved;
        }

        /// <summary>
        /// Puts a saved side's men in place of the side's (the side's zone and caps held: a man out of the zone is brought in, men past the caps are left
        /// out; in a custom battle a man of a unit this side lacks is left out too, as the file knows men by unit). How many were put.
        /// </summary>
        public int LoadSide(string corner, SetupSide saved)
        {
            if (saved == null) throw new ArgumentNullException(nameof(saved));
            int side = Side(corner);
            var men = new List<MusterMan>();
            List<MusterMan> before = _men[side];
            bool made = _generated[side];
            _men[side] = men;
            _generated[side] = false;
            _costed = false;
            double front = Front(corner);
            double sign = Muster.Sign(corner);
            for (int i = 0; i < saved.Men.Count; i++)
            {
                SetupMan given = saved.Men[i];
                if (Room(corner) < 1) break;
                if (IsCustom && !HasUnit(side, given.Unit)) continue;
                MusterMan man = SavedFighters.Man(given, front + sign * given.AtBack, given.AtAcross, _serial);
                if (man == null) continue; // a man this game cannot read (an old code) is left out
                _serial++;
                LevelPlain build = Plain(given.Build), ofUnit = Plain(saved.Edits?.Get(given.Unit)?.Get(ManBuild.Key));
                // (a custom battle lays the builds on as it makes the men; a battle card's men are what they are)
                if (IsCustom) man.Build = build;
                else man.Inputs = ManBuild.Over(ManBuild.Over(man.Inputs, ofUnit), build);
                men.Add(man);
            }
            Bring(side);
            // (a side none of whose men can stand here leaves those who stood here: a code of another people's emptied the side)
            if (men.Count == 0 && saved.Men.Count > 0) { _men[side] = before; _generated[side] = made; }
            else if (IsCustom) _edits[side] = saved.Edits != null && saved.Edits.IsPlain ? LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(saved.Edits.Stringify(), "a saved side's edits")) : LevelPlain.Object();
            return men.Count;
        }

        private static LevelPlain Plain(SetupValue build)
        {
            LevelPlain plain = build == null || !build.IsPlain ? null : LevelPlain.From(Hacs.Sim.Foundation.Data.ParseJson(build.Stringify(), "a saved man's build"));
            return ManBuild.Is(plain) ? plain : null;
        }

        /// <summary>The setup a code holds (SavedSetupStore.SetupFromCode), or null for text that is not a code.</summary>
        public SetupSide ReadCode(string code) => SavedSetupStore.SetupFromCode(_content, code);

        private bool HasUnit(int side, string key)
        {
            foreach (SetupUnit unit in _units[side]) if (unit.Id == key) return true; // js-for-of
            return false;
        }

        private double Front(string corner)
        {
            SetupZone zone = _content.Muster.ZoneOf(_level, corner);
            return Muster.Sign(corner) < 0 ? zone.X[1] : zone.X[0];
        }

        private string Faction(string corner)
        {
            if (IsCustom && _file["factions"][corner].Kind == LevelPlain.Kinds.String) return _file["factions"][corner].Text();
            return _battle ?? "";
        }

        /// <summary>The request Fight sends: the battle with its muster, or the custom battle's file.</summary>
        public GameRequest Request(int seed = 1)
        {
            if (!CanFight) throw new InvalidOperationException("a battle needs men on both sides");
            if (IsCustom)
            {
                GameRequest custom = GameRequest.Custom(Save(), seed, PlayAs);
                if (EnemyStands) custom.Still = PlayAs == 1 ? "red" : "blue";
                return custom;
            }
            return GameRequest.Battle(_battle, seed, PlayAs, Save());
        }
    }
}
