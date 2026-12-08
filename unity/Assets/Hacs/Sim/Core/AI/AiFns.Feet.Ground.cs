// Slice C8d (the feet, A10): src/ai.js's man on the ground, line for line in the source's order: crawlOnBrokenLimb (ai.js:3064), crawlAway
// (:4446), groundFight (:4502). The draws are the world's generator (world.Rng; world.random). physics.js nearestOpponent (A2), and C8e's
// chooseFocus and C8c's confidence and feelFear, are called through AiFns.FeetPending.cs. groundFight's loop is night-r2 515af919's (:4614,
// SRC-MOVE-3): its tests through strikeHeld (AiFns.Merciless.cs).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:3064 crawlOnBrokenLimb ----------------------------------------------------------------------------------------------------

        /// <summary>A broken leg, or both arms gone, may put a man on his knees (AI.crawl), the less with adrenaline in him.</summary>
        public static void CrawlOnBrokenLimb(AiData d, World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            var crawl = d.Ai.Ai.Crawl;
            if (fighter.State != "up" || fighter.Crawling == true || fighter.Mount != null) return;
            double limbs = Js.Min(1, Js.Max(Wounding.LegShare(world, fighter), Js.Max(0, BrokenArms(t, fighter) - 1) * crawl.PerArm * 2));
            if (limbs <= crawl.LimbFrom) return;
            double rate = crawl.LimbRate * ((limbs - crawl.LimbFrom) / (1 - crawl.LimbFrom)) * (1 - crawl.Adrenaline * N(fighter.Adrenaline));
            if (world.Rng.Next() < rate * dt) IntentFns.StartCrawl(world, fighter, "goes down on his knees, the limb broken");
        }

        // ---- ai.js:4446 crawlAway ---------------------------------------------------------------------------------------------------------

        /// <summary>Crawling: away from the nearest of them (crawlTarget, kept a while), on his knees, as long as he can.</summary>
        public static void CrawlAway(AiData d, World world, Fighter fighter, double dt)
        {
            var crawl = d.Ai.Ai.Crawl;
            fighter.Focus = null;
            fighter.JsSetUndefined("focus");
            fighter.Strafe = 0;
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            Fighter enemy = RiderReach.NearestOpponent(world, fighter);
            if (enemy == null)
            {
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                fighter.Move = 0;
                return;
            }
            fighter.AiCrawlAge = (fighter.AiCrawlAge ?? double.PositiveInfinity) + dt;
            if (fighter.AiCrawlTo == null || fighter.AiCrawlAge > crawl.Rethink || JsMath.Hypot(fighter.AiCrawlTo[0] - at[0], fighter.AiCrawlTo[2] - at[2]) < crawl.Arrived)
            {
                double[] away = { at[0] - HipX(enemy), at[2] - HipZ(enemy) };
                fighter.AiCrawlTo = CrawlTarget(d, world, at, away, JsMath.Hypot(away[0], away[1]) < crawl.Pressed);
                fighter.JsSet("aiCrawlTo");
                fighter.AiCrawlAge = 0;
            }
            if (fighter.AiCrawlTo == null)
            {
                fighter.GoTo = new[] { at[0] + JsMath.Cos(fighter.Yaw) * 2, 0, at[2] - JsMath.Sin(fighter.Yaw) * 2 };
                fighter.Move = 0;
                return;
            }
            fighter.GoTo = fighter.AiCrawlTo;
            fighter.Move = 1;
        }

        // ---- ai.js:4502 groundFight -------------------------------------------------------------------------------------------------------

        /// <summary>A leg gone, on his knees and not broken: he turns to the nearest enemy and strikes low at him in reach. False: broken, he crawls.</summary>
        public static bool GroundFight(AiData d, World world, Fighter fighter, double dt)
        {
            Tables t = world.Tables;
            var ai = d.Ai.Ai;
            ChooseFocus(d, world, fighter);
            fighter.Move = 0;
            fighter.Strafe = 0;
            Fighter opponent = RiderReach.NearestOpponent(world, fighter);
            if (opponent != null)
            {
                double nerve = Confidence(d, fighter, opponent, world);
                fighter.AiConfidence = nerve;
                FeelFear(d, world, fighter, nerve, dt, opponent);
            }
            if (fighter.Panicked == true)
            {
                fighter.GroundFight = false;
                fighter.CrawlChosen = false;
                return false;
            }
            if (opponent == null)
            {
                fighter.GoTo = null;
                fighter.JsSet("goTo");
                return true;
            }
            fighter.Focus = opponent.Id;
            double[] at = Fighters.Point(fighter.X, P.Pelvis);
            double[] his = Fighters.Point(opponent.X, P.Pelvis);
            fighter.GoTo = new[] { his[0], 0, his[2] };
            if (fighter.Punch != null || fighter.Cooldown > 0) return true;
            double distance = JsMath.Hypot(his[0] - at[0], his[2] - at[2]);
            var choices = new OrderedMap<string, double>(jsObjectKeys: true);
            StyleSpec style = StyleNamed(t, fighter.Style);
            for (int slot = 0; style != null && slot < style.Attacks.Slots; slot++)
            {
                if (!style.Attacks.TryAt(slot, out string name, out double weight)) continue;
                // :4615 (His hands only, from his knees.) `MOVES[name]?.limb?.endsWith('Hand') ? strikeHeld(fighter, name) : null` (night-r2 515af919:
                // the same tests through strikeHeld, AiFns.Merciless.cs, in the same order).
                string limb = MoveAt(t, name)?.Limb;
                HeldStrike making = limb != null && limb.EndsWith("Hand", System.StringComparison.Ordinal) ? StrikeHeld(world, fighter, name) : null;
                if (making != null && distance <= Moves.MoveRange(making.Spec, fighter.Body, making.Held != null ? new MoveWeaponOf(making.Held) : null) + opponent.Body.Lengths.HeadRadius) choices[name] = weight;
            }
            string move = PickWeighted(choices, world.Rng);
            if (move != null && IntentFns.ThrowPunch(world, fighter, move, "legs")) fighter.Cooldown = ai.RestMin + world.Rng.Next() * ai.RestRange;
            return true;
        }
    }
}
