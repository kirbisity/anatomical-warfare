using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (mac/hud-legible) The HUD's panels the hit badges (KO, DOWN, KNOCKED OFF ...) must not be drawn over: the duel HUD's cards, clock and controls,
    /// the Battle Mode HUD's strength bar and orders, the touch controls. Each owner names its elements (<see cref="Set"/>); each frame
    /// <see cref="Collect"/> gives the shown ones' rects as shares of their own panel (0..1, top-left origin), so the rects of panels at different
    /// scales (the touch panel's finger-size floor, HudPanelScale.Fitted, a clip's texture) meet in one space. <see cref="Place"/> moves a badge out of
    /// them: into the screen first, then by the least move that clears each rect and stays on the screen.
    /// </summary>
    public static class HudKeepOut
    {
        /// <summary>An element kept clear: its own box, or the union of its shown children's (a centred row laid across the whole width).</summary>
        public struct Zone
        {
            public VisualElement Element;
            public bool ByChildren;
            public Zone(VisualElement element, bool byChildren = false) { Element = element; ByChildren = byChildren; }
        }

        private static readonly Dictionary<object, Zone[]> Owners = new Dictionary<object, Zone[]>();

        /// <summary>The space between a badge and a panel it is pushed off, in the badge's panel units.</summary>
        public const float Gap = 3f;

        /// <summary>Name <paramref name="owner"/>'s zones (replacing what it named before).</summary>
        public static void Set(object owner, params Zone[] zones) { if (owner != null) Owners[owner] = zones; }

        /// <summary>Forget <paramref name="owner"/>'s zones.</summary>
        public static void Clear(object owner) { if (owner != null) Owners.Remove(owner); }

        /// <summary>The shown zones' rects now, as shares of their panel (0..1, top-left origin), into <paramref name="into"/> (cleared first).</summary>
        public static void Collect(List<Rect> into)
        {
            into.Clear();
            foreach (KeyValuePair<object, Zone[]> owner in Owners)
            {
                if (owner.Key is Object unity && unity == null) continue;
                Zone[] zones = owner.Value;
                if (zones == null) continue;
                for (int i = 0; i < zones.Length; i++)
                {
                    VisualElement e = zones[i].Element;
                    if (e == null || e.panel == null || !Shown(e)) continue;
                    Rect whole = e.panel.visualTree.worldBound;
                    if (!(whole.width > 0) || !(whole.height > 0)) continue;
                    Rect box;
                    if (!zones[i].ByChildren) box = e.worldBound;
                    else
                    {
                        bool any = false;
                        box = default;
                        foreach (VisualElement child in e.Children())
                        {
                            if (child.resolvedStyle.display == DisplayStyle.None) continue;
                            Rect c = child.worldBound;
                            if (!Usable(c)) continue;
                            box = any ? Rect.MinMaxRect(Mathf.Min(box.xMin, c.xMin), Mathf.Min(box.yMin, c.yMin), Mathf.Max(box.xMax, c.xMax), Mathf.Max(box.yMax, c.yMax)) : c;
                            any = true;
                        }
                        if (!any) continue;
                    }
                    if (!Usable(box)) continue;
                    into.Add(new Rect((box.x - whole.x) / whole.width, (box.y - whole.y) / whole.height, box.width / whole.width, box.height / whole.height));
                }
            }
        }

        private static bool Usable(Rect r) => r.width > 0 && r.height > 0 && !float.IsNaN(r.x) && !float.IsNaN(r.y);

        private static bool Shown(VisualElement e)
        {
            for (; e != null; e = e.hierarchy.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden || e.resolvedStyle.opacity <= 0.01f) return false;
            return true;
        }

        /// <summary>
        /// Where <paramref name="badge"/> is drawn so it stays on <paramref name="screen"/> and off every rect of <paramref name="keepOut"/> (all in one
        /// panel's units, each grown by <paramref name="gap"/>): first moved onto the screen; then, if it touches a rect, by the least straight move (up,
        /// down, left or right to a rect's edge) that clears them all and keeps it on the screen. With no such move (a screen full of panels) it is
        /// lifted above the rects it touches, kept on the screen.
        /// </summary>
        public static Rect Place(Rect badge, Rect screen, IReadOnlyList<Rect> keepOut, float gap = Gap)
        {
            badge = OnScreen(badge, screen);
            if (keepOut == null || Clear(badge, keepOut, gap)) return badge;
            Vector2 best = Vector2.zero;
            float bestCost = float.PositiveInfinity;
            for (int i = 0; i < keepOut.Count; i++)
            {
                Rect g = Grown(keepOut[i], gap);
                Try(new Vector2(0, g.yMin - badge.yMax)); Try(new Vector2(0, g.yMax - badge.yMin));
                Try(new Vector2(g.xMin - badge.xMax, 0)); Try(new Vector2(g.xMax - badge.xMin, 0));
            }
            if (!float.IsPositiveInfinity(bestCost)) return new Rect(badge.position + best, badge.size);
            // (no straight move clears them all: above the highest rect it touches)
            float top = badge.yMin;
            for (int i = 0; i < keepOut.Count; i++) { Rect g = Grown(keepOut[i], gap); if (badge.Overlaps(g)) top = Mathf.Min(top, g.yMin - badge.height); }
            return OnScreen(new Rect(badge.x, top, badge.width, badge.height), screen);

            void Try(Vector2 move)
            {
                float cost = Mathf.Abs(move.x) + Mathf.Abs(move.y);
                if (cost >= bestCost) return;
                var at = new Rect(badge.position + move, badge.size);
                if (at.xMin < screen.xMin - 0.01f || at.xMax > screen.xMax + 0.01f || at.yMin < screen.yMin - 0.01f || at.yMax > screen.yMax + 0.01f) return;
                if (!Clear(at, keepOut, gap)) return;
                bestCost = cost;
                best = move;
            }
        }

        /// <summary>
        /// The first <paramref name="count"/> <paramref name="badges"/> placed into <paramref name="placed"/>: those already on the screen and clear of
        /// <paramref name="keepOut"/> stay where they are; the rest are placed (<see cref="Place"/>), the newest first (the last in the list: a man's
        /// newest plate is nearest him), each clear of the panels, of the plates that stay and of those placed before it, so two plates pushed to one
        /// edge stack instead of lying on each other. <paramref name="keepOut"/> is grown by the plates (the caller's list, collected anew each frame).
        /// </summary>
        public static void PlaceAll(Rect[] badges, int count, Rect screen, List<Rect> keepOut, Rect[] placed)
        {
            for (int i = 0; i < count; i++)
            {
                Rect at = Place(badges[i], screen, keepOut);
                bool stays = at.position == badges[i].position;
                placed[i] = stays ? badges[i] : new Rect(float.NaN, float.NaN, 0, 0);
            }
            for (int i = 0; i < count; i++) if (!float.IsNaN(placed[i].x)) keepOut.Add(placed[i]);
            for (int i = count - 1; i >= 0; i--)
            {
                if (!float.IsNaN(placed[i].x)) continue;
                placed[i] = Place(badges[i], screen, keepOut);
                keepOut.Add(placed[i]);
            }
        }

        private static Rect Grown(Rect r, float gap) => Rect.MinMaxRect(r.xMin - gap, r.yMin - gap, r.xMax + gap, r.yMax + gap);

        // (touching a grown rect's edge is clear: the overlap test is strict)
        private static bool Clear(Rect badge, IReadOnlyList<Rect> keepOut, float gap)
        {
            for (int i = 0; i < keepOut.Count; i++)
            {
                Rect g = Grown(keepOut[i], gap);
                if (badge.xMax > g.xMin + 0.01f && badge.xMin < g.xMax - 0.01f && badge.yMax > g.yMin + 0.01f && badge.yMin < g.yMax - 0.01f) return false;
            }
            return true;
        }

        /// <summary><paramref name="badge"/> moved the least to lie on <paramref name="screen"/> (centred on it where it is the wider).</summary>
        public static Rect OnScreen(Rect badge, Rect screen)
        {
            float x = badge.width >= screen.width ? screen.center.x - badge.width / 2 : Mathf.Clamp(badge.x, screen.xMin, screen.xMax - badge.width);
            float y = badge.height >= screen.height ? screen.center.y - badge.height / 2 : Mathf.Clamp(badge.y, screen.yMin, screen.yMax - badge.height);
            return new Rect(x, y, badge.width, badge.height);
        }

        /// <summary>The <paramref name="shares"/> (rects as shares of a panel) in the units of a panel <paramref name="width"/> by <paramref name="height"/>.</summary>
        public static void ToPanel(List<Rect> shares, float width, float height)
        {
            for (int i = 0; i < shares.Count; i++)
            {
                Rect s = shares[i];
                shares[i] = new Rect(s.x * width, s.y * height, s.width * width, s.height * height);
            }
        }
    }
}
