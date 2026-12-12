// src/lastgate.js (slice B3-LG), line for line: a run of Last Stand Squad on a world. createLastGate (:400), lastGateArena (:450), the run's own
// functions over the world (:487-657 lgLiveRebels, lgCountAwake, lgWakeRebel, lgSleepRebel, lgDrive, lgRelease, lgNearestOf, lgGuardOf,
// lgGateThreat, lgRideHome, lgWalkHome, lgReadEvents), the stream (:663 lgStream), the step (:678 stepLastGate), the Formation order (:765
// lgHoldFormation), drainLastGate (:782) and lastGateResult (:796). The tables are LastGateTables (gen-lastgate.mjs), the pure functions of
// them LastGateFns; the men are LastGateFoes'. The run's state is the world's `lastGate` (Engine World.Fields.g.cs LastGate, the census'
// shape): its Maps keyed by fighter ids (JsValue numbers), `over` and each news item a record (OrderedMap<string, JsValue>), as the codec
// holds an object the census saw untyped.
// The run's own stream (`random`, :403 seededRandom(seed * 7919 + 17)) is a closure in the source, which the world does not hold (a JS
// snapshot cannot hold it either: simsnapshot.js writes `{ f: 1 }`). Here each run's stream is kept by the LastGateRun that made it, by the
// run's object (a ConditionalWeakTable: an instance's, never a static); stepping a run another instance made throws (LastGatePending.cs,
// needs/b3-lg.md: an Engine member of LastGate is its home).
// No DOM here, as in the source: the page's view (lastgateview.js) is U-LG's.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    /// <summary>lastgate.js:796 lastGateResult(world): what a run came to.</summary>
    public sealed class LastGateResult
    {
        /// <summary>`hero`: the level's key.</summary>
        public string Hero;
        public double Seconds;
        public double Kills;
        /// <summary>`heroKills` (a result made elsewhere, as the board's tests make them, may lack it: null).</summary>
        public double? HeroKills;
        public double? SquadKills;
        public double Pressure;
        /// <summary>`toughest`: a ladder rung's key, or null (none came).</summary>
        public string Toughest;
        /// <summary>`how`: 'fallen', 'overrun', or null (the run goes on).</summary>
        public string How;
        public double? Squad;
        public double? Companions;
    }

    /// <summary>lastgate.js:782 drainLastGate's `{ rebuilds, news }`.</summary>
    public sealed class LastGateDrained
    {
        public List<JsValue> Rebuilds;
        public List<JsValue> News;
    }

    public sealed class LastGateRun
    {
        private readonly Tables _t;
        private readonly LastGateTables _lg;
        private readonly LastGateFoes _foes;
        private readonly WorldContent _content;
        private readonly ConditionalWeakTable<LastGate, Rng> _streams = new ConditionalWeakTable<LastGate, Rng>();

        /// <param name="foes">the levels' men (over the run's Tables, LastGateTables and the cast)</param>
        /// <param name="content">what createWorld reads of the content (a place's lie, the kit level)</param>
        public LastGateRun(LastGateFoes foes, WorldContent content)
        {
            _foes = foes;
            _t = foes.Tables;
            _lg = foes.Lg;
            _content = content;
        }

        public LastGateFoes Foes => _foes;
        public LastGateTables Lg => _lg;
        private LastGateTable G => _lg.LastGate;

        // ---- lastgate.js:400 createLastGate -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// createLastGate(mode, { companions, men, places, seed }) (lastgate.js:400): the world (the hero id 0, his men, then the foes' pool, all
        /// dormant) with its run in `world.lastGate`. `men` the squad's comrades (inputs, cloned), or, with none given, `companions` (0-5) of the
        /// level's own; `places` [x, z] for the hero and each man in order (an entry null or not all finite: his default place).
        /// </summary>
        public World CreateLastGate(string mode, double companions = double.NaN, IReadOnlyList<BodyInputs> men = null, IReadOnlyList<double[]> places = null, double seed = 1)
        {
            if (double.IsNaN(companions)) companions = G.CompanionsMax;
            string key = _foes.ModeKey(mode);
            LastGateMode spec = LastGateFns.LgMode(_lg, key);
            Rng random = Rng.Seeded(seed * 7919 + 17);
            var squad = new List<BodyInputs>();
            if (men != null) for (int i = 0; i < men.Count; i++) squad.Add(BodyInputsClone.Of(men[i]));
            else
            {
                // (Array.from's length: ToLength, so NaN is none and a fraction is cut.)
                double length = Js.Max(0, Js.Min(G.CompanionsMax, companions));
                int count = double.IsNaN(length) ? 0 : (int)System.Math.Floor(length);
                for (int index = 0; index < count; index++) squad.Add(_foes.Companion(key, random, index));
            }
            var defenders = new List<BodyInputs> { Bodies.NormaliseInputs(_t, _foes.Hero(key)) };
            for (int i = 0; i < squad.Count; i++) defenders.Add(Bodies.NormaliseInputs(_t, squad[i]));
            // The pool, each slot a man of the ladder's first rung; woken, he is made afresh as the pressure's rung (lgWakeRebel).
            string first = spec.Ladder.Rungs[0];
            var entries = new List<WorldEntry>();
            for (int i = 0; i < defenders.Count; i++) entries.Add(new WorldEntry { Inputs = defenders[i], Corner = "red" });
            var foes = new List<BodyInputs>();
            for (int i = 0; i < G.Pool; i++) foes.Add(_foes.Enemy(key, random, first));
            for (int i = 0; i < foes.Count; i++) entries.Add(new WorldEntry { Inputs = foes[i], Corner = "blue" });
            World world = Hacs.Sim.Engine.Sim.CreateWorld(_t, entries, _content.Given(new WorldOptions
            {
                Seed = Js.ToUint32(seed),
                Arena = LastGateArena(),
                Rules = new Rules { NoStandards = true },
            }));
            // (The Mongol's `endlessAmmo`, which his inputs cannot hold yet: LastGatePending.cs.)
            if (_foes.HeroKeepsAmmo(key)) LastGatePending.KeepAmmo(world.Fighters[0]);
            bool heroRides = world.Fighters[0].Mount != null;
            List<double[]> fallback = LastGateFns.LastGateDefaultPlaces(_lg, squad.Count, heroRides);
            var posts = new OrderedMap<double, double[]>();
            for (int index = 0; index < world.Fighters.Count; index++)
            {
                Fighter fighter = world.Fighters[index];
                if (fighter.Corner != "red") continue;
                double[] given = places != null && index < places.Count ? places[index] : null;
                double[] post = given != null && AllFinite(given) ? LastGateFns.IntoLastGateZone(_lg, given) : fallback[index];
                posts[fighter.Id] = post;
                Fighters.PlaceOnFloor(fighter, post[0], post[1], 0, 0);
                if (fighter.Mount != null) Hacs.Sim.Physics.Mounted.PlaceMounted(world, fighter, post[0], post[1], 0);
            }
            // The places the Formation order sends the squad back to (command.js).
            // (`{ red: Object.fromEntries([...posts].map(([id, post]) => [id, post.slice()])) }`: objects, keyed by the ids as strings.)
            var red = new OrderedMap<string, double[]>(jsObjectKeys: true);
            foreach (KeyValuePair<double, double[]> entry in posts) red[Js.NumberToString(entry.Key)] = (double[])entry.Value.Clone(); // js-for-of ([...posts]: read only)
            world.FormPlaces = new OrderedMap<string, OrderedMap<string, double[]>>(jsObjectKeys: true) { ["red"] = red };
            var pool = new List<Pool>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == "blue") pool.Add(new Pool { Id = world.Fighters[i].Id });
            for (int index = 0; index < pool.Count; index++)
            {
                Fighter fighter = world.Fighters[(int)pool[index].Id];
                fighter.Dormant = true;
                fighter.JsSet("dormant");
                Fighters.PlaceOnFloor(fighter, G.Spawn.ParkX, ((index % 12) - 5.5) * 1.4, 0, System.Math.PI);
            }
            var run = new LastGate
            {
                Mode = key, Hero = key, HeroId = 0, Companions = squad.Count, Squad = defenders.Count,
                Time = 0,
                // The pressure now, how many foes have walked out of the mist so far, and how many are on their feet.
                Pressure = 1, Woken = 0, FoesUp = 0,
                Over = JsValue.Null,
                Kills = new Kills { Hero = 0, Squad = 0, Total = 0 },
                Pool = pool, Posts = posts, RandomValue = JsFunction.Held,
                NextWake = 0, EventCursor = 0,
                LastHitBy = new OrderedMap<JsValue, JsValue>(), DownAt = new OrderedMap<JsValue, JsValue>(), Drive = new OrderedMap<JsValue, JsValue>(),
                // The most men and foes on their feet at once, and the highest rung of the ladder that has walked out (-1: none yet).
                Peak = new Peak { Awake = 0, Rebels = 0, Rung = -1 },
                // For the page: fighters whose bodies were made new, and what to tell the player.
                Rebuilds = new List<JsValue>(), News = new List<JsValue>(),
            };
            _streams.Add(run, random);
            world.LastGate = run;
            world.JsSet("lastGate");
            LgCountAwake(world);
            return world;
        }

        /// <summary>`given.every(Number.isFinite)`.</summary>
        private static bool AllFinite(double[] given)
        {
            for (int i = 0; i < given.Length; i++) if (double.IsNaN(given[i]) || double.IsInfinity(given[i])) return false;
            return true;
        }

        /// <summary>The run's own stream (`run.random`).</summary>
        private Rng StreamOf(LastGate run) => _streams.TryGetValue(run, out Rng stream) ? stream : throw LastGatePending.NoStream();

        // ---- lastgate.js:450 lastGateArena ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// lastGateArena() (lastgate.js:450): the floor with its works: the gate's stone wall across it (open at the gateway), woods closing the
        /// field in on either hand, the puddles, and the gatehouse (drawn only). A rider's field (`ride`): before the wall, between the woods.
        /// </summary>
        public Arena LastGateArena()
        {
            double halfX = G.Arena.HalfX;
            double halfZ = G.Arena.HalfZ;
            LastGateGate gate = G.Gate;
            var arena = new Arena();
            arena.JsKeysFrom();
            arena.HalfX = halfX;
            arena.JsSet("halfX");
            arena.HalfZ = halfZ;
            arena.JsSet("halfZ");
            arena.Ride = new ArenaRide { X = new[] { gate.X, halfX }, Z = new[] { -(halfZ - 0.3), halfZ - 0.3 }, Edge = 3 };
            arena.JsSet("ride");
            var walls = new List<WorksWall>
            {
                new WorksWall
                {
                    Points = new List<double[]> { new[] { gate.X, -halfZ - 0.5 }, new[] { gate.X, halfZ + 0.5 } }, Height = gate.WallHeight, Kind = "stone",
                    Gaps = new List<double[]> { new[] { halfZ + 0.5 - gate.HalfWidth, halfZ + 0.5 + gate.HalfWidth } },
                },
            };
            double[] signs = { 1, -1 };
            for (int i = 0; i < signs.Length; i++)
                walls.Add(new WorksWall { Points = new List<double[]> { new[] { gate.X + 0.5, signs[i] * (halfZ - 0.3) }, new[] { halfX + 6, signs[i] * (halfZ - 0.3) } }, Height = 6, Kind = "wood" });
            var soft = new List<Soft>();
            LastGatePuddleGround ground = G.PuddleGround;
            double[][] puddles = G.Puddles;
            for (int i = 0; i < puddles.Length; i++)
            {
                double x = puddles[i][0], z = puddles[i][1], rx = puddles[i][2], rz = puddles[i][3];
                // `{ ...LAST_GATE.puddleGround, x, z, shape, murk, bare, surface, edge }`
                var puddle = new Soft();
                puddle.JsKeysFrom();
                puddle.Depth = ground.Depth;
                puddle.JsSet("depth");
                puddle.Firm = ground.Firm;
                puddle.JsSet("firm");
                puddle.Viscosity = ground.Viscosity;
                puddle.JsSet("viscosity");
                puddle.Footing = ground.Footing;
                puddle.JsSet("footing");
                puddle.Water = ground.Water;
                puddle.JsSet("water");
                puddle.X = new[] { x - rx, x + rx };
                puddle.JsSet("x");
                puddle.Z = new[] { z - rz, z + rz };
                puddle.JsSet("z");
                puddle.Shape = "ellipse";
                puddle.JsSet("shape");
                puddle.Murk = "puddle";
                puddle.JsSet("murk");
                puddle.Bare = true;
                puddle.JsSet("bare");
                puddle.Surface = "mud";
                puddle.JsSet("surface");
                puddle.Edge = Js.Min(rx, rz) * 0.5;
                puddle.JsSet("edge");
                soft.Add(puddle);
            }
            arena.Works = new Works
            {
                Walls = walls, Soft = soft,
                // Drawn only (worksview.js): the gatehouse's towers either side of the gateway, its arch and its doors standing open.
                Gatehouse = new Gatehouse { X = gate.X, HalfWidth = gate.HalfWidth, Height = gate.TowerHeight, Wall = gate.WallHeight },
            };
            arena.JsSet("works");
            return arena;
        }

        // ---- the run's own functions (lastgate.js:487-657) ---------------------------------------------------------------------------------

        /// <summary>:487 lgLiveRebels: foes awake and not down for good.</summary>
        private static List<Fighter> LgLiveRebels(World world)
        {
            var live = new List<Fighter>();
            List<Pool> pool = world.LastGate.Pool;
            for (int i = 0; i < pool.Count; i++)
            {
                Fighter fighter = world.Fighters[(int)pool[i].Id];
                if (fighter.Dormant != true && fighter.State != "out") live.Add(fighter);
            }
            return live;
        }

        /// <summary>:494 lgCountAwake: the men and foes on their feet (the peaks kept), and `world.awake`, the men awake for the fight's tier.</summary>
        private static void LgCountAwake(World world)
        {
            double awake = 0;
            double rebels = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Dormant == true || fighter.State == "out") continue;
                awake += 1;
                if (fighter.Corner == "blue") rebels += 1;
            }
            // (physics.js counts only the men awake for the fight's tier, as in a level.)
            double notDormant = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Dormant != true) notDormant += 1;
            world.Awake = notDormant;
            world.JsSet("awake");
            LastGate run = world.LastGate;
            run.Peak.Awake = Js.Max(run.Peak.Awake, awake);
            run.Peak.Rebels = Js.Max(run.Peak.Rebels, rebels);
            run.FoesUp = rebels;
        }

        /// <summary>
        /// :512 lgWakeRebel(world, kind, x): a dormant slot of the pool woken just inside the mist as a fresh man of this kind (trained to the
        /// pressure's skill, where the level sets one); returns him, or null if the pool is spent.
        /// </summary>
        private Fighter LgWakeRebel(World world, string kind)
        {
            double x = G.Spawn.X;
            LastGate run = world.LastGate;
            Rng random = StreamOf(run);
            Pool slot = null;
            for (int i = 0; i < run.Pool.Count; i++)
                if (world.Fighters[(int)run.Pool[i].Id].Dormant == true)
                {
                    slot = run.Pool[i];
                    break;
                }
            if (slot == null) return null;
            Fighter fighter = world.Fighters[(int)slot.Id];
            double z = (random.Next() * 2 - 1) * G.Spawn.Spread;
            double pressure = run.Pressure;
            double? skill = LastGateFns.LastGateStreamValue(_lg, run.Mode, "skill", pressure);
            BodyInputs man = _foes.Enemy(run.Mode, random, kind);
            BodyInputs inputs = skill == null ? man : _foes.Cast.With(man, ("skill", skill.Value));
            Revive.ReviveFighter(world, fighter, inputs, new[] { x + random.Next() * 2, 0, z }, System.Math.PI, Revive.ShieldChoice.AsStyled);
            fighter.Dormant = null;
            fighter.JsSetUndefined("dormant");
            JsValue id = JsValue.Of(fighter.Id);
            run.LastHitBy.Remove(id);
            run.DownAt.Remove(id);
            // `{ pace: ... * (0.85 + 0.3 * random()), running: random() < ... }`, drawn in that order.
            double pace = (LastGateFns.LastGateStreamValue(_lg, run.Mode, "pace", pressure) ?? double.NaN) * (0.85 + 0.3 * random.Next());
            bool running = random.Next() < (LastGateFns.LastGateStreamValue(_lg, run.Mode, "run", pressure) ?? double.NaN);
            run.Drive[id] = JsValue.OfObject(Way(pace, running));
            LgDrive(world, fighter, null);
            run.Rebuilds.Add(id);
            return fighter;
        }

        /// <summary>A drive's `{ pace, running }`.</summary>
        private static OrderedMap<string, JsValue> Way(double pace, bool running) =>
            new OrderedMap<string, JsValue>(jsObjectKeys: true) { ["pace"] = JsValue.Of(pace), ["running"] = JsValue.Of(running) };

        /// <summary>:533 lgSleepRebel: a foe put to sleep (cleared from the field): not simulated, thought for or drawn.</summary>
        private static void LgSleepRebel(Fighter fighter)
        {
            fighter.Dormant = true;
            fighter.JsSet("dormant");
            fighter.Driven = false;
            fighter.JsSet("driven");
            fighter.Walking = false;
            fighter.JsSet("walking");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.JsSet("move");
            fighter.Running = false;
            fighter.JsSet("running");
        }

        /// <summary>:543 lgDrive(world, fighter, toward): walked at a man of the squad (`toward`, [x, z]), or, with none, at the gate.</summary>
        private void LgDrive(World world, Fighter fighter, double[] toward)
        {
            LastGate run = world.LastGate;
            double pace;
            bool running;
            if (run.Drive.TryGetValue(JsValue.Of(fighter.Id), out JsValue held) && !held.IsNullish)
            {
                var way = (OrderedMap<string, JsValue>)held.Object;
                pace = way["pace"].Number;
                running = way["running"].Bool;
            }
            else
            {
                pace = LastGateFns.LastGateStreamValue(_lg, run.Mode, "pace", 1) ?? double.NaN;
                running = false;
            }
            fighter.Driven = true;
            fighter.JsSet("driven");
            fighter.Walking = true;
            fighter.JsSet("walking");
            fighter.GoTo = toward != null ? new[] { toward[0], 0, toward[1] } : new[] { G.Gate.X + 1, 0, 0 };
            fighter.JsSet("goTo");
            fighter.Move = pace;
            fighter.JsSet("move");
            fighter.Running = running;
            fighter.JsSet("running");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
        }

        /// <summary>:555 lgRelease: the fight AI has him (an enemy near).</summary>
        private static void LgRelease(Fighter fighter)
        {
            if (fighter.Driven != true) return;
            fighter.Driven = false;
            fighter.JsSet("driven");
            fighter.Walking = false;
            fighter.JsSet("walking");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.JsSet("move");
            fighter.Running = false;
            fighter.JsSet("running");
        }

        /// <summary>:565 lgNearestOf(men, at): the nearest of `men` to a point, and how far (null and Infinity for none).</summary>
        private static (Fighter Man, double Distance) LgNearestOf(List<Fighter> men, double[] at)
        {
            Fighter best = null;
            double distance = double.PositiveInfinity;
            for (int i = 0; i < men.Count; i++)
            {
                double d = LastGateFns.LgApart(LastGateFns.LgAt(men[i]), at);
                if (d < distance)
                {
                    best = men[i];
                    distance = d;
                }
            }
            return (best, distance);
        }

        /// <summary>:579 lgGuardOf: how far from his place a man goes out to a foe: a rider further (his run-up), a bow or a gun as far as he can see to hit.</summary>
        private double LgGuardOf(Fighter fighter)
        {
            Weapon weapon = fighter.Weapon;
            if (_foes.Ranged(fighter.Style) && weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true) return G.ShootGuard;
            return fighter.Mount != null ? G.RideGuard : G.Guard;
        }

        /// <summary>
        /// :591 lgGateThreat: the foe a rider rides at: the one nearest the squad's line by the gate (`across` more for every metre he is out beyond
        /// the gateway's side), those within `room` left to his men on foot; kept while he is up unless another is `switch` m nearer. Null if none.
        /// </summary>
        private Fighter LgGateThreat(World world, Fighter fighter, List<Fighter> foes)
        {
            LastGateGate gate = G.Gate;
            LastGateThreat spec = G.Threat;
            double Far(Fighter foe)
            {
                double[] at = LastGateFns.LgHips(foe);
                return (at[0] - gate.X) + spec.Across * Js.Max(0, System.Math.Abs(at[1]) - gate.HalfWidth);
            }
            Fighter best = null;
            double least = double.PositiveInfinity;
            for (int i = 0; i < foes.Count; i++)
            {
                double d = Far(foes[i]);
                // (Those already at the gate are his men's: a horse has no run-up against the wall.)
                if (d < spec.Room) continue;
                if (d < least)
                {
                    best = foes[i];
                    least = d;
                }
            }
            // `fighter.focus === undefined ? null : world.fighters[fighter.focus]` (an id off the list: undefined).
            Fighter kept = fighter.Focus == null ? null : FighterAt(world, fighter.Focus.Value);
            if (kept != null && foes.Contains(kept) && Far(kept) >= spec.Room && Far(kept) - least < spec.Switch) return kept;
            return best;
        }

        private static Fighter FighterAt(World world, double id) =>
            id >= 0 && id < world.Fighters.Count && id == System.Math.Floor(id) ? world.Fighters[(int)id] : null;

        /// <summary>:615 lgRideHome: a rider kept at his post by the reins: walked back to it at a trot, then stood facing the mist.</summary>
        private void LgRideHome(World world, Fighter fighter, double[] post)
        {
            Horse horse = fighter.Mount;
            fighter.Driven = true;
            fighter.JsSet("driven");
            fighter.Walking = false;
            fighter.JsSet("walking");
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            fighter.Move = 0;
            fighter.JsSet("move");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = false;
            fighter.JsSet("running");
            double dx = post[0] - horse.At[0];
            double dz = post[1] - horse.At[1];
            double far = JsMath.Hypot(dx, dz);
            horse.GoalAt = world.Time;
            horse.JsSet("goalAt");
            horse.Goal = far > G.RideHome.Within ? new Goal { Heading = JsMath.Atan2(-dz, dx), Speed = Js.Min(horse.Paces.Trot, far) } : new Goal { Heading = 0, Speed = 0 };
            horse.JsSet("goal");
        }

        /// <summary>:631 lgWalkHome(fighter, post, running = false): a man on foot walked (or run) back to his place; there, on guard facing the mist.</summary>
        private void LgWalkHome(Fighter fighter, double[] post, bool running = false)
        {
            fighter.Driven = true;
            fighter.JsSet("driven");
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            if (LastGateFns.LgApart(LastGateFns.LgHips(fighter), post) > G.Home)
            {
                fighter.Walking = true;
                fighter.JsSet("walking");
                fighter.GoTo = new[] { post[0], 0, post[1] };
                fighter.JsSet("goTo");
                fighter.Move = running ? 1 : 0.8;
                fighter.JsSet("move");
                fighter.Running = running;
                fighter.JsSet("running");
            }
            else
            {
                fighter.Walking = false;
                fighter.JsSet("walking");
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                fighter.Move = 0;
                fighter.JsSet("move");
                fighter.Running = false;
                fighter.JsSet("running");
            }
        }

        /// <summary>:648 lgReadEvents: who struck each foe last (the events since the last look), to credit his fall to.</summary>
        private static void LgReadEvents(World world)
        {
            LastGate run = world.LastGate;
            List<SimEvent> events = world.Events;
            for (; run.EventCursor < events.Count; run.EventCursor += 1)
            {
                SimEvent ev = events[(int)run.EventCursor];
                double? struckId = ev.Fighter ?? ev.Defender;
                Fighter struck = struckId == null ? null : FighterAt(world, struckId.Value);
                Fighter by = ev.Attacker == null ? null : FighterAt(world, ev.Attacker.Value);
                if (struck != null && by != null && struck.Corner == "blue" && by.Corner == "red" && ev.Attacker != struck.Id) run.LastHitBy[JsValue.Of(struck.Id)] = JsValue.Of(by.Id);
            }
        }

        // ---- lastgate.js:663 lgStream, :678 stepLastGate ---------------------------------------------------------------------------------------

        /// <summary>
        /// :663 lgStream: the pressure from the time lasted; past the opening moment, while fewer foes are on their feet than the pressure's
        /// `alive`, the next walks out of the mist every `every` s, of the kind the pressure's climb gives.
        /// </summary>
        private void LgStream(World world, int live)
        {
            LastGate run = world.LastGate;
            run.Pressure = LastGateFns.LastGatePressure(_lg, run.Time);
            if (run.Time < G.Opening || live >= LastGateFns.LastGateAlive(_lg, run.Mode, run.Pressure) || run.Time < run.NextWake) return;
            string kind = LastGateFns.LastGateRebelKind(_lg, run.Pressure, StreamOf(run).Next(), run.Mode);
            if (LgWakeRebel(world, kind) == null) return;
            run.Woken += 1;
            run.NextWake = run.Time + (LastGateFns.LastGateStreamValue(_lg, run.Mode, "every", run.Pressure) ?? double.NaN);
            run.Peak.Rung = Js.Max(run.Peak.Rung, System.Array.IndexOf(LastGateFns.LgMode(_lg, run.Mode).Ladder.Rungs, kind));
        }

        /// <summary>
        /// stepLastGate(world, dt, { playerId }) (lastgate.js:678): one step of the run, before the AI thinks. `playerId`: the man played (his own
        /// control, never steered), or null. A world with no run: nothing.
        /// </summary>
        public void StepLastGate(World world, double dt, double? playerId = null)
        {
            LastGate run = world.LastGate;
            if (run == null) return;
            LgReadEvents(world);
            var defenders = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == "red") defenders.Add(world.Fighters[i]);
            var standing = new List<Fighter>();
            for (int i = 0; i < defenders.Count; i++) if (IntentFns.InFight(defenders[i]) && defenders[i].State == "up") standing.Add(defenders[i]);
            // The fallen: credited (the hero's own, the squad's), and cleared after a while.
            for (int i = 0; i < run.Pool.Count; i++)
            {
                Fighter fighter = world.Fighters[(int)run.Pool[i].Id];
                if (fighter.Dormant == true) continue;
                JsValue id = JsValue.Of(fighter.Id);
                if (fighter.State == "out" && !run.DownAt.ContainsKey(id))
                {
                    run.DownAt[id] = JsValue.Of(run.Time);
                    if (run.Over.IsNullish)
                    {
                        run.Kills.Total += 1;
                        if (run.LastHitBy.TryGetValue(id, out JsValue by) && by == JsValue.Of(run.HeroId)) run.Kills.Hero += 1;
                        else run.Kills.Squad += 1;
                    }
                    LgRelease(fighter);
                }
            }
            if (run.Over.IsNullish)
            {
                run.Time += dt;
                Fighter hero = world.Fighters[(int)run.HeroId];
                if (hero.State == "out" || hero.Fled == true) run.Over = Over("fallen", run.Time);
                else
                {
                    bool any = false;
                    for (int i = 0; i < defenders.Count && !any; i++) any = IntentFns.InFight(defenders[i]);
                    if (!any) run.Over = Over("overrun", run.Time);
                }
                if (!run.Over.IsNullish) run.News.Add(JsValue.OfObject(new OrderedMap<string, JsValue>(jsObjectKeys: true) { ["kind"] = JsValue.Of("over"), ["how"] = OverField(run, "how") }));
                else LgStream(world, LgLiveRebels(world).Count);
            }
            // Cleared: the long fallen, and (the pool short) the longest fallen sooner.
            int live = LgLiveRebels(world).Count;
            bool shortOfMen = true;
            for (int i = 0; i < run.Pool.Count && shortOfMen; i++) if (world.Fighters[(int)run.Pool[i].Id].Dormant == true) shortOfMen = false;
            Fighter oldest = null;
            double oldestAt = double.NaN;
            // (`for (const [id, at] of run.downAt)`: nothing in the walk adds or deletes; `run.downAt.get(oldest.id)` is the oldest's at, held.)
            for (int slot = 0; slot < run.DownAt.Slots; slot++)
            {
                if (!run.DownAt.TryAt(slot, out JsValue id, out JsValue when)) continue;
                Fighter fighter = world.Fighters[(int)id.Number];
                if (fighter.Dormant == true) continue;
                double at = when.Number;
                if (run.Time - at >= G.ClearAfter) LgSleepRebel(fighter);
                else if (shortOfMen && run.Time - at >= G.ClearSoonest && (oldest == null || at < oldestAt))
                {
                    oldest = fighter;
                    oldestAt = at;
                }
            }
            if (oldest != null && live < LastGateFns.LastGateAlive(_lg, run.Mode, run.Pressure)) LgSleepRebel(oldest);
            // The foes: at the nearest of the squad on foot (a rider is not chased round the field: he rides at them), or at the man in their way.
            var onFoot = new List<Fighter>();
            for (int i = 0; i < standing.Count; i++) if (standing[i].Mount == null) onFoot.Add(standing[i]);
            for (int i = 0; i < run.Pool.Count; i++)
            {
                Fighter fighter = world.Fighters[(int)run.Pool[i].Id];
                if (fighter.Dormant == true || fighter.State == "out") continue;
                if (fighter.State != "up")
                {
                    LgRelease(fighter);
                    continue;
                }
                double[] at = LastGateFns.LgHips(fighter);
                double distance = LgNearestOf(standing, at).Distance;
                Fighter man = LgNearestOf(onFoot.Count > 0 ? onFoot : standing, at).Man;
                if (distance < G.Engage) LgRelease(fighter);
                else if (fighter.Driven == true || distance > G.Release) LgDrive(world, fighter, man != null ? LastGateFns.LgAt(man) : null);
            }
            // The squad: at their places while no foe is near them and no order of the player's stands; under the Formation order, back to them
            // and held there.
            var rebels = new List<Fighter>();
            for (int i = 0; i < run.Pool.Count; i++)
            {
                Fighter fighter = world.Fighters[(int)run.Pool[i].Id];
                if (fighter.Dormant != true && fighter.State == "up") rebels.Add(fighter);
            }
            Command command = world.Commands != null && world.Commands.TryGetValue("red", out Command red) ? red : null;
            for (int i = 0; i < defenders.Count; i++)
            {
                Fighter fighter = defenders[i];
                bool ordered = command != null && command.By != fighter.Id;
                if (fighter.Id == playerId || fighter.State != "up" || fighter.Panicked == true || (ordered && command.Kind != "form"))
                {
                    if (fighter.Id != playerId && fighter.Driven == true) LgRelease(fighter);
                    continue;
                }
                double[] post = run.Posts.TryGetValue(fighter.Id, out double[] own) ? own : null;
                if (ordered)
                {
                    LgHoldFormation(world, fighter, post, rebels);
                    continue;
                }
                double near = LgNearestOf(rebels, post).Distance;
                // A rider (not the player's own) rides at the foe nearest to the squad's line, not merely the nearest to him (LAST_GATE.threat).
                fighter.Focus = fighter.Mount != null ? LgGateThreat(world, fighter, rebels)?.Id : null;
                if (fighter.Focus == null) fighter.JsSetUndefined("focus");
                else fighter.JsSet("focus");
                if (near < LgGuardOf(fighter))
                {
                    LgRelease(fighter);
                    continue;
                }
                if (fighter.Mount != null) LgRideHome(world, fighter, post);
                else LgWalkHome(fighter, post);
            }
            LgCountAwake(world);
        }

        /// <summary>
        /// :765 lgHoldFormation: the Formation order for one man: near his place with a foe within reach, he fights (the AI, which the order keeps
        /// at his place: command.js); otherwise back to it, at a run from afar, and there he stands facing the mist. A rider: back to his post.
        /// </summary>
        private void LgHoldFormation(World world, Fighter fighter, double[] post, List<Fighter> rebels)
        {
            LastGateForm spec = G.Form;
            if (fighter.Mount != null)
            {
                fighter.Focus = null;
                fighter.JsSetUndefined("focus");
                LgRideHome(world, fighter, post);
                return;
            }
            double away = LastGateFns.LgApart(LastGateFns.LgHips(fighter), post);
            double near = LgNearestOf(rebels, LastGateFns.LgHips(fighter)).Distance;
            if (away < spec.Leash && near < spec.Reach)
            {
                LgRelease(fighter);
                return;
            }
            LgWalkHome(fighter, post, away > spec.RunFrom);
        }

        /// <summary>`{ how, time }`: the run's end.</summary>
        private static JsValue Over(string how, double time) =>
            JsValue.OfObject(new OrderedMap<string, JsValue>(jsObjectKeys: true) { ["how"] = JsValue.Of(how), ["time"] = JsValue.Of(time) });

        /// <summary>`run.over?.[key]`: undefined where the run goes on.</summary>
        private static JsValue OverField(LastGate run, string key) =>
            run.Over.Kind == JsKind.Object && ((OrderedMap<string, JsValue>)run.Over.Object).TryGetValue(key, out JsValue value) ? value : JsValue.Undefined;

        // ---- lastgate.js:782 drainLastGate, :796 lastGateResult -------------------------------------------------------------------------------

        /// <summary>drainLastGate(world) (lastgate.js:782): the page's share of the run's news and rebuilt men since it last asked.</summary>
        public static LastGateDrained DrainLastGate(World world)
        {
            LastGate run = world.LastGate;
            if (run == null) return new LastGateDrained { Rebuilds = new List<JsValue>(), News = new List<JsValue>() };
            var drained = new LastGateDrained { Rebuilds = run.Rebuilds, News = run.News };
            run.Rebuilds = new List<JsValue>();
            run.News = new List<JsValue>();
            return drained;
        }

        /// <summary>
        /// lastGateResult(world) (lastgate.js:796): the level, how long the squad lasted (whole seconds), its kills (all, the hero's, the rest of the
        /// squad's), the pressure it stood at the end (to a tenth), the toughest kind of foe that came at it (null: none came), how it ended (null:
        /// it goes on), and the squad's size.
        /// </summary>
        public LastGateResult LastGateResult(World world)
        {
            LastGate run = world.LastGate;
            JsValue overTime = OverField(run, "time");
            double seconds = overTime.Kind == JsKind.Number ? overTime.Number : run.Time;
            string[] rungs = LastGateFns.LgMode(_lg, run.Mode).Ladder.Rungs;
            double rung = run.Peak.Rung;
            JsValue how = OverField(run, "how");
            return new LastGateResult
            {
                Hero = run.Mode, Seconds = Js.Round(seconds),
                Kills = run.Kills.Total, HeroKills = run.Kills.Hero, SquadKills = run.Kills.Squad,
                Pressure = Js.Round(LastGateFns.LastGatePressure(_lg, seconds) * 10) / 10,
                Toughest = rung >= 0 && rung < rungs.Length && rung == System.Math.Floor(rung) ? rungs[(int)rung] : null,
                How = how.Kind == JsKind.String ? how.Text : null,
                Squad = run.Squad, Companions = run.Companions,
            };
        }
    }
}
