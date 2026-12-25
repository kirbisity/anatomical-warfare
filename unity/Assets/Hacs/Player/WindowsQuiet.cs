using System;
using System.Runtime.InteropServices;

namespace Hacs.Player
{
    /// <summary>
    /// This process muted in Windows' own mixer, which is past everything the game mixes: whatever our listener, reverb or groups send, the device gets none of it. For a run that has to play in
    /// real time and may not be heard. No other program's sound is touched, and the mute is read back from Windows before anybody relies on it. Plain C calls through the interfaces' tables, so
    /// that it works in an ahead-of-time built player too. No UnityEngine here.
    /// </summary>
    public static class WindowsQuiet
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN || !UNITY_5_3_OR_NEWER
        private static Guid _devices = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), _iDevices = new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), _iManager = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),
            _iSession = new Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), _iVolume = new Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8");

        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint how);
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr made);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Plain(IntPtr self);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Ask(IntPtr self, ref Guid iid, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Endpoints(IntPtr self, int flow, uint states, out IntPtr list);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Activate(IntPtr self, ref Guid iid, uint context, IntPtr with, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Made(IntPtr self, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Count(IntPtr self, out int n);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Item(IntPtr self, int at, out IntPtr made);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int Id(IntPtr self, out uint id);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int SetMute(IntPtr self, int on, IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate int GetMute(IntPtr self, out int on);

        private static T Call<T>(IntPtr self, int slot) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(self), slot * IntPtr.Size));

        private static void Free(IntPtr p) { if (p != IntPtr.Zero) Call<Plain>(p, 2)(p); }

        private static void Must(int hr, string what) { if (hr < 0) throw new InvalidOperationException("Windows' mixer: " + what + " gave 0x" + hr.ToString("X8")); }

        /// <summary>This process's streams on every playing device, and how many of them Windows has muted. <paramref name="mute"/>: set them so first; null: only looked at.</summary>
        public static (int Streams, int Muted) Of(bool? mute)
        {
            uint me = GetCurrentProcessId();
            int streams = 0, muted = 0;
            CoInitializeEx(IntPtr.Zero, 0);   // (already done, or done the other way, by the program: either is well)
            IntPtr all = IntPtr.Zero, list = IntPtr.Zero;
            try
            {
                Must(CoCreateInstance(ref _devices, IntPtr.Zero, 23, ref _iDevices, out all), "the devices");
                Must(Call<Endpoints>(all, 3)(all, 0, 1, out list), "the playing devices");
                Must(Call<Count>(list, 3)(list, out int devices), "their count");
                for (int d = 0; d < devices; d++)
                {
                    IntPtr device = IntPtr.Zero, manager = IntPtr.Zero, sessions = IntPtr.Zero;
                    try
                    {
                        Must(Call<Item>(list, 4)(list, d, out device), "a device");
                        Must(Call<Activate>(device, 3)(device, ref _iManager, 23, IntPtr.Zero, out manager), "a device's sessions");
                        Must(Call<Made>(manager, 5)(manager, out sessions), "the sessions");
                        Must(Call<Count>(sessions, 3)(sessions, out int n), "the sessions' count");
                        for (int i = 0; i < n; i++)
                        {
                            IntPtr one = IntPtr.Zero, session = IntPtr.Zero, volume = IntPtr.Zero;
                            try
                            {
                                Must(Call<Item>(sessions, 4)(sessions, i, out one), "a session");
                                Must(Call<Ask>(one, 0)(one, ref _iSession, out session), "a session's process");
                                Must(Call<Id>(session, 14)(session, out uint whose), "a session's process id");
                                if (whose != me) continue;
                                Must(Call<Ask>(one, 0)(one, ref _iVolume, out volume), "our volume");
                                if (mute.HasValue) Must(Call<SetMute>(volume, 5)(volume, mute.Value ? 1 : 0, IntPtr.Zero), "our mute");
                                Must(Call<GetMute>(volume, 6)(volume, out int on), "our mute read back");
                                streams++;
                                if (on != 0) muted++;
                            }
                            finally { Free(volume); Free(session); Free(one); }
                        }
                    }
                    finally { Free(sessions); Free(manager); Free(device); }
                }
            }
            finally { Free(list); Free(all); }
            return (streams, muted);
        }
#else
        /// <summary>No such mixer here: nothing can be promised.</summary>
        public static (int Streams, int Muted) Of(bool? mute) => throw new PlatformNotSupportedException("only Windows' mixer mutes one program");
#endif
    }
}
