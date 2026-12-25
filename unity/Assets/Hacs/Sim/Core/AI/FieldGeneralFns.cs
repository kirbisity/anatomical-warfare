// The general of a side nobody plays (Unity's own: the page's sides without a player were given no order at all, and ran at the enemy each man for himself). He is the side's commander
// (battlegeneral.js: world.commanders), a man on the field: he looks at it, judges by rules any commander knew, and gives the orders the player has, through the player's own calls
// (CommandFns.GiveOrder), so they are heard, kept, refused and shown as the player's are. He knows nothing the men's places do not show, and gets nothing the player has not. A side
// the player leads hears the player alone; a side whose commander has fallen has no more orders, as the player's has none.
//
// His rules:
//   A side drawn up in the ranks its level gave it keeps that plan (its drill); he adds nothing.
//   He stands (Hold to foot and shot) where he has clearly the more shot and the enemy is not himself standing behind his level's ranks: let them come through the arrows. He goes
//   over to the attack when his shot is spent, or the enemy has lost a third of his men.
//   Else he attacks: his foot Advance as one line (the march), and charge together from a charge's run; a bold man orders the charge from further off, and against shot any man
//   does, from a run away (25 m for fresh men, less for blown ones): he does not walk his line through the ground the enemy's shot beats. His shot go forward with
//   the foot until they can hit, then Hold and shoot from there while the foot go on; given back to themselves when the enemy is upon them.
//   His horse, where his level has given them no time of their own (world.wings), he keeps in hand (Hold) until his foot are at the enemy, a cautious man a while longer; then
//   sends them (Charge) at the enemy's shot where it stands uncovered, else round the nearer end of his line, never at the middle of his front. A while after, they are their own again.
// Generals differ by two traits (TemperOf): bold or cautious, quick or slow. Neither is better; they change when he gives an order, never what an order does.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static class FieldGeneralFns
    {
        /// <summary>A side of fewer men at the start has no general's orders: a band that small is led from its front, not commanded.</summary>
        public const int LeastMen = 12;
        /// <summary>How often he looks the field over (s), the first look this long after the start.</summary>
        public const double LookEvery = 1;
        /// <summary>The least time between two orders of his (s), for the slowest man and the quickest: a man on a horse, seeing, deciding and sending his word, gives no more.</summary>
        public const double OrderEverySlow = 5, OrderEveryQuick = 2.5;
        /// <summary>His men are at the enemy while any of them has one this near (m).</summary>
        public const double AtIt = 9;
        /// <summary>His foot stood with no enemy before them this many seconds: he leads them on again.</summary>
        public const double UnopposedFor = 6;
        /// <summary>The boldest man orders the charge this far (m) beyond a charge's run (COMMAND.march.chargeAt), the most cautious not at all (the march charges of itself); under this boldness nobody does.</summary>
        public const double BoldCharge = 18, BoldFrom = 0.6;
        /// <summary>He stands with his shot where he has this many shooters at least and more than the enemy's times one and his boldness.</summary>
        public const int StandShot = 4;
        /// <summary>He goes over to the attack once the enemy has lost this share of the men he counted at first.</summary>
        public const double Shaken = 1.0 / 3;
        /// <summary>His shot stand to shoot once the enemy is this near (m): about where the shooters left to themselves begin, and beyond it a man on the field cannot tell a hit.</summary>
        public const double ShootFrom = 40;

        /// <summary>The most cautious man keeps his horse in hand this long (s) after his foot are at the enemy, the boldest not at all.</summary>
        public const double HorseWaits = 12;
        /// <summary>This long (s) after he sent them, the horse are given back to themselves: a charge run out halts where it got to.</summary>
        public const double HorseOwnAfter = 20;
        /// <summary>The enemy's shot are worth the horse's charge from this many shooters.</summary>
        public const int ShotWorthIt = 3;

        /// <summary>A general who stands by his level's plan judges the field won at looks this far apart (s), the enemy's nearest having come no nearer between them than this (m).</summary>
        public const double WonLooksApart = 15, WonNoNearer = 1;

        /// <summary>The longest run (m) he asks of his foot to cross the ground the enemy's shot beats: of fresh men; of blown men their wind's share of it.</summary>
        public const double RunUnderShot = 25;

        /// <summary>The men history knows the temper of, by a part of the name the level gives its leader: how bold, how quick, each 0 to 1. False: not one of them.</summary>
        private static bool Known(string name, out double bold, out double quick)
        {
            bool Is(string part) => name.IndexOf(part, System.StringComparison.Ordinal) >= 0;
            bold = 0.5;
            quick = 0.5;
            if (Is("d'Albret")) { bold = 0.8; quick = 0.7; }          // the constable's van would not wait for its crossbows
            else if (Is("Francis I")) { bold = 0.9; quick = 0.8; }    // rode out before his own guns
            else if (Is("Nemours")) { bold = 0.8; quick = 0.6; }      // attacked at dusk against his captains' advice
            else if (Is("Gonzalo")) { bold = 0.15; quick = 0.5; }     // the Great Captain chose his ground and waited on it
            else if (Is("Henry V")) { bold = 0.5; quick = 0.8; }
            else if (Is("Lannoy")) { bold = 0.35; quick = 0.4; }
            else if (Is("Ishida")) { bold = 0.3; quick = 0.3; }
            else if (Is("Tokugawa")) { bold = 0.4; quick = 0.6; }
            else return false;
            return true;
        }

        /// <summary>
        /// How bold and how quick this commander is: the man himself where history knows him, else his army's kind: one of many riders is bold, one of many shooters cautious,
        /// any other in between.
        /// </summary>
        public static void TemperOf(World world, Fighter general, out double bold, out double quick)
        {
            if (Known(general.Body?.Inputs?.Name ?? "", out bold, out quick)) return;
            int men = 0, riders = 0, shooters = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != general.Corner) continue;
                men++;
                if (man.Mount != null) riders++;
                else if (CommandFns.GroupOf(man) == "shot") shooters++;
            }
            bold = riders * 3 > men ? 0.7 : shooters * 2 > men ? 0.3 : 0.5;
            quick = 0.5;
        }

        /// <summary>Once a step, before the orders are kept: each unplayed side's general looks when his look is due, and gives what he judges.</summary>
        public static void KeepFieldGenerals(AiData d, World world, OrderedSet<double> playerIds)
        {
            if (world.BattleMode != true || world.Commanders == null || world.NoFieldGenerals) return;
            for (int c = 0; c < 2; c++)
            {
                string corner = c == 0 ? "red" : "blue";
                if (!world.Commanders.TryGetValue(corner, out double? id) || id == null) continue;
                Fighter general = JsObj.At(world.Fighters, id.Value);
                if (general == null) continue;
                if (world.FieldGenerals == null) world.FieldGenerals = new OrderedMap<string, FieldGeneral>();
                if (!world.FieldGenerals.TryGetValue(corner, out FieldGeneral mind))
                {
                    mind = new FieldGeneral { LooksAt = world.Time + LookEvery };
                    for (int i = 0; i < world.Fighters.Count; i++)
                    {
                        Fighter man = world.Fighters[i];
                        if (man.Corner != corner) continue;
                        mind.Men++;
                        // (A rider his level put on a wing, waiting or already let go by its time: the level's plan for the horse, which he leaves alone.)
                        if (man.Wing != null && man.Wing.ByOrder != true) mind.LevelHorse = true;
                    }
                    world.FieldGenerals[corner] = mind;
                }
                if (mind.Men < LeastMen || world.Time < mind.LooksAt) continue;
                mind.LooksAt = world.Time + LookEvery;
                if (Played(world, corner, playerIds) || AiFns.FallenFromCommand(general) || !CommandFns.CanCommand(d, world, general) || FinalChargeFns.FinalChargeMade(world, corner)) continue;
                Look(d, world, corner, general, mind);
            }
        }

        /// <summary>Whether a player leads this side: any man of it played. It hears him alone, also while he gives no order.</summary>
        private static bool Played(World world, string corner, OrderedSet<double> playerIds)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == corner && (fighter.Player == true || (playerIds != null && playerIds.Contains(fighter.Id)))) return true;
            }
            return false;
        }

        /// <summary>Whether a side stands in ranks its level drew it up in (world.formations).</summary>
        private static Formation RanksOf(World world, string corner) =>
            world.Formations != null && world.Formations.TryGetValue(corner, out Formation ranks) ? ranks : null;

        /// <summary>A shooter with something left to shoot.</summary>
        private static bool CanShoot(Fighter man) => man.Weapon != null && man.Weapon.Held && man.Weapon.Spec.Ranged == true && man.Weapon.Spent != true && (man.Rounds ?? 1) > 0;

        /// <summary>
        /// One look at the field. At his first, the plan he came with: an order to each arm that needs one, together (it was agreed before the lines moved). After that one order
        /// at a time, no sooner after the last than a man on a horse could send his word.
        /// </summary>
        private static void Look(AiData d, World world, string corner, Fighter general, FieldGeneral mind)
        {
            if (mind.Planned) { Decide(d, world, corner, general, mind, true); return; }
            for (int given = 0; given < 3 && Decide(d, world, corner, general, mind, false); given++) { }
            mind.Planned = true;
        }

        /// <summary>What he sees and judges, and the one order that follows from it, given (true) if there is one; `spaced`: not sooner after his last than he can give one.</summary>
        private static bool Decide(AiData d, World world, string corner, Fighter general, FieldGeneral mind, bool spaced)
        {
            // A side drawn up in the ranks its level gave it keeps that plan (its drill: stand and volley, advance in testudo, the square): he adds nothing to it, until the
            // field is won and only a remnant stands before him.
            if (RanksOf(world, corner) != null) return !world.NoWonField && FieldWon(d, world, corner, general, mind, spaced);
            List<Fighter> line = CommandFns.EnemyLine(world, corner);
            if (line.Count == 0) return false;
            if (mind.Bold == null)
            {
                TemperOf(world, general, out double bold, out double quick);
                mind.Bold = bold;
                mind.Quick = quick;
                mind.Theirs = line.Count;
            }
            // What he sees of his own: the foot and the shot who hear him and can obey, how near the enemy stands to each arm, and how far his shot can hit.
            int foot = 0, shot = 0, loaded = 0;
            double footNearest = double.PositiveInfinity, shotNearest = double.PositiveInfinity, reach = ShootFrom, wind = 0;
            // (The enemy's places read once a look; each of his men's nearest of my foot, and each of my foot's nearest of his.)
            int n = line.Count;
            var ex = new double[n];
            var ez = new double[n];
            var theirs = new double[n];
            for (int j = 0; j < n; j++) { ex[j] = line[j].X[P.Pelvis * 3]; ez[j] = line[j].X[P.Pelvis * 3 + 2]; theirs[j] = double.PositiveInfinity; }
            var mine = new List<double>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != corner || ReferenceEquals(man, general) || !CommandFns.InStateToHear(man)) continue;
                bool shooter = CommandFns.GroupOf(man) == "shot";
                if (shooter) { shot++; if (CanShoot(man)) loaded++; }
                else { foot++; wind += man.Stamina; }
                double mx = man.X[P.Pelvis * 3], mz = man.X[P.Pelvis * 3 + 2];
                double nearest = double.PositiveInfinity;
                for (int j = 0; j < n; j++)
                {
                    double dx = ex[j] - mx, dz = ez[j] - mz, apart = dx * dx + dz * dz;
                    if (apart < nearest) nearest = apart;
                    if (!shooter && apart < theirs[j]) theirs[j] = apart;
                }
                nearest = JsMath.Sqrt(nearest);
                if (shooter) shotNearest = Js.Min(shotNearest, nearest);
                else { footNearest = Js.Min(footNearest, nearest); mine.Add(nearest); }
            }
            // How far the body of his foot is from the body of the enemy: not from one man run out ahead of either (one in ten of each may stand nearer, as the march's front counts).
            double bodies = double.PositiveInfinity;
            if (mine.Count > 0)
            {
                var sorted = new List<double>(theirs);
                Js.StableSort(sorted, (a, b) => a - b);
                Js.StableSort(mine, (a, b) => a - b);
                bodies = Js.Max(mine[mine.Count / 10], JsMath.Sqrt(sorted[n / 10]));
            }
            int theirShot = 0;
            for (int j = 0; j < n; j++) if (CanShoot(line[j])) theirShot++;
            mind.Unopposed = footNearest > AtIt ? mind.Unopposed + 1 : 0;
            if (footNearest > AtIt) mind.FootAtItSince = null;
            else if (mind.FootAtItSince == null) mind.FootAtItSince = world.Time;
            // What he means to do. He stands while he has clearly the more shot (the bolder he is, the more it takes), unless the enemy himself stands behind his level's ranks and
            // will never come; and no longer once his shot is spent or the enemy is shaken.
            Formation theirRanks = RanksOf(world, corner == "red" ? "blue" : "red");
            bool theyStand = theirRanks != null && !theirRanks.Drill.Advance;
            bool shaken = line.Count <= mind.Theirs * (1 - Shaken);
            string stance = !theyStand && !shaken && loaded >= StandShot && loaded > theirShot * (1 + mind.Bold.Value) ? "stand" : "attack";
            // (He does not change his mind back: an attack begun is carried through.)
            if (mind.Stance == "attack") stance = "attack";
            mind.Stance = stance;
            double every = OrderEverySlow + (OrderEveryQuick - OrderEverySlow) * mind.Quick.Value;
            if (spaced && world.Time - mind.OrderedAt < every) return false;
            string footOrder = CommandFns.StandingOrder(world, corner, "foot"), shotOrder = CommandFns.StandingOrder(world, corner, "shot");
            string kind, arm = null;
            double[] dir;
            if (HorseOrder(d, world, corner, general, mind, line, foot, out kind, out dir)) arm = "horse";
            else if (stance == "stand")
            {
                // Let them come through the arrows: the shot stand and shoot, the foot stand by them and fight what reaches them.
                if (shot > 0 && shotOrder != "hold") { kind = "hold"; arm = "shot"; }
                else if (foot > 0 && footOrder != "hold") { kind = "hold"; arm = "foot"; }
            }
            else
            {
                double chargeFrom = d.Command.Command.March.ChargeAt + (mind.Bold.Value >= BoldFrom ? BoldCharge * (mind.Bold.Value - BoldFrom) / (1 - BoldFrom) : 0);
                // Against shot he does not walk his men through the ground it beats: he gives the word a run away, and they cross it at speed. How long a run he asks is what his
                // men have wind for (he sees them blown: men come through mud run no 25 m and still arrive together), down to the march's own.
                if (theirShot >= StandShot && foot > 0) chargeFrom = Js.Max(chargeFrom, RunUnderShot * Js.Min(1, wind / foot));
                // The shot first, so that they do not run out ahead of the line: forward with the foot until they can hit, then standing to shoot; their own men again when the enemy is upon them.
                if (shot > 0 && shotNearest <= AtIt) mind.ShotLoose = true;
                if (shot > 0 && (mind.ShotLoose || loaded == 0)) { if (shotOrder != "free") { kind = "free"; arm = "shot"; } }
                else if (shot > 0 && shotNearest <= reach) { if (shotOrder != "hold") { kind = "hold"; arm = "shot"; } }
                else if (shot > 0 && shotOrder != "advance" && footNearest > AtIt) { kind = "advance"; arm = "shot"; }
                if (kind == null && foot > 0)
                {
                    // The attack goes in as one line: the foot advance in the order they stand in, at the march's pace, dressing on the slowest, and charge together from a charge's
                    // run (the march's own); a bold man gives the word from further off. Again when a charge has run out of men before it and the enemy stands elsewhere.
                    bool begin = (footOrder == "free" || footOrder == "hold") && footNearest > AtIt;
                    bool again = footOrder == "charge" && mind.Unopposed * LookEvery >= UnopposedFor;
                    if (footOrder == "advance" && bodies <= chargeFrom && chargeFrom > d.Command.Command.March.ChargeAt)
                    {
                        kind = "charge";
                        arm = "foot";
                        dir = CommandFns.WayToEnemy(world, corner, CommandFns.CommandAt(general));
                    }
                    else if (begin || again) { kind = "advance"; arm = "foot"; }
                }
            }
            if (kind == null) return false;
            CommandFns.GiveOrder(d, world, general, kind, dir, arm);
            if (CommandFns.StandingOrder(world, corner, arm) != kind) return false;
            mind.OrderedAt = world.Time;
            if (arm == "foot") mind.Unopposed = 0;
            if (arm == "horse" && kind == "charge") mind.HorseSentAt = world.Time;
            return true;
        }

        /// <summary>
        /// The general of a side that stands by its level's plan, once the day is won: the enemy still on their feet and unbroken are a quarter or less of those he counted at
        /// first and no more than half of his own standing men, and at two looks (a cautious man: three) `WonLooksApart` s apart their nearest has come no nearer: what he stood
        /// to receive is not coming. Then he takes his whole line forward on them, once (Advance to all, the player's order: it becomes the charge at the march's own distance,
        /// and a shooter with nothing left to shoot goes in with the rest); and when none of them is left standing unbroken, he halts it (Hold): no chase off the field.
        /// All of it counts a man on a horse can make; nothing of the enemy's wind or wounds.
        /// </summary>
        private static bool FieldWon(AiData d, World world, string corner, Fighter general, FieldGeneral mind, bool spaced)
        {
            List<Fighter> line = CommandFns.EnemyLine(world, corner);
            if (mind.Bold == null)
            {
                if (line.Count == 0) return false;
                TemperOf(world, general, out double bold, out double quick);
                mind.Bold = bold;
                mind.Quick = quick;
                mind.Theirs = line.Count;
            }
            int theirs = 0, own = 0;
            double nearest = double.PositiveInfinity;
            for (int j = 0; j < line.Count; j++) if (line[j].Panicked != true && line[j].Yielded == null) theirs++;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != corner || !CommandFns.InStateToHear(man)) continue;
                own++;
                double mx = man.X[P.Pelvis * 3], mz = man.X[P.Pelvis * 3 + 2];
                for (int j = 0; j < line.Count; j++)
                {
                    if (line[j].Panicked == true || line[j].Yielded != null) continue;
                    double dx = line[j].X[P.Pelvis * 3] - mx, dz = line[j].X[P.Pelvis * 3 + 2] - mz;
                    nearest = Js.Min(nearest, dx * dx + dz * dz);
                }
            }
            nearest = JsMath.Sqrt(nearest);
            double every = OrderEverySlow + (OrderEveryQuick - OrderEverySlow) * mind.Quick.Value;
            if (mind.Pursues)
            {
                // The remnant down, taken or gone: he halts his line where it stands.
                if (theirs > 0 || mind.PursuitOver || (spaced && world.Time - mind.OrderedAt < every)) return false;
                mind.PursuitOver = true;
                CommandFns.GiveOrder(d, world, general, "hold");
                mind.OrderedAt = world.Time;
                return true;
            }
            // (Two of his to each of theirs. At three to one in strength the battle is called for him as it is (BattleEnd's collapse); the standstills were below that: a dozen
            // archers before four or five spent men-at-arms.)
            bool remnant = theirs > 0 && theirs * 4 <= mind.Theirs && theirs * 2 <= own;
            if (!remnant) { mind.WonSeenAt = null; mind.WonLooks = 0; return false; }
            if (mind.WonSeenAt == null) { mind.WonSeenAt = world.Time; mind.WonNearest = nearest; mind.WonLooks = 1; return false; }
            if (world.Time - mind.WonSeenAt.Value < WonLooksApart) return false;
            // (Nearer by more than a shuffle: they are still coming on, and he still stands to receive them. He begins his watch again.)
            if (nearest < mind.WonNearest - WonNoNearer) { mind.WonSeenAt = world.Time; mind.WonNearest = nearest; mind.WonLooks = 1; return false; }
            if (mind.WonLooks + 1 < (mind.Bold.Value >= 0.5 ? 2 : 3)) { mind.WonSeenAt = world.Time; mind.WonNearest = nearest; mind.WonLooks++; return false; }
            if (spaced && world.Time - mind.OrderedAt < every) return false;
            CommandFns.GiveOrder(d, world, general, "advance", CommandFns.WayToEnemy(world, corner, CommandFns.CommandAt(general)));
            if (CommandFns.StandingOrder(world, corner) != "advance") return false;
            mind.Pursues = true;
            mind.OrderedAt = world.Time;
            return true;
        }

        /// <summary>
        /// What he tells his horse now, if anything (true: `kind`, and for a charge `dir`). Nothing where the level gave its horse a time of their own (a wing waiting by the
        /// level's plan: horse first at Agincourt, late at Sekigahara), or he has no riders up.
        /// </summary>
        private static bool HorseOrder(AiData d, World world, string corner, Fighter general, FieldGeneral mind, List<Fighter> line, int foot, out string kind, out double[] dir)
        {
            kind = null;
            dir = null;
            if (mind.LevelHorse || (world.Wings != null && world.Wings.Ordered != true)) return false;
            int riders = 0;
            double rx = 0, rz = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter man = world.Fighters[i];
                if (man.Corner != corner || ReferenceEquals(man, general) || man.Mount == null || man.State != "up" || man.Panicked == true || man.Fled == true) continue;
                riders++;
                rx += man.Mount.At[0];
                rz += man.Mount.At[1];
            }
            if (riders == 0) return false;
            string standing = CommandFns.StandingOrder(world, corner, "horse");
            if (mind.HorseSentAt != null)
            {
                if (standing == "charge" && world.Time - mind.HorseSentAt.Value >= HorseOwnAfter) { kind = "free"; return true; }
                return false;
            }
            bool due = foot == 0 || (mind.FootAtItSince != null && world.Time - mind.FootAtItSince.Value >= HorseWaits * (1 - mind.Bold.Value));
            if (!due)
            {
                if (standing == "hold") return false;
                kind = "hold";
                return true;
            }
            // Where to: the enemy's shot, if they stand nearer his riders than the enemy's other foot do (uncovered); else the end of the enemy's line nearer his riders, and a
            // little beyond it, so that they come in on its flank and not on its front.
            double[] from = { rx / riders, rz / riders };
            double sx = 0, sz = 0, ox = 0, oz = 0;
            int shooters = 0, others = 0;
            Fighter end = null;
            double[] him = CommandFns.CommandAt(general);
            double[] way = CommandFns.WayToEnemy(world, corner, him) ?? new double[] { corner == "red" ? 1 : -1, 0 };
            double[] left = { -way[1], way[0] };
            double side = (from[0] - him[0]) * left[0] + (from[1] - him[1]) * left[1] >= 0 ? 1 : -1;
            double furthest = double.NegativeInfinity;
            for (int j = 0; j < line.Count; j++)
            {
                double[] at = CommandFns.CommandAt(line[j]);
                if (CanShoot(line[j])) { shooters++; sx += at[0]; sz += at[1]; }
                else { others++; ox += at[0]; oz += at[1]; }
                double across = side * ((at[0] - him[0]) * left[0] + (at[1] - him[1]) * left[1]);
                if (across > furthest) { furthest = across; end = line[j]; }
            }
            double[] target = null;
            if (shooters >= ShotWorthIt)
            {
                double[] shot = { sx / shooters, sz / shooters };
                if (others == 0 || CommandFns.CommandApart(from, shot) < CommandFns.CommandApart(from, new[] { ox / others, oz / others })) target = shot;
            }
            if (target == null && end != null)
            {
                double[] at = CommandFns.CommandAt(end);
                target = new[] { at[0] + side * left[0] * 2, at[1] + side * left[1] * 2 };
            }
            if (target == null) return false;
            double far = CommandFns.CommandApart(him, target);
            if (far < 1e-6) return false;
            kind = "charge";
            dir = new[] { (target[0] - him[0]) / far, (target[1] - him[1]) / far };
            return true;
        }
    }
}
