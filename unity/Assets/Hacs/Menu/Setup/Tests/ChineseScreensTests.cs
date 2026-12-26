using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hacs.Content;
using Hacs.Game.Host;
using Hacs.Game.Tutorial;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Menu.Setup.Tests
{
    /// <summary>
    /// In Chinese no English is left on any screen (the rosters: <see cref="ChineseRosterTests"/>): the tables of words, the menus' cards, the grounds, the battles' units, men and
    /// sides, the fighter creator's lists, the face's, the moves, both tutorials, and the words written in the screens' own source.
    /// </summary>
    public class ChineseScreensTests : ChineseWords
    {
        private static GameContent Content => SetupFixture.Content;
        private static readonly Lazy<SetupDesk> Desk = new Lazy<SetupDesk>(() => SetupDesk.Over(Content));
        private static readonly Lazy<MenuCatalog> Catalog = new Lazy<MenuCatalog>(() => MenuCatalog.FromJson(SetupFixture.ReadMenuData("catalog.json")));

        [Test]
        public void TheMenusStrings()
        {
            foreach (string key in Zh.Value.Keys)
            {
                string text = Zh.Value.T(key), words = Regex.Replace(text, @"\{\w+\}|<[^>]*>|https?://\S+", "");
                if (words.Length > 0 || text.Length == 0) Shown("ui-strings", words, key + " = " + text);
            }
            NothingLeft();
        }

        [Test]
        public void TheWarsAndBattlesCards()
        {
            foreach (War war in Catalog.Value.Wars())
            {
                Pair("war " + war.Key, war.Title);
                Pair("war's years " + war.Key, war.Years);
                Pair("war's blurb " + war.Key, war.Blurb);
            }
            foreach (Battle battle in Catalog.Value.Battles.Values)
            {
                Name("battle", battle.Title);
                Name("battle's place " + battle.Key, battle.Place);
                Pair("battle's blurb " + battle.Key, battle.Blurb);
                Pair("battle's roster " + battle.Key, battle.Roster);
            }
            Name("last gate", Catalog.Value.LastGateTitle);
            foreach (Duel duel in Duels.All)
            {
                Shown("duel", duel.TitleIn(Zh.Value), duel.Title);
                Shown("duel", duel.KickerIn(Zh.Value), duel.Kicker);
                Shown("duel", duel.NoteIn(Zh.Value), duel.Note);
                Shown("duel", duel.ManIn(Zh.Value, 0), duel.Red);
                Shown("duel", duel.ManIn(Zh.Value, 1), duel.Blue);
            }
            NothingLeft();
        }

        [Test]
        public void TheGrounds_TheirWeathers_AndThePlacesOfADuel()
        {
            foreach (string map in Desk.Value.Grounds)
            {
                Name("ground " + map, Desk.Value.MapLabel(map));
                foreach (WeatherOption weather in Desk.Value.WeathersOf(map).Options) Name("weather " + map, weather.Label);
            }
            foreach (string place in VersusStage.PlaceKeys) Word("duel's place", "page.place." + place);
            SandboxSetup sandbox = SandboxSetup.Of(Content);
            foreach (string place in sandbox.Places) Word("sandbox's place", "page.place." + place);
            foreach (SandboxUnit unit in sandbox.Units) Name("sandbox's unit " + unit.Key, unit.Name);
            NothingLeft();
        }

        /// <summary>The two armies as the battle's own screen names them (the bar, the news, the end's card), in every battle of the menu.</summary>
        [Test]
        public void TheBattlesSides_AsTheBattleScreenNamesThem()
        {
            int read = 0;
            foreach (string key in Catalog.Value.Battles.Keys)
            {
                ScenarioLevel level;
                try { level = Content.Scenarios.BattleOf(key, false); }
                catch (Exception) { continue; }   // (a card with no battle of the scenarios)
                var tally = new BattleTally();
                tally.NameSides(level.Data, Content.Scenarios);
                foreach (string name in tally.Red.Concat(tally.Blue)) { Name("side " + key, name); read++; }
            }
            Assert.That(read, Is.GreaterThan(40), "the battles' sides were read");
            NothingLeft();
        }

        [Test]
        public void TheBattles_TheirUnits_SidesAndMen()
        {
            int read = 0;
            foreach (string key in Catalog.Value.Battles.Keys)
            {
                MusterSheet sheet;
                try { sheet = Desk.Value.Battle(key); }
                catch (Exception) { continue; }   // (a card with no setup of its own)
                read++;
                Name("place " + key, sheet.PlaceName);
                foreach (FormationOption formation in sheet.Formations) Name("formation", formation.Label);
                SideSaves saves = Desk.Value.SideSavesFor(sheet, () => "", _ => { });
                foreach (string corner in new[] { "red", "blue" })
                {
                    foreach (UnitOption unit in sheet.Units(corner)) Name("unit " + unit.Key, unit.Name);
                    SideBrief brief = sheet.Brief(corner);
                    Name("leader " + key, brief.Lead);
                    Name("side " + key, brief.Faction);
                    SetupSide side = SavedSetups.SetupFromCode(saves.Code(corner));
                    if (side == null) continue;
                    foreach (SetupMan man in side.Men) Name("man " + key + " " + corner, man.Inputs.TextOf("name"));
                }
            }
            Assert.That(read, Is.GreaterThan(5), "the battles were read");
            foreach (KeyValuePair<string, DataNode> army in Content.Scenarios.Armies.Members)
                if (army.Value.Has("label")) Name("army " + army.Key, Regex.Replace(army.Value["label"].Text(), @", \d{3,4}$", ""));
            NothingLeft();
        }

        [Test]
        public void EveryNameASoldierMayBeGiven()
        {
            // (the lists the battles name their rank and file from: a first part and a second)
            int lists = 0;
            void Read(string where, DataNode list)
            {
                if (list.IsObject) { foreach (KeyValuePair<string, DataNode> each in list.Members) Read(where + "." + each.Key, each.Value); return; }
                if (!list.IsArray || list.Count == 0) return;
                lists++;
                if (list[0].IsString) { for (int i = 0; i < list.Count; i++) Name(where, list[i].Text()); return; }
                if (list.Count != 2 || !list[0].IsArray) return;
                DataNode first = list[0], second = list[1];
                for (int i = 0; i < first.Count; i++) Name(where, first[i].Text() + " " + second[i % second.Count].Text());
                for (int i = 0; i < second.Count; i++) Name(where, first[i % first.Count].Text() + " " + second[i].Text());
            }
            foreach (KeyValuePair<string, DataNode> list in CastTables.Load().Tables.Members)
                if (list.Key.EndsWith("_NAMES", StringComparison.Ordinal)) Read(list.Key, list.Value);
            Assert.That(lists, Is.GreaterThan(3));
            NothingLeft();
        }

        [Test]
        public void TheFighterCreatorsLists()
        {
            VersusFighters fighters = VersusFighters.Of(Content);
            FighterCreator creator = fighters.Creator(fighters.Saves(() => "", _ => { }));
            creator.Start(7);
            void Choices(string where, List<CreatorChoice> choices) { if (choices != null) foreach (CreatorChoice choice in choices) Name(where, choice.Name); }
            // (what the screen says by CreatorWords' own table: a cloth's colour, eyes, a barding)
            string table = File.ReadAllText(Path.Combine(SetupFixture.MenuDataPath, "..", "UI", "Versus", "CreatorWords.cs"));
            void Option(string where, string key) { if (!string.IsNullOrEmpty(key) && !table.Contains("[\"opt." + key + "\"]")) _left[key] = where + ": no word in CreatorWords"; }
            void Groups(string where, List<CreatorGroup> groups, bool tiers = false)
            {
                if (groups == null) return;
                foreach (CreatorGroup group in groups)
                {
                    if (tiers) Word(where + "'s tier", "builder.tier." + group.Key); else Name(where + "'s heading", group.Name);
                    Choices(where, group.Choices);
                }
            }
            Groups("style", creator.StyleGroups());
            foreach (CreatorChoice cloth in creator.ClothColours()) Option("cloth", cloth.Name);
            foreach (string eyes in FighterCreator.EyeColours) Option("eyes", eyes);
            foreach (string tone in FighterCreator.SkinTones) Option("skin", tone);
            foreach (string beard in FighterCreator.FacialHairs) Option("facial hair", beard);
            foreach (CreatorCulture culture in creator.Cultures) Name("people", culture.Label);
            for (int i = 0; i < fighters.Fighters.Count; i++)
            {
                Name("fighter " + fighters.Fighters[i].Key, fighters.Fighters[i].Name);
                creator.UseBase(i);
                CreatorArms arms = creator.Arms;
                Choices("first weapon", arms.FirstStyles);
                Choices("second weapon", arms.Seconds);
                Choices("third weapon", arms.Thirds);
                CreatorGear gear = creator.Gear;
                Name("set", gear.SetName);
                Choices("finish", gear.Finishes);
                Choices("steel", gear.Steels);
                Choices("decoration", gear.Decors);
                Choices("headgear", gear.Headgears);
                Groups("helm", gear.Helms, true);
                Groups("arm guard", gear.ArmGuards, true);
                Groups("origin", creator.Origins());
                foreach (string hair in creator.HairStyles) Word("hair", "builder.hair." + hair);
                KitLook kit = creator.Kit;
                foreach (KitArmour armour in kit.Armours) Name("kit armour", armour.Name);
                foreach (KitArm arm in kit.Styles) Name("kit style", arm.Name);
                foreach (KitArm arm in kit.Seconds) if (arm.Key != "none") Name("kit second", arm.Name);
                Name("horse", kit.Breed);
                if (kit.Barding != "bare") Option("barding", kit.Barding);
            }
            NothingLeft();
        }

        // The photo faces' sets (the faces' manifest), as the face screen names them: "westAfrican" as "West African".
        private static readonly string[] FaceSets =
        {
            "afghan", "africanAmerican", "blackSouthAfrican", "british", "chinese", "dutch", "ethiopian", "filipino", "finnish", "french", "german", "graecoRoman", "iranian", "irish", "japanese",
            "jurchen", "korean", "mexican", "mongolian", "preColonialAndean", "puertoRican", "russian", "spanish", "swedish", "swiss", "thai", "uzbek", "westAfrican", "whiteAmerican",
        };

        [Test]
        public void TheFacesLists()
        {
            foreach (string set in FaceSets) Name("photo faces", MoveNames.Spaced(set, true));
            foreach (SculptPreset preset in FaceSculpt.Presets) Pair("ancestry", preset.Title);
            foreach (SliderGroup group in FaceEditor.SlidersByGroup())
            {
                Word("face group", "face.group." + group.Id);
                foreach (SculptSlider slider in group.Sliders) Pair("face slider", slider.Title);
            }
            foreach (MakeupLook look in FaceMakeup.Looks) Pair("makeup", look.Title);
            foreach (MakeupControl control in FaceEditor.MakeupControls) Word("makeup", "face.makeup." + control.Id);
            foreach (FaceSlider slider in CustomFace.Sliders) Pair("face slider", slider.Title);
            foreach (IReadOnlyList<FaceChoice> choices in new[] { CustomFace.SkinTones, CustomFace.HairColors, CustomFace.EyeColors, CustomFace.FacialHairs, CustomFace.HairStyles })
                foreach (FaceChoice choice in choices) Pair("face choice", choice.Title);
            NothingLeft();
        }

        [Test]
        public void EveryMovesName()
        {
            foreach (KeyValuePair<string, Hacs.Sim.MoveSpec> move in Content.T.Moves.All)
                Shown("move", MoveNames.Say(move.Key, Lang.Zh, Zh.Value), move.Key + " = " + MoveNames.Say(move.Key, Lang.En, Zh.Value));
            // (LiveScreenFx's captions of the weapon arts)
            foreach (string art in new[] { "Iai", "Knaufschlag", "Drawing cut", "Wheel cut", "Crushing blow", "Lunge", "Weapon art" }) Name("art", art);
            NothingLeft();
        }

        [Test]
        public void BothTutorials_AndTheirMistakes()
        {
            // (a key is named in bold)
            var keys = new Regex("<b>[^<]*</b>|W A S D|Tab|Shift|Space");
            void Step(string key, string title, string touch, string mouse)
            {
                Shown("tutorial " + key, title, key + " title: " + title);
                if (touch != null) Shown("tutorial " + key, keys.Replace(touch, ""), key + " touch: " + touch);
                if (mouse != null) Shown("tutorial " + key, keys.Replace(mouse, ""), key + " mouse: " + mouse);
            }
            foreach (TutorialStep step in TutorialSteps.All) Step(step.Key, step.ZhTitle, step.ZhTouch, step.ZhMouse);
            foreach (BattleStep step in BattleSteps.All) Step(step.Key, step.ZhTitle, step.ZhTouch, step.ZhMouse);
            foreach (KeyValuePair<string, BattleMistake> mistake in BattleSteps.Mistakes) Step(mistake.Key, mistake.Value.ZhTitle, mistake.Value.ZhText, null);
            NothingLeft();
        }

        // ---- the words written in the source ---------------------------------------------------------------------------------------------------------

        // A row of a table of words, or a pair made where it is used.
        private static readonly Regex Row = new Regex("(?:new Localized|\\]\\s*=)\\s*\\(\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*,\\s*\"((?:[^\"\\\\]|\\\\.)*)\"\\s*\\)");

        // Text put on a screen as it is written: an element's words assigned, or a label, button or line made with them. (HudKit.Text's first words are a class: its last are the text.)
        private static readonly Regex Bare = new Regex(
            "(?:\\.(?:text|tooltip)\\s*=\\s*|\\btext\\s*=\\s*|new Label\\(|\\bPill\\(|\\bChip\\(|\\bSay\\(|\\bNote\\(|\\bHeading\\(|HudKit\\.(?:Set\\([^;\"]*,|Text\\([^;\"]*\"[^\"]*\"\\s*,)\\s*)\\$?\"([^\"]*[A-Za-z]{3,}[^\"]*)\"");

        private static IEnumerable<string> Sources()
        {
            string root = Path.Combine(SetupFixture.MenuDataPath, "..", "..");
            foreach (string folder in new[] { "Menu/Core", "Menu/UI", "Menu/Setup", "Player", "Viewer/Showcase", "Viewer/Guides" })
                foreach (string file in Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
                {
                    string path = file.Replace('\\', '/');
                    if (!Regex.IsMatch(path, "/(Tests|PlayTests|Editor)/|/PlayerProof|/SimBench|/BigBattle|/FaceHeadShots")) yield return path;
                }
        }

        [Test]
        public void TheWordsInTheSource_StandInBothLanguages()
        {
            int rows = 0, files = 0;
            foreach (string path in Sources())
            {
                files++;
                string file = Path.GetFileName(path);
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match row in Row.Matches(lines[i]))
                    {
                        rows++;
                        string english = row.Groups[1].Value, chinese = row.Groups[2].Value;
                        // (no words in the English: a sign, or a key's cap that is the same in both)
                        if (!Regex.IsMatch(Regex.Replace(english, @"\{[^}]*\}", ""), "[A-Za-z]{2,}") || english == chinese && Regex.IsMatch(english, "^[A-Z0-9 +]+$")) continue;
                        Shown(file + ":" + (i + 1), Regex.Replace(Regex.Replace(chinese, @"\\u([0-9A-Fa-f]{4})", u => ((char)Convert.ToInt32(u.Groups[1].Value, 16)).ToString()), @"\{[^}]*\}|\\[nrt]|<[^>]*>", ""), english);
                    }
                    string code = lines[i].TrimStart();
                    if (code.StartsWith("//", StringComparison.Ordinal) || code.StartsWith("Debug.", StringComparison.Ordinal)) continue;
                    foreach (Match bare in Bare.Matches(lines[i]))
                    {
                        string text = bare.Groups[1].Value;
                        if (Regex.IsMatch(text, "^[a-z][A-Za-z0-9._\\-]*$")) continue;   // (a word's key, a class or an element's name)
                        Shown(file + ":" + (i + 1) + " written bare", Regex.Replace(text, @"\{[^}]*\}|<[^>]*>", ""), text);
                    }
                }
            }
            Assert.That(files, Is.GreaterThan(80), "the sources were read");
            Assert.That(rows, Is.GreaterThan(300), "the tables were read");
            NothingLeft();
        }
    }
}
