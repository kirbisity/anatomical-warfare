using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Mono.Cecil.Rocks;

namespace Hacs.Sim.CountingBuild
{
    /// <summary>
    /// The counting build of the bench (PB0 items 3 and 4):
    ///
    ///   dotnet build -c Release unity/bench
    ///   dotnet run -c Release --project unity/bench/count -- unity/bench/bin/Release/net10.0
    ///   dotnet unity/bench/bin/Release/net10.0/counting/Hacs.Sim.Bench.dll sites [--fight F] [--top N]
    ///
    /// It copies the bench's output into counting/ and rewrites the copy of Hacs.Sim.dll (the IL; no source is touched) so that:
    /// - every allocation site is bracketed by Sites.Mark() before it and Sites.Hit(site) after it: newobj, newarr, box, and every call to a
    ///   method declared in another assembly (whatever it allocates inside, List.Add's growth, string.Concat, a boxed enumerator, is put to
    ///   the call site), but for calls known to allocate nothing, left out for speed (System.Math, Nullable, a list's indexer and count, a
    ///   string's length ...; any byte they did allocate would show as the sites' total falling short of the exact count, which the bench prints);
    /// - every stfld on a public instance field of a class that implements Hacs.Sim.Engine.IJsKeyLogged (the generated fields of the
    ///   key-logged classes) is preceded by Sites.Store(site), every ldflda on one by Sites.Address(site).
    /// Each insertion leaves the evaluation stack as it was (Mark: nothing; `ldc.i4 id; call Hit`: nothing), and an instruction a branch or
    /// a handler points at keeps its place (the inserted call takes the original's place; the original moves after it), so the code computes
    /// what it computed: the bench checks every hash against the fixture's in the counting build too.
    /// Written beside it: sites.tsv (id, kind, method, IL offset, operand, note: "double[3]" for a newarr of System.Double after `ldc.i4.3`)
    /// and stores.tsv (id, stfld or ldflda, method, IL offset, field).
    /// </summary>
    internal static class Program
    {
        private const string KeyLogged = "Hacs.Sim.Engine.IJsKeyLogged";

        /// <summary>Calls into another assembly that allocate nothing, not bracketed (only for speed).</summary>
        private static bool Quiet(MethodReference method)
        {
            TypeReference type = method.DeclaringType;
            string name = type.GetElementType().FullName;
            string m = method.Name;
            if (type.IsArray) return m == "Get" || m == "Set" || m == "Address";
            switch (name)
            {
                case "System.Math":
                case "System.MathF":
                case "System.Nullable`1":
                case "System.BitConverter":
                    return true;
                case "System.Double":
                case "System.Int32":
                case "System.Int64":
                case "System.Boolean":
                    return m.StartsWith("Is", StringComparison.Ordinal) || m == "Equals" || m == "GetHashCode" || m == "CompareTo";
                case "System.Collections.Generic.List`1":
                    return m == "get_Item" || m == "set_Item" || m == "get_Count";
                case "System.Collections.Generic.Dictionary`2":
                    return m == "TryGetValue" || m == "ContainsKey" || m == "get_Item" || m == "get_Count";
                case "System.Collections.Generic.HashSet`1":
                    return m == "Contains" || m == "get_Count";
                case "System.Collections.Generic.KeyValuePair`2":
                    return m == "get_Key" || m == "get_Value";
                case "System.Collections.Generic.List`1/Enumerator":
                    return m == "MoveNext" || m == "get_Current" || m == "Dispose";
                case "System.String":
                    return m == "get_Length" || m == "get_Chars" || m == "op_Equality" || m == "op_Inequality" || m == "Equals" || m == "StartsWith" || m == "EndsWith"
                        || m == "CompareOrdinal" || m == "GetHashCode" || m == "IsNullOrEmpty";
                case "System.Array":
                    return m == "get_Length";
                case "System.Runtime.CompilerServices.RuntimeHelpers":
                    return m == "InitializeArray";
                default:
                    return false;
            }
        }

        private static bool Implements(TypeDefinition type, string iface)
        {
            // (base types within the module only: resolving System.Object would need the framework's reference assemblies, and no key-logged
            // class derives from a framework class but object)
            TypeDefinition t = type;
            while (t != null)
            {
                foreach (InterfaceImplementation i in t.Interfaces) if (i.InterfaceType.FullName == iface) return true;
                TypeReference baseType = t.BaseType;
                if (baseType == null || baseType.GetElementType().Scope != type.Module) break;
                t = baseType.Resolve();
            }
            return false;
        }

        /// <summary>Puts <paramref name="sequence"/> where <paramref name="target"/> was and moves the target after it (branches and handlers keep pointing at the start).</summary>
        private static Instruction InsertBefore(ILProcessor il, Instruction target, params Instruction[] sequence)
        {
            Instruction moved = il.Create(OpCodes.Nop);
            moved.OpCode = target.OpCode;
            moved.Operand = target.Operand;
            target.OpCode = sequence[0].OpCode;
            target.Operand = sequence[0].Operand;
            Instruction last = target;
            for (int i = 1; i < sequence.Length; i++)
            {
                il.InsertAfter(last, sequence[i]);
                last = sequence[i];
            }
            il.InsertAfter(last, moved);
            return moved;
        }

        private static string Clean(string text) => text.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        private static int Main(string[] args)
        {
            if (args.Length < 1)
            {
                Console.Error.WriteLine("usage: Hacs.Sim.CountingBuild <the bench's output folder, with Hacs.Sim.dll and Hacs.Sim.Bench.dll>");
                return 2;
            }
            string dir = Path.GetFullPath(args[0]);
            string output = Path.Combine(dir, "counting");
            Directory.CreateDirectory(output);
            foreach (string file in Directory.GetFiles(dir))
            {
                string name = Path.GetFileName(file);
                if (name == "Hacs.Sim.dll" || name == "Hacs.Sim.pdb") continue;
                File.Copy(file, Path.Combine(output, name), true);
            }

            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(dir);
            var read = new ReaderParameters { AssemblyResolver = resolver, ReadSymbols = false, InMemory = true };
            ModuleDefinition sim = ModuleDefinition.ReadModule(Path.Combine(dir, "Hacs.Sim.dll"), read);
            ModuleDefinition bench = ModuleDefinition.ReadModule(Path.Combine(dir, "Hacs.Sim.Bench.dll"), read);
            TypeDefinition sites = bench.GetType("Hacs.Sim.Bench.Sites") ?? throw new InvalidOperationException("Hacs.Sim.Bench.Sites not found in the bench");
            MethodReference mark = sim.ImportReference(sites.Methods.Single(m => m.Name == "Mark"));
            MethodReference hit = sim.ImportReference(sites.Methods.Single(m => m.Name == "Hit"));
            MethodReference store = sim.ImportReference(sites.Methods.Single(m => m.Name == "Store"));
            MethodReference address = sim.ImportReference(sites.Methods.Single(m => m.Name == "Address"));

            var keyLogged = new HashSet<TypeDefinition>(sim.GetTypes().Where(t => t.IsClass && Implements(t, KeyLogged)));
            var siteRows = new StringBuilder("# id\tkind\tmethod\toffset\toperand\tnote\n");
            var storeRows = new StringBuilder("# id\tkind\tmethod\toffset\tfield\tafter\n");
            int siteCount = 0, storeCount = 0, methods = 0;
            foreach (TypeDefinition type in sim.GetTypes().ToList())
            {
                foreach (MethodDefinition method in type.Methods)
                {
                    if (!method.HasBody) continue;
                    methods += 1;
                    MethodBody body = method.Body;
                    body.SimplifyMacros();
                    ILProcessor il = body.GetILProcessor();
                    foreach (Instruction x in body.Instructions.ToList())
                    {
                        string offset = x.Offset.ToString("x4");
                        switch (x.OpCode.Code)
                        {
                            case Code.Newobj:
                            case Code.Newarr:
                            case Code.Box:
                            case Code.Call:
                            case Code.Callvirt:
                            {
                                string kind = x.OpCode.Name;
                                string operand;
                                string note = "";
                                if (x.OpCode.Code == Code.Call || x.OpCode.Code == Code.Callvirt)
                                {
                                    var callee = (MethodReference)x.Operand;
                                    if (callee.DeclaringType.GetElementType().Scope == sim || Quiet(callee)) continue;
                                    operand = callee.FullName;
                                }
                                else if (x.OpCode.Code == Code.Newarr)
                                {
                                    operand = ((TypeReference)x.Operand).FullName;
                                    Instruction length = x.Previous;
                                    if (operand == "System.Double" && length != null && length.OpCode.Code == Code.Ldc_I4 && (int)length.Operand == 3) note = "double[3]";
                                    if (method.Name == "JsKeysFrom" || (x.Next != null && x.Next.OpCode.Code == Code.Dup && FollowsInto(x, "JsKeysFrom"))) note = (note.Length > 0 ? note + ", " : "") + "JsKeysFrom";
                                }
                                else if (x.OpCode.Code == Code.Box && JitElides(x)) continue;
                                else operand = x.Operand is MethodReference ctor ? ctor.FullName : ((TypeReference)x.Operand).FullName;
                                int id = siteCount++;
                                siteRows.Append(id).Append('\t').Append(kind).Append('\t').Append(Clean(method.FullName)).Append('\t').Append(offset).Append('\t').Append(Clean(operand)).Append('\t').Append(note).Append('\n');
                                // (a prefix, `constrained.` before a callvirt, stays glued to its instruction: Mark goes before the prefix)
                                Instruction start = x.Previous != null && x.Previous.OpCode.OpCodeType == OpCodeType.Prefix ? x.Previous : x;
                                Instruction moved = InsertBefore(il, start, il.Create(OpCodes.Call, mark));
                                Instruction after = start == x ? moved : x;
                                Instruction call = il.Create(OpCodes.Call, hit);
                                il.InsertAfter(after, call);
                                il.InsertAfter(after, il.Create(OpCodes.Ldc_I4, id));
                                break;
                            }
                            case Code.Stfld:
                            case Code.Ldflda:
                            {
                                FieldDefinition field = ((FieldReference)x.Operand).Resolve();
                                if (field == null || field.IsStatic || !field.IsPublic || !keyLogged.Contains(field.DeclaringType)) continue;
                                int id = storeCount++;
                                // (note: what an ldflda's address is for, the instruction after it: a Nullable's get_HasValue or get_Value is a read)
                                string after = x.OpCode.Code == Code.Ldflda && x.Next != null ? x.Next.OpCode.Name + (x.Next.Operand is MethodReference next ? " " + next.DeclaringType.GetElementType().FullName + "::" + next.Name : "") : "";
                                storeRows.Append(id).Append('\t').Append(x.OpCode.Name).Append('\t').Append(Clean(method.FullName)).Append('\t').Append(offset).Append('\t').Append(Clean(field.FullName)).Append('\t').Append(Clean(after)).Append('\n');
                                Instruction at = x.Previous != null && x.Previous.OpCode.OpCodeType == OpCodeType.Prefix ? x.Previous : x;
                                InsertBefore(il, at, il.Create(OpCodes.Ldc_I4, id), il.Create(OpCodes.Call, x.OpCode.Code == Code.Stfld ? store : address));
                                break;
                            }
                        }
                    }
                    body.OptimizeMacros();
                }
            }
            sim.Write(Path.Combine(output, "Hacs.Sim.dll"));
            File.WriteAllText(Path.Combine(output, "sites.tsv"), siteRows.ToString());
            File.WriteAllText(Path.Combine(output, "stores.tsv"), storeRows.ToString());
            Console.WriteLine("counting build: " + methods + " methods, " + siteCount + " allocation sites, " + storeCount + " store sites on " + keyLogged.Count
                + " key-logged classes; written to " + output);
            return 0;
        }

        /// <summary>
        /// A box the JIT never makes: generic code's `box !T` then a null test, a type test or an unbox (`value == null` on a T), which the JIT
        /// folds away for a value type and is no box for a reference. A call between them would stop the folding and make the box real, so
        /// these are left alone (they allocate nothing in the ordinary build).
        /// </summary>
        private static bool JitElides(Instruction box)
        {
            Instruction next = box.Next;
            if (next == null) return false;
            switch (next.OpCode.Code)
            {
                case Code.Brtrue:
                case Code.Brfalse:
                case Code.Isinst:
                case Code.Unbox:
                case Code.Unbox_Any:
                    return true;
                case Code.Ldnull:
                    return next.Next != null && (next.Next.OpCode.Code == Code.Ceq || next.Next.OpCode.Code == Code.Cgt_Un || next.Next.OpCode.Code == Code.Beq || next.Next.OpCode.Code == Code.Bne_Un);
                default:
                    return false;
            }
        }

        /// <summary>Whether the array a newarr makes is handed to a call of <paramref name="name"/> (a params array: `JsKeysFrom("a", "b")`).</summary>
        private static bool FollowsInto(Instruction newarr, string name)
        {
            for (Instruction i = newarr.Next; i != null; i = i.Next)
            {
                if (i.OpCode.Code == Code.Call || i.OpCode.Code == Code.Callvirt) return ((MethodReference)i.Operand).Name == name;
                if (i.OpCode.FlowControl == FlowControl.Branch || i.OpCode.FlowControl == FlowControl.Cond_Branch || i.OpCode.FlowControl == FlowControl.Return) return false;
            }
            return false;
        }
    }
}
