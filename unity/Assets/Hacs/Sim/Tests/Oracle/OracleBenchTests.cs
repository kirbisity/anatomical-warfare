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
        public void TheBenchHasItsFourProbes()
        {
            var probes = new List<string>(Probes());
            Assert.That(probes, Is.EqualTo(new[] { "C1", "C3", "C4", "C7" }), "the bench's probes, in order (PLAN-b2 section 4's blind spots first)");
            Assert.That(Cells.Count, Is.EqualTo(144 + 72 + 48 + 24), "C1 144 cells, C3 72, C4 48, C7 24");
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
