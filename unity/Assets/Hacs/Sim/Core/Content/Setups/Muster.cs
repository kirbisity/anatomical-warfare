// src/muster.js (slice B6c), line for line: a side's units (unitsOf, unitOf, countUnits), the caps (capsOf, roomFor), the zones (zoneOf, intoZone,
// inZone), a dragged box's places (boxFill), the formations a side may take (formationsOf), a side's discipline (armyDiscipline), the level as
// mustered (musterLevel) and leadOf (the man a side plays as). MUSTER is MusterTables' (gen-setups.mjs). A level is a ScenarioLevel (scenarios.js's
// or custombattle.js's: its plain keys, its cast, its own units where it brings them).
// drawUp is ported in full (B6d): its 'level' order and its riders reach physics.js spacedRoom and formation.js placeWings, Physics/Worlds.cs's
// own (SpacedRoom, PlaceWings: public since B3-S, with the source's arguments).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    /// <summary>
    /// A unit of a side (muster.js unitsOf; custombattle.js customUnitsOf): `{ id, army, rank, style, faction, label, mounted, shoots, make,
    /// matches }`, with a custom battle's `warrior`, `was` and `saved`. `make` is `MakeWith(random)` for unitsOf's and `MakeAt(index)` for the
    /// custom battle's; `Matches` null where the unit is told by its rank's kit (unitOf).
    /// </summary>
    public sealed class SetupUnit
    {
        public string Id, Army, Rank, Style, Faction, Label, Warrior, Was;
        public bool Mounted, Shoots, Saved;
        public Func<Rng, BodyInputs> MakeWith;
        public Func<int, BodyInputs> MakeAt;
        public Func<BodyInputs, bool> Matches;
    }

    /// <summary>A side's deployment zone: x from X[0] to X[1], z from Z[0] to Z[1] (m).</summary>
    public sealed class SetupZone
    {
        public double[] X;
        public double[] Z;
    }

    /// <summary>
    /// muster.js musterLevel's setup: each side's men (`cast`), the places of a side placed by hand (`places[corner]`, or none); a custom battle's
    /// (custombattle.js customSetup) also the man played (`lead`, `{ corner, index }` or null) and the battle itself (`battle`, its plain data).
    /// </summary>
    public sealed class MusterSetup
    {
        public CastSides Cast;
        public OrderedMap<string, List<double[]>> Places;
        public LevelPlain Lead;
        public LevelPlain Battle;
    }

    public sealed class Muster
    {
        private readonly Tables _t;
        private readonly FactionBook _factions;
        private readonly Scenarios _scenarios;
        private readonly ArmyThemes _themes;
        private readonly DataNode _m;
        private readonly MemoTables _memo = new MemoTables();

        public Muster(Tables t, FactionBook factions, Scenarios scenarios, ArmyThemes themes, MusterTables tables)
        {
            _t = t;
            _factions = factions;
            _scenarios = scenarios;
            _themes = themes;
            _m = tables.Tables["MUSTER"];
        }

        /// <summary>MUSTER (:24).</summary>
        public DataNode M => _m;

        public double Cap => _m["cap"].Number();
        public double Neutral => _m["neutral"].Number();

        /// <summary>:55 MUSTER_SIGN[corner] (`{ red: -1, blue: 1 }`; another corner's undefined, NaN in a sum).</summary>
        public static double Sign(string corner) => corner == "red" ? -1 : corner == "blue" ? 1 : double.NaN;

        /// <summary>:57 musterShoots(inputs): he shoots.</summary>
        private bool Shoots(BodyInputs inputs) => inputs.Style != null && _t.Moves.Styles.TryGetValue(inputs.Style, out StyleSpec spec) && spec.Ranged != null;

        /// <summary>:59 musterRides = isMounted.</summary>
        private bool Rides(BodyInputs inputs) => HorsesFns.IsMounted(_t, _memo, inputs);

        /// <summary>
        /// :67 unitsOf(level, corner): a side's units, each kind of man its armies have, one to a rank and style (`id` "army.rank.style"), its
        /// army's faction, whether he rides or shoots, `make(random)`; a level that brings its own (`level.units`) has those.
        /// </summary>
        public List<SetupUnit> UnitsOf(ScenarioLevel level, string corner)
        {
            if (level.Units != null) return level.Units.TryGetValue(corner, out List<SetupUnit> own) ? own : new List<SetupUnit>();
            var units = new List<SetupUnit>();
            LevelPlain armies = level.Data["armies"][corner]; // (`?? []`: an undefined side has no items)
            for (int a = 0; a < armies.Count; a++)
            {
                string armyKey = armies[a].Text();
                foreach (KeyValuePair<string, DataNode> member in _scenarios.Armies[armyKey]["ranks"].Members) // js-for-of (Object.entries)
                {
                    string rankKey = member.Key;
                    DataNode rank = member.Value;
                    // (A rank its battle leaves out, `leave`.)
                    LevelPlain leave = level.Data["leave"][corner];
                    if (Includes(leave, armyKey + "." + rankKey)) continue;
                    DataNode styles = rank["styles"];
                    for (int s = 0; s < styles.Count; s++)
                    {
                        string style = styles[s].Text();
                        string id = armyKey + "." + rankKey + "." + style;
                        string label = styles.Count > 1 ? rank["label"].Text() + " · " + StyleLabel(style) : rank["label"].Text();
                        units.Add(new SetupUnit
                        {
                            Id = id, Army = armyKey, Faction = _factions.PolityOfArmy(armyKey, rankKey), Rank = rankKey, Style = style, Label = label,
                            Mounted = rank.Has("mounted") && JsTruthy(rank["mounted"]), Shoots = StyleRanged(style),
                            MakeWith = random => _scenarios.RankMake(armyKey, rankKey, random, style),
                        });
                    }
                }
            }
            return units;
        }

        private static bool Includes(LevelPlain list, string value)
        {
            if (list.Kind != LevelPlain.Kinds.Array) return false;
            for (int i = 0; i < list.Count; i++) if (list[i].Kind == LevelPlain.Kinds.String && list[i].Text() == value) return true;
            return false;
        }

        internal static bool JsTruthy(DataNode n) => !n.IsNull && (n.IsBool ? n.Bool() : n.IsNumber ? n.Number() != 0 && !double.IsNaN(n.Number()) : !n.IsString || n.Text().Length > 0);

        /// <summary>`STYLES[style]?.label ?? style`.</summary>
        internal string StyleLabel(string style) => style != null && _t.Moves.Styles.TryGetValue(style, out StyleSpec spec) && spec.Label != null ? spec.Label : style;

        /// <summary>`Boolean(STYLES[style]?.ranged)`.</summary>
        internal bool StyleRanged(string style) => style != null && _t.Moves.Styles.TryGetValue(style, out StyleSpec spec) && spec.Ranged != null;

        /// <summary>:93 unitOf(units, inputs): the unit a man is one of (his armour's kind, his style, on a horse or not), or null.</summary>
        public SetupUnit UnitOf(List<SetupUnit> units, BodyInputs inputs)
        {
            for (int u = 0; u < units.Count; u++)
            {
                SetupUnit unit = units[u];
                if (unit.Matches != null)
                {
                    if (unit.Matches(inputs)) return unit;
                    continue;
                }
                DataNode rank = _scenarios.RankOf(unit.Army, unit.Rank);
                string style = rank.Has("same") && inputs.Style != null && rank["same"].Has(inputs.Style) ? rank["same"][inputs.Style].Text() : inputs.Style;
                double design = inputs.Outfit?.Design ?? 0;
                bool designed = !rank.Has("designs") || NumberIn(rank["designs"], design);
                if (style == unit.Style && StringIn(rank["kinds"], inputs.Outfit?.Kind) && designed && JsTruthy(rank, "mounted") == (inputs.Mounted == true)) return unit;
            }
            return null;
        }

        private static bool JsTruthy(DataNode rank, string key) => rank.Has(key) && JsTruthy(rank[key]);

        private static bool NumberIn(DataNode list, double value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].IsNumber && list[i].Number() == value) return true;
            return false;
        }

        private static bool StringIn(DataNode list, string value)
        {
            for (int i = 0; i < list.Count; i++) if (list[i].IsString && list[i].Text() == value) return true;
            return false;
        }

        /// <summary>:109 countUnits(units, men): how many of each unit a side has (a man of no unit under `other`), in first-met order.</summary>
        public OrderedMap<string, int> CountUnits(List<SetupUnit> units, IReadOnlyList<BodyInputs> men)
        {
            var counts = new OrderedMap<string, int>();
            for (int i = 0; i < men.Count; i++)
            {
                string id = UnitOf(units, men[i])?.Id ?? "other";
                counts[id] = (counts.TryGetValue(id, out int had) ? had : 0) + 1;
            }
            return counts;
        }

        /// <summary>:119 capsOf(level): the level's own caps (`level.caps`), else MUSTER.cap a side and no cap in all.</summary>
        public (double Side, double Total) CapsOf(ScenarioLevel level)
        {
            LevelPlain caps = level.Data["caps"];
            return (caps["side"].NumberOrNull ?? Cap, caps["total"].NumberOrNull ?? double.PositiveInfinity);
        }

        /// <summary>:124 roomFor(level, sizes, corner, count): how many of `count` more men fit on a side under the level's caps.</summary>
        public double RoomFor(ScenarioLevel level, double red, double blue, string corner, double count)
        {
            (double side, double total) = CapsOf(level);
            double left = Js.Min(side - (corner == "red" ? red : blue), total - red - blue);
            return Js.Max(0, Js.Min(count, left));
        }

        /// <summary>:161 zoneOf(level, corner): a side's deployment zone; the level's own (`level.zones`) where it has one.</summary>
        public SetupZone ZoneOf(ScenarioLevel level, string corner)
        {
            LevelPlain own = level.Data["zones"][corner];
            // (`return level.zones[corner]`: the level's own, as it is.)
            if (own.Truthy) return new SetupZone { X = new[] { own["x"][0].Number(), own["x"][1].Number() }, Z = new[] { own["z"][0].Number(), own["z"][1].Number() } };
            double sign = Sign(corner);
            double far = level.Data["arena"]["halfX"].Number() - _m["edge"].Number();
            double near = Js.Min(Neutral, far);
            double across = level.Data["arena"]["halfZ"].Number() - _m["edge"].Number();
            return new SetupZone { X = sign < 0 ? new[] { -far, -near } : new[] { near, far }, Z = new[] { -across, across } };
        }

        /// <summary>:171 intoZone(level, corner, [x, z]): a point brought inside a side's zone.</summary>
        public double[] IntoZone(ScenarioLevel level, string corner, double[] at)
        {
            SetupZone zone = ZoneOf(level, corner);
            return new[] { Js.Min(zone.X[1], Js.Max(zone.X[0], at[0])), Js.Min(zone.Z[1], Js.Max(zone.Z[0], at[1])) };
        }

        // ---- a side brought inside its ground whole, and no two men on one spot (Unity's own) ----------------------------------------------------

        /// <summary>The least room between two men's middles (m): on foot a body's width; where either rides, a horse's and his knees.</summary>
        public const double BodyWidth = 0.5, HorseWidth = 1.0;

        /// <summary>
        /// The places <paramref name="given"/> (a null: a man with none) for men of a side, as the battle takes them: the men moved together, no further than they must, till they are in the side's zone, so
        /// that they keep their shape; a block longer or wider than the zone is drawn together along that way, down to half its room, and past that each man is held at the edge. Then
        /// <see cref="SetApart"/>. Men who stand well where they were put stay there to the last digit.
        /// </summary>
        public List<double[]> IntoZoneWhole(ScenarioLevel level, string corner, IReadOnlyList<double[]> given, IReadOnlyList<bool> rides)
        {
            SetupZone zone = ZoneOf(level, corner);
            var places = new List<double[]>(given.Count);
            for (int i = 0; i < given.Count; i++) places.Add(given[i] == null ? null : (double[])given[i].Clone());
            for (int axis = 0; axis < 2; axis++)
            {
                double[] room = axis == 0 ? zone.X : zone.Z;
                double least = double.PositiveInfinity, most = double.NegativeInfinity;
                for (int i = 0; i < places.Count; i++)
                {
                    if (places[i] == null) continue;
                    least = Js.Min(least, places[i][axis]);
                    most = Js.Max(most, places[i][axis]);
                }
                if (least >= room[0] && most <= room[1]) continue;
                double wide = most - least, has = room[1] - room[0], share = wide > has && has >= wide / 2 ? has / wide : 1;
                double by = wide > has ? (room[0] + room[1]) / 2 - (least + most) / 2 : least < room[0] ? room[0] - least : room[1] - most;
                double middle = (least + most) / 2;
                for (int i = 0; i < places.Count; i++) if (places[i] != null) places[i][axis] = share < 1 ? (room[0] + room[1]) / 2 + (places[i][axis] - middle) * share : wide > has ? places[i][axis] : places[i][axis] + by;
            }
            for (int i = 0; i < places.Count; i++) if (places[i] != null) places[i] = IntoZone(level, corner, places[i]);
            return SetApart(level, corner, places, rides);
        }

        /// <summary>
        /// The same places, but a man within a body's width of one before him in the list is set on the nearest free ground of the side's zone. A zone too full for that gives each as much room as it has.
        /// </summary>
        public List<double[]> SetApart(ScenarioLevel level, string corner, IReadOnlyList<double[]> given, IReadOnlyList<bool> rides)
        {
            SetupZone zone = ZoneOf(level, corner);
            var places = new List<double[]>(given);
            var late = new List<int>();
            var cells = new OrderedMap<string, List<int>>();
            string Cell(double x, double z) => Js.NumberToString(Math.Floor(x / HorseWidth)) + "," + Js.NumberToString(Math.Floor(z / HorseWidth));
            void Stand(int man)
            {
                string cell = Cell(places[man][0], places[man][1]);
                if (!cells.TryGetValue(cell, out List<int> there)) cells[cell] = there = new List<int>();
                there.Add(man);
            }
            bool Free(int man, double x, double z, double share)
            {
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        if (!cells.TryGetValue(Cell(x + i * HorseWidth, z + j * HorseWidth), out List<int> there)) continue;
                        for (int k = 0; k < there.Count; k++)
                        {
                            double room = (rides[man] || rides[there[k]] ? HorseWidth : BodyWidth) * share;
                            if (JsMath.Hypot(places[there[k]][0] - x, places[there[k]][1] - z) < room - 1e-9) return false;
                        }
                    }
                return true;
            }
            for (int i = 0; i < places.Count; i++)
            {
                if (places[i] == null) continue;
                if (Free(i, places[i][0], places[i][1], 1)) Stand(i); else late.Add(i);
            }
            for (int n = 0; n < late.Count; n++)
            {
                int man = late[n];
                double[] at = places[man], best = Nearest(man, at, 1);
                if (best == null && Laid(given, rides, zone) is List<double[]> laid) return laid;
                for (double share = 0.5; best == null && share > 0.1; share /= 2) best = Nearest(man, at, share);
                if (best != null) places[man] = best;
                Stand(man);
            }
            return places;

            // The nearest free ground to `at`, looked for in rings of squares a body wide, in the zone.
            double[] Nearest(int man, double[] at, double share)
            {
                double step = (rides[man] ? HorseWidth : BodyWidth) * share;
                double far = Js.Max(Js.Max(at[0] - zone.X[0], zone.X[1] - at[0]), Js.Max(at[1] - zone.Z[0], zone.Z[1] - at[1]));
                for (int ring = 1; (ring - 1) * step <= far; ring++)
                {
                    double[] best = null;
                    double least = double.PositiveInfinity;
                    for (int i = -ring; i <= ring; i++)
                        for (int j = -ring; j <= ring; j += Math.Abs(i) == ring ? 1 : 2 * ring)
                        {
                            double x = at[0] + i * step, z = at[1] + j * step, away = JsMath.Hypot(i, j);
                            if (away >= least || x < zone.X[0] || x > zone.X[1] || z < zone.Z[0] || z > zone.Z[1] || !Free(man, x, z, share)) continue;
                            least = away;
                            best = new[] { x, z };
                        }
                    if (best != null) return best;
                }
                return null;
            }
        }

        /// <summary>How many men on foot can stand in a zone, a body's width from each other.</summary>
        public static double Standing(SetupZone zone, double width = BodyWidth) =>
            (Math.Floor((zone.X[1] - zone.X[0]) / width + 1e-9) + 1) * (Math.Floor((zone.Z[1] - zone.Z[0]) / width + 1e-9) + 1);

        // A full zone: the whole side in rows and files over all of it, each man at the free place nearest his own; null where it holds them no way.
        private static List<double[]> Laid(IReadOnlyList<double[]> given, IReadOnlyList<bool> rides, SetupZone zone)
        {
            double width = BodyWidth;
            int men = 0;
            for (int i = 0; i < given.Count; i++) if (given[i] != null) { men++; if (rides[i]) width = HorseWidth; }
            if (men > Standing(zone, width)) return null;
            double rows = Math.Floor((zone.X[1] - zone.X[0]) / width + 1e-9), files = Math.Floor((zone.Z[1] - zone.Z[0]) / width + 1e-9);
            var free = new List<double[]>();
            for (double row = 0; row <= rows; row += 1)
                for (double file = 0; file <= files; file += 1)
                    free.Add(new[] { rows > 0 ? zone.X[0] + (zone.X[1] - zone.X[0]) * row / rows : (zone.X[0] + zone.X[1]) / 2, files > 0 ? zone.Z[0] + (zone.Z[1] - zone.Z[0]) * file / files : (zone.Z[0] + zone.Z[1]) / 2 });
            var laid = new List<double[]>(given.Count);
            for (int i = 0; i < given.Count; i++)
            {
                if (given[i] == null) { laid.Add(null); continue; }
                int best = 0;
                for (int k = 1; k < free.Count; k++) if (JsMath.Hypot(free[k][0] - given[i][0], free[k][1] - given[i][1]) < JsMath.Hypot(free[best][0] - given[i][0], free[best][1] - given[i][1])) best = k;
                laid.Add(free[best]);
                free.RemoveAt(best);
            }
            return laid;
        }

        /// <summary>:177 inZone(level, corner, [x, z], slack = 0).</summary>
        public bool InZone(ScenarioLevel level, string corner, double[] at, double slack = 0)
        {
            SetupZone zone = ZoneOf(level, corner);
            return at[0] >= zone.X[0] - slack && at[0] <= zone.X[1] + slack && at[1] >= zone.Z[0] - slack && at[1] <= zone.Z[1] + slack;
        }

        /// <summary>
        /// :136 boxFill(level, corner, from, to, unit, sizes): the places a box dragged on a side's ground holds for men of `unit`, cut to the
        /// zone, at MUSTER.box's close order (a rider's wider), the front rank first; no more than the caps let in.
        /// </summary>
        public List<double[]> BoxFill(ScenarioLevel level, string corner, double[] from, double[] to, SetupUnit unit, double red = 0, double blue = 0)
        {
            SetupZone zone = ZoneOf(level, corner);
            double[] xs = { Js.Max(zone.X[0], Js.Min(from[0], to[0])), Js.Min(zone.X[1], Js.Max(from[0], to[0])) };
            double[] zs = { Js.Max(zone.Z[0], Js.Min(from[1], to[1])), Js.Min(zone.Z[1], Js.Max(from[1], to[1])) };
            var spots = new List<double[]>();
            if (xs[0] > xs[1] || zs[0] > zs[1]) return spots;
            DataNode box = _m["box"];
            CfgSpacing spacing = _t.Config.Spacing;
            bool mounted = unit != null && unit.Mounted;
            double step = mounted ? box["riderSpacing"].Number() * spacing.Horse : box["spacing"].Number() * spacing.Foot;
            double rowStep = mounted ? box["riderRowSpacing"].Number() * spacing.Horse : box["rowSpacing"].Number() * spacing.Foot;
            double files = Js.Max(1, Js.Round((zs[1] - zs[0]) / step));
            double ranks = Js.Max(1, Js.Round((xs[1] - xs[0]) / rowStep));
            double fits = RoomFor(level, red, blue, corner, files * ranks);
            double sign = Sign(corner);
            double[] middle = { (xs[0] + xs[1]) / 2, (zs[0] + zs[1]) / 2 };
            for (double rank = 0; rank < ranks && spots.Count < fits; rank += 1)
            {
                double x = middle[0] - sign * ((ranks - 1) / 2 - rank) * rowStep;
                for (double file = 0; file < files && spots.Count < fits; file += 1) spots.Add(IntoZone(level, corner, new[] { x, middle[1] + (file - (files - 1) / 2) * step }));
            }
            return spots;
        }

        /// <summary>:183 formationsOf(): the level's own first, then MUSTER.formations, `{ key, label, glyph }` each.</summary>
        public List<(string Key, string Label, string Glyph)> FormationsOf()
        {
            var list = new List<(string, string, string)> { ("level", "As the level has it", "star") };
            foreach (KeyValuePair<string, DataNode> member in _m["formations"].Members) list.Add((member.Key, member.Value["label"].Text(), member.Value["glyph"].Text())); // js-for-of
            return list;
        }

        /// <summary>
        /// :194 drawUp(level, corner, men, key = 'level'): where each man of a side stands drawn up in a formation, in his side's zone: the level's
        /// own order (`'level'`: spaced as createWorld spaces it, physics.js spacedRoom) or one of MUSTER.formations' shapes; the riders on the
        /// flanks of the foot (formation.js placeWings). spacedRoom and placeWings are Physics/Worlds.cs's own (SpacedRoom, PlaceWings; B3-S
        /// made them public). Each reads only the floor's halves of the level's `arena` (Floor).
        /// </summary>
        public List<double[]> DrawUp(ScenarioLevel level, string corner, IReadOnlyList<BodyInputs> men, string key = "level")
        {
            double sign = Sign(corner);
            LevelPlain order = level.Data["formation"][corner];
            double front = Js.Max(Neutral, order["front"].NumberOrNull ?? _t.Config.World.TeamStartApart);
            SetupZone zone = ZoneOf(level, corner);
            var places = new double[men.Count][];
            var foot = new List<int>();
            var riders = new List<int>();
            for (int i = 0; i < men.Count; i++) (Rides(men[i]) ? riders : foot).Add(i);
            double room = zone.Z[1] - zone.Z[0];
            double width = 0;
            // :207 rows(group, back, { spacing, rowSpacing, perRow, stagger }): the depth it took.
            double Rows(List<int> group, double back, double spacingOf, double rowSpacingOf, Func<double, double> perRow, bool stagger)
            {
                double row = 0;
                int placed = 0;
                while (placed < group.Count)
                {
                    double wide = Js.Max(1, Js.Min(perRow(row), group.Count - placed));
                    for (int file = 0; file < wide; file += 1) places[group[placed + file]] = new[] { back + row * rowSpacingOf, (file - (wide - 1) / 2 + (stagger && row % 2 != 0 ? 0.5 : 0)) * spacingOf };
                    width = Js.Max(width, (wide - 1) * spacingOf);
                    placed += (int)wide;
                    row += 1;
                }
                return row * rowSpacingOf;
            }
            if (key == "level")
            {
                // :219 spaced as createWorld spaces the level's order (physics.js spacedRoom: SPACING, as far as the floor holds it), its riders
                // on the wings (those of the wings' styles, where it names them) and the rest in the ranks.
                LevelPlain wings = order["wings"];
                var wingRiders = new List<int>();
                if (wings.Truthy) for (int r = 0; r < riders.Count; r++) if (!wings["styles"].Truthy || Includes(wings["styles"], men[riders[r]].Style)) wingRiders.Add(riders[r]);
                var ranked = new List<BodyInputs>();
                for (int i = 0; i < men.Count; i++) if (!wingRiders.Contains(i)) ranked.Add(men[i]);
                Worlds.RoomScale widened = Worlds.SpacedRoom(_t, ranked, SideOrderOf(level, corner), Floor(level), order["front"].NumberOrNull ?? _t.Config.World.TeamStartApart, Rides);
                double spacing = (order["spacing"].NumberOrNull ?? _t.Config.World.TeamSpacing) * widened.Across;
                double rowSpacing = (order["rowSpacing"].NumberOrNull ?? _t.Config.World.TeamRowSpacing) * widened.Deep;
                double perRow = order["perRow"].NumberOrNull ?? Js.Max(1, Math.Floor((2 * (level.Data["arena"]["halfZ"].Number() - 0.5)) / spacing) + 1);
                LevelPlain layout = order["layout"];
                if (layout.Truthy)
                {
                    // :231 each man of the layout in his place (the squads as they stood); any more in rows behind them.
                    int laid = (int)Js.Min(foot.Count, layout.Count);
                    for (int index = 0; index < laid; index++)
                    {
                        double back = (layout[index][0].NumberOrNull ?? double.NaN) * widened.Deep;
                        double across = (layout[index][1].NumberOrNull ?? double.NaN) * widened.Across;
                        places[foot[index]] = new[] { back, sign * across };
                        width = Js.Max(width, 2 * Math.Abs(across));
                    }
                    double deepestLaid = 0;
                    for (int i = 0; i < layout.Count; i++) deepestLaid = Js.Max(deepestLaid, layout[i][0].NumberOrNull ?? double.NaN);
                    Rows(foot.GetRange(laid, foot.Count - laid), deepestLaid * widened.Deep + rowSpacing, spacing, rowSpacing, _ => perRow, false);
                }
                else if (!order["shootersFront"].IsUndefined)
                {
                    var shooting = new List<int>();
                    var others = new List<int>();
                    for (int i = 0; i < foot.Count; i++) (Shoots(men[foot[i]]) ? shooting : others).Add(foot[i]);
                    double depth = shooting.Count > 0 ? Rows(shooting, 0, spacing, rowSpacing, _ => perRow, false) + (order["shootersFront"].NumberOrNull ?? 0) : 0;
                    Rows(others, depth, spacing, rowSpacing, _ => perRow, false);
                }
                else Rows(foot, 0, spacing, rowSpacing, _ => perRow, false);
            }
            else
            {
                // :247 the shape at a man's room (physics/config.js SPACING.foot).
                DataNode spec = _m["formations"][key];
                double specSpacing = spec["spacing"].Number() * _t.Config.Spacing.Foot;
                double specRowSpacing = spec["rowSpacing"].Number() * _t.Config.Spacing.Foot;
                double most = Js.Max(1, Math.Floor(room / specSpacing) + 1);
                var shooters = new List<int>();
                var rest = new List<int>();
                for (int i = 0; i < foot.Count; i++) (Shoots(men[foot[i]]) ? shooters : rest).Add(foot[i]);
                bool wedge = spec.Has("wedge") && JsTruthy(spec["wedge"]);
                bool square = spec.Has("square") && JsTruthy(spec["square"]);
                bool staggered = spec.Has("stagger") && JsTruthy(spec["stagger"]);
                Func<double, double> PerRowOf(List<int> group) => wedge ? row => Js.Min(most, 2 * row + 1)
                    : square ? (Func<double, double>)(row => Js.Min(most, Js.Max(2, Js.Round(JsMath.Sqrt(group.Count)))))
                    : row => Js.Min(most, Js.Max(1, Math.Ceiling(group.Count / spec["ranks"].Number())));
                if (spec["shooters"].Text() == "front" && shooters.Count > 0 && rest.Count > 0)
                {
                    double depth = Rows(shooters, 0, specSpacing, specRowSpacing, PerRowOf(shooters), staggered);
                    Rows(rest, depth - specRowSpacing + _m["shootersGap"].Number(), specSpacing, specRowSpacing, PerRowOf(rest), staggered);
                }
                else
                {
                    double depth = Rows(rest, 0, specSpacing, specRowSpacing, PerRowOf(rest), staggered);
                    Rows(shooters, rest.Count > 0 ? depth : 0, specSpacing, specRowSpacing, PerRowOf(shooters), staggered);
                }
            }
            // :269 too deep for the zone: the whole drawn up nearer the middle, as far as it must and may.
            double deepest = 0;
            for (int i = 0; i < places.Length; i++) if (places[i] != null) deepest = Js.Max(deepest, places[i][0]);
            double middle = level.Data["middle"].NumberOrNull ?? 0;
            double over = Js.Max(0, front + deepest - (sign < 0 ? middle - zone.X[0] : zone.X[1] - middle));
            double forward = Js.Min(over, front - Neutral);
            for (int i = 0; i < foot.Count; i++)
            {
                double[] at = places[foot[i]];
                places[foot[i]] = IntoZone(level, corner, new[] { middle + sign * (front - forward + at[0]), at[1] });
            }
            // :277 the riders on the flanks of the foot (as a level's wings stand), or all abreast if there is no foot.
            if (riders.Count > 0)
            {
                // `{ ...(order.wings ?? {}) }`; where there is no foot, the wings' back `wings.back ?? WINGS.back` before the front.
                WingsOrder wingsOrder = SideOrderOf(level, corner)?.Wings ?? new WingsOrder();
                double footFront = foot.Count > 0 ? front : front - (wingsOrder.Back ?? _t.Formation.Wings.Back);
                Worlds.PlaceWings(_t, riders.Count, sign, wingsOrder, footFront, width, Floor(level), (index, x, z) => places[riders[index]] = IntoZone(level, corner, new[] { middle + x, z }));
            }
            // (a zone narrower than the shape held several men at one spot of its edge)
            var mounted = new List<bool>(men.Count);
            for (int i = 0; i < men.Count; i++) mounted.Add(Rides(men[i]));
            return SetApart(level, corner, places, mounted);
        }

        /// <summary>The side's order as createWorld reads it (LevelWorld.FormationOf: `level.formation[corner]`), null where none.</summary>
        private static SideOrder SideOrderOf(ScenarioLevel level, string corner)
        {
            LevelFormation formation = LevelWorld.FormationOf(level.Data["formation"], level.Key);
            return formation != null && formation.Orders.TryGetValue(corner, out SideOrder order) ? order : null;
        }

        /// <summary>The level's floor as spacedRoom and placeWings read it: `arena.halfX` and `arena.halfZ` (nothing else of it).</summary>
        private static Arena Floor(ScenarioLevel level)
        {
            LevelPlain arena = level.Data["arena"];
            return new Arena { HalfX = arena["halfX"].NumberOrNull ?? double.NaN, HalfZ = arena["halfZ"].NumberOrNull ?? double.NaN };
        }

        /// <summary>
        /// :294 armyDiscipline(level, corner, men): the least discipline of the armies a side's men come from (a man of no army, or of an army
        /// without one, 0); null for a side of no men.
        /// </summary>
        public double? ArmyDiscipline(ScenarioLevel level, string corner, IReadOnlyList<BodyInputs> men)
        {
            if (men == null || men.Count == 0) return null;
            List<SetupUnit> units = UnitsOf(level, corner);
            double least = double.PositiveInfinity;
            for (int i = 0; i < men.Count; i++)
            {
                string army = UnitOf(units, men[i])?.Army;
                // `(army && ARMIES[army]?.discipline) || 0`
                double discipline = 0;
                if (!string.IsNullOrEmpty(army) && _scenarios.Armies.Has(army) && _scenarios.Armies[army].Has("discipline"))
                {
                    double d = _scenarios.Armies[army]["discipline"].Number();
                    discipline = d != 0 && !double.IsNaN(d) ? d : 0;
                }
                least = Js.Min(least, discipline);
            }
            return least;
        }

        /// <summary>
        /// :312 musterLevel(level, setup): the level as set up: its own, but for the cast (`setup.cast`) and, for a side placed by hand
        /// (`setup.places[corner]`), that side's formation (every man's place a `layout` from no front, `placed`), keeping its drill, discipline,
        /// train, facing, ambush and wings; each side in its colours (the level's themes, else its armies').
        /// </summary>
        public ScenarioLevel MusterLevel(ScenarioLevel level, MusterSetup setup)
        {
            LevelPlain given = level.Data["formation"];
            var formation = new List<(string, LevelPlain)>();
            for (int k = 0; k < given.Keys.Count; k++) formation.Add((given.Keys[k], given[given.Keys[k]]));
            string[] corners = { "red", "blue" };
            for (int c = 0; c < corners.Length; c++)
            {
                string corner = corners[c];
                double brought = ArmyDiscipline(level, corner, setup.Cast?[corner]) ?? 0;
                LevelPlain own = given[corner].IsNullish ? LevelPlain.Object() : given[corner];
                double ownDiscipline = own["discipline"].IsNullish ? 0 : own["discipline"].Number();
                if (brought > ownDiscipline) Set(formation, corner, LevelPlain.Spread(Get(formation, corner), LevelPlain.Object(("discipline", LevelPlain.Of(brought)))));
                List<double[]> places = null;
                if (setup.Places != null) setup.Places.TryGetValue(corner, out places);
                if (places == null) continue;
                double sign = Sign(corner);
                bool riders = false;
                List<BodyInputs> side = setup.Cast[corner];
                for (int i = 0; i < side.Count && !riders; i++) riders = Rides(side[i]);
                LevelPlain discipline = Get(formation, corner)["discipline"];
                var entries = new List<(string, LevelPlain)>();
                if (own["drill"].Truthy) entries.Add(("drill", own["drill"]));
                if (!discipline.IsUndefined) entries.Add(("discipline", discipline));
                if (own["train"].Truthy) entries.Add(("train", own["train"]));
                if (own["facing"].Truthy) entries.Add(("facing", own["facing"]));
                if (own["ambush"].Truthy) entries.Add(("ambush", own["ambush"]));
                if (own["wings"].Truthy || riders) entries.Add(("wings", own["wings"].IsNullish ? LevelPlain.Object() : own["wings"]));
                entries.Add(("front", LevelPlain.Of(0)));
                var layout = new List<LevelPlain>();
                for (int i = 0; i < places.Count; i++) layout.Add(LevelPlain.Array(new List<LevelPlain> { LevelPlain.Of(sign * places[i][0]), LevelPlain.Of(sign * places[i][1]) }));
                entries.Add(("layout", LevelPlain.Array(layout)));
                entries.Add(("loose", LevelPlain.Of(_m["loose"].Number())));
                entries.Add(("placed", LevelPlain.Of(true)));
                Set(formation, corner, LevelPlain.Object(entries.ToArray()));
            }
            // (`battleThemes(null, ...)`: BATTLE_THEMES[null] is BATTLE_THEMES["null"], none.)
            LevelPlain themes = level.Themes ?? _themes.BattleThemes("null", level.Data["armies"]);
            CastSides cast = setup.Cast;
            Func<Rng, CastSides> made = random =>
            {
                var sides = new CastSides();
                for (int c = 0; c < corners.Length; c++)
                {
                    var men = new List<BodyInputs>();
                    List<BodyInputs> side = cast[corners[c]];
                    for (int i = 0; i < side.Count; i++) men.Add(themes != null ? _themes.ThemedMan(BodyInputsClone.Of(side[i]), themes[corners[c]]) : BodyInputsClone.Of(side[i]));
                    sides[corners[c]] = men;
                }
                return sides;
            };
            ScenarioLevel mustered = level.With(level.Data.With(("formation", LevelPlain.Object(formation.ToArray())), ("mustered", LevelPlain.Of(true))), made);
            return mustered;
        }

        private static LevelPlain Get(List<(string Key, LevelPlain Value)> entries, string key)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i].Key == key) return entries[i].Value;
            return LevelPlain.Undefined;
        }

        private static void Set(List<(string Key, LevelPlain Value)> entries, string key, LevelPlain value)
        {
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Key == key)
                {
                    entries[i] = (key, value);
                    return;
                }
            entries.Add((key, value));
        }

        /// <summary>:347 leadOf(fighters, corner, index = 0): the `index`th of that side's fighters (`cornerOf` each one's corner), else its first; null for none.</summary>
        public static T LeadOf<T>(IReadOnlyList<T> fighters, Func<T, string> cornerOf, string corner, int index = 0) where T : class
        {
            T first = null;
            int seen = 0;
            for (int i = 0; i < fighters.Count; i++)
            {
                T fighter = fighters[i];
                if (cornerOf(fighter) != corner) continue;
                if (seen == index) return fighter;
                first ??= fighter;
                seen += 1;
            }
            return first;
        }
    }
}
