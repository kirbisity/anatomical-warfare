// src/finisher.js:113-301, the gap looked for (slice C8f, A10): REGIONS, regionPoint, stops, stopsIn, firstMet, lineIn, lineFrom, planFinisher,
// nearerShoulder, bodyFrame, leastProtected, line for line. Tables: d.Finisher (FINISHER); the kit's protection is TA8's Arms.ProtectionAt read
// as the gaps read it (WoundGuard.Of), physics/gaps.js is Gaps, capsules and capsuleEnds Capsules, shieldDisc WeaponPose.ShieldDisc.
//
// REGIONS (finisher.js:115) is a module-private constant whose entries the source holds by reference: `fighter.finisher.entry` and its plan's
// `entry` ARE an entry of REGIONS, and planFinisher compares `entry !== current.entry`. A C# static may hold no mutable object (the
// architecture's rule) and a record cannot hold a reference to a module's private constant, so here an entry of REGIONS is an Entry made by
// RegionEntry, and two entries are the same REGIONS entry when their region is (SameRegion): every entry planFinisher meets as `current.entry`
// is one of REGIONS in the source (settleAim is reached only by a ground finisher, whose entry is REGIONS', finisher.js:588; an execution's
// copy `{ ...blow.entry, move }` never reaches it, :718, :749), and REGIONS' regions are distinct. A record shares one REGIONS entry between
// every place that holds it (two men's finishers at the throat hold one object): FinisherFns.Start.cs keeps that (OneRegion).
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.AI
{
    /// <summary>finisher.js:167 firstMet's result `{ key, point, normal }`: the part met ('shield' for his shield: `normal` null), the point on the line.</summary>
    public sealed class FirstMetHit
    {
        public string Key;
        public double[] Point;
        public double[] Normal;
    }

    /// <summary>finisher.js:218 lineIn's and :228 lineFrom's result `{ stops, zone, key }` (lineIn's is `{ ...centre, stops }`: the same keys).</summary>
    public sealed class FinisherLine
    {
        public double Stops;
        public string Zone;
        public string Key;
    }

    /// <summary>finisher.js:282 bodyFrame's result `{ along, across }`: unit 2-vectors (x, z).</summary>
    public sealed class BodyFrameOf
    {
        public double[] Along;
        public double[] Across;
    }

    /// <summary>finisher.js:245 planFinisher's options `{ places = FINISHER.kneelAlong, sides = null, kneeling = null, current = null }` (null: absent).</summary>
    public sealed class PlanFinisherOptions
    {
        /// <summary>`places`: each a share along (null: kneelingPlace's own), FINISHER.kneelAlong where absent.</summary>
        public double?[] Places;
        public double[] Sides;
        public double[] Kneeling;
        /// <summary>`current`: the finisher's state (settleAim passes it), read for `entry` and `shoulder`.</summary>
        public Finisher Current;
        /// <summary>(Unity's own.) Places not to be tried (Finisher.Skidded).</summary>
        internal int Skidded;
    }

    public static partial class FinisherFns
    {
        // ---- finisher.js:115 REGIONS ---------------------------------------------------------------------------------------------------------

        /// <summary>REGIONS.length.</summary>
        public const int RegionCount = 5;

        /// <summary>REGIONS[index], a new Entry: `{ region, key, move, zone }` (the breast `{ region, key, move, gap: false }`).</summary>
        public static Entry RegionEntry(int index)
        {
            switch (index)
            {
                case 0: return new Entry { Region = "throat", Key = "head", Move = "execute", Zone = "neck" };
                // The face: an open helmet's face, a closed helm's sights (a rondel's point put through the slit; the zone by the helm, `sights`).
                case 1: return new Entry { Region = "face", Key = "head", Move = "execute", Zone = "sights" };
                case 2: return new Entry { Region = "armpit", Key = "trunk", Move = "execute", Zone = "armpit" };
                // The middle of the breast, over the heart: no gap is sought (`gap` false: a finisher aimed elsewhere than the gap).
                case 3: return new Entry { Region = "breast", Key = "trunk", Move = "execute", Gap = false };
                case 4: return new Entry { Region = "groin", Key = "trunk", Move = "execute", Zone = "groin" };
                default: throw new System.ArgumentOutOfRangeException(nameof(index));
            }
        }

        /// <summary>REGIONS.findIndex((entry) =&gt; entry.region === region), -1 if none.</summary>
        public static int RegionIndex(string region)
        {
            switch (region)
            {
                case "throat": return 0;
                case "face": return 1;
                case "armpit": return 2;
                case "breast": return 3;
                case "groin": return 4;
                default: return -1;
            }
        }

        /// <summary>`a === b` for two entries of REGIONS (the file's header): the same region.</summary>
        public static bool SameRegion(Entry a, Entry b) => ReferenceEquals(a, b) || (a != null && b != null && a.Region == b.Region);

        // ---- finisher.js:131 regionPoint -------------------------------------------------------------------------------------------------------

        private static double[] PointOf(Fighter man, int index) => Fighters.Point(man.X, index);

        /// <summary>
        /// Where on a man lying a region is (a world point), aimed at the middle of the part it is in (the head's centre, the trunk's axis): the
        /// point meets the surface of it first, wherever it comes in from. The armpit is the trunk's upper side nearer `from` (or `shoulder`'s).
        /// </summary>
        public static double[] RegionPoint(Fighter target, string region, double[] from, string shoulder = null)
        {
            double[] neck = PointOf(target, P.Neck);
            double[] pelvis = PointOf(target, P.Pelvis);
            if (region == "throat") return V3.Lerp(PointOf(target, P.Head), neck, 0.2);
            // (The face: the head's centre, the point coming in at the face if the line to it does, physics/gaps.js says which.)
            if (region == "face") return PointOf(target, P.Head);
            if (region == "groin") return V3.Lerp(pelvis, neck, 0.05);
            if (region == "breast") return V3.Lerp(pelvis, neck, 0.6);
            double[] left = PointOf(target, P.LShoulder);
            double[] right = PointOf(target, P.RShoulder);
            // (The armpit he chose, `shoulder` 'l' or 'r'; else the one nearer `from`.)
            double[] near = !string.IsNullOrEmpty(shoulder) ? (shoulder == "l" ? left : right) : V3.Length(V3.Sub(left, from)) < V3.Length(V3.Sub(right, from)) ? left : right;
            return V3.Lerp(V3.Lerp(pelvis, neck, 0.72), near, 0.2);
        }

        // ---- finisher.js:150 stops, :158 stopsIn ----------------------------------------------------------------------------------------------

        /// <summary>The face's gap is the helm's: its sights if closed, the face if open; a sealed one has none (`{ closed, open }[helmFace ?? 'open'] ?? null`).</summary>
        private static string FaceZone(GearTraits gear)
        {
            string face = gear.HelmFace ?? "open";
            return face == "closed" ? "visor" : face == "open" ? "face" : null;
        }

        /// <summary>
        /// What the kit says of a place a point goes to: the share of a thrust it stops, allowing for the gap in rigid armour there (physics/gaps.js:
        /// its `zone`, if the kit has it) found `gap` of the time, and what is under it (a mail voider, the doublet).
        /// </summary>
        public static double Stops(AiData d, Tables t, Fighter target, Entry entry)
        {
            GearTraits gear = target.Body.Gear;
            string zone = entry.Zone == "sights" ? FaceZone(gear) : entry.Zone;
            return StopsIn(d, t, gear, entry.Key, zone);
        }

        /// <summary>The share of a thrust the kit stops on part `key`, put into the gap `zone` there (or null: none) `FINISHER.profile.gap` of the time.</summary>
        public static double StopsIn(AiData d, Tables t, GearTraits gear, string key, string zone)
        {
            WoundGuard covered = WoundGuard.Of(Arms.ProtectionAt(t, gear, key));
            GapsView gaps = Gaps.GapsOf(t, gear);
            double pierce = covered.Pierce ?? 0;
            if (!Gaps.RigidAt(t, covered, gear) || string.IsNullOrEmpty(zone) || (gaps.Closed != null && System.Array.IndexOf(gaps.Closed, zone) >= 0)) return pierce;
            double gap = d.Finisher.Finisher.Profile.Gap;
            return pierce * (1 - gap) + (Gaps.GapUnder(t, gear, zone, covered).Pierce ?? 0) * gap;
        }

        // ---- finisher.js:170 firstMet --------------------------------------------------------------------------------------------------------

        /// <summary>
        /// What the line from `from` to `to` meets first on the man (a world point each): the part of him (or 'shield'), or null if nothing. Walked
        /// in centimetres: the first place it comes within a part's skin and `FINISHER.clear`.
        /// </summary>
        public static FirstMetHit FirstMet(AiData d, Tables t, Fighter target, double[] from, double[] to)
        {
            double length = V3.Length(V3.Sub(to, from));
            double clear = d.Finisher.Finisher.Clear;
            List<CapsuleCacheList> capsules = Capsules.Of(t, target);
            // (Each capsule's axis as numbers in one flat array: its first end, the way to its second (V3.Sub of the ends), that squared, and the
            // radius and clear. The arithmetic of CapsuleEnds, V3.Lerp and V3.Sub in their order, with no array per end or per step.)
            int count = capsules.Count;
            System.Span<double> axis = stackalloc double[count * 8];
            double[] body = target.X;
            for (int i = 0; i < count; i++)
            {
                CapsuleCacheList capsule = capsules[i];
                int aAt = (int)capsule.A * 3;
                int bAt = (int)capsule.B * 3;
                double ax = body[aAt], ay = body[aAt + 1], az = body[aAt + 2];
                double ex = body[bAt], ey = body[bAt + 1], ez = body[bAt + 2];
                double bLength = capsule.BLength ?? 0;
                if (bLength != 0 && !double.IsNaN(bLength))
                {
                    double lx = ax + (ex - ax) * bLength;
                    double ly = ay + (ey - ay) * bLength;
                    double lz = az + (ez - az) * bLength;
                    ex = lx;
                    ey = ly;
                    ez = lz;
                }
                int k = i * 8;
                axis[k] = ax;
                axis[k + 1] = ay;
                axis[k + 2] = az;
                axis[k + 3] = ex - ax;
                axis[k + 4] = ey - ay;
                axis[k + 5] = ez - az;
                axis[k + 6] = axis[k + 3] * axis[k + 3] + axis[k + 4] * axis[k + 4] + axis[k + 5] * axis[k + 5];
                axis[k + 7] = capsule.Radius + clear;
            }
            // His shield, if he still has it on his arm: where the line crosses its disc, if it does.
            double shieldAt = double.PositiveInfinity;
            if (target.Shield != null)
            {
                ShieldDisc disc = WeaponPose.ShieldDisc(t, target);
                double[] way = V3.Sub(to, from);
                double across = V3.Dot(way, disc.Normal);
                if (System.Math.Abs(across) > 1e-9)
                {
                    double s = V3.Dot(V3.Sub(disc.Centre, from), disc.Normal) / across;
                    // (`<= disc.radius`: an undefined radius (shieldReach's) is never reached.)
                    if (s >= 0 && s <= 1 && disc.Radius.HasValue && V3.Length(V3.Sub(V3.Add(from, V3.Scale(way, s)), disc.Centre)) <= disc.Radius.Value) shieldAt = s;
                }
            }
            double steps = Js.Max(1, System.Math.Ceiling(length / 0.01));
            double fx = from[0], fy = from[1], fz = from[2];
            double wx = to[0] - fx, wy = to[1] - fy, wz = to[2] - fz;
            for (double step = 0; step <= steps; step += 1)
            {
                double s = step / steps;
                if (s >= shieldAt) return new FirstMetHit { Key = "shield", Point = V3.Lerp(from, to, shieldAt), Normal = null };
                double px = fx + wx * s, py = fy + wy * s, pz = fz + wz * s; // V3.Lerp(from, to, s)
                for (int p = 0; p < count; p++)
                {
                    int k = p * 8;
                    double span = axis[k + 6];
                    double along = span < 1e-12 ? 0 : Js.Max(0, Js.Min(1, ((px - axis[k]) * axis[k + 3] + (py - axis[k + 1]) * axis[k + 4] + (pz - axis[k + 2]) * axis[k + 5]) / span));
                    double ox = px - (axis[k] + axis[k + 3] * along);
                    double oy = py - (axis[k + 1] + axis[k + 4] * along);
                    double oz = pz - (axis[k + 2] + axis[k + 5] * along);
                    if (JsMath.Sqrt(ox * ox + oy * oy + oz * oz) <= axis[k + 7]) return new FirstMetHit { Key = capsules[p].Key, Point = new[] { px, py, pz }, Normal = V3.Normalize(new[] { ox, oy, oz }) };
                }
            }
            return null;
        }

        // ---- finisher.js:218 lineIn, :228 lineFrom ---------------------------------------------------------------------------------------------

        /// <summary>
        /// How a point put to `aim` from the hand at `hand` goes in: null if the line meets his arm, his leg or his shield first (or nothing); else
        /// what stops it there, the gap and the part. The lines from round the hand (FINISHER.spread) are taken too, and the place is as good as
        /// the clear ones are on the whole (the one from the hand itself must be clear).
        /// </summary>
        public static FinisherLine LineIn(AiData d, Tables t, Fighter target, double[] hand, double[] aim, bool gaps = true)
        {
            FinisherLine centre = LineFrom(d, t, target, hand, aim, gaps);
            if (centre == null) return null;
            double spread = d.Finisher.Finisher.Spread;
            double[][] offsets = { new[] { spread, 0, 0 }, new[] { -spread, 0, 0 }, new[] { 0, 0, spread }, new[] { 0, 0, -spread } };
            // (`[centre, ...others.filter(Boolean)]`, summed from 0 in that order.)
            double sum = 0 + centre.Stops;
            int count = 1;
            var others = new FinisherLine[offsets.Length];
            for (int i = 0; i < offsets.Length; i++) others[i] = LineFrom(d, t, target, V3.Add(hand, offsets[i]), aim, gaps);
            for (int i = 0; i < others.Length; i++)
            {
                if (others[i] == null) continue;
                sum += others[i].Stops;
                count += 1;
            }
            return new FinisherLine { Stops = sum / count, Zone = centre.Zone, Key = centre.Key };
        }

        /// <summary>One line's way in (lineIn).</summary>
        public static FinisherLine LineFrom(AiData d, Tables t, Fighter target, double[] hand, double[] aim, bool gaps)
        {
            // (Run on through the place a little: a point aimed at the middle of the part meets its skin before.)
            FirstMetHit met = FirstMet(d, t, target, hand, V3.Add(aim, V3.Scale(V3.Normalize(V3.Sub(aim, hand)), 0.1)));
            if (met == null || (met.Key != "head" && met.Key != "trunk")) return null;
            GearTraits gear = target.Body.Gear;
            WoundGuard covered = WoundGuard.Of(Arms.ProtectionAt(t, gear, met.Key));
            bool rigid = Gaps.RigidAt(t, covered, gear);
            string zone = rigid && gaps ? Gaps.GapZoneAt(t, target, met.Key, met.Point, met.Normal) : null;
            return new FinisherLine { Stops = StopsIn(d, t, gear, met.Key, zone), Zone = zone, Key = met.Key };
        }

        // ---- finisher.js:245 planFinisher ------------------------------------------------------------------------------------------------------

        /// <summary>
        /// Looking for the gap: of the places a point is put to (REGIONS) from each place he might kneel on his side of the man (FINISHER.kneelAlong;
        /// `sides` to look from others, `kneeling` a world point he already kneels at), the one whose line from his hand meets the man's head or
        /// body where his armour stops it least; alike, the place as he comes first, then REGIONS' order. A new Plan (its `entry` an entry of
        /// REGIONS, `current.entry` itself where that is the one), or null if every line is blocked.
        /// </summary>
        public static Plan PlanFinisher(AiData d, Tables t, Fighter fighter, Fighter target, PlanFinisherOptions options = null)
        {
            FinisherTable spec = d.Finisher.Finisher;
            double?[] places = options?.Places ?? spec.KneelAlong;
            double[] sides = options?.Sides;
            double[] kneeling = options?.Kneeling;
            Finisher current = options?.Current;
            double[] hips = PointOf(fighter, P.Pelvis);
            BodyFrameOf frame = BodyFrame(target);
            double[] chest = V3.Lerp(PointOf(target, P.Pelvis), PointOf(target, P.Neck), 0.6);
            double near = (hips[0] - chest[0]) * frame.Across[0] + (hips[2] - chest[2]) * frame.Across[1] >= 0 ? 1 : -1;
            // (The place he is already putting it to, `current` { entry, shoulder }, looked at first: alike, he keeps to it.)
            var order = new List<Entry>();
            if (current != null)
            {
                order.Add(current.Entry);
                for (int i = 0; i < RegionCount; i++)
                {
                    Entry entry = RegionEntry(i);
                    if (!SameRegion(entry, current.Entry)) order.Add(entry);
                }
            }
            else for (int i = 0; i < RegionCount; i++) order.Add(RegionEntry(i));
            double[] lookFrom = sides ?? new[] { near };
            Plan best = null;
            for (int s = 0; s < lookFrom.Length; s++)
            {
                double side = lookFrom[s];
                for (int a = 0; a < places.Length; a++)
                {
                    double? along = places[a];
                    for (int e = 0; e < order.Count; e++)
                    {
                        Entry entry = order[e];
                        if (options != null && (options.Skidded & 1 << RegionIndex(entry.Region)) != 0) continue;
                        // (The armpit on the side he kneels; kneeling, the other places are the same from either side.)
                        if (kneeling != null && side != lookFrom[0] && entry.Region != "armpit") continue;
                        double[] flank = { chest[0] + frame.Across[0] * side, chest[1], chest[2] + frame.Across[1] * side };
                        string shoulder = entry.Region == "armpit" ? NearerShoulder(target, flank) : null;
                        if (current != null && SameRegion(entry, current.Entry) && !string.IsNullOrEmpty(current.Shoulder) && shoulder != current.Shoulder) continue;
                        double[] aim = RegionPoint(target, entry.Region, flank, shoulder);
                        // (Kneeling already, `kneeling`: from where he is.)
                        double[] place = kneeling ?? KneelingPlace(d, fighter, target, aim, along, side);
                        FinisherLine line = LineIn(d, t, target, HandFrom(d, place, aim), aim, entry.Gap != false);
                        if (line == null) continue;
                        double walk = JsMath.Hypot(place[0] - hips[0], place[2] - hips[2]);
                        double score = line.Stops + spec.Walk * walk;
                        if (best == null || score < best.Score - spec.Alike)
                            best = new Plan { Entry = entry, Shoulder = shoulder, Side = side, Along = along, Stops = line.Stops, Zone = line.Zone, Key = line.Key, Score = score };
                    }
                }
            }
            return best;
        }

        // ---- finisher.js:276 nearerShoulder, :282 bodyFrame, :290 leastProtected --------------------------------------------------------------

        /// <summary>Which of his shoulders, 'l' or 'r', is nearer a world point.</summary>
        public static string NearerShoulder(Fighter target, double[] from)
        {
            double left = V3.Length(V3.Sub(PointOf(target, P.LShoulder), from));
            double right = V3.Length(V3.Sub(PointOf(target, P.RShoulder), from));
            return left <= right ? "l" : "r";
        }

        /// <summary>A man lying's frame on the floor: along him (hips to neck) and across him, unit 2-vectors (x, z).</summary>
        public static BodyFrameOf BodyFrame(Fighter target)
        {
            double[] spine = V3.Sub(PointOf(target, P.Neck), PointOf(target, P.Pelvis));
            double flat = JsMath.Hypot(spine[0], spine[2]);
            double[] along = flat > 0.15 ? new[] { spine[0] / flat, spine[2] / flat } : new[] { JsMath.Cos(target.Yaw), -JsMath.Sin(target.Yaw) };
            return new BodyFrameOf { Along = along, Across = new[] { -along[1], along[0] } };
        }

        /// <summary>The least protected place on him to put a point (a new entry of REGIONS). Alike, the throat first.</summary>
        public static Entry LeastProtected(AiData d, Tables t, Fighter target)
        {
            Entry best = null;
            double bestStops = double.PositiveInfinity;
            for (int i = 0; i < RegionCount; i++)
            {
                Entry entry = RegionEntry(i);
                double score = Stops(d, t, target, entry);
                if (score < bestStops - 0.05)
                {
                    best = entry;
                    bestStops = score;
                }
            }
            return best;
        }
    }
}
