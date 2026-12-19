using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// The touch controls' rules (lane 6), apart from the screen so they can be tested: the one table from a touch to the fight's named actions
    /// (<see cref="FightAction"/>, sent through LiveKeys.PressAction), the stick's actions, the labels. Touch pass 2 (2026-12-13): on the hub's
    /// vocabulary (U-ACTIONS). (mac/phone-controls: the tap on the man no longer throws a fixed strike per part, a jab, a teep or a low kick whatever
    /// he held, which made a tap on his body or legs a kick: it is the page's aimed tap, <see cref="TouchAim"/>, through HostPad's click key.)
    /// </summary>
    public static class TouchControls
    {
        /// <summary>The fight-controls setting's values (PrefKeys.FightControls, DisplaySettings.Controls).</summary>
        public const string Target = "target", Buttons = "buttons";

        /// <summary>The stick's actions: up, left, down, right.</summary>
        public static readonly FightAction[] StickActions = { FightAction.MoveForward, FightAction.MoveLeft, FightAction.MoveBack, FightAction.MoveRight };

        /// <summary>The buttons scheme's strikes (labelled by <see cref="Label"/>).</summary>
        public static readonly FightAction[] AttackButtons =
        {
            FightAction.Jab, FightAction.Cross, FightAction.Uppercut, FightAction.Roundhouse, FightAction.LowKick, FightAction.Teep, FightAction.Knee, FightAction.Elbow,
        };

        /// <summary>The buttons both schemes have; held or tapped is FightKeys.IsHeld's.</summary>
        public static readonly FightAction[] CommonButtons = { FightAction.Guard, FightAction.Run, FightAction.LockOn, FightAction.Jump };

        /// <summary>An action's word in <paramref name="lang"/>: HudWords "action." and its name (the hub's, EN and ZH).</summary>
        public static string Label(FightAction action, Lang lang) => HudWords.Of(lang, WordKey(action));

        public static string WordKey(FightAction action) => "action." + action;

        /// <summary>
        /// The font size that fits <paramref name="label"/> on one line in <paramref name="width"/> panel units (less the padding), at most
        /// <paramref name="most"/> and at least <paramref name="least"/>: a CJK character is about one em wide, a Latin one about 0.56 em, a space 0.3.
        /// </summary>
        public static float FontSizeFor(string label, float width, float most = 13f, float least = 8f, float padding = 10f)
        {
            if (string.IsNullOrEmpty(label)) return most;
            float ems = 0f;
            foreach (char c in label) ems += c >= 0x2E80 ? 1f : c == ' ' ? 0.3f : char.IsUpper(c) ? 0.66f : 0.56f;
            float fit = (width - padding) / ems;
            return Mathf.Clamp(Mathf.Floor(fit * 2f) / 2f, least, most);
        }

        /// <summary>The scheme a setting's value asks for (an unknown value is the default, target).</summary>
        public static string Scheme(string value) => value == Buttons ? Buttons : Target;

        /// <summary>The stick's actions held for a drag of <paramref name="delta"/> (screen pixels, y up) past <paramref name="dead"/>: two at a slant (eight ways).</summary>
        public static List<FightAction> StickHeld(Vector2 delta, float dead)
        {
            var held = new List<FightAction>(2);
            if (delta.magnitude < dead) return held;
            Vector2 d = delta.normalized;
            const float slant = 0.38f;   // (sin 22.5 degrees: eight sectors)
            if (d.y > slant) held.Add(StickActions[0]);
            if (d.x < -slant) held.Add(StickActions[1]);
            if (d.y < -slant) held.Add(StickActions[2]);
            if (d.x > slant) held.Add(StickActions[3]);
            return held;
        }
    }
}
