// src/ai.js's sides' generals and what a man is worth to his side (slice C8b part 4: keepGenerals, the think's first call, and its inputs),
// line for line in the source's order: strengthOf, stillFighting, strengthNow, generalOf, fallenFromCommand, successorOf, keepGenerals.
// Battle Mode's keys (battlegeneral.js: world.battleMode, world.commanders, fighter.guardOf) are the census' fields since A6 (F5): a played
// man passed over, his retinue by fighter.guardOf.
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class AiFns
    {
        // ---- ai.js:3079 strengthOf, :3098 stillFighting, :3103 strengthNow -------------------------------------------------------------

        /// <summary>
        /// ai.js:3079 strengthOf: how much fight there is in a man as another sizes him up (AI.strength): his weapon's harm and reach, his armour,
        /// a horse under him, his training, his strength and his state now. 0 for a man out of the fight.
        /// </summary>
        public static double StrengthOf(AiData d, Tables t, Fighter fighter)
        {
            if (!IntentFns.InFight(fighter)) return 0;
            AiStrength spec = d.Ai.Ai.Strength;
            OutfitProtection protection = fighter.Body.Gear.Protection;
            // (`protection.blunt ?? 0`: the three are numbers in every outfit, OutfitProtection.)
            double armour = (protection.Blunt + protection.Cut + protection.Pierce) / 3;
            double reach = Js.Max(0, Wounding.ReachOf(fighter) - (fighter.Body.Reach ?? double.NaN));
            double strength = JsMath.Pow(Lethality(fighter), spec.Weapon) * (1 + spec.Reach * reach) * (1 + spec.Armour * armour);
            strength *= (fighter.Mount != null ? spec.Mounted : 1) * Js.Max(0.2, 1 + spec.Skill * ((fighter.Body.Skill ?? 0.5) - 0.5));
            strength *= JsMath.Pow((fighter.Body.MuscleKg ?? double.NaN) / spec.MuscleKg, spec.Size) * (1 - spec.Hurt * HurtShare(d, t, fighter));
            if (fighter.Panicked == true) strength *= spec.Broken;
            else if (fighter.State != "up" || fighter.Crawling == true) strength *= spec.Down;
            return strength;
        }

        /// <summary>ai.js:3098 stillFighting: in the fight, on his feet (or getting up), not broken, not yielded, not crawling off.</summary>
        public static bool StillFighting(Fighter fighter) =>
            IntentFns.InFight(fighter) && fighter.Panicked != true && fighter.Yielded == null && fighter.Crawling != true && (fighter.State == "up" || fighter.State == "rising");

        /// <summary>ai.js:3103 strengthNow: his strength as of this think (keepSides' aiStrength), or reckoned now.</summary>
        public static double StrengthNow(AiData d, Tables t, Fighter fighter) => fighter.AiStrength ?? StrengthOf(d, t, fighter);

        // ---- ai.js:1206 generalOf, :1213 fallenFromCommand, :1227 successorOf ---------------------------------------------------------

        /// <summary>ai.js:1206 generalOf: a side's general (world.generals) while he is still fighting (the man played: while in the fight); else null.</summary>
        public static Fighter GeneralOf(World world, string corner)
        {
            double? id = null;
            if (world.Generals != null && world.Generals.TryGetValue(corner, out General entry) && entry != null) id = entry.Id;
            Fighter general = id == null ? null : JsObj.At(world.Fighters, id.Value);
            return general != null && (general.Player == true ? IntentFns.InFight(general) : StillFighting(general)) ? general : null;
        }

        /// <summary>
        /// ai.js:1213 fallenFromCommand: out, fled, crawling off, or broken and running (the man played never breaks). The JS returns undefined
        /// for a man neither (its last operand, `panicked && !player`); its one caller (ai.js:1257) tests the truth, which this returns.
        /// </summary>
        public static bool FallenFromCommand(Fighter fighter) => !IntentFns.InFight(fighter) || fighter.Crawling == true || (fighter.Panicked == true && fighter.Player != true);

        /// <summary>
        /// ai.js:1227 successorOf: who takes command where the general fell (AI.general): the strongest still fighting within `successorWithin`
        /// m of `where` ([x, z]), else the nearest; never one of `passed` (ids; null: none passed over).
        /// </summary>
        public static Fighter SuccessorOf(AiData d, World world, string corner, double[] where, OrderedSet<double> passed = null)
        {
            AiGeneral spec = d.Ai.Ai.General;
            var able = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == corner && StillFighting(fighter) && !(passed != null && passed.Contains(fighter.Id))) able.Add(fighter);
            }
            var near = new List<Fighter>();
            for (int i = 0; i < able.Count; i++) if (SuccessorApart(able[i], where) <= spec.SuccessorWithin) near.Add(able[i]);
            if (near.Count > 0)
            {
                // (`near.reduce((best, fighter) => ...)`: no initial value, so the first is the best to start.)
                Fighter strongest = near[0];
                for (int i = 1; i < near.Count; i++) if (StrengthNow(d, world.Tables, near[i]) > StrengthNow(d, world.Tables, strongest)) strongest = near[i];
                return strongest;
            }
            Fighter nearest = null;
            for (int i = 0; i < able.Count; i++) if (nearest == null || SuccessorApart(able[i], where) < SuccessorApart(nearest, where)) nearest = able[i];
            return nearest;
        }

        /// <summary>Array.prototype.slice's end (ToIntegerOrInfinity, then from the end when negative) clamped to [0, length].</summary>
        private static int SliceEnd(double end, int length)
        {
            double relative = double.IsNaN(end) ? 0 : Math.Truncate(end);
            double at = relative < 0 ? Js.Max(length + relative, 0) : Js.Min(relative, length);
            return (int)at;
        }

        private static double SuccessorApart(Fighter fighter, double[] where) => JsMath.Hypot(fighter.X[P.Pelvis * 3] - where[0], fighter.X[P.Pelvis * 3 + 2] - where[1]);

        // ---- ai.js:1243 keepGenerals --------------------------------------------------------------------------------------------------

        /// <summary>`world.battleMode` (battlegeneral.js, Battle Mode's), its truth.</summary>
        internal static bool BattleModeOf(World world) => world.BattleMode == true;

        /// <summary>`world.commanders?.[corner]`: his id, null once demoted, or undefined (null here) out of Battle Mode.</summary>
        internal static double? CommanderOf(World world, string corner) => world.Commanders != null && world.Commanders.TryGetValue(corner, out double? id) ? id : null;

        /// <summary>
        /// ai.js:1243 keepGenerals: each side's general (world.generals) on the sides with a standard of AI.general `minSide` men or more: its
        /// leader at the start (Battle Mode: its commander); fallen, the strongest near where he fell (successorOf); the man played while he fights.
        /// And while an enemy is upon him (`threat` m), the men nearest him who guard him (`guards`, within `guardFrom` m).
        /// </summary>
        public static void KeepGenerals(AiData d, World world, OrderedSet<double> playerIds)
        {
            AiGeneral spec = d.Ai.Ai.General;
            BattleGeneralFns.KeepCommanders(world);
            OrderedSet<double> passed = BattleModeOf(world) ? playerIds : null;
            if (world.Standards == null) return;   // (`Object.keys(world.standards ?? {})`)
            var corners = new List<string>();
            world.Standards.KeysInto(corners);   // (Object.keys: a copy)
            for (int c = 0; c < corners.Count; c++)
            {
                string corner = corners[c];
                if (DoctrineFns.SideDoctrine(d, world, corner) != null) continue;
                double men;
                if (world.Sides != null && world.Sides.TryGetValue(corner, out Side side) && side != null) men = side.Men;
                else
                {
                    men = 0;
                    for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) men += 1;
                }
                if (men < spec.MinSide) continue;
                if (world.Generals == null)
                {
                    world.Generals = new OrderedMap<string, General>(jsObjectKeys: true);   // (`world.generals ??= {}`)
                }
                if (!world.Generals.TryGetValue(corner, out General entry) || entry == null)
                {
                    entry = new General { Id = CommanderOf(world, corner) ?? world.Standards[corner].Leader, FellAt = null, FellWhere = null, Threat = null, Guards = new double[0] };
                    world.Generals[corner] = entry;
                }
                Fighter general = entry.Id == null ? null : JsObj.At(world.Fighters, entry.Id.Value);
                if (general != null && FallenFromCommand(general))
                {
                    entry.FellAt = world.Time;
                    entry.FellWhere = new[] { general.X[P.Pelvis * 3], general.X[P.Pelvis * 3 + 2] };
                    world.Events.Add(new SimEvent { Time = world.Time, Kind = "generalFell", Fighter = general.Id, Effects = new List<string> { "the general has fallen" } });
                    AppointGeneral(world, entry, SuccessorOf(d, world, corner, entry.FellWhere, passed), "takes command");
                }
                else if (general == null)
                {
                    Fighter successor = SuccessorOf(d, world, corner, entry.FellWhere ?? new double[] { 0, 0 }, passed);
                    if (successor != null) AppointGeneral(world, entry, successor, "takes command");
                }
                Fighter played = null;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner == corner && playerIds.Contains(fighter.Id) && IntentFns.InFight(fighter) && fighter.Crawling != true)
                    {
                        played = fighter;
                        break;
                    }
                }
                if (played != null && entry.Id != played.Id && BattleGeneralFns.IsCommander(world, played)) AppointGeneral(world, entry, played, "takes command");
                entry.Threat = null;
                entry.Guards = new double[0];
                Fighter now = GeneralOf(world, corner);
                if (now == null) continue;
                double[] at = { now.X[P.Pelvis * 3], now.X[P.Pelvis * 3 + 2] };
                Fighter threat = null;
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter other = world.Fighters[i];
                    if (IntentFns.Hostile(other, now) && other.Dormant != true && StillFighting(other) && SuccessorApart(other, at) < spec.Threat
                        && (threat == null || SuccessorApart(other, at) < SuccessorApart(threat, at))) threat = other;
                }
                if (threat == null) continue;
                entry.Threat = threat.Id;
                // His own guards first (Battle Mode's, battlegeneral.js: `guardOf` him), wherever they are; then the loose men nearest him.
                var retinue = new List<double>();
                if (BattleModeOf(world))
                {
                    for (int i = 0; i < world.Fighters.Count; i++)
                    {
                        Fighter fighter = world.Fighters[i];
                        if (fighter.GuardOf == now.Id && string.IsNullOrEmpty(fighter.Weapon?.Spec.Flag) && !playerIds.Contains(fighter.Id) && StillFighting(fighter)) retinue.Add(fighter.Id);
                    }
                }
                var loose = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++)
                {
                    Fighter fighter = world.Fighters[i];
                    if (fighter.Corner == corner && fighter != now && !playerIds.Contains(fighter.Id) && fighter.Slot == null && string.IsNullOrEmpty(fighter.Weapon?.Spec.Flag) && StillFighting(fighter)
                        && SuccessorApart(fighter, at) < spec.GuardFrom && !retinue.Contains(fighter.Id)) loose.Add(fighter);
                }
                Js.StableSort(loose, (a, b) => SuccessorApart(a, at) - SuccessorApart(b, at));
                int take = SliceEnd(spec.Guards, loose.Count);   // (`.slice(0, spec.guards)`)
                var guards = new double[retinue.Count + take];
                for (int i = 0; i < retinue.Count; i++) guards[i] = retinue[i];
                for (int i = 0; i < take; i++) guards[retinue.Count + i] = loose[i].Id;
                entry.Guards = guards;
            }
        }
    }
}
