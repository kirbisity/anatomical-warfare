// src/handling.js (slice C4b): what a man can do with a weapon, from his strength and its weight. HANDLING is an instance (HandlingTable): the oracle's
// --perturb and a test change a table per world, so the functions take it as their first argument (as Config is passed). No module state in the source.
// The body fields it reads are the IHandlingBody seam, the weapon's the IHandlingSpec seam (the source's tests pass plain `{ drawN, cast: { fullness } }`
// objects as specs); HandlingSpec.Of wraps the table's WeaponSpec (a spec as weapon.spec holds it, made or gripped too) for the engine's callers.
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>handling.js HANDLING: the numbers, in the source's order. Written only on a Clone made for the purpose (a test's change, --perturb).</summary>
    public sealed class HandlingTable
    {
        public double ReferenceArmN = 200;
        public double HoldLever = 0.35;
        public double HoldShare = 0.85;
        public double SecondHand = 0.85;
        public double InertiaWeight = 50;
        public double MinSpeed = 0.25;
        public double MaxSpeed = 1.35;
        public double DrawPerArmN = 2.9;
        public double MinDraw = 0.5;
        public double DrawEase = 0.8;
        public double DrawSlowest = 2.5;
        public double DrawQuickest = 0.7;
        public double ReferencePullN = 200 * 2.9;
        public double SpanQuickest = 0.7;

        public HandlingTable Clone() => (HandlingTable)MemberwiseClone();
    }

    /// <summary>The body fields handling.js reads: `body.strikeForce` (indexed by particle) and `body.reach`.</summary>
    // SEAM (C6b.3): body.js's BodyModel implements this.
    public interface IHandlingBody
    {
        double[] StrikeForce { get; }
        double Reach { get; }
    }

    /// <summary>The spec fields handling.js reads (JS names in PascalCase). A number the spec lacks (JS undefined) is null.</summary>
    // SEAM (C6a): weapons.js's WeaponSpec implements this, or HandlingSpec.Of wraps it.
    public interface IHandlingSpec
    {
        /// <summary>`spec.flag` is truthy (a banner or standard: held by anyone, no weight).</summary>
        bool Flag { get; }
        /// <summary>`spec.drawN`: a bow's draw weight at full draw (N).</summary>
        double? DrawN { get; }
        /// <summary>`spec.hands`: "one", "two", "hybrid" ...; null where absent.</summary>
        string Hands { get; }
        double? Mass { get; }
        double? Balance { get; }
        double? Length { get; }
        double? Handle { get; }
        /// <summary>`spec.cast?.fullness`: null with no cast (or none given), which the source reads as 0.5.</summary>
        double? CastFullness { get; }
        /// <summary>`spec.shot`; null where absent.</summary>
        IHandlingShot Shot { get; }
    }

    /// <summary>The shot fields handling.js reads: `shot.reloadSeconds` and `shot.span` (a crossbow's spanning).</summary>
    // SEAM (C6a): weapons.js's WeaponShot implements this.
    public interface IHandlingShot
    {
        double ReloadSeconds { get; }
        /// <summary>`shot.span`; null where absent.</summary>
        IHandlingSpan Span { get; }
    }

    /// <summary>`shot.span`: `{ drawN, advantage, lift, share }`.</summary>
    // SEAM (C6a): weapons.js's WeaponShotSpan implements this.
    public interface IHandlingSpan
    {
        double DrawN { get; }
        double Advantage { get; }
        double Lift { get; }
        double Share { get; }
    }

    /// <summary>The table's WeaponSpec as handling reads it.</summary>
    public static class HandlingSpec
    {
        /// <summary>A view of the table's spec (null for null).</summary>
        public static IHandlingSpec Of(WeaponSpec spec) => spec == null ? null : new SpecView(spec);

        private sealed class SpecView : IHandlingSpec
        {
            private readonly WeaponSpec _spec;
            public SpecView(WeaponSpec spec) { _spec = spec; }
            public bool Flag => !string.IsNullOrEmpty(_spec.Flag);
            public double? DrawN => _spec.DrawN;
            public string Hands => _spec.Hands;
            public double? Mass => _spec.Mass;
            public double? Balance => _spec.Balance;
            public double? Length => _spec.Length;
            public double? Handle => _spec.Handle;
            public double? CastFullness => _spec.Cast == null || double.IsNaN(_spec.Cast.Fullness) ? (double?)null : _spec.Cast.Fullness;
            public IHandlingShot Shot => _spec.Shot == null ? null : new ShotView(_spec.Shot);
        }

        private sealed class ShotView : IHandlingShot
        {
            private readonly WeaponShot _shot;
            public ShotView(WeaponShot shot) { _shot = shot; }
            public double ReloadSeconds => _shot.ReloadSeconds;
            public IHandlingSpan Span => _shot.Span == null ? null : new SpanView(_shot.Span);
        }

        private sealed class SpanView : IHandlingSpan
        {
            private readonly WeaponShotSpan _span;
            public SpanView(WeaponShotSpan span) { _span = span; }
            public double DrawN => _span.DrawN;
            public double Advantage => _span.Advantage;
            public double Lift => _span.Lift;
            public double Share => _span.Share;
        }
    }

    /// <summary>
    /// handling's result. JS key order: bow `canHold, holdLoad, speed, draw, drawEnergy, drawTime`; otherwise `canHold, holdLoad, speed, draw, drawTime`,
    /// and with a crossbow's span `..., canSpan, reloadSeconds` (canHold stays in its place). DrawEnergy, CanSpan and ReloadSeconds are null where the key is absent.
    /// </summary>
    public sealed class HandlingResult
    {
        public bool CanHold;
        public double HoldLoad;
        public double Speed;
        public double Draw;
        public double? DrawEnergy;
        public double DrawTime;
        public bool? CanSpan;
        public double? ReloadSeconds;

        /// <summary>The keys the JS object has, in its order.</summary>
        public string[] Keys()
        {
            if (DrawEnergy.HasValue) return new[] { "canHold", "holdLoad", "speed", "draw", "drawEnergy", "drawTime" };
            if (CanSpan.HasValue) return new[] { "canHold", "holdLoad", "speed", "draw", "drawTime", "canSpan", "reloadSeconds" };
            return new[] { "canHold", "holdLoad", "speed", "draw", "drawTime" };
        }
    }

    /// <summary>drawShares' result `{ draw, drawEnergy }`.</summary>
    public sealed class DrawSharesResult
    {
        public double Draw;
        public double DrawEnergy;
    }

    /// <summary>crossbowSpan's result `{ canSpan, reloadSeconds }`.</summary>
    public sealed class CrossbowSpanResult
    {
        public bool CanSpan;
        public double ReloadSeconds;
    }

    public static class Handling
    {
        private const double StandardGravity = 9.81;

        // A spec number the table lacks is JS undefined, which is NaN in arithmetic.
        private static double N(double? x) => x ?? double.NaN;

        // A JS truthy test of a number that may be undefined.
        private static bool Truthy(double? x) => x.HasValue && x.Value != 0 && !double.IsNaN(x.Value);

        // A read past the end of a row is undefined, NaN in arithmetic.
        private static double At(double[] row, int index) => row != null && index < row.Length ? row[index] : double.NaN;

        /// <summary>One arm's force at the hand (N): the mean of his two.</summary>
        private static double ArmForce(IHandlingBody body) => (At(body.StrikeForce, P.LHand) + At(body.StrikeForce, P.RHand)) / 2;

        /// <summary>How many arms' worth a grip brings to bear.</summary>
        private static double Hands(HandlingTable h, IHandlingSpec spec) => spec.Hands == "two" ? 1 + h.SecondHand : spec.Hands == "hybrid" ? 1 + h.SecondHand / 2 : 1;

        /// <summary>The weapon's moment of inertia about the shoulder (kg m^2), held at arm's length `reach`.</summary>
        private static double Inertia(IHandlingSpec spec, double reach)
        {
            double length = N(spec.Length) + N(spec.Handle);
            return N(spec.Mass) * JsMath.Pow(reach + N(spec.Balance), 2) + (N(spec.Mass) * length * length) / 12;
        }

        /// <summary>
        /// A man's handling of a weapon: whether he can wield it (`canHold`), how hard holding it is (`holdLoad`), its pace in his hands (`speed`),
        /// and for a bow, how far he draws it (`draw`) and how long that takes (`drawTime`). JS `handling`.
        /// </summary>
        public static HandlingResult HandlingOf(HandlingTable h, IHandlingBody body, IHandlingSpec spec)
        {
            if (spec == null || spec.Flag) return new HandlingResult { CanHold = true, HoldLoad = 0, Speed = 1, Draw = 1, DrawTime = 1 };
            double force = ArmForce(body);
            if (Truthy(spec.DrawN))
            {
                double pull = force * h.DrawPerArmN;
                DrawSharesResult shares = DrawShares(spec, pull);
                double drawTime = Js.Max(h.DrawQuickest, Js.Min(h.DrawSlowest, spec.DrawN.Value / (pull * h.DrawEase)));
                return new HandlingResult { CanHold = shares.Draw >= h.MinDraw, HoldLoad = spec.DrawN.Value / pull, Speed = 1 / drawTime, Draw = shares.Draw, DrawEnergy = shares.DrawEnergy, DrawTime = drawTime };
            }
            double grip = Hands(h, spec);
            double holding = N(spec.Mass) * StandardGravity * (h.HoldLever + N(spec.Balance));
            double holdLoad = holding / (force * grip * h.HoldLever * h.HoldShare);
            double reach = body.Reach;
            // The demand: inertia against the arms' torque; his against the reference arm's on the same weapon.
            double demandReference = Inertia(spec, reach) / (h.ReferenceArmN * grip * reach);
            double demandHis = Inertia(spec, reach) / (force * grip * reach);
            double speed = (1 + h.InertiaWeight * demandReference) / (1 + h.InertiaWeight * demandHis);
            var handled = new HandlingResult { CanHold = holdLoad < 1, HoldLoad = holdLoad, Speed = Js.Max(h.MinSpeed, Js.Min(h.MaxSpeed, speed)), Draw = 1, DrawTime = 1 };
            IHandlingSpan span = spec.Shot?.Span;
            if (span == null) return handled;
            CrossbowSpanResult spanned = CrossbowSpan(h, spec.Shot, force * h.DrawPerArmN);
            handled.CanHold = handled.CanHold && spanned.CanSpan;
            handled.CanSpan = spanned.CanSpan;
            handled.ReloadSeconds = spanned.ReloadSeconds;
            return handled;
        }

        /// <summary>
        /// How far a man who pulls `pull` N draws a bow (`draw`, the share of its power stroke) and the share of its full draw's energy he stores
        /// (`drawEnergy`). JS `drawShares`.
        /// </summary>
        public static DrawSharesResult DrawShares(IHandlingSpec spec, double pull)
        {
            double ratio = Js.Min(1, pull / N(spec.DrawN));
            if (ratio >= 1) return new DrawSharesResult { Draw = 1, DrawEnergy = 1 };
            double p = 1 / Js.Coalesce(spec.CastFullness, 0.5) - 1;
            double draw = JsMath.Pow(ratio, 1 / p);
            return new DrawSharesResult { Draw = draw, DrawEnergy = JsMath.Pow(draw, p + 1) };
        }

        /// <summary>
        /// Spanning a crossbow (`shot.span`) by a man who pulls `pull` N: whether he can bring the prod's draw to the nut at all (`canSpan`), and the
        /// seconds his reload takes (`reloadSeconds`). JS `crossbowSpan`.
        /// </summary>
        public static CrossbowSpanResult CrossbowSpan(HandlingTable h, IHandlingShot shot, double pull)
        {
            IHandlingSpan span = shot.Span;
            // (The method's lift and advantage are the same for him and the reference man: the pace is their pulls'.)
            double pace = Js.Max(h.SpanQuickest, h.ReferencePullN / Js.Max(1e-6, pull));
            return new CrossbowSpanResult { CanSpan = pull * span.Lift * span.Advantage >= span.DrawN, ReloadSeconds = shot.ReloadSeconds * (1 - span.Share + span.Share * pace) };
        }
    }
}
