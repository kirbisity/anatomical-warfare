// A man given a place in the ranks to shoot from, with nothing left to shoot (Unity's own: the drill kept him there, fresh and idle, while a few of his own fought a dozen paces beside him; at
// Agincourt the archers let their bows fall, took up maul and sword and went in among the bogged and tired men-at-arms, and that decided the day).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        /// <summary>
        /// Whether he leaves his place in the ranks and joins the fight: he can shoot no more (his arrows or his powder gone and nobody to bring more, Ranged.SpendMissile, or his bow let fall), no order holds him, and there is an enemy on
        /// foot no further from his place than a man is run down (AI.pursuit `within`) whom his own are fighting already or who is blown, and round whom his own are the stronger. None such: back to
        /// his place. Bare-handed, only at one whom his own hold already. A man given ground to hold, who never had anything to shoot, stays (HoldRank). Looked at every AI.retarget `every` s.
        /// </summary>
        private static bool JoinsTheFight(AiData d, World world, Fighter fighter, Formation formation)
        {
            if (fighter.Player == true || fighter.Mount != null || formation.Drill.Squad == true || !SpentAll(fighter)) return false;
            if (world.Time < fighter.JoinsLookAt) return fighter.Joins;
            fighter.JoinsLookAt = world.Time + d.Ai.Ai.Retarget.Every;
            Fighter man = CommandFns.StandingOrder(world, fighter.Corner, CommandFns.GroupOf(fighter)) == "free" ? WhomToJoin(d, world, fighter, formation) : null;
            fighter.Joins = man != null;
            if (man != null && fighter.Focus != man.Id)
            {
                fighter.Focus = man.Id;
                fighter.JsSet("focus");
            }
            return fighter.Joins;
        }

        /// <summary>He came to shoot and can no more: his arrows or his powder are gone, or he let bow or gun fall when the enemy was upon him, and has nothing in his hands that shoots.</summary>
        private static bool SpentAll(Fighter fighter)
        {
            bool came = fighter.CommandArm == "shot" || fighter.Arrows != null || fighter.Rounds != null;
            Weapon weapon = fighter.Weapon;
            return came && !(weapon != null && weapon.Held && weapon.Spec.Ranged == true && weapon.Spent != true);
        }

        /// <summary>
        /// He let his bow fall when the enemy was upon him, has arrows left, and nobody is near any more: what he fights with falls beside it, and he takes the bow up again (GoForWeapon does the rest).
        /// </summary>
        private static bool TakesHisBowAgain(AiData d, World world, Fighter fighter)
        {
            AiPickup spec = d.Ai.Ai.Pickup;
            if (!Held(fighter) || fighter.Weapon.Spec.Ranged == true || !spec.Enabled || world.Debris == null || !SpentAll(fighter) || fighter.Player == true || fighter.Punch != null || fighter.Clinch != null) return false;
            Debris bow = null;
            double nearest = spec.MaxDistance;
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris debris = world.Debris[i];
                if (debris.Kind != "weapon" || debris.Taken == true || !debris.Resting || debris.Owner != fighter.Id) continue;
                WeaponSpec named = WeaponNamed(world.Tables, debris.Weapon);
                if (named?.Ranged != true || Ranged.AmmoLeft(fighter, new Weapon { Spec = named }) <= 0) continue;
                double apart = JsMath.Hypot(debris.X[0] - HipX(fighter), debris.X[2] - HipZ(fighter));
                if (apart >= nearest) continue;
                bow = debris;
                nearest = apart;
            }
            if (bow == null || NearestFoeAt(d, world, fighter) <= CommandFns.EaseFrom) return false;
            Hands.ReleaseWeapon(world, fighter, "puts it by for his bow", new double[] { 0, 0, 0 }, fighter.Weapon);
            fighter.Weapon = null;
            fighter.JsSet("weapon");
            fighter.AiPickupFor = bow.Id;
            return true;
        }

        /// <summary>The nearest enemy he may go in at, or null; of the three nearest his place.</summary>
        private static Fighter WhomToJoin(AiData d, World world, Fighter fighter, Formation formation)
        {
            double[] slot = FormationFns.SlotAt(formation, fighter.Slot);
            double from = 0, within = d.Ai.Ai.Pursuit.Within;
            for (int k = 0; k < 3; k++)
            {
                Fighter next = null;
                double nearest = within;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter foe = world.Fighters[i];
                    if (foe.Mount != null || foe.State != "up" || !StillFighting(foe) || !FoeOf(d, world, fighter, foe)) continue;
                    double apart = JsMath.Hypot(HipX(foe) - slot[0], HipZ(foe) - slot[1]);
                    if (apart <= from || apart >= nearest) continue;
                    next = foe;
                    nearest = apart;
                }
                if (next == null) return null;
                if (MayJoinAt(d, world, fighter, next)) return next;
                from = nearest;
            }
            return null;
        }

        /// <summary>Whether that enemy is taken on already, or blown, and his own are the stronger round him.</summary>
        private static bool MayJoinAt(AiData d, World world, Fighter fighter, Fighter foe)
        {
            double near = d.Ai.Ai.Standing.Near, ours = 0, theirs = 0;
            bool armed = Held(fighter), open = armed ? foe.Stamina < d.Ai.Ai.Breather.Below : foe.Clinch != null || foe.Pin != null;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter other = world.Fighters[i];
                if (other.State != "up" || !StillFighting(other) || other.Dormant == true) continue;
                double toFoe = JsMath.Hypot(HipX(other) - HipX(foe), HipZ(other) - HipZ(foe));
                if (other.Corner == fighter.Corner)
                {
                    if (!armed) open |= other != fighter && (other.Clinch?.Target == foe.Id || other.Pin?.Target == foe.Id);
                    else if (other != fighter && toFoe < Wounding.ReachOf(other) + Wounding.ReachOf(foe) + d.Ai.Ai.General.Engaged) open = true;
                    if (toFoe <= near || JsMath.Hypot(HipX(other) - HipX(fighter), HipZ(other) - HipZ(fighter)) <= near) ours += FightLeft(d, world, other);
                }
                else if (toFoe <= near && IntentFns.Hostile(other, fighter)) theirs += FightLeft(d, world, other);
            }
            return open && ours >= theirs;
        }

        /// <summary>What a man can still do in a fight: his strength (AI.strength), by what his muscles have left for the wind he has (Overdraft.FatigueScale, the body's own law): a blown man in plate still strikes a deadly blow, and one who counted him as nothing went in alone among three.</summary>
        private static double FightLeft(AiData d, World world, Fighter man) => StrengthNow(d, world.Tables, man) * Overdraft.FatigueScale(world.Tables.Config, man.Stamina);
    }
}
