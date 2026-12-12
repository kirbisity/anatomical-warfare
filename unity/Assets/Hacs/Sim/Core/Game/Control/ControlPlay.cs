// What player control carries besides the orders (slice B1b): its tables (control.js CONTROL and the rest, runsteer.js RUN_STEER,
// weaponarts.js ARTS) and the AI's (ai.js AI, finisher.js FINISHER, which control.js reads). The keys control.js lays on a fighter are
// Fighter's fields (the census' since B1b-2), so a bout's played state is the world and the orders; this holds no state of a bout. B-CEN: the
// step's own measure besides (detailload.js, Content's DetailLoadModel over its constant tables: sim.js:204 thinkStep's share of a big battle).
using System;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.AI;

namespace Hacs.Game.Control
{
    public sealed class ControlPlay
    {
        public readonly ControlTables C;
        public readonly RunSteerTable RunSteer;
        public readonly ArtsTable Arts;
        public readonly AiData Ai;

        /// <summary>detailload.js over its tables (constants: DetailLoadTables): a big battle's detail share, step by step (SimStep.ThinkStep).</summary>
        public readonly DetailLoadModel Detail;

        public ControlPlay(ControlTables c, RunSteerTable runSteer, ArtsTable arts, AiData ai)
        {
            C = c;
            RunSteer = runSteer;
            Arts = arts;
            Ai = ai;
            Detail = new DetailLoadModel(new DetailLoadTables());
        }

        /// <summary>Player control's tables from Sim/Data (control.json; RUN_STEER and ARTS are their generated files' own) and the AI's.</summary>
        public static ControlPlay Load(Func<string, string> readData, AiData ai) =>
            new ControlPlay(ControlTables.Load(readData), RunSteerTables.Load(readData).RunSteer, WeaponArtsTables.Load(readData).Arts, ai);

        /// <summary>A fresh bout's: the same tables (none of this is a bout's state, so it is the same object's worth).</summary>
        public ControlPlay Fresh() => new ControlPlay(C, RunSteer, Arts, Ai);
    }
}
