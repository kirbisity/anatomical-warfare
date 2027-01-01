// src/randomarmy.js (slice B6d), line for line: a side rolled from its faction's period armies (scenarios.js ARMIES) or its named fighters
// (roster.js), its men's units and grades, the standard layout (armyPlaces), an army mustered by promotion (pyramidCounts, pyramidArmy), and a
// general's guards (retainerOf, ownKind, guardRetainer over armycost.js noBetterKit). RANDOM_ARMY, RANK_GRADES and GRADES are RandomArmyTables'
// (gen-setups.mjs); FACTION_ERAS, NAMED_GENERALS, FACTION_ARMIES and GENERALS are worked out here from factions.js POLITIES as the module works
// them out when it loads (RandomArmyTests holds them equal to the module's). `sampledRanks` (:153) is this object's own cache, as the module's.
// An army that fights by doctrine (ARMIES.optimal, Kirbisity's) stamps `doctrine` on each man (:133), BodyInputs' since B-CEN (gen-body.mjs).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>A unit named by a roster key (`Card`) or a rank (`{ army, rank, style }`, `Style` null where not given).</summary>
    public sealed class ArmyUnit
    {
        public readonly string Card;
        public readonly string Army, Rank, Style;

        public ArmyUnit(string card) { Card = card; }

        public ArmyUnit(string army, string rank, string style)
        {
            Army = army;
            Rank = rank;
            Style = style;
        }

        /// <summary>`typeof unit === 'string'`.</summary>
        public bool IsCard => Card != null;

        /// <summary>A period's `general`, `alt` or `retainer` (factions.js POLITIES): a card key or a rank; null for none.</summary>
        public static ArmyUnit Of(DataNode n)
        {
            if (n == null || n.IsNull) return null;
            return n.IsString ? new ArmyUnit(n.Text()) : new ArmyUnit(n["army"].Text(), n["rank"].Text(), n.Has("style") ? n["style"].Text() : null);
        }
    }

    /// <summary>GENERALS' entry (:50): `{ general, alt?, retainer }`.</summary>
    public sealed class ArmyGenerals
    {
        public ArmyUnit General, Alt, Retainer;
    }

    /// <summary>randomArmy's result (:468): `{ cast, places, lead, units, grades, era, core }`.</summary>
    public sealed class RolledArmy
    {
        public List<BodyInputs> Cast;
        public List<double[]> Places;
        public int? Lead;
        public List<string> Units;
        public List<string> Grades;
        public string Era;
        public string Core;
    }

    /// <summary>randomArmy's options (:421), each as the source's default where not set.</summary>
    public sealed class RandomArmyOptions
    {
        public double? Men;
        public double Tier = 0.5;
        /// <summary>Null: `seededRandom(1)`.</summary>
        public Rng Rng;
        public double? Budget;
        /// <summary>`{ halfX, halfZ }`, null for none.</summary>
        public double[] MapArena;
        public ScenarioLevel Level;
        public string Corner = "red";
        /// <summary>Undefined (null): armyPlaces' default, MUSTER.neutral.</summary>
        public double? Front;
        public string Era;
        public string Core;
        /// <summary>`makeUnit(unit id, index)`: the side's `index`th man of that unit made the caller's way; null (or returning null) makes him here.</summary>
        public Func<string, int, BodyInputs> MakeUnit;
    }

    /// <summary>A pool entry (:281 poolOf): a rank of a period army, or a named fighter.</summary>
    internal sealed class PoolEntry
    {
        public string Army, Rank, Grade;
        public double Weight;
        public bool Plate;
        public string[] Styles;
        public DataNode Weights;
        public Func<string, string> UnitOf;
        public Func<string, Rng, BodyInputs> Make;
    }

    public sealed class RandomArmy
    {
        private readonly string[] Grades = { "levy", "line", "elite" };

        private readonly Tables _t;
        private readonly FactionBook _factions;
        private readonly RosterCards _roster;
        private readonly Scenarios _scenarios;
        private readonly ArmyCost _cost;
        private readonly ArmyThemes _themes;
        private readonly Muster _muster;
        private readonly DataNode _r;
        private readonly DataNode _rankGrades;
        private readonly MemoTables _memo = new MemoTables();
        private readonly OrderedMap<string, List<DataNode>> _eras = new OrderedMap<string, List<DataNode>>();
        private readonly List<string> _named = new List<string>();
        private readonly OrderedMap<string, List<string>> _armies = new OrderedMap<string, List<string>>();
        private readonly OrderedMap<string, ArmyGenerals> _generals = new OrderedMap<string, ArmyGenerals>();
        private readonly OrderedMap<string, (double Cost, bool Plate)> _sampled = new OrderedMap<string, (double, bool)>();

        public RandomArmy(Tables t, FactionBook factions, RosterCards roster, Scenarios scenarios, ArmyCost cost, ArmyThemes themes, Muster muster, RandomArmyTables tables)
        {
            _t = t;
            _factions = factions;
            _roster = roster;
            _scenarios = scenarios;
            _cost = cost;
            _themes = themes;
            _muster = muster;
            _r = tables.Tables["RANDOM_ARMY"];
            _rankGrades = tables.Tables["RANK_GRADES"];
            IReadOnlyList<string> keys = factions.PolityKeys;
            // :31 FACTION_ERAS: each faction's periods that have armies (`period.armies?.length`), the factions with none left out.
            for (int p = 0; p < keys.Count; p++)
            {
                DataNode periods = factions.Polities[keys[p]]["periods"];
                var eras = new List<DataNode>();
                for (int i = 0; i < periods.Count; i++) if (periods[i].Has("armies") && periods[i]["armies"].Count > 0) eras.Add(periods[i]);
                if (eras.Count > 0) _eras[keys[p]] = eras;
            }
            // :34 NAMED_GENERALS.
            for (int p = 0; p < keys.Count; p++) if (factions.Polities[keys[p]].Has("named") && Muster.JsTruthy(factions.Polities[keys[p]]["named"])) _named.Add(keys[p]);
            // :37 FACTION_ARMIES.
            foreach (KeyValuePair<string, List<DataNode>> era in _eras) _armies[era.Key] = factions.PolityArmies(era.Key); // js-for-of (Object.keys, not changed in the loop)
            // :50 GENERALS: each faction's first period that names a general.
            for (int p = 0; p < keys.Count; p++)
            {
                DataNode periods = factions.Polities[keys[p]]["periods"];
                for (int i = 0; i < periods.Count; i++)
                {
                    DataNode era = periods[i];
                    if (!era.Has("general") || !Muster.JsTruthy(era["general"])) continue;
                    _generals[keys[p]] = new ArmyGenerals
                    {
                        General = ArmyUnit.Of(era["general"]),
                        Alt = era.Has("alt") && Muster.JsTruthy(era["alt"]) ? ArmyUnit.Of(era["alt"]) : null,
                        Retainer = era.Has("retainer") && !era["retainer"].IsNull ? ArmyUnit.Of(era["retainer"]) : ArmyUnit.Of(era["general"]),
                    };
                    break;
                }
            }
        }

        /// <summary>RANDOM_ARMY (:55).</summary>
        public DataNode R => _r;

        private double N(string key) => _r[key].Number();

        /// <summary>FACTION_ERAS (:31): each faction's periods with armies, by faction.</summary>
        public OrderedMap<string, List<DataNode>> FactionEras => _eras;

        /// <summary>NAMED_GENERALS (:34).</summary>
        public IReadOnlyList<string> NamedGenerals => _named;

        /// <summary>FACTION_ARMIES (:37).</summary>
        public OrderedMap<string, List<string>> FactionArmies => _armies;

        /// <summary>GENERALS (:50).</summary>
        public OrderedMap<string, ArmyGenerals> Generals => _generals;

        private List<DataNode> ErasOf(string faction) => faction != null && _eras.TryGetValue(faction, out List<DataNode> eras) ? eras : null;

        /// <summary>:40 entryRanks(entry): the ranks an army entry ('army' or 'army.rank') takes, `{ army, rank }` each.</summary>
        public List<(string Army, string Rank)> EntryRanks(string entry)
        {
            string army = entry.Split('.')[0];
            var list = new List<(string, string)>();
            if (!_scenarios.Armies.Has(army)) return list;
            foreach (KeyValuePair<string, DataNode> rank in _scenarios.Armies[army]["ranks"].Members) // js-for-of (Object.keys of a table's object)
                if (FactionBook.ArmyTakes(entry, army, rank.Key)) list.Add((army, rank.Key));
            return list;
        }

        /// <summary>:127 rankUnitId(army, rank, style): "army.rank.style".</summary>
        public static string RankUnitId(string army, string rank, string style) => army + "." + rank + "." + (style ?? "undefined");

        private DataNode RankSpec(string army, string rank) => _scenarios.Armies[army]["ranks"][rank];

        private string FirstStyle(string army, string rank) => RankSpec(army, rank)["styles"][0].Text();

        /// <summary>:130 rankMan(army, rank, style, random): a man of a rank in a style, tagged with his unit (`rankUnit`), made with this random.</summary>
        public BodyInputs RankMan(string army, string rank, string style, Rng random)
        {
            // (An army that fights by doctrine, doctrine.js, stamps it on each man: his side takes no orders and has no general.)
            DataNode spec = _scenarios.Armies[army];
            bool doctrine = spec.Has("doctrine") && Muster.JsTruthy(spec["doctrine"]);
            BodyInputs man = _scenarios.RankMake(army, rank, random, style);
            // `{ ...make, rankUnit, ...(doctrine ? { doctrine } : {}) }`: the doctrine last, after rankUnit (ARMIES' doctrines are strings: 'pods').
            if (doctrine) return _scenarios.Cast.With(man, ("rankUnit", RankUnitId(army, rank, style)), ("doctrine", spec["doctrine"].Text()));
            return _scenarios.Cast.With(man, ("rankUnit", RankUnitId(army, rank, style)));
        }

        /// <summary>:137 warriorMan(key): a card's man, tagged with its key (`rosterKey`); null for no card.</summary>
        public BodyInputs WarriorMan(string key)
        {
            RosterCard card = _roster.CardByKey(key);
            return card != null ? BodyInputs.JsWith(BodyInputsClone.Of(card.Inputs), ("rosterKey", key)) : null;
        }

        /// <summary>:143 unitKeyOf(unit).</summary>
        private string UnitKeyOf(ArmyUnit unit) => unit.IsCard ? UnitIdOf(WarriorMan(unit.Card)) : RankUnitId(unit.Army, unit.Rank, unit.Style ?? FirstStyle(unit.Army, unit.Rank));

        /// <summary>:148 unitMan(unit, random).</summary>
        private BodyInputs UnitMan(ArmyUnit unit, Rng random) => unit.IsCard ? WarriorMan(unit.Card) : RankMan(unit.Army, unit.Rank, unit.Style ?? FirstStyle(unit.Army, unit.Rank), random);

        /// <summary>Whether a man wears full plate: a harness of good steel from head to foot, hardened (about 1480 and after) or not yet (the white harness of about 1415). Not good steel at the trunk and head alone.</summary>
        public static bool FullPlate(Tables t, MemoTables memo, BodyInputs man)
        {
            var spec = Outfits.OutfitOf(t, memo, man).Spec;
            return spec.Metal == "hardenedSteel" || spec.Metal == "steel" && spec.MetalTo == null;
        }

        /// <summary>:154 rankSample(army, rank): a rank's sample man (seeded, its first style): his cost, whether he wears full plate. Once each.</summary>
        private (double Cost, bool Plate) RankSample(string army, string rank)
        {
            string id = army + "." + rank;
            if (!_sampled.TryGetValue(id, out (double, bool) known))
            {
                DataNode spec = RankSpec(army, rank);
                BodyInputs man = _scenarios.RankMake(army, rank, Rng.Seeded(N("retainerSeed")), spec["styles"][0].Text());
                known = (_cost.ManCostOf(_memo, man).Total, FullPlate(_t, _memo, man));
                _sampled[id] = known;
            }
            return known;
        }

        /// <summary>:165 rankGrade(army, rank, cheapest).</summary>
        private string RankGrade(string army, string rank, double cheapest)
        {
            string key = army + "." + rank;
            if (_rankGrades.Has(key) && _rankGrades[key].Text().Length > 0) return _rankGrades[key].Text();
            double ratio = RankSample(army, rank).Cost / cheapest;
            return ratio >= 4.5 ? "elite" : ratio >= 1.6 ? "line" : "levy";
        }

        /// <summary>:173 eraGeneral(era, random): its `alt` one time in RANDOM_ARMY.altShare.</summary>
        private ArmyUnit EraGeneral(DataNode era, Rng random)
        {
            bool alt = era.Has("alt") && Muster.JsTruthy(era["alt"]);
            return alt && random.Next() < N("altShare") ? ArmyUnit.Of(era["alt"]) : ArmyUnit.Of(era.Has("general") ? era["general"] : null);
        }

        /// <summary>:178 byRating(faction): the faction's cards by rating, the strongest first (those with no rating last; a stable sort).</summary>
        private List<RosterCard> ByRating(string faction)
        {
            List<RosterCard> cards = _roster.CardsOf(faction);
            Js.StableSort(cards, (a, b) => (_roster.RatingOf(b.Inputs) ?? 0) - (_roster.RatingOf(a.Inputs) ?? 0));
            return cards;
        }

        /// <summary>:183 generalsOf(faction): GENERALS', or for one with none its strongest named fighter and the next; null if it has none.</summary>
        public ArmyGenerals GeneralsOf(string faction)
        {
            faction = _factions.PolityKey(faction) ?? faction;
            if (faction != null && _generals.TryGetValue(faction, out ArmyGenerals own)) return own;
            List<RosterCard> rated = ByRating(faction);
            if (rated.Count == 0) return null;
            RosterCard best = rated[0];
            RosterCard next = rated.Count > 1 ? rated[1] : null;
            return new ArmyGenerals { General = new ArmyUnit(best.Key), Retainer = new ArmyUnit((next ?? best).Key) };
        }

        /// <summary>:191 eraOfGeneral(faction, inputs): the period a general's man was rolled for, else null.</summary>
        private DataNode EraOfGeneral(string faction, BodyInputs inputs)
        {
            bool Known(ArmyUnit unit) => unit.IsCard ? inputs?.RosterKey == unit.Card : inputs?.RankUnit == RankUnitId(unit.Army, unit.Rank, unit.Style ?? "");
            List<DataNode> eras = ErasOf(faction);
            if (eras == null) return null;
            for (int i = 0; i < eras.Count; i++)
            {
                DataNode era = eras[i];
                // (`known(era.general)`: a period with armies and no general would throw here, as the source's TypeError.)
                if (Known(ArmyUnit.Of(era.Has("general") ? era["general"] : null))) return era;
                if (era.Has("alt") && Muster.JsTruthy(era["alt"]) && Known(ArmyUnit.Of(era["alt"]))) return era;
            }
            return null;
        }

        /// <summary>`const { leads: _leads, ...own } = inputs`: his keys but `leads` (a rest object: his unit mean carried).</summary>
        private BodyInputs WithoutLeads(BodyInputs inputs)
        {
            BodyInputs own = _scenarios.Cast.With(inputs);
            own.JsDelete("leads");
            return own;
        }

        /// <summary>
        /// :202 retainerOf(faction, general, index): the inputs a general's guard is made from: his faction's retainer unit, of the period of the
        /// general's own man if he was rolled for one; on horse if the general rides and the retainer can. The `index`th guard is made with a
        /// seed of his own. A faction with no retainer: the general's own kind. Null for neither.
        /// </summary>
        public BodyInputs RetainerOf(string faction, BodyInputs general = null, int index = 0)
        {
            faction = _factions.PolityKey(faction) ?? faction;
            DataNode era = EraOfGeneral(faction, general);
            ArmyUnit unit = era != null && era.Has("retainer") && !era["retainer"].IsNull ? ArmyUnit.Of(era["retainer"]) : GeneralsOf(faction)?.Retainer;
            BodyInputs man = unit != null ? UnitMan(unit, Rng.Seeded(N("retainerSeed") + index)) : null;
            BodyInputs inputs = man ?? (general != null ? BodyInputsClone.Of(general) : null);
            if (inputs == null) return null;
            BodyInputs own = WithoutLeads(inputs);
            if (general != null && HorsesFns.IsMounted(_t, _memo, general) && HorsesFns.CanRide(_t, _memo, own)) CastMakers.Assign(own, "mounted", true);
            return own;
        }

        /// <summary>:218 ownKind(general, index): a fresh man of the general's own unit, on horse as he is where he rides; null if of no unit known.</summary>
        private BodyInputs OwnKind(BodyInputs general, int index)
        {
            string[] parts = (general.RankUnit ?? "").Split('.');
            string army = parts[0];
            string rank = parts.Length > 1 ? parts[1] : null;
            string style = parts.Length > 2 ? parts[2] : null;
            BodyInputs man = _scenarios.RankOf(army, rank) != null
                ? RankMan(army, rank, string.IsNullOrEmpty(style) ? FirstStyle(army, rank) : style, Rng.Seeded(N("retainerSeed") + index))
                : !string.IsNullOrEmpty(general.RosterKey) ? WarriorMan(general.RosterKey) : null;
            if (man == null) return null;
            BodyInputs own = WithoutLeads(man);
            if (HorsesFns.IsMounted(_t, _memo, general) && HorsesFns.CanRide(_t, _memo, own)) CastMakers.Assign(own, "mounted", true);
            return own;
        }

        /// <summary>armycost.js:262 noBetterKit(inputs, than): no better equipped (kitLevel) than `than`, within KIT_LEVEL_SLACK.</summary>
        public bool NoBetterKit(BodyInputs inputs, BodyInputs than) => _cost.KitLevel(_memo, inputs) <= _cost.KitLevel(_memo, than) * (1 + _cost.Prices.KitLevelSlack);

        /// <summary>
        /// :232 guardRetainer(general, index): the `index`th guard of a general: his faction's retainer, in his side's colours where he wears
        /// one; never better equipped than his general: else a fresh man of his own unit, else a man as he is.
        /// </summary>
        public BodyInputs GuardRetainer(BodyInputs general, int index = 0)
        {
            string theme = general.Outfit?.Theme;
            BodyInputs Colour(BodyInputs inputs) => inputs != null && !string.IsNullOrEmpty(theme) ? _themes.ThemedMan(inputs, LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(theme) })) : inputs;
            BodyInputs himself = BodyInputsClone.Of(general);
            himself.JsDelete("leads");
            var candidates = new Func<BodyInputs>[] { () => RetainerOf(_factions.PolityOfMan(_memo, general), general, index), () => OwnKind(general, index) };
            for (int i = 0; i < candidates.Length; i++)
            {
                BodyInputs inputs = Colour(candidates[i]());
                if (inputs != null && NoBetterKit(inputs, general)) return inputs;
            }
            return himself;
        }

        /// <summary>:245 armyPick(items, weightOf, random): one of `items` by weight.</summary>
        private static T ArmyPick<T>(IReadOnlyList<T> items, Func<T, double> weightOf, Rng random)
        {
            double total = 0;
            for (int i = 0; i < items.Count; i++) total = total + weightOf(items[i]);
            double roll = random.Next() * total;
            for (int i = 0; i < items.Count; i++)
            {
                roll -= weightOf(items[i]);
                if (roll <= 0) return items[i];
            }
            return items[items.Count - 1];
        }

        /// <summary>:259 gradeShares(tier, present): `{ levy, line, elite }` at tier t, a share whose grade the pool lacks passed on.</summary>
        public OrderedMap<string, double> GradeShares(double tier, OrderedSet<string> present)
        {
            double t = Js.Max(0, Js.Min(1, tier));
            double elite = Js.Min(N("eliteMost"), N("elite") * t * t);
            double line = _r["line"][0].Number() + _r["line"][1].Number() * t;
            var shares = new OrderedMap<string, double> { ["levy"] = Js.Max(0, 1 - elite - line), ["line"] = line, ["elite"] = elite };
            string[] order = { "elite", "line", "levy" };
            for (int g = 0; g < order.Length; g++)
            {
                string grade = order[g];
                if (present.Contains(grade) || !(shares[grade] != 0 && !double.IsNaN(shares[grade]))) continue;
                int at = Array.IndexOf(Grades, grade);
                string lower = null;
                for (int i = at - 1; i >= 0 && lower == null; i--) if (present.Contains(Grades[i])) lower = Grades[i];
                string higher = null;
                for (int i = at + 1; i < Grades.Length && higher == null; i++) if (present.Contains(Grades[i]) && Grades[i] != "elite") higher = Grades[i];
                string to = lower ?? higher;
                if (to == null) continue;
                shares[to] = shares[to] + shares[grade];
                shares[grade] = 0;
            }
            return shares;
        }

        /// <summary>:281 poolOf(faction, era, core): each rank of its period's armies (or each named fighter), its grade, weight and maker.</summary>
        private List<PoolEntry> PoolOf(string faction, DataNode era, string core)
        {
            var pool = new List<PoolEntry>();
            if (era == null)
            {
                // (Not the legends: Maximus is one man, not a rank of them.)
                List<RosterCard> rated = ByRating(faction);
                var warriors = new List<RosterCard>();
                for (int i = 0; i < rated.Count; i++) if (rated[i].Legend == null || !Muster.JsTruthy(rated[i].Legend)) warriors.Add(rated[i]);
                string GradeAt(int index)
                {
                    if (warriors.Count < 3) return warriors.Count == 2 && index == 0 ? "elite" : "line";
                    double place = (double)index / (warriors.Count - 1);
                    return place < 0.25 ? "elite" : place > 0.6 ? "levy" : "line";
                }
                for (int index = 0; index < warriors.Count; index++)
                {
                    RosterCard warrior = warriors[index];
                    string unit = UnitKeyOf(new ArmyUnit(warrior.Key));
                    pool.Add(new PoolEntry
                    {
                        Grade = GradeAt(index), Weight = 1, Plate = false, Styles = new[] { warrior.Inputs.Style }, Weights = null,
                        UnitOf = style => unit, Make = (style, random) => WarriorMan(warrior.Key),
                    });
                }
                return pool;
            }
            var ranks = new List<(string Army, string Rank)>();
            DataNode armies = era["armies"];
            for (int i = 0; i < armies.Count; i++) ranks.AddRange(EntryRanks(armies[i].Text()));
            double cheapest = double.PositiveInfinity;
            for (int i = 0; i < ranks.Count; i++) cheapest = Js.Min(cheapest, RankSample(ranks[i].Army, ranks[i].Rank).Cost);
            // (Where the period fought mostly on foot, its horse a fraction of it: RANDOM_ARMY.horse; the horse peoples all ride.)
            bool foot = false;
            for (int i = 0; i < ranks.Count && !foot; i++) foot = !Mounted(RankSpec(ranks[i].Army, ranks[i].Rank));
            for (int i = 0; i < ranks.Count; i++)
            {
                string army = ranks[i].Army, rank = ranks[i].Rank;
                DataNode spec = RankSpec(army, rank);
                double weight = (army == core ? 1 : N("allies")) * (Mounted(spec) && foot ? N("horse") : 1);
                pool.Add(new PoolEntry
                {
                    Army = army, Rank = rank, Grade = RankGrade(army, rank, cheapest), Weight = weight,
                    // (Full plate is common only with the army whose it was, as its core: England's men-at-arms of 1415, not as allies.)
                    Plate = RankSample(army, rank).Plate && !(army == core && StringIn(_r["plateArmies"], army)),
                    Styles = CastMakers.Strings(spec["styles"]), Weights = spec.Has("weights") && !spec["weights"].IsNull ? spec["weights"] : null,
                    UnitOf = style => RankUnitId(army, rank, style),
                    Make = (style, random) => RankMan(army, rank, style, random),
                });
            }
            return pool;
        }

        private static bool Mounted(DataNode spec) => spec.Has("mounted") && Muster.JsTruthy(spec["mounted"]);

        private static bool StringIn(DataNode list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].IsString && list[i].Text() == value) return true;
            return false;
        }

        /// <summary>:315 styleFor(entry, random): by its `weights` (a style not named once), else its first twice as often as each other.</summary>
        private static string StyleFor(PoolEntry entry, Rng random)
        {
            if (entry.Styles.Length == 1) return entry.Styles[0];
            double WeightOf(string style) => entry.Weights != null ? (entry.Weights.Has(style) && !entry.Weights[style].IsNull ? entry.Weights[style].Number() : 1) : style == entry.Styles[0] ? 2 : 1;
            return ArmyPick(entry.Styles, WeightOf, random);
        }

        /// <summary>:322 unitIdOf(inputs): his rank's unit, else his roster key's (".horse" if he rides); null for neither.</summary>
        public string UnitIdOf(BodyInputs inputs)
        {
            if (!string.IsNullOrEmpty(inputs.RankUnit)) return inputs.RankUnit;
            if (string.IsNullOrEmpty(inputs.RosterKey)) return null;
            return HorsesFns.IsMounted(_t, _memo, inputs) && Outfits.OutfitOf(_t, _memo, inputs).Spec.Bolted != true ? inputs.RosterKey + ".horse" : inputs.RosterKey;
        }

        // ---- The standard layout ----

        /// <summary>:330 roleOf(inputs): 'horse', 'shot', 'spear', 'light' or 'foot'.</summary>
        public string RoleOf(BodyInputs inputs)
        {
            if (HorsesFns.IsMounted(_t, _memo, inputs)) return "horse";
            StyleSpec style = inputs.Style != null && _t.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec found) ? found : null;
            if (style?.Ranged != null) return "shot";
            WeaponSpec weapon = JsObj.At(_t.Weapons.Weapons, style?.Weapon);
            if (weapon != null && weapon.Length.HasValue && weapon.Length.Value >= N("longArm")) return "spear";
            // (No armour that turns a cut: light foot, for the wings.)
            OutfitProtection protection = Outfits.OutfitOf(_t, _memo, inputs).Spec.Protection;
            double cut = protection != null && !protection.IsUndefined("cut") ? protection.Cut : 0;
            return cut < 0.5 ? "light" : "foot";
        }

        /// <summary>A level of no more than its floor (`{ arena: { halfX, halfZ } }`), as armyPlaces reads one.</summary>
        public static ScenarioLevel FloorOf(double halfX, double halfZ) =>
            new ScenarioLevel { Key = null, Data = LevelPlain.Object(("arena", LevelPlain.Object(("halfX", LevelPlain.Of(halfX)), ("halfZ", LevelPlain.Of(halfZ))))) };

        /// <summary>
        /// :346 armyPlaces(level, corner, cast, { general, front }): where each man of a side stands ([x, z], in his side's zone): the shooters
        /// a screen before the line, the long arms in its front ranks and the other foot behind them, the light foot on its wings, the horse
        /// outside them, the general (his index, or null) centre-back. `front` null: MUSTER.neutral.
        /// </summary>
        public List<double[]> ArmyPlaces(ScenarioLevel level, string corner, IReadOnlyList<BodyInputs> cast, int? general = null, double? front = null)
        {
            double frontAt = front ?? _muster.Neutral;
            CfgSpacing spacingOf = _t.Config.Spacing;
            double spacing = N("spacing") * spacingOf.Foot;
            double rowSpacing = N("rowSpacing") * spacingOf.Foot;
            double wingGap = N("wingGap") * spacingOf.Foot;
            double horseGap = N("horseGap") * spacingOf.Horse;
            double horseSpacing = N("horseSpacing") * spacingOf.Horse;
            double horseRows = N("horseRows") * spacingOf.Horse;
            double sign = corner == "red" ? -1 : 1;
            SetupZone zone = _muster.ZoneOf(level, corner);
            double half = (zone.Z[1] - zone.Z[0]) / 2;
            double perRow = Js.Max(1, Js.Min(N("perRow"), Math.Floor((2 * half) / spacing) + 1));
            var places = new double[cast.Count][];
            var groups = new OrderedMap<string, List<int>> { ["shot"] = new List<int>(), ["spear"] = new List<int>(), ["foot"] = new List<int>(), ["light"] = new List<int>(), ["horse"] = new List<int>() };
            for (int index = 0; index < cast.Count; index++) if (index != general) groups[RoleOf(cast[index])].Add(index);
            // [back, across] first (back: m behind the line's front), then turned onto the floor.
            double Rows(List<int> members, double back, double centre, double wide, double step, double rowStep)
            {
                for (int at = 0; at < members.Count; at += 1)
                {
                    double row = Math.Floor(at / wide);
                    double inRow = Js.Min(wide, members.Count - row * wide);
                    places[members[at]] = new[] { back + row * rowStep, centre + ((at % wide) - (inRow - 1) / 2) * step };
                }
                return Math.Ceiling(members.Count / wide) * rowStep;
            }
            List<int> shot = groups["shot"], light = groups["light"], horse = groups["horse"];
            double screen = shot.Count > 0 ? Rows(shot, 0, 0, perRow, spacing, rowSpacing) - rowSpacing + N("screen") : 0;
            var body = new List<int>(groups["spear"]);
            body.AddRange(groups["foot"]);
            // (A side with no body of foot: the light foot stand in its place.)
            List<int> bodyMen = body.Count > 0 ? body : light;
            Rows(bodyMen, screen, 0, perRow, spacing, rowSpacing);
            double bodyHalf = ((Js.Min(perRow, bodyMen.Count) - 1) * spacing) / 2;
            double wingOut = bodyHalf;
            if (body.Count > 0 && light.Count > 0)
            {
                List<int> left = Alternate(light, 0), right = Alternate(light, 1);
                double wide = Js.Max(1, Js.Min(4, Math.Ceiling(light.Count / 4.0)));
                double outAt = bodyHalf + wingGap + ((wide - 1) * spacing) / 2;
                Rows(left, screen, -outAt, wide, spacing, rowSpacing);
                Rows(right, screen, outAt, wide, spacing, rowSpacing);
                wingOut = outAt + ((wide - 1) * spacing) / 2;
            }
            if (horse.Count > 0 && bodyMen.Count == 0)
            {
                // An army all of horse (the Xiongnu, the Huns, Parthia): its riders a body of their own across the frontage, in open order.
                double wide = Js.Max(1, Js.Min(N("perRow"), Math.Floor((2 * half) / horseSpacing) + 1));
                Rows(horse, screen, 0, wide, horseSpacing, horseRows);
            }
            else if (horse.Count > 0)
            {
                List<int> left = Alternate(horse, 0), right = Alternate(horse, 1);
                double wide = Js.Max(1, Js.Min(3, Math.Ceiling(horse.Count / 4.0)));
                double outAt = wingOut + horseGap + ((wide - 1) * horseSpacing) / 2;
                Rows(left, screen, -outAt, wide, horseSpacing, horseRows);
                Rows(right, screen, outAt, wide, horseSpacing, horseRows);
            }
            double deepest = 0;
            for (int i = 0; i < places.Length; i++) if (places[i] != null) deepest = Js.Max(deepest, places[i][0]);
            if (general.HasValue && general.Value < cast.Count) places[general.Value] = new[] { deepest + N("behind") + (HorsesFns.IsMounted(_t, _memo, cast[general.Value]) ? 1 : 0), 0 };
            // Too deep for the zone: the whole drawn nearer the middle, as far as it must and may (as muster.js drawUp does).
            double middle = level.Data["middle"].NumberOrNull ?? 0;
            double rear = 0;
            for (int i = 0; i < places.Length; i++) if (places[i] != null) rear = Js.Max(rear, places[i][0]);
            double over = Js.Max(0, frontAt + rear - (sign < 0 ? middle - zone.X[0] : zone.X[1] - middle));
            double forward = Js.Min(over, Js.Max(0, frontAt - _muster.Neutral));
            var placed = new List<double[]>(places.Length);
            // (`places.map(...)` keeps a hole a hole.)
            for (int i = 0; i < places.Length; i++) placed.Add(places[i] == null ? null : _muster.IntoZone(level, corner, new[] { middle + sign * (frontAt - forward + places[i][0]), places[i][1] }));
            var rides = new List<bool>(cast.Count);
            for (int i = 0; i < cast.Count; i++) rides.Add(HorsesFns.IsMounted(_t, _memo, cast[i]));
            return _muster.SetApart(level, corner, placed, rides);
        }

        /// <summary>`list.filter((_, at) => at % 2 === parity)`.</summary>
        private static List<int> Alternate(List<int> list, int parity)
        {
            var kept = new List<int>();
            for (int at = 0; at < list.Count; at++) if (at % 2 == parity) kept.Add(list[at]);
            return kept;
        }

        /// <summary>
        /// :421 randomArmy(faction, options): a random army of `faction`: its cast, places, lead (the general's index), units, grades, era and
        /// core. `men` in all (the general among them), or with `budget` (silver oz) as many as it buys; `tier` 0 to 1; see RandomArmyOptions.
        /// </summary>
        public RolledArmy Roll(string faction, RandomArmyOptions options = null)
        {
            options ??= new RandomArmyOptions();
            Rng random = options.Rng ?? Rng.Seeded(1);
            Func<string, int, BodyInputs> makeUnit = options.MakeUnit;
            // (An old faction key stands for the faction it is now: factions.js FACTION_ALIASES.)
            faction = _factions.PolityKey(faction) ?? faction;
            List<DataNode> eras = ErasOf(faction);
            // (A period and its core army may be asked for, `era` and `core`; else rolled.)
            DataNode era = null;
            if (eras != null)
            {
                for (int i = 0; i < eras.Count && era == null; i++) if (eras[i]["key"].Text() == options.Era) era = eras[i];
                era ??= ArmyPick(eras, each => each.Has("weight") && !each["weight"].IsNull ? each["weight"].Number() : 1, random);
            }
            string core = null;
            if (era != null)
            {
                DataNode armies = era["armies"];
                core = options.Core != null && StringIn(armies, options.Core) ? options.Core : armies[(int)Math.Floor(random.Next() * armies.Count)].Text().Split('.')[0];
            }
            // An army mustered by promotion (scenarios.js ARMIES `pyramid`: Kirbisity's) is its pyramid at the size asked, not a roll.
            if (core != null && _scenarios.Armies.Has(core) && _scenarios.Armies[core].Has("pyramid") && Muster.JsTruthy(_scenarios.Armies[core]["pyramid"]))
                return PyramidArmy(core, options, random, era);
            List<PoolEntry> pool = PoolOf(faction, era, core);
            ArmyUnit leader = era != null ? EraGeneral(era, random) : GeneralsOf(faction)?.General;
            BodyInputs general = leader != null ? (makeUnit != null ? makeUnit(UnitKeyOf(leader), 0) : null) ?? UnitMan(leader, random) : null;
            var cast = new List<BodyInputs>();
            var grades = new List<string>();
            if (general != null)
            {
                cast.Add(_scenarios.Cast.With(general, ("leads", true)));
                grades.Add("general");
            }
            double most = Js.Max(cast.Count, options.Men ?? (options.Budget == null ? N("men") : N("most")));
            double spent = options.Budget == null ? 0 : _cost.ArmyCostOf(_memo, cast);
            var present = new OrderedSet<string>();
            for (int i = 0; i < pool.Count; i++) present.Add(pool[i].Grade);
            OrderedMap<string, double> shares = GradeShares(options.Tier, present);
            var counts = new OrderedMap<string, double> { ["levy"] = 0, ["line"] = 0, ["elite"] = 0 };
            double plates = 0;
            bool Has(string grade)
            {
                for (int i = 0; i < pool.Count; i++) if (pool[i].Grade == grade) return true;
                return false;
            }
            while (pool.Count > 0 && cast.Count < most)
            {
                // The grade furthest behind its share of the men so far (elite only once the share has room for one more whole man).
                double rolled = cast.Count - (general != null ? 1 : 0) + 1;
                bool Fits(string grade) => Has(grade) && shares[grade] > 0 && (grade != "elite" || counts["elite"] + 1 <= shares["elite"] * rolled);
                // (None fits, an army of the elite alone past its share: the lowest grade it has but the elite.)
                string lowest = null;
                for (int g = 0; g < Grades.Length && lowest == null; g++) if (Grades[g] != "elite" && Has(Grades[g])) lowest = Grades[g];
                lowest ??= "levy";
                var fitting = new List<string>();
                for (int g = 0; g < Grades.Length; g++) if (Fits(Grades[g])) fitting.Add(Grades[g]);
                Js.StableSort(fitting, (a, b) => (shares[b] * rolled - counts[b]) - (shares[a] * rolled - counts[a]));
                string grade = fitting.Count > 0 ? fitting[0] : lowest;
                // Full plate past its share: another of the grade, else a man of the line.
                bool plateRoom = plates + 1 <= N("plateShare") * rolled;
                List<PoolEntry> choices = Filter(pool, e => e.Grade == grade && (!e.Plate || plateRoom));
                if (choices.Count == 0) choices = Filter(pool, e => e.Grade == "line" && !e.Plate);
                if (choices.Count == 0) choices = Filter(pool, e => !e.Plate);
                if (choices.Count == 0) break;
                PoolEntry entry = ArmyPick(choices, each => each.Weight, random);
                string style = StyleFor(entry, random);
                BodyInputs man = (makeUnit != null ? makeUnit(entry.UnitOf(style), cast.Count) : null) ?? entry.Make(style, random);
                if (options.Budget != null)
                {
                    double cost = _cost.ManCostOf(_memo, man).Total;
                    if (spent + cost > options.Budget.Value) break;
                    spent += cost;
                }
                cast.Add(man);
                grades.Add(entry.Grade);
                counts[entry.Grade] = counts[entry.Grade] + 1;
                if (entry.Plate) plates += 1;
            }
            int? lead = general != null ? 0 : (int?)null;
            return Rolled(cast, grades, lead, options, era?["key"].Text(), core);
        }

        private RolledArmy Rolled(List<BodyInputs> cast, List<string> grades, int? lead, RandomArmyOptions options, string era, string core)
        {
            ScenarioLevel ground = options.Level ?? (options.MapArena != null ? FloorOf(options.MapArena[0], options.MapArena[1]) : FloorOf(30, 15));
            var units = new List<string>(cast.Count);
            for (int i = 0; i < cast.Count; i++) units.Add(UnitIdOf(cast[i]));
            return new RolledArmy { Cast = cast, Places = ArmyPlaces(ground, options.Corner, cast, lead, options.Front), Lead = lead, Units = units, Grades = grades, Era = era, Core = core };
        }

        private static List<PoolEntry> Filter(List<PoolEntry> pool, Func<PoolEntry, bool> keep)
        {
            var kept = new List<PoolEntry>();
            for (int i = 0; i < pool.Count; i++) if (keep(pool[i])) kept.Add(pool[i]);
            return kept;
        }

        /// <summary>:472 musteredByPromotion(faction): each army of each of its periods has a `pyramid` (Kirbisity): its mix is fixed.</summary>
        public bool MusteredByPromotion(string faction)
        {
            DataNode spec = _factions.Polity(_factions.PolityKey(faction) ?? faction);
            if (spec == null || spec["periods"].Count == 0) return false;
            DataNode periods = spec["periods"];
            for (int p = 0; p < periods.Count; p++)
            {
                if (!periods[p].Has("armies") || periods[p]["armies"].Count == 0) return false;
                DataNode armies = periods[p]["armies"];
                for (int a = 0; a < armies.Count; a++)
                {
                    string army = armies[a].Text().Split('.')[0];
                    if (!_scenarios.Armies.Has(army) || !_scenarios.Armies[army].Has("pyramid") || !Muster.JsTruthy(_scenarios.Armies[army]["pyramid"])) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// :484 pyramidCounts(pyramid, { men, budget, most, costOf }): how many men of each rank an army mustered by promotion fields, its
        /// `shares` scaled to the silver or the men, the man short of a whole one to the ranks furthest behind, the base filling what is left.
        /// </summary>
        public static OrderedMap<string, double> PyramidCounts(DataNode pyramid, double? men, double? budget, double most, Func<string, double> costOf)
        {
            var ranks = new List<string>();
            foreach (KeyValuePair<string, DataNode> share in pyramid["shares"].Members) ranks.Add(share.Key); // js-for-of (Object.keys)
            double Share(string rank) => pyramid["shares"][rank].Number();
            double total = 0;
            for (int i = 0; i < ranks.Count; i++) total = total + Share(ranks[i]);
            double unitCost = 0;
            for (int i = 0; i < ranks.Count; i++) unitCost = unitCost + Share(ranks[i]) * costOf(ranks[i]);
            double scale = budget != null ? budget.Value / unitCost : (men ?? total) / total;
            var counts = new OrderedMap<string, double>();
            for (int i = 0; i < ranks.Count; i++) counts[ranks[i]] = Math.Floor(scale * Share(ranks[i]));
            double Size()
            {
                double sum = 0;
                for (int i = 0; i < ranks.Count; i++) sum = sum + counts[ranks[i]];
                return sum;
            }
            double Spent()
            {
                double sum = 0;
                for (int i = 0; i < ranks.Count; i++) sum = sum + counts[ranks[i]] * costOf(ranks[i]);
                return sum;
            }
            bool Room(string rank) => Size() + 1 <= Js.Min(most, budget == null ? men ?? total : double.PositiveInfinity) && (budget == null || Spent() + costOf(rank) <= budget.Value);
            string top = pyramid["top"].Text(), baseRank = pyramid["base"].Text();
            double topCount = counts.TryGetValue(top, out double had) ? had : double.NaN;
            if (!(topCount != 0 && !double.IsNaN(topCount)) && scale * total >= pyramid["alphaFrom"].Number())
            {
                counts[top] = 1;
                while (budget != null && Spent() > budget.Value && counts[baseRank] > 0) counts[baseRank] = counts[baseRank] - 1;
                if (budget != null && Spent() > budget.Value) counts[top] = 0;
            }
            // The rest: each time to the rank furthest behind its share of the men so far, while one more fits; then the base.
            for (;;)
            {
                double n = Size() + 1;
                var behind = new List<string>();
                for (int i = 0; i < ranks.Count; i++) if (Room(ranks[i])) behind.Add(ranks[i]);
                Js.StableSort(behind, (a, b) => (Share(b) / total * n - counts[b]) - (Share(a) / total * n - counts[a]));
                string rank = null;
                for (int i = 0; i < behind.Count && rank == null; i++) if (Share(behind[i]) / total * n - counts[behind[i]] > 0) rank = behind[i];
                rank ??= Room(baseRank) ? baseRank : null;
                if (rank == null) break;
                counts[rank] = counts[rank] + 1;
            }
            return counts;
        }

        /// <summary>:511 pyramidArmy(army, ...): an army mustered by promotion, its men top rank first, each rank split by the pyramid's `styles`; its first man leads.</summary>
        private RolledArmy PyramidArmy(string army, RandomArmyOptions options, Rng random, DataNode era)
        {
            DataNode spec = _scenarios.Armies[army];
            Func<string, int, BodyInputs> makeUnit = options.MakeUnit;
            // A rank's men by style: the pyramid's `styles` ({ rank: { style: share } }, the first style's men first), else the rank's first style.
            List<(string Style, double Share)> SplitOf(string rank)
            {
                var split = new List<(string, double)>();
                DataNode styles = spec["pyramid"].Has("styles") && spec["pyramid"]["styles"].Has(rank) ? spec["pyramid"]["styles"][rank] : null;
                if (styles == null) split.Add((FirstStyle(army, rank), 1));
                else foreach (KeyValuePair<string, DataNode> style in styles.Members) split.Add((style.Key, style.Value.Number())); // js-for-of (Object.entries)
                return split;
            }
            string StyleAt(string rank, double at, double count)
            {
                List<(string Style, double Share)> split = SplitOf(rank);
                double total = 0;
                for (int i = 0; i < split.Count; i++) total = total + split[i].Share;
                double upTo = 0;
                for (int i = 0; i < split.Count; i++)
                {
                    upTo += split[i].Share / total * count;
                    if (at < Js.Round(upTo)) return split[i].Style;
                }
                return split[split.Count - 1].Style;
            }
            var sample = new OrderedMap<string, double>();
            double StyleCost(string rank, string style)
            {
                string key = rank + "." + style;
                if (!sample.ContainsKey(key)) sample[key] = _cost.ManCostOf(_memo, (makeUnit != null ? makeUnit(RankUnitId(army, rank, style), 0) : null) ?? RankMan(army, rank, style, Rng.Seeded(N("retainerSeed")))).Total;
                return sample[key];
            }
            double CostOf(string rank)
            {
                List<(string Style, double Share)> split = SplitOf(rank);
                double sum = 0, shares = 0;
                for (int i = 0; i < split.Count; i++) sum = sum + split[i].Share * StyleCost(rank, split[i].Style);
                for (int i = 0; i < split.Count; i++) shares = shares + split[i].Share;
                return sum / shares;
            }
            double most = options.Men ?? (options.Budget == null ? N("men") : N("most"));
            OrderedMap<string, double> counts = PyramidCounts(spec["pyramid"], options.Budget == null ? most : (double?)null, options.Budget, most, CostOf);
            var order = new List<string>();
            foreach (KeyValuePair<string, DataNode> rank in spec["ranks"].Members) // js-for-of (Object.keys)
                if (counts.TryGetValue(rank.Key, out double count) && count != 0 && !double.IsNaN(count)) order.Add(rank.Key);
            var cast = new List<BodyInputs>();
            var grades = new List<string>();
            double cheapest = double.PositiveInfinity;
            for (int i = 0; i < order.Count; i++) cheapest = Js.Min(cheapest, RankSample(army, order[i]).Cost);
            for (int r = 0; r < order.Count; r++)
            {
                string rank = order[r];
                for (int i = 0; i < counts[rank]; i += 1)
                {
                    string style = StyleAt(rank, i, counts[rank]);
                    BodyInputs man = (makeUnit != null ? makeUnit(RankUnitId(army, rank, style), cast.Count) : null) ?? RankMan(army, rank, style, random);
                    cast.Add(cast.Count > 0 ? man : _scenarios.Cast.With(man, ("leads", true)));
                    grades.Add(RankGrade(army, rank, cheapest));
                }
            }
            int? lead = cast.Count > 0 ? 0 : (int?)null;
            return Rolled(cast, grades, lead, options, era?["key"].Text(), army);
        }
    }
}
