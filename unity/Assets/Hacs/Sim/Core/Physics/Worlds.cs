// Slice C7.1: the world made (src/physics.js createWorld :2321-2525, arenaOnItsGround :2303, missileTroop :2317, spacedRoom :2553,
// centreOut :2581, lineUpMounted :2592, centreGeneral :2645, rearGeneral :2670, raiseStandards :2719; sidegeneral.js SIDE_GENERAL :14,
// defaultGeneralIndex :24; command.js recordStartPlaces :571; formation.js formUp :161, placeWings :539; the lie of an open-air place's land,
// env/lie.js envLieOf, in EnvLie.cs; a town's open ground, onOpenGround :2146; a march before the fight, marchBefore :2528).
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
            if (options.TurnGround) { arena = TurnedGround.Of(config, arena); formation = TurnedGround.Of(formation); }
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
            WingsOrder wingOrder = null;
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                List<Fighter> everyone = OfCorner(fighters, corner);
                SideOrder order = OrderOf(formation, corner);
                if (everyone.Count < 2 && order == null) continue;
                // `wings`: the riders stand on the flanks of the line, held, not in its rows (formation.js placeWings); `placed`: where the
                // player put them, held all the same. (`wings.styles`: a wing of some of its riders only.)
                var riders = new List<Fighter>();
                if (order?.Wings != null)
                {
                    for (int i = 0; i < everyone.Count; i++)
                    {
                        Fighter fighter = everyone[i];
                        if (Riding(t, memo, fighter.Body.Inputs) && (order.Wings.Styles == null || Array.IndexOf(order.Wings.Styles, fighter.Body.Inputs.Style) >= 0)) riders.Add(fighter);
                    }
                }
                List<Fighter> team = everyone;
                if (riders.Count != 0 && order.Placed != true)
                {
                    team = new List<Fighter>();
                    for (int i = 0; i < everyone.Count; i++) if (!riders.Contains(everyone[i])) team.Add(everyone[i]);
                }
                // With riders in the fight, every team lines up at the charging distance.
                if (mounted && order == null)
                {
                    LineUpMounted(t, memo, team, corner == "red" ? -1 : 1, apart, arena);
                    continue;
                }
                // Teams line up closer than a pair.
                double front = order?.Front ?? (gunFight ? apart : w.TeamStartApart);
                RoomScale room = SpacedRoom(t, InputsOfAll(team), order, arena, front, inputs => Riding(t, memo, inputs));
                double spacing = (order?.Spacing ?? w.TeamSpacing) * room.Across;
                double rowSpacing = (order?.RowSpacing ?? w.TeamRowSpacing) * room.Deep;
                double perRow = order?.PerRow ?? Js.Max(1, Math.Floor((2 * (arena.HalfZ - 0.5)) / spacing) + 1);
                double sign = corner == "red" ? -1 : 1;
                // `layout`: each man's own place, [back, across], in the order the side was cast.
                if (order?.Layout != null)
                {
                    for (int index = 0; index < team.Count; index++)
                    {
                        double[] laid = LaidAt(order.Layout, index) ?? new double[] { order.Layout.Length, 0 };
                        double back = (laid.Length > 0 ? laid[0] : double.NaN) * room.Deep;
                        double across = (laid.Length > 1 ? laid[1] : double.NaN) * room.Across;
                        double x = sign * (front + back) + Jitter(order, rng);
                        double z = sign * across + Jitter(order, rng);
                        Fighters.PlaceFighter(team[index], Js.Max(-(arena.HalfX - 0.4), Js.Min(arena.HalfX - 0.4, x)), Js.Max(-(arena.HalfZ - 0.4), Js.Min(arena.HalfZ - 0.4, z)));
                    }
                }
                else if (order?.ShootersFront != null)
                {
                    // `shootersFront`: the bows and guns form the front rows, the rest behind them this far back.
                    var shooters = new List<Fighter>();
                    var rest = new List<Fighter>();
                    for (int i = 0; i < team.Count; i++) if (MissileTroop(Arms.StyleOf(t, team[i].Style))) shooters.Add(team[i]);
                    for (int i = 0; i < team.Count; i++) if (!MissileTroop(Arms.StyleOf(t, team[i].Style))) rest.Add(team[i]);
                    PlaceRows(shooters, 0, order, perRow, spacing, rowSpacing, front, sign, arena, rng);
                    PlaceRows(rest, shooters.Count != 0 ? Math.Ceiling(shooters.Count / perRow) * rowSpacing + order.ShootersFront.Value : 0, order, perRow, spacing, rowSpacing, front, sign, arena, rng);
                }
                else PlaceRows(team, 0, order, perRow, spacing, rowSpacing, front, sign, arena, rng);
                if (riders.Count != 0)
                {
                    // The foot line's width: its widest row, or, drawn up by a `layout`, as wide as its men's places reach across.
                    double widest = Js.Min(perRow, team.Count);
                    double width;
                    if (order.Layout != null)
                    {
                        double reach = 0;
                        for (int index = 0; index < team.Count; index++)
                        {
                            double[] laid = LaidAt(order.Layout, index);
                            reach = Js.Max(reach, Math.Abs(laid != null && laid.Length > 1 ? laid[1] : 0));
                        }
                        width = 2 * room.Across * reach;
                    }
                    else width = (widest - 1) * spacing;
                    // The most ground any one of the wing's horses needs (mountFootprint), and a knee's room beside it.
                    double horseLength = double.NegativeInfinity;
                    double horseWidth = w.Mount.Avoid.Clear;
                    var feet = new List<MountFootprint>(riders.Count);
                    for (int i = 0; i < riders.Count; i++) feet.Add(Mounted.MountFootprintOf(t, memo, riders[i].Body.Inputs));
                    for (int i = 0; i < feet.Count; i++) horseLength = Js.Max(horseLength, feet[i].Length);
                    for (int i = 0; i < feet.Count; i++) horseWidth = Js.Max(horseWidth, feet[i].Width);
                    if (order.Placed == true)
                    {
                        for (int i = 0; i < riders.Count; i++)
                        {
                            riders[i].Wing = new Wing { Held = true, Side = Js.Or(Js.Sign(riders[i].X[P.Pelvis * 3 + 2]), 1) };
                            riders[i].JsSet("wing");
                        }
                    }
                    else PlaceWings(t, riders, sign, order.Wings, front, width, arena, horseLength, horseWidth);
                    wingOrder = wingOrder ?? order.Wings;
                }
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
                    if (own != null && (played == null || played.Corner != Sides()[c] || played == own)) RearGeneral(t, memo, fighters, own, OrderOf(formation, Sides()[c]), arena);
                }
            }
            if (general != null && !(played != null && rules.NoStandards != true && played == GeneralOf(options, fighters, sides, general.Corner)))
                CentreGeneral(t, memo, fighters, general, OrderOf(formation, general.Corner));
            for (int i = 0; i < fighters.Count; i++)
            {
                fighters[i].Arena = arena;
                fighters[i].JsSet("arena");
            }
            // A battle fought among buildings: a man placed where a house stands musters on the nearest open ground.
            if (arena.Terrain != null) OnOpenGround(t, memo, fighters, arena);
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
            OrderedMap<string, double> bearers = null;
            OrderedMap<string, Standard> standards = rules.NoStandards == true ? new OrderedMap<string, Standard>(true) : RaiseStandards(t, memo, options, fighters, sides, rng, played, out bearers);
            // Each rider's horse under him (physics/mounted.js). The horses are made after the world below (CreateHorse reads its tables).
            // (`climate: climateOf(climate ?? place)`: WORLD.heat.climates' own object, physics.js:2457.)
            Climate climate = HeatFns.ClimateOf(config, options.Climate ?? place);
            var world = new World(t)
            {
                HelmetHigh = options.HelmetHigh, HeadPieceRoom = options.HeadPieceRoom,
                Time = 0, Fighters = fighters, Events = new List<SimEvent>(), Rng = rng, RandomFunction = JsFunction.Held, Over = false,
                PendingImpulses = new List<Impulse>(), LastDt = 1.0 / 60, Arena = arena, Props = props, Debris = new List<Debris>(), Arrows = new List<Arrow>(),
                Clashing = new OrderedSet<string>(), Rules = rules, Standards = standards, Horses = new List<Horse>(),
                Climate = climate, Place = place, Screened = 0,
            };
            // (What each wears on his head, for his own hands and weapon: Body/HeadPiece.cs.)
            for (int i = 0; i < fighters.Count; i++) world.WearHeadPiece(fighters[i]);
            // (A side whose flag another man bears: its general named here, for the standard's leader is the bearer.)
            if (bearers != null)
            {
                world.Generals = new OrderedMap<string, General>(true);
                for (int c = 0; c < 2; c++)
                    if (bearers.TryGetValue(Sides()[c], out double leads)) world.Generals[Sides()[c]] = new General { Id = leads, FellAt = null, FellWhere = null, Threat = null, Guards = new double[0] };
            }
            world.Memo = memo;
            world.Engine = engine;
            world.KitLevel = options.KitLevel;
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
            // Wings of horse held on the flanks (formation.js moveWings): released when the foot lines close.
            if (wingOrder != null)
            {
                world.Wings = new Wings { Release = wingOrder.Release ?? t.Formation.Wings.Release, By = wingOrder.By ?? t.Formation.Wings.By, Review = 0 };
            }
            // A side's baggage train on the field (`train`: { back }, m in from its own end of the floor, on the middle line).
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                TrainOrder train = OrderOf(formation, corner)?.Train;
                if (train == null) continue;
                if (world.Trains == null)
                {
                    world.Trains = new OrderedMap<string, Train>(true);
                }
                world.Trains[corner] = new Train { At = new[] { (corner == "red" ? -1 : 1) * Js.Max(0, arena.HalfX - (train.Back ?? 2)), train.Across ?? 0 } };
            }
            // Drilled men form up on their side's leader (formation.js).
            if (rules.NoStandards != true) FormUp(world, standards, formation);
            world.Discipline = new OrderedMap<string, double>(true);
            for (int c = 0; c < 2; c++) world.Discipline[Sides()[c]] = OrderOf(formation, Sides()[c])?.Discipline ?? 0;
            world.JsSet("discipline");
            world.Quarter = new OrderedMap<string, double?>(true);
            for (int c = 0; c < 2; c++) world.Quarter[Sides()[c]] = OrderOf(formation, Sides()[c])?.Quarter;
            world.JsSet("quarter");
            // A side lying in ambush (`ambush`: { signal } s): its men hidden until the signal or until one of them strikes.
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                AmbushOrder ambush = OrderOf(formation, corner)?.Ambush;
                if (ambush == null) continue;
                world.Ambush = new Ambush { Corner = corner, Signal = ambush.Signal ?? 0, Sprung = false, Cursor = 0 };
                for (int i = 0; i < fighters.Count; i++)
                {
                    if (fighters[i].Corner != corner) continue;
                    fighters[i].Hidden = true;
                }
            }
            // A side that has already come a long way over the same ground before the floor begins (`formation[corner].marched`): each man
            // arrives as that way left him, on his feet or in the saddle (Reserves.March).
            for (int i = 0; i < fighters.Count; i++)
            {
                MarchOrder march = OrderOf(formation, fighters[i].Corner)?.Marched;
                if (march != null) Reserves.March(world, fighters[i], march);
            }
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
            world.Artillery = Artillery.CreateArtillery(world, options.TurnGround ? TurnedGround.Of(options.Artillery) : options.Artillery);
            world.JsSet("artillery");
            world.SiegeLadders = Ladders.CreateLadders(world, arena);
            world.JsSet("siegeLadders");
            world.TimeLimit = options.TimeLimit;
            world.HeldGround = options.HeldGround;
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
            // T0: a place's own height field (WorldOptions.PlaceLand; null by default, so nothing here moves) is the fought ground, the lie not asked.
            LandField land = options.PlaceLand?.Invoke(place);
            Ground field;
            if (land != null)
            {
                if (!land.Covers(arena.HalfX, arena.HalfZ, t.EnvLie.Margin)) throw new ArgumentException("PlaceLand(" + place + "): the field does not cover the floor " + arena.HalfX + " x " + arena.HalfZ + " and its margin");
                field = land.ToGround();
            }
            else
            {
                if (options.PlaceLie == null) throw No("physics.js:2305 arenaOnItsGround: env/config.js PLACE_ENV (the content's terrain of a place: WorldOptions.PlaceLie)");
                field = EnvLie.Of(t, options.PlaceLie(place), arena);
            }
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

        internal static bool Riding(Tables t, MemoTables memo, BodyInputs inputs) => HorsesFns.IsMounted(t, memo, inputs);

        // MUSTER_OPEN (physics.js:2145): how far a man placed in a house looks for open ground, and the room he needs there.
        private const double OpenReach = 16, OpenStep = 0.5, OpenRise = 0.6, OpenFoot = 0.4, OpenRider = 1.4, OpenApart = 0.9, OpenHorses = 2.2, OpenAhead = 0.3;

        /// <summary>
        /// onOpenGround(fighters, arena, riding) (physics.js:2146): each man placed where a house stands (or off the floor) moved to the nearest
        /// open ground by rings of MUSTER_OPEN.step out to its reach, aside or back from his place (never toward the enemy: red faces +x), each a
        /// step clear of every other man (a rider a horse's room clear of every other rider), and stood on its floor.
        /// </summary>
        internal static void OnOpenGround(Tables t, MemoTables memo, List<Fighter> fighters, Arena arena)
        {
            TerrainData terrain = arena.Terrain;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter fighter = fighters[i];
                double room = Riding(t, memo, fighter.Body.Inputs) ? OpenRider : OpenFoot;
                double x = fighter.Root[0];
                double z = fighter.Root[1];
                if (OpenAt(terrain, arena, x, z, room)) continue;
                double[] spot = null;
                for (double reach = OpenStep; reach <= OpenReach && spot == null; reach += OpenStep)
                {
                    double around = Js.Max(8, Math.Ceiling((2 * Math.PI * reach) / OpenStep));
                    for (double k = 0; k < around; k += 1)
                    {
                        double angle = (k / around) * 2 * Math.PI;
                        double sx = x + JsMath.Cos(angle) * reach;
                        double sz = z + JsMath.Sin(angle) * reach;
                        double forward = fighter.Corner == "red" ? sx - x : x - sx;
                        if (forward <= OpenAhead && OpenAt(terrain, arena, sx, sz, room) && ClearOfMen(t, memo, fighters, sx, sz, fighter, room == OpenRider))
                        {
                            spot = new[] { sx, sz };
                            break;
                        }
                    }
                }
                if (spot == null) continue;
                // (terrain.js floorAt gives -Infinity, never null, where there is no floor: the source's `?? 0` never takes.)
                Fighters.PlaceOnFloor(fighter, spot[0], spot[1], Terrain.FloorAt(terrain, spot[0], spot[1], OpenRise + 0.5), fighter.Yaw);
            }
        }

        /// <summary>onOpenGround's `open(x, z, room)`: inside the arena by `room`, a floor within MUSTER_OPEN.rise of the line's, no solid in his room above it.</summary>
        private static bool OpenAt(TerrainData terrain, Arena arena, double x, double z, double room)
        {
            if (Math.Abs(x) > arena.HalfX - room || Math.Abs(z) > arena.HalfZ - room) return false;
            double floor = Terrain.FloorAt(terrain, x, z, OpenRise + 0.5);
            if (floor > OpenRise || floor < -OpenRise) return false;
            // (Asked above the floor by more than the room, or the ground he stands on is itself the solid he is in.)
            if (Terrain.SolidAt(terrain, x, floor + room + 0.1, z, room) != null || Terrain.SolidAt(terrain, x, floor + room + 1, z, room) != null) return false;
            return true;
        }

        /// <summary>onOpenGround's `clearOfMen(x, z, self, rider)`: a step from every other man, a rider a horse's room from every other rider.</summary>
        private static bool ClearOfMen(Tables t, MemoTables memo, List<Fighter> fighters, double x, double z, Fighter self, bool rider)
        {
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter other = fighters[i];
                if (other == self) continue;
                if (!(JsMath.Hypot(x - other.Root[0], z - other.Root[1]) >= (rider && Riding(t, memo, other.Body.Inputs) ? OpenHorses : OpenApart))) return false;
            }
            return true;
        }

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

        public sealed class RoomScale
        {
            public double Across;
            public double Deep;
        }

        /// <summary>
        /// spacedRoom(team, order, arena, front, riding) (physics.js:2553): how much wider and deeper than its order a side stands. `riding`
        /// is the caller's: createWorld's own (Riding), muster.js:219 drawUp's `musterRides` (B6d, from Content).
        /// </summary>
        public static RoomScale SpacedRoom(Tables t, List<BodyInputs> team, SideOrder order, Arena arena, double front, Func<BodyInputs, bool> riding)
        {
            if (order?.Placed == true || order?.Ambush != null || team.Count == 0) return new RoomScale { Across = 1, Deep = 1 };
            CfgWorld w = t.Config.World;
            double riders = 0;
            for (int i = 0; i < team.Count; i++) if (riding(team[i])) riders += 1;
            double scale = riders * 2 > team.Count ? t.Config.Spacing.Horse : t.Config.Spacing.Foot;
            Func<double, double, double> fits = (wanted, room) => wanted > 1e-6 ? Js.Min(scale, Js.Max(1, room / wanted)) : scale;
            // (A horse needs a length's room from the floor's edge.)
            double margin = riders != 0 ? 1.2 : 0.6;
            double sideRoom = arena.HalfZ - margin;
            double endRoom = arena.HalfX - margin - front;
            if (order?.Layout != null)
            {
                double widest = double.NegativeInfinity;
                double deepest = double.NegativeInfinity;
                for (int index = 0; index < team.Count; index++)
                {
                    double[] laid = LaidAt(order.Layout, index) ?? new double[] { order.Layout.Length, 0 };
                    widest = Js.Max(widest, Math.Abs(laid.Length > 1 ? laid[1] : double.NaN));
                }
                for (int index = 0; index < team.Count; index++)
                {
                    double[] laid = LaidAt(order.Layout, index) ?? new double[] { order.Layout.Length, 0 };
                    deepest = Js.Max(deepest, laid.Length > 0 ? laid[0] : double.NaN);
                }
                return new RoomScale { Across = fits(widest, sideRoom), Deep = fits(deepest, endRoom) };
            }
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

        /// <summary>`order.layout[index]` (undefined past its end: null).</summary>
        private static double[] LaidAt(double[][] layout, int index) => index < layout.Length ? layout[index] : null;

        /// <summary>createWorld's layout `jitter()` (physics.js:2403): `order.loose ? (random() * 2 - 1) * order.loose : 0`.</summary>
        private static double Jitter(SideOrder order, Rng random) => order.Loose != null && order.Loose != 0 && !double.IsNaN(order.Loose.Value) ? (random.Next() * 2 - 1) * order.Loose.Value : 0;

        private sealed class WingLaid
        {
            public double Scale;
            public double Spacing;
            public double Edge;
            public double Abreast;
        }

        /// <summary>
        /// createWorld's call (physics.js:2413) of placeWings over its riders: each put by placeFighter, then marked held (`fighter.wing =
        /// { held: true, side }`, formation.js:568). A thin caller of the form over plain riders below.
        /// </summary>
        internal static void PlaceWings(Tables t, List<Fighter> riders, double sign, WingsOrder order, double footFront, double footWidth, Arena arena, double horseLength, double horseWidth) =>
            PlaceWings(t, riders.Count, sign, order, footFront, footWidth, arena, (index, x, z) => Fighters.PlaceFighter(riders[index], x, z), horseLength, horseWidth,
                (index, side) =>
                {
                    riders[index].Wing = new Wing { Held = true, Side = side };
                    riders[index].JsSet("wing");
                });

        /// <summary>
        /// formation.js:539 placeWings(riders, sign, order, foot, arena, place, horse = { length: 0, width: 0 }): `riders` men on the flanks of
        /// the foot line (`foot`: its front and width), in ranks of `abreast` at a horse's room where the floor lets them, each put by
        /// `place(index, x, z)` and then marked held on `side` (`held(index, side)`: the source's `fighter.wing = { held: true, side }`, on
        /// whatever the riders are). Over plain riders as muster.js:278 drawUp calls it (B6d, from Content: no horse, 0 by 0; its riders'
        /// marks are never read, so it may pass no `held`).
        /// </summary>
        public static void PlaceWings(Tables t, int riders, double sign, WingsOrder order, double footFront, double footWidth, Arena arena, Action<int, double, double> place,
            double horseLength = 0, double horseWidth = 0, Action<int, double> held = null)
        {
            // `{ ...WINGS, ...order.wings }`
            AI.WingsTable table = t.Formation.Wings;
            double wingSpacing = order.Spacing ?? table.Spacing;
            double wingOut = order.Out ?? table.Out;
            double wingAbreast = order.Abreast ?? table.Abreast;
            double wingRankBack = order.RankBack ?? table.RankBack;
            double wingBack = order.Back ?? table.Back;
            double room = arena.HalfZ - 1.2;
            double deepest = arena.HalfX - 1;
            Func<double, WingLaid> laidOut = (scale) =>
            {
                double spacingAt = Js.Max(wingSpacing * scale, horseWidth);
                double edgeAt = footWidth / 2 + wingOut * scale;
                return new WingLaid { Scale = scale, Spacing = spacingAt, Edge = edgeAt, Abreast = Js.Max(1, Js.Min(wingAbreast, Math.Floor((room - edgeAt) / spacingAt) + 1)) };
            };
            WingLaid close = laidOut(1);
            double horseScale = t.Config.Spacing.Horse;
            WingLaid[] tries = { laidOut(horseScale), laidOut((horseScale + 1) / 2) };
            WingLaid laid = null;
            for (int i = 0; i < tries.Length && laid == null; i++) if (tries[i].Abreast >= close.Abreast) laid = tries[i];
            laid = laid ?? close;
            double scaleUsed = laid.Scale;
            double spacing = laid.Spacing;
            double edge = laid.Edge;
            double abreast = laid.Abreast;
            double rankBack = Js.Max(wingRankBack * scaleUsed, horseLength);
            // One wing on the flank `side` names, or half and half.
            bool both = order.Side == null;
            Func<int, double> sideOf = (index) => both ? (index % 2 == 0 ? 1 : -1) : order.Side.Value;
            Func<int, double> nthOf = (index) => both ? Math.Floor(index / 2.0) : index;
            Func<double, double> ranks = (side) =>
            {
                double count = 0;
                for (int index = 0; index < riders; index++) if (sideOf(index) == side) count += 1;
                return Math.Ceiling(count / abreast);
            };
            Func<double, double> along = (side) => ranks(side) > 1 ? Js.Max(horseLength, Js.Min(rankBack, (deepest - footFront) / (ranks(side) - 1))) : rankBack;
            Func<double, double> first = (side) => Js.Min(footFront + wingBack, deepest - (ranks(side) - 1) * along(side));
            for (int index = 0; index < riders; index++)
            {
                double side = sideOf(index);
                double nth = nthOf(index);
                double across = Js.Min(room, edge + (nth % abreast) * spacing) * side;
                double back = first(side) + Math.Floor(nth / abreast) * along(side);
                place(index, sign * Js.Min(deepest, back), across);
                held?.Invoke(index, side);
            }
        }

        /// <summary>
        /// rearGeneral(fighters, me, order, arena, riding) (physics.js:2670): a side's general SIDE_GENERAL.behind m behind its rearmost man (its
        /// wings aside), across from its middle; where the floor ends before that, he changes places with the man of his arm nearest the spot.
        /// Not on a side smaller than WORLD.standard.minSide, nor one drawn up by a `layout`.
        /// </summary>
        private static void RearGeneral(Tables t, MemoTables memo, List<Fighter> fighters, Fighter me, SideOrder order, Arena arena)
        {
            SideGeneralTable sideGeneral = t.SideGeneral;
            List<Fighter> team = OfCorner(fighters, me.Corner);
            if (team.Count < t.Config.World.Standard.MinSide || order?.Layout != null) return;
            var others = new List<Fighter>();
            for (int i = 0; i < team.Count; i++) if (team[i] != me) others.Add(team[i]);
            var body = new List<Fighter>();
            for (int i = 0; i < others.Count; i++) if (others[i].Wing == null) body.Add(others[i]);
            List<Fighter> men = body.Count != 0 ? body : others;
            var enemies = new List<Fighter>();
            for (int i = 0; i < fighters.Count; i++) if (fighters[i].Corner != me.Corner) enemies.Add(fighters[i]);
            if (men.Count == 0) return;
            double[] middle = MeanRoot(men);
            double[] ahead = me.Corner == "red" ? new double[] { 1, 0 } : new double[] { -1, 0 };
            double[] theirs = enemies.Count != 0 && order?.Facing != "ahead" ? MeanRoot(enemies) : new[] { middle[0] + ahead[0], middle[1] + ahead[1] };
            double length = Js.Or(JsMath.Hypot(theirs[0] - middle[0], theirs[1] - middle[1]), 1);
            double[] forward = { (theirs[0] - middle[0]) / length, (theirs[1] - middle[1]) / length };
            double rear = double.PositiveInfinity;
            for (int i = 0; i < men.Count; i++) rear = Js.Min(rear, (men[i].Root[0] - middle[0]) * forward[0] + (men[i].Root[1] - middle[1]) * forward[1]);
            bool riding = Riding(t, memo, me.Body.Inputs);
            double back = rear - sideGeneral.Behind - (riding ? sideGeneral.Mounted : 0);
            double[] spot = { middle[0] + forward[0] * back, middle[1] + forward[1] * back };
            // (A horse a length in from the floor's edge, as the wings stand.)
            double edge = riding ? 1.2 : 0.4;
            double[] room = { arena.HalfX - edge, arena.HalfZ - edge };
            double[] inside = { Js.Max(-room[0], Js.Min(room[0], spot[0])), Js.Max(-room[1], Js.Min(room[1], spot[1])) };
            Wing wing = me.Wing;
            me.Wing = null;
            me.JsSetUndefined("wing");
            double clear = rear - ((inside[0] - middle[0]) * forward[0] + (inside[1] - middle[1]) * forward[1]);
            if (clear >= sideGeneral.Least + (riding ? sideGeneral.Mounted : 0))
            {
                Fighters.PlaceFighter(me, inside[0], inside[1]);
                return;
            }
            // (No room behind his men: the man of his arm nearest the spot gives him his place and takes the general's.)
            var arm = new List<Fighter>();
            for (int i = 0; i < men.Count; i++) if (Riding(t, memo, men[i].Body.Inputs) == riding) arm.Add(men[i]);
            if (arm.Count == 0)
            {
                Fighters.PlaceFighter(me, inside[0], inside[1]);
                return;
            }
            Fighter partner = arm[0];
            for (int i = 1; i < arm.Count; i++)
            {
                if (JsMath.Hypot(arm[i].Root[0] - spot[0], arm[i].Root[1] - spot[1]) < JsMath.Hypot(partner.Root[0] - spot[0], partner.Root[1] - spot[1])) partner = arm[i];
            }
            double[] mine = { me.Root[0], me.Root[1] };
            double[] theirsAt = { partner.Root[0], partner.Root[1] };
            Fighters.PlaceFighter(me, theirsAt[0], theirsAt[1]);
            Fighters.PlaceFighter(partner, mine[0], mine[1]);
            SetWing(partner, wing);
        }

        /// <summary>rearGeneral's `mean(list)`: the roots' sums of x / n and z / n, as one reduce (each term divided before it is added).</summary>
        private static double[] MeanRoot(List<Fighter> list)
        {
            double[] sum = { 0, 0 };
            for (int i = 0; i < list.Count; i++) sum = new[] { sum[0] + list[i].Root[0] / list.Count, sum[1] + list[i].Root[1] / list.Count };
            return sum;
        }

        /// <summary>`fighter.wing = wing` (undefined where it is).</summary>
        private static void SetWing(Fighter fighter, Wing wing)
        {
            fighter.Wing = wing;
            if (wing == null) fighter.JsSetUndefined("wing");
            else fighter.JsSet("wing");
        }

        /// <summary>
        /// centreGeneral(fighters, general, order, riding) (physics.js:2645): the man played, where he is not his side's general, changes places
        /// with the man of his arm (the horse, the shot or the foot) nearest its middle. Not on a side too small, nor one drawn up by a `layout`.
        /// </summary>
        private static void CentreGeneral(Tables t, MemoTables memo, List<Fighter> fighters, WorldGeneral general, SideOrder order)
        {
            List<Fighter> team = OfCorner(fighters, general.Corner);
            int at = (int)general.Index;
            Fighter me = at >= 0 && at < team.Count && at == general.Index ? team[at] : null;
            if (me == null || team.Count < t.Config.World.Standard.MinSide || order?.Layout != null) return;
            Func<Fighter, string> armOf = (fighter) => Riding(t, memo, fighter.Body.Inputs) ? "horse" : MissileTroop(Arms.StyleOf(t, fighter.Style)) ? "shot" : "foot";
            var arm = new List<Fighter>();
            for (int i = 0; i < team.Count; i++) if (armOf(team[i]) == armOf(me)) arm.Add(team[i]);
            double[] middle = { 0, 0 };
            for (int i = 0; i < arm.Count; i++) // js-for-of (the arm in order)
            {
                middle[0] += arm[i].Root[0] / arm.Count;
                middle[1] += arm[i].Root[1] / arm.Count;
            }
            Fighter centre = arm[0];
            for (int i = 1; i < arm.Count; i++)
            {
                if (JsMath.Hypot(arm[i].Root[0] - middle[0], arm[i].Root[1] - middle[1]) < JsMath.Hypot(centre.Root[0] - middle[0], centre.Root[1] - middle[1])) centre = arm[i];
            }
            if (centre == me) return;
            double[] mine = { me.Root[0], me.Root[1] };
            double[] theirs = { centre.Root[0], centre.Root[1] };
            Fighters.PlaceFighter(me, theirs[0], theirs[1]);
            Fighters.PlaceFighter(centre, mine[0], mine[1]);
            Wing meWing = me.Wing;
            Wing centreWing = centre.Wing;
            SetWing(me, centreWing);
            SetWing(centre, meWing);
        }

        /// <summary>
        /// raiseStandards(fighters, random, inputsOf) (physics.js:2719): each side of WORLD.standard.minSide or more has a leader (sidegeneral.js),
        /// who bears his faction's standard where it has one: in his hands in place of his weapon (armFighter, no shield), or worn on his back
        /// (`worn`, or a shooter leading men who mostly shoot).
        /// (Unity, 12-25: a commander had the pole in his own hands and no weapon. On a side of <see cref="BearerFrom"/> men or more a man beside him bears it,
        /// his guard for the fight, and the commander keeps his arms. The rally, the heart and the fear of its fall go with the flag, as they did. A smaller side's leader bears it himself.
        /// `generals`: the general of each side whose flag another bears.)
        /// </summary>
        private static OrderedMap<string, Standard> RaiseStandards(Tables t, MemoTables memo, WorldOptions options, List<Fighter> fighters, List<WorldEntry> sides, Rng random, Fighter played, out OrderedMap<string, double> generals)
        {
            generals = null;
            CfgWorldStandard rule = t.Config.World.Standard;
            var standards = new OrderedMap<string, Standard>(true);
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                List<Fighter> team = OfCorner(fighters, corner);
                if (team.Count < rule.MinSide) continue;
                var inputs = new List<BodyInputs>(team.Count);
                for (int i = 0; i < team.Count; i++) inputs.Add(sides[team[i].Id].Inputs);
                Fighter leader = team[DefaultGeneralIndex(options, inputs)];
                standards[corner] = new Standard { Leader = leader.Id };
            }
            // Each flag in its own colour where both sides have one and they differ; else each side's banner, or its corner's.
            var colours = new OrderedMap<string, string>();
            // (Object.entries(standards): its keys as set, red before blue.)
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                if (standards.TryGetValue(corner, out Standard made)) colours[corner] = StandardOf(t, memo, fighters[(int)made.Leader])?.Colour;
            }
            string red = colours.TryGetValue("red", out string r) ? r : null;
            string blue = colours.TryGetValue("blue", out string b) ? b : null;
            bool ownColours = !string.IsNullOrEmpty(red) && !string.IsNullOrEmpty(blue) && red != blue;
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                if (!standards.TryGetValue(corner, out Standard entry)) continue;
                Fighter leader = fighters[(int)entry.Leader];
                FactionStandard standard = StandardOf(t, memo, leader);
                BodyInputs inputs = leader.Body.Inputs;
                // (An army's own flag, by the colour of its cloth: the content knows it.)
                string flag = inputs.StandardColour == null ? null : options.FlagKind?.Invoke(inputs.StandardColour);
                string kind = flag ?? standard?.Weapon;
                string colour = inputs.StandardColour ?? inputs.Outfit?.Banner ?? (ownColours ? colours[corner] : null) ?? (corner == "red" ? rule.Colours.Red : corner == "blue" ? rule.Colours.Blue : null);
                entry.Kind = kind;
                entry.Colour = colour;
                if (kind == null) continue;
                // A shooter leading men who mostly shoot fights as they do: his bow kept in his hands, the standard worn up his back.
                double shootersInTeam = 0;
                double teamCount = 0;
                for (int k = 0; k < fighters.Count; k++)
                {
                    Fighter fighter = fighters[k];
                    if (fighter.Corner != corner || fighter == leader) continue;
                    teamCount += 1;
                    if (MissileTroop(Arms.StyleOf(t, fighter.Style))) shootersInTeam += 1;
                }
                bool shootersLed = MissileTroop(Arms.StyleOf(t, leader.Style)) && shootersInTeam > rule.Shooters * teamCount;
                // (Where the man played commands in his stead, ArmGenerals gives the bearer to him.)
                Fighter general = leader;
                Fighter bearer = flag != null || standard.Worn != true ? BearerBy(t, memo, fighters, general, played) : null;
                if (bearer != null)
                {
                    generals ??= new OrderedMap<string, double>(true);
                    generals[corner] = general.Id;
                    entry.Leader = bearer.Id;
                    bearer.GuardOf = general.Id;
                    bearer.GuardIndex = BearerPlace;
                    // (Two horses side by side want more room than two men.)
                    if (Riding(t, memo, general.Body.Inputs) || Riding(t, memo, bearer.Body.Inputs)) bearer.GuardRing = 3.2;
                    bearer.Wing = null;
                    bearer.JsSetUndefined("wing");
                    leader = bearer;
                }
                else if ((flag == null && standard.Worn == true) || shootersLed)
                {
                    leader.WornStandard = new WornStandard { Kind = kind, Colour = colour };
                    leader.JsSet("wornStandard");
                    continue;
                }
                if (leader.Weapon != null)
                {
                    HandSharesResult shares = Weapons.HandShares(leader.Weapon.Spec);
                    double mass = leader.Weapon.Spec.Mass ?? double.NaN;
                    Arms.AddParticleMass(leader, Fighters.ParticleIndex(t, leader.Weapon.Main + "Hand"), -mass * shares.Main);
                    if (shares.Off != 0) Arms.AddParticleMass(leader, Fighters.ParticleIndex(t, leader.Weapon.Off + "Hand"), -mass * shares.Off);
                    leader.Weapon = null;
                    leader.JsSet("weapon");
                }
                // (Two blades: the short one put away; the standard takes both hands.)
                if (leader.OffWeapon != null)
                {
                    Arms.AddParticleMass(leader, Fighters.ParticleIndex(t, leader.OffWeapon.Main + "Hand"), -(leader.OffWeapon.Spec.Mass ?? double.NaN));
                    leader.OffWeapon = null;
                    leader.JsSet("offWeapon");
                }
                // (Both hands on the staff: his shield put by.)
                if (bearer != null && leader.Shield != null)
                {
                    Arms.AddParticleMass(leader, P.LHand, -leader.Shield.Spec.Mass * 0.6);
                    Arms.AddParticleMass(leader, P.LElbow, -leader.Shield.Spec.Mass * 0.4);
                    leader.Shield = null;
                    leader.JsSet("shield");
                }
                Arms.ArmFighter(t, memo, leader, kind, random, shield: false);
                leader.Weapon.Colour = colour;
                leader.Weapon.JsSet("colour");
            }
            return standards;
        }

        /// <summary>From how many men a side has a flag bearer: that a general has a guard (battlegeneral.js: one in ten).</summary>
        private const int BearerFrom = 10;
        /// <summary>His place round the general, by BATTLE_GENERAL.slots: at the front and one side of him, where he and his flag are seen.</summary>
        internal const double BearerPlace = 4;

        /// <summary>
        /// Who bears the flag beside his general: the nearest man of his side who fights hand to hand on foot (mounted, for a general on horseback, where there is one), of his own people before another, not one of the men his battle
        /// names (they do not have their side's flag: ArmyThemes.Flagged) and not the man played; null: nobody, on a small side.
        /// </summary>
        private static Fighter BearerBy(Tables t, MemoTables memo, List<Fighter> fighters, Fighter general, Fighter played)
        {
            string faction = Outfits.FactionOf(t, memo, general.Body.Inputs);
            Fighter best = null;
            double nearest = double.PositiveInfinity;
            int men = 0;
            bool riding = general.Body.Inputs.Mounted == true;
            for (int i = 0; i < fighters.Count; i++)
            {
                Fighter man = fighters[i];
                if (man.Corner != general.Corner) continue;
                men++;
                if (man == general || man == played || man.Body.Inputs.Leads == true) continue;
                double apart = JsMath.Hypot(man.Root[0] - general.Root[0], man.Root[1] - general.Root[1]);
                if (MissileTroop(Arms.StyleOf(t, man.Style))) apart += 1000;
                if ((man.Body.Inputs.Mounted == true) != riding) apart += 500;
                if (general.Body.Inputs.StandardColour != null && man.Body.Inputs.StandardColour != general.Body.Inputs.StandardColour) apart += 800;
                if (faction != Outfits.FactionOf(t, memo, man.Body.Inputs)) apart += 100;
                if (man.Shield != null) apart += 3;
                if (apart < nearest) { nearest = apart; best = man; }
            }
            return men >= BearerFrom ? best : null;
        }

        /// <summary>`FACTIONS[factionOf(fighter.body.inputs)]?.standard`.</summary>
        private static FactionStandard StandardOf(Tables t, MemoTables memo, Fighter fighter)
        {
            string faction = Outfits.FactionOf(t, memo, fighter.Body.Inputs);
            return faction != null && t.Outfits.Factions.TryGetValue(faction, out FactionSpec spec) ? spec?.Standard : null;
        }

        /// <summary>wornProps(fighter) (physics.js:2184): the headgear props his inputs ask for that his outfit allows, worn on his head.</summary>
        internal static void WornProps(Tables t, MemoTables memo, Fighter fighter, List<Prop> into)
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

        /// <summary>
        /// formation.js:161 formUp(world, leaderOf, orders): every side with DRILL.minMembers drilled men (by his kit's `drill`, or the side's
        /// order's) forms up: the anchor at its leader (createWorld's: the man who bears its standard; else the drilled man nearest its middle),
        /// facing the enemy; each drilled man's slot his offset from it.
        /// </summary>
        private static void FormUp(World world, OrderedMap<string, Standard> standards, OrderedMap<string, SideOrder> orders)
        {
            world.Formations = new OrderedMap<string, Formation>(true);
            for (int c = 0; c < 2; c++)
            {
                string corner = Sides()[c];
                Drill sideDrill = OrderOf(orders, corner)?.Drill;
                var members = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner == corner && (fighter.Body.Gear.Drill != null || sideDrill != null) && fighter.Mount == null) members.Add(fighter);
                }
                if (members.Count < world.Tables.Formation.Drill.MinMembers) continue;
                var enemies = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner != corner) enemies.Add(world.Fighters[i]);
                if (enemies.Count == 0) continue;
                double[] middle = MeanAt(members);
                double[] theirs = MeanAt(enemies);
                // A line drawn up facing straight down the field (`facing: 'ahead'`) faces that way; else toward the enemy.
                double[] toward = OrderOf(orders, corner)?.Facing == "ahead" ? new double[] { corner == "red" ? 1 : -1, 0 } : new[] { theirs[0] - middle[0], theirs[1] - middle[1] };
                double length = Js.Or(JsMath.Hypot(toward[0], toward[1]), 1);
                double[] forward = { toward[0] / length, toward[1] / length };
                double[] left = { -forward[1], forward[0] };
                Fighter leader = standards.TryGetValue(corner, out Standard standard) ? world.Fighters[(int)(world.Generals != null && world.Generals.TryGetValue(corner, out General led) ? led.Id.Value : standard.Leader)] : null;
                if (leader == null || (leader.Body.Gear.Drill == null && sideDrill == null))
                {
                    leader = members[0];
                    for (int i = 1; i < members.Count; i++)
                    {
                        double[] here = FormationAt(members[i]);
                        double[] best = FormationAt(leader);
                        if (JsMath.Hypot(here[0] - middle[0], here[1] - middle[1]) < JsMath.Hypot(best[0] - middle[0], best[1] - middle[1])) leader = members[i];
                    }
                }
                double[] anchor = FormationAt(leader);
                for (int i = 0; i < members.Count; i++) // js-for-of (the members in order)
                {
                    Fighter fighter = members[i];
                    double[] at = FormationAt(fighter);
                    double[] offset = { at[0] - anchor[0], at[1] - anchor[1] };
                    fighter.Slot = new Slot { Ahead = offset[0] * forward[0] + offset[1] * forward[1], Across = offset[0] * left[0] + offset[1] * left[1] };
                    fighter.JsSet("slot");
                    fighter.Formation = corner;
                    fighter.JsSet("formation");
                    // (Who bears the flag beside a leader who stands in the ranks stands in them too: his place there is his place beside him, in every order the ranks keep. In Battle Mode he is
                    // his general's own man and out of the ranks, as the guards are: BattleGeneralFns.ArmGenerals.)
                    if (fighter.GuardOf != null) { fighter.GuardOf = null; fighter.GuardIndex = null; }
                }
                // (Its hand-to-hand men's front, as drawn up: where its gunners fall in once their swords are out.)
                double? handFront = null;
                for (int i = 0; i < members.Count; i++) if (!Shoots(members[i])) handFront = Js.Max(handFront ?? double.NegativeInfinity, members[i].Slot.Ahead);
                var memberIds = new double[members.Count];
                for (int i = 0; i < members.Count; i++) memberIds[i] = members[i].Id;
                world.Formations[corner] = new Formation
                {
                    Anchor = anchor, Forward = forward, Left = left, Leader = leader.Id, Drill = SpreadDrill(leader.Body.Gear.Drill, sideDrill), Members = memberIds, Review = 0,
                    HandFront = handFront,
                };
            }
        }

        /// <summary>formation.js `at(fighter)`: his pelvis on the floor, [x, z].</summary>
        private static double[] FormationAt(Fighter fighter) => new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };

        /// <summary>formUp's `mean(list)`: the pelvises' sums of x / n and z / n, as one reduce (each term divided before it is added).</summary>
        private static double[] MeanAt(List<Fighter> list)
        {
            double[] sum = { 0, 0 };
            for (int i = 0; i < list.Count; i++) sum = new[] { sum[0] + FormationAt(list[i])[0] / list.Count, sum[1] + FormationAt(list[i])[1] / list.Count };
            return sum;
        }

        /// <summary>formation.js:322 shoots(fighter): his weapon in hand shoots (a bow or gun), not a thrown one.</summary>
        private static bool Shoots(Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held) return false;
            return (weapon.Spec.Shot != null || weapon.Spec.Ranged != null) && weapon.Spec.Shot?.Thrown != true;
        }

        /// <summary>
        /// formUp's drill `{ ...drillOf(leader), ...sideDrill }` (drillOf: his kit's drill, else the side's): the kit's keys in its order, then the
        /// side's new ones; each the side's where it has the key. A new object, its key order logged.
        /// </summary>
        private static Drill SpreadDrill(OutfitDrill kit, Drill side)
        {
            var drill = new Drill();
            var keys = new List<string>();
            var undefinedKeys = new List<string>();
            if (kit != null)
            {
                for (int i = 0; i < kit.Keys.Count; i++)
                {
                    string key = kit.Keys[i];
                    keys.Add(key);
                    if (kit.IsUndefined(key)) undefinedKeys.Add(key);
                    switch (key)
                    {
                        case "advance": drill.Advance = kit.Advance; break;
                        case "charge": drill.Charge = kit.Charge; break;
                        case "testudo": drill.Testudo = kit.Testudo; break;
                        default: throw new InvalidOperationException("formUp: a kit's drill key no Drill field binds: " + key);
                    }
                }
            }
            // (With no kit drill, drillOf(leader) is the side's: spread twice, as once.)
            if (side != null) SpreadInto(drill, side, keys, undefinedKeys);
            var log = (IJsKeyLogged)drill;
            log.JsKeysFrom();
            for (int i = 0; i < keys.Count; i++)
            {
                if (undefinedKeys.Contains(keys[i])) log.JsSetUndefined(keys[i]);
                else log.JsSet(keys[i]);
            }
            return drill;
        }

        /// <summary>One spread `...side` into <paramref name="drill"/>: each of its keys in its order, its value over what was there.</summary>
        private static void SpreadInto(Drill drill, Drill side, List<string> keys, List<string> undefinedKeys)
        {
            JsKeyLog own = ((IJsKeyLogged)side).KeyLog;
            if (own == null) throw new InvalidOperationException("formUp: a side's drill with no key log (its keys' order is the spread's)");
            for (int i = 0; i < own.Count; i++)
            {
                string key = own.KeyAt(i);
                if (!keys.Contains(key)) keys.Add(key);
                undefinedKeys.Remove(key);
                if (own.UndefinedAt(i)) undefinedKeys.Add(key);
                switch (key)
                {
                    case "advance": drill.Advance = side.Advance; break;
                    case "charge": drill.Charge = side.Charge; break;
                    case "testudo": drill.Testudo = side.Testudo; break;
                    case "square": drill.Square = side.Square; break;
                    case "squad": drill.Squad = side.Squad; break;
                    case "holdFire": drill.HoldFire = side.HoldFire; break;
                    case "atWill": drill.AtWill = side.AtWill; break;
                    default: throw new InvalidOperationException("formUp: a side's drill key no Drill field binds: " + key);
                }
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

    /// <summary>sidegeneral.js:14 SIDE_GENERAL: where a side's general stands (rearGeneral), in the source's values.</summary>
    public sealed class SideGeneralTable
    {
        /// <summary>m behind the side's rearmost man.</summary>
        public readonly double Behind = 3;
        /// <summary>m more for a rider (a horse's length).</summary>
        public readonly double Mounted = 1;
        /// <summary>m behind his rear rank at the least (a horse's `mounted` more), else he changes places.</summary>
        public readonly double Least = 1;
    }
}
