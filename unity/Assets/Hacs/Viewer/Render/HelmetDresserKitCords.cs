using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The chin cord of a kit's hat (the ashigaru's iron jingasa, KitRecipes.Japan): the hat is the kit's, one mesh for all its men; its cord is laid taut on the man's own head, as the straw hat's is
    /// (<see cref="ChinCord"/>), once a lead and once a crowd template. Laid on a worker in a player: no cord till it is there. It goes with the hat when that is knocked off.
    /// </summary>
    public sealed partial class HelmetDresser
    {
        /// <summary>The kit's part it is tied to.</summary>
        private const string KitHat = "helmet.jingasa", KitBowl = "helmet.hoshi", KitMask = "helmet.mask";
        /// <summary>The head it is made for (m), a man's own over it as the scale.</summary>
        private const double KitRadius = 0.1025;
        /// <summary>Where it leaves the jingasa: by the padded ring, over the ears (Tools~ samurailine/jingasa.py).</summary>
        private static readonly ChinCord.Spec KitCordSpec = new ChinCord.Spec { Angle = 82, Height = 0.507, Reach = 0.8, Tube = 0.0036, Colour = 0xcfc6ae };

        private HelmetPiece _kitCord;
        private Material _kitCordLook;
        private readonly Dictionary<string, (InstanceBatch Batch, Mesh Mesh)> _kitCords = new Dictionary<string, (InstanceBatch, Mesh)>();
        private readonly List<InstanceBatch> _kitCordsUsed = new List<InstanceBatch>();
        /// <summary>Each man's cord's name, made once: his own, or his crowd template's.</summary>
        private string[] _kitCordKeys = System.Array.Empty<string>();

        /// <summary>A hat, or a bowl worn without a mask: a mask's cord is its own.</summary>
        private static bool Tied(BodyRenderer bodies, int i) => bodies.KitWears(i, KitHat) || bodies.KitWears(i, KitBowl) && !bodies.KitWears(i, KitMask);

        private void DrawKitCord(IFrameSource source, BodyRenderer bodies, HeadRenderer heads, int i)
        {
            if (heads == null || !Tied(bodies, i) || bodies.Culled(i)) return;
            bool crowd = bodies.CrowdMan(i);
            // (7 mm across: under a pixel where a crowd man is drawn on his far body)
            if (crowd && bodies.Far(i)) return;
            BoneFrame[] frames = bodies.FramesOf(i);
            if (frames == null) return;
            InstanceBatch batch = KitCordOf(source, heads, i, crowd);
            if (batch == null) return;
            double radius = source.Fighter(i).Body.Lengths[BodyRecord.HeadRadius];
            HelmetPlacement.Head(frames[Rig.Head], radius, _m, 0, radius / KitRadius);
            batch.Add(HelmetMeshes.ToUnity(_m), new Color32(255, 255, 255, 255));
        }

        /// <summary>His cord, laid on his head or his template's; null: not there yet, or no place found under his chin.</summary>
        private InstanceBatch KitCordOf(IFrameSource source, HeadRenderer heads, int i, bool crowd)
        {
            if (_kitCordKeys.Length != _keys.Length) _kitCordKeys = new string[_keys.Length];
            string key = _kitCordKeys[i];
            if (key != null && _kitCords.TryGetValue(key, out (InstanceBatch Batch, Mesh Mesh) made)) return made.Batch;
            int template = crowd ? heads.TemplateOf(i) : i;
            HeadGeometry g = crowd ? heads.CrowdLatticeOf(i) : heads.GeometryOf(i);
            if (g == null || template < 0) return null;
            key = _kitCordKeys[i] ??= (crowd ? "kitcord#crowd#" : "kitcord#lead#") + template;
            if (_kitCords.TryGetValue(key, out made)) return made.Batch;
            // (no sheet: a plain cotton cord)
            if (_kitCord == null) { _kitCord = ChinCord.Make(KitCordSpec, KitRadius, "kit:jingasa:cord", "headgear"); _kitCord.Sheet = ""; }
            if (!CrowdMade(key))
            {
                if (_crowdAsked.Contains(key)) return null;
                double ratio = source.Fighter(template).Body.Lengths[BodyRecord.HeadRadius] / KitRadius;
                var points = new float[g.Positions.Length];
                for (int k = 0; k < points.Length; k++) points[k] = (float)(g.Positions[k] / ratio);
                var head = new FitHead(points, g.Normals, g.Uvs, g.SkullVertices, true, KitRadius);
                HelmetPiece cord = _kitCord;
                if (!MakeCrowd(key, () => HelmetFit.Cord(cord, head, out float[] laid, out float[] normals) ? new ManFit { CordLaid = new[] { laid }, CordNormals = new[] { normals } } : null)) return null;
            }
            ManFit fit = _crowdFits[key];
            Mesh mesh = null;
            InstanceBatch batch = null;
            if (fit != null)
            {
                mesh = HelmetMeshes.Make(_kitCord, fit.CordLaid[0], fit.CordNormals[0]);
                batch = new InstanceBatch(mesh, _kitCordLook ??= _renderer.Meshes.MaterialFor(_kitCord), false);
                _kitCordsUsed.Add(batch);
            }
            _kitCords[key] = (batch, mesh);
            return batch;
        }

        private void FlushKitCords()
        {
            for (int k = 0; k < _kitCordsUsed.Count; k++) { _kitCordsUsed[k].Flush(); _kitCordsUsed[k].ResetStats(); }
        }

        /// <summary>The battle, or its men, are others: the meshes let go.</summary>
        private void ForgetKitCords()
        {
            foreach ((InstanceBatch Batch, Mesh Mesh) made in _kitCords.Values) if (made.Mesh != null) Object.DestroyImmediate(made.Mesh);
            _kitCords.Clear();
            _kitCordsUsed.Clear();
            _kitCordKeys = System.Array.Empty<string>();
            _kitCordLook = null;
        }
    }
}
