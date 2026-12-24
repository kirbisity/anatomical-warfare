using System;
using System.Collections;
using System.IO;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using Hacs.Viewer.Showcase;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hacs.Player
{
    /// <summary>
    /// Close looks in the built player: -hacsWalk cloth (a versus bout of chosen dress, each man's chest and shoulders from either side, close: the sepoy's
    /// crossbelts, the Regency coat's velvet collar, the crêpe trouser suit) and -hacsWalk level-KEY (a battle card watched: the fixed view, then the auto
    /// camera's own stills a few seconds in).
    /// </summary>
    public sealed partial class PlayerProof
    {
        // ---- dress up close ----------------------------------------------------------------------------------------------------------------------

        /// <summary>(roster key, outfit design, outfit kind or null (his own), the still's name): the men whose dress is looked at.</summary>
        private static readonly string[][] ClothMen =
        {
            new[] { "lineInfantry", "5", null, "sepoy" },
            new[] { "lordAshford", "3", null, "regency-velvet" },
        };

        private IEnumerator WalkCloth()
        {
            foreach (string[] man in ClothMen)
            {
                string[] m = man;
                yield return Step(m[3] + ": a versus bout of " + m[0] + " in " + (m[2] ?? "his own dress") + " design " + m[1] + ", watched", ClothBout(m), null);
                yield return Step(m[3] + ": close from either side", ClothClose(m[3]), null);
                yield return Home();
            }
        }

        private static string ReadSimData(string name) => File.ReadAllText(Path.Combine(Application.dataPath, "Hacs", "Sim", "Data", name));

        private IEnumerator ClothBout(string[] man)
        {
            GameContent content = Hacs.Menu.Setup.VersusFighters.Load(ReadSimData).Content;
            SavedFighter fighter = SavedFighters.OfRoster(content, man[0]);
            SetupValue outfit = fighter.Inputs.Get("outfit");
            Expect(outfit != null && outfit.IsPlain, man[0] + " has no outfit");
            // (another kind's dress: a fresh outfit of it, his own colours and picks left behind; 12-20: Lady Ashford in the business suit came
            // out undressed either way, so no man here wears another kind's dress yet)
            if (man[2] != null) { outfit = SetupValue.NewObject().Set("kind", man[2]); fighter.Inputs.Set("outfit", outfit); }
            outfit.Set("design", double.Parse(man[1], System.Globalization.CultureInfo.InvariantCulture));
            string json = SavedFighters.JsonOf(fighter);
            var request = new GameRequest { Mode = GameModeKeys.Versus, Seed = 1, PlayAs = -1, Title = man[3], FightersJson = "{\"red\":[" + json + "],\"blue\":[" + json + "]}" };
            Expect(MenuRouter.StartGame(request), "the bout was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            Note(session.Request?.Title + " at " + (LiveGameFlow.Running?.Watch?.Viewer?.Source?.Arena?.Place ?? "?"));
        }

        /// <summary>A watched bout of two of the roster, each `key` or `key.design` (his outfit's design).</summary>
        private static GameRequest VersusOf(string red, string blue, string place, int seed, string title)
        {
            GameContent content = Hacs.Menu.Setup.VersusFighters.Load(ReadSimData).Content;
            string Man(string asked)
            {
                string[] key = asked.Split('.');
                SavedFighter fighter = SavedFighters.OfRoster(content, key[0]);
                if (key.Length > 1) fighter.Inputs.Get("outfit")?.Set("design", double.Parse(key[1], System.Globalization.CultureInfo.InvariantCulture));
                return SavedFighters.JsonOf(fighter);
            }
            return new GameRequest { Mode = GameModeKeys.Versus, Place = place, Seed = seed, PlayAs = -1, Title = title, FightersJson = "{\"red\":[" + Man(red) + "],\"blue\":[" + Man(blue) + "]}" };
        }

        /// <summary>(hold-versus-RED-BLUE[-PLACE[-SEED]]) A watched bout of two of the roster, each `key` or `key.design` (his outfit's design), for the live tuner to hold.</summary>
        private IEnumerator HoldVersus(string spec)
        {
            string[] part = spec.Split('-');
            Expect(part.Length >= 2, "hold-versus-RED-BLUE[-PLACE]: " + spec);
            GameRequest request = VersusOf(part[0], part[1], part.Length > 2 ? part[2] : null, part.Length > 3 ? int.Parse(part[3], System.Globalization.CultureInfo.InvariantCulture) : 1, spec);
            Expect(MenuRouter.StartGame(request), "the bout was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 240, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
        }

        private IEnumerator ClothClose(string name)
        {
            yield return new WaitForSecondsRealtime(0.3f);
            ShowcaseDirector director = Object.FindAnyObjectByType<ShowcaseDirector>();
            BattleViewer viewer = Object.FindAnyObjectByType<BattleViewer>();
            Expect(director != null && viewer != null && viewer.Drawn != null && viewer.Drawn.FighterCount > 0, "no director or viewer");
            director.HoldFov = 35f;
            director.HoldFirst = true;
            director.Holding = true;
            try
            {
                // (red's man: his chest, a third of the way from the neck to the pelvis, from in front, from his left side high over the shoulder, from behind,
                // down onto his right shoulder from behind and above it, and his collar from in front and above, close)
                string[] sides = { "front", "shoulder", "back", "top", "collar" };
                for (int k = 0; k < sides.Length; k++)
                {
                    for (float t = 0; t < 0.8f; t += Time.unscaledDeltaTime)
                    {
                        FrameBuffer f = viewer.Drawn;
                        Vector3 neck = f.Particle(0, Hacs.Sim.P.Neck), pelvis = f.Particle(0, Hacs.Sim.P.Pelvis);
                        Vector3 across = f.Particle(0, Hacs.Sim.P.RShoulder) - f.Particle(0, Hacs.Sim.P.LShoulder);
                        across.y = 0f;
                        Vector3 front = Vector3.Cross(across.normalized, Vector3.up);
                        // (front: toward the other man, whichever way the cross falls)
                        if (f.FighterCount > 1 && Vector3.Dot(front, f.Particle(1, Hacs.Sim.P.Pelvis) - pelvis) < 0f) front = -front;
                        Vector3 chest = Vector3.Lerp(neck, pelvis, 0.3f);
                        Vector3 shoulder = f.Particle(0, Hacs.Sim.P.RShoulder);
                        Vector3 eye = k == 0 ? chest + front * 1.5f + Vector3.up * 0.1f
                            : k == 1 ? chest + (front * 0.7f - across.normalized * 0.9f).normalized * 1.3f + Vector3.up * 0.55f
                            : k == 2 ? chest - front * 1.5f + Vector3.up * 0.1f
                            : k == 3 ? shoulder - front * 0.75f + across.normalized * 0.25f + Vector3.up * 0.55f
                            : neck + front * 0.85f + Vector3.up * 0.3f;
                        director.HoldAim = k == 1 ? Vector3.Lerp(neck, chest, 0.5f) : k == 3 ? shoulder - front * 0.08f : k == 4 ? neck - Vector3.up * 0.05f : chest;
                        director.HoldEye = eye;
                        yield return null;
                    }
                    yield return Shot(_walkPath + "-" + name + "-" + sides[k]);
                }
            }
            finally { director.Holding = false; }
        }

        // ---- a battle card's look --------------------------------------------------------------------------------------------------------------

        private IEnumerator WalkLevel(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step(key + ": its look", LevelLook(key), null);
            yield return Home();
        }

        private IEnumerator LevelRun(string key)
        {
            Expect(MenuRouter.StartGame(BigBattle.Of(key)), "the battle '" + key + "' was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
            Note(session.Request?.Title + ", " + (LiveGameFlow.Running?.Watch?.Shown?.FighterCount ?? -1) + " men");
        }

        private IEnumerator LevelLook(string key)
        {
            yield return FixedView(_walkPath + "-01-fixed");
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot(_walkPath + "-02-early");
            yield return new WaitForSecondsRealtime(5f);
            yield return Shot(_walkPath + "-03-later");
            yield return WideViews(_walkPath);
        }
    }
}
