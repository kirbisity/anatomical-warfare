// C8e (the blade, A10): src/ai.js's answers to a blow and the reckoning of what gets through a man's kit: ai.js:1740 chooseDefence (control.js
// imports it too: public, for B1b), :1762 diveUnder, :1775 grappleUnder, :1789 shotCounter, :1811 heaviness, (night-r2 515af919, SRC-MOVE-3:
// :1829 checksKick), :5206 stopThrust, :5273 keepGuard,
// :5294 riposte, :5319 ZONE_PART, :5334 harmThrough, :5403 goesToGrips, :5415 bestHarmThrough (control.js's too), :5426 HAND_BLOCKS, :5445
// waitsOut, :5481 guardWorth; line for line, in the source's order. `random` is the world's generator (world.random: Rng), drawn as the source
// draws it. protectionAt is TA8's Arms.ProtectionAt; its guard is read by the gaps (physics/gaps.js) and blowThrough as the source reads it.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:1740 chooseDefence, :1762 diveUnder, :1775 grappleUnder, :1789 shotCounter, :1811 heaviness --------------------------------

        /// <summary>
        /// ai.js:1740 chooseDefence(fighter, attacker, style, incoming, random): the defence that answers `incoming` (pickDefence) and which way
        /// he moves: his head to the other side of the line from the blow's root (shoulder or hip), outside the arm; a roll the other way.
        /// </summary>
        public static DefenceChoice ChooseDefence(AiData d, World world, Fighter fighter, Fighter attacker, StyleSpec style, Punch incoming, Rng random)
        {
            Tables t = world.Tables;
            MoveSpec spec = incoming.Spec;
            double[] head = Fighters.ToLocal(fighter, Fighters.Point(fighter.X, P.Head));
            string root = ReplaceFirst(ReplaceFirst(spec.Limb, "Hand", "Elbow", "Shoulder"), "Foot", "Knee", "Hip");
            double lateral = Fighters.ToLocal(fighter, PointNamed(t, attacker.X, root))[2] - head[2];
            double away = Math.Abs(lateral) > 0.02 ? -Js.Sign(lateral) : random.Next() < 0.5 ? 1 : -1;
            bool beats = IntentFns.Undeflectable(world, attacker, fighter);
            string name = PickDefence(d, style, incoming, random, Heaviness(d, world, attacker, incoming, fighter), WeaponIntentFns.LongPoint(t, attacker, incoming), beats, ParryKeenFns.ParryWilling(d, t, fighter));
            return new DefenceChoice { Name = name, Side = name == "roll" ? -away : away };
        }

        /// <summary>`text.replace(/A|B/, by)`: the first of either replaced (the earlier in the text).</summary>
        private static string ReplaceFirst(string text, string a, string b, string by)
        {
            int at = text.IndexOf(a, StringComparison.Ordinal);
            int bt = text.IndexOf(b, StringComparison.Ordinal);
            if (at < 0 && bt < 0) return text;
            bool first = at >= 0 && (bt < 0 || at < bt);
            int index = first ? at : bt;
            return text.Substring(0, index) + by + text.Substring(index + (first ? a.Length : b.Length));
        }

        /// <summary>`point(x, P[name])` by a runtime name (body.js PARTICLES); a name that is none gives undefined, read as NaN.</summary>
        private static double[] PointNamed(Tables t, double[] x, string name)
        {
            int index = Array.IndexOf(t.Body.Particles, name);
            return index < 0 ? new[] { double.NaN, double.NaN, double.NaN } : Fighters.Point(x, index);
        }

        /// <summary>
        /// ai.js:1762 diveUnder: under a heavy blow into a forward roll (AI.diveRoll), coming forward faster than a step can catch him, if his
        /// body would roll it cleanly, now and then; off the line away from the weapon (`side`). True if he went.
        /// </summary>
        public static bool DiveUnder(AiData d, World world, Fighter fighter, Fighter striker, Punch incoming, double side, Rng random)
        {
            var spec = d.Ai.Ai.DiveRoll;
            if (Heaviness(d, world, striker, incoming, fighter) < spec.Heavy || !DiveRoll.WantsDiveRoll(world, fighter, striker)) return false;
            if (random.Next() >= spec.Chance * (0.4 + 0.6 * (fighter.Body.Inputs.Exercise ?? 0.5))) return false;
            if (!DiveRoll.DiveRollOutlook(world, fighter, JsMath.Hypot(fighter.RootVelocity[0], fighter.RootVelocity[1])).Clean) return false;
            return DiveRoll.StartDiveRoll(world, fighter, aside: side * spec.Aside, reason: "dives under the blow into a roll");
        }

        /// <summary>
        /// ai.js:1775 grappleUnder: a grappler with his hands free goes under a blow to his man (AI.grapple `under` × his grappling): his
        /// style's way in (a shot, a grip-free clinch) by its weight, and a roll. True if he went.
        /// </summary>
        public static bool GrappleUnder(AiData d, World world, Fighter fighter, StyleSpec style, Rng random)
        {
            Tables t = world.Tables;
            var ways = new OrderedMap<string, double>(jsObjectKeys: true);
            if (style.Attacks != null)
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.entries: a copy)
                {
                    MoveSpec move = MoveNamed(t, entry.Key);
                    if (move?.Kind == "shoot" || (move?.Kind == "clinch" && move.Hands == null)) ways[entry.Key] = entry.Value;
                }
            if (ways.Count == 0 || Held(fighter) || fighter.Clinch != null || random.Next() >= d.Ai.Ai.Grapple.Under * Grappling.GrapplingOf(t, fighter)) return false;
            string way = PickWeighted(ways, random);
            if (way == null || !IntentFns.ThrowPunch(world, fighter, way)) return false;
            IntentFns.Perform(world, fighter, "roll", side: random.Next() < 0.5 ? 1 : -1);
            return true;
        }

        /// <summary>`MOVES[name]`: undefined (null) for no such move.</summary>
        private static MoveSpec MoveNamed(Tables t, string name) => name != null && t.Moves.All.TryGetValue(name, out MoveSpec move) ? move : null;

        /// <summary>
        /// ai.js:1789 shotCounter: a shot at his legs seen (`counter` × his reading of the time): the blow of his style that comes up into a
        /// lowered head (`upward` times the rest) thrown at it. Marks the rush met (once a shot).
        /// </summary>
        public static void ShotCounter(AiData d, World world, Fighter fighter, Fighter opponent, StyleSpec style, Rng random)
        {
            Tables t = world.Tables;
            var grapple = d.Ai.Ai.Grapple;
            opponent.Rush.Met = true;
            if (fighter.Punch != null || fighter.Committed > 0 || Held(fighter) || random.Next() >= grapple.Counter * ReadingOf(d, fighter)) return;
            var blows = new OrderedMap<string, double>(jsObjectKeys: true);
            if (style.Attacks != null)
                foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.entries, filtered, then mapped)
                {
                    MoveSpec move = MoveNamed(t, entry.Key);
                    if (move?.Kind == "strike" && move.Zones != null && Array.IndexOf(move.Zones, "head") >= 0 && !IntentFns.LimbGone(world, fighter, move.Limb))
                        blows[entry.Key] = entry.Value * (move.Path == "upper" || move.Path == "knee" || move.Path == "upElbow" ? grapple.Upward : 1);
                }
            string blow = PickWeighted(blows, random);
            if (blow != null) IntentFns.ThrowPunch(world, fighter, blow, "head");
        }

        /// <summary>
        /// ai.js:1811 heaviness: how heavy an incoming blow is, 0 (a jab) to 1 (a great club, a loaded strike, or one that beats through his
        /// blade): its weapon's mass over AI.evadeHeavy.heavyMass, `loaded` for a heavy stroke, and how much his block would let through.
        /// </summary>
        public static double Heaviness(AiData d, World world, Fighter striker, Punch incoming, Fighter defender = null)
        {
            var spec = d.Ai.Ai.EvadeHeavy;
            if (defender != null && IntentFns.Undeflectable(world, striker, defender)) return 1;
            Weapon blade = incoming.Spec.Path == "blade" ? Arms.BladeFor(striker, incoming.Spec) : null;
            double weapon = blade != null && blade.Held ? N(blade.Spec.Mass) / spec.HeavyMass : 0;
            double overrun = defender != null ? Wounding.GuardOverrun(world, striker, defender) : 0;
            return Js.Min(1, Js.Max(Js.Max(weapon, incoming.Heavy ? spec.Loaded : 0), overrun));
        }

        // ---- ai.js:1829 checksKick (night-r2 515af919, SRC-MOVE-3) -----------------------------------------------------------------------

        /// <summary>
        /// ai.js:1829 checksKick(fighter, style, incoming, reeling, random): whether he checks this kick: a round kick (low or to the body) that a
        /// lifted lead shin meets, answered by a man whose style trains the check (its weight among his style's defences, against its first
        /// answer) as often as he reads it (readingOf), the less reeling. The tests in the source's order, so `random` is drawn only past them all:
        /// not when the weight is 0, the path is not a roundhouse, the zone is neither legs nor body, he holds a weapon or is in a clinch.
        /// </summary>
        public static bool ChecksKick(AiData d, Fighter fighter, StyleSpec style, Punch incoming, double reeling, Rng random)
        {
            MoveSpec spec = incoming.Spec;
            // `style.defences?.check ?? 0`
            double weight = style.Defences != null && style.Defences.TryGetValue("check", out double check) ? check : 0;
            if (!(weight > 0) || spec.Path != "roundhouse" || !(incoming.Zone == "legs" || incoming.Zone == "body") || fighter.Weapon?.Held == true || fighter.Clinch != null) return false;
            // `Math.max(...Object.values(style.defences))`: every value in the key order, NaN if any is.
            double most = double.NegativeInfinity;
            foreach (KeyValuePair<string, double> entry in style.Defences) most = Js.Max(most, entry.Value); // js-for-of (Object.values: a copy)
            double trained = weight / most;
            return random.Next() < Js.Min(0.97, trained * ReadingOf(d, fighter) * reeling);
        }

        // ---- ai.js:5206 stopThrust --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:5206 stopThrust(world, fighter, opponent, { style, plan, cadence, distance, cramped }): point in line (AI.stopThrust): his weapon
        /// the longer and his man coming in fast, a thrust of its head thrown to meet him where the point will be when it is out. Read in time
        /// or not once each time he comes in (fighter.aiStop). True if thrown.
        /// </summary>
        public static bool StopThrust(AiData d, World world, Fighter fighter, Fighter opponent, StopThrustOptions options)
        {
            StyleSpec style = options.Style;
            StrategySpec plan = options.Plan;
            CadenceRates cadence = options.Cadence;
            double distance = options.Distance;
            bool cramped = options.Cramped;
            Tables t = world.Tables;
            var spec = d.Ai.Ai.StopThrust;
            if (cramped || fighter.Clinch != null || fighter.Stamina < spec.Wind || opponent.State != "up" || !Held(fighter)) return false;
            if (Wounding.ReachOf(fighter) - Wounding.ReachOf(opponent) <= d.Ai.Ai.Blade.OutreachedBy) return false;
            double closing = ClosingSpeed(fighter, opponent, distance);
            if (closing < spec.Closing) return false;
            WeaponSpec weapon = fighter.Weapon.Spec;
            double near = PointRoomOf(t, fighter, opponent) ?? 0;
            string bestName = null;
            double bestWeight = 0;
            MoveSpec bestMove = null;
            foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.entries: a copy)
            {
                MoveSpec move = MoveNamed(t, entry.Key);
                if (move?.Mode != "thrust" || move.Reach != "weapon" || move.Path != "blade" || IntentFns.LimbGone(world, fighter, move.Limb)) continue;
                double reach = Moves.MoveRange(move, fighter.Body, new MoveWeaponOf(weapon)) + opponent.Body.Lengths.HeadRadius + LungeReach(d, move);
                double meets = distance - closing * N(move.ExtendUntil);
                if (meets < near || meets > reach) continue;
                if (SwingFouled(world, fighter, move, opponent) || StrikeFouled(d, world, fighter, move, opponent)) continue;
                if (bestName == null || entry.Value > bestWeight)
                {
                    bestName = entry.Key;
                    bestWeight = entry.Value;
                    bestMove = move;
                }
            }
            if (bestName == null) return false;
            if (fighter.AiStop == null || world.Time - fighter.AiStop.Seen > spec.Memory)
            {
                fighter.AiStop = new AiStop { Met = world.Rng.Next() < ReadingOf(d, fighter) * spec.ReadShare };
            }
            fighter.AiStop.Seen = world.Time;
            if (!fighter.AiStop.Met) return false;
            string zone = bestMove.Zones != null ? AimZone(d, world, fighter, opponent, bestMove, world.Rng) : null;
            if (!IntentFns.ThrowPunch(world, fighter, bestName, zone, gap: AimsForGap(d, world.Tables, fighter, opponent, bestMove, zone, world.Rng))) return false;
            PlantNearPoint(d, world.Tables, fighter, opponent);
            fighter.AiCombo = null;
            fighter.JsSet("aiCombo");
            fighter.AiStop.Met = false;
            fighter.Cooldown = NextGap(d, world, fighter, style, plan, cadence);
            fighter.JsSet("cooldown");
            return true;
        }

        // (moves.js pointRoomOf on the engine's men: C8d's PointRoomOf(t, fighter, man), AiFns.Feet.Cadence.cs, through its IMoveFighter adapter;
        // C8e's own copy of the adapter went at the pilot-next merge.)

        // ---- ai.js:5273 keepGuard, :5294 riposte ------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:5273 keepGuard: his guard held (physics.js holdGuard): kept up `linger` s × guardWorth after the last blow at him, let down when
        /// it runs out, off his feet, or blown (WORLD.guardHeld willFrom).
        /// </summary>
        public static void KeepGuard(AiData d, World world, Fighter fighter)
        {
            if (fighter.GuardHeld != true) return;
            CfgWorld w = world.Tables.Config.World;
            Fighter striker = null;
            if (fighter.State == "up")
                for (int i = 0; i < world.Fighters.Count && striker == null; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (IntentFns.Hostile(other, fighter) && other.Punch != null && other.Punch.Target == fighter.Id) striker = other;
                }
            if (striker != null)
            {
                fighter.GuardUntil = world.Time + (fighter.GuardLinger ?? w.GuardRead.Linger) * GuardWorth(d, world.Tables, fighter, striker, striker.Punch);
                fighter.JsSet("guardUntil");
            }
            if (fighter.State != "up" || !(world.Time < fighter.GuardUntil) || fighter.Stamina < w.GuardHeld.WillFrom)
            {
                fighter.GuardHeld = false;
                fighter.JsSet("guardHeld");
                return;
            }
            IntentFns.HoldGuard(world, fighter, striker);
        }

        /// <summary>
        /// ai.js:5294 riposte: parry and riposte with two blades (a style's `riposte`): `chance` of the strikes he answers are met with one blade
        /// (weaponBlock) while the other strikes into the opening, of the riposte's moves that reach him from here. True if he answered so.
        /// </summary>
        public static bool Riposte(AiData d, World world, Fighter fighter, Fighter striker, StyleSpec style, double distance)
        {
            Tables t = world.Tables;
            Rng random = world.Rng;
            StyleRiposte answer = style.Riposte;
            if (random.Next() >= N(answer.Chance)) return false;
            var choices = new OrderedMap<string, double>(jsObjectKeys: true);
            foreach (KeyValuePair<string, double> entry in answer.Moves) // js-for-of (Object.entries: a copy)
            {
                MoveSpec move = MoveNamed(t, entry.Key);
                Weapon blade = Arms.BladeFor(fighter, move);
                if (blade != null && blade.Held && distance <= Moves.MoveRange(move, fighter.Body, new MoveWeaponOf(blade.Spec)) + striker.Body.Lengths.HeadRadius) choices[entry.Key] = entry.Value;
            }
            SenseArmour(d, world.Tables, fighter, striker, choices);
            string name = PickWeighted(choices, random);
            if (name == null) return false;
            IntentFns.Perform(world, fighter, "weaponBlock", from: striker.Id);
            MoveSpec spec = MoveNamed(t, name);
            string zone = AimZone(d, world, fighter, striker, spec, random);
            if (IntentFns.ThrowPunch(world, fighter, name, zone, riposte: true, gap: AimsForGap(d, world.Tables, fighter, striker, spec, zone, random)))
            {
                fighter.Stats.Ripostes = (fighter.Stats.Ripostes ?? 0) + 1;
                fighter.AiCombo = null;
                fighter.JsSet("aiCombo");
            }
            return true;
        }

        // ---- ai.js:5319 ZONE_PART, :5334 harmThrough ----------------------------------------------------------------------------------------

        /// <summary>ai.js:5319 ZONE_PART[zone] ?? 'trunk': where a zone a move is aimed at strikes him, for his kit (protectionAt's part).</summary>
        private static string ZonePart(string zone)
        {
            switch (zone)
            {
                case "head": case "throat": case "sights": return "head";
                case "body": case "armpit": case "groin": return "trunk";
                case "legs": case "thigh": return "lThigh";
                default: return "trunk";
            }
        }

        /// <summary>protectionAt's guard (TA8's GuardOver) as the gaps read it (physics/gaps.js: its numbers and its stuff).</summary>
        private static WoundGuard GuardRead(GuardOver guard) =>
            new WoundGuard { Blunt = guard.Blunt, Cut = guard.Cut, Pierce = guard.Pierce, Deflects = guard.Deflects, Worn = guard.Worn, Bites = guard.Bites, Stuff = guard.Stuff };

        /// <summary>A guard as blowThrough reads it (`on.cut`, `on.pierce`, `on.blunt`, `on.deflects`).</summary>
        private static ArmourOn OnOf(WoundGuard guard) => new ArmourOn { Cut = guard.Cut, Pierce = guard.Pierce, Blunt = guard.Blunt, Deflects = guard.Deflects };

        /// <summary>
        /// ai.js:5334 harmThrough(attacker, defender, spec, zone = 'body', { laid = false }): the share of a move's harm that gets through
        /// `defender`'s kit at `zone`, against the same blow on a bare man (physics registerWeaponImpact in expectation): his weapon's mix for
        /// the move's mode against the protection there, and an edge or point put into a gap in rigid armour as often as he finds one.
        /// </summary>
        public static double HarmThrough(AiData d, Tables t, Fighter attacker, Fighter defender, MoveSpec spec, string zone = "body", bool laid = false)
        {
            GearTraits gear = defender.Body?.Gear;
            if (gear?.Protection == null) return 1;
            bool armed = spec.Path == "blade" || spec.Reach == "weapon";
            Weapon weapon = armed ? (spec.Path == "blade" ? Arms.BladeFor(attacker, spec) : attacker.Weapon) : null;
            WeaponSpec wspec = weapon != null && weapon.Held ? weapon.Spec : null;
            bool hilt = JsValueRead.Truthy(spec.Hilt);
            double? blunt, cut, pierce;
            if (wspec != null && hilt)
            {
                HarmMixResult hiltMix = Arts.HiltMix();
                blunt = hiltMix.Blunt;
                cut = hiltMix.Cut;
                pierce = hiltMix.Pierce;
            }
            else if (wspec != null) HarmTable(wspec.Harm, spec.Mode, out blunt, out cut, out pierce);
            else
            {
                blunt = 1;
                cut = null;
                pierce = null;
            }
            double crush = spec.HiltText == "cross" ? Arts.HiltCrush() : hilt ? 0 : wspec?.Crush ?? 0;
            var mix = new HarmMix { Blunt = blunt ?? 0, Cut = cut ?? 0, Pierce = pierce ?? 0 };
            double total = mix.Blunt.Value + mix.Cut.Value + mix.Pierce.Value;
            if (total <= 0) return 1;
            string part = ZonePart(zone);
            WoundGuard covered = GuardRead(Arms.ProtectionAt(t, gear, part));
            bool rigid = Gaps.RigidAt(t, covered, gear) && mix.Cut.Value + mix.Pierce.Value > 0.2;
            string mark = spec.Placed.HasValue ? zone : laid && spec.Mode == "thrust" ? AimForOf(t, zone) : null;
            string marked = rigid && !string.IsNullOrEmpty(mark) ? Gaps.MarkGap(t, gear, mark) : null;
            bool open = !string.IsNullOrEmpty(marked) && (JsValueRead.Truthy(t.Weapons.Blades.Gaps.Zones[marked].Open ?? 0) || Gaps.IsWide(t, gear, marked));
            double gapFound;
            WoundGuard gapUnder;
            bool gapMet;
            if (!string.IsNullOrEmpty(marked))
            {
                gapFound = open ? Gaps.GapChance(t, gear, marked, spec.Mode) : spec.Placed ?? Gaps.GapChance(t, gear, marked, spec.Mode);
                gapUnder = Gaps.GapUnder(t, gear, marked, covered);
                gapMet = open;
            }
            else if (rigid)
            {
                GapExpectation expected = Gaps.ExpectedGap(t, gear, part, spec.Mode, covered);
                gapFound = expected.Found;
                gapUnder = expected.Under;
                gapMet = expected.Met == true;
            }
            else
            {
                gapFound = 0;
                gapUnder = covered;
                gapMet = false;
            }
            double found = Js.Min(1, gapMet ? gapFound : gapFound * N(attacker.Body.Technique) * (0.5 + (attacker.Body.Skill ?? 0.5)));
            double joules = spec.Mode == "thrust" ? d.Ai.Ai.ArmourSense.Joules.Thrust : d.Ai.Ai.ArmourSense.Joules.Swing;
            double? width = wspec != null ? Weapons.PointWidthOf(t, wspec) : (double?)null;
            double metCovered = BlowThrough(t, mix, OnOf(covered), crush, joules, width);
            return ((1 - found) * metCovered + (found > 0 ? found * BlowThrough(t, mix, OnOf(gapUnder), crush, joules, width) : 0)) / total;
        }

        /// <summary>`wspec.harm[mode] ?? wspec.harm.swing ?? { blunt: 1 }`: its blunt, cut and pierce (a key the mix lacks: null).</summary>
        private static void HarmTable(WeaponHarm harm, string mode, out double? blunt, out double? cut, out double? pierce)
        {
            if (harm == null) throw new InvalidOperationException("TypeError: ai.js:5341 harmThrough: a weapon with no harm (wspec.harm[spec.mode] of undefined)");
            if (mode == "thrust" && harm.Thrust != null && !harm.IsUndefined("thrust"))
            {
                blunt = harm.Thrust.IsUndefined("blunt") ? (double?)null : harm.Thrust.Blunt;
                cut = harm.Thrust.Cut;
                pierce = harm.Thrust.Pierce;
                return;
            }
            if (mode != "swing" && mode != "thrust" && harm.Has(mode ?? "undefined"))
                throw new NotPortedException("ai.js:5341 harmThrough: harm[" + mode + "], a key WeaponHarm does not type");
            if (harm.Swing != null && !harm.IsUndefined("swing"))
            {
                blunt = harm.Swing.IsUndefined("blunt") ? (double?)null : harm.Swing.Blunt;
                cut = harm.Swing.Cut;
                pierce = harm.Swing.Pierce;
                return;
            }
            blunt = 1;
            cut = null;
            pierce = null;
        }

        /// <summary>`BLADES.gaps.aimFor[zone]`: the gap a point laid at `zone` is laid for, or null (undefined).</summary>
        private static string AimForOf(Tables t, string zone) => t.Weapons.Blades.Gaps.AimFor.Get(zone ?? "null") as string;

        // ---- ai.js:5403 goesToGrips, :5415 bestHarmThrough, :5426 HAND_BLOCKS ---------------------------------------------------------------

        /// <summary>
        /// ai.js:5403 goesToGrips: whether he lets his weapon fall to wrestle his man (AI.grips): near, the best of his blows getting less than
        /// `through` of its harm through that man's kit, and the man spent or on poor footing; over a moment (`rate` a second).
        /// (Unity's own: that moment is when he makes up his mind. He closes with his weapon still in his hands and lets it fall only when they can take hold of the man, as near as a hold is tried
        /// from; the source let it fall up to a metre beyond both reaches, and at Agincourt nearly half the archers stood bare-handed three metres off. Thinks better of it when the man is steady again.)
        /// </summary>
        public static bool GoesToGrips(AiData d, World world, Fighter fighter, Fighter opponent, double dt)
        {
            if (fighter.ClosesOn == opponent.Id)
            {
                if (!WouldGrip(d, world, fighter, opponent)) fighter.ClosesOn = double.NaN;
            }
            else
            {
                fighter.ClosesOn = double.NaN;
                if (WouldGrip(d, world, fighter, opponent) && world.Rng.Next() < d.Ai.Ai.Grips.Rate * dt) fighter.ClosesOn = opponent.Id;
            }
            return fighter.ClosesOn == opponent.Id && JsMath.Hypot(HipX(opponent) - HipX(fighter), HipZ(opponent) - HipZ(fighter)) < N(fighter.Body.Reach) * HoldWithin;
        }

        /// <summary>How near a hold is tried from (decide's clinch moves), of his arms' reach.</summary>
        private const double HoldWithin = 1.05;

        /// <summary>(Unity's own.) What a man brings to a hold: all he weighs in his kit, by what his muscles have left for his wind (Overdraft.FatigueScale) and by his footing.</summary>
        private static double GrappleMight(Tables t, Fighter man) => N(man.Body.MassKg) * Overdraft.FatigueScale(t.Config, man.Stamina) * (man.Mired?.Footing ?? 1);

        /// <summary>(Unity's own.) How he is covered, as AI.strength weighs it (`armour`).</summary>
        private static double CoverOf(AiData d, Fighter man)
        {
            OutfitProtection worn = man.Body.Gear.Protection;
            return 1 + d.Ai.Ai.Strength.Armour * (worn.Blunt + worn.Cut + worn.Pierce) / 3;
        }

        /// <summary>
        /// (Unity's own.) Whether he is the man's match in a hold: neither clearly the weaker there nor clearly the worse covered (past AI.standing `parity`, the log of the one over the other). Two men in
        /// harness close, for their edges do nothing and neither's dagger finds more than the other's; in a hold with a knight an archer's jack lets the dagger in and the harness does not, blown as the
        /// knight may be: he keeps his maul.
        /// </summary>
        private static bool MatchInAHold(AiData d, Tables t, Fighter fighter, Fighter opponent) =>
            JsMath.Log(GrappleMight(t, opponent) / GrappleMight(t, fighter)) <= d.Ai.Ai.Standing.Parity && JsMath.Log(CoverOf(d, opponent) / CoverOf(d, fighter)) <= d.Ai.Ai.Standing.Parity;

        /// <summary>Whether he would rather wrestle this man than strike him.</summary>
        private static bool WouldGrip(AiData d, World world, Fighter fighter, Fighter opponent)
        {
            var spec = d.Ai.Ai.Grips;
            Weapon weapon = fighter.Weapon;
            if (weapon == null || !weapon.Held || weapon.Spec.Mounted == true || fighter.Mount != null || fighter.Panicked == true || fighter.Clinch != null || fighter.Finisher != null || opponent.State != "up" || opponent.Mount != null) return false;
            if (weapon.Spec.Shot != null || (weapon.Spec.Ranged == true && weapon.Spent != true && StyleRanged(world.Tables, fighter.Style))) return false;
            double apart = JsMath.Hypot(opponent.X[P.Pelvis * 3] - fighter.X[P.Pelvis * 3], opponent.X[P.Pelvis * 3 + 2] - fighter.X[P.Pelvis * 3 + 2]);
            if (apart > Wounding.ReachOf(fighter) + Wounding.ReachOf(opponent) + spec.Within) return false;
            // (Unity's own: a blown man stands no surer than one on bad ground, and the fresher man presses that on him. Before, he waited till the other was spent, and two men in plate who rested in time
            // beat on each other's harness till nightfall.)
            double footing = opponent.Mired?.Footing ?? 1;
            bool unsteady = opponent.Stamina < spec.Spent || footing < spec.Footing
                || footing * Overdraft.FatigueScale(world.Tables.Config, opponent.Stamina) < spec.Footing && GrappleMight(world.Tables, fighter) > GrappleMight(world.Tables, opponent);
            return unsteady && MatchInAHold(d, world.Tables, fighter, opponent) && BestHarmThrough(d, world.Tables, fighter, opponent) < spec.Through;
        }

        /// <summary>ai.js:5415 bestHarmThrough: the most of its harm any blow of his style (not a shot) gets through his man's kit at any place it can be put.</summary>
        public static double BestHarmThrough(AiData d, Tables t, Fighter fighter, Fighter opponent)
        {
            double best = 0;
            StyleSpec style = fighter.Style != null && t.Moves.Styles.TryGetValue(fighter.Style, out StyleSpec found) ? found : null;
            if (style?.Attacks == null) return best;
            foreach (KeyValuePair<string, double> entry in style.Attacks) // js-for-of (Object.keys: a copy)
            {
                MoveSpec move = MoveNamed(t, entry.Key);
                if (move?.Kind != "strike" || move.Path == "aim") continue;
                string[] zones = move.Zones ?? new[] { "body" };
                for (int i = 0; i < zones.Length; i++) best = Js.Max(best, HarmThrough(d, t, fighter, opponent, move, zones[i]));
            }
            return best;
        }

        // (ai.js:5426 HAND_BLOCKS, read by decide only: D1's HandBlock(name), AiFns.Decide.cs:38, the same three names; C8e's copy went at the
        // pilot-next merge.)

        // ---- ai.js:5445 waitsOut, :5481 guardWorth ------------------------------------------------------------------------------------------

        /// <summary>
        /// ai.js:5445 waitsOut: whether he waits out a blow seen coming rather than strike into it (AI.breakOff): decided once a blow (kept in
        /// fighter.waitsFor with how far off he reckons its coming home), `chance` × his reading ^ `power` × guardWorth. Only while it goes out.
        /// </summary>
        public static bool WaitsOut(AiData d, Tables t, Fighter fighter, Fighter striker, Punch incoming, Rng random)
        {
            if (incoming.Age >= N(incoming.Spec.ExtendUntil) || incoming.Landed) return false;
            if (fighter.WaitsFor?.Punch != incoming)
            {
                var spec = d.Ai.Ai.BreakOff;
                double read = WeaponIntentFns.GuardReading(t, fighter) ?? 0;
                double misjudged = (spec.Error[0] + (spec.Error[1] - spec.Error[0]) * read) * (2 * random.Next() - 1);
                fighter.WaitsFor = new WaitsFor { Punch = incoming, Misjudged = misjudged, Waits = read > 0 && random.Next() < spec.Chance * JsMath.Pow(read, spec.Power) * GuardWorth(d, t, fighter, striker, incoming) };
            }
            return fighter.WaitsFor.Waits;
        }

        /// <summary>ai.js:5481 guardWorth: what putting his guard up against a blow is worth to him: harmThrough his own kit there, to AI.guardIntent's power (1 bare).</summary>
        public static double GuardWorth(AiData d, Tables t, Fighter fighter, Fighter striker, Punch incoming)
        {
            if (fighter.Body.Gear?.Protection == null) return 1;
            return JsMath.Pow(HarmThrough(d, t, striker, fighter, incoming.Spec, incoming.Zone ?? "body"), d.Ai.Ai.GuardIntent.Power);
        }
    }
}
