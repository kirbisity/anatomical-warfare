using System.Collections.Generic;
using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// Puts each man's baked helmet, props and scabbards (<see cref="HelmetRenderer"/>) where the page does, for the frame shown (slice G4-W2): the head and hips matrices from the
    /// bones <see cref="BodyRenderer"/> last posed him with (<see cref="HelmetPlacement"/>), and the dress events of the replay (HRPL v7: <see cref="DressEvents"/>) taking the plume,
    /// the crest or the helmet off him from the frame they happened. A scabbard's hilt is left out while that weapon is in his main hand (render.js:4767). The baked pieces are keyed
    /// by the replay's key and the man's index ("duel/0": helmetbake.mjs); a man with none is left to G1's ellipsoid.
    /// </summary>
    public sealed class HelmetDresser
    {
        private readonly HelmetRenderer _renderer;
        private readonly double[] _m = new double[16];
        private IFrameSource _source;
        private string[] _keys = System.Array.Empty<string>();
        private List<DressEvent> _events = new List<DressEvent>();

        public HelmetDresser(HelmetMeshes meshes) { _renderer = new HelmetRenderer(meshes); }

        public HelmetRenderer Renderer => _renderer;
        public int Instances => _renderer.Instances;
        public int Calls => _renderer.Calls;

        private void Bind(IFrameSource source)
        {
            if (ReferenceEquals(_source, source)) return;
            _source = source;
            _keys = new string[source.FighterCount];
            for (int i = 0; i < _keys.Length; i++) _keys[i] = source.Key + "/" + i;
            _events = DressEvents.Of(source.Events);
        }

        /// <summary>Whether a helmet is baked for fighter <paramref name="i"/> of the source (so G1's ellipsoid is left out).</summary>
        public bool Draws(IFrameSource source, int i)
        {
            Bind(source);
            return i < _keys.Length && _renderer.Has(_keys[i]);
        }

        /// <summary>Draw the men of <paramref name="source"/> that have pieces baked, as they stand at <paramref name="frame"/> (the buffer <paramref name="posed"/> holds).</summary>
        public void Draw(IFrameSource source, BodyRenderer bodies, int frame)
        {
            Bind(source);
            if (source.Live) _events = DressEvents.Of(source.Events);
            FrameBuffer posed = bodies.Posed;
            _renderer.Begin();
            for (int i = 0; i < _keys.Length && posed != null; i++)
            {
                if (!_renderer.Has(_keys[i]) || bodies.Culled(i)) continue;
                BoneFrame[] frames = bodies.FramesOf(i);
                if (frames == null) continue;
                BodyRecord body = source.Fighter(i).Body;
                HelmetPlacement.Head(frames[Rig.Head], body.Lengths[BodyRecord.HeadRadius], _m);
                Matrix4x4 head = HelmetMeshes.ToUnity(_m);
                Vector3 pelvis = posed.Particle(i, Hacs.Sim.P.Pelvis);
                HelmetPlacement.Hips(frames[Rig.Pelvis], new D3(pelvis.x, pelvis.y, -pelvis.z), _m);
                Matrix4x4 hips = HelmetMeshes.ToUnity(_m);
                _renderer.Add(_keys[i], head, hips, HiddenOf(source, posed, i, frame));
            }
            _renderer.End();
        }

        /// <summary>The groups of man <paramref name="i"/> not drawn at <paramref name="frame"/>: what has come off him, and the hilt of a weapon he holds.</summary>
        public ulong HiddenOf(IFrameSource source, FrameBuffer posed, int i, int frame)
        {
            ulong mask = 0;
            int[] pieces = _renderer.PiecesOf(_keys[i]);
            HelmetMeshes meshes = _renderer.Meshes;
            for (int k = 0; k < pieces.Length; k++)
            {
                string group = meshes.File.Pieces[pieces[k]].Group;
                bool hide = false;
                if (group.StartsWith("hilt:", System.StringComparison.Ordinal))
                {
                    byte flags = posed.Flags[i];
                    if (FrameFlags.HasMain(flags) && posed.MainKind[i] < source.Weapons.Count)
                        hide = string.CompareOrdinal(source.Weapons[posed.MainKind[i]].Kind, 0, group, 5, group.Length - 5) == 0 && source.Weapons[posed.MainKind[i]].Kind.Length == group.Length - 5;
                }
                else
                {
                    for (int e = 0; e < _events.Count && !hide; e++)
                    {
                        DressEvent d = _events[e];
                        if (d.Kind != DressEventKind.Accessory || d.Fighter != i || d.Frame > frame) continue;
                        if (d.Helmet) hide = group == "headgear";
                        else hide = group.Length == 5 + d.Item.Length && group.StartsWith("prop:", System.StringComparison.Ordinal) && string.CompareOrdinal(group, 5, d.Item, 0, d.Item.Length) == 0;
                    }
                }
                if (hide) mask |= 1UL << meshes.GroupOf(pieces[k]);
            }
            return mask;
        }
    }
}
