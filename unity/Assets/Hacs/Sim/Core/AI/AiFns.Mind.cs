// src/ai.js's mind, part 1 (slice C8c): a man's nerve against his man (confidence, numbersNerve, ai.js:2321-2364) and what he reads off the
// field round him (routFear to knotEnemy, ai.js:3211-3466), line for line in the source's order. The rout, the yield and fear itself are in
// AiFns.Mind.Rout.cs. Keys the census never saw are
// read as absent through a named stand-in (D19; AiMindGoldenTests is their tripwire): world.verdict and world.verdictPending (battleend.js).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:2321 confidence, :2345 numbersNerve ---------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:2321 confidence: how sure he is of himself against this man, -1..1: his punch against the man's, by the threat each sees and,
        /// as blows land, by what they have done (aiDealt, aiFelt); good armour is courage, a longer reach is fear; with a world, the heads on
        /// each side (numbersNerve). (No caller passes no world; physics.js strikeThreat's port reads the tables through it.)
        /// </summary>
        public static double Confidence(AiData d, Fighter fighter, Fighter opponent, World world = null)
        {
            if (world == null) throw new NotPortedException("ai.js:2321 confidence with no world: Wounding.StrikeThreat (physics.js strikeThreat) reads the tables through the world");
            AiTable ai = d.Ai.Ai;
            double mine = Judged(ai, Wounding.StrikeThreat(world, fighter, opponent), fighter.AiDealt?.Count, fighter.AiDealt?.Sum);
            double theirs = Judged(ai, Wounding.StrikeThreat(world, opponent, fighter), fighter.AiFelt?.Count, fighter.AiFelt?.Sum);
            double nerve = JsMath.Log(mine / theirs) / JsMath.Log(ai.ConfidenceRatio);
            // Good armour is courage.
            nerve += fighter.Body.Gear.Courage;
            // A longer reach is frightening in itself: he can hit me before I can hit him.
            nerve -= ai.ReachFear * Js.Max(0, Wounding.ReachOf(opponent) - Wounding.ReachOf(fighter));
            // Outnumbering is courage, a little; being outnumbered, fear (AI.numbers).
            nerve += NumbersNerve(d, world, fighter.Corner, opponent.Corner);
            return Js.Max(-1, Js.Min(1, nerve));
        }

        /// <summary>confidence's `judged(looks, memory)`: the threat he sees, and as shots have landed, what they did (a clean shot's average, scaled to a power shot).</summary>
        private static double Judged(AiTable ai, double looks, double? count, double? sum)
        {
            // (`!memory?.count`: no memory, or a count of 0 or NaN.)
            if (!count.HasValue || !Truthy(count.Value)) return looks;
            double weight = count.Value / (count.Value + ai.ExperienceShots);
            return looks * (1 - weight) + Js.Max(looks * 0.25, 1.6 * (sum.Value / count.Value)) * weight;
        }

        /// <summary>
        /// ai.js:2345 numbersNerve: what the heads on each side do to the nerve of a man of `mine` against `theirs` (AI.numbers): each doubling
        /// counting less than the last, to `most`; as much as the men of the many are a match for the men of the few (world.sides' strength).
        /// </summary>
        public static double NumbersNerve(AiData d, World world, string mine, string theirs)
        {
            AiNumbers spec = d.Ai.Ai.Numbers;
            double ours = Js.Max(1, StandingOf(world, mine));
            double others = Js.Max(1, StandingOf(world, theirs));
            if (ours == others) return 0;
            double doublings = Math.Abs(JsMath.Log2(ours / others));
            string many = ours > others ? mine : theirs;
            string few = ours > others ? theirs : mine;
            double? manyMean = SideMean(world, many);
            double? fewMean = SideMean(world, few);
            // (`mean(many) && mean(few)`: a mean of null, 0 or NaN is no match.)
            double match = manyMean.HasValue && Truthy(manyMean.Value) && fewMean.HasValue && Truthy(fewMean.Value) ? Js.Min(1, manyMean.Value / fewMean.Value) : 1;
            return Js.Sign(ours - others) * spec.Most * (doublings / (doublings + spec.Half)) * match;
        }

        /// <summary>numbersNerve's `mean(corner)`: a side's average strength (`side.fighting ? side.strength / side.fighting : null`).</summary>
        private static double? SideMean(World world, string corner)
        {
            Side side = SideOf(world, corner);
            return side != null && Truthy(side.Fighting) ? side.Strength / side.Fighting : (double?)null;
        }

        /// <summary>`world.sides?.[corner]`.</summary>
        private static Side SideOf(World world, string corner) => world.Sides != null && corner != null && world.Sides.TryGetValue(corner, out Side side) ? side : null;

        // ---- ai.js:3211 routFear, :3225 sideBeaten ----------------------------------------------------------------------------------------

        /// <summary>ai.js:3211 routFear: fear from how his side goes (its men down, its shock, beaten) and his own broken near him; only in a side big enough.</summary>
        public static double RoutFear(AiData d, World world, Fighter fighter)
        {
            AiRout spec = d.Ai.Ai.Rout;
            Side side = SideOf(world, fighter.Corner);
            if (side == null || side.Men < spec.MinSide) return 0;
            double losses = LossesFear(d, side);
            double shock = ShockOfLosses(d, side);
            double beaten = SideBeaten(d, world, fighter.Corner) ? spec.Beaten : 0;
            return losses + shock + beaten + Js.Min(spec.ContagionMost, spec.Contagion * RunnersSeen(d, world, fighter));
        }

        /// <summary>AI.rout `losses`: fear of the share of his side down, whenever it went.</summary>
        private static double LossesFear(AiData d, Side side)
        {
            AiRout spec = d.Ai.Ai.Rout;
            return spec.Losses * Js.Max(0, Js.Min(1, (side.Lost - spec.LossesFrom) / (spec.LossesFull - spec.LossesFrom)));
        }

        /// <summary>AI.morale `shock`: fear of what went of his side in the last few seconds.</summary>
        private static double ShockOfLosses(AiData d, Side side) => d.Ai.Ai.Morale.Shock * Js.Min(1, side.Shock / d.Ai.Ai.Morale.ShockFull);

        private static double TallyFear(AiData d, Side side) => Js.Max(LossesFear(d, side), ShockOfLosses(d, side));

        /// <summary>battleend.js `world.verdict` (the census's Verdict, A11c): its winner, or null with no verdict.</summary>
        internal static BattleCall VerdictOf(World world) => world.Verdict != null ? new BattleCall(world.Verdict.Winner) : null;

        /// <summary>battleend.js `world.verdictPending` (the census's VerdictPending, A11c): its winner, or null with no defeat standing.</summary>
        internal static BattleCall VerdictPendingOf(World world) => world.VerdictPending != null ? new BattleCall(world.VerdictPending.Winner) : null;

        /// <summary>What sideBeaten reads of a battle's call (world.verdict, world.verdictPending): its winner. A stand-in's type until the census has one.</summary>
        internal sealed class BattleCall
        {
            public readonly string Winner;

            public BattleCall(string winner)
            {
                Winner = winner;
            }
        }

        /// <summary>
        /// ai.js:3225 sideBeaten: whether `corner`'s side is beaten (AI.rout beaten): the battle's defeat called against it, or its verdict, the
        /// other side the winner (a draw beats nobody). Both keys are absent from every world the census saw (VerdictOf, VerdictPendingOf).
        /// </summary>
        public static bool SideBeaten(AiData d, World world, string corner)
        {
            BattleCall call = VerdictOf(world) ?? VerdictPendingOf(world);
            return !string.IsNullOrEmpty(call?.Winner) && call.Winner != corner && (corner == "red" || corner == "blue");
        }

        // ---- ai.js:3245 pastFighting -----------------------------------------------------------------------------------------------------

        /// <summary>ai.js:3245 pastFighting: past fighting, left alone by the enemy: crawling away, or yielded and spared (AI.yield, AI.quarter).</summary>
        public static bool PastFighting(Fighter fighter) => IntentFns.CrawlingAway(fighter) || (fighter.Yielded != null && fighter.Spared == true);

        // ---- ai.js:3254 companyFear ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3254 companyFear: fear from the men round him (AI.morale): alone or among his own, before a drilled body of theirs, the killing
        /// round him (his own down against theirs); in a battle (a side of rout.minSide or more).
        /// </summary>
        public static double CompanyFear(AiData d, World world, Fighter fighter)
        {
            AiMorale spec = d.Ai.Ai.Morale;
            Side side = SideOf(world, fighter.Corner);
            if (side == null || side.Men < d.Ai.Ai.Rout.MinSide) return 0;
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] at = v.Of(HipX(fighter), HipZ(fighter), 0);
            double friends = 0;
            double formed = 0;
            // (Within a think, only the men in the grid's cells round him can be within `near`.)
            List<double> around = MenAround(d, world, world.Engine.Ai.NearGrid, at[0], at[1], spec.Near, false);
            int count = around != null ? around.Count : world.Fighters.Count;
            for (int k = 0; k < count; k += 1)
            {
                Fighter other = world.Fighters[around != null ? (int)around[k] : k];
                if (other == fighter || other.State != "up" || other.Crawling == true || other.Fled == true || other.Dormant == true || other.Hidden == true) continue;
                if (JsMath.Hypot(HipX(other) - at[0], HipZ(other) - at[1]) > spec.Near) continue;
                if (other.Corner == fighter.Corner) friends += other.Panicked == true ? 0 : 1;
                // Men in their places in a drilled body before him: a wall of them that does not give way.
                else if (IntentFns.Hostile(other, fighter) && other.Panicked != true && other.Slot != null && FormationOf(world, other.Formation) != null) formed += 1;
            }
            double fear = friends != 0 ? -Js.Min(spec.SupportMost, spec.Support * friends) : spec.Alone;
            fear += Js.Min(spec.FormedMost, spec.Formed * formed);
            v.Release(mark);
            return fear + KillingFear(d, world, fighter);
        }

        /// <summary>companyFear's exchange where he stands: his own down round him, lately, against theirs; more of his, fear, more of theirs, heart.</summary>
        private static double KillingFear(AiData d, World world, Fighter fighter)
        {
            AiMorale spec = d.Ai.Ai.Morale;
            Side side = SideOf(world, fighter.Corner), others = SideOf(world, fighter.Corner == "red" ? "blue" : "red");
            V3Pool v = world.Engine.Physics.Vec;
            int mark = v.Mark();
            double[] at = v.Of(HipX(fighter), HipZ(fighter), 0);
            double net = FallenSeen(d, world, side?.Fallen, at) - FallenSeen(d, world, others?.Fallen, at);
            v.Release(mark);
            return net > 0 ? Js.Min(spec.FallenMost, spec.Fallen * net) : -Js.Min(spec.FelledMost, spec.Felled * -net);
        }

        /// <summary>`world.formations?.[key]` (a JS object read by a key that may be undefined: none then).</summary>
        private static Formation FormationOf(World world, string key) => world.Formations != null && key != null && world.Formations.TryGetValue(key, out Formation formation) ? formation : null;

        // ---- ai.js:3298 exchangeFear -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3298 exchangeFear: fear from how the fight is going (AI.exchange): his side's men gone down lately against theirs, each by his
        /// worth, as the log of the one over the other; past `parity`, fear (losing) or steadiness (winning). In a battle only.
        /// </summary>
        public static double ExchangeFear(AiData d, World world, Fighter fighter)
        {
            AiExchange spec = d.Ai.Ai.Exchange;
            Side side = SideOf(world, fighter.Corner);
            Side other = SideOf(world, fighter.Corner == "red" ? "blue" : "red");
            if (side == null || other == null || side.Men < d.Ai.Ai.Rout.MinSide) return 0;
            double prior = (spec.Prior * (side.Worth / side.Men + other.Worth / other.Men)) / 2;
            // (`side.recentDown ?? 0`: the census' Side always holds a number.)
            double gap = JsMath.Log((side.RecentDown + prior) / (other.RecentDown + prior));
            return spec.Fear * ExchangePast(spec, gap) - spec.Steady * ExchangePast(spec, -gap);
        }

        private static double ExchangePast(AiExchange spec, double value) => Js.Max(0, Js.Min(1, (value - spec.Parity) / spec.Span));

        // ---- ai.js:3316 standingFear, :3353 Knot ---------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3316 standingFear: perceived relative strength (AI.standing), −steady..fear: the knot of enemies round the nearest of them against
        /// himself and his own round him, each by strengthOf, the nearer the more. Within a think: standingFearNear, or off the sides' map for a
        /// man the player does not perceive (standingFearMapped).
        /// </summary>
        public static double StandingFear(AiData d, World world, Fighter fighter)
        {
            AiStanding spec = d.Ai.Ai.Standing;
            Tables t = world.Tables;
            AiState state = world.Engine.Ai;
            // Within a think: the same weighing, among the men the grids hold near him, the nearest enemy over the works read off their side's
            // walk field (standingFearNear).
            if (state.FieldSeen == world)
                return state.FieldMap != null && fighter.Unperceived == true && state.FieldMap.Sides.ContainsKey(fighter.Corner) ? StandingFearMapped(d, world, fighter, state.FieldMap) : StandingFearNear(d, world, fighter);
            double[] at = { HipX(fighter), HipZ(fighter) };
            var enemies = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (IntentFns.Hostile(other, fighter) && other.Dormant != true && other.Hidden != true && IntentFns.InFight(other)) enemies.Add(other);
            }
            Fighter nearest = null;
            double nearestApart = double.PositiveInfinity;
            // (Behind a palisade or a ditch, an enemy is as far as he would have to walk to get at him: physics/fieldworks.js walkingDistance.)
            bool works = world.Arena.Works != null;
            for (int i = 0; i < enemies.Count; i++)
            {
                Fighter enemy = enemies[i];
                double straight = JsMath.Hypot(HipX(enemy) - at[0], HipZ(enemy) - at[1]);
                // (The walk is never shorter than the straight line: a man as far as the nearest yet, or past sight, cannot be the nearest.)
                if (works && (straight >= nearestApart || straight >= spec.Sight)) continue;
                double apart = works ? FieldWorks.WalkingDistance(world, new[] { HipX(enemy), HipZ(enemy) }, at) : straight;
                if (apart < nearestApart)
                {
                    nearest = enemy;
                    nearestApart = apart;
                }
            }
            if (nearest == null || nearestApart >= spec.Sight) return 0;
            double[] middle = { HipX(nearest), HipZ(nearest) };
            var ours = new Knot(d);
            ours.Add(1, StrengthNow(d, t, fighter));
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other != fighter && other.Corner == fighter.Corner && other.Dormant != true) ours.Add(KnotWeight(d, other, at[0], at[1]), StrengthNow(d, t, other));
            }
            var theirs = new Knot(d);
            for (int i = 0; i < enemies.Count; i++) theirs.Add(KnotWeight(d, enemies[i], middle[0], middle[1]), StrengthNow(d, t, enemies[i]));
            // (As much of theirs as can get at him where he stands, on the works: physics/cover.js exposureOf.)
            return StandingWeighed(d, ours.Weighed(), theirs.Weighed() * CoverFns.ExposureOf(world, fighter, man => StrengthNow(d, t, man)), nearestApart);
        }

        /// <summary>
        /// ai.js:3353 Knot: a knot's strength as standingFear weighs it (AI.standing): its men's, by how fully each counts; past `most` heads,
        /// `most` of its average man. (standingFear's `weight(other, from)` is knotWeight's sum, the same expression.)
        /// </summary>
        private struct Knot
        {
            private readonly AiData _d;
            private double _strength;
            private double _heads;

            public Knot(AiData d)
            {
                _d = d;
                _strength = 0;
                _heads = 0;
            }

            public void Add(double share, double strength)
            {
                if (!(share > 0) || !(strength > 0)) return;
                _strength += share * strength;
                _heads += share;
            }

            public double Weighed() => CapKnot(_d, _strength, _heads);
        }

        // ---- ai.js:3390 standingFearNear, :3446 standingFearMapped, :3462 knotEnemy ------------------------------------------------------

        /// <summary>
        /// ai.js:3390 standingFearNear: standingFear within a think: the nearest enemy among the men within his sight's cells (over works, the
        /// shortest walk off the enemy side's walk field), each knot's strength among the men within its reach's cells.
        /// </summary>
        public static double StandingFearNear(AiData d, World world, Fighter fighter)
        {
            AiStanding spec = d.Ai.Ai.Standing;
            Tables t = world.Tables;
            AiState state = world.Engine.Ai;
            List<Fighter> fighters = world.Fighters;
            double x = HipX(fighter);
            double z = HipZ(fighter);
            // The nearest enemy: of those as near, the first in world.fighters (as standingFear's scan in order finds him).
            Fighter nearest = null;
            double nearestIndex = -1;
            double nearestApart = double.PositiveInfinity;
            bool works = world.Arena.Works != null;
            bool walked = false;
            if (works)
            {
                List<string> corners = state.FieldCorners;
                for (int c = 0; c < corners.Count; c++)   // js-for-of (fieldCorners)
                {
                    string corner = corners[c];
                    if (corner == fighter.Corner || corner == "grey") continue;
                    WalkNearest walk = WalkFieldFns.NearestWalk(world, corner, x, z);
                    if (walk == null) continue;
                    walked = true;
                    if (walk.Walk < nearestApart && KnotEnemy(fighters[(int)walk.Who], fighter))
                    {
                        nearest = fighters[(int)walk.Who];
                        nearestApart = walk.Walk;
                    }
                }
            }
            List<double> seen = walked ? null : MenAround(d, world, state.SightGrid, x, z, spec.Sight, false);
            // (A man clearly farther than the nearest yet found, or than his sight, cannot be taken nearer nor equal: skipped by the square of his offset,
            // with a margin far above the roundings of Hypot, before the tests and the Hypot. A NaN offset fails the test and goes the long way.)
            bool sightBounded = spec.Sight > 0 && spec.Sight < 1e9;
            int seenCount = walked ? 0 : seen.Count;
            for (int k = 0; k < seenCount; k += 1)
            {
                Fighter enemy = fighters[(int)seen[k]];
                if (sightBounded)
                {
                    double within = nearestApart < spec.Sight ? nearestApart : spec.Sight;
                    double lim = within * (1 + 1e-9);
                    double offX = HipX(enemy) - x, offZ = HipZ(enemy) - z;
                    if (offX * offX + offZ * offZ > lim * lim) continue;
                }
                if (!KnotEnemy(enemy, fighter)) continue;
                double apart = JsMath.Hypot(HipX(enemy) - x, HipZ(enemy) - z);
                if (apart < nearestApart || (apart == nearestApart && seen[k] < nearestIndex))
                {
                    nearest = enemy;
                    nearestIndex = seen[k];
                    nearestApart = apart;
                }
            }
            if (nearest == null || nearestApart >= spec.Sight) return 0;
            double middleX = HipX(nearest);
            double middleZ = HipZ(nearest);
            double reach = spec.Group + spec.GroupFade;
            var ours = new Knot(d);
            ours.Add(1, StrengthNow(d, t, fighter));
            // (The men of each knot, in index order as before: gathered, kept only where the weight is not provably 0, and those sorted.)
            double[] mine;
            int minePicked = KnotKept(d, world, fighter, state.NearGrid, x, z, reach, false, out mine);
            for (int k = 0; k < minePicked; k += 1)
            {
                Fighter other = fighters[(int)mine[k]];
                ours.Add(KnotWeight(d, other, x, z), StrengthNow(d, t, other));
            }
            var theirs = new Knot(d);
            double[] knot;
            int knotPicked = KnotKept(d, world, fighter, state.NearGrid, middleX, middleZ, reach, true, out knot);
            for (int k = 0; k < knotPicked; k += 1)
            {
                Fighter enemy = fighters[(int)knot[k]];
                theirs.Add(KnotWeight(d, enemy, middleX, middleZ), StrengthNow(d, t, enemy));
            }
            // (As much of theirs as can get at him where he stands, on the works: physics/cover.js exposureOf.)
            return StandingWeighed(d, ours.Weighed(), theirs.Weighed() * (works ? ExposedOn(d, world, fighter) : 1), nearestApart);
        }

        // standingFearNear's `exposureOf(world, fighter, strengthNow)`, its one delegate the world's.
        private static double ExposedOn(AiData d, World world, Fighter fighter)
        {
            AiScratch scratch = world.Engine.Ai.Scratch;
            if (scratch.Strength == null || scratch.StrengthFor != d) KeepStrength(d, world.Tables, scratch);
            return CoverFns.ExposureOf(world, fighter, scratch.Strength);
        }

        private static void KeepStrength(AiData d, Tables t, AiScratch scratch)
        {
            scratch.Strength = man => StrengthNow(d, t, man);
            scratch.StrengthFor = d;
        }

        /// <summary>
        /// The men a knot round (x, z) counts, in index order: those the near grid holds within `reach` plus its slack's cells whom the knot takes
        /// (his own side awake and not himself; or, `enemies`, the ones standingFear weighs), less those provably farther than `reach` from (x, z),
        /// whose KnotWeight is 0 and whom Add then ignores. The grid's own list is gathered sorted, as before (it is left so, in the grid); the
        /// kept ones put in `kept` (the think's scratch, valid until the next call), the count returned.
        /// </summary>
        private static int KnotKept(AiData d, World world, Fighter fighter, FloorGrid grid, double x, double z, double reach, bool enemies, out double[] kept)
        {
            AiStanding spec = d.Ai.Ai.Standing;
            List<Fighter> fighters = world.Fighters;
            List<double> found = MenAround(d, world, grid, x, z, reach);
            AiScratch scratch = world.Engine.Ai.Scratch;
            int most = found.Count;
            double[] from = scratch.KeptFrom;
            if (from == null || from.Length < most) { from = scratch.KeptFrom = new double[most < 256 ? 256 : most * 2]; }
            // (A weight is 0 from `apart` >= group + groupFade: skipped past that, by 1e-9 over, where Hypot's rounding cannot reach.)
            bool bounded = spec.GroupFade > 0 && spec.Group + spec.GroupFade > 0 && spec.Group + spec.GroupFade < 1e9;
            double lim = bounded ? (spec.Group + spec.GroupFade) * (1 + 1e-9) : double.PositiveInfinity;
            double limSquared = lim * lim;
            int n = 0;
            for (int k = 0; k < most; k += 1)
            {
                double index = found[k];
                Fighter other = fighters[(int)index];
                double offX = HipX(other) - x, offZ = HipZ(other) - z;
                if (offX * offX + offZ * offZ > limSquared) continue;
                if (enemies ? !KnotEnemy(other, fighter) : !(other != fighter && other.Corner == fighter.Corner && other.Dormant != true)) continue;
                from[n++] = index;
            }
            kept = from;
            return n;
        }

        /// <summary>
        /// ai.js:3446 standingFearMapped: standingFear for a man the player does not perceive, with the table on: the nearest enemy in the fight
        /// and the two knots' strengths read off the sides' map (fearmap.js) as it was made; the same weighing.
        /// </summary>
        public static double StandingFearMapped(AiData d, World world, Fighter fighter, FearMap map)
        {
            AiStanding spec = d.Ai.Ai.Standing;
            double x = HipX(fighter);
            double z = HipZ(fighter);
            // (`map.corners.find((corner) => corner !== fighter.corner)`: undefined if none.)
            string enemy = null;
            for (int i = 0; i < map.Corners.Count; i++)
            {
                if (map.Corners[i] != fighter.Corner)
                {
                    enemy = map.Corners[i];
                    break;
                }
            }
            MapNearest found = FearMapFns.NearestOnMap(world, map, enemy, x, z, other => KnotEnemy(other, fighter));
            if (found == null || found.Apart >= spec.Sight) return 0;
            Fighter nearest = world.Fighters[found.Who];
            double nx = HipX(nearest);
            double nz = HipZ(nearest);
            FearMapSide own = map.Sides[fighter.Corner];
            FearMapSide others = map.Sides[enemy];
            double ours = CapKnot(d, FearMapFns.ReadMap(map, own.OwnF32, x, z), FearMapFns.ReadMap(map, own.OwnHeadsF32, x, z));
            double theirs = CapKnot(d, FearMapFns.ReadMap(map, others.KnotF32, nx, nz), FearMapFns.ReadMap(map, others.KnotHeadsF32, nx, nz));
            if (!(theirs > 0) || !(ours > 0)) return 0;
            return StandingWeighed(d, ours, theirs, found.Apart);
        }

        /// <summary>ai.js:3462 knotEnemy: an enemy standingFear weighs: hostile, awake, seen and in the fight.</summary>
        public static bool KnotEnemy(Fighter other, Fighter fighter) =>
            IntentFns.Hostile(other, fighter) && other.Dormant != true && other.Hidden != true && IntentFns.InFight(other);
    }
}
