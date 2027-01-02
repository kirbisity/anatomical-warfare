// Unity's own that the path runs and only an editor or a player has: the profiler's markers and its JSON (the picture needs neither). The source's own wins over the library's.
using System;

namespace Unity.Profiling
{
    public struct ProfilerMarker
    {
        public ProfilerMarker(string name) { }
        public ProfilerMarker(ProfilerCategory category, string name) { }
        public void Begin() { }
        public void End() { }
        public AutoScope Auto() => default;
        public struct AutoScope : IDisposable { public void Dispose() { } }
    }
}

namespace UnityEngine
{
    public static class JsonUtility
    {
        public static T FromJson<T>(string json) => Activator.CreateInstance<T>();
        public static object FromJson(string json, Type type) => Activator.CreateInstance(type);
        public static string ToJson(object of) => "{}";
        public static string ToJson(object of, bool pretty) => "{}";
        public static void FromJsonOverwrite(string json, object into) { }
    }
}
