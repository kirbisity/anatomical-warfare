// src/ai.js's sides' business at the head of the think (slice C8b part 5): keepLeaders (ai.js:1150), keepSides (:3111), springAmbush (:3484),
// line for line in the source's order. What is not merged throws where the source reaches it (no stand-ins): physics.js dropWeapon (TA7) and
// shedStandard (A2), reached only when a side's leader is out with its standard; `standard.lostAt`, a key the census never saw, is written
// only when a side with no standard and no general takes a new leader (a CensusGap throw), and read as absent (D19, AiStandInTests).
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:1150 keepLeaders ---------------------------------------------------------------------------------------------------

        /// <summary>physics.js:519 dropWeapon: not merged (TA7). keepLeaders reaches it only for a leader out with the flag in his hands.</summary>
        private static void LeaderDropsWeapon(World world, Fighter fighter, string reason) =>
            throw new NotPortedException("physics.js:519 dropWeapon (TA7), from ai.js:1160 keepLeaders: a fallen leader lets the standard go");

        /// <summary>physics.js:2768 shedStandard: not merged (A2). keepLeaders reaches it only for a leader out with the standard on his back.</summary>
        private static void LeaderShedsStandard(World world, Fighter fighter) =>
            throw new NotPortedException("physics.js:2768 shedStandard (A2), from ai.js:1161 keepLeaders: a worn standard comes loose");

        /// <summary>`standard.lostAt`: a key the census never saw (written only at ai.js:1174), read as absent: undefined (D19, AiStandInTests).</summary>
        internal static double? StandardLostAtOf(Standard standard) => null;

        private static double[] PelvisOf(Fighter fighter) => Fighters.Point(fighter.X, P.Pelvis);

        /// <summary>
        /// ai.js:1150 keepLeaders: each side's rallying point (world.leaders), from its standard: the man bearing it (in his hands or on his
        /// back), or, fallen, the standard where it lies and the man nearest it who goes to take it up; with no standard, its general or its
        /// leader, and the man nearest where he fell after him. Only the sides that have one (world.standards).
        /// </summary>
        public static void KeepLeaders(AiData d, World world)
        {
            world.Leaders = new OrderedMap<string, Leader>(jsObjectKeys: true);   // (`world.leaders = {}`)
            world.JsSet("leaders");
            if (world.Standards == null) return;   // (`Object.entries(world.standards ?? {})`)
            var corners = new List<string>();
            world.Standards.KeysInto(corners);   // (Object.entries: a copy, in the object's key order)
            for (int c = 0; c < corners.Count; c++)
            {
                string corner = corners[c];
                Standard standard = world.Standards[corner];
                var side = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner && IntentFns.InFight(world.Fighters[i])) side.Add(world.Fighters[i]);
                if (side.Count == 0) continue;
                Fighter leader = JsObj.At(world.Fighters, standard.Leader);
                Fighter bearer = null;
                Debris lying = null;
                if (!string.IsNullOrEmpty(standard.Kind))
                {
                    // A fallen leader lets the standard go: from his hands, or off his back.
                    if (leader.State == "out" && leader.Weapon != null && leader.Weapon.Held && !string.IsNullOrEmpty(leader.Weapon.Spec.Flag)) LeaderDropsWeapon(world, leader, "dropped");
                    if (leader.State == "out" && leader.WornStandard != null && leader.WornStandard.Shed != true) LeaderShedsStandard(world, leader);
                    for (int i = 0; i < side.Count; i++)
                    {
                        Fighter fighter = side[i];
                        if ((fighter.Weapon != null && fighter.Weapon.Held && fighter.Weapon.Kind == standard.Kind) || (fighter.WornStandard != null && fighter.WornStandard.Shed != true))
                        {
                            bearer = fighter;
                            break;
                        }
                    }
                    if (bearer == null)
                    {
                        for (int i = 0; i < world.Debris.Count; i++)
                        {
                            Debris debris = world.Debris[i];
                            if (debris.Weapon == standard.Kind && debris.Taken != true && JsObj.At(world.Fighters, debris.Owner)?.Corner == corner)
                            {
                                lying = debris;
                                break;
                            }
                        }
                        // Lost altogether (it never is, but): the leader as without one.
                        if (lying == null) standard.Kind = null;
                    }
                }
                // The side's general (keepGenerals), while he fights: the man it forms on.
                Fighter general = GeneralOf(world, corner);
                if (string.IsNullOrEmpty(standard.Kind))
                {
                    // No flag: the general is the leader; his fall is felt as a general's (generalFear), not twice.
                    if (general != null) bearer = general;
                    else if (leader.State == "out")
                    {
                        var up = new List<Fighter>();
                        for (int i = 0; i < side.Count; i++) if (side[i].State == "up") up.Add(side[i]);
                        bearer = NearestTo(up, PelvisOf(leader)) ?? leader;
                    }
                    else bearer = leader;
                    if (bearer != leader && general == null)
                        throw new NotPortedException("ai.js:1174 keepLeaders sets standard.lostAt, which has no field (census: never seen; needs/c8b2.md)");
                }
                if (bearer != null) standard.Leader = bearer.Id;
                // Where they rally: the standard where it lies (taking it up comes first), else the general, the standard beside him.
                // A side that fights by doctrine has nobody to form on (doctrine.js): its men keep with each other, on the middle of its foot.
                double[] drilled = !string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, corner)) && d.Doctrine.Doctrine.Line.Together ? DoctrineMiddle(side) : null;
                double[] at = drilled ?? (lying != null ? lying.X : general != null ? PelvisOf(general) : PelvisOf(bearer));
                // The man going for it keeps going while he can, rather than two turning back and forth.
                // (Not a man crawling, nor one without the hand to carry it: maiming.js.)
                var able = new List<Fighter>();
                for (int i = 0; i < side.Count; i++)
                {
                    Fighter fighter = side[i];
                    if (fighter.State == "up" && fighter.Panicked != true && fighter.Clinch == null && fighter.Pin == null && fighter.Crawling != true && !Arms.ArmGone(world.Tables, fighter, "r")) able.Add(fighter);
                }
                Fighter going = null;
                if (lying != null)
                {
                    for (int i = 0; i < able.Count; i++)
                    {
                        if (standard.Taker != null && able[i].Id == standard.Taker.Value)
                        {
                            going = able[i];
                            break;
                        }
                    }
                }
                Fighter taker = lying != null ? going ?? NearestTo(able, at) : null;
                standard.Taker = taker?.Id;
                // (A side that fights by doctrine never looked to a leader: his fall shakes nobody, doctrine.js.)
                bool shaken = lying != null
                    || (string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, corner)) && world.Time - (StandardLostAtOf(standard) ?? double.NegativeInfinity) < d.Ai.Ai.Panic.LeaderLostFor);
                world.Leaders[corner] = new Leader { LeaderValue = bearer, General = general, At = new[] { at[0], at[2] }, Standing = side.Count, Lying = lying, Taker = taker, Shaken = shaken };
            }
        }

        // ---- ai.js:3111 keepSides -------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3111 keepSides: each side's state for the rout (world.sides): its men at the start, what they were worth (each man's strength
        /// as he came), the share of that lost, what went down lately and in the last few seconds, where the broken stand and where its own
        /// fell, and the way to its rear (away from the other side, as they stood at the start).
        /// </summary>
        public static void KeepSides(AiData d, World world)
        {
            AiTable ai = d.Ai.Ai;
            if (world.Sides == null) { world.Sides = new OrderedMap<string, Side>(jsObjectKeys: true); world.JsSet("sides"); }   // (`world.sides ??= {}`)
            OrderedMap<string, Side> sides = world.Sides;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                fighter.AiStrength = StrengthOf(d, world.Tables, fighter);
                fighter.JsSet("aiStrength");
                // What he was worth to his side, fresh: who he was (his arms, his kit, his horse), not how he fares.
                if (fighter.AiWorth == null && fighter.AiStrength > 0) { fighter.AiWorth = fighter.AiStrength; fighter.JsSet("aiWorth"); }
            }
            for (int c = 0; c < SideCornerCount; c++)
            {
                string corner = SideCorner(c);
                // (Each sum over his side's men in the order they stand in world.fighters, as a filter and a reduce made them.)
                double count = 0;
                double worthSum = 0;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner != corner) continue;
                    count += 1;
                    worthSum += fighter.AiWorth ?? 1;
                }
                if (count == 0) continue;
                // (`sides[corner] ??= { men: count, rear: null }`: a side made now has none of the keys below yet, so each `?? ` reads its default.)
                bool fresh = !sides.TryGetValue(corner, out Side side) || side == null;
                if (fresh)
                {
                    side = new Side { Men = count, Rear = null };
                    sides[corner] = side;
                }
                side.Worth = worthSum;
                // A man down (out, or crawling off) counts whole, each by what he was worth; one broken but still on the field, or fled, not.
                double lost = 0;
                double fighting = 0;
                double strength = 0;
                var broken = new List<double[]>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner != corner) continue;
                    // (A man who has given himself up is lost to his side as surely as one down: AI.yield.)
                    bool inIt = IntentFns.InFight(fighter) && fighter.Yielded == null;
                    if (!inIt && fighter.Fled != true) lost += fighter.AiWorth ?? 1;
                    // Its men still fighting, and their strength (numbersNerve; battleend.js: a battle decided).
                    if (StillFighting(fighter))
                    {
                        fighting += 1;
                        strength += fighter.AiStrength ?? double.NaN;
                    }
                    if (fighter.Panicked == true && inIt) broken.Add(new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2] });
                    // Where his own fell (out, or crawling off), and when: seen by the men near him for a while (AI.morale).
                    if (fighter.GoneAt == null && !inIt && fighter.Fled != true) fighter.GoneAt = world.Time;
                }
                side.Lost = lost / side.Worth;
                // The worth it has had go down lately (AI.exchange): what went down since the last look, the rest halved every halfLife s.
                double since = Js.Max(0, world.Time - (fresh ? world.Time : side.DownAt));
                side.RecentDown = (fresh ? 0 : side.RecentDown) * JsMath.Pow(0.5, since / ai.Exchange.HalfLife) + Js.Max(0, lost - (fresh ? 0 : side.DownWas));
                side.DownWas = lost;
                side.DownAt = world.Time;
                // How much of it went in the last few seconds (AI.morale shock): kept as a short history, oldest at its front.
                if (side.History == null) side.History = new List<double[]>();
                List<double[]> history = side.History;
                while (history.Count > 0 && !(world.Time - history[0][0] <= ai.Morale.ShockFor)) history.RemoveAt(0);
                history.Add(new[] { world.Time, side.Lost });
                side.Shock = Js.Max(0, side.Lost - history[0][1]);
                side.Fighting = fighting;
                side.Strength = strength;
                side.Broken = broken;
                // ...and what each fallen man was worth against the side's average.
                double average = side.Worth / count;
                var fallen = new List<double[]>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner != corner || fighter.GoneAt == null || !(world.Time - fighter.GoneAt.Value < ai.Morale.FallenFor)) continue;
                    fallen.Add(new[] { fighter.X[P.Pelvis * 3], fighter.X[P.Pelvis * 3 + 2], Js.Max(ai.Morale.WorthLeast, Js.Min(ai.Morale.WorthMost, (fighter.AiWorth ?? average) / average)), fighter.GoneAt.Value });
                }
                side.Fallen = fallen;
            }
            for (int c = 0; c < SideCornerCount; c++)
            {
                string corner = SideCorner(c);
                string other = SideCorner(1 - c);
                if (!sides.TryGetValue(corner, out Side mineSide) || mineSide == null || !sides.TryGetValue(other, out Side otherSide) || otherSide == null || mineSide.Rear != null) continue;
                double[] mine = SideMiddle(world, corner);
                double[] theirs = SideMiddle(world, other);
                double length = JsMath.Hypot(mine[0] - theirs[0], mine[1] - theirs[1]);
                if (Falsy(length)) length = 1;   // (`|| 1`)
                mineSide.Rear = new[] { (mine[0] - theirs[0]) / length, (mine[1] - theirs[1]) / length };
            }
        }

        /// <summary>
        /// keepSides' two corners, in its order (`['red', 'blue']`; the rear's pairs are red-blue, then blue-red): the c-th, c 0 or 1. A method,
        /// not a static array, which any caller could write (Hacs.Sim holds no mutable static state: ArchitectureTests).
        /// </summary>
        private static string SideCorner(int c) => c == 0 ? "red" : "blue";

        /// <summary>How many corners keepSides walks (`['red', 'blue'].length`).</summary>
        private const int SideCornerCount = 2;

        /// <summary>keepSides' `middle(side)`: the mean (x, z) of all a corner's men, each sum a reduce in world.fighters' order.</summary>
        private static double[] SideMiddle(World world, string corner)
        {
            double n = 0;
            double sumX = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) { sumX += world.Fighters[i].X[P.Pelvis * 3]; n += 1; }
            double sumZ = 0;
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) sumZ += world.Fighters[i].X[P.Pelvis * 3 + 2];
            return new[] { sumX / n, sumZ / n };
        }

        // ---- ai.js:3484 springAmbush ----------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:3484 springAmbush: the ambush (world.ambush, a side's men `hidden`) is sprung at its signal, or the moment one of them strikes,
        /// or a man of the other side comes within AI.ambush `spotted` m of one of them: from then they are seen, and fight.
        /// </summary>
        public static void SpringAmbush(AiData d, World world)
        {
            Ambush ambush = world.Ambush;
            if (ambush == null || ambush.Sprung) return;
            var hidden = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Hidden == true) hidden.Add(world.Fighters[i]);
            bool sprung = world.Time >= ambush.Signal || hidden.Count == 0;
            // (`index` a JS number: the cursor is always a length written below, a whole number.)
            for (double index = Js.Min(ambush.Cursor, world.Events.Count); index < world.Events.Count && !sprung; index += 1)
            {
                SimEvent ev = world.Events[(int)index];
                if (ev.Attacker != null && JsObj.At(world.Fighters, ev.Attacker.Value)?.Hidden == true) sprung = true;
            }
            ambush.Cursor = world.Events.Count;
            for (int h = 0; h < hidden.Count; h++)
            {
                if (sprung) break;
                Fighter fighter = hidden[h];
                double atX = fighter.X[P.Pelvis * 3];
                double atZ = fighter.X[P.Pelvis * 3 + 2];
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (IntentFns.Hostile(other, fighter) && IntentFns.InFight(other) && JsMath.Hypot(other.X[P.Pelvis * 3] - atX, other.X[P.Pelvis * 3 + 2] - atZ) < d.Ai.Ai.Ambush.Spotted)
                    {
                        sprung = true;
                        break;
                    }
                }
            }
            if (!sprung) return;
            ambush.Sprung = true;
            ambush.At = world.Time;
            for (int h = 0; h < hidden.Count; h++) hidden[h].Hidden = false;
            world.Events.Add(new SimEvent { Time = world.Time, Kind = "ambush", Corner = ambush.Corner, Effects = new List<string> { "the signal: the ambush is sprung" } });
        }
    }
}
