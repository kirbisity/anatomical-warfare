using System;
using System.Globalization;
using System.Reflection;
using UnityEngine;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (next18) A built player's look numbers tried without a rebuild: <c>-hacsKnob Type.Field=value,Type.Field=value</c> sets public static float, int or bool fields of the
    /// showcase's types (Places.PlaceLookApplier.PageSkyExposure=-0.3, Places.PlaceRoundTree.Lobes=7) before the place is staged. A type is looked up in this assembly by its
    /// name under Hacs.Viewer.Showcase (with or without the namespace's rest). One of the viewer's own by its whole name (Hacs.Viewer.BodyRenderer.FadePosed). An unknown name is logged and skipped. Without the switch nothing changes.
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

        // Type.Field (a static) or Type.Static.Field (a field of a static's object: Places.PlaceWeatherLook.StormBreak.CloudLit), the type the longest name that is one
        private static bool Find(Assembly assembly, string path, out object owner, out FieldInfo field)
        {
            owner = null; field = null;
            string[] names = path.Split('.');
            for (int k = names.Length - 1; k >= 1; k--)
            {
                string typeName = string.Join(".", names, 0, k);
                Type type = assembly.GetType("Hacs.Viewer.Showcase." + typeName) ?? assembly.GetType(typeName) ?? typeof(BodyRenderer).Assembly.GetType(typeName);
                if (type == null) continue;
                field = type.GetField(names[k], BindingFlags.Public | BindingFlags.Static);
                for (int i = k + 1; field != null && i < names.Length; i++)
                {
                    owner = field.GetValue(owner);
                    field = owner?.GetType().GetField(names[i], BindingFlags.Public | BindingFlags.Instance);
                }
                return field != null;
            }
            return false;
        }

        /// <summary>(live1) The values now of "Type.Field,Type.Static.Field,...", as "name=value" joined by commas (unknown names as "name=?").</summary>
        public static string Get(string spec)
        {
            Assembly assembly = typeof(ShowcaseKnobs).Assembly;
            var parts = new System.Collections.Generic.List<string>();
            foreach (string name in spec.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                parts.Add(name + "=" + (Find(assembly, name.Trim(), out object owner, out FieldInfo f) ? System.Convert.ToString(f.GetValue(owner), CultureInfo.InvariantCulture) : "?"));
            return string.Join(",", parts);
        }

        public static void Set(string spec)
        {
            Assembly assembly = typeof(ShowcaseKnobs).Assembly;
            foreach (string pair in spec.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = pair.Split('=');
                if (kv.Length != 2 || !Find(assembly, kv[0], out object owner, out FieldInfo f)) { Debug.LogWarning("[knob] no field " + pair); continue; }
                object value;
                if (f.FieldType == typeof(float)) value = float.Parse(kv[1], CultureInfo.InvariantCulture);
                else if (f.FieldType == typeof(double)) value = double.Parse(kv[1], CultureInfo.InvariantCulture);
                else if (f.FieldType == typeof(int)) value = int.Parse(kv[1], CultureInfo.InvariantCulture);
                else if (f.FieldType == typeof(bool)) value = kv[1] == "1" || kv[1] == "true";
                else if (f.FieldType == typeof(string)) value = kv[1] == "null" ? null : kv[1];
                // (final, the canal town: a colour as r;g;b, the alpha kept)
                else if (f.FieldType == typeof(Color) && kv[1].Split(';') is string[] c && c.Length == 3)
                    value = new Color(float.Parse(c[0], CultureInfo.InvariantCulture), float.Parse(c[1], CultureInfo.InvariantCulture), float.Parse(c[2], CultureInfo.InvariantCulture), ((Color)f.GetValue(owner)).a);
                else { Debug.LogWarning("[knob] " + kv[0] + " is a " + f.FieldType.Name); continue; }
                f.SetValue(owner, value);
                Debug.Log("[knob] " + kv[0] + " = " + value);
            }
        }
    }
}
