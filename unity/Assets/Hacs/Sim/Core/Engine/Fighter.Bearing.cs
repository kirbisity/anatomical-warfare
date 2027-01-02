// How a man was carrying himself as a save was made: what Fighter.Reuse.cs keeps from step to step and the snapshot's record of him, which is the page's, has no place for. Without it a man who
// stood at ease is loaded on his guard, and one who crept on his belly is loaded on his knees.
using System;
using System.Collections.Generic;
using Hacs.Sim.Foundation;
using Hacs.Sim.Physics;

namespace Hacs.Sim.Engine
{
    public sealed partial class Fighter
    {
        /// <summary>His bearing as text: numbers with a space between, in the order Bear reads them. (Whether he marches at ease or is calm is said anew each step, StageCalm and ObeyOrder, and is not in it.)</summary>
        public string Bearing(World world)
        {
            double Is(bool yes) => yes ? 1 : 0;
            double At(Fighter other) => other == null ? -1 : world.Fighters.IndexOf(other);
            var numbers = new[]
            {
                Rest, ClearFor, Is(Settling), Slopes, Is(Sloping), CameUnder, CrawlLow, CrawlClear, Stoops, LowOver, LooksUp, HipsDrop, HipsLean, RiseFloor, RousedFor,
                Is(Swims), At(RestsOnA), At(RestsOnB), RestsLeg, Began,
                BrainBlood, Is(Choked), Is(ThroatOpen), At(NeckHold.Holder(this)), Is(Clinch?.Neck != null), Clinch?.Neck?.Set ?? 0, Is(Clinch?.Neck?.Hands == true), Clinch?.Neck?.Low ?? 0, Is(PutBy), Is(NeckCut),
            };
            var words = new string[numbers.Length];
            for (int i = 0; i < numbers.Length; i++) words[i] = Js.NumberToString(numbers[i]);
            return string.Join(" ", words);
        }

        /// <summary>Takes up a bearing written by <see cref="Bearing"/>; FormatException for anything else.</summary>
        public void Bear(World world, string bearing)
        {
            string[] words = bearing.Split(' ');
            if (words.Length != 30 && words.Length != 20 && words.Length != 18) throw new FormatException("a man's bearing has 30 numbers (20 before the hold on the neck, 18 before 2 January 2027), not " + words.Length);
            int next = 0;
            double Number() => Js.ParseNumber(words[next++]);
            bool Yes() => Number() != 0;
            Fighter Man() { int at = (int)Number(); return at >= 0 && at < world.Fighters.Count ? world.Fighters[at] : null; }
            Rest = Number(); ClearFor = Number(); Settling = Yes(); Slopes = Number(); Sloping = Yes(); CameUnder = Number(); CrawlLow = Number(); CrawlClear = Number();
            Stoops = Number(); LowOver = Number(); LooksUp = Number(); HipsDrop = Number(); HipsLean = Number(); RiseFloor = Number(); RousedFor = Number(); Swims = Yes();
            RestsOnA = Man(); RestsOnB = Man();
            // (an older save's man has been standing there since before it: he does not begin anew)
            RestsLeg = words.Length > 18 ? Number() : 0; Began = words.Length > 18 ? (byte)Number() : (byte)2;
            if (words.Length <= 20) return;
            BrainBlood = Number(); Choked = Yes(); ThroatOpen = Yes(); NeckHeldBy = Man();
            bool holds = Yes();
            var grip = new NeckGrip { Set = Number(), Hands = Yes(), Low = Number() };
            if (holds && Clinch != null) Clinch.Neck = grip;
            PutBy = Yes(); NeckCut = Yes();
        }

        /// <summary>The bearing of every man of a world, in its order.</summary>
        public static List<string> BearingsOf(World world)
        {
            var all = new List<string>();
            for (int i = 0; i < world.Fighters.Count; i++) all.Add(world.Fighters[i].Bearing(world));
            return all;
        }
    }
}
