using Hacs.Prefs;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// The brightness setting's test picture: three marks on black, the first to be seen plainly, the second barely, the third not at all (<see cref="Comfort.Marks"/>), each as the game's picture
    /// would show it at the step held.
    /// </summary>
    public sealed class BrightnessMarks : VisualElement
    {
        private readonly VisualElement[] _marks = new VisualElement[Comfort.Marks.Length];

        public BrightnessMarks(string step, float side = 64f)
        {
            name = "brightness-marks";
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.justifyContent = Justify.SpaceAround;
            style.alignItems = Align.Center;
            style.paddingTop = style.paddingBottom = side * 0.45f;
            style.backgroundColor = Color.black;
            for (int i = 0; i < _marks.Length; i++)
            {
                var mark = new VisualElement { name = "mark-" + i, pickingMode = PickingMode.Ignore };
                mark.style.width = mark.style.height = side;
                mark.style.rotate = new Rotate(45f);
                Add(_marks[i] = mark);
            }
            Set(step);
        }

        public void Set(string step)
        {
            for (int i = 0; i < _marks.Length; i++)
            {
                float v = (float)Comfort.Shown(i, step);
                _marks[i].style.backgroundColor = new Color(v, v, v, 1f);
            }
        }
    }
}
