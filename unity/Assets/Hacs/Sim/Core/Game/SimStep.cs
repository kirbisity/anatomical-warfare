// src/sim.js:108-335, the played step (slice B1b), line for line: a step's command (newCommand), walk mode (WALK_KEYS, walkAbout, walkMode),
// the command applied and every man thought for (thinkStep), one step (stepSim), and the player's actions between steps (SIM_ACTIONS,
// applyAction). What a flagship duel cannot reach throws NotPortedException where the source reaches it, with its owner: level mode's stage and
// levelThink (b3), a story scene's hook (the page's: story), the Last Gate (its own slice), and level mode's item, interact and respawn (b3).
// A side's orders (order, fire, finalCharge, group: command.js) are B5r's CommandFns, clearOrders B1b's; conclude is BattleEnd's
// concludeBattle. A big battle's detail share is Content's DetailLoadModel over the world's own detailLoad (B-CEN). The page's `hooks` (main.js:1094
// BOUT_HOOKS) are a SimHooks of optional calls, as the source's object of optional functions: the training yard's partner and its step, and
// the movement keys' signal (the tutorial's), each absent unless given (B-CEN).
using System;
using System.Collections.Generic;
using Hacs.Game.Control;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    /// <summary>`command.stick` (sim.js:122): the movement keys held, the camera's floor axes, Shift held, the run's throttle.</summary>
    public sealed class SimStick
    {
        public List<string> Keys = new List<string>();
        /// <summary>`axes.ahead`, `axes.right`: the camera's floor axes [x, z].</summary>
        public double[] Ahead;
        public double[] Right;
        public bool Running;
        public double Throttle;
    }

    /// <summary>`command.walk` (sim.js:124): walk mode's keys held (WALK_KEYS), the camera's look on the floor [x, z], Shift held.</summary>
    public sealed class SimWalk
    {
        public List<string> Keys = new List<string>();
        public double[] Look;
        public bool Running;
        /// <summary>
        /// (Unity's own, 12-25; null in every battle's keys and every recording: nothing changes there.) A stick's throw while he walks: the way it points on the
        /// floor [x, z], taken where no walk key is held, and the pace (m/s) it asks, which his own easy walk is held down to (a stick pushed half way, the quiet step).
        /// </summary>
        public double[] Stick;
        public double? Pace;
    }

    /// <summary>sim.js:126 newCommand()'s object: what a step takes from outside.</summary>
    public sealed class SimCommand
    {
        public string Mode;
        public int? Player;
        public bool Autopilot;
        public View View;
        /// <summary>`detailShare`: null is undefined (the simulation's own share).</summary>
        public double? DetailShare;
        /// <summary>(lane pace) The pace level the step is taken at (Content/Detail/PaceTables.cs): 0, the simulation as it is; read only in a large battle.</summary>
        public int Pace;
        public List<double> Held = new List<double>();
        public string StandStill = "";
        public bool Scene;
        public SimStick Stick;
        public SimWalk Walk;
    }

    /// <summary>
    /// sim.js:192 thinkStep's `hooks` (main.js:1094 BOUT_HOOKS): the page's own modes inside a step, each an optional call (null: the source's
    /// absent key, `hooks = {}`). `YardPartner(world)` the training yard's partner (or null), `YardStep(world, partner)` his step (the tutorial
    /// says when he swings), `Moved()` the movement keys steered the man played (the tutorial's signal). A story scene's `scene(world)` is the
    /// story's (sim.js:271, on hold) and not here.
    /// </summary>
    public sealed class SimHooks
    {
        public Func<World, Fighter> YardPartner;
        public Action<World, Fighter> YardStep;
        public Action Moved;
        /// <summary>A stage's own thinking, once a step before the fight AI's (Host/StageGame.cs: the story module's). Absent in every battle.</summary>
        public Action<World, double> Stage;
    }

    /// <summary>One of the player's actions (sim.js SIM_ACTIONS): plain data, its kind and the keys its kind reads.</summary>
    public sealed class SimAction
    {
        public string Kind;
        public int Fighter;
        public string Move;
        public string Zone;
        public bool On;
        /// <summary>`order`: the order's kind (command.js COMMAND_ORDERS).</summary>
        public string Order;
        /// <summary>`order`: the way a charge goes ([x, z]), or null (undefined: giveOrder's default).</summary>
        public double[] Dir;
        /// <summary>`order`: where a shape is drawn up ([x, z]; Unity only: the player pressed the ground), or null: about the man who gives it, as the page.</summary>
        public double[] At;
        /// <summary>`order`: the arm it goes to (undefined: giveOrder's default 'all').</summary>
        public string Group = "all";
        /// <summary>`fire`: Hold fire (true) or Fire at will (`Boolean(hold)`).</summary>
        public bool Hold;
        /// <summary>`group`: +1 or -1 through the arms (a number), or null where `StepKey` names one.</summary>
        public double? StepBy;
        /// <summary>`group`: a key of COMMAND_GROUPS (a string step), or null.</summary>
        public string StepKey;

        /// <summary>
        /// An action as the page sends it (plain JSON): its kind's keys read (B5r: an order's `order`, `dir` and `group`, a fire order's `hold`, a
        /// group's `step`); a key no kind reads throws.
        /// </summary>
        public static SimAction Read(DataNode v)
        {
            var action = new SimAction();
            foreach (KeyValuePair<string, DataNode> member in v.Members) // js-for-of
            {
                DataNode x = member.Value;
                switch (member.Key)
                {
                    case "kind": action.Kind = x.Text(); break;
                    case "fighter": action.Fighter = x.Int(); break;
                    case "move": action.Move = x.Text(); break;
                    case "zone": action.Zone = x.Text(); break;
                    case "on": action.On = x.Bool(); break;
                    case "order": action.Order = x.IsNull ? null : x.Text(); break;
                    case "dir":
                        if (x.IsNull) action.Dir = null;
                        else
                        {
                            action.Dir = new double[x.Items.Count];
                            for (int i = 0; i < x.Items.Count; i++) action.Dir[i] = x.Items[i].Number();
                        }
                        break;
                    case "at":
                        if (x.IsNull) action.At = null;
                        else action.At = new[] { x.Items[0].Number(), x.Items[1].Number() };
                        break;
                    case "group": action.Group = x.IsNull ? null : x.Text(); break;
                    case "hold": action.Hold = x.IsBool ? x.Bool() : !x.IsNull && (x.IsNumber ? x.Number() != 0 && !double.IsNaN(x.Number()) : x.Text().Length > 0); break;
                    case "step":
                        if (x.IsNumber) action.StepBy = x.Number();
                        else if (x.IsString) action.StepKey = x.Text();
                        break;
                    default: throw new FormatException("an action's " + member.Key + " (" + (v.Has("kind") ? v["kind"].Text() : "?") + "): a key no action reads");
                }
            }
            return action;
        }
    }

    public static class SimStep
    {
        /// <summary>sim.js:49 SIM_STEP: the step's seconds.</summary>
        public const double Step = 1.0 / 60;

        // ---- sim.js:126 newCommand ----------------------------------------------------------------------------------------------------------

        public static SimCommand NewCommand() => new SimCommand();

        /// <summary>Every man thought for and nobody played (ai.js thinkAll): for a driver that steps the world itself, such as the viewer's
        /// unit sheets and their tests, which reach the simulation through the game layer, not the AI.</summary>
        public static void ThinkAll(AiData ai, World world, double dt, OrderedSet<double> still) => Hacs.Sim.AI.Think.ThinkAll(ai, world, dt, still);

        // ---- sim.js:131 WALK_KEYS -----------------------------------------------------------------------------------------------------------

        /// <summary>WALK_KEYS[key]: walk mode's keys as [ahead, left] on the screen; null for any other key.</summary>
        public static double[] WalkKey(string key)
        {
            switch (key)
            {
                case "w": case "arrowup": return new double[] { 1, 0 };
                case "s": case "arrowdown": return new double[] { -1, 0 };
                case "a": case "arrowleft": return new double[] { 0, 1 };
                case "d": case "arrowright": return new double[] { 0, -1 };
                default: return null;
            }
        }

        // ---- sim.js:134 walkAbout -----------------------------------------------------------------------------------------------------------

        /// <summary>Steer the walking player: the held directions, taken from where the camera looks (`walk.look`); facing the way he goes.</summary>
        public static void WalkAbout(World world, Fighter fighter, SimWalk walk)
        {
            if (fighter.Walking != true) return;
            double[] look = walk.Look;
            double length = JsMath.Hypot(look[0], look[1]);
            // A camera straight overhead (or not yet placed) gives no heading: then his own facing does.
            double[] ahead = length > 1e-3 ? new[] { look[0] / length, look[1] / length } : new[] { JsMath.Cos(fighter.Yaw), -JsMath.Sin(fighter.Yaw) };
            // Left of the camera's view on the floor.
            double[] left = { ahead[1], -ahead[0] };
            double along = 0;
            double across = 0;
            foreach (string key in walk.Keys) // js-for-of
            {
                double[] pair = WalkKey(key) ?? new double[] { 0, 0 };
                along += pair[0];
                across += pair[1];
            }
            double[] pelvis = { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] };
            fighter.Strafe = 0;
            // Walking about a story place (main.js enterStoryRoam), he stands and walks at ease (story/scenes/stage.js easeFor): world.roam has
            // no field of World (census: no story place is ported), so never here.
            const bool atEase = false;
            double[] thrown = along == 0 && across == 0 ? walk.Stick : null;
            if (along == 0 && across == 0 && thrown == null)
            {
                // Standing: keep the way he faces.
                fighter.Move = 0;
                fighter.WalkSpeed = null;
                fighter.GoTo = new[] { pelvis[0] + JsMath.Cos(fighter.Yaw) * 3, 0, pelvis[1] - JsMath.Sin(fighter.Yaw) * 3 };
                return;
            }
            double[] way = thrown ?? new[] { ahead[0] * along + left[0] * across, ahead[1] * along + left[1] * across };
            double size = JsMath.Hypot(way[0], way[1]);
            // Opposite keys held together cancel out: he stands.
            if (size < 1e-6)
            {
                fighter.Move = 0;
                return;
            }
            if (atEase) throw new NotPortedException("sim.js:164 easeFor (story/scenes/stage.js, b3)");
            fighter.GoTo = new[] { pelvis[0] + (way[0] / size) * 3, 0, pelvis[1] + (way[1] / size) * 3 };
            fighter.Move = 1;
            fighter.Running = walk.Running && fighter.Crawling != true;
            fighter.RunMode = fighter.Running;
            // (Walking, his own easy walk: physics/gait.js preferredWalk.)
            fighter.WalkSpeed = fighter.Running == true || fighter.Crawling == true ? (double?)null : GaitFns.PreferredWalk(world, fighter);
            if (fighter.WalkSpeed != null && walk.Pace is double asked && asked < fighter.WalkSpeed.Value) fighter.WalkSpeed = asked;
        }

        // ---- sim.js:173 walkMode ------------------------------------------------------------------------------------------------------------

        /// <summary>Into walk mode, or back into the fight (the guard up, the footwork the style's).</summary>
        public static void WalkMode(World world, Fighter fighter, bool on)
        {
            fighter.Walking = on;
            if (on) return;
            // (Back on guard: the ease a story place's walk gave him is let go: world.roam has no field, so there is none.)
            fighter.GoTo = null;
            fighter.Move = 0;
            fighter.Running = false;
            fighter.RunMode = false;
            fighter.WalkSpeed = null;
        }

        // ---- sim.js:192 thinkStep -----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The command applied and every man thought for, for one step of `dt`: who is played and seen, the modes' holds, the AI, then the man
        /// played as his orders (`orders`, the player's control state, carried from step to step) or walk mode say. `hooks` the page's own modes
        /// (null: none, the source's `hooks = {}`).
        /// </summary>
        public static void ThinkStep(ControlPlay k, World world, SimCommand command, ControlOrders orders, double dt, SimHooks hooks = null)
        {
            // A big battle's detail share first (detailload.js): what the cost of its last steps, by the model, leaves it against its quality's
            // budget; or the share the page pins.
            if (command.DetailShare != null) { world.DetailShare = command.DetailShare; world.JsSet("detailShare"); }
            else if (TableDuelFns.TableOn(world)) world.DetailShare = k.Detail.WorldDetailShare(world, dt);   // (a number: the setter logs the key)
            // (lane pace) The pace the host keeps real time by (Host/PaceController.cs): a large battle's far men made cheaper; 0, and anything
            // smaller than a large battle, the simulation as it is.
            k.Detail.ApplyPace(world, TableDuelFns.TableOn(world) ? command.Pace : 0);
            // A level-mode stage (levelmode/stage.js updateStage, level.js levelThink).
            // (The web's own level mode is not ported; a stage whose game the host was handed thinks through its hook, Host/StageGame.cs.)
            if (world.Stage != null)
            {
                if (hooks?.Stage == null) throw new NotPortedException("sim.js:200 levelmode/stage.js updateStage and level.js levelThink (level mode: b3)");
                hooks.Stage(world, dt);
            }
            // The intro's legends stand in their guard: nobody to fight.
            if (command.Mode == "intro") return;
            Fighter played = command.Player == null ? null : (command.Player.Value >= 0 && command.Player.Value < world.Fighters.Count ? world.Fighters[command.Player.Value] : null);
            var players = new OrderedSet<double>();
            if (played != null) players.Add(played.Id);
            // The one you play is simulated in full however big the fight; the men you can see deciding are thought for in full.
            var keepFull = new OrderedSet<double>();
            foreach (double id in players) keepFull.Add(id); // js-for-of (sim.js:217 new Set(players): a copy, nothing written during it)
            world.KeepFull = keepFull;
            world.JsSet("keepFull");
            world.Perceiver = played != null ? played.Id : (double?)null;
            world.JsSet("perceiver");
            // (A large battle keeps the camera's view with nobody played too: tableduel.js watchPlace.)
            world.View = played != null || TableDuelFns.TableOn(world) ? command.View : null;
            world.JsSet("view");
            // The man played has the stamina overdraft (physics/overdraft.js); an AI fighter never does.
            foreach (Fighter fighter in world.Fighters) // js-for-of
                if ((fighter.Player == true) != players.Contains(fighter.Id)) fighter.Player = players.Contains(fighter.Id);
            // Standing still: no thinking at all (autopilot: the fight AI plays the player's man).
            var still = new OrderedSet<double>();
            if (!command.Autopilot) foreach (double id in players) still.Add(id); // js-for-of (sim.js:225 new Set(players): a copy)
            // A story scene's figures: held where the scene puts them, posed by it.
            foreach (double id in command.Held) still.Add(id); // js-for-of (sim.js:227, over command.held; it writes still)
            // Crawling (the sandbox's look at it): that side down on its knees, still in the fight; the player's man as he chooses.
            string crawlSide = command.StandStill.StartsWith("crawl:", StringComparison.Ordinal) ? command.StandStill.Substring(6) : null;
            foreach (Fighter fighter in world.Fighters) // js-for-of
            {
                if (players.Contains(fighter.Id)) continue;
                if (fighter.Corner == crawlSide && fighter.Crawling != true) ControlFns.PlayerCrawl(world, fighter, true);
                else if (fighter.Corner != crawlSide && fighter.CrawlChosen == true) ControlFns.PlayerCrawl(world, fighter, false);
            }
            if (command.StandStill.Length > 0 && crawlSide == null)
            {
                foreach (Fighter fighter in world.Fighters) // js-for-of
                {
                    if (fighter.Corner != command.StandStill || players.Contains(fighter.Id)) continue;
                    still.Add(fighter.Id);
                    world.KeepFull.Add(fighter.Id);
                    fighter.Move = 0;
                    fighter.Strafe = 0;
                    fighter.Running = false;
                    fighter.GoTo = null;
                    fighter.Defence = null;
                    fighter.Rush = null;
                }
            }
            // The training partner thinks nothing: he stands, and swings only when the tutorial says (the page's hooks).
            if (command.Mode == "tutorial")
            {
                Fighter partner = hooks?.YardPartner?.Invoke(world);
                if (partner != null)
                {
                    still.Add(partner.Id);
                    world.KeepFull.Add(partner.Id);
                    // (`hooks.yardStep(world, partner)`, called as it is: a partner given with no step is the source's TypeError.)
                    (hooks.YardStep ?? throw new InvalidOperationException("sim.js:256 TypeError: hooks.yardStep is not a function"))(world, partner);
                }
            }
            // Last Stand Squad (lastgate.js stepLastGate).
            if (world.LastGate != null) throw new NotPortedException("sim.js:260 lastgate.js stepLastGate (the Last Gate)");
            Hacs.Sim.AI.Think.ThinkAll(k.Ai, world, dt, still);
            if (played == null) return;
            // A story scene: he is the scene's (its hook poses him), not the player's.
            if (command.Scene) throw new NotPortedException("sim.js:271 a story scene's hook (the page's)");
            // Walking about (V), the keys steer him; otherwise he does as the orders say.
            if (played.Walking == true)
            {
                WalkAbout(world, played, command.Walk);
                // (Walking about, a jump asked for is still his: the orders are not carried out in walk mode.)
                if (orders.Jump)
                {
                    orders.Jump = false;
                    Feet.StartJump(world, played);
                }
            }
            else
            {
                // The movement keys: a stick, the way the camera looks. (Shift is a pedal: control.js keyThrottle.)
                // (`const { keys, axes, running, throttle } = command.stick`: a TypeError in the source when there is none.)
                SimStick stick = command.Stick ?? throw new InvalidOperationException("sim.js:287 TypeError: Cannot destructure property 'keys' of 'command.stick' as it is null");
                orders.KeyStick = ControlFns.KeyStick(k.C, stick.Keys, stick.Ahead, stick.Right, stick.Running, stick.Throttle);
                // (The movement keys steered him: the tutorial's signal, `hooks.moved?.()`.)
                if (orders.KeyStick != null) hooks?.Moved?.Invoke();
                ControlFns.DirectFighter(k, world, played, orders, dt);
            }
        }

        // ---- sim.js:296 stepSim -------------------------------------------------------------------------------------------------------------

        /// <summary>One step: the command (thinkStep, with the page's `hooks`), then the physics (physics.js step), SIM_STEP long.</summary>
        public static void StepSim(ControlPlay k, World world, SimCommand command, ControlOrders orders, IPhaseProbe probe = null, SimHooks hooks = null)
        {
            ThinkStep(k, world, command, orders, Step, hooks);
            Stepping.Step(world, Step, probe);
        }

        // ---- sim.js:308 SIM_ACTIONS, :331 applyAction ---------------------------------------------------------------------------------------

        /// <summary>Apply one of the player's actions to the world now; what its call returns (a bool, a verdict, or null).</summary>
        public static object ApplyAction(ControlPlay k, World world, SimAction action, ControlOrders orders)
        {
            switch (action.Kind)
            {
                // A defence or other move from a key (main.js command).
                case "perform": return IntentFns.Perform(world, world.Fighters[action.Fighter], action.Move);
                // A blow from a key, at a zone.
                case "swing": return ControlFns.SwingAt(k, world, world.Fighters[action.Fighter], orders, action.Move, action.Zone);
                // A defence from a key stops a run (control.js breakRun: the orders only).
                case "breakRun":
                    ControlFns.BreakRun(orders);
                    return null;
                // Down to crawl, or up (control.js toggleCrawl: refused while locked on).
                case "crawl": return ControlFns.ToggleCrawl(world, world.Fighters[action.Fighter], orders);
                // Walk mode on or off (V).
                case "walking":
                    WalkMode(world, world.Fighters[action.Fighter], action.On);
                    return null;
                // Every key let go (the window lost the focus): he stops.
                case "stop":
                    world.Fighters[action.Fighter].Move = 0;
                    return null;
                // An order to the side (command.js giveOrder: `dir` the way a charge goes, `group` the arm).
                case "order": return CommandFns.GiveOrder(k.Ai, world, world.Fighters[action.Fighter], action.Order, action.Dir, action.Group, action.At);
                // Hold fire, or fire at will (command.js giveFireOrder).
                case "fire": return CommandFns.GiveFireOrder(k.Ai, world, world.Fighters[action.Fighter], action.Hold);
                // The last charge, every man at the enemy, once a battle (command.js giveFinalCharge: its button).
                case "finalCharge": return CommandFns.GiveFinalCharge(k.Ai, world, world.Fighters[action.Fighter].Corner, world.Fighters[action.Fighter]);
                // The arm the orders go to (command.js chooseGroup).
                case "group": return CommandFns.ChooseGroup(k.Ai, world, world.Fighters[action.Fighter], action.StepBy, action.StepKey);
                // The man played takes the command his fallen general left (Unity only: BattleGeneralFns.Inherit).
                case "inherit": return BattleGeneralFns.Inherit(world, world.Fighters[action.Fighter]);
                // Orders given while playing taken back (watching again: command.js clearOrders, B1b's by the lead's ruling).
                case "clearOrders":
                    CommandFns.ClearOrders(world);
                    return null;
                // Level mode: a bandage or a tonic, the thing at hand, waking at the last rest (levelmode/level.js).
                case "item":
                case "interact":
                case "respawn":
                    throw new NotPortedException("sim.js:326 SIM_ACTIONS." + action.Kind + ": levelmode/level.js (level mode: b3)");
                // A battle's defeat made its verdict now (battleend.js concludeBattle: the Conclude button).
                case "conclude": return BattleEnd.ConcludeBattle(world);
                default: throw new InvalidOperationException("sim.js applyAction: no action '" + action.Kind + "'");
            }
        }
    }
}
