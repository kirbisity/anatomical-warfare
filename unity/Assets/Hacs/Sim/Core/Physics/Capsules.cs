// src/physics.js:7894-7971 (slice C7.3a): the capsules a glove can hit or a body can lean on, cached on the fighter
// (fighter.capsuleCache), and the two measures on them. physics.js:110 STRUCK (the struck parts, in order) is read here as Struck(i).
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static class Capsules
    {
        /// <summary>physics.js:110 STRUCK.length.</summary>
        private const int StruckCount = 10;

        /// <summary>physics.js:110 STRUCK[i]: 'head', 'trunk', 'lForearm', 'rForearm', 'lUpperArm', 'rUpperArm', 'lThigh', 'rThigh', 'lShank', 'rShank'.</summary>
        private static string Struck(int i)
        {
            switch (i)
            {
                case 0: return "head";
                case 1: return "trunk";
                case 2: return "lForearm";
                case 3: return "rForearm";
                case 4: return "lUpperArm";
                case 5: return "rUpperArm";
                case 6: return "lThigh";
                case 7: return "rThigh";
                case 8: return "lShank";
                default: return "rShank";
            }
        }

        /// <summary>
        /// capsules(fighter) (:7897): the capsules a glove can hit or a body can lean on. They depend only on the body and what has been cut
        /// off it: built once (a new capsuleCache, its shoulders and bladeList undefined), then shared by every contact test.
        /// </summary>
        public static System.Collections.Generic.List<CapsuleCacheList> Of(Tables tables, Fighter fighter)
        {
            double cut = fighter.SeveredCapsules?.Count ?? 0;
            if (fighter.CapsuleCache != null && fighter.CapsuleCache.Body == fighter.Body && fighter.CapsuleCache.Cut == cut) return fighter.CapsuleCache.ListValue;
            System.Collections.Generic.List<CapsuleCacheList> built = BuildCapsules(tables, fighter);
            var list = new System.Collections.Generic.List<CapsuleCacheList>();
            for (int i = 0; i < built.Count; i += 1)
                if (!(fighter.SeveredCapsules != null && fighter.SeveredCapsules.Contains(built[i].Key))) list.Add(built[i]);
            // (Object.fromEntries: a plain object, a later entry of a key over an earlier one.)
            var byKey = new OrderedMap<string, CapsuleCacheList>(jsObjectKeys: true);
            for (int i = 0; i < list.Count; i += 1) byKey[list[i].Key] = list[i];
            fighter.CapsuleCache = new CapsuleCache { Body = fighter.Body, Cut = cut, ListValue = list, ByKey = byKey, Shoulders = null, BladeList = null };
            return list;
        }

        /// <summary>
        /// bladeCapsules(fighter) (:7918): the parts a weapon can meet, his capsules and his neck (a column from the root of the neck to
        /// under the skull, the head's part), kept on the cache.
        /// </summary>
        public static System.Collections.Generic.List<CapsuleCacheList> BladeCapsules(Tables tables, Fighter fighter)
        {
            System.Collections.Generic.List<CapsuleCacheList> list = Of(tables, fighter);
            CapsuleCache cache = fighter.CapsuleCache;
            if (cache.BladeList != null) return cache.BladeList;
            if (cache.ByKey.TryGetValue("head", out CapsuleCacheList head) && head != null)
            {
                var blade = new System.Collections.Generic.List<CapsuleCacheList>(list);
                blade.Add(new CapsuleCacheList { Key = "head", Contact = "neck", Neck = true, A = P.Neck, B = P.Head, Radius = NeckRadius(tables, fighter.Body) });
                cache.BladeList = blade;
            }
            else cache.BladeList = list;
            return cache.BladeList;
        }

        /// <summary>neckRadius(body) (:7928): the radius of his neck as a round column (m), its section's area as a circle.</summary>
        public static double NeckRadius(Tables tables, BodyModel body)
        {
            BladesNeckCut neck = tables.Weapons.Blades.NeckCut;
            Segment head = body.Segments["head"];
            double heightM = body.Inputs.HeightCm / 100;
            double length = neck.Length * heightM;
            double area = (head.Tissue.Muscle * neck.Muscle) / 1060 / length + (head.Tissue.Fat * neck.Fat) / 900 / length + (neck.Viscera + neck.Bone) * JsMath.Pow(heightM / 1.75, 2);
            return Js.Min(body.Lengths.HeadRadius * 0.8, JsMath.Sqrt(area / System.Math.PI));
        }

        /// <summary>buildCapsules(fighter) (:7937): one capsule per struck part, each a new object.</summary>
        private static System.Collections.Generic.List<CapsuleCacheList> BuildCapsules(Tables tables, Fighter fighter)
        {
            var segments = fighter.Body.Segments;
            var list = new System.Collections.Generic.List<CapsuleCacheList>(StruckCount);
            for (int i = 0; i < StruckCount; i += 1)
            {
                string key = Struck(i);
                if (key == "head")
                {
                    list.Add(new CapsuleCacheList { Key = key, A = P.Head, B = P.Head, Radius = fighter.Body.Lengths.HeadRadius });
                    continue;
                }
                SegmentSpec segment = tables.Body.Segments[key];
                int from = System.Array.IndexOf(tables.Body.Particles, segment.From);
                int to = System.Array.IndexOf(tables.Body.Particles, segment.To);
                if (key == "trunk")
                {
                    // The chest is wider than it is deep; a round capsule as wide as the chest would stick out in front of the face. Use
                    // the depth, and stop the top cap at the collarbones so it cannot cover the chin.
                    double radius = segments["trunk"].SkinRadius * 0.78;
                    list.Add(new CapsuleCacheList { Key = key, A = from, B = to, Radius = radius, BLength = 1 - (radius * 0.9) / segments["trunk"].Length });
                    continue;
                }
                list.Add(new CapsuleCacheList { Key = key, A = from, B = to, Radius = segments[key].SkinRadius, Leg = key.Contains("Thigh") || key.Contains("Shank") });
            }
            return list;
        }

        /// <summary>capsuleEnds(fighter, capsule) (:7954): the world end points of a capsule (the trunk's top end sits below the neck).</summary>
        public static double[][] CapsuleEnds(Fighter fighter, CapsuleCacheList capsule)
        {
            double[] a = RootsFeetPlaceholders.Point(fighter.X, (int)capsule.A);
            double[] b = RootsFeetPlaceholders.Point(fighter.X, (int)capsule.B);
            double bLength = capsule.BLength ?? 0;
            return new[] { a, bLength != 0 && !double.IsNaN(bLength) ? V3.Lerp(a, b, bLength) : b };
        }

        /// <summary>
        /// capsuleEnds(fighter, capsule) (:7954) of his shoulders' capsule (physics.js:8615 shoulderCapsule, the census's Shoulders `{ key, a, b,
        /// radius }`): the same lines; it has no `bLength`, so its far end is b.
        /// </summary>
        public static double[][] CapsuleEnds(Fighter fighter, Shoulders capsule)
        {
            double[] a = RootsFeetPlaceholders.Point(fighter.X, (int)capsule.A);
            double[] b = RootsFeetPlaceholders.Point(fighter.X, (int)capsule.B);
            return new[] { a, b };
        }

        /// <summary>gapToSegment(px, py, pz, ax, ay, az, bx, by, bz) (:7961): how far the point is from the segment a to b.</summary>
        public static double GapToSegment(double px, double py, double pz, double ax, double ay, double az, double bx, double by, double bz)
        {
            double abx = bx - ax;
            double aby = by - ay;
            double abz = bz - az;
            double lengthSquared = abx * abx + aby * aby + abz * abz;
            double t = lengthSquared < 1e-12 ? 0 : Js.Max(0, Js.Min(1, ((px - ax) * abx + (py - ay) * aby + (pz - az) * abz) / lengthSquared));
            double dx = ax + abx * t - px;
            double dy = ay + aby * t - py;
            double dz = az + abz * t - pz;
            return JsMath.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }
}
