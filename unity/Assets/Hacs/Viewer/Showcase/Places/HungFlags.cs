using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The flags of a place itself (the ensigns over a fort and at a ship's stern, the banners on a wall and over a camp: TownMesh.Flags) as cloth, by the
    /// same means as the armies' standards (FlagCloths, FlagField): each held where it was built, flying in the place's wind, as fine as it is near
    /// the eye. Stands under the place's parent and goes with it; where that parent moves (a ship that rolls), the flag's hold moves with it.
    /// </summary>
    public sealed class HungFlags : MonoBehaviour
    {
        private readonly List<(Vector3 top, Vector3 away, FlagKind kind)> _flags = new List<(Vector3, Vector3, FlagKind)>();
        private readonly List<string> _ids = new List<string>();
        private readonly List<float> _down = new List<float>();
        private readonly List<string> _names = new List<string>();
        private readonly List<Texture> _pictures = new List<Texture>();
        private readonly Dictionary<string, Texture2D> _read = new Dictionary<string, Texture2D>();
        private static readonly List<HungFlags> Live = new List<HungFlags>();

        /// <summary>
        /// The flag named <paramref name="id"/> (TownMesh.Hung.Id) stands <paramref name="metres"/> down its staff from where it was built (0: at the top): call it
        /// every frame with a growing number and the flag is run down, its cloth following. False where no such flag flies.
        /// </summary>
        public static bool Slide(string id, float metres)
        {
            bool any = false;
            foreach (HungFlags flags in Live)
                for (int i = 0; i < flags._ids.Count; i++)
                    if (flags._ids[i] == id) { flags._down[i] = Mathf.Max(0f, metres); any = true; }
            return any;
        }

        private void OnEnable() { if (!Live.Contains(this)) Live.Add(this); }
        private void OnDisable() => Live.Remove(this);
        private FlagCloths _cloths;
        private Material _material;

        public static HungFlags Hang(Transform parent, List<TownMesh.Hung> hung)
        {
            var go = new GameObject("Hung flags") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            var flags = go.AddComponent<HungFlags>();
            var kinds = new Dictionary<string, FlagKind>();
            foreach (TownMesh.Hung h in hung)
            {
                string key = h.W + " " + h.H + " " + h.Taper + " " + h.Bar + (h.Line ? " line " : " ") + h.Field + " " + h.Cross + " " + h.Stuff + (h.Torn != null ? " torn " + string.Join(",", h.Torn) : "");
                float[] torn = null;
                if (h.Torn != null && h.Torn.Length >= 2) { torn = new float[h.Torn.Length]; for (int k = 0; k < torn.Length; k++) torn[k] = (float)h.Torn[k]; }
                List<(float[] ring, Color32 colour)> pieces = null;
                // (a picture, where the look draws one: a white cloth under it, nothing painted in pieces)
                Texture2D picture = h.Picture != null && FlagCloths.CanPicture ? flags.Read(h.Picture) : null;
                if (picture != null) key = h.W + " " + h.H + " " + h.Taper + " " + h.Bar + " picture " + h.Picture + " " + h.Stuff + (h.Torn != null ? " torn " + string.Join(",", h.Torn) : "");
                if (h.Pieces != null && picture == null)
                {
                    pieces = new List<(float[], Color32)>();
                    foreach ((double[] Ring, string Surface) piece in h.Pieces)
                    {
                        var ring = new float[piece.Ring.Length];
                        for (int k = 0; k < ring.Length; k++) ring[k] = (float)piece.Ring[k];
                        pieces.Add((ring, Colour(piece.Surface)));
                        key += " " + piece.Surface + ":" + string.Join(",", piece.Ring);
                    }
                }
                if (!kinds.TryGetValue(key, out FlagKind kind))
                {
                    kinds[key] = kind = FlagCloths.Plain((float)h.W, (float)h.H, (float)h.Taper, h.Bar, FlagStuff.Named(h.Stuff), picture != null ? new Color32(255, 255, 255, 255) : Colour(h.Field), h.Cross != null && picture == null ? Colour(h.Cross) : (Color32?)null, pieces, torn, picture == null ? h.Layers : null);
                    if (h.Line) { kind.Hold = FlagHold.Bar; kind.Slack = 0; }
                }
                flags._ids.Add(h.Id);
                flags._down.Add(0f);
                flags._names.Add("a place's flag" + (h.Id != null ? " '" + h.Id + "'" : "") + ", " + h.W.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " by " + h.H.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " m" + (h.Taper > 0 ? ", tapered" : "") + (h.Bar ? ", on a bar" : "") + ", " + h.Field + (h.Cross != null ? " with " + h.Cross : "") + " (" + h.Stuff + ")" + (h.Picture != null ? ", picture " + h.Picture : "") + (h.Torn != null ? ", torn" : ""));
                flags._pictures.Add(picture);
                flags._flags.Add((new Vector3((float)h.Top.X, (float)h.Top.Y, (float)h.Top.Z), new Vector3((float)h.Out.X, (float)h.Out.Y, (float)h.Out.Z), kind));
            }
            return flags;
        }

        /// <summary>The image at <paramref name="name"/> under StreamingAssets/Content, with mipmaps, read once; null where it is not there or is no image.</summary>
        private Texture2D Read(string name)
        {
            if (_read.TryGetValue(name, out Texture2D made)) return made;
            made = null;
            try
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Content", name);
                if (System.IO.File.Exists(path))
                {
                    made = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name, hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                    if (!made.LoadImage(System.IO.File.ReadAllBytes(path), true)) { DestroyImmediate(made); made = null; }
                }
                if (made == null) Debug.LogWarning("[places] a flag's picture is not there: " + name + " (its painted pieces are drawn)");
            }
            catch (System.Exception e) { Debug.LogWarning("[places] a flag's picture could not be read: " + name + ": " + e.Message); made = null; }
            _read[name] = made;
            return made;
        }

        /// <summary>The colour of a cloth surface of the kit (its tint, a linear one, as the eye's), or linen's.</summary>
        private static Color32 Colour(string surface) =>
            PlaceKit.Surfaces.TryGetValue(surface ?? "", out PlaceKit.Surface s) ? (Color32)s.Tint.gamma : new Color32(235, 224, 204, 255);

        private void LateUpdate()
        {
            if (_flags.Count == 0) return;
            if (_cloths == null)
            {
                Shader shader = ShaderLookup.Find(BattleViewer.PropShader);
                if (shader == null) { enabled = false; return; }
                _material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                _cloths = new FlagCloths(_material, true);
            }
            Camera view = Camera.main;
            Vector3 eye = view != null ? view.transform.position : WeaponRenderer.Eye;
            _cloths.Begin();
            Transform t = transform;
            for (int i = 0; i < _flags.Count; i++)
            {
                Vector3 top = t.TransformPoint(_flags[i].top), away = t.TransformDirection(_flags[i].away), down = -t.up;
                away -= down * Vector3.Dot(away, down);
                if (away.sqrMagnitude < 1e-6f) continue;
                away.Normalize();
                top += down * _down[i];
                _cloths.Hang(i, _flags[i].kind, new FlagPose { X = top.x, Y = top.y, Z = top.z, DownX = down.x, DownY = down.y, DownZ = down.z, OutX = away.x, OutY = away.y, OutZ = away.z }, new Color32(255, 255, 255, 255), _pictures[i], _names[i]);
            }
            _cloths.End(null, eye);
        }

        private void OnDestroy()
        {
            _cloths?.Free();
            foreach (Texture2D read in _read.Values) if (read != null) { if (Application.isPlaying) Destroy(read); else DestroyImmediate(read); }
            _read.Clear();
            if (_material != null) { if (Application.isPlaying) Destroy(_material); else DestroyImmediate(_material); }
        }
    }
}
