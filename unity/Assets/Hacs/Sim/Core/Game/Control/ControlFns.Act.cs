// src/control.js's defence, actions and the step (slice B1b), line for line: the evasion (evasionFor) and the guard (defend); the special
// actions (horseAction, holder, looseNearby, kitStandNear, contextAction, doAction, goClinch, goPickUp); crawling (playerCrawl, toggleCrawl,
// crawlReady, steepUnder); and directFighter, the man played as his orders say, each step. physics.js BLOCKS is the core's one table
// (Physics/Contacts.Blows.cs Contacts.Blocks, internal), read here.
// Census gaps (the world has no field, so the source's branch cannot be met in C#): world.roam (a story place).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game.Control
{
    /// <summary>control.js:1203 evasionFor's `{ name, side, from }`.</summary>
    public sealed class Evasion
    {
        public string Name;
        public double Side;
        public double? From;
    }

    public static partial class ControlFns
    {
        // ---- control.js:1203 evasionFor -----------------------------------------------------------------------------------------------------

        /// <summary>The evasion a tap of the guard makes: from the man striking at him (no block), else a slip or a step back.</summary>
        public static Evasion EvasionFor(AiData d, World world, Fighter fighter)
        {
            Tables t = world.Tables;
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            Fighter striker = null;
            foreach (Fighter other in world.Fighters) // js-for-of (find: the predicate writes nothing)
                if (other.Corner != fighter.Corner && other.Punch?.Target == fighter.Id)
                {
                    striker = other;
                    break;
                }
            if (striker != null)
            {
                DefenceChoice choice = AiFns.ChooseDefence(d, world, fighter, striker, style, striker.Punch, world.Rng);
                if (!Contacts.Blocks(choice.Name)) return new Evasion { Name = choice.Name, Side = choice.Side, From = striker.Id };
                var others = new List<string>();
                if (style.Defences != null)
                    foreach (KeyValuePair<string, double> entry in style.Defences) // js-for-of (Object.keys(...).filter: a copy)
                        if (!Contacts.Blocks(entry.Key) && t.Moves.Defences.ContainsKey(entry.Key)) others.Add(entry.Key);
                string name = others.Contains("slip") && striker.Punch.Zone == "head" ? "slip" : others.Contains("stepBack") ? "stepBack" : others.Count > 0 ? others[0] : "stepBack";
                return new Evasion { Name = name, Side = choice.Side, From = striker.Id };
            }
            bool slip = style?.Defences != null && style.Defences.TryGetValue("slip", out double slipWeight) && slipWeight != 0 && !double.IsNaN(slipWeight);
            string alone = slip && !(fighter.Weapon?.Held ?? false) ? "slip" : "stepBack";
            return new Evasion { Name = alone, Side = world.Rng.Next() < 0.5 ? 1 : -1, From = null };
        }

        // ---- control.js:1216 defend ---------------------------------------------------------------------------------------------------------

        /// <summary>The guard held (what it costs is physics.js's), the evasions asked for, and step out.</summary>
        private static void Defend(ControlPlay k, World world, Fighter fighter, ControlOrders orders)
        {
            if (fighter.State != "up") return;
            // (The port's own, duel-feel.) The guard pressed during a stroke of his own is not lost. Still in its wind-up, the stroke is given up
            // for it (nothing of him is yet thrown into the blow; what it cost him is spent); past it, the guard is owed and comes up the moment
            // the stroke is over, for a block's own time, though the button is no longer down. The last button pressed is the one he means: the
            // guard's press forgets a blow asked for before it, and a blow asked for after it forgets the guard owed.
            bool pressed = orders.Guard && !orders.GuardWas;
            orders.GuardWas = orders.Guard;
            if (pressed)
            {
                orders.Requests.Clear();
                Punch stroke = fighter.Punch;
                if (stroke != null)
                {
                    bool windingUp = !stroke.Landed && stroke.Spec.Path != "aim" && stroke.Spec.Art != true && stroke.Spec.Couched == null && stroke.Finisher == null && stroke.T < (stroke.Spec.Windup ?? 0);
                    if (windingUp) { Feints.GiveUp(world, fighter); fighter.OrderCombo = null; fighter.JsSet("orderCombo"); }
                    else orders.GuardOwed = world.Time;
                }
            }
            if (orders.GuardOwed != null)
            {
                bool newer = false;
                for (int i = 0; i < orders.Requests.Count; i++) if (orders.Requests[i].At > orders.GuardOwed.Value) newer = true;
                if (newer || world.Time - Js.Max(orders.GuardOwed.Value, orders.FreeSince) > k.C.Control.BufferSeconds) orders.GuardOwed = null;
            }
            bool owed = orders.GuardOwed != null && fighter.Punch == null;
            // (What it costs, held and per blow on it: physics.js, as anyone's guard.)
            fighter.GuardHeld = orders.Guard || owed;
            if (orders.Guard || owed)
            {
                Fighter striker = null;
                foreach (Fighter other in world.Fighters) // js-for-of (find: the predicate writes nothing)
                    if (other.Corner != fighter.Corner && other.Punch?.Target == fighter.Id)
                    {
                        striker = other;
                        break;
                    }
                // (The port's own, duel-feel.) A guard held is not one guard that wears out and is then gone while the button stays down (WORLD.deflect
                // holdFor: a second, after which the web's held guard stopped nothing, and 60 of 100 blows that reached a man who only held it
                // landed). His body does with each blow what a computer man of his training does who has made up his mind to guard (ai.js
                // decide): it sees the blow a reaction's time after it begins, and from then until the blow is over the guard is whole for it,
                // put where he reads the blow to come (blowRead, by his training). It is a block and no more: the deflect, which turns the
                // blow and opens the man, belongs to the guard pressed as the blow comes, and a press's own window is left as it is.
                if (striker != null && orders.Guard && Deflect.DeflectsWith(fighter))
                {
                    Punch blow = striker.Punch;
                    if (fighter.SeenPunch != blow)
                    {
                        fighter.SeenPunch = blow;
                        fighter.JsSet("seenPunch");
                        fighter.ReactAt = AiFns.ReactionTime(k.Ai, world.Tables, fighter);
                        fighter.JsSet("reactAt");
                        fighter.Reacted = false;
                        fighter.JsSet("reacted");
                    }
                    if (fighter.Reacted != true && blow.Age >= fighter.ReactAt)
                    {
                        fighter.Reacted = true;
                        fighter.JsSet("reacted");
                    }
                    // (Whole and past its deflect window: guardHold is 1 up to the window's end, deflect.js.)
                    if (fighter.Reacted == true && fighter.GuardUp == true)
                    {
                        double whole = world.Time - Deflect.DeflectWindow(world, fighter) - 1e-6;
                        if (whole > (fighter.GuardSince ?? double.NegativeInfinity)) fighter.GuardSince = whole;
                    }
                }
                IntentFns.HoldGuard(world, fighter, striker);
                // (The guard owed is up: the block lasts its own time, moves.js DEFENCES.)
                if (owed && fighter.Defence != null) { orders.GuardOwed = null; orders.Requests.Clear(); }
            }
            if (orders.Evasions != null)
                foreach (double request in orders.Evasions) // js-for-of
                {
                    // (Carried on by a stroke that met nothing, he cannot: physics.js overswing.)
                    if (fighter.Committed > 0) break;
                    Evasion evasion = EvasionFor(k.Ai, world, fighter);
                    if (fighter.Punch == null) IntentFns.Perform(world, fighter, evasion.Name, evasion.Side, evasion.From);
                    else if (evasion.Name == "stepBack") Feints.GiveUp(world, fighter);
                }
            orders.Evasions = new List<double>();
            // Step out (its button, E): the whole-body evasion (physics.js startEvade).
            if (orders.StepOut == true)
            {
                orders.StepOut = false;
                Feet.StartEvade(world, fighter);
            }
        }

        /// <summary>
        /// (Unity's own.) Getting up in a fight with weapons: his guard's button wards once he is on one knee; the evasions' and the step out, while his hands are on the floor, roll him away, the way
        /// the stick asks, else from the nearest enemy.
        /// </summary>
        private static void LooksToHimselfRising(World world, Fighter fighter, ControlOrders orders)
        {
            if (!AiFns.RisingFair(world) || !Rising.LiesAwake(world, fighter) && !AiFns.GettingUp(fighter)) return;
            if (orders.Guard && Rising.OnHisKnee(fighter))
            {
                Fighter striker = null;
                for (int i = 0; i < world.Fighters.Count && striker == null; i++) if (world.Fighters[i].Corner != fighter.Corner && world.Fighters[i].Punch?.Target == fighter.Id) striker = world.Fighters[i];
                fighter.GuardHeld = true;
                IntentFns.HoldGuard(world, fighter, striker);
            }
            bool asked = orders.StepOut == true || (orders.Evasions != null && orders.Evasions.Count > 0);
            if (!asked) return;
            orders.StepOut = false;
            orders.Evasions = new List<double>();
            ControlStickInput stick = orders.Stick ?? orders.KeyStick;
            Fighter near = RiderReach.NearestOpponent(world, fighter);
            double[] me = Pelvis(fighter), his = near != null ? Pelvis(near) : null;
            double[] from = stick?.Dir != null && stick.Amount > 0.3 ? stick.Dir : his != null ? new[] { me[0] - his[0], me[2] - his[2] } : null;
            if (from != null) Rising.RollAway(world, fighter, from);
        }

        // ---- control.js:1267 horseAction ----------------------------------------------------------------------------------------------------

        /// <summary>The horse's button: 'dismount' when he can get down, 'mount' with a horse to get up on; else null.</summary>
        public static string HorseAction(World world, Fighter fighter)
        {
            if (fighter == null) return null;
            if (fighter.Mount != null) return Mounted.DismountReady(world.Tables, fighter) ? "dismount" : null;
            return Mounted.HorseToMount(world, fighter) != null ? "mount" : null;
        }

        // ---- control.js:1274 holder ---------------------------------------------------------------------------------------------------------

        /// <summary>The man (in the fight) who holds him in a clinch, or null.</summary>
        private static Fighter Holder(World world, Fighter fighter)
        {
            foreach (Fighter other in world.Fighters) // js-for-of (find: the predicate writes nothing)
                if (other.Clinch != null && other.Clinch.Target == fighter.Id && IntentFns.InFight(other)) return other;
            return null;
        }

        // ---- control.js:1279 looseNearby ----------------------------------------------------------------------------------------------------

        /// <summary>A weapon (better than his, or any with his hands empty) or a shield he wants, lying within reach; null if none.</summary>
        private static Debris LooseNearby(ControlTables c, World world, Fighter fighter)
        {
            Tables t = world.Tables;
            // An empty hand wants any weapon; a hand with a lesser one a deadlier one (WEAPONS threat).
            Weapon held = (fighter.Weapon?.Held ?? false) && fighter.Weapon.Spec.Mounted != true ? fighter.Weapon : null;
            bool WantsWeapon(string kind) => !(fighter.Weapon?.Held ?? false) || (held != null && ((kind != null ? t.Weapons.Weapons[kind]?.Threat : null) ?? 0) > (held.Spec.Threat ?? 0));
            // (One laid out to be taken, the yard's bow, physics.js layWeapon: wanted whatever is in his hands; he puts that down for it.)
            bool Wanted(Debris debris) => debris.Offered == true ? !(held != null && held.Kind == debris.Weapon) : WantsWeapon(debris.Weapon);
            bool wantsShield = !string.IsNullOrEmpty(Arms.StyleOf(t, fighter.Style)?.Shield) && fighter.Shield == null;
            double[] at = Pelvis(fighter);
            Debris best = null;
            double bestDistance = c.Control.PickupFrom;
            if (world.Debris != null)
                foreach (Debris debris in world.Debris) // js-for-of
                {
                    if (debris.Taken == true || !debris.Resting) continue;
                    if (debris.Kind == "weapon")
                    {
                        WeaponSpec spec = debris.Weapon != null ? t.Weapons.Weapons[debris.Weapon] : null;
                        if (!Wanted(debris) || !string.IsNullOrEmpty(spec?.Flag) || !HandlingFns.HandlingOf(t.Handling, fighter.Body, HandlingSpec.Of(spec)).CanHold) continue;
                    }
                    else if (debris.Kind != "shield" || !wantsShield) continue;
                    double distance = JsMath.Hypot(debris.X[0] - at[0], debris.X[2] - at[2]);
                    if (distance < bestDistance)
                    {
                        best = debris;
                        bestDistance = distance;
                    }
                }
            return best;
        }

        // ---- control.js:1310 kitStandNear ---------------------------------------------------------------------------------------------------

        /// <summary>A harness laid out to be put on (`world.kitStands`, the training yard's samurai armour on its frame) within his reach, or null.</summary>
        public static KitStand KitStandNear(ControlTables c, World world, Fighter fighter)
        {
            double[] at = Pelvis(fighter);
            if (world.KitStands != null)
                foreach (KitStand stand in world.KitStands) // js-for-of
                {
                    if (stand.Taken == true) continue;
                    if (JsMath.Hypot(stand.X[0] - at[0], stand.X[2] - at[2]) < c.Control.PickupFrom) return stand;
                }
            return null;
        }

        // ---- control.js:1320 contextAction --------------------------------------------------------------------------------------------------

        /// <summary>The special button's action now (ACTIONS' names), or null.</summary>
        public static string ContextAction(ControlPlay k, World world, Fighter fighter)
        {
            if (fighter == null || fighter.State != "up" || fighter.Netted != null) return null;
            // On his knees: nothing here (the Crawl button, Stand while he crawls, is the one way down and up: playerCrawl).
            if (fighter.Crawling == true) return null;
            ControlTables c = k.C;
            Tables t = world.Tables;
            // A man broken open before him by his big deflect: his to execute, before anything else (finisher.js executionOffered).
            if (FinisherFns.ExecutionOffered(k.Ai, world, fighter, new ExecutionOfferedOptions { Locked = fighter.Focus }) != null) return "finish";
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            if (fighter.Clinch?.Neck != null) return "disengage";
            if (fighter.Clinch != null) return style?.Throws != null || style?.ClinchDrive == true ? "throw" : "disengage";
            if (Holder(world, fighter) != null) return "disengage";
            // A man helpless on the floor within reach and none on his feet on him: the finisher (finisher.js).
            if (FinisherFns.FinishTarget(k.Ai, world, fighter, new FinishTargetOptions { Locked = fighter.Focus }) != null) return "finish";
            Weapon weapon = fighter.Weapon?.Held ?? false ? fighter.Weapon : null;
            // Set for horse: up out of it is the button's one action until he is.
            if (SetPoint.BraceWanted(fighter)) return "unbrace";
            // A man with his back to him: by the neck, whatever his style (Physics/NeckHold.cs).
            if (NeckHold.Offered(world, fighter) != null) return "clinch";
            Fighter opponent = Arms.OpponentFor(world, fighter);
            double distance = opponent != null ? V3.Length(V3.Sub(Pelvis(opponent), Pelvis(fighter))) : double.PositiveInfinity;
            if (weapon != null && weapon.Spec.Ranged == true && weapon.Spent != true)
            {
                bool sidearm = !string.IsNullOrEmpty(fighter.Body.Gear.Sidearm) && fighter.SidearmDrawn != true;
                if (sidearm && distance < (style?.Ranged?.Close ?? 1.5) + 0.5) return "drawSidearm";
                if (weapon.Spec.Shot != null && !weapon.Loaded) return fighter.Reloading == true ? null : "reload";
                return "fire";
            }
            // A lesson that asks him to let his weapon fall and fight bare-handed (the yard's brawl: `offerWrestle`), with a man before him.
            if (fighter.OfferWrestle == true && weapon != null && weapon.Spec.Mounted != true && opponent?.State == "up" && distance < Wounding.ReachOf(fighter) + Wounding.ReachOf(opponent) + c.Control.WrestleWithin) return "wrestle";
            // (A harness laid out to put on is the lesson in hand: before a weapon lying near.)
            if (KitStandNear(c, world, fighter) != null) return "putOn";
            // A spear or pike that sets for horse (physics/setpoint.js): where a shooter has Fire.
            if (SetPoint.CanSetForHorse(fighter)) return "brace";
            if (LooseNearby(c, world, fighter) != null) return "pickUp";
            // His weapon in hand doing little against the armour of the man before him (ai.js bestHarmThrough): let it fall and wrestle him.
            if (weapon != null && weapon.Spec.Mounted != true && opponent?.State == "up" && distance < Wounding.ReachOf(fighter) + Wounding.ReachOf(opponent) + c.Control.WrestleWithin && AiFns.BestHarmThrough(k.Ai, t, fighter, opponent) < c.Control.WrestleBelow) return "wrestle";
            // Within striking range: pressed, he steps in to take hold (goClinch).
            if (ClinchMove(t, style) != null && opponent?.State == "up" && distance < HoldDistance(c, t, fighter, opponent) + c.Control.ClinchFrom) return "clinch";
            return null;
        }

        // ---- control.js:1362 playerCrawl ----------------------------------------------------------------------------------------------------

        /// <summary>Down on his knees by his own choice (`on`), or up from them in stages. True if it was done.</summary>
        public static bool PlayerCrawl(World world, Fighter fighter, bool on)
        {
            if (fighter == null || fighter.State != "up" || fighter.Netted != null || fighter.Mount != null || fighter.Jump != null) return false;
            if (on)
            {
                if (fighter.Crawling == true) return false;
                fighter.CrawlChosen = true;
                // (His own choice: what is in his hands he keeps.)
                return IntentFns.StartCrawl(world, fighter, "goes down on his knees", keep: true);
            }
            if (fighter.Crawling != true || IntentFns.LegBroken(world, fighter)) return false;
            // (Under a low floor there is no getting up.)
            if (Roots.LowOver(world, fighter)) return false;
            // Up from his knees in stages, as his legs can lift him (physics/rising.js). Legs that will not bear him now leave him on his knees.
            if (!Timers.RetryFromKnees(world, fighter)) return false;
            var stand = new SimEvent { Time = world.Time, Kind = "stand", Fighter = fighter.Id, Effects = new List<string> { "gets up off his knees" } };
            stand.JsKeysFrom("time", "kind", "fighter", "effects");
            world.Events.Add(stand);
            return true;
        }

        // ---- control.js:1382 toggleCrawl ----------------------------------------------------------------------------------------------------

        /// <summary>The Crawl button: alight, drop and roll; crawling, up; else down (refused while locked on).</summary>
        public static bool ToggleCrawl(World world, Fighter fighter, ControlOrders orders)
        {
            if (fighter == null) return false;
            // Alight, down is to drop and roll (physics/flame.js dropAndRoll): the floor, or the snow, smothering what burns on him.
            if (fighter.Burning != null && Flame.DropAndRoll(world, fighter)) return true;
            if (fighter.Crawling == true) return PlayerCrawl(world, fighter, false);
            if (orders != null && orders.Lock != null) return false;
            return PlayerCrawl(world, fighter, true);
        }

        // ---- control.js:1392 crawlReady -----------------------------------------------------------------------------------------------------

        /// <summary>Whether the Crawl button does anything now.</summary>
        public static bool CrawlReady(World world, Fighter fighter, ControlOrders orders)
        {
            if (fighter == null || fighter.State != "up" || fighter.Netted != null || fighter.Mount != null || fighter.Jump != null) return false;
            if (fighter.Burning != null && !fighter.Burning.Rolling) return true;
            if (fighter.Crawling == true) return !IntentFns.LegBroken(world, fighter) && !Roots.LowOver(world, fighter);
            return orders == null || orders.Lock == null;
        }

        // ---- control.js:1403 steepUnder -----------------------------------------------------------------------------------------------------

        /// <summary>Whether the floor where he goes is a stair, a steep ramp or a ladder (CONTROL.crawlSteep over CONTROL.crawlLook).</summary>
        private static bool SteepUnder(ControlTables c, World world, Fighter fighter)
        {
            TerrainData terrain = world.Arena?.Terrain;
            if (terrain == null) return false;
            double[] pelvis = Pelvis(fighter);
            double x = pelvis[0], y = pelvis[1], z = pelvis[2];
            double here = Terrain.FloorAt(terrain, x, z, y);
            if (here == double.NegativeInfinity) return false;
            double speed = JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1]);
            double[] way = speed > 0.05 ? new[] { fighter.RootVelocity[0] / speed, fighter.RootVelocity[1] / speed } : new[] { JsMath.Cos(fighter.Yaw), -JsMath.Sin(fighter.Yaw) };
            double look = c.Control.CrawlLook;
            foreach (double reach in new[] { look * 0.5, look }) // js-for-of
            {
                double ahead = Terrain.FloorAt(terrain, x + way[0] * reach, z + way[1] * reach, y + world.Tables.Config.World.Terrain.StepUp);
                if (ahead > double.NegativeInfinity && Math.Abs(ahead - here) / reach > c.Control.CrawlSteep) return true;
            }
            return false;
        }

        // ---- control.js:1420 doAction -------------------------------------------------------------------------------------------------------

        /// <summary>A special action done: the art, the sidearm, the horse, or (when it is the button's now) the context's. True if done.</summary>
        public static bool DoAction(ControlPlay k, World world, Fighter fighter, string name)
        {
            ControlTables c = k.C;
            // His weapon's art has its own button, apart from the special one: made whenever it is charged (weaponarts.js).
            if (name == "art") return fighter != null && WeaponArtsFns.StartArt(k.Arts, k.Ai, world, fighter);
            if (name == "swapWeapon") return fighter != null && Hands.SwapSidearm(world, fighter);
            if (name == "dismount") return fighter != null && Mounted.Dismount(world, fighter);
            if (name == "mount") return fighter != null && Mounted.MountHorse(world, fighter);
            if (fighter == null || name != ContextAction(k, world, fighter)) return false;
            Tables t = world.Tables;
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            Fighter opponent = Arms.OpponentFor(world, fighter);
            if (name == "throw")
            {
                Fighter target = world.Fighters[(int)fighter.Clinch.Target];
                OrderedMap<string, bool> hold = fighter.Clinch.Locked;
                bool l = hold != null && hold.TryGetValue("l", out bool left) && left;
                bool r = hold != null && hold.TryGetValue("r", out bool right) && right;
                if (!(l && r) || target.State != "up") return false;
                Grappling.ThrowFromHold(world, fighter, target);
                return true;
            }
            if (name == "disengage" && fighter.Clinch?.Neck != null)
            {
                NeckHold.LetGo(world, fighter);
                return true;
            }
            if (name == "disengage")
            {
                if (fighter.Clinch != null) fighter.Clinch = null;
                Fighter other = Holder(world, fighter);
                if (other != null)
                {
                    // His grip against mine: the stronger my hands, the more of his hold I break.
                    double Grip(Fighter who) => who.Body.StrikeForce[P.LHand] + who.Body.StrikeForce[P.RHand];
                    double share = Grip(fighter) / (Grip(fighter) + Grip(other));
                    other.Clinch.Duration = Js.Max(other.Clinch.T, other.Clinch.Duration - c.Control.BreakHold * share * other.Clinch.Duration);
                }
                IntentFns.Perform(world, fighter, "stepBack");
                return true;
            }
            if (name == "reload")
            {
                if (fighter.Punch != null) return false;
                fighter.Reloading = true;
                return true;
            }
            if (name == "fire")
            {
                string move = style?.Ranged?.Move;
                if (move == null && style?.Attacks != null)
                    foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (find: the predicate writes nothing)
                        if (MoveOf(t, entry.Key)?.Path == "aim")
                        {
                            move = entry.Key;
                            break;
                        }
                return !string.IsNullOrEmpty(move) && IntentFns.ThrowPunch(world, fighter, move, "body");
            }
            if (name == "wrestle") return Hands.GoToGrips(world, fighter);
            if (name == "brace" || name == "unbrace") return SetPoint.AskBrace(fighter, name == "brace");
            if (name == "drawSidearm")
            {
                // The bow slung, not let fall (swapSidearm); one he cannot sling (a stake, a spent weapon) is let fall.
                if (Hands.SwapSidearm(world, fighter)) return true;
                Arms.DropWeapon(world, fighter, "dropped");
                return true;
            }
            if (name == "pickUp")
            {
                fighter.OrderPickup = LooseNearby(c, world, fighter)?.Id;
                fighter.JsSet("orderPickup");
                return fighter.OrderPickup != null;
            }
            if (name == "putOn")
            {
                // The harness is his: the page dresses him in it (main.js, the yard: his body made over in it, his swords with it).
                KitStand stand = KitStandNear(c, world, fighter);
                if (stand == null) return false;
                stand.Taken = true;
                stand.Wearer = fighter.Id;
                var put = new SimEvent { Time = world.Time, Kind = "putOn", Fighter = fighter.Id, Stand = stand.Id, Effects = new List<string> { "puts on the harness" } };
                put.JsKeysFrom("time", "kind", "fighter", "stand", "effects");
                world.Events.Add(put);
                return true;
            }
            if (name == "clinch")
            {
                // (A man taken from behind is come up to softly, and that wants longer.)
                fighter.OrderClinchUntil = world.Time + (NeckHold.Offered(world, fighter) != null ? Js.Max(3, c.Control.ClinchSeconds) : c.Control.ClinchSeconds);
                return true;
            }
            if (name == "finish")
            {
                Fighter prey = FinisherFns.FinishTarget(k.Ai, world, fighter, new FinishTargetOptions { Locked = fighter.Focus });
                return prey != null && fighter.Punch == null && FinisherFns.StartFinisher(k.Ai, world, fighter, prey);
            }
            return false;
        }

        // ---- control.js:1489 goClinch -------------------------------------------------------------------------------------------------------

        /// <summary>The clinch asked for (doAction 'clinch'): in at his man until he takes hold or the order runs out. True while it holds him.</summary>
        private static bool GoClinch(World world, Fighter fighter, Fighter opponent)
        {
            Fighter back = fighter.OrderClinchUntil > world.Time ? NeckHold.Offered(world, fighter) : null;
            if (back != null)
            {
                if (NeckHold.Take(world, fighter, back)) { fighter.OrderClinchUntil = 0; return true; }
                // (In behind him: softly, if he knows of nobody, no faster than half a metre a second over his own pace; else at a walk.)
                fighter.GoTo = new[] { back.X[P.Pelvis * 3], 0, back.X[P.Pelvis * 3 + 2] };
                fighter.Strafe = 0;
                fighter.Running = false;
                fighter.Move = 0.6;
                fighter.WalkSpeed = (NeckHold.Unaware(world, back, fighter) ? 0.5 : 1.4) + JsMath.Hypot(back.RootVelocity[0], back.RootVelocity[1]);
                return true;
            }
            if (!(fighter.OrderClinchUntil > world.Time) || fighter.Clinch != null || opponent == null || ClinchMove(world.Tables, Arms.StyleOf(world.Tables, fighter.Style)) == null)
            {
                fighter.OrderClinchUntil = 0;
                return false;
            }
            if (IntentFns.Perform(world, fighter, ClinchMove(world.Tables, Arms.StyleOf(world.Tables, fighter.Style))))
            {
                fighter.OrderClinchUntil = 0;
                return false;
            }
            fighter.GoTo = null;
            fighter.Strafe = 0;
            fighter.Move = 1;
            return true;
        }

        /// <summary>With a man by the neck: the stick drags him along, slowly and without turning from him; the attack puts the dagger in him, if he has one in his hand.</summary>
        private static void HoldNeck(ControlTables c, World world, Fighter fighter, ControlOrders orders)
        {
            ControlStickInput stick = orders.Stick ?? orders.KeyStick;
            fighter.GoTo = null;
            fighter.FaceFoe = false;
            fighter.Move = 0;
            fighter.Strafe = 0;
            fighter.Running = false;
            if (stick != null && stick.Amount >= c.Control.Stick.DeadZone && !IntentFns.OnKnees(fighter))
            {
                double[] forward = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw), left = Yaw.Rotate(new double[] { 0, 0, 1 }, fighter.Yaw);
                fighter.Move = (stick.Dir[0] * forward[0] + stick.Dir[1] * forward[2]) * stick.Amount * 0.35;
                fighter.Strafe = (stick.Dir[0] * left[0] + stick.Dir[1] * left[2]) * stick.Amount * 0.35;
            }
            if (orders.Requests.Count == 0) return;
            ControlRequest asked = orders.Requests[orders.Requests.Count - 1];
            orders.Requests.Clear();
            NeckHold.StabAsked(world, fighter, asked.Zone == "body" || asked.Zone == "legs" || asked.Line == "mid" || asked.Line == "low");
        }

        // ---- control.js:1505 goPickUp -------------------------------------------------------------------------------------------------------

        /// <summary>Going to the weapon or shield asked for (doAction 'pickUp'), then the stoop for it. True while it holds him.</summary>
        private static bool GoPickUp(ControlPlay k, World world, Fighter fighter)
        {
            double id = fighter.OrderPickup.Value;
            Debris debris = world.Debris != null && id >= 0 && id < world.Debris.Count && id == Math.Floor(id) ? world.Debris[(int)id] : null;
            if (debris == null || debris.Taken == true || fighter.Pickup != null)
            {
                if (fighter.Pickup == null) { fighter.OrderPickup = null; fighter.JsSet("orderPickup"); }
                return fighter.Pickup != null;
            }
            double[] at = Pelvis(fighter);
            double distance = JsMath.Hypot(debris.X[0] - at[0], debris.X[2] - at[2]);
            fighter.Strafe = 0;
            if (distance > k.Ai.Ai.Ai.Pickup.StoopAt)
            {
                fighter.GoTo = debris.X;
                fighter.Move = Js.Min(1, 0.5 + distance);
                return true;
            }
            fighter.Move = 0;
            // (In a stage, what he holds of that kind is let fall for it: looting a body. A lesser weapon in hand is put away for it.)
            Hands.StartPickup(world, fighter, debris, world.Stage != null || (fighter.Weapon?.Held ?? false));
            fighter.OrderPickup = null;
            fighter.JsSet("orderPickup");
            return true;
        }

        // ---- control.js:1533 directFighter --------------------------------------------------------------------------------------------------

        /// <summary>The man played, each step, as his orders say: the finisher or the low blow that holds him, the lock, the jump, his actions and presses, his footwork, his guard and his attacks.</summary>
        public static void DirectFighter(ControlPlay k, World world, Fighter fighter, ControlOrders orders, double dt)
        {
            if (fighter == null || fighter.State == "out") return;
            ControlTables c = k.C;
            Tables t = world.Tables;
            // The man whose mind this is is the player: he has the stamina overdraft (physics/overdraft.js), nobody else does.
            fighter.Player = true;
            // His adrenaline: the fight's surges, danger near, and the fade (weaponarts.js; an AI man's is ai.js's).
            WeaponArtsFns.FeelAdrenaline(k.Arts, k.Ai, world, fighter, dt);
            // Down on his knees over a man, a dagger going in: that holds him until it is done or he is struck (finisher.js).
            if (fighter.Finisher != null && FinisherFns.UpdateFinisher(k.Ai, world, fighter, dt))
            {
                orders.Requests.Clear();
                orders.Actions = new List<string>();
                return;
            }
            // The execution asked for in a big deflect's window, begun the moment his body lets him (carryOutExecution), and run from here.
            if (orders.Requests.Count > 0 && orders.Execute == null) AskExecution(k, world, fighter, orders);
            if (orders.Execute != null && CarryOutExecution(k, world, fighter, orders) && FinisherFns.UpdateFinisher(k.Ai, world, fighter, dt))
            {
                orders.Actions = new List<string>();
                return;
            }
            // Bent to a man low before him, the blow going down to him: that holds him until it is made (lowstrike.js).
            if (JsTruth.Of(fighter.LowStrike) && LowStrikeFns.UpdateLowStrike(k.Ai, world, fighter, dt))
            {
                orders.Actions = new List<string>();
                return;
            }
            // The man locked on is the man he fights; a lock on a man out of the fight lets go.
            Fighter locked = orders.Lock != null ? (orders.Lock.Value >= 0 && orders.Lock.Value < world.Fighters.Count ? world.Fighters[orders.Lock.Value] : null) : null;
            if (locked != null && !IntentFns.InFight(locked)) orders.Lock = null;
            // Locked on while crawling by his own choice: he gets up to fight (the staged rise).
            if (orders.Lock != null && fighter.Crawling == true && fighter.CrawlChosen == true) PlayerCrawl(world, fighter, false);
            // On his knees on a stair, a steep ramp or a ladder: he gets up to climb it (a man does not crawl up a ladder).
            if (fighter.Crawling == true && fighter.CrawlChosen == true && SteepUnder(c, world, fighter)) PlayerCrawl(world, fighter, false);
            // Jump asked (the Jump button, Space): he jumps if his body can (physics/jump.js).
            if (orders.Jump)
            {
                orders.Jump = false;
                Feet.StartJump(world, fighter);
            }
            // A charge ordered on horseback (chargeOrder) ends with any movement asked for, or with him off his horse or down.
            if (orders.Charge != null)
            {
                ControlStickInput held = orders.Stick ?? orders.KeyStick;
                if (fighter.Mount == null || fighter.State != "up" || (orders.Charge.Reins && held != null && held.Amount >= c.Control.Stick.DeadZone))
                {
                    orders.Charged = new ControlCharge
                    {
                        Target = orders.Charge.Target, Move = orders.Charge.Move, Zone = orders.Charge.Zone, Reins = orders.Charge.Reins, Phase = orders.Charge.Phase,
                        Struck = orders.Charge.Struck, StruckAt = orders.Charge.StruckAt, At = orders.Charge.At, End = fighter.Mount != null && fighter.State == "up" ? "cancelled" : "unhorsed",
                        Late = orders.Charge.Late,
                    };
                    orders.Charge = null;
                }
            }
            fighter.Focus = orders.Lock ?? (orders.Charge != null ? orders.Charge.Target : (double?)null);
            // Locked on a man who is no enemy (a civilian, a team-mate): he is still the man he fights, for his blows and his facing.
            fighter.FocusAny = locked != null && orders.Lock != null && !IntentFns.Hostile(locked, fighter);
            fighter.FaceFoe = FacesFoe(c, world, fighter, orders);
            fighter.RunMode = false;
            fighter.WalkSpeed = null;
            fighter.GuardHeld = false;
            Fighter opponent = Arms.OpponentFor(world, fighter);
            // A gun is kept up on the man locked on.
            StyleSpec style = Arms.StyleOf(t, fighter.Style);
            fighter.AimAt = orders.Lock != null && style?.Ranged != null && (fighter.Weapon?.Held ?? false) && fighter.Weapon.Spent != true ? orders.Lock : (double?)null;
            if (fighter.State != "up") LooksToHimselfRising(world, fighter, orders);
            if (fighter.State != "up" || fighter.Pain != null)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                return;
            }
            if (orders.Actions != null)
                foreach (string action in orders.Actions) // js-for-of
                {
                    // The art asked for (its button, or P): kept asked a moment (ARTS.askedFor) and made as soon as he is free; winded, not.
                    if (action == "art") orders.ArtAskedUntil = WeaponArtsFns.ArtBlocked(k.Arts, t, fighter) == "winded" ? 0 : world.Time + k.Arts.AskedFor;
                    // (Finish him, with a man broken open before him: the execution, as an attack asked for is.)
                    else if (!(action == "finish" && AskExecution(k, world, fighter, orders))) DoAction(k, world, fighter, action);
                }
            orders.Actions = new List<string>();
            if (orders.ArtAskedUntil > world.Time && WeaponArtsFns.StartArt(k.Arts, k.Ai, world, fighter)) orders.ArtAskedUntil = 0;
            if (orders.Holds != null)
                foreach (double[] press in orders.Holds) PressHeld(k, world, fighter, press, orders); // js-for-of
            orders.Holds = new List<double[]>();
            if (fighter.Clinch?.Neck != null) { HoldNeck(c, world, fighter, orders); return; }
            if (GoPin(k, world, fighter)) return;
            if (fighter.OrderPickup != null && GoPickUp(k, world, fighter)) return;
            // Charging (chargeOrder): the horse is ridden at his man by the charge, not the stick; over, the reins are the player's.
            if (!(orders.Charge != null && orders.Charge.Reins) && !GoClinch(world, fighter, opponent)) Steer(k, world, fighter, orders, opponent, dt);
            // Ridden into an enemy at a gallop or a canter of his own steering: the blow is readied for him at the man before him (autoCharge).
            if (orders.Charge == null) AutoCharge(k, world, fighter, orders);
            if (orders.Charge != null && !ChargeAt(k, world, fighter, orders.Charge))
            {
                // (Kept, with how it ended, for the screen and the tests.)
                orders.Charged = orders.Charge;
                orders.Charge = null;
            }
            // Running, nothing is guarded, and a block he held when it began comes down (the guard asked for ends the run first: runStep).
            // A blow asked for is made in the run: he runs on into it.
            if (fighter.RunMode == true)
            {
                if (Contacts.Blocks(fighter.Defence?.Name)) fighter.Defence = null;
                ContinueCombo(k, world, fighter);
                Attack(k, world, fighter, orders, opponent);
                return;
            }
            Defend(k, world, fighter, orders);
            ContinueCombo(k, world, fighter);
            Attack(k, world, fighter, orders, opponent);
        }
    }
}
