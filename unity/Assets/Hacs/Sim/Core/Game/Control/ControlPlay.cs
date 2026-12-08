// What player control carries besides the orders (slice B1b): its tables (control.js CONTROL and the rest, runsteer.js RUN_STEER,
// weaponarts.js ARTS), the AI's (ai.js AI, finisher.js FINISHER, which control.js reads), and the keys control.js lays on a fighter that the
// engine's Fighter has no field for (ControlFighterKeys, a man's own, by his id). The host keeps one beside the orders for a bout (sim.js's
// page keeps the orders; the fighters keep the rest in the source), so a bout's played state is the world, the orders and this.
using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.AI;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Control
{
    public sealed class ControlPlay
    {
        public readonly ControlTables C;
        public readonly RunSteerTable RunSteer;
        public readonly ArtsTable Arts;
        public readonly AiData Ai;
        private readonly Dictionary<double, ControlFighterKeys> _men = new Dictionary<double, ControlFighterKeys>();

        public ControlPlay(ControlTables c, RunSteerTable runSteer, ArtsTable arts, AiData ai)
        {
            C = c;
            RunSteer = runSteer;
            Arts = arts;
            Ai = ai;
        }

        /// <summary>Player control's tables from Sim/Data (control.json; RUN_STEER and ARTS are their generated files' own) and the AI's.</summary>
        public static ControlPlay Load(Func<string, string> readData, AiData ai) =>
            new ControlPlay(ControlTables.Load(readData), RunSteerTables.Load(readData).RunSteer, WeaponArtsTables.Load(readData).Arts, ai);

        /// <summary>A fresh bout's: the same tables, no man's keys yet.</summary>
        public ControlPlay Fresh() => new ControlPlay(C, RunSteer, Arts, Ai);

        /// <summary>The control keys of this man (made empty, as undefined keys read, the first time).</summary>
        public ControlFighterKeys Keys(Fighter fighter)
        {
            if (!_men.TryGetValue(fighter.Id, out ControlFighterKeys keys))
            {
                keys = new ControlFighterKeys();
                _men[fighter.Id] = keys;
            }
            return keys;
        }
    }
}
