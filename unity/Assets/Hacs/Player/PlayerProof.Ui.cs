using System;
using System.Collections;
using Hacs.Game.Host;
using Hacs.Menu;
using Hacs.Menu.UI;
using Hacs.Viewer;
using UnityEngine;

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsUi [KEY]</c> (or <c>-hacsWalk ui-KEY</c>, <c>uiduel</c>): the battle screen opened state by state in a battle card (tumu when none is named) and in a duel, a still of
    /// each: watched, its log, command taken, the shapes, the wheel with its line on the ground, an order given, a blow and the lock, the pause's two halves, photo mode, the
    /// language switched, and the end. The states are opened as a player opens them, by the screen's own buttons and keys.
    /// </summary>
    public sealed partial class PlayerProof
    {
        private static BattleHud Hud
        {
            get
            {
                Expect(BattleHud.Running != null, "the battle screen is not up");
                return BattleHud.Running;
            }
        }

        private static void Key(string key)
        {
            LiveWatch live = LiveGameFlow.Running?.Watch;
            Expect(live != null && live.Played, "nobody is played for the key " + key);
            live.Pad.Keys.Press(key, live.Now);
            live.Pad.Keys.Release(key, live.Now);
        }

        private static IEnumerator For(float seconds) { yield return new WaitForSecondsRealtime(seconds); }

        private static IEnumerator Do(Action act, float after)
        {
            act();
            yield return new WaitForSecondsRealtime(after);
        }

        private IEnumerator WalkUi(string key)
        {
            yield return Step(key + ": the battle watched", LevelRun(key), null);
            yield return Step("watching", For(7f), "01-watch");
            yield return Step("the log", Do(() => Hud.LogOpen = true, 0.6f), "02-log");
            yield return Step("command taken", Command(), "03-command");
            yield return Step("the shapes", Do(() => { Hud.LogOpen = false; Hud.ShapesOpen = true; }, 0.6f), "04-shapes");
            yield return Step("the wheel, a line aimed", Do(() => { Expect(Hud.WheelStart(), "the wheel would not open"); Hud.WheelAim(Vector2.right); }, 0.8f), "05-wheel");
            yield return Step("the line ordered", Ordered("line", () => Hud.WheelGive()), "06-line");
            yield return Step("the wheel, a charge aimed", Do(() => { Expect(Hud.WheelStart(), "the wheel would not open"); Hud.WheelAim(new Vector2(1f, -1f)); }, 0.8f), "07-wheel-charge");
            yield return Step("the charge ordered", Ordered("charge", () => Hud.WheelGive()), "08-charge");
            yield return Step("in Chinese", Do(() => Speak(Lang.Zh), 1.2f), "09-zh");
            yield return Step("the pause, its controls", Do(() => Hud.PauseOpen = true, 0.8f), "10-pause-zh");
            yield return Step("in English again", Do(() => Speak(Lang.En), 1.2f), "11-pause");
            yield return Step("the pause's settings", Do(() => Hud.FillSide(true), 0.8f), "12-settings");
            yield return Step("photo mode", Do(() => { Hud.PauseOpen = false; Hud.Photo = true; }, 0.8f), "13-photo");
            yield return Step("fought to its end", ToEnd(), "14-end");
            yield return Step("the end in Chinese", Do(() => Speak(Lang.Zh), 1.2f), "15-end-zh");
            Speak(Lang.En);
            yield return Home();
        }

        private IEnumerator WalkUiDuel()
        {
            yield return Step("a duel played", DuelRun(), null);
            yield return Step("the duel", For(3f), "01-duel");
            yield return Step("locked on, a blow asked for", Do(() => { Key("tab"); Key(HostPad.ClickKey(FightParts.Head, 0)); }, 0.5f), "02-blow");
            yield return Step("closer", Closer(), "03-fight");
            yield return Step("fought to its end", ToEnd(), "04-end");
            yield return Home();
        }

        private static void Speak(Lang lang)
        {
            if (Hacs.Viewer.Showcase.LiveTouch.Language() != lang) PlayerPrefs.SetString(LangChoice.StorageKey, LangChoice.ToStored(lang));
        }

        private IEnumerator Command()
        {
            Hud.TakeCommand();
            LiveWatch live = LiveGameFlow.Running.Watch;
            Expect(live.Played, "Take command played nobody");
            yield return Until(() => CSharpSim.Data.Battle != null && CSharpSim.Data.Battle.Player == live.Pad.Player, 5, "the sim plays him");
            BattleReading r = CSharpSim.Data.Battle;
            Note("plays man " + r.Player + ", commands " + r.CanCommand + ", arms " + r.Arms.Length + ", sides " + string.Join("+", r.MineNames) + " / " + string.Join("+", r.TheirNames));
            Expect(r.CanCommand, "the general taken does not command: " + r.Barred);
            yield return new WaitForSecondsRealtime(2f);
        }

        private IEnumerator Ordered(string kind, Action give)
        {
            give();
            yield return Until(() => CSharpSim.Data.Battle != null && CSharpSim.Data.Battle.Standing == kind, 5, "the order " + kind + " standing");
            yield return new WaitForSecondsRealtime(2.5f);
        }

        private IEnumerator DuelRun()
        {
            Expect(MenuRouter.StartGame(GameRequest.Versus("plate", "tosei", "colosseum", 7, 0)), "the duel was refused");
            GameSession session = GameSession.Current;
            yield return Until(() => session.Phase != GamePhase.Loading && session.Phase != GamePhase.Menu, 600, "loading");
            Expect(session.Phase == GamePhase.Playing, "after loading: " + session.Phase + " " + session.Outcome);
        }

        private IEnumerator Closer()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            live.Pad.Keys.Press("w", live.Now);
            yield return new WaitForSecondsRealtime(2.2f);
            live.Pad.Keys.Release("w", live.Now);
            for (int i = 0; i < 3; i++) { Key(HostPad.ClickKey(i == 1 ? FightParts.Body : FightParts.Head, i - 1)); yield return new WaitForSecondsRealtime(0.45f); }
        }

        private IEnumerator ToEnd()
        {
            Hud.Photo = false;
            Hud.JustWatch();
            LiveWatch live = LiveGameFlow.Running.Watch;
            live.Viewer.Playback.SetSpeed(4f);
            yield return Until(() => GameSession.Current.Phase == GamePhase.Ended || live.Failure != null, 420, "the verdict");
            Expect(live.Failure == null, "the run failed: " + live.Failure);
            Note("verdict '" + GameSession.Current.Outcome + "'");
            yield return new WaitForSecondsRealtime(1.5f);
        }
    }
}
