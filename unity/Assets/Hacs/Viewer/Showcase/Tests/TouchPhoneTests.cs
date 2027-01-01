using System.Collections.Generic;
using System.Linq;
using Hacs.Game.Host;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// mac/phone-controls: the web's phone controls in Unity. Where the controls land at the iPhone 16 Pro's sizes upright and on its side (the web's
    /// CSS px: 393 by 852, its safe area), the gesture zones (the stick against the look), the aimed tap (a tap's place on a fixed figure, the key it
    /// sends, a miss), the stick's run, the panel's web scale.
    /// </summary>
    public sealed class TouchPhoneTests
    {
        // iPhone 16 Pro in the web's CSS px, and its safe area: upright the Dynamic Island's 62 at the top and the home bar's 34; on its side 62 a side, 21 under
        private static readonly TouchLayout.Insets Upright = new TouchLayout.Insets(0, 0, 62, 34), OnItsSide = new TouchLayout.Insets(62, 62, 0, 21);

        private static IEnumerable<TestCaseData> Phones()
        {
            foreach (bool buttons in new[] { false, true })
            {
                yield return new TestCaseData(393f, 852f, Upright, buttons).SetName("iPhone16Pro_upright_" + (buttons ? "buttons" : "body"));
                yield return new TestCaseData(852f, 393f, OnItsSide, buttons).SetName("iPhone16Pro_on_its_side_" + (buttons ? "buttons" : "body"));
                yield return new TestCaseData(375f, 667f, new TouchLayout.Insets(0, 0, 20, 0), buttons).SetName("iPhoneSE_upright_" + (buttons ? "buttons" : "body"));
                yield return new TestCaseData(1280f, 720f, default(TouchLayout.Insets), buttons).SetName("desk_touch_" + (buttons ? "buttons" : "body"));
            }
        }

        [TestCaseSource(nameof(Phones))]
        public void EveryControlIsOnTheScreenAFingerWideAndClearOfTheOthers(float w, float h, TouchLayout.Insets safe, bool buttons)
        {
            Dictionary<TouchPart, Rect> at = TouchLayout.Place(w, h, safe, buttons);
            foreach (TouchPart part in new[] { TouchPart.Stick, TouchPart.Guard, TouchPart.Crawl, TouchPart.Lock, TouchPart.Jump, TouchPart.StepOut, TouchPart.Action, TouchPart.Art, TouchPart.Swap, TouchPart.Horse })
                Assert.That(at.ContainsKey(part), part + " placed");
            Assert.That(at.ContainsKey(TouchPart.Strike0), Is.EqualTo(buttons), "the fan only in Buttons");
            foreach (KeyValuePair<TouchPart, Rect> kv in at)
            {
                Rect r = kv.Value;
                Assert.That(r.xMin >= safe.Left - 0.01f && r.xMax <= w - safe.Right + 0.01f && r.yMin >= safe.Top - 0.01f && r.yMax <= h - safe.Bottom + 0.01f, kv.Key + " " + r + " in the safe area");
                if (kv.Key != TouchPart.Status) Assert.That(Mathf.Min(r.width, r.height), Is.GreaterThanOrEqualTo(TouchLayout.Least), kv.Key + " at least 44 pt");
                // (all above the footer of Menu, Pause and Restart)
                Assert.That(r.yMax, Is.LessThanOrEqualTo(h - safe.Bottom - TouchLayout.Footer + 0.01f), kv.Key + " over the footer");
            }
            var round = at.Where(kv => kv.Key != TouchPart.Status).ToList();
            for (int i = 0; i < round.Count; i++)
                for (int j = i + 1; j < round.Count; j++)
                {
                    Rect a = round[i].Value, b = round[j].Value;
                    float apart = Vector2.Distance(a.center, b.center), need = (a.width + b.width) / 2f;
                    Assert.That(apart, Is.GreaterThanOrEqualTo(need - 2f), round[i].Key + " and " + round[j].Key + " overlap");
                }
            // (the stick clear of the status under it)
            Assert.That(at[TouchPart.Stick].yMax, Is.LessThanOrEqualTo(at[TouchPart.Status].yMin + 0.01f), "the stick over the status");
        }

        private static IEnumerable<TestCaseData> Glasses()
        {
            foreach (bool buttons in new[] { false, true })
                foreach ((string name, float w, float h, TouchLayout.Insets safe) in new[]
                {
                    ("16Pro_upright", 393f, 852f, Upright), ("16Pro_side", 852f, 393f, OnItsSide), ("SE_upright", 375f, 667f, new TouchLayout.Insets(0, 0, 20, 0)), ("SE_side", 667f, 375f, default(TouchLayout.Insets)),
                    ("mini_upright", 375f, 812f, new TouchLayout.Insets(0, 0, 50, 34)), ("mini_side", 812f, 375f, new TouchLayout.Insets(50, 50, 0, 21)),
                    ("ProMax_upright", 440f, 956f, Upright), ("ProMax_side", 956f, 440f, OnItsSide), ("iPad_upright", 820f, 1180f, new TouchLayout.Insets(0, 0, 24, 20)), ("iPad_side", 1180f, 820f, new TouchLayout.Insets(0, 0, 24, 20)),
                })
                    yield return new TestCaseData(w, h, safe, buttons).SetName(name + (buttons ? "_buttons" : "_body"));
        }

        /// <summary>The fight's controls and the battle screen's own buttons, which are drawn on two panels: no two under one finger, each in the safe area.</summary>
        [TestCaseSource(nameof(Glasses))]
        public void TheBattleScreensButtonsAreClearOfTheControls(float w, float h, TouchLayout.Insets safe, bool buttons)
        {
            List<(string Name, Rect At)> all = TouchLayout.Place(w, h, safe, buttons).Where(kv => kv.Key != TouchPart.Status).Select(kv => (kv.Key.ToString(), kv.Value)).ToList();
            int controls = all.Count;
            foreach (KeyValuePair<HudPart, Rect> kv in TouchLayout.Hud(w, h, safe))
            {
                Rect r = kv.Value;
                Assert.That(r.xMin >= safe.Left - 0.01f && r.xMax <= w - safe.Right + 0.01f && r.yMin >= safe.Top - 0.01f && r.yMax <= h - safe.Bottom + 0.01f, kv.Key + " " + r + " in the safe area");
                Assert.That(Mathf.Min(r.width, r.height), Is.GreaterThanOrEqualTo(TouchLayout.Least), kv.Key + " a finger wide");
                all.Add(("the screen's " + kv.Key, r));
            }
            for (int i = 0; i < all.Count; i++)
                for (int j = Mathf.Max(i + 1, controls); j < all.Count; j++)
                    Assert.That(all[i].At.Overlaps(all[j].At), Is.False, all[i].Name + " " + all[i].At + " under " + all[j].Name + " " + all[j].At);
        }

        [Test]
        public void UprightTheStickIsLowLeftAndTheGuardLowRightAsOnTheWeb()
        {
            Dictionary<TouchPart, Rect> at = TouchLayout.Place(393f, 852f, Upright, false);
            // (boxer.css's phone block: the stick 120px, 16px in, 58px over the footer; the Guard 76px, 18px from the right, 62px over it)
            Assert.That(at[TouchPart.Stick], Is.EqualTo(new Rect(16f, 852f - 56f - 34f - 58f - 120f, 120f, 120f)));
            Assert.That(at[TouchPart.Guard], Is.EqualTo(new Rect(393f - 18f - 76f, 852f - 56f - 34f - 62f - 76f, 76f, 76f)));
            Assert.That(at[TouchPart.Lock].center.x, Is.LessThan(at[TouchPart.Guard].center.x), "Lock left of the Guard");
            Assert.That(at[TouchPart.Jump].center.y, Is.LessThan(at[TouchPart.Guard].center.y), "Jump over the Guard");
            Assert.That(at[TouchPart.Crawl].center.y, Is.GreaterThan(at[TouchPart.Guard].center.y), "Crawl under the Guard");
            // on its side: the art right of the stick, the sidearm and horse in the top bar
            Dictionary<TouchPart, Rect> side = TouchLayout.Place(852f, 393f, OnItsSide, false);
            Assert.That(side[TouchPart.Stick].width, Is.EqualTo(96f), "the mobile pass's stick at Safari's height");
            Assert.That(side[TouchPart.Art].xMin, Is.GreaterThan(side[TouchPart.Stick].xMax));
            Assert.That(side[TouchPart.Swap].yMin, Is.EqualTo(10f));
        }

        [Test]
        public void ADragBegunOnTheStickMovesAndOneElsewhereLooks()
        {
            var g = new TouchGestures { StickPad = () => (new Vector2(76f, 700f), 60f) };
            // on the ring (within its radius times 1.3): the stick from the first touch, thrown from the centre
            List<TouchGesture> down = g.Down(1, new Vector2(100f, 700f), 0f);
            Assert.That(down.Single().Kind, Is.EqualTo(TouchGestureKind.Stick));
            Assert.That(down.Single().Amount, Is.EqualTo(24f / 60f).Within(1e-4));
            Assert.That(g.Down(2, new Vector2(76f + 80f, 700f), 0f), Is.Empty, "just past the catch: pending, the look's");
            TouchGesture look = g.Move(2, new Vector2(76f + 80f + 20f, 700f)).Single();
            Assert.That(look.Kind, Is.EqualTo(TouchGestureKind.Look));
            Assert.That(look.Delta.x, Is.EqualTo(20f), "the threshold's worth is not lost");
            Assert.That(g.Move(1, new Vector2(76f, 600f)).Single().Amount, Is.EqualTo(1f), "the throw held at the ring");
            Assert.That(g.Up(1, 0.5f).Single().Kind, Is.EqualTo(TouchGestureKind.StickEnd));
            Assert.That(g.Up(2, 0.5f).Single().Kind, Is.EqualTo(TouchGestureKind.LookEnd));
        }

        [Test]
        public void TwoFingersOnTheViewZoomAndAStillTouchIsATapOrAPress()
        {
            var g = new TouchGestures { StickPad = () => (new Vector2(76f, 700f), 60f) };
            g.Down(1, new Vector2(200f, 300f), 0f);
            g.Down(2, new Vector2(300f, 300f), 0f);
            g.Move(1, new Vector2(180f, 300f));
            TouchGesture zoom = g.Move(2, new Vector2(330f, 300f)).Single();
            Assert.That(zoom.Kind, Is.EqualTo(TouchGestureKind.Zoom));
            Assert.That(zoom.Amount, Is.EqualTo(150f / 120f).Within(1e-4), "the spread now over before");
            g.Up(1, 1f); g.Up(2, 1f);
            // a quick still touch: a tap; held past 0.3 s: a press, once, at once
            g.Down(3, new Vector2(200f, 300f), 2f);
            Assert.That(g.Move(3, new Vector2(210f, 305f)), Is.Empty, "wandering under 14 px");
            TouchGesture tap = g.Up(3, 2.1f).Single();
            Assert.That(tap.Kind, Is.EqualTo(TouchGestureKind.Tap));
            Assert.That(tap.Double, Is.False);
            g.Down(4, new Vector2(220f, 300f), 2.2f);
            Assert.That(g.Up(4, 2.3f).Single().Double, Is.True, "a second near and soon: a double tap");
            g.Down(5, new Vector2(200f, 300f), 5f);
            Assert.That(g.Tick(5.2f), Is.Empty);
            Assert.That(g.Tick(5.31f).Single().Kind, Is.EqualTo(TouchGestureKind.Hold));
            Assert.That(g.Up(5, 6f), Is.Empty, "the press already made");
        }

        // a man facing the camera (web px, y down): head, neck, pelvis, the two feet; 300 px tall
        private static readonly Vector2[] Man = { new Vector2(500, 100), new Vector2(500, 140), new Vector2(500, 250), new Vector2(480, 400), new Vector2(520, 400) };

        [Test]
        public void ATapPicksThePlaceOnHimAndItsKeyAndAMissIsNothing()
        {
            // (fightUiPlaceOnHim: the head above the neck, the body to the hips, the legs below; a side past the middle's band)
            Assert.That(Key(new Vector2(500, 105)), Is.EqualTo("click-head-m"));
            Assert.That(Key(new Vector2(470, 125)), Is.EqualTo("click-head-l"));
            Assert.That(Key(new Vector2(500, 200)), Is.EqualTo("click-body-m"));
            Assert.That(Key(new Vector2(560, 200)), Is.EqualTo("click-body-r"));
            Assert.That(Key(new Vector2(430, 200)), Is.EqualTo("click-body-l"), "an arm's place is the body's side");
            Assert.That(Key(new Vector2(500, 330)), Is.EqualTo("click-legs-m"));
            Assert.That(Key(new Vector2(540, 330)), Is.EqualTo("click-legs-r"));
            // a miss: past his side (more than 0.4 of his height), above his head, below his feet: no blow (target.js: the ring pulses)
            Assert.That(Key(new Vector2(500 + 130, 200)), Is.Null);
            Assert.That(Key(new Vector2(500, 100 - 50)), Is.Null);
            Assert.That(Key(new Vector2(500, 400 + 30)), Is.Null);
            Assert.That(TouchAim.Place(Vector2.zero, new Vector2[3]), Is.Null, "no man drawn");
        }

        [Test]
        public void AFarManIsStillHitAtTheLeastFigure()
        {
            // (a man drawn 30 px tall is taken as 70: a tap 20 px beside his hips still lands)
            Vector2[] far = { new Vector2(200, 100), new Vector2(200, 104), new Vector2(200, 115), new Vector2(198, 130), new Vector2(202, 130) };
            Assert.That(TouchAim.KeyOf(TouchAim.Place(new Vector2(220, 112), far)), Is.EqualTo("click-body-r"));
        }

        private static string Key(Vector2 tap) => TouchAim.KeyOf(TouchAim.Place(tap, Man));

        [Test]
        public void TheStickGoesToTheSimAsTheWebsStickAndItsEndOnce()
        {
            // (touch.js: orders.stick = amount > 0 ? { dir, amount } : null; control.js paces it and runs it past runFrom: no Shift, no eight-way keys any more)
            var go = new GameObject("touch-stick-test");
            try
            {
                LiveTouch touch = go.AddComponent<LiveTouch>();
                var keys = new LiveKeys();
                touch.SetStick(new Vector2(0f, -60f), 0.75f);
                touch.Poll(keys, 1.0);
                string json = keys.Json();
                Assert.That(json, Does.Contain("\"stick\":{\"dx\":0,\"dy\":-60,\"amount\":0.75}"));
                Assert.That(json, Does.Not.Contain("\"key\""), "no key for the stick");
                Assert.That(keys.Held, Is.Empty, "no w, no Shift");
                keys.Sent();
                touch.SetStick(new Vector2(40f, -40f), 0.5f);
                touch.Poll(keys, 1.1);
                Assert.That(keys.Json(), Does.Contain("\"amount\":0.5"), "a walk's throw, as thrown");
                keys.Sent();
                touch.SetStick(Vector2.zero, 0f);
                touch.Poll(keys, 1.2);
                Assert.That(keys.Json(), Does.Contain("\"stick\":null"));
                keys.Sent();
                touch.Poll(keys, 1.3);
                Assert.That(keys.Json(), Is.Null, "the end is sent once");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AHoldSendsTheShoveKeyAndTheFansButtonsAskForMovesByName()
        {
            var go = new GameObject("touch-hold-test");
            try
            {
                LiveTouch touch = go.AddComponent<LiveTouch>();
                var keys = new LiveKeys();
                touch.Handle(new List<TouchGesture> { new TouchGesture { Kind = TouchGestureKind.Hold, Origin = new Vector2(200f, 300f) } });
                touch.Poll(keys, 2.0);
                Assert.That(touch.LastKey, Is.EqualTo(HostPad.ShoveKey));
                Assert.That(keys.Json(), Does.Contain("\"key\":\"shove\""));
                Assert.That(HostPad.AskKey("rHook"), Is.EqualTo("ask-rHook"));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ThePhoneDrawsAtTheWebsCssPixels()
        {
            Assert.That(HudPanelScale.WebScale(460f, true), Is.EqualTo(3f), "an iPhone 16 Pro: 1179 px across is 393 CSS px");
            Assert.That(HudPanelScale.WebScale(326f, true), Is.EqualTo(2f));
            Assert.That(HudPanelScale.WebScale(0f, true), Is.EqualTo(3f));
            Assert.That(HudPanelScale.WebScale(96f, false), Is.EqualTo(1f));
            Assert.That(HudPanelScale.WebScale(144f, false), Is.EqualTo(1.5f));
            // (the safe area's insets in the panel's units: the iPhone upright, 1179 x 2556 px, 186 px under the island, 102 over the home bar)
            TouchLayout.Insets safe = TouchLayout.FromSafeArea(new Rect(0, 102, 1179, 2556 - 102 - 186), new Vector2(1179, 2556), new Vector2(393, 852));
            Assert.That(safe.Top, Is.EqualTo(62f).Within(0.01));
            Assert.That(safe.Bottom, Is.EqualTo(34f).Within(0.01));
        }

        [Test]
        public void ThePlayersBlowAndHowItWentAreTold()
        {
            Assert.That(LiveTouch.OutcomeOf(new FeelEvent { kind = "landed", attacker = 0, defender = 1 }, 0), Is.EqualTo("hit"));
            Assert.That(LiveTouch.OutcomeOf(new FeelEvent { kind = "blocked", attacker = 0, defender = 1 }, 0), Is.EqualTo("blocked"));
            Assert.That(LiveTouch.OutcomeOf(new FeelEvent { kind = "landed", attacker = 1, defender = 0 }, 0), Is.Null, "his foe's blow is not the player's");
            Assert.That(LiveTouch.OutcomeOf(new FeelEvent { kind = "bladeBlock", fighter = 1, defender = 0 }, 0), Is.EqualTo("parried"));
            Assert.That(LiveTouch.MoveWords("lowKick", Hacs.Menu.Lang.En), Is.EqualTo("Low kick"));
            Assert.That(LiveTouch.MoveWords("hammerOverhead", Hacs.Menu.Lang.En), Is.EqualTo("Hammer overhead"));
            Assert.That(LiveTouch.FirstName("Sir Edric of Wessex"), Is.EqualTo("Edric"));
            Assert.That(LiveTouch.FirstName("The Forger"), Is.EqualTo("The Forger"));
        }
    }
}
