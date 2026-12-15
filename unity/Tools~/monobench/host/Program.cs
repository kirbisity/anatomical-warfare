using System;
using System.Runtime.InteropServices;

// usage: MonoHost <mono-2.0-bdwgc.dll> <MonoBleedingEdge dir> <assemblies dir> <exe> [args...]
// Runs <exe> in Unity's own embedded Mono (64-bit), the way UnityPlayer.dll does: mono_jit_init_version + mono_jit_exec.
internal static unsafe class Program
{
    private static IntPtr Cstr(string s) => Marshal.StringToHGlobalAnsi(s);

    private static int Main(string[] args)
    {
        IntPtr lib = NativeLibrary.Load(args[0]);
        var setDirs = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, void>)NativeLibrary.GetExport(lib, "mono_set_dirs");
        var setAssemblies = (delegate* unmanaged[Cdecl]<IntPtr, void>)NativeLibrary.GetExport(lib, "mono_set_assemblies_path");
        var configParse = (delegate* unmanaged[Cdecl]<IntPtr, void>)NativeLibrary.GetExport(lib, "mono_config_parse");
        var jitInit = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr>)NativeLibrary.GetExport(lib, "mono_jit_init_version");
        var assemblyOpen = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, IntPtr>)NativeLibrary.GetExport(lib, "mono_domain_assembly_open");
        var jitExec = (delegate* unmanaged[Cdecl]<IntPtr, IntPtr, int, IntPtr*, int>)NativeLibrary.GetExport(lib, "mono_jit_exec");
        var cleanup = (delegate* unmanaged[Cdecl]<IntPtr, void>)NativeLibrary.GetExport(lib, "mono_jit_cleanup");

        string mbe = args[1];
        setDirs(Cstr(mbe + "\\lib"), Cstr(mbe + "\\etc"));
        setAssemblies(Cstr(args[2]));
        configParse(IntPtr.Zero);
        IntPtr domain = jitInit(Cstr("MonoHost"), Cstr("v4.0.30319"));
        if (domain == IntPtr.Zero) { Console.Error.WriteLine("mono_jit_init failed"); return 2; }
        IntPtr assembly = assemblyOpen(domain, Cstr(args[3]));
        if (assembly == IntPtr.Zero) { Console.Error.WriteLine("cannot open " + args[3]); return 3; }
        int argc = args.Length - 3;
        IntPtr* argv = (IntPtr*)Marshal.AllocHGlobal(argc * sizeof(IntPtr));
        for (int i = 0; i < argc; i++) argv[i] = Cstr(args[3 + i]);
        int rc = jitExec(domain, assembly, argc, argv);
        Console.Out.Flush();
        return rc;
    }
}
