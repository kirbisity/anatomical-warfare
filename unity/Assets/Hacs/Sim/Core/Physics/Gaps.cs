// physics/gaps.js whole (slice C7.4b): the gaps in rigid armour (weapons.js BLADES.gaps), where they really are on this man (gapZoneAt), how
// often a blow put there finds one (gapChance), and what is under it (gapUnder). Pure. BLADES.gaps' zone shapes are of a different generated
// type per part (`zone[part]` and `BLADES.gaps.solid[part]`, an object or an array), so they are read by key, through the records' own Get.
using System.Collections.Generic;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    /// <summary>
    /// gaps.js:29 gapsOf(gear): `{ ...BLADES.gaps, ...gear.gaps }`, the keys the wounds read. A key the kit's gaps hold (present, even undefined)
    /// is the kit's; else BLADES.gaps' (which has no closed, mail, hung or mailMake: undefined).
    /// </summary>
    public sealed class GapsView
    {
        public double? RigidFrom;
        public double? Thrust;
        public double? Swing;
        public double? Lacing;
        public bool? Opens;
        /// <summary>`under`: what is under all its plates (`{ blunt, cut, pierce }`), as a guard.</summary>
        public WoundGuard Under;
        public string[] Closed;
        /// <summary>`mail`: 'all', a list of zone names, or undefined.</summary>
        public JsValue Mail = JsValue.Undefined;
        public TableMap<OutfitGuard> Hung;
        public string MailMake;
        /// <summary>`wide`: the zones no plate of this kit covers at all, open to whatever comes (Unity's own: a gap not named is a chink between plates, to be found).</summary>
        public string[] Wide;
    }

    /// <summary>gaps.js:34 gapTrunkFrame's `{ pelvis, spine, up, left, forward }`.</summary>
    public sealed class GapTrunkFrame
    {
        public double[] Pelvis;
        public double[] Spine;
        public double[] Up;
        public double[] Left;
        public double[] Forward;
    }

    /// <summary>gaps.js:170 expectedGap's `{ found, under, met }` (`met` undefined where the zone is closed: null).</summary>
    public sealed class GapExpectation
    {
        public double Found;
        public WoundGuard Under;
        public bool? Met;
    }

    /// <summary>gaps.js:213 hungOff's `{ under, share }`.</summary>
    public sealed class HungOffResult
    {
        public OutfitGuard Under;
        public double Share;
    }

    public static partial class Gaps
    {
        // gaps.js:12 GAP_DEGREES: GapDegrees, generated (Tools~/gen-physicsconsts.mjs, Physics/PhysicsConsts.g.cs).

        private static double[] GapPoint(Tables t, Fighter fighter, string name) =>
            RootsFeetPlaceholders.Point(fighter.X, ArmourWearFns.Particle(t, name));

        private static double[] SquareTo(double[] v, double[] axis) => V3.Sub(v, V3.Scale(axis, V3.Dot(v, axis)));

        private static bool Contains(string[] list, string value)
        {
            if (list == null) return false;
            for (int i = 0; i < list.Length; i++) if (list[i] == value) return true;
            return false;
        }

        private static bool Flexible(string stuff) => stuff == "mail" || stuff == "cloth";

        /// <summary>gaps.js:25 rigidAt(covered, gear): whether armour at a place has gaps (`rigidFrom`: no kit's own gaps hold it, gapsOf).</summary>
        public static bool RigidAt(Tables t, WoundGuard covered, GearTraits gear) => (covered?.Cut ?? 0) >= t.Weapons.Blades.Gaps.RigidFrom && !Flexible(covered?.Stuff);

        /// <summary>gaps.js:29 gapsOf(gear): the kit's gaps, the defaults with what the kit says of its own.</summary>
        public static GapsView GapsOf(Tables t, GearTraits gear) => gear == null ? MadeGapsOf(t, null) : gear.GapsRead(t) ?? gear.KeepGaps(t, MadeGapsOf(t, gear));

        private static GapsView MadeGapsOf(Tables t, GearTraits gear)
        {
            BladesGaps rule = t.Weapons.Blades.Gaps;
            var view = new GapsView
            {
                RigidFrom = rule.RigidFrom, Thrust = rule.Thrust, Swing = rule.Swing, Lacing = rule.Lacing, Opens = rule.Opens,
                Under = new WoundGuard { Blunt = rule.Under.Blunt, Cut = rule.Under.Cut, Pierce = rule.Under.Pierce },
            };
            OutfitGaps own = gear?.Gaps;
            if (own == null) return view;
            if (own.Has("thrust")) view.Thrust = own.Thrust;
            if (own.Has("swing")) view.Swing = own.Swing;
            if (own.Has("lacing")) view.Lacing = own.Lacing;
            if (own.Has("opens")) view.Opens = own.Opens;
            if (own.Has("under")) view.Under = own.Under == null ? null : new WoundGuard { Blunt = own.Under.Blunt, Cut = own.Under.Cut, Pierce = own.Under.Pierce };
            if (own.Has("closed")) view.Closed = own.Closed;
            if (own.Has("mail")) view.Mail = own.Mail;
            if (own.Has("hung")) view.Hung = own.Hung;
            if (own.Has("mailMake")) view.MailMake = own.MailMake;
            if (own.Has("wide")) view.Wide = own.Wide;
            // (A key of the kit's gaps this view does not carry would be a new key to read: none of outfits.js has one.)
            for (int i = 0; i < own.Keys.Count; i++)
                if (own.Keys[i] is string key && key != "thrust" && key != "swing" && key != "lacing" && key != "opens" && key != "under" && key != "closed" && key != "mail" && key != "hung" && key != "mailMake" && key != "wide")
                    throw new NotPortedException("physics/gaps.js:30 gapsOf: gear.gaps." + key + " has no place in GapsView");
            return view;
        }

        /// <summary>gaps.js:34 gapTrunkFrame(fighter): his trunk's frame from his own landmarks.</summary>
        public static GapTrunkFrame TrunkFrame(Tables t, Fighter fighter)
        {
            double[] pelvis = GapPoint(t, fighter, "pelvis");
            double[] spine = V3.Sub(GapPoint(t, fighter, "neck"), pelvis);
            double[] up = V3.Normalize(spine);
            double[] leftward = V3.Add(V3.Sub(GapPoint(t, fighter, "lShoulder"), GapPoint(t, fighter, "rShoulder")), V3.Sub(GapPoint(t, fighter, "lHip"), GapPoint(t, fighter, "rHip")));
            double[] left = V3.Normalize(SquareTo(leftward, up));
            return new GapTrunkFrame { Pelvis = pelvis, Spine = spine, Up = up, Left = left, Forward = V3.Cross(up, left) };
        }

        /// <summary>gaps.js:44 roundFrom(v, up, forward, left): degrees round from `forward` of the direction `v` about `up`.</summary>
        private static double RoundFrom(double[] v, double[] up, double[] forward, double[] left)
        {
            double[] flat = SquareTo(v, up);
            if (V3.Length(flat) < 1e-6) return 0;
            return System.Math.Abs(JsMath.Atan2(V3.Dot(flat, left), V3.Dot(flat, forward))) * GapDegrees;
        }

        private static bool Within(double value, double[] range) => value >= range[0] && value <= range[1];

        private static double[] Range(TableRecord shape, string key) => (double[])shape.Get(key);

        /// <summary>gaps.js:53 gapOpening(fighter, key, faces, a, axis, frame): the way the side `faces` names opens on a limb, square to it.</summary>
        private static double[] Opening(Tables t, Fighter fighter, string key, string faces, double[] a, double[] axis, GapTrunkFrame frame)
        {
            string side = key.Substring(0, 1);
            string other = side == "l" ? "r" : "l";
            string part = key.Substring(1);
            double[] toward;
            if (faces == "trunk")
            {
                // The inside of the arm: towards the nearest point of his spine.
                double along = Js.Max(0, Js.Min(1, V3.Dot(V3.Sub(a, frame.Pelvis), frame.Spine) / V3.Dot(frame.Spine, frame.Spine)));
                toward = V3.Sub(V3.Add(frame.Pelvis, V3.Scale(frame.Spine, along)), a);
            }
            else if (faces == "inside")
            {
                toward = V3.Sub(GapPoint(t, fighter, other + "Hip"), GapPoint(t, fighter, side + "Hip"));
            }
            else
            {
                // The inside of the bend: the way the bone beyond (or before) the joint folds.
                string joint, beyond;
                switch (part)
                {
                    case "UpperArm": joint = "Elbow"; beyond = "Hand"; break;
                    case "Forearm": joint = "Elbow"; beyond = "Shoulder"; break;
                    case "Thigh": joint = "Knee"; beyond = "Foot"; break;
                    case "Shank": joint = "Knee"; beyond = "Hip"; break;
                    default: throw new NotPortedException("physics/gaps.js:66 gapOpening: no bend for " + part + " (TypeError in JS)");
                }
                toward = V3.Sub(GapPoint(t, fighter, side + beyond), GapPoint(t, fighter, side + joint));
                // Straight, the bend says little: the elbow's crease faces forward, the knee's back.
                if (V3.Length(SquareTo(toward, axis)) < 0.25 * V3.Length(toward)) toward = part.Contains("Arm") ? frame.Forward : V3.Scale(frame.Forward, -1);
            }
            double[] square = SquareTo(toward, axis);
            return V3.Length(square) < 1e-9 ? null : V3.Normalize(square);
        }

        /// <summary>gaps.js:76 inGapShape(fighter, key, shape, point, normal, frame): whether a blow falls in `shape` on part `key`.</summary>
        private static bool InShape(Tables t, Fighter fighter, string key, TableRecord shape, double[] point, double[] normal, GapTrunkFrame frame)
        {
            if (key == "trunk")
            {
                if (!shape.IsUndefined("cap")) return V3.Dot(normal, frame.Up) >= (double)shape.Get("cap");
                double height = V3.Dot(V3.Sub(point, frame.Pelvis), frame.Spine) / V3.Dot(frame.Spine, frame.Spine);
                return Within(height, Range(shape, "height")) && Within(RoundFrom(normal, frame.Up, frame.Forward, frame.Left), Range(shape, "round"));
            }
            if (key == "head")
            {
                double[] up = V3.Normalize(V3.Sub(GapPoint(t, fighter, "head"), GapPoint(t, fighter, "neck")));
                double[] forward = V3.Normalize(SquareTo(frame.Forward, up));
                return Within(V3.Dot(normal, up), Range(shape, "rise")) && Within(RoundFrom(normal, up, forward, V3.Cross(up, forward)), Range(shape, "round"));
            }
            SegmentSpec segment = t.Body.Segments[key];
            double[] a = GapPoint(t, fighter, segment.From);
            double[] bone = V3.Sub(GapPoint(t, fighter, segment.To), a);
            double[] axis = V3.Normalize(bone);
            double alongBone = V3.Dot(V3.Sub(point, a), bone) / V3.Dot(bone, bone);
            if (!Within(alongBone, Range(shape, "along"))) return false;
            double[] toward = Opening(t, fighter, key, (string)shape.Get("faces"), a, axis, frame);
            return toward != null && V3.Dot(normal, toward) >= t.Weapons.Blades.Gaps.Facing;
        }

        /// <summary>`[].concat(value)`: a zone's shape on a part, one or a list (a JsValue for trunk and head, a record for a limb).</summary>
        private static List<TableRecord> Shapes(object value)
        {
            var shapes = new List<TableRecord>();
            if (value is JsValue any) value = any.IsNullish ? null : any.Object;
            if (value is TableRecord one) shapes.Add(one);
            else if (value is TableRecord[] many) shapes.AddRange(many);
            else if (value is System.Array array) for (int i = 0; i < array.Length; i++) shapes.Add((TableRecord)array.GetValue(i));
            return shapes;
        }

        /// <summary>gaps.js:103 gapZoneAt(fighter, key, point, normal): the gap a blow meets where it lands, by name, or null.</summary>
        public static string GapZoneAt(Tables t, Fighter fighter, string key, double[] point, double[] normal)
        {
            GearTraits gear = fighter.Body.Gear;
            GapsView gaps = GapsOf(t, gear);
            string part = key == "head" || key == "trunk" ? key : key.Substring(1);
            GapTrunkFrame frame = TrunkFrame(t, fighter);
            TableMap<BladesGapZone> zones = t.Weapons.Blades.Gaps.Zones;
            for (int i = 0; i < zones.Count; i++)
            {
                string name = zones.KeyAt(i);
                BladesGapZone zone = zones.ValueAt(i);
                object shaped = zone.Get(part);
                if (shaped == null || shaped is JsValue none && none.IsNullish || Contains(gaps.Closed, name)) continue;
                if (!string.IsNullOrEmpty(zone.Helm) && zone.Helm != (gear.HelmFace ?? "open")) continue;
                List<TableRecord> shapes = Shapes(shaped);
                for (int s = 0; s < shapes.Count; s++) if (InShape(t, fighter, key, shapes[s], point, normal, frame)) return name;
            }
            if (!(gaps.Lacing > 0)) return null;
            List<TableRecord> solid = Shapes(t.Weapons.Blades.Gaps.Solid.Get(part));
            for (int s = 0; s < solid.Count; s++) if (InShape(t, fighter, key, solid[s], point, normal, frame)) return null;
            return "lacing";
        }

        /// <summary>How many degrees round from straight ahead of his trunk a surface faces.</summary>
        internal static double RoundOf(Tables t, Fighter fighter, double[] normal)
        {
            GapTrunkFrame frame = TrunkFrame(t, fighter);
            return RoundFrom(normal, frame.Up, frame.Forward, frame.Left);
        }

        /// <summary>How squarely a surface of the limb at <paramref name="key"/> faces the side `faces` names (a gap's: trunk, inside, crease); -1 where there is no such side.</summary>
        internal static double TowardOpening(Tables t, Fighter fighter, string key, string faces, double[] normal)
        {
            SegmentSpec segment = t.Body.Segments[key];
            double[] a = GapPoint(t, fighter, segment.From);
            double[] toward = Opening(t, fighter, key, faces, a, V3.Normalize(V3.Sub(GapPoint(t, fighter, segment.To), a)), TrunkFrame(t, fighter));
            return toward == null ? -1 : V3.Dot(normal, toward);
        }

        /// <summary>Whether no plate of this kit covers gap `zone` (`gaps.wide`): what comes there meets what is under it, not found but met.</summary>
        public static bool IsWide(Tables t, GearTraits gear, string zone) => !string.IsNullOrEmpty(zone) && Contains(GapsOf(t, gear).Wide, zone);

        /// <summary>gaps.js:123 gapChance(gear, zone, mode): how often a blow landing in gap `zone` of this kit finds the opening (always, where it is wide).</summary>
        public static double GapChance(Tables t, GearTraits gear, string zone, string mode)
        {
            if (string.IsNullOrEmpty(zone)) return 0;
            GapsView gaps = GapsOf(t, gear);
            if (Contains(gaps.Wide, zone)) return 1;
            if (zone == "lacing") return mode == "thrust" ? N(gaps.Thrust) * N(gaps.Lacing) : 0;
            BladesGapZone spec = t.Weapons.Blades.Gaps.Zones[zone];
            // (An open face: bare as much of it as the helmet leaves bare, not found.)
            if (spec.Open.HasValue && spec.Open.Value != 0 && !double.IsNaN(spec.Open.Value)) return gear.Helmet?.FaceOpen ?? spec.Open.Value;
            if (mode == "thrust") return N(gaps.Thrust);
            return spec.Edge == true && !gear.CutProof ? N(gaps.Swing) : 0;
        }

        private static double N(double? x) => x ?? double.NaN;

        /// <summary>gaps.js:139 gapUnder(gear, zone, covered): what a blow into gap `zone` of this kit meets, never more than the armour there.</summary>
        public static WoundGuard GapUnder(Tables t, GearTraits gear, string zone, WoundGuard covered)
        {
            GapsView gaps = GapsOf(t, gear);
            BladesGapZone spec = zone != null ? t.Weapons.Blades.Gaps.Zones[zone] : null;
            bool specUnder = !string.IsNullOrEmpty(spec?.Under);
            bool mailed;
            if (gaps.Mail.Kind == JsKind.String && gaps.Mail.Text == "all") mailed = !specUnder;
            else if (gaps.Mail.Object is string[] mailZones) mailed = Contains(mailZones, zone);
            else if (gaps.Mail.Kind == JsKind.String) mailed = gaps.Mail.Text.Contains(zone ?? "undefined");
            else if (gaps.Mail.IsNullish) mailed = false;
            else throw new NotPortedException("physics/gaps.js:142 gapUnder: gaps.mail of kind " + gaps.Mail.Kind);
            // (A layer worn under the whole kit, outfits.js UNDER_ARMOUR, lies under the gaps it reaches: a mail shirt under the coat.)
            bool layered = !specUnder && Contains(gear.Under?.Zones, zone);
            double? blunt, cut, pierce;
            if (mailed) { BladesGapLayer layer = t.Weapons.Blades.Gaps.Layers[gaps.MailMake ?? "mail"]; blunt = layer.Blunt; cut = layer.Cut; pierce = layer.Pierce; }
            else if (specUnder) { BladesGapLayer layer = t.Weapons.Blades.Gaps.Layers[spec.Under]; blunt = layer.Blunt; cut = layer.Cut; pierce = layer.Pierce; }
            else if (layered) { OutfitGuard guard = gear.Under.Guard; blunt = guard.Blunt; cut = guard.Cut; pierce = guard.Pierce; }
            else { blunt = gaps.Under.Blunt; cut = gaps.Under.Cut; pierce = gaps.Under.Pierce; }
            return new WoundGuard
            {
                Blunt = Js.Min(blunt ?? 0, covered.Blunt ?? 0),
                Cut = Js.Min(cut ?? 0, covered.Cut ?? 0),
                Pierce = Js.Min(pierce ?? 0, covered.Pierce ?? 0),
            };
        }

        /// <summary>gaps.js:157 markGap(gear, mark): the gap a point laid on mark `mark` is at in this kit, or null.</summary>
        public static string MarkGap(Tables t, GearTraits gear, string mark)
        {
            object named = t.Weapons.Blades.Gaps.Marks.Get(mark);
            string face = gear.HelmFace ?? "open";
            string zone = named is TableRecord byFace ? byFace.Get(face) as string : named as string;
            if (string.IsNullOrEmpty(zone) || Contains(GapsOf(t, gear).Closed, zone)) return null;
            string helm = t.Weapons.Blades.Gaps.Zones[zone]?.Helm;
            return !string.IsNullOrEmpty(helm) && helm != face ? null : zone;
        }

        /// <summary>gaps.js:170 expectedGap(gear, key, mode, covered): in expectation, the share of blows at `key` meeting a gap, and what is under it.</summary>
        public static GapExpectation ExpectedGap(Tables t, GearTraits gear, string key, string mode, WoundGuard covered)
        {
            BladesGapsAimed aimed = t.Weapons.Blades.Gaps.Aimed;
            string face = gear.HelmFace ?? "open";
            string part = key == "head" || key == "trunk" ? key : "limb";
            double share = part == "head" ? (aimed.Head.Get(face) is double byFace ? byFace : 0) : part == "trunk" ? aimed.Trunk : aimed.Limb;
            string zone = part == "head" ? (face == "open" ? "face" : "neck") : part == "trunk" ? "armpit" : "elbow";
            if (Contains(GapsOf(t, gear).Closed, zone)) return new GapExpectation { Found = 0, Under = covered, Met = null };
            // (`met`: an open face, met as often as it is bare, not found by the striker's art.)
            double? open = t.Weapons.Blades.Gaps.Zones[zone].Open;
            return new GapExpectation { Found = share * GapChance(t, gear, zone, mode), Under = GapUnder(t, gear, zone, covered), Met = open.HasValue && open.Value != 0 && !double.IsNaN(open.Value) };
        }

        /// <summary>gaps.js:182 armRaised(fighter, side): how far (0..1) his arm on `side` is raised from hanging at his side.</summary>
        public static double ArmRaised(Tables t, Fighter fighter, string side)
        {
            BladesGapsExposure rule = t.Weapons.Blades.Gaps.Exposure;
            GapTrunkFrame frame = TrunkFrame(t, fighter);
            double[] arm = V3.Sub(GapPoint(t, fighter, side + "Elbow"), GapPoint(t, fighter, side + "Shoulder"));
            double length = V3.Length(arm);
            if (length < 1e-6) return 0;
            double raised = JsMath.Acos(Js.Max(-1, Js.Min(1, -V3.Dot(arm, frame.Up) / length)));
            return Js.Max(0, Js.Min(1, (raised - rule.From) / (rule.To - rule.From)));
        }

        /// <summary>gaps.js:193 sideOf(fighter, key, point): the side of him a blow at `point` on part `key` is on.</summary>
        private static string SideOf(Tables t, Fighter fighter, string key, double[] point)
        {
            if (key != "trunk" && key != "head") return key.Substring(0, 1);
            GapTrunkFrame frame = TrunkFrame(t, fighter);
            return V3.Dot(V3.Sub(point, frame.Pelvis), frame.Left) >= 0 ? "l" : "r";
        }

        /// <summary>gaps.js:203 gapExposure(fighter, key, zone, point): the share of blows in gap `zone` that meet it opened by his own raised arm.</summary>
        public static double GapExposure(Tables t, Fighter fighter, string key, string zone, double[] point)
        {
            object byZone = zone == null ? null : t.Weapons.Blades.Gaps.Exposure.Zones.Get(zone);
            double share = byZone is double value ? value : 0;
            if (!(share != 0 && !double.IsNaN(share)) || GapsOf(t, fighter.Body.Gear).Opens != true) return 0;
            return share * ArmRaised(t, fighter, SideOf(t, fighter, key, point));
        }

        /// <summary>gaps.js:213 hungOff(fighter, key): armour hung beside the limb at part `key`, what is under it and the share that meets it; or null.</summary>
        public static HungOffResult HungOff(Tables t, Fighter fighter, string key)
        {
            TableMap<OutfitGuard> hung = GapsOf(t, fighter.Body.Gear).Hung;
            if (hung == null || key == "trunk" || key == "head") return null;
            OutfitGuard under = hung[key] ?? hung[key.Substring(1)];
            return under != null ? new HungOffResult { Under = under, Share = ArmRaised(t, fighter, key.Substring(0, 1)) } : null;
        }
    }
}
