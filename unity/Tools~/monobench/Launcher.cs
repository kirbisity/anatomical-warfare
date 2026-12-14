// Tiny exe so mono.exe can start the netstandard2.1 harness: reflection, no compile-time reference.
// Usage: mono launcher.exe <repoRoot> [n=510 camera=1 steps=120 warm=10 mode=probe|hash]
using System;
using System.IO;
using System.Reflection;

public static class Launcher
{
    public static int Main(string[] args)
    {
        string here = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
        {
            string p = Path.Combine(here, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(p) ? Assembly.LoadFrom(p) : null;
        };
        Assembly a = Assembly.LoadFrom(Path.Combine(here, "Hacs.MonoBench.dll"));
        MethodInfo m = a.GetType("Hacs.MonoBench.Entry").GetMethod("Main2");
        string[] rest = new string[args.Length - 1];
        Array.Copy(args, 1, rest, 0, rest.Length);
        try { return (int)m.Invoke(null, new object[] { args[0], rest }); }
        catch (TargetInvocationException e) { Console.WriteLine(e.InnerException); return 1; }
    }
}
