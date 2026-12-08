// src/sim.js:80 (slice C9m): createSim's call of physics.js createWorld, `createWorld(setup.entries, { seed, arena, rules, formation, place,
// climate, general })`, made on the engine's createWorld (Engine/Sim.cs CreateWorld) with what createWorld reads of the content by import
// (Content/WorldContent.cs: PLACE_ENV's lie, armycost.js kitLevel) and a fresh process's engine state and memos. SimSetup.CreateSim takes it as
// its createWorld.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game
{
    public static class SimWorld
    {
        /// <summary>
        /// `createWorld(call.entries, { seed, arena, rules, formation, place, climate, general })` under <paramref name="t"/>, the content's lie
        /// and kit level given (<paramref name="content"/>). Not ported: a level's `formation` (formation.js orders; the levels, after the
        /// flagship duels), which is thrown (NotPortedException).
        /// </summary>
        public static World CreateWorld(Tables t, WorldCall call, WorldContent content)
        {
            var entries = new List<WorldEntry>(call.Entries.Count);
            for (int i = 0; i < call.Entries.Count; i++) entries.Add(new WorldEntry { Inputs = call.Entries[i].Inputs, Corner = call.Entries[i].Corner });
            if (call.Formation != null) throw new NotPortedException("sim.js:80 createWorld's `formation` (a level's: WorldCall.Formation is untyped until the levels are ported)");
            var options = new WorldOptions
            {
                // (`seed = 1` where the setup holds none, taken `>>> 0`.)
                Seed = Js.ToUint32(call.Seed ?? 1),
                Arena = call.Arena,
                Rules = call.Rules,
                Place = call.Place,
                Climate = call.Climate,
                General = call.General == null ? null : new WorldGeneral { Corner = call.General.Corner, Index = call.General.Index },
            };
            return global::Hacs.Sim.Engine.Sim.CreateWorld(t, entries, content.Given(options));
        }
    }
}
