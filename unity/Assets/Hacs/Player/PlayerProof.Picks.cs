using System;
using System.Collections;
using System.Collections.Generic;
using Hacs.Menu;
using Hacs.Menu.Setup;
using Hacs.Menu.UI;
using Hacs.Viewer;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Player
{
    /// <summary>
    /// <c>-hacsWalk picks</c> (or <c>picks-zh</c>): every two-step picker opened, a still of each, nothing in it out of the screen or under a finger's size; then the setup's
    /// fighter editor on one man, several and a unit, its change kept through Restart and Setup. With -screen-width/-height a phone's (844 390 with -hacsTouch -hacsPhone), a phone's layout.
    /// </summary>
    public sealed partial class PlayerProof
    {
        private IEnumerator WalkPicks(bool chinese)
        {
            if (chinese) { yield return Step("Chinese chosen", ChooseLang(true), null); yield return Home(); }
            foreach ((HomeAction action, string key) in new[] { (HomeAction.Units, "units"), (HomeAction.Armour, "armour"), (HomeAction.Weapons, "weapons") })
            {
                yield return Step(key + " by group", Both(RosterOpen(action), RosterGroups()), "01-roster-" + key);
                yield return Home();
            }
            yield return Step("sandbox: add a unit", Both(Wrap(Open(HomeAction.Sandbox), () => MenuRoot.Q("sandbox") != null, "the sandbox"), OpenPick("add-red", "02-sandbox-units", true)), "03-sandbox-after");
            yield return Home();
            yield return Step("Deadliest Warrior opens", Wrap(Open(HomeAction.Versus), () => Versus != null, "the versus screen"), null);
            yield return Step("the corner's armour", OpenIf("armour-pick", "04-versus-armour"), null);
            yield return Step("the creator opens", PressNamed("create-fighter", Versus), null);
            yield return Step("creator: a unit to copy", OpenPick("browse-units", "05-creator-units", false), null);
            yield return Step("creator: the ways to fight", PressNamed("creator-dot-style", Creator), "06-creator-style");
            yield return Step("creator: his weapons", Both(PressNamed("creator-dot-arms", Creator), OpenIf("first-weapon", "07-creator-weapons")), "07-creator-arms");
            yield return Step("creator: his gear", PressNamed("creator-dot-gear", Creator), "08-creator-gear");
            foreach (string slot in new[] { "browse-armour", "gear-helm", "gear-arms" }) yield return Step("creator: " + slot, OpenIf(slot, "09-" + slot), null);
            yield return Step("creator: his origin", Both(PressNamed("creator-dot-look", Creator), OpenIf("look-origin", "10-creator-origin")), null);
            yield return Home();
            yield return Step("the custom battle's setup", ToCustomSetup(), "11-setup-units");
            yield return Step("one man taken up", EditOne(), "13-edited-one");
            yield return Step("several men taken up by a box", EditSeveral(), "14-edited-several");
            yield return Step("a whole unit taken up, and put back", EditUnit(), "15-edited-unit");
            yield return Step("the battle is fought with them", FightEdited(), "16-battle");
            yield return Step("fought again from the pause: the same men", RestartEdited(), "17-restarted");
            yield return Step("left, and the last custom battle opened again: still as edited", ReopenEdited(), "18-reopened");
            yield return Home();
            if (chinese) yield return Step("English again", ChooseLang(false), null);
        }

        private static IEnumerator Both(IEnumerator first, IEnumerator then) { yield return first; yield return then; }

        private static VisualElement PickOpen => MenuRoot.Q("pick-sheet");

        private IEnumerator OpenIf(string field, string still)
        {
            if (Named(field, MenuRoot) == null) { Note("few enough to be side by side: no " + field); yield break; }
            yield return OpenPick(field, still, false);
        }

        // The field pressed: the picker up on what is chosen, every group opened and measured, then closed (or its last entry taken).
        private IEnumerator OpenPick(string field, string still, bool take)
        {
            yield return PressNamed(field, MenuRoot);
            Expect(PickOpen != null, field + " opened no picker");
            yield return null;
            yield return Shot(_walkPath + "-" + still);
            var groups = PickOpen.Q("pick-groups").Query<Button>().ToList();
            Expect(groups.Count > 0, "no group");
            int most = 0;
            foreach (Button group in groups)
            {
                yield return Press(group, group.name);
                InsidePick();
                most = Math.Max(most, PickOpen.Q("pick-entries").Query<Button>().ToList().Count);
            }
            Note(field + ": " + groups.Count + " groups, at most " + most + " entries at once");
            Expect(most <= PickRule.Most, "too many entries at once: " + most);
            yield return Shot(_walkPath + "-" + still + "-last");
            if (take) { yield return Press(PickOpen.Q("pick-entries").Q<Button>(), "an entry"); Expect(PickOpen == null, "the picker stayed up"); }
            else yield return PressNamed("pick-close", PickOpen);
        }

        // An entry other than the one worn, taken.
        private IEnumerator PickOther(string field, VisualElement within)
        {
            yield return PressNamed(field, within);
            Expect(PickOpen != null, field + " opened no picker");
            Button other = null;
            foreach (Button b in PickOpen.Q("pick-entries").Query<Button>().ToList()) if (!b.ClassListContains(PadMarks.On)) other = b;
            yield return Press(other, "another entry");
            Expect(PickOpen == null, "the picker stayed up");
        }

        private static void InsidePick()
        {
            Rect whole = MenuRoot.worldBound;
            foreach (Button b in PickOpen.Query<Button>().ToList())
            {
                Rect r = b.worldBound;
                if (r.width <= 0f || !Shown(b)) continue;
                Expect(r.xMin >= whole.xMin - 1f && r.xMax <= whole.xMax + 1f, b.name + " runs off the side: " + r);
                if (b.name != "pick-close") Expect(r.height >= 43f, b.name + " is " + r.height.ToString("F0") + " px high, under a finger's 44");
            }
        }

        private IEnumerator ToCustomSetup()
        {
            yield return OpenLevels();
            yield return Wrap(PressNamed("custom", MenuRoot), () => MenuRoot.Q("custom-picker") != null, "the picker");
            yield return Wrap(PressText(Words.T("battle.placing"), MenuRoot), () => MenuRoot.Q<FloorView>() != null, "the placing map");
            yield return new WaitForSecondsRealtime(0.5f);
            Rect seen = MenuRoot.Q<ScrollView>("setup-panel").contentViewport.worldBound;
            int rows = 0;
            foreach (VisualElement card in MenuRoot.Q("pick-entries").Children()) if (card.worldBound.yMin >= seen.yMin - 1f && card.worldBound.yMax <= seen.yMax + 1f) rows++;
            Note(rows + " unit rows seen whole");
            // (a phone on its side has 390 px for all of it, and a row a finger can press is 44: two whole rows and the head of a third, which says there is more; a PC or a tablet shows three)
            int least = Breakpoints.VeryShort(MenuRoot.layout.width, MenuRoot.layout.height) ? 2 : 3;
            Expect(rows >= least, "only " + rows + " unit rows seen whole, " + least + " wanted here");
        }

        private static VisualElement SetupEditor => MenuRoot.Q("creator");

        // The editor up: every tab opened, a taller man asked for and another helm, then Apply.
        private IEnumerator Change(float height, string still)
        {
            Expect(SetupEditor != null && Shown(SetupEditor), "the editor is not up");
            Note("'" + Text("creator-step", SetupEditor) + "'");
            foreach (string tab in new[] { "gear", "arms", "style", "body", "eating", "training", "who", "look", "hair" })
            {
                yield return PressNamed("creator-dot-" + tab, SetupEditor);
                if (still != null) yield return Shot(_walkPath + "-" + still + "-" + tab);
            }
            yield return PressNamed("creator-dot-gear", SetupEditor);
            yield return PickOther("gear-helm", SetupEditor);
            yield return PressNamed("creator-dot-body", SetupEditor);
            SetupEditor.Q<Slider>("height").value = height;
            yield return null;
            yield return PressNamed("creator-next", SetupEditor);
            Expect(!Shown(SetupEditor), "the editor stayed up after Apply");
        }

        private IEnumerator EditOne()
        {
            FloorView floor = Floor;
            MusterSheet sheet = SheetOf(floor);
            PlacedMan man = sheet.Men("red")[0];
            yield return Drag(floor, FloorPoint(floor, man.X, man.Z), FloorPoint(floor, man.X, man.Z));
            Expect(floor.Picked.HasValue && floor.Picked.Value.Corner == "red", "no man picked by the tap");
            int at = floor.Picked.Value.Index;
            string unit = sheet.Men("red")[at].Unit;
            yield return PressNamed("edit-him", MenuRoot);
            yield return Change(205f, "12-editor");
            Expect(sheet.IsRebuilt("red", unit, new[] { at }), "the man is as he was");
        }

        private IEnumerator EditSeveral()
        {
            FloorView floor = Floor;
            MusterSheet sheet = SheetOf(floor);
            yield return PressNamed("choose-men", MenuRoot);
            SideZone zone = sheet.Zone("red");
            yield return Drag(floor, FloorPoint(floor, zone.MinX, zone.MinZ), FloorPoint(floor, zone.MaxX, zone.MaxZ));
            IReadOnlyList<int> chosen = floor.Chosen;
            Expect(chosen.Count == sheet.Count("red"), "the box chose " + chosen.Count + " of " + sheet.Count("red"));
            yield return Shot(_walkPath + "-14-chosen");
            yield return PressNamed("edit-chosen", MenuRoot);
            yield return Change(152f, null);
            foreach (int i in chosen) Expect(sheet.IsRebuilt("red", sheet.Men("red")[i].Unit, new[] { i }), "man " + i + " is as he was");
            Note(chosen.Count + " men changed together");
        }

        private IEnumerator EditUnit()
        {
            FloorView floor = Floor;
            MusterSheet sheet = SheetOf(floor);
            string unit = floor.Unit;
            yield return PressEditUnit();
            yield return Change(205f, null);
            Expect(sheet.IsRebuilt("red", unit), unit + " is as it was");
            yield return PressEditUnit();
            yield return Shot(_walkPath + "-15-original-offered");
            yield return PressNamed("creator-original", SetupEditor);
            Expect(!sheet.IsRebuilt("red", unit), unit + " was not put back");
        }

        // The unit's own button; where the panel is too low to show it beside the list (a phone on its side), the one Edit button, which says the unit once no man is picked or chosen.
        private IEnumerator PressEditUnit()
        {
            FloorView floor = Floor;
            if (floor.Choosing) yield return PressNamed("choose-men", MenuRoot);
            Expect(floor.Chosen.Count == 0 && !floor.Picked.HasValue, floor.Chosen.Count + " men are still chosen: Edit would be theirs");
            Button edit = Named("edit-unit", MenuRoot);
            if (edit == null)
            {
                edit = Named("edit-chosen", MenuRoot);
                Expect(edit != null && edit.text == SetupWords.Of(Words, "editTool"), "the Edit button says '" + edit?.text + "' with nobody chosen");
                Note("by '" + edit.text + "'");
            }
            yield return Press(edit, "edit the unit");
        }

        /// <summary>How tall the red side's men stand in the battle shown (m), in order.</summary>
        private static float[] RedHeights()
        {
            var shown = LiveGameFlow.Running?.Watch?.Shown;
            Expect(shown != null, "no battle is shown");
            var heights = new List<float>();
            for (int i = 0; i < shown.FighterCount; i++) if (shown.Fighter(i).Corner == 0 && shown.Fighter(i).Body != null) heights.Add((float)shown.Fighter(i).Body.HeightM);
            return heights.ToArray();
        }

        private float[] _edited;

        /// <summary>The heights the setup has for the red side's men (m), each man's own as he stands on the map now.</summary>
        private static List<float> AskedHeights(MusterSheet sheet)
        {
            var asked = new List<float>();
            for (int i = 0; i < sheet.Men("red").Count; i++) asked.Add((float)sheet.BuildOf("red", sheet.Men("red")[i].Unit, new[] { i }).Saved.Inputs.Get("heightCm").Num / 100f);
            return asked;
        }

        // The battle's red men are those of the map, each of his asked height (a body's frame is RigStature of the height its man is given; the battle adds a bearer or guard of its own).
        private void Arrived(List<float> asked)
        {
            _edited = RedHeights();
            var left = new List<float>(_edited);
            foreach (float height in asked)
            {
                int at = left.FindIndex(h => Mathf.Abs(h / (float)Hacs.Sim.Body.Bodies.RigStature - height) < 0.003f);
                Expect(at >= 0, "no red man in the battle is the " + height.ToString("F2") + " m asked for; they are " + string.Join(" ", Array.ConvertAll(_edited, h => (h / (float)Hacs.Sim.Body.Bodies.RigStature).ToString("F2"))));
                left.RemoveAt(at);
            }
            Note(asked.Count + " men each of his asked height, the tallest " + Mathf.Max(asked.ToArray()).ToString("F2") + " m, the shortest " + Mathf.Min(asked.ToArray()).ToString("F2") + "; " + left.Count + " more the battle's own");
        }

        private IEnumerator RestartEdited()
        {
            LiveWatch live = LiveGameFlow.Running.Watch;
            int seed = live.Seed;
            yield return PressNamed("hud-restart");
            yield return Until(() => live.Seed != seed && live.Shown != null && live.Shown.FighterCount > 0, 120, "a new bout");
            yield return new WaitForSecondsRealtime(3f);
            SameMen(RedHeights());
        }

        private void SameMen(float[] now)
        {
            Expect(now.Length == _edited.Length, now.Length + " red men, " + _edited.Length + " before");
            for (int i = 0; i < now.Length; i++) Expect(Mathf.Abs(now[i] - _edited[i]) < 0.001f, "man " + i + " stands " + now[i].ToString("F2") + " m, " + _edited[i].ToString("F2") + " before");
            Note(now.Length + " men as they were");
        }

        // (what a later visit, or the game opened another day, goes by: the battle as it is kept in the settings' store)
        private IEnumerator ReopenEdited()
        {
            yield return MenuFromBattle();
            yield return OpenLevels();
            yield return Wrap(PressNamed("custom", MenuRoot), () => MenuRoot.Q("custom-picker") != null, "the picker");
            yield return Wrap(PressNamed("last-custom", MenuRoot), () => MenuRoot.Q<FloorView>() != null, "the placing map");
            MusterSheet sheet = SheetOf(Floor);
            int built = 0;
            for (int i = 0; i < sheet.Men("red").Count; i++) if (sheet.IsRebuilt("red", sheet.Men("red")[i].Unit, new[] { i })) built++;
            Note(built + " of " + sheet.Count("red") + " men as edited");
            Expect(built > 0, "no man is as he was edited");
        }

        private IEnumerator FightEdited()
        {
            string file = SheetOf(Floor).Save();
            List<float> asked = AskedHeights(SheetOf(Floor));
            Expect(file.Contains("\"build\""), "the battle's file holds no change");
            yield return PressText(SetupWords.Of(Words, "fight"), MenuRoot);
            GameSession session = GameSession.Current;
            yield return Until(() => (session = GameSession.Current) != null && session.Phase == GamePhase.Playing, 600, "the battle");
            yield return new WaitForSecondsRealtime(3f);
            Arrived(asked);
        }
    }
}
