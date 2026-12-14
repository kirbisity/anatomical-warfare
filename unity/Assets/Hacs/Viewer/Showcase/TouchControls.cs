using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>Where a tap on the opponent lands: nowhere, his head, his body (trunk and arms), his legs.</summary>
    public enum TouchZone { None, Head, Body, Legs }

    /// <summary>
    /// The touch controls' rules (lane 6, first pass), apart from the screen so they can be tested: the one table from a touch to the page's key names
    /// (<see cref="LiveKeys"/>), which part of the opponent a tap lands on, the keys a tap on a part sends, the stick's keys. The hub will expose named
    /// actions and body-part names later (its answer, 2026-12-13); then only this table changes.
    /// </summary>
    public static class TouchControls
    {
        /// <summary>The fight-controls setting's values (PrefKeys.FightControls, DisplaySettings.Controls).</summary>
        public const string Target = "target", Buttons = "buttons";

        // ---- the one table: touch to the page's key names (HostPad: KeyMove, OtherKey) ----------------------------------------------------
        /// <summary>The strike a tap on the head or body throws (jab), the one a tap on the legs throws (low kick), the aim's toggle (body: B).</summary>
        public const string StrikeKey = "j", LegStrikeKey = "o", AimToggleKey = "b";
        public const string GuardKey = "t", LockKey = "tab", JumpKey = " ", RunKey = "shift";
        /// <summary>The stick's keys: up, left, down, right (w a s d).</summary>
        public static readonly string[] StickKeys = { "w", "a", "s", "d" };
        /// <summary>The buttons scheme's attack buttons, in the page's key order (HostPad KeyOrder's punches, kicks, knee and elbow, the aim).</summary>
        public static readonly (string Label, string Key)[] AttackButtons =
        {
            ("Jab", "j"), ("Cross", "k"), ("Hook", "h"), ("Upper", "u"), ("Kick", "l"), ("Low kick", "o"), ("Teep", "i"), ("Knee", "n"), ("Elbow", "m"), ("Aim body", "b"),
        };
        /// <summary>The buttons both schemes have: held (guard, run) or tapped (lock on, jump).</summary>
        public static readonly (string Label, string Key, bool Held)[] CommonButtons =
        {
            ("Guard", GuardKey, true), ("Run", RunKey, true), ("Lock", LockKey, false), ("Jump", JumpKey, false),
        };

        /// <summary>The scheme a setting's value asks for (an unknown value is the default, target).</summary>
        public static string Scheme(string value) => value == Buttons ? Buttons : Target;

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

        /// <summary>
        /// The keys a tap on <paramref name="zone"/> sends, in order, each pressed and let go: the aim toggled first if the head or body is asked for
        /// and the aim (<paramref name="aimBody"/>, the pad's B toggle) is the other, then the strike; the legs take the low kick (a strike whose zones are
        /// the legs). <paramref name="aimBodyAfter"/> is the aim after them.
        /// </summary>
        public static string[] KeysForTap(TouchZone zone, bool aimBody, out bool aimBodyAfter)
        {
            aimBodyAfter = aimBody;
            switch (zone)
            {
                case TouchZone.Head:
                    aimBodyAfter = false;
                    return aimBody ? new[] { AimToggleKey, StrikeKey } : new[] { StrikeKey };
                case TouchZone.Body:
                    aimBodyAfter = true;
                    return aimBody ? new[] { StrikeKey } : new[] { AimToggleKey, StrikeKey };
                case TouchZone.Legs:
                    return new[] { LegStrikeKey };
                default:
                    return new string[0];
            }
        }

        /// <summary>The stick's keys held for a drag of <paramref name="delta"/> (screen pixels, y up) past <paramref name="dead"/>: w a s d, two at a slant (eight ways).</summary>
        public static List<string> StickHeld(Vector2 delta, float dead)
        {
            var held = new List<string>(2);
            if (delta.magnitude < dead) return held;
            Vector2 d = delta.normalized;
            const float slant = 0.38f;   // (sin 22.5 degrees: eight sectors)
            if (d.y > slant) held.Add(StickKeys[0]);
            if (d.x < -slant) held.Add(StickKeys[1]);
            if (d.y < -slant) held.Add(StickKeys[2]);
            if (d.x > slant) held.Add(StickKeys[3]);
            return held;
        }
    }
}
