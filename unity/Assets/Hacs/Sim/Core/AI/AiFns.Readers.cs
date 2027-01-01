// src/ai.js's world-bound readers that today's engine types carry (slice C8a, census class (b)): each reads only census fields of World and
// Fighter and functions already merged (Wounding.BodyHarm, Wounding.ReachOf, Brush.CaughtOf), line for line, in the source's order. Every other
// world-bound function of ai.js waits for C8b (scratchpad c8a/CENSUS.md lists each with what it waits for).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:1799 readingOf, :1805 reactionTime --------------------------------------------------------------------------------------

        /// <summary>How well he reads a blow coming, from his skill and his exercise (AI.reading).</summary>
        public static double ReadingOf(AiData d, Fighter fighter)
        {
            var spec = d.Ai.Ai.Reading;
            return spec.Base + spec.Skill * (fighter.Body.Skill ?? 0.5) + (1 - spec.Skill) * (fighter.Body.Inputs.Exercise ?? 0.5);
        }

        /// <summary>Seconds from a blow starting to his moving to it, before chance and daze: his reading's (readingOf), slower as he tires.</summary>
        public static double ReactionTime(AiData d, Tables t, Fighter fighter) =>
            d.Ai.Ai.ReactionSeconds - d.Ai.Ai.ReactionTrained * ReadingOf(d, fighter) + d.Ai.Ai.Reading.Tired * (1 - Js.Max(0, Js.Min(1, fighter.Stamina))) + t.Config.World.Worn.Reaction * (fighter.Worn ?? 0);

        // ---- ai.js:2511 troopQuality -----------------------------------------------------------------------------------------------------

        /// <summary>How trained and drilled he is, 0..1 (AI.hesitation.quality): his skill from levy to elite, his side's discipline.</summary>
        public static double TroopQuality(AiData d, World world, Fighter fighter)
        {
            var spec = d.Ai.Ai.Hesitation.Quality;
            double trained = Js.Max(0, Js.Min(1, ((fighter.Body.Skill ?? 0.5) - spec.Levy) / (spec.Elite - spec.Levy)));
            return 1 - (1 - trained) * (1 - DisciplineOf(world, fighter));
        }

        // ---- ai.js:2782 heldByMine -------------------------------------------------------------------------------------------------------

        /// <summary>Whether `man` is held on a brush of a man of his side (physics/brush.js `caught`).</summary>
        public static bool HeldByMine(World world, Fighter fighter, Fighter man)
        {
            BrushHold caught = Brush.CaughtOf(man);
            return caught != null && world.Fighters[(int)caught.By].Corner == fighter.Corner;
        }

        // ---- ai.js:2983 adrenalineGain ---------------------------------------------------------------------------------------------------------

        /// <summary>How much adrenaline he makes: less with age past 25, more with his size; a woman's 0.8 of it.</summary>
        public static double AdrenalineGain(Fighter fighter)
        {
            var inputs = fighter.Body.Inputs;
            double age = Js.Max(0.45, Js.Min(1.2, 1.15 - 0.013 * ((inputs.Age ?? double.NaN) - 25)));
            double size = JsMath.Pow((fighter.Body.BodyMassKg ?? fighter.Body.MassKg ?? double.NaN) / 75, 0.25);
            return age * size * (inputs.Sex == "female" ? 0.8 : 1);
        }

        // ---- ai.js:3007 hurtShare, :3012 hurtDueShare -------------------------------------------------------------------------------------

        /// <summary>How hurt he is, 0..1: his body's harm, or his knockdowns (AI.panic.perKnockdown each), whichever is more.</summary>
        public static double HurtShare(AiData d, Tables t, Fighter fighter) =>
            Js.Min(1, Js.Max(Wounding.BodyHarm(t, fighter), d.Ai.Ai.Panic.PerKnockdown * fighter.Knockdowns));

        /// <summary>Where his hurt is going (hurtShare with the injury still to be felt: physics.js injure): the health bar's ghost.</summary>
        public static double HurtDueShare(AiData d, Tables t, Fighter fighter) =>
            Js.Min(1, Js.Max(Wounding.BodyHarm(t, fighter, true), d.Ai.Ai.Panic.PerKnockdown * fighter.Knockdowns));

        // ---- ai.js:3231 quarterOf ------------------------------------------------------------------------------------------------------------

        /// <summary>The share of men a side spares (world.quarter, else AI.quarter.spare).</summary>
        public static double QuarterOf(AiData d, World world, string corner)
        {
            if (world.Quarter != null && world.Quarter.TryGetValue(corner, out double? share) && share.HasValue) return share.Value;
            return d.Ai.Ai.Quarter.Spare;
        }

        // ---- ai.js:3712 disciplineOf -------------------------------------------------------------------------------------------------------

        /// <summary>His side's discipline (world.discipline), 0 where none is given.</summary>
        public static double DisciplineOf(World world, Fighter fighter) =>
            world.Discipline != null && world.Discipline.TryGetValue(fighter.Corner, out double discipline) ? discipline : 0;

        // ---- ai.js:3881 lethality, :3884 weaponDread, :3896 ringBout ------------------------------------------------------------------

        /// <summary>His weapon's threat (WEAPONS `threat`, 1 by default), 1 with nothing in hand.</summary>
        public static double Lethality(Fighter fighter) => fighter?.Weapon != null && fighter.Weapon.Held ? fighter.Weapon.Spec.Threat ?? 1 : 1;

        /// <summary>How much deadlier his weapon is than mine, 0..1 (one `lethalSpan` deadlier: 1), as near as he is.</summary>
        public static double WeaponDread(AiData d, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Panic;
            double deadlier = Js.Max(0, Js.Min(1, (Lethality(opponent) - Js.Max(1, spec.OwnWeapon * Lethality(fighter))) / spec.LethalSpan));
            if (deadlier == 0 || double.IsNaN(deadlier)) return 0;
            double felt = Js.Min(1, (fighter.AiFelt?.Count ?? 0) / spec.Proven);
            return deadlier * UponHim(d, fighter, opponent) * (spec.Unproven + (1 - spec.Unproven) * felt);
        }

        /// <summary>
        /// How far this enemy is upon him, 0 to 1 (AI.panic): whole within the enemy's reach and `dreadNear`, fading over `dreadFade`; one who shoots, `dreadAtRange` at any
        /// distance. His weapon is dreaded so (weaponDread), and he himself (outmatched).
        /// </summary>
        private static double UponHim(AiData d, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Panic;
            double apart = JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            double near = Js.Max(0, Js.Min(1, 1 - (apart - Wounding.ReachOf(opponent) - spec.DreadNear) / spec.DreadFade));
            bool shoots = opponent.Weapon != null && opponent.Weapon.Held && (opponent.Weapon.Spec.Ranged == true || opponent.Weapon.Spec.Shot != null);
            return Js.Max(near, shoots ? spec.DreadAtRange : 0);
        }

        /// <summary>
        /// How outmatched he feels, 0 to 1 (Unity's own): as his nerve against this man says, by as much as the man is upon him. The man in the third rank, or the one who has
        /// run clear, is not fighting the knight the front rank fights. (The web felt it whole at any distance: every man of the weaker-armed side stood at half his
        /// breaking fear from the first, and no runner was ever calm enough to stop.)
        /// </summary>
        public static double Outmatched(AiData d, World world, Fighter fighter, double nerve, Fighter opponent)
        {
            double outmatched = Js.Max(0, -nerve);
            return outmatched > 0 && opponent != null && (world.RoutTry & 4) != 0 ? outmatched * UponHim(d, fighter, opponent) : outmatched;
        }

        /// <summary>A broken man crawling off who is not hurt enough to crawl for his wounds (AI.crawl `from`): afraid, not down. On his knees or not, he runs, and he may come back.</summary>
        public static bool CrawlsAfraid(AiData d, World world, Fighter fighter) =>
            fighter.Panicked == true && fighter.Yielded == null && fighter.Fled != true && fighter.Dormant != true && IntentFns.CrawlingAway(fighter) && (fighter.State == "up" || fighter.State == "rising")
            && Js.Max(HurtShare(d, world.Tables, fighter), Wounding.LegShare(world, fighter)) <= d.Ai.Ai.Crawl.From;

        /// <summary>A ring bout: the ropes, and nobody armed.</summary>
        public static bool RingBout(World world, Fighter fighter, Fighter opponent) =>
            world.Arena.Ring == true && !(fighter.Weapon != null && fighter.Weapon.Held) && !(opponent?.Weapon != null && opponent.Weapon.Held);

        // ---- ai.js:4182 effectiveRange, :5637 halfGripTaken ------------------------------------------------------------------------------

        /// <summary>How far his gun shoots straight enough to hit (m): where one deviation of its spread is half a man's breadth (DRILL.holdFire).</summary>
        public static double EffectiveRange(AiData d, Tables t, Weapon weapon)
        {
            WeaponShot shot = weapon.Spec.Shot;
            // (shot?.spread ?? GUN.spread)
            double spread = shot != null && !shot.IsUndefined("spread") ? shot.Spread : t.Weapons.Gun.Spread;
            return d.Formation.Drill.HoldFire.HalfBreadth / spread;
        }

        /// <summary>Whether his off hand has his weapon at the half-sword (physics.js updateWeapon `gripAlong`, held two-handed there).</summary>
        public static bool HalfGripTaken(Weapon weapon)
        {
            if (weapon == null || !weapon.Held || weapon.Half != true || !weapon.TwoHanded) return false;
            double? along = Weapons.OffHandAlong(weapon.Spec, true);
            // (gripAlong === offHandAlong(...): undefined is undefined; NaN is not NaN.)
            return weapon.GripAlong.HasValue ? along.HasValue && weapon.GripAlong.Value == along.Value : !along.HasValue;
        }

        // ---- ai.js:2023 chaseReach, :2273 attackPlaces, :2535 ledNear ------------------------------------------------------------------

        /// <summary>How far he runs a man down (AI.pursuit): less as he is spent, more mounted, less after a rider.</summary>
        public static double ChaseReach(AiData d, Fighter fighter, Fighter runner)
        {
            var spec = d.Ai.Ai.Pursuit;
            double wind = Js.Max(0, Js.Min(1, (fighter.Stamina - spec.Spent) / (1 - spec.Spent)));
            double legs = fighter.Mount != null ? spec.Mounted : runner?.Mount != null ? spec.Outpaced : 1;
            return spec.Within * wind * legs;
        }

        /// <summary>How many men can come at him at once round the ring he strikes from (AI.attackRing), 1 at least.</summary>
        public static double AttackPlaces(AiData d, Fighter fighter, Fighter opponent)
        {
            double striking = Wounding.ReachOf(fighter) + opponent.Body.Lengths.HeadRadius;
            return Js.Max(1, Js.Min(d.Ai.Ai.AttackRing.Most, System.Math.Floor((2 * System.Math.PI * striking) / d.Ai.Ai.AttackRing.Frontage)));
        }

        /// <summary>Whether his side's general (or leader) stands, unshaken, within AI.hesitation.leaderWithin of him.</summary>
        public static bool LedNear(AiData d, World world, Fighter fighter)
        {
            Leader side = null;
            if (world.Leaders != null) world.Leaders.TryGetValue(fighter.Corner, out side);
            Fighter leader = side?.General ?? side?.LeaderValue;
            if (leader == null || leader == fighter || leader.State != "up" || leader.Panicked == true) return false;
            return JsMath.Hypot(leader.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], leader.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]) <= d.Ai.Ai.Hesitation.LeaderWithin;
        }

        // ---- ai.js:3191 runnersSeen --------------------------------------------------------------------------------------------------------

        /// <summary>How many of his side's runners he sees (AI.rout): each near one whole, fading to `within`; one behind him the less.</summary>
        public static double RunnersSeen(AiData d, World world, Fighter fighter, double? within = null)
        {
            var spec = d.Ai.Ai.Rout;
            double reach = within ?? spec.Within;
            Side side = null;
            if (world.Sides != null) world.Sides.TryGetValue(fighter.Corner, out side);
            if (side?.Broken == null || side.Broken.Count == 0) return 0;
            double atX = fighter.X[P.Pelvis * 3], atZ = fighter.X[P.Pelvis * 3 + 2];
            bool hasFront = side.Rear != null;
            double frontX = hasFront ? -side.Rear[0] : 0, frontZ = hasFront ? -side.Rear[1] : 0;
            double seen = 0;
            foreach (double[] other in side.Broken) // js-for-of
            {
                double offX = other[0] - atX, offZ = other[1] - atZ;
                double apart = JsMath.Hypot(offX, offZ);
                // (Himself, if he is one of them.)
                if (apart < 1e-6 || apart > reach) continue;
                double near = apart <= spec.Close ? 1 : 1 - (apart - spec.Close) / (reach - spec.Close);
                bool behind = hasFront && offX * frontX + offZ * frontZ < -spec.BehindFrom;
                seen += near * (behind ? spec.Behind : 1);
            }
            return seen;
        }

        // ---- ai.js:3659 mayRage, :3718 atFieldEdge, :3748 rallyChance (:3777 crawlShare waits: physics.js legBroken, C7.3b) -----------------

        /// <summary>Whether he can fly into a rage (AI.rage): skilled enough or a berserker's gear, and his blood up.</summary>
        public static bool MayRage(AiData d, Fighter fighter)
        {
            var spec = d.Ai.Ai.Rage;
            return ((fighter.Body.Skill ?? 0.5) >= spec.SkillFrom || fighter.Body.Gear.Frenzy) && (fighter.Adrenaline ?? 0) >= spec.AdrenalineFrom;
        }

        /// <summary>Whether he is within AI.rout.edge of the field's edge.</summary>
        public static bool AtFieldEdge(AiData d, World world, Fighter fighter)
        {
            double halfX = world.Arena.HalfX;
            double halfZ = world.Arena.HalfZ;
            double edge = d.Ai.Ai.Rout.Edge;
            return System.Math.Abs(fighter.X[P.Pelvis * 3]) > halfX - edge || System.Math.Abs(fighter.X[P.Pelvis * 3 + 2]) > halfZ - edge;
        }

        /// <summary>His chance to rally (AI.rout.rally): less hurt, less each time he has, none past `most`.</summary>
        public static double RallyChance(AiData d, Tables t, Fighter fighter)
        {
            var spec = d.Ai.Ai.Rout.Rally;
            double times = fighter.Rallies ?? 0;
            if (times >= spec.Most) return 0;
            return Js.Max(0, spec.Chance * (1 - spec.Hurt * HurtShare(d, t, fighter)) * JsMath.Pow(spec.Again, times));
        }

        // ---- ai.js:5239 closingSpeed, :5322 armourSense ------------------------------------------------------------------------------------

        /// <summary>How fast he and the man close (m/s, 0 when parting), over `distance` between them.</summary>
        public static double ClosingSpeed(Fighter fighter, Fighter opponent, double distance)
        {
            double[] to = { opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2] };
            double[] mine = fighter.RootVelocity ?? new double[] { 0, 0 };
            double[] his = opponent.RootVelocity ?? new double[] { 0, 0 };
            return Js.Max(0, ((mine[0] - his[0]) * to[0] + (mine[1] - his[1]) * to[1]) / Js.Max(1e-6, distance));
        }

        /// <summary>How fast the gap between him and the man opens (m/s, 0 when they close), over `distance` between them.</summary>
        public static double PartingSpeed(Fighter fighter, Fighter opponent, double distance)
        {
            double toX = opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], toZ = opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
            double[] mine = fighter.RootVelocity, his = opponent.RootVelocity;
            double x = (his != null ? his[0] : 0) - (mine != null ? mine[0] : 0), z = (his != null ? his[1] : 0) - (mine != null ? mine[1] : 0);
            return Js.Max(0, (x * toX + z * toZ) / Js.Max(1e-6, distance));
        }

        /// <summary>How well he reads armour, 0..1, from his skill (AI.armourSense from..full).</summary>
        public static double ArmourSense(AiData d, Fighter fighter)
        {
            var spec = d.Ai.Ai.ArmourSense;
            return Js.Min(1, Js.Max(0, ((fighter.Body.Skill ?? 0.5) - spec.From) / (spec.Full - spec.From)));
        }
    }
}
