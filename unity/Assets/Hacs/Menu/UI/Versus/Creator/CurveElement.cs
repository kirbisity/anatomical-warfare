using System;
using System.Collections.Generic;
using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The Training step's curve (menu.js paintTrainingCurve): bench (gold) and body fat (red) against training at his diet, the part past the peak shaded, the peak and
    /// where he is now marked. Drawn with the painter, from <see cref="CurvePoint"/>s; the hours' ticks are the web's (every five, on the same bent scale).
    /// </summary>
    internal sealed class CurveElement : VisualElement
    {
        private const float Width = 320, Height = 150, Left = 34, Right = 34, Top = 14, Bottom = 26;
        private static readonly Color Bench = new Color(0.93f, 0.78f, 0.4f);
        private static readonly Color Fat = new Color(0.85f, 0.4f, 0.35f);
        private static readonly Color Past = new Color(0.85f, 0.4f, 0.35f, 0.14f);
        private static readonly Color Axis = new Color(0.93f, 0.86f, 0.7f, 0.3f);

        private IReadOnlyList<CurvePoint> _points = Array.Empty<CurvePoint>();
        private double _now;

        public CurveElement()
        {
            style.width = Width;
            style.height = Height;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        /// <summary>The peak: the point of most bench (the first of them).</summary>
        public static CurvePoint Peak(IReadOnlyList<CurvePoint> points)
        {
            CurvePoint best = points[0];
            for (int i = 1; i < points.Count; i++) if (points[i].Bench > best.Bench) best = points[i];
            return best;
        }

        public void Show(IReadOnlyList<CurvePoint> points, double now)
        {
            _points = points;
            _now = now;
            MarkDirtyRepaint();
        }

        private float X(double exercise) => Left + (float)exercise * (Width - Left - Right);

        private void Paint(MeshGenerationContext mgc)
        {
            if (_points.Count == 0) return;
            Painter2D p = mgc.painter2D;
            float plotH = Height - Top - Bottom;
            double topBench = 20, topFat = 0.1;
            foreach (CurvePoint point in _points) { topBench = Math.Max(topBench, point.Bench); topFat = Math.Max(topFat, point.BodyFat); } // js-for-of
            topBench *= 1.1;
            topFat *= 1.1;
            float YBench(double bench) => Top + plotH * (float)(1 - Math.Max(0, bench) / topBench);
            float YFat(double fat) => Top + plotH * (float)(1 - fat / topFat);
            CurvePoint peak = Peak(_points);
            if (peak.Exercise < 0.999)
            {
                p.fillColor = Past;
                p.BeginPath();
                p.MoveTo(new Vector2(X(peak.Exercise), Top));
                p.LineTo(new Vector2(X(1), Top));
                p.LineTo(new Vector2(X(1), Top + plotH));
                p.LineTo(new Vector2(X(peak.Exercise), Top + plotH));
                p.ClosePath();
                p.Fill();
            }
            p.strokeColor = Axis;
            p.lineWidth = 1;
            p.BeginPath();
            p.MoveTo(new Vector2(Left, Top + plotH));
            p.LineTo(new Vector2(X(1), Top + plotH));
            p.Stroke();
            Line(p, Fat, i => YFat(_points[i].BodyFat));
            Line(p, Bench, i => YBench(_points[i].Bench));
            // where he is now, read off the curve between its two nearest points
            double at = Math.Max(0, Math.Min(1, _now));
            int after = 0;
            while (after < _points.Count && _points[after].Exercise < at - 1e-9) after++;
            CurvePoint a = after <= 0 ? _points[0] : _points[Math.Min(after - 1, _points.Count - 1)], b = after <= 0 ? _points[0] : _points[Math.Min(after, _points.Count - 1)];
            double u = b.Exercise == a.Exercise ? 0 : (at - a.Exercise) / (b.Exercise - a.Exercise);
            double benchNow = a.Bench + (b.Bench - a.Bench) * u;
            p.strokeColor = Axis;
            p.BeginPath();
            p.MoveTo(new Vector2(X(at), Top));
            p.LineTo(new Vector2(X(at), Top + plotH));
            p.Stroke();
            Dot(p, Bench, new Vector2(X(peak.Exercise), YBench(peak.Bench)), 3.5f);
            Dot(p, Color.white, new Vector2(X(at), YBench(benchNow)), 4.5f);
        }

        private void Line(Painter2D p, Color colour, Func<int, float> y)
        {
            p.strokeColor = colour;
            p.lineWidth = 2;
            p.BeginPath();
            for (int i = 0; i < _points.Count; i++)
            {
                var at = new Vector2(X(_points[i].Exercise), y(i));
                if (i == 0) p.MoveTo(at); else p.LineTo(at);
            }
            p.Stroke();
        }

        private static void Dot(Painter2D p, Color colour, Vector2 at, float radius)
        {
            p.fillColor = colour;
            p.BeginPath();
            p.Arc(at, radius, Angle.Degrees(0), Angle.Degrees(360));
            p.Fill();
        }
    }
}
