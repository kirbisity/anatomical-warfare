// src/ai.js:4584-5205 (slice D1): showOff, sparedOnFloor and `decide`, what a man does this think. (pushCost, :4596, is AiFns.World.cs's.)
// night-r2 515af919 (D38, SRC-MOVE-3): decide's new lines, cited by their 515af919 lines where they are (the rest keep 37c54d48's citations):
// the low strike held (:4749, LowStrikeFns.UpdateLowStrike), no finisher for a merciless man (:4758), `cuts` and cutDown, holdDown not for a
// merciless man (:4907-4917), the check of a round kick (:5102, checksKick).
// `decide` is one method, as the source is one function: top to bottom in the source's order, every early return where the source has it,
// every `&&` and `||` chain in its order (a call skipped by short-circuit is a draw not made), the source line in a comment at each block.
// A callee the base has no port of is called through the seam, `DecidePending.<Name>` (DecidePending.cs), which throws NotPorted: the method
// runs as far as its first seam call, and Tests/AiDecideSeamTests.cs holds every call here to Tools~/decide-calls.mjs's list of the source's.
//
// How the source is written here:
// - `random` is `world.random`, the world's generator: `random()` is random.Next(), `world.random()` is world.Rng.Next(), as the source
//   writes each (one generator either way).
// - A local keeps the source's name, but for five that C# cannot declare twice in nested scopes (CS0136): the down man's `opponent`
//   (:4634) is `nearest`; the blocks' `spec` (:4795 VOLLEY_SHOCK, :4815 AI.press, :5115 MOVES[name]) are `shock`, `press`, `moveSpec`; the
//   block's `heavy` (:5012) is `heavyBlow`; the loop's `reach` (:5154) is `moveReach`. The function's own `opponent`, `spec`, `heavy` and
//   `reach` keep their names.
// - A write to the man of a key the census has as optional or as able to hold undefined is logged where it is made (JsKeyLogs: `JsSet`,
//   `JsSetUndefined`), in the source's order; a key createFighter's literal always holds needs no log (its Set would change nothing).
// - `plan` is the bout's StrategySpec copied (`{ ...basePlan, ... }`) and written; `choices`, `fitOf`, `drilled`, `openers` are plain JS
//   objects (OrderedMap with jsObjectKeys); `Object.entries(x)` is a copy taken before its loop.
// - `fighter.aiPunished = opened` where `opened` is his man's jump (:5094): aiPunished is the face of both (Engine/Fighter.Punished.cs IPunished;
//   B10b: it threw NotPorted while the census had it as a Punch only, unity/Docs~/lead/needs/d1.md).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>STYLES[key] (null for undefined).</summary>
        private static StyleSpec StyleAt(Tables t, string key) => key != null && t.Moves.Styles.TryGetValue(key, out StyleSpec style) ? style : null;

        /// <summary>MOVES[name] (null for undefined).</summary>
        /// <summary>(duel-guard) The shove he has, as a man played's press held finds it (control.js pressHeld): a shield's bash, his style's push, else both hands.</summary>
        private static string ShoveOf(Tables t, Fighter fighter, StyleSpec style)
        {
            if (fighter.Shield != null) return "shieldBash";
            if (style?.Attacks != null)
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (find: the predicate writes nothing)
                    if (MoveAt(t, entry.Key)?.Push == true) return entry.Key;
            return "oshi";
        }

        private static MoveSpec MoveAt(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec move) ? move : null;

        /// <summary>ai.js:5426 HAND_BLOCKS.has(name): 'guard', 'weaponBlock', 'parry' (a constant Set of the source; Sim holds no static collection).</summary>
        private static bool HandBlock(string name) => name == "guard" || name == "weaponBlock" || name == "parry";

        // ---- ai.js:4584 showOff ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4584 showOff: whether he begins a display at his man now (physics/display.js): standing off past his reach by `from` m (and
        /// not so far that the man would not see it), not lately displayed (`every` s), his man not coming at him with a blow, at `rate` a
        /// second; the strut or the chest-beat by their weights.
        /// </summary>
        private static bool ShowOff(AiData d, World world, Fighter fighter, Fighter opponent, StyleDisplay spec, double distance, double dt)
        {
            double near = Wounding.ReachOf(fighter) + N(spec.From);
            if (distance < near || distance > near + d.Ai.Ai.Display.Within || opponent.Punch != null || opponent.Rush != null) return false;
            if (world.Time < (fighter.DisplayAt ?? double.NegativeInfinity) + N(spec.Every) || world.Rng.Next() >= N(spec.Rate) * dt) return false;
            var weights = new OrderedMap<string, double>(jsObjectKeys: true);
            weights["beat"] = spec.Beat?.Weight ?? 0;
            weights["strut"] = spec.Strut?.Weight ?? 0;
            string kind = PickWeighted(weights, world.Rng);
            if (string.IsNullOrEmpty(kind) || !DisplayFns.StartDisplay(world, fighter, kind, opponent)) return false;
            fighter.DisplayAt = world.Time;
            fighter.JsSet("displayAt");
            DisplayFns.DisplayMoves(world, fighter, opponent);
            return true;
        }

        // ---- ai.js:4608 sparedOnFloor ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4608 sparedOnFloor: whether `fighter` leaves a helpless man on the floor alive (AI.quarter): one past fighting (crawling off
        /// broken) or of a side already beaten is spared by his captors' quarter (grantsQuarter); a man knocked down while his side still
        /// fights may get up again, and is finished as before.
        /// </summary>
        internal static bool SparedOnFloor(AiData d, World world, Fighter fighter, Fighter man)
        {
            // (A man who gave himself up and was knocked down after: his quarter was settled when he yielded.)
            if (man.Yielded != null) return man.Spared == true;
            if (!IntentFns.CrawlingAway(man) && !SideBeaten(d, world, man.Corner)) return false;
            return GrantsQuarter(d, world, fighter.Corner, man);
        }

        // ---- ai.js:4616 decide -------------------------------------------------------------------------------------------------------------

        // Decide's closures, each made in a function of its own: in Decide itself the object that holds what they share would be made for every man's think.
        private static bool StartFinisherSparing(AiData d, World world, Fighter fighter, Fighter prey) =>
            FinisherFns.StartFinisher(d, world, fighter, prey, new StartFinisherOptions { Spare = (man) => SparedOnFloor(d, world, fighter, man) });

        private static DoctrineFocusOptions FouledBy(AiData d, AiScratch scratch)
        {
            if (scratch.FocusOptions == null || scratch.FocusOptionsFor != d) NewFouledBy(d, scratch);
            return scratch.FocusOptions;
        }

        private static void NewFouledBy(AiData d, AiScratch scratch)
        {
            scratch.FocusOptions = new DoctrineFocusOptions { Fouled = (inWorld, shooter, foe) => LaneFouled(d, inWorld, shooter, foe) };
            scratch.FocusOptionsFor = d;
        }

        // (Both made once for the world's tables: no reader writes them.)
        private static AiScratch RideOptionsOf(AiData d, World world)
        {
            AiScratch scratch = world.Engine.Ai.Scratch;
            if (scratch.RideOptionsFor == d) return scratch;
            scratch.RideOptions = RidesOf(d);
            scratch.PlainRide = RideWith(d);
            scratch.RideOptionsFor = d;
            return scratch;
        }

        private static DoctrineRideOptions RidesOf(AiData d) => new DoctrineRideOptions
        {
            Ride = (inWorld, rider, foe, ridden, step, with) => RidingFns.Ride(d, inWorld, rider, foe, ridden, step, with),
            Gunfight = (inWorld, shooter, foe, apartBy, piece, step) => Gunfight(d, inWorld, shooter, foe, apartBy, piece, step),
        };

        private static RideOptions RideWith(AiData d) => new RideOptions { Gunfight = (inWorld, shooter, foe, apartBy, piece, step) => Gunfight(d, inWorld, shooter, foe, apartBy, piece, step) };

        /// <summary>ai.js:4616 decide: what he does this step (think).</summary>
        public static void Decide(AiData d, World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            var ai = d.Ai.Ai;
            var WORLD = t.Config.World;
            // :4617
            Rng random = world.Rng;
            // (The port's own, duel-feint.) A feint is a real stroke given up: begun as any (its wind and its moment spent), and let go as
            // its wind-up ends, the last moment a stroke can be let go (as a man played lets his go for the guard, control.js defend).
            if (fighter.AiFeint != null)
            {
                // (That stroke itself, and only within its wind-up: another stroke of his thrown since, or a think that came too late for it, is left alone.)
                Punch feint = fighter.AiFeint;
                double windup = feint.Spec.Windup ?? 0;
                if (!ReferenceEquals(fighter.Punch, feint) || feint.Landed || feint.T > windup) fighter.AiFeint = null;
                // (By the stroke's own pace, the step it made since his last think: a quick hand's stroke goes more than a step's time in a step,
                // and would be past its wind-up before he let it go.)
                else if (feint.T + Js.Max(dt, feint.T - fighter.AiFeintT) < windup) fighter.AiFeintT = feint.T;
                else
                {
                    fighter.AiFeint = null;
                    Feints.GiveUp(world, fighter);
                    fighter.AiCombo = null;
                    fighter.JsSet("aiCombo");
                    fighter.Cooldown = 0;
                }
            }
            KeepGuard(d, world, fighter);
            TimedBeat(world, fighter);
            fighter.Strafe = 0;
            fighter.JsSet("strafe");
            fighter.Running = false;
            fighter.JsSet("running");
            fighter.AimAt = null;
            fighter.JsSetUndefined("aimAt");
            // :4623 A machine has no morale whatever state it is in; nor has a man on his own ground or a relentless one.
            if (KnowsNoFear(d, world, fighter))
            {
                fighter.Fear = 0;
                fighter.JsSet("fear");
                fighter.Panicked = false;
                fighter.JsSet("panicked");
            }
            // :4628
            if (fighter.State != "up")
            {
                fighter.Move = 0;
                // Down with a limb just lost: the shock is felt where he lies.
                if (fighter.State == "down" && fighter.MaimShock.HasValue && Truthy(fighter.MaimShock.Value) && fighter.Panicked != true && !KnowsNoFear(d, world, fighter))
                {
                    ChooseFocus(d, world, fighter);
                    Fighter nearest = RiderReach.NearestOpponent(world, fighter);
                    if (nearest != null) FeelFear(d, world, fighter, Confidence(d, fighter, nearest, world), dt, nearest);
                }
                LooksToHimselfRising(d, world, fighter);
                return;
            }
            // :4639
            if (fighter.Crawling == true)
            {
                // A leg gone and his nerve held: he fights on from where he kneels, until he breaks.
                if (fighter.GroundFight == true && GroundFight(d, world, fighter, dt)) return;
                // Crawled to the edge of a battle's field with nobody near: off it (AI.rout crawl).
                if (IntentFns.CrawlingAway(fighter) && BattleField(d, world, fighter) && AtFieldEdge(d, world, fighter) && NearestFoeAt(d, world, fighter) > ai.Rout.ClearOf)
                {
                    LeaveField(world, fighter, "crawls off the field");
                    return;
                }
                // (Unity's own: a man fear alone put on his knees can find his nerve again as one who runs can. The source never asked him.)
                if (CrawlsAfraid(d, world, fighter))
                {
                    Fighter near = RiderReach.NearestOpponent(world, fighter);
                    FeelFear(d, world, fighter, near != null ? Confidence(d, fighter, near, world) : 0, dt, near);
                    if (fighter.Crawling != true) return;
                }
                CrawlAway(d, world, fighter, dt);
                return;
            }
            // :4651 Off the field: he stands well back, out of it.
            if (fighter.Fled == true)
            {
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                fighter.Move = 0;
                return;
            }
            // :4657 On his knees with the pain: nothing until he is up.
            if (fighter.Pain != null)
            {
                fighter.Move = 0;
                return;
            }
            // :4662 Given himself up (AI.yield): he stands where he is, hands empty, and does nothing more.
            if (fighter.Yielded != null)
            {
                StandStill(fighter);
                fighter.Punch = null;
                fighter.JsSet("punch");
                GiveUpGuard(fighter);
                return;
            }
            // :4749 (night-r2) Bent to a man low before him, his blow going down to him (a merciless man's: cutDown): that holds him until it is
            // made. (`fighter.lowStrike`: an object or null in the census, LowStrikeState behind a JsValue: truthy when it holds one.)
            if (!fighter.LowStrike.IsNullish && LowStrikeFns.UpdateLowStrike(d, world, fighter, dt)) return;
            // :4751 An enemy helpless on the floor within his reach, and no enemy on his feet on him: the finisher (finisher.js). Not a merciless
            // man: he cuts him where he lies (cutDown).
            if (fighter.Finisher != null)
            {
                if (FinisherFns.UpdateFinisher(d, world, fighter, dt)) return;
            }
            else if (world.Rules?.NoPins != true && fighter.Panicked != true && !Merciless(d, t, fighter))
            {
                Fighter prey = FinisherFns.FinishTarget(d, world, fighter, new FinishTargetOptions { Watched = true, Unclaimed = true, SparedOnFloor = true });
                if (prey != null && StartFinisherSparing(d, world, fighter, prey) && FinisherFns.UpdateFinisher(d, world, fighter, dt)) return;
                // (Unity's own: or one getting up; in a bout of fists he is given his room.)
                if (prey == null && StrikesOneRising(d, world, fighter) && LowStrikeFns.UpdateLowStrike(d, world, fighter, dt)) return;
            }
            // :4679 His own choice, or the man the player's order sends him at (command.js); in a rage, the man who cut his comrade down.
            // (Or, on a side that fights by doctrine, the man his pod goes for: doctrine.js.)
            Fighter chosen = DoctrineFns.DoctrineFocus(d, world, fighter, CommandFns.OrderedFocus(d, world, fighter, ChooseFocus(d, world, fighter)),
                FouledBy(d, world.Engine.Ai.Scratch));
            Fighter avenging = RageTarget(d, world, fighter);
            if (avenging != null)
            {
                fighter.Focus = avenging.Id;
                fighter.JsSet("focus");
            }
            Fighter opponent = avenging ?? chosen;
            fighter.Overdraw = false;
            fighter.JsSet("overdraw");
            if (opponent == null)
            {
                fighter.Move = 0;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                return;
            }
            // :4691 Under fire and still short of his man: he drives himself on past his breath (physics/overdraft.js), for as much of the
            // way as that breath will carry him (AI.overdraw). Not a man broken by fear, nor a shooter, nor a rider.
            bool shotAt = world.Time - (world.UnderFire != null && world.UnderFire.TryGetValue(fighter.Corner, out double firedAt) ? firedAt : double.NegativeInfinity) < ai.Overdraw.UnderFire;
            if (shotAt && fighter.Panicked != true && fighter.Mount == null && StyleAt(t, fighter.Style)?.Ranged == null)
            {
                double apart = JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
                double @short = apart - Wounding.ReachOf(fighter) - Wounding.ReachOf(opponent);
                fighter.Overdraw = @short > ai.Overdraw.Short && PushCost(t, fighter, @short) <= fighter.Stamina - WORLD.Overdraft.Floor;
                fighter.JsSet("overdraw");
            }
            // :4700 His weapon cannot hurt this man: he lets it fall and goes to grips with him (physics.js goToGrips).
            if (GoesToGrips(d, world, fighter, opponent, dt)) Hands.GoToGrips(world, fighter);
            // :4703 A belt pistol (physics/beltpistol.js): drawn at a heavily armoured man coming on, fired close, let fall.
            if (BeltPistolFns.PistolChoice(world, fighter, opponent)) BeltPistolFns.StartPistol(world, fighter, opponent);
            // :4705 On horseback: the charge (riding.js).
            if (fighter.Mount != null)
            {
                // His horse failing: reined in and got down from, before it falls with him (AI.dismount).
                if (HorseFailing(d, t, fighter.Mount))
                {
                    fighter.Mount.Goal = new Goal { Heading = fighter.Mount.Yaw, Speed = 0 };
                    fighter.Mount.GoalAt = world.Time;
                    if (Mounted.DismountReady(t, fighter)) Mounted.Dismount(world, fighter);
                    return;
                }
                // His pod's doctrine (doctrine.js: the alpha's reserve and cycle charge, the gamma's ride round the flank).
                if (DoctrineFns.DoctrineRide(d, world, fighter, opponent, StyleOrMix(t, fighter.Style), dt, RideOptionsOf(d, world).RideOptions)) return;
                // A wing of horse stands on the flank until it is released (formation.js moveWings).
                if (fighter.Wing?.Held == true) RidingFns.HoldWing(fighter, world.Time);
                else
                    RidingFns.Ride(d, world, fighter, opponent, StyleOrMix(t, fighter.Style), dt, RideOptionsOf(d, world).PlainRide);
                return;
            }
            // :4721
            SwitchMix(d, world, fighter, dt);
            // A weapon on the floor, and the chance to get it.
            fighter.GoTo = null;
            fighter.JsSet("goTo");
            // The side's standard down, and he nearest it: that first.
            if (TakeUpStandard(d, world, fighter)) return;
            // :4726 The net: thrown once he is in range of a man not already in one.
            if (fighter.Net?.Held == true && opponent.State == "up" && opponent.Netted == null)
            {
                double apart = JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
                if (apart > ai.Net.From && apart < ai.Net.To && random.Next() < ai.Net.Rate * dt) NetFns.CastNet(world, fighter, opponent);
            }
            // :4731 A grenade: thrown into a knot of enemies at a throw's distance with none of his own near it (throwChoice).
            if (fighter.Throwable?.Left > 0 && random.Next() < ai.Throwable.Rate * dt)
            {
                double[] mark = ThrowableFns.ThrowChoice(world, fighter, ai.Throwable.Melee);
                if (mark != null) ThrowableFns.StartThrow(world, fighter, mark);
            }
            if (fighter.Throwing != null)
            {
                fighter.Move = 0;
                return;
            }
            // :4740
            if (GoForWeapon(d, world, fighter, opponent, dt)) return;
            // A bow or a gun with nothing left to shoot: let fall, the sidearm drawn (castAside).
            StyleSpec style = CastAside(d, world, fighter, StyleAt(t, fighter.Style));
            double nerve = Confidence(d, fighter, opponent, world);
            fighter.AiConfidence = nerve;
            fighter.JsSet("aiConfidence");
            // Fear builds and may break him; broken, or passive by choice, he only covers up and gets away.
            FeelFear(d, world, fighter, nerve, dt, opponent);
            // :4747 On fire and running (physics/flame.js catchAlight): away from them while it burns.
            if (fighter.Burning?.Running == true && fighter.State == "up")
            {
                RunFromFire(d, world, fighter, opponent, dt);
                return;
            }
            if (fighter.Panicked == true && Rout(d, world, fighter, opponent, dt)) return;
            // :4753 A gun's crew man serves his gun while no enemy is on him (physics/artillery.js).
            if (fighter.GunCrew != null && fighter.Panicked != true && Artillery.ServeGun(world, fighter)) return;
            // :4755 A man sent to raise a scaling ladder goes to its foot and raises it while no enemy is on him (physics/ladders.js).
            if (fighter.LadderPost != null && fighter.Panicked != true && Ladders.RaiseLadder(world, fighter)) return;
            if (style.Passive == true || fighter.Panicked == true)
            {
                fighter.Hesitant = null;
                fighter.JsSet("hesitant");
                KeepAway(d, world, fighter, opponent, dt);
                return;
            }
            // :4762 A man held in his wolf-brush: kept there, not struck at (holdWithBrush).
            if (HoldWithBrush(d, world, fighter, opponent)) return;
            // :4764 The player's order (command.js): to him, a charge, a hold; over his place in the ranks.
            string order = CommandFns.ObeyOrder(d, world, fighter, opponent, style, dt) ?? DoctrineFns.DoctrineMove(d, world, fighter, opponent);
            if (order == "obeyed") return;
            // :4767 Come up to a wall his man stands on (physics/ladders.js ladderApproach). A shooter shoots up at the walk instead.
            bool shoots = style.Ranged != null && fighter.Weapon?.Held == true && fighter.Weapon.Spent != true;
            if (Ladders.LadderApproach(world, fighter, opponent, shoots)) return;
            // :4771 In the ranks: his place first.
            if (order != "fight" && HoldRank(d, world, fighter, opponent, style, dt)) return;
            var bold = ai.Confidence;
            StrategySpec basePlan = ChooseStrategy(d, world, fighter, opponent, dt);
            // :4775 Confidence presses; fear is the reverse. Afraid but not broken, he hangs back (AI.morale hesitate), in a battle;
            // come back from a rout, he hangs back as a frightened man would, and his guard is poor (AI.rout rally).
            bool shaky = world.Time < (fighter.ShakyUntil ?? double.NegativeInfinity);
            double afraid = (world.Sides != null && world.Sides.TryGetValue(fighter.Corner, out Side ownSide) && ownSide != null ? ownSide.Men : 0) >= ai.Rout.MinSide
                ? Js.Max(fighter.Fear ?? 0, shaky ? ai.Rout.Rally.Hesitant : 0)
                : 0;
            var hesitate = ai.Morale.Hesitate;
            StrategySpec plan = basePlan.CopyInto(world.Engine.Ai.Scratch.Plan);
            plan.Range = N(basePlan.Range) - bold.Closer * nerve + hesitate.Range * afraid;
            plan.Pressure = N(basePlan.Pressure) * JsMath.Exp(bold.Pressure * nerve) * (1 - hesitate.Pressure * afraid);
            plan.Tempo = N(basePlan.Tempo) * JsMath.Exp(-bold.Tempo * nerve) * (1 + hesitate.Tempo * afraid);
            plan.Defend = N(basePlan.Defend) * JsMath.Exp(-bold.Defend * nerve) * (shaky ? 1 - ai.Rout.Rally.Guard : 1);
            plan.Heavy = Js.Max(0, N(basePlan.Heavy) + bold.Heavy * nerve);
            // :4791 His nerve shaken by fire (physics/suppression.js VOLLEY_SHOCK); it fades over a few seconds.
            double shakenBy = fighter.VolleyShock > 0 ? Suppression.VolleyShockShare(world, fighter) : 0;
            if (shakenBy > 0)
            {
                var shock = t.Shot.VolleyShock;
                plan.Pressure *= 1 - shock.Attack * shakenBy;
                plan.Tempo /= Js.Max(0.1, 1 - shock.Attack * shakenBy);
                plan.Defend *= 1 - shock.Guard * shakenBy;
                plan.Range += shock.Give * shakenBy;
            }
            // :4801 In a rage (AI.rage): in on the killer, his guard forgotten, blow after blow, each one loaded.
            if (avenging != null)
            {
                var rage = ai.Rage;
                plan.Defend *= 1 - rage.Guard;
                plan.Tempo *= rage.Tempo;
                plan.Pressure *= rage.Pressure;
                plan.Range -= rage.Closer;
                plan.Heavy += rage.Heavy;
            }
            // :4810 Pressing the fight (AI.press): a quicker pace, and a guard held up a while against him pressed.
            bool pressing = ai.Press.On;
            // (Gloves in a ring are a sport paced over its rounds.)
            bool paced = pressing && RingBout(world, fighter, opponent);
            bool turtled = false;
            if (pressing)
            {
                var press = ai.Press;
                fighter.AiGuardSeen = opponent.GuardHeld == true ? fighter.AiGuardSeen ?? world.Time : (double?)null;
                fighter.JsSet("aiGuardSeen");
                // (The guard down, the wall he struck is gone with it: duel-guard, below.)
                if (fighter.AiGuardSeen == null) fighter.AiWalled = null;
                turtled = fighter.AiGuardSeen != null && world.Time - fighter.AiGuardSeen.Value >= press.GuardFor;
                plan.Tempo *= (paced ? 1 : press.Tempo) * (turtled ? press.GuardTempo : 1);
                if (turtled) plan.Heavy += press.GuardHeavy;
            }
            // :4821
            double lineX = opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], lineY = opponent.X[P.Pelvis * 3 + 1] - fighter.X[P.Pelvis * 3 + 1], lineZ = opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
            double distance = JsMath.Sqrt(lineX * lineX + lineY * lineY + lineZ * lineZ);
            // A man down or getting up is not hit. The last man of his side, down, is held down; anyone else is given room. (night-r2 :4907) A
            // merciless man strikes him where he lies, and a man crawling as well (cutDown): by the man's own posture; never held down; not
            // where the stage spares a man on the floor (`noPins`, sparedOnFloor), as from the finisher. (The tests in the source's order: none
            // draws.)
            bool cuts = Merciless(d, t, fighter) && world.Rules?.NoPins != true && (opponent.State != "up" || opponent.Crawling == true) && !SparedOnFloor(d, world, fighter, opponent);
            // (Unity's own: in a fight with weapons a man getting up is struck at by anyone: AiFns.Rising.cs.)
            cuts = cuts || MayStrikeRising(d, world, fighter, opponent);
            if (opponent.State != "up" || cuts)
            {
                fighter.AiCombo = null;
                fighter.JsSet("aiCombo");
                if (cuts)
                {
                    CutDown(d, world, fighter, opponent, style, plan, distance);
                    return;
                }
                if (!Merciless(d, t, fighter) && HoldDown(d, world, fighter, opponent)) return;
                fighter.Move = distance < ai.NeutralDistance && !Relentless(d, t, fighter) ? -0.8 : 0;
                return;
            }
            // :4830 A couched charge (style.couchedCharge): run at him and drive it home in stride.
            if (style.CouchedCharge != null && CouchedCharge(d, world, fighter, opponent, style, distance)) return;
            // :4833 A comrade cut down beside him (AI.recoil): he flinches back, guard up, his blows held, for a moment.
            if (world.Time < (fighter.RecoilUntil ?? 0))
            {
                if (fighter.Defence == null && fighter.Punch == null) IntentFns.Perform(world, fighter, "guard");
                fighter.Move = -ai.Recoil.BackOff;
                fighter.Running = false;
                fighter.JsSet("running");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                fighter.Cooldown = Js.Max(fighter.Cooldown, 0.1);
                return;
            }
            if (style.CouchedCharge != null) style = StyleOrMix(t, fighter.Style);
            // :4843 Forearm weapons (`switches`): the one the distance, or the blows thrown with this one, call for.
            if (SwitchArms(d, world, fighter, style, distance)) style = StyleAt(t, fighter.Style);
            // :4845 A gun: keep away and shoot; once he is in close, drop it and fight mixed.
            StyleRanged gun = style.Ranged != null && fighter.Weapon?.Held == true && fighter.Weapon.Spent != true ? style.Ranged : null;
            // A volley style (`ranged.volley`) shoots that many and then goes in, however far he is.
            bool volleySpent = gun != null && gun.Volley.HasValue && Truthy(gun.Volley.Value) && (fighter.Loosed ?? 0) >= gun.Volley.Value;
            if (gun != null && distance > N(gun.Close) && !volleySpent)
            {
                Gunfight(d, world, fighter, opponent, distance, gun, dt);
                return;
            }
            if (gun != null && !string.IsNullOrEmpty(style.EmptyStyle))
            {
                // A gun that is also a club (the three-eyed gun): a man on him, it is a club now.
                fighter.Weapon.Spent = true;
                fighter.Weapon.JsSet("spent");
                fighter.Style = style.EmptyStyle;
                fighter.AimAt = null;
                fighter.JsSetUndefined("aimAt");
                style = StyleAt(t, fighter.Style);
            }
            else if (gun != null)
            {
                Arms.DropWeapon(world, fighter, "dropped");
                style = StyleOrMix(t, fighter.Style);
                // A style that charges in once the bow is down (`ranged.charge` s): straight at him with the sword drawn.
                if (gun.Charge.HasValue && Truthy(gun.Charge.Value)) fighter.AiCharge = new AiCharge { Until = world.Time + gun.Charge.Value };
            }
            // :4865 A couched point levelled at him and coming: he does not run onto it (AI.offLine), whatever else he meant to do.
            // (Looked for only by a man about to run in: a charger, or one charging in after the bow.)
            bool levelled = false;
            if (fighter.AiCharge != null || (fighter.Body.Inputs.Charging ?? 1) > 1)
            {
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (FoeOf(d, world, fighter, other) && other.Punch?.Spec.Couched != null && other.Punch.Target == fighter.Id && (!fighter.Body.Gear.HeadLocked || InSight(t, fighter, other)))
                    {
                        levelled = true;
                        break;
                    }
                }
            }
            // :4868 Charging in after the bow: flat out until he is within the sword's reach, then the fight.
            if (fighter.AiCharge != null && fighter.Slot == null && !levelled)
            {
                if (world.Time < fighter.AiCharge.Until && distance > Wounding.ReachOf(fighter) * ai.ChargeInto)
                {
                    fighter.Move = 1;
                    fighter.Running = true;
                    fighter.JsSet("running");
                    fighter.Strafe = 0;
                    fighter.JsSet("strafe");
                    return;
                }
                fighter.AiCharge = null;
                fighter.JsSet("aiCharge");
            }
            // :4878 A man on a horse coming at him: braced with a long weapon, or out of its way (riding.js).
            if (opponent.Mount?.State == "up" && fighter.Slot == null)
            {
                RidingFns.StandToRider(d, world, fighter, opponent, style, dt);
                return;
            }
            // :4883 Grabbed by the neck, a brawler grabs back: the mutual tie, trading.
            if (Truthy(style.Attacks, "collarTie") && fighter.Clinch == null && fighter.Punch == null && opponent.Clinch != null && opponent.Clinch.Target == fighter.Id && world.Rng.Next() < ai.TieBackPerSecond * dt)
                IntentFns.Perform(world, fighter, "collarTie");
            // :4885 Facing a gun at a distance, standing off is death: close in, weaving, and charge when near enough.
            // (A man in the ranks keeps his place under their shooting: no charge.)
            bool facingGun = gun == null && fighter.Slot == null && opponent.Weapon?.Held == true && opponent.Weapon.Spec.Ranged == true && opponent.Weapon.Spent != true && opponent.State == "up";
            if (facingGun && distance > ai.GunRush.Within)
            {
                fighter.Move = 1;
                // Flat out all the way in: every stride slower is another shot.
                fighter.Running = true;
                fighter.JsSet("running");
                fighter.Strafe = JsMath.Sin(world.Time * ai.GunRush.Weave + fighter.Id) * 0.8;
                fighter.JsSet("strafe");
                if (fighter.Punch == null && fighter.Rush == null && distance < ai.GunRush.ChargeFrom && world.Rng.Next() < ai.GunRush.ChargePerSecond * dt) IntentFns.Perform(world, fighter, "rush");
                return;
            }
            // :4897 A man who charges (`inputs.charging`, a raider): from well out, he comes on at a run.
            double charging = fighter.Body.Inputs.Charging ?? 1;
            if (charging > 1 && fighter.Slot == null && fighter.Clinch == null && !levelled && distance > Wounding.ReachOf(fighter) + ai.Charging.RunFrom)
            {
                fighter.Move = 1;
                fighter.Running = true;
                fighter.JsSet("running");
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                return;
            }
            // :4905 A display at his man (a style's `display`, physics/display.js), standing off, before the charge.
            if (fighter.Display != null)
            {
                DisplayFns.DisplayMoves(world, fighter, opponent);
                return;
            }
            if (style.Display != null && fighter.Slot == null && ShowOff(d, world, fighter, opponent, style.Display, distance, dt)) return;
            // :4911
            TeamSpacing spacing = TeamSpacingOf(d, world, fighter, opponent);
            fighter.Strafe = spacing.Strafe;
            fighter.JsSet("strafe");
            // In a gang, wait my turn: only the nearest few take him on.
            bool waiting = avenging == null && WaitingTurn(d, world, fighter, opponent);
            if (waiting && random.Next() < ai.RefocusRate * dt)
            {
                fighter.Focus = null;
                fighter.JsSetUndefined("focus");
            }
            bool kicker = (style.Attacks.TryGetValue("roundhouse", out double roundhouse) ? roundhouse : 0) + (style.Attacks.TryGetValue("teep", out double teep) ? teep : 0) > 0.15;
            // :4917 Spells of pressure: for a few seconds the fighter works inside.
            fighter.AiPressure = Js.Max(0, (fighter.AiPressure ?? 0) - dt);
            fighter.JsSet("aiPressure");
            if (fighter.AiPressure == 0 && random.Next() < (style.Pressure ?? 0) * N(plan.Pressure) * ai.PressureSpellsPerShare * dt)
            {
                fighter.AiPressure = ai.PressureSeconds;
                fighter.JsSet("aiPressure");
            }
            bool inside = fighter.AiPressure > 0;
            double reach = Wounding.ReachOf(fighter);
            // :4922 At the half-sword (keepHalfSword): close in, at the short point's reach.
            string half = KeepHalfSword(d, world, fighter, opponent, distance);
            bool atHalf = !string.IsNullOrEmpty(half);
            double? halfRange = atHalf ? (Moves.MoveRange(MoveAt(t, half), fighter.Body, new MoveWeaponOf(fighter.Weapon.Spec)) + opponent.Body.Lengths.HeadRadius) * ai.HalfSword.CloseShare : (double?)null;
            double striking = atHalf ? halfRange.Value : inside ? reach * 0.75 : reach + opponent.Body.Lengths.HeadRadius + ai.RangeExtra + N(plan.Range) + (kicker ? ai.KickerExtra : 0);
            // :4926 Waiting his turn (AI.attackRing): outside his own reach of him and his man's of him, still and facing him, ready to step in.
            double range = waiting ? Js.Max(striking, Wounding.ReachOf(opponent) + fighter.Body.Lengths.HeadRadius + ai.RangeExtra) + ai.WaitingDistance : striking;
            // (The port's own, duel-guard.) A guard held up against him that has stopped his blow is not knocked on again and again: he goes
            // at the man behind it with what everyone has, the shove a man played makes with a press held (control.js pressHeld: the
            // shield's bash, his style's push or kick, else both hands). He must come inside his own weapon to do it, and does so only if
            // he gives no length away by it: the man with much the longer reach (AI.blade outreachedBy) keeps it and goes on striking,
            // the heavier as the guard stays (AI.press guardHeavy). Not at the half-sword, in a clinch, mounted or against a rider.
            string shove = null;
            double shoveReach = 0;
            if (turtled && fighter.AiWalled != null && !atHalf && !waiting && fighter.Clinch == null && fighter.Mount == null && opponent.Mount == null
                && opponent.State == "up" && !(Wounding.ReachOf(fighter) - Wounding.ReachOf(opponent) > ai.Blade.OutreachedBy))
            {
                string name = ShoveOf(t, fighter, style);
                MoveSpec push = MoveAt(t, name);
                if (push != null && !IntentFns.LimbGone(world, fighter, push.Limb))
                {
                    shove = name;
                    shoveReach = Moves.MoveRange(push, fighter.Body, null) + opponent.Body.Lengths.HeadRadius;
                    range = Js.Min(range, shoveReach - ai.RangeSlack);
                }
            }
            if (waiting)
            {
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
                fighter.WaitingAt = world.Time;
            }
            // :4933 His own cadence: spells of moving and of working, in bursts; against a longer reach or a blade, held off out of reach
            // between surges. A machine that knows no fear (`courage` 1) in plate no edge can cut (`cutProof`) walks in under the longer weapon.
            bool fearless = (fighter.Body.Gear.Courage >= 1 && fighter.Body.Gear.CutProof) || Relentless(d, t, fighter);
            bool wary = !waiting && fighter.Clinch == null && !fearless && Outreached(d, fighter, opponent);
            CadenceRates cadence = CadenceOf(d, world, fighter, style, plan, nerve);
            if (pressing && !paced)
            {
                cadence.Work *= ai.Press.Work;
                cadence.Move *= ai.Press.Move;
            }
            bool mayAttack = true;
            // :4944 At grips: in his range, in a clinch, or a blow of his out (AI.hesitation: his comrades follow him in).
            if (fighter.Clinch != null || fighter.Punch != null || distance <= range + ai.RangeSlack)
            {
                fighter.ContactAt = world.Time;
                fighter.JsSet("contactAt");
            }
            if (fighter.Clinch != null && style.ClinchDrive == true) fighter.Move = 1;
            // Short of contact and stalled (AI.hesitation): his feet are holdShort's (a blow only if his man walks onto it).
            else if (!waiting && fighter.Clinch == null && HoldShort(d, world, fighter, opponent, distance, range, dt)) mayAttack = true;
            else if (waiting || fighter.Clinch != null)
            {
                if (distance > range + ai.RangeSlack) fighter.Move = 1;
                else if (distance < range - ai.RangeSlack * 2 && fighter.Clinch == null) fighter.Move = -0.7;
                else fighter.Move *= JsMath.Exp(-dt * 4);
            }
            else if (fighter.Defence == null || (fighter.Defence.Name != "stepBack" && fighter.Defence.Name != "sidestep"))
            {
                mayAttack = CadenceStep(d, world, fighter, opponent, distance, range, wary, cadence, dt, pressing && spacing.KickRoom);
            }
            // :4956 A comrade at his chest between him and his man: he leans in on his back and drives him on (AI.crowd leanWithin).
            if (spacing.LeanOn && fighter.Clinch == null)
            {
                fighter.Leaning = world.Time;
                fighter.Move = 1;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
            }
            // :4963 His man inside his long weapon's head: his hands up the shaft for a short point (AI.chokeUp); room first, then the
            // point (AI.pointRoom). A relentless man makes none: he strikes from where he stands.
            ChokeUp(d, t, fighter, opponent, distance);
            // (Unity's own: a man who means to take hold of him makes none either: in on him as he surges in under a longer weapon (AI.blade), his own still in his hands.)
            bool closes = fighter.ClosesOn == opponent.Id && fighter.Clinch == null;
            bool cramped = closes || Relentless(d, t, fighter) ? false : MakeRoom(d, world, fighter, opponent);
            if (closes && fighter.Defence == null)
            {
                fighter.Move = ai.Blade.SurgeSpeed;
                fighter.Strafe = 0;
                fighter.JsSet("strafe");
            }
            // Relentless: never a step back, and out from a wall at his back (AI.relentless).
            if (Relentless(d, t, fighter)) PressOn(d, world, fighter, opponent);

            // :4970 A shot at his legs, seen a reaction's time after it starts: a blow down into the head that comes in (shotCounter).
            if (opponent.Rush != null && opponent.Rush.Shoot == fighter.Id && opponent.Rush.Met != true && opponent.Rush.T >= ReactionTime(d, t, fighter)) ShotCounter(d, world, fighter, opponent, style, random);
            // :4972 React to a strike once it can be seen coming: after a reaction time that training shortens, and only if not busy
            // throwing one. Only a blow aimed at him; a man in a helm bolted to his breast sees only through its slit; in the saddle he
            // answers only a blow from before him (physics.js inRiderArc).
            Fighter striker = null;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (IntentFns.Hostile(other, fighter) && other.Punch != null && other.Punch.Target == fighter.Id && (!fighter.Body.Gear.HeadLocked || InSight(t, fighter, other)) && RiderReach.InRiderArc(t, fighter, fighter.Mount == null ? null : Fighters.Point(other.X, P.Pelvis)))
                {
                    striker = other;
                    break;
                }
            }
            Punch incoming = striker?.Punch;
            if (incoming != null && fighter.SeenPunch != incoming)
            {
                fighter.SeenPunch = incoming;
                fighter.JsSet("seenPunch");
                fighter.ReactAt = ReactionTime(d, t, fighter) + (random.Next() - 0.5) * 2 * ai.ReactionJitter + (style.ReactionSlow ?? 0) + WORLD.Daze.Reaction * Knocks.DazedShare(fighter) + (incoming.Spec.Art == true ? ai.Art.ReadLate : 0);
                fighter.JsSet("reactAt");
                fighter.Reacted = false;
                fighter.JsSet("reacted");
            }
            // :4985 Seen from when it starts to move, loading included; not while committed.
            // (`incoming?.age ?? incoming?.t`: a Punch's `age` is always a number here, so the `?? t` never reads; undefined is NaN.)
            double seenFor = incoming != null ? incoming.Age : double.NaN;
            // A couched point levelled at him and coming: he does not walk onto it (AI.offLine).
            if (incoming != null && incoming.Spec.Couched != null && fighter.Defence == null && fighter.Move > 0) fighter.Move = 0;
            if (incoming != null && incoming.Spec.Couched != null)
            {
                if (incoming.WatchedFrom == null && (incoming.Driven == true || RiderReach.CouchedGap(world, striker, incoming) <= ai.CouchedWatch)) incoming.WatchedFrom = incoming.Age;
                seenFor = incoming.WatchedFrom == null ? 0 : incoming.Age - incoming.WatchedFrom.Value;
            }
            // :4994 His guard held up (keepGuard) is his answer: it goes to meet the blow as well as he reads it. (Not against a blow
            // that would beat through it, nor one his guard would mostly let through, physics.js guardOverrun: AI.guardFails.)
            if (incoming != null && fighter.Reacted != true && fighter.GuardHeld == true && !IntentFns.Undeflectable(world, striker, fighter) && Wounding.GuardOverrun(world, striker, fighter) < ai.GuardFails)
            {
                fighter.Reacted = true;
                fighter.JsSet("reacted");
                // (Re-timed to this blow by a man who reads it, fresh again: parrykeen.js timedParryAt `held`, AI.guardIntent.)
                double? beatAt = (fighter.Defence?.Name == "weaponBlock" || (fighter.Defence == null && IntentFns.BlockFor(world, fighter) == "weaponBlock")) && fighter.Punch == null
                    ? TimedParryAt(d, world, fighter, incoming, random, new TimedParryOptions { Held = true })
                    : null;
                if (beatAt != null)
                {
                    fighter.AiBeat = new AiBeat { At = beatAt.Value, Punch = incoming, Striker = striker };
                }
            }
            // :5003 A blow seen coming: a trained man does not strike into it, and breaks off his own if it is coming home first (AI.breakOff).
            bool waits = incoming != null && seenFor >= fighter.ReactAt && WaitsOut(d, t, fighter, striker, incoming, random);
            if (waits && fighter.Punch != null) BreakOff(d, fighter, incoming);
            if (incoming != null && fighter.Reacted != true && fighter.Punch == null && !(fighter.Committed > 0) && seenFor >= fighter.ReactAt)
            {
                fighter.Reacted = true;
                fighter.JsSet("reacted");
                // Reeling from a blow, he is slow to cover up. Flinching from a near miss (physics/suppression.js): his guard comes up the less.
                double reeling = Knocks.StaggerShare(fighter, WORLD.Stagger.Defend) * (1 - t.Shot.NearMiss.Defend * Suppression.FlinchShare(fighter));
                // :5102 (night-r2) A round kick at his legs or his body, seen in time: a man trained to it lifts his lead shin into its line (the check).
                if (ChecksKick(d, fighter, style, incoming, reeling, random))
                {
                    IntentFns.Perform(world, fighter, "check", from: striker.Id);
                    return;
                }
                // A heavy blow is watched for, and got out of the way of, more than a light one.
                double heavyBlow = 1 + ai.EvadeHeavy.Defend * Heaviness(d, world, striker, incoming, fighter);
                // An enemy's wolf-brush between his eyes and the striker: he sees the blow late (physics/brush.js BRUSH.screen).
                if (world.BrushBorne == null)
                {
                    bool borne = false;
                    for (int i = 0; i < world.Fighters.Count && !borne; i++) borne = world.Fighters[i].Weapon?.Spec.Brush != null;
                    world.BrushBorne = borne;
                }
                double screen = world.BrushBorne == true && Brush.BrushScreens(world, fighter, striker) ? BrushSpec.Screen : 1;
                if (random.Next() < Js.Min(0.97, N(style.DefendChance) * N(plan.Defend) * (0.6 + 0.6 * ReadingOf(d, fighter)) * reeling * heavyBlow * screen))
                {
                    // A grappler answers a blow by going under it to his man (AI.grapple): the level change, and in on him (grappleUnder).
                    if (GrappleUnder(d, world, fighter, style, random)) return;
                    DefenceChoice choice = ChooseDefence(d, world, fighter, striker, style, incoming, random);
                    string name = choice.Name;
                    double side = choice.Side;
                    // Closing on a heavy blow too fast to stop: under it, rolling (AI.diveRoll).
                    if (DiveUnder(d, world, fighter, striker, incoming, side, random)) return;
                    // Two blades: meet it with one and cut with the other.
                    if (style.Riposte != null && fighter.OffWeapon?.Held == true && Riposte(d, world, fighter, striker, style, distance)) return;
                    // :5023 A trained man answers with his guard, held up through the blows that follow, as often as he is trained to read
                    // them (WORLD.guardRead, keepGuard); a long point he still gets off the line of (AI.offLine).
                    double will = Js.Max(0, Js.Min(1, (fighter.Stamina - WORLD.GuardHeld.WillFrom) / (WORLD.GuardHeld.WillFull - WORLD.GuardHeld.WillFrom)));
                    // (And the more readily the better his blade parries, unless it is a shield he puts up: parrykeen.js parryWilling.)
                    double willing = fighter.Shield != null ? 1 : ParryKeenFns.ParryWilling(d, t, fighter);
                    // (And as much as the blow would do to him: one his own kit turns he takes on it and keeps his breath, guardWorth.)
                    bool guards = !WeaponIntentFns.LongPoint(t, striker, incoming)
                        && random.Next() < WORLD.GuardRead.Chance.Most * GuardWill(d, t, fighter) * (incoming.Spec.Art == true ? ai.Art.GuardRead : 1) * will * (incoming.Spec.Mode == "thrust" ? WORLD.GuardRead.Thrust.Chance : 1)
                            * (1 - Wounding.GuardOverrun(world, striker, fighter)) * willing * GuardWorth(d, t, fighter, striker, incoming);
                    if (guards) name = IntentFns.BlockFor(world, fighter);
                    // (His style's own block too, only as much as the blow is worth meeting, AI.guardIntent.)
                    else if (HandBlock(name) && random.Next() >= GuardWorth(d, t, fighter, striker, incoming)) name = null;
                    // A blade coming is got away from, not blocked with an arm.
                    else if (incoming.Spec.Path == "blade" && wary && name != "sidestep" && !WeaponIntentFns.LongPoint(t, striker, incoming) && random.Next() < ai.Blade.StepBackChance) name = "stepBack";
                    // A relentless man gives no ground to a blow: his guard meets it.
                    if (Relentless(d, t, fighter) && name == "stepBack") name = IntentFns.BlockFor(world, fighter);
                    if (!string.IsNullOrEmpty(name)) IntentFns.Perform(world, fighter, name, side, striker.Id, guards);
                    if (guards)
                    {
                        fighter.GuardHeld = true;
                        fighter.JsSet("guardHeld");
                        // An afraid man keeps his guard up the longer after the blows stop, a confident one drops it sooner to go in.
                        fighter.GuardLinger = ByReading(d, t, fighter, ai.GuardIntent.Linger) * N(plan.Defend) / Js.Max(1e-6, N(basePlan.Defend));
                        fighter.JsSet("guardLinger");
                        fighter.GuardUntil = world.Time + fighter.GuardLinger;
                        fighter.JsSet("guardUntil");
                    }
                    // A trained man may time the beat of his blade on the blow, a deflect if he judges it (parrykeen.js timedParryAt).
                    double? beatAt = name == "weaponBlock" ? TimedParryAt(d, world, fighter, incoming, random) : null;
                    if (beatAt != null)
                    {
                        fighter.AiBeat = new AiBeat { At = beatAt.Value, Punch = incoming, Striker = striker };
                    }
                    // Slip and fire back: the counter comes while the attacker's hand is out.
                    if ((name == "slip" || name == "roll") && random.Next() < Js.Min(0.9, (style.Counter ?? 0) + N(plan.Counter)))
                    {
                        fighter.Cooldown = Js.Min(fighter.Cooldown, 0.12);
                        fighter.AiCombo = null;
                        fighter.JsSet("aiCombo");
                    }
                }
            }

            // :5059 Dazed: he covers up, gives ground a little, and holds his own blows back, the more the more dazed.
            double dazed = Knocks.DazedShare(fighter);
            if (dazed > 0)
            {
                if (fighter.Defence == null && fighter.Punch == null) IntentFns.Perform(world, fighter, "guard");
                fighter.Move *= 1 - 0.5 * dazed;
                if (fighter.Cooldown < 0.05 && random.Next() < dazed) fighter.Cooldown = 0.3;
            }
            if (fighter.Punch != null || fighter.Rush != null || !mayAttack || waits) return;
            // :5067 Never through a team-mate, and not while waiting a turn.
            if (spacing.Blocked || waiting)
            {
                fighter.AiCombo = null;
                fighter.JsSet("aiCombo");
                return;
            }
            // :5072 The rest of a combination follows as soon as the last hand is back.
            if (fighter.AiCombo != null && fighter.AiCombo.Count > 0)
            {
                if (cramped && StrikesWithHead(t, fighter.AiCombo[0])) return;
                if (SwingFouled(world, fighter, MoveAt(t, fighter.AiCombo[0]), opponent) || StrikeFouled(d, world, fighter, MoveAt(t, fighter.AiCombo[0]), opponent))
                {
                    fighter.AiCombo = null;
                    fighter.JsSet("aiCombo");
                    return;
                }
                string next = fighter.AiCombo[0];
                fighter.AiCombo.RemoveAt(0);
                fighter.AiComboStep = N(fighter.AiComboStep) + 1;
                fighter.JsSet("aiComboStep");
                if (!IntentFns.ThrowPunch(world, fighter, next, fighter.AiComboZone)) { fighter.AiCombo = null; fighter.JsSet("aiCombo"); }
                else
                {
                    PlantNearPoint(d, t, fighter, opponent);
                    if (fighter.AiCombo.Count == 0) fighter.Cooldown = NextGap(d, world, fighter, style, plan, cadence);
                }
                return;
            }
            fighter.AiComboStep = 0;
            fighter.JsSet("aiComboStep");
            // :5089 Pressing (AI.press): his man's blow missed and coming back, or a heavy one he is committed to: struck into, once for
            // each. (Seen a reaction's time after it turns back, as any blow is seen.)
            double seenBack = ReactionTime(d, t, fighter);
            Punch whiff = opponent.Punch != null && !opponent.Punch.Landed && opponent.Punch.T > N(opponent.Punch.Spec.ExtendUntil) + seenBack ? opponent.Punch : null;
            // (And his man in the air over a body on the floor, physics/stepover.js: he can neither strike nor guard until he is down.)
            object opened = whiff ?? (opponent.Committed > 0 ? opponent.Punch : null) ?? (opponent.Jump != null && opponent.Jump.Over != null ? (object)opponent.Jump : null);
            if (pressing && spacing.KickRoom && opened != null && !ReferenceEquals(fighter.AiPunished, opened))
            {
                // (`fighter.aiPunished = opened`: his man's blow or his jump, the face of both: IPunished.)
                fighter.AiPunished = (IPunished)opened;
                fighter.JsSet("aiPunished");
                fighter.Cooldown = Js.Min(fighter.Cooldown, ai.Press.Punish);
            }
            // :5099 His man coming in on his longer point: met on it (AI.stopThrust).
            if (!atHalf && StopThrust(d, world, fighter, opponent, new StopThrustOptions { Style = style, Plan = plan, Cadence = cadence, Distance = distance, Cramped = cramped })) return;
            if (fighter.Cooldown > 0) return;
            // (At the half-sword: not till his left hand has the blade, physics.js updateWeapon.)
            if (atHalf && !HalfGripTaken(fighter.Weapon)) return;
            // (duel-guard: within the shove's reach of the guard that stopped him, the shove; what it opens he strikes into as into any
            // opening, AI.press punish.)
            if (shove != null && distance <= shoveReach)
            {
                // (Tried once: a shove he cannot make, winded or his hands not free for it, does not keep him standing inside his own weapon.)
                fighter.AiWalled = null;
                if (IntentFns.ThrowPunch(world, fighter, shove, "body"))
                {
                    fighter.AiCombo = null;
                    fighter.JsSet("aiCombo");
                    fighter.Cooldown = ai.Press.Punish;
                    return;
                }
            }
            // :5104 Choose among the moves that reach from here; in the clinch, knees. (Pressing, timed to where the two of them will be
            // when it is out, AI.press timing; not with a comrade at his shoulder or ahead, AI.kickClearance.)
            bool reachOut = pressing && spacing.KickRoom;
            double closing = reachOut ? ClosingSpeed(fighter, opponent, distance) : 0;
            double timed = closing > ai.Press.TimedFrom && !paced ? closing * ai.Press.Timing : 0;
            // (A blow is thrown at where his man will be when it gets there: as the gap between them opens, whoever opens it, the blow
            // must reach him there, as far as he reads it.)
            double parting = PartingSpeed(fighter, opponent, distance) * Js.Min(1, ReadingOf(d, fighter));
            var choices = new OrderedMap<string, double>(jsObjectKeys: true);
            FitSense fitSeen = null;
            var fitOf = new OrderedMap<string, double>(jsObjectKeys: true);
            // (`Object.entries(half ? { [half]: 1, ...(MOVES.mordschlag ? { mordschlag: AI.halfSword.murder } : {}) } : style.attacks)`: a copy.)
            OrderedMap<string, double> attacks;
            if (atHalf)
            {
                attacks = new OrderedMap<string, double>(jsObjectKeys: true);
                attacks[half] = 1;
                if (t.Moves.All.ContainsKey("mordschlag")) attacks["mordschlag"] = ai.HalfSword.Murder;
            }
            else attacks = style.Attacks;
            var entries = new List<KeyValuePair<string, double>>();
            foreach (KeyValuePair<string, double> entry in attacks) entries.Add(entry); // js-for-of (Object.entries: the copy)
            for (int e = 0; e < entries.Count; e++)
            {
                string name = entries[e].Key;
                double weight = entries[e].Value;
                MoveSpec moveSpec = MoveAt(t, name);
                if (fighter.Clinch != null)
                {
                    if (name == "knee" && spacing.KickRoom) choices[name] = 1;
                    continue;
                }
                if (moveSpec.Kind == "rush")
                {
                    // A charge is its own decision, not a fallback when nothing else reaches. (From as far as the style charges from,
                    // once it has displayed at him, within its display's `charge` s.)
                    bool warned = style.Display == null || world.Time - (fighter.DisplayAt ?? double.NegativeInfinity) < N(style.Display.Charge);
                    if (distance > range - 0.1 && distance < range + (style.ChargeFrom.HasValue && Truthy(style.ChargeFrom.Value) && warned ? style.ChargeFrom.Value : 1.2)
                        && random.Next() < weight * ai.RushPerWeight * (1 + 3 * fighter.Body.Gear.Courage) * charging * dt)
                    {
                        if (IntentFns.ThrowPunch(world, fighter, name)) fighter.Cooldown = ai.RestMin + random.Next() * ai.RestRange;
                        return;
                    }
                    continue;
                }
                if (moveSpec.Kind == "shoot")
                {
                    // A shot at the legs from within its reach (physics/grappling.js shootable), the more readily the more his man throws.
                    if (Grappling.Shootable(t, fighter, opponent)) choices[name] = weight * (opponent.Punch != null ? ai.Grapple.WhileStriking : 1);
                    continue;
                }
                if (moveSpec.Kind == "clinch")
                {
                    // Held by the neck, a brawler grabs back: the mutual tie.
                    bool heldByHim = opponent.Clinch != null && opponent.Clinch.Target == fighter.Id && moveSpec.Hands != null;
                    if (distance < N(fighter.Body.Reach) * 1.05) choices[name] = weight * (heldByHim ? 12 : 2);
                    continue;
                }
                if (!spacing.KickRoom && (moveSpec.Limb.Contains("Foot") || moveSpec.Limb.Contains("Knee"))) continue;
                // (Not with a limb he has lost.)
                if (IntentFns.LimbGone(world, fighter, moveSpec.Limb)) continue;
                Weapon blade = moveSpec.Path == "blade" ? Arms.BladeFor(fighter, moveSpec) : fighter.Weapon;
                WeaponSpec held = blade != null && blade.Held ? blade.Spec : null;
                if (moveSpec.Reach == "weapon" && held == null) continue;
                if (cramped && StrikesWithHead(t, name)) continue;
                // A swing whose wind-up would pass through a man beside or behind him cannot be made where he stands; no blow goes
                // through a comrade standing between him and his man.
                if (SwingFouled(world, fighter, moveSpec, opponent) || StrikeFouled(d, world, fighter, moveSpec, opponent)) continue;
                // (Pressing, a lunging blow is thrown from as far as its step carries him in: AI.press lunge.)
                double moveReach = Moves.MoveRange(moveSpec, fighter.Body, held != null ? new MoveWeaponOf(held) : null) + opponent.Body.Lengths.HeadRadius + (reachOut ? LungeReach(d, moveSpec) + timed * N(moveSpec.ExtendUntil) : 0);
                // Close-range moves only when close; long ones only when there is room. (As the moment fits it: movefit.js.)
                if (distance + parting * N(moveSpec.ExtendUntil) <= moveReach && (moveSpec.Reach != "leg" || distance > N(fighter.Body.Reach) * 0.9))
                {
                    double fit = moveSpec.Fits != null ? MoveFitFns.MoveFit(d, moveSpec, fitSeen ??= FitSense(d, t, fighter, opponent), distance, moveReach) : 1;
                    fitOf[name] = fit;
                    choices[name] = weight * fit;
                }
            }
            // :5159 Holding him by the neck with one hand, the other hammers.
            if (fighter.Clinch != null && style.ClinchStrikes != null)
            {
                bool free = (fighter.Clinch.Hands != null ? fighter.Clinch.Hands.Count : 2) < 2;
                if (free)
                {
                    var hammers = new List<KeyValuePair<string, double>>();
                    foreach (KeyValuePair<string, double> entry in style.ClinchStrikes) hammers.Add(entry); // js-for-of (Object.entries: the copy)
                    for (int h = 0; h < hammers.Count; h++)
                        if (!fighter.Clinch.Hands.Contains(MoveAt(t, hammers[h].Key).Limb.Substring(0, 1))) choices[hammers[h].Key] = hammers[h].Value;
                }
            }
            // :5164
            var drilled = new OrderedMap<string, double>(jsObjectKeys: true);
            foreach (KeyValuePair<string, double> entry in choices) drilled[entry.Key] = entry.Value; // js-for-of (`{ ...choices }`)
            Func<string, double> worth = SenseArmour(d, t, fighter, opponent, choices);
            string move = PickWeighted(choices, random);
            if (string.IsNullOrEmpty(move)) return;
            // Open a combination that starts with a punch that reaches from here (as often as its moves get through his kit).
            List<string> combo = null;
            // (A combination opens as its first move fits the moment: movefit.js.)
            Func<string, double> openerFit = (sequence) => fitOf.TryGetValue(sequence.Split(' ')[0], out double fitted) ? fitted : 1;
            Func<string, double> comboWorth = (sequence) =>
            {
                string[] parts = sequence.Split(' ');
                double total = 0;
                for (int p = 0; p < parts.Length; p++) total += worth(parts[p]);
                return total / sequence.Split(' ').Length;
            };
            OrderedMap<string, double> openers = null;
            if (style.Combos != null && fighter.Clinch == null)
            {
                // (`Object.fromEntries(Object.entries(style.combos).filter(...).map(...))`: every filter first, then every map.)
                var kept = new List<KeyValuePair<string, double>>();
                foreach (KeyValuePair<string, double> entry in style.Combos) // js-for-of (Object.entries: the copy)
                    if (Truthy(choices, entry.Key.Split(' ')[0])) kept.Add(entry);
                openers = new OrderedMap<string, double>(jsObjectKeys: true);
                for (int k = 0; k < kept.Count; k++) openers[kept[k].Key] = kept[k].Value * comboWorth(kept[k].Key) * openerFit(kept[k].Key);
            }
            // :5174 (None open from here: tried as ever, and come to nothing.) As often as its moves are worth what he would throw alone
            // (his drilled choice's worth through the kit, senseArmour).
            var strikes = new List<string>();
            foreach (KeyValuePair<string, double> entry in drilled) // js-for-of (Object.keys: the copy)
                if (MoveAt(t, entry.Key)?.Kind == "strike") strikes.Add(entry.Key);
            double drilledWeight = 0;
            for (int s = 0; s < strikes.Count; s++) drilledWeight += drilled[strikes[s]];
            double alone = 1;
            if (drilledWeight > 0)
            {
                double through = 0;
                for (int s = 0; s < strikes.Count; s++) through += drilled[strikes[s]] * worth(strikes[s]);
                alone = through / drilledWeight;
            }
            double comboOdds = 1;
            if (openers != null && openers.Count > 0)
            {
                // (`Math.max(...Object.keys(openers).map(comboWorth))`: every worth first, then the greatest; NaN if any is.)
                var worths = new List<double>();
                foreach (KeyValuePair<string, double> entry in openers) worths.Add(comboWorth(entry.Key)); // js-for-of (Object.keys: the copy)
                double best = double.NegativeInfinity;
                for (int w = 0; w < worths.Count; w++) best = Js.Max(best, worths[w]);
                comboOdds = Js.Min(1, best / Js.Max(1e-6, alone));
            }
            if (openers != null && random.Next() < (style.ComboChance ?? 0) * comboOdds)
            {
                string sequence = PickWeighted(openers, random);
                if (!string.IsNullOrEmpty(sequence))
                {
                    string[] parts = sequence.Split(' ');
                    move = parts[0];
                    combo = new List<string>();
                    for (int p = 1; p < parts.Length; p++) combo.Add(parts[p]);
                }
            }
            // :5184 Now and then, one big shot instead: a power strike loaded up and thrown alone.
            bool finishing = opponent.Hurt > 0 || opponent.Stagger > 0;
            bool heavy = fighter.Clinch == null && !atHalf && random.Next() < N(plan.Heavy) + (finishing ? ai.FinishingHeavy : 0);
            if (heavy)
            {
                combo = null;
                if (move == "jab" && Truthy(choices, "cross")) move = "cross";
                if (move == "teep" && Truthy(choices, "roundhouse")) move = "roundhouse";
            }
            // (Unity's own: and comes along another line than the feint did, where he has such a blow that reaches: Feints.cs.)
            if (fighter.AiFeintMove != null)
            {
                string other = Feints.OtherLine(t, fighter.AiFeintMove, choices);
                if (other != null) { move = other; combo = null; heavy = false; }
                fighter.AiFeintMove = null;
            }
            MoveSpec spec = MoveAt(t, move);
            string zone = spec.Zones != null ? AimZone(d, world, fighter, opponent, spec, random) : null;
            // (The port's own, duel-feint.) The blow after a feint goes where the feint did not.
            if (fighter.AiFeintZone != null)
            {
                if (zone == fighter.AiFeintZone && spec.Zones != null)
                    for (int z = 0; z < spec.Zones.Length; z++)
                        if (spec.Zones[z] != fighter.AiFeintZone) { zone = spec.Zones[z]; break; }
                fighter.AiFeintZone = null;
            }
            // (duel-feint.) A man whose last blow was turned aside by a guard timed to it does not offer the next one honestly: he begins a
            // stroke to draw that guard and gives it up, as surely as he reads blades himself (WORLD.guardRead: a novice hardly feints),
            // then strikes at another place. A guard pressed at the feint is spent when the true blow comes (its deflect window, and a
            // guard pressed again at once is not fresh: WORLD.deflect spam); a guard only held stops both. The feint costs him its wind
            // and its moment, in which he can be struck. Not a heavy blow, an art, a shot, a couched point; not a stroke with no wind-up to show.
            bool feints = false;
            if (fighter.AiTurned != null)
            {
                // (Only where he has a second line to strike along, another place for the move or another move: shown and struck on the same one, it brings the guard to where the blow comes.)
                // (Nor does a thrust in both hands follow its own feint: it has its reach and its pace from being drawn back, and thrown from where the feint left it falls a hand short, at the length spears fight at.)
                feints = !heavy && (spec.Zones != null && spec.Zones.Length > 1 && !(spec.Mode == "thrust" && spec.Grip == "two") || Feints.OtherLine(t, move, choices) != null) && fighter.Clinch == null && spec.Kind == "strike" && spec.Path != "aim" && spec.Art != true && spec.Couched == null && (spec.Windup ?? 0) > 2 * dt
                    && random.Next() < (WeaponIntentFns.GuardReading(t, fighter) ?? 0);
                fighter.AiTurned = null;
            }
            if (IntentFns.ThrowPunch(world, fighter, move, zone, heavy: heavy, gap: !feints && AimsForGap(d, t, fighter, opponent, spec, zone, random)))
            {
                PlantNearPoint(d, t, fighter, opponent);
                if (feints)
                {
                    fighter.AiFeint = fighter.Punch;
                    fighter.AiFeintT = fighter.Punch.T;
                    fighter.AiFeintZone = zone;
                    fighter.AiFeintMove = move;
                    combo = null;
                }
                fighter.AiCombo = combo;
                fighter.JsSet("aiCombo");
                fighter.AiComboZone = zone;
                fighter.JsSet("aiComboZone");
                fighter.Cooldown = feints || combo != null ? 0 : NextGap(d, world, fighter, style, plan, cadence);
            }
        }
    }
}
