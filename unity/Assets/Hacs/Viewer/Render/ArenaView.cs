using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// The ground and its features (a few GameObjects: the ring's posts and ropes, the far hills), rebuilt for each fight. They share the one
    /// material, each its colour in a property block (the shader's instanced _Color): nothing made per feature outlives the fight.
    /// </summary>
    public sealed class ArenaView
    {
        private static readonly int ColourId = Shader.PropertyToID("_Color");
        private readonly Transform _root;
        private readonly Material _material;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Mesh _box = ViewerMeshes.Box(), _ball = ViewerMeshes.Ball(), _limb = ViewerMeshes.Limb();

        /// <summary>The features' renderers now standing (for tests).</summary>
        public int Features => _root.childCount;

        public ArenaView(Transform parent, Material material)
        {
            var go = new GameObject("Arena");
            go.transform.SetParent(parent, false);
            _root = go.transform;
            _material = material;
        }

        public void Build(ArenaInfo arena)
        {
            for (int i = _root.childCount - 1; i >= 0; i--) { if (Application.isPlaying) Object.Destroy(_root.GetChild(i).gameObject); else Object.DestroyImmediate(_root.GetChild(i).gameObject); }
            // the floor: a slab far wider than any camera sees (the JS plain is a painted floor with far hills; the ring's is the dark floor 1.5 m under its canvas)
            Add(_box, new Vector3(0, arena.GroundY - 0.05f, 0), Quaternion.identity, new Vector3(6000f, 0.1f, 6000f), arena.Ground, false);
            if (!arena.Ring)
            {
                // the field itself, a shade lighter than the floor, as far as the arena's edge
                Color32 field = Lighten(arena.Ground, 1.08f);
                Add(_box, new Vector3(0, -0.01f, 0), Quaternion.identity, new Vector3(arena.HalfX * 2f, 0.03f, arena.HalfZ * 2f), field, false);
            }
            foreach (ArenaFeature f in arena.Features)
            {
                switch (f.Kind)
                {
                    case FeatureKind.Dome:
                        Add(_ball, f.P0, Quaternion.identity, new Vector3(f.Radius, f.P1.y, f.Radius), f.Colour, true);
                        break;
                    case FeatureKind.Bar:
                    {
                        Vector3 d = f.P1 - f.P0;
                        if (d.sqrMagnitude < 1e-8f) break;
                        Add(_limb, f.P0, Quaternion.FromToRotation(Vector3.up, d.normalized), new Vector3(f.Radius, d.magnitude, f.Radius), f.Colour, true);
                        break;
                    }
                    case FeatureKind.Box:
                        Add(_box, f.P0, Quaternion.identity, new Vector3(f.P1.x * 2f, f.P1.y * 2f, f.P1.z * 2f), f.Colour, true);
                        break;
                }
            }
        }

        private void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Color32 colour, bool casts)
        {
            var go = new GameObject("Feature");
            go.transform.SetParent(_root, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            _block.SetColor(ColourId, colour);
            renderer.SetPropertyBlock(_block);
            renderer.shadowCastingMode = casts ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = true;
        }

        private static Color32 Lighten(Color32 c, float k) => new Color32((byte)Mathf.Min(255, c.r * k), (byte)Mathf.Min(255, c.g * k), (byte)Mathf.Min(255, c.b * k), 255);
    }
}
