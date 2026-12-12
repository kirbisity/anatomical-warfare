// A data file's text from its nodes (C-CUT, PARITY D57; unity/Docs~/lead/CONTENT-PACK.md section 2), so Data.Parse reads back the same
// nodes: an object's keys in their order, numbers as JS writes them (Js.NumberToString, the shortest text that reads back to the same
// double), NaN, the infinities and -0 as `{"$number": ...}`, a Set as `{"$set": [...]}`, strings as JSON.stringify escapes them (JsJson).
// The layout is for hand edits: two spaces a level, one key a line, an array of plain values (numbers, strings, booleans, null) on one line.
using System;
using System.Collections.Generic;
using System.Text;

namespace Hacs.Sim.Foundation
{
    public static class DataWrite
    {
        /// <summary>The node's text in the pack's layout, ending in a newline.</summary>
        public static string Pretty(DataNode node)
        {
            var text = new StringBuilder();
            Write(text, node, 0);
            text.Append('\n');
            return text.ToString();
        }

        /// <summary>A number as the data format writes it.</summary>
        public static string NumberText(double value)
        {
            if (double.IsNaN(value)) return "{\"$number\": \"NaN\"}";
            if (double.IsPositiveInfinity(value)) return "{\"$number\": \"Infinity\"}";
            if (double.IsNegativeInfinity(value)) return "{\"$number\": \"-Infinity\"}";
            if (value == 0 && BitConverter.DoubleToInt64Bits(value) != 0) return "{\"$number\": \"-0\"}";
            return Js.NumberToString(value);
        }

        private static bool Plain(DataNode n) => n.IsNull || n.IsBool || n.IsNumber || n.IsString;

        private static void Write(StringBuilder text, DataNode n, int depth)
        {
            if (n.IsNull) text.Append("null");
            else if (n.IsBool) text.Append(n.Bool() ? "true" : "false");
            else if (n.IsNumber) text.Append(NumberText(n.Number()));
            else if (n.IsString) text.Append(JsJson.Quoted(n.Text()));
            else if (n.IsSet)
            {
                text.Append("{\n");
                Indent(text, depth + 1).Append("\"$set\": ");
                WriteItems(text, n.Items, depth + 1);
                text.Append('\n');
                Indent(text, depth).Append('}');
            }
            else if (n.IsArray) WriteItems(text, n.Items, depth);
            else
            {
                if (n.Count == 0)
                {
                    text.Append("{}");
                    return;
                }
                text.Append("{\n");
                bool first = true;
                foreach (KeyValuePair<string, DataNode> member in n.Members) // js-for-of
                {
                    if (!first) text.Append(",\n");
                    first = false;
                    Indent(text, depth + 1).Append(JsJson.Quoted(member.Key)).Append(": ");
                    Write(text, member.Value, depth + 1);
                }
                text.Append('\n');
                Indent(text, depth).Append('}');
            }
        }

        private static void WriteItems(StringBuilder text, IReadOnlyList<DataNode> items, int depth)
        {
            if (items.Count == 0)
            {
                text.Append("[]");
                return;
            }
            bool plain = true;
            for (int i = 0; i < items.Count && plain; i++) plain = Plain(items[i]);
            if (plain)
            {
                text.Append('[');
                for (int i = 0; i < items.Count; i++)
                {
                    if (i > 0) text.Append(", ");
                    Write(text, items[i], depth);
                }
                text.Append(']');
                return;
            }
            text.Append("[\n");
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) text.Append(",\n");
                Indent(text, depth + 1);
                Write(text, items[i], depth + 1);
            }
            text.Append('\n');
            Indent(text, depth).Append(']');
        }

        private static StringBuilder Indent(StringBuilder text, int depth) => text.Append(' ', depth * 2);
    }
}
