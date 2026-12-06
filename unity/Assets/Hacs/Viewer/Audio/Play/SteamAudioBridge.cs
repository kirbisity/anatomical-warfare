using System;
using System.Reflection;
using UnityEngine;

namespace Hacs.Viewer.Audio
{
    /// <summary>
    /// Steam Audio (Valve's Unity package, com.valvesoftware.steamaudio) if the project has it, found by name so the sound compiles and plays
    /// without it: its source component on each pooled source (HRTF, occlusion and transmission by the scene's geometry, reflections), its
    /// listener component on the ear. Its distance attenuation and air absorption are left off: the page's decisions carry the distance (the
    /// level at the ear) and the air (the chain's low-pass). It renders only with its spatializer chosen (Project Settings, Audio: Steam Audio
    /// Spatializer) and the scene's geometry marked (Steam Audio Geometry) and exported; without, Unity's own panning plays the same sources.
    /// </summary>
    public static class SteamAudioBridge
    {
        private static bool _looked;
        private static Type _source, _listener;

        /// <summary>The package's source type is loaded and a spatializer plugin is chosen.</summary>
        public static bool Present
        {
            get
            {
                Look();
                return _source != null && !string.IsNullOrEmpty(AudioSettings.GetSpatializerPluginName());
            }
        }

        /// <summary>The spatializer plugin chosen in the project (empty: none, Unity's own panning).</summary>
        public static string Spatializer => AudioSettings.GetSpatializerPluginName() ?? "";

        private static void Look()
        {
            if (_looked) return;
            _looked = true;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                _source ??= assembly.GetType("SteamAudio.SteamAudioSource", false);
                _listener ??= assembly.GetType("SteamAudio.SteamAudioListener", false);
            }
        }

        /// <summary>Steam Audio's source on a pooled source's object (null without the package).</summary>
        public static Behaviour AddSource(GameObject on)
        {
            Look();
            if (_source == null) return null;
            var source = on.AddComponent(_source) as Behaviour;
            if (source == null) return null;
            Set(source, "directBinaural", true);
            Set(source, "distanceAttenuation", false);
            Set(source, "airAbsorption", false);
            Set(source, "occlusion", true);
            Set(source, "transmission", true);
            Set(source, "reflections", true);
            return source;
        }

        /// <summary>
        /// A source that nothing stands in front of (V3c: the crowd's points in the stands). The crowd covers the whole cavea, in plain sight from the sand;
        /// a point of it stands 7 m up and 9 m behind the podium wall, where the line to an ear on the sand can meet the seats' own stone. Its HRTF and
        /// reflections stay.
        /// </summary>
        public static void InPlainSight(Behaviour source)
        {
            if (source == null) return;
            Set(source, "occlusion", false);
            Set(source, "transmission", false);
        }

        /// <summary>Steam Audio's listener on the ear's object (its reflections' reverb), or null.</summary>
        public static Behaviour AddListener(GameObject on)
        {
            Look();
            if (_listener == null) return null;
            var listener = on.AddComponent(_listener) as Behaviour;
            if (listener != null) Set(listener, "applyReverb", true);
            return listener;
        }

        private static void Set(Component on, string field, bool value)
        {
            FieldInfo info = on.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance);
            if (info != null && info.FieldType == typeof(bool)) info.SetValue(on, value);
        }
    }
}
