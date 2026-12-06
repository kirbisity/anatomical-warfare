// Slice C7.1: the world made (src/physics.js createWorld :2321-2525, arenaOnItsGround :2303, missileTroop :2317, spacedRoom :2553,
// centreOut :2581, lineUpMounted :2592; sidegeneral.js defaultGeneralIndex :24; command.js recordStartPlaces :571; formation.js formUp's
// head :161; the lie of an open-air place's land, env/lie.js envLieOf, in EnvLie.cs). What world-0 has not reached yet throws
// NotPortedException where the source reaches it (each named below, and in the report): a side's `layout`, `shootersFront`, wings of horse (placeWings), the general placed
// (rearGeneral, centreGeneral) and a standard raised (raiseStandards) on a side of WORLD.standard.minSide or more, a town's open ground
// (onOpenGround), a drilled side formed up (formUp's body), a baggage train, an ambush, a march before the fight (marchBefore).
//
// The content the source names here, ported as it is (ENGINE-ARCHITECTURE rule 4): the corners 'red' and 'blue' (the engine's sides).
// The kit level a side's general is picked by (armycost.js kitLevel: HACS's prices) is the content's: WorldOptions.KitLevel; so is a
// place's terrain, which its lie is made from (env/config.js PLACE_ENV): WorldOptions.PlaceLie.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Worlds
    {
        /// <summary>The two sides, as the source walks them: `['red', 'blue']` (a new array: no static state).</summary>
        private static string[] Sides() => new[] { "red", "blue" };

        private static Exception No(string site) => new NotPortedException(site);

        /// <summary>missileTroop(style) (physics.js:2317): a bowman or gunner, not a man of the line who throws once (`ranged.line`).</summary>
        public static bool MissileTroop(StyleSpec style) => style?.Ranged != null && style.Ranged.Line != true;

        /// <summary>centreOut(index, count) (physics.js:2581): the lead in the middle, then one on either side in turn, outward.</summary>
        public static double CentreOut(double index, double count)
        {
            double middle = Math.Floor(count / 2);
            return index % 2 != 0 ? middle - (index + 1) / 2 : middle + index / 2;
        }

        /// <summary>
        /// createWorld(fighterInputs, options) (physics.js:2321). <paramref name="entries"/>: each man's inputs and his corner (null: by his
        /// place, red for the even). The world draws from `world.rng` only, in the source's order.
        /// </summary>
        public static World CreateWorld(Tables t, IReadOnlyList<WorldEntry> entries, WorldOptions options = null)
        {
            options = options ?? new WorldOptions();
            Config config = t.Config;
            CfgWorld w = config.World;
            MemoTables memo = options.Memo ?? new MemoTables();
            EngineState engine = options.Engine ?? new EngineState();
            Arena arena = options.Arena ?? DefaultArena(w);
            Rules rules = options.Rules ?? NewRules();
            OrderedMap<string, SideOrder> formation = options.Formation ?? new OrderedMap<string, SideOrder>();
            string place = options.Place;
            arena = ArenaOnItsGround(t, arena, place, options);
            // (The generator's state is a field of the world, `world.rng`.)
            var rng = new Rng(options.Seed);
            var sides = new List<WorldEntry>(entries.Count);
            for (int index = 0; index < entries.Count; index++) sides.Add(new WorldEntry { Inputs = entries[index].Inputs, Corner = entries[index].Corner ?? (index % 2 == 0 ? "red" : "blue") });
            // With a gun in the fight, they start further apart.
            bool gunFight = false;
            for (int i = 0; i < sides.Count && !gunFight; i++) gunFight = MissileTroop(Arms.StyleOf(t, sides[i].Inputs.Style));
            // A fight starts out of reach: a pair at least just beyond the longer weapon's reach.
            double longest = 0;
            for (int i = 0; i < sides.Count; i++)
            {
                string weapon = Arms.StyleOf(t, Arms.OwnStyle(t, memo, sides[i].Inputs.Style, sides[i].Inputs))?.Weapon;
                WeaponSpec spec = weapon != null ? t.Weapons.Weapons[weapon] : null;
                longest = Js.Max(longest, spec != null && spec.Ranged == null ? (spec.Length ?? double.NaN) + (spec.Handle ?? double.NaN) * 0.5 : 0);
            }
            bool mounted = false;
            for (int i = 0; i < sides.Count && !mounted; i++) mounted = Riding(t, memo, sides[i].Inputs);
            double apart = mounted
                ? Js.Min(w.Mount.StartApart, arena.HalfX - 3)
                : Js.Min(gunFight ? w.GunStartApart : Js.Max(w.StartApart, (longest + w.StartBeyondReach) / 2), arena.HalfX - 0.6);
            var fighters = new List<Fighter>(sides.Count);
            for (int index = 0; index < sides.Count; index++)
            {
                WorldEntry side = sides[index];
                bool onRed = side.Corner == "red";
                double x = (onRed ? -1 : 1) * apart;
                // A rider with a short weapon takes his kit's saddle weapon (loadout.js ridingInputs).
                BodyInputs inputs = Riding(t, memo, side.Inputs) ? (BodyInputs)Loadout.RidingInputs(t, t.Moves, side.Inputs) : side.Inputs;
                fighters.Add(Fighters.CreateFighter(t, memo, inputs, index, side.Corner, x, onRed ? 0 : Math.PI, rng));
            }
            // Sides line up in rows facing each other (a level's `formation` per side).
            SideOrder wingOrder = null;
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                List<Fighter> everyone = OfCorner(fighters, corner);
                SideOrder order = OrderOf(formation, corner);
                if (everyone.Count < 2 && order == null) continue;
                if (order?.Wings != null) throw No("physics.js:2369 createWorld: a side's `wings` (formation.js placeWings)");
                List<Fighter> team = everyone;
                // With riders in the fight, every team lines up at the charging distance.
                if (mounted && order == null)
                {
                    LineUpMounted(t, memo, team, corner == "red" ? -1 : 1, apart, arena);
                    continue;
                }
                // Teams line up closer than a pair.
                double front = order?.Front ?? (gunFight ? apart : w.TeamStartApart);
                RoomScale room = SpacedRoom(t, memo, InputsOfAll(team), order, arena, front);
                double spacing = (order?.Spacing ?? w.TeamSpacing) * room.Across;
                double rowSpacing = (order?.RowSpacing ?? w.TeamRowSpacing) * room.Deep;
                double perRow = order?.PerRow ?? Js.Max(1, Math.Floor((2 * (arena.HalfZ - 0.5)) / spacing) + 1);
                double sign = corner == "red" ? -1 : 1;
                if (order?.Layout != null) throw No("physics.js:2399 createWorld: a side's `layout`");
                if (order?.ShootersFront != null) throw No("physics.js:2409 createWorld: a side's `shootersFront`");
                PlaceRows(team, 0, order, perRow, spacing, rowSpacing, front, sign, arena, rng);
            }
            // Each side's general (sidegeneral.js) at the middle of its rear; the man played in the middle of his own arm.
            WorldGeneral general = options.General;
            Fighter played = null;
            if (general != null)
            {
                List<Fighter> own = OfCorner(fighters, general.Corner);
                int at = (int)general.Index;
                played = at >= 0 && at < own.Count && at == general.Index ? own[at] : null;
            }
            if (rules.NoStandards != true)
            {
                for (int c = 0; c < 2; c++)
                {
                    Fighter own = GeneralOf(options, fighters, sides, Sides()[c]);
                    if (own != null && (played == null || played.Corner != Sides()[c] || played == own)) RearGeneral(t, fighters, own);
                }
            }
            if (general != null && !(played != null && rules.NoStandards != true && played == GeneralOf(options, fighters, sides, general.Corner)))
                throw No("physics.js:2438 centreGeneral (the man played as his side's general)");
            for (int i = 0; i < fighters.Count; i++)
            {
                fighters[i].Arena = arena;
                fighters[i].JsSet("arena");
            }
            // A battle fought among buildings: a man placed where a house stands musters on the nearest open ground.
            if (arena.Terrain != null) throw No("physics.js:2146 onOpenGround (a town's terrain)");
            // On fieldworks with relief each man stood on the ground where he is placed.
            GridWorks works = FieldWorks.WorksOf(memo, arena);
            if (works != null && works.Relief != null)
            {
                for (int i = 0; i < fighters.Count; i++)
                {
                    Fighter fighter = fighters[i];
                    double ground = FieldWorks.ReliefAt(works, fighter.Root[0], fighter.Root[1]);
                    if (ground != 0 && !Riding(t, memo, fighter.Body.Inputs)) Fighters.PlaceOnFloor(fighter, fighter.Root[0], fighter.Root[1], ground, fighter.Yaw);
                }
            }
            // Headgear the outfit allows (a crest needs a kabuto; a headset no helmet).
            var props = new List<Prop>();
            for (int i = 0; i < fighters.Count; i++) WornProps(t, memo, fighters[i], props);
            // (`rules.noStandards`, level mode: no side raises a standard or forms up on a leader.)
            OrderedMap<string, Standard> standards = rules.NoStandards == true ? new OrderedMap<string, Standard>(true) : RaiseStandards(t, options, fighters, sides);
            // Each rider's horse under him (physics/mounted.js). The horses are made after the world below (CreateHorse reads its tables).
            ConfigObject climate = HeatFns.ClimateOf(config, options.Climate ?? place);
            var world = new World(t)
            {
                Time = 0, Fighters = fighters, Events = new List<SimEvent>(), Rng = rng, RandomFunction = JsFunction.Held, Over = false,
                PendingImpulses = new List<Impulse>(), LastDt = 1.0 / 60, Arena = arena, Props = props, Debris = new List<Debris>(), Arrows = new List<Arrow>(),
                Clashing = new OrderedSet<string>(), Rules = rules, Standards = standards, Horses = new List<Horse>(),
                Climate = new Climate { Air = climate.Num("air") ?? double.NaN, Humidity = climate.Num("humidity") ?? double.NaN }, Place = place, Screened = 0,
            };
            world.Memo = memo;
            world.Engine = engine;
            world.JsKeysFrom("time", "fighters", "events", "rng", "random", "over", "pendingImpulses", "lastDt", "arena", "props", "debris", "arrows", "clashing", "rules", "standards", "horses", "climate", "place", "screened");
            if (mounted)
            {
                for (int i = 0; i < fighters.Count; i++) if (Riding(t, memo, fighters[i].Body.Inputs)) world.Horses.Add(Mounted.CreateHorse(world, fighters[i], world.Horses.Count, rng));
            }
            // A fight with weapons in it: someone came armed (a weapon in hand or a sidearm in his kit).
            bool armed = false;
            for (int i = 0; i < fighters.Count && !armed; i++) armed = fighters[i].Weapon != null || !string.IsNullOrEmpty(fighters[i].Body.Gear.Sidearm);
            world.Armed = armed;
            world.JsSet("armed");
            if (wingOrder != null) throw No("physics.js:2463 world.wings");
            for (int c = 0; c < 2; c++) if (OrderOf(formation, Sides()[c])?.Train != null) throw No("physics.js:2468 world.trains (a side's baggage train)");
            // Drilled men form up on their side's leader (formation.js).
            if (rules.NoStandards != true) FormUp(world, standards, formation);
            world.Discipline = new OrderedMap<string, double>(true);
            for (int c = 0; c < 2; c++) world.Discipline[Sides()[c]] = OrderOf(formation, Sides()[c])?.Discipline ?? 0;
            world.JsSet("discipline");
            world.Quarter = new OrderedMap<string, double?>(true);
            for (int c = 0; c < 2; c++) world.Quarter[Sides()[c]] = OrderOf(formation, Sides()[c])?.Quarter;
            world.JsSet("quarter");
            for (int c = 0; c < 2; c++) if (OrderOf(formation, Sides()[c])?.Ambush != null) throw No("physics.js:2496 world.ambush (a side lying in ambush)");
            for (int i = 0; i < fighters.Count; i++) if (OrderOf(formation, fighters[i].Corner)?.Marched != null && fighters[i].Mount == null) throw No("physics.js:2528 marchBefore (a side come a long way)");
            // A side come in worn, or taken by surprise.
            var nthOf = new OrderedMap<string, double>();
            nthOf["red"] = 0;
            nthOf["blue"] = 0;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter fighter = fighters[i];
                SideOrder side = OrderOf(formation, fighter.Corner);
                double nth = nthOf.TryGetValue(fighter.Corner, out double n) ? n : 0;
                if (nthOf.ContainsKey(fighter.Corner)) nthOf[fighter.Corner] += 1;
                if (side?.Worn > 0)
                {
                    fighter.Worn = Js.Min(1, side.Worn.Value);
                    fighter.Stamina *= 1 - w.Worn.Stamina * fighter.Worn.Value;
                }
                if (side?.Surprised > 0) fighter.UnawareUntil = side.Surprised.Value * ((nth * 0.6180339887) % 1);
            }
            // The guns standing on the field, and a wall's scaling ladders, from the arena's works.
            world.Artillery = Artillery.CreateArtillery(world, options.Artillery);
            world.JsSet("artillery");
            world.SiegeLadders = Ladders.CreateLadders(world, arena);
            world.JsSet("siegeLadders");
            world.TimeLimit = options.TimeLimit;
            world.JsSet("timeLimit");
            // Each side's starting formation, kept for the Original order (command.js).
            RecordStartPlaces(world);
            // A torch carried lit: the fire's state, so its touch is stepped (physics/flame.js).
            Flame.KindleTorches(world);
            return world;
        }

        /// <summary>The default floor (physics.js:2321): `{ halfX: WORLD.ringHalf, halfZ: WORLD.ringHalf, ring: true }`.</summary>
        private static Arena DefaultArena(CfgWorld w)
        {
            var arena = new Arena { HalfX = w.RingHalf, HalfZ = w.RingHalf, Ring = true };
            arena.JsKeysFrom("halfX", "halfZ", "ring");
            return arena;
        }

        /// <summary>`rules = {}`: no keys.</summary>
        private static Rules NewRules() => new Rules();

        /// <summary>
        /// arenaOnItsGround(arena, place) (physics.js:2303): an open-air place's floor as the land lies there (env/lie.js envLieOf), as fieldworks
        /// `ground`: `{ ...arena, works: { ...(arena.works ?? {}), ground: [field] } }`. The ring, an arena with ground of its own, no place, and
        /// a place with no lie, are as they were. The source's memo of the made arena by arena and place (arenasOnGround) is the process':
        /// a world asks once, so it is not kept.
        /// </summary>
        private static Arena ArenaOnItsGround(Tables t, Arena arena, string place, WorldOptions options)
        {
            if (string.IsNullOrEmpty(place) || arena?.Works?.Ground != null) return arena;
            // envLieOf(place, arena) is null for the ring (lie.js:78 `arena.ring`) and no floor, whatever the place.
            if (arena == null || arena.Ring == true) return arena;
            if (options.PlaceLie == null) throw No("physics.js:2305 arenaOnItsGround: env/config.js PLACE_ENV (the content's terrain of a place: WorldOptions.PlaceLie)");
            Ground field = EnvLie.Of(t, options.PlaceLie(place), arena);
            if (field == null) return arena;
            var works = new Works();
            if (arena.Works != null)
            {
                works.Ground = arena.Works.Ground;
                works.Soft = arena.Works.Soft;
                works.Walls = arena.Works.Walls;
                works.Stakes = arena.Works.Stakes;
                works.Ditches = arena.Works.Ditches;
                works.PlaceDraws = arena.Works.PlaceDraws;
                works.Breach = arena.Works.Breach;
                works.Ladders = arena.Works.Ladders;
            }
            works.Ground = new List<Ground> { field };
            var made = new Arena
            {
                HalfX = arena.HalfX, HalfZ = arena.HalfZ, Ring = arena.Ring, Works = works, Camps = arena.Camps, Forts = arena.Forts, Paddies = arena.Paddies,
                Storm = arena.Storm, Terrain = arena.Terrain, Drop = arena.Drop, Open = arena.Open,
            };
            // (The spread's keys: the arena's own, in their order, undefined ones too; then `works`, in its place if it had one.)
            JsKeyLog own = ((IJsKeyLogged)arena).KeyLog;
            if (own != null)
            {
                var keys = new string[own.Count];
                for (int i = 0; i < own.Count; i++) keys[i] = own.KeyAt(i);
                made.JsKeysFrom(keys);
                for (int i = 0; i < own.Count; i++) if (own.UndefinedAt(i)) made.JsSetUndefined(keys[i]);
                made.JsSet("works");
            }
            return made;
        }

        private static bool Riding(Tables t, MemoTables memo, BodyInputs inputs) => HorsesFns.IsMounted(t, memo, inputs);

        private static List<Fighter> OfCorner(List<Fighter> fighters, string corner)
        {
            var list = new List<Fighter>();
            for (int i = 0; i < fighters.Count; i++) if (fighters[i].Corner == corner) list.Add(fighters[i]);
            return list;
        }

        private static List<BodyInputs> InputsOfAll(List<Fighter> team)
        {
            var list = new List<BodyInputs>(team.Count);
            for (int i = 0; i < team.Count; i++) list.Add(team[i].Body.Inputs);
            return list;
        }

        private static SideOrder OrderOf(OrderedMap<string, SideOrder> formation, string corner) =>
            corner != null && formation.TryGetValue(corner, out SideOrder order) ? order : null;

        /// <summary>placeRows (physics.js:2387): a team's rows, its lead in the middle where the side has no order of its own.</summary>
        private static void PlaceRows(List<Fighter> group, double back, SideOrder order, double perRow, double spacing, double rowSpacing, double front, double sign, Arena arena, Rng random)
        {
            for (int index = 0; index < group.Count; index++)
            {
                Fighter fighter = group[index];
                double row = Math.Floor(index / perRow);
                double inRow = Js.Min(perRow, group.Count - row * perRow);
                double slot = order != null ? index % perRow : CentreOut(index % perRow, inRow);
                double across = (slot - (inRow - 1) / 2) * spacing;
                double x = sign * Js.Min(arena.HalfX - 0.4, front + back + row * rowSpacing);
                if (order?.Loose != null && order.Loose != 0)
                {
                    across += (random.Next() * 2 - 1) * order.Loose.Value;
                    x += (random.Next() * 2 - 1) * order.Loose.Value;
                }
                Fighters.PlaceFighter(fighter, Js.Max(-(arena.HalfX - 0.4), Js.Min(arena.HalfX - 0.4, x)), Js.Max(-(arena.HalfZ - 0.4), Js.Min(arena.HalfZ - 0.4, across)));
            }
        }

        private sealed class RoomScale
        {
            public double Across;
            public double Deep;
        }

        /// <summary>spacedRoom(team, order, arena, front, riding) (physics.js:2553): how much wider and deeper than its order a side stands.</summary>
        private static RoomScale SpacedRoom(Tables t, MemoTables memo, List<BodyInputs> team, SideOrder order, Arena arena, double front)
        {
            if (order?.Placed == true || order?.Ambush != null || team.Count == 0) return new RoomScale { Across = 1, Deep = 1 };
            CfgWorld w = t.Config.World;
            double riders = 0;
            for (int i = 0; i < team.Count; i++) if (Riding(t, memo, team[i])) riders += 1;
            double scale = riders * 2 > team.Count ? t.Config.Spacing.Horse : t.Config.Spacing.Foot;
            Func<double, double, double> fits = (wanted, room) => wanted > 1e-6 ? Js.Min(scale, Js.Max(1, room / wanted)) : scale;
            // (A horse needs a length's room from the floor's edge.)
            double margin = riders != 0 ? 1.2 : 0.6;
            double sideRoom = arena.HalfZ - margin;
            double endRoom = arena.HalfX - margin - front;
            if (order?.Layout != null) throw No("physics.js:2565 spacedRoom: a side's `layout`");
            double spacing = order?.Spacing ?? w.TeamSpacing;
            double rowSpacing = order?.RowSpacing ?? w.TeamRowSpacing;
            double across = order?.PerRow != null && order.PerRow != 0 ? fits((Js.Min(order.PerRow.Value, team.Count) - 1) * spacing / 2, sideRoom) : scale;
            double perRow = order?.PerRow ?? Js.Max(1, Math.Floor((2 * sideRoom) / (spacing * across)) + 1);
            // (Its rows as createWorld lays them: the shooters' first.)
            double shooters = 0;
            if (order?.ShootersFront != null) for (int i = 0; i < team.Count; i++) if (MissileTroop(Arms.StyleOf(t, team[i].Style))) shooters += 1;
            double rows = Math.Ceiling(shooters / perRow) + Math.Ceiling((team.Count - shooters) / perRow);
            double gap = shooters != 0 && shooters < team.Count ? order.ShootersFront.Value : 0;
            return new RoomScale { Across = across, Deep = fits((rows - 1) * rowSpacing, endRoom - gap) };
        }

        /// <summary>lineUpMounted(team, sign, apart, arena, rides) (physics.js:2592): a team in a fight with riders in it, in one line.</summary>
        private static void LineUpMounted(Tables t, MemoTables memo, List<Fighter> team, double sign, double apart, Arena arena)
        {
            CfgWorld w = t.Config.World;
            double margin = w.Mount.Line.Margin;
            double spacing = w.Mount.Line.Spacing * t.Config.Spacing.Horse;
            double rankBack = w.Mount.Line.RankBack * t.Config.Spacing.Horse;
            double footSpacing = w.TeamSpacing * t.Config.Spacing.Foot;
            double footRowSpacing = w.TeamRowSpacing * t.Config.Spacing.Foot;
            var foot = new List<Fighter>();
            var riders = new List<Fighter>();
            for (int i = 0; i < team.Count; i++) (Riding(t, memo, team[i].Body.Inputs) ? riders : foot).Add(team[i]);
            double across = arena.HalfZ - margin;
            Action<Fighter, double, double> at = (fighter, back, z) =>
                Fighters.PlaceFighter(fighter, sign * Js.Min(arena.HalfX - 0.4, apart + back), Js.Max(-across, Js.Min(across, z)));
            double perRow = Js.Max(1, Math.Floor((2 * (arena.HalfZ - 0.5)) / footSpacing) + 1);
            for (int index = 0; index < foot.Count; index++)
            {
                double row = Math.Floor(index / perRow);
                double inRow = Js.Min(perRow, foot.Count - row * perRow);
                at(foot[index], row * footRowSpacing, (CentreOut(index % perRow, inRow) - (inRow - 1) / 2) * footSpacing);
            }
            double width = foot.Count != 0 ? (Js.Min(perRow, foot.Count) - 1) * footSpacing : 0;
            double rows = Math.Ceiling(foot.Count / perRow);
            var flanks = new List<double>();
            if (foot.Count != 0)
            {
                for (double step = 1; (width / 2 + step * spacing) <= across; step += 1)
                {
                    flanks.Add(-(width / 2 + step * spacing));
                    flanks.Add(width / 2 + step * spacing);
                }
            }
            // Left and right in turn, the inner places first; the rest behind.
            int wings = riders.Count < flanks.Count ? riders.Count : flanks.Count;
            for (int index = 0; index < wings; index++) at(riders[index], 0, flanks[index]);
            var behind = riders.GetRange(wings, riders.Count - wings);
            double perRank = Js.Max(1, Math.Floor((2 * across) / spacing) + 1);
            double wanted = foot.Count != 0 ? Js.Max(0, rows - 1) * footRowSpacing + rankBack : 0;
            double ranks = Math.Ceiling(behind.Count / perRank);
            double deepest = arena.HalfX - 0.4 - apart;
            double length = 0;
            for (int i = 0; i < behind.Count; i++) length = Js.Max(length, Mounted.MountFootprintOf(t, memo, behind[i].Body.Inputs).Length);
            double along = ranks > 1 ? Js.Max(length, Js.Min(rankBack, (deepest - wanted) / (ranks - 1))) : rankBack;
            double firstRank = Js.Min(wanted, deepest - (ranks - 1) * along);
            for (int index = 0; index < behind.Count; index++)
            {
                double rank = Math.Floor(index / perRank);
                double inRank = Js.Min(perRank, behind.Count - rank * perRank);
                at(behind[index], firstRank + rank * along, ((index % perRank) - (inRank - 1) / 2) * spacing);
            }
        }

        /// <summary>`generalOf(corner)` (physics.js:2433): his side's general by sidegeneral.js defaultGeneralIndex, or null.</summary>
        private static Fighter GeneralOf(WorldOptions options, List<Fighter> fighters, List<WorldEntry> sides, string corner)
        {
            List<Fighter> team = OfCorner(fighters, corner);
            var inputs = new List<BodyInputs>(team.Count);
            for (int i = 0; i < team.Count; i++) inputs.Add(sides[team[i].Id].Inputs);
            int at = DefaultGeneralIndex(options, inputs);
            return at >= 0 && at < team.Count ? team[at] : null;
        }

        /// <summary>
        /// sidegeneral.js:24 defaultGeneralIndex(team): the man who `leads`, else the best equipped (by the content's kit level, within
        /// KIT_LEVEL_SLACK of the best: the eldest, then the first cast); -1 for none.
        /// </summary>
        public static int DefaultGeneralIndex(WorldOptions options, List<BodyInputs> team)
        {
            if (team.Count == 0) return -1;
            for (int i = 0; i < team.Count; i++) if (team[i]?.Leads == true) return i;
            if (options.KitLevel == null) throw No("armycost.js:253 kitLevel (the content's measure: WorldOptions.KitLevel)");
            var levels = new double[team.Count];
            double best = double.NegativeInfinity;
            for (int i = 0; i < team.Count; i++)
            {
                levels[i] = options.KitLevel(team[i]);
                best = Js.Max(best, levels[i]);
            }
            int pick = -1;
            for (int index = 0; index < team.Count; index++)
            {
                if (levels[index] * (1 + KitLevelSlack) < best) continue;
                if (pick < 0 || (team[index].Age ?? 0) > (team[pick].Age ?? 0)) pick = index;
            }
            return pick;
        }

        /// <summary>armycost.js:259 KIT_LEVEL_SLACK.</summary>
        private const double KitLevelSlack = 0.05;

        /// <summary>rearGeneral(fighters, me, order, arena, riding) (physics.js:2670): on a side smaller than WORLD.standard.minSide, nothing.</summary>
        private static void RearGeneral(Tables t, List<Fighter> fighters, Fighter me)
        {
            if (OfCorner(fighters, me.Corner).Count < t.Config.World.Standard.MinSide) return;
            throw No("physics.js:2670 rearGeneral (a side of WORLD.standard.minSide or more)");
        }

        /// <summary>raiseStandards(fighters, random, inputsOf) (physics.js:2719): no side smaller than WORLD.standard.minSide has a leader.</summary>
        private static OrderedMap<string, Standard> RaiseStandards(Tables t, WorldOptions options, List<Fighter> fighters, List<WorldEntry> sides)
        {
            var standards = new OrderedMap<string, Standard>(true);
            for (int c = 0; c < 2; c++)
            {
                if (OfCorner(fighters, Sides()[c]).Count < t.Config.World.Standard.MinSide) continue;
                throw No("physics.js:2719 raiseStandards (a side of WORLD.standard.minSide or more)");
            }
            return standards;
        }

        /// <summary>wornProps(fighter) (physics.js:2184): the headgear props his inputs ask for that his outfit allows, worn on his head.</summary>
        private static void WornProps(Tables t, MemoTables memo, Fighter fighter, List<Prop> into)
        {
            string[] accessories = fighter.Body.Inputs.Accessories;
            if (accessories == null) return;
            string[] allowed = Outfits.HeadgearOptions(t, Outfits.OutfitOf(t, memo, fighter.Body.Inputs).Kind);
            for (int i = 0; i < accessories.Length; i++)
            {
                if (Array.IndexOf(allowed, accessories[i]) < 0) continue;
                into.Add(new Prop
                {
                    Kind = accessories[i], Owner = fighter.Id, Attached = true, X = Fighters.Point(fighter.X, P.Head), V = new double[] { 0, 0, 0 },
                    Spin = new double[] { 0, 0, 0 }, Turn = new double[] { 0, 0, 0 }, Resting = false,
                });
            }
        }

        /// <summary>formation.js:161 formUp(world, leaderOf, orders): `world.formations`, a side with fewer drilled men than DRILL.minMembers left out.</summary>
        private static void FormUp(World world, OrderedMap<string, Standard> standards, OrderedMap<string, SideOrder> orders)
        {
            world.Formations = new OrderedMap<string, Formation>(true);
            world.JsSet("formations");
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                bool sideDrill = OrderOf(orders, corner)?.Drill != null;
                double members = 0;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner == corner && (fighter.Body.Gear.Drill != null || sideDrill) && fighter.Mount == null) members += 1;
                }
                if (members < world.Tables.Formation.Drill.MinMembers) continue;
                throw No("formation.js:161 formUp (a drilled side of DRILL.minMembers or more)");
            }
        }

        /// <summary>command.js:571 recordStartPlaces(world): each side's men by id, [ahead, across] from its middle, facing the enemy's middle.</summary>
        private static void RecordStartPlaces(World world)
        {
            world.StartPlaces = new OrderedMap<string, OrderedMap<string, double[]>>(true);
            world.JsSet("startPlaces");
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                var men = new List<Fighter>();
                var foes = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++) (world.Fighters[i].Corner == corner ? men : foes).Add(world.Fighters[i]);
                if (men.Count == 0) continue;
                double[] here = Middle(men);
                double[] toward = foes.Count != 0 ? Middle(foes) : new[] { here[0] + 1, here[1] };
                double length = Js.Or(JsMath.Hypot(toward[0] - here[0], toward[1] - here[1]), 1);
                double[] ahead = { (toward[0] - here[0]) / length, (toward[1] - here[1]) / length };
                double[] left = { -ahead[1], ahead[0] };
                var places = new OrderedMap<string, double[]>(true);
                for (int i = 0; i < men.Count; i++)
                {
                    double[] at = CommandAt(men[i]);
                    double[] offset = { at[0] - here[0], at[1] - here[1] };
                    places[Js.NumberToString(men[i].Id)] = new[] { offset[0] * ahead[0] + offset[1] * ahead[1], offset[0] * left[0] + offset[1] * left[1] };
                }
                world.StartPlaces[corner] = places;
            }
        }

        /// <summary>command.js:241 commandAt(fighter): his pelvis on the floor, [x, z].</summary>
        private static double[] CommandAt(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        /// <summary>recordStartPlaces' `middle(list)`: the sums of x / n and z / n, in the list's order.</summary>
        private static double[] Middle(List<Fighter> list)
        {
            double x = 0;
            double z = 0;
            for (int i = 0; i < list.Count; i++) x += CommandAt(list[i])[0];
            for (int i = 0; i < list.Count; i++) z += CommandAt(list[i])[1];
            return new[] { x / list.Count, z / list.Count };
        }
    }
}
