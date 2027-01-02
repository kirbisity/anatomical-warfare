using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    /// <summary>
    /// -hacsWalk men-KEY: a battle's Ming men, each look of theirs from close by, before the lines meet, and the line from the front. -hacsWalk generals-KEY: its generals, each from the
    /// front, from the side and by his face. -hacsWalk blood-KEY: the fight run on,
    /// then the ground beside the fallen. -hacsWalk cards: the Ming cards' and sets' pictures, a man alone on a plain ground, for the portrait sheets (Tools~/ming-cards.py).
    /// </summary>
    public sealed partial class PlayerProof
    {
        private static bool Ming(string kind) => kind != null && (kind.StartsWith("ming", StringComparison.Ordinal) || kind == "ironMan");

        private static Vector3 At(BattleViewer v, int man, int particle) => v.Drawn.Particle(man, particle);

        /// <summary>Which way he faces, from his hips.</summary>
        private static Vector3 Facing(BattleViewer v, int man)
        {
            Vector3 ahead = SimDrawn.Cross(At(v, man, Hacs.Sim.P.LHip) - At(v, man, Hacs.Sim.P.RHip), Vector3.up);
            ahead.y = 0;
            return ahead.sqrMagnitude > 1e-6f ? ahead.normalized : Vector3.right;
        }

        private static void Hold(Vector3 eye, Vector3 aim, float fov)
        {
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            Expect(director != null, "no director");
            director.HoldEye = eye;
            director.HoldAim = aim;
            director.HoldFov = fov;
            director.HoldFirst = true;
            director.Holding = true;
        }

        private IEnumerator Bare(IEnumerator body)
        {
            var screens = new List<VisualElement>();
            foreach (UIDocument screen in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                if (screen.rootVisualElement != null) { screens.Add(screen.rootVisualElement); screen.rootVisualElement.style.display = DisplayStyle.None; }
            try { while (body.MoveNext()) yield return body.Current; }
            finally
            {
                foreach (VisualElement screen in screens) screen.style.display = StyleKeyword.Null;
                ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
                if (director != null) director.Holding = false;
                if (Watched != null) Watched.Playback.Playing = true;
            }
        }

        private IEnumerator WalkMen(string key)
        {
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            yield return Step(key + ": its Ming men", Bare(MenClose(key)), null);
            yield return Home();
        }

        private IEnumerator MenClose(string key)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            BattleViewer v = Watched;
            Expect(v != null, "no battle to look at");
            v.Playback.Playing = false;
            var looks = new Dictionary<string, int>();
            var room = new Dictionary<string, float>();
            Vector3 middle = Vector3.zero, foes = Vector3.zero;
            int men = 0, others = 0, side = -1;
            for (int i = 0; i < v.Source.FighterCount; i++) if (side < 0 && Ming(v.Source.Fighter(i).Dress?.Kind)) side = v.Source.Fighter(i).Corner;
            for (int i = 0; i < v.Source.FighterCount; i++)
            {
                Vector3 at = At(v, i, Hacs.Sim.P.Pelvis);
                if (v.Source.Fighter(i).Corner == side) { middle += at; men++; } else { foes += at; others++; }
            }
            Expect(men > 0, "no Ming man here");
            middle /= men;
            foes /= Math.Max(1, others);
            for (int i = 0; i < v.Source.FighterCount; i++)
            {
                DressInputs dress = v.Source.Fighter(i).Dress;
                if (!Ming(dress?.Kind)) continue;
                bool mounted = FrameFlags.Mounted(v.Drawn.Flags[i]);
                float near = 9f;
                for (int j = 0; j < v.Source.FighterCount; j++) if (j != i) near = Mathf.Min(near, (At(v, i, Hacs.Sim.P.Pelvis) - At(v, j, Hacs.Sim.P.Pelvis)).magnitude);
                string look = (i < v.Source.FighterCount && LiveGameFlow.Running.Watch.Shown.Hud.IsGeneral(i) ? "0general-" : "") + dress.Kind + "-" + (int)dress.Design + (mounted ? "-horse" : "");
                if (!room.TryGetValue(look, out float best) || near > best) { room[look] = near; looks[look] = i; }
            }
            Vector3 way = foes - middle;
            way.y = 0;
            way = way.sqrMagnitude > 0.01f ? way.normalized : Vector3.right;
            Vector3 across = Vector3.Cross(Vector3.up, way);
            float ground = At(v, looks.Count > 0 ? new List<int>(looks.Values)[0] : 0, Hacs.Sim.P.LFoot).y;
            Vector3 front = new Vector3(middle.x, ground, middle.z);
            Hold(front + way * 9f + across * 3f + Vector3.up * 1.8f, front + Vector3.up * 1f, 45f);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot(_walkPath + "-line");
            var names = new List<string>(looks.Keys);
            names.Sort(StringComparer.Ordinal);
            foreach (string look in names)
            {
                int man = looks[look];
                bool mounted = look.EndsWith("-horse", StringComparison.Ordinal);
                FighterInfo who = v.Source.Fighter(man);
                Note(look + ": " + who.Name);
                foreach (int degrees in mounted ? new[] { 25, 80 } : new[] { 25, 200 })
                {
                    Vector3 aim = At(v, man, Hacs.Sim.P.Pelvis) + Vector3.up * (mounted ? 0.15f : 0.05f);
                    Hold(aim + Quaternion.AngleAxis(degrees, Vector3.up) * Facing(v, man) * (mounted ? 3f : 2.9f) + Vector3.up * 0.35f, aim, 40f);
                    yield return new WaitForSecondsRealtime(0.7f);
                    yield return Shot(_walkPath + "-" + look + "-" + degrees);
                }
            }
        }

        private IEnumerator WalkGenerals(string key)
        {
            yield return Step(key + ": the battle opened", LevelRun(key), null);
            yield return Step(key + ": its generals", Bare(GeneralsClose()), null);
            yield return Home();
        }

        private IEnumerator GeneralsClose()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            // (who commands comes with the first ticks)
            yield return Until(() => live.Shown != null && live.Shown.Hud.Named.Count > 0, 10, "the generals named");
            BattleViewer v = Watched;
            v.Playback.Playing = false;
            int taken = 0;
            for (int i = 0; i < v.Source.FighterCount; i++)
            {
                if (!live.Shown.Hud.IsGeneral(i)) continue;
                FighterInfo who = v.Source.Fighter(i);
                bool mounted = FrameFlags.Mounted(v.Drawn.Flags[i]);
                string name = _walkPath + "-" + ++taken + "-";
                Note(taken + ": " + who.Name + ", " + (who.Dress != null ? who.Dress.Kind + "/" + (int)who.Dress.Design : "no dress") + (mounted ? ", mounted" : ""));
                Vector3 front = Facing(v, i), body = At(v, i, Hacs.Sim.P.Pelvis) + Vector3.up * (mounted ? -0.05f : 0.05f), head = At(v, i, Hacs.Sim.P.Head);
                foreach (int degrees in new[] { 20, 80 })
                {
                    Hold(body + Quaternion.AngleAxis(degrees, Vector3.up) * front * (mounted ? 3.4f : 2.6f) + Vector3.up * 0.3f, body, 42f);
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Shot(name + (degrees == 20 ? "front" : "side"));
                }
                Hold(head + Quaternion.AngleAxis(20, Vector3.up) * front * 0.95f + Vector3.up * 0.02f, head, 28f);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot(name + "face");
            }
            Expect(taken > 0, "no general here");
        }

        private IEnumerator WalkBlood(string key)
        {
            yield return Step(key + ": the fight opened", LevelRun(key), null);
            yield return Step(key + ": the ground beside the fallen", Bare(BloodClose(key)), null);
            yield return Home();
        }

        private IEnumerator BloodClose(string key)
        {
            BattleViewer v = Watched;
            Expect(v != null, "no battle to look at");
            bool duel = v.Source.FighterCount <= 2;
            float began = Time.realtimeSinceStartup;
            v.Playback.SetSpeed(2f);
            while (Time.realtimeSinceStartup - began < (duel ? 150f : 25f) && GameSession.Current.Phase != GamePhase.Ended) yield return null;
            v.Playback.SetSpeed(1f);
            yield return new WaitForSecondsRealtime(2f);
            v.Playback.Playing = false;
            int taken = 0;
            for (int i = 0; i < v.Source.FighterCount && taken < 5; i++)
            {
                if (FrameFlags.State(v.Drawn.Flags[i]) == FrameFlags.Up || FrameFlags.Mounted(v.Drawn.Flags[i])) continue;
                Vector3 at = At(v, i, Hacs.Sim.P.Pelvis);
                foreach (int degrees in new[] { 0, 180 })
                {
                    Hold(at + Quaternion.AngleAxis(degrees, Vector3.up) * Facing(v, i) * 1.8f + Vector3.up * 2.2f, at, 48f);
                    yield return new WaitForSecondsRealtime(0.7f);
                    yield return Shot(_walkPath + "-" + taken + "-" + degrees);
                }
                taken++;
            }
            Expect(taken > 0, "nobody has fallen");
        }

        /// <summary>The picture's name, the roster man, and the dress put on him where it is not his own (kind, design).</summary>
        private static readonly string[][] MingCards =
        {
            new[] { "mingThreeEyed" }, new[] { "mingGuandao" }, new[] { "mingEliteGun" }, new[] { "mingEliteInfantry" }, new[] { "mingDangpa" }, new[] { "mingEliteSpear" },
            new[] { "mingGun" }, new[] { "mingBrigSpear" }, new[] { "mingShield" }, new[] { "mingSpear" }, new[] { "mingDao" }, new[] { "mingCrossbow" },
            new[] { "set-mingGarrison-own", "mingSpear", "mingGarrison", "0" }, new[] { "set-mingBrigandine-bell", "mingBrigSpear", "mingBrigandine", "0" },
            new[] { "set-mingBrigandine-tube", "mingBrigSpear", "mingBrigandine", "1" }, new[] { "set-mingEliteInfantry-own", "mingEliteInfantry", "mingEliteInfantry", "0" },
            new[] { "set-mingElite-brigandine", "mingGuandao", "mingElite", "0" }, new[] { "set-mingIronLamellar-own", "mingGuandao", "mingIronLamellar", "0" },
            new[] { "bannerGuandao" }, new[] { "bannerSpear" }, new[] { "bannerArcher" }, new[] { "bayara" }, new[] { "greenStandard" }, new[] { "set-bannerArmour-own", "bannerSpear", "bannerArmour", "0" },
            new[] { "set-bayara-open", "bayara", "bayara", "2" }, new[] { "rank-bayaraFoot", "bayara", "bayara", "3" },
            new[] { "set-knight-coveredBreast", "plate", "knight", "11" }, new[] { "set-knight-openBascinet", "plate", "knight", "15" }, new[] { "set-footman-mail1200", "footSpear", "footman", "6" },
            new[] { "set-footman-jackPuffed", "footSpear", "footman", "9" }, new[] { "set-footman-jackMail", "footSpear", "footman", "10" }, new[] { "set-ashigaru-jingasa", "ashigaruSpear", "ashigaru", "0" },
            new[] { "set-ashigaru-headband", "ashigaruSpear", "ashigaru", "5" },
            // (1-2: the cards, sets and ranks whose armour was remade on 25 and 26 December; the cards in the great armour and the daimyo's go by their own names: CardPair)
            new[] { "odachi" }, new[] { "nanban" }, new[] { "hidalgo" }, new[] { "joan" }, new[] { "templar" }, new[] { "doppelsoeldner" }, new[] { "rodelero" }, new[] { "arquebusier" },
            new[] { "oyoroi" }, new[] { "naginata" }, new[] { "archer" }, new[] { "tametomo" }, new[] { "kanabo" }, new[] { "sohei" },
            new[] { "set-conquistadorPlate-cabasset", "hidalgo", "conquistadorPlate", "2" }, new[] { "rank-templarSergeant", "templar", "templar", "1" }, new[] { "rank-landsknechtPike", "footSpear", "footman", "3" },
            new[] { "rank-raiderSamurai", "tosei", "samuraiTosei", "3" }, new[] { "set-wokouArmoured-do", "wokou", "wokouArmoured", "0" }, new[] { "set-wokouArmoured-sode", "wokou", "wokouArmoured", "1" },
            new[] { "set-wokouArmoured-jingasa", "wokou", "wokouArmoured", "2" },   // (they are pictured in pairs: an even number of them)
        };

        private IEnumerator WalkCards()
        {
            // (by the bout's own clock, not the machine's: a slow start had them at blows, or down, when the picture was taken)
            Action<LiveWatch> before = LiveGame.Configure;
            LiveGame.Configure = live => { before?.Invoke(live); live.FixedDt = 1f / 30f; live.Lockstep = true; live.ClockFree = true; };
            try
            {
                for (int n = 0; n < MingCards.Length; n += 2)
                {
                    int first = n;
                    // (-hacsCardsOnly NAME,NAME: only the pairs with one of these, to try the light)
                    string[] only = Argument("-hacsCardsOnly")?.Split(',');
                    if (only != null && Array.IndexOf(only, MingCards[n][0]) < 0 && Array.IndexOf(only, MingCards[n + 1][0]) < 0) continue;
                    yield return Step(MingCards[n][0] + ", " + MingCards[n + 1][0], CardPair(first), null);
                    Time.captureDeltaTime = 0f;
                    yield return Home();
                }
            }
            finally { LiveGame.Configure = before; Time.captureDeltaTime = 0f; }
        }

        private static string CardMan(GameContent content, string[] card)
        {
            SavedFighter fighter = SavedFighters.OfRoster(content, card.Length > 1 ? card[1] : card[0]);
            if (card.Length > 1) fighter.Inputs.Set("outfit", SetupValue.NewObject().Set("kind", card[2]).Set("design", double.Parse(card[3], CultureInfo.InvariantCulture)));
            return SavedFighters.JsonOf(fighter);
        }

        private IEnumerator CardPair(int first)
        {
            GameContent content = Hacs.Menu.Setup.VersusFighters.Load(ReadSimData).Content;
            // (by a high sun: the field's own low one turned an indigo coat royal blue)
            string place = Argument("-hacsCardPlace") ?? "field";
            Hacs.Prefs.BattleSky.PickWeather(place, Argument("-hacsCardWeather"));
            Hacs.Prefs.BattleSky.Pick(place, Argument("-hacsCardHour") ?? "noon");
            var request = new GameRequest { Mode = GameModeKeys.Versus, Place = place, Seed = 1, PlayAs = -1, Title = "cards", FightersJson = "{\"red\":[" + CardMan(content, MingCards[first]) + "],\"blue\":[" + CardMan(content, MingCards[first + 1]) + "]}" };
            // (the men go in by their inputs, which win over these; the key beside them says whose card it is, for the kits only that card wears: KitWearers "samurai/*@oyoroi". A man in a picked set has none)
            if (MingCards[first].Length == 1) request.Red.Add(MingCards[first][0]);
            if (MingCards[first + 1].Length == 1) request.Blue.Add(MingCards[first + 1][0]);
            Expect(MenuRouter.StartGame(request), "the bout was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            yield return Bare(CardShots(first));
        }

        // (the ground, the sky and the other man cut off by the camera's own planes: only what stands within a step of the man is drawn)
        private static float _cardAt = -1f;

        private static void CardPlanes(UnityEngine.Rendering.ScriptableRenderContext context, Camera eye)
        {
            if (_cardAt < 0f || eye != Camera.main && !(Watched != null && eye == Watched.ViewCamera)) return;
            eye.nearClipPlane = _cardAt - 1.1f;
            eye.farClipPlane = _cardAt + 1.1f;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.102f, 0.122f, 0.173f);
        }

        /// <summary>A lamp of the pictures alone, its strength asked for on the command line (<paramref name="asked"/>) or <paramref name="usual"/>.</summary>
        private static Light CardLight(string asked, float usual, Color colour)
        {
            var lamp = new GameObject("a card's light").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = colour;
            lamp.range = 6f;
            lamp.shadows = LightShadows.None;
            lamp.intensity = Argument(asked) is string given ? float.Parse(given, CultureInfo.InvariantCulture) : usual;
            lamp.enabled = false;
            return lamp;
        }

        /// <summary>Four pictures of each of the two, for the best to be picked: at two moments before the first blow, each from either side (card-NAME-plain, -plain2, 3, 4).</summary>
        private IEnumerator CardShots(int first)
        {
            BattleViewer v = Watched;
            Expect(v != null, "no bout to look at");
            // (a moment, for each to come to his guard; they are still out of reach)
            LiveWatch live = LiveGameFlow.Running.Watch;
            Camera eye = v.ViewCamera;
            CameraClearFlags clear = eye.clearFlags;
            Color back = eye.backgroundColor;
            float near = eye.nearClipPlane, far = eye.farClipPlane;
            Light fill = CardLight("-hacsCardFill", 6f, new Color(1f, 0.97f, 0.93f)), rim = CardLight("-hacsCardRim", 10f, new Color(0.9f, 0.95f, 1f));
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += CardPlanes;
            try
            {
                Vector3 sun = RenderSettings.sun != null ? -RenderSettings.sun.transform.forward : Vector3.zero;
                int n = 0;
                foreach (double when in new[] { 0.3, 0.8 })
                {
                    Time.captureDeltaTime = live.FixedDt;
                    v.Playback.Playing = true;
                    yield return Until(() => live.Shown != null && (live.Shown.FrameCount - 1) * (double)live.Shown.FrameSeconds >= when, 120, "the first moment");
                    v.Playback.Playing = false;
                    Time.captureDeltaTime = 0f;
                    for (int side = 0; side < 2; side++)
                    {
                        n++;
                        for (int man = 0; man < 2; man++)
                        {
                            Vector3 aim = Vector3.Lerp(At(v, man, Hacs.Sim.P.Pelvis), At(v, man, Hacs.Sim.P.Head), 0.42f), ahead = Facing(v, man);
                            Vector3 one = Quaternion.AngleAxis(32f, Vector3.up) * ahead, other = Quaternion.AngleAxis(-32f, Vector3.up) * ahead;
                            // (first from the side the light is on)
                            bool lit = Vector3.Dot(one, sun) >= Vector3.Dot(other, sun);
                            Vector3 from = lit == (side == 0) ? one : other, across = Vector3.Cross(Vector3.up, from);
                            Hold(aim + from * 3.1f + Vector3.up * 0.1f, aim, 33f);
                            // (a soft light by the camera, on the side away from the sun, and one behind him over the other shoulder, that a dark coat stands off the dark ground)
                            float dark = Vector3.Dot(across, sun) > 0f ? -1f : 1f;
                            fill.transform.position = aim + from * 2.6f + across * (dark * 1.1f) + Vector3.up * 0.7f;
                            rim.transform.position = aim - from * 1.9f + across * (dark * 1.2f) + Vector3.up * 1.3f;
                            fill.enabled = rim.enabled = true;
                            // (the light metered on the field as it is, then the rest cut away: metered on the dark ground he came out burnt)
                            yield return new WaitForSecondsRealtime(1f);
                            _cardAt = 3.1f;
                            yield return null;
                            yield return Shot("card-" + MingCards[first + man][0] + "-plain" + (n == 1 ? "" : n.ToString(CultureInfo.InvariantCulture)));
                            _cardAt = -1f;
                            fill.enabled = rim.enabled = false;
                            eye.clearFlags = clear;
                            eye.nearClipPlane = near;
                            eye.farClipPlane = far;
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= CardPlanes;
                Destroy(fill.gameObject);
                Destroy(rim.gameObject);
                Time.captureDeltaTime = 0f;
                _cardAt = -1f;
                eye.clearFlags = clear;
                eye.backgroundColor = back;
                eye.nearClipPlane = near;
                eye.farClipPlane = far;
            }
        }
    }
}
