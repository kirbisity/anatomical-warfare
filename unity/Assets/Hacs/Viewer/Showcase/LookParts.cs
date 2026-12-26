using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// (12-26, The Last Night) The picture's parts switched off one by one in the held editor, to name what draws a thing nobody can explain (a white place in the
    /// night's west sky stood through a dozen knobs of the sky): the tuner sets <see cref="Name"/> and calls <see cref="Off"/>, which hides every renderer whose shader's
    /// or object's name holds it ("bloom": the bloom of every volume; "flare": every lens flare; "lights": every light but the sky's); <see cref="On"/> brings all
    /// back; <see cref="List"/> writes what there is to <see cref="Out"/>. A tool of the tuning: nothing in the game calls it.
    /// </summary>
    public static class LookParts
    {
        public static string Name = "";
        public static string Out = "";
        private static readonly List<Renderer> Hidden = new List<Renderer>();
        private static readonly List<Behaviour> Stopped = new List<Behaviour>();
        private static readonly List<VolumeComponent> Stilled = new List<VolumeComponent>();

        public static void Off()
        {
            string name = (Name ?? "").ToLowerInvariant();
            if (name.Length == 0) return;
            if (name == "bloom")
            {
                foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                    if (v.profile != null && v.profile.TryGet(out Bloom b) && b.active) { b.active = false; Stilled.Add(b); }
                return;
            }
            if (name == "flare")
            {
                foreach (LensFlareComponentSRP f in Object.FindObjectsByType<LensFlareComponentSRP>(FindObjectsSortMode.None))
                    if (f.enabled) { f.enabled = false; Stopped.Add(f); }
                return;
            }
            if (name == "lights")
            {
                foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.enabled && l.type != LightType.Directional) { l.enabled = false; Stopped.Add(l); }
                return;
            }
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && Holds(r, name)) { r.enabled = false; Hidden.Add(r); }
        }

        public static void On()
        {
            foreach (Renderer r in Hidden) if (r != null) r.enabled = true;
            foreach (Behaviour b in Stopped) if (b != null) b.enabled = true;
            foreach (VolumeComponent c in Stilled) if (c != null) c.active = true;
            Hidden.Clear(); Stopped.Clear(); Stilled.Clear();
        }

        public static void List()
        {
            var count = new SortedDictionary<string, int>();
            foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled) continue;
                string key = r.GetType().Name + " " + (r.sharedMaterial != null && r.sharedMaterial.shader != null ? r.sharedMaterial.shader.name : "none");
                count[key] = count.TryGetValue(key, out int n) ? n + 1 : 1;
            }
            var text = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in count) text.Append(kv.Value).Append(' ').Append(kv.Key).Append('\n');
            text.Append(Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.enabled)).Append(" lights\n");
            text.Append(Object.FindObjectsByType<LensFlareComponentSRP>(FindObjectsSortMode.None).Count(f => f.enabled)).Append(" lens flares\n");
            foreach (Volume v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.profile != null) text.Append("volume ").Append(v.name).Append(": ").Append(string.Join(", ", v.profile.components.Where(c => c.active).Select(c => c.GetType().Name))).Append('\n');
            if (!string.IsNullOrEmpty(Out)) System.IO.File.WriteAllText(Out, text.ToString()); else Debug.Log(text.ToString());
        }

        private static bool Holds(Renderer r, string name)
        {
            if (r.name.ToLowerInvariant().Contains(name)) return true;
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.shader != null && m.shader.name.ToLowerInvariant().Contains(name)) return true;
            return false;
        }
    }
}
