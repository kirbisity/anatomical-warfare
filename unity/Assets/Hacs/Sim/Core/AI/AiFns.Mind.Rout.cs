// src/ai.js's mind, part 2 (slice C8c): the rout, the yield, and fear itself (ai.js:3725-4065, less relentless and knowsNoFear, C8b6's), line
// for line in the source's order. The draws are the world's generator (world.Rng), drawn where and as often as the source draws. Level
// mode's world.stage.rout is the stage's own (Engine/Stage.Hooks.cs AskRout). physics.js legShare is Wounding.LegShare,
// whose legBroken is still WoundsPending's placeholder (A8b-2's swap).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ai.js:3822 trappedShare's result `{ share, captor }`: how trapped he is, 0..1, and the enemy nearest him (null with none near).</summary>
    public struct Trapped
    {
        public double Share;
        public Fighter Captor;
    }

    public static partial class AiFns
    {
        // ---- ai.js:3725 nearestFoeAt, :3756 rallyChanceNow, :3777 crawlShare ----------------------------------------------------------

        /// <summary>ai.js:3725 nearestFoeAt: how far the nearest enemy still up is (m; Infinity if none).</summary>
        public static double NearestFoeAt(AiData d, World world, Fighter fighter)
        {
            double nearest = double.PositiveInfinity;
            for (int i = 0; i < world.Fighters.Count; i++)   // js-for-of
            {
                Fighter other = world.Fighters[i];
                if (!FoeOf(d, world, fighter, other) || other.State != "up") continue;
                nearest = Js.Min(nearest, JsMath.Hypot(HipX(other) - HipX(fighter), HipZ(other) - HipZ(fighter)));
            }
            return nearest;
        }

        /// <summary>ai.js:3756 rallyChanceNow: rallyChance, a side beaten coming back the less (AI.rout beaten).</summary>
        public static double RallyChanceNow(AiData d, World world, Fighter fighter) =>
            RallyChance(d, world.Tables, fighter) * (SideBeaten(d, world, fighter.Corner) ? d.Ai.Ai.Rout.Rally.Beaten : 1);

        /// <summary>
        /// ai.js:3777 crawlShare: the chance a man breaking goes down to crawl rather than run (AI.rout crawl): the hurt, the spent and the most
        /// afraid go down. `breakAt` null: AI.panic.breakAt (the source's default).
        /// </summary>
        public static double CrawlShare(AiData d, World world, Fighter fighter, double? breakAt = null)
        {
            double at = breakAt ?? d.Ai.Ai.Panic.BreakAt;
            AiRoutCrawl spec = d.Ai.Ai.Rout.Crawl;
            double hurt = Js.Max(HurtShare(d, world.Tables, fighter), Wounding.LegShare(world, fighter));
            // (`fighter.stamina ?? 1`: the census' Fighter always holds a number.)
            double tired = 1 - Js.Max(0, Js.Min(1, fighter.Stamina));
            double afraid = Js.Max(0, Js.Min(1, ((fighter.Fear ?? 0) - at) / Js.Max(1e-6, 1 - at)));
            return Js.Min(spec.Most, spec.Share + spec.Hurt * hurt + spec.Tired * tired + spec.Afraid * afraid);
        }

        // ---- ai.js:3790 rout ------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3790 rout: a broken man of a big side runs for its rear, at a broken man's pace (AI.rout `pace`). Once at the edge with no enemy
        /// near, he comes back (rallyChance) or leaves the field: never stands there. True while this has him.
        /// </summary>
        public static bool Rout(AiData d, World world, Fighter fighter, Fighter opponent, double dt)
        {
            AiRout spec = d.Ai.Ai.Rout;
            Side side = SideOf(world, fighter.Corner);
            // An open arena (level mode) is never fled over: a stage's garrison runs for its section's rear instead (levelmode/awareness.js).
            // (`world.stage?.rout?.(world, fighter, opponent) ?? false`.)
            if (world.Arena.Open == true) return world.Stage?.Rout != null && StageHooks.AskRout(world, fighter, opponent);
            if (side?.Rear == null || side.Men < spec.MinSide) return false;
            if (GivesUp(d, world, fighter, dt)) return true;
            double[] at = { HipX(fighter), HipZ(fighter) };
            double halfX = world.Arena.HalfX;
            double halfZ = world.Arena.HalfZ;
            double nearest = opponent != null ? JsMath.Hypot(HipX(opponent) - at[0], HipZ(opponent) - at[1]) : double.PositiveInfinity;
            if (AtFieldEdge(d, world, fighter) && nearest > spec.ClearOf)
            {
                // Clear of them, the edge of the field before him: back in, or away for good.
                if (world.Rng.Next() < RallyChanceNow(d, world, fighter))
                {
                    ComeBack(d, world, fighter);
                    return false;
                }
                LeaveField(world, fighter, "flees the field");
                return true;
            }
            // Pressed close, he first gets clear of the man on him.
            if (nearest < d.Ai.Ai.Passive.SafeDistance) return false;
            double margin = spec.Edge * 0.5;
            fighter.GoTo = new[] { Js.Max(-(halfX - margin), Js.Min(halfX - margin, at[0] + side.Rear[0] * 30)), 0, Js.Max(-(halfZ - margin), Js.Min(halfZ - margin, at[1] + side.Rear[1] * 30)) };
            fighter.Move = spec.Pace;
            fighter.Running = fighter.Stamina > d.Ai.Ai.Passive.RunWhile;
            return true;
        }

        // ---- ai.js:3822 trappedShare, :3848 givesUp, :3860 yieldTo ------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3822 trappedShare: how trapped a broken man running is, 0..1 (AI.yield), and the enemy nearest him: nothing with no enemy within
        /// `cornered` m; else the most of being caught (`least`), his wind gone, his hurt, the edge at his back, a rider on him, a crowd round him.
        /// </summary>
        public static Trapped TrappedShare(AiData d, World world, Fighter fighter)
        {
            AiYield spec = d.Ai.Ai.Yield;
            double atX = HipX(fighter), atZ = HipZ(fighter);
            Fighter nearest = null;
            double apart = double.PositiveInfinity;
            double round = 0;
            bool rider = false;
            for (int i = 0; i < world.Fighters.Count; i++)   // js-for-of
            {
                Fighter other = world.Fighters[i];
                if (!FoeOf(d, world, fighter, other) || other.State != "up" || other.Panicked == true || other.Yielded != null || IntentFns.CrawlingAway(other) || other.Dormant == true || other.Hidden == true) continue;
                double distance = JsMath.Hypot(HipX(other) - atX, HipZ(other) - atZ);
                if (distance > spec.Cornered) continue;
                round += 1;
                if (other.Mount != null) rider = true;
                if (distance < apart)
                {
                    apart = distance;
                    nearest = other;
                }
            }
            if (nearest == null) return new Trapped { Share = 0, Captor = null };
            Tables t = world.Tables;
            // (`fighter.stamina ?? 1`: the census' Fighter always holds a number.)
            double tired = Js.Max(0, Js.Min(1, 1 - fighter.Stamina / spec.Spent));
            double hurt = Js.Min(1, spec.Hurt * Js.Max(HurtShare(d, t, fighter), Wounding.LegShare(world, fighter)));
            double noWayOut = AtFieldEdge(d, world, fighter) || rider || round >= spec.Crowd ? 1 : 0;
            return new Trapped { Share = Js.Max(Js.Max(Js.Max(spec.Least, tired), hurt), noWayOut), Captor = nearest };
        }

        /// <summary>ai.js:3848 givesUp: a broken man running, caught: whether he gives himself up this step (AI.yield), and if so, does.</summary>
        public static bool GivesUp(AiData d, World world, Fighter fighter, double dt)
        {
            if (fighter.Mount != null || fighter.Crawling == true || fighter.State != "up" || !Truthy(dt)) return false;
            Trapped trapped = TrappedShare(d, world, fighter);
            if (trapped.Captor == null || world.Rng.Next() >= d.Ai.Ai.Yield.Rate * trapped.Share * dt) return false;
            YieldTo(d, world, fighter, trapped.Captor);
            return true;
        }

        /// <summary>
        /// ai.js:3860 yieldTo: he gives himself up to `captor` (AI.yield): whatever is in his hands thrown down, his guard dropped, standing still;
        /// spared or not by the captor's army's quarter (grantsQuarter), decided now.
        /// </summary>
        public static void YieldTo(AiData d, World world, Fighter fighter, Fighter captor)
        {
            bool spared = GrantsQuarter(d, world, captor.Corner, fighter);
            fighter.Yielded = new Yielded { Time = world.Time, To = captor.Id };
            fighter.Punch = null;
            fighter.JsSet("punch");
            fighter.Clinch = null;
            fighter.JsSet("clinch");
            if (Held(fighter)) Arms.DropWeapon(world, fighter, "dropped");
            if (fighter.Shield != null) Arms.DropShield(world, fighter, "dropped");
            GiveUpGuard(fighter);
            StandStill(fighter);
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "yield", Fighter = fighter.Id, Attacker = captor.Id, Effects = new List<string> { spared ? "yields, and is taken" : "yields, and is given no quarter" } });
        }

        // ---- ai.js:3905 fearTarget, :3933 fieldFelt ---------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3905 fearTarget: what he fears now, 0..1: being outmatched (`nerve`), the weapon (`dread`), being hurt and broken, his side's
        /// state and the strength before him (fieldFelt); all multiplied by how outmatched he is, damped by armour, adrenaline, the ring, the
        /// ranks and his side's discipline.
        /// </summary>
        public static double FearTarget(AiData d, World world, Fighter fighter, double nerve, Fighter opponent)
        {
            AiPanic spec = d.Ai.Ai.Panic;
            Tables t = world.Tables;
            double outmatched = Outmatched(d, fighter, nerve, opponent);
            double dread = opponent != null ? WeaponDread(d, fighter, opponent) : 0;
            Leader leader = null;
            if (world.Leaders != null) world.Leaders.TryGetValue(fighter.Corner, out leader);
            double shaken = leader != null && leader.Shaken ? spec.StandardDown : 0;
            double legs = (IntentFns.LegGone(world, fighter, "l") ? 1 : 0) + (IntentFns.LegGone(world, fighter, "r") ? 1 : 0);
            // A limb broken or cut off: fear while it lasts, and the shock of losing it (maiming.js), fading.
            double broken = BrokenArms(t, fighter) * spec.BrokenArm + legs * spec.BrokenLeg + Maiming.MaimFear(t, new MaimShockOf(fighter), world.Time);
            // (The field round him read afresh, or, by a man the player does not see deciding, as he last looked round: AI.perceive.)
            double[] field = FieldFelt(d, world, fighter);
            // (Unity's own: the enemy before him felt once, as the man (outmatched) or as the knot he comes with (standing), whichever is the worse; they were added, so a knight
            // among knights was feared twice over. His own men stronger about him steady him as before.)
            double enemy = spec.Outmatched * outmatched - Js.Min(spec.Outmatched * outmatched, Js.Max(0, field[2]));
            double felt = enemy + spec.Armed * dread + spec.Hurt * HurtShare(d, t, fighter) + shaken + broken;
            for (int k = 0; k < field.Length; k += 1) felt += field[k];
            // How outmatched he is multiplies the rest, a little less before a blow has landed.
            double blows = Js.Min(1, (fighter.AiFelt?.Count ?? 0) / spec.Proven);
            double mismatch = Js.Min(1, outmatched + dread) * (spec.UnprovenMismatch + (1 - spec.UnprovenMismatch) * blows);
            AiAdrenaline adrenaline = d.Ai.Ai.Adrenaline;
            double rush = adrenaline.Nerve + (adrenaline.NerveOutmatched - adrenaline.Nerve) * mismatch;
            double ring = opponent != null && RingBout(world, fighter, opponent) ? spec.Ring : 1;
            // In his place in a drilled formation (a slot: his kit's drill, or his side's by its level), the ranks hold him.
            double ranks = fighter.Slot != null && FormationOf(world, fighter.Formation) != null ? spec.Drilled : 1;
            double discipline = 1 - d.Ai.Ai.Morale.Discipline * DisciplineOf(world, fighter);
            return Js.Max(0, Js.Min(1, spec.Felt * felt * (1 + spec.Mismatch * mismatch) * (1 - fighter.Body.Gear.Courage) * (1 - rush * (fighter.Adrenaline ?? 0)) * ring * ranks * discipline));
        }

        /// <summary>maiming.js maimFear's view of the engine's Fighter (the IMaimFighter seam is C7.1's): the two fields it reads, nothing else.</summary>
        private sealed class MaimShockOf : IMaimFighter
        {
            private readonly Fighter _fighter;

            public MaimShockOf(Fighter fighter)
            {
                _fighter = fighter;
            }

            public double? MaimShock
            {
                get => _fighter.MaimShock;
                set => throw new InvalidOperationException("ai.js fearTarget's maimFear writes nothing");
            }

            public double? MaimShockAt
            {
                get => _fighter.MaimShockAt;
                set => throw new InvalidOperationException("ai.js fearTarget's maimFear writes nothing");
            }

            public IMaimBody Body => throw new InvalidOperationException("ai.js fearTarget's maimFear reads only maimShock and maimShockAt");
            public string State => throw new InvalidOperationException("ai.js fearTarget's maimFear reads only maimShock and maimShockAt");
            public double? Bleed => throw new InvalidOperationException("ai.js fearTarget's maimFear reads only maimShock and maimShockAt");
            public double? Adrenaline => throw new InvalidOperationException("ai.js fearTarget's maimFear reads only maimShock and maimShockAt");

            public List<FighterVessel> Vessels
            {
                get => throw new InvalidOperationException("ai.js fearTarget's maimFear reads only maimShock and maimShockAt");
                set => throw new InvalidOperationException("ai.js fearTarget's maimFear writes nothing");
            }
        }

        /// <summary>
        /// ai.js:3933 fieldFelt: the fear he reads off the field round him (his side's state, the men round him, the strength before him, the
        /// general, a charge's shock, a volley's), kept in `fighter.fieldFear`; a man not perceived reads it again only every `appraiseEvery` s.
        /// </summary>
        public static double[] FieldFelt(AiData d, World world, Fighter fighter)
        {
            FieldFear kept = fighter.FieldFear;
            if (fighter.Unperceived == true && kept != null && world.Time >= kept.At && world.Time - kept.At < d.Ai.Ai.Perceive.AppraiseEvery) return kept.Terms;
            double rout = RoutFear(d, world, fighter), company = CompanyFear(d, world, fighter), standing = StandingFear(d, world, fighter), exchange = ExchangeFear(d, world, fighter);
            double general = GeneralFear(d, world, fighter), shock = ShockFear(d, world, fighter), volley = VolleyFear(world, fighter);
            // (His own last one written over, all of it read by now: a man reads the field anew every step.)
            if (kept?.Terms == null || kept.Terms.Length != 7) kept = new FieldFear { Terms = new double[7] };
            double[] terms = kept.Terms;
            terms[0] = rout;
            terms[1] = company;
            terms[2] = standing;
            terms[3] = exchange;
            terms[4] = general;
            terms[5] = shock;
            terms[6] = volley;
            FallOnce(d, world, fighter, terms);
            kept.At = world.Time;
            fighter.FieldFear = kept;
            return terms;
        }

        /// <summary>
        /// The same fall felt once (Unity's own). The source reads one man's death four ways and adds them: his side's share down (losses), what went of it in the last
        /// seconds (shock), the exchange, and the fallen he sees round him; so four men dead of thirty were most of a breaking fear in every man of the side at the same
        /// moment, wherever he stood, and it went all at once. Here the news weighs as its worst reading, whichever that is for him, and the enemy's falls hearten him as their best.
        /// </summary>
        private static void FallOnce(AiData d, World world, Fighter fighter, double[] terms)
        {
            Side side = SideOf(world, fighter.Corner);
            if (side == null || side.Men < d.Ai.Ai.Rout.MinSide) return;
            double tally = TallyFear(d, side), near = KillingFear(d, world, fighter), exchange = terms[3];
            terms[0] -= LossesFear(d, side) + ShockOfLosses(d, side);
            terms[1] -= near;
            terms[3] = Js.Max(tally, Js.Max(near, exchange)) + Js.Min(0, Js.Min(near, exchange));
        }

        // ---- ai.js:3958 feelFear --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3958 feelFear: fear, settling towards what he feels now; past breaking point he may break (unless adrenaline holds him), and
        /// once calm again he recovers. Writes the man (fear, adrenaline, panicked, the times), may drop his weapon and shield and draw.
        /// </summary>
        public static void FeelFear(AiData d, World world, Fighter fighter, double nerve, double dt, Fighter opponent = null)
        {
            AiPanic spec = d.Ai.Ai.Panic;
            Tables t = world.Tables;
            // A machine (`gear.machine`: a robot) has no morale: it is never afraid and never runs; it fights until it is destroyed.
            if (fighter.Body.Gear.Machine)
            {
                fighter.Fear = 0;
                fighter.Panicked = false;
                return;
            }
            fighter.Adrenaline = (fighter.Adrenaline ?? 0) * JsMath.Pow(0.5, dt / d.Ai.Ai.Adrenaline.HalfLife);
            // On his own ground, or relentless: no fear, no breaking (a broken leg still puts him on his knees).
            if (KnowsNoFear(d, world, fighter))
            {
                fighter.Fear = 0;
                fighter.Panicked = false;
                CrawlOnBrokenLimb(d, world, fighter, dt);
                return;
            }
            // His side's last charge (finalcharge.js): for its first seconds no fear, and the broken still on the field turn and go in with the
            // rest; then it comes back, a share of it at a time (finalChargeNerve).
            double lastCharge = FinalChargeFns.FinalChargeNerve(d, world, fighter.Corner);
            if (lastCharge == 0 && fighter.Fled != true)
            {
                fighter.Fear = 0;
                if (fighter.Panicked == true)
                {
                    fighter.Panicked = false;
                    fighter.CalmFor = 0;
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "rally", Fighter = fighter.Id, Effects = new List<string> { "turns back for the last charge" } });
                }
                CrawlOnBrokenLimb(d, world, fighter, dt);
                return;
            }
            // Come back from a rout, he has talked himself into it: for a while he feels it the less (AI.rout rally).
            double steadied = world.Time < (fighter.SteadyUntil ?? double.NegativeInfinity) ? 1 - d.Ai.Ai.Rout.Rally.Steadied : 1;
            double target = FearTarget(d, world, fighter, nerve, opponent) * steadied * lastCharge;
            fighter.Fear = (fighter.Fear ?? 0) + (target - (fighter.Fear ?? 0)) * Js.Min(1, dt / spec.Settle);
            // The shock of a limb lost (maiming.js) is felt at once, not over `settle` s: whether he breaks is decided in the first moments.
            if (fighter.MaimShockAt.HasValue && fighter.MaimFeltAt != fighter.MaimShockAt)
            {
                fighter.MaimFeltAt = fighter.MaimShockAt;
                fighter.Fear = Js.Max(fighter.Fear.Value, target);
            }
            // Adrenaline holds him from breaking: easily in an even fight, hardly against a much deadlier man.
            double mismatch = Js.Min(1, Outmatched(d, fighter, nerve, opponent) + (opponent != null ? WeaponDread(d, fighter, opponent) : 0));
            bool held = fighter.Adrenaline.Value > spec.AdrenalineHolds + (d.Ai.Ai.Adrenaline.HoldsOutmatched - spec.AdrenalineHolds) * mismatch;
            double shaky = Js.Max(spec.BreakAtLeast, spec.BreakAt - spec.BrokeBefore * (fighter.Panics ?? 0));
            double breakAt = shaky + (1 - shaky) * d.Ai.Ai.Morale.BreakLater * DisciplineOf(world, fighter);
            if (fighter.Panicked != true)
            {
                if (!held && (Breaks(d, world, fighter, breakAt, dt) || FollowsRunners(d, world, fighter, dt)))
                {
                    fighter.Panicked = true;
                    fighter.Panics = (fighter.Panics ?? 0) + 1;
                    fighter.CalmFor = 0;
                    fighter.Punch = null;
                    fighter.JsSet("punch");
                    fighter.Clinch = null;
                    fighter.JsSet("clinch");
                    // Whatever is in his hands goes: he runs. Most throw the shield too (AI.rout flight).
                    if (Held(fighter)) Arms.DropWeapon(world, fighter, "dropped");
                    if (fighter.Shield != null && world.Rng.Next() < d.Ai.Ai.Rout.Flight.ShieldDrop) Arms.DropShield(world, fighter, "dropped");
                    GiveUpGuard(fighter);
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "panic", Fighter = fighter.Id, Effects = new List<string> { "breaks and runs" } });
                    fighter.ShakyUntil = null;
                    fighter.JsSetUndefined("shakyUntil");
                    fighter.SteadyUntil = null;
                    fighter.JsSetUndefined("steadyUntil");
                    // In a battle the hurt, the spent and the most afraid go down on their knees and crawl; the rest run (AI.rout crawl).
                    if (BattleField(d, world, fighter) && fighter.Mount == null && world.Rng.Next() < CrawlShare(d, world, fighter, breakAt)) IntentFns.StartCrawl(world, fighter, "crawls away in the rout");
                }
                CrawlOnBrokenLimb(d, world, fighter, dt);
                return;
            }
            // Badly hurt as well as broken: down on his knees, crawling for safety.
            AiCrawl crawl = d.Ai.Ai.Crawl;
            double severity = Js.Max(HurtShare(d, t, fighter), Wounding.LegShare(world, fighter));
            if (fighter.State == "up" && fighter.Crawling != true && severity > crawl.From)
            {
                double rate = crawl.Rate * ((severity - crawl.From) / (1 - crawl.From)) * (1 - crawl.Adrenaline * fighter.Adrenaline.Value);
                if (world.Rng.Next() < rate * dt) IntentFns.StartCrawl(world, fighter, "crawls away");
            }
            CrawlOnBrokenLimb(d, world, fighter, dt);
            // Running, he defends nothing (AI.rout flight).
            GiveUpGuard(fighter);
            // Once off the field he stays off.
            if (fighter.Fled == true) return;
            fighter.CalmFor = fighter.Fear < spec.CalmAt ? (fighter.CalmFor ?? 0) + dt : 0;
            if (held || fighter.CalmFor > spec.CalmSeconds)
            {
                // (Fear put him on his knees and it is gone: he gets up, or, his legs not having it yet, tries again in a while, broken till then.)
                if (CrawlsAfraid(d, world, fighter) && (world.Time < (JsValueRead.Number(fighter.CrawlRetryAt) ?? 0) || !Timers.RetryFromKnees(world, fighter))) return;
                fighter.Panicked = false;
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "rally", Fighter = fighter.Id, Effects = new List<string> { held ? "adrenaline: fights on" : "steadies" } });
            }
        }
    }
}
