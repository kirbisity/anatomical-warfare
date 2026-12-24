using System.Collections.Generic;
using Hacs.Menu;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// The controller drawn, with what each button does now written at its side and a line to it: what a new player looks at once. It follows the player's own buttons
    /// (<see cref="Refresh"/>) and the make of pad in hand (its pictures).
    /// </summary>
    public sealed class PadMap : VisualElement
    {
        private const float Wide = 360f, High = 330f, Row = 33f, Side = 250f;
        private static readonly Color Ink = new Color(0.925f, 0.898f, 0.827f), Gold = new Color(0.847f, 0.698f, 0.369f), Shell = new Color(0.16f, 0.145f, 0.12f);

        // Where each button lies on the drawing (px of its box), and the two columns from top to foot, each in the order that keeps the lines from crossing.
        private static readonly Dictionary<PadKey, Vector2> At = new Dictionary<PadKey, Vector2>
        {
            [PadKey.LT] = new Vector2(88, 38), [PadKey.LB] = new Vector2(92, 66), [PadKey.L3] = new Vector2(92, 128), [PadKey.View] = new Vector2(154, 122),
            [PadKey.Up] = new Vector2(132, 176), [PadKey.Left] = new Vector2(116, 192), [PadKey.Right] = new Vector2(148, 192), [PadKey.Down] = new Vector2(132, 208),
            [PadKey.RT] = new Vector2(272, 38), [PadKey.RB] = new Vector2(268, 66), [PadKey.Menu] = new Vector2(206, 122), [PadKey.Y] = new Vector2(268, 104),
            [PadKey.X] = new Vector2(244, 128), [PadKey.B] = new Vector2(292, 128), [PadKey.A] = new Vector2(268, 152), [PadKey.R3] = new Vector2(226, 192),
        };

        private static readonly PadKey[] Left = { PadKey.LT, PadKey.LB, PadKey.View, PadKey.None, PadKey.L3, PadKey.Up, PadKey.Left, PadKey.Right, PadKey.Down };
        private static readonly PadKey[] Right = { PadKey.RT, PadKey.RB, PadKey.Menu, PadKey.Y, PadKey.X, PadKey.B, PadKey.A, PadKey.R3, PadKey.None };

        private readonly Lang _lang;
        private readonly VisualElement[] _columns = new VisualElement[2];

        public PadMap(Lang lang)
        {
            _lang = lang;
            name = "pad-map";
            pickingMode = PickingMode.Ignore;
            style.width = Side * 2 + Wide;
            style.maxWidth = Length.Percent(100);
            style.height = High;
            style.marginTop = 8;
            style.marginBottom = 16;
            style.flexShrink = 0;
            for (int i = 0; i < 2; i++)
            {
                VisualElement column = _columns[i] = new VisualElement { pickingMode = PickingMode.Ignore };
                column.style.position = Position.Absolute;
                column.style.top = 0;
                column.style.width = Side;
                if (i == 0) column.style.left = 0; else column.style.left = Side + Wide;
                Add(column);
            }
            generateVisualContent += Draw;
            Refresh();
        }

        /// <summary>The words again, after a button was given other work or another pad taken up.</summary>
        public void Refresh()
        {
            for (int side = 0; side < 2; side++)
            {
                _columns[side].Clear();
                foreach (PadKey key in side == 0 ? Left : Right)
                {
                    var row = new VisualElement { pickingMode = PickingMode.Ignore };
                    row.style.height = Row;
                    row.style.flexDirection = side == 0 ? FlexDirection.RowReverse : FlexDirection.Row;
                    row.style.alignItems = Align.Center;
                    var words = new Label(Words(key, side)) { pickingMode = PickingMode.Ignore };
                    words.style.color = Ink;
                    words.style.fontSize = 13;
                    words.style.whiteSpace = WhiteSpace.Normal;
                    words.style.flexShrink = 1;
                    words.style.marginLeft = words.style.marginRight = 0;
                    words.style.unityTextAlign = side == 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                    if (key != PadKey.None)
                    {
                        var picture = new PadGlyph(key, PadDevice.Family, 20f);
                        picture.style.marginLeft = side == 0 ? 6 : 0;
                        picture.style.marginRight = side == 0 ? 0 : 6;
                        row.Add(picture);
                    }
                    row.Add(words);
                    _columns[side].Add(row);
                }
            }
            MarkDirtyRepaint();
        }

        private string Words(PadKey key, int side)
        {
            string W(string word) => HudWords.Of(_lang, word);
            // (the sticks themselves have no button of their own: a row without a picture)
            if (key == PadKey.None) return W(side == 0 ? "pad.stick.walk" : "pad.stick.look");
            if (key == PadKey.Menu) return W("pause");
            PadAction action = PadDevice.Book.ActionOf(key);
            return action != null ? W(action.Word) : "";
        }

        private void Draw(MeshGenerationContext context)
        {
            Painter2D p = context.painter2D;
            var o = new Vector2(Side, 0f);
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;
            // the triggers and shoulders behind the shell
            p.fillColor = Shell * 0.8f + new Color(0, 0, 0, 0.2f);
            p.strokeColor = new Color(Ink.r, Ink.g, Ink.b, 0.45f);
            p.lineWidth = 2f;
            foreach (float x in new[] { 88f, 272f })
            {
                Slab(p, o + new Vector2(x - 26f, 24f), 52f, 30f, 12f);
                Slab(p, o + new Vector2(x - 38f, 56f), 76f, 20f, 9f);
            }
            // the shell: two grips under a broad top
            p.fillColor = Shell;
            p.BeginPath();
            p.MoveTo(o + new Vector2(70, 76));
            p.BezierCurveTo(o + new Vector2(130, 66), o + new Vector2(230, 66), o + new Vector2(290, 76));
            p.BezierCurveTo(o + new Vector2(334, 84), o + new Vector2(350, 190), o + new Vector2(352, 262));
            p.BezierCurveTo(o + new Vector2(352, 306), o + new Vector2(312, 312), o + new Vector2(290, 276));
            p.BezierCurveTo(o + new Vector2(272, 246), o + new Vector2(262, 234), o + new Vector2(240, 234));
            p.LineTo(o + new Vector2(120, 234));
            p.BezierCurveTo(o + new Vector2(98, 234), o + new Vector2(88, 246), o + new Vector2(70, 276));
            p.BezierCurveTo(o + new Vector2(48, 312), o + new Vector2(8, 306), o + new Vector2(8, 262));
            p.BezierCurveTo(o + new Vector2(10, 190), o + new Vector2(26, 84), o + new Vector2(70, 76));
            p.ClosePath();
            p.Fill();
            p.Stroke();
            // the sticks' wells, the cross's, the buttons
            p.fillColor = new Color(0.07f, 0.065f, 0.055f);
            foreach (PadKey stick in new[] { PadKey.L3, PadKey.R3 })
            {
                Disc(p, o + At[stick], 25f, true);
                Disc(p, o + At[stick], 16f, true);
            }
            Disc(p, o + new Vector2(132, 192), 30f, true);
            foreach (PadKey key in new[] { PadKey.Y, PadKey.X, PadKey.B, PadKey.A }) Disc(p, o + At[key], 11f, true);
            foreach (PadKey key in new[] { PadKey.View, PadKey.Menu }) Disc(p, o + At[key], 7f, true);
            p.fillColor = new Color(Ink.r, Ink.g, Ink.b, 0.6f);
            Bar(p, o + new Vector2(132, 192), 46f, 14f);
            Bar(p, o + new Vector2(132, 192), 14f, 46f);
            // each row's line to its button
            p.strokeColor = new Color(Gold.r, Gold.g, Gold.b, 0.55f);
            p.lineWidth = 1.2f;
            for (int side = 0; side < 2; side++)
            {
                PadKey[] keys = side == 0 ? Left : Right;
                for (int i = 0; i < keys.Length; i++)
                {
                    PadKey key = keys[i] == PadKey.None ? side == 0 ? PadKey.L3 : PadKey.R3 : keys[i];
                    Vector2 to = o + At[key];
                    if (keys[i] == PadKey.None) to += new Vector2(0f, side == 0 ? -16f : 16f);
                    var from = new Vector2(side == 0 ? Side + 6f : Side + Wide - 6f, (i + 0.5f) * Row);
                    p.BeginPath();
                    p.MoveTo(from);
                    p.LineTo(new Vector2(from.x + (side == 0 ? 14f : -14f), from.y));
                    p.LineTo(to);
                    p.Stroke();
                    p.fillColor = Gold;
                    Disc(p, to, 2.6f, false);
                }
            }
        }

        private static void Disc(Painter2D p, Vector2 at, float radius, bool rim)
        {
            p.BeginPath();
            p.Arc(at, radius, Angle.Degrees(0), Angle.Degrees(360));
            p.ClosePath();
            p.Fill();
            if (rim) p.Stroke();
        }

        private static void Bar(Painter2D p, Vector2 mid, float width, float height)
        {
            var half = new Vector2(width, height) * 0.5f;
            p.BeginPath();
            p.MoveTo(mid - half);
            p.LineTo(mid + new Vector2(half.x, -half.y));
            p.LineTo(mid + half);
            p.LineTo(mid + new Vector2(-half.x, half.y));
            p.ClosePath();
            p.Fill();
        }

        private static void Slab(Painter2D p, Vector2 at, float width, float height, float round)
        {
            p.BeginPath();
            p.MoveTo(at + new Vector2(round, 0));
            p.LineTo(at + new Vector2(width - round, 0));
            p.ArcTo(at + new Vector2(width, 0), at + new Vector2(width, round), round);
            p.LineTo(at + new Vector2(width, height));
            p.LineTo(at + new Vector2(0, height));
            p.LineTo(at + new Vector2(0, round));
            p.ArcTo(at, at + new Vector2(round, 0), round);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }
    }
}
