// src/battleend.js, all of it (slice A11a, BF part a): when a battle is decided. A duel or a fight of a few men ends on the last-man rule
// (physics.js boutWinner); a battle (BATTLE_END.minSide men a side or more) in two steps: the defeat (world.verdictPending: a side collapsing,
// held `holdFor` s), then the verdict (world.verdict: the defeat standing `confirmFor` s by lines loosened by `rally`, or the momentum against
// it); a time limit counted from first contact; a people's last charge of itself; and the chase after the verdict (chaseOver). The source's
// head comment is the design; each function below names its lines.
//
// What it imports (A11b): ai.js stillFighting, strengthOf (AiFns.Generals.cs) and pastFighting (AiFns.Mind.cs); physics.js boutWinner
// (Physics.Wounding.BoutWinner, its inFight IntentFns'); finalcharge.js sidePeople, finalChargeTradition and finalChargeMade, ported at the
// foot of this file (the rest of finalcharge.js, finalChargeNerve, is the think's: AI/FinalChargeFns.cs).
// Not ported on this base, and so thrown where reached (NotPortedException naming the site and its owner), never skipped:
//  - The placeholder (the private function at the foot of this file): command.js giveFinalCharge (reached only by a side of a people with the
//    last charge's tradition, the Japanese, in contact and all but beaten: no golden site's). command.js canCommand, a placeholder here until
//    B1b-2 ported it (Core/AI/CommandFns.Can.cs), is that port since SRC-MOVE-3.
// And one census stand-in, read absent (nothing to throw: a read): finalcharge.js's world.finalCharge (finalChargeMade's), whose one writer
// is command.js giveFinalCharge, a placeholder here, so no record holds the key.
// The world's keys are the census's fields, read as they are and written as the JS writes them, each write a key log entry (a JS object
// takes a new key last): contactLook, contactAt, collapseSince (null or a time by corner) and verdictLog (E4c's battle:general, judgeBattle
// each frame); verdict, verdictPending and finalChargeAuto (A11c's verdict:collapsed and verdict:concluded: test/battleend.test.js's
// battles judged to a defeat, a verdict and the player's Conclude, the first made as tools/battlesim.js --noauto makes its world);
// chaseQuietSince (gen-shape's ADDED: no census fight runs a verdict's chase).
// A duel's path (isBattle false) is judgeBattle's first lines and boutWinner: it reaches none of this file's placeholders.
// Proof: Tests/VerdictGoldenTests.cs against Tools~/golden/verdict.mjs on B2's frames of the eight replays (sarhu60's sequences reach the battle's
// branches, the flagship duels the duel's).
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Game
{
    /// <summary>
    /// battleend.js:70-108 BATTLE_END, hand-typed (no generator reads battleend.js yet); VerdictGoldenTests checks every number against the
    /// JS's bits (verdict.json `battleEnd`). `Against` is `Math.log(2)` as V8 computes it (Foundation's JsMath.Log).
    /// </summary>
    public static class BattleEndSpec
    {
        public const double MinSide = 4;
        public const double Remnant = 0.15;
        public const double Outnumbered = 3;
        public const double Spent = 0.25;
        public const double SpentOutnumbered = 2;
        public const double HoldFor = 6;
        public const double ConfirmFor = 15;
        public const double Rally = 1.5;
        public static readonly double Against = JsMath.Log(2);
        public const double ExchangeWeight = 1;
        public const double Prior = 2;
        public const double TimeLimit = 300;
        public const double ContactRange = 3;
        public const double ContactEvery = 0.5;
        public const double ApproachMost = 300;
        public const double DrawWithin = 1.25;
        public const double Quiet = 5;
        public const double ChaseMost = 240;
        /// <summary>Unity's own: a battle nobody fights any more is over once the field has stood still this long (s).</summary>
        public const double StandFor = 60;
    }

    /// <summary>battleend.js:120 sideFighting's `{ men, fighting, worth, strength }`: a side's men, those still fighting, worth, strength.</summary>
    public sealed class SideStrength
    {
        public double Men;
        public double Fighting;
        public double Worth;
        public double Strength;
    }

    /// <summary>The `sides` judgeBattle reckons once and hands on (`{ red: sideFighting(...), blue: sideFighting(...) }`).</summary>
    public sealed class BattleSides
    {
        public SideStrength Red;
        public SideStrength Blue;

        public SideStrength this[string corner] => corner == "red" ? Red : Blue;
    }

    public static class BattleEnd
    {
        // battleend.js:110-111 BATTLE_CORNERS ['red', 'blue'] (game code holds no static array: the corner at an index, in that order).
        private const int BattleCorners = 2;
        private static string CornerAt(int index) => index == 0 ? "red" : "blue";
        private static string FoeCorner(string corner) => corner == "red" ? "blue" : "red";

        /// <summary>battleend.js:114 isBattle: each side `minSide` men or more at the start; a level's stage never is.</summary>
        public static bool IsBattle(World world)
        {
            if (world.Stage != null) return false;
            for (int c = 0; c < BattleCorners; c++)
            {
                int count = 0;
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == CornerAt(c)) count++;
                if (!(count >= BattleEndSpec.MinSide)) return false;
            }
            return true;
        }

        /// <summary>battleend.js:120 sideFighting: a side's men still fighting, how many it had, what it came with, and their strength.</summary>
        private static SideStrength SideFighting(AiData d, World world, string corner)
        {
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) men.Add(world.Fighters[i]);
            var fighting = new List<Fighter>();
            for (int i = 0; i < men.Count; i++) if (StillFighting(men[i])) fighting.Add(men[i]);
            // :124 each man's worth as he came to the field (ai.js keepSides), or as he is if not yet sized up.
            double worth = 0;
            for (int i = 0; i < men.Count; i++) worth = worth + (men[i].AiWorth ?? StrengthOf(d, world, men[i]));
            double strength = 0;
            for (int i = 0; i < fighting.Count; i++) strength = strength + StrengthOf(d, world, fighting[i]);
            return new SideStrength { Men = men.Count, Fighting = fighting.Count, Worth = worth, Strength = strength };
        }

        /// <summary>
        /// battleend.js:132 sideCollapsed: `mine` collapsing against `theirs`: nobody still fighting, a remnant outnumbered, or its assault spent;
        /// `slack` (1, or `rally` for whether a defeat still stands) loosens every threshold.
        /// </summary>
        private static bool SideCollapsed(SideStrength mine, SideStrength theirs, double slack = 1)
        {
            if (mine.Fighting == 0) return true;
            if (mine.Fighting <= BattleEndSpec.Remnant * slack * mine.Men && theirs.Strength >= (BattleEndSpec.Outnumbered / slack) * mine.Strength) return true;
            return mine.Strength <= BattleEndSpec.Spent * slack * mine.Worth && theirs.Strength >= (BattleEndSpec.SpentOutnumbered / slack) * mine.Strength;
        }

        /// <summary>Unity's own, a switch for measuring (world.NoCollapseWithAsManyMen): a side with at least as many men still fighting as the other is not collapsing.</summary>
        private static bool StandsByHeads(World world, SideStrength mine, SideStrength theirs) => world.NoCollapseWithAsManyMen && mine.Fighting > 0 && mine.Fighting >= theirs.Fighting;

        private static BattleSides Reckon(AiData d, World world, string corner)
        {
            // (`{ [corner]: sideFighting(world, corner), [other]: sideFighting(world, other) }`: `corner`'s side reckoned first.)
            string other = FoeCorner(corner);
            SideStrength mine = SideFighting(d, world, corner);
            SideStrength theirs = SideFighting(d, world, other);
            return corner == "red" ? new BattleSides { Red = mine, Blue = theirs } : new BattleSides { Red = theirs, Blue = mine };
        }

        /// <summary>
        /// battleend.js:144 momentumOf: `corner`'s momentum over the other's as a log ratio (0 even, ln 2 two to one its way): the recent exchange
        /// (world.sides' recentDown, faded to now by AI.exchange's half-life) weighted `exchangeWeight`, plus its strength over theirs.
        /// </summary>
        public static double MomentumOf(AiData d, World world, string corner, BattleSides sides = null)
        {
            string other = FoeCorner(corner);
            if (sides == null) sides = Reckon(d, world, corner);
            double average = (sides[corner].Worth / Js.Max(1, sides[corner].Men) + sides[other].Worth / Js.Max(1, sides[other].Men)) / 2;
            if (average == 0 || double.IsNaN(average)) average = 1;   // `|| 1`
            double prior = BattleEndSpec.Prior * average;
            double halfLife = d.Ai.Ai.Exchange.HalfLife;
            double Recent(Side side) =>
                (side != null ? side.RecentDown : 0) * JsMath.Pow(0.5, Js.Max(0, world.Time - (side != null ? side.DownAt : world.Time)) / halfLife);
            double exchange = JsMath.Log((Recent(SideOf(world, other)) + prior) / (Recent(SideOf(world, corner)) + prior));
            double strength = JsMath.Log((sides[corner].Strength + prior) / (sides[other].Strength + prior));
            return BattleEndSpec.ExchangeWeight * exchange + strength;
        }

        /// <summary>`world.sides?.[corner]`.</summary>
        private static Side SideOf(World world, string corner) => world.Sides != null && world.Sides.TryGetValue(corner, out Side side) ? side : null;

        /// <summary>battleend.js:158 inContact: a man of each side, both still fighting, within `contactRange` of each other (hip to hip).</summary>
        private static bool InContact(World world)
        {
            double range = BattleEndSpec.ContactRange;
            var reds = new List<Fighter>();
            var blues = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (!StillFighting(fighter)) continue;
                if (fighter.Corner == "red") reds.Add(fighter);
                else if (fighter.Corner == "blue") blues.Add(fighter);
            }
            for (int r = 0; r < reds.Count; r++)
            {
                double rx = reds[r].X[P.Pelvis * 3];
                double rz = reds[r].X[P.Pelvis * 3 + 2];
                for (int b = 0; b < blues.Count; b++)
                {
                    double dx = blues[b].X[P.Pelvis * 3] - rx;
                    double dz = blues[b].X[P.Pelvis * 3 + 2] - rz;
                    if (dx * dx + dz * dz <= range * range) return true;
                }
            }
            return false;
        }

        /// <summary>battleend.js:179 keepContact: first contact (world.contactAt), looked for every `contactEvery` s until it comes.</summary>
        private static void KeepContact(World world)
        {
            if (ContactAtOf(world) != null) return;
            double? look = ContactLookOf(world);
            if (look != null && world.Time - look.Value < BattleEndSpec.ContactEvery) return;
            SetContactLook(world, world.Time);
            if (InContact(world)) SetContactAt(world, world.Time);
        }

        /// <summary>
        /// battleend.js:190 battleTimeLimit: when the battle is judged at the latest: `timeLimit` s from first contact, never before the world's
        /// own `timeLimit`; no contact yet, `approachMost` s past the world's limit.
        /// </summary>
        public static double BattleTimeLimit(World world)
        {
            double @base = world.TimeLimit ?? BattleEndSpec.TimeLimit;
            double? contactAt = ContactAtOf(world);
            return contactAt == null ? @base + BattleEndSpec.ApproachMost : Js.Max(@base, contactAt.Value + BattleEndSpec.TimeLimit);
        }

        /// <summary>
        /// battleend.js:197 settleVerdict: the verdict made final, kept on the world (the defeat cleared first): `{ ...verdict, time }`, the
        /// census's Verdict (winner, how, since, concluded only from the player's Conclude, time: its [JsKeys] order; a null concluded, no key).
        /// </summary>
        private static Verdict SettleVerdict(World world, string winner, string how, double since, bool? concluded = null)
        {
            SetPending(world, null);
            var verdict = new Verdict { Winner = winner, How = how, Since = since, Concluded = concluded, Time = world.Time };
            SetVerdict(world, verdict);
            return verdict;
        }

        /// <summary>battleend.js:203 logOf: world.verdictLog, made on first use.</summary>
        private static VerdictLog LogOf(World world)
        {
            VerdictLog log = VerdictLogOf(world);
            if (log != null) return log;
            log = new VerdictLog { Set = 0, Cleared = 0, Reversed = 0, LastLoser = null };
            SetVerdictLog(world, log);
            return log;
        }

        /// <summary>`since[corner]` of world.collapseSince: a time, or null (null, or a key it lacks: neither is `!== null` and a time).</summary>
        private static double? SinceAt(OrderedMap<string, double?> since, string corner) =>
            since != null && since.TryGetValue(corner, out double? at) ? at : null;

        /// <summary>
        /// battleend.js:212 judgeBattle: the verdict, judged now and kept (world.verdict), or null while undecided; a battle's defeat before its
        /// verdict is world.verdictPending. A duel or a small fight: the last-man rule alone (boutWinner).
        /// </summary>
        public static Verdict JudgeBattle(AiData d, World world)
        {
            Verdict kept = VerdictOf(world);
            if (kept != null) return kept;
            bool battle = IsBattle(world);
            if (!battle)
            {
                string last = Wounding.BoutWinner(world);
                return !string.IsNullOrEmpty(last) ? SettleVerdict(world, last, "last", world.Time) : null;
            }
            KeepContact(world);
            var sides = new BattleSides { Red = SideFighting(d, world, "red"), Blue = SideFighting(d, world, "blue") };
            // :222 `world.collapseSince ??= { red: null, blue: null }` (a plain object: a JS Object's dictionary).
            OrderedMap<string, double?> since = CollapseSinceOf(world);
            if (since == null)
            {
                since = new OrderedMap<string, double?>(true);
                since["red"] = null;
                since["blue"] = null;
                SetCollapseSince(world, since);
            }
            for (int c = 0; c < BattleCorners; c++)
            {
                string corner = CornerAt(c);
                bool down = SideCollapsed(sides[corner], sides[FoeCorner(corner)]) && !StandsByHeads(world, sides[corner], sides[FoeCorner(corner)]);
                // `since[corner] = down ? since[corner] ?? world.time : null`.
                double? had = since.TryGetValue(corner, out double? was) ? was : null;
                since[corner] = down ? had ?? world.Time : null;
            }
            VerdictLog log = LogOf(world);
            // :228-236 a defeat standing: still beaten (the loosened lines), or the momentum still against it; else rallied, and cleared.
            VerdictPending pending = PendingOf(world);
            if (pending != null)
            {
                bool beaten = (SideCollapsed(sides[pending.Loser], sides[pending.Winner], BattleEndSpec.Rally) || MomentumOf(d, world, pending.Loser, sides) < -BattleEndSpec.Against)
                    && !StandsByHeads(world, sides[pending.Loser], sides[pending.Winner]);
                if (!beaten)
                {
                    log.Cleared += 1;
                    SetPending(world, null);
                    pending = null;
                }
            }
            if (pending == null)
            {
                // :239 both gone at once: the one that went first lost (`.filter(...).sort((a, b) => since[a] - since[b])[0]`: of two, V8's sort
                // puts blue first only when since.blue - since.red < 0; equal, red stays first).
                string lost = null;
                double? redSince = SinceAt(since, "red");
                double? blueSince = SinceAt(since, "blue");
                bool redGone = redSince != null && world.Time - redSince.Value >= BattleEndSpec.HoldFor;
                bool blueGone = blueSince != null && world.Time - blueSince.Value >= BattleEndSpec.HoldFor;
                if (redGone && blueGone) lost = blueSince.Value - redSince.Value < 0 ? "blue" : "red";
                else if (redGone) lost = "red";
                else if (blueGone) lost = "blue";
                if (lost != null)
                {
                    log.Set += 1;
                    // `log.lastLoser && log.lastLoser !== lost` (null, or a corner's name: never an empty string).
                    if (!string.IsNullOrEmpty(log.LastLoser) && log.LastLoser != lost) log.Reversed += 1;
                    log.LastLoser = lost;
                    pending = new VerdictPending { Winner = FoeCorner(lost), Loser = lost, How = "collapsed", Time = world.Time };
                    SetPending(world, pending);
                }
            }
            for (int c = 0; c < BattleCorners; c++) if (LastChargeDue(d, world, CornerAt(c), sides)) CommandFns.GiveFinalCharge(d, world, CornerAt(c), null, true);
            if (pending != null && world.Time - pending.Time >= BattleEndSpec.ConfirmFor) return SettleVerdict(world, pending.Winner, HowOf(world, pending.Winner), pending.Time);
            // (Unity's own. The field stands still: nobody at anybody, no shot, nobody coming nearer, for `standFor` s. That was the end of the day: the side with clearly
            // the more men still able to fight holds the field, else nobody does. Not while a player leads a side and may yet order something: he is offered to conclude.)
            bool stands = Standstill(world);
            if (pending == null && stands && !PlayerLeads(d, world) && world.NoStandstill) world.StandWouldAt ??= world.Time;
            else if (pending == null && stands && !PlayerLeads(d, world))
            {
                string stood = world.Rules?.Holds;
                if (!string.IsNullOrEmpty(stood) && sides[stood].Fighting > 0) return SettleVerdict(world, stood, "held", world.StandSince.Value);
                return SettleVerdict(world, HoldsTheField(world, sides.Red.Fighting, sides.Blue.Fighting), "standstill", world.StandSince.Value);
            }
            if (world.Time >= BattleTimeLimit(world))
            {
                if (pending != null) return SettleVerdict(world, pending.Winner, HowOf(world, pending.Winner), pending.Time);
                // (An assault that has not carried by then has failed: whoever had the breach to hold has held it, however many are left on either side.)
                string holds = world.Rules?.Holds;
                if (!string.IsNullOrEmpty(holds) && sides[holds].Fighting > 0) return SettleVerdict(world, holds, "held", world.Time);
                // (Unity's own: at the clock, as at a standstill, who holds the field is who has clearly the more men still able to fight, not how the fight was scored on
                // the way: seven men-at-arms left of thirty-one "held the field" before fifteen archers by their strength and the last exchange.)
                // (By heads first here: the clock may fall on a fight still going, and an attacker with a quarter more men still fighting has the field, ditch or no ditch.)
                // Nobody by heads: the side with ground to hold in this battle (world.HeldGround), still fighting on it, has held it.
                if (!world.NoStandstill)
                {
                    string ahead = HoldsTheField(sides.Red.Fighting, sides.Blue.Fighting);
                    if (ahead == null && world.HeldGround != null && sides[world.HeldGround].Fighting > 0) ahead = world.HeldGround;
                    return SettleVerdict(world, ahead, "time", world.Time);
                }
                double red = MomentumOf(d, world, "red", sides);
                bool even = Math.Abs(red) <= JsMath.Log(BattleEndSpec.DrawWithin);
                return SettleVerdict(world, even ? null : red > 0 ? "red" : "blue", "time", world.Time);
            }
            return null;
        }

        /// <summary>Who holds the field when the fighting has stopped: the side with the more men still fighting, by `drawWithin` at least; else nobody (null).</summary>
        /// <summary>
        /// The side that had ground to hold in this battle (world.HeldGround, the level's own word: Game/GroundToHold.cs): the fighting stopped and men of it still in the
        /// fight, the attack on it has died away and the field is its own, whatever the count. Else by heads.
        /// </summary>
        private static string HoldsTheField(World world, double red, double blue)
        {
            if (world.HeldGround == "red" && red > 0) return "red";
            if (world.HeldGround == "blue" && blue > 0) return "blue";
            return HoldsTheField(red, blue);
        }

        private static string HoldsTheField(double red, double blue)
        {
            if (red > blue && red >= BattleEndSpec.DrawWithin * blue) return "red";
            if (blue > red && blue >= BattleEndSpec.DrawWithin * red) return "blue";
            return null;
        }

        /// <summary>Whether the field has stood still its `standFor` s as last looked at (the Conclude button's: a played battle is then the player's to end).</summary>
        public static bool StoodStill(World world) =>
            VerdictOf(world) == null && !world.NoStandstill && world.StandSince != null && world.Time - world.StandSince.Value >= BattleEndSpec.StandFor;

        /// <summary>Whether a player leads a side and can still command it (as lastChargeDue asks).</summary>
        private static bool PlayerLeads(AiData d, World world)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Player == true && CommandFns.CanCommand(d, world, fighter)) return true;
            }
            return false;
        }

        /// <summary>
        /// Unity's own: whether the field has stood still for `standFor` s since the lines first met (kept on the world, looked at every `contactEvery` s): no man still
        /// fighting within `contactRange` of an enemy still fighting, nothing loosed, shot or thrown, and the two sides' nearest men no nearer by `contactRange` than when the
        /// quiet began. Any of them broken, the count begins again.
        /// </summary>
        public static bool Standstill(World world)
        {
            if (ContactAtOf(world) == null) return false;
            if (world.StandLook != null && world.Time - world.StandLook.Value < BattleEndSpec.ContactEvery) return world.StandSince != null && world.Time - world.StandSince.Value >= BattleEndSpec.StandFor;
            world.StandLook = world.Time;
            double gap = double.PositiveInfinity;
            bool shot = false;
            if (world.StandEvents > world.Events.Count) world.StandEvents = 0;
            for (; world.StandEvents < world.Events.Count; world.StandEvents++)
            {
                string kind = world.Events[world.StandEvents].Kind;
                if (kind == "loosed" || kind == "shot" || kind == "thrown") shot = true;
            }
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != "red" || !StillFighting(fighter)) continue;
                for (int j = 0; j < world.Fighters.Count; j++)
                {
                    Fighter other = world.Fighters[j];
                    if (other.Corner != "blue" || !StillFighting(other)) continue;
                    double dx = other.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], dz = other.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2];
                    gap = Js.Min(gap, dx * dx + dz * dz);
                }
            }
            gap = JsMath.Sqrt(gap);
            bool still = gap > BattleEndSpec.ContactRange && !double.IsInfinity(gap) && world.StandSince != null && !shot && gap >= world.StandGap - BattleEndSpec.ContactRange;
            if (!still)
            {
                world.StandSince = gap > BattleEndSpec.ContactRange && !double.IsInfinity(gap) ? world.Time : (double?)null;
                world.StandGap = gap;
                return false;
            }
            return world.Time - world.StandSince.Value >= BattleEndSpec.StandFor;
        }

        /// <summary>battleend.js:248 howOf: 'last' when the winner is boutWinner's (the other side all out), else 'collapsed'.</summary>
        private static string HowOf(World world, string winner) => Wounding.BoutWinner(world) == winner ? "last" : "collapsed";

        /// <summary>
        /// battleend.js:263 lastChargeDue: whether `corner` gives its last charge of itself now: of a people with the tradition, not made yet, the
        /// lines met, not commanded by the man played, and all but beaten.
        /// </summary>
        public static bool LastChargeDue(AiData d, World world, string corner, BattleSides sides = null)
        {
            // (`world.finalChargeAuto[corner]` false: never of itself, the tools' switch: tools/battlesim.js --noauto.)
            if (VerdictOf(world) != null || ContactAtOf(world) == null || FinalChargeAutoOf(world, corner) == false || FinalChargeMade(world, corner) || !FinalChargeTradition(d, world, corner)) return false;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Player == true && fighter.Corner == corner && CommandFns.CanCommand(d, world, fighter)) return false;
            }
            VerdictPending pending = PendingOf(world);
            // `world.collapseSince?.[corner] != null`
            OrderedMap<string, double?> collapse = CollapseSinceOf(world);
            if ((pending != null && pending.Loser == corner) || (collapse != null && collapse.TryGetValue(corner, out double? began) && began != null)) return true;
            if (sides == null) sides = Reckon(d, world, corner);
            return SideCollapsed(sides[corner], sides[FoeCorner(corner)], BattleEndSpec.Rally) && MomentumOf(d, world, corner, sides) < -BattleEndSpec.Against;
        }

        /// <summary>
        /// battleend.js:277 concludeBattle: the player's call (the Conclude button; sim.js's 'conclude' action): a defeat standing made the verdict
        /// now. Nothing without one. The verdict, or null.
        /// </summary>
        public static Verdict ConcludeBattle(World world)
        {
            Verdict kept = VerdictOf(world);
            if (kept != null) return kept;
            VerdictPending pending = PendingOf(world);
            // (Unity's own: with no defeat standing, a field that stands still is his to conclude too: BattleEnd.Standstill, the verdict the watched battle gives of itself.)
            if (pending == null && StoodStill(world))
            {
                string stood = world.Rules?.Holds;
                if (!string.IsNullOrEmpty(stood)) return SettleVerdict(world, stood, "held", world.StandSince.Value, true);
                double red = 0, blue = 0;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (!StillFighting(fighter)) continue;
                    if (fighter.Corner == "red") red++;
                    else if (fighter.Corner == "blue") blue++;
                }
                return SettleVerdict(world, HoldsTheField(world, red, blue), "standstill", world.StandSince.Value, true);
            }
            if (pending == null) return null;
            return SettleVerdict(world, pending.Winner, Wounding.BoutWinner(world) == pending.Winner ? "last" : "collapsed", pending.Time, true);
        }

        /// <summary>
        /// battleend.js:288 pursuing: whether any man of `winner`'s side, on his feet and fighting, goes for a man of the other side still on his
        /// feet and in the fight (not yielded and spared, not crawling off, not fled).
        /// </summary>
        public static bool Pursuing(World world, string winner)
        {
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != winner || FocusUndefined(fighter) || !StillFighting(fighter)) continue;
                Fighter prey = FighterAt(world, fighter.Focus);
                if (prey != null && prey.Corner != winner && prey.State == "up" && prey.Fled != true && prey.Dormant != true && !PastFighting(prey)) return true;
            }
            return false;
        }

        /// <summary>
        /// `fighter.focus === undefined`: the key absent or holding undefined (E4b's key log, where the man has one; a man made without one: his
        /// `focus` field is written undefined when null, [Js(Undefined = true)]). A null focus is not undefined: stillFighting is asked, and
        /// `world.fighters[null]` is no man.
        /// </summary>
        private static bool FocusUndefined(Fighter fighter)
        {
            if (fighter.Focus != null) return false;
            JsKeyLog log = ((IJsKeyLogged)fighter).KeyLog;
            if (log == null) return true;
            for (int k = 0; k < log.Count; k++) if (log.KeyAt(k) == "focus") return log.UndefinedAt(k);
            return true;
        }

        /// <summary>`world.fighters[index]`: undefined (null) for null, a fraction, or an index outside the list.</summary>
        private static Fighter FighterAt(World world, double? index)
        {
            if (index == null) return null;
            double at = index.Value;
            if (!(at >= 0) || at >= world.Fighters.Count || Math.Floor(at) != at) return null;
            return world.Fighters[(int)at];
        }

        /// <summary>
        /// battleend.js:302 chaseOver: whether the chase after the verdict is over: nobody of the winners after a man of the beaten for `quiet` s,
        /// or `chaseMost` s since the verdict; false with no verdict; a draw, as soon as it is quiet (world.chaseQuietSince keeps when it began).
        /// </summary>
        public static bool ChaseOver(World world)
        {
            Verdict verdict = VerdictOf(world);
            if (verdict == null) return false;
            if (world.Time - verdict.Time >= BattleEndSpec.ChaseMost) return true;
            bool chasing = false;
            for (int c = 0; c < BattleCorners && !chasing; c++)
            {
                string corner = CornerAt(c);
                chasing = (!string.IsNullOrEmpty(verdict.Winner) ? verdict.Winner == corner : true) && Pursuing(world, corner);
            }
            if (chasing)
            {
                SetChaseQuietSince(world, null);
                return false;
            }
            double? quiet = ChaseQuietSinceOf(world);
            if (quiet == null)
            {
                quiet = world.Time;
                SetChaseQuietSince(world, quiet);
            }
            return world.Time - quiet.Value >= BattleEndSpec.Quiet;
        }

        // ---- The world's keys (the head of this file) -------------------------------------------------------------------------------------------
        // The census's fields: read as they are; each write is the JS statement `world.key = value`, so the key log takes a new key last (and
        // keeps a key written null, as `world.chaseQuietSince = null` and `world.verdictPending = null` do: present, holding null).

        private static Verdict VerdictOf(World world) => world.Verdict;                                   // world.verdict
        private static VerdictPending PendingOf(World world) => world.VerdictPending;                     // world.verdictPending ?? null

        /// <summary>`world.finalChargeAuto?.[corner]`: the side's switch (false: no last charge of itself), or null (no switch, or no key).</summary>
        private static bool? FinalChargeAutoOf(World world, string corner) =>
            world.FinalChargeAuto != null && world.FinalChargeAuto.TryGetValue(corner, out bool auto) ? auto : (bool?)null;

        private static OrderedMap<string, double?> CollapseSinceOf(World world) => world.CollapseSince;   // world.collapseSince
        private static VerdictLog VerdictLogOf(World world) => world.VerdictLog;                     // world.verdictLog
        private static double? ContactAtOf(World world) => world.ContactAt;                               // world.contactAt
        private static double? ContactLookOf(World world) => world.ContactLook;                           // world.contactLook
        private static double? ChaseQuietSinceOf(World world) => world.ChaseQuietSince;                   // world.chaseQuietSince

        private static void SetVerdict(World world, Verdict verdict)
        {
            world.Verdict = verdict;
            world.JsSet("verdict");
        }

        private static void SetPending(World world, VerdictPending pending)
        {
            world.VerdictPending = pending;
            world.JsSet("verdictPending");
        }

        private static void SetCollapseSince(World world, OrderedMap<string, double?> since)
        {
            world.CollapseSince = since;
            world.JsSet("collapseSince");
        }

        private static void SetVerdictLog(World world, VerdictLog log)
        {
            world.VerdictLog = log;
            world.JsSet("verdictLog");
        }

        private static void SetContactLook(World world, double time)
        {
            world.ContactLook = time;
        }

        private static void SetContactAt(World world, double time)
        {
            world.ContactAt = time;
        }

        private static void SetChaseQuietSince(World world, double? time)
        {
            world.ChaseQuietSince = time;
            world.JsSet("chaseQuietSince");
        }

        // ---- What this file imports (the head of this file) --------------------------------------------------------------------------------

        /// <summary>ai.js:3098 stillFighting.</summary>
        private static bool StillFighting(Fighter fighter) => AiFns.StillFighting(fighter);

        /// <summary>ai.js:3079 strengthOf.</summary>
        private static double StrengthOf(AiData d, World world, Fighter fighter) => AiFns.StrengthOf(d, world.Tables, fighter);

        /// <summary>ai.js:3245 pastFighting.</summary>
        private static bool PastFighting(Fighter fighter) => AiFns.PastFighting(fighter);

        /// <summary>finalcharge.js:52 finalChargeMade: `Boolean(world?.finalCharge?.[corner])`, whether a side has made its last charge.</summary>
        private static bool FinalChargeMade(World world, string corner) => FinalChargeFns.FinalChargeMade(world, corner);

        /// <summary>
        /// finalcharge.js:49 finalChargeTradition: whether a side gives the last charge of itself (its people's FINAL_CHARGE.peoples entry's
        /// `auto`). `peoples[null]` is no entry.
        /// </summary>
        private static bool FinalChargeTradition(AiData d, World world, string corner)
        {
            FinalChargePeoplesEntry entry = JsObj.At(d.FinalCharge.FinalCharge.Peoples, SidePeople(d, world, corner));
            return entry != null && entry.Auto;
        }

        /// <summary>
        /// finalcharge.js:33 sidePeople: the people (outfits.js faction) a side is of, the faction of FINAL_CHARGE.share of its men or more
        /// (the last such in first-met order), else null; kept on world.sidePeoples (made `{}` on first use), so read once a world.
        /// </summary>
        private static string SidePeople(AiData d, World world, string corner)
        {
            if (world.SidePeoples == null)
            {
                world.SidePeoples = new OrderedMap<string, string>(true);
            }
            // (`world.sidePeoples[corner] !== undefined`: a null kept is an answer.)
            if (world.SidePeoples.TryGetValue(corner, out string kept)) return kept;
            var counts = new OrderedMap<string, double>();
            double men = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner != corner) continue;
                men += 1;
                // (`fighter.body?.inputs ?? fighter.inputs ?? {}`: every fighter's body holds its inputs.)
                string faction = Outfits.FactionOf(world.Tables, world.Memo, fighter.Body.Inputs);
                counts[faction] = (counts.TryGetValue(faction, out double had) ? had : 0) + 1;
            }
            string people = null;
            foreach (var pair in counts) if (men != 0 && pair.Value / men >= d.FinalCharge.FinalCharge.Share) people = pair.Key;   // js-for-of
            world.SidePeoples[corner] = people;
            return people;
        }

        // ---- Placeholders: what this file imports that is not ported on this base (the head of this file) -----------------------------------

        // (command.js:247 canCommand is the port's, CommandFns.CanCommand (Core/AI/CommandFns.Can.cs, B1b-2): lastChargeDue calls it, SRC-MOVE-3.)

        // (command.js:638 giveFinalCharge is ported: AI/CommandFns.FinalCharge.cs, B10b; BattleEnd calls it for a side's own last charge.)
    }
}
