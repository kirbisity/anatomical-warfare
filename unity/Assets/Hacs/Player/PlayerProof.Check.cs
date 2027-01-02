using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    /// <summary>
    /// The newer screens walked in the built player (-hacsWalk canal,plants,hitfeel,zh): the canal town as a custom battle's ground in each of its weathers (a still
    /// of each); three planted grounds (Agincourt, the meadow, the plain) as a battle's ground, their stood plants logged by kind ([places] ...'s plants by kind:
    /// the far trees' thinned selves among them); the Settings' Hit feel section (its rows, its Chinese, a slider greyed when its switch is off) and a played duel's feel measured with the
    /// defaults and then with hit-stop off, sparks and trails at 0 and kick and focus at 200%; and the Chinese of the duel cards, a duel's start screen and
    /// the loading card.
    /// </summary>
    public sealed partial class PlayerProof
    {
        // ---- the canal town -------------------------------------------------------------------------------------------------------------------

        private IEnumerator WalkCanal()
        {
            foreach (string weather in new[] { "damp", "rain", "dry" })
            {
                string w = weather;
                yield return Step("canal town, " + w + ": picked and placed", CanalPick(w), "01-" + w + "-setup");
                yield return Step("canal town, " + w + ": the battle (watched) under way", CanalFight(w), "02-" + w + "-battle");
                yield return Home();
            }
        }

        // ---- the planted grounds: a stood place's plants in the wood's models (PlacePlants), its far trees thinned ---------------------------------

        private IEnumerator WalkPlants()
        {
            foreach (string map in new[] { "agincourt", "meadow", "plain" })
            {
                string m = map;
                yield return Step(m + ": picked and placed", GroundPick(m, null), "01-" + m + "-setup");
                yield return Step(m + ": the battle (watched) under way", CanalFight(m), "02-" + m + "-battle");
                yield return Home();
            }
        }

        /// <summary>-hacsWalk ground-KEY: a custom battle on the ground KEY under its own weather, picked and watched (its stills, as the canal's).</summary>
        private IEnumerator WalkGround(string map)
        {
            yield return Step(map + ": picked and placed", GroundPick(map, null), "01-setup");
            yield return Step(map + ": the battle (watched) under way", CanalFight("battle"), "02-battle");
            yield return Home();
        }

        /// <summary>
        /// (live1) -hacsWalk hold-ground-KEY | hold-level-KEY | hold-versus-RED-BLUE[-PLACE] (two of the roster watched, each KEY or KEY.DESIGN): the battle opened as the walk's stills open it, a few seconds fought, paused, the camera held at the fixed
        /// pose, until the live tuner lets it go (<see cref="LiveHold.Release"/>; unity/Docs~/lead/live-tune.md). Only for the kept editor: a player never asks for it.
        /// </summary>
        private IEnumerator WalkHold(string what)
        {
            LiveHold.Release = false;
            LiveHold.Held = false;
            if (what.StartsWith("level-", StringComparison.Ordinal)) yield return Step(what + ": the battle opened", LevelRun(what.Substring(6)), null);
            else if (what.StartsWith("versus-", StringComparison.Ordinal)) yield return Step(what + ": the bout opened", HoldVersus(what.Substring(7)), null);
            else
            {
                string map = what.StartsWith("ground-", StringComparison.Ordinal) ? what.Substring(7) : what;
                yield return Step(map + ": picked and placed", GroundPick(map, null), null);
                yield return Step(map + ": the battle opened", HoldFight(), null);
            }
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            if (director == null) { Row("hold", "FAIL", null, "no director"); yield break; }
            yield return new WaitForSecondsRealtime(1.5f);
            if (LiveGameFlow.Running?.Watch?.Viewer is BattleViewer viewer) viewer.Playback.Playing = false;
            LiveHold.Pace = pace => { if (LiveGameFlow.Running?.Watch?.Viewer is BattleViewer held) held.Playback.SetSpeed(pace); };
            LiveHold.Clock = dt => { if (LiveGameFlow.Running?.Watch != null) LiveGameFlow.Running.Watch.FixedDt = dt; };
            LiveHold.Playing = on => { if (LiveGameFlow.Running?.Watch?.Viewer is BattleViewer held) held.Playback.Playing = on; };
            LiveHold.Pose at = LiveHold.At(LiveHold.Place, 0);
            director.HoldEye = at.Eye; director.HoldAim = at.Aim; director.HoldFov = at.Fov;
            director.HoldFirst = true; director.Holding = true;
            LiveHold.Held = true;
            Line("held: " + what);
            // (Live/tune/release: the way out when the tuner is not answering)
            string release = System.IO.Path.Combine(Application.dataPath, "..", "Live", "tune", "release");
            while (!LiveHold.Release)
            {
                LiveHold.Stepped();
                try { LiveHold.Tick?.Invoke(); }
                catch (Exception e) { Line("the tuner threw: " + e); }
                if (Time.frameCount % 30 == 0 && System.IO.File.Exists(release)) { System.IO.File.Delete(release); LiveHold.Release = true; }
                yield return null;
            }
            LiveHold.Held = false;
            director.Holding = false;
            Row("hold " + what, "pass", null, "released");
        }

        private IEnumerator HoldFight()
        {
            yield return PressText(SetupWords.Of(Words, "watch"), MenuRoot);
            yield return PressText(SetupWords.Of(Words, "fight"), MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
        }

        private IEnumerator CanalPick(string weather) => GroundPick("canaltown", weather);

        private IEnumerator GroundPick(string map, string weather, string red = null, string blue = null)
        {
            yield return OpenLevels();
            yield return Wrap(PressNamed("custom", MenuRoot), () => MenuRoot.Q("custom-picker") != null, "the picker");
            yield return PressNamed("map-" + Hacs.Prefs.PlaceAlias.Of(map), MenuRoot.Q("custom-picker"));
            if (weather != null) yield return PressNamed("weather-" + weather, MenuRoot.Q("custom-picker"));
            if (red != null) yield return PickFaction("red", red);
            if (blue != null) yield return PickFaction("blue", blue);
            yield return Wrap(PressText(Words.T("battle.placing"), MenuRoot), () => MenuRoot.Q<FloorView>() != null, "the placing map");
            MusterSheet sheet = SheetOf(Floor);
            Note("red " + sheet.Count("red") + ", blue " + sheet.Count("blue"));
            foreach (string corner in new[] { "red", "blue" })
            {
                if (sheet.Count(corner) > 0) continue;
                Button tab = null;
                foreach (Button b in MenuRoot.Query<Button>().ToList()) if (b.text != null && b.text.StartsWith(SetupWords.Of(Words, corner) + "  ", StringComparison.Ordinal)) tab = b;
                if (tab != null) yield return Press(tab, "the " + corner + " tab");
                yield return PressText("+50", MenuRoot);
                Note(corner + " +50: " + sheet.Count(corner));
            }
            Expect(sheet.CanFight, "both sides have men");
        }

        private IEnumerator CanalFight(string weather)
        {
            yield return PressText(SetupWords.Of(Words, "watch"), MenuRoot);
            yield return PressText(SetupWords.Of(Words, "fight"), MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            Note(session.Request?.Title + ", " + (LiveGameFlow.Running?.Watch?.Shown?.FighterCount ?? -1) + " men");
            yield return FixedView(_walkPath + "-02-" + weather + "-fixed");
            yield return new WaitForSecondsRealtime(3f);
            yield return Shot(_walkPath + "-02-" + weather + "-early");
            yield return new WaitForSecondsRealtime(6f);
            yield return WideViews(_walkPath + "-02-" + weather);
        }

        /// <summary>
        /// A still of the place from one fixed view as the battle opens (the camera held, <see cref="ShowcaseDirector.Holding"/>), the same shot in every build and run:
        /// the auto camera's stills follow the fight, so two runs' stills differ by where it looked. Its mean brightness is logged.
        /// </summary>
        private static bool Wide() => System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? new string[0], "-hacsWide") >= 0;

        // (the wide stills, where -hacsWide asks for them)
        private IEnumerator WideViews(string prefix)
        {
            if (!Wide()) yield break;
            // (12-21: the landscape round the field from high up: behind one end, and across from the far corner; or the place's own two: LiveHold.Own)
            for (int i = 1; i <= 2; i++) { global::Hacs.Viewer.Showcase.LiveHold.Pose wide = global::Hacs.Viewer.Showcase.LiveHold.At(global::Hacs.Viewer.Showcase.LiveHold.Place, i); yield return FixedView(prefix + "-wide" + i, wide.Eye, wide.Aim, wide.Fov); }
            // (live10, -hacsSun: a man's eye toward the sun and away from it, as the owner's steppe references are taken: LiveHold.SunPose)
            if (System.Array.IndexOf(global::Hacs.Prefs.EditorArgs.Get() ?? new string[0], "-hacsSun") >= 0 && RenderSettings.sun != null)
                foreach (bool facing in new[] { true, false })
                {
                    var pose = global::Hacs.Viewer.Showcase.LiveHold.SunPose(-RenderSettings.sun.transform.forward, facing);
                    yield return FixedView(prefix + (facing ? "-sun" : "-away"), pose.Eye, pose.Aim, pose.Fov);
                }
            // (live11, -hacsView NAME=ex,ey,ez,ax,ay,az[,fov], repeatable: a still from any pose, as the live tuner's shots are taken, so a look judged in the editor
            // is judged again in the player from the same eye: glows and bloom differ between them)
            yield return NamedViews(prefix);
        }

        /// <summary>A still from every pose asked by name: -hacsView NAME=ex,ey,ez,ax,ay,az[,fov], repeatable.</summary>
        private IEnumerator NamedViews(string prefix)
        {
            string[] args = global::Hacs.Prefs.EditorArgs.Get() ?? new string[0];
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] != "-hacsView") continue;
                string[] named = args[i + 1].Split('=');
                if (named.Length != 2) { Note("-hacsView wants NAME=ex,ey,ez,ax,ay,az[,fov]: " + args[i + 1]); continue; }
                string[] f = named[1].Split(',');
                var v = new float[7];
                v[6] = 50f;
                bool ok = f.Length == 6 || f.Length == 7;
                for (int k = 0; ok && k < f.Length; k++) ok = float.TryParse(f[k], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[k]);
                if (!ok) { Note("-hacsView wants NAME=ex,ey,ez,ax,ay,az[,fov]: " + args[i + 1]); continue; }
                // (a view asked by name is a picture of the place: the battle screen out of it, as photo mode has it)
                if (BattleHud.Running != null) BattleHud.Running.Photo = true;
                yield return FixedView(prefix + "-" + named[0], new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]), v[6]);
            }
        }

        private IEnumerator FixedView(string name)
        {
            global::Hacs.Viewer.Showcase.LiveHold.Pose at = global::Hacs.Viewer.Showcase.LiveHold.At(global::Hacs.Viewer.Showcase.LiveHold.Place, 0);
            return FixedView(name, at.Eye, at.Aim, at.Fov);
        }

        private IEnumerator FixedView(string name, Vector3 eye, Vector3 aim, float fov)
        {
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            if (director == null) { Note("no director: no fixed view"); yield break; }
            director.HoldEye = eye;
            director.HoldAim = aim;
            director.HoldFov = fov;
            director.HoldFirst = true;
            director.Holding = true;
            try
            {
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot(name);
            }
            finally { director.Holding = false; }
            string path = System.IO.Path.Combine(_dir, name + ".png");
            yield return null;
            if (!System.IO.File.Exists(path)) yield break;
            var still = new Texture2D(2, 2);
            if (still.LoadImage(System.IO.File.ReadAllBytes(path)))
            {
                Color32[] px = still.GetPixels32();
                double r = 0, g = 0, b = 0;
                foreach (Color32 c in px) { r += c.r; g += c.g; b += c.b; }
                int n = Math.Max(1, px.Length);
                Note(string.Format(CultureInfo.InvariantCulture, "fixed view mean {0:F1} {1:F1} {2:F1}", r / n, g / n, b / n));
            }
            Object.Destroy(still);
        }

        // ---- the face screen's slider rows, in English and Chinese (-hacsWalk face) ----------------------------------------------------------

        private IEnumerator WalkFace()
        {
            yield return Step("face screen, English: the General group's rows", FaceRows(), "01-en");
            yield return Home();
            yield return Step("face screen, Chinese: the General group's rows", FaceInChinese(), "02-zh");
            yield return Home();
            yield return Wrap(Open(HomeAction.Settings), () => MenuRoot.Q("rows") != null, "the settings");
            yield return PressText("English", MenuRoot);
            Expect(Words.Lang == Lang.En, "back to English: " + Words.Lang);
        }

        private IEnumerator FaceRows()
        {
            yield return Wrap(Open(HomeAction.Settings), () => MenuRoot.Q("rows") != null, "the settings");
            yield return PressNamed("face-open", MenuRoot);
            yield return Until(() => MenuRoot.Q("face-screen") != null, 10, "the face screen");
            yield return new WaitForSecondsRealtime(1.5f);
            VisualElement gender = MenuRoot.Q("face-slider-gender");
            Expect(gender != null, "no Masculine-Feminine slider");
            MenuRoot.Q<ScrollView>("face-controls")?.ScrollTo(gender);
            yield return new WaitForSecondsRealtime(0.5f);
            // (the row's name stays in its column, left of its slider: on one line it fits the column, or it wraps onto more lines; its box ends before the slider)
            VisualElement row = gender.parent;
            Label name = row.Q<Label>();
            Vector2 line = name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
            bool fits = line.x <= name.contentRect.width + 0.5f, wraps = name.resolvedStyle.whiteSpace == WhiteSpace.Normal && name.contentRect.height >= line.y * 1.5f;
            Note(string.Format(CultureInfo.InvariantCulture, "'{0}': one line {1:F0} px wide in a {2:F0} px column ({3}); label {4:F0}-{5:F0} x, {6:F0} high; slider from {7:F0}", name.text, line.x,
                name.contentRect.width, fits ? "fits" : wraps ? "wrapped" : "runs over", name.worldBound.xMin, name.worldBound.xMax, name.worldBound.height, gender.worldBound.xMin));
            Expect(name.worldBound.xMax <= gender.worldBound.xMin + 0.5f && (fits || wraps), "the label runs under its slider");
            yield return Shot(_walkPath + "-rows-" + (Words.Lang == Lang.Zh ? "zh" : "en"));
        }

        private IEnumerator FaceInChinese()
        {
            yield return Wrap(Open(HomeAction.Settings), () => MenuRoot.Q("rows") != null, "the settings");
            yield return PressText("中文", MenuRoot);
            Expect(Words.Lang == Lang.Zh, "the language is " + Words.Lang);
            yield return Home();
            yield return FaceRows();
        }

        /// <summary>A side's faction in the custom picker: its region's tab opened (each tried in turn till the faction is in its row), scrolled into view, then pressed.</summary>
        private IEnumerator PickFaction(string corner, string key)
        {
            VisualElement picker = MenuRoot.Q("custom-picker");
            Button Tab() => picker.Q("factions-" + corner)?.Q<Button>("faction-" + key);
            int regions = picker.Q("regions-" + corner)?.Query<Button>().ToList().Count ?? 0;
            for (int r = 0; r < regions && Tab() == null; r++)
            {
                Button region = picker.Q("regions-" + corner).Query<Button>().ToList()[r];
                region.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(region);
                yield return null;
                yield return Press(region, corner + " region " + r);
            }
            Button tab = Tab();
            (picker.Q("factions-" + corner) as ScrollView)?.ScrollTo(tab);
            yield return null;
            yield return null;
            yield return Press(tab, "faction-" + key);
            Note(corner + " " + key);
        }

        // ---- a standard's cloth up close (-hacsWalk flags) ----------------------------------------------------------------------------------

        private IEnumerator WalkFlags()
        {
            // (the knights' banner, then the Ming command flag against the sancak, then the nobori against the vexillum: each side's leader carries its standard)
            string[][] sides = { new string[] { null, null }, new[] { "ming", "ottomans" }, new[] { "japanese", "romans" } };
            for (int n = 0; n < sides.Length; n++)
            {
                string[] s = sides[n];
                yield return Step("canal town, dry: picked and placed" + (s[0] != null ? ", " + s[0] + " against " + s[1] : ""), GroundPick("canaltown", "dry", s[0], s[1]), "01-setup-" + n);
                yield return Step("a standard's cloth from either side, close", FlagsClose(), null);
                yield return Home();
            }
        }

        private IEnumerator FlagsClose()
        {
            yield return PressText(SetupWords.Of(Words, "watch"), MenuRoot);
            yield return PressText(SetupWords.Of(Words, "fight"), MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            yield return new WaitForSecondsRealtime(1f);
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            BattleViewer viewer = Object.FindAnyObjectByType<BattleViewer>();
            Expect(director != null && viewer != null && viewer.Source != null, "no director or viewer");
            var weapons = viewer.Source.Weapons;
            int shots = 0;
            var seen = new HashSet<string>();
            for (int i = 0; i < viewer.Drawn.FighterCount && shots < 2; i++)
            {
                FrameBuffer f = viewer.Drawn;
                int kind = f.MainKind[i];
                if (!FrameFlags.HasMain(f.Flags[i]) || kind >= weapons.Count) continue;
                string key = weapons[kind].Kind;
                if (Array.IndexOf(StandardCloths.Kinds, key) < 0 || !seen.Add(key + weapons[kind].Colour)) continue;
                director.HoldFov = 40f;
                director.HoldFirst = true;
                director.Holding = true;
                try
                {
                    foreach (float side in new[] { 1f, -1f })
                    {
                        for (float t = 0; t < 1.2f; t += Time.unscaledDeltaTime)
                        {
                            // (the cloth's middle, a little up the staff from the grip, and its face: the weapon's own x)
                            if (WeaponPlacement.Weapon(viewer.Drawn.MainArms, i * 9, out Matrix4x4 m))
                            {
                                Vector3 cloth = m.MultiplyPoint3x4(new Vector3(0f, 1.35f, 0.3f));
                                Vector3 face = ((Vector3)m.GetColumn(0)).normalized;
                                director.HoldAim = cloth;
                                director.HoldEye = cloth + face * (side * 1.9f) + Vector3.up * 0.25f;
                            }
                            yield return null;
                        }
                        yield return Shot(_walkPath + "-" + key + "-" + i + "-" + (side > 0 ? "front" : "back"));
                    }
                    Note(key + " of fighter " + i);
                    shots++;
                }
                finally { director.Holding = false; }
            }
            Expect(shots > 0, "no standard carried in the battle");
        }

        // ---- the hit feel -----------------------------------------------------------------------------------------------------------------

        private IEnumerator WalkHitFeel()
        {
            yield return Step("Settings' Hit feel section", HitFeelSection(), "01-section");
            yield return Step("a switch off greys its slider", HitFeelGrey(), "02-grey");
            yield return Step("the section in Chinese", HitFeelChinese(), "03-zh");
            yield return Step("defaults put back", HitFeelSet(false), null);
            yield return Step("a played duel with the defaults: its feel measured", FeelDuel("default"), "04-duel-default");
            yield return Home();
            yield return Step("hit-stop off, sparks 0, trails 0, kick and focus 200%", HitFeelSet(true), "05-changed");
            yield return Step("a played duel with them: its feel measured", FeelDuel("changed"), "06-duel-changed");
            yield return Home();
            yield return Step("the effects compared", FeelCompare(), null);
            yield return Step("defaults put back after", HitFeelSet(false), null);
        }

        /// <summary>-hacsWalk strikes: a duel played from behind the man, a click on either side of his foe, a still as each cut begins and as it lands: the cut comes from the side that was clicked.</summary>
        private IEnumerator WalkStrikes()
        {
            yield return Step("a duel played", PlayedDuel(), null);
            yield return Step("a cut from either side", Strikes(), null);
            yield return Home();
        }

        private IEnumerator PlayedDuel()
        {
            Expect(MenuRouter.StartGame(GameRequest.Versus("tosei", "plate", "colosseum", seed: 3, playAs: 0)), "the duel was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing && Watch != null && Watch.Pad.Played, "a played duel");
        }

        private IEnumerator Strikes()
        {
            _keyboard = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = BotPoll;
            try
            {
                foreach (string side in new[] { "l", "r" })
                {
                    for (float t = 0; t < 8f && Distance(Other()) > 2.2f; t += Time.unscaledDeltaTime) { Steer(Other(), 2f); yield return null; }
                    Let();
                    yield return new WaitForSecondsRealtime(0.8f);
                    Tap("click-body-" + side);
                    yield return new WaitForSecondsRealtime(0.22f);
                    yield return Shot("strikes-" + side + "-begins");
                    yield return new WaitForSecondsRealtime(0.12f);
                    yield return Shot("strikes-" + side + "-lands");
                    yield return new WaitForSecondsRealtime(1.2f);
                }
            }
            finally { LiveWatch.KeyboardPoll = _keyboard; _keyboard = null; Let(); }
        }

        private VisualElement HitFeelRows => MenuRoot.Q("row-hitfeel");

        private IEnumerator OpenHitFeel()
        {
            yield return Open(HomeAction.Settings);
            yield return Until(() => HitFeelRows != null, 10, "the Hit feel section");
            yield return null;
            ScrollView scroll = HitFeelRows.GetFirstAncestorOfType<ScrollView>();
            if (scroll != null) scroll.ScrollTo(HitFeelRows);
            yield return null;
            yield return null;
        }

        private IEnumerator HitFeelSection()
        {
            yield return OpenHitFeel();
            var lines = new List<string>();
            foreach (string effect in HitFeelSettingsRows.Shown)
            {
                VisualElement line = HitFeelRows.Q("hitfeel-" + effect);
                Expect(line != null, "no line for " + effect);
                Toggle box = line.Q<Toggle>();
                SliderInt slider = line.Q<SliderInt>();
                Expect(box != null && slider != null, effect + ": its switch and slider");
                Rect b = box.worldBound, s = slider.worldBound;
                Expect(b.width > 20 && s.width > 60, effect + string.Format(CultureInfo.InvariantCulture, ": switch {0:F0} px, slider {1:F0} px wide", b.width, s.width));
                lines.Add(effect + " '" + box.label + "' " + slider.value + "%");
            }
            Note(string.Join("; ", lines));
        }

        private IEnumerator HitFeelGrey()
        {
            Toggle box = HitFeelRows.Q<Toggle>("hitfeel-on-hitStop");
            SliderInt slider = HitFeelRows.Q<SliderInt>("hitfeel-intensity-hitStop");
            Expect(box.value, "hit-stop starts on");
            box.value = false;
            yield return null;
            yield return null;
            Expect(!slider.enabledSelf, "the slider is still enabled with its switch off");
            Note("off: slider enabled " + slider.enabledSelf + ", its colour " + slider.resolvedStyle.opacity.ToString("F2", CultureInfo.InvariantCulture) + " opacity; kept level " + HitFeelPrefs.Level("hitStop"));
            Expect(HitFeelPrefs.Level("hitStop") == 0f, "the fight's hit-stop level is " + HitFeelPrefs.Level("hitStop") + " with it off");
        }

        private IEnumerator HitFeelChinese()
        {
            Router.Back();
            yield return Open(HomeAction.Settings);
            yield return PressText("中文", MenuRoot);
            Expect(Words.Lang == Lang.Zh, "the language is " + Words.Lang);
            Router.Back();
            yield return OpenHitFeel();
            var labels = new List<string>();
            foreach (Toggle t in HitFeelRows.Query<Toggle>().ToList()) labels.Add(t.label);
            Note(string.Join(", ", labels));
            yield return Shot(_walkPath + "-03-zh-section");
            Router.Back();
            yield return Open(HomeAction.Settings);
            yield return PressText("English", MenuRoot);
            Expect(Words.Lang == Lang.En, "back to English: " + Words.Lang);
        }

        /// <summary>Sets the rows by their own switches and sliders: the defaults (every effect on at 100%), or the check's (hit-stop off, sparks and trails 0, kick and focus 200%).</summary>
        private IEnumerator HitFeelSet(bool changed)
        {
            if (!(Router != null && MenuRoot.Q("row-hitfeel") != null)) { Router.Back(); yield return OpenHitFeel(); }
            foreach (string effect in HitFeelSettingsRows.Shown)
            {
                Toggle box = HitFeelRows.Q<Toggle>("hitfeel-on-" + effect);
                SliderInt slider = HitFeelRows.Q<SliderInt>("hitfeel-intensity-" + effect);
                bool on = !(changed && effect == "hitStop");
                int level = !changed ? 100 : effect == "sparks" || effect == "trail" ? 0 : effect == "kick" || effect == "fov" ? 200 : 100;
                box.value = on;
                slider.value = level;
            }
            yield return null;
            var now = new List<string>();
            foreach (string effect in new[] { "hitStop", "sparks", "trail", "kick", "fov" }) now.Add(effect + " " + HitFeelPrefs.Level(effect).ToString("0.##", CultureInfo.InvariantCulture));
            Note("levels: " + string.Join(", ", now));
        }

        private sealed class FeelMeasure
        {
            public string Name;
            public int Frames, Struck, TrailFrames, SlowFrames, JoltFrames, Taps;
            public double MinPace = 1, MaxJolt, MaxNarrow, SumJolt, SumNarrow, MaxSparkLight;
            public int TrailVerts;
            public override string ToString() => string.Format(CultureInfo.InvariantCulture,
                "{0}: {1} frames; slowest hit pace {2:F3} ({3} frames under 0.99); sparks bursts {4}, spark light most {5:F2}; trail drawn {6} frames (most {7} verts); kick most {8:F3} m (mean {9:F3} over {10} frames); focus most {11:F2} deg (mean {12:F2})",
                Name, Frames, MinPace, SlowFrames, Struck, MaxSparkLight, TrailFrames, TrailVerts, MaxJolt, JoltFrames > 0 ? SumJolt / JoltFrames : 0, JoltFrames, MaxNarrow, JoltFrames > 0 ? SumNarrow / JoltFrames : 0);
        }

        private readonly Dictionary<string, FeelMeasure> _feel = new Dictionary<string, FeelMeasure>();

        private static readonly FieldInfo TrailField = typeof(Hacs.Viewer.Showcase.Fx.ImpactFx).GetField("_trail", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>The forest duel played as its red man: the bot walks at the other and cuts every 1.1 s for 35 s, the feel sampled every frame.</summary>
        private IEnumerator FeelDuel(string name)
        {
            Router.Back();
            yield return OpenLevels();
            yield return PressNamed("duel-duel-sengoku", MenuRoot);
            yield return PressNamed("mode-red", MenuRoot);
            yield return PressNamed("start", MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            yield return Until(() => session.Phase != GamePhase.Loading, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase);
            LiveWatch watch = Watch;
            Expect(watch != null && watch.Pad.Played, "a played duel");
            var m = new FeelMeasure { Name = name };
            _feel[name] = m;
            _keyboard = LiveWatch.KeyboardPoll;
            LiveWatch.KeyboardPoll = BotPoll;
            string[] cuts = { "click-head-l", "click-body-r", "click-head-r", "click-body-l" };
            int n = 0;
            double began = Time.realtimeSinceStartupAsDouble, nextTap = 0;
            bool shot = false;
            try
            {
                while (Time.realtimeSinceStartupAsDouble - began < 35 && session.Phase == GamePhase.Playing)
                {
                    double t = Time.realtimeSinceStartupAsDouble - began;
                    Steer(Other(), 1.4f);
                    if (t >= nextTap && Distance(Other()) < 3f) { nextTap = t + 1.1; Tap(cuts[n++ % cuts.Length]); m.Taps++; }
                    yield return null;
                    m.Frames++;
                    double pace = watch.Feel.HitPace(watch.Now);
                    m.MinPace = Math.Min(m.MinPace, pace);
                    if (pace < 0.99) m.SlowFrames++;
                    var director = Object.FindAnyObjectByType<ShowcaseDirector>();
                    var fx = director != null ? director.ImpactFx : null;
                    if (fx == null) continue;
                    m.Struck = fx.Struck;
                    m.MaxSparkLight = Math.Max(m.MaxSparkLight, fx.LightNow);
                    float jolt = fx.Jolt.magnitude;
                    if (jolt > 1e-4f || fx.Narrow > 1e-3f) { m.JoltFrames++; m.SumJolt += jolt; m.SumNarrow += fx.Narrow; }
                    m.MaxJolt = Math.Max(m.MaxJolt, jolt);
                    m.MaxNarrow = Math.Max(m.MaxNarrow, fx.Narrow);
                    object trail = TrailField?.GetValue(fx);
                    GameObject trailObject = trail == null ? null : Private<GameObject>(trail, "_object");
                    if (trailObject != null && trailObject.activeSelf)
                    {
                        Mesh mesh = trailObject.GetComponent<MeshFilter>()?.sharedMesh;
                        int verts = mesh != null ? mesh.vertexCount : 0;
                        if (verts > 0) m.TrailFrames++;
                        m.TrailVerts = Math.Max(m.TrailVerts, verts);
                    }
                    if (!shot && t > 12) { shot = true; yield return Shot(_walkPath + "-duel-" + name + "-mid"); }
                }
            }
            finally
            {
                Let();
                LiveWatch.KeyboardPoll = _keyboard;
            }
            Note(m.ToString());
            Line("  feel " + m);
        }

        private IEnumerator FeelCompare()
        {
            yield return null;
            _feel.TryGetValue("default", out FeelMeasure a);
            _feel.TryGetValue("changed", out FeelMeasure b);
            Expect(a != null && b != null, "both duels measured");
            var fails = new List<string>();
            if (!(a.MinPace < 0.5)) fails.Add("the defaults showed no hit-stop (slowest " + a.MinPace.ToString("F3", CultureInfo.InvariantCulture) + ")");
            if (b.SlowFrames > 0) fails.Add("hit-stop off still slowed " + b.SlowFrames + " frames");
            if (b.Struck > 0 || b.MaxSparkLight > 0.001) fails.Add("sparks 0 still struck " + b.Struck + " bursts, light " + b.MaxSparkLight);
            if (a.Struck == 0) fails.Add("the defaults struck no sparks (nothing to compare)");
            if (b.TrailFrames > 0) fails.Add("trails 0 still drew " + b.TrailFrames + " frames");
            if (a.TrailFrames == 0) fails.Add("the defaults drew no trail");
            double kickRatio = a.SumJolt > 0 && b.JoltFrames > 0 && a.JoltFrames > 0 ? (b.SumJolt / b.JoltFrames) / (a.SumJolt / a.JoltFrames) : double.NaN;
            double focusRatio = a.SumNarrow > 0 && b.JoltFrames > 0 && a.JoltFrames > 0 ? (b.SumNarrow / b.JoltFrames) / (a.SumNarrow / a.JoltFrames) : double.NaN;
            Note(string.Format(CultureInfo.InvariantCulture, "kick mean x{0:F2}, most {1:F3} -> {2:F3} m; focus mean x{3:F2}, most {4:F2} -> {5:F2} deg", kickRatio, a.MaxJolt, b.MaxJolt, focusRatio, a.MaxNarrow, b.MaxNarrow));
            if (!(kickRatio > 1.3)) fails.Add("kick 200% did not grow the jolt");
            if (!(focusRatio > 1.3)) fails.Add("focus 200% did not grow the narrowing");
            Expect(fails.Count == 0, string.Join("; ", fails));
        }

        // ---- the Chinese of the duels and the loading card ----------------------------------------------------------------------------

        private IEnumerator WalkChinese()
        {
            yield return Step("中文 chosen", ChooseLang(true), null);
            yield return Step("the levels' two duel cards in Chinese", ZhCards(), "01-duel-cards");
            yield return Step("a duel's start screen in Chinese", ZhStart(), "02-duel-start");
            yield return Step("the loading card in Chinese", ZhLoading(), "03-loading-late");
            yield return Home();
            yield return Step("English again", ChooseLang(false), null);
        }

        private IEnumerator ChooseLang(bool chinese)
        {
            yield return Open(HomeAction.Settings);
            yield return PressText(chinese ? "中文" : "English", MenuRoot);
            Expect(Words.Lang == (chinese ? Lang.Zh : Lang.En), "the language is " + Words.Lang);
            Router.Back();
            yield return null;
        }

        private IEnumerator ZhCards()
        {
            yield return OpenLevels();
            var words = new List<string>();
            foreach (Duel duel in Duels.All)
            {
                Button card = Named("duel-" + duel.Key, MenuRoot);
                Expect(card != null, "no card " + duel.Key);
                VisualElement s = card.Q<Label>(className: "name");
                if (s != null) s.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(card);
                foreach (Label l in card.Query<Label>().ToList()) words.Add(l.text);
            }
            yield return null;
            yield return null;
            Note(string.Join(" / ", words));
            bool han = false;
            foreach (string w in words) han |= HasHan(w);
            Expect(han, "no Chinese on the cards");
        }

        private static bool HasHan(string text)
        {
            if (text == null) return false;
            foreach (char c in text) if (c >= 0x4e00 && c <= 0x9fff) return true;
            return false;
        }

        private IEnumerator ZhStart()
        {
            yield return PressNamed("duel-duel-sengoku", MenuRoot);
            yield return Until(() => Named("start", MenuRoot) != null, 5, "the duel's start screen");
            yield return PressNamed("mode-red", MenuRoot);
            var words = new List<string>();
            foreach (string label in new[] { "duel-kicker", "duel-name", "duel-note", "mode-note" }) words.Add(MenuRoot.Q<Label>(label)?.text);
            Note(string.Join(" / ", words));
            Expect(HasHan(MenuRoot.Q<Label>("duel-name")?.text), "the duel's name is not Chinese");
        }

        private IEnumerator ZhLoading()
        {
            yield return PressNamed("start", MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Menu, 10, "the run begun");
            bool early = false;
            double began = Time.realtimeSinceStartupAsDouble;
            while (session.Phase == GamePhase.Loading && Time.realtimeSinceStartupAsDouble - began < 240)
            {
                if (!early) { early = true; yield return Shot(_walkPath + "-03-loading"); }
                yield return null;
            }
            Note("loading card's font " + (CjkFonts.Imgui != null ? CjkFonts.Imgui.name : "none") + "; the word '" + LiveLaunch.Words?.T("load.loading") + "'");
            Expect(early, "the loading card was gone before a still");
        }

        // ---- small layout: the setup's unit cards, the battle tutorial's card over the orders ------------------------------------------

        private IEnumerator WalkLayout()
        {
            yield return Step("the setup's picked unit card: +5 and +50 on one line", SetupAdds(), "01-setup-adds");
            yield return Home();
            yield return Step("the battle tutorial's card clear of the orders bar", TutorialStart("part-battle"), "02-tutorial-battle");
            yield return Step("the card and the orders bar measured", CardOverOrders(), null);
            yield return Home();
        }

        private IEnumerator SetupAdds()
        {
            yield return OpenLevels();
            yield return Wrap(PressNamed("custom", MenuRoot), () => MenuRoot.Q("custom-picker") != null, "the picker");
            yield return Wrap(PressText(Words.T("battle.placing"), MenuRoot), () => MenuRoot.Q<FloorView>() != null, "the placing map");
            yield return null;
            Button five = Texted("+5", MenuRoot), fifty = Texted("+50", MenuRoot);
            Expect(five != null && fifty != null, "the picked card's +5 and +50");
            Rect a = five.worldBound, b = fifty.worldBound;
            Note(string.Format(CultureInfo.InvariantCulture, "+5 {0:F0}x{1:F0}, +50 {2:F0}x{3:F0} px", a.width, a.height, b.width, b.height));
            Expect(a.height < 40 && b.height < 40, "an add button wraps (taller than one line)");
        }

        private IEnumerator CardOverOrders()
        {
            yield return null;
            var zones = new List<Rect>();
            HudKeepOut.Collect(zones);
            var overlay = Object.FindAnyObjectByType<Hacs.Player.Tutorial.TutorialOverlay>();
            Expect(overlay != null, "the tutorial overlay");
            VisualElement root = overlay.GetComponent<UIDocument>().rootVisualElement;
            Rect whole = root.worldBound;
            VisualElement card = null;
            foreach (VisualElement child in root.Children()) if (child.resolvedStyle.display != DisplayStyle.None && child.resolvedStyle.position == Position.Absolute && (card == null || child.worldBound.height > card.worldBound.height)) card = child;
            Expect(card != null, "the step's card");
            Rect c = card.worldBound;
            var shareCard = new Rect((c.x - whole.x) / whole.width, (c.y - whole.y) / whole.height, c.width / whole.width, c.height / whole.height);
            var hits = new List<string>();
            var small = new List<string>();
            foreach (Rect z in zones) if (z.Overlaps(shareCard) && z.width < 0.2f) small.Add(string.Format(CultureInfo.InvariantCulture, "{0:F2},{1:F2} {2:F2}x{3:F2}", z.x, z.y, z.width, z.height));
            if (small.Count > 0) Note("small zones under it (badges, not bars): " + string.Join("; ", small));
            foreach (Rect z in zones) if (z.Overlaps(shareCard) && z.width >= 0.2f) hits.Add(string.Format(CultureInfo.InvariantCulture, "{0:F2},{1:F2} {2:F2}x{3:F2}", z.x, z.y, z.width, z.height));
            Note(string.Format(CultureInfo.InvariantCulture, "card {0:F2},{1:F2} {2:F2}x{3:F2}; {4} HUD zones", shareCard.x, shareCard.y, shareCard.width, shareCard.height, zones.Count));
            Expect(hits.Count == 0, "the card covers HUD bars: " + string.Join("; ", hits));
        }
    }
}
