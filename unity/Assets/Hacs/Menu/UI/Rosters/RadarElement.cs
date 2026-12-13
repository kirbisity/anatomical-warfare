using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// An armour card's radar (setcard.js setRadarSvg): six axes, rings at quarters, the kit's shape filled; the axes' labels only on the full size. The SVG's own
    /// units (a 52 or 150 box, radius 23 or 52) are pixels here. `plain`: the shape alone, as the armour roster has it (real protection is not three numbers).
    /// </summary>
    public sealed class RadarElement : VisualElement
    {
        private static readonly Color Ring = new Color(236 / 255f, 229 / 255f, 211 / 255f, 0.14f);
        private static readonly Color Gold = new Color(216 / 255f, 178 / 255f, 94 / 255f, 1f);
        private readonly double[] _shares;
        private readonly bool _small;
        private readonly float _size, _radius;

        public RadarElement(double[] shares, string[] labels, bool small)
        {
            _shares = shares;
            _small = small;
            _size = small ? 52f : 150f;
            _radius = small ? 23f : 52f;
            style.width = _size;
            style.height = _size;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            AddToClassList("set-radar");
            if (small) AddToClassList("small");
            generateVisualContent += Draw;
            if (small || labels == null) return;
            for (int i = 0; i < shares.Length; i++)
            {
                Vector2 at = Point(i, 1.24);
                var label = new Label(labels[i]);
                label.AddToClassList("radar-label");
                label.pickingMode = PickingMode.Ignore;
                label.style.position = Position.Absolute;
                label.style.width = 60;
                label.style.left = at.x - 30;
                label.style.top = at.y - 6;
                label.style.unityTextAlign = TextAnchor.UpperCenter;
                Add(label);
            }
        }

        private Vector2 Point(int index, double share)
        {
            double angle = -System.Math.PI / 2 + index * 2 * System.Math.PI / _shares.Length;
            float centre = _size / 2f;
            return new Vector2(centre + (float)(System.Math.Cos(angle) * _radius * share), centre + (float)(System.Math.Sin(angle) * _radius * share));
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Painter2D p = mgc.painter2D;
            float scale = Mathf.Min(contentRect.width, contentRect.height) / _size;
            if (scale <= 0f) return;
            Vector2 Pt(Vector2 v) => new Vector2(contentRect.x + v.x * scale, contentRect.y + v.y * scale);
            p.strokeColor = Ring;
            p.lineWidth = 1f;
            foreach (double ring in new[] { 0.25, 0.5, 0.75, 1.0 })
            {
                p.BeginPath();
                for (int i = 0; i < _shares.Length; i++)
                {
                    if (i == 0) p.MoveTo(Pt(Point(i, ring))); else p.LineTo(Pt(Point(i, ring)));
                }
                p.ClosePath();
                p.Stroke();
            }
            for (int i = 0; i < _shares.Length; i++)
            {
                p.BeginPath();
                p.MoveTo(Pt(new Vector2(_size / 2f, _size / 2f)));
                p.LineTo(Pt(Point(i, 1)));
                p.Stroke();
            }
            p.BeginPath();
            for (int i = 0; i < _shares.Length; i++)
            {
                Vector2 v = Pt(Point(i, _shares[i] < 0.03 ? 0.03 : _shares[i]));
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.ClosePath();
            p.fillColor = new Color(Gold.r, Gold.g, Gold.b, 0.28f);
            p.Fill();
            p.strokeColor = Gold;
            p.lineWidth = _small ? 1.2f : 1.6f;
            p.Stroke();
        }
    }
}
