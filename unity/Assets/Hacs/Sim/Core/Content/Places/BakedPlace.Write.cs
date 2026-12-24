// The baked place file's writer (BAKED-PLACE.md section 5): the one canonical text of a place, so that read, write, read gives the same data
// and the same text, and two bakes of the same place are the same bytes. Keys in the format's order (absent ones left out), numbers as the
// pack writes them (DataWrite.NumberText: the shortest text that reads back to the same double), the pack's layout (DataWrite.Pretty).
// A field with `Chunks` is written as chunk files beside the place file; every other field inline.
using System;
using System.Collections.Generic;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Content
{
    public sealed partial class BakedPlace
    {
        /// <summary>The place file's text (its fields in chunks named, not held).</summary>
        public string Text()
        {
            var o = new TextSink(1024);
            CheckParallel();
            o.Append("{\"version\":").Append(Js.NumberToString(UsesVersion2() ? Version2 : Version)).Append(",\"kind\":").Append(JsJson.Quoted(Kind)).Append(",\"place\":").Append(JsJson.Quoted(Place));
            if (Surface != null) o.Append(",\"surface\":").Append(JsJson.Quoted(Surface));
            o.Append(",\"floors\":{");
            bool first = true;
            foreach (KeyValuePair<string, BakedFloor> floor in Floors) // js-for-of
            {
                if (!first) o.Append(',');
                first = false;
                o.Append(JsJson.Quoted(floor.Key)).Append(':');
                FloorText(o, floor.Value);
            }
            o.Append('}');
            if (Ground != null) FieldsText(o.Append(",\"ground\":"), Ground);
            if (Soft != null) SoftsText(o.Append(",\"soft\":"), Soft, SoftNames);
            if (Solids != null)
            {
                o.Append(",\"solids\":[");
                for (int i = 0; i < Solids.Count; i++)
                {
                    if (i > 0) o.Append(',');
                    SolidText(o, Solids[i], SolidRadius?[i]);
                }
                o.Append(']');
            }
            if (!double.IsNegativeInfinity(Sea)) o.Append(",\"sea\":").Append(DataWrite.NumberText(Sea));
            o.Append('}');
            return DataWrite.Pretty(Data.ParseJson(o.Text(), PathOf(KeyOf(Place))));
        }

        /// <summary>Whether the place uses what only format version 2 holds: a soft-ground preset or a capsule.</summary>
        private bool UsesVersion2()
        {
            if (Named(SoftNames)) return true;
            foreach (KeyValuePair<string, BakedFloor> floor in Floors) if (Named(floor.Value.SoftNames)) return true; // js-for-of
            if (SolidRadius != null)
                for (int i = 0; i < SolidRadius.Count; i++) if (SolidRadius[i] != null) return true;
            return false;
        }

        private static bool Named(List<string> names)
        {
            if (names == null) return false;
            for (int i = 0; i < names.Count; i++) if (names[i] != null) return true;
            return false;
        }

        /// <summary>The preset names and capsule radii run parallel to the soft areas and solids they name: a list of another length is refused.</summary>
        private void CheckParallel()
        {
            if (SoftNames != null && (Soft == null || SoftNames.Count != Soft.Count)) throw new InvalidOperationException(Place + ": SoftNames runs parallel to Soft");
            foreach (KeyValuePair<string, BakedFloor> floor in Floors) // js-for-of
                if (floor.Value.SoftNames != null && (floor.Value.Soft == null || floor.Value.SoftNames.Count != floor.Value.Soft.Count))
                    throw new InvalidOperationException(Place + " floor " + floor.Key + ": SoftNames runs parallel to Soft");
            if (SolidRadius != null && (Solids == null || SolidRadius.Count != Solids.Count)) throw new InvalidOperationException(Place + ": SolidRadius runs parallel to Solids");
        }

        /// <summary>The chunk files of the fields written in chunks, by path, in the order the reader reads them.</summary>
        public OrderedMap<string, string> ChunkTexts()
        {
            var texts = new OrderedMap<string, string>();
            string key = KeyOf(Place);
            if (Ground != null) ChunksOf(texts, key, "ground", Ground);
            foreach (KeyValuePair<string, BakedFloor> floor in Floors) // js-for-of
                if (floor.Value.Ground != null) ChunksOf(texts, key, floor.Key + "-ground", floor.Value.Ground);
            return texts;
        }

        /// <summary>Writes the place file and its chunk files to <paramref name="folder"/>.</summary>
        public void Write(DataFolder folder)
        {
            folder.Write(PathOf(KeyOf(Place)), Text());
            foreach (KeyValuePair<string, string> chunk in ChunkTexts()) folder.Write(chunk.Key, chunk.Value); // js-for-of
        }

        private void ChunksOf(OrderedMap<string, string> texts, string key, string stem, List<BakedField> fields)
        {
            for (int k = 0; k < fields.Count; k++)
            {
                BakedField f = fields[k];
                if (f.Chunks == null) continue;
                string name = stem + k;
                int row = f.Nu + 1;
                for (int cj = 0; cj * f.Chunks[1] < f.Nv; cj++)
                {
                    for (int ci = 0; ci * f.Chunks[0] < f.Nu; ci++)
                    {
                        int i0 = ci * f.Chunks[0], j0 = cj * f.Chunks[1];
                        int ni = (int)Js.Min(f.Chunks[0], f.Nu - i0) + 1, nj = (int)Js.Min(f.Chunks[1], f.Nv - j0) + 1;
                        var o = new TextSink(1024);
                        o.Append("{\"version\":").Append(Js.NumberToString(Version)).Append(",\"kind\":").Append(JsJson.Quoted(ChunkKind)).Append(",\"place\":").Append(JsJson.Quoted(Place))
                            .Append(",\"field\":").Append(JsJson.Quoted(name)).Append(",\"from\":[").Append(Js.NumberToString(i0)).Append(',').Append(Js.NumberToString(j0)).Append("],\"corners\":[")
                            .Append(Js.NumberToString(ni)).Append(',').Append(Js.NumberToString(nj)).Append("],\"heights\":[");
                        for (int j = 0; j < nj; j++)
                            for (int i = 0; i < ni; i++)
                            {
                                if (i > 0 || j > 0) o.Append(',');
                                o.Append(DataWrite.NumberText(f.Heights[(i0 + i) + (long)(j0 + j) * row]));
                            }
                        o.Append("]}");
                        string path = ChunkPath(key, name, ci, cj);
                        texts[path] = DataWrite.Pretty(Data.Parse(o.Text(), path));
                    }
                }
            }
        }

        private static void FloorText(TextSink o, BakedFloor f)
        {
            o.Append("{\"at\":");
            NumbersText(o, f.At);
            o.Append(",\"halfX\":").Append(DataWrite.NumberText(f.HalfX)).Append(",\"halfZ\":").Append(DataWrite.NumberText(f.HalfZ));
            Flag(o, "ring", f.Ring);
            Flag(o, "camps", f.Camps);
            Flag(o, "forts", f.Forts);
            Flag(o, "paddies", f.Paddies);
            Flag(o, "storm", f.Storm);
            Flag(o, "open", f.Open);
            if (f.Drop != null)
                o.Append(",\"drop\":{\"at\":").Append(DataWrite.NumberText(f.Drop.At)).Append(",\"floor\":").Append(DataWrite.NumberText(f.Drop.Floor))
                    .Append(",\"to\":").Append(DataWrite.NumberText(f.Drop.To)).Append(",\"reason\":").Append(JsJson.Quoted(f.Drop.Reason)).Append('}');
            if (f.Ride != null)
            {
                o.Append(",\"ride\":{\"x\":");
                NumbersText(o, f.Ride.X);
                o.Append(",\"z\":");
                NumbersText(o, f.Ride.Z);
                o.Append(",\"edge\":").Append(DataWrite.NumberText(f.Ride.Edge)).Append('}');
            }
            if (f.Ground != null) FieldsText(o.Append(",\"ground\":"), f.Ground);
            if (f.Soft != null) SoftsText(o.Append(",\"soft\":"), f.Soft, f.SoftNames);
            o.Append('}');
        }

        private static void FieldsText(TextSink o, List<BakedField> fields)
        {
            o.Append('[');
            for (int k = 0; k < fields.Count; k++)
            {
                BakedField f = fields[k];
                if (k > 0) o.Append(',');
                o.Append("{\"at\":");
                NumbersText(o, f.At);
                o.Append(",\"size\":");
                NumbersText(o, f.Size);
                o.Append(",\"cells\":");
                NumbersText(o, f.Cells);
                if (f.Base != null) o.Append(",\"base\":").Append(DataWrite.NumberText(f.Base.Value));
                if (f.Chunks != null) o.Append(",\"chunks\":[").Append(Js.NumberToString(f.Chunks[0])).Append(',').Append(Js.NumberToString(f.Chunks[1])).Append(']');
                else
                {
                    o.Append(",\"heights\":");
                    NumbersText(o, f.Heights);
                }
                o.Append('}');
            }
            o.Append(']');
        }

        private static void SoftsText(TextSink o, List<Soft> areas, List<string> names)
        {
            o.Append('[');
            for (int i = 0; i < areas.Count; i++)
            {
                Soft s = areas[i];
                if (i > 0) o.Append(',');
                string preset = names?[i];
                if (preset != null) o.Append("{\"preset\":").Append(JsJson.Quoted(preset)).Append(",\"x\":");
                else o.Append("{\"x\":");
                NumbersText(o, s.X);
                o.Append(",\"z\":");
                NumbersText(o, s.Z);
                if (preset != null)
                {
                    o.Append('}');
                    continue;
                }
                o.Append(",\"depth\":").Append(DataWrite.NumberText(s.Depth)).Append(",\"firm\":").Append(DataWrite.NumberText(s.Firm))
                    .Append(",\"viscosity\":").Append(DataWrite.NumberText(s.Viscosity)).Append(",\"footing\":").Append(DataWrite.NumberText(s.Footing))
                    .Append(",\"surface\":").Append(JsJson.Quoted(s.Surface)).Append(",\"edge\":").Append(DataWrite.NumberText(s.Edge))
                    .Append(",\"water\":").Append(DataWrite.NumberText(s.Water));
                if (s.Shape != null) o.Append(",\"shape\":").Append(JsJson.Quoted(s.Shape));
                if (s.Murk != null) o.Append(",\"murk\":").Append(JsJson.Quoted(s.Murk));
                Flag(o, "bare", s.Bare);
                if (s.Worked != null) o.Append(",\"worked\":").Append(DataWrite.NumberText(s.Worked.Value));
                o.Append('}');
            }
            o.Append(']');
        }

        private static void SolidText(TextSink o, SolidSpec s, double? radius)
        {
            if (radius != null)
            {
                // (v2) the capsule as the baker gave it: its axis, radius and ends (the box it is held as is the reader's).
                o.Append("{\"kind\":\"capsule\"");
                NumbersText(o.Append(",\"at\":"), s.At);
                o.Append(",\"radius\":").Append(DataWrite.NumberText(radius.Value));
                Number(o, "top", s.Top);
                Number(o, "bottom", s.Bottom);
                if (s.Id != null) o.Append(",\"id\":").Append(JsJson.Quoted(s.Id));
                if (s.Style != null) o.Append(",\"style\":").Append(JsJson.Quoted(s.Style));
                o.Append('}');
                return;
            }
            o.Append("{\"kind\":").Append(JsJson.Quoted(s.Kind));
            if (s.At != null) NumbersText(o.Append(",\"at\":"), s.At);
            if (s.Size != null) NumbersText(o.Append(",\"size\":"), s.Size);
            Number(o, "yaw", s.Yaw);
            Number(o, "top", s.Top);
            Number(o, "bottom", s.Bottom);
            Number(o, "from", s.From);
            Number(o, "to", s.To);
            Number(o, "steps", s.Steps);
            Number(o, "rise", s.Rise);
            if (s.Cells != null) NumbersText(o.Append(",\"cells\":"), s.Cells);
            if (s.Heights != null) NumbersText(o.Append(",\"heights\":"), s.Heights);
            if (s.Id != null) o.Append(",\"id\":").Append(JsJson.Quoted(s.Id));
            if (s.Style != null) o.Append(",\"style\":").Append(JsJson.Quoted(s.Style));
            o.Append('}');
        }

        private static void Flag(TextSink o, string key, bool? value)
        {
            if (value != null) o.Append(",\"").Append(key).Append("\":").Append(value.Value ? "true" : "false");
        }

        private static void Number(TextSink o, string key, double? value)
        {
            if (value != null) o.Append(",\"").Append(key).Append("\":").Append(DataWrite.NumberText(value.Value));
        }

        private static void NumbersText(TextSink o, double[] values)
        {
            o.Append('[');
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0) o.Append(',');
                o.Append(DataWrite.NumberText(values[i]));
            }
            o.Append(']');
        }
    }
}
