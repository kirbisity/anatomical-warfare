// src/ai.js's per-man loop round `think` (slice C8b6, A10): countHeads (ai.js:934), recountHead (:946), standingOf (:955), farFromFoes (:981),
// unaware (:1070), think (:4543) and roundFallen (:4561), line for line in the source's order; Think.ThinkEachMan (ai.js:988) runs the loop.
// The think's headcount (ai.js:932 `let headcount`, module state) has no home yet: the engine's AiState.Headcount is the census' Headcount,
// a class with no fields (census: engine.ai.headcount, E4c/A6; needs/c8b6.md). Until it has them, the loop holds its count in a local
// AiHeadcount and standingOf takes it as an argument (null: the JS's `headcount` null, or of another world: it counts).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>ai.js:934 countHeads' `{ world, counts, was, thinking }`: each side's men in the fight at the think's start, and who thinks now.</summary>
    public sealed class AiHeadcount
    {
        public World World;
        /// <summary>`counts`, a Map of corner to men in the fight, in the order the corners were first counted.</summary>
        public OrderedMap<string, double> Counts;
        /// <summary>`was`, a Uint8Array by id: 1 for a man in the fight when counted.</summary>
        public byte[] Was;
        public Fighter Thinking;
    }

    public static partial class AiFns
    {
        // ---- ai.js:934 countHeads, :946 recountHead, :955 standingOf ------------------------------------------------------------------------

        /// <summary>ai.js:934 countHeads: each side's men in the fight (inFight), counted once a think; what each man was when counted.</summary>
        public static AiHeadcount CountHeads(World world)
        {
            var counts = new OrderedMap<string, double>();
            var was = new byte[world.Fighters.Count];
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (!IntentFns.InFight(other)) continue;
                was[(int)other.Id] = 1;
                counts[other.Corner] = (counts.TryGetValue(other.Corner, out double had) ? had : 0) + 1;
            }
            return new AiHeadcount { World = world, Counts = counts, Was = was, Thinking = null };
        }

        /// <summary>ai.js:946 recountHead: after a man's think, his standing as it is now.</summary>
        public static void RecountHead(AiHeadcount headcount, Fighter fighter)
        {
            double now = IntentFns.InFight(fighter) ? 1 : 0;
            double before = headcount.Was[(int)fighter.Id];
            if (now != before) headcount.Counts[fighter.Corner] = (headcount.Counts.TryGetValue(fighter.Corner, out double had) ? had : 0) + now - before;
            headcount.Was[(int)fighter.Id] = (byte)now;
            headcount.Thinking = null;
        }

        /// <summary>ai.js:955 standingOf: how many of a side still fight: from the think's count (`headcount`), or by counting.</summary>
        public static double StandingOf(World world, string corner, AiHeadcount headcount)
        {
            if (headcount?.World != world || headcount.Was.Length != world.Fighters.Count)
            {
                double standing = 0;
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner && IntentFns.InFight(world.Fighters[i])) standing += 1;
                return standing;
            }
            double count = headcount.Counts.TryGetValue(corner, out double had) ? had : 0;
            Fighter man = headcount.Thinking;
            if (man != null && man.Corner == corner) count += (IntentFns.InFight(man) ? 1 : 0) - headcount.Was[(int)man.Id];
            return count;
        }

        // ---- ai.js:981 farFromFoes ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:981 farFromFoes: a man not perceived far from the fighting by this think's map (fearmap.js): no enemy in the fight within
        /// TABLE_DUEL `foeFrom` m. False with no map, or for a man perceived.
        /// </summary>
        public static bool FarFromFoes(World world, Fighter fighter)
        {
            FearMap map = world.Engine.Ai.FieldMap;
            if (map == null || fighter.Unperceived != true) return false;
            string enemy = null;
            for (int i = 0; i < map.Corners.Count; i++) if (map.Corners[i] != fighter.Corner) { enemy = map.Corners[i]; break; }
            MapNearest found = FearMapFns.NearestOnMap(world, map, enemy, HipX(fighter), HipZ(fighter), other => KnotEnemy(other, fighter) && other.State == "up");
            return found == null || found.Apart > world.Tables.Config.TableDuel.FoeFrom;
        }

        // ---- ai.js:1070 unaware -------------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:1070 unaware: a man of a side taken by surprise (WORLD.surprise) still unaware: till his moment, unless struck, under fire, or an
        /// enemy on his feet within `near` m. Once awake (unawareUntil set to undefined), for good.
        /// </summary>
        public static bool Unaware(World world, Fighter fighter)
        {
            bool roused = world.Time >= fighter.UnawareUntil;
            for (int i = 0; i < fighter.HitAt.Length && !roused; i++) roused = fighter.HitAt[i] >= 0;
            if (!roused) roused = fighter.UnderFireAt != null;
            for (int i = 0; i < world.Fighters.Count && !roused; i++)
            {
                Fighter other = world.Fighters[i];
                roused = IntentFns.Hostile(other, fighter) && other.State == "up" && JsMath.Hypot(HipX(other) - HipX(fighter), HipZ(other) - HipZ(fighter)) < world.Tables.Config.World.Surprise.Near;
            }
            if (roused)
            {
                fighter.UnawareUntil = null;
                fighter.JsSetUndefined("unawareUntil");
            }
            return !roused;
        }

        // ---- ai.js:4543 think, :4561 roundFallen --------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:4543 think: one man's decision (decide), his feet round a man lying in his way (roundFallen), and come back from a rout and not
        /// over it, a hesitant walk (AI.rout rally `pace`).
        /// </summary>
        public static void Think(AiData d, World world, Fighter fighter, double dt)
        {
            // (A pace the player chose for a walk is the player's: a man the AI steers goes by his own `move`.)
            fighter.WalkSpeed = null;
            Decide(d, world, fighter, dt);
            RoundFallen(world, fighter);
            // Come back from a rout and not yet over it: he goes in at a hesitant walk, never a run.
            if (world.Time < (fighter.ShakyUntil ?? double.NegativeInfinity) && fighter.Panicked != true && fighter.Crawling != true && fighter.Move > 0)
            {
                fighter.Move *= d.Ai.Ai.Rout.Rally.Pace;
                fighter.Running = false;
            }
        }

        /// <summary>
        /// ai.js:4561 roundFallen: a man he has seen lying in his way (fighter.crossing) that a sidestep or so takes him round (STEPOVER.round,
        /// less in the ranks): his strafe bent to the side it reaches less far; counted once a body (world.crossings.round).
        /// </summary>
        public static void RoundFallen(World world, Fighter fighter)
        {
            Crossing crossing = fighter.Crossing;
            if (crossing == null || !crossing.Seen || crossing.Round == null || crossing.From <= 0 || crossing.Moving) return;
            if (fighter.State != "up" || fighter.Mount != null || fighter.Clinch != null || fighter.Pin != null || fighter.Crawling == true) return;
            bool ranked = fighter.Slot != null && world.Formations != null && fighter.Formation != null && world.Formations.TryGetValue(fighter.Formation, out Formation formation) && formation != null;
            if (crossing.Round.Need > StepOverSpec.Round * (ranked ? StepOverSpec.RoundInRank : 1)) return;
            // His feet's frame (physics.js footwork): the strafe is to the left of his facing; the way round, to one side of his way.
            double[] left = { JsMath.Sin(fighter.Yaw), JsMath.Cos(fighter.Yaw) };
            double across = crossing.Round.Side * (-crossing.Dz * left[0] + crossing.Dx * left[1]);
            fighter.Strafe = Js.Max(-1, Js.Min(1, (fighter.Strafe ?? 0) + across));
            // (Counted once a body, for the tools: world.crossings.)
            if (fighter.RoundedLast != crossing.Id)
            {
                fighter.RoundedLast = crossing.Id;
                fighter.JsSet("roundedLast");
                if (world.Crossings == null)
                {
                    world.Crossings = new Crossings { Step = 0, Leap = 0 };
                    world.JsSet("crossings");
                }
                Crossings tally = world.Crossings;
                tally.Round = (tally.Round ?? 0) + 1;
            }
        }
    }
}
