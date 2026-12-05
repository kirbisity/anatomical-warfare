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

    /// <summary>The emblem (the book's device): a square viewBox, a fixed stroke colour (#rrggbb), width and linecap, and its shapes.</summary>
    public sealed class Emblem
    {
        internal Emblem(float viewBox, string stroke, float strokeWidth, string lineCap, IReadOnlyList<EmblemShape> shapes)
        {
            ViewBox = viewBox;
            Stroke = stroke;
            StrokeWidth = strokeWidth;
            LineCap = lineCap;
            Shapes = shapes;
        }

        public float ViewBox { get; }
        public string Stroke { get; }
        public float StrokeWidth { get; }
        /// <summary>The SVG stroke-linecap value ("round", "butt", "square"); null when the emblem sets none.</summary>
        public string LineCap { get; }
        public IReadOnlyList<EmblemShape> Shapes { get; }
    }

    /// <summary>The attributes every icon's &lt;svg&gt; shares (uiicons.js uiIconMarkup), as SVG values: Fill and Stroke are "none", "currentColor" or #rrggbb.</summary>
    public sealed class IconStyle
    {
        internal IconStyle(float viewBox, string fill, string stroke, float strokeWidth, string lineCap, string lineJoin)
        {
            ViewBox = viewBox;
            Fill = fill;
            Stroke = stroke;
            StrokeWidth = strokeWidth;
            LineCap = lineCap;
            LineJoin = lineJoin;
        }

        /// <summary>The side of the square viewBox at the origin.</summary>
        public float ViewBox { get; }
        public string Fill { get; }
        public string Stroke { get; }
        /// <summary>The stroke width of an icon that has none of its own.</summary>
        public float StrokeWidth { get; }
        public string LineCap { get; }
        public string LineJoin { get; }
    }

    /// <summary>The interface icons (src/uiicons.js, 24 viewBox) and the emblem, from icons.json. Commands are drawable (M L C Q Z).</summary>
    public sealed class IconSet
    {
        private readonly Dictionary<string, IReadOnlyList<PathCommand>> _icons;
        private readonly Dictionary<string, float> _widths;

        private IconSet(IconStyle style, Dictionary<string, IReadOnlyList<PathCommand>> icons, Dictionary<string, float> widths, Emblem emblem)
        {
            Style = style;
            _icons = icons;
            _widths = widths;
            Emblem = emblem;
        }

        public IconStyle Style { get; }
        public Emblem Emblem { get; }
        public IEnumerable<string> Names => _icons.Keys;

        public bool Has(string name) => name != null && _icons.ContainsKey(name);

        /// <summary>The icon's drawable commands, or null when there is no such icon.</summary>
        public IReadOnlyList<PathCommand> Commands(string name) =>
            name != null && _icons.TryGetValue(name, out IReadOnlyList<PathCommand> commands) ? commands : null;

        /// <summary>The icon's stroke width in viewBox units: its own, else the style's.</summary>
        public float StrokeWidth(string name) =>
            name != null && _widths.TryGetValue(name, out float w) ? w : Style.StrokeWidth;

        public static IconSet FromJson(string iconsJson)
        {
            var root = Json.Object(Json.Parse(iconsJson), "icons.json");
            var attrs = Json.Object(root["style"], "style");
            var style = new IconStyle(SquareViewBox(Json.String(attrs["viewBox"], "style viewBox"), "style"),
                Json.String(attrs["fill"], "style fill"), Json.String(attrs["stroke"], "style stroke"), (float)(double)attrs["strokeWidth"],
                Json.String(attrs["linecap"], "style linecap"), Json.String(attrs["linejoin"], "style linejoin"));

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
                var shapes = new List<EmblemShape>();
                foreach (object item in Json.Array(o["shapes"], "emblem shapes"))
                {
                    var s = Json.Object(item, "emblem shape");
                    float? width = null, opacity = null;
                    if (s.TryGetValue("strokeWidth", out object w)) width = (float)(double)w;
                    if (s.TryGetValue("opacity", out object op)) opacity = (float)(double)op;
                    shapes.Add(new EmblemShape(PathGeometry.ToDrawable(SvgPath.Parse(Json.String(s["d"], "emblem shape d"))), width, opacity));
                }
                emblem = new Emblem(SquareViewBox(Json.String(o["viewBox"], "emblem viewBox"), "emblem"),
                    Json.String(o["stroke"], "emblem stroke"), (float)(double)o["strokeWidth"],
                    o.TryGetValue("linecap", out object cap) ? Json.String(cap, "emblem linecap") : null, shapes);
            }
            return new IconSet(style, icons, widths, emblem);
        }

        // "0 0 24 24" -> 24
        private static float SquareViewBox(string viewBox, string what)
        {
            string[] box = viewBox.Split(' ');
            if (box.Length != 4 || box[0] != "0" || box[1] != "0" || box[2] != box[3]) throw new FormatException(what + " viewBox is not a square at the origin");
            return float.Parse(box[2], CultureInfo.InvariantCulture);
        }
    }
}
