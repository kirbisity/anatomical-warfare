using System;
using System.Collections;
using System.Diagnostics;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Hacs.Viewer.Showcase.PlayTests
{
    /// <summary>
    /// Slice LS5, the live game from the menu, in Play. Each test starts at the menu scene and goes through the screens' own buttons (a submit sent to
    /// the card, the mode and Start, as a keyboard's Enter would): Menu, Battle Mode, a duel's card, its start screen, Start, the live scene, a bout to its
    /// banner, Again, a second bout to its banner, Menu. At each step the sidecar is looked at: one is alive during the bouts, and none, no node.exe, at the menu.
    /// </summary>
    public class LiveGameFlowTests
    {
        private static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            double limit = Time.realtimeSinceStartupAsDouble + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartupAsDouble > limit) Assert.Fail("timed out after " + seconds + " s: " + what);
                yield return null;
            }
        }

        private static void Submit(VisualElement element)
        {
            Assert.IsNotNull(element, "the element to press");
            using NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled();
            e.target = element;
            element.SendEvent(e);
        }

        private static bool Alive(int pid)
        {
            try { using Process p = Process.GetProcessById(pid); return !p.HasExited; }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        // The menu scene, Battle Mode open; the router.
        private static IEnumerator ToBattleMode(Action<MenuRouter> got)
        {
            yield return SceneManager.LoadSceneAsync(LiveLaunch.MenuScene);
            MenuRouter router = null;
            yield return Until(() => (router = Object.FindAnyObjectByType<MenuRouter>()) != null && router.Backdrop != null, 20, "the menu's router");
            Assert.AreEqual(0, Hacs.Viewer.LiveSim.Running, "no sidecar at the menu");
            router.OnHomeChosen(HomeAction.Battle);
            yield return null;
            got(router);
        }

        private static VisualElement Root(MenuRouter router) => router.GetComponent<UIDocument>().rootVisualElement;

        // From Battle Mode: the duel's card, who plays, Start.
        private static IEnumerator Start(MenuRouter router, string duel, int playAs)
        {
            VisualElement root = Root(router);
            VisualElement card = null;
            yield return Until(() => (card = root.Q("duel-" + duel)) != null, 10, "the duel's card in Battle Mode");
            Submit(card);
            yield return null;
            VisualElement start = null;
            yield return Until(() => (start = root.Q("start")) != null && root.Q("mode-watch") != null, 10, "the duel's start screen");
            if (playAs >= 0) { Submit(root.Q(playAs == 0 ? "mode-red" : "mode-blue")); yield return null; }
            Assert.IsTrue(root.Q("mode-" + (playAs < 0 ? "watch" : playAs == 0 ? "red" : "blue")).ClassListContains("on"), "the mode picked is the one on");
            Submit(start);
        }

        private static IEnumerator LiveScene(Action<LiveWatch, LiveHud> got, string duel, int seed, int playAs)
        {
            ShowcaseDirector director = null;
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.LiveScene && LiveGame.Started != null && (director = Object.FindAnyObjectByType<ShowcaseDirector>())?.Live?.Shown != null, 90, "the live scene's first bout");
            LiveWatch live = director.Live;
            Assert.AreEqual(duel, LiveGame.Started.Key);
            Assert.AreEqual(seed, live.Seed, "the bout's seed");
            Assert.AreEqual(playAs, live.Pad.Player, "the man played (-1: watched)");
            Assert.IsTrue(live.Game);
            Assert.AreEqual(1, Hacs.Viewer.LiveSim.Running, "one sidecar during the bout");
            Assert.IsTrue(Alive(live.Sim.Pid), "the sidecar's process is alive");
            got(live, director.Hud);
        }

        private static IEnumerator ToBanner(LiveWatch live, string why)
        {
            live.Viewer.Playback.SetSpeed(4f);
            yield return Until(() => live.Failure != null || (live.Shown?.Banner != null && !string.IsNullOrEmpty(live.Shown.Banner.text)), 180, why);
            Assert.IsNull(live.Failure);
        }

        private static IEnumerator Back(LiveWatch live, LiveHud hud, int pid)
        {
            Submit(hud.Root.Q("hud-banner-menu") ?? hud.Root.Q("hud-menu"));
            yield return Until(() => SceneManager.GetActiveScene().name == LiveLaunch.MenuScene && Object.FindAnyObjectByType<MenuRouter>() != null, 30, "back at the menu");
            Assert.AreEqual(0, Hacs.Viewer.LiveSim.Running, "no sidecar at the menu");
            Assert.IsFalse(Alive(pid), "the sidecar's process is gone at the menu");
            Assert.IsNull(LiveGame.Started);
            Assert.IsFalse(LiveLaunch.Pending);
        }

        // (slice B4: the live watch runs the C# by default; these follow the node sidecar's life, so they ask for it, as -hacsProducer node does)
        private string _producerBefore;

        [SetUp]
        public void AskForTheSidecar()
        {
            _producerBefore = Environment.GetEnvironmentVariable("HACS_PRODUCER");
            Environment.SetEnvironmentVariable("HACS_PRODUCER", "node");
        }

        [TearDown]
        public void PutTheProducerBack() => Environment.SetEnvironmentVariable("HACS_PRODUCER", _producerBefore);

        [UnityTest, Timeout(600000)]
        public IEnumerator The_Colosseum_duel_watched_from_the_menu_two_bouts_then_back()
        {
            MenuRouter router = null;
            yield return ToBattleMode(r => router = r);
            Duel duel = Duels.Find("duel-colosseum");
            yield return Start(router, duel.Key, -1);
            LiveWatch live = null;
            LiveHud hud = null;
            yield return LiveScene((w, h) => { live = w; hud = h; }, duel.Key, duel.Seed, -1);
            int pid = live.Sim.Pid;
            LiveJsFrames first = live.Shown;
            Assert.IsFalse(hud.LegendOpen, "the key legend is folded");

            // (LC2: the live Colosseum is the showcase's Colosseum: its look, its kept values, its tan, its awning's light)
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            yield return Until(() => Shader.GetGlobalVector("_HacsTan") != Vector4.zero, 10, "the Colosseum's tan on the men's skin");
            Assert.AreEqual(ShowcaseLooks.Dust, director.Look, "the dust look, as the showcase's replay of the duel");
            Assert.IsNotNull(director.Colosseum, "the amphitheatre stands");
            Assert.AreEqual(Hacs.Viewer.LookColor.Multiple((Vector4)director.ColosseumLook.Kit.Tan), Shader.GetGlobalVector("_HacsTan"), "the tan global is the kept look's (its linear multiple)");
            Assert.Greater(director.ColosseumLook.Kit.Tan.a, 0f);
            Assert.IsNotNull(RenderSettings.sun.cookie, "the velarium's cookie is on the sun (the shafts)");
            Assert.AreEqual(ShowcaseDirector.TuningFileFor("colosseum"), director.TunedFile, "the place's kept look file is the one read");

            yield return ToBanner(live, "the first bout's banner");
            string text = live.Shown.Banner.text;
            StringAssert.Contains(" wins", text, "the banner says who won and how (the page's words, e.g. Killed - Murmillo wins)");
            Assert.AreEqual(1, Hacs.Viewer.LiveSim.Running, "the sidecar stays up at the banner");

            Submit(hud.Root.Q("hud-again"));
            yield return Until(() => live.Shown != first && live.Shown?.Status != null, 60, "Again's bout");
            Assert.AreEqual(duel.Seed + 1, live.Seed, "Again runs the next seed");
            Assert.AreEqual(pid, live.Sim.Pid, "the same sidecar runs it");
            Assert.AreEqual(1, Hacs.Viewer.LiveSim.Running);
            Assert.IsTrue(live.Shown.Banner == null || string.IsNullOrEmpty(live.Shown.Banner.text), "the new bout has no banner yet");
            LiveJsFrames second = live.Shown;
            yield return ToBanner(live, "the second bout's banner");
            Debug.Log("[ls5] " + duel.Key + ": bout 1 (seed " + duel.Seed + ") '" + text + "', bout 2 (seed " + live.Seed + ") '" + second.Banner.text + "'");

            yield return Back(live, hud, pid);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator The_forest_duel_played_from_the_menu_with_keys_the_legend_folded_then_back()
        {
            MenuRouter router = null;
            yield return ToBattleMode(r => router = r);
            Duel duel = Duels.Find("duel-sengoku");
            yield return Start(router, duel.Key, 0);
            LiveWatch live = null;
            LiveHud hud = null;
            yield return LiveScene((w, h) => { live = w; hud = h; }, duel.Key, duel.Seed, 0);
            int pid = live.Sim.Pid;
            live.Script = LiveKeyScript.KnightCloses();
            Assert.IsTrue(live.Played, "the knight is played");
            Assert.IsFalse(hud.LegendOpen, "the key legend is folded at the start");
            ShowcaseDirector wood = Object.FindAnyObjectByType<ShowcaseDirector>();
            Assert.AreEqual(ShowcaseLooks.Mist, wood.Look, "the forest keeps its mist look");
            Assert.IsNull(wood.Colosseum, "and no amphitheatre");
            Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_HacsTan"), "no tan in the wood");

            yield return Until(() => live.Failure != null || live.Shown.Status.Time > 9.0, 120, "nine seconds of the played bout");
            Assert.IsNull(live.Failure);
            Assert.AreEqual(0, live.Shown.Player.Fighter, "the player packet is the knight's");
            Assert.Greater(live.KeyLatencyMs.Count, 0, "his keys went out in ticks");
            Assert.IsFalse(hud.LegendOpen, "still folded");
            Assert.AreEqual(DisplayStyle.None, hud.Root.Q(className: "keys").resolvedStyle.display, "the legend is not drawn");

            Submit(hud.Root.Q("hud-keys"));
            yield return null;
            yield return null;
            Assert.IsTrue(hud.LegendOpen, "the Keys button opens the legend");
            Assert.AreEqual(DisplayStyle.Flex, hud.Root.Q(className: "keys").resolvedStyle.display);
            Submit(hud.Root.Q("hud-keys"));
            yield return null;
            Assert.IsFalse(hud.LegendOpen, "and folds it");

            yield return Back(live, hud, pid);
        }
    }
}
