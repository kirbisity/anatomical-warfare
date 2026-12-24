using Hacs.Menu.Setup;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>What became of a pasted code, said beside its field: gold where it was taken, red where not, and why.</summary>
    internal static class CodeWords
    {
        private static readonly Color Good = new Color(0.85f, 0.7f, 0.37f), Bad = new Color(1f, 0.5f, 0.42f);

        /// <summary>The word (SetupWords) for what is wrong with the code; null: it was taken.</summary>
        public static string Wrong(string code, CodeKind wanted, bool taken)
        {
            if (taken) return null;
            CodeKind kind = PastedCode.KindOf(code);
            if (kind == CodeKind.Empty) return "noCode";
            if (wanted == CodeKind.Side) return kind == CodeKind.Fighter ? "codeIsFighter" : kind == CodeKind.Side ? "codeNoMen" : "notCode";
            return "notFighter";   // (a side's code gives its general: taken)
        }

        public static Label Line()
        {
            var label = new Label { name = "code-note" };
            label.style.fontSize = 13;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.display = DisplayStyle.None;
            return label;
        }

        public static void Show(Label label, string text, bool good)
        {
            if (label == null) return;
            label.text = text;
            label.style.color = good ? Good : Bad;
            label.style.display = DisplayStyle.Flex;
        }
    }
}
