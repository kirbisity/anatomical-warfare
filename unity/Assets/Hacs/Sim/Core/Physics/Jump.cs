// src/physics/jump.js (slice C3b): a jump, as a body jumps, and the landing after it (WORLD.jump). Pure but for its cache on the fighter
// (`fighter.jumpBody`: the engine's JumpBody). No module state in the source (G is a constant). The body is the engine's BodyModel (its
// fields read as they are: muscleForce, motorForce, masses, topSpeed, lengths.thigh/shank, joints, gear.foot, aerobic, boneDensity), since
// the cache holds it and compares it by reference; the fighter's fields are read through IJumpFighter. Undefined is null.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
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
        BodyModel Body { get; }
        /// <summary>`fighter.jumpBody`: the cache jumpBodyOf keeps (null is undefined).</summary>
        JumpBody JumpBody { get; set; }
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
    /// jumpOf's result (jump.js:71): `{ v, height, flight, force, push, cost, can }`, a fresh object. Stored in state as `fighter.jump.model`
    /// (physics.js:4697), which the census never saw typed (Fighter.Jump is a JsValue): C7 types fighter.jump with this.
    /// </summary>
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

    /// <summary>
    /// jumpLanding's result (jump.js:96-114), its keys in the source's order, a fresh object. Stored as `fighter.jump.landing` (physics.js:4963),
    /// not seen by the census either: C7 types it with this.
    /// </summary>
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

    public static partial class Jump
    {
        // jump.js:19 G: G, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        /// <summary>
        /// jumpBody(body): one leg's force over his weight, the shortening speed, leg length, mass, the joints' spring, the gear's foot. The engine's
        /// JumpBody (the kind jumpBodyOf caches) with `Body` null: the source's object has no `body` key, and is never stored without one.
        /// </summary>
        public static JumpBody JumpBody(Config config, BodyModel body)
        {
            double[] force = body.MuscleForce ?? body.MotorForce;
            double massKg = 0;
            double[] masses = body.Masses;
            for (int i = 0; i < masses.Length; i++) massKg = massKg + masses[i];
            double weight = massKg * G;
            double legForce = (force[P.Pelvis] * 0.5 + force[P.LKnee] + force[P.LFoot] * 0.5) / weight;
            double shortening = Js.Min(body.TopSpeed[P.LFoot], body.TopSpeed[P.RFoot]);
            double legLength = body.Lengths.Thigh + body.Lengths.Shank;
            // Worn joints spring less (aging.js), as they step less sharply (WORLD.jointFootwork).
            double jointFootwork = config.World.JointFootwork;
            double joints = jointFootwork + (1 - jointFootwork) * (body.Joints ?? 1);
            return new JumpBody { LegForce = legForce, Shortening = shortening, LegLength = legLength, MassKg = massKg, Joints = joints, Foot = body.Gear?.Foot ?? 1 };
        }

        /// <summary>jumpBodyOf(fighter): his body's jump, `{ body, ...jumpBody(body) }`, cached on the fighter for his body (made again for another body object).</summary>
        public static JumpBody JumpBodyOf(Config config, IJumpFighter fighter)
        {
            JumpBody cache = fighter.JumpBody;
            if (cache == null || cache.Body != fighter.Body)
            {
                JumpBody figures = JumpBody(config, fighter.Body);
                cache = new JumpBody { Body = fighter.Body, LegForce = figures.LegForce, Shortening = figures.Shortening, LegLength = figures.LegLength, MassKg = figures.MassKg, Joints = figures.Joints, Foot = figures.Foot };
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

        // The speed his legs give his body, straightening under it: by their force over the push's length, and by how fast they shorten.
        private static double TakeOff(CfgWorldJump spec, JumpBody body, double share, double wadeShare, out double force, out double push)
        {
            force = 2 * spec.Force * body.LegForce * share;
            push = spec.Push * body.LegLength;
            double forceSpeed = JsMath.Sqrt(Js.Max(0, 2 * (force - 1) * G * push));
            double legSpeed = spec.Speed * body.Shortening * JsMath.Sqrt(Js.Max(0, share));
            return forceSpeed > 0 && legSpeed > 0 ? (wadeShare * forceSpeed * legSpeed) / JsMath.Hypot(forceSpeed, legSpeed) : 0;
        }

        /// <summary>The speed his legs can move his hips at, sound and fresh, on dry ground: the speed his jump leaves the ground by (JumpOf's V), nothing made for it.</summary>
        public static double LegsSpeed(Config config, IJumpFighter fighter)
        {
            return TakeOff(config.World.Jump, JumpBodyOf(config, fighter), JumpBodyOf(config, fighter).Joints, 1, out _, out _);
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
            JumpBody body = JumpBodyOf(config, fighter);
            double share = Js.Max(0, (legsL + legsR) / 2) * Js.Max(0, Js.Min(1, strong)) * body.Joints;
            double v = TakeOff(spec, body, share, wadeShare, out double force, out double push);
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
            JumpBody body = JumpBodyOf(config, fighter);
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
