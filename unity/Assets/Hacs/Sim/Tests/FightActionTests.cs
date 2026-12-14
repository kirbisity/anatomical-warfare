using System;
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Game.Control;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice U-ACTIONS: the fight's controls as named actions (FightKeys) and the parts that can be aimed at (FightParts). The key table is held
    /// against what the pad itself lists (HostPad.KeyMapJson: the attack keys and the other keys the page answers) and its constants (HostSpec).
    /// </summary>
    public class FightActionTests
    {
        private static readonly Tables T = HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly AiData Ai = AiData.Load(name => SimFiles.Read("Data", name));
        private static readonly ControlPlay Play = ControlPlay.Load(name => SimFiles.Read("Data", name), Ai);

        private static DataNode KeyMap => Data.ParseJson(HostPad.KeyMapJson(Play.C, T), "keyMap");

        [Test]
        public void EveryKeyThePadListsMapsToAnAction()
        {
            DataNode map = KeyMap;
            int seen = 0;
            foreach (DataNode a in map["attacks"].Items)
            {
                string key = a["key"].Text();
                Assert.That(FightKeys.ActionOf(key), Is.Not.EqualTo(FightAction.None), "attack key " + key);
                seen++;
            }
            foreach (DataNode o in map["others"].Items)
            {
                // ("w a s d" is four keys, " " the space bar's one)
                foreach (string key in o["key"].Text() == " " ? new[] { " " } : o["key"].Text().Split(' '))
                {
                    Assert.That(FightKeys.ActionOf(key), Is.Not.EqualTo(FightAction.None), "other key " + key + " (" + o["what"].Text() + ")");
                    seen++;
                }
            }
            Assert.That(seen, Is.GreaterThan(20));
        }

        [Test]
        public void TheOtherKeysActionsAreTheOnesTheirWordsSay()
        {
            var expect = new Dictionary<string, FightAction>
            {
                ["move"] = FightAction.MoveForward, ["run"] = FightAction.Run, ["guard"] = FightAction.Guard, ["lock"] = FightAction.LockOn,
                ["stepOut"] = FightAction.StepOut, ["jump"] = FightAction.Jump, ["crawl"] = FightAction.Crawl, ["action"] = FightAction.ContextAction,
                ["art"] = FightAction.WeaponArt, ["swap"] = FightAction.SwapSidearm, ["walk"] = FightAction.WalkMode,
            };
            foreach (DataNode o in KeyMap["others"].Items)
            {
                string what = o["what"].Text();
                Assert.That(expect.ContainsKey(what), Is.True, "an 'others' entry the table does not know: " + what);
                string first = o["key"].Text() == " " ? " " : o["key"].Text().Split(' ')[0];
                Assert.That(FightKeys.ActionOf(first), Is.EqualTo(expect[what]), what);
            }
        }

        [Test]
        public void TheStickKeysAndTheirArrowAliasesAreTheFourDirections()
        {
            Assert.That(FightKeys.ActionOf("w"), Is.EqualTo(FightAction.MoveForward));
            Assert.That(FightKeys.ActionOf("arrowup"), Is.EqualTo(FightAction.MoveForward));
            Assert.That(FightKeys.ActionOf("a"), Is.EqualTo(FightAction.MoveLeft));
            Assert.That(FightKeys.ActionOf("arrowleft"), Is.EqualTo(FightAction.MoveLeft));
            Assert.That(FightKeys.ActionOf("s"), Is.EqualTo(FightAction.MoveBack));
            Assert.That(FightKeys.ActionOf("arrowdown"), Is.EqualTo(FightAction.MoveBack));
            Assert.That(FightKeys.ActionOf("d"), Is.EqualTo(FightAction.MoveRight));
            Assert.That(FightKeys.ActionOf("arrowright"), Is.EqualTo(FightAction.MoveRight));
            // every key the page moves by (control.js MOVE_KEYS) is a direction
            foreach (string key in Play.C.MoveKeys.Keys) Assert.That(FightKeys.IsMove(FightKeys.ActionOf(key)), Is.True, key);
        }

        [Test]
        public void EveryAttackKeyNamesItsMove()
        {
            // (the table's names are the page's moves: KeyMove's, through the keymap's own listing)
            foreach (DataNode a in KeyMap["attacks"].Items)
            {
                string move = a["move"].Text();
                string name = Enum.GetName(typeof(FightAction), FightKeys.ActionOf(a["key"].Text()));
                bool same = string.Equals(move, name, StringComparison.OrdinalIgnoreCase) || (move == "rHook" && name == "RearHook");
                Assert.That(same, Is.True, a["key"].Text() + ": " + move + " vs " + name);
            }
        }

        [Test]
        public void TheCommandersKeysMapToTheirActions()
        {
            Assert.That(FightKeys.ActionOf(HostSpec.FireOrderKey), Is.EqualTo(FightAction.FireOrder));
            Assert.That(FightKeys.ActionOf(HostSpec.FinalChargeKey), Is.EqualTo(FightAction.FinalCharge));
            for (int i = 0; i < HostSpec.CommandOrderCount; i++) Assert.That(FightKeys.ActionOf(HostSpec.CommandOrderKey(i)), Is.EqualTo(FightAction.OrderSide), HostSpec.CommandOrderKey(i));
            Assert.That(FightKeys.ActionOf("["), Is.EqualTo(FightAction.GroupPrevious));
            Assert.That(FightKeys.ActionOf("]"), Is.EqualTo(FightAction.GroupNext));
            Assert.That(FightKeys.ActionOf("g"), Is.EqualTo(FightAction.FormationMenu));
        }

        [Test]
        public void KeysTheFightDoesNotAnswerAreNone()
        {
            foreach (string key in new[] { "!", "<", "r2", "", "escape", "enter", null }) Assert.That(FightKeys.ActionOf(key), Is.EqualTo(FightAction.None), key);
        }

        [Test]
        public void EveryActionHasAKeyAndTheKeyGivesItBackUnlessTheFightAnswersThatKeyFirst()
        {
            var shadowed = new List<FightAction>();
            foreach (FightAction action in FightKeys.All)
            {
                string key = FightKeys.KeyOf(action);
                Assert.That(key, Is.Not.Null.And.Not.Empty, Enum.GetName(typeof(FightAction), action));
                if (FightKeys.IsShadowed(action)) shadowed.Add(action);
                else Assert.That(FightKeys.ActionOf(key), Is.EqualTo(action), Enum.GetName(typeof(FightAction), action));
            }
            // what the page's keydown answers first takes these keys: the aim, the hook, lean back and check have none that works (a finding, kept here)
            Assert.That(shadowed, Is.EquivalentTo(new[] { FightAction.Hook, FightAction.LeanBack, FightAction.Check, FightAction.AimToggle }));
        }

        [Test]
        public void EveryKeyInTheTableIsUniqueAndMapsToAnAction()
        {
            var seen = new HashSet<string>();
            foreach (string key in FightKeys.Keys)
            {
                Assert.That(seen.Add(key), Is.True, "twice: " + key);
                Assert.That(FightKeys.ActionOf(key), Is.Not.EqualTo(FightAction.None), key);
            }
        }

        [Test]
        public void TheScriptedSessionsKeysAreAllActions()
        {
            // (LiveKeyScript.KnightCloses: the keys of live-check's scripted bout)
            foreach (string key in new[] { "w", "tab", "t", "j", "k", "u", "e", "shift", "l", "a", "m" }) Assert.That(FightKeys.ActionOf(key), Is.Not.EqualTo(FightAction.None), key);
        }

        [Test]
        public void TheStickShieldAndRunAreHeldTheOthersTapped()
        {
            foreach (FightAction held in new[] { FightAction.MoveForward, FightAction.MoveLeft, FightAction.MoveBack, FightAction.MoveRight, FightAction.Run, FightAction.Guard })
                Assert.That(FightKeys.IsHeld(held), Is.True, Enum.GetName(typeof(FightAction), held));
            foreach (FightAction tapped in new[] { FightAction.Jab, FightAction.LockOn, FightAction.Jump, FightAction.StepOut })
                Assert.That(FightKeys.IsHeld(tapped), Is.False, Enum.GetName(typeof(FightAction), tapped));
        }

        [Test]
        public void ThePartsAreNonEmptyUniqueAndTheOnesTheSwingTakes()
        {
            Assert.That(FightParts.All, Is.Not.Empty);
            Assert.That(FightParts.All, Is.Unique);
            foreach (string part in FightParts.All)
            {
                Assert.That(part, Is.Not.Empty);
                Assert.That(FightParts.Has(part), Is.True, part);
                Assert.That(FightParts.WordKey(part), Is.EqualTo("part." + part));
            }
            // the zones the pad aims a swing at are parts, and moves have each of them (the finer zones, throat or blade, are the moves' own: no aim picks them)
            var zones = new HashSet<string>();
            foreach (KeyValuePair<string, MoveSpec> m in T.Moves.All) if (m.Value.Zones != null) foreach (string z in m.Value.Zones) zones.Add(z);
            foreach (string part in FightParts.All) Assert.That(zones, Does.Contain(part), part);
        }
    }
}
