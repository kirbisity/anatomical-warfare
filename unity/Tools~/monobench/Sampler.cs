using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Hacs.MonoBench
{
    /// <summary>
    /// A sampling profiler for mono.exe on Windows x64 (the stock mprof-report is a Mac binary, so the log profiler's output cannot be read here).
    /// A thread suspends the main thread every ~1 ms, reads RIP, RSP and RBP with GetThreadContext, walks the RBP frame chain (Mono's JIT keeps
    /// frame pointers) and later names every address with mono_pmip (exported by mono-2.0-bdwgc.dll). Leaf = self time; chain = inclusive.
    /// Addresses in native runtime code have no JIT name: they are shown as module+offset.
    /// </summary>
    internal sealed class Sampler
    {
        [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32")] private static extern void GetCurrentThreadStackLimits(out long low, out long high);
        [DllImport("kernel32")] private static extern IntPtr OpenThread(uint access, bool inherit, uint id);
        [DllImport("kernel32")] private static extern uint SuspendThread(IntPtr h);
        [DllImport("kernel32")] private static extern uint ResumeThread(IntPtr h);
        [DllImport("kernel32")] private static extern bool GetThreadContext(IntPtr h, IntPtr ctx);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern bool GetModuleHandleEx(uint flags, IntPtr address, out IntPtr module);
        [DllImport("kernel32", CharSet = CharSet.Unicode)] private static extern uint GetModuleFileName(IntPtr module, StringBuilder name, uint size);
        [DllImport("kernel32")] private static extern IntPtr RtlLookupFunctionEntry(ulong pc, out ulong imageBase, IntPtr history);
        [DllImport("kernel32")] private static extern IntPtr RtlVirtualUnwind(uint type, ulong imageBase, ulong pc, IntPtr functionEntry, IntPtr context, out IntPtr handlerData, out ulong frame, IntPtr pointers);
        [DllImport("mono-2.0-bdwgc")] private static extern IntPtr mono_pmip(IntPtr ip);

        private const int Depth = 40;
        private readonly IntPtr _thread;
        private readonly long _stackLow, _stackHigh;
        private readonly IntPtr _ctx, _ctxAligned;
        private readonly long[] _ips; // Depth per sample
        private readonly int[] _tags;
        private int _count; 
        private volatile bool _stop;
        private Thread _sampler;
        public volatile int Tag;
        public readonly List<string> TagNames = new List<string>();

        public Sampler(int capacity)
        {
            GetCurrentThreadStackLimits(out _stackLow, out _stackHigh);
            _thread = OpenThread(0x0002 | 0x0008 | 0x0040, false, GetCurrentThreadId()); // suspend/resume, get context, query
            _ctx = Marshal.AllocHGlobal(1232 + 32);
            _ctxAligned = (IntPtr)(((long)_ctx + 15) & ~15L);
            _ips = new long[capacity * Depth];
            _tags = new int[capacity];
            TagNames.Add("-");
        }

        public int TagId(string name)
        {
            int i = TagNames.IndexOf(name);
            if (i >= 0) return i;
            TagNames.Add(name);
            return TagNames.Count - 1;
        }

        public void Start()
        {
            _sampler = new Thread(Loop) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            _sampler.Start();
        }

        public void Stop() { _stop = true; _sampler.Join(); }

        private void Loop()
        {
            // warm the code that runs while the target is suspended, so it does not JIT then
            Marshal.PrelinkAll(typeof(Sampler));
            System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(typeof(Sampler).GetMethod("SampleOnce", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).MethodHandle);
            SampleOnce(); _count = 0;
            var sw = Stopwatch.StartNew();
            long next = 0;
            while (!_stop)
            {
                long now = sw.ElapsedTicks;
                if (now < next) { Thread.SpinWait(50); continue; }
                next = now + Stopwatch.Frequency / 1000;
                if (_count < _tags.Length) SampleOnce();
            }
        }

        private unsafe void SampleOnce()
        {
            if (SuspendThread(_thread) == 0xFFFFFFFF) return;
            int at = _count * Depth;
            int n = 0;
            Marshal.WriteInt32(_ctxAligned, 0x30, 0x100003); // ContextFlags = CONTEXT_CONTROL | CONTEXT_INTEGER
            if (GetThreadContext(_thread, _ctxAligned))
            {
                // Unwind with the OS's own tables (native code has them; Mono registers its JIT code with RtlAddFunctionTable), nothing allocated while suspended.
                long rip = Marshal.ReadInt64(_ctxAligned, 0xF8);
                while (n < Depth && rip != 0)
                {
                    _ips[at + n++] = rip;
                    IntPtr fe = RtlLookupFunctionEntry((ulong)rip, out ulong imageBase, IntPtr.Zero);
                    if (fe == IntPtr.Zero)
                    {
                        long rsp = Marshal.ReadInt64(_ctxAligned, 0x98);
                        if (rsp < _stackLow || rsp >= _stackHigh - 8) break;
                        Marshal.WriteInt64(_ctxAligned, 0xF8, *(long*)rsp);
                        Marshal.WriteInt64(_ctxAligned, 0x98, rsp + 8);
                    }
                    else RtlVirtualUnwind(0, imageBase, (ulong)rip, fe, _ctxAligned, out _, out _, IntPtr.Zero);
                    long nsp = Marshal.ReadInt64(_ctxAligned, 0x98);
                    if (nsp < _stackLow || nsp >= _stackHigh) break;
                    rip = Marshal.ReadInt64(_ctxAligned, 0xF8);
                }
            }
            _tags[_count] = Tag;
            for (int i = n; i < Depth; i++) _ips[at + i] = 0;
            ResumeThread(_thread);
            if (n > 0) _count++;
        }

        private readonly Dictionary<long, string> _names = new Dictionary<long, string>();

        private string Name(long ip)
        {
            if (_names.TryGetValue(ip, out string s)) return s;
            IntPtr p = mono_pmip((IntPtr)ip);
            if (p != IntPtr.Zero)
            {
                s = Marshal.PtrToStringAnsi(p);
                int cut = s.IndexOf(" [{", StringComparison.Ordinal);
                if (cut > 0) s = s.Substring(0, cut);
                s = s.Trim();
            }
            else if (GetModuleHandleEx(0x4 | 0x2, (IntPtr)ip, out IntPtr mod)) // FROM_ADDRESS | UNCHANGED_REFCOUNT
            {
                var sb = new StringBuilder(260);
                GetModuleFileName(mod, sb, 260);
                string f = sb.ToString(); f = f.Substring(f.LastIndexOf('\\') + 1);
                s = "[native " + f + " +0x" + (ip - (long)mod).ToString("x") + "]";
            }
            else s = "[unknown]";
            _names[ip] = s;
            return s;
        }

        /// <summary>Report: for each tag (and all), the top self and inclusive names with their share of that tag's samples.</summary>
        public string Report(int top)
        {
            var o = new StringBuilder();
            o.Append("samples ").Append(_count).Append(" (about 1 per ms)\n");
            for (int tag = -1; tag < TagNames.Count; tag++)
            {
                var self = new Dictionary<string, int>(); var incl = new Dictionary<string, int>(); var callers = new Dictionary<string, Dictionary<string, int>>();
                int total = 0;
                for (int s = 0; s < _count; s++)
                {
                    if (tag >= 0 && _tags[s] != tag) continue;
                    total++;
                    string leaf = Name(_ips[s * Depth]);
                    self[leaf] = (self.TryGetValue(leaf, out int c) ? c : 0) + 1;
                    for (int d = 1; d < Depth; d++)
                    {
                        long ip = _ips[s * Depth + d];
                        if (ip == 0) break;
                        string nm = Name(ip);
                        if (!nm.StartsWith("Hacs.", StringComparison.Ordinal) || nm.StartsWith("Hacs.Sim.Foundation.", StringComparison.Ordinal)) continue;
                        if (!callers.TryGetValue(leaf, out var by)) callers[leaf] = by = new Dictionary<string, int>();
                        by[nm] = (by.TryGetValue(nm, out int cc) ? cc : 0) + 1;
                        break;
                    }
                    var seen = new HashSet<string>();
                    for (int d = 0; d < Depth; d++)
                    {
                        long ip = _ips[s * Depth + d];
                        if (ip == 0) break;
                        string nm = Name(ip);
                        if (seen.Add(nm)) incl[nm] = (incl.TryGetValue(nm, out int ci) ? ci : 0) + 1;
                    }
                }
                if (total == 0) continue;
                // Allocation samples (the allocator's lock in ntdll) by the chain of the first three Hacs frames above them.
                var chains = new Dictionary<string, int>(); int allocTotal = 0;
                for (int s = 0; s < _count; s++)
                {
                    if (tag >= 0 && _tags[s] != tag) continue;
                    string leafName = Name(_ips[s * Depth]); bool leafHacs = leafName.StartsWith("Hacs.", StringComparison.Ordinal); if (!leafHacs && !leafName.StartsWith("[native ntdll", StringComparison.Ordinal)) continue;
                    string chain = ""; int got = 0; if (leafHacs) { int sp0 = leafName.IndexOf(" (", StringComparison.Ordinal); chain = (sp0 > 0 ? leafName.Substring(0, sp0) : leafName).Replace("Hacs.", ""); got = 1; }
                    for (int d = 1; d < Depth && got < 4; d++)
                    {
                        long ip = _ips[s * Depth + d];
                        if (ip == 0) break;
                        string nm = Name(ip);
                        if (!nm.StartsWith("Hacs.", StringComparison.Ordinal)) continue;
                        int sp = nm.IndexOf(" (", StringComparison.Ordinal); if (sp > 0) nm = nm.Substring(0, sp);
                        chain += (got == 0 ? "" : " <- ") + nm.Replace("Hacs.", ""); got++;
                    }
                    allocTotal++;
                    chains[chain] = (chains.TryGetValue(chain, out int cx) ? cx : 0) + 1;
                }
                o.Append("\n## tag ").Append(tag < 0 ? "ALL" : TagNames[tag]).Append(": ").Append(total).Append(" samples\n");
                Table(o, "self", self, total, top);
                Table(o, "inclusive", incl, total, top);
                Table(o, "self (Hacs frames, and allocator-lock ntdll) with the callers above, by chain (" + allocTotal + ")", chains, total, top);
                o.Append("-- callers (nearest Hacs frame) of the top self entries\n");
                var tops = new List<KeyValuePair<string, int>>(self);
                tops.Sort((a, b) => b.Value.CompareTo(a.Value));
                for (int i = 0; i < tops.Count && i < 14; i++)
                {
                    if (!callers.TryGetValue(tops[i].Key, out var by)) continue;
                    o.Append("  ").Append(tops[i].Key.Length > 90 ? tops[i].Key.Substring(0, 90) : tops[i].Key).Append("\n");
                    var bl = new List<KeyValuePair<string, int>>(by);
                    bl.Sort((a, b) => b.Value.CompareTo(a.Value));
                    for (int j = 0; j < bl.Count && j < 4; j++) o.Append("      ").Append((100.0 * bl[j].Value / tops[i].Value).ToString("0").PadLeft(3)).Append("% ").Append(bl[j].Key.Length > 110 ? bl[j].Key.Substring(0, 110) : bl[j].Key).Append("\n");
                }
            }
            return o.ToString();
        }

        private static void Table(StringBuilder o, string title, Dictionary<string, int> d, int total, int top)
        {
            var list = new List<KeyValuePair<string, int>>(d);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            o.Append("-- ").Append(title).Append("\n");
            for (int i = 0; i < list.Count && i < top; i++)
                o.Append((100.0 * list[i].Value / total).ToString("0.0").PadLeft(5)).Append("%  ").Append(list[i].Key).Append("\n");
        }
    }
}
