using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Menu.UI
{
    /// <summary>
    /// What a screen says of itself to the gamepad: classes on its elements, read by the player's pad layer (PadScreens), which finds everything that can be pressed by itself. A
    /// screen marks only what it cannot know: which button is Back, which row is tabs, which are X, Y and Start, where the choice stands first.
    /// </summary>
    public static class PadMarks
    {
        /// <summary>B presses it.</summary>
        public const string Back = "pad-back";
        /// <summary>A row of buttons of which one is on (<see cref="On"/>, or the screen's own "on" or "tab-on"): LB and RB press the one before and after.</summary>
        public const string Tabs = "pad-tabs";
        /// <summary>X, Y and Menu press it: the one nearest the choice, going out through what holds it.</summary>
        public const string X = "pad-x", Y = "pad-y", Start = "pad-start";
        /// <summary>The choice stands here when the screen is first opened.</summary>
        public const string First = "pad-first";
        /// <summary>A panel over the screen: while it is up the pad is in it alone.</summary>
        public const string Modal = "pad-modal";
        /// <summary>Never chosen (what it does is done another way on a pad).</summary>
        public const string Skip = "pad-skip";
        /// <summary>Chosen though it is no button.</summary>
        public const string Stop = "pad-stop";
        /// <summary>The tab that is on, where the screen marks it by colour alone.</summary>
        public const string On = "pad-on";

        private sealed class Acts
        {
            public Action<int> Sides;
            public Action<float> Turn;
            public Action Settled;
        }

        private static readonly ConditionalWeakTable<VisualElement, Acts> Of = new ConditionalWeakTable<VisualElement, Acts>();

        /// <summary>Marks an element with one or more of the classes above.</summary>
        public static T Pad<T>(this T element, params string[] marks) where T : VisualElement
        {
            foreach (string mark in marks) element.AddToClassList(mark);
            return element;
        }

        /// <summary>Left and right on it do this (a carousel turned) and do not move the choice.</summary>
        public static T PadSides<T>(this T element, Action<int> sides) where T : VisualElement
        {
            Of.GetOrCreateValue(element).Sides = sides;
            element.AddToClassList(Stop);
            return element;
        }

        /// <summary>The right stick, pushed across, turns it by so many degrees (a head).</summary>
        public static T PadTurn<T>(this T element, Action<float> degrees) where T : VisualElement
        {
            Of.GetOrCreateValue(element).Turn = degrees;
            element.AddToClassList("pad-turns");
            return element;
        }

        /// <summary>Told once a slider moved by the pad is let go, as a mouse's button coming up tells it.</summary>
        public static T PadSettled<T>(this T element, Action settled) where T : VisualElement
        {
            Of.GetOrCreateValue(element).Settled = settled;
            return element;
        }

        public static Action<int> SidesOf(VisualElement element) => element != null && Of.TryGetValue(element, out Acts a) ? a.Sides : null;
        public static Action<float> TurnOf(VisualElement element) => element != null && Of.TryGetValue(element, out Acts a) ? a.Turn : null;
        public static Action SettledOf(VisualElement element) => element != null && Of.TryGetValue(element, out Acts a) ? a.Settled : null;
    }

    /// <summary>A field the pad goes into and works with a cursor of its own (the battle's floor), instead of moving the choice.</summary>
    public interface IPadField
    {
        /// <summary>The cursor shown (true) and hidden.</summary>
        void PadEnter(bool on);
        /// <summary>The cursor moved (px); the map moved under it.</summary>
        void PadMove(Vector2 by);
        void PadPan(Vector2 by);
        void PadZoom(float by);
        /// <summary>A down (true) and up: a press puts a man down or takes one up, a press held while the cursor moves draws a block or carries him.</summary>
        void PadPress(bool down);
        /// <summary>X: the man under the cursor taken away.</summary>
        void PadErase();
        /// <summary>Y and the shoulders: the next unit, the other side.</summary>
        void PadNext();
        void PadSide(int step);
        /// <summary>The shorter side of the map (px): the cursor's speed goes by it.</summary>
        float PadSpan { get; }
        /// <summary>A block is being drawn, or a man carried.</summary>
        bool PadHeld { get; }
        /// <summary>A panel about a man picked is up on the field: the pad goes to it.</summary>
        VisualElement PadAsks { get; }
    }
}
