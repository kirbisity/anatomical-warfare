// A man getting up in a fight with weapons (Unity's own; the source's rule was a bout's, for every fight: "a man down or getting up is not hit"). At Agincourt a Frenchman whom the archers' mauls had put
// down lay thirteen seconds with an archer beside him, six and more of them getting up in his plate out of the mud, and five times of six was let up unstruck. Now he is struck at as he comes up, by the
// low blow a played man has always had; and he looks to himself, played or not: on his hands and knees he rolls away from the man over him, on one knee he wards.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>False: as it was, nobody strikes a man getting up, nor does he roll or ward till he stands.</summary>
        internal static readonly bool RisingIsStruck = true;

        /// <summary>Fighter.RisingFoe of a man with a knee on him (no man's id, nor -1, none).</summary>
        private const double Knelt = -2;

        /// <summary>Whether this is a fight in which a man getting up is struck at: with weapons, and not where the stage spares the man on the floor. A bout of fists gives him his room.</summary>
        internal static bool RisingFair(World world) => RisingIsStruck && world.Armed != false && world.Rules?.NoPins != true;

        /// <summary>Getting up off the floor (not in a roll of his own on the run).</summary>
        internal static bool GettingUp(Fighter man) => man.State == "rising" && man.Rise != null && man.DiveRoll == null;

        /// <summary>Whether he may strike at this man, who is getting up: his hands free for it, nothing left to shoot, no enemy on his feet who has him for his man near (as for the finisher).</summary>
        private static bool MayStrikeRising(AiData d, World world, Fighter fighter, Fighter man) =>
            RisingFair(world) && GettingUp(man) && fighter.Panicked != true && fighter.Pin == null && IntentFns.Hostile(man, fighter) && FinisherFns.CanFinish(fighter) && !ShootsAt(world.Tables, fighter)
            && !SparedOnFloor(d, world, fighter, man) && !FinisherFns.Engaged(d, world, fighter, true);

        /// <summary>An enemy getting up within a low blow's reach of him, whoever his own man is: he strikes at the nearest. True: the blow is begun.</summary>
        private static bool StrikesOneRising(AiData d, World world, Fighter fighter)
        {
            if (!RisingIsStruck || fighter.Punch != null || fighter.Cooldown > 0 || fighter.Mount != null) return false;
            Fighter nearest = null;
            // (From as far as the low blow's own step in carries him to it: he stands off a man on the floor just past its reach.)
            double within = world.Tables.Config.World.LowStrike.Lost - 0.1;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (!GettingUp(man) || man.Corner == fighter.Corner) continue;
                double apart = JsMath.Hypot(HipX(man) - HipX(fighter), HipZ(man) - HipZ(fighter));
                if (apart > within) continue;
                nearest = man;
                within = apart;
            }
            if (nearest == null || !MayStrikeRising(d, world, fighter, nearest)) return false;
            StyleSpec style = StyleAt(world.Tables, fighter.Style);
            var strikes = new OrderedMap<string, double>(jsObjectKeys: true);
            if (style?.Attacks != null)
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of
                    if (MoveAt(world.Tables, entry.Key)?.Kind == "strike") strikes[entry.Key] = entry.Value;
            string wanted = PickWeighted(strikes, world.Rng);
            if (string.IsNullOrEmpty(wanted) || !LowStrikeFns.StartLowStrike(world, fighter, nearest, wanted)) return false;
            fighter.Cooldown = RestAfterAttack(d, fighter, style, world.Rng);
            return true;
        }

        /// <summary>
        /// He is getting up, or lies there awake, with an enemy's blow coming at him or an enemy coming down on him to finish him. Seen a reaction's time, he makes up his mind once for each, as readily as he covers up on his feet: his hands still on the floor, he drops flat
        /// and rolls away from the man; on one knee or standing up from it, he puts up his guard, his hands off the knee he pressed on.
        /// </summary>
        private static void LooksToHimselfRising(AiData d, World world, Fighter fighter)
        {
            bool lies = Rising.LiesAwake(world, fighter);
            if (!RisingFair(world) || !lies && !GettingUp(fighter)) return;
            // (The knee on him he feels, and heaves at it again and again, as quick as he is, while he has the breath.)
            if (lies && Rising.KneltOn(world, fighter))
            {
                if (fighter.RisingFoe != Knelt) fighter.RisingFoeAt = world.Time + ReactionTime(d, world.Tables, fighter);
                fighter.RisingFoe = Knelt;
                if (world.Time < fighter.RisingFoeAt) return;
                fighter.RisingFoeAt = world.Time + ReactionTime(d, world.Tables, fighter);
                Rising.RollAway(world, fighter, new double[] { 0, 0 });
                return;
            }
            Fighter striker = null;
            for (int i = 0; i < world.Fighters.Count && striker == null; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.Corner == fighter.Corner || other.State != "up") continue;
                if (other.Punch != null ? other.Punch.Target == fighter.Id && !other.Punch.Landed : !other.LowStrike.IsNullish && ((LowStrikeState)other.LowStrike.Object).Target == fighter.Id || other.Finisher != null && other.Finisher.Target == fighter.Id) striker = other;
            }
            if (striker == null)
            {
                fighter.RisingFoe = -1;
                return;
            }
            // (One blow and its stoop are one threat.)
            if (fighter.RisingFoe != striker.Id)
            {
                fighter.RisingFoe = striker.Id;
                // (On his back or his face he has read nothing of it beforehand: he must see it come, as an untrained man does, WORLD.guardRead `delay`.)
                fighter.RisingFoeAt = world.Time + ReactionTime(d, world.Tables, fighter) + (Rising.OnHisKnee(fighter) ? 0 : world.Tables.Config.World.GuardRead.Delay[0]);
                return;
            }
            if (world.Time < fighter.RisingFoeAt) return;
            fighter.RisingFoeAt = double.PositiveInfinity;
            StyleSpec style = StyleNamed(world.Tables, fighter.Style);
            double sees = N(style?.DefendChance) * (0.6 + 0.6 * ReadingOf(d, fighter)) * Knocks.StaggerShare(fighter, world.Tables.Config.World.Stagger.Defend) * (1 - Knocks.DazedShare(fighter));
            if (!(world.Rng.Next() < Js.Min(0.97, sees))) return;
            if (Rising.OnHisKnee(fighter)) IntentFns.HoldGuard(world, fighter, striker);
            else Rising.RollAway(world, fighter, new[] { HipX(fighter) - HipX(striker), HipZ(fighter) - HipZ(striker) });
        }
    }
}
