using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hacs.Game.Host;
using Hacs.Game.Modes;
using UnityEditor;
using UnityEngine;

namespace Hacs.Viewer.Editor
{
    /// <summary>
    /// The weapon roster's pictures (GameAssets/portraits/weapons.png and weapons.json): every weapon and shield of the roster drawn from its own mesh by <see cref="WeaponPicture"/>,
    /// again whenever a mesh, a colour or the roster changes. Menu: Hacs > Draw the weapon pictures, or
    ///   Unity.exe -batchmode -nographics -projectPath unity -executeMethod Hacs.Viewer.Editor.WeaponPictures.Bake -quit
    /// </summary>
    public static class WeaponPictures
    {
        private const string Folder = "Assets/Hacs/GameAssets/portraits/";

        [MenuItem("Hacs/Draw the weapon pictures")]
        public static void Bake()
        {
            string data = Path.Combine(Application.dataPath, "Hacs", "Sim", "Data");
            GameContent content = GameContent.FromData(name => File.ReadAllText(Path.Combine(data, name)));
            var ids = new List<string>();
            foreach (WeaponEntry entry in content.Rosters.Weapons()) ids.Add(entry.Id);
            WeaponMeshFile meshes = WeaponMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Weapons", "weaponmeshes.bytes")));
            Color32[] top = WeaponPicture.Sheet(meshes, ids, out int width, out int height, out List<string> missing);
            // (a texture's rows run from the foot)
            var pixels = new Color32[top.Length];
            for (int y = 0; y < height; y++) Array.Copy(top, y * width, pixels, (height - 1 - y) * width, width);
            var sheet = new Texture2D(width, height, TextureFormat.RGB24, false);
            sheet.SetPixels32(pixels);
            File.WriteAllBytes(Folder + "weapons.png", sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
            File.WriteAllText(Folder + "weapons.json", Json(ids, missing, width, height), new UTF8Encoding(false));
            AssetDatabase.Refresh();
            Debug.Log("[weapon pictures] " + ids.Count + " drawn, " + width + "x" + height + (missing.Count > 0 ? "; no mesh for " + string.Join(", ", missing) : ""));
        }

        /// <summary>The sheet's index, as the armour sets' (sets.json): the cell, the cells across, the keys in cell order. A weapon with no mesh has an empty key.</summary>
        public static string Json(IReadOnlyList<string> ids, ICollection<string> missing, int width, int height)
        {
            var text = new StringBuilder();
            text.Append("{\"file\":\"weapons.png\",\"w\":").Append(WeaponPicture.Width).Append(",\"h\":").Append(WeaponPicture.Height).Append(",\"columns\":").Append(WeaponPicture.Columns)
                .Append(",\"width\":").Append(width).Append(",\"height\":").Append(height).Append(",\"keys\":[");
            for (int i = 0; i < ids.Count; i++) text.Append(i > 0 ? "," : "").Append('"').Append(missing.Contains(ids[i]) ? "" : "weapon:" + ids[i]).Append('"');
            return text.Append("]}").ToString();
        }
    }
}
