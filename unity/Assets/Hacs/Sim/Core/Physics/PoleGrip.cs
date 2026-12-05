// src/physics/polegrip.js (slice C3b): the pole's grip. A weapon that is all wood with no head (`slides`: the Shaolin staff) is held where
// the hands slide it to, and either end strikes (`ends` 2); a headed weapon set for horse (`braceLead`) or choked up (`chokeLead`) is held
// further along it. The weapon's spec is the staff as the hands now hold it (poleGripSpec), made once per grip and kept.
//
// Module state: polegrip.js:30 `poleSpecs` (a WeakMap: base spec -> Map of grip key -> grip spec) is an identity memo (ENGINE-DESIGN 1.4:
// `weapon.spec !== weapon.gripSpec` at :34 compares its objects), so it is per world and dumped by the probe: E0's [Memo("polegrip")] field
// world.Memo.PoleSpecs, which the caller passes in (E1 retypes it to this table WeaponSpec). The new specs are made through IGripSpecMaker:
// the table WeaponSpec can neither take changed values nor hold `gripOf` until E1 gives derived specs their type.
// Fields the source reads as undefined are null; arithmetic on them is NaN (`N`), as Weapons.cs reads them.
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>The fighter field polegrip.js reads: `fighter.yaw`.</summary>
    // SEAM (C7.1): the engine's Fighter implements this.
    public interface IPoleFighter
    {
        double Yaw { get; }
    }

    /// <summary>The weapon fields polegrip.js reads and writes (JS names in PascalCase; null is undefined).</summary>
    // SEAM (C7.1): the engine's Weapon implements this once E1 types Spec, GripBase, GripSpec as the table WeaponSpec and GripStroke as IStroke.
    public interface IPoleWeapon
    {
        WeaponSpec Spec { get; set; }
        /// <summary>`weapon.gripBase`: the staff as listed, kept while a sliding grip holds it; null is undefined.</summary>
        WeaponSpec GripBase { get; set; }
        /// <summary>`weapon.gripSpec`: the grip spec it was last set to; null is undefined.</summary>
        WeaponSpec GripSpec { get; set; }
        /// <summary>`weapon.grip`: `{ lead, flipped }` (a fresh object when made; `lead` written in place); null is undefined.</summary>
        Engine.Grip Grip { get; set; }
        /// <summary>`weapon.dir` (replaced by a new array when the staff is turned end for end).</summary>
        double[] Dir { get; set; }
        /// <summary>`weapon.offSide`: +1 or -1; null is undefined.</summary>
        double? OffSide { get; set; }
        /// <summary>`weapon.braceLead` (physics/setpoint.js): a number or undefined (null).</summary>
        double? BraceLead { get; }
        /// <summary>`weapon.chokeLead` (ai.js chokeUp): a number or undefined (null).</summary>
        double? ChokeLead { get; }
        /// <summary>`weapon.gripStroke`: the stroke last turned for, compared by reference; null is undefined.</summary>
        IStroke GripStroke { get; set; }
    }

    /// <summary>
    /// Makes poleGripSpec's new spec (polegrip.js:62-63), a new object each call: for a sliding staff (<paramref name="hasPointFrom"/> false)
    /// <c>{ ...base, length, handle, strikeFrom, balance, gripOf: base }</c>; for a headed weapon <c>{ ...base, length, handle, strikeFrom,
    /// balance, pointFrom, gripOf: base }</c>, its `pointFrom` key present even where it holds undefined (<paramref name="pointFrom"/> null).
    /// Keys in the spread's order: base's, then those it lacks in the order listed.
    /// </summary>
    // SEAM (E1): the table WeaponSpec gets a derived-spec constructor and a `gripOf` key (typed hints for derived specs).
    public interface IGripSpecMaker
    {
        WeaponSpec GripSpec(WeaponSpec baseSpec, double length, double handle, double strikeFrom, double balance, bool hasPointFrom, double? pointFrom);
    }

    /// <summary>gripDrawing's result (polegrip.js:153): `{ flipped, shift }`, a fresh object.</summary>
    public sealed class GripDrawingResult
    {
        public readonly bool Flipped;
        public readonly double Shift;

        public GripDrawingResult(bool flipped, double shift)
        {
            Flipped = flipped;
            Shift = shift;
        }
    }

    public static class PoleGrip
    {
        /// <summary>POLE_GRIP.slide: how fast (m/s) the hands slide along the staff to a new grip.</summary>
        public const double Slide = 2.2;
        /// <summary>POLE_GRIP.endClear: the nearest the main hand comes to either end (m).</summary>
        public const double EndClear = 0.06;
        /// <summary>POLE_GRIP.quantum: the quantum (m) the held grip is kept to.</summary>
        public const double Quantum = 0.01;

        private static double N(double? x) => x ?? double.NaN;

        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        /// <summary>poleBaseOf(weapon) (:33): the staff as listed (before any grip), the weapon's own spec at first sight, kept.</summary>
        private static WeaponSpec PoleBaseOf(IPoleWeapon weapon)
        {
            if (weapon.GripBase == null || (weapon.Spec != weapon.GripSpec && weapon.Spec != weapon.GripBase))
            {
                weapon.GripBase = weapon.Spec;
                weapon.Grip = new Engine.Grip { Lead = N(weapon.Spec.Length), Flipped = false };
            }
            return weapon.GripBase;
        }

        /// <summary>
        /// poleGripSpec(base, lead, flipped) (:46): the staff held `lead` m out ahead of the main hand, end A or (flipped) end B leading. Made once
        /// for each grip (by end and centimetres, built from the key) and kept in <paramref name="poleSpecs"/> (world.Memo.PoleSpecs).
        /// </summary>
        public static WeaponSpec PoleGripSpec(OrderedMap<WeaponSpec, OrderedMap<string, WeaponSpec>> poleSpecs, IGripSpecMaker maker, WeaponSpec baseSpec, double lead, bool flipped)
        {
            if (!poleSpecs.TryGetValue(baseSpec, out OrderedMap<string, WeaponSpec> byGrip))
            {
                byGrip = new OrderedMap<string, WeaponSpec>();
                poleSpecs[baseSpec] = byGrip;
            }
            double steps = Js.Round(lead / Quantum);
            string key = (flipped ? "b" : "a") + Js.NumberToString(steps);
            byGrip.TryGetValue(key, out WeaponSpec spec);
            if (spec == null)
            {
                // Built from the grip its key stands for, not the first caller's: else a fight would hang on what was fought before.
                lead = steps * Quantum;
                double whole = N(baseSpec.Length) + N(baseSpec.Handle);
                // Its centre of mass from end A (the listed tip): the hand's place less the balance; from end B, the rest of it.
                double fromA = N(baseSpec.Length) - N(baseSpec.Balance);
                double fromLeading = flipped ? whole - fromA : fromA;
                // (A headed weapon, a spear or pike run back through the hands to be set for horse: its head is where it was, `shift` m
                // further out from the hand, and only it strikes.)
                double shift = lead - N(baseSpec.Length);
                spec = baseSpec.Slides == true
                    ? maker.GripSpec(baseSpec, lead, whole - lead, -(whole - lead), lead - fromLeading, false, null)
                    : maker.GripSpec(baseSpec, lead, whole - lead, N(baseSpec.StrikeFrom) + shift, N(baseSpec.Balance) + shift, true,
                        Truthy(baseSpec.PointFrom) ? (baseSpec.PointFrom.Value * N(baseSpec.Length) + shift) / lead : baseSpec.PointFrom);
                byGrip[key] = spec;
            }
            return spec;
        }

        /// <summary>poleLeadWanted(base, stroke, style, weapon) (:70): the grip the staff wants now: set for horse, the stroke's, choked up, the guard's, as listed.</summary>
        private static double PoleLeadWanted(WeaponSpec baseSpec, IStroke stroke, StyleSpec style, IPoleWeapon weapon)
        {
            double? lead = stroke != null && stroke.T <= N(stroke.Spec.Duration) ? stroke.Spec.Lead : null;
            double whole = N(baseSpec.Length) + N(baseSpec.Handle);
            // (Set for horse: the grip the stance asks, physics/setpoint.js `braceLead`; a headed weapon's hand stays behind its head.)
            // (Choked up on a man come inside its head, ai.js AI.chokeUp `chokeLead`: the hands slid up the shaft toward it.)
            double wanted = N(weapon.BraceLead ?? lead ?? weapon.ChokeLead ?? style?.WeaponGuard?.Lead ?? baseSpec.Length);
            double least = baseSpec.Slides == true ? EndClear : N(baseSpec.Length) - N(baseSpec.StrikeFrom) + EndClear;
            return Js.Min(whole - EndClear, Js.Max(least, wanted));
        }

        /// <summary>poleTurnEnds(fighter, weapon, stroke, base) (:85): turned end for end at a stroke's start if the other end is nearer its first line.</summary>
        private static void PoleTurnEnds(IPoleFighter fighter, IPoleWeapon weapon, IStroke stroke, WeaponSpec baseSpec)
        {
            if (stroke == null || weapon.GripStroke == stroke) return;
            weapon.GripStroke = stroke;
            if ((baseSpec.Ends ?? 1) < 2 || stroke.Spec.From?.Dir == null) return;
            double[] first = Yaw.Rotate(V3.Normalize(stroke.Spec.From.Dir), fighter.Yaw);
            if (V3.Dot(first, weapon.Dir) >= 0) return;
            double whole = N(baseSpec.Length) + N(baseSpec.Handle);
            weapon.Dir = V3.Scale(weapon.Dir, -1);
            weapon.Grip = new Engine.Grip { Lead = whole - weapon.Grip.Lead, Flipped = !weapon.Grip.Flipped };
            // The off hand was on one side of the main one along the staff; named from the other end, it is on the other side.
            if (Truthy(weapon.OffSide)) weapon.OffSide = -weapon.OffSide;
        }

        /// <summary>
        /// stepPoleGrip(fighter, weapon, stroke, style, h) (:103): each substep, a sliding grip's weapon turned end for end at a stroke's start,
        /// the hands slid towards the grip wanted at POLE_GRIP.slide, and the weapon's spec set to the staff as now held. Nothing for any other weapon.
        /// </summary>
        public static void StepPoleGrip(OrderedMap<WeaponSpec, OrderedMap<string, WeaponSpec>> poleSpecs, IGripSpecMaker maker, IPoleFighter fighter, IPoleWeapon weapon, IStroke stroke, StyleSpec style, double h)
        {
            if (!(weapon?.Spec?.Slides == true) && weapon?.GripBase == null && weapon?.BraceLead == null && weapon?.ChokeLead == null) return;
            WeaponSpec baseSpec = PoleBaseOf(weapon);
            PoleTurnEnds(fighter, weapon, stroke, baseSpec);
            double wanted = PoleLeadWanted(baseSpec, stroke, style, weapon);
            double step = Slide * h;
            double lead = weapon.Grip.Lead + Js.Max(-step, Js.Min(step, wanted - weapon.Grip.Lead));
            weapon.Grip.Lead = lead;
            // A headed weapon back at its own grip, no longer set for horse: it is the weapon as listed again (no sliding grip kept).
            if (!(baseSpec.Slides == true) && weapon.BraceLead == null && weapon.ChokeLead == null && System.Math.Abs(lead - N(baseSpec.Length)) < 1e-9)
            {
                weapon.Spec = baseSpec;
                weapon.GripBase = null;
                weapon.GripSpec = null;
                weapon.Grip = null;
                weapon.OffSide = null;
                return;
            }
            weapon.Spec = PoleGripSpec(poleSpecs, maker, baseSpec, lead, weapon.Grip.Flipped);
            weapon.GripSpec = weapon.Spec;
        }

        /// <summary>
        /// slidingHandAlong(weapon, reached, shortest, clear) (:129): where along the staff the off hand holds (m from the main hand, + ahead), on
        /// the side it is on now, at least `shortest` from the main hand and `clear` short of either end; kept as the weapon's `offSide`.
        /// </summary>
        public static double SlidingHandAlong(IPoleWeapon weapon, double reached, double shortest, double clear)
        {
            WeaponSpec spec = weapon.Spec;
            double ahead = N(spec.Length) - clear;
            double behind = N(spec.Handle) - clear;
            double side = System.Math.Abs(reached) > 1e-3 ? Js.Sign(reached) : weapon.OffSide ?? 1;
            if (side > 0 && ahead < shortest) side = -1;
            else if (side < 0 && behind < shortest) side = 1;
            weapon.OffSide = side;
            return side > 0 ? Js.Min(ahead, Js.Max(shortest, reached)) : -Js.Min(behind, Js.Max(shortest, -reached));
        }

        /// <summary>offHandSide(weapon) (:141): +1 ahead of the main hand, -1 behind (only on a sliding grip that has it there). Null weapon: 1.</summary>
        public static double OffHandSide(IPoleWeapon weapon) => weapon?.GripBase != null && Truthy(weapon.OffSide) ? weapon.OffSide.Value : 1;

        /// <summary>gripDrawing(weapon) (:146): how far the mesh drawn as listed is moved along its pointing, and whether it is turned; null without a sliding grip.</summary>
        public static GripDrawingResult GripDrawing(IPoleWeapon weapon)
        {
            if (weapon?.GripBase == null) return null;
            WeaponSpec baseSpec = weapon.GripBase;
            bool flipped = weapon.Grip.Flipped;
            // End A sits `lead` (or, turned, the rest) from the hand; drawn as listed it sits base.length from the mesh's origin.
            double whole = N(baseSpec.Length) + N(baseSpec.Handle);
            double toA = flipped ? whole - weapon.Grip.Lead : weapon.Grip.Lead;
            return new GripDrawingResult(flipped, toA - N(baseSpec.Length));
        }
    }
}
