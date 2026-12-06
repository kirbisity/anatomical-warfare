using NUnit.Framework;
using UnityEngine;
using Hacs.Viewer.Showcase.Fx;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// Slice V2: the page's small effects at the page's own numbers, worked by hand from the source: battlefx.js battleFxGlint (glintSharpness 0.1, glintBevel 0.55),
    /// weaponview.js bladeBloodMaterial's run of blood, overdraftview.js pulsedFade (WORLD.overdraft.screen.pulse 0.12), and the icons kept off each other.
    /// </summary>
    public class LiveExtrasTests
    {
        private static readonly Vector3 From = Vector3.zero, To = Vector3.right, Flat = Vector3.up, Edge = Vector3.forward;

        [Test]
        public void The_sun_straight_over_a_blade_glints_at_its_middle_for_an_eye_over_it()
        {
            Assert.IsTrue(LiveExtras.Glint(From, To, Flat, Edge, Vector3.up, new Vector3(0.5f, 5f, 0f), out Vector3 at, out float strength));
            Assert.AreEqual(0.5f, at.x, 1e-5f);
            Assert.AreEqual(1f, strength, 1e-5f);
            // (an eye off to the edge's side, inside the bevels' turn of 0.55: still on the mirror line, in full)
            Assert.IsTrue(LiveExtras.Glint(From, To, Flat, Edge, Vector3.up, new Vector3(0.5f, 5f, 5f), out at, out strength));
            Assert.AreEqual(0.5f, at.x, 1e-5f);
            Assert.AreEqual(1f, strength, 1e-4f);
        }

        [Test]
        public void No_glint_past_the_bevels_turn_or_off_the_mirror_line()
        {
            // the half vector 0.847 across the edge for each part across the flat: exp(-((0.847 - 0.55) / 0.15)^2) = 0.02, under the 0.04 the page draws from
            Assert.IsFalse(LiveExtras.Glint(From, To, Flat, Edge, Vector3.up, new Vector3(0.5f, 1f, 6f), out _, out float strength));
            Assert.AreEqual(0.0197f, strength, 0.002f);
            // the sun down the blade's length: the mirror line is past the point (kept at 92% of the blade), 0.34 off: exp(-(3.4)^2)
            Assert.IsFalse(LiveExtras.Glint(From, To, Flat, Edge, new Vector3(1f, 1f, 0f), new Vector3(0.5f, 5f, 0f), out Vector3 at, out strength));
            Assert.AreEqual(0.92f, at.x, 1e-5f);
            Assert.Less(strength, 1e-4f);
        }

        [Test]
        public void Blood_lies_on_the_blade_where_it_met_him_and_no_further_than_its_reach()
        {
            // where sin(y * 190) is 1 the run is full: all of the amount at the place it met him
            float at = Mathf.PI / 380f;
            Assert.AreEqual(0.7f, LiveExtras.BladeWet(at, 0.7f, 0.2f, 0f, at, 0f), 1e-5f);
            // past 1.3 of its reach (the run's far edge at its fullest) there is none
            Assert.AreEqual(0f, LiveExtras.BladeWet(at, 0.7f, 0.2f, 0f, at + 0.27f, 0f), 0f);
            Assert.AreEqual(0f, LiveExtras.BladeWet(at, 0.7f, 0.2f, 0f, at - 0.27f, 0f), 0f);
        }

        [Test]
        public void The_overdrafts_fade_dips_with_the_heartbeat_more_the_deeper_he_is()
        {
            Assert.AreEqual(0.5 * (1 - 0.12 * 0.5), LiveScreenFx.PulsedFade(0.5, 0), 1e-12);
            Assert.AreEqual(0.5, LiveScreenFx.PulsedFade(0.5, 1), 1e-12);
            Assert.AreEqual(0.88, LiveScreenFx.PulsedFade(1, 0), 1e-12);
            Assert.AreEqual(0, LiveScreenFx.PulsedFade(0, 0.3), 0);
        }

        [Test]
        public void An_older_plate_that_would_cover_a_newer_one_is_lifted_clear_of_it()
        {
            float[] lefts = { 100f, 110f }, tops = { 200f, 198f }, widths = { 90f, 120f };
            LiveScreenFx.Declutter(lefts, tops, widths, 26f, 2);
            Assert.AreEqual(200f, tops[0], 0f, "the newest stays at its body part");
            Assert.AreEqual(174f, tops[1], 0f);
            // apart across the screen: each stays where the page puts it
            float[] far = { 100f, 400f }, farTops = { 200f, 198f };
            LiveScreenFx.Declutter(far, farTops, widths, 26f, 2);
            Assert.AreEqual(198f, farTops[1], 0f);
            // already a plate's height above, as the page ranks them: untouched
            float[] ranked = { 200f, 174f };
            LiveScreenFx.Declutter(lefts, ranked, widths, 26f, 2);
            Assert.AreEqual(174f, ranked[1], 0f);
            // three on one spot stand in a column
            float[] three = { 50f, 50f, 50f }, threeTops = { 200f, 200f, 200f }, threeWide = { 80f, 80f, 80f };
            LiveScreenFx.Declutter(three, threeTops, threeWide, 26f, 3);
            CollectionAssert.AreEqual(new[] { 200f, 174f, 148f }, threeTops);
        }
    }
}
