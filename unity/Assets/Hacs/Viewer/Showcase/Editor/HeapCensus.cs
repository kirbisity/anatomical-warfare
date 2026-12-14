using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Unity.Collections.LowLevel.Unsafe;

namespace Hacs.Viewer.Showcase.Editor
{
    /// <summary>
    /// (round 22, the Mono heap) A census of the managed heap the viewer holds: every object reached from the roots given (the viewer, the showcase's
    /// director) and from the static fields of the Hacs assemblies, walked field by field, each counted once and charged to the first owner that reached
    /// it (the root's field, and that field's field). Sizes are Mono's 64-bit layout, near enough: an object 16 bytes and its fields, an array 32 bytes and
    /// its elements, a string 20 bytes and two a character. A UnityEngine.Object is not walked (its data is native, not on the managed heap), nor a
    /// delegate, a type or a reflection object. For the bench only (FxBench -census): it walks the whole graph, which takes seconds.
    /// </summary>
    public static class HeapCensus
    {
        private sealed class ByReference : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }

        private static readonly Dictionary<Type, FieldInfo[]> FieldsOf = new Dictionary<Type, FieldInfo[]>();
        private static readonly Dictionary<Type, int> ElementSize = new Dictionary<Type, int>();

        public sealed class Result
        {
            public long Bytes;
            public readonly Dictionary<string, long> ByOwner = new Dictionary<string, long>();
            public readonly Dictionary<string, long> ByType = new Dictionary<string, long>();
            public readonly Dictionary<string, long> ByRoot = new Dictionary<string, long>();

            public string Report(int top)
            {
                var b = new StringBuilder();
                b.Append($"{Bytes / 1048576.0:0.0} MB in all");
                b.Append("\n  by root: ");
                foreach (var kv in ByRoot.OrderByDescending(k => k.Value)) b.Append($"\n    {kv.Value / 1048576.0,8:0.0} MB  {kv.Key}");
                b.Append("\n  by owner (top ").Append(top).Append("): ");
                foreach (var kv in ByOwner.OrderByDescending(k => k.Value).Take(top)) b.Append($"\n    {kv.Value / 1048576.0,8:0.0} MB  {kv.Key}");
                b.Append("\n  by type (top ").Append(top).Append("): ");
                foreach (var kv in ByType.OrderByDescending(k => k.Value).Take(top)) b.Append($"\n    {kv.Value / 1048576.0,8:0.0} MB  {kv.Key}");
                return b.ToString();
            }
        }

        /// <summary>Walk <paramref name="roots"/> (name, object), then the Hacs assemblies' statics.</summary>
        public static Result Take(params (string Name, object Root)[] roots) => Take(2, roots);

        /// <summary>As <see cref="Take(ValueTuple{string, object}[])"/>, an owner named down to <paramref name="ownerDepth"/> fields.</summary>
        public static Result Take(int ownerDepth, params (string Name, object Root)[] roots)
        {
            var result = new Result();
            var seen = new HashSet<object>(new ByReference());
            var stack = new Stack<(object Obj, string Owner, string Root, int Depth)>();
            void Walk(string rootName, object root, string label)
            {
                if (root != null) stack.Push((root, label, rootName, 0));
                while (stack.Count > 0)
                {
                    var (o, owner, rname, depth) = stack.Pop();
                    if (o == null || !seen.Add(o)) continue;
                    Type t = o.GetType();
                    if (Skip(t)) continue;
                    long size = SizeOf(o, t);
                    result.Bytes += size;
                    Add(result.ByOwner, owner, size);
                    Add(result.ByRoot, rname, size);
                    Add(result.ByType, Name(t), size);
                    if (t.IsArray)
                    {
                        Type e = t.GetElementType();
                        if (e.IsPrimitive || e.IsEnum || e.IsPointer) continue;
                        if (e.IsValueType && !HasReferences(e)) continue;
                        foreach (object item in (Array)o)
                            if (item != null) Push(item, owner, rname, depth + 1, null);
                        continue;
                    }
                    foreach (FieldInfo f in Fields(t))
                    {
                        if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType.IsPointer) continue;
                        object v;
                        try { v = f.GetValue(o); } catch { continue; }
                        if (v == null) continue;
                        if (f.FieldType.IsValueType) { if (HasReferences(f.FieldType)) WalkStruct(v, owner, rname, depth); continue; }
                        Push(v, owner, rname, depth + 1, f.Name);
                    }
                }
            }
            void WalkStruct(object boxed, string owner, string rname, int depth)
            {
                foreach (FieldInfo f in Fields(boxed.GetType()))
                {
                    if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType.IsPointer) continue;
                    object v;
                    try { v = f.GetValue(boxed); } catch { continue; }
                    if (v == null) continue;
                    if (f.FieldType.IsValueType) { if (HasReferences(f.FieldType) && depth < 8) WalkStruct(v, owner, rname, depth + 1); continue; }
                    Push(v, owner, rname, depth + 1, f.Name);
                }
            }
            void Push(object v, string owner, string rname, int depth, string field)
            {
                // the owner: the root's field and that one's field (the first two steps by name), then whatever those reach
                string o = depth <= ownerDepth && field != null ? owner + "." + field : owner;
                stack.Push((v, o, rname, depth));
            }
            foreach (var (name, root) in roots)
            {
                if (root == null) continue;
                // the root's own fields, each its owner
                seen.Add(root);
                foreach (FieldInfo f in Fields(root.GetType()))
                {
                    if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType.IsValueType && !HasReferences(f.FieldType)) continue;
                    object v;
                    try { v = f.GetValue(root); } catch { continue; }
                    if (v == null) continue;
                    if (f.FieldType.IsValueType) { WalkStruct(v, name + "." + f.Name, name, 1); Walk(name, null, null); continue; }
                    Walk(name, v, name + "." + f.Name);
                }
            }
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string an = a.GetName().Name;
                if (!an.StartsWith("Hacs", StringComparison.Ordinal) || an.Contains("Tests")) continue;
                Type[] types;
                try { types = a.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }
                foreach (Type t in types)
                {
                    if (t.ContainsGenericParameters) continue;
                    foreach (FieldInfo f in t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        if (f.IsLiteral || f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType.IsPointer) continue;
                        object v;
                        try { v = f.GetValue(null); } catch { continue; }
                        if (v == null || f.FieldType.IsValueType) continue;
                        Walk("statics", v, "static " + Name(t) + "." + f.Name);
                    }
                }
            }
            return result;
        }

        private static void Add(Dictionary<string, long> d, string k, long v) { d.TryGetValue(k, out long had); d[k] = had + v; }

        private static bool Skip(Type t) =>
            typeof(UnityEngine.Object).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t) || typeof(MemberInfo).IsAssignableFrom(t) ||
            typeof(Assembly).IsAssignableFrom(t) || typeof(System.Threading.Thread).IsAssignableFrom(t) || t.FullName != null && t.FullName.StartsWith("System.Reflection", StringComparison.Ordinal);

        private static string Name(Type t)
        {
            if (t.IsArray) return Name(t.GetElementType()) + "[]";
            if (!t.IsGenericType) return t.Name;
            int tick = t.Name.IndexOf('`');
            return (tick > 0 ? t.Name.Substring(0, tick) : t.Name) + "<" + string.Join(",", t.GetGenericArguments().Select(Name)) + ">";
        }

        private static FieldInfo[] Fields(Type t)
        {
            if (FieldsOf.TryGetValue(t, out var fs)) return fs;
            var list = new List<FieldInfo>();
            for (Type x = t; x != null && x != typeof(object); x = x.BaseType)
                list.AddRange(x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly));
            return FieldsOf[t] = list.ToArray();
        }

        private static bool HasReferences(Type t)
        {
            if (t.IsPrimitive || t.IsEnum || t.IsPointer) return false;
            if (!t.IsValueType) return true;
            foreach (FieldInfo f in Fields(t)) if (HasReferences(f.FieldType)) return true;
            return false;
        }

        private static int SizeOfValue(Type t)
        {
            if (ElementSize.TryGetValue(t, out int s)) return s;
            if (!t.IsValueType) s = 8;
            else { try { s = UnsafeUtility.SizeOf(t); } catch { s = 8; } }
            return ElementSize[t] = s;
        }

        private static long SizeOf(object o, Type t)
        {
            if (o is string str) return 20 + 2L * str.Length;
            if (t.IsArray) { var a = (Array)o; return 32 + (long)a.Length * SizeOfValue(t.GetElementType()); }
            long size = 16;
            foreach (FieldInfo f in Fields(t)) size += SizeOfValue(f.FieldType);
            return size;
        }
    }
}
