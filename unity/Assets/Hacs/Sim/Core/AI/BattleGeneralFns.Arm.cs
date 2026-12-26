// src/battlegeneral.js's Battle Mode arming (slice B5r), line for line in the source's order: guardRing (:67), bump (:134), drawGuards (:149),
// addGuards (:177), armGenerals (:197) and armedFor (:228). Called once as the world is made (sim.js:87 createSim, Game/SimSetup.cs). The kit
// measure guards are chosen by (armycost.js noBetterKit: kitLevel, HACS's prices) is the content's, handed in by the caller as a delegate; a
// custom battle's guards are new men (physics.js joinWorld, Revive.JoinWorld; randomarmy.js guardRetainer, the content's, handed in as `retainer`).
using System;
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    public static partial class BattleGeneralFns
    {
        // ---- battlegeneral.js:67 guardRing ------------------------------------------------------------------------------------------------

        /// <summary>battlegeneral.js:67 guardRing: the ring a general's guards stand on: BATTLE_GENERAL `ring`, or a horse's length where he or they ride.</summary>
        public static double GuardRing(AiData d, World world, List<BodyInputs> riders)
        {
            var spec = d.BattleGeneral.BattleGeneral;
            double ring = spec.Ring;
            foreach (BodyInputs inputs in riders) ring = Js.Max(ring, Mounted.MountFootprintOf(world.Tables, world.Memo, inputs).Length * spec.Horse); // js-for-of (Math.max(ring, ...lengths))
            return ring;
        }

        // ---- battlegeneral.js:134 bump -------------------------------------------------------------------------------------------------------

        /// <summary>battlegeneral.js:134 bump: the general's bump: more skill, stronger muscles, and his weapons' handling worked out again with them.</summary>
        private static void Bump(AiData d, World world, Fighter fighter)
        {
            var spec = d.BattleGeneral.BattleGeneral;
            BodyModel body = fighter.Body;
            body.Skill = Js.Min(1, (body.Skill ?? double.NaN) * spec.Skill);
            foreach (double[] forces in new[] { body.MuscleForce, body.StrikeForce, body.MotorForce }) // js-for-of
                for (int index = 0; index < forces.Length; index += 1) forces[index] *= spec.Strength;
            foreach (Weapon weapon in new[] { fighter.Weapon, fighter.OffWeapon }) // js-for-of
                if (weapon != null)
                {
                    weapon.Handling = HandlingFns.HandlingOf(world.Tables.Handling, body, HandlingSpec.Of(weapon.Spec));
                    weapon.JsSet("handling");
                }
        }

        // ---- battlegeneral.js:149 drawGuards -----------------------------------------------------------------------------------------------

        /// <summary>
        /// battlegeneral.js:149 drawGuards: a set battle's guards: the men of his side nearest him, no better equipped than he is first
        /// (<paramref name="noBetterKit"/>, armycost.js), then of his arm, never the standard's man or one the ranks form on; each taken out of
        /// the ranks and off his wing.
        /// </summary>
        private static List<Fighter> DrawGuards(World world, Fighter general, double count, Func<BodyInputs, BodyInputs, bool> noBetterKit)
        {
            double[] at = SpotOf(general);
            double Apart(Fighter fighter) => JsMath.Hypot(fighter.X[P.Pelvis * 3] - at[0], fighter.X[P.Pelvis * 3 + 2] - at[1]);
            // (Not the man any body of ranks forms on, whichever it is: formation.js formUp.)
            var kept = new OrderedSet<double?> { general.Id };
            kept.Add(world.Standards != null && world.Standards.TryGetValue(general.Corner, out Standard standard) && standard != null ? standard.Leader : (double?)null);
            if (world.Formations != null) foreach (KeyValuePair<string, Formation> formation in world.Formations) kept.Add(formation.Value.Leader); // js-for-of (Object.values: read only)
            // Nor a gun's crew, a man not yet in the fight (dormant, or one levelmode drives), nor one lying hidden where his general is not.
            bool Able(Fighter fighter) => fighter.GunCrew == null && fighter.Dormant != true && fighter.Driven != true && (fighter.Hidden == true) == (general.Hidden == true);
            var men = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                if (fighter.Corner == general.Corner && !kept.Contains(fighter.Id) && Able(fighter)) men.Add(fighter);
            }
            bool SameArm(Fighter fighter) => (fighter.Mount != null) == (general.Mount != null);
            // Men no better equipped than he is first; a side with too few of them makes up the rest from its better men.
            var fits = new OrderedMap<double, bool>();
            foreach (Fighter fighter in men) fits[fighter.Id] = noBetterKit(fighter.Body.Inputs, general.Body.Inputs); // js-for-of (map)
            double Fit(Fighter fighter) => fits[fighter.Id] ? 1 : 0;
            double Or(double a, Func<double> b) => a != 0 && !double.IsNaN(a) ? a : b();
            Js.StableSort(men, (a, b) => Or(Fit(b) - Fit(a), () => Or((SameArm(b) ? 1 : 0) - (SameArm(a) ? 1 : 0), () => Apart(a) - Apart(b))));
            // (men.slice(0, count): the end a whole number toward zero, NaN 0; a negative end counted from the list's end, never below 0)
            double end = double.IsNaN(count) ? 0 : Math.Truncate(count);
            end = end < 0 ? Js.Max(men.Count + end, 0) : Js.Min(end, men.Count);
            var guards = men.GetRange(0, (int)end);
            foreach (Fighter guard in guards) OutOfTheRanks(world, guard); // js-for-of
            return guards;
        }

        /// <summary>A man taken out of the ranks and off his wing, to stand by his general.</summary>
        private static void OutOfTheRanks(World world, Fighter guard)
        {
            Formation formation = guard.Slot != null && world.Formations != null && guard.Formation != null && world.Formations.TryGetValue(guard.Formation, out Formation found) ? found : null;
            if (formation != null)
            {
                var members = new List<double>();
                foreach (double id in formation.Members) if (id != guard.Id) members.Add(id); // js-for-of (filter)
                formation.Members = members.ToArray();
            }
            guard.Slot = null;
            guard.JsSet("slot");
            guard.Formation = null;
            guard.JsSetUndefined("formation");
            guard.Wing = null;
            guard.JsSetUndefined("wing");
        }

        // ---- battlegeneral.js:177 addGuards --------------------------------------------------------------------------------------------------

        /// <summary>
        /// battlegeneral.js:99 guardInputs: the inputs a custom battle's `index`th guard is made from: `retainer(general's inputs, index)`, else his
        /// general's own; never leading, and never better equipped than him (armycost.js kitLevel): a retainer who would be is the general's own kind
        /// instead. (`{ leads, ...inputs } = made`: a shallow copy without `leads`; here the object itself, its `leads` unset: the retainer's own
        /// result is made afresh by each call, and nothing holds it after.)
        /// </summary>
        public static BodyInputs GuardInputs(Fighter general, double index, Func<BodyInputs, double, BodyInputs> retainer, Func<BodyInputs, BodyInputs, bool> noBetterKit)
        {
            BodyInputs own = general.Body.Inputs;
            BodyInputs made = retainer?.Invoke(own, index);
            BodyInputs inputs = made != null && noBetterKit(made, own) ? made : BodyInputsClone.Of(own);
            inputs.Leads = null;
            return inputs;
        }

        /// <summary>battlegeneral.js:177 addGuards: a custom battle's guards: new men (guardInputs, of `retainer`), each at his own place round him (guardSlot), facing as he does.</summary>
        private static List<Fighter> AddGuards(AiData d, World world, Fighter general, double count, Func<BodyInputs, double, BodyInputs> retainer, Func<BodyInputs, BodyInputs, bool> noBetterKit, bool borne = false)
        {
            double[] at = general.Mount != null ? general.Mount.At : SpotOf(general);
            double yaw = general.Mount != null ? general.Mount.Yaw : general.Yaw;
            // (Array.from({ length: count }): the length a whole number toward zero, NaN or negative 0.)
            int length = double.IsNaN(count) || count < 0 ? 0 : (int)Math.Floor(count);
            var made = new List<BodyInputs>();
            for (int index = 0; index < length; index++) made.Add(GuardInputs(general, index, retainer, noBetterKit));
            var all = new List<BodyInputs> { general.Body.Inputs };
            all.AddRange(made);
            var riders = new List<BodyInputs>();
            foreach (BodyInputs inputs in all) if (HorsesFns.IsMounted(world.Tables, world.Memo, inputs)) riders.Add(inputs); // js-for-of (filter)
            double ring = GuardRing(d, world, riders);
            var guards = new List<Fighter>();
            for (int index = 0; index < made.Count; index++)
            {
                BodyInputs inputs = made[index];
                inputs.Name = FreshName(world, inputs.Name);
                Fighter guard = Revive.JoinWorld(world, inputs, general.Corner, GuardSlot(d, at, yaw, GuardPlace(index, borne), ring), general.Yaw);
                guard.GuardRing = ring;
                guards.Add(guard);
            }
            return guards;
        }

        /// <summary>
        /// The `index`th guard's place round his general (guardSlot's index). Where a man bears the flag beside him (Unity's own), that man's place
        /// (Worlds.BearerPlace) is his alone: the guards from it on stand one place further. A side of 160 men has five guards, as many as the ring
        /// has bearings, and the fifth was sent to the bearer's spot.
        /// </summary>
        internal static double GuardPlace(int index, bool borne) => borne && index >= Worlds.BearerPlace ? index + 1 : index;

        // ---- battlegeneral.js:197 armGenerals ------------------------------------------------------------------------------------------------

        /// <summary>
        /// battlegeneral.js:197 armGenerals: Battle Mode, once, as the world is made: each side's commander (world.commanders: the man played,
        /// the <paramref name="playerIndex"/>th of <paramref name="playerCorner"/>; the standard leader on the other side, or none), his bump,
        /// and his guards (fighter.guardOf): guardCount of his side's men (or <paramref name="counts"/>[corner]), drawn from them in a set battle,
        /// added in a custom one (<paramref name="custom"/>: not ported). <paramref name="noBetterKit"/> is armycost.js noBetterKit.
        /// </summary>
        public static void ArmGenerals(AiData d, World world, string playerCorner, double playerIndex, bool custom, OrderedMap<string, double> counts, Func<BodyInputs, BodyInputs, bool> noBetterKit, Func<BodyInputs, double, BodyInputs> retainer = null)
        {
            world.BattleMode = true;
            world.Commanders = new OrderedMap<string, double?>(jsObjectKeys: true) { ["red"] = null, ["blue"] = null };
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                var side = new List<Fighter>();
                for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) side.Add(world.Fighters[i]);
                // (A side that fights by doctrine has no general on the field, doctrine.js: no commander, no bump, no guards.)
                if (!string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, corner))) continue;
                Fighter general;
                if (corner == playerCorner)
                {
                    general = playerIndex >= 0 && playerIndex < side.Count && playerIndex == Math.Floor(playerIndex) ? side[(int)playerIndex] : null;
                    general = general ?? (side.Count > 0 ? side[0] : null);
                }
                else
                {
                    double? leader = world.Standards != null && world.Standards.TryGetValue(corner, out Standard standard) && standard != null ? standard.Leader : (double?)null;
                    // (The flag borne by a man beside him: the general is the world's own.)
                    if (world.Generals != null && world.Generals.TryGetValue(corner, out General led) && led?.Id != null) leader = led.Id;
                    general = leader != null && leader.Value >= 0 && leader.Value < world.Fighters.Count && leader.Value == Math.Floor(leader.Value) ? world.Fighters[(int)leader.Value] : null;
                }
                if (general == null) continue;
                world.Commanders[corner] = general.Id;
                bool borne = false;
                if (world.Generals != null && world.Generals.TryGetValue(corner, out General named) && named != null)
                {
                    named.Id = general.Id;
                    if (world.Standards != null && world.Standards.TryGetValue(corner, out Standard flag) && flag != null && flag.Leader != general.Id)
                    {
                        // (The flag's bearer is his general's own man: out of the ranks, at his own place beside him.)
                        Fighter bearer = world.Fighters[(int)flag.Leader];
                        OutOfTheRanks(world, bearer);
                        bearer.GuardOf = general.Id;
                        bearer.GuardIndex = Worlds.BearerPlace;
                        borne = true;
                    }
                }
                Bump(d, world, general);
                // (`guards`: a level's own count for a side, the battle tutorial's two retainers; else guardCount.)
                double count = counts != null && counts.TryGetValue(corner, out double given) ? given : GuardCount(d, side.Count);
                if (count == 0 || double.IsNaN(count)) continue;
                List<Fighter> guards = custom ? AddGuards(d, world, general, count, retainer, noBetterKit, borne) : DrawGuards(world, general, count, noBetterKit);
                // (Each his own place round him, guardSlot: a set battle's guards, drawn from the nearest men, walk to theirs.)
                double ring;
                if (guards.Count > 0 && guards[0].GuardRing != null) ring = guards[0].GuardRing.Value;
                else
                {
                    var riders = new List<BodyInputs>();
                    if (general.Mount != null) riders.Add(general.Body.Inputs);
                    foreach (Fighter guard in guards) if (guard.Mount != null) riders.Add(guard.Body.Inputs); // js-for-of
                    ring = GuardRing(d, world, riders);
                }
                for (int index = 0; index < guards.Count; index++)
                {
                    guards[index].GuardOf = general.Id;
                    guards[index].GuardIndex = GuardPlace(index, borne);
                    guards[index].GuardRing = ring;
                }
                // (The flag's bearer at the same distance as they are.)
                for (int i = 0; i < world.Fighters.Count; i++)
                    if (world.Fighters[i].GuardOf == general.Id && !guards.Contains(world.Fighters[i])) world.Fighters[i].GuardRing = ring;
            }
        }

        // ---- battlegeneral.js:228 armedFor ---------------------------------------------------------------------------------------------------

        /// <summary>battlegeneral.js:228 armedFor: whether the world was armed with the `index`th man of `corner` as that side's general (out of Battle Mode: true).</summary>
        public static bool ArmedFor(AiData d, World world, string corner, double index = 0)
        {
            if (world.BattleMode != true || !string.IsNullOrEmpty(DoctrineFns.SideDoctrine(d, world, corner))) return true;
            var side = new List<Fighter>();
            for (int i = 0; i < world.Fighters.Count; i++) if (world.Fighters[i].Corner == corner) side.Add(world.Fighters[i]);
            Fighter man = index >= 0 && index < side.Count && index == Math.Floor(index) ? side[(int)index] : null;
            man = man ?? (side.Count > 0 ? side[0] : null);
            // (`commanders?.[corner] === undefined` for a side with no man: Battle Mode holds both corners, null or an id, so false.)
            if (man == null) return world.Commanders == null || !world.Commanders.ContainsKey(corner);
            return world.Commanders != null && world.Commanders.TryGetValue(corner, out double? id) && id == man.Id;
        }
    }
}
