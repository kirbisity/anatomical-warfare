// Slice C8b's tripwire (part 4): the keys the AI's ported code reads that the field census never saw, each read as absent (D19). Battle
// Mode's world.battleMode and world.commanders (battlegeneral.js; AiFns.BattleModeOf, CommanderOf: keepGenerals, isCommander, keepCommanders),
// a man's own fighter.inputs and the body inputs' doctrine and pod (doctrine.js doctrineOfInputs; DoctrineFns.FighterInputsOf,
// InputsDoctrineOf, InputsPodOf), fighter.guardOf (keepGenerals' Battle Mode retinue, not reached while battleMode is absent), and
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
            Assert.That(world, Does.Not.Contain("battleMode"), "world.battleMode is now World's: read it in AiFns.BattleModeOf (battlegeneral.js, ai.js:1247) and drop this key here");
            Assert.That(world, Does.Not.Contain("commanders"), "world.commanders is now World's: read it in AiFns.CommanderOf, write it in BattleGeneralFns.Demote and port keepCommanders' Battle Mode branch");
            Assert.That(world, Does.Not.Contain("commands"), "world.commands is now World's: read it in CommandFns.CommandsOf (command.js:963 commandOf, keepOrders, ai.js:1468 generalCharging)");
            Assert.That(world, Does.Not.Contain("groupCommands"), "world.groupCommands is now World's: read it in CommandFns.GroupCommandsOf (command.js:963, keepOrders; formation.js:604 moveWings)");
            HashSet<string> fighters = KeysOf(typeof(Fighter));
            Assert.That(fighters, Does.Contain("corner"), "Fighter no longer binds world.fighters[].corner: point this test at the type that does");
            Assert.That(fighters, Does.Not.Contain("inputs"), "world.fighters[].inputs is now Fighter's: read it in DoctrineFns.FighterInputsOf (doctrine.js:158)");
            Assert.That(fighters, Does.Not.Contain("guardOf"), "world.fighters[].guardOf is now Fighter's: port keepGenerals' Battle Mode retinue (ai.js:1291) and keepCommanders', and read it in AiFns.GuardOfOf (ai.js:1420 keepByGeneral)");
            Assert.That(fighters, Does.Not.Contain("guardWay"), "world.fighters[].guardWay is now Fighter's: read and write it in AiFns.KeepByGeneral (ai.js:1415), dropping AiFns.GuardWayOf");
            Assert.That(KeysOf(typeof(Wing)), Does.Contain("held"), "Wing no longer binds world.fighters[].wing.held: point this test at the type that does");
            Assert.That(KeysOf(typeof(Wing)), Does.Not.Contain("byOrder"), "world.fighters[].wing.byOrder is now Wing's: read it in FormationFns.WingByOrderOf (formation.js:604 moveWings)");
            Assert.That(KeysOf(typeof(Drill)), Does.Contain("advance"), "Drill no longer binds world.formations[].drill.advance: point this test at the type that does");
            Assert.That(KeysOf(typeof(Drill)), Does.Not.Contain("sidearm"), "world.formations[].drill.sidearm is now Drill's: read it in AiFns.DrillSidearmOf (ai.js:1502 drawAfterVolley) and port its rest");
            // (C8j: the tripwire turned round. The think's headcount lives in world.Engine.Ai.Headcount with ai.js:942's four keys: A6's
            // generated fields, declared in the temporary Engine/Headcount.cs until A6 merges.)
            Assert.That(KeysOf(typeof(Headcount)), Is.EquivalentTo(new[] { "world", "counts", "was", "thinking" }), "engine.ai.headcount holds countHeads' literal (ai.js:942): Think.ThinkEachMan, AiFns.RecountHead and AiFns.StandingOf read these four");
            Assert.That(world, Does.Not.Contain("finalCharge"), "world.finalCharge is now World's: read it in FinalChargeFns.FinalChargeNerve (finalcharge.js:58) and port its lines 61-64");
            HashSet<string> standards = KeysOf(typeof(Standard));
            Assert.That(standards, Does.Contain("leader"), "Standard no longer binds world.standards[].leader: point this test at the type that does");
            Assert.That(standards, Does.Not.Contain("lostAt"), "world.standards[].lostAt is now Standard's: read it in AiFns.StandardLostAtOf and write it in AiFns.KeepLeaders (ai.js:1174, :1189)");
            HashSet<string> inputs = KeysOf(typeof(BodyInputs));
            Assert.That(inputs, Does.Contain("rankUnit"), "BodyInputs no longer binds inputs.rankUnit: point this test at the type that does");
            Assert.That(inputs, Does.Not.Contain("doctrine"), "inputs.doctrine is now BodyInputs': read it in DoctrineFns.InputsDoctrineOf (doctrine.js:145)");
            Assert.That(inputs, Does.Not.Contain("pod"), "inputs.pod is now BodyInputs': read it in DoctrineFns.InputsPodOf (doctrine.js:145)");
            Assert.That(inputs, Does.Not.Contain("relentless"), "inputs.relentless is now BodyInputs' (A6b): read it in AiFns.InputsRelentlessOf (ai.js:3942 relentless)");
        }

        /// <summary>Out of Battle Mode (battleMode absent): every man may lead his side, and keepCommanders does nothing.</summary>
        [Test]
        public void OutOfBattleModeEveryManMayLeadAndKeepCommandersDoesNothing()
        {
            var world = new World();
            Assert.That(BattleGeneralFns.IsCommander(world, new Fighter { Corner = "red", Id = 3 }), Is.True);
            Assert.DoesNotThrow(() => BattleGeneralFns.KeepCommanders(world));
            Assert.Throws<NotPortedException>(() => BattleGeneralFns.Demote(world, "red"), "demote writes world.commanders: no field");
            Assert.That(DoctrineFns.DoctrineOfInputs(new BodyInputs()), Is.Null, "no doctrine, no pod: none");
            Assert.That(DoctrineFns.DoctrineOfInputs(null), Is.Null, "no inputs: none");
        }
    }
}
