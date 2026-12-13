// The battle HUD's read of a world (slice S5, D61): each side's strength bar (battlebar.js battleCounts: men at the start, those still fit,
// the dead among the lost), the side orders the player may give and the one now standing (command.js standingOrder, chosenGroup,
// canCommand, holdingFire, canFinalCharge) and, at the end, the summary's figures (battletally.js, in short: men, killed, fled, the rest of the
// lost as wounded or taken). Made by the host's own thread after each tick and published whole to LiveHostData.Battle (an immutable reading swapped
// in; the data is the process's one, CSharpSim.Data), so the player's frame thread reads the latest without touching the world while the worker steps it.
using System.Collections.Generic;
using Hacs.Sim.AI;
using Hacs.Sim.Engine;

namespace Hacs.Game.Host
{
    /// <summary>One side's count (battlebar.js battleCounts' side): Start men, Fit of them still in the fight and not broken, Lost the rest, Dead and Fled among the lost.</summary>
    public sealed class BattleCount
    {
        public int Start, Fit, Dead, Fled;
        public int Lost => Start - Fit;
    }

    /// <summary>What the battle HUD shows now: both sides' counts ("mine" is the player's corner), the orders, and the verdict once there is one.</summary>
    public sealed class BattleReading
    {
        /// <summary>A battle (more than one man a side): the HUD shows only then.</summary>
        public bool Battle;
        /// <summary>The player's corner ("red" or "blue": red while he only watches).</summary>
        public string Corner;
        public BattleCount Mine, Theirs;
        public double Time;
        /// <summary>The man played commands his side now (canCommand): the order buttons answer only then.</summary>
        public bool CanCommand;
        /// <summary>The order standing over the arm he addresses ("free" if none), and the arm ("all", "foot", "shot", "horse").</summary>
        public string Standing = "free", Group = "all";
        public bool CanFire, HoldingFire, CanFinalCharge;
        /// <summary>The verdict's winning corner ("red", "blue", "draw") and how; null while the battle goes on.</summary>
        public string Winner, How;
        public bool Over => Winner != null;
    }

    /// <summary>A bout's reader: keeps the dead (battletally.js isDeath over the events, each read once) between readings.</summary>
    public sealed class BattleTally
    {
        private readonly List<bool> _killed = new List<bool>();
        private int _seen;

        private static bool IsDeath(SimEvent e) =>
            e.Kind == "killed" || e.Kind == "bledOut" || e.Kind == "died" || e.Kind == "drowned" || (e.Kind == "severed" && e.Joint == "neck");

        public BattleReading Read(AiData ai, World world, int? player)
        {
            List<SimEvent> events = world.Events;
            for (; _seen < events.Count; _seen++)
            {
                SimEvent e = events[_seen];
                if (!IsDeath(e) || e.Fighter == null) continue;
                int id = (int)e.Fighter.Value;
                if (id < 0) continue;
                while (_killed.Count <= id) _killed.Add(false);
                _killed[id] = true;
            }
            Fighter me = player != null && player.Value >= 0 && player.Value < world.Fighters.Count ? world.Fighters[player.Value] : null;
            string corner = me != null ? me.Corner : "red";
            string other = corner == "red" ? "blue" : "red";
            var reading = new BattleReading { Corner = corner, Mine = new BattleCount(), Theirs = new BattleCount(), Time = world.Time };
            int red = 0, blue = 0;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter f = world.Fighters[i];
                if (f.Corner == "red") red++; else blue++;
                BattleCount side = f.Corner == corner ? reading.Mine : f.Corner == other ? reading.Theirs : null;
                if (side == null) continue;
                side.Start++;
                if (Hacs.Sim.Physics.IntentFns.InFight(f) && f.Panicked != true) side.Fit++;
                else if (f.Id < _killed.Count && _killed[f.Id]) side.Dead++;
                else if (f.Fled == true) side.Fled++;
            }
            reading.Battle = red > 1 && blue > 1;
            if (me != null)
            {
                reading.CanCommand = CommandFns.CanCommand(ai, world, me);
                if (reading.CanCommand)
                {
                    reading.Group = CommandFns.ChosenGroup(ai, world, me);
                    reading.Standing = CommandFns.StandingOrder(world, corner, reading.Group);
                    reading.CanFire = CommandFns.HasShot(world, me);
                    reading.HoldingFire = CommandFns.HoldingFire(world, corner);
                    reading.CanFinalCharge = CommandFns.CanFinalCharge(ai, world, me);
                }
            }
            if (world.Verdict != null)
            {
                reading.Winner = world.Verdict.Winner ?? "draw";
                reading.How = world.Verdict.How ?? "";
            }
            return reading;
        }
    }
}
