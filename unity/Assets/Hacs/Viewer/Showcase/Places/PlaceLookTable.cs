using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// The place table (PLAN-PLACES section 5): each of the 29 keys to the family planned for it, the family that draws it now and its override; the families'
    /// assets; the iPhone tier's URP asset. Kept in Places/Resources (PlaceLookApplier reads it by name, in the editor and in a player); PlaceLookBuilder makes it
    /// from <see cref="PlaceTableData.Default"/>. Without it the applier uses the default table and the families as code has them (PlaceFamily.FromRoot).
    /// </summary>
    [CreateAssetMenu(menuName = "Hacs/Place look table", fileName = "PlaceLookTable")]
    public sealed class PlaceLookTable : ScriptableObject
    {
        [Serializable]
        public sealed class Row
        {
            public string Key, Planned;
            /// <summary>The family that draws the key; null: the stand-in for <see cref="Planned"/> (PlaceFamilies.StandIn).</summary>
            public PlaceFamily Family;
            public PlaceLookOverride Override;
        }

        public PlaceFamily[] Families = Array.Empty<PlaceFamily>();
        public Row[] Rows = Array.Empty<Row>();
        /// <summary>The iPhone tier's URP asset (Showcase/Pipeline/ShowcasePhoneURP.asset); the PC tier's is the director's own.</summary>
        public RenderPipelineAsset PhonePipeline;

        public PlaceFamily Family(string id)
        {
            foreach (PlaceFamily f in Families) if (f != null && f.Id == id) return f;
            return null;
        }

        /// <summary>The table as the pure resolver reads it.</summary>
        public PlaceTableData ToData()
        {
            var data = new PlaceTableData();
            foreach (Row row in Rows)
            {
                if (row == null || string.IsNullOrEmpty(row.Key)) continue;
                data.Add(row.Key, row.Planned ?? "", row.Family != null ? row.Family.Id : null, row.Override != null ? row.Override.Data : default);
            }
            return data;
        }
    }
}
