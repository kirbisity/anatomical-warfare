using System;
using Hacs.Game;
using Hacs.Game.Host;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Tests
{
    /// <summary>
    /// Slice B5r: a recorded session's world 0 by C#'s own createSim, as livesim.mjs boutOf makes it from the session's start: a flagship duel
    /// (`fight`: FlagshipDuels.Create, NAMED) or a band (`setup`, the plain data createSim takes: Game/Host/LiveSetup.cs reads it and makes its
    /// world, as LiveHost's start does since B5s, Battle Mode's generals by Game/SimGenerals.cs).
    /// </summary>
    internal static class SessionWorlds
    {
        /// <summary>The session's world 0 from its <paramref name="start"/> (a `fight` or a `setup`).</summary>
        internal static World Of(DataNode start, Tables t, AiData ai, Func<string, string> readData)
        {
            if (start.Has("fight")) return FlagshipDuels.Create(t, readData, start["fight"].Text(), start["seed"].Number());
            return LiveSetup.CreateSim(LiveSetup.Read(start["setup"], start.Has("seed") ? start["seed"] : null), t, ai, readData);
        }
    }
}
