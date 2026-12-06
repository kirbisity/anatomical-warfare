using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Hacs.Sim;

namespace Hacs.Viewer.Showcase.Fx
{
    /// <summary>
    /// Every net of a fight, as arenaview.js updateNets keeps them (slice V3b): one hung from each hand that holds one, and each one thrown: opened from its bundle in the
    /// air, carried onto the man it catches until it has fouled on him, thrown off when he is free (left lying over him if he is out), then lying in the sand. What the
    /// physics says of the nets comes in the look packet (live/look.mjs lookNets); the cloth is <see cref="NetCloth"/>. No Unity objects: the tests run it bare.
    /// </summary>
    public sealed class NetField
    {
        // (arenaview.js NET_GATHER: thrown nets open from a bundle this fraction of their size; weapons.js NET.open)
        public const double Gather = 0.22, Open = 0.25;

        public sealed class Net
        {
            public string Key;
            public NetCloth Cloth;
            public bool Thrown;
        }

        public readonly List<Net> Nets = new List<Net>();
        private readonly HashSet<string> _live = new HashSet<string>();
        private readonly double[] _at = new double[3];
        /// <summary>Updates in which a net hung from a hand, flew, was on a man, lay on the sand (the proof and the tests read them); nets made in all.</summary>
        public int HeldUpdates, FlyingUpdates, WrappedUpdates, GroundUpdates, Made;

        private Net Find(string key)
        {
            foreach (Net net in Nets) if (net.Key == key) return net;
            return null;
        }

        private Net Add(string key)
        {
            var net = new Net { Key = key, Cloth = new NetCloth() };
            Nets.Add(net);
            Made++;
            return net;
        }

        public void Clear() { Nets.Clear(); }

        /// <summary>arenaview.js updateNets: the nets as the world has them now, each stepped <paramref name="dt"/> s among the men (indexed by their ids).</summary>
        public void Update(LookNets said, IReadOnlyList<NetMan> men, double dt)
        {
            _live.Clear();
            if (said != null)
            {
                foreach (int id in said.held)
                {
                    if (id < 0 || id >= men.Count) continue;
                    NetMan man = men[id];
                    string key = "held:" + id;
                    _live.Add(key);
                    Net net = Find(key);
                    // (netcloth.js holdingHand: his left hand)
                    _at[0] = man.X[P.LHand * 3]; _at[1] = man.X[P.LHand * 3 + 1]; _at[2] = man.X[P.LHand * 3 + 2];
                    if (net == null) { net = Add(key); net.Cloth.Lay(_at, hang: true); }
                    net.Cloth.Pin(_at);
                    HeldUpdates++;
                }
                foreach (LookNet thrown in said.nets)
                {
                    string key = "net:" + thrown.id;
                    _live.Add(key);
                    Net net = Find(key);
                    if (net == null)
                    {
                        // (the net in his hand is the one thrown)
                        net = Find("held:" + thrown.owner);
                        if (net != null) net.Key = key; else net = Add(key);
                        double spread = (NetCloth.Radius * (1 - Gather)) / Open;
                        net.Cloth.Lay(thrown.x, gather: Gather, velocity: thrown.v, spread: spread, yaw: thrown.id * 1.3, dt: 1.0 / 60);
                        net.Cloth.Pin(null);
                        net.Thrown = true;
                    }
                    NetCloth cloth = net.Cloth;
                    if (thrown.state == "wrapped" && thrown.target >= 0 && thrown.target < men.Count)
                    {
                        NetMan man = men[thrown.target];
                        if (cloth.Tangled != man) cloth.Tangle(man);
                        // (until it has caught on him, it is carried onto him)
                        if (cloth.Fouled.Count == 0) { _at[0] = thrown.x[0]; _at[1] = thrown.x[1] + 0.35; _at[2] = thrown.x[2]; cloth.Steer(_at, dt, 0.12); }
                        WrappedUpdates++;
                    }
                    else
                    {
                        // (freed, he throws it off; dead, it stays lying over him)
                        if (cloth.Tangled != null)
                        {
                            if (thrown.@out) cloth.Tangle(null);
                            else cloth.Shed(cloth.Tangled);
                        }
                        if (thrown.state == "flying") { cloth.Steer(thrown.x, dt, 0.06); FlyingUpdates++; }
                        else GroundUpdates++;
                    }
                }
            }
            for (int k = Nets.Count - 1; k >= 0; k--) if (!_live.Contains(Nets[k].Key)) Nets.RemoveAt(k);
            foreach (Net net in Nets) net.Cloth.Step(dt, men);
        }
    }

    /// <summary>
    /// The nets drawn (slice V3b): each cord a thin six-sided rod of hemp between its knots and a small ball at every knot, as arenaview.js buildNetView and drawNet draw
    /// them (rods of ROPE_NET.cord, balls of 0.45 x ROPE_NET.knot), in one mesh rebuilt each frame, lit and casting its shadow on the sand and the man under it.
    /// The men's points are the frame drawn; the nets are the look packet's last.
    /// </summary>
    public sealed class NetView
    {
        private const int Sides = 6;
        private readonly GameObject _root;
        private readonly Mesh _mesh;
        private readonly Material _material;
        private readonly MeshRenderer _renderer;
        public readonly NetField Field = new NetField();
        private readonly List<NetMan> _men = new List<NetMan>();
        private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        private readonly List<int> _i = new List<int>();
        private float _lastFight = float.NaN;
        private LiveJsFrames _bout;
        /// <summary>Nets drawn last frame, and the most knots and cords in the mesh so far.</summary>
        public int NetsNow, CordsDrawn;
        public bool On = true;

        public NetView(Transform parent)
        {
            _root = new GameObject("Nets") { hideFlags = HideFlags.DontSave };
            _root.transform.SetParent(parent, false);
            _mesh = new Mesh { name = "nets", hideFlags = HideFlags.DontSave };
            _mesh.MarkDynamic();
            _root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = _root.AddComponent<MeshRenderer>();
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            _material = new Material(lit != null ? lit : Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, name = "net hemp" };
            // (netcloth.js ROPE_NET.color, roughness 0.9)
            Color hemp = new Color32((byte)(NetCloth.Colour >> 16), (byte)(NetCloth.Colour >> 8 & 255), (byte)(NetCloth.Colour & 255), 255);
            // (the look is the port's own, D30: under the arena's sun the page's hemp read as gilt, so it is drawn a shade darker and duller)
            _material.SetColor("_BaseColor", hemp * new Color(0.62f, 0.6f, 0.58f, 1f));
            _material.SetFloat("_Smoothness", 0.05f);
            _material.SetFloat("_SpecularHighlights", 0f);
            _material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            _material.SetFloat("_Metallic", 0f);
            _material.SetFloat("_Cull", 0f);
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.On;
            _renderer.receiveShadows = true;
            _renderer.allowOcclusionWhenDynamic = false;
        }

        public void Destroy()
        {
            if (_root != null) Object.Destroy(_root);
            if (_mesh != null) Object.Destroy(_mesh);
            if (_material != null) Object.Destroy(_material);
        }

        /// <summary>A new bout: its nets are new nets.</summary>
        public void Clear()
        {
            Field.Clear();
            _lastFight = float.NaN;
            _mesh.Clear();
        }

        /// <summary>Each frame of a live bout: the men as drawn, the nets as last said, the cloths stepped by the fight's own seconds (main.js updateNets(dt x speed)), and drawn.</summary>
        public void Update(BattleViewer viewer, LiveWatch live)
        {
            LiveJsFrames bout = live != null ? live.Shown : null;
            FrameBuffer drawn = viewer != null ? viewer.Drawn : null;
            bool any = On && bout != null && drawn != null && bout.Nets != null && bout.Bodies != null;
            _root.SetActive(any);
            if (!any) { NetsNow = 0; return; }
            if (bout != _bout) { Clear(); _bout = bout; }
            float fight = viewer.Playback.Time;
            float dt = float.IsNaN(_lastFight) ? 0f : Mathf.Clamp(fight - _lastFight, 0f, 0.05f);
            _lastFight = fight;

            while (_men.Count < drawn.FighterCount) _men.Add(new NetMan { Id = _men.Count });
            for (int f = 0; f < drawn.FighterCount; f++)
            {
                NetMan man = _men[f];
                // (Unity's axes to the page's: z negated)
                for (int p = 0; p < 15; p++)
                {
                    int at = f * FrameBuffer.ParticleFloats + p * 3;
                    man.X[p * 3] = drawn.Particles[at]; man.X[p * 3 + 1] = drawn.Particles[at + 1]; man.X[p * 3 + 2] = -drawn.Particles[at + 2];
                }
                man.Out = FrameFlags.State(drawn.Flags[f]) == FrameFlags.Out;
            }
            foreach (LookBody body in bout.Bodies) if (body.id >= 0 && body.id < _men.Count) _men[body.id].Capsules = body.capsules;
            Field.Update(bout.Nets, _men, dt);
            Fill();
        }

        private void Fill()
        {
            _v.Clear(); _n.Clear(); _i.Clear();
            int cords = 0;
            foreach (NetField.Net net in Field.Nets)
            {
                NetCloth cloth = net.Cloth;
                for (int c = 0; c < cloth.CordA.Length; c++) { Rod(At(cloth, cloth.CordA[c]), At(cloth, cloth.CordB[c]), (float)NetCloth.Cord); cords++; }
                for (int k = 0; k < cloth.Count; k++) Ball(At(cloth, k), (float)(NetCloth.Knot * 0.45));
            }
            NetsNow = Field.Nets.Count;
            CordsDrawn = Mathf.Max(CordsDrawn, cords);
            _mesh.Clear();
            if (_v.Count == 0) return;
            _mesh.SetVertices(_v);
            _mesh.SetNormals(_n);
            _mesh.SetTriangles(_i, 0, false);
            _mesh.RecalculateBounds();
        }

        private static Vector3 At(NetCloth cloth, int knot) => new Vector3((float)cloth.X[knot * 3], (float)cloth.X[knot * 3 + 1], (float)-cloth.X[knot * 3 + 2]);

        private void Rod(Vector3 a, Vector3 b, float radius)
        {
            Vector3 along = b - a;
            float length = along.magnitude;
            if (length < 1e-6f) return;
            along /= length;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 other = Vector3.Cross(along, side);
            int first = _v.Count;
            for (int s = 0; s < Sides; s++)
            {
                float turn = s * (2f * Mathf.PI / Sides);
                Vector3 normal = side * Mathf.Cos(turn) + other * Mathf.Sin(turn);
                _v.Add(a + normal * radius); _n.Add(normal);
                _v.Add(b + normal * radius); _n.Add(normal);
            }
            for (int s = 0; s < Sides; s++)
            {
                int p = first + s * 2, q = first + (s + 1) % Sides * 2;
                _i.Add(p); _i.Add(q); _i.Add(p + 1);
                _i.Add(q); _i.Add(q + 1); _i.Add(p + 1);
            }
        }

        private static readonly Vector3[] BallWays = { Vector3.up, Vector3.right, Vector3.forward, Vector3.left, Vector3.back, Vector3.down };
        private static readonly int[] BallFaces = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };

        private void Ball(Vector3 at, float radius)
        {
            int first = _v.Count;
            foreach (Vector3 way in BallWays) { _v.Add(at + way * radius); _n.Add(way); }
            foreach (int corner in BallFaces) _i.Add(first + corner);
        }
    }
}
