using System;
using Hacs.Prefs;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>Asked once before a dark story: the screen black, the three marks, darker and brighter, a word about headphones, and Begin. (The same setting stands in Settings, Picture.)</summary>
    public sealed class BrightnessScreen : IDisposable
    {
        private static readonly Color Bone = new Color(0.62f, 0.61f, 0.58f), Dim = new Color(0.4f, 0.39f, 0.37f);

        private readonly Strings _strings;
        private readonly Action<string> _picked;
        private readonly Action _back, _begin;
        private int _step;

        public BrightnessScreen(Strings strings, string step, Action<string> picked, Action back, Action begin)
        {
            _strings = strings;
            _picked = picked;
            _back = back;
            _begin = begin;
            _step = Comfort.StepOf(step);
            Root = new VisualElement { name = "brightness-screen" };
            Root.StretchToParentSize();
            Root.style.backgroundColor = Color.black;
            Root.style.alignItems = Align.Center;
            Root.style.justifyContent = Justify.Center;
            SetupKit.Pad(Root, 24);
            _strings.LangChanged += Build;
            Build();
        }

        public VisualElement Root { get; }

        public void Dispose() => _strings.LangChanged -= Build;

        private string W(string key) => HudWords.Of(_strings.Lang, key);

        private void Build()
        {
            Root.Clear();
            var column = SetupKit.Column();
            column.style.width = Length.Percent(100);
            column.style.maxWidth = 680;
            Root.Add(column);
            column.Add(Said(W("dark.title"), 24f, Bone, 10f));
            column.Add(Said(_strings.T("settings.brightness.text"), 15f, Dim, 26f));
            var marks = new BrightnessMarks(Text(_step), 92f);
            column.Add(marks);

            var row = SetupKit.Row();
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = 26;
            Label at = null;
            void Turn(int by)
            {
                int to = Mathf.Clamp(_step + by, Comfort.Darkest, Comfort.Brightest);
                if (to == _step) return;
                _step = to;
                marks.Set(Text(_step));
                at.text = Text(_step);
                _picked(Text(_step));
            }
            row.Add(Quiet(W("dark.darker"), () => Turn(-1), "darker"));
            at = Said(Text(_step), 17f, Bone, 0f);
            at.name = "brightness-step";
            at.style.width = 54;
            row.Add(at);
            row.Add(Quiet(W("dark.brighter"), () => Turn(1), "brighter"));
            column.Add(row);

            Label ears = Said(W("dark.headphones"), 15f, Dim, 30f);
            ears.style.marginTop = 34;
            column.Add(ears);
            var foot = SetupKit.Row();
            foot.style.justifyContent = Justify.Center;
            foot.Add(Quiet(W("dark.back"), _back, "back").Pad(PadMarks.Back));
            foot.Add(Quiet(W("dark.begin"), _begin, "begin").Pad(PadMarks.First, PadMarks.Start));
            column.Add(foot);
        }

        private static string Text(int step) => step.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static Label Said(string text, float size, Color colour, float below)
        {
            Label l = SetupKit.Text(text, size, false, colour);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginBottom = below;
            return l;
        }

        /// <summary>A button with no gold and no plate: bone on black, a thin line.</summary>
        internal static Button Quiet(string text, Action pressed, string name)
        {
            Button b = SetupKit.Pill(text, pressed, 16f);
            b.name = name;
            b.AddToClassList("quiet");
            b.style.color = Bone;
            b.style.backgroundColor = new Color(0.03f, 0.03f, 0.03f, 1f);
            b.style.minWidth = 110;
            SetupKit.Border(b, new Color(0.3f, 0.29f, 0.27f, 1f));
            void Lit(bool on) => SetupKit.Border(b, on ? Bone : new Color(0.3f, 0.29f, 0.27f, 1f));
            b.RegisterCallback<PointerEnterEvent>(e => Lit(true));
            b.RegisterCallback<PointerLeaveEvent>(e => Lit(false));
            b.RegisterCallback<FocusInEvent>(e => Lit(true));
            b.RegisterCallback<FocusOutEvent>(e => Lit(false));
            return b;
        }
    }
}
