using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Bench
{
    /// <summary>
    /// The workloads, the same as Tools~/bench/bench.mjs (same names, same inputs, same checksums): one warm-up run, then the
    /// median of 7. Prints one JSON line. Add one workload per ported module, in both files.
    /// </summary>
    internal static class Program
    {
        private const int Runs = 7;
        private const int Draws = 10_000_000;
        private const int Hashes = 1_000_000;

        private static int Main()
        {
            var keys = new string[1000];
            for (int i = 0; i < keys.Length; i++) keys[i] = "piece|" + i + "|steel|中";

            var workloads = new List<KeyValuePair<string, Func<string>>>
            {
                new KeyValuePair<string, Func<string>>("foundation.rng", () =>
                {
                    var rng = Rng.Seeded(1);
                    double sum = 0;
                    for (int i = 0; i < Draws; i++) sum += rng.Next();
                    return sum.ToString("R", CultureInfo.InvariantCulture);
                }),
                new KeyValuePair<string, Func<string>>("foundation.fnv", () =>
                {
                    uint x = 0;
                    for (int i = 0; i < Hashes; i++) x ^= Fnv.Hash(keys[i % keys.Length]);
                    return x.ToString(CultureInfo.InvariantCulture);
                }),
            };

            var json = new StringBuilder("{\"runtime\":\"dotnet\",\"results\":[");
            foreach (var workload in workloads)
            {
                workload.Value();
                var times = new double[Runs];
                string checksum = null;
                for (int run = 0; run < Runs; run++)
                {
                    GC.Collect();
                    var watch = Stopwatch.StartNew();
                    checksum = workload.Value();
                    times[run] = watch.Elapsed.TotalMilliseconds;
                }
                Array.Sort(times);
                if (json[json.Length - 1] != '[') json.Append(',');
                json.Append("{\"workload\":\"").Append(workload.Key).Append("\",\"medianMs\":").Append(times[Runs / 2].ToString("F1", CultureInfo.InvariantCulture))
                    .Append(",\"checksum\":\"").Append(checksum).Append("\"}");
            }
            Console.WriteLine(json.Append("]}"));
            return 0;
        }
    }
}
