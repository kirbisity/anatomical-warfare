using System.Collections.Generic;
using Hacs.Game.Host;
using Hacs.Menu;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>Where a tap on the opponent lands: nowhere, or one of the aimable parts (FightParts: head, body, legs).</summary>
    public enum TouchZone { None, Head, Body, Legs }

    /// <summary>
    /// The touch controls' rules (lane 6), apart from the screen so they can be tested: the one table from a touch to the fight's named actions
    /// (<see cref="FightAction"/>, sent through LiveKeys.PressAction), which part of the opponent a tap lands on, the strike a tap on a part throws, the
    /// stick's actions. Touch pass 2 (2026-12-13): on the hub's vocabulary (U-ACTIONS); no action the pad shadows in a duel (Hook, AimToggle) and none
    /// without a key (clinch, collar tie). Until the pad takes an aimed part, a part's tap throws the strike that goes there: head a jab, body a teep,
    /// legs a low kick.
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

        /// <summary>The part's key in FightParts (head, body, legs), or null.</summary>
        public static string PartOf(TouchZone zone) => zone == TouchZone.Head ? FightParts.Head : zone == TouchZone.Body ? FightParts.Body : zone == TouchZone.Legs ? FightParts.Legs : null;

        /// <summary>The part's word in <paramref name="lang"/> (HudWords "part.*").</summary>
        public static string Word(TouchZone zone, Lang lang) => PartOf(zone) is string part ? HudWords.Of(lang, FightParts.WordKey(part)) : "";

        /// <summary>The strike a tap on <paramref name="zone"/> throws (None for no part): head a jab, body a teep, legs a low kick.</summary>
        public static FightAction StrikeFor(TouchZone zone) =>
            zone == TouchZone.Head ? FightAction.Jab : zone == TouchZone.Body ? FightAction.Teep : zone == TouchZone.Legs ? FightAction.LowKick : FightAction.None;

        /// <summary>
        /// The part of the opponent at screen point <paramref name="tap"/>, from his drawn particles on the screen (<paramref name="screen"/>, Hacs.Sim.P's
        /// order: 0 head, 1 neck, 2-7 shoulders, elbows, hands, 8 pelvis, 9-10 hips, 11-12 knees, 13-14 feet): the part of the nearest bone segment, if
        /// it is within <paramref name="reach"/> pixels (else None). Head: head to neck; body: neck to pelvis, the arms; legs: hips to knees to feet.
        /// </summary>
        public static TouchZone ZoneAt(Vector2 tap, IReadOnlyList<Vector2> screen, float reach)
        {
            if (screen == null || screen.Count < 15) return TouchZone.None;
            float best = float.MaxValue;
            TouchZone zone = TouchZone.None;
            void Bone(int a, int b, TouchZone z)
            {
                float d = DistanceToSegment(tap, screen[a], screen[b]);
                if (d < best) { best = d; zone = z; }
            }
            Bone(0, 1, TouchZone.Head);
            Bone(1, 8, TouchZone.Body);
            Bone(2, 4, TouchZone.Body); Bone(4, 6, TouchZone.Body);
            Bone(3, 5, TouchZone.Body); Bone(5, 7, TouchZone.Body);
            Bone(2, 3, TouchZone.Body); Bone(9, 10, TouchZone.Body);
            Bone(9, 11, TouchZone.Legs); Bone(11, 13, TouchZone.Legs);
            Bone(10, 12, TouchZone.Legs); Bone(12, 14, TouchZone.Legs);
            // (the head is a ball, not a stick: a tap within its radius above the neck is the head)
            float head = Vector2.Distance(screen[0], screen[1]) * 0.9f;
            if (Vector2.Distance(tap, screen[0]) <= head) { best = 0; zone = TouchZone.Head; }
            return best <= reach ? zone : TouchZone.None;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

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
