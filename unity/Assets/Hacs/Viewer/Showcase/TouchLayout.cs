using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>The touch controls' parts placed by <see cref="TouchLayout"/>.</summary>
    public enum TouchPart { Stick, Guard, Crawl, Lock, Jump, StepOut, Action, Art, Swap, Horse, Status, Strike0, Strike1, Strike2, Strike3, Strike4, Strike5 }

    /// <summary>What of the battle screen (Player/Hud) a finger presses while the fight goes on, placed by <see cref="TouchLayout.Hud"/>.</summary>
    public enum HudPart { Arms, Log, Pause, Conclude, Orders }

    /// <summary>
    /// mac/phone-controls: where the web puts each touch control (boxer.css .stick, .fight-button and the rest, fightui.css's Buttons layout and
    /// .step-button, and their media queries: an upright phone (max-width 520px, 380px), one on its side (max-height 480px, 400px), a short
    /// upright one; the mobile pass of 2026-12-01), as rects in the touch panel's units, which are the web's CSS px (HudPanelScale draws the touch
    /// panel at the web's scale on a phone). Pure: the tests place the controls at the iPhone's sizes, upright and on its side.
    /// <see cref="Footer"/> is the web's --controls-height (its footer, here the HUD's bottom bar of Menu, Pause and Restart).
    /// </summary>
    public static class TouchLayout
    {
        /// <summary>The web's --controls-height (56px), the footer's height over the safe area's bottom.</summary>
        public const float Footer = 56f;
        /// <summary>The least side of a control (Apple's 44 pt; the web's 40 px sidearm and horse buttons are raised to it).</summary>
        public const float Least = 44f;
        /// <summary>A Buttons-scheme strike button's side (fightui.css .fu-btn, 68px).</summary>
        public const float StrikeSize = 68f;

        // fightui/buttons.js FIGHT_UI_SLOTS: each strike button's centre, px left of the right edge and above the footer, round the Guard's.
        private static readonly Vector2[] Slots = { new Vector2(206, 64), new Vector2(186, 140), new Vector2(128, 194), new Vector2(52, 210), new Vector2(282, 112), new Vector2(262, 196) };

        /// <summary>The safe area's insets (the web's env(safe-area-inset-*)), in the panel's units.</summary>
        public struct Insets
        {
            public float Left, Right, Top, Bottom;
            public Insets(float left, float right, float top, float bottom) { Left = left; Right = right; Top = top; Bottom = bottom; }
        }

        /// <summary>
        /// Every control's rect (top-left origin, panel units) on a <paramref name="width"/> by <paramref name="height"/> panel with
        /// <paramref name="safe"/> insets; <paramref name="buttons"/>: the Buttons scheme (else Body, the tap on the man).
        /// </summary>
        public static Dictionary<TouchPart, Rect> Place(float width, float height, Insets safe, bool buttons)
        {
            var at = new Dictionary<TouchPart, Rect>();
            float w = width, h = height;
            float c = Footer + safe.Bottom;
            // (the web's media queries: boxer.css's phone block (max-width 560px or max-height 480px), fightui.css's upright phone (520px, 380px),
            // a phone on its side (max-height 480px), the mobile pass's Safari height on its side (400px) and short upright phone)
            bool phone = w <= 560f || h <= 480f, narrow = w <= 520f, tiny = w <= 380f, shortSide = h <= 480f, shortLand = h <= 400f && w >= h;
            bool shortUpright = narrow && h <= 720f && h >= 481f;
            Rect FromRight(float right, float bottom, float size) => new Rect(w - safe.Right - right - size, h - bottom - size, size, size);
            Rect FromLeft(float left, float bottom, float size) => new Rect(safe.Left + left, h - bottom - size, size, size);
            Rect TopRight(float right, float top, float size) => new Rect(w - safe.Right - right - size, safe.Top + top, size, size);

            // the stick (boxer.css .stick, its phone block; fightui.css's Buttons stick upright; the mobile pass on its side)
            float stickLeft = phone ? 16f : 20f, stick = phone ? (tiny ? 108f : 120f) : 140f, stickBottom = phone ? 58f : 66f;
            if (buttons && narrow) { stick = 100f; stickBottom = 48f; }
            if (buttons && tiny) { stick = 92f; stickBottom = 40f; }
            if (shortLand) { stick = 96f; stickBottom = 46f; }
            // (clear of the player's status under it, 6px over the footer and 40px tall: the web's small-phone Buttons stick at 40px sat on it)
            stickBottom = Mathf.Max(stickBottom, (phone ? 6f : 8f) + 40f);
            at[TouchPart.Stick] = FromLeft(stickLeft, c + stickBottom, stick);

            // Step out, beside the stick (fightui.css .step-button)
            float stepLeft = 172f, stepBottom = 107f, step = 58f;
            // (Buttons upright: the web's 72px put Step out under the fan's outer button (13 px over it on a 393 px phone); 48px clears it, over the status)
            if (narrow) { stepLeft = 144f; stepBottom = 92f; step = 52f; if (buttons) { stepLeft = 124f; stepBottom = 48f; } }
            if (buttons && tiny) { stepLeft = 114f; stepBottom = 62f; step = 48f; }
            if (shortSide) { stepLeft = 214f; stepBottom = 76f; }
            at[TouchPart.StepOut] = FromLeft(stepLeft, c + stepBottom, step);

            // the weapon art: over the stick; on its side, right of it over the status (boxer.css .art-button)
            at[TouchPart.Art] = shortSide ? FromLeft(150f, c + 76f, 58f) : phone ? FromLeft(16f, c + 192f, 64f) : FromLeft(20f, c + 222f, 78f);

            // the player's status, low at the left under the stick (boxer.css .player-status: min(220px, 34vw))
            at[TouchPart.Status] = new Rect(safe.Left + (phone ? 16f : 20f), h - c - (phone ? 6f : 8f) - 40f, Mathf.Min(220f, 0.34f * w), 40f);

            // the sidearm and the horse: small, against the right edge over the column; on its side, in the top bar (boxer.css)
            float kitRight = phone ? 36f : 42f;
            float swapBottom = phone ? 346f : 430f, horseBottom = phone ? 392f : 476f;

            if (!buttons)
            {
                // Body: the column at the right edge, bottom to top: Crawl, Guard, Jump, the special action; Lock left of Crawl and Guard
                if (phone)
                {
                    at[TouchPart.Crawl] = FromRight(30f, c + 4f, 52f);
                    at[TouchPart.Guard] = FromRight(18f, c + 62f, 76f);
                    at[TouchPart.Lock] = FromRight(82f, c + 18f, 64f);
                    at[TouchPart.Jump] = FromRight(28f, c + 146f, 56f);
                    at[TouchPart.Action] = shortSide ? FromRight(96f, c + 140f, 60f) : FromRight(26f, c + 212f, 60f);
                }
                else
                {
                    at[TouchPart.Guard] = FromRight(14f, c + 76f, 96f);
                    at[TouchPart.Crawl] = FromRight(31f, c + 6f, 62f);
                    at[TouchPart.Lock] = FromRight(92f, c + 24f, 72f);
                    at[TouchPart.Jump] = FromRight(28f, c + 180f, 68f);
                    at[TouchPart.Action] = FromRight(24f, c + 262f, 76f);
                }
                if (!shortSide)
                {
                    at[TouchPart.Swap] = FromRight(kitRight - 2f, c + swapBottom, Least);
                    at[TouchPart.Horse] = shortUpright ? FromRight(82f - 2f, c + 346f, Least) : FromRight(kitRight - 2f, c + horseBottom, Least);
                }
            }
            else
            {
                // Buttons: the fan of strikes round the Guard, the cluster raised off the footer (--fu-raise) to leave Crawl and Lock their places
                float raise = shortSide ? 0f : narrow ? 46f : 50f;
                float s = shortLand ? 0.74f : narrow ? 0.88f : 1f;
                // (on its side at Safari's height the web draws the fan closer (0.74) but keeps the buttons 68px, which then overlap by up to 10 px: here
                // they shrink with it, 50px, over the 44 pt least)
                float size = Mathf.Max(Least, StrikeSize * Mathf.Min(1f, s / 0.88f));
                for (int i = 0; i < Slots.Length; i++)
                {
                    float cx = w - safe.Right - Slots[i].x * s, cy = h - c - raise - Slots[i].y * s;
                    at[TouchPart.Strike0 + i] = new Rect(cx - size / 2f, cy - size / 2f, size, size);
                }
                if (shortSide)
                {
                    at[TouchPart.Guard] = FromRight(14f, c + raise + 12f, 84f);
                    at[TouchPart.Crawl] = FromRight(276f, c + 6f, 48f);
                    at[TouchPart.Lock] = FromRight(336f, c + 22f, 56f);
                    at[TouchPart.Jump] = FromRight(90f, c + (shortLand ? 176f : 232f), 50f);
                    at[TouchPart.Action] = FromRight(206f, c + (shortLand ? 172f : 228f), 58f);
                }
                else if (narrow)
                {
                    at[TouchPart.Guard] = FromRight(14f, c + raise + 12f, 92f);
                    at[TouchPart.Crawl] = FromRight(36f, c + 4f, 48f);
                    at[TouchPart.Lock] = FromRight(94f, c + 18f, 56f);
                    at[TouchPart.Jump] = FromRight(26f, c + raise + 244f, 52f);
                    at[TouchPart.Action] = FromRight(96f, c + raise + 226f, 70f);
                    at[TouchPart.Swap] = FromRight(kitRight - 2f, c + raise + 376f, Least);
                    at[TouchPart.Horse] = FromRight(kitRight - 2f, c + raise + 422f, Least);
                }
                else
                {
                    at[TouchPart.Guard] = FromRight(14f, c + raise + 12f, 104f);
                    at[TouchPart.Crawl] = FromRight(39f, c + 4f, 54f);
                    at[TouchPart.Lock] = FromRight(102f, c + 18f, 60f);
                    at[TouchPart.Jump] = FromRight(23f, c + raise + 272f, 58f);
                    at[TouchPart.Action] = FromRight(105f, c + raise + 250f, 70f);
                    at[TouchPart.Swap] = FromRight(kitRight - 2f, c + raise + 412f, Least);
                    at[TouchPart.Horse] = FromRight(kitRight - 2f, c + raise + 458f, Least);
                }
            }
            // (on its side, and wherever the web's place runs into the battle screen's own buttons at the top right, Hud: under those)
            float under = HudRow(w, h) + Least + (shortSide ? 8f : 4f);
            if (!at.ContainsKey(TouchPart.Swap) || at[TouchPart.Swap].yMin < safe.Top + under || at[TouchPart.Horse].yMin < safe.Top + under)
            {
                at[TouchPart.Swap] = TopRight(shortSide ? 4f : 12f, under, Least);
                at[TouchPart.Horse] = TopRight(shortSide ? 150f : 62f, under, Least);
            }
            return at;
        }

        /// <summary>The battle screen's upright layout: its bar spans the screen and the arms and the corner stand under it.</summary>
        public static bool HudNarrow(float width, float height) => width < 640f || height > 480f && width < 1000f;

        // (the row of the arms' cards and of the log's and the pause's buttons, from the safe area's top)
        private static float HudRow(float width, float height) => HudNarrow(width, height) ? 84f : 10f;

        /// <summary>
        /// Where the battle screen's own buttons stand on a touch screen, in the same units and clear of every control above: the two are drawn on panels of their own and know
        /// nothing of each other. <paramref name="arms"/>: how many cards he may command.
        /// </summary>
        public static Dictionary<HudPart, Rect> Hud(float width, float height, Insets safe, int arms = 4)
        {
            float row = safe.Top + HudRow(width, height), right = width - safe.Right - 12f, middle = (safe.Left + width - safe.Right) / 2f;
            bool side = height <= 480f;
            return new Dictionary<HudPart, Rect>
            {
                [HudPart.Arms] = new Rect(safe.Left + 12f, row, 64f * arms, Least),
                [HudPart.Pause] = new Rect(right - Least, row, Least, Least),
                [HudPart.Log] = new Rect(right - 2f * Least - 6f, row, Least, Least),
                [HudPart.Conclude] = new Rect(middle - 66f, safe.Top + (side ? 120f : HudNarrow(width, height) ? 134f : 104f), 132f, Least),
                // (on its side left of the middle: there the Buttons' Lock and Crawl come down to it)
                [HudPart.Orders] = new Rect(side ? safe.Left + 240f : middle - 33f, height - safe.Bottom - 12f - 66f, 66f, 66f),
            };
        }

        /// <summary>Where the look hint stands (boxer.css .zone-hints): under the clock, its top left corner; on its side, at the left over the status.</summary>
        public static Vector2 LookHint(float width, float height, Insets safe) =>
            height <= 480f ? new Vector2(safe.Left + 16f, safe.Top + 72f) : new Vector2(0f, safe.Top + 66f);

        /// <summary>The panel's safe-area insets from the screen's (<paramref name="safe"/>, in screen px, bottom-left origin) on a <paramref name="screen"/>-px screen.</summary>
        public static Insets FromSafeArea(Rect safe, Vector2 screen, Vector2 panel)
        {
            if (screen.x <= 0 || screen.y <= 0) return default;
            float sx = panel.x / screen.x, sy = panel.y / screen.y;
            return new Insets(safe.xMin * sx, (screen.x - safe.xMax) * sx, (screen.y - safe.yMax) * sy, safe.yMin * sy);
        }
    }
}
