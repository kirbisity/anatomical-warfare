using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// (mac/hud-legible) <see cref="HudKeepOut.Place"/>: the hit badges (DOWN, KNOCKED OFF ...) are kept on the screen and off the HUD's panels (the
    /// cards and the strength bar at the top, the speed and Menu strip and the orders at the bottom, the touch controls), at the panel sizes
    /// HudPanelScale.Fitted gives a desktop and a phone.
    /// </summary>
    public class HudKeepOutTests
    {
        private static readonly Rect Screen = new Rect(0, 0, 1280, 720);
        private static readonly Rect TopCard = new Rect(12, 10, 340, 60), BottomBar = new Rect(380, 672, 520, 36);

        private static void AssertClear(Rect badge, Rect screen, IList<Rect> keepOut)
        {
            Assert.IsTrue(badge.xMin >= screen.xMin - 0.01f && badge.xMax <= screen.xMax + 0.01f && badge.yMin >= screen.yMin - 0.01f && badge.yMax <= screen.yMax + 0.01f, $"on the screen: {badge}");
            foreach (Rect r in keepOut) Assert.IsFalse(badge.Overlaps(r), $"{badge} clear of {r}");
        }

        [Test]
        public void BadgeOverTheBottomBarIsLiftedAboveIt()
        {
            var keep = new List<Rect> { TopCard, BottomBar };
            var badge = new Rect(600, 680, 60, 22);
            Rect at = HudKeepOut.Place(badge, Screen, keep);
            AssertClear(at, Screen, keep);
            Assert.AreEqual(badge.x, at.x, 1e-3f, "lifted straight up, not slid sideways");
            Assert.AreEqual(BottomBar.yMin - HudKeepOut.Gap, at.yMax, 1e-3f, "just above the bar");
        }

        [Test]
        public void BadgeOverATopCardIsPushedBelowIt()
        {
            var keep = new List<Rect> { TopCard, BottomBar };
            var badge = new Rect(150, 40, 60, 22);
            Rect at = HudKeepOut.Place(badge, Screen, keep);
            AssertClear(at, Screen, keep);
            Assert.AreEqual(TopCard.yMax + HudKeepOut.Gap, at.yMin, 1e-3f, "just below the card");
        }

        [Test]
        public void BadgeOffTheScreenIsBroughtOnIt()
        {
            var keep = new List<Rect> { TopCard, BottomBar };
            Rect at = HudKeepOut.Place(new Rect(1260, 740, 80, 22), Screen, keep);
            AssertClear(at, Screen, keep);
            at = HudKeepOut.Place(new Rect(-50, -30, 80, 22), Screen, keep);
            AssertClear(at, Screen, keep);
        }

        [Test]
        public void BadgeClearOfThePanelsStaysPut()
        {
            var badge = new Rect(640, 300, 60, 22);
            Assert.AreEqual(badge, HudKeepOut.Place(badge, Screen, new List<Rect> { TopCard, BottomBar }));
            Assert.AreEqual(badge, HudKeepOut.Place(badge, Screen, null));
        }

        [Test]
        public void BadgeBetweenTwoPanelsClearsBoth()
        {
            // (the orders row just above the speed strip: lifted out of one must not land in the other)
            var orders = new Rect(300, 630, 680, 30);
            var keep = new List<Rect> { BottomBar, orders };
            Rect at = HudKeepOut.Place(new Rect(620, 660, 60, 22), Screen, keep);
            AssertClear(at, Screen, keep);
        }

        [Test]
        public void TwoBadgesPushedToOneEdgeStack()
        {
            // (a man's KNOCKED OFF over his DOWN, both on the bottom strip, and another man's badge clear of it all: the two lifted ones stack, the other stays)
            var keep = new List<Rect> { TopCard, BottomBar };
            var badges = new[] { new Rect(600, 656, 90, 22), new Rect(610, 682, 60, 22), new Rect(200, 300, 60, 22) };
            var placed = new Rect[3];
            HudKeepOut.PlaceAll(badges, 3, Screen, keep, placed);
            Assert.AreEqual(badges[2], placed[2], "a badge clear of the panels stays put");
            var panels = new List<Rect> { TopCard, BottomBar };
            for (int i = 0; i < 3; i++) AssertClear(placed[i], Screen, panels);
            Assert.IsFalse(placed[0].Overlaps(placed[1]), $"the two lifted badges stack: {placed[0]} and {placed[1]}");
            Assert.Less(placed[0].yMax, placed[1].yMax, "the newest (DOWN) nearest the man, the older above it");
        }

        [Test]
        public void TouchAndPhoneLayoutsAtTheFittedScale()
        {
            // the touch controls' panel and the HUD's are at different scales (the finger-size floor): the zones travel as shares of their panel
            foreach ((float width, float height, float dpi) in new[] { (1920f, 1080f, 96f), (2560f, 1440f, 96f), (2532f, 1170f, 460f), (1334f, 750f, 326f) })
            {
                float hudScale = HudPanelScale.ScaleFor(dpi, 96f, 96f, 1f, width, height);
                float touchScale = HudPanelScale.ScaleFor(dpi, 96f, 96f, 1f, width, height, 48f);
                var hud = new Rect(0, 0, width / hudScale, height / hudScale);
                var touch = new Rect(0, 0, width / touchScale, height / touchScale);
                // (LiveTouch's layout in its own units: the stick bottom left, the common column and the strikes bottom right)
                var touchRects = new[]
                {
                    new Rect(24, touch.height - 52 - 140, 140, 140),
                    new Rect(touch.width - 16 - 84, touch.height - 52 - 4 * 56, 84, 4 * 56),
                    new Rect(touch.width - 16 - 84 - 20 - 5 * 84, touch.height - 52 - 2 * 56, 5 * 84, 2 * 56),
                };
                var shares = new List<Rect>();
                foreach (Rect r in touchRects) shares.Add(new Rect(r.x / touch.width, r.y / touch.height, r.width / touch.width, r.height / touch.height));
                HudKeepOut.ToPanel(shares, hud.width, hud.height);
                for (int i = 0; i < touchRects.Length; i++)
                {
                    Assert.AreEqual(touchRects[i].x / touch.width, shares[i].x / hud.width, 1e-4f);
                    Assert.AreEqual(touchRects[i].yMax / touch.height, shares[i].yMax / hud.height, 1e-4f);
                }
                // a badge over each control, in the HUD panel's units, lands clear of all of them
                foreach (Rect r in shares)
                {
                    Rect at = HudKeepOut.Place(new Rect(r.center.x - 30, r.center.y - 11, 60, 22), hud, shares);
                    AssertClear(at, hud, shares);
                }
            }
        }
    }
}
