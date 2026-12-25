// src/physics.js:7760-7892 (slice C7.3a): what comes off a man's head (a headset, a crest, a helmet knocked off) and the props that fly,
// tumble and settle; moveProps is the step's Props phase (:5225). knockOff runs in the Aftermath (Balance.cs); knockHelmetOff and
// cutOffHeadgear are called by the contacts (C7.4). Calls into other slices' code go through RootsFeetPlaceholders until the lead joins them.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>helmetSlip's result (physics.js:7808): the helmet's energy in its slip (J), what its hold takes up (J), the hold, where it was struck, how far it slips.</summary>
    public sealed class HelmetSlipFound
    {
        public double Energy;
        public double Joules;
        public string Hold;
        public double H;
        public double Caught;
    }

    public static partial class Props
    {
        /// <summary>physics.js:7839 HELMET_ICON.</summary>
        private const string HelmetIcon = "helmet";
        // physics.js:7841 HELMET_PROP_RADIUS: HelmetPropRadius, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        /// <summary>launchProp's `told` (physics.js:7836): the event's item and icon in place of the headgear's, the helmet's flag and hold.</summary>
        private sealed class Told
        {
            public string Item;
            public string Icon;
            public string Hold;
        }

        /// <summary>
        /// knockOff(world, fighter, event) (:7766): whatever he wears that comes off, comes off: thrown along the blow with the head's new
        /// speed, or simply dropped when he goes down (`hit` null).
        /// </summary>
        public static void KnockOff(World world, Fighter fighter, SimEvent hit)
        {
            List<Prop> props = world.Props;
            if (props == null) return;
            TableMap<HeadgearSpec> headgear = world.Tables.Outfits.Headgear;
            for (int i = 0; i < props.Count; i += 1)
            {
                Prop prop = props[i];
                if (prop.Owner != fighter.Id || !prop.Attached) continue;
                // A blow moves the head hard enough to send it flying, or a fall shakes it off.
                HeadgearSpec gear = headgear[prop.Kind] ?? headgear["headset"];
                if (hit != null ? (hit.HeadDeltaV ?? 0) < gear.Knock : !gear.Falls) continue;
                LaunchProp(world, fighter, prop, hit, hit != null ? hit.HeadDeltaV : 0, gear.Label.ToLowerInvariant() + " knocked off");
            }
        }

        /// <summary>
        /// cutOffHeadgear(world, fighter, event, edgeJoules, contact) (:7781): a blade across the top of the helmet: what is fixed there and can
        /// be cut (`HEADGEAR[kind].cutFrom`, J of edge) comes away with the stroke. Only a cut landing high on the head reaches it.
        /// </summary>
        public static void CutOffHeadgear(World world, Fighter fighter, SimEvent hit, double edgeJoules, double[] contact)
        {
            double crown = fighter.X[P.Head * 3 + 1];
            if (contact[1] < crown) return;
            List<Prop> props = world.Props;
            if (props == null) return;
            TableMap<HeadgearSpec> headgear = world.Tables.Outfits.Headgear;
            for (int i = 0; i < props.Count; i += 1)
            {
                Prop prop = props[i];
                if (prop.Owner != fighter.Id || !prop.Attached) continue;
                HeadgearSpec gear = headgear[prop.Kind];
                if (gear == null || !JsValueRead.Truthy(gear.CutFrom) || edgeJoules < gear.CutFrom.Value) continue;
                LaunchProp(world, fighter, prop, hit, world.Tables.Config.World.Props.CutHeadDeltaV, gear.Label.ToLowerInvariant() + " cut away");
            }
        }

        /// <summary>
        /// helmetSlip(fighter, event) (:7798): what a blow to the head does to the helmet on it (WORLD.helmetOff): its kinetic energy in the slip
        /// and what its hold takes up before it lets go. Null when nothing on his head can come off.
        /// </summary>
        public static HelmetSlipFound HelmetSlip(Config config, Fighter fighter, SimEvent hit)
        {
            GearTraits gear = fighter.Body.Gear;
            if (string.IsNullOrEmpty(gear.HelmetHold) || fighter.HelmetOff != null || hit.Point == null || !(hit.HeadDeltaV > 0)) return null;
            CfgWorldHelmetOff spec = config.World.HelmetOff;
            double[] off = V3.Sub(hit.Point, RootsFeetPlaceholders.Point(fighter.X, P.Head));
            double length = V3.Length(off);
            double h = Js.Max(-1, Js.Min(1, off[1] / (length != 0 && !double.IsNaN(length) ? length : 1)));
            CfgWorldHelmetOffCatch grip = spec.Catch;
            double caught = grip.Base + grip.Rim * JsMath.Exp(-JsMath.Pow((h - grip.RimAt) / grip.RimWidth, 2)) - grip.Seat * Js.Max(0, h - grip.RimAt) + grip.Lift * Js.Max(0, -h);
            double energy = 0.5 * gear.Helmet.Mass * JsMath.Pow(hit.HeadDeltaV.Value * Js.Max(0, caught), 2);
            double joules = ((spec.Holds.Num(gear.HelmetHold) ?? double.NaN) * JsMath.Pow(gear.Helmet.Mass / spec.RefKg, spec.Fit)) / spec.Ease;
            return new HelmetSlipFound { Energy = energy, Joules = spec.Ease > 0 ? joules : double.PositiveInfinity, Hold = gear.HelmetHold, H = h, Caught = caught };
        }

        /// <summary>
        /// knockHelmetOff(world, fighter, event) (:7817): a blow that slips the helmet past what holds it on knocks it off: it flies from his head
        /// as a prop, and for the rest of the fight he is bare-headed.
        /// </summary>
        public static void KnockHelmetOff(World world, Fighter fighter, SimEvent hit)
        {
            HelmetSlipFound slip = HelmetSlip(world.Tables.Config, fighter, hit);
            if (slip == null) return;
            hit.HelmetSlip = slip.Energy / slip.Joules;
            if (slip.Energy < slip.Joules) return;
            BodyModel body = fighter.Body;
            BodyInputs inputs = body.Inputs;
            OutfitDesignHead head = Outfits.OutfitOf(world.Tables, world.Memo, inputs).Look.Head;
            string name = (Outfits.HelmetNameOf(world.Tables, world.Memo, inputs) ?? "helmet").ToLowerInvariant();
            // `{ ...inputs, outfit: { ...inputs.outfit, bareHead: true } }`: new objects, `bareHead` last in the outfit unless it was a key there.
            BodyOutfit outfit = inputs.Outfit != null ? BodyOutfit.JsWith(inputs.Outfit, ("bareHead", (bool?)true)) : BodyOutfit.JsLiteral(("bareHead", (bool?)true));
            BodyInputs bare = BodyInputs.JsWith(inputs, ("outfit", outfit));
            GearTraits now = Outfits.GearTraits(world.Tables, world.Tables.Moves, world.Memo, bare);
            body.HeadEffectiveMass -= body.Gear.Helmet.Mass;
            body.Gear = BareHeadedGear(body.Gear, now);
            ShedHelmetMass(world.Tables, fighter, now.ExtraMass);
            body.Inputs = bare;
            fighter.HelmetOff = new HelmetOff { Time = world.Time, Hold = slip.Hold, Name = name };
            world.WearHeadPiece(fighter);
            fighter.DamageVersion += 1;
            var prop = new Prop
            {
                // (`head: { ...head }`: a copy, its keys in the look's order; `{ ...null }` is `{}`.)
                Kind = "helmet", Owner = fighter.Id, Attached = true, Head = head != null ? OutfitDesignHead.JsWith(head) : OutfitDesignHead.JsLiteral(),
                Radius = HelmetPropRadius, X = RootsFeetPlaceholders.Point(fighter.X, P.Head),
                V = new double[] { 0, 0, 0 }, Spin = new double[] { 0, 0, 0 }, Turn = new double[] { 0, 0, 0 }, Resting = false,
            };
            (world.Props ?? (world.Props = new List<Prop>())).Add(prop);
            hit.Effects.Add(name + " knocked off");
            LaunchProp(world, fighter, prop, hit, hit.HeadDeltaV, name + " knocked off", new Told { Item = name, Icon = HelmetIcon, Hold = slip.Hold });
        }

        /// <summary>
        /// PARITY Deviations, FIX-1 Q1 (D39; oracle2 row fix1-q1-helmet-mass): the helmet knocked off is no longer carried. The source's spread
        /// keeps the kit's `extraMass` (the helmet's share in it: gearTraits' helmShift) and the particle masses buildBody spread it over. The
        /// share comes off as buildBody put it on: extraMass becomes the bare-headed kit's, gearKg and massKg with it, and each particle sheds its
        /// own part (particleMasses of his body's own mass, times the share), as a dropped weapon's mass leaves its hand (addParticleMass). A
        /// man's own `outfit.extraMass` is kept by gearTraits whatever his head wears, so nothing is shed from him.
        /// </summary>
        private static void ShedHelmetMass(Tables t, Fighter fighter, double bareExtraMass)
        {
            BodyModel body = fighter.Body;
            double shed = body.Gear.ExtraMass - bareExtraMass;
            if (shed == 0) return;
            double own = body.BodyMassKg.Value;
            // (Worn by its place, the helmet's weight was the head's: buildBody. A machine's kit was spread over the whole of it.)
            if (body.Load != null)
            {
                Arms.AddParticleMass(fighter, P.Head, -shed * own);
                body.Load.WalkKg -= shed * own * t.ArmourBuild.WalkCost(ArmourPlace.Head);
                body.Load.RunKg -= shed * own * t.ArmourBuild.RunCost(ArmourPlace.Head);
            }
            else
            {
                double[] spread = Bodies.ParticleMasses(t, body.Segments, own);
                for (int index = 0; index < spread.Length; index++) Arms.AddParticleMass(fighter, index, -spread[index] * shed);
            }
            body.Gear.ExtraMass = bareExtraMass;
            body.GearKg = own * bareExtraMass;
            body.MassKg = own + body.GearKg;
            // (And the share a frame's limbs carry behind his blows, buildBody's limbCarry: `limbsCarry` 1 on the exoframes, 0 on armour.)
            double carried = shed * body.Gear.LimbsCarry;
            if (carried == 0) return;
            OrderedMap<string, Segment> s = body.Segments;
            body.LimbKg.LArm -= (s["lUpperArm"].Mass + s["lForearm"].Mass) * carried;
            body.LimbKg.RArm -= (s["rUpperArm"].Mass + s["rForearm"].Mass) * carried;
            body.LimbKg.LLeg -= (s["lThigh"].Mass + s["lShank"].Mass) * carried;
            body.LimbKg.RLeg -= (s["rThigh"].Mass + s["rShank"].Mass) * carried;
        }

        /// <summary>
        /// knockHelmetOff's `body.gear = { ...body.gear, protection, helmet, helmetHold: null, sight, headBulk, helmFace, gaps }` (:7829): a new object,
        /// every key in its place (the census' order, GearTraits' fields), the seven of them the bare-headed kit's (`now`, gearTraits of the bare
        /// inputs), the rest the old gear's values, its objects shared. The spread does not carry `coverCache` (not enumerable, :1119), so the
        /// copy's CoverCache starts empty. Whatever else holds the old gear (`fighter.wading.gear`) keeps it, as in the source.
        /// (Every field, written out: PropsHelmetTests.TheBareHeadedGearKeepsEveryOtherKey fails on a field this list lacks.)
        /// </summary>
        public static GearTraits BareHeadedGear(GearTraits gear, GearTraits now) => new GearTraits
        {
            Foot = gear.Foot,
            Accel = gear.Accel,
            Swing = gear.Swing,
            Balance = gear.Balance,
            HeelLift = gear.HeelLift,
            Kick = gear.Kick,
            ExtraMass = gear.ExtraMass,
            CarriedShare = gear.CarriedShare,
            Protection = now.Protection,
            Metal = gear.Metal,
            Under = gear.Under,
            Deflects = gear.Deflects,
            HandCover = gear.HandCover,
            FootCover = gear.FootCover,
            Cover = gear.Cover,
            HeadLocked = gear.HeadLocked,
            SkillFactor = gear.SkillFactor,
            Poise = gear.Poise,
            Courage = gear.Courage,
            Frenzy = gear.Frenzy,
            Machine = gear.Machine,
            Drill = gear.Drill,
            CutProof = gear.CutProof,
            Fireproof = gear.Fireproof,
            Sight = now.Sight,
            Gaps = now.Gaps,
            HeadBulk = now.HeadBulk,
            Helmet = now.Helmet,
            HelmetHold = null,
            Breastplate = gear.Breastplate,
            HelmFace = now.HelmFace,
            Sidearm = gear.Sidearm,
            Saddle = gear.Saddle,
            Throwable = gear.Throwable,
            Pistol = gear.Pistol,
            Mounted = gear.Mounted,
            Unarmed = gear.Unarmed,
            Bolted = gear.Bolted,
            Spare = gear.Spare,
            Quiver = gear.Quiver,
            EndlessAmmo = gear.EndlessAmmo,
            DamageDealt = gear.DamageDealt,
            Assist = gear.Assist,
            LimbsCarry = gear.LimbsCarry,
            FistBones = gear.FistBones,
        };

        /// <summary>launchProp(world, fighter, prop, event, headDeltaV, effect, told = null) (:7844): a prop leaves the head, along the blow (or simply dropped), spinning.</summary>
        private static void LaunchProp(World world, Fighter fighter, Prop prop, SimEvent hit, double? headDeltaV, string effect, Told told = null)
        {
            HeadgearSpec gear = world.Tables.Outfits.Headgear[prop.Kind] ?? world.Tables.Outfits.Headgear["headset"];
            CfgWorldProps spec = world.Tables.Config.World.Props;
            double[] head = RootsFeetPlaceholders.Point(fighter.X, P.Head);
            prop.Attached = false;
            prop.X = V3.Add(head, new double[] { 0, fighter.Body.Lengths.HeadRadius * 0.6, 0 });
            double[] headVelocity = RootsFeetPlaceholders.Point(fighter.V, P.Head);
            if (hit != null)
            {
                double[] along = V3.Scale(hit.Normal, -1);
                double speed = spec.FlyBase + spec.FlySpeedPerHeadDeltaV * (headDeltaV ?? double.NaN);
                prop.V = V3.Add(V3.Add(headVelocity, V3.Scale(along, speed)), new double[] { 0, spec.FlyUp, 0 });
            }
            else prop.V = V3.Add(headVelocity, new double[] { 0, 0.4, 0 });
            Rng random = world.Rng;
            var spin = new double[3];
            for (int axis = 0; axis < 3; axis += 1) spin[axis] = (random.Next() < 0.5 ? -1 : 1) * (spec.SpinMin + random.Next() * spec.SpinRange);
            prop.Spin = spin;
            world.Events.Add(told == null
                ? new SimEvent { Time = world.Time, Kind = "accessory", Fighter = fighter.Id, Item = prop.Kind, Icon = gear.Icon, Effects = new List<string> { effect } }
                : new SimEvent { Time = world.Time, Kind = "accessory", Fighter = fighter.Id, Item = told.Item, Icon = told.Icon, Helmet = true, Hold = JsValue.Of(told.Hold), Effects = new List<string> { effect } });
        }

        /// <summary>moveProps(world, dt) (:7862), the Props phase: worn props ride on the head; free ones fly, tumble, bounce and settle.</summary>
        public static void MoveProps(World world, double dt)
        {
            CfgWorld w = world.Tables.Config.World;
            CfgWorldProps spec = w.Props;
            List<Prop> props = world.Props;
            if (props == null) return;
            for (int i = 0; i < props.Count; i += 1)
            {
                Prop prop = props[i];
                if (prop.Attached)
                {
                    // (The place it had there written over, once it is one of these: Prop.Worn.)
                    double[] his = world.Fighters[(int)prop.Owner].X;
                    double[] worn = prop.Worn;
                    worn[0] = his[P.Head * 3];
                    worn[1] = his[P.Head * 3 + 1];
                    worn[2] = his[P.Head * 3 + 2];
                    prop.X = worn;
                    continue;
                }
                if (prop.Resting) continue;
                prop.V[1] -= w.Gravity * dt;
                prop.X = V3.Add(prop.X, V3.Scale(prop.V, dt));
                prop.Turn = V3.Add(prop.Turn, V3.Scale(prop.Spin, dt));
                double propFloor = (prop.Radius ?? spec.Radius) + GroundContact.FloorUnder(world.Tables.Config, world.Arena, prop.X[2], prop.X[0], prop.X[1], world.Memo);
                if (prop.X[1] < propFloor)
                {
                    prop.X[1] = propFloor;
                    prop.V = new double[] { prop.V[0] * spec.Slide, -prop.V[1] * spec.Restitution, prop.V[2] * spec.Slide };
                    prop.Spin = V3.Scale(prop.Spin, spec.Slide);
                    if (System.Math.Abs(prop.V[1]) < 0.4 && JsMath.Hypot(prop.V[0], prop.V[2]) < 0.15)
                    {
                        prop.Resting = true;
                        // Flat on the floor, the way it fell.
                        prop.Turn = new double[] { 0, prop.Turn[1], 0 };
                    }
                }
                Arena arena = world.Arena;
                Bounce(prop, spec, 0, arena.HalfX + 0.3, arena.HalfX + 0.3);
                Bounce(prop, spec, 2, arena.Drop != null && arena.Drop.Turned ? arena.Drop.To : arena.HalfZ + 0.3, arena.Drop != null && !arena.Drop.Turned ? arena.Drop.To : arena.HalfZ + 0.3);
            }
        }

        /// <summary>moveProps' walls (:7885-7890): off the arena's side `axis` (beyond `far`, or `half` the other way), back in, bounced.</summary>
        private static void Bounce(Prop prop, CfgWorldProps spec, int axis, double half, double far)
        {
            if (prop.X[axis] > far || prop.X[axis] < -half)
            {
                prop.X[axis] = prop.X[axis] > 0 ? far : -half;
                prop.V[axis] *= -spec.Restitution;
            }
        }
    }
}
