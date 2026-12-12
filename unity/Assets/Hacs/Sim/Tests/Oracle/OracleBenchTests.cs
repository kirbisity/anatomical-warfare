// ORACLE-2 (slice O2-3, part B): the bench's rows (OracleBench.cs; its cells unity/oracle2/bench/index.json, from
// unity/Tools~/oracle2/bench.mjs). Each probe's cells are made and driven again in the C#, and each cell's numbers must be the JS's, number
// for number (JSON.stringify's text). A probe is one row: a cell that differs fails it, named with the two texts.
using System.Collections.Generic;
using Hacs.Sim.Engine;
using NUnit.Framework;

namespace Hacs.Sim.Tests.Oracle
{
    public class OracleBenchTests
    {
        private static readonly Tables T = Hacs.Content.HacsPack.LoadTables(name => SimFiles.Read("Data", name));
        private static readonly object Gate = new object();
        private static List<BenchCell> _cells;

        private static List<BenchCell> Cells
        {
            get
            {
                lock (Gate) return _cells ?? (_cells = OracleBench.Load());
            }
        }

        private static IEnumerable<string> Probes()
        {
            var probes = new List<string>();
            foreach (BenchCell cell in Cells) // js-for-of
                if (!probes.Contains(cell.Probe)) probes.Add(cell.Probe);
            return probes;
        }

        [Test]
        public void TheBenchHasItsProbes()
        {
            var probes = new List<string>(Probes());
            Assert.That(probes, Is.EqualTo(new[] { "C1", "C2", "C3", "C4", "C5", "C6", "C7", "C10" }), "the bench's probes, in order (PLAN-b2 section 4's)");
            Assert.That(Cells.Count, Is.EqualTo(156 + 48 + 72 + 48 + 16 + 24 + 24 + 20), "C1 156 cells (144 at bounce 0, 12 at ARROW.bounce), C2 48, C3 72, C4 48, C5 16, C6 24, C7 24, C10 20");
        }

        [TestCaseSource(nameof(Probes))]
        public void EveryCellIsTheJs(string probe)
        {
            var differing = new List<string>();
            int run = 0;
            foreach (BenchCell cell in Cells) // js-for-of
            {
                if (cell.Probe != probe) continue;
                var mine = new BenchCell { Id = cell.Id, Probe = cell.Probe, Cell = cell.Cell, Args = cell.Args, Rec = cell.Rec, Js = cell.Js };
                OracleBench.Run(T, mine);
                run += 1;
                if (!mine.Same) differing.Add(OracleBench.Line(mine));
            }
            Assert.That(run, Is.GreaterThan(0), probe + ": no cells");
            Assert.That(differing, Is.Empty, probe + ": " + differing.Count + " of " + run + " cells are not the JS's: " + string.Join(" | ", differing.GetRange(0, System.Math.Min(5, differing.Count))));
        }
    }
}
