using System;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Menu;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>The battle screen's few building blocks: a plate, a word, a button with its key, and what is shown or said changed only when it changes.</summary>
    internal static class HudKit
    {
        public static readonly Color Red = Hex(0xd6442f), Blue = Hex(0x4c82d8), Gold = Hex(0xd8b25e), Ink = Hex(0xece5d3), Pit = Hex(0x0c0b09), OnGold = Hex(0x1b1508);

        public static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        public static Color Side(bool red) => red ? Red : Blue;

        public static VisualElement Box(VisualElement parent, string classes, bool pick = false)
        {
            var e = new VisualElement { pickingMode = pick ? PickingMode.Position : PickingMode.Ignore };
            Classes(e, classes);
            parent?.Add(e);
            return e;
        }

        public static Label Text(VisualElement parent, string classes, string text = "")
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            Classes(l, classes);
            parent?.Add(l);
            return l;
        }

        /// <summary>A button: its words, an icon before them (or alone), and its key on a small cap after them.</summary>
        public static Button Press(VisualElement parent, string name, string text, Action click, string classes = null, string icon = null, string key = null)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.RemoveFromClassList(Button.ussClassName);
            b.AddToClassList("bh-button");
            Classes(b, classes);
            if (icon != null)
            {
                var drawn = new HudIcon(icon);
                drawn.style.width = drawn.style.height = 17;
                if (!string.IsNullOrEmpty(text)) drawn.style.marginRight = 8;
                b.Add(drawn);
            }
            if (!string.IsNullOrEmpty(text)) Text(b, "press-word", text);
            if (!string.IsNullOrEmpty(key)) Text(b, "cap", key);
            parent?.Add(b);
            return b;
        }

        /// <summary>The words of a button made by <see cref="Press"/>.</summary>
        public static void Say(Button b, string text)
        {
            // (a button's word looked for once: a query makes its matcher and lists each time, and this is said every frame)
            if (!Words.TryGetValue(b, out Label l) || l.parent == null)
            {
                l = b.Q<Label>(className: "press-word");
                Words.Remove(b);
                if (l == null) return;
                Words.Add(b, l);
            }
            Set(l, text);
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, Label> Words = new System.Runtime.CompilerServices.ConditionalWeakTable<Button, Label>();

        public static void Show(VisualElement e, bool on)
        {
            DisplayStyle want = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != want) e.style.display = want;
        }

        public static void Set(Label l, string text) { if (l.text != text) l.text = text; }

        public static void Classes(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            foreach (string c in classes.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
        }

        public static void Fill(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>A stroked icon on the web's 16 px box, in the element's colour (fightui/command.js FIGHT_UI_COMMAND_ICONS' strokes; its dots are round-capped points).</summary>
    internal sealed class HudIcon : VisualElement
    {
        private struct Stroke { public IReadOnlyList<PathCommand> Path; public float Width; }

        // (each: its strokes; "2.6|" before one is its width, else 1.5)
        private static readonly Dictionary<string, string[]> Drawn = new Dictionary<string, string[]>
        {
            ["rally"] = new[] { "M2 5L5 8L2 11M14 5L11 8L14 11M5 2L8 5L11 2M5 14L8 11L11 14" },
            ["advance"] = new[] { "2.6|M3 12L3.1 12M8 12L8.1 12M13 12L13.1 12", "M8 9L8 2M5 5L8 2L11 5" },
            ["fallback"] = new[] { "2.6|M3 4L3.1 4M8 4L8.1 4M13 4L13.1 4", "M8 7L8 14M5 11L8 14L11 11" },
            ["charge"] = new[] { "M3 3L8 8L3 13M8 3L13 8L8 13" },
            ["hold"] = new[] { "M8 2L13 4L13 8C13 11 10.5 13 8 14C5.5 13 3 11 3 8L3 4Z" },
            ["free"] = new[] { "M7 7L3 3M3 6L3 3L6 3M9 7L13 3M13 6L13 3L10 3M8 9.5L8 14M6 12L8 14L10 12" },
            ["formation"] = new[] { "M2.5 2L13.5 2L13.5 14L2.5 14Z", "2.2|M5.5 6.5L5.6 6.5M8 6.5L8.1 6.5M10.5 6.5L10.6 6.5M5.5 10L5.6 10M8 10L8.1 10M10.5 10L10.6 10" },
            ["line"] = new[] { "2.4|M2.5 6L2.6 6M6.2 6L6.3 6M9.8 6L9.9 6M13.5 6L13.6 6M2.5 10.5L2.6 10.5M6.2 10.5L6.3 10.5M9.8 10.5L9.9 10.5M13.5 10.5L13.6 10.5" },
            ["wedge"] = new[] { "2.4|M8 3L8.1 3M5.8 7L5.9 7M10.2 7L10.3 7M3.6 11L3.7 11M8 11L8.1 11M12.4 11L12.5 11" },
            ["square"] = new[] { "2.4|M3 3L3.1 3M8 3L8.1 3M13 3L13.1 3M3 8L3.1 8M13 8L13.1 8M3 13L3.1 13M8 13L8.1 13M13 13L13.1 13" },
            ["crescent"] = new[] { "2.4|M2.2 4L2.3 4M3.6 8.4L3.7 8.4M6.2 11.6L6.3 11.6M9.8 11.6L9.9 11.6M12.4 8.4L12.5 8.4M13.8 4L13.9 4" },
            ["original"] = new[] { "M13.5 8C13.5 11 11 13.5 8 13.5C5 13.5 2.5 11 2.5 8C2.5 5 5 2.5 8 2.5M6.3 0.8L8.3 2.5L6.3 4.2", "2.2|M6 7L6.1 7M10 7L10.1 7M6 10.5L6.1 10.5M10 10.5L10.1 10.5" },
            ["form"] = new[] { "2.4|M4 4L4.1 4M8 4L8.1 4M12 4L12.1 4M6 8L6.1 8M10 8L10.1 8", "M8 14L8 11M6.5 12.5L8 11L9.5 12.5" },
            ["fire"] = new[] { "M4 2C9 4 9 12 4 14M4 2L4 14M4 8L13 8M11 6L13 8L11 10" },
            ["holdFire"] = new[] { "M4 2C9 4 9 12 4 14M4 2L4 14M4 8L13 8", "M2 14L14 2" },
            ["finalCharge"] = new[] { "M1 3L5 8L1 13M6 3L10 8L6 13M11 3L15 8L11 13" },
            ["all"] = new[] { "M3 4L13 4M3 8L13 8M3 12L13 12" },
            ["foot"] = new[] { "M4 14L12 2M9.8 2.6L12 2L12.4 4.2M3 9L7.2 11.8" },
            ["shot"] = new[] { "M4 2C9 4 9 12 4 14M4 2L4 14M4 8L9 8" },
            ["horse"] = new[] { "M4 14C4 10 5 9 5 7L3 8L2 6L6 2L7 1L7 3C11 3 13 6 13 14" },
            ["pause"] = new[] { "2.2|M5.5 3.5L5.5 12.5M10.5 3.5L10.5 12.5" },
            ["log"] = new[] { "M3 4L13 4M3 8L10 8M3 12L12 12" },
            ["lock"] = new[] { "M12 8C12 10.2 10.2 12 8 12C5.8 12 4 10.2 4 8C4 5.8 5.8 4 8 4C10.2 4 12 5.8 12 8M8 1L8 5M8 11L8 15M1 8L5 8M11 8L15 8" },
        };
        private static readonly Dictionary<string, Stroke[]> Parsed = new Dictionary<string, Stroke[]>();

        private string _icon;
        public string Icon { get => _icon; set { if (_icon == value) return; _icon = value; MarkDirtyRepaint(); } }

        public HudIcon(string icon)
        {
            _icon = icon;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += mgc => Paint(mgc.painter2D, _icon, contentRect, resolvedStyle.color);
            RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
        }

        private static Stroke[] Of(string icon)
        {
            if (icon == null || !Drawn.TryGetValue(icon, out string[] strokes)) return null;
            if (Parsed.TryGetValue(icon, out Stroke[] made)) return made;
            made = new Stroke[strokes.Length];
            for (int i = 0; i < strokes.Length; i++)
            {
                int bar = strokes[i].IndexOf('|');
                made[i] = new Stroke
                {
                    Path = PathGeometry.ToDrawable(SvgPath.Parse(bar < 0 ? strokes[i] : strokes[i].Substring(bar + 1))),
                    Width = bar < 0 ? 1.5f : float.Parse(strokes[i].Substring(0, bar), CultureInfo.InvariantCulture),
                };
            }
            return Parsed[icon] = made;
        }

        /// <summary>The icon drawn by a painter into <paramref name="r"/> (the order wheel draws its own).</summary>
        public static void Paint(Painter2D p, string icon, Rect r, Color colour)
        {
            Stroke[] strokes = Of(icon);
            if (strokes == null || r.width <= 0 || r.height <= 0) return;
            float s = Mathf.Min(r.width, r.height) / 16f;
            var o = new Vector2(r.center.x - 8 * s, r.center.y - 8 * s);
            Vector2 At(float x, float y) => new Vector2(o.x + x * s, o.y + y * s);
            p.strokeColor = colour;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            foreach (Stroke stroke in strokes)
            {
                p.lineWidth = stroke.Width * s;
                p.BeginPath();
                foreach (PathCommand c in stroke.Path)
                {
                    float[] a = c.Args;
                    switch (c.Op)
                    {
                        case 'M': p.MoveTo(At(a[0], a[1])); break;
                        case 'L': p.LineTo(At(a[0], a[1])); break;
                        case 'C': p.BezierCurveTo(At(a[0], a[1]), At(a[2], a[3]), At(a[4], a[5])); break;
                        case 'Q': p.QuadraticCurveTo(At(a[0], a[1]), At(a[2], a[3])); break;
                        case 'Z': p.ClosePath(); break;
                    }
                }
                p.Stroke();
            }
        }
    }

    /// <summary>A side's sign: red a diamond, blue a shield, so a side is known by its shape where its colour is not seen.</summary>
    internal sealed class SideSign : VisualElement
    {
        private bool _red;
        public bool Red { get => _red; set { if (_red == value) return; _red = value; MarkDirtyRepaint(); } }

        public SideSign(bool red, float size = 14f)
        {
            _red = red;
            pickingMode = PickingMode.Ignore;
            style.width = style.height = size;
            style.flexShrink = 0;
            style.marginLeft = style.marginRight = 5;
            generateVisualContent += mgc => Paint(mgc.painter2D, contentRect, _red);
        }

        public static void Paint(Painter2D p, Rect r, bool red)
        {
            Vector2 At(float x, float y) => new Vector2(r.x + r.width * x, r.y + r.height * y);
            p.fillColor = HudKit.Side(red);
            p.strokeColor = new Color(1f, 1f, 1f, 0.6f);
            p.lineWidth = 1f;
            p.BeginPath();
            if (red)
            {
                p.MoveTo(At(0.5f, 0.02f)); p.LineTo(At(0.98f, 0.5f)); p.LineTo(At(0.5f, 0.98f)); p.LineTo(At(0.02f, 0.5f));
            }
            else
            {
                p.MoveTo(At(0.08f, 0.06f)); p.LineTo(At(0.92f, 0.06f)); p.LineTo(At(0.92f, 0.5f));
                p.BezierCurveTo(At(0.92f, 0.78f), At(0.7f, 0.92f), At(0.5f, 0.98f));
                p.BezierCurveTo(At(0.3f, 0.92f), At(0.08f, 0.78f), At(0.08f, 0.5f));
            }
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }
    }

    /// <summary>The strength bar: each side's lost, hurt and sound men inward to the front, blue hatched, a gold mark where they meet. In a duel each man's health, growing from the middle.</summary>
    internal sealed class StrengthTrack : VisualElement
    {
        private StrengthBar _bar;
        private bool _leftRed = true, _duel;
        private float _left = 1, _right = 1;

        public StrengthTrack()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("track");
            generateVisualContent += Draw;
        }

        public void Battle(StrengthBar bar, bool leftRed)
        {
            if (!_duel && _leftRed == leftRed && bar.Equals(_bar)) return;
            _duel = false; _bar = bar; _leftRed = leftRed;
            MarkDirtyRepaint();
        }

        public void Duel(float left, float right, bool leftRed)
        {
            if (_duel && Mathf.Abs(left - _left) < 0.002f && Mathf.Abs(right - _right) < 0.002f && _leftRed == leftRed) return;
            _duel = true; _left = left; _right = right; _leftRed = leftRed;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            Painter2D p = mgc.painter2D;
            var ground = new Color(0.08f, 0.07f, 0.055f, 0.95f);
            if (_duel)
            {
                float half = (r.width - 76f) / 2f;
                HudKit.Fill(p, new Rect(r.x, r.y, half, r.height), ground);
                HudKit.Fill(p, new Rect(r.xMax - half, r.y, half, r.height), ground);
                float a = half * Mathf.Clamp01(_left), b = half * Mathf.Clamp01(_right);
                if (a > 0.5f) Force(p, new Rect(r.x + half - a, r.y, a, r.height), _leftRed, 1f);
                if (b > 0.5f) Force(p, new Rect(r.xMax - half, r.y, b, r.height), !_leftRed, 1f);
                return;
            }
            HudKit.Fill(p, r, ground);
            float x = r.x;
            void Part(float share, bool red, float strength)
            {
                float w = share * r.width;
                if (w > 0.2f && strength > 0f) Force(p, new Rect(x, r.y, w, r.height), red, strength);
                x += w;
            }
            Part(_bar.LeftLost, _leftRed, 0f);
            Part(_bar.LeftHurt, _leftRed, 0.5f);
            Part(_bar.LeftFit, _leftRed, 1f);
            Part(_bar.RightFit, !_leftRed, 1f);
            Part(_bar.RightHurt, !_leftRed, 0.5f);
            float front = r.x + _bar.Front * r.width;
            HudKit.Fill(p, new Rect(front - 2.5f, r.y - 5f, 5f, r.height + 10f), new Color(0f, 0f, 0f, 0.7f));
            HudKit.Fill(p, new Rect(front - 1.5f, r.y - 4f, 3f, r.height + 8f), HudKit.Gold);
        }

        private static void Force(Painter2D p, Rect r, bool red, float strength)
        {
            Color c = HudKit.Side(red);
            HudKit.Fill(p, r, Color.Lerp(new Color(0.1f, 0.09f, 0.08f), c, strength));
            if (red || r.width < 4f) return;
            // (blue is hatched: the two are told apart without their colours)
            Color hatch = Color.Lerp(c, Color.white, 0.32f);
            hatch.a = 0.25f + 0.55f * strength;
            p.strokeColor = hatch;
            p.lineWidth = 1.6f;
            p.lineCap = LineCap.Butt;
            p.BeginPath();
            for (float x = r.x + 2f; x + 3.5f < r.xMax; x += 8f) { p.MoveTo(new Vector2(x, r.yMax)); p.LineTo(new Vector2(x + 3.5f, r.yMin)); }
            p.Stroke();
        }
    }

    /// <summary>A health bar's fill: red to gold to green over its whole length, cut where his health stands, with the harm still to be felt in dark red beyond it.</summary>
    internal sealed class HealthFill : VisualElement
    {
        private const int Steps = 12;
        private float _now = 1, _due = 1;

        public HealthFill()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("fill");
            style.right = 0;
            generateVisualContent += Draw;
        }

        public void Set(float now, float due)
        {
            if (Mathf.Abs(now - _now) < 0.002f && Mathf.Abs(due - _due) < 0.002f) return;
            _now = Mathf.Clamp01(now);
            _due = Mathf.Clamp01(due);
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            float sure = Mathf.Min(_now, _due);
            Color red = HudKit.Hex(0xe0353b), green = HudKit.Hex(0x57d68d);
            Color At(float u) => u < 0.45f ? Color.Lerp(red, HudKit.Gold, u / 0.45f) : Color.Lerp(HudKit.Gold, green, (u - 0.45f) / 0.55f);
            MeshWriteData mesh = mgc.Allocate((Steps + 1) * 2, Steps * 6);
            for (int i = 0; i <= Steps; i++)
            {
                float u = sure * i / Steps;
                mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin + u * r.width, r.yMin, Vertex.nearZ), tint = At(u) });
                mesh.SetNextVertex(new Vertex { position = new Vector3(r.xMin + u * r.width, r.yMax, Vertex.nearZ), tint = At(u) });
            }
            for (int i = 0; i < Steps; i++)
            {
                int a = i * 2;
                mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)(a + 2)); mesh.SetNextIndex((ushort)(a + 3));
                mesh.SetNextIndex((ushort)a); mesh.SetNextIndex((ushort)(a + 3)); mesh.SetNextIndex((ushort)(a + 1));
            }
            if (_now - sure > 0.004f) HudKit.Fill(mgc.painter2D, new Rect(r.xMin + sure * r.width, r.y, (_now - sure) * r.width, r.height), new Color(0.47f, 0.03f, 0.07f, 0.95f));
        }
    }

    /// <summary>The man's body in six parts, each in the colour of its state, a badly hurt one also crossed (not by colour alone), a lost one an outline.</summary>
    internal sealed class BodyFigure : VisualElement
    {
        private readonly int[] _steps = new int[6];
        private static readonly Color[] Tones = { HudKit.Hex(0x8fae93), HudKit.Hex(0xc9b46a), HudKit.Hex(0xe0914a), HudKit.Hex(0xd6442f), new Color(0, 0, 0, 0) };

        // (on a 60 by 118 box, seen as the player sees his own man, from behind: his left on the left; head, trunk, arms, legs)
        private static readonly Vector2[][] Shapes =
        {
            Points(24, 3, 36, 3, 38.5f, 10, 36, 19, 30, 21.5f, 24, 19, 21.5f, 10),
            Points(19, 24, 41, 24, 45, 29, 42, 46, 43, 60, 17, 60, 18, 46, 15, 29),
            Points(13, 28, 17.5f, 30, 15, 47, 12, 65, 7, 64, 8, 46),
            Points(47, 28, 42.5f, 30, 45, 47, 48, 65, 53, 64, 52, 46),
            Points(17, 62, 29, 62, 27, 86, 25, 114, 17, 114, 18, 87),
            Points(43, 62, 31, 62, 33, 86, 35, 114, 43, 114, 42, 87),
        };

        private static Vector2[] Points(params float[] v)
        {
            var p = new Vector2[v.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = new Vector2(v[i * 2], v[i * 2 + 1]);
            return p;
        }

        public BodyFigure()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("figure");
            generateVisualContent += Draw;
        }

        public void Set(double[] health, bool[] broken, bool[] severed)
        {
            bool changed = false;
            for (int i = 0; i < 6; i++)
            {
                int step = BodyWords.Step(health[i], broken[i], severed[i]);
                if (step == _steps[i]) continue;
                _steps[i] = step;
                changed = true;
            }
            if (changed) MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (r.width <= 0 || r.height <= 0) return;
            float s = Mathf.Min(r.width / 60f, r.height / 118f);
            var o = new Vector2(r.center.x - 30 * s, r.center.y - 59 * s);
            Painter2D p = mgc.painter2D;
            p.lineJoin = LineJoin.Round;
            for (int i = 0; i < 6; i++)
            {
                p.fillColor = Tones[_steps[i]];
                p.strokeColor = _steps[i] == 4 ? new Color(0.85f, 0.3f, 0.25f, 0.9f) : HudKit.Pit;
                p.lineWidth = 1.3f * s;
                p.BeginPath();
                Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
                for (int k = 0; k < Shapes[i].Length; k++)
                {
                    Vector2 at = o + Shapes[i][k] * s;
                    if (k == 0) p.MoveTo(at); else p.LineTo(at);
                    low = Vector2.Min(low, at);
                    high = Vector2.Max(high, at);
                }
                p.ClosePath();
                if (_steps[i] != 4) p.Fill();
                p.Stroke();
                if (_steps[i] != 3) continue;
                Vector2 c = (low + high) / 2f;
                float arm = 4f * s;
                p.strokeColor = Color.white;
                p.lineWidth = 1.6f * s;
                p.BeginPath();
                p.MoveTo(c + new Vector2(-arm, -arm)); p.LineTo(c + new Vector2(arm, arm));
                p.MoveTo(c + new Vector2(arm, -arm)); p.LineTo(c + new Vector2(-arm, arm));
                p.Stroke();
            }
        }
    }

    /// <summary>The battle's course: each side's men still standing over the time, blue dashed, with the moments that turned it.</summary>
    internal sealed class CourseChart : VisualElement
    {
        private BattleChronicle _course;
        private bool _leftRed = true;
        private int _rows;
        private const int RowHigh = 18;

        public CourseChart()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("chart");
            generateVisualContent += Draw;
        }

        /// <summary>The course to draw; <paramref name="words"/>: a moment's words.</summary>
        public void Set(BattleChronicle course, bool leftRed, Func<BattleChronicle.Moment, string> words)
        {
            _course = course;
            _leftRed = leftRed;
            _rows = 0;
            Clear();
            MarkDirtyRepaint();
            if (course == null || course.Samples.Count < 2) return;
            int row = -1;
            var moments = new List<BattleChronicle.Moment>(course.Moments);
            moments.Sort((a, b) => a.Time.CompareTo(b.Time));
            foreach (BattleChronicle.Moment m in moments)
            {
                if (m.Kind == "half") continue;
                float at = Share(m.Time);
                row = (row + 1) % 3;
                _rows = Mathf.Max(_rows, row + 1);   // (each on a row of its own: one written to the left of its mark ran into one written to the right)
                Label l = HudKit.Text(this, "gold", words(m));
                l.style.position = Position.Absolute;
                l.style.fontSize = 12;
                l.style.top = row * RowHigh;
                if (at > 0.6f) { l.style.right = Length.Percent((1 - at) * 100); l.style.marginRight = 6; }
                else { l.style.left = Length.Percent(at * 100); l.style.marginLeft = 6; }
            }
        }

        private float Share(double time) => Mathf.Clamp01((float)(time / Math.Max(1, _course.Samples[_course.Samples.Count - 1].Time)));

        private void Draw(MeshGenerationContext mgc)
        {
            Rect r = contentRect;
            if (_course == null || _course.Samples.Count < 2 || r.width <= 0 || r.height <= 0) return;
            Painter2D p = mgc.painter2D;
            int most = Math.Max(1, Math.Max(_course.Left.Start, _course.Right.Start));
            // (the curves begin under the last row of words: the second row lay on them)
            float head = 4f + _rows * RowHigh, top = r.y + head, tall = r.height - head - 2f;
            Vector2 At(BattleChronicle.Sample s, bool left) => new Vector2(r.x + Share(s.Time) * r.width, top + tall * (1f - (left ? s.Left : s.Right) / (float)most));
            HudKit.Fill(p, new Rect(r.x, top + tall, r.width, 1f), new Color(0.92f, 0.9f, 0.83f, 0.25f));
            p.strokeColor = new Color(HudKit.Gold.r, HudKit.Gold.g, HudKit.Gold.b, 0.7f);
            p.lineWidth = 1f;
            p.BeginPath();
            foreach (BattleChronicle.Moment m in _course.Moments)
            {
                if (m.Kind == "half") continue;
                float x = r.x + Share(m.Time) * r.width;
                for (float y = r.y; y < top + tall; y += 6f) { p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x, y + 3f)); }
            }
            p.Stroke();
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 0, red = left == _leftRed;
                p.strokeColor = red ? HudKit.Red : HudKit.Hex(0x6b9ae4);
                p.lineWidth = 2.5f;
                p.lineJoin = LineJoin.Round;
                p.BeginPath();
                float run = 0;
                Vector2 from = At(_course.Samples[0], left);
                p.MoveTo(from);
                for (int i = 1; i < _course.Samples.Count; i++)
                {
                    Vector2 to = At(_course.Samples[i], left);
                    if (red) { p.LineTo(to); from = to; continue; }
                    // (blue dashed, 8 on and 4 off along the line)
                    float length = Vector2.Distance(from, to), done = 0;
                    while (done < length - 1e-3f)
                    {
                        float phase = run % 12f, step = Mathf.Min(length - done, Mathf.Max(0.05f, (phase < 8f ? 8f : 12f) - phase));
                        done += step;
                        run += step;
                        Vector2 at = Vector2.Lerp(from, to, done / length);
                        if (phase < 8f) p.LineTo(at); else p.MoveTo(at);
                    }
                    from = to;
                }
                p.Stroke();
            }
        }
    }
}
