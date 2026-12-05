// src/physics/jump.js (slice C3b): a jump, as a body jumps, and the landing after it (WORLD.jump). Pure but for its cache on the fighter
// (`fighter.jumpBody`, a fighter field: IJumpFighter.JumpBody). No module state in the source (G is a constant). Body and fighter fields are
// read through the IJumpBody and IJumpFighter seams; a field the source reads as undefined is null.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>The body fields jump.js reads (body.js buildBody's).</summary>
    // SEAM (C6b.3): body.js's BodyModel implements this.
    public interface IJumpBody
    {
        /// <summary>`body.muscleForce`: null where undefined (then `motorForce` is read).</summary>
        double[] MuscleForce { get; }
        double[] MotorForce { get; }
        double[] Masses { get; }
        double[] TopSpeed { get; }
        /// <summary>`body.lengths.thigh`.</summary>
        double Thigh { get; }
        /// <summary>`body.lengths.shank`.</summary>
        double Shank { get; }
        /// <summary>`body.joints` (aging.js): null where undefined.</summary>
        double? Joints { get; }
        /// <summary>`body.gear?.foot`: null where he has no gear or it no `foot`.</summary>
        double? GearFoot { get; }
        /// <summary>`body.aerobic`: null where undefined.</summary>
        double? Aerobic { get; }
        /// <summary>`body.boneDensity`: null where undefined.</summary>
        double? BoneDensity { get; }
    }

    /// <summary>The wading that holds a man (levelmode/level.js wadeGear): its own `jump` share where it is a number (`typeof === 'number'`), else null.</summary>
    // SEAM (C7.5): the level's wading record implements this.
    public interface IJumpWading
    {
        double? Jump { get; }
    }

    /// <summary>The fighter fields jump.js reads and writes (JS names in PascalCase). A bool is the field's truth (`if (fighter.x)`).</summary>
    // SEAM (C7.1): the engine's Fighter implements this.
    public interface IJumpFighter
    {
        IJumpBody Body { get; }
        /// <summary>`fighter.jumpBody`: the cache jumpBodyOf keeps (null is undefined). E1 types the engine's field as JumpBodyCache.</summary>
        JumpBodyCache JumpBody { get; set; }
        /// <summary>`fighter.wading`: null where undefined (or any falsy value).</summary>
        IJumpWading Wading { get; }
        string State { get; }
        bool Jump { get; }
        bool Air { get; }
        bool Crawling { get; }
        bool Mount { get; }
        bool Netted { get; }
        bool Pain { get; }
        bool Clinch { get; }
        bool Pin { get; }
        bool Pickup { get; }
        bool Finisher { get; }
        bool Kneel { get; }
        bool Tending { get; }
        bool Punch { get; }
        /// <summary>`fighter.stagger`: null where undefined (`undefined > 0` is false).</summary>
        double? Stagger { get; }
        double? Dazed { get; }
        /// <summary>`fighter.jumpReadyAt`: null where undefined (read as -Infinity).</summary>
        double? JumpReadyAt { get; }
    }

    /// <summary>
    /// What his body gives a jump (jumpBody, jump.js:31): `{ legForce, shortening, legLength, massKg, joints, foot }`; cached on the fighter by
    /// jumpBodyOf as `{ body, ...those }`. `Body` is null in jumpBody's own result (which has no such key).
    /// </summary>
    public sealed class JumpBodyCache
    {
        public IJumpBody Body;
        public double LegForce;
        public double Shortening;
        public double LegLength;
        public double MassKg;
        public double Joints;
        public double Foot;
    }

    /// <summary>jumpOf's result (jump.js:71): `{ v, height, flight, force, push, cost, can }`, a fresh object.</summary>
    public sealed class JumpModel
    {
        public double V;
        public double Height;
        public double Flight;
        public double Force;
        public double Push;
        public double Cost;
        public bool Can;
    }

    /// <summary>jumpLanding's result (jump.js:96-114), its keys in the source's order, a fresh object.</summary>
    public sealed class JumpLandingResult
    {
        public double Speed;
        public double Force;
        public double KN;
        public double Ratio;
        public double Dip;
        public double Seconds;
        public bool Buckle;
        public bool Stumble;
        public bool Fall;
        public double LegDamage;
        public double Bruise;
        public double Fracture;
        public double FractureFrom;
        public double Trunk;
        public double Stamina;
        public double Recover;
    }

    public static class Jump
    {
        /// <summary>jump.js:19 G.</summary>
        public const double G = 9.81;

        /// <summary>jumpBody(body): one leg's force over his weight, the shortening speed, leg length, mass, the joints' spring, the gear's foot.</summary>
        public static JumpBodyCache JumpBody(Config config, IJumpBody body)
        {
            double[] force = body.MuscleForce ?? body.MotorForce;
            double massKg = 0;
            double[] masses = body.Masses;
            for (int i = 0; i < masses.Length; i++) massKg = massKg + masses[i];
            double weight = massKg * G;
            double legForce = (force[P.Pelvis] * 0.5 + force[P.LKnee] + force[P.LFoot] * 0.5) / weight;
            double shortening = Js.Min(body.TopSpeed[P.LFoot], body.TopSpeed[P.RFoot]);
            double legLength = body.Thigh + body.Shank;
            // Worn joints spring less (aging.js), as they step less sharply (WORLD.jointFootwork).
            double jointFootwork = config.World.JointFootwork;
            double joints = jointFootwork + (1 - jointFootwork) * (body.Joints ?? 1);
            return new JumpBodyCache { LegForce = legForce, Shortening = shortening, LegLength = legLength, MassKg = massKg, Joints = joints, Foot = body.GearFoot ?? 1 };
        }

        /// <summary>jumpBodyOf(fighter): his body's jump, cached on the fighter for his body (made again when his body is another object).</summary>
        public static JumpBodyCache JumpBodyOf(Config config, IJumpFighter fighter)
        {
            JumpBodyCache cache = fighter.JumpBody;
            if (cache == null || cache.Body != fighter.Body)
            {
                cache = JumpBody(config, fighter.Body);
                cache.Body = fighter.Body;
                fighter.JumpBody = cache;
            }
            return cache;
        }

        /// <summary>wadeFactor(fighter): how much the water he stands in holds his legs (1: none; null fighter: 1).</summary>
        public static double WadeFactor(Config config, IJumpFighter fighter)
        {
            IJumpWading wading = fighter?.Wading;
            if (wading == null) return 1;
            return wading.Jump.HasValue ? wading.Jump.Value : config.World.Jump.Wade;
        }

        /// <summary>
        /// jumpOf(fighter, { legs = { l: 1, r: 1 }, strength = 1, wade = wadeFactor(fighter) } = {}): the jump he can make now. A null argument is
        /// undefined (its default).
        /// </summary>
        public static JumpModel JumpOf(Config config, IJumpFighter fighter, Sided<double> legs = null, double? strength = null, double? wade = null)
        {
            double legsL = legs != null ? legs.L : 1;
            double legsR = legs != null ? legs.R : 1;
            double strong = strength ?? 1;
            double wadeShare = wade ?? WadeFactor(config, fighter);
            CfgWorldJump spec = config.World.Jump;
            JumpBodyCache body = JumpBodyOf(config, fighter);
            double share = Js.Max(0, (legsL + legsR) / 2) * Js.Max(0, Js.Min(1, strong)) * body.Joints;
            double force = 2 * spec.Force * body.LegForce * share;
            double push = spec.Push * body.LegLength;
            double forceSpeed = JsMath.Sqrt(Js.Max(0, 2 * (force - 1) * G * push));
            double legSpeed = spec.Speed * body.Shortening * JsMath.Sqrt(Js.Max(0, share));
            double v = forceSpeed > 0 && legSpeed > 0 ? (wadeShare * forceSpeed * legSpeed) / JsMath.Hypot(forceSpeed, legSpeed) : 0;
            double height = (v * v) / (2 * G);
            double work = body.MassKg * G * (height + push);
            double cost = (spec.Cost * work) / spec.WorkRef / Js.Max(0.2, fighter.Body.Aerobic ?? 1);
            return new JumpModel { V = v, Height = height, Flight = (2 * v) / G, Force = force, Push = push, Cost = cost, Can = height >= spec.Least };
        }

        /// <summary>
        /// jumpLanding(fighter, speed, { legs = { l: 1, r: 1 }, strength = 1 } = {}): landing on his feet at `speed` m/s (downwards). A null argument
        /// is undefined (its default).
        /// </summary>
        public static JumpLandingResult JumpLanding(Config config, IJumpFighter fighter, double speed, Sided<double> legs = null, double? strength = null)
        {
            double legsL = legs != null ? legs.L : 1;
            double legsR = legs != null ? legs.R : 1;
            double strong = strength ?? 1;
            CfgWorldJumpLand spec = config.World.Jump.Land;
            JumpBodyCache body = JumpBodyOf(config, fighter);
            double share = Js.Max(0.05, (legsL + legsR) / 2) * Js.Max(0.05, Js.Min(1, strong)) * body.Joints;
            // A landing he means: the knees bend (`absorb`) and the hips and ankles fold with them into a crouch (`soft`).
            double bend = (spec.Absorb + spec.Soft) * body.LegLength * (spec.Plate + (1 - spec.Plate) * Js.Min(1, body.Foot));
            double v = Js.Max(0, speed);
            double asked = (v * v) / (2 * G * bend) + 1;
            double given = 2 * config.World.Jump.Force * spec.Eccentric * body.LegForce * share;
            double ratio = (asked / given) * JsMath.Pow(body.MassKg / spec.MassRef, spec.MassExp);
            double over = Js.Max(0, ratio - spec.Buckle);
            // The bones: past `fracture` × his bone density (T-score) a leg may break, surely by `fractureSpan` more of it; under it,
            // a bruise that heals (each leg `bruise` × the ratio past `bruiseFrom`, at most `bruiseMost`).
            double bone = Js.Max(0.35, fighter.Body.BoneDensity ?? 1);
            double fractureFrom = spec.Fracture * bone;
            double fracture = Js.Max(0, Js.Min(1, (ratio - fractureFrom) / (spec.FractureSpan * fractureFrom)));
            double bruise = ratio > spec.BruiseFrom ? Js.Min(spec.BruiseMost, spec.Bruise * (ratio - spec.BruiseFrom)) : 0;
            CfgWorldJumpRecover recover = config.World.Jump.Recover;
            return new JumpLandingResult
            {
                Speed = v,
                Force = asked,
                KN = (asked * body.MassKg * G) / 1000,
                Ratio = ratio,
                Dip = Js.Min(spec.DipMost, 0.35 + 0.25 * Js.Min(ratio, 2.6)) * bend,
                Seconds = spec.Seconds + spec.PerRatio * Js.Min(ratio, 3),
                Buckle = ratio > spec.Buckle,
                Stumble = ratio > spec.Stumble,
                Fall = ratio > spec.Fall,
                LegDamage = bruise + (fracture > 0 ? spec.Broken * fracture : 0),
                Bruise = bruise,
                Fracture = fracture,
                FractureFrom = fractureFrom,
                // Gone over, what the legs did not take reaches the trunk as he goes down (m/s past `trunkFrom` of the ratio).
                Trunk = ratio > spec.Fall ? spec.Trunk * Js.Max(0, ratio - spec.TrunkFrom) : 0,
                Stamina = spec.Cost * Js.Min(over, 3),
                Recover = (recover.Base + recover.PerRatio * Js.Min(ratio, 3)) / Js.Max(0.3, share),
            };
        }

        /// <summary>jumpBlocked(fighter, time): why he cannot jump now (a word), or null.</summary>
        public static string JumpBlocked(IJumpFighter fighter, double time)
        {
            if (fighter == null || fighter.State != "up") return "down";
            if (fighter.Jump) return "air";
            if (fighter.Air) return "air";
            if (fighter.Crawling) return "crawling";
            if (fighter.Mount) return "mounted";
            if (fighter.Netted || fighter.Pain || fighter.Clinch || fighter.Pin || fighter.Pickup || fighter.Finisher || fighter.Kneel || fighter.Tending) return "busy";
            if (fighter.Punch) return "busy";
            if (fighter.Stagger > 0 || fighter.Dazed > 0) return "reeling";
            if (time < (fighter.JumpReadyAt ?? double.NegativeInfinity)) return "recovering";
            return null;
        }
    }
}
