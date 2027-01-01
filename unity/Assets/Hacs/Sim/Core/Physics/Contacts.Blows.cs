// src/physics.js:9156-9696 (slice C7.4a): a blunt blow landing. Which particles take it, the mass it meets, a limb's blow
// (registerImpact), what it does to the body (bluntConsequences), guards, the measures a weapon's blow shares (brainShare,
// contactStress, blowPeak, shellStretch, poiseOf) and the push it gives (pushBack). The range ends here: :9698 "Blades and
// points" is C7.4b's.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>physics.js:9504 armGuard's `{ through, holds, taken, behind, mass }`: an arm in a blow's way and what it let through.</summary>
    public sealed class ArmGuardResult
    {
        public double Through;
        public double Holds;
        public double Taken;
        /// <summary>What the guard covered: "head", "trunk", or null (nothing of him within an arm's length).</summary>
        public string Behind;
        public double Mass;
    }

    public static partial class Contacts
    {
        /// <summary>physics.js:9157 struckParticles: which of the struck fighter's particles take the blow, and in what share (`[index, share]`).</summary>
        private static List<double[]> StruckParticles(Fighter defender, CapsuleCacheList capsule, Closest closest, double[] contactPoint, bool push)
        {
            if (capsule.Key == "head") return new List<double[]> { new double[] { P.Head, 1 } };
            if (capsule.Key == "trunk")
            {
                // A push moves the whole trunk; a strike, the trunk near where it landed.
                var shares = new List<double[]>(TrunkParticleCount);
                for (int k = 0; k < TrunkParticleCount; k += 1)
                {
                    int index = TrunkParticle(k);
                    double distance = V3.Length(V3.Sub(Fighters.Point(defender.X, index), contactPoint));
                    shares.Add(new double[] { index, push ? 1 : JsMath.Exp(-JsMath.Pow(distance / 0.22, 2)) });
                }
                return shares;
            }
            char side = capsule.Key[0];
            if (OnLeg(capsule.Key)) return new List<double[]> { new double[] { capsule.A, 1 - closest.T }, new double[] { capsule.B, closest.T }, new double[] { side == 'l' ? P.LHip : P.RHip, 0.25 } };
            // A guard is braced against the head and shoulders: a blocked strike is
            // taken by the arm and the trunk behind it, not the forearm alone.
            return new List<double[]> { new double[] { capsule.A, 1 - closest.T }, new double[] { capsule.B, closest.T }, new double[] { side == 'l' ? P.LShoulder : P.RShoulder, 0.8 }, new double[] { P.Neck, 0.5 }, new double[] { P.Pelvis, 0.3 } };
        }

        // `/Thigh|Shank/.test(key)`.
        private static bool OnLeg(string key) => key.Contains("Thigh") || key.Contains("Shank");

        /// <summary>
        /// physics.js:9182 helmetGlance: a blow on a curved helmet that is not square to it skids, and only part of its closing speed
        /// goes in (`share`); and smooth steel lets the sideways part slide, so it twists the head round less (`twist`). Off the
        /// head, or bare-headed, nothing changes.
        /// </summary>
        internal static (double Share, double Twist) HelmetGlance(World world, Fighter defender, CapsuleCacheList capsule, double[] relative, double closing, double? along = null, double[] normal = null)
        {
            double curve = SurfaceCurve(world.Tables, defender, capsule.Key, along, normal);
            if (!(curve > 0)) return (1, 1);
            double speed = V3.Length(relative);
            double square = speed > 1e-6 ? Js.Min(1, Js.Max(0, closing / speed)) : 1;
            double off = curve * (1 - square);
            return (Js.Max(0, 1 - W(world).Helmet.Glance * off), Js.Max(0, 1 - W(world).Helmet.Slide * off));
        }

        /// <summary>physics.js:9192 surfaceCurve: how curved the hard surface a blow meets on this part is: his helmet on the head, a plate breastplate on the trunk.</summary>
        public static double SurfaceCurve(Tables t, Fighter defender, string key, double? along = null, double[] normal = null)
        {
            GearTraits gear = defender.Body.Gear;
            if (key == "head") return gear.Helmet != null ? gear.Helmet.Curve : 0;
            // (A breastplate without a back is curved plate in front only.)
            if (key == "trunk") return gear.Breastplate > 0 && normal != null && Arms.PlateAt(t, gear, key, along, new StruckSide(t, defender, key, normal)) == false ? 0 : gear.Breastplate;
            return 0;
        }

        /// <summary>
        /// The outward normal of what is met on a part, with a breastplate's own swell: the trunk is a straight column here, a globose breast falls away above and below its deepest point.
        /// `along` 0 the pelvis, 1 the neck. The swell's radius: a breast that stands back 6-7 cm at the neckline, 25 cm above its deepest point, is an arc of about 0.5 m (an estimate from
        /// profiles of c. 1400-1480), for the 0.8 `breastplate` those harnesses have; a flatter one more. The normal itself off a breastplate. Written into nothing: a new array where it differs.
        /// </summary>
        public static double[] ArmourNormal(Tables t, Fighter defender, string key, double along, double[] normal, double[] axis)
        {
            if (key != "trunk") return normal;
            double curve = SurfaceCurve(t, defender, key, along, normal);
            if (!(curve > 0)) return normal;
            double length = V3.Length(axis);
            double sine = Js.Max(-0.9, Js.Min(0.9, (along - SwellAt) * length * curve / SwellRadius));
            return V3.Add(V3.Scale(normal, JsMath.Sqrt(1 - sine * sine)), V3.Scale(axis, sine / Js.Max(1e-9, length)));
        }

        private const double SwellAt = 0.45, SwellRadius = 0.4;

        /// <summary>physics.js:9200 glanceShare: of a blow along `dir` meeting a surface of this `curve` with outward `normal`, the share that goes in (the rest skids off).</summary>
        public static double GlanceShare(Config config, double curve, double[] dir, double[] normal)
        {
            if (!(curve > 0)) return 1;
            double square = Js.Min(1, Js.Max(0, -V3.Dot(dir, normal)));
            return Js.Max(0, 1 - config.World.Helmet.Glance * curve * (1 - square));
        }

        /// <summary>
        /// physics.js:9211 neckHeadShare: the head's speed change for each unit of impulse on the neck `t` of the way up it (struckMassOf's
        /// rod: the trunk's mass at its root, the head's at its top): what the rod's push and turn about their common centre give its top end.
        /// </summary>
        private static double NeckHeadShare(BodyModel body, double t)
        {
            double trunk = N(body.MassKg) * 0.35;
            double head = N(body.HeadEffectiveMass);
            double whole = trunk + head;
            double centre = head / whole;
            double inertia = trunk * centre * centre + head * (1 - centre) * (1 - centre);
            return Js.Max(0, 1 / whole + ((t - centre) * (1 - centre)) / inertia);
        }

        /// <summary>physics.js:9220 struckMassOf: the mass a struck part brings to a collision: the part, and what is braced behind it.</summary>
        internal static double StruckMassOf(Fighter defender, CapsuleCacheList capsule, double t = 1) => StruckMassOf(defender, capsule.Key, capsule.Neck == true, t);

        // (fighterParty, and kickLying (physics.js:4268, Feet.cs), ask it of `{ key }`: no neck.)
        internal static double StruckMassOf(Fighter defender, string key, bool neck, double t = 1)
        {
            BodyModel body = defender.Body;
            // (His neck, bladeCapsules: a column between the head and the trunk, met `t` of the way up it. Struck there it moves both,
            // each by how near it is, as a light rod joining two masses: the head's effective mass at its top, the trunk's at its root.)
            if (neck) return 1 / (JsMath.Pow(1 - t, 2) / (N(body.MassKg) * 0.35) + JsMath.Pow(t, 2) / N(body.HeadEffectiveMass));
            if (key == "head") return N(body.HeadEffectiveMass);
            if (key == "trunk") return N(body.MassKg) * 0.35;
            if (OnLeg(key)) return body.Segments[key].Mass + N(body.MassKg) * (key.Contains("Thigh") ? 0.12 : 0.06);
            return body.Segments[key].Mass + body.Segments["trunk"].Mass * 0.25;
        }

        /// <summary>
        /// physics.js:9240 backedMass: the mass a blow meets on a part (`local`), with the floor behind it: a man lying there is caught
        /// between the blow and the ground, and the share of the blow along the vertical is stopped by the floor: the part's mass over
        /// 1 - cos² of the angle, to as much of him as moves as one (WORLD.balance `massShare`). A man up, on his hands and knees, or
        /// still falling has nothing behind him but his weight.
        /// </summary>
        public static double BackedMass(Config config, MemoTables memo, Fighter defender, CapsuleCacheList capsule, double[] normal, double local)
        {
            if (defender.State == "up" || !LyingOnFloor(config, memo, defender, capsule.Key == "head" ? "head" : "trunk")) return local;
            double down = Js.Max(0, normal[1]);
            return Js.Max(local, Js.Min(config.World.Balance.MassShare * N(defender.Body.MassKg), local / Js.Max(1e-6, 1 - down * down)));
        }

        /// <summary>physics.js:9246 registerImpact: a limb's blow (a fist, an elbow, a knee, a kick, a shield's bash) landing on a part of him.</summary>
        private static void RegisterImpact(World world, Fighter attacker, Fighter defender, Striker striker, Closest closest, CapsuleCacheList capsule, double[] normal, double time)
        {
            CfgWorld cfg = W(world);
            Punch punch = attacker.Punch;
            // A weapon move lands with the weapon, not the fist that holds it.
            if (punch == null || punch.Spec.Path == "blade" || punch.Spec.Limb != striker.Key && !(punch.Spec.Path == "pushBoth" && (striker.Key == "lHand" || striker.Key == "rHand")) || punch.Landed || punch.T > N(punch.Spec.ExtendUntil) + 0.06) return;
            MoveSpec spec = punch.Spec;
            double[] strikeVelocity = V3.Lerp(Fighters.Point(attacker.V, striker.A), Fighters.Point(attacker.V, striker.B), closest.S);
            double[] struckVelocity = V3.Lerp(Fighters.Point(defender.V, (int)capsule.A), Fighters.Point(defender.V, (int)capsule.B), closest.T);
            double closing = -V3.Dot(V3.Sub(strikeVelocity, struckVelocity), normal);
            if (closing < cfg.MinImpactSpeed) return;
            punch.Landed = true;
            (double glanceShare, double glanceTwist) = HelmetGlance(world, defender, capsule, V3.Sub(strikeVelocity, struckVelocity), closing, closest.T, normal);

            BodyModel body = defender.Body;
            string side = striker.Side;
            bool onLeg = OnLeg(capsule.Key);
            bool checkedKick = onLeg && defender.Intent.Check == true && capsule.Key[0] == 'l';
            bool blocked = Arms.Blocking(capsule.Key) || checkedKick;
            // Untrained hands put less of the body behind a blow.
            StyleSpec style = Arms.StyleOf(world.Tables, attacker.Style);
            double technique = N(attacker.Body.Technique) * (style != null && style.Technique.HasValue ? style.Technique.Value : 1);
            LimbKg limbs = attacker.Body.LimbKg;
            // Heavy boots put weight behind a kick or a knee.
            bool kicking = spec.Limb.Contains("Foot") || spec.Limb.Contains("Knee");
            // A bash carries the shield's own weight in front of the arm and body.
            double shieldMass = striker.Bash && attacker.Shield != null ? attacker.Shield.Spec.Mass : 0;
            double strikeMass = (((spec.Mass.Arm ?? 0) * (side == "l" ? limbs.LArm : limbs.RArm) + (spec.Mass.Leg ?? 0) * (side == "l" ? limbs.LLeg : limbs.RLeg) + (spec.Mass.Body ?? 0) * N(attacker.Body.MassKg)) * technique * (punch.Heavy ? cfg.Heavy.MassFactor : 1) * (kicking ? attacker.Body.Gear.Kick : 1) + shieldMass) * Knocks.StaggerShare(attacker, cfg.Stagger.Harm) * (punch.Weak ?? 1);
            // (The part's own mass, and with the floor behind it if he lies there: backedMass.)
            double partMass = StruckMassOf(defender, capsule);
            double struckMass = BackedMass(world.Tables.Config, world.Memo, defender, capsule, normal, partMass);
            // A collision of two effective masses; flesh and padding make it largely
            // inelastic, so the impulse is the reduced mass times the closing speed.
            double reducedMass = (strikeMass * struckMass) / (strikeMass + struckMass);
            double impulse = reducedMass * closing * glanceShare * (1 + cfg.Restitution);
            // Gloved strikes spread over the glove's contact time; kicks, knees and
            // elbows over the general one; bare fists over their own short one.
            FistSpec fists = Arms.FistsOf(world.Tables, world.Memo, attacker.Body);
            bool hand = spec.Limb.EndsWith("Hand", System.StringComparison.Ordinal);
            double contactSeconds = spec.ContactSeconds ?? (hand ? fists.ContactSeconds : cfg.ContactSeconds);
            // (Drawn out by what the blow meets there on this body, physics/blunt.js guardMeets: the flesh over the part, a forearm's
            // edge or its belly, the glove or the fist at its end; and by a helmet's padding or a rigid shell's, shellStretch.)
            double[] contactPoint = V3.Add(closest.OnSecond, V3.Scale(normal, capsule.Radius));
            BluntMeets meets = BluntAt(world, defender, capsule, contactPoint, normal);
            double peakForce = ((System.Math.PI / 2) * impulse) / (contactSeconds * meets.Stretch * ShellStretch(world.Tables.Config, body.Gear, capsule.Key, PartProtection.Of(Arms.ProtectionAt(world.Tables, body.Gear, capsule.Key))));
            var simEvent = new SimEvent
            {
                Time = world.Time, Kind = blocked ? "blocked" : "landed", Attacker = attacker.Id, Defender = defender.Id,
                Punch = punch.TypeValue, Target = JsValue.Of(capsule.Key), Speed = closing, Impulse = impulse, Force = peakForce, HeadDeltaV = 0, Effects = new List<string>(),
                Point = contactPoint, Normal = normal,
            };
            // (physics.js:9312's literal, its keys in its order; the keys added below log themselves, a value through the setter: A5a-null-2b.)
            simEvent.JsKeysFrom("time", "kind", "attacker", "defender", "punch", "target", "speed", "impulse", "force", "headDeltaV", "effects", "point", "normal");
            if (checkedKick) simEvent.Effects.Add("checked");
            if (glanceShare < cfg.Helmet.GlancedBelow) simEvent.Effects.Add("glanced off the helmet");
            // Harm, apart from physics: what the defender wears takes some of it, and
            // a padded glove gives less. The impulse and the knockback are untouched.
            double harm = GroundContact.HarmShare(world.Tables, attacker, defender, spec, capsule.Key);
            simEvent.Harm = harm;
            // (Pressed into the floor, the part takes the whole impulse: its own speed change is the blow's harm.)
            BluntConsequences(world, attacker, defender, capsule.Key, capsule.Neck == true, simEvent, impulse, partMass, peakForce, harm, blocked, N(spec.Rotation) * glanceTwist, side,
                checkedKick: checkedKick, cuts: spec.Cuts == true, cutForce: hand ? fists.CutForce : double.PositiveInfinity, push: spec.Push == true, face: hand && !striker.Bash ? fists.Radius : (double?)null, meets: meets);
            if (kicking) KickRebound(world, attacker, defender, capsule, spec, closest.S, closing * glanceShare, strikeMass, struckMass, peakForce, meets, simEvent);
            else if (!striker.Bash) StrikerRecoil(world, attacker, defender, capsule, spec.Limb, closing * glanceShare, strikeMass, struckMass, simEvent);
            // (A fist breaks on what is hard: the peak force is already the higher on an elbow or a skull than in a belly, by the flesh
            // over each (bluntPart). It was 0.8 of the hand's load on any blocked blow.)
            if (hand && !striker.Bash && peakForce > attacker.Body.Fracture.Hand * fists.HandFracture && !HasInjury(attacker, "hand", side))
            {
                attacker.Injuries.Add(new Injury { Kind = "hand", Side = side, Time = world.Time });
                simEvent.Effects.Add(attacker.Body.Inputs.Name + ": broken hand");
            }
            // A blow to the arm that holds a weapon jars the grip.
            if (Arms.Blocking(capsule.Key))
            {
                Arms.HeldPair(defender, out Weapon heldFirst, out Weapon heldSecond);
                for (int k = 0; k < 2; k += 1) // js-for-of
                {
                    Weapon held = k == 0 ? heldFirst : heldSecond;
                    if (held == null) break;
                    if (capsule.Key.StartsWith(held.Main, System.StringComparison.Ordinal)) Arms.StrainGrip(world, defender, impulse * world.Tables.Weapons.Blades.ArmHitShare, V3.Scale(normal, -1), held, weaponGiven: true);
                }
            }
            PushBack(world, attacker, defender, capsule, closest, contactPoint, normal, impulse, harm, blocked, spec, Recoil(spec.Limb.Substring(1), side), time, simEvent);
            world.Events.Add(simEvent);
            // Heard: the energy the collision took up (half the reduced mass times the closing speed squared, as a weapon's), on what it met.
            if ((world.Ear != null)) SoundLog.SoundHit(world, defender, attacker, capsule.Key, contactPoint, 0.5 * reducedMass * JsMath.Pow(closing * glanceShare, 2), impulse, striker.Bash ? "shield" : SoundLog.LimbStriker(spec.Limb), null, false, blocked ? 0 : impulse / partMass);
        }

        // `injuries.some((injury) => injury.kind === kind && injury.side === side)`.
        private static bool HasInjury(Fighter fighter, string kind, string side)
        {
            for (int k = 0; k < fighter.Injuries.Count; k += 1) if (fighter.Injuries[k].Kind == kind && fighter.Injuries[k].Side == side) return true;
            return false;
        }

        // `injuries.some((injury) => injury.kind === kind)`.
        private static bool HasInjury(Fighter fighter, string kind)
        {
            for (int k = 0; k < fighter.Injuries.Count; k += 1) if (fighter.Injuries[k].Kind == kind) return true;
            return false;
        }

        // physics.js:113 RECOIL (C7.1's constant): `RECOIL[limb.slice(1)].map(([part, share]) => [P[`${side}${part}`], share])`.
        private static List<double[]> Recoil(string limb, string side)
        {
            bool left = side == "l";
            switch (limb)
            {
                case "Hand": return new List<double[]> { new double[] { left ? P.LHand : P.RHand, 1 }, new double[] { left ? P.LElbow : P.RElbow, 0.7 }, new double[] { left ? P.LShoulder : P.RShoulder, 0.35 } };
                case "Elbow": return new List<double[]> { new double[] { left ? P.LElbow : P.RElbow, 1 }, new double[] { left ? P.LShoulder : P.RShoulder, 0.5 } };
                case "Knee": return new List<double[]> { new double[] { left ? P.LKnee : P.RKnee, 1 }, new double[] { left ? P.LHip : P.RHip, 0.6 } };
                case "Foot": return new List<double[]> { new double[] { left ? P.LFoot : P.RFoot, 1 }, new double[] { left ? P.LKnee : P.RKnee, 0.7 }, new double[] { left ? P.LHip : P.RHip, 0.35 } };
                default: throw new System.InvalidOperationException("RECOIL has no " + limb); // (`RECOIL[x].map` on undefined throws)
            }
        }

        /// <summary>physics.js:9316 STRIKER_BONE: the bone a striking part loads: a fist the forearm's, an elbow the upper arm's, a kick the shin's, a knee the thigh's.</summary>
        private static string StrikerBone(string part) =>
            part == "Hand" ? "Forearm" : part == "Elbow" ? "UpperArm" : part == "Foot" ? "Shank" : part == "Knee" ? "Thigh" : null;

        /// <summary>
        /// physics.js:9328 strikerRecoil: the blow's toll on the limb that throws it. Against a man of his own size it costs nothing;
        /// against a much heavier body the limb is stopped harder than that, and the excess (WORLD.strikerRecoil) wears its bone.
        /// Padding on the limb takes some of it; armour struck adds to it.
        /// </summary>
        private static void StrikerRecoil(World world, Fighter attacker, Fighter defender, CapsuleCacheList capsule, string limb, double closing, double strikeMass, double struckMass, SimEvent simEvent)
        {
            CfgWorld cfg = W(world);
            CfgWorldStrikerRecoil spec = cfg.StrikerRecoil;
            string bone = StrikerBone(limb.Substring(1));
            if (bone == null) return;
            double asOwnSize = struckMass * (N(attacker.Body.MassKg) / N(defender.Body.MassKg));
            double excess = Stopped(cfg, closing, strikeMass, struckMass) - Stopped(cfg, closing, strikeMass, asOwnSize);
            if (excess <= 0) return;
            string key = limb.Substring(0, 1) + bone;
            double padded = limb.EndsWith("Hand", System.StringComparison.Ordinal) && GlovedFists(world, attacker.Body) ? spec.Gloved : 1 - (Arms.ProtectionAt(world.Tables, attacker.Body.Gear, key).Blunt ?? 0);
            double hard = 1 + spec.Armour * (Arms.ProtectionAt(world.Tables, defender.Body.Gear, capsule.Key).Blunt ?? 0);
            double deltaV = excess * spec.Share * padded * hard;
            simEvent.StrikerDeltaV = deltaV;
            Wounding.AddDamage(world.Tables, attacker, key, deltaV, false);
        }

        // physics.js:9332 `stopped`.
        private static double Stopped(CfgWorld cfg, double closing, double strikeMass, double mass) => (closing * (1 + cfg.Restitution) * mass) / (strikeMass + mass);

        /// <summary>
        /// physics.js:9384 kickRebound (night-r2): a kick's or a knee's toll on the leg that throws it (BLUNT.rebound). His own flesh where he
        /// lands (the shin's, the instep's, the sole's, the kneecap's) and what he meets (the struck part's flesh, `meets.depth`; none on rigid
        /// armour; a checking shin's) are two soft layers in series: of the striking part's stop his flesh takes his depth over the two together,
        /// and what that is beyond the share his own thigh's flesh would take (what a leg is conditioned by) is his part's hurt, at
        /// WORLD.strikerRecoil `share`, through his own kit there. A shin is bent by the peak force through both men's flesh (bendShare), and
        /// breaks past his shin's fracture load. `along`: closest.s, knee to foot.
        /// </summary>
        private static void KickRebound(World world, Fighter attacker, Fighter defender, CapsuleCacheList capsule, MoveSpec spec, double along, double closing, double strikeMass,
            double struckMass, double peakForce, BluntMeets meets, SimEvent simEvent)
        {
            Tables t = world.Tables;
            CfgWorld cfg = W(world);
            BluntTable rule = t.Blunt;
            string limb = spec.Limb;
            string side = limb.Substring(0, 1);
            bool knee = limb.EndsWith("Knee", System.StringComparison.Ordinal);
            string key = side + (knee ? "Thigh" : "Shank");
            BodyModel body = attacker.Body;
            // Where on his leg it lands: the foot (from ARMOUR_COVER.footFrom along knee to foot), the sole for a push kick; the shin.
            bool atFoot = !knee && along >= t.LeafBody.ArmourCover.FootFrom;
            double own = knee ? rule.ReboundKneecap : atFoot ? (spec.Push == true ? rule.ReboundSole : rule.ReboundInstep) : Blunt.BluntFlesh(t, body, key);
            double at = knee ? 1 : Js.Min(1, Js.Max(0, along));
            // What he meets: the struck man's flesh there, or nothing that gives where rigid armour covers it.
            GuardOver struckCover = Arms.ProtectionAt(t, defender.Body.Gear, capsule.Key);
            // (`ARMOUR_COVER.armour.includes(struckCover.stuff)`: an undefined stuff is in no list.)
            bool rigid = struckCover.Stuff != null && System.Array.IndexOf(t.LeafBody.ArmourCover.Armour, struckCover.Stuff) >= 0 && struckCover.Stuff != "pad" && struckCover.Stuff != "leather";
            // (A check meets him with the raised shin and knee, whichever of the leg's capsules the contact found.)
            double theirs = rigid ? 0 : simEvent.Effects.Contains("checked") ? Blunt.BluntFlesh(t, defender.Body, capsule.Key.Substring(0, 1) + "Shank") : meets.Depth;
            double conditioned = Blunt.BluntFlesh(t, body, side + "Thigh");
            double share = own / Js.Max(1e-6, own + theirs) - own / Js.Max(1e-6, own + conditioned);
            if (share <= 0) return;
            double stopped = (closing * (1 + cfg.Restitution) * struckMass) / (strikeMass + struckMass);
            // His own kit where he lands: a greave on the shin, the shoe on the foot.
            // PARITY Deviations, FIX-1 Q3 (D39; oracle2 row fix1-q3-knee-cover): a knee lands with its key's part, the thigh at its knee end
            // (coverage.js: 1 the knee), where the source read the shank at 0.
            double covered = 1 - ((knee ? Arms.ProtectionAt(t, body.Gear, key, 1) : Arms.ProtectionAt(t, body.Gear, side + "Shank", at)).Blunt ?? 0);
            double deltaV = stopped * share * cfg.StrikerRecoil.Share * covered;
            simEvent.StrikerDeltaV = deltaV;
            // (event.strikerShare: a key no census has seen yet, held by hand in Engine/SimEvent.KickRebound.cs until SRC-MOVE-4's census.)
            simEvent.StrikerShare = share;
            Wounding.AddDamage(t, attacker, key, deltaV, false);
            // The leg's bruise, as a struck leg's (bluntConsequences): it weakens his kicking and his standing on it.
            if (side == "l") attacker.LegDamage.L += deltaV * Blunt.BluntPart(world, body, key).Pad;
            else attacker.LegDamage.R += deltaV * Blunt.BluntPart(world, body, key).Pad;
            if (atFoot || knee) return;
            // The shin bent by the force, by the struck man's bone rule: a broad face, the peak through both men's flesh in series
            // (fleshStretch of the two depths together, against the struck flesh's alone that `peakForce` has).
            // PARITY Deviations, FIX-1 Q2 (D39; oracle2 row fix1-q2-kick-through): the flesh peakForce has is meets.depth's, where the
            // source took `theirs` (0 on rigid armour, the shank's on a check met at the thigh).
            double through = Blunt.FleshStretch(t, meets.Depth) / Blunt.FleshStretch(t, theirs + own);
            double bending = peakForce * through * covered * Blunt.BendShare(t, body, key, null, own);
            if (bending > body.Fracture.Shank && !attacker.Broken.Contains(side + "Knee"))
            {
                Solver.BreakJoint(world, attacker, side + "Knee", key);
                simEvent.Effects.Add(body.Inputs.Name + ": shin broken on the kick");
            }
        }

        /// <summary>
        /// physics.js:9349 bluntAt: what a blow meets where it lands on this man (physics/blunt.js guardMeets): on a forearm, by where
        /// along it and how it faces the blow; elsewhere the part's own flesh (bluntPart). `normal`: out of the part toward what struck it.
        /// </summary>
        internal static BluntMeets BluntAt(World world, Fighter defender, CapsuleCacheList capsule, double[] contactPoint, double[] normal)
        {
            BodyModel body = defender.Body;
            if (!(body.Segments.TryGetValue(capsule.Key, out Segment segment) && segment != null && segment.Kind == "forearm")) return Blunt.BluntPart(world, body, capsule.Key);
            bool left = capsule.Key[0] == 'l';
            double[] elbow = Fighters.Point(defender.X, left ? P.LElbow : P.RElbow);
            double[] hand = Fighters.Point(defender.X, left ? P.LHand : P.RHand);
            double[] shoulder = Fighters.Point(defender.X, left ? P.LShoulder : P.RShoulder);
            CfgWorld cfg = W(world);
            return Blunt.GuardMeets(world, body, capsule.Key, contactPoint, normal, elbow, hand, shoulder, GlovedFists(world, body), cfg.Fists.Gloved.ContactSeconds / cfg.Fists.Bare.ContactSeconds, world.Tables.LeafBody.ArmourCover.HandFrom);
        }

        /// <summary>
        /// physics.js:9362 bluntConsequences: what a blunt blow does to the body, apart from the push: damage to the part struck, the
        /// head shaken (knockdowns, knockouts), cuts opened, faces and ribs broken, legs worn down; a checked kick hurts the kicker.
        /// The part is `key` (with `neck`, bladeCapsules' neck: crashHarm's `{ key }` has none). `brainHarm` null is `harm`.
        /// </summary>
        public static void BluntConsequences(World world, Fighter attacker, Fighter defender, string key, bool neck, SimEvent simEvent, double impulse, double struckMass, double peakForce, double harm,
            bool blocked, double rotation, string side, double joules = double.PositiveInfinity, double? brainHarm = null, bool checkedKick = false, bool cuts = false, double cutForce = double.PositiveInfinity,
            bool push = false, double concentration = 1, bool braced = false, double crushing = 0, double? face = null, BluntMeets meets = null)
        {
            CfgWorld cfg = W(world);
            double brain = brainHarm ?? harm;
            BodyModel body = defender.Body;
            bool onLeg = OnLeg(key);
            // The part's speed change (a guard's forearm takes a share of it), or what a weapon's hard head crushes under it
            // (`crushing`, BLADES.crushTrauma: a forearm put in the way of a hammer is no glove's guard), whichever is worse.
            double shaken = (impulse / struckMass) * harm;
            // This body's part under the blow (physics/blunt.js bluntPart): the flesh over the bone there, and how much of a blow's
            // harm the part takes on him (`toll`). Where on a forearm it landed, what it met there (`meets`, guardMeets).
            BluntMeets part = meets ?? Blunt.BluntPart(world, body, key);
            // The tissue's injury of it, by the stress of a striking face of radius `face` (m; WORLD.contactStress).
            double stressed = shaken * ContactStress(world.Tables.Config, face) * part.Toll;
            double crushed = (crushing * part.Toll) / part.Size;
            // The bone under it is loaded by the blow's peak force, pressed in as the striking face presses through the flesh over it.
            double boneLoad = peakForce * harm * ContactStress(world.Tables.Config, Blunt.FaceThrough(face, part.Depth));
            // An arm in the blow's way is a guard (BLOCKING): held there by its owner, it gives to what it cannot hold (armGuard), and
            // of the blow's momentum `through` goes on, on his own arm, into what the arm covered.
            bool guarding = blocked && !checkedKick && Arms.Blocking(key);
            ArmGuardResult guard = guarding ? ArmGuard(world, defender, key, impulse, simEvent.Point, attacker != null && attacker.Punch != null ? (attacker.Punch.Zone == "head" ? "head" : "trunk") : null) : null;
            double through = guard != null ? guard.Through : blocked ? 0 : 1;
            // A long bone broken by the blow's force where it lands (body.fracture by bone on this body), a guarding forearm's as any
            // other; the arm broken, the guard is gone with it, and what force the bone did not bear goes on.
            string bone = BoneOf(key);
            string breaksAt = BreaksAt(bone);
            string joint = breaksAt != null ? key.Substring(0, 1) + breaksAt : null;
            // (Across the bone it bends it, the less for a face broad against the bone's length: physics/blunt.js bendShare.)
            // (A blow on the fist or the glove loads the forearm through the wrist, which gives: it bends the hand's bones, BLUNT.meets.)
            bool onHand = part.Region == "hand";
            double bending = joint != null && !onHand ? boneLoad * Blunt.BendShare(world.Tables, body, key, face, part.Depth) : 0;
            bool breaks = joint != null && Truthy(FractureOf(body.Fracture, bone)) && bending > FractureOf(body.Fracture, bone) && !defender.Broken.Contains(joint);
            string keySide = key.Substring(0, 1);
            if (onHand && boneLoad > body.Fracture.Hand && !HasInjury(defender, "hand", keySide))
            {
                defender.Injuries.Add(new Injury { Kind = "hand", Side = keySide, Time = world.Time });
                simEvent.Effects.Add(body.Inputs.Name + ": broken hand");
            }
            if (meets != null && !string.IsNullOrEmpty(meets.Region) && meets.Region != "part") simEvent.Meets = meets.Region == "hand" ? "hand" : meets.Edge > 0.7 ? "edge" : "flat";
            if (breaks && guard != null) through = Js.Max(through, 1 - FractureOf(body.Fracture, bone) / bending);
            // The part's own hurt: a blow met on a guard that holds is taken on the muscle and rolled with (WORLD.blockedDamageShare of
            // it), and in full as far as the guard is beaten in.
            double met = !blocked ? 1 : cfg.BlockedDamageShare + (guard != null ? (1 - cfg.BlockedDamageShare) * through : 0);
            Wounding.AddDamage(world.Tables, defender, key, Js.Max(crushed, stressed * met), false);
            if (breaks)
            {
                Solver.BreakJoint(world, defender, joint, key);
                if (guard != null) simEvent.Effects.Add("guarding arm broken");
            }
            if (blocked)
            {
                if (attacker != null) attacker.Stats.Blocked += 1;
                simEvent.Through = through;
                // (What the guard covered on the blow's line: his head, his trunk, or nothing.)
                if (guard != null)
                {
                    simEvent.Covered = guard.Behind;
                    simEvent.JsSet("covered"); // (physics.js:9491: `guard.behind` is null where the guard covered nothing, a key holding null)
                }
                // (Kicking into a checked shin hurts the kicker's shin: kickRebound, as any kick into bone.)
                if (guard != null && guard.Behind != null && through > 0) GuardBeaten(world, attacker, defender, simEvent, guard, impulse * through, push, braced);
                return;
            }
            // (A crash has no attacker to credit when it is a horse with no rider.)
            if (attacker != null) attacker.Stats.Landed += 1;
            if (key == "head")
            {
                // Rotational strikes turn the head as well as pushing it, and rotation is what knocks people out (Ommaya; Viano 2005).
                // (A blow on his neck, bladeCapsules, moves his head only by the head's share of it: neckHeadShare.)
                // Unseen, unbraced: a blow from well off where he faces finds the neck slack, and the head snaps further (Knocks.HeadSpeed: his neck's muscles, not a factor).
                bool unseen = attacker != null && GroundContact.Blindside(world.Tables, defender, attacker);
                simEvent.HeadDeltaV = Knocks.HeadSpeed(world.Tables, defender, impulse * (neck ? NeckHeadShare(body, simEvent.StruckAt ?? 0.5) : 1 / N(body.HeadEffectiveMass)), rotation, peakForce, unseen);
                if (unseen) simEvent.Effects.Add("blindsided");
                // A hard weapon's blow lands over a shorter contact: the same speed change with a sharper peak, which is what strains
                // the brain. A helmet's padding draws any blow out longer: the peak falls as the square root of the contact time.
                // (`brainHarm`: of the blow, the share the brain feels through what is on the head: brainShare.)
                double padded = 1 + cfg.Helmet.PaddingStretch * (body.Gear.Helmet != null ? body.Gear.Helmet.Padding : 0);
                simEvent.HarmDeltaV = (simEvent.HeadDeltaV * brain * concentration) / JsMath.Sqrt(padded);
                Knocks.ApplyHeadDamage(world, defender, simEvent);
                Props.KnockOff(world, defender, simEvent);
                Props.KnockHelmetOff(world, defender, simEvent);
                double cutting = peakForce * (1 - N(Arms.ProtectionAt(world.Tables, defender.Body.Gear, "head").Cut));
                if ((cuts && cutting > cfg.Head.CutForce) || cutting > cutForce)
                {
                    defender.Cuts = (defender.Cuts ?? 0) + 1;
                    simEvent.Effects.Add("cut opened");
                }
                if (peakForce * harm > body.Fracture.Face && !HasInjury(defender, "face"))
                {
                    defender.Injuries.Add(new Injury { Kind = "face", Time = world.Time });
                    simEvent.Effects.Add("facial fracture");
                    // (Its severity: the force over what breaks the face, half at the threshold.)
                    if ((world.Ear != null)) SoundLog.SoundWound(world, defender, "bone", Js.Min(1, (0.5 * peakForce * harm) / body.Fracture.Face), simEvent.Point);
                }
            }
            else if (key == "trunk")
            {
                // The wind is knocked out of a belly caught slack; a man who went into the crash ready met it on his shoulder, braced.
                // (Through the belly's own fat and muscle, `pad`; unseen, the belly is slack: the blindside's share more, as the neck's.)
                double slack = attacker != null && GroundContact.Blindside(world.Tables, defender, attacker) ? cfg.BlindsideFactor : 1;
                if (!braced) TakeWind(world, defender, ((impulse / (N(body.MassKg) * 0.6)) / N(body.Aerobic)) * harm * part.Pad * slack, push);
                simEvent.Effects.Add(braced ? "braced for it" : push ? "pushed back" : "body: wind taken");
                // (Pressed in as its striking face presses through the flesh, as a long bone is above.)
                double ribLoad = boneLoad;
                if (ribLoad > body.Fracture.Rib)
                {
                    // Ribs broken: an injury to the trunk, more by how far past what breaks them, and as deep as the blow that reached the
                    // chest drove it in (`joules` past the armour, against WORLD.injury.chestJoules; a crash's, its force alone).
                    double driven = Js.Min(1, (joules * part.Pad * part.Pad) / part.Size / (cfg.Injury.ChestJoules * world.Tables.Body.Body.Toughness));
                    // (And as this body's trunk takes any blow's harm, `toll`.)
                    Wounding.Injure(defender, "trunk", cfg.Injury.Fractured * (1 + JsMath.Log(ribLoad / body.Fracture.Rib)) * driven * part.Toll);
                }
                if (ribLoad > body.Fracture.Rib && !HasInjury(defender, "rib"))
                {
                    defender.Injuries.Add(new Injury { Kind = "rib", Time = world.Time });
                    simEvent.Effects.Add("rib fracture");
                    if ((world.Ear != null)) SoundLog.SoundWound(world, defender, "bone", Js.Min(1, (0.5 * peakForce * harm) / body.Fracture.Rib), simEvent.Point);
                }
            }
            else if (onLeg)
            {
                bool left = key[0] == 'l';
                // The defender's own leg takes the blow: its speed change is the damage (or what a weapon's head crushes, above).
                double before = left ? defender.LegDamage.L : defender.LegDamage.R;
                // (The muscle's bruise, by the flesh on it: `pad`, and a crushing head's through the leg's size.)
                double bruise = Js.Max(shaken * part.Pad, (crushing * part.Pad) / part.Size);
                if (left) defender.LegDamage.L += bruise;
                else defender.LegDamage.R += bruise;
                simEvent.Effects.Add("leg struck");
                if (Buckles(world, cfg, left ? defender.LegDamage.L : defender.LegDamage.R) > Buckles(world, cfg, before) && defender.State == "up")
                {
                    Wounding.KnockDown(world, defender, simEvent, "knockdown (leg gave way)");
                }
            }
        }

        // physics.js:9482 `buckles`: how many times the leg has given.
        private static double Buckles(World world, CfgWorld cfg, double damage) =>
            damage < Wounding.LegCapacity(world.Tables) ? 0 : 1 + System.Math.Floor((damage / Wounding.LegCapacity(world.Tables) - 1) / cfg.LegGivesAgainEvery);

        // `capsule.key.replace(/^[lr](?=[A-Z])/, '')`.
        private static string BoneOf(string key) =>
            key.Length > 1 && (key[0] == 'l' || key[0] == 'r') && key[1] >= 'A' && key[1] <= 'Z' ? key.Substring(1) : key;

        // physics.js:11788 BREAKS_AT (the tail's constant): the joint a long bone breaks at.
        private static string BreaksAt(string bone) =>
            bone == "Forearm" ? "Elbow" : bone == "UpperArm" ? "Elbow" : bone == "Shank" ? "Knee" : bone == "Thigh" ? "Hip" : null;

        // `body.fracture[bone]` for the bones BREAKS_AT names (the others are never asked: `joint` is falsy for them).
        private static double FractureOf(Fracture fracture, string bone) =>
            bone == "Forearm" ? fracture.Forearm : bone == "UpperArm" ? fracture.UpperArm : bone == "Shank" ? fracture.Shank : bone == "Thigh" ? fracture.Thigh : double.NaN;

        /// <summary>
        /// physics.js:9497 armGuard: an arm in a blow's way as a guard (physics/blunt.js BLUNT.guard, guardGives): the forearm, its
        /// glove and a share of the upper arm are set moving by the blow's `impulse` and stopped by the arm's muscles over the gap from
        /// where the blow met it (`at`) to what it covers. The share of the blow's momentum that comes through, what is behind, the arm's mass.
        /// </summary>
        public static ArmGuardResult ArmGuard(World world, Fighter defender, string key, double impulse, double[] at = null, string aimed = null)
        {
            BodyModel body = defender.Body;
            bool left = key[0] == 'l';
            double mass = body.Segments[left ? "lForearm" : "rForearm"].Mass + world.Tables.Body.Body.GloveKg + Blunt.Guard(world.Tables, "upperArm") * body.Segments[left ? "lUpperArm" : "rUpperArm"].Mass;
            (double gap, string behind) = GuardCovers(world, defender, at ?? Fighters.Point(defender.X, left ? P.LHand : P.RHand), aimed);
            double force = Blunt.Guard(world.Tables, "hold") * body.StrikeForce[left ? P.LHand : P.RHand] * GuardSet(world, defender) * Wounding.PartHealth(world.Tables, defender, key);
            GuardGiven given = Blunt.GuardGives(world.Tables, impulse, mass, force, gap);
            return new ArmGuardResult { Through = given.Through, Holds = given.Holds, Taken = given.Taken, Behind = behind, Mass = mass };
        }

        /// <summary>
        /// physics.js:9512 guardCovers: what of him a guard met at `where` covers, and the gap (m) from there to its surface: the part
        /// the blow was `aimed` at, if the guard is within an arm's length of it (else nothing: `behind` null); the nearer of the two
        /// when no aim is given.
        /// </summary>
        private static (double Gap, string Behind) GuardCovers(World world, Fighter defender, double[] where, string aimed = null)
        {
            double toHead = V3.Length(V3.Sub(where, Fighters.Point(defender.X, P.Head))) - defender.Radius[P.Head];
            double toTrunk = V3.Length(V3.Sub(where, ClosestBetween(where, where, Fighters.Point(defender.X, P.Pelvis), Fighters.Point(defender.X, P.Neck)).OnSecond)) - defender.Body.Segments["trunk"].SkinRadius;
            string behind = aimed ?? (toHead < toTrunk ? "head" : "trunk");
            double gap = behind == "head" ? toHead : toTrunk;
            return gap > N(defender.Body.Reach) ? (gap, null) : (gap, behind);
        }

        /// <summary>physics.js:9521 guardSet: how much of his strength is in his guard now: all of it in a block he put up, BLUNT.guard.unset otherwise; less stunned or reeling (motorScale) and out of breath (fatigueScale).</summary>
        private static double GuardSet(World world, Fighter defender)
        {
            string name = defender.Defence?.Name;
            double set = Blocks(name) || name == "parry" ? 1 : Blunt.Guard(world.Tables, "unset");
            return set * Js.Max(0.2, defender.MotorScale) * Overdraft.FatigueScale(world.Tables.Config, defender.Stamina);
        }

        // physics.js:3126 BLOCKS (C7.3b's constant): the one table, Wounding's and control's too (B1b).
        internal static bool Blocks(string name) => name == "guard" || name == "weaponBlock" || name == "shieldBlock";

        /// <summary>
        /// physics.js:9532 parryGives: a blade put in a blow's way as a guard: the blade where it was met (`bladeMass`, kg) and the arms
        /// behind it (both, on a weapon held in two hands) are set moving by the meeting's `impulse` and stopped by the arms over the gap
        /// from the meeting (`at`) to his head or his trunk. The share of the blow's momentum his arms could not stop (0: the parry held).
        /// </summary>
        public static double ParryGives(World world, Fighter parrier, Weapon blade, double impulse, double[] at, double bladeMass)
        {
            BodyModel body = parrier.Body;
            int hands = blade.TwoHanded ? 2 : 1;
            double arms = 0;
            for (int k = 0; k < hands; k += 1) arms = arms + ArmKg(body.LimbKg, k == 0 ? blade.Main : blade.Off);
            double mass = bladeMass + 0.6 * arms;
            double strength = 0;
            for (int k = 0; k < hands; k += 1)
            {
                string hand = k == 0 ? blade.Main : blade.Off;
                strength = strength + body.StrikeForce[HandOf(hand)] * Wounding.PartHealth(world.Tables, parrier, hand + "Forearm");
            }
            double force = Blunt.Guard(world.Tables, "hold") * strength * GuardSet(world, parrier);
            return Blunt.GuardGives(world.Tables, impulse, mass, force, GuardCovers(world, parrier, at).Gap).Through;
        }

        // body.limbKg[`${hand}Arm`].
        private static double ArmKg(LimbKg limbs, string hand) => hand == "l" ? limbs.LArm : hand == "r" ? limbs.RArm : double.NaN;

        /// <summary>
        /// physics.js:9545 guardBeaten: a guard beaten in: his own arm carries `momentum` (N·s) of the blow on into what it covered. His
        /// head is moved by it with the arm's mass added to its own; his trunk takes it as a body blow through the arm (its wind, its
        /// bruise), spread too wide to break a rib.
        /// </summary>
        private static void GuardBeaten(World world, Fighter attacker, Fighter defender, SimEvent simEvent, ArmGuardResult guard, double momentum, bool push, bool braced)
        {
            CfgWorld cfg = W(world);
            BodyModel body = defender.Body;
            if (guard.Behind == "head")
            {
                if (guard.Through >= Blunt.Guard(world.Tables, "shown")) simEvent.Effects.Add("guard beaten in");
                GuardOver under = Arms.ProtectionAt(world.Tables, body.Gear, "head");
                double deltaV = momentum / (N(body.HeadEffectiveMass) + guard.Mass);
                simEvent.HeadDeltaV = deltaV;
                // (A helmet's padding draws it out, as any blow: bluntConsequences.)
                simEvent.HarmDeltaV = deltaV / JsMath.Sqrt(1 + cfg.Helmet.PaddingStretch * (body.Gear.Helmet != null ? body.Gear.Helmet.Padding : 0));
                Wounding.AddDamage(world.Tables, defender, "head", deltaV * (1 - (under.Blunt ?? 0)) * Blunt.BluntPart(world, body, "head").Toll, false);
                Knocks.ApplyHeadDamage(world, defender, simEvent);
                return;
            }
            BluntMeets trunk = Blunt.BluntPart(world, body, "trunk");
            double harm = 1 - (Arms.ProtectionAt(world.Tables, body.Gear, "trunk").Blunt ?? 0);
            // (An arm lying on his ribs is no guard beaten: it is the body blow it would have been, through an arm.)
            if (guard.Through >= Blunt.Guard(world.Tables, "shown")) simEvent.Effects.Add("driven through the arm");
            Wounding.AddDamage(world.Tables, defender, "trunk", (momentum / (N(body.MassKg) * 0.35 + guard.Mass)) * harm * trunk.Toll, false);
            if (!braced) TakeWind(world, defender, ((momentum / (N(body.MassKg) * 0.6)) / N(body.Aerobic)) * harm * trunk.Pad, push);
        }

        /// <summary>
        /// physics.js:9583 brainShare: of a weapon's blow on the head (its blunt share `blunt`), the share the brain feels. A rigid shell
        /// (`rigid`: rigidHelmet) passes the brain the blow's whole speed change, drawn out by its padding (counted in bluntConsequences);
        /// soft headgear is itself the padding, and a heavy narrow head's `crush` presses it flat: of the padding's stretch only
        /// (1 − crush) is left, so this returns the share of the stretch that blow loses back.
        /// </summary>
        public static double BrainShare(Config config, double blunt, bool rigid, double crush, double padding = 0)
        {
            if (rigid || !(padding > 0)) return Js.Min(1, blunt);
            double stretch = config.World.Helmet.PaddingStretch;
            return Js.Min(1, blunt) * JsMath.Sqrt((1 + stretch * padding) / (1 + stretch * padding * (1 - Js.Min(1, crush))));
        }

        /// <summary>
        /// physics.js:9595 rigidHelmet: whether what is on his head (where a blow meets it, `protection`) is a rigid shell: plate that
        /// turns a blade (`deflects`), or a helmet of hard, smooth stuff proof against an edge as rigid armour is (BLADES.gaps.rigidFrom).
        /// </summary>
        public static bool RigidHelmet(World world, GearTraits gear, PartProtection protection) =>
            protection.Deflects == true || ((gear.Helmet != null ? gear.Helmet.Curve : 0) > 0 && (protection.Cut ?? 0) >= world.Tables.Weapons.Blades.Gaps.RigidFrom);

        /// <summary>
        /// physics.js:9605 bluntHeaded: whether a weapon strikes with a blunt head (a mace, a club, a hammer, a bat, a baton, a staff):
        /// every stroke of it more blunt than edge and point, and made to strike so: not a gun or a bow swung for want of better, nor a
        /// standard's pole or a whip's lash, unless it has an iron head on it to crush with (`crush`).
        /// </summary>
        public static bool BluntHeaded(WeaponSpec wspec)
        {
            // (`Object.values(wspec.harm ?? {})`: a harm table has a `swing`, a `thrust`, or both.)
            WeaponHarm harm = wspec.Harm;
            bool swing = harm != null && harm.Has("swing");
            bool thrust = harm != null && harm.Has("thrust");
            if (!swing && !thrust) return false;
            if (swing && !MoreBlunt(harm.Swing.Blunt, harm.Swing.Cut, harm.Swing.Pierce)) return false;
            if (thrust && !MoreBlunt(harm.Thrust.Blunt, harm.Thrust.Cut, harm.Thrust.Pierce)) return false;
            return wspec.Crush != null || !(wspec.Ranged == true || !string.IsNullOrEmpty(wspec.Flag) || wspec.Rope != null);
        }

        // `(mix.blunt ?? 0) > (mix.cut ?? 0) + (mix.pierce ?? 0)`.
        private static bool MoreBlunt(double blunt, double? cut, double? pierce) => blunt > (cut ?? 0) + (pierce ?? 0);

        /// <summary>
        /// physics.js:9616 contactStress: how much a striking face of radius `face` (m) hurts the tissue under it (WORLD.contactStress),
        /// over what a face of radius `reference` did where the measure was set. 1 for none given or a broader face; at most `most`.
        /// </summary>
        public static double ContactStress(Config config, double? face, double? reference = null)
        {
            double over = reference ?? config.World.ContactStress.Radius;
            if (!(face > 0)) return 1;
            return Js.Min(config.World.ContactStress.Most, Js.Max(1, JsMath.Sqrt(over / face.Value)));
        }

        /// <summary>
        /// physics.js:9629 blowPeak: a weapon's peak force (N) on what it meets: its knock and the push behind it. Only the weapon is
        /// rigid: it knocks over its own contact (`knockSeconds`) with its share of the blow's `impulse`. What is behind it (`behind`,
        /// the whole striking mass, kg) joins through joints that give: a mass on a spring (WORLD.joints.stiffness), whose peak is its
        /// speed × √(mass × stiffness).
        /// </summary>
        public static double BlowPeak(Config config, double impulse, double speed, double knockSeconds, double rigid, double behind, double struck)
        {
            double all = Reduced(behind, struck);
            double knocked = rigid > 0 ? Js.Min(1, Reduced(rigid, struck) / all) : 1;
            double knock = ((System.Math.PI / 2) * impulse * knocked) / knockSeconds;
            double push = speed * JsMath.Sqrt(Js.Max(0, all - Reduced(rigid, struck)) * config.World.Joints.Stiffness);
            return knock + push;
        }

        // physics.js:9630 `reduced`.
        private static double Reduced(double mass, double struck) => (mass * struck) / (mass + struck);

        /// <summary>
        /// physics.js:9643 shellStretch: how much longer a blow's contact is drawn out by what it lands on (WORLD.helmet.paddingStretch):
        /// on the head the helmet's padding, on the body a rigid shell's (WORLD.shell, `deflects`) unless the blow is in a gap of it; else 1.
        /// </summary>
        public static double ShellStretch(Config config, GearTraits gear, string capsuleKey, PartProtection protection)
        {
            if (capsuleKey == "head") return 1 + config.World.Helmet.PaddingStretch * (gear.Helmet != null ? gear.Helmet.Padding : 0);
            return protection.Deflects == true ? 1 + config.World.Helmet.PaddingStretch * config.World.Shell.Padding : 1;
        }

        /// <summary>
        /// physics.js:9653 poiseOf: how much a fighter's armour keeps a blow from moving him (1 for a man in his clothes). Its weight
        /// against his own, and how rigidly its shell and padding spread a blow over him (WORLD.poise).
        /// </summary>
        public static double PoiseOf(Tables t, Fighter fighter)
        {
            Config config = t.Config;
            BodyModel body = fighter.Body;
            double share = body.BodyMassKg > 0 ? (body.GearKg ?? 0) / body.BodyMassKg.Value : 0;
            // A load (tanks, a frame, a battery) is not armour: its weight counts at the plain rate.
            double carried = Js.Min(share, body.Gear.CarriedShare + (body.BodyMassKg > 0 ? (body.Inputs?.Outfit?.PackKg ?? 0) / body.BodyMassKg.Value : 0));
            CfgWorldPoise poise = config.World.Poise;
            return 1 + poise.Mass * (share - carried) + poise.Carried * carried + poise.Shell * (Arms.ProtectionAt(t, body.Gear, "trunk").Blunt ?? 0) + body.Gear.Poise;
        }

        /// <summary>
        /// physics.js:9667 pushBack. Momentum is conserved: the struck part takes the impulse, the striking limb takes it back. Both
        /// sides' muscles there are caught off guard for a reflex delay, so the part flies before it is caught. A blow too big for the
        /// whole body's mass throws it, and out.
        /// </summary>
        internal static void PushBack(World world, Fighter attacker, Fighter defender, CapsuleCacheList capsule, Closest closest, double[] contactPoint, double[] normal, double impulse, double harm,
            bool blocked, MoveSpec spec, List<double[]> recoil, double time, SimEvent simEvent, double share = 1)
        {
            CfgWorld cfg = W(world);
            BodyModel body = defender.Body;
            double poise = PoiseOf(world.Tables, defender);
            List<double[]> struck = StruckParticles(defender, capsule, closest, contactPoint, spec.Push == true);
            // A rigid shell carries a blow on the trunk to the whole trunk: the same momentum, less of a fling where it landed.
            if (poise > 1 && capsule.Key == "trunk") for (int k = 0; k < struck.Count; k += 1) struck[k][1] += (poise - 1) / poise; // js-for-of
            // A weapon hands over momentum by what meets the body: an edge sinks in, a hard head rebounds.
            double bounce = simEvent.EdgeShare == null ? cfg.TransferRestitution : cfg.WeaponTransferRestitution.Blunt + (cfg.WeaponTransferRestitution.Edge - cfg.WeaponTransferRestitution.Blunt) * simEvent.EdgeShare.Value;
            // An edge or point that went in spent its blow cutting: only the tissue's resistance pushed him.
            double energy = simEvent.Energy ?? double.NaN;
            double goneIn = energy > 0 ? Js.Min(1, ((simEvent.Cut ?? 0) + (simEvent.Pierce ?? 0)) / energy) : 0;
            double carriedOn = cfg.EdgeCarriesOn * goneIn * (simEvent.EdgeShare ?? 0);
            double transferred = ((impulse * (1 + bounce)) / (1 + cfg.Restitution)) * share * (1 - carriedOn);
            simEvent.Transferred = transferred;
            // A heavy blunt blow on armour: he reels. Its blunt peak force is what tells a hammer from a glove (a cut's sharp force is
            // no shove); his poise spreads it.
            if (Truthy(simEvent.Force)) Knocks.Stagger(world, defender, (simEvent.Force.Value * Js.Min(1, simEvent.BluntMix ?? 1) * share) / cfg.Stagger.Force / poise, simEvent);
            double bodyDeltaV = transferred / N(body.MassKg) / poise;
            // (Through a guard, what of it the guard let through: bluntConsequences `through`; into a trunk as padded as his: bluntPart.)
            double reaches = (blocked ? simEvent.Through ?? 0 : 1) * Blunt.BluntPart(world, body, "trunk").Pad;
            // (What of it only stops his own coming on into it, walking onto a foot put out, is braking, not a knock: as a charge's,
            // crashBodies. He is stopped, not thrown.)
            double thrown = Js.Max(0, bodyDeltaV - Js.Max(0, V3.Dot(WholeVelocity(defender), normal)));
            if (defender.State == "up" && thrown * harm * reaches > cfg.Knockout.BodyDeltaV * world.Tables.Body.Body.Toughness)
            {
                Wounding.KnockOut(world, defender, simEvent, "knocked out (the blow moved his whole body " + Js.ToFixed(bodyDeltaV, 1) + " m/s)");
            }
            world.PendingImpulses.Add(new Impulse { Fighter = defender, Shares = struck, Direction = V3.Scale(normal, -1), ImpulseValue = transferred, MassShare = cfg.Balance.StrikeMassShare * poise });
            world.PendingImpulses.Add(new Impulse { Fighter = attacker, Shares = recoil, Direction = normal, ImpulseValue = transferred });
            for (int k = 0; k < struck.Count; k += 1) if (struck[k][1] > 0.2) defender.HitAt[(int)struck[k][0]] = time; // js-for-of
            if (capsule.Key == "head") defender.HitAt[P.Neck] = time;
        }
    }
}
