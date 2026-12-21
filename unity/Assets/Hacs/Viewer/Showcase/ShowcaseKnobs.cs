using System;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (next18) A built player's look numbers tried without a rebuild: <c>-hacsKnob Type.Field=value,Type.Field=value</c> sets public static float, int or bool fields of the
    /// showcase's types (Places.PlaceLookApplier.PageSkyExposure=-0.3, Places.PlaceRoundTree.Lobes=7) before the place is staged. A type is looked up in this assembly by its
    /// name under Hacs.Viewer.Showcase (with or without the namespace's rest). An unknown name is logged and skipped. Without the switch nothing changes.
    /// </summary>
    public static class ShowcaseKnobs
    {
        private static bool _done;

        public static void FromCommandLine()
        {
            if (_done) return;
            _done = true;
            string[] args = global::Hacs.Prefs.EditorArgs.Get();
            for (int i = 0; args != null && i + 1 < args.Length; i++)
                if (args[i] == "-hacsKnob") Set(args[i + 1]);
        }

        public static void Set(string spec)
        {
            Assembly assembly = typeof(ShowcaseKnobs).Assembly;
            foreach (string pair in spec.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = pair.Split('=');
                int dot = kv[0].LastIndexOf('.');
                if (kv.Length != 2 || dot <= 0) { Debug.LogWarning("[knob] not Type.Field=value: " + pair); continue; }
                string typeName = kv[0].Substring(0, dot), field = kv[0].Substring(dot + 1);
                Type type = assembly.GetType("Hacs.Viewer.Showcase." + typeName) ?? assembly.GetType(typeName);
                FieldInfo f = type?.GetField(field, BindingFlags.Public | BindingFlags.Static);
                if (f == null) { Debug.LogWarning("[knob] no static field " + kv[0]); continue; }
                object value;
                if (f.FieldType == typeof(float)) value = float.Parse(kv[1], CultureInfo.InvariantCulture);
                else if (f.FieldType == typeof(double)) value = double.Parse(kv[1], CultureInfo.InvariantCulture);
                else if (f.FieldType == typeof(int)) value = int.Parse(kv[1], CultureInfo.InvariantCulture);
                else if (f.FieldType == typeof(bool)) value = kv[1] == "1" || kv[1] == "true";
                else { Debug.LogWarning("[knob] " + kv[0] + " is a " + f.FieldType.Name); continue; }
                f.SetValue(null, value);
                Debug.Log("[knob] " + kv[0] + " = " + value);
            }
        }
    }
}
