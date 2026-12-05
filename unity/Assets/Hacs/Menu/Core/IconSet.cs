using System;
using System.Collections.Generic;
using System.Globalization;

namespace Hacs.Menu
{
    /// <summary>One stroked path of the emblem; StrokeWidth and Opacity are null when the emblem's own apply.</summary>
    public sealed class EmblemShape
    {
        internal EmblemShape(IReadOnlyList<PathCommand> commands, float? strokeWidth, float? opacity)
        {
            Commands = commands;
            StrokeWidth = strokeWidth;
            Opacity = opacity;
        }

        public IReadOnlyList<PathCommand> Commands { get; }
        public float? StrokeWidth { get; }
        public float? Opacity { get; }
    }

    /// <summary>The emblem (the book's device): a square viewBox, a fixed stroke colour (#rrggbb) and width, and its shapes.</summary>
    public sealed class Emblem
    {
        internal Emblem(float viewBox, string stroke, float strokeWidth, IReadOnlyList<EmblemShape> shapes)
        {
            ViewBox = viewBox;
            Stroke = stroke;
            StrokeWidth = strokeWidth;
            Shapes = shapes;
        }

        public float ViewBox { get; }
        public string Stroke { get; }
        public float StrokeWidth { get; }
        public IReadOnlyList<EmblemShape> Shapes { get; }
    }

    /// <summary>The interface icons (src/uiicons.js, 24 viewBox) and the emblem, from icons.json. Commands are drawable (M L C Q Z).</summary>
    public sealed class IconSet
    {
        public const float ViewBox = 24f;
        public const float DefaultStrokeWidth = 1.5f;

        private readonly Dictionary<string, IReadOnlyList<PathCommand>> _icons;
        private readonly Dictionary<string, float> _widths;

        private IconSet(Dictionary<string, IReadOnlyList<PathCommand>> icons, Dictionary<string, float> widths, Emblem emblem)
        {
            _icons = icons;
            _widths = widths;
            Emblem = emblem;
        }

        public Emblem Emblem { get; }
        public IEnumerable<string> Names => _icons.Keys;

        public bool Has(string name) => name != null && _icons.ContainsKey(name);

        /// <summary>The icon's drawable commands, or null when there is no such icon.</summary>
        public IReadOnlyList<PathCommand> Commands(string name) =>
            name != null && _icons.TryGetValue(name, out IReadOnlyList<PathCommand> commands) ? commands : null;

        /// <summary>The icon's stroke width in viewBox units: its own, else 1.5.</summary>
        public float StrokeWidth(string name) =>
            name != null && _widths.TryGetValue(name, out float w) ? w : DefaultStrokeWidth;

        public static IconSet FromJson(string iconsJson)
        {
            var root = Json.Object(Json.Parse(iconsJson), "icons.json");
            var icons = new Dictionary<string, IReadOnlyList<PathCommand>>();
            foreach (var pair in Json.Object(root["icons"], "icons"))
                icons[pair.Key] = PathGeometry.ToDrawable(SvgPath.Parse(Json.String(pair.Value, "icon " + pair.Key)));

            var widths = new Dictionary<string, float>();
            if (root.TryGetValue("strokeWidths", out object sw))
                foreach (var pair in Json.Object(sw, "strokeWidths"))
                    widths[pair.Key] = (float)(double)pair.Value;

            Emblem emblem = null;
            if (root.TryGetValue("emblem", out object e))
            {
                var o = Json.Object(e, "emblem");
                string[] box = Json.String(o["viewBox"], "emblem viewBox").Split(' ');
                if (box.Length != 4 || box[2] != box[3]) throw new FormatException("emblem viewBox is not a square at the origin");
                var shapes = new List<EmblemShape>();
                foreach (object item in Json.Array(o["shapes"], "emblem shapes"))
                {
                    var s = Json.Object(item, "emblem shape");
                    float? width = null, opacity = null;
                    if (s.TryGetValue("strokeWidth", out object w)) width = (float)(double)w;
                    if (s.TryGetValue("opacity", out object op)) opacity = (float)(double)op;
                    shapes.Add(new EmblemShape(PathGeometry.ToDrawable(SvgPath.Parse(Json.String(s["d"], "emblem shape d"))), width, opacity));
                }
                emblem = new Emblem(
                    float.Parse(box[2], CultureInfo.InvariantCulture),
                    Json.String(o["stroke"], "emblem stroke"), (float)(double)o["strokeWidth"], shapes);
            }
            return new IconSet(icons, widths, emblem);
        }
    }
}
