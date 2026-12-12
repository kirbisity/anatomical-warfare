// src/levelmode/stage.js:113-141 (slice B3-L2): the regions of a stage, `{ at: [x, z], size: [length, width], yaw, y: [low, high] }` or
// `{ polygon: [[x, z], ...], y }`, one entry or a list of them (their union). A stage's data holds them in the census' types (Bounds, PortalArea,
// Room, InteriorArea and the like, a JsAny field holding one or a list); a region made in code is a StageRegion. Read here as the source reads any
// object: by its `at`, `size`, `yaw`, `y` and `polygon`.
using System;
using System.Collections;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    /// <summary>A region entry made in code (a caller's, a test's): `{ at, size, yaw, y }` or `{ polygon, y }`. Absent members are null.</summary>
    public sealed class StageRegion
    {
        public double[] At;
        public double[] Size;
        public double? Yaw;
        public double[] Y;
        public List<double[]> Polygon;
    }

    public static partial class StageFns
    {
        /// <summary>One region entry's members as entryContains reads them (null where the entry has none).</summary>
        private struct StageRegionEntry
        {
            public double[] At;
            public double[] Size;
            public double? Yaw;
            public double[] Y;
            public List<double[]> Polygon;
        }

        /// <summary>An entry's members, from the census' region classes, an untyped object (OrderedMap) or a StageRegion.</summary>
        private static StageRegionEntry EntryOf(object entry)
        {
            switch (entry)
            {
                case StageRegion r: return new StageRegionEntry { At = r.At, Size = r.Size, Yaw = r.Yaw, Y = r.Y, Polygon = r.Polygon };
                case Bounds b: return new StageRegionEntry { At = b.At, Size = b.Size };
                case PortalArea p: return new StageRegionEntry { At = p.At, Size = p.Size, Y = p.Y };
                case PortalArea2 p: return new StageRegionEntry { At = p.At, Size = p.Size, Y = p.Y };
                case Room r: return new StageRegionEntry { At = r.At, Size = r.Size, Y = r.Y };
                case InteriorArea i: return new StageRegionEntry { At = i.At, Size = i.Size, Y = i.Y };
                case Area a: return new StageRegionEntry { At = a.At, Size = a.Size };
                case FollowStopsAt f: return new StageRegionEntry { At = f.At, Size = f.Size, Y = f.Y };
                case Cesspool c: return new StageRegionEntry { At = c.At, Size = c.Size, Y = c.Y };
                case Wake w: return new StageRegionEntry { At = w.At, Size = w.Size, Y = w.Y };
                case OpensFrom o: return new StageRegionEntry { At = o.At, Size = o.Size, Y = o.Y };
                case KickFrom k: return new StageRegionEntry { At = k.At, Size = k.Size, Y = k.Y };
                case Pen p: return new StageRegionEntry { At = p.At, Size = p.Size };
                case OrderedMap<string, JsValue> map: return UntypedEntry(map);
                default: throw new NotSupportedException("stage.js entryContains: a region entry of " + (entry == null ? "null" : entry.GetType().Name));
            }
        }

        /// <summary>An untyped object's `at`, `size`, `yaw`, `y`, `polygon` (each a number array, a number, or a list of [x, z]).</summary>
        private static StageRegionEntry UntypedEntry(OrderedMap<string, JsValue> map)
        {
            var entry = new StageRegionEntry();
            if (map.TryGetValue("at", out JsValue at)) entry.At = Numbers(at);
            if (map.TryGetValue("size", out JsValue size)) entry.Size = Numbers(size);
            if (map.TryGetValue("yaw", out JsValue yaw) && yaw.Kind == JsKind.Number) entry.Yaw = yaw.Number;
            if (map.TryGetValue("y", out JsValue y)) entry.Y = Numbers(y);
            if (map.TryGetValue("polygon", out JsValue polygon) && polygon.Kind == JsKind.Object)
            {
                entry.Polygon = new List<double[]>();
                var points = (IList)polygon.Object;
                for (int i = 0; i < points.Count; i++) entry.Polygon.Add(Numbers(points[i]));
            }
            return entry;
        }

        /// <summary>A number array held as a double[], a List of JsValue, or a JsValue of one (null for a nullish JsValue). StageWater reads its sizes through it too.</summary>
        internal static double[] Numbers(object value)
        {
            switch (value)
            {
                case double[] numbers: return numbers;
                case JsValue js: return js.IsNullish ? null : Numbers(js.Object);
                case IList list:
                    var made = new double[list.Count];
                    for (int i = 0; i < made.Length; i++) made[i] = list[i] is JsValue n ? n.Number : Convert.ToDouble(list[i], System.Globalization.CultureInfo.InvariantCulture);
                    return made;
                default: throw new NotSupportedException("stage.js: a point of " + (value == null ? "null" : value.GetType().Name));
            }
        }

        /// <summary>stage.js:116 entryContains: whether (x, z) (at height y, if given) is in one region entry.</summary>
        private static bool EntryContains(object raw, double x, double z, double? y)
        {
            StageRegionEntry entry = EntryOf(raw);
            if (entry.Y != null && y.HasValue && (y.Value < entry.Y[0] || y.Value > entry.Y[1])) return false;
            if (entry.Polygon != null)
            {
                bool inside = false;
                List<double[]> points = entry.Polygon;
                for (int index = 0, previous = points.Count - 1; index < points.Count; previous = index, index += 1)
                {
                    double ax = points[index][0], az = points[index][1];
                    double bx = points[previous][0], bz = points[previous][1];
                    if ((az > z) != (bz > z) && x < ((bx - ax) * (z - az)) / (bz - az) + ax) inside = !inside;
                }
                return inside;
            }
            double yaw = entry.Yaw ?? 0;
            double dx = x - entry.At[0];
            double dz = z - entry.At[1];
            double u = dx * JsMath.Cos(yaw) - dz * JsMath.Sin(yaw);
            double v = dx * JsMath.Sin(yaw) + dz * JsMath.Cos(yaw);
            return Math.Abs(u) <= entry.Size[0] / 2 && Math.Abs(v) <= entry.Size[1] / 2;
        }

        /// <summary>
        /// stage.js:137 regionContains(region, x, z, y): whether a point is in a region (an entry, or a list of them: their union); false for none.
        /// <paramref name="region"/> is an entry, a list of entries, or a JsValue holding either; `y` null is the source's undefined (any height).
        /// </summary>
        public static bool RegionContains(object region, double x, double z, double? y = null)
        {
            if (region is JsValue js) region = js.IsNullish ? null : js.Object;
            if (region == null) return false;
            if (region is IList list)
            {
                // (`Array.isArray(region) && !Array.isArray(region[0])`: a list of entries; a list of points would be one entry, which no stage has.)
                if (list.Count > 0 && Numbers0(list[0])) throw new NotSupportedException("stage.js regionContains: a bare list of points as a region");
                for (int i = 0; i < list.Count; i++)
                {
                    object entry = list[i] is JsValue item ? item.Object : list[i];
                    if (EntryContains(entry, x, z, y)) return true;
                }
                return false;
            }
            return EntryContains(region, x, z, y);
        }

        private static bool Numbers0(object first) => first is double[] || (first is JsValue js && js.Kind == JsKind.Object && js.Object is IList && !(js.Object is OrderedMap<string, JsValue>) && ((IList)js.Object).Count > 0 && ((IList)js.Object)[0] is JsValue inner && inner.Kind == JsKind.Number);
    }
}
