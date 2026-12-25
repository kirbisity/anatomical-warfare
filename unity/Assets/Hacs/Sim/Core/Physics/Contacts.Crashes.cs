// src/physics.js:8754-9154 (slice C7.4a): crashes, bodies meeting. Two bodies meeting (a man's trunk or head against another's,
// a horse's barrel, neck or head against a man or another horse) are two effective masses at a closing speed, whatever they
// are (WORLD.crash). Each part brings what is braced behind it standing, as a blow's struck part does, and the whole of the body
// as far as the body is going into the contact. The impulse is the reduced mass times the closing speed (and the rebound), the
// energy taken up half the reduced mass times the speed squared; each is hurt as a blow hurts, by the speed change the impulse
// gives its own part, through his armour. The same exchange between the bodies' whole masses moves them.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>physics.js:8813 fighterParty's (and :9056 shieldParty's) `{ local, whole, velocity, supported }`: what a part brings to a crash.</summary>
    public sealed class CrashParty
    {
        public double Local;
        public double Whole;
        public double[] Velocity;
        public bool Supported;
    }

    /// <summary>physics.js:8827 crashBetween's `{ massFirst, massSecond, reduced, impulse, energy, motion }`.</summary>
    public sealed class Crash
    {
        public double MassFirst;
        public double MassSecond;
        public double Reduced;
        public double Impulse;
        public double Energy;
        public double Motion;
    }

    /// <summary>crashHarm's `by`: the striking side's surface `{ body, key, soft }` (crashGive; `body` null for a part that is no man's).</summary>
    public sealed class CrashStriker
    {
        public BodyModel Body;
        public string Key;
        /// <summary>Undefined (null): crashGive's default, a trunk is soft.</summary>
        public bool? Soft;
    }

    public static partial class Contacts
    {
        /// <summary>Math.SQRT1_2.</summary>
        private const double Sqrt1_2 = 0.7071067811865476;

        /// <summary>physics.js:8769 wholeVelocity: a body's velocity as a whole (the mean of its particles, weighted by their masses).</summary>
        public static double[] WholeVelocity(Fighter fighter)
        {
            var sum = new double[] { 0, 0, 0 };
            double total = 0;
            double[] masses = fighter.Body.Masses;
            for (int index = 0; index < masses.Length; index += 1)
            {
                double kg = masses[index];
                for (int axis = 0; axis < 3; axis += 1) sum[axis] += fighter.V[index * 3 + axis] * kg;
                total += kg;
            }
            return V3.Scale(sum, 1 / total);
        }

        /// <summary>physics.js:8780 crashOf: the impulse (N·s) and the energy (J) a meeting of masses `a` and `b` (kg) at `closing` (m/s) takes up.</summary>
        public static (double Reduced, double Impulse, double Energy) CrashOf(Config config, double a, double b, double closing, double? restitution = null)
        {
            double bounce = restitution ?? config.World.Crash.Restitution;
            double reduced = (a * b) / (a + b);
            return (reduced, reduced * closing * (1 + bounce), 0.5 * reduced * closing * closing);
        }

        /// <summary>
        /// physics.js:8791 crashMass: the mass (kg) a part brings to a crash: `local`, what is braced behind it standing, and as far
        /// as the rest of the body goes into the contact (its speed towards it, against the closing speed) up to `whole`. A body
        /// lying on the ground (`supported`) has the ground behind every part of it.
        /// </summary>
        public static double CrashMass(double local, double whole, double intoSpeed, double closing, bool supported = false)
        {
            double into = supported ? 1 : closing > 1e-6 ? Js.Max(0, Js.Min(1, intoSpeed / closing)) : 0;
            return local + into * Js.Max(0, whole - local);
        }

        /// <summary>
        /// physics.js:8801 lyingOnFloor: whether a part of a man down is lying on the floor, the ground behind it: his head, or his
        /// trunk from hips to shoulders, within `crash.lying` m of resting on it. A man still on his way down has nothing behind
        /// him but his own weight.
        /// </summary>
        public static bool LyingOnFloor(Config config, MemoTables memo, Fighter fighter, string key)
        {
            if (fighter.State == "up") return false;
            int count = key == "head" ? 1 : TrunkParticleCount;
            for (int k = 0; k < count; k += 1)
            {
                int index = key == "head" ? P.Head : TrunkParticle(k);
                double x = fighter.X[index * 3];
                double y = fighter.X[index * 3 + 1];
                double z = fighter.X[index * 3 + 2];
                if (!(y - GroundContact.FloorUnder(config, fighter.Arena, z, x, y, memo) < fighter.Radius[index] + config.World.Crash.Lying)) return false;
            }
            return true;
        }

        /// <summary>physics.js:8811 fighterParty: what a part (trunk, head, a limb) of a fighter brings to a crash: its standing mass, his whole, his motion.</summary>
        public static CrashParty FighterParty(Config config, MemoTables memo, Fighter fighter, string key, bool onBone = false)
        {
            double kg = fighter.Mount != null ? Mounted.SeatMass(config, fighter) : N(fighter.Body.MassKg);
            double local = StruckMassOf(fighter, key, false);
            // (A head is on a neck. Against bone (`onBone`: another head), a contact of some milliseconds, it brings its own mass, what of
            // the neck and the body goes with it already in that (HeadEffectiveMass): the body running behind it does not come through the
            // neck in that time. Viano and Pellman 2005, helmet to helmet: only a striker with his head down and the blow lined up through
            // neck and trunk brought more, 1.67 times the struck head's; head up, the trunk's load is not in it. Against a trunk, which
            // gives over several times as long (crashGive), the body comes with it, as it does behind a trunk; and so for a man who takes it
            // on his shoulder: CrashBodies, his head's contact his trunk's.)
            return new CrashParty { Local = local, Whole = key == "head" && onBone ? local : config.World.Balance.MassShare * kg, Velocity = WholeVelocity(fighter), Supported = LyingOnFloor(config, memo, fighter, key) };
        }

        /// <summary>
        /// physics.js:8823 crashBetween: two parties meeting at `closing` m/s, `toward` the unit vector from the first to the second:
        /// the mass each brings, the impulse and energy of the crash, and the impulse between their whole masses that moves them
        /// (`motion`, with `bounce`: two men push each other with the engine's usual knockback, WORLD.transferRestitution).
        /// </summary>
        public static Crash CrashBetween(Config config, CrashParty first, CrashParty second, double[] toward, double closing, double? bounce = null)
        {
            double massFirst = CrashMass(first.Local, first.Whole, Into(first, toward), closing, first.Supported);
            double massSecond = CrashMass(second.Local, second.Whole, Into(second, V3.Scale(toward, -1)), closing, second.Supported);
            (double reduced, double impulse, double energy) = CrashOf(config, massFirst, massSecond, closing);
            return new Crash { MassFirst = massFirst, MassSecond = massSecond, Reduced = reduced, Impulse = impulse, Energy = energy, Motion = CrashOf(config, first.Whole, second.Whole, closing, bounce ?? config.World.Crash.Restitution).Impulse };
        }

        // physics.js:8824 `into`.
        private static double Into(CrashParty party, double[] direction) => Js.Max(0, V3.Dot(party.Velocity, direction));

        /// <summary>
        /// physics.js:8843 crashHarm: a crash's toll on one fighter's part `key`: the speed change the impulse gives the part, through
        /// his armour, as a blow's. `source` is the fighter who did it, if any, `hard` how much worse the other's hard armour makes
        /// it. Tissue takes a shove unharmed: the energy of the closing speed beyond `crash.tolerance` is what hurts. `braced`: he
        /// went into it ready (crashBraced), so it does not take his wind. `by`: the striking side's surface (crashGive; by default
        /// a trunk as his own), `face` its radius (m; none, a broad one). `reduced` (kg): the two masses' reduced mass in this crash
        /// (by default the impulse's, over the closing speed and its rebound). Returns the event, or null (none).
        /// </summary>
        public static SimEvent CrashHarm(World world, Fighter victim, string key, double impulse, double mass, double closing, double energy, double[] at, double[] normal,
            Fighter source = null, double hard = 1, bool braced = false, CrashStriker by = null, double? face = null, double? reduced = null)
        {
            CfgWorld cfg = W(world);
            double whole = impulse;
            double all = energy;
            double tolerance = cfg.Crash.Tolerance;
            if (victim.State == "out" || closing <= tolerance) return null;
            double beyond = 1 - JsMath.Pow(tolerance / closing, 2);
            // Met ready (`braced`: moving into it, facing it), it is taken on the shoulder and forearms, drawn out (WORLD.crash.ready).
            CfgWorldCrashReady ready = braced ? cfg.Crash.Ready : null;
            double taken = whole * JsMath.Sqrt(beyond) * (ready != null ? ready.Share : 1);
            double felt = all * beyond * (ready != null ? ready.Share : 1);
            BodyModel body = victim.Body;
            // (Drawn out by what gives on both sides of the contact: crashSeconds.)
            double meeting = reduced ?? whole / (closing * (1 + cfg.Crash.Restitution));
            BodyModel strikerBody = by != null ? by.Body : body;
            string strikerKey = by != null ? by.Key : "trunk";
            bool? strikerSoft = by != null ? by.Soft : null;
            double seconds = JsMath.Hypot(CrashGive(world, body, key, meeting), CrashGive(world, strikerBody, strikerKey, meeting, strikerSoft));
            double peakForce = ((System.Math.PI / 2) * taken) / (seconds * (ready != null ? ready.Stretch : 1));
            double harm = (1 - (Arms.ProtectionAt(world.Tables, body.Gear, key).Blunt ?? 0)) * hard;
            var simEvent = new SimEvent { Time = world.Time, Kind = "crash", Attacker = source?.Id, Defender = victim.Id, Target = JsValue.Of(key), Speed = closing, Impulse = taken, Energy = felt, Force = peakForce, HeadDeltaV = 0, Effects = new List<string>(), Point = at, Normal = normal, Harm = harm };
            if (source != null) victim.LastHitBy = source.Id;
            // (The head's speed change is the impulse over the mass behind it in this crash, not over its own: a head carried by a charging body is not whipped.)
            double turn = key == "head" ? (cfg.Crash.Rotation * N(body.HeadEffectiveMass)) / mass : cfg.Crash.Rotation;
            BluntConsequences(world, source, victim, key, false, simEvent, taken, mass, peakForce, harm, blocked: false, rotation: turn, side: "r", push: true, braced: braced, face: face);
            world.Events.Add(simEvent);
            return simEvent;
        }

        /// <summary>
        /// physics.js:8878 crashGive: how long one side of a crash gives (s), its part `key` of `body` (none: a part that is no man's),
        /// in a crash of `reduced` kg reduced mass. A trunk (`soft`) springs in over a few centimetres: WORLD.crash.contactSeconds is
        /// two trunks meeting, each giving half the compliance. A part with its bone under the skin is a spring: its contact longer as
        /// the root of the mass it has to stop, from the bare cross's (`boneMass`). Either drawn out by the flesh over it on this body.
        /// </summary>
        public static double CrashGive(World world, BodyModel body, string key, double reduced, bool? soft = null)
        {
            CfgWorld cfg = W(world);
            CfgWorldCrash spec = cfg.Crash;
            bool isSoft = soft ?? key == "trunk";
            double own = isSoft ? spec.ContactSeconds : cfg.Fists.Bare.ContactSeconds * JsMath.Sqrt(Js.Max(1e-3, reduced) / spec.BoneMass);
            return own * Sqrt1_2 * (body != null ? Blunt.BluntPart(world, body, key).Stretch : 1);
        }

        /// <summary>physics.js:8885 crashHardness: how much worse a crash is for what runs into hard armour (a blunt protection of `blunt`, 0..1): 1 plus `crash.hard` per unit of it.</summary>
        public static double CrashHardness(Config config, double? blunt) => 1 + config.World.Crash.Hard * (blunt ?? 0);

        /// <summary>physics.js:8890 partVelocity: the velocity of a fighter's trunk or head.</summary>
        private static double[] PartVelocity(Fighter fighter, string key)
        {
            if (key == "head") return Fighters.Point(fighter.V, P.Head);
            double kg = 0;
            for (int k = 0; k < TrunkParticleCount; k += 1) kg = kg + fighter.Body.Masses[TrunkParticle(k)];
            // (V3.Add(sum, V3.Scale(Point(V, index), mass)) per particle as numbers, from 0, in the same order.)
            double sx = 0, sy = 0, sz = 0;
            double[] v = fighter.V;
            for (int k = 0; k < TrunkParticleCount; k += 1)
            {
                int index = TrunkParticle(k);
                double mass = fighter.Body.Masses[index];
                sx = sx + v[index * 3] * mass;
                sy = sy + v[index * 3 + 1] * mass;
                sz = sz + v[index * 3 + 2] * mass;
            }
            double over = 1 / kg;
            return new[] { sx * over, sy * over, sz * over };
        }

        /// <summary>
        /// physics.js:8902 crashVelocity: a part's velocity as the crashes already met this substep leave it: its own, and the speed
        /// change each crash queued for the body (pushCrash). The crashes of one substep are taken one after another, each from where
        /// the last left the bodies, so a man running into three at once shares his momentum among them.
        /// </summary>
        private static double[] CrashVelocity(Fighter fighter, string key)
        {
            double[] own = PartVelocity(fighter, key);
            return fighter.CrashDv != null ? V3.Add(own, fighter.CrashDv) : own;
        }

        /// <summary>physics.js:8908 pushCrash: a crash's momentum for a body, queued for the end of the substep (deliverImpulse), and its speed change counted at once for the next crash (crashVelocity).</summary>
        public static void PushCrash(World world, Impulse impulse)
        {
            Fighter fighter = impulse.Fighter;
            world.PendingImpulses.Add(impulse);
            double kg = W(world).Balance.MassShare * (fighter.Mount != null ? Mounted.SeatMass(world.Tables.Config, fighter) : N(fighter.Body.MassKg));
            if (fighter.CrashDv == null)
            {
                fighter.CrashDv = new double[] { 0, 0, 0 };
                if (world.CrashQueued == null) { world.CrashQueued = new List<Fighter>(); }
                world.CrashQueued.Add(fighter);
            }
            for (int axis = 0; axis < 3; axis += 1) fighter.CrashDv[axis] += (impulse.Direction[axis] * impulse.ImpulseValue) / kg;
        }

        /// <summary>
        /// physics.js:8929 groundBrace: the speed change (m/s) a man standing can hold against a body crash pushing him along
        /// `direction` with his feet, beyond what his mass takes (WORLD.crash.brace), for as long as the crash is shoving him
        /// (`seconds`; on a set shield, `shieldSeconds`). Met front-on he leans into it; from the side or behind only `sideOn` of
        /// that. Nothing in his feet to brace with off them, in the saddle, running or in a blow; already knocked moving, the less;
        /// soft footing grips less.
        /// </summary>
        public static double GroundBrace(World world, Fighter fighter, double[] direction, bool set = false)
        {
            CfgWorld cfg = W(world);
            if (fighter.State != "up" || fighter.Mount != null || fighter.Air == true || fighter.Jump != null || fighter.Crawling == true || fighter.Rush != null) return 0;
            if (fighter.Feet.L.Lifted == true || fighter.Feet.R.Lifted == true || Feet.Striding(world.Tables.Config, fighter)) return 0;
            if (fighter.Punch != null && fighter.Punch.T <= N(fighter.Punch.Spec.ExtendUntil)) return 0;
            CfgWorldCrashBrace spec = cfg.Crash.Brace;
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double front = Js.Max(0, -(facing[0] * direction[0] + facing[2] * direction[2]));
            double lean = spec.SideOn + (1 - spec.SideOn) * front;
            double spent = Js.Max(0, 1 - JsMath.Hypot(fighter.Knock[0], fighter.Knock[2]) / cfg.Balance.Speed);
            // On a slope his grip holds his own weight's pull along it too: a shove down the hill is held the less (physics/press.js slopeHold).
            double level = JsMath.Hypot(direction[0], direction[2]);
            double slope = level > 1e-6 ? Press.SlopeHold(world.Tables.Config, fighter, direction[0] / level, direction[2] / level) : 1;
            // (Set for horse, the lunge's long base and bent front knee give under it over longer: WORLD.mount.setPoint `hold`.)
            double seconds = Js.Max(set ? spec.ShieldSeconds : spec.Seconds, fighter.Brace != null && fighter.Brace.Set ? cfg.Mount.SetPoint.Hold : 0);
            return spec.Grip * (fighter.Mired != null ? fighter.Mired.Footing : 1) * cfg.Gravity * seconds * lean * spent * slope;
        }

        /// <summary>
        /// physics.js:8952 braceAgainstCharge: what a man standing holds against a charge (m/s): his brace (groundBrace) less the
        /// charger's drive, his feet on the same ground driving him on with the same grip on his own weight, by the ratio of their weights.
        /// </summary>
        private static double BraceAgainstCharge(World world, Fighter fighter, double[] direction, Fighter charger)
        {
            CfgWorld cfg = W(world);
            CfgWorldCrashBrace spec = cfg.Crash.Brace;
            // (Down a slope his weight's pull along it drives him on with his feet, sin θ of it: up one, it holds him back.)
            double level = JsMath.Hypot(direction[0], direction[2]);
            double fallen = level > 1e-6 ? Press.SlopeFall(charger, direction[0] / level, direction[2] / level) : 0;
            double drive = (spec.Grip * (charger.Mired != null ? charger.Mired.Footing : 1) + fallen) * cfg.Gravity * spec.Seconds * (N(charger.Body.MassKg) / N(fighter.Body.MassKg));
            return Js.Max(0, GroundBrace(world, fighter, direction) - drive);
        }

        /// <summary>physics.js:8962 speedInto: how fast a fighter's part (trunk or head) is going into a contact that pushes him along `direction` (m/s; none standing or backing off).</summary>
        private static double SpeedInto(Fighter fighter, string part, double[] direction) => Js.Max(0, -V3.Dot(PartVelocity(fighter, part), direction));

        /// <summary>
        /// physics.js:8973 crashBraced: whether a man meets a crash ready for it: on his feet, going into it himself (his part carries
        /// at least half the closing speed towards the other) with the other in front of him.
        /// </summary>
        public static bool CrashBraced(Fighter fighter, string part, double[] direction, double closing, Fighter other)
        {
            if (fighter.State != "up" || SpeedInto(fighter, part, direction) < 0.5 * closing) return false;
            double[] facing = Yaw.Rotate(new double[] { 1, 0, 0 }, fighter.Yaw);
            double[] from = V3.Sub(Fighters.Point(other.X, P.Pelvis), Fighters.Point(fighter.X, P.Pelvis));
            return facing[0] * from[0] + facing[2] * from[2] > 0;
        }

        // physics.js:8993 `leads`: a charge not yet landed.
        private static bool Leads(Fighter fighter) => fighter.Rush != null && !fighter.Rush.Hit;

        /// <summary>
        /// physics.js:8991 crashBodies: two fighters' parts (trunk or head) meeting, `normal` pointing from the second to the first:
        /// the general crash. Both are hurt by it. A man charging (`rush`) leads with his head and shoulders; the charge lands when the
        /// trunks meet (the push). Two men that only run into each other are hurt, and their trunks hand over momentum as a charge's
        /// do. A pair is one meeting every `crash.cooldown` s.
        /// </summary>
        private static void CrashBodies(World world, Fighter first, Fighter second, string partFirst, string partSecond, double[] normal)
        {
            CfgWorld cfg = W(world);
            CfgWorldCrash spec = cfg.Crash;
            Fighter leading = partFirst == "head" && partSecond == "trunk" && Leads(first) ? first : partSecond == "head" && partFirst == "trunk" && Leads(second) ? second : null;
            // (And a man on his feet who sees the other coming takes him on the shoulder, his head turned out of it: OnTheShoulder.)
            string firstKey = leading == first || (partFirst == "head" && OnTheShoulder(world, first, second)) ? "trunk" : partFirst;
            string secondKey = leading == second || (partSecond == "head" && OnTheShoulder(world, second, first)) ? "trunk" : partSecond;
            bool bodies = firstKey == "trunk" && secondKey == "trunk";
            Fighter charger = leading ?? (bodies ? (Leads(first) ? first : Leads(second) ? second : null) : null);
            // Normal points from second to first; closing speed is how fast they meet (as each is moving after the crashes
            // already taken this substep: crashVelocity).
            double closing = V3.Dot(V3.Sub(CrashVelocity(second, secondKey), CrashVelocity(first, firstKey)), normal);
            // (A head whips about on its neck: only a head that is really driven into another body is a crash.)
            if (closing < (bodies ? spec.From : spec.FromHead) || (leading != null && leading.Rush.Struck != null && leading.Rush.Struck.Contains((leading == first ? second : first).Id))) return;
            string key = world.Engine.Ai.Scratch.IdTexts.Of(Js.Min(first.Id, second.Id)) + ":" + world.Engine.Ai.Scratch.IdTexts.Of(Js.Max(first.Id, second.Id)) + ":" + firstKey + secondKey;
            if (world.Bumps == null) { world.Bumps = new OrderedMap<string, double>(); }
            if (charger == null && world.Time - (world.Bumps.TryGetValue(key, out double last) ? last : double.NegativeInfinity) < spec.Cooldown) return;
            world.Bumps[key] = world.Time;
            bool pushing = charger != null && leading == null;
            if (pushing)
            {
                charger.Rush.Hit = true;
                charger.Rush.T = Js.Max(charger.Rush.T, charger.Rush.Duration - 0.15);
            }
            Crash crash = CrashBetween(world.Tables.Config, FighterParty(world.Tables.Config, world.Memo, first, firstKey, secondKey == "head"), FighterParty(world.Tables.Config, world.Memo, second, secondKey, firstKey == "head"), V3.Scale(normal, -1), closing, cfg.TransferRestitution);
            Fighter struck = charger == first ? second : first;
            double[] at = Fighters.Point(struck.X, P.Neck);
            if (pushing)
            {
                // The charger goes in braced by his own run; the man he hits by what his feet can hold against the ground, less the
                // charger's own drive (braceAgainstCharge).
                PushCrash(world, new Impulse { Fighter = first, Shares = Everywhere(firstKey), Direction = normal, ImpulseValue = crash.Motion, Braced = ChargeBraced(world, charger, first, firstKey, normal) });
                double[] back = V3.Scale(normal, -1);
                PushCrash(world, new Impulse { Fighter = second, Shares = Everywhere(secondKey), Direction = back, ImpulseValue = crash.Motion, Braced = ChargeBraced(world, charger, second, secondKey, V3.Scale(normal, -1)) });
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "collision", Attacker = charger.Id, Defender = struck.Id, Punch = "rush", Target = JsValue.Of("trunk"), Speed = closing, Impulse = crash.Impulse, Energy = crash.Energy, Force = 0, HeadDeltaV = 0, Effects = new List<string>(), Point = at, Normal = normal });
            }
            else if (charger == null)
            {
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "bump", Attacker = first.Id, Defender = second.Id, Speed = closing, Impulse = crash.Impulse, Energy = crash.Energy, Effects = new List<string>() });
                if (bodies)
                {
                    List<double[]> trunk = TrunkShares();
                    PushCrash(world, new Impulse { Fighter = first, Shares = trunk, Direction = normal, ImpulseValue = crash.Motion, Braced = SpeedInto(first, "trunk", normal) + GroundBrace(world, first, normal) });
                    double[] back = V3.Scale(normal, -1);
                    PushCrash(world, new Impulse { Fighter = second, Shares = trunk, Direction = back, ImpulseValue = crash.Motion, Braced = SpeedInto(second, "trunk", V3.Scale(normal, -1)) + GroundBrace(world, second, V3.Scale(normal, -1)) });
                }
            }
            // Heard: the bodies meeting, on the one run into (the charger's, or of two that ran together, the first).
            if ((world.Ear != null))
            {
                Fighter other = struck == first ? second : first;
                string struckKey = struck == first ? firstKey : secondKey;
                double[] into = struck == first ? normal : V3.Scale(normal, -1);
                SoundLog.SoundHit(world, struck, other, struckKey, at, crash.Energy, crash.Impulse, "body", null, CrashBraced(struck, struckKey, into, closing, other), 0);
            }
            // The harm at the first touch on each man (a charge that has hurt a man at its head and shoulders does not hurt him again
            // when the trunks meet; a second man it meets in the same rush is hurt all the same).
            if (charger != null)
            {
                if (charger.Rush.Struck == null) charger.Rush.Struck = new OrderedSet<double>();
                if (charger.Rush.Struck.Contains(struck.Id)) return;
                charger.Rush.Struck.Add(struck.Id);
            }
            // (Each against what of the other met him: a chest gives, a head is bone: crashGive.)
            Harmed(world, crash, closing, at, first, firstKey, crash.MassFirst, normal, second, secondKey);
            Harmed(world, crash, closing, at, second, secondKey, crash.MassSecond, V3.Scale(normal, -1), first, firstKey);
        }

        /// <summary>
        /// Whether a man keeps his head out of a meeting of bodies: on his feet, his wits about him, the other where he sees him (not
        /// blindside, as a blow's is told: GroundContact.Blindside, his helm's sight in it). He turns his head aside and meets it with his
        /// shoulder, so where his head would have met the other it is his trunk that does, as a charger's. Unseen, dazed or falling, his
        /// head is where it is and takes it.
        /// </summary>
        public static bool OnTheShoulder(World world, Fighter fighter, Fighter other) =>
            fighter.State == "up" && Knocks.DazedShare(fighter) <= 0 && !GroundContact.Blindside(world.Tables, fighter, other);

        // physics.js:9017 `everywhere`: the particles a crash on a part moves.
        private static List<double[]> Everywhere(string part) => part == "head" ? new List<double[]> { new double[] { P.Head, 1 } } : TrunkShares();

        // physics.js:9020 `braced`: the charger by his own run, the man he hits by braceAgainstCharge.
        private static double ChargeBraced(World world, Fighter charger, Fighter fighter, string part, double[] direction) =>
            fighter == charger ? Js.Max(0, V3.Dot(PartVelocity(fighter, part), V3.Scale(direction, -1))) : BraceAgainstCharge(world, fighter, direction, charger);

        // physics.js:9047 `harmed`.
        private static void Harmed(World world, Crash crash, double closing, double[] at, Fighter victim, string part, double mass, double[] direction, Fighter source, string by) =>
            CrashHarm(world, victim, part, crash.Impulse, mass, closing, crash.Energy, at, direction, source: source, hard: CrashHardness(world.Tables.Config, source.Body.Gear.Protection.Blunt),
                // (Ready, it is taken on the shoulder and forearms: not a contact that is his head's own, where both heads feel the one force.)
                braced: part != "head" && CrashBraced(victim, part, direction, closing, source), by: new CrashStriker { Body = source.Body, Key = by });

        /// <summary>physics.js:9053 shieldParty: what a man's shield brings to a crash: the board, his arm behind it and part of him braced against it.</summary>
        public static CrashParty ShieldParty(Config config, Fighter bearer)
        {
            BodyModel body = bearer.Body;
            double braced = bearer.Shield.Spec.Mass + body.Segments["lForearm"].Mass + body.Segments["lUpperArm"].Mass + N(body.MassKg) * 0.3;
            return new CrashParty { Local = braced, Whole = config.World.Balance.MassShare * (bearer.Mount != null ? Mounted.SeatMass(config, bearer) : N(body.MassKg)), Velocity = WholeVelocity(bearer), Supported = false };
        }

        /// <summary>
        /// physics.js:9065 shieldHarm: what a crash into a man's shield did to him: the shield arm takes the blow (blocked harm to the
        /// forearm, a share of it through to the chest, the arm giving if the moment is more than it holds, the shield wrenched from
        /// his hand if it strains past what its grip bears). `normal` points out from the shield towards what struck it.
        /// </summary>
        public static void ShieldHarm(World world, Fighter bearer, Crash crash, double closing, double[] at, double[] normal, double offCentre, Fighter source)
        {
            CfgWorld cfg = W(world);
            BodyModel body = bearer.Body;
            Shield shield = bearer.Shield;
            ShieldArmTakes(world, bearer, crash.Impulse, crash.MassSecond);
            SimEvent simEvent = CrashHarm(world, bearer, "trunk", crash.Impulse, crash.MassSecond, closing, crash.Energy, at, normal, source: source, hard: cfg.BlockedDamageShare) ?? new SimEvent { Effects = new List<string>() };
            simEvent.Effects.Add("taken on the shield");
            Wounding.ShieldArmGives(world, bearer, at, V3.Scale(normal, -1), crash.Impulse, simEvent);
            double hold = cfg.Shield.Wrench * shield.Spec.Hold * (body.MotorForce[P.LHand] / cfg.Recoil.Reference);
            shield.Strain = (shield.Strain ?? 0) + (crash.Impulse * (1 + offCentre)) / hold;
            double armHarm = shield.Spec.ArmHarm;
            if (shield.Strain >= 1) Arms.DropShield(world, bearer, "wrenched", V3.Scale(normal, (-crash.Impulse * 0.3) / shield.Spec.Mass));
            ShieldArmBreaks(world, bearer, crash.Impulse, armHarm, cfg.Crash.ContactSeconds, simEvent);
        }

        /// <summary>physics.js:9080 shieldArmTakes: the shield arm's bruise from a blow on the board (its `armHarm` share of the speed change), by the arm it is on this body.</summary>
        internal static void ShieldArmTakes(World world, Fighter bearer, double impulse, double braced) =>
            Wounding.AddDamage(world.Tables, bearer, "lForearm", (impulse / braced) * bearer.Shield.Spec.ArmHarm * Blunt.BluntPart(world, bearer.Body, "lForearm").Toll, true);

        /// <summary>
        /// physics.js:9089 shieldArmBreaks: the forearm behind a shield broken by a blow on the board: the arm bears `armHarm` of its
        /// peak force (the impulse over `seconds` of contact, through the arm's own flesh and what it wears); past what this body's
        /// forearm bears (body.fracture), it breaks, and the shield falls from it.
        /// </summary>
        internal static void ShieldArmBreaks(World world, Fighter bearer, double impulse, double armHarm, double seconds, SimEvent simEvent)
        {
            BodyModel body = bearer.Body;
            if (bearer.Broken.Contains("lElbow") || !Truthy(body.Fracture.Forearm)) return;
            double load = (((System.Math.PI / 2) * impulse) / (seconds * Blunt.BluntPart(world, body, "lForearm").Stretch)) * armHarm * (1 - (Arms.ProtectionAt(world.Tables, body.Gear, "lForearm").Blunt ?? 0));
            if (load <= body.Fracture.Forearm) return;
            Solver.BreakJoint(world, bearer, "lElbow", "lForearm");
            simEvent.Effects.Add("shield arm broken");
        }

        /// <summary>
        /// physics.js:9106 crashIntoShield: a man's trunk against another's shield, which is what a body running into him meets first:
        /// if it is running into it (`crash.from`), the board stops it and it is a crash with the shield arm and the man braced behind
        /// it (shieldHarm); a charge is driven into the board and spent there. The momentum the bearer takes goes to him through the
        /// shield arm.
        /// </summary>
        private static void CrashIntoShield(World world, Fighter mover, Fighter bearer)
        {
            CfgWorld cfg = W(world);
            if (bearer.Shield == null || bearer.State == "out") return;
            // Level mode: a man left lying is no one charging a shield (stooping over a body to loot it must not knock the shield off).
            if ((world.Stage != null) && mover.State == "out") return;
            ShieldDisc disc = WeaponPose.ShieldDisc(world.Tables, bearer, world.Engine.Physics.Vec);
            double trunkRadius = mover.Body.Segments["trunk"].SkinRadius;
            // A trunk proved clear of the board (a bound from these very positions, no side effect either way): ShieldContact would be null.
            if (Weapons.ShieldClear(mover.X, P.Pelvis, P.Neck, disc, trunkRadius)) return;
            V3Pool pool = world.Engine.Physics.Vec;
            int poolMark = pool.Mark();
            ShieldContactResult hit = Weapons.ShieldContact(pool.Point(mover.X, P.Pelvis), pool.Point(mover.X, P.Neck), disc, trunkRadius);
            pool.Release(poolMark);
            if (hit == null) return;
            double[] away = Wounding.FlatOf(hit.Away);
            double closing = V3.Dot(V3.Sub(WholeVelocity(bearer), PartVelocity(mover, "trunk")), away);
            if (closing < cfg.Crash.From) return;
            // The board stops him: eased apart along the way out, the heavier giving less.
            double m = N(mover.Body.MassKg);
            double b = N(bearer.Body.MassKg);
            double moverShare = b / (m + b);
            double bearerShare = m / (m + b);
            Board(mover, 1, moverShare, hit.Depth, away);
            Board(bearer, -1, bearerShare, hit.Depth, away);
            bool charging = mover.Rush != null && !mover.Rush.Hit;
            if (world.Bumps == null) { world.Bumps = new OrderedMap<string, double>(); }
            string key = world.Engine.Ai.Scratch.IdTexts.Of(mover.Id) + ":" + world.Engine.Ai.Scratch.IdTexts.Of(bearer.Id) + ":shield";
            if (!charging && world.Time - (world.Bumps.TryGetValue(key, out double last) ? last : double.NegativeInfinity) < cfg.Crash.Cooldown) return;
            // (Measured again as the crashes already met this substep leave the two: crashVelocity.)
            double[] bearerVelocity = bearer.CrashDv != null ? V3.Add(WholeVelocity(bearer), bearer.CrashDv) : WholeVelocity(bearer);
            double met = V3.Dot(V3.Sub(bearerVelocity, CrashVelocity(mover, "trunk")), away);
            if (met < cfg.Crash.From) return;
            world.Bumps[key] = world.Time;
            Crash crash = CrashBetween(world.Tables.Config, FighterParty(world.Tables.Config, world.Memo, mover, "trunk"), ShieldParty(world.Tables.Config, bearer), V3.Scale(away, -1), met, cfg.TransferRestitution);
            if (charging)
            {
                mover.Rush.Hit = true;
                mover.Rush.T = Js.Max(mover.Rush.T, mover.Rush.Duration - 0.15);
                world.Events.Add(new SimEvent { Time = world.Time, Kind = "collision", Attacker = mover.Id, Defender = bearer.Id, Punch = "rush", Target = JsValue.Of("shield"), Speed = met, Impulse = crash.Impulse, Energy = crash.Energy, Force = 0, HeadDeltaV = 0, Effects = new List<string>(), Point = hit.Point, Normal = away });
            }
            // The momentum, a charge's or a man's running into the board alike: the mover checked (braced by his own run), the bearer
            // driven back through his shield arm, held by his feet as he can (groundBrace: the longer, the shield set).
            bool set = (bearer.Defence != null && bearer.Defence.Name == "shieldBlock") || bearer.ShieldPose == "wall";
            PushCrash(world, new Impulse { Fighter = mover, Shares = TrunkShares(), Direction = away, ImpulseValue = crash.Motion, Braced = Js.Max(0, V3.Dot(PartVelocity(mover, "trunk"), V3.Scale(away, -1))) + GroundBrace(world, mover, away) });
            var arm = new List<double[]> { new double[] { P.LHand, 1 }, new double[] { P.LElbow, 0.8 }, new double[] { P.LShoulder, 0.5 }, new double[] { P.Neck, 0.3 }, new double[] { P.Pelvis, 0.2 } };
            double[] back = V3.Scale(away, -1);
            PushCrash(world, new Impulse { Fighter = bearer, Shares = arm, Direction = back, ImpulseValue = crash.Motion, Braced = GroundBrace(world, bearer, V3.Scale(away, -1), set) });
            // Heard: a body against the board.
            if ((world.Ear != null)) SoundLog.SoundHit(world, bearer, mover, "shield", hit.Point, crash.Energy, crash.Impulse, "body", SoundLog.ShieldCovering(bearer.Shield), bearer.Defence != null && bearer.Defence.Name == "shieldBlock", 0);
            CrashHarm(world, mover, "trunk", crash.Impulse, crash.MassFirst, met, crash.Energy, hit.Point, away, source: bearer, braced: CrashBraced(mover, "trunk", away, met, bearer));
            ShieldHarm(world, bearer, crash, met, hit.Point, away, V3.Length(V3.Sub(hit.Point, disc.Centre)) / N(disc.Radius), mover);
        }

        // physics.js:9119-9129, one of the two: every particle (and the root) moved along the way out, as a placement.
        private static void Board(Fighter fighter, double sign, double share, double depth, double[] away)
        {
            double move = Js.Min(depth, 0.05) * share * sign;
            for (int index = 0; index < fighter.X.Length / 3; index += 1)
            {
                for (int axis = 0; axis < 3; axis += 2) // `for (const axis of [0, 2])`
                {
                    fighter.X[index * 3 + axis] += away[axis] * move;
                    fighter.Prev[index * 3 + axis] += away[axis] * move;
                }
            }
            fighter.Root[0] += away[0] * move;
            fighter.Root[1] += away[2] * move;
        }
    }
}
