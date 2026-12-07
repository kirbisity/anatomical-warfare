// Slice C8b's tripwire (part 4): the keys the AI's ported code reads that the field census never saw, each read as absent (D19). Battle
// Mode's world.battleMode and world.commanders (battlegeneral.js; AiFns.BattleModeOf, CommanderOf: keepGenerals, isCommander, keepCommanders),
// a man's own fighter.inputs and the body inputs' doctrine (doctrine.js doctrineOfInputs; DoctrineFns.FighterInputsOf,
// InputsDoctrineOf; `pod` is BodyInputs' since A6b, read by InputsPodOf), fighter.guardOf (keepGenerals' Battle Mode retinue, not reached while battleMode is absent), and
// world.standards[].lostAt (part 5: keepLeaders' `shaken`, AiFns.StandardLostAtOf; its one write throws). When the
// census gains a key, a generated field binds it (the codec's rule: [Js] key, else the field's name in lower camel case) and this fails,
// naming the stand-in to swap for the field.
using System;
using System.Collections.Generic;
using System.Reflection;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests
{
    public sealed class AiStandInTests
    {
        private static HashSet<string> KeysOf(Type type)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            FieldInfo[] fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            for (int f = 0; f < fields.Length; f++)
            {
                if (fields[f].IsDefined(typeof(NotInSnapshotAttribute), false)) continue;
                var js = (JsAttribute)fields[f].GetCustomAttribute(typeof(JsAttribute), false);
                keys.Add(js != null && js.Key != null ? js.Key : char.ToLowerInvariant(fields[f].Name[0]) + fields[f].Name.Substring(1));
            }
            return keys;
        }

        [Test]
        public void TheCensusHasNoneOfTheKeysTheAiStandsInFor()
        {
            HashSet<string> world = KeysOf(typeof(World));
            Assert.That(world, Does.Contain("standards"), "World no longer binds world.standards: point this test at the type that does");
            // (A6's census gained world.battleMode, world.commanders, world.commands and world.groupCommands, fighter.guardOf and
            // fighter.guardWay, and standard.lostAt (F5): their readers read the fields, CensusReaderFlipTests.)
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("corner"), "Fighter no longer binds world.fighters[].corner: point this test at the type that does");
            Assert.That(fighters, Does.Not.Contain("inputs"), "world.fighters[].inputs is now Fighter's: read it in DoctrineFns.FighterInputsOf (doctrine.js:158)");
            Assert.That(KeysOf(typeof(Wing)), Does.Contain("held"), "Wing no longer binds world.fighters[].wing.held: point this test at the type that does");
            Assert.That(KeysOf(typeof(Wing)), Does.Not.Contain("byOrder"), "world.fighters[].wing.byOrder is now Wing's: read it in FormationFns.WingByOrderOf (formation.js:604 moveWings)");
            Assert.That(KeysOf(typeof(Drill)), Does.Contain("advance"), "Drill no longer binds world.formations[].drill.advance: point this test at the type that does");
            Assert.That(KeysOf(typeof(Drill)), Does.Not.Contain("sidearm"), "world.formations[].drill.sidearm is now Drill's: read it in AiFns.DrillSidearmOf (ai.js:1502 drawAfterVolley) and port its rest");
            // (C8j: the tripwire turned round. The think's headcount lives in world.Engine.Ai.Headcount with ai.js:942's four keys: A6's
            // generated fields, Engine.Fields.g.cs, since C8j's temporary Engine/Headcount.cs went at A6's merge.)
            Assert.That(KeysOf(typeof(Headcount)), Is.EquivalentTo(new[] { "world", "counts", "was", "thinking" }), "engine.ai.headcount holds countHeads' literal (ai.js:942): Think.ThinkEachMan, AiFns.RecountHead and AiFns.StandingOf read these four");
            Assert.That(world, Does.Not.Contain("finalCharge"), "world.finalCharge is now World's: read it in FinalChargeFns.FinalChargeNerve (finalcharge.js:58) and port its lines 61-64");
            HashSet<string> standards = KeysOf(typeof(Standard));
            Assert.That(standards, Does.Contain("leader"), "Standard no longer binds world.standards[].leader: point this test at the type that does");
            HashSet<string> inputs = KeysOf(typeof(BodyInputs));
            Assert.That(inputs, Does.Contain("rankUnit"), "BodyInputs no longer binds inputs.rankUnit: point this test at the type that does");
            Assert.That(inputs, Does.Not.Contain("doctrine"), "inputs.doctrine is now BodyInputs': read it in DoctrineFns.InputsDoctrineOf (doctrine.js:145)");
            Assert.That(inputs, Does.Not.Contain("relentless"), "inputs.relentless is now BodyInputs' (A6b): read it in AiFns.InputsRelentlessOf (ai.js:3942 relentless)");
        }

        /// <summary>Out of Battle Mode (battleMode absent): every man may lead his side, and keepCommanders does nothing.</summary>
        [Test]
        public void OutOfBattleModeEveryManMayLeadAndKeepCommandersDoesNothing()
        {
            var world = new World();
            Assert.That(BattleGeneralFns.IsCommander(world, new Fighter { Corner = "red", Id = 3 }), Is.True);
            Assert.DoesNotThrow(() => BattleGeneralFns.KeepCommanders(world));
            Assert.That(DoctrineFns.DoctrineOfInputs(new BodyInputs()), Is.Null, "no doctrine, no pod: none");
            Assert.That(DoctrineFns.DoctrineOfInputs(null), Is.Null, "no inputs: none");
        }
    }
}
