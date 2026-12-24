using System;
using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// A staged place's set dressing (lane 4, flagship places): what stands round the fought floor that is true to the place and its period (houses round a square,
    /// a city wall and its gate, a fort's bastion, a water town's canal and bridge, a fishing beach, a container quay, a hall), from PlaceKit's shapes in the project's
    /// scanned surfaces. Every piece stands outside the floor and the margin the sim reads (PlaceDress.Keep); a tall piece that comes between the camera and the fight
    /// draws its shadow only (<see cref="ClearView"/>). Decoration only: no colliders, no solids, the sim is never asked. Judged against reference-images/architecture
    /// and battlefields (photo-index.md): Maidstone's timber-framed square, the Zhejiang canal towns, the Daedongmun gate, the Zeelandia brick bastion, the Rhodes and
    /// Malta limestone, the Edo samurai residences' white walls and gates.
    /// </summary>
    public sealed partial class PlaceDressing : IDisposable
    {
        public readonly string Key;
        public GameObject Root { get; private set; }
        public readonly PlaceKit Kit = new PlaceKit();
        public int Pieces { get; private set; }
        public long Triangles => Kit.Triangles;
        public int Renderers => Kit.Renderers;
        public string Summary => Pieces + " pieces, " + Renderers + " renderers, " + Triangles + " triangles" + (_lights > 0 ? ", " + _lights + " lamps" : "");
        private readonly float _hx, _hz;
        private readonly Func<float, float, float> _ground;
        private readonly System.Random _random;
        private int _lights;
        private readonly System.Collections.Generic.List<Light> _lamps = new System.Collections.Generic.List<Light>();

        /// <summary>The landscape layer's plan (PlaceLandscape), or null: its buildings stand with the dressing when its Buildings piece is on.</summary>
        private readonly PlaceLandscape.Plan _landscape;

        /// <summary>Plan (no Unity objects yet) the dressing of <paramref name="key"/> round a floor of half sizes on <paramref name="ground"/> (the height at Unity x, z);
        /// <paramref name="landscape"/>: the landscape layer's plan, whose buildings stand with it.</summary>
        public PlaceDressing(string key, double halfX, double halfZ, Func<float, float, float> ground, PlaceLandscape.Plan landscape = null, string level = null)
        {
            Key = key;
            Level = level;
            _landscape = landscape;
            _hx = (float)halfX; _hz = (float)halfZ;
            _ground = ground ?? ((x, z) => 0f);
            _random = new System.Random(Hash(key));
            Kit.GlowGain = PlaceLookApplier.WeatherLook(Key)?.Glow ?? 1f;
            // (final, Edo pass 1: the thrown light's strength is the finish's own (Spill) where it gives one; else the paper's glow where that is over 1, as it was.
            // The blue hour's paper at half its old glow had switched every pool off)
            { float own = PlaceLookApplier.WeatherLook(Key)?.Spill ?? 0f; _spillLight = own > 0f ? own : Kit.GlowGain > 1f ? Kit.GlowGain : 0f; }
            Kit.GlowWarm = PlaceLookApplier.WeatherLook(Key)?.GlowWarm ?? 1f;
            Plan();
        }

        /// <summary>Stand the planned pieces under <paramref name="parent"/>.</summary>
        public void Stand(Transform parent)
        {
            Root = new GameObject("Place dressing " + Key) { hideFlags = HideFlags.DontSave };
            Root.transform.SetParent(parent, false);
            Pieces = Kit.Build(Root.transform);
            foreach (LampAt l in _planLamps) MakeLamp(l);
            ShadowNearest();
            MakeSpill();
            MakeCanalWater();
        }

        /// <summary>Keep the fight in view (PlaceKit.ClearView).</summary>
        public int ClearView(Vector3 eye, Vector3 aim) => Kit.ClearView(eye, aim);

        /// <summary>The place's lamps lit again after the director's look has put out every light but the sun.</summary>
        public void LampsOn(float gain = 1f) { foreach (Light l in _lamps) if (l != null) { l.enabled = true; l.intensity = l.range > 0 ? _lampIntensity[l] * gain : l.intensity; } }
        private readonly System.Collections.Generic.Dictionary<Light, float> _lampIntensity = new System.Collections.Generic.Dictionary<Light, float>();

        private static int Hash(string s) { int h = 17; foreach (char c in s ?? "") h = h * 31 + c; return h; }
        private float R(float a, float b) => a + (float)_random.NextDouble() * (b - a);
        private int Pick(int n) => _random.Next(n);

        // ---- the ground under a piece

        private float Low(Vector3 at, float w, float d, float yaw)
        {
            float low = float.MaxValue;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                {
                    Vector3 p = at + Quaternion.Euler(0, yaw, 0) * new Vector3(i * w / 2, 0, j * d / 2);
                    low = Mathf.Min(low, _ground(p.x, p.z));
                }
            return low;
        }

        private Vector3 On(float x, float z) => new Vector3(x, _ground(x, z), z);

        /// <summary>Whether a footprint of radius r at (x, z) keeps out of the floor's rectangle.</summary>
        private bool Free(float x, float z, float r) => !PlaceDress.Kept(x, z, _hx, _hz, r);

        // ---- the plan, by place

        /// <summary>(desert 4) The level fought on the place (null: none): what it alone stands is PlaceVariants'.</summary>
        public readonly string Level;

        /// <summary>(desert 4) A named piece of a shared place's dressing (PlaceVariants), stood in its list's order (one stream of chances: a level's own pieces come last).</summary>
        private void Piece(string name)
        {
            switch (Key + ":" + name)
            {
                case "mobei:gers": Gers(34, 16); break;
                case "mobei:wagon ring": WagonLaager(30, true); break;
                case "mobei:trunks": Trunks(6); break;
                case "mobei:ming camp": SteppeCamp(); break;
                case "mobei:post fort": SteppeFort(); break;
                case "canaltown:town": Canal(); break;
                default: throw new InvalidOperationException("no dressing piece " + name + " at " + Key);
            }
        }

        private void Plan()
        {
            PlaceVariants.Variant variant = PlaceVariants.Of(Key, Level);
            if (variant != null) foreach (string piece in variant.Pieces) Piece(piece);
            switch (Key)
            {
                case "town": Town(); break;
                case "cajamarca": Cajamarca(); break;
                case "edoMansion": Edo(); break;
                case "pyongyang": case "pyongyangtown": Korea(); break;
                case "coastFort": case "coastVillage": case "hospitallerFort": case "dunnottar": Coast(); break;
                case "port": Port(); break;
                case "subway": Subway(); break;
                case "stadium": Arena(); break;
                // (the landscape layer on: no fence (the owner's rule: natural edges), its hamlets stand beyond)
                case "meadow": Village("tudor", 30, 7, true); if (_landscape == null) Fences(28); Haystacks(6, 30); break;
                case "agincourt": Village("tudor", 45, 5, false); Baggage(30, true); break;
                case "cerignola": Masserie(); Vines(); break;
                case "catalaunian": WagonLaager(6, true); Camp(6); break;
                case "carrhae": MudVillage(110, true); Beehives(40, 10); Baggage(64, true); Trunks(10); break;
                case "plain": Trunks(8); Farmyard(); LoneTree(-52f, _hz + 75f, 1f); LoneTree(80f, _hz + 130f, 0.8f); break;
                // (the landscape layer's buildings on: the web's own Lingnan row and hill forts (PlaceLandscape.PlannedSites) in place of the stand-in village)
                case "pearlRiver": if (!Builds) Village("jiangnan", 30, 6, false, far: true); if (!PlaceLandscape.SeaGivesWay(Key)) Paddies(); break;
                case "lastgate": CastleGate(); break;
                case "stage": Yard(); break;
                case "ring": RingCrowd(); break;
            }
            Sea();
            if (Builds) Landscape();
        }

        // (the landscape layer's buildings are on)
        private bool Builds => _landscape != null && _landscape.Has(PlaceLandscape.Piece.Buildings);

        /// <summary>The landscape layer's buildings (PlaceLandscape.Site): its houses in their styles and its hill forts, each on its pad.</summary>
        private void Landscape()
        {
            foreach (PlaceLandscape.Site s in _landscape.Sites)
            {
                if (s.Style == "fort") HillFort((float)s.X, (float)s.Z, (float)s.Radius, (float)s.Yaw);
                else if (s.Style == "castle") Castle((float)s.X, (float)s.Z, (float)s.Radius, (float)s.Yaw);
                else if (s.Style == "church") Church((float)s.X, (float)s.Z, (float)s.Yaw);
                else House(s.Style, (float)s.X, (float)s.Z, (float)s.Width, (float)s.Depth, s.Storeys, (float)s.Yaw);
            }
        }

        /// <summary>
        /// A hill fort on its mound (props/pearlriver.js hillFort: the Four Forts north of Canton): a ring of grey brick wall with crenels round the top, a two-eaved gate
        /// tower facing <paramref name="yaw"/>'s way (the field), and the camps' banners along the wall. The mound is the land's (PlaceLandscape.Mound).
        /// </summary>
        private void HillFort(float x, float z, float radius, float yaw)
        {
            Kit.Begin("hill fort");
            const int segments = 28;
            const float high = 3.4f, thick = 0.9f;
            Vector3 middle = On(x, z);
            for (int k = 0; k < segments; k++)
            {
                float a0 = k * 2f * Mathf.PI / segments, a1 = (k + 1) * 2f * Mathf.PI / segments, am = (a0 + a1) / 2f;
                var at = new Vector3(x + Mathf.Sin(am) * radius, 0f, z + Mathf.Cos(am) * radius);
                float len = 2f * radius * Mathf.Sin(Mathf.PI / segments) + 0.1f;
                // (its foot a metre into the mound, where the ring meets the slope)
                at.y = Mathf.Min(_ground(at.x, at.z), middle.y) - 1f;
                float turn = am * Mathf.Rad2Deg;
                // (the segment's length along the ring: its local x the tangent when turned by its angle about the middle)
                Kit.Box("lingnan-brick", at, new Vector3(len, high + 1f, thick), turn);
                if (k % 2 == 0) Kit.Box("lingnan-brick", at + Vector3.up * (high + 1f), new Vector3(len * 0.5f, 0.6f, thick), turn);
                if (k % 7 == 3)
                {
                    // (a banner on its pole over the wall: the Green Standard's and the Banners' colours)
                    Vector3 pole = at + Vector3.up * (high + 1f);
                    Kit.Pole("darkwood", pole, pole + Vector3.up * 5f, 0.06f, 0.05f, 5);
                    Kit.Box(k % 14 == 3 ? "redcloth" : "bluecloth", pole + Vector3.up * 3.6f + Quaternion.Euler(0, turn, 0) * Vector3.right * 0.75f, new Vector3(1.5f, 1.3f, 0.04f), turn);
                }
            }
            // (the gate tower: a hall over the gate on the wall's line, toward the field, two eaves of grey tile)
            Vector3 face = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 gate = new Vector3(x, 0, z) + face * radius;
            gate.y = Mathf.Min(_ground(gate.x, gate.z), middle.y) - 1f;
            Kit.Box("lingnan-brick", gate, new Vector3(7f, high + 2.2f, 4.5f), yaw);
            Kit.Box("dark", gate + face * 2.3f + Vector3.up * 1f, new Vector3(2.4f, 3f, 0.1f), yaw);
            Vector3 hall = gate + Vector3.up * (high + 2.2f);
            Kit.Box("darkwood", hall, new Vector3(6f, 2.6f, 3.8f), yaw);
            Kit.Hip("jn-tiles", hall + Vector3.up * 1.5f, 5.6f, 8.2f, 0, 0.8f, 0.9f, yaw + 90f);
            Kit.Hip("jn-tiles", hall + Vector3.up * 2.6f, 4.4f, 6.8f, 0, 1.6f, 0.7f, yaw + 90f);
        }

        /// <summary>
        /// (the meadow's variants: Azincourt's) A small castle of the fourteenth century, seen from far: a curtain wall about a yard <paramref name="radius"/> m in half
        /// width with a round tower under a cone at each corner, a gatehouse toward <paramref name="yaw"/>, and a tall round keep inside the far corner. Grey stone,
        /// dark roofs; a few merlons on the keep, none on the curtain (a few pixels at its distance).
        /// </summary>
        private void Castle(float x, float z, float radius, float yaw)
        {
            Kit.Begin("castle");
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            Vector3 middle = On(x, z);
            Vector3 At(float u, float w) { Vector3 p = new Vector3(x, 0, z) + turn * new Vector3(u, 0, w); p.y = Mathf.Min(_ground(p.x, p.z), middle.y) - 1.5f; return p; }
            const float wall = 8f, thick = 1.8f;
            for (int side = 0; side < 4; side++)
            {
                bool along = side < 2;
                float sign = side % 2 == 0 ? 1f : -1f;
                Kit.Box("stone", along ? At(0, sign * radius) : At(sign * radius, 0), along ? new Vector3(2 * radius, wall + 1.5f, thick) : new Vector3(thick, wall + 1.5f, 2 * radius), yaw);
                Vector3 corner = At(sign * radius, (side < 2 ? 1f : -1f) * radius);
                Kit.Cylinder("stone", corner, 3.2f, wall + 5f, 10);
                Kit.Cone("tiles", corner + Vector3.up * (wall + 5f), 3.6f, 4.5f, 10);
            }
            // (the gatehouse on the front wall, a dark arch in it)
            Vector3 gate = At(0, radius);
            Kit.Box("stone", gate, new Vector3(8f, wall + 5f, 5f), yaw);
            Kit.Box("dark", gate + turn * Vector3.forward * 2.55f + Vector3.up * 1.5f, new Vector3(3f, 4f, 0.1f), yaw);
            Kit.Gable("tiles", "stone", gate + Vector3.up * (wall + 5f), 5f, 8f, 0, 2.4f, 0.3f, yaw + 90f, 0.2f);
            // (the keep: the donjon over the far corner, the tallest thing for a mile)
            Vector3 keep = At(-radius * 0.45f, -radius * 0.45f);
            const float high = 23f, round = 5.6f;
            Kit.Cylinder("stone", keep, round, high, 14);
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI * 2f / 10f;
                Kit.Box("stone", keep + new Vector3(Mathf.Sin(a) * (round - 0.4f), high, Mathf.Cos(a) * (round - 0.4f)), new Vector3(1.5f, 1.1f, 0.7f), a * Mathf.Rad2Deg);
            }
            Kit.Cone("tiles", keep + Vector3.up * high, round - 1.2f, 6f, 14);
            // (the hall against the back wall)
            Vector3 hall = At(radius * 0.3f, -radius * 0.55f);
            Kit.Box("stone", hall, new Vector3(radius * 0.9f, wall + 3f, 7f), yaw);
            Kit.Gable("tiles", "stone", hall + Vector3.up * (wall + 3f), 7f, radius * 0.9f, 0, 3.2f, 0.3f, yaw + 90f, 0.2f);
        }

        /// <summary>The water the stage carved the land down for (PlaceDress.SeaSide): one level sheet past the shore, out to the far land's reach.</summary>
        private void Sea()
        {
            PlaceDress d = PlaceDress.For(Key);
            if (d.SeaSide == 0 || Key == "port" || Key == "canaltown" || PlaceLandscape.SeaGivesWay(Key)) return;
            float shore = _hz + (float)PlaceDress.Keep + (float)d.SeaFrom;
            float width = d.SeaWidth > 0 ? (float)d.SeaWidth + 6f : 3000f;
            Kit.Begin("water", low: true, cast: false);
            Kit.Flat(d.SeaSurface, new Vector3(0, (float)d.SeaLevel, d.SeaSide * (shore - 6f + width / 2)), 4000f, width, 0f);
        }

        // ---- buildings

        /// <summary>
        /// A house in a style, its front (local +z) facing <paramref name="yaw"/>'s way out of the street: <paramref name="width"/> along the street, <paramref name="depth"/> back
        /// from it, <paramref name="storeys"/> high. Its foot sits on the lowest ground under it, its walls going a metre below.
        /// </summary>
        /// <summary>(final) An Edo hall's lit screens' light on its verandah's boards, the snow before it and its verandah roof's underside (shares of the screens').</summary>
        public static float EdoBoards = 0.18f, EdoSnow = 0.45f, EdoEaves = 0.8f;

        public void House(string style, float x, float z, float width, float depth, int storeys, float yaw, float lift = 0f)
        {
            // (round 2: a one-storey "tudor" is the web's cottage (props/rural.js ruralCottage): the meadow's and Agincourt's villages and the landscape's hamlets)
            if (style == "tudor" && storeys <= 1) style = "cottage";
            var foot = new Vector3(x, 0, z);
            foot.y = Low(foot, width, depth, yaw) - 0.05f + lift;
            Kit.Begin(style + " house");
            Kit.AgeGround = foot.y;
            float storey = style == "hut" || style == "fisher" ? 2.4f : style == "hanok" || style == "edo" ? 2.9f : 3.0f;
            float wall = storey * storeys;
            Vector3 down = Vector3.down * 1f;
            Vector3 front = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            switch (style)
            {
//          // (12-21: a one-storey "tudor" is the web's cottage: the meadow's and Agincourt's villages and the landscape layer's hamlets)
//          if (style == "tudor" && storeys <= 1) style = "cottage";

                case "cottage":
                {
                    // (12-21, props/rural.js ruralCottage: a rubble plinth, limewashed daub walls, oak framing on most (corner posts, sill, mid rail and wall plate, posts at each opening,
                    // corner braces, the gables' king post and struts), small casements with oak surrounds and plank shutters, a ledged plank door over a stone step, a thick steep
                    // long-straw thatch (50 degrees, 0.42 m at the eaves, rolled over, overhanging the gables) with a straw ridge roll, a stone stack through the ridge near one gable with
                    // cap and pot. One storey: the footprint is width by a span of a third of depth, clamped (the web's 4.4 by 3.0). The same three Pick(3) draws as the old "tudor")
                    bool framed = Pick(3) != 0;
                    int chimneyEnd = Pick(3) == 0 ? -1 : 1;
                    int variant = Pick(3);
                    string limewash = variant == 1 ? "whitewash" : "plaster";
                    const string oak = "darkwood";
                    const float plinth = 0.45f, top = 2.45f;
                    float hw = width / 2f, hd = Mathf.Clamp(depth * 0.32f, 1.5f, 2.0f);
                    float ridgeInner = top + hd * Mathf.Tan(50f * Mathf.Deg2Rad);
                    // the rubble plinth (a little proud of the wall, down into the ground) and the limewashed walls on it
                    Kit.Box("rubble", foot + down, new Vector3(2f * hw + 0.12f, 1f + plinth, 2f * hd + 0.12f), yaw);
                    Kit.Box(limewash, foot + Vector3.up * plinth, new Vector3(2f * hw, top - plinth, 2f * hd), yaw);
                    // (live3: the splash and damp at the wall's foot, a grimy band over the plinth, and the drip line under the eaves' edge)
                    Kit.Box("grime", foot + Vector3.up * (plinth - 0.02f), new Vector3(2f * hw + 0.02f, 0.38f, 2f * hd + 0.02f), yaw);
                    // (live7: the soil darkened round the foot, where the eaves drip and the grass is trodden: the house sits in the land)
                    Kit.Contact(foot, hw + 0.06f, hd + 0.06f, yaw, _ground);
                    if (framed)
                        for (int cx = -1; cx <= 1; cx += 2)
                            for (int cz = -1; cz <= 1; cz += 2)
                                Kit.Box(oak, foot + along * (cx * hw) + front * (cz * hd) + Vector3.up * plinth, new Vector3(0.17f, top - plinth, 0.17f), yaw);

                    // one wall of it in its own frame (the web's: x along the wall, z out of it, door on the front): turn about the middle, how far out it stands, its half width,
                    // its casements {x, sill, width, height, shutters}, whether it has the door, whether it is a gable
                    void CottageFace(float turn, float at, float half, float[][] windows, bool hasDoor, bool gable)
                    {
                        float fy = yaw + turn;
                        Quaternion spin = Quaternion.Euler(0, fy, 0);
                        Vector3 Q(float px, float py, float pz) => foot + spin * new Vector3(px, py, at + pz);
                        // (the web's ruralBox: width, height, depth, then the middle)
                        void Bc(string surf, float bw, float bh, float bd, float px, float pyc, float pz) => Kit.Box(surf, Q(px, pyc - bh / 2f, pz), new Vector3(bw, bh, bd), fy);
                        const float doorW = 1.0f, doorBottom = 0.15f, doorTop = 1.95f;
                        var openings = new System.Collections.Generic.List<float[]>();
                        foreach (float[] wd in windows) openings.Add(new[] { wd[0] - wd[2] / 2f, wd[1], wd[0] + wd[2] / 2f, wd[1] + wd[3] });
                        if (hasDoor) openings.Add(new[] { -doorW / 2f, doorBottom, doorW / 2f, doorTop });
                        bool Blocked(float xa, float xb, float yy)
                        {
                            foreach (float[] o in openings) if (xb > o[0] && xa < o[2] && yy > o[1] - 0.1f && yy < o[3] + 0.1f) return true;
                            return false;
                        }
                        bool InOpening(float px) { foreach (float[] o in openings) if (px > o[0] && px < o[2]) return true; return false; }

                        if (gable)
                            Kit.Tri(limewash, Q(-half, top, 0f), Q(half, top, 0f), Q(0f, ridgeInner - 0.04f, 0f), spin * Vector3.forward);
                        foreach (float[] wd in windows)
                        {
                            float wx = wd[0], sill = wd[1], ww = wd[2], wh = wd[3], y1 = sill + wh;
                            // the casement: dark leaded glass in an oak surround with a mullion, a sloped sill and a lintel
                            Bc("dark", ww, wh, 0.02f, wx, sill + wh / 2f, 0.02f);
                            Bc(oak, ww + 0.2f, 0.07f, 0.14f, wx, sill - 0.035f, 0.06f);
                            Bc(oak, ww + (framed ? 0.2f : 0.36f), framed ? 0.09f : 0.13f, 0.09f, wx, y1 + 0.05f, 0.03f);
                            Bc(oak, 0.07f, wh, 0.07f, wx - ww / 2f - 0.035f, sill + wh / 2f, 0.03f);
                            Bc(oak, 0.07f, wh, 0.07f, wx + ww / 2f + 0.035f, sill + wh / 2f, 0.03f);
                            Bc(oak, 0.04f, wh, 0.05f, wx, sill + wh / 2f, 0.045f);
                            if (wd[4] > 0f)
                            {
                                // ledged plank shutters folded back flat against the wall
                                float leaf = ww / 2f + 0.02f;
                                for (int sd = -1; sd <= 1; sd += 2)
                                    Bc("timber", leaf, wh + 0.04f, 0.03f, wx + sd * (ww / 2f + 0.09f + leaf / 2f), sill + wh / 2f, 0.05f);
                            }
                        }
                        if (hasDoor)
                        {
                            // a ledged door of dark boards behind an oak frame, iron straps, over a stone step
                            Bc("darkwood", doorW - 0.04f, doorTop - doorBottom - 0.02f, 0.05f, 0f, (doorTop + doorBottom) / 2f, 0.09f);
                            Bc("dark", (doorW - 0.04f) * 0.7f, 0.045f, 0.02f, -0.12f, doorBottom + 0.3f, 0.125f);
                            Bc("dark", (doorW - 0.04f) * 0.7f, 0.045f, 0.02f, -0.12f, doorTop - 0.3f, 0.125f);
                            Bc("timber", 0.09f, doorTop - doorBottom + 0.09f, 0.1f, -(doorW / 2f + 0.045f), (doorTop + doorBottom + 0.09f) / 2f, 0.05f);
                            Bc("timber", 0.09f, doorTop - doorBottom + 0.09f, 0.1f, doorW / 2f + 0.045f, (doorTop + doorBottom + 0.09f) / 2f, 0.05f);
                            Bc("timber", doorW + 0.3f, 0.12f, 0.1f, 0f, doorTop + 0.06f, 0.05f);
                            Bc("stone", doorW + 0.3f, doorBottom + 0.05f, 0.5f, 0f, (doorBottom + 0.05f) / 2f, 0.02f);
                        }
                        if (framed)
                        {
                            // oak proud of the daub: posts at the corners and each opening's sides, a sill beam, mid rail and wall plate between them, studs in the wide bays, corner braces
                            var posts = new System.Collections.Generic.List<float> { -half + 0.09f, half - 0.09f };
                            foreach (float[] o in openings) { posts.Add(o[0] - 0.07f); posts.Add(o[2] + 0.07f); }
                            if (gable) posts.Add(0f);
                            posts.Sort();
                            foreach (float px in posts)
                            {
                                if (InOpening(px)) continue;
                                bool atDoor = hasDoor && Mathf.Abs(Mathf.Abs(px) - (doorW / 2f + 0.07f)) < 0.01f;
                                float bottom = atDoor ? doorBottom : plinth;
                                Bc(oak, 0.15f, top - bottom, 0.08f, px, (top + bottom) / 2f, 0.012f);
                            }
                            for (int k = 0; k < posts.Count - 1; k++)
                            {
                                float gap = posts[k + 1] - posts[k];
                                int studs = Mathf.FloorToInt(gap / 1.1f);
                                for (int q = 1; q <= studs; q++)
                                {
                                    float px = posts[k] + gap * q / (studs + 1);
                                    if (!InOpening(px)) Bc(oak, 0.1f, top - plinth, 0.07f, px, (top + plinth) / 2f, 0.01f);
                                }
                                float xa = posts[k] + 0.075f, xb = posts[k + 1] - 0.075f;
                                if (xb - xa < 0.05f) continue;
                                foreach (float ry in new[] { plinth + 0.07f, 1.78f, top - 0.07f })
                                    if (!Blocked(xa, xb, ry)) Bc(oak, xb - xa, 0.14f, 0.08f, (xa + xb) / 2f, ry, 0.012f);
                            }
                            for (int sd = -1; sd <= 1; sd += 2)
                            {
                                float xPost = sd * (half - 0.09f), xTop = sd * (half - 0.75f);
                                if (Blocked(Mathf.Min(xPost, xTop), Mathf.Max(xPost, xTop), 2.1f)) continue;
                                Kit.Pole(oak, Q(xPost - sd * 0.07f, 1.86f, 0.03f), Q(xTop, top - 0.14f, 0.03f), 0.05f, 0.05f, 4);
                            }
                            if (gable)
                            {
                                // the gable's king post and raking struts
                                float kingTop = ridgeInner - 0.35f;
                                if (windows.Length == 0) Bc(oak, 0.15f, kingTop - top, 0.08f, 0f, (kingTop + top) / 2f, 0.012f);
                                for (int sd = -1; sd <= 1; sd += 2)
                                    Kit.Pole(oak, Q(sd * (half - 0.35f), top + 0.08f, 0.03f), Q(sd * 0.1f, ridgeInner - 0.6f, 0.03f), 0.05f, 0.05f, 4);
                            }
                        }
                        else if (gable) Bc(oak, half * 2f + 0.1f, 0.16f, 0.08f, 0f, top - 0.05f, 0.012f);
                    }

                    float wx0 = Mathf.Min(hw * 0.62f, hw - 0.9f);
                    CottageFace(0f, hd, hw, new[] { new[] { -wx0, 1.0f, 0.72f, 0.66f, 1f }, new[] { wx0, 1.0f, 0.72f, 0.66f, 1f } }, true, false);
                    CottageFace(180f, hd, hw, new[] { new[] { -hw * 0.4f, 1.0f, 0.7f, 0.62f, 0f }, new[] { hw * 0.43f, 1.05f, 0.55f, 0.55f, 0f } }, false, false);
                    CottageFace(90f, hw, hd, variant == 0 ? new[] { new[] { 0f, 2.7f, 0.46f, 0.48f, 0f } } : new float[0][], false, true);
                    CottageFace(-90f, hw, hd, new float[0][], false, true);

                    // the thatch and its ridge roll (the liggers left out: too fine to see; live7: the roll in the roof's own weathered straw, where the fresh straw's bright bar read new)
                    float apex = Kit.Thatch("thatch", foot, hw, hd, top, 50f, 0.5f, 0.3f, 0.42f, yaw, Hash(Key) + Mathf.RoundToInt(x * 31f + z * 17f), 1f);
                    Kit.Pole("thatch", foot + along * (-(hw + 0.15f)) + Vector3.up * (apex - 0.02f), foot + along * (hw + 0.15f) + Vector3.up * (apex - 0.02f), 0.17f, 0.17f, 6);
                    // the stone stack through the ridge near one gable, its cap and a clay pot
                    float stackX = chimneyEnd * (hw - 0.7f), stackTop = apex + 0.95f, stackBase = ridgeInner - 0.9f;
                    Kit.Box("stone", foot + along * stackX + Vector3.up * stackBase, new Vector3(0.72f, stackTop - stackBase, 0.64f), yaw);
                    Kit.Box("stone", foot + along * stackX + Vector3.up * stackTop, new Vector3(0.86f, 0.08f, 0.8f), yaw);
                    Kit.Cylinder("chimneypot", foot + along * stackX + Vector3.up * (stackTop + 0.08f), 0.12f, 0.34f, 6, 0.1f);
                    break;
                }
                case "tudor":
                {
                    // (next18: limewashed and thatched, as the page's cottages are (props/rural.js: limewash #e9e4d6, long-straw thatch); a third ochre and a third
                    // in red tiles stood as bright yellow and red boxes beside the page's white-and-straw village. Pick(3) still drawn: the rest of the street keeps its draws)
                    Pick(3);
                    const string limewash = "plaster";
                    Kit.Box(limewash, foot + down, new Vector3(width, wall * 0.5f + 1f, depth), yaw);
                    Kit.Box("grime", foot + down, new Vector3(width + 0.02f, 1.4f, depth + 0.02f), yaw);
                    // the jettied upper storey
                    float jetty = storeys > 1 ? 0.45f : 0f;
                    Kit.Box(limewash, foot + Vector3.up * (wall * 0.5f) + front * (jetty / 2), new Vector3(width, wall * 0.5f, depth + jetty), yaw);
                    // the frame: sill beams, posts and braces on the front
                    Vector3 face = foot + front * (depth / 2 + 0.04f);
                    for (int f = 0; f <= 1; f++)
                    {
                        Vector3 at = face + front * (f * jetty) + Vector3.up * (f * wall * 0.5f);
                        Kit.Pole("timber", at - along * (width / 2), at + along * (width / 2), 0.12f, 0.12f, 4);
                        Kit.Pole("timber", at - along * (width / 2) + Vector3.up * wall * 0.5f, at + along * (width / 2) + Vector3.up * wall * 0.5f, 0.11f, 0.11f, 4);
                        int studs = Mathf.Max(2, Mathf.RoundToInt(width / 1.2f));
                        for (int s = 0; s <= studs; s++)
                        {
                            Vector3 p = at + along * (-width / 2 + width * s / studs);
                            Kit.Pole("timber", p, p + Vector3.up * wall * 0.5f, 0.09f, 0.09f, 4);
                        }
                        Kit.Pole("timber", at - along * (width / 2), at - along * (width / 2 - wall * 0.45f) + Vector3.up * wall * 0.5f, 0.08f, 0.08f, 4);
                    }
                    Door(foot, front, along, width, depth, yaw, 0f, 1.0f, 2.1f, "timber");
                    Windows(foot + Vector3.up * (wall * 0.5f) + front * jetty, front, along, width, depth + jetty, yaw, wall * 0.5f, 0.7f, 0.9f);
                    Pick(3);
                    Kit.Gable("thatch", limewash, foot + Vector3.up * wall + front * (jetty / 2), depth + jetty, width, 0, depth * 0.55f, 0.5f, yaw + 90f, 0.3f);
                    if (Pick(3) == 0) Kit.Box("stone", foot + along * (width * 0.3f) + Vector3.up * (wall + depth * 0.3f) - front * (depth * 0.15f), new Vector3(0.7f, 2.2f, 0.7f), yaw);
                    break;
                }
                case "jiangnan":
                {
                    // (12-20, against the Nanxun canal photographs: lime plaster weathered grey over a ground storey of dark timber shopfronts on most houses, a
                    // grey stone plinth on the rest; dark lattice windows; grey tile roofs and the stepped horse-head gables in the same plaster, capped in tile)
                    string plaster = Pick(3) == 0 ? "jn-plaster-old" : "jn-plaster";
                    // (shopfronts on a town's houses of two storeys; a village's one-storey house (the Pearl River's) is plastered to the plinth with a
                    // door and two windows: timber fronts on them made the village a row of dark sheds, and its upper windows stood over the eaves)
                    bool shop = Pick(3) != 0 && storeys > 1;
                    Kit.Box("jn-stone", foot + down, new Vector3(width + 0.04f, 1.45f, depth + 0.04f), yaw);
                    Kit.Box(plaster, foot + Vector3.up * 0.4f, new Vector3(width - 0.02f, wall - 0.4f, depth - 0.02f), yaw);
                    if (shop)
                    {
                        // the ground storey's timber front, boards and posts, under a short tiled eave
                        Kit.Box("darkwood", foot + front * (depth / 2 - 0.05f) + Vector3.up * 0.4f, new Vector3(width - 0.1f, storey - 0.4f, 0.2f), yaw);
                        int posts = Mathf.Max(2, Mathf.RoundToInt(width / 1.8f));
                        for (int k = 0; k <= posts; k++)
                            Kit.Box("darkwood", foot + front * (depth / 2 + 0.08f) + along * (-width / 2 + 0.1f + (width - 0.2f) * k / posts), new Vector3(0.16f, storey, 0.14f), yaw);
                        Kit.Slab("jn-tiles", foot + front * (depth / 2) + Vector3.up * storey - along * (width / 2), foot + front * (depth / 2) + Vector3.up * storey + along * (width / 2),
                            foot + front * (depth / 2 + 0.9f) + Vector3.up * (storey - 0.45f) + along * (width / 2), foot + front * (depth / 2 + 0.9f) + Vector3.up * (storey - 0.45f) - along * (width / 2));
                    }
                    else Door(foot, front, along, width, depth, yaw, 0f, 1.6f, 2.2f, "darkwood");
                    if (storeys > 1) Windows(foot + Vector3.up * storey, front, along, width, depth, yaw, storey, 1.1f, 0.9f, "darkwood");
                    else for (int e = -1; e <= 1; e += 2) Kit.Box("darkwood", foot + front * (depth / 2) + along * (e * width * 0.3f) + Vector3.up * (storey * 0.42f), new Vector3(0.9f, 0.8f, 0.1f), yaw);
                    Kit.Gable("jn-tiles", plaster, foot + Vector3.up * wall, depth, width, 0, depth * 0.38f, 0.7f, yaw + 90f, 0.18f);
                    // the stepped horse-head gables standing above the roof at each end: the end wall in three steps down from the ridge to the eaves
                    // on each side, each capped in tile (one flat-topped slab read from the square as a row of chimneys)
                    float rise = depth * 0.38f;
                    (float at, float span, float top)[] steps = { (0f, 0.3f, rise + 0.8f), (0.25f, 0.2f, rise * 0.6f + 0.65f), (0.42f, 0.16f, rise * 0.22f + 0.5f) };
                    for (int e = -1; e <= 1; e += 2)
                    {
                        Vector3 end = foot + along * (e * (width / 2 + 0.12f));
                        foreach ((float at, float span, float top) in steps)
                            for (int f = -1; f <= 1; f += 2)
                            {
                                if (at == 0f && f > 0) continue;
                                Vector3 step = end + front * (f * at * depth);
                                Kit.Box(plaster, step + Vector3.up * wall, new Vector3(0.25f, top, span * depth), yaw);
                                Kit.Box("jn-tiles", step + Vector3.up * (wall + top), new Vector3(0.45f, 0.16f, span * depth + 0.08f), yaw);
                            }
                    }
                    break;
                }
                case "lingnan":
                {
                    // (12-21, the landscape layer: props/pearlriver.js lingnanHouse, Canton's village edge: grey brick walls on a stone plinth, a dark grey tile roof
                    // between two wok-ear gables (镬耳墙) standing over it, their curved tops in dark coping; a dark door and two small windows on the front)
                    Kit.Box("jn-stone", foot + down, new Vector3(width + 0.06f, 1.35f, depth + 0.06f), yaw);
                    Kit.Box("lingnan-brick", foot + Vector3.up * 0.35f, new Vector3(width, wall + 0.3f, depth), yaw);
                    Door(foot, front, along, width, depth, yaw, 0f, 1.4f, 2.4f, "darkwood");
                    for (int e = -1; e <= 1; e += 2) Kit.Box("darkwood", foot + front * (depth / 2) + along * (e * width * 0.3f) + Vector3.up * (wall * 0.62f), new Vector3(0.7f, 0.6f, 0.1f), yaw);
                    float rise = depth * 0.3f;
                    Kit.Gable("jn-tiles", "lingnan-brick", foot + Vector3.up * (wall + 0.3f), depth, width, 0, rise, 0.25f, yaw + 90f, 0.16f);
                    // (the wok ears: each end wall rising past the ridge in a rounded crown, laid as stacked courses narrowing to the top, each capped dark)
                    (float span, float top)[] crown = { (1.0f, rise + 0.5f), (0.8f, rise + 1.3f), (0.55f, rise + 1.9f), (0.3f, rise + 2.25f) };
                    for (int e = -1; e <= 1; e += 2)
                    {
                        Vector3 end = foot + along * (e * (width / 2 + 0.1f)) + Vector3.up * (wall + 0.3f);
                        foreach ((float span, float top) in crown)
                        {
                            Kit.Box("lingnan-brick", end, new Vector3(0.3f, top, span * (depth + 0.4f)), yaw);
                            Kit.Box("lingnan-coping", end + Vector3.up * top, new Vector3(0.42f, 0.14f, span * (depth + 0.4f) + 0.1f), yaw);
                        }
                    }
                    break;
                }
                case "hanok":
                {
                    Kit.Box("greystone", foot + down, new Vector3(width + 0.6f, 1.6f, depth + 0.6f), yaw);
                    Kit.Box("plaster", foot + Vector3.up * 0.6f, new Vector3(width, wall - 0.6f, depth), yaw);
                    for (int s = 0; s <= 4; s++)
                    {
                        Vector3 p = foot + front * (depth / 2 + 0.05f) + along * (-width / 2 + width * s / 4f) + Vector3.up * 0.6f;
                        Kit.Pole("timber", p, p + Vector3.up * (wall - 0.6f), 0.13f, 0.12f, 6);
                    }
                    Door(foot + Vector3.up * 0.6f, front, along, width, depth, yaw, 0f, 1.4f, 1.9f, "timber");
                    Kit.Hip("tiles", foot + Vector3.up * wall, depth, width, 0, depth * 0.35f, 1.2f, yaw + 90f);
                    break;
                }
                case "edo":
                {
                    // (round 8: the raid's night, 1702: the raised floor on a dark board base, white walls, the front opened in shoji lit from within (a few bays
                    // shut by wooden doors) behind the verandah (engawa) and its posts, the roof in a weathered grey tile laden with snow)
                    // (final, Edo pass 2, the lead: "the hall is still a long shed". Two roofs: the body rises 1.25 m past the screens to the main roof's eaves, and the
                    // verandah has its own lower roof (hisashi) on posts and a beam, rafters under it, a band of plaster wall in the upper eaves' shade between the two.
                    // Bays of one ken (2 m), a post at each; the screens whole (two leaves, a board foot panel), each room's lamp its own, some rooms dark; the sides
                    // and back framed in dark posts over a board skirt)
                    const float upper = 1.25f, reach = 2.3f, drop = 0.75f, tuck = 0.3f;
                    float body = wall + upper;
                    Kit.Box("timber", foot + down, new Vector3(width, 1.6f, depth), yaw);
                    Kit.Box("whitewash", foot + Vector3.up * 0.6f, new Vector3(width - 0.02f, body - 0.6f, depth - 0.02f), yaw);
                    Kit.Box("darkwood", foot + Vector3.up * 0.6f, new Vector3(width + 0.04f, 0.95f, depth + 0.04f), yaw);
                    Kit.Box("darkwood", foot + Vector3.up * (body - 0.18f), new Vector3(width + 0.08f, 0.18f, depth + 0.08f), yaw);
                    int bays = Mathf.Max(1, Mathf.RoundToInt(width / 2f));
                    float bay = width / bays, screen = Mathf.Min(PlaceKit.ScreenTile.x, bay - 0.14f);
                    string[] lit = { "shoji-a", "shoji-b", "shoji-c" };
                    float[] level = { 1f, 0.85f, 0.5f };
                    Vector3 slope = (front * reach + Vector3.down * drop).normalized;
                    for (int k = 0; k < bays; k++)
                    {
                        Vector3 mid = foot + front * (depth / 2) + along * (-width / 2 + bay * (k + 0.5f));
                        int h = (k * 7 + Mathf.RoundToInt(Mathf.Abs(x) * 3f + Mathf.Abs(z))) % 11;
                        bool shut = k % 5 == 2, dark = !shut && h == 3;
                        int v = h % 3;
                        Kit.Box(shut ? "timber" : dark ? "shoji-dark" : lit[v], mid + front * 0.03f + Vector3.up * 0.7f, new Vector3(shut ? bay - 0.14f : screen, 1.75f, 0.06f), yaw);
                        if (shut || dark) continue;
                        // (live10: its light on the verandah's boards and out over the snow; live11: a soft pool out from the verandah's edge, wide enough that the
                        // bays' pools meet; final: and up the verandah roof's underside along its slope, each by its room's lamp)
                        float g = level[v];
                        Spill(mid + front * 0.05f + Vector3.up * 0.555f, front, along, bay + 0.4f, 1.45f, EdoBoards * g, false);
                        // (pass 3: from the verandah's edge, a bay less its post wide and fanning out, so each post leaves a wedge of shade and no line lies under the boards)
                        Spill(mid + front * 1.55f, front, along, bay - 0.16f, 5f, EdoSnow * g, true, 1.6f);
                        Spill(mid + front * 0.12f + Vector3.up * (wall + tuck - 0.125f), slope, along, bay + 0.6f, 2.2f, EdoEaves * g, false);
                    }
                    // the posts: the wall's at each bay, the sides' and the back's
                    for (int k = 0; k <= bays; k++)
                        foreach (float s in new[] { 1f, -1f })
                            Kit.Box("darkwood", foot + front * s * (depth / 2 + 0.02f) + along * (-width / 2 + bay * k) + Vector3.up * 0.45f, new Vector3(0.13f, body - 0.45f, 0.13f), yaw);
                    int ends = Mathf.Max(1, Mathf.RoundToInt(depth / 2f));
                    for (int k = 1; k < ends; k++)
                        foreach (float s in new[] { 1f, -1f })
                            Kit.Box("darkwood", foot + along * s * (width / 2 + 0.02f) + front * (-depth / 2 + depth / ends * k) + Vector3.up * 0.45f, new Vector3(0.13f, body - 0.45f, 0.13f), yaw);
                    Kit.Box("darkwood", foot + front * (depth / 2 + 0.06f) + Vector3.up * 2.45f, new Vector3(width, 0.18f, 0.12f), yaw);
                    // the verandah: its boards on a beam and short posts, the posts and the beam that carry its roof, a stepping stone before it
                    Kit.Box("planks", foot + front * (depth / 2 + 0.75f) + Vector3.up * 0.42f, new Vector3(width, 0.12f, 1.5f), yaw);
                    Kit.Box("darkwood", foot + front * (depth / 2 + 1.47f) + Vector3.up * 0.34f, new Vector3(width, 0.2f, 0.1f), yaw);
                    float beam = wall + tuck - drop * 1.4f / reach - 0.3f;
                    for (int k = 0; k <= bays; k++)
                    {
                        Vector3 post = foot + front * (depth / 2 + 1.4f) + along * (-width / 2 + bay * k);
                        Kit.Box("darkwood", post, new Vector3(0.13f, beam, 0.13f), yaw);
                    }
                    Kit.Box("darkwood", foot + front * (depth / 2 + 1.4f) + Vector3.up * beam, new Vector3(width + 0.5f, 0.18f, 0.15f), yaw);
                    foreach (float s in new[] { -0.22f, 0.24f })
                        Kit.Blob("greystone", foot + front * (depth / 2 + 1.95f) + along * (width * s) + Vector3.up * 0.04f, new Vector3(0.75f, 0.17f, 0.42f), yaw, 0.12f, 7, 0f, 10, 3);
                    // the verandah's roof: tile, its underside and rafters, the snow held back off its eaves, the rib tiles down to the edge
                    {
                        float ha = width / 2f + 0.5f;
                        Vector3 H(float a, float o, float up) => foot + along * a + front * (depth / 2 + o) + Vector3.up * (wall + tuck - drop * o / reach + up);
                        Kit.Slab("edotiles", H(-ha, reach, 0f), H(ha, reach, 0f), H(ha, 0f, 0f), H(-ha, 0f, 0f));
                        Kit.Face("timber", H(-ha, reach, -0.1f), H(ha, reach, -0.1f), H(ha, 0f, -0.1f), H(-ha, 0f, -0.1f), Vector3.down);
                        Kit.Face("darkwood", H(-ha, reach, -0.1f), H(ha, reach, -0.1f), H(ha, reach, 0f), H(-ha, reach, 0f), front);
                        foreach (float e in new[] { -1f, 1f })
                            Kit.Face("darkwood", H(e * ha, 0f, -0.1f), H(e * ha, reach, -0.1f), H(e * ha, reach, 0f), H(e * ha, 0f, 0f), along * e);
                        Kit.Slab("snowroof", H(-ha + 0.1f, reach - 0.42f, 0.13f), H(ha - 0.1f, reach - 0.42f, 0.13f), H(ha - 0.1f, 0f, 0.13f), H(-ha + 0.1f, 0f, 0.13f));
                        Kit.Face("snowroof", H(-ha + 0.1f, reach - 0.42f, 0f), H(ha - 0.1f, reach - 0.42f, 0f), H(ha - 0.1f, reach - 0.42f, 0.13f), H(-ha + 0.1f, reach - 0.42f, 0.13f), front);
                        for (float a = -ha + 0.1f; a <= ha - 0.1f; a += 0.32f) Kit.Pole("edotiles", H(a, reach, 0.04f), H(a, reach - 0.6f, 0.04f), 0.07f, 0.07f, 4);
                        for (float a = -ha + 0.25f; a <= ha - 0.25f; a += 0.5f) Kit.Pole("darkwood", H(a, reach - 0.04f, -0.15f), H(a, 0.08f, -0.15f), 0.045f, 0.045f, 4);
                    }
                    // the main roof over the body
                    Vector3 eaves = foot + Vector3.up * body;
                    float rise = depth * 0.3f, over = 0.8f;
                    Kit.Hip("edotiles", eaves, depth, width, 0, rise, over, yaw + 90f);
                    // (live11, the lead: the roofs flat dark slabs. The snow held back off the eaves (it slides), so a band of the tile shows round the roof
                    // with its rows of round tiles (the ribs) running down to the eaves)
                    Kit.Hip("snowroof", eaves + Vector3.up * 0.14f, depth, width, 0, rise, -0.2f, yaw + 90f);
                    {
                        float half = depth / 2f + over, y0 = -over * rise / (depth / 2f);
                        Vector3 Roof(float lx, float ly, float lz) => eaves + Quaternion.Euler(0, yaw + 90f, 0) * new Vector3(lx, ly, lz);
                        float run = Mathf.Sqrt(half * half + (rise - y0) * (rise - y0)), up = Mathf.Min(1f, 1.25f / run);
                        foreach (float sx in new[] { -1f, 1f })
                            for (float lz = -width / 2f - 0.5f; lz <= width / 2f + 0.5f; lz += 0.32f)
                            {
                                Vector3 a = Roof(sx * half, y0 + 0.04f, lz), b = Vector3.Lerp(a, Roof(0f, rise + 0.04f, lz), up);
                                Kit.Pole("edotiles", a, b, 0.07f, 0.07f, 4);
                            }
                    }
                    // (live11: the ridge's tiled cap and its end tiles (onigawara) over the snow, and the dark earth and stones under the eaves where no snow
                    // falls, along the front past the verandah and along the back)
                    float ridgeHalf = Mathf.Max(0f, width / 2f - depth / 2f);
                    Vector3 top = eaves + Vector3.up * (rise + 0.12f);
                    Kit.Pole("edotiles", top - along * (ridgeHalf + 0.3f), top + along * (ridgeHalf + 0.3f), 0.26f, 0.26f, 6);
                    foreach (float e in new[] { -1f, 1f }) Kit.Box("edotiles", top + along * e * (ridgeHalf + 0.35f) + Vector3.down * 0.2f, new Vector3(0.3f, 0.75f, 0.6f), yaw);
                    Kit.Box("earth", foot + front * (depth / 2 + 2.1f) + Vector3.up * 0.02f, new Vector3(width + 1.4f, 0.06f, 1.2f), yaw);
                    Kit.Box("earth", foot - front * (depth / 2 + 0.6f) + Vector3.up * 0.02f, new Vector3(width + 1.4f, 0.06f, 1.4f), yaw);
                    break;
                }
                case "inca":
                {
                    Kit.Box("incastone", foot + down, new Vector3(width, wall + 1f, depth), yaw);
                    // trapezoid doorways (dark, narrower at the top), many along the hall's front as the kallanka has
                    int doors = Mathf.Max(1, Mathf.RoundToInt(width / 5f));
                    for (int d = 0; d < doors; d++)
                    {
                        float u = -width / 2 + width * (d + 0.5f) / doors;
                        Vector3 b = foot + front * (depth / 2 + 0.02f) + along * u;
                        Kit.Slab("dark", b - along * 0.75f, b + along * 0.75f, b + along * 0.55f + Vector3.up * 2.6f, b - along * 0.55f + Vector3.up * 2.6f);
                    }
                    Kit.Hip("thatch", foot + Vector3.up * wall, depth, width, 0, depth * 0.6f, 0.8f, yaw + 90f);
                    break;
                }
                case "masseria":
                case "mud":
                {
                    string w = style == "mud" ? "mud" : "plaster";
                    Kit.Box(w, foot + down, new Vector3(width, wall + 1.3f, depth), yaw);
                    Kit.Box(w, foot + Vector3.up * (wall + 0.3f), new Vector3(width + 0.15f, 0.12f, depth + 0.15f), yaw);
                    Door(foot, front, along, width, depth, yaw, R(-width / 4, width / 4), 1.1f, 2.0f, "timber");
                    if (style == "masseria") Kit.Gable("redtiles", null, foot + Vector3.up * (wall + 0.3f), depth, width, 0, depth * 0.2f, 0.3f, yaw + 90f, 0.12f);
                    break;
                }
                case "brick":
                {
                    Kit.Box("brick", foot + down, new Vector3(width, wall + 1f, depth), yaw);
                    Windows(foot, front, along, width, depth, yaw, wall, 0.8f, 1.1f, "timber");
                    Kit.Gable("redtiles", "brick", foot + Vector3.up * wall, depth, width, 0, depth * 0.7f, 0.3f, yaw + 90f, 0.15f);
                    break;
                }
                default: // hut, fisher
                {
                    string w = style == "fisher" ? "greyplanks" : "mud";
                    Kit.Box(w, foot + down, new Vector3(width, wall + 1f, depth), yaw);
                    Door(foot, front, along, width, depth, yaw, 0f, 0.9f, 1.8f, "timber");
                    Kit.Gable("thatch", w, foot + Vector3.up * wall, depth, width, 0, depth * 0.6f, 0.6f, yaw + 90f, 0.35f);
                    break;
                }
            }
        }

        private void Door(Vector3 foot, Vector3 front, Vector3 along, float width, float depth, float yaw, float u, float w, float h, string surface)
        {
            Kit.Box(surface, foot + front * (depth / 2) + along * u, new Vector3(w, h, 0.12f), yaw);
        }

        private void Windows(Vector3 floor, Vector3 front, Vector3 along, float width, float depth, float yaw, float storey, float w, float h, string surface = "dark")
        {
            int n = Mathf.Max(1, Mathf.FloorToInt(width / 2.6f));
            for (int k = 0; k < n; k++)
            {
                float u = -width / 2 + width * (k + 0.5f) / n;
                Kit.Box(surface, floor + front * (depth / 2) + along * u + Vector3.up * (storey * 0.45f), new Vector3(w, h, 0.1f), yaw);
            }
        }

        /// <summary>
        /// A row of houses round a rectangle (half sizes hx, hz about the middle) facing in, with lanes between them; a side's houses are skipped where a gap is wanted
        /// (<paramref name="openZ"/>: the +z and -z sides left open past the floor's ends, so the cameras alongside the fight see the square's far side).
        /// </summary>
        private void Around(string style, float hx, float hz, int storeys, float laneEvery = 3, bool skipNear = false)
        {
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float half = alongX ? hx : hz, at = alongX ? (side == 0 ? -hz : hz) : (side == 2 ? -hx : hx);
                float s = -half;
                int count = 0;
                while (s < half - 4f)
                {
                    float w = R(6f, 10f), d = R(7f, 10f);
                    if (s + w > half) w = half - s;
                    if (w < 4f) break;
                    float mid = s + w / 2;
                    float yaw = alongX ? (side == 0 ? 0f : 180f) : (side == 2 ? 90f : 270f);  // (the front, local +z turned by yaw, toward the middle)
                    Vector3 back = Quaternion.Euler(0, yaw, 0) * Vector3.back;
                    float x = alongX ? mid : at, z = alongX ? at : mid;
                    x += back.x * d / 2; z += back.z * d / 2;
                    if (Free(x, z, Mathf.Max(w, d) / 2)) House(style, x, z, w, d, storeys + (Pick(4) == 0 ? 1 : 0), yaw);
                    s += w + (++count % Mathf.Max(1, (int)laneEvery) == 0 ? R(2.5f, 4f) : 0.05f);
                }
            }
        }

        // ---- the places

        private void Town()
        {
            // Maidstone's market square, 1381: timber-framed houses round it, stalls and carts at its edges, the parish church's tower over the roofs
            float hx = _hx + 14f, hz = _hz + 12f;
            Around("tudor", hx, hz, 2);
            for (int k = 0; k < 6; k++)
            {
                float x = R(-hx + 4, hx - 4), z = (k % 2 == 0 ? -1 : 1) * (hz - R(3f, 5f));
                if (Free(x, z, 2.5f)) Stall(x, z, z > 0 ? 180f : 0f);
            }
            for (int k = 0; k < 4; k++) { float x = (k % 2 == 0 ? -1 : 1) * (hx - R(4, 7)), z = R(-hz + 4, hz - 4); if (Free(x, z, 2)) Cart(x, z, R(0, 360)); }
            Barrels(10, hx - 2, hz - 2);
            Well(-hx + 6f, hz - 6f);
            Church(hx + 26f, -hz - 18f, 90f);
        }

        private void WaterTown()
        {
            // the Zhejiang water town: plastered houses with dark timber fronts and grey tile roofs, the canal on one side with its stone embankment and a hump
            // bridge, houses over the water. The canal lies on the place's SeaSide (+z, behind the fight, for both water towns now; -z would stand it before
            // the cameras): every z below is turned by that side, so the water, the bridge and the far bank's houses stand in it.
            PlaceDress d = PlaceDress.For(Key);
            float side = d.SeaSide < 0 ? -1f : 1f;
            float hx = _hx + 10f, hz = _hz + 7f;
            float canal = _hz + (float)PlaceDress.Keep + (float)d.SeaFrom, wide = (float)d.SeaWidth, level = (float)d.SeaLevel;
            float Z(float z) => side * z;
            float Yaw(float yaw) => side > 0 ? yaw : (yaw + 180f) % 360f;
            // (next4, 12-20: a canal leading off the band straight away from the square (PlaceDress.Branch*), between two rows of houses fronting it, a hump
            // bridge across it: the Jiangnan view of the Nanxun and Zhujiajiao photographs. The band alone lay along the back of the square, under its quay's lip
            // from a lens on the square and behind the far bank's row of houses, so the battle's opening view read a square before a street of houses, not a
            // water town; the branch's water runs away from the lens between the houses, the middle of the backdrop)
            float far = canal + wide, branch = (float)d.BranchWidth, bxm = (float)d.BranchX, half = branch / 2f, reach = (float)d.BranchReach;
            // (the far row opens over the branch's mouth, its banks' rows and the lane on its -x bank (PlaceDress.BranchLane))
            float lane = (float)d.BranchLane;
            bool Mouth(float x, float w) => branch > 0f && x - bxm < half + 10.6f + w / 2f && bxm - x < half + 10.6f + lane + w / 2f;
            // the embankment's stone face (the far one broken by the branch's mouth) and the far bank's houses
            Kit.Begin("canal embankment", low: true);
            Kit.Box("jn-stone", new Vector3(0, -2.5f, Z(canal - 0.4f)), new Vector3(240f, 2.6f, 0.8f), 0f);
            if (branch <= 0f) Kit.Box("jn-stone", new Vector3(0, -2.5f, Z(far + 0.4f)), new Vector3(240f, 2.6f, 0.8f), 0f);
            else
            {
                float l0 = bxm - half - 0.8f + 120f, l1 = 120f - (bxm + half + 0.8f);
                Kit.Box("jn-stone", new Vector3(-120f + l0 / 2f, -2.5f, Z(far + 0.4f)), new Vector3(l0, 2.6f, 0.8f), 0f);
                Kit.Box("jn-stone", new Vector3(120f - l1 / 2f, -2.5f, Z(far + 0.4f)), new Vector3(l1, 2.6f, 0.8f), 0f);
                // the branch's two stone faces, from the far bank out to its reach
                foreach (float s in new[] { -1f, 1f })
                    Kit.Box("jn-stone", new Vector3(bxm + s * (half + 0.4f), -2.5f, Z(far + reach / 2f)), new Vector3(0.8f, 2.6f, reach), 0f);
            }
            Kit.Begin("canal water", low: true, cast: false);
            Kit.Flat("canal", new Vector3(0, level, Z(canal + wide / 2)), 260f, wide, 0f);
            if (branch > 0f) Kit.Flat("canal", new Vector3(bxm, level, Z(far + reach / 2f - 0.5f)), branch + 0.2f, reach + 1f, 0f);
            for (float x = -110f; x < 110f; x += R(7f, 10f))
            {
                float w = R(6f, 8.5f);
                if (!Mouth(x, w)) House("jiangnan", x, Z(far + 0.8f + 4.5f), w, 9f, 2, Yaw(180f));
            }
            if (branch > 0f)
            {
                // the hump bridge across the branch, seen face on from the square; the rows of houses either side fronting the water, a lane left at the bridge's feet
                float across = Z(far + 16f), span = branch + 3f;
                HumpBridge(new Vector3(bxm - span / 2f, 0, across), new Vector3(bxm + span / 2f, 0, across), 1.6f, 2.6f, level - 0.05f, half);
                foreach (float s in new[] { -1f, 1f })
                {
                    float rowX = bxm + s * (half + 0.8f + 4.5f + (s < 0f ? (float)d.BranchLane : 0f));
                    // (from a quay walk along the far bank, where the band's own bridge comes down)
                    for (float z = far + 4.5f; z < far + reach - 6f; )
                    {
                        float w = R(6f, 8.5f);
                        float mid = z + w / 2f;
                        if (Mathf.Abs(mid - (far + 16f)) < w / 2f + 2.2f) { z = far + 16f + 2.2f; continue; }
                        House("jiangnan", rowX, Z(mid), w, 9f, 2, s > 0 ? 270f : 90f);
                        z += w + R(0f, 0.6f);
                    }
                }
                // sampans moored along the branch and one under way
                for (int k = 0; k < 4; k++) Boat(bxm + (k % 2 == 0 ? -1f : 1f) * (half - 1.6f), level + 0.05f, Z(far + R(6f, 70f)), R(-6, 6), 6f);
                Boat(bxm + R(-1f, 1f), level + 0.05f, Z(far + R(24f, 40f)), R(-10, 10), 6f);
            }
            // the hump bridge across the band, at one end
            // (next5: on the side away from the branch, where it leads off one: at +x the two crossed at its mouth)
            float bx = (branch > 0f && bxm > 0f ? -1f : 1f) * (_hx * 0.6f + 4f);
            // (12-20: one arch over the band, as the water towns' bridges span their canals; the pier that stood under its crown is gone)
            HumpBridge(new Vector3(bx, 0, Z(canal - 1.5f)), new Vector3(bx, 0, Z(far + 1.5f)), 1.6f, 2.4f, level - 0.05f, wide / 2f);
            // the square's own side: the houses round the lane, and the far ends
            for (float x = -hx; x < hx; x += R(7f, 10f)) if (Free(x, Z(-hz - 5f), 4f)) House("jiangnan", x, Z(-hz - 5f), R(6f, 8.5f), 9f, 2, Yaw(0f));
            // (next4: the side rows front the square, their shopfronts on it: at 270 and 90 the left row faced away and the right showed the square its back walls)
            for (float z = -hz; z < canal - 3f; z += R(7f, 9f)) { House("jiangnan", -hx - 5f, Z(z), R(6f, 8f), 9f, 2, 90f); House("jiangnan", hx + 5f, Z(z), R(6f, 8f), 9f, 2, 270f); }
            // boats on the canal: sampans
            for (int k = 0; k < 3; k++) Boat(R(-60, 60), level + 0.05f, Z(canal + R(2.5f, wide - 2.5f)), 90f + R(-8, 8), 6f);
            Barrels(6, hx - 3, hz - 2);
        }

        /// <summary>
        /// A humped stone bridge from <paramref name="from"/> to <paramref name="to"/> (level ends on the banks), one arch over the water: its deck rising <paramref name="rise"/> m
        /// in a half sine, <paramref name="half"/> m either side of its line, a low parapet along each edge; under it an arch <paramref name="opening"/> m either side of
        /// its middle springing from <paramref name="spring"/> (the water), its barrel's underside and the spandrel walls about it. Each face is one sweep of
        /// <see cref="BridgeLengths"/> lengths, so the parapets run as one smooth curve: (12-20) built of boxes, a parapet stone a length standing from under the
        /// deck to over it, it read from the battle's fixed view as a stair of black blocks, with nothing under the deck but the water seen through it.
        /// </summary>
        private void HumpBridge(Vector3 from, Vector3 to, float half, float rise, float spring, float opening)
        {
            Kit.Begin("bridge");
            Vector3 way = to - from;
            way.y = 0f;
            float length = way.magnitude;
            if (length < 0.5f) return;
            way /= length;
            Vector3 side = new Vector3(way.z, 0, -way.x);
            const float Wall = 0.22f, Parapet = 0.55f, Deck = 0.4f, Foot = -2.6f;
            float outer = half + Wall, middle = length / 2f;
            float ra = Mathf.Min(opening, middle - 0.5f), crown = rise - Deck - 0.2f, ar = Mathf.Max(0.5f, crown - spring);
            float Top(float x) => Mathf.Sin(Mathf.Clamp01(x / length) * Mathf.PI) * rise + 0.05f;
            bool InArch(float x) => Mathf.Abs(x - middle) < ra - 1e-4f;
            float Arch(float x) { float u = (x - middle) / ra; return spring + ar * Mathf.Sqrt(Mathf.Max(0f, 1f - u * u)); }
            Vector3 P(float x, float y, float z) => from + way * x + Vector3.up * y + side * z;
            // the stations along it: even lengths, and the arch's springing lines so its edge is a corner
            var xs = new System.Collections.Generic.List<float>();
            for (int k = 0; k <= BridgeLengths; k++) xs.Add(length * k / BridgeLengths);
            xs.Add(middle - ra); xs.Add(middle + ra);
            xs.Sort();
            for (int k = 0; k + 1 < xs.Count; k++)
            {
                float x0 = xs[k], x1 = xs[k + 1];
                if (x1 - x0 < 1e-3f) continue;
                float y0 = Top(x0), y1 = Top(x1), p0 = y0 + Parapet, p1 = y1 + Parapet;
                // the deck, between the parapets
                Kit.Face("jn-bridge", P(x0, y0, -half), P(x1, y1, -half), P(x1, y1, half), P(x0, y0, half), Vector3.up);
                bool arch = InArch((x0 + x1) / 2f);
                float b0 = arch ? Arch(x0) : Foot, b1 = arch ? Arch(x1) : Foot;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 o = side * s;
                    // the parapet's inner face, its coping, and the outer face from the coping down to the arch (or the ground): the spandrel wall
                    Kit.Face("jn-bridge", P(x0, y0, s * half), P(x1, y1, s * half), P(x1, p1, s * half), P(x0, p0, s * half), -o);
                    Kit.Face("jn-bridge", P(x0, p0, s * half), P(x1, p1, s * half), P(x1, p1, s * outer), P(x0, p0, s * outer), Vector3.up);
                    Kit.Face("jn-bridge", P(x0, b0, s * outer), P(x1, b1, s * outer), P(x1, p1, s * outer), P(x0, p0, s * outer), o);
                }
                // the arch's barrel, seen from the water
                if (arch)
                {
                    float xm = (x0 + x1) / 2f, ym = Arch(xm);
                    Vector3 inward = -(way * ((xm - middle) / (ra * ra)) + Vector3.up * ((ym - spring) / (ar * ar)));
                    Kit.Face("jn-bridge", P(x0, b0, -outer), P(x1, b1, -outer), P(x1, b1, outer), P(x0, b0, outer), inward);
                }
            }
            // the parapets' ends on the banks, and the abutments' faces under the arch's springing lines
            foreach (float s in new[] { -1f, 1f })
            {
                Kit.Face("jn-bridge", P(0, Foot, s * half), P(0, Foot, s * outer), P(0, Top(0) + Parapet, s * outer), P(0, Top(0) + Parapet, s * half), -way);
                Kit.Face("jn-bridge", P(length, Foot, s * half), P(length, Foot, s * outer), P(length, Top(length) + Parapet, s * outer), P(length, Top(length) + Parapet, s * half), way);
            }
            Kit.Face("jn-bridge", P(middle - ra, Foot, -outer), P(middle - ra, Foot, outer), P(middle - ra, spring, outer), P(middle - ra, spring, -outer), way);
            Kit.Face("jn-bridge", P(middle + ra, Foot, -outer), P(middle + ra, Foot, outer), P(middle + ra, spring, outer), P(middle + ra, spring, -outer), -way);
        }

        /// <summary>The lengths a hump bridge's sweep is drawn in.</summary>
        internal const int BridgeLengths = 32;

        private void Cajamarca()
        {
            // the square of Cajamarca, 1532: long stone halls (kallanka) with many trapezoid doorways on three sides, a low wall on the fourth, thatched hip roofs
            float hx = _hx + 12f, hz = _hz + 10f;
            float hall = 2.2f * hx;
            // (round 7: the long hall stood behind the near side, behind the cameras, the side halls faced out and the shots saw only the low wall: the long hall
            // now closes the far side, the side halls front the square, the low wall takes the near side and the usnu stands in the square's far corner)
            House("inca", 0, hz + 6f, Mathf.Min(hall, 60f), 10f, 2, 180f);
            House("inca", -hx - 6f, 0, 2 * hz, 10f, 2, 90f);
            House("inca", hx + 6f, 0, 2 * hz, 10f, 2, 270f);
            Kit.Begin("plaza wall", low: true);
            for (float x = -hx; x < hx; x += 6f) { var p = On(x + 3f, -hz - 4f); Kit.Box("incastone", p + Vector3.down, new Vector3(6.1f, 2.4f, 1.2f), 0f); }
            // the usnu: the stepped platform in the square's far corner
            Kit.Begin("usnu");
            Vector3 u = On(hx - 4f, hz - 5f);
            for (int s = 0; s < 3; s++) Kit.Box("incastone", u + Vector3.down + Vector3.up * (s * 1.4f), new Vector3(10f - s * 2.6f, 2.4f, 10f - s * 2.6f), 0f);
        }

        private void Edo()
        {
            // Kira's mansion, Honjo, 1703: the white-walled residence, its long gatehouse (nagaya-mon) and tile-capped compound walls, under snow
            // (round 7: the residence stood behind the near side, behind the cameras, and the white wall ringing the fight sat white on white snow, so the shots saw
            // only the gate: the compound now takes in the fight, the residence on its far side and the gatehouse wing on the +x end both fronting the fight,
            // its walls on a dark board base)
            float hx = _hx + 8f, hz = _hz + 8f;
            float back = _hz + (float)PlaceDress.Keep + 1f, end = _hx + (float)PlaceDress.Keep + 1f;
            // (its front 10 m past the floor's clearance: nearer, its roof filled the Tracking shot's sky)
            // (round 8: the residence narrower than the shots so the compound's far wall, white over a board skirt under its snowy tile cap, and its gate
            // show past its -x end; the wing on the +x end inside the wall; two stone lanterns before the verandah, their lamps the warm pools on the snow)
            House("edo", 0, back + 15.5f, 2 * _hx + 6f, 11f, 1, 180f);
            House("edo", end + 5f, -2f, 2 * hz, 9f, 1, 270f);   // (final: half a metre out: its eaves' rib tiles stood 0.4 m into the margin the sim reads, 2.4 m up)
            float wx = end + 12f, wz = back + 22f, gateX = -25f;
            CompoundWall(wx, wz, "whitewash", "edotiles", 2.4f, true, skirt: "timber", gateX: gateX);
            // (live11, the owner: "the edo landscape need to be more detailed": a roofed gate, the garden, the yards and the city round the walls)
            JapaneseGate(gateX, wz, 0f);
            EdoGrounds(wx, wz, back + 10f, gateX);
            EdoTown(wx, wz);
        }

        private void Pyongyang(bool wall)
        {
            // Pyongyang, 1593: the city wall of grey stone with its gate pavilion (the Daedongmun), the town's tiled hanok behind, the frozen Taedong beyond
            float hx = _hx + 6f, hz = _hz + 8f;
            if (wall)
            {
                // the wall along the +z side, past the floor (the arena itself runs along the wall's foot)
                float z = _hz + (float)PlaceDress.Keep + 6f;
                Kit.Begin("city wall");
                for (float x = -_hx - 40f; x < _hx + 40f; x += 8f)
                {
                    if (x < 3f && x + 8f > -3f) continue;   // (round 8: the gate's passage open through the wall: the pavilion's base closes round it)
                    var p = On(x + 4f, z);
                    Kit.Box("greystone", p + Vector3.down * 2f, new Vector3(8.05f, 9f, 5f), 0f);
                    for (float c = 0; c < 8f; c += 2f) Kit.Box("greystone", p + new Vector3(c - 3.5f, 7f, -2.2f), new Vector3(1.2f, 1.1f, 0.6f), 0f);
                }
                Pavilion(0, z, 0f, 9f);
                // (round 8: the hanok stood behind the near side, behind the cameras: now the town's street runs on from the gate, its houses either side of
                // it fronting the street, seen through the open passage; the rest of the town is under the wall)
                for (int k = 0; k < 5; k++)
                {
                    float sz = z + 11f + k * 9f;
                    House("hanok", -8f, sz + R(-1, 1), R(7, 9), 7f, 1, 90f);
                    House("hanok", 8f, sz + R(-1, 1), R(7, 9), 7f, 1, 270f);
                }
            }
            else
            {
                Around("hanok", hx, hz, 1);
                Pavilion(hx + 30f, 0, 90f, 6f);
            }
            Carts(4, hx, hz);
        }

        private void Port()
        {
            // the container port, Yokohama, 2:15 a.m.: stacks of containers, a gantry crane at the quay, the quay's edge and the black water, lamps on tall masts
            string[] boxes = { "container-red", "container-blue", "container-green", "container-grey" };
            // (round 15: the stacks stood on the near side, behind the cameras, so the shots saw only the cranes' legs on a bare floor: now two rows the whole way
            // across the far side, the cranes stepped back 4 m behind them to the quay, and three rows down each flank, end-on to the fight; none at a mast's foot)
            void Stack(float x, float z, float yaw)
            {
                if (!Free(x, z, 3.5f)) return;
                if (Mathf.Abs(Mathf.Abs(x) - (_hx + 2f)) < 4f && Mathf.Abs(Mathf.Abs(z) - (_hz + 6f)) < 4f) return;   // (a mast stands there)
                Kit.Begin("container stack");
                int high = 1 + Pick(4);
                for (int h = 0; h < high; h++) Kit.Box(boxes[Pick(boxes.Length)], On(x, z) + Vector3.up * (h * 2.6f), new Vector3(6.06f, 2.59f, 2.44f), yaw);
            }
            for (int row = 0; row < 2; row++)
                for (float x = -_hx - 40f; x < _hx + 40f; x += 6.4f)
                    Stack(x, _hz + 7f + row * 2.8f, 0f);
            for (int side = -1; side <= 1; side += 2)
                for (int col = 0; col < 3; col++)
                    for (float z = -_hz - 12f; z < _hz + 4f; z += 6.4f) Stack(side * (_hx + 8f + col * 2.8f), z, 90f);
            for (int k = 0; k < 2; k++) Crane(-_hx * 0.5f + k * _hx * 1.2f, _hz + 22f);
            Kit.Begin("quay edge", low: true);
            Kit.Box("concrete", new Vector3(0, -3.5f, _hz + (float)PlaceDress.Keep + 22f - 0.5f), new Vector3(400f, 3.6f, 1f), 0f);
            Kit.Begin("sea", low: true, cast: false);
            Kit.Flat("sea", new Vector3(0, -2.5f, _hz + 600f), 3000f, 1150f, 0f);
            // (round 6: the masts round the fight, near enough that their aimed pools fall in the tracking and wide frames: they stood 26 m apart, their pools off the frame)
            for (int k = 0; k < 4; k++) Mast((k % 2 == 0 ? -1 : 1) * (_hx + 2f), (k < 2 ? 1 : -1) * (_hz + 6f));
        }

        private void Subway()
        {
            // New York, 1:40 a.m.: the platform's grey concrete and cream tiled wall, green-painted steel columns, the slab overhead, the track's pit beside it, and
            // at both ends the walls that close the platform and the tunnel running on dark (round 14: the hall stood open at its ends, the sky and the land seen
            // down it, and its concrete drew as sand)
            // (12-22: the edge and the pit where the sim has them (LevelWorks' drop: its +z, Unity's -z): men went over an edge 2.1 m off the middle through a platform drawn on past it,
            // to a track on the other side. The cameras look over the track to the platform and its tiled wall)
            Hacs.Sim.Engine.Drop drop = LevelWorks.For("subway").Drop;
            float edge = -(float)drop.At, beyond = -(float)drop.To, bed = (float)drop.Floor, track = (edge + beyond) / 2f, across = edge - beyond;
            float hx = _hx + 30f, hz = _hz + 5f, tunnel = 16f;
            Kit.Begin("platform floor", low: true, cast: false);
            Kit.Flat("platform", new Vector3(0, 0.01f, (hz + edge) / 2f), 2 * hx, hz - edge, 0f);
            Kit.Begin("track pit", low: true);
            float run = hx + tunnel;
            Kit.Box("dark", new Vector3(0, bed - 0.2f, track), new Vector3(2 * run, 0.2f, across), 0f);
            for (float x = -run; x < run; x += 0.6f) Kit.Box("timber", new Vector3(x, bed, track), new Vector3(0.22f, 0.1f, 2.6f), 0f);
            Kit.Pole("steel", new Vector3(-run, bed + 0.14f, track - 0.72f), new Vector3(run, bed + 0.14f, track - 0.72f), 0.06f, 0.06f, 4);
            Kit.Pole("steel", new Vector3(-run, bed + 0.14f, track + 0.72f), new Vector3(run, bed + 0.14f, track + 0.72f), 0.06f, 0.06f, 4);
            // (the platform's face, its top a hand under the floor sheet; and the yellow strip along the edge)
            Kit.Box("tunnel", new Vector3(0, bed - 0.2f, edge + 0.2f), new Vector3(2 * hx, 0.2f - bed, 0.4f), 0f);
            Kit.Begin("edge strip", low: true, cast: false);
            Kit.Flat("edgestrip", new Vector3(0, 0.016f, edge + 0.3f), 2 * hx, 0.5f, 0f);
            Kit.Begin("platform wall");
            Kit.Box("subwaytile", new Vector3(0, -0.5f, hz + 0.3f), new Vector3(2 * hx, 5f, 0.6f), 0f);
            Kit.Begin("far wall");
            Kit.Box("subwaytile", new Vector3(0, bed - 0.3f, beyond - 0.3f), new Vector3(2 * hx, 4.8f - bed, 0.6f), 0f);
            Kit.Begin("ceiling");
            Kit.Box("slab", new Vector3(0, 4.2f, (hz + beyond) / 2f), new Vector3(2 * hx, 0.5f, hz - beyond + 1.2f), 0f, bottom: true);  // (round 5: its underside drawn: seen from below, a box without one was open sky)
            for (int s = -1; s <= 1; s += 2)
            {
                // the platform's end wall, from the back wall to the edge, and over the track the tunnel: its lining either side, its roof and, far down it, black
                Kit.Begin("end wall");
                Kit.Box("subwaytile", new Vector3(s * (hx + 0.3f), -0.5f, (hz + edge) / 2f), new Vector3(0.6f, 5.2f, hz - edge), 0f);
                Kit.Begin("tunnel");
                float mid = s * (hx + tunnel / 2f);
                Kit.Box("tunnel", new Vector3(mid, bed - 0.2f, edge + 0.3f), new Vector3(tunnel, 4.4f - bed, 0.6f), 0f);
                Kit.Box("tunnel", new Vector3(mid, bed - 0.3f, beyond - 0.3f), new Vector3(tunnel, 4.8f - bed, 0.6f), 0f);
                Kit.Box("tunnel", new Vector3(mid, 4.2f, track), new Vector3(tunnel, 0.5f, across + 1.2f), 0f, bottom: true);
                Kit.Box("tunnel", new Vector3(s * (run + 0.3f), bed - 0.3f, track), new Vector3(0.6f, 4.8f - bed, across + 1.2f), 0f);
            }
            for (float x = -hx + 3; x < hx; x += 6f)
            {
                // (between the fought floor and the edge)
                Kit.Begin("column", low: false);
                Kit.Box("girder", new Vector3(x, 0, (edge - _hz) / 2f), new Vector3(0.3f, 4.2f, 0.3f), 0f);
                Kit.Box("girder", new Vector3(x, bed, beyond + 0.2f), new Vector3(0.35f, 4.2f - bed, 0.35f), 0f);
            }
            for (int k = 0; k < 4; k++) Lamp((k - 1.5f) * 9f, 0f, new Color(0.95f, 0.92f, 0.78f), 10f, 3.6f);
        }

        private void Arena()
        {
            // Saitama Super Arena, 2002: the ring's apron and corner posts and ropes, tiered seats in the dark all round, the lighting truss above
            float h = _hx + 0.2f;
            Kit.Begin("ring", low: true);
            Kit.Box("bluecloth", new Vector3(0, -1.2f, 0), new Vector3(2 * h + 1f, 1.2f, 2 * h + 1f), 0f);
            for (int c = 0; c < 4; c++)
            {
                float x = (c % 2 == 0 ? -1 : 1) * h, z = (c < 2 ? -1 : 1) * h;
                Kit.Pole("steel", new Vector3(x, 0, z), new Vector3(x, 1.5f, z), 0.08f, 0.08f, 8);
            }
            for (int r = 0; r < 3; r++)
            {
                float y = 0.45f + r * 0.4f;
                Kit.Pole("redcloth", new Vector3(-h, y, -h), new Vector3(h, y, -h), 0.025f, 0.025f, 4);
                Kit.Pole("redcloth", new Vector3(-h, y, h), new Vector3(h, y, h), 0.025f, 0.025f, 4);
                Kit.Pole("redcloth", new Vector3(-h, y, -h), new Vector3(-h, y, h), 0.025f, 0.025f, 4);
                Kit.Pole("redcloth", new Vector3(h, y, -h), new Vector3(h, y, h), 0.025f, 0.025f, 4);
            }
            for (int side = 0; side < 4; side++)
            {
                Kit.Begin("stand " + side);
                float yaw = side * 90f;
                Vector3 back = Quaternion.Euler(0, yaw, 0) * Vector3.back;
                Vector3 along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
                for (int t = 0; t < 14; t++)
                {
                    float d = 14f + t * 1.6f, y = -1f + t * 0.75f;
                    Kit.Box("seats", back * d + Vector3.up * y, new Vector3(2 * d, 0.75f, 1.6f), yaw);
                }
            }
            Kit.Begin("truss");
            for (int k = -1; k <= 1; k += 2) { Kit.Pole("steel", new Vector3(-6, 9, k * 6), new Vector3(6, 9, k * 6), 0.15f, 0.15f, 4); Kit.Pole("steel", new Vector3(k * 6, 9, -6), new Vector3(k * 6, 9, 6), 0.15f, 0.15f, 4); }
            // (round 6: the hall's floor a grey concrete a centimetre under the apron's canvas: a black sheet at 0.005 m lay over the canvas itself, so the
            // ring drew black whatever the floods did)
            Kit.Begin("floor", low: true, cast: false);
            Kit.Flat("concrete", new Vector3(0, -0.01f, 0), 60f, 60f, 0f);
            for (int k = 0; k < 4; k++) Lamp((k % 2 == 0 ? -1 : 1) * 4f, (k < 2 ? -1 : 1) * 4f, new Color(1f, 0.97f, 0.9f), 14f, 8.5f, spot: true, share: FloodShare);
        }

        // ---- the open places' additions

        private void Village(string style, float from, int houses, bool green, bool far = false)
        {
            // behind the fight on either side (the cameras look across its axis), the fronts turned to it; far: the far side only (the near side is the paddies' water)
            for (int k = 0; k < houses; k++)
            {
                float side = far || k % 2 == 0 ? 1 : -1;
                float x = R(-_hx - 30, _hx + 30), z = side * (_hz + from + R(0, 24));
                if (!Free(x, z, 6)) continue;
                House(style, x, z, R(6, 9), R(5, 7), 1, side > 0 ? 180f : 0f);
            }
        }

        private void Masserie()
        {
            // (behind the fight's far side, its front to the fight: it stood off the end)
            House("masseria", 12f, _hz + 34f, 14f, 9f, 2, 180f);
            House("masseria", -2f, _hz + 40f, 8f, 7f, 1, 180f);
            CompoundWallAt(6f, _hz + 37f, 16f, 14f, "plaster");
        }

        private void Vines()
        {
            // vine rows: low posts and wires in lines behind the near side (they stood past one end, out of shot)
            for (int row = 0; row < 10; row++)
            {
                float z = -_hz - 10f - row * 2.4f;
                Kit.Begin("vine row", low: true);
                float x0 = -_hx - 10f, x1 = _hx + 10f;
                for (float x = x0; x <= x1; x += 4f) { var p = On(x, z); Kit.Pole("timber", p, p + Vector3.up * 1.3f, 0.04f, 0.035f, 4); }
                Vector3 a = On(x0, z), b = On(x1, z);
                Kit.Slab("thatch", a + Vector3.up * 0.5f, b + Vector3.up * 0.5f, b + Vector3.up * 1.2f, a + Vector3.up * 1.2f);
            }
        }

        /// <summary>
        /// (final) The steppe's camps (the owner's references next18/ref/steppe-*.png): gers of pale felt in close groups behind the fight on both sides, their doors to
        /// the south-east, rope bands round the wall, a crown ring and a stove pipe with its smoke (FireFx's column, thin), a cart or two and bundles by them; a few
        /// stood alone farther out. They stood as brown drums under a cone, strewn singly in two arcs.
        /// </summary>
        private void Gers(float from, int count)
        {
            int camps = Mathf.Max(2, count / 6), left = count;
            for (int c = 0; c < camps; c++)
            {
                float side = c % 2 == 0 ? 1f : -1f;
                float cx = R(-22f, 22f) + (c / 2) * 46f * (c % 4 < 2 ? 1f : -1f), cz = side * (_hz + from + 10f + R(0, 14f) + (c / 2) * 30f);
                int n = Mathf.Min(left, c < 2 ? 6 : 4);
                left -= n;
                for (int k = 0; k < n; k++)
                {
                    // (in a loose arc open to the south-east, 7 to 8 m between neighbours)
                    float a = (k - (n - 1) * 0.5f) * 0.62f + R(-0.12f, 0.12f) + 2.2f, d = R(8f, 11f) + (k % 2) * 3.5f;
                    Ger(cx + Mathf.Cos(a) * d, cz + Mathf.Sin(a) * d * 0.8f, R(2.5f, 3.3f), k % 3 != 2);
                }
                Cart(cx + R(-4f, 4f) - 12f, cz + R(-3f, 3f), R(0, 360));
                if (c < 2) Cart(cx + 13f + R(0, 3f), cz + R(-5f, 5f), R(0, 360));
                Bundles(cx + R(-2f, 2f), cz + R(-2f, 2f));
            }
            for (int k = 0; k < left; k++)
            {
                float a = R(-0.9f, 0.9f) + (k % 2 == 0 ? Mathf.PI / 2 : -Mathf.PI / 2), r = _hz + from + R(45f, 110f);
                Ger(Mathf.Cos(a) * r, Mathf.Sin(a) * r, R(2.4f, 3f), k % 2 == 0);
            }
            Carts(3, _hx + from * 0.7f, _hz + 10f);
        }

        private void Ger(float x, float z, float rad, bool lit)
        {
            if (!Free(x, z, rad + 1f)) return;
            Kit.Begin("ger");
            Vector3 p = On(x, z);
            const float wall = 1.55f, rise = 1.05f, crown = 0.55f;
            // (the felt wall, a hand under the ground so no gap shows on a slope; the roof's low cone to the crown ring; the ring's cap)
            Kit.Cylinder("gerfelt", p + Vector3.down * 0.3f, rad, wall + 0.3f, 18, rad * 0.985f);
            Kit.Cylinder("gerroof", p + Vector3.up * wall, rad + 0.07f, rise, 18, crown);
            Kit.Cylinder("gerfelt", p + Vector3.up * (wall + rise - 0.02f), crown + 0.04f, 0.1f, 10, crown * 0.7f);
            // (the rope bands that hold the felt: three round the wall, one at the eave)
            foreach (float h in new[] { 0.45f, 0.9f, 1.32f }) Kit.Cylinder("rope", p + Vector3.up * h, rad + 0.012f, 0.035f, 18);
            Kit.Cylinder("rope", p + Vector3.up * (wall - 0.03f), rad + 0.085f, 0.04f, 18);
            // (the door to the south-east, a painted timber frame and leaf, low as a ger's is)
            float yaw = 135f + R(-12f, 12f);
            Vector3 front = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Kit.Box("planks", p + front * (rad - 0.06f), new Vector3(1.0f, 1.4f, 0.22f), yaw);
            Kit.Box("gerdoor", p + front * (rad + 0.03f) + Vector3.up * 0.06f, new Vector3(0.8f, 1.26f, 0.08f), yaw);
            // (the stove's pipe out of the crown, and its smoke where the fire is lit)
            Vector3 pipe = p + Vector3.up * (wall + rise) + front * -0.15f;
            Kit.Pole("steel", pipe, pipe + Vector3.up * 0.85f, 0.06f, 0.06f, 6);
            if (lit) Fires.Add(new Burning { At = pipe + Vector3.up * 0.9f, Fire = 0f, Column = GerSmoke, Smoke = new Color(0.6f, 0.59f, 0.58f, 0.2f) });
        }

        /// <summary>(final) A ger's stove smoke: FireFx's column, this many times a house fire's (thin and pale).</summary>
        public static float GerSmoke = 0.3f;

        // (what lies by a camp: sacks and bundles, a few water jars)
        private void Bundles(float x, float z)
        {
            Kit.Begin("bundles", low: true);
            for (int k = 0; k < 7; k++)
            {
                float bx = x + R(-5f, 5f), bz = z + R(-5f, 5f);
                if (!Free(bx, bz, 1f)) continue;
                Vector3 p = On(bx, bz);
                if (k % 3 == 0) Kit.Cylinder("mud", p + Vector3.down * 0.05f, 0.22f, 0.5f, 8, 0.14f);
                else Kit.Box(k % 2 == 0 ? "hessian" : "linen", p + Vector3.down * 0.05f, new Vector3(R(0.5f, 0.9f), R(0.3f, 0.5f), R(0.4f, 0.6f)), R(0, 360));
            }
        }

        private void MudVillage(float from, bool behind = false)
        {
            // (behind: on the far side of the fight's axis, where the cameras look, the fronts turned to the fight; else off its end)
            if (!behind) { for (int k = 0; k < 9; k++) House("mud", _hx + from + R(0, 40), R(-40, 40), R(5, 8), R(5, 8), 1, R(80, 100)); return; }
            for (int k = 0; k < 9; k++)
            {
                bool far = k % 2 == 0;
                float z = (_hz + from * 0.45f + R(0, 30)) * (far ? 1f : -1f);
                House("mud", R(-55, 55), z, R(5, 8), R(5, 8), 1, (far ? 180f : 0f) + R(-10, 10));
            }
        }

        private void Beehives(float from, int count)
        {
            // the beehive houses of the Harran plain by Carrhae: corbelled mud-brick domes in a cluster, behind the fight on either side
            for (int k = 0; k < count; k++)
            {
                bool far = k % 2 == 0;
                float x = R(-35, 35) + (k / 2 % 3 - 1) * 6f, z = (_hz + from + R(0, 18)) * (far ? 1f : -1f);
                if (!Free(x, z, 3)) continue;
                Kit.Begin("beehive house");
                Vector3 p = On(x, z);
                float rad = R(2.0f, 2.6f);
                Kit.Cylinder("mud", p + Vector3.down * 0.3f, rad, 1.6f, 12);
                Kit.Cone("mud", p + Vector3.up * 1.25f, rad, R(2.4f, 3.0f), 12);
            }
        }


        // ---- the steppe's edge (desert 4: Tumu by the Great Wall)

        /// <summary>
        /// Tumu's post fort (土木堡) on the plain under the scarp: a square of tamped loess 76 m a side, its walls 5 m high on a batter, weathered and slumped in
        /// places, a gate toward the field with a timber tower over it, corner towers, a banner; and the frontier's beacon towers on the scarp's brow (one sending
        /// up its smoke: the alarm). At middle distance: something a man's eye measures the plain against.
        /// </summary>
        private void SteppeFort()
        {
            float cx = -118f, cz = 214f, half = 38f, yaw = -(float)(PlaceDress.ScarpTurn * Mathf.Rad2Deg);
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            Kit.Begin("steppe fort walls");
            for (int side = 0; side < 4; side++)
            {
                Vector3 outW = turn * (Quaternion.Euler(0, side * 90f, 0) * Vector3.back), alongW = turn * (Quaternion.Euler(0, side * 90f, 0) * Vector3.right);
                int n = 8;
                for (int k = 0; k < n; k++)
                {
                    // (the gate: the middle of the side toward the field)
                    if (side == 0 && (k == 3 || k == 4)) continue;
                    float u = (k + 0.5f) / n * 2f - 1f, len = half * 2f / n;
                    Vector3 at = new Vector3(cx, 0, cz) + outW * half + alongW * (u * half);
                    // (slumped: a course or two gone here and there, one stretch fallen to a bank)
                    float high = (side == 2 && k == 5) ? 2.4f : 7.2f - (Pick(4) == 0 ? R(0.5f, 1.4f) : R(0f, 0.3f));
                    at.y = _ground(at.x, at.z) - 1f;
                    float face = yaw + side * 90f;
                    // (the batter: a foot wider than the top, in two lifts)
                    Kit.Box("loesswall", at, new Vector3(len + 0.2f, high * 0.55f + 1f, 4.6f), face);
                    Kit.Box("loesswall", at + Vector3.up * (high * 0.55f + 1f), new Vector3(len + 0.1f, high * 0.45f, 3.4f), face);
                    // (the parapet's stubs)
                    if (high > 6.6f) Kit.Box("loesswall", at + Vector3.up * (high + 1f) + outW * 1.35f, new Vector3(len + 0.1f, 1.0f, 0.6f), face);
                }
                // (a corner tower: a frustum of the same earth, a little over the wall)
                Vector3 corner = new Vector3(cx, 0, cz) + outW * half + alongW * half;
                corner.y = _ground(corner.x, corner.z) - 1f;
                Kit.Cylinder("loesswall", corner, 5.6f, 10.2f, 4, 4.1f);
            }
            // (the gate: two piers, a timber tower over the way, a hipped roof of grey tile)
            Kit.Begin("steppe fort gate");
            Vector3 front = turn * Vector3.back, across = turn * Vector3.right;
            Vector3 gate = new Vector3(cx, 0, cz) + front * half;
            gate.y = _ground(gate.x, gate.z) - 1f;
            for (int s = -1; s <= 1; s += 2) Kit.Box("loesswall", gate + across * (s * 6.4f), new Vector3(6f, 9.6f, 6f), yaw);
            Kit.Box("loesswall", gate + Vector3.up * 6.4f, new Vector3(7f, 3.2f, 5.4f), yaw);
            Kit.Box("darkwood", gate + Vector3.up * 9.6f, new Vector3(11f, 2.8f, 5f), yaw);
            Kit.Hip("tiles", gate + Vector3.up * 12.4f, 12.5f, 6.5f, 0f, 2.2f, 0.8f, yaw);
            Vector3 pole = gate + Vector3.up * 9.6f + across * 7.5f;
            Kit.Pole("darkwood", pole, pole + Vector3.up * 6f, 0.07f, 0.05f, 5);
            Kit.Box("standard", pole + Vector3.up * 4.4f + across * 0.9f, new Vector3(1.8f, 1.5f, 0.04f), yaw);
            // (the beacon towers on the brow, 600 m apart along the scarp; the nearest alight)
            for (int b = 0; b < 3; b++)
            {
                double along = 70 + (b - 1) * 620.0, acrossM = PlaceDress.ScarpEdge(along) + 75;
                double c = System.Math.Cos(PlaceDress.ScarpTurn), sn = System.Math.Sin(PlaceDress.ScarpTurn);
                float x = (float)(along * c + acrossM * sn), z = (float)(acrossM * c - along * sn);
                Kit.Begin("beacon tower");
                Vector3 foot = On(x, z) + Vector3.down * 1.5f;
                Kit.Cylinder("loesswall", foot, 6.2f, 11.5f, 4, 4.3f);
                Kit.Cylinder("loesswall", foot + Vector3.up * 11.5f, 4.6f, 1.1f, 4, 4.6f);
                // (its yard's low wall)
                Kit.Cylinder("loesswall", foot, 13f, 3.2f, 4, 12.4f);
                if (b == 1) Fires.Add(new Burning { At = foot + Vector3.up * 12.8f, Fire = 0f, Column = 2.6f, Smoke = new Color(0.5f, 0.48f, 0.46f, 0.6f) });
            }
        }

        /// <summary>
        /// The Ming camp inside its ring of wagons (WagonLaager's, 26 m about (0, hz + 56)): tents in rows, the standards, the water jars stood empty by the well
        /// that was dug and found dry (they were two days without water), a broken cart and loose wheels on the way to the field.
        /// </summary>
        private void SteppeCamp()
        {
            float cz = _hz + 56f;
            for (int r = 0; r < 2; r++)
                for (int k = 0; k < 4; k++)
                {
                    // (undyed felt, as the gers' roofs: the kit's linen draws blue in this place's shade)
                    float tx = -12f + k * 8f + R(-0.6f, 0.6f), tz = cz + 4f + r * 9f + R(-0.6f, 0.6f);
                    if (!Free(tx, tz, 3f)) continue;
                    Kit.Begin("tent");
                    Vector3 tp = On(tx, tz);
                    Kit.Cylinder("gerroof", tp + Vector3.down * 0.2f, 2.2f, 1.6f, 12);
                    Kit.Cone("gerroof", tp + Vector3.up * 1.4f, 2.3f, 2.2f, 12);
                }
            // (the standards: tall poles before the tents, long banners, red and the emperor's yellow)
            Kit.Begin("camp standards", low: true);
            for (int k = 0; k < 5; k++)
            {
                Vector3 p = On(-14f + k * 7f, cz - 6f + (k % 2) * 1.5f);
                float tall = k == 2 ? 9f : 6.5f;
                Kit.Pole("darkwood", p, p + Vector3.up * tall, 0.07f, 0.045f, 5);
                Kit.Box(k == 2 ? "standardgold" : "standard", p + Vector3.up * (tall - 2.4f) + Vector3.right * 0.6f, new Vector3(1.1f, 2.2f, 0.04f), 0f);
            }
            // (the dry well: a ring of spoil, the shaft's mouth, its windlass; the jars round it, some on their sides)
            Kit.Begin("dry well", low: true);
            Vector3 well = On(15f, cz - 12f);
            Kit.Cylinder("loesswall", well + Vector3.down * 0.2f, 2.6f, 0.75f, 12, 1.5f);
            Kit.Cylinder("steel", well + Vector3.up * 0.5f, 1.0f, 0.06f, 10);
            for (int s = -1; s <= 1; s += 2) Kit.Pole("timber", well + Vector3.right * (s * 1.6f), well + Vector3.right * (s * 1.3f) + Vector3.up * 2f, 0.07f, 0.06f, 5);
            Kit.Pole("timber", well + Vector3.left * 1.5f + Vector3.up * 1.9f, well + Vector3.right * 1.5f + Vector3.up * 1.9f, 0.08f, 0.08f, 6);
            Kit.Begin("water jars", low: true);
            for (int k = 0; k < 16; k++)
            {
                float a = R(0, 6.28f), d = R(3.2f, 8f);
                Vector3 p = On(15f + Mathf.Cos(a) * d, cz - 12f + Mathf.Sin(a) * d);
                float size = R(0.8f, 1.15f);
                if (k % 4 == 3)
                {
                    // (tipped over, empty)
                    Vector3 lie = new Vector3(Mathf.Cos(a * 3f), 0, Mathf.Sin(a * 3f));
                    Kit.Pole("jar", p + Vector3.up * 0.26f * size - lie * 0.32f * size, p + Vector3.up * 0.26f * size + lie * 0.1f * size, 0.16f * size, 0.27f * size, 9);
                    Kit.Pole("jar", p + Vector3.up * 0.26f * size + lie * 0.1f * size, p + Vector3.up * 0.26f * size + lie * 0.38f * size, 0.27f * size, 0.15f * size, 9);
                    continue;
                }
                Kit.Cylinder("jar", p, 0.17f * size, 0.36f * size, 9, 0.28f * size);
                Kit.Cylinder("jar", p + Vector3.up * 0.36f * size, 0.28f * size, 0.3f * size, 9, 0.14f * size);
            }
            // (the broken cart: its bed down on one corner, a wheel off and flat on the ground, another against it)
            Kit.Begin("broken cart", low: true);
            Vector3 c0 = On(-9f, _hz + 30f);
            Kit.Slab("planks", c0 + new Vector3(-1.3f, 0.95f, -0.7f), c0 + new Vector3(1.3f, 0.25f, -0.7f), c0 + new Vector3(1.3f, 0.2f, 0.7f), c0 + new Vector3(-1.3f, 0.9f, 0.7f));
            Kit.Slab("planks", c0 + new Vector3(-1.3f, 0.9f, 0.7f), c0 + new Vector3(1.3f, 0.2f, 0.7f), c0 + new Vector3(1.3f, 0.25f, -0.7f), c0 + new Vector3(-1.3f, 0.95f, -0.7f));
            Kit.Pole("timber", c0 + new Vector3(-1.1f, 0.55f, -0.9f), c0 + new Vector3(-1.1f, 0.55f, -0.78f), 0.55f, 0.55f, 14);
            Kit.Pole("timber", c0 + new Vector3(2.3f, 0.03f, 0.6f), c0 + new Vector3(2.3f, 0.12f, 0.6f), 0.55f, 0.55f, 14);
            Kit.Pole("timber", c0 + new Vector3(-1.3f, 0.9f, 0.3f), c0 + new Vector3(-3.6f, 0.1f, 0.5f), 0.045f, 0.04f, 5);
            Cart(11f, _hz + 26f, 205f);
        }

        private void WagonLaager(float from, bool behind = false)
        {
            // (behind: the ring of wagons beyond the fight's far side, where the cameras (on the near side) see it (Wei Qing's wu-gang wagons at Mobei); else off its end)
            for (int k = 0; k < 18; k++)
            {
                float a = k / 18f * Mathf.PI * 2f;
                float x = behind ? Mathf.Cos(a) * 26f : -_hx - from + Mathf.Cos(a) * 26f, z = behind ? _hz + from + 26f + Mathf.Sin(a) * 26f : Mathf.Sin(a) * 26f;
                Cart(x, z, -a * Mathf.Rad2Deg);
            }
        }

        /// <summary>
        /// Catalaunian Fields, 451 (round 9): Attila's camp inside the ring of wagons (the laager drawn in from 40 m past the far side: it stood so far back the shots
        /// barely saw it): felt tents within it.
        /// </summary>
        private void Camp(float from)
        {
            float cz = _hz + from + 26f;
            for (int k = 0; k < 9; k++)
            {
                float a = R(0, Mathf.PI * 2f), d = R(4f, 18f);
                float x = Mathf.Cos(a) * d, z = cz + Mathf.Sin(a) * d;
                if (Free(x, z, 3)) Tent(x, z);
            }
        }

        private void Baggage(float from, bool behind = false)
        {
            // (behind: the baggage beyond the fight's far side, where the cameras (on the near side) see it; else off its end)
            if (behind)
            {
                for (int k = 0; k < 6; k++) Cart(R(-25, 25), _hz + from + R(-6, 6), R(0, 360));
                for (int k = 0; k < 5; k++) Tent(R(-30, 30), _hz + from + R(10, 22));
                return;
            }
            for (int k = 0; k < 6; k++) Cart(-_hx - from + R(-10, 10), R(-20, 20), R(0, 360));
            for (int k = 0; k < 5; k++) Tent(-_hx - from - R(10, 25), R(-25, 25));
        }

        private void Paddies()
        {
            // the paddies' banks: low earth bunds in a grid past the near side (the water is the stage's carved "sea" at paddy level)
            for (int k = 0; k < 8; k++)
            {
                Kit.Begin("bund", low: true);
                float z = -_hz - 62f - k * 14f;
                Kit.Box("mud", new Vector3(0, -1.1f, z), new Vector3(400f, 0.9f, 0.9f), 0f);
            }
        }

        private void CastleGate()
        {
            // (the curtain and its gatehouse behind the fight's far side, the gate toward the fight: it stood off an end, seen edge-on)
            float z0 = _hz + (float)PlaceDress.Keep + 12f;
            Kit.Begin("curtain");
            for (float x = -60f; x < 60f; x += 8f) { var p = On(x + 4f, z0); Kit.Box("greystone", p + Vector3.down * 2f, new Vector3(8.05f, 11f, 4f), 0f); for (float c = 0; c < 8; c += 2) Kit.Box("greystone", p + new Vector3(c - 3.5f, 9f, -1.6f), new Vector3(1.1f, 1.1f, 0.7f), 0f); }
            Kit.Begin("gatehouse");
            Vector3 g = On(0, z0);
            Kit.Box("greystone", g + Vector3.down * 2f + new Vector3(-6f, 0, 0), new Vector3(6f, 16f, 7f), 0f);
            Kit.Box("greystone", g + Vector3.down * 2f + new Vector3(6f, 0, 0), new Vector3(6f, 16f, 7f), 0f);
            Kit.Box("timber", g + new Vector3(0, 0, -2.1f), new Vector3(6f, 5f, 0.4f), 0f);
        }

        private void Yard()
        {
            Fences(14);
            Kit.Begin("shed");
            // (the shed and the pells behind the yard's far side: they stood off its end)
            House("hut", -_hx * 0.5f, _hz + 12f, 8f, 5f, 1, 180f);
            for (int k = 0; k < 4; k++) { var p = On(_hx * 0.3f + k * 2.6f, _hz + 5f); Kit.Begin("pell", low: true); Kit.Pole("timber", p, p + Vector3.up * 1.8f, 0.12f, 0.1f, 6); }
        }

        /// <summary>
        /// Round 13: the ring's crowd. The viewer draws the ring (a daylight bout under the open sky); round it a floor, a rail, and tiered stands on three sides (none on the
        /// cameras' side, -z), filled with seated people as plain shapes (a body in one of the crowd's colours, a head) and a few gaps.
        /// </summary>
        private void RingCrowd()
        {
            Kit.Begin("hall floor", low: true, cast: false);
            // (the floor round the ring, not under it: the fought ground and its margin are the viewer's own)
            float e = Mathf.Max(_hx, _hz) + (float)PlaceDress.Keep, span = 45f - e;
            Kit.Flat("concrete", new Vector3(0, -1.2f, e + span / 2), 90f, span, 0f);
            Kit.Flat("concrete", new Vector3(0, -1.2f, -e - span / 2), 90f, span, 0f);
            Kit.Flat("concrete", new Vector3(e + span / 2, -1.2f, 0), span, 2 * e, 0f);
            Kit.Flat("concrete", new Vector3(-e - span / 2, -1.2f, 0), span, 2 * e, 0f);
            string[] cloth = { "linen", "redcloth", "bluecloth", "hessian", "felt", "dark", "bluecloth", "dark", "steel" };
            for (int side = 0; side < 3; side++)
            {
                float yaw = side == 1 ? 180f : side * 90f - 90f;   // (the stands at +x, +z and -x: their backs away from the ring, none on the cameras' side)
                Quaternion r = Quaternion.Euler(0, yaw, 0);
                Vector3 back = r * Vector3.back, along = r * Vector3.right;
                Kit.Begin("stand " + side);
                Kit.Box("steel", back * 10.6f + Vector3.down * 1.2f, new Vector3(23f, 1.1f, 0.2f), yaw);
                for (int t = 0; t < 10; t++)
                {
                    float d = 12f + t * 1.2f, y = -1.2f + t * 0.6f, half = d;
                    Kit.Box("seats", back * d + Vector3.up * y, new Vector3(2 * half, 0.6f, 1.2f), yaw);
                    Kit.Begin("crowd " + side + "." + t, low: true);
                    for (float a = -half + 0.5f; a < half - 0.4f; a += 0.62f)
                    {
                        if (R(0f, 1f) < 0.12f) continue;
                        Vector3 seat = back * (d + 0.15f) + along * (a + R(-0.08f, 0.08f)) + Vector3.up * (y + 0.6f);
                        float tall = R(0.9f, 1.05f);
                        Kit.Box(cloth[Pick(cloth.Length)], seat, new Vector3(0.44f, 0.58f * tall, 0.3f), yaw + R(-8f, 8f));
                        Kit.Box("skin", seat + Vector3.up * (0.58f * tall + 0.02f), new Vector3(0.19f, 0.23f, 0.21f), yaw + R(-20f, 20f));
                    }
                    Kit.Begin("stand " + side);
                }
            }
        }

        /// <summary>Round 13: the plain's distant farmyard (far side): a dozen haystacks by a low stone byre, a fence's line, a track past it.</summary>
        private void Farmyard()
        {
            float z0 = _hz + 60f, x0 = 22f;
            Kit.Begin("byre", low: true);
            Vector3 b = On(x0, z0 + 10f);
            float ground = Low(b, 14f, 6f, -6f);
            Kit.Box("stone", new Vector3(b.x, ground - 0.5f, b.z), new Vector3(14f, 3.4f, 6f), -6f);
            Kit.Gable("thatch", "stone", new Vector3(b.x, ground, b.z), 6f, 14f, 2.9f, 2.6f, 0.5f, 84f);
            Kit.Box("dark", new Vector3(b.x - 2f, ground, b.z - 3.02f), new Vector3(1.4f, 2.1f, 0.1f), -6f);
            for (int k = 0; k < 9; k++)
            {
                Kit.Begin("haystack", low: true);
                Vector3 p = On(x0 + R(-26f, 20f), z0 + R(-10f, 4f));
                if (!Free(p.x, p.z, 3)) continue;
                float h = R(0.85f, 1.15f);
                Kit.Cylinder("hay", p + Vector3.down * 0.2f, 1.6f * h, 1.6f * h, 12);
                Kit.Cone("hay", p + Vector3.up * (1.4f * h), 1.7f * h, 1.5f * h, 12);
            }
            Kit.Begin("fence", low: true);
            for (float x = x0 - 40f; x < x0 + 30f; x += 3f)
            {
                Vector3 p = On(x, z0 - 14f + Mathf.Sin(x * 0.05f) * 2f), n = On(x + 3f, z0 - 14f + Mathf.Sin((x + 3f) * 0.05f) * 2f);
                Kit.Pole("timber", p + Vector3.down * 0.2f, p + Vector3.up * 1.2f, 0.07f, 0.06f, 4);
                Kit.Pole("timber", p + Vector3.up * 0.95f, n + Vector3.up * 0.95f, 0.04f, 0.04f, 4);
            }
        }

        /// <summary>Round 13: a lone broadleaf tree (an oak's shape): a short trunk, its limbs, a crown of rounded masses; <paramref name="size"/> times 1 is some 11 m tall.</summary>
        private void LoneTree(float x, float z, float size)
        {
            Kit.Begin("lone tree", low: true);
            Vector3 p = On(x, z);
            float trunk = 3.6f * size;
            Kit.Pole("timber", p + Vector3.down * 0.3f, p + Vector3.up * trunk, 0.55f * size, 0.38f * size, 8);
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f + R(-0.3f, 0.3f), out_ = R(1.5f, 3.8f) * size;
                Vector3 m = p + new Vector3(Mathf.Cos(a) * out_, trunk + R(1.5f, 4.5f) * size, Mathf.Sin(a) * out_);
                Kit.Pole("timber", p + Vector3.up * trunk * 0.9f, m, 0.25f * size, 0.1f * size, 5);
                float rad = R(2.2f, 3.4f) * size, hi = rad * 1.1f;
                Kit.Pole("leaves", m + Vector3.down * hi * 0.45f, m, rad * 0.55f, rad, 10);
                Kit.Pole("leaves", m, m + Vector3.up * hi * 0.5f, rad, rad * 0.45f, 10);
                Kit.Cone("leaves", m + Vector3.up * hi * 0.5f, rad * 0.45f, hi * 0.12f, 10);
                Kit.Cone("leaves", m + Vector3.down * hi * 0.45f, rad * 0.55f, -0.01f, 10);
            }
            Vector3 crown = p + Vector3.up * (trunk + 5.5f * size);
            float big = 4f * size;
            Kit.Pole("leaves", crown + Vector3.down * big * 0.5f, crown, big * 0.6f, big, 12);
            Kit.Pole("leaves", crown, crown + Vector3.up * big * 0.6f, big, big * 0.4f, 12);
            Kit.Cone("leaves", crown + Vector3.up * big * 0.6f, big * 0.4f, big * 0.15f, 12);
        }

        // ---- props

        private void Stall(float x, float z, float yaw)
        {
            Kit.Begin("stall", low: true);
            Vector3 p = On(x, z);
            Vector3 along = Quaternion.Euler(0, yaw, 0) * Vector3.right, front = Quaternion.Euler(0, yaw, 0) * Vector3.back;
            Kit.Box("planks", p + front * 0.6f, new Vector3(2.4f, 0.9f, 0.8f), yaw);
            for (int c = 0; c < 4; c++)
            {
                Vector3 q = p + along * ((c % 2 == 0 ? -1 : 1) * 1.2f) + front * (c < 2 ? 1f : -1f);
                Kit.Pole("timber", q, q + Vector3.up * 2.2f, 0.05f, 0.05f, 4);
            }
            Kit.Gable(Pick(2) == 0 ? "redcloth" : "linen", null, p + Vector3.up * 2.2f, 2.2f, 2.6f, 0, 0.5f, 0.15f, yaw, 0.02f);
            Kit.Box("hay", p + front * 1.4f + along * 0.6f, new Vector3(0.5f, 0.4f, 0.4f), yaw + 10f);
        }

        private void Cart(float x, float z, float yaw)
        {
            if (!Free(x, z, 2.5f)) return;
            Kit.Begin("cart", low: true);
            Vector3 p = On(x, z);
            Vector3 along = Quaternion.Euler(0, yaw, 0) * Vector3.right, side = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Kit.Box("planks", p + Vector3.up * 0.75f, new Vector3(2.6f, 0.45f, 1.4f), yaw);
            for (int s = -1; s <= 1; s += 2)
            {
                // (final: a wheel is its rim, its hub and its spokes: the rim alone, an open hoop, read as a bent leg)
                Vector3 hub = p + Vector3.up * 0.55f + side * (s * 0.84f);
                Kit.Pole("timber", hub - side * 0.06f, hub + side * 0.06f, 0.55f, 0.55f, 14);
                Kit.Pole("timber", hub - side * 0.1f, hub + side * 0.1f, 0.09f, 0.09f, 6);
                for (int k = 0; k < 4; k++)
                {
                    Vector3 spoke = Quaternion.AngleAxis(k * 45f, side) * Vector3.up * 0.54f;
                    Kit.Pole("timber", hub - spoke, hub + spoke, 0.03f, 0.03f, 4);
                }
            }
            // (final: two shafts to the ground and a rail down each side, as a cart has; one pole from the middle of the bed read as a box on a stick)
            for (int s = -1; s <= 1; s += 2)
            {
                Kit.Pole("timber", p + along * 1.3f + side * (s * 0.5f) + Vector3.up * 0.8f, p + along * 3.5f + side * (s * 0.42f) + Vector3.up * 0.12f, 0.045f, 0.04f, 5);
            }
            if (Pick(2) == 0) Kit.Box("hay", p + Vector3.up * 1.2f, new Vector3(2.2f, 0.6f, 1.2f), yaw);
        }

        private void Carts(int n, float hx, float hz) { for (int k = 0; k < n; k++) Cart((k % 2 == 0 ? -1 : 1) * (hx + R(-3, 6)), R(-hz, hz), R(0, 360)); }

        private void Barrels(int n, float hx, float hz)
        {
            for (int k = 0; k < n; k++)
            {
                float x = R(-hx, hx), z = (Pick(2) == 0 ? -1 : 1) * hz;
                if (!Free(x, z, 1f) || PlaceDress.For(Key).SeaPull(x, z, _hx, _hz) > 0) continue;   // (not in the water: the canal town's quay)
                Kit.Begin("barrels", low: true);
                Vector3 p = On(x, z);
                Kit.Cylinder("planks", p + Vector3.down * 0.05f, 0.3f, 0.9f, 10, 0.27f);
                if (Pick(2) == 0) Kit.Box("planks", p + new Vector3(0.8f, 0, 0.2f), new Vector3(0.7f, 0.6f, 0.7f), R(0, 90));
            }
        }

        private void Well(float x, float z)
        {
            if (!Free(x, z, 1.5f)) return;
            Kit.Begin("well", low: true);
            Vector3 p = On(x, z);
            Kit.Cylinder("stone", p + Vector3.down * 0.3f, 0.9f, 1.1f, 12);
            Kit.Pole("timber", p + Vector3.left * 0.85f, p + Vector3.left * 0.85f + Vector3.up * 2.2f, 0.06f, 0.06f, 4);
            Kit.Pole("timber", p + Vector3.right * 0.85f, p + Vector3.right * 0.85f + Vector3.up * 2.2f, 0.06f, 0.06f, 4);
            Kit.Gable("thatch", null, p + Vector3.up * 2.1f, 1.4f, 2.2f, 0, 0.5f, 0.1f, 0f, 0.15f);
        }

        private void Church(float x, float z, float yaw)
        {
            Kit.Begin("church tower");
            Vector3 p = On(x, z);
            Kit.Box("stone", p + Vector3.down, new Vector3(6.5f, 22f, 6.5f), yaw);
            for (int c = 0; c < 4; c++) Kit.Box("stone", p + new Vector3((c % 2 == 0 ? -1 : 1) * 2.9f, 21f, (c < 2 ? -1 : 1) * 2.9f), new Vector3(0.8f, 1.4f, 0.8f), yaw);
            Kit.Begin("church nave");
            Kit.Box("stone", p + Vector3.down + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 13f), new Vector3(9f, 10f, 20f), yaw);
            Kit.Gable("tiles", "stone", p + Vector3.up * 9f + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 13f), 9f, 20f, 0, 4.5f, 0.4f, yaw, 0.2f);
        }

        private void Tent(float x, float z)
        {
            if (!Free(x, z, 3f)) return;
            Kit.Begin("tent");
            Vector3 p = On(x, z);
            Kit.Cylinder("linen", p + Vector3.down * 0.2f, 2.2f, 1.6f, 12);
            Kit.Cone("linen", p + Vector3.up * 1.4f, 2.3f, 2.2f, 12);
        }

        private void Boat(float x, float y, float z, float yaw, float length)
        {
            Kit.Begin("boat", low: true);
            var p = new Vector3(x, y, z);
            Kit.Box("greyplanks", p, new Vector3(length * 0.26f, 0.7f, length * 0.8f), yaw);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Kit.Box("greyplanks", p + fwd * (length * 0.43f) + Vector3.up * 0.15f, new Vector3(length * 0.15f, 0.6f, length * 0.12f), yaw);
            if (length > 7f) { Kit.Pole("timber", p + Vector3.up * 0.7f, p + Vector3.up * (length * 0.9f), 0.12f, 0.08f, 6); Kit.Slab("linen", p + Vector3.up * (length * 0.85f) - fwd * 0.2f, p + Vector3.up * (length * 0.85f) - fwd * (length * 0.35f), p + Vector3.up * 1.6f - fwd * (length * 0.35f), p + Vector3.up * 1.6f - fwd * 0.2f); }
        }

        private void Pavilion(float x, float z, float yaw, float baseHigh)
        {
            // a gate pavilion on a stone base with an arched passage (dark), timber posts and a two-tier tiled hip roof
            Kit.Begin("gate pavilion");
            Vector3 p = On(x, z);
            // (round 8: the passage open through the base, 5 m wide and 5.5 m high: two blocks and the lintel over it. A dark panel stood in for it and drew
            // a black door; the street beyond now shows through it)
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            for (int k = -1; k <= 1; k += 2) Kit.Box("greystone", p + Vector3.down * 2f + turn * new Vector3(k * 6.75f, 0, 0), new Vector3(8.5f, baseHigh + 2f, 12f), yaw);
            Kit.Box("greystone", p + Vector3.up * 5.5f, new Vector3(5.02f, Mathf.Max(0.3f, baseHigh - 5.5f), 12f), yaw, bottom: true);
            Vector3 top = p + Vector3.up * baseHigh;
            for (int c = 0; c < 6; c++) for (int d = -1; d <= 1; d += 2)
            {
                Vector3 q = top + Quaternion.Euler(0, yaw, 0) * new Vector3(-8f + c * 3.2f, 0, d * 3.6f);
                Kit.Pole("redcloth", q, q + Vector3.up * 4.2f, 0.22f, 0.2f, 8);
            }
            Kit.Hip("tiles", top + Vector3.up * 4.2f, 9f, 18f, 0, 2.2f, 2.2f, yaw + 90f);
            Kit.Box("plaster", top + Vector3.up * 5.4f, new Vector3(12f, 2.2f, 5f), yaw);
            Kit.Hip("tiles", top + Vector3.up * 7.4f, 6.5f, 14f, 0, 2.6f, 1.8f, yaw + 90f);
        }

        private void Crane(float x, float z)
        {
            Kit.Begin("gantry crane");
            Vector3 p = On(x, z);
            for (int c = 0; c < 4; c++)
            {
                Vector3 q = p + new Vector3((c % 2 == 0 ? -1 : 1) * 8f, 0, (c < 2 ? -1 : 1) * 10f);
                Kit.Box("container-red", q + Vector3.down, new Vector3(1.2f, 31f, 1.2f), 0f);
            }
            Kit.Box("container-red", p + new Vector3(0, 30f, 0), new Vector3(18f, 2.5f, 3f), 0f);
            Kit.Box("container-red", p + new Vector3(0, 30f, 18f), new Vector3(3f, 2.2f, 60f), 0f);
            Kit.Box("container-grey", p + new Vector3(0, 32.5f, -4f), new Vector3(6f, 4f, 6f), 0f);
        }

        private void Mast(float x, float z)
        {
            if (!Free(x, z, 0.5f)) return;
            Kit.Begin("lamp mast", low: true);
            Vector3 p = On(x, z);
            Kit.Pole("steel", p, p + Vector3.up * 14f, 0.18f, 0.12f, 6);
            Kit.Box("steel", p + Vector3.up * 14f, new Vector3(2.2f, 0.4f, 0.6f), 0f);
            // (a sodium floodlight: a spot down from the mast head, its pool reaching the fight. Round 15: the near masts aim past the fight, at the far stacks,
            // their reach and cones opened, so the containers the shots look at stand in light, not black against the sky; the fight stays well inside the cone)
            Vector3 aim = z < 0f ? new Vector3(0f, 1f, _hz + 4f) : new Vector3(0f, 1f, 0f);
            Lamp(x, z, new Color(1f, 0.72f, 0.4f), 48f, 13.8f, spot: true, aim: aim, cone: 110f);
        }

        private void Fences(float from)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Kit.Begin("fence", low: true);
                float z = side * (_hz + from);
                for (float x = -_hx - 30f; x < _hx + 30f; x += 2.5f)
                {
                    Vector3 a = On(x, z), b = On(x + 2.5f, z);
                    Kit.Pole("timber", a + Vector3.down * 0.2f, a + Vector3.up * 1.1f, 0.06f, 0.05f, 4);
                    Kit.Pole("timber", a + Vector3.up * 0.5f, b + Vector3.up * 0.5f, 0.035f, 0.035f, 4);
                    Kit.Pole("timber", a + Vector3.up * 0.95f, b + Vector3.up * 0.95f, 0.035f, 0.035f, 4);
                }
            }
        }

        private void Haystacks(int n, float from)
        {
            for (int k = 0; k < n; k++)
            {
                float x = R(-_hx - 40, _hx + 40), z = (k % 2 == 0 ? -1 : 1) * (_hz + from + R(4, 20));
                Kit.Begin("haystack", low: true);
                Vector3 p = On(x, z);
                Kit.Cylinder("hay", p + Vector3.down * 0.2f, 1.6f, 1.6f, 12);
                Kit.Cone("hay", p + Vector3.up * 1.4f, 1.7f, 1.5f, 12);
            }
        }

        private void Trunks(int n)
        {
            for (int k = 0; k < n; k++)
            {
                float a = R(0, Mathf.PI * 2), r = R(Mathf.Max(_hx, _hz) + 12f, Mathf.Max(_hx, _hz) + 70f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (!Free(x, z, 2)) continue;
                Kit.Begin("dead tree", low: true);
                Vector3 p = On(x, z);
                Vector3 top = p + new Vector3(R(-0.6f, 0.6f), R(2.5f, 4.5f), R(-0.6f, 0.6f));
                Kit.Pole("timber", p + Vector3.down * 0.3f, top, 0.22f, 0.08f, 6);
                for (int b = 0; b < 3; b++) { Vector3 f = Vector3.Lerp(p, top, R(0.4f, 0.9f)); Kit.Pole("timber", f, f + new Vector3(R(-1.4f, 1.4f), R(0.4f, 1.2f), R(-1.4f, 1.4f)), 0.07f, 0.02f, 4); }
            }
        }

        private void Pines(int n, float hx, float hz)
        {
            for (int k = 0; k < n; k++)
            {
                float x = (k % 2 == 0 ? -1 : 1) * (hx + R(2, 8)), z = R(-hz, hz);
                Kit.Begin("garden pine", low: true);
                Vector3 p = On(x, z);
                Kit.Pole("timber", p, p + new Vector3(R(-1, 1), 4f, R(-1, 1)), 0.2f, 0.12f, 6);
                for (int c = 0; c < 3; c++) Kit.Cone("snowroof", p + Vector3.up * (2.4f + c * 0.9f), 1.8f - c * 0.45f, 0.5f, 8);
            }
        }

        private void CompoundWall(float hx, float hz, string wall, string cap, float high, bool snow, string skirt = null, float gateX = 0f)
        {
            Kit.Begin("compound wall");
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float half = alongX ? hx : hz, at = alongX ? (side == 0 ? -hz : hz) : (side == 2 ? -hx : hx);
                for (float s = -half; s < half; s += 6f)
                {
                    float m = s + 3f;
                    if (alongX && side == 1 && Mathf.Abs(m - gateX) < 3.5f) continue;
                    float x = alongX ? m : at, z = alongX ? at : m;
                    Vector3 p = On(x, z);
                    float yaw = alongX ? 0f : 90f;
                    Kit.Box(wall, p + Vector3.down, new Vector3(6.05f, high + 1f, 0.6f), yaw);
                    if (skirt != null) Kit.Box(skirt, p + Vector3.down, new Vector3(6.05f, 2f, 0.66f), yaw);   // (a board skirt to a metre up)
                    Kit.Gable(cap, null, p + Vector3.up * high, 0.6f, 6.05f, 0, 0.3f, 0.25f, yaw + 90f, 0.08f);
                    if (snow) Kit.Gable("snowroof", null, p + Vector3.up * (high + 0.05f), 0.5f, 6.05f, 0, 0.28f, 0.2f, yaw + 90f, 0.05f);
                }
            }
        }

        private void CompoundWallAt(float x0, float z0, float hx, float hz, string wall)
        {
            Kit.Begin("yard wall", low: true);
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float half = alongX ? hx : hz, at = alongX ? (side == 0 ? -hz : hz) : (side == 2 ? -hx : hx);
                for (float s = -half; s < half; s += 5f)
                {
                    float x = x0 + (alongX ? s + 2.5f : at), z = z0 + (alongX ? at : s + 2.5f);
                    Kit.Box(wall, On(x, z) + Vector3.down, new Vector3(5.05f, 2.6f, 0.5f), alongX ? 0f : 90f);
                }
            }
        }

        // ---- the lit screens' light on the ground (live10)

        /// <summary>(live10) The screens' thrown light's strength (a share of their glow; 0: none).</summary>
        public static float SpillGain = 0.9f;
        /// <summary>(final) The thrown light's fall outward (the shader's exponent) and its tail's green and blue as shares of its red.</summary>
        public static float SpillFall = 0.8f, SpillTailGreen = 0.6f, SpillTailBlue = 0.28f;
        public static Color SpillColour = new Color(1f, 0.62f, 0.3f);
        /// <summary>(live12) The snow's glints in the thrown light (PlaceSpill's _Glint: a glint's light times the pool's there; 0: none).</summary>
        public static float SpillGlint = 8f;
        private readonly System.Collections.Generic.List<Vector3> _spillAt = new System.Collections.Generic.List<Vector3>();
        private readonly System.Collections.Generic.List<Vector2> _spillUv = new System.Collections.Generic.List<Vector2>(), _spillNear = new System.Collections.Generic.List<Vector2>();
        private Material _spillMaterial;
        private float _spillLight;

        /// <summary>A quad of a lit screen's light from <paramref name="start"/> (its near edge's middle) out along <paramref name="front"/>, <paramref name="width"/> across and
        /// <paramref name="reach"/> out, <paramref name="share"/> of the light at its near edge; <paramref name="onGround"/>: its corners laid on the ground.</summary>
        private void Spill(Vector3 start, Vector3 front, Vector3 along, float width, float reach, float share, bool onGround, float fan = 0f)
        {
            Vector3 Corner(float a, float o)
            {
                Vector3 p = start + along * (a - 0.5f) * (width + 2f * fan * o) + front * o * reach;
                if (onGround) p.y = _ground(p.x, p.z) + 0.04f;
                return p;
            }
            int n = 8;
            for (int i = 0; i < n; i++)
            {
                float o0 = (float)i / n, o1 = (float)(i + 1) / n;
                foreach (var (a, o) in new[] { (0f, o0), (1f, o0), (1f, o1), (0f, o0), (1f, o1), (0f, o1) })
                {
                    _spillAt.Add(Corner(a, o));
                    _spillUv.Add(new Vector2(a, o));
                    _spillNear.Add(new Vector2(share, 0f));
                }
            }
        }

        private void MakeSpill()
        {
            if (_spillAt.Count == 0 || SpillGain <= 0f || _spillLight <= 0f) return;
            Shader shader = Shader.Find("Hacs/Places/Spill");
            if (shader == null) return;
            var mesh = new Mesh { name = "Place spill " + Key, hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(_spillAt);
            mesh.SetUVs(0, _spillUv);
            mesh.SetUVs(1, _spillNear);
            var tris = new int[_spillAt.Count];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            // (the light on the boards and the snow a warm amber, yellower than the paper's own deep glow: its orange added over the blue snow drew magenta)
            Color glow = SpillColour * (PlaceKit.ShojiGlow * _spillLight * SpillGain);
            _spillMaterial = new Material(shader) { hideFlags = HideFlags.DontSave, name = "Place spill" };
            _spillMaterial.SetColor("_SpillColour", glow);
            _spillMaterial.SetFloat("_Glint", SpillGlint);
            // (final, Edo pass 3: a pool 2 to 3 m deep, amber to its edge: the tail's green raised to 0.82 of its red drew a yellow-green band on blue snow)
            // (the pool is Edo's own tune: the other places keep the shader's first fall and tail)
            bool edo = Key == "edoMansion";
            _spillMaterial.SetFloat("_Fall", edo ? SpillFall : 3.2f);
            _spillMaterial.SetFloat("_TailGreen", edo ? SpillTailGreen : 0.82f);
            _spillMaterial.SetFloat("_TailBlue", edo ? SpillTailBlue : 0.5f);
            var go = new GameObject("Place spill") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = _spillMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            _spillMesh = mesh;
        }
        private Mesh _spillMesh;

        // ---- lamps

        /// <summary>
        /// The arena's floods' share of a lamp of their height (round 7: four at full over the hall's floor burnt it out white in the Tracking shot; at half,
        /// over a darker floor, the floor holds its grain and the men stay the brightest thing).
        /// </summary>
        public const float FloodShare = 0.5f;

        private struct LampAt { public Vector3 At; public Color Colour; public float Range;  public float Intensity; public bool Spot; public Vector3 Aim; public float Cone; }
        private readonly System.Collections.Generic.List<LampAt> _planLamps = new System.Collections.Generic.List<LampAt>();

        /// <summary>(final) The most real-time lamps a place stands (a knob: -hacsKnob Places.PlaceDressing.LampLimit=0).</summary>
        public static int LampLimit = 4;
        private void Lamp(float x, float z, Color colour, float range, float high = 2.2f, bool spot = false, float share = 1f, Vector3? aim = null, float cone = 80f)
        {
            if (_planLamps.Count >= LampLimit) return;   // (the phone's budget: four real-time lamps at most)
            _planLamps.Add(new LampAt { At = new Vector3(x, _ground(x, z) + high, z), Colour = colour, Range = range, Intensity = share * 2.2f * Mathf.Clamp(high * high / (2.2f * 2.2f), 1f, 16f), Spot = spot, Aim = aim ?? new Vector3(0f, 1f, 0f), Cone = cone });
            _lights++;
        }

        private void MakeLamp(LampAt l)
        {
            var go = new GameObject("Place lamp") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(Root.transform, false);
            go.transform.localPosition = l.At;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            if (l.Spot)
            {
                // (a floodlight: a spot straight down from the truss, its cone a little wider than the ring)
                light.type = LightType.Spot;
                light.spotAngle = l.Cone;
                light.innerSpotAngle = l.Cone * 0.56f;
                // (aimed at the fight's middle, a metre up: the floods and the masts light the men, not the floor under the lamp)
                Vector3 to = l.Aim - l.At;
                go.transform.localRotation = to.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(to.normalized) : Quaternion.Euler(90f, 0f, 0f);
            }
            light.color = l.Colour;
            light.range = l.Range;
            // (a lamp's light falls off with the square of its height over the floor: a hall's high lamps (the arena's trusses at 8.5 m) given as much on the floor
            // as a street lamp at 2.2 m)
            light.intensity = l.Intensity;
            light.shadows = LightShadows.None;
            _lamps.Add(light);
            _lampIntensity[light] = l.Intensity;
        }

        /// <summary>
        /// The electric lamps' shadows (round 5): only the lamps nearest the fight cast them, as many as the fire's quality gives its shadowed lights but at most two
        /// (none at Low, two at Medium and High), so a hall's floodlights and a port's masts cost two shadow maps at most.
        /// </summary>
        private void ShadowNearest()
        {
            Hacs.Viewer.Showcase.Fx.FireSpec spec = Hacs.Viewer.Showcase.Fx.FireRules.For(Hacs.Viewer.Showcase.Fx.ShowcaseQuality.Choice.Quality);
            int shadowed = Mathf.Min(2, spec.ShadowedLights), points = Mathf.Max(0, global::Hacs.Viewer.Showcase.Fx.FireRules.MaxShadowed - 1);
            var ranked = new System.Collections.Generic.List<Light>(_lamps);
            ranked.Sort((a, b) => (a.transform.position - Root.transform.position).sqrMagnitude.CompareTo((b.transform.position - Root.transform.position).sqrMagnitude));
            for (int i = 0; i < ranked.Count; i++)
            {
                // (final: a point lamp's shadow is six views of the scene, a spot's one: point lamps cast only what the torches' limit leaves over its first)
                bool cast = i < shadowed && (ranked[i].type == LightType.Spot || points-- > 0);
                ranked[i].shadows = cast ? spec.Shadows : LightShadows.None;
                if (cast) { ranked[i].shadowStrength = 0.9f; ranked[i].shadowBias = 0.03f; ranked[i].shadowNormalBias = 0.3f; }
            }
        }

        /// <summary>Every planned piece's corners (for the tests): the builders' vertices.</summary>
        public System.Collections.Generic.IEnumerable<Vector3> Points()
        {
            foreach (PlaceKit.Piece piece in Kit.Pieces)
                foreach (var part in piece.Parts.Values)
                    foreach (Vector3 p in part.Positions) yield return p;
        }

        public void Dispose()
        {
            Kit.Dispose();
            if (_spillMaterial != null) UnityEngine.Object.DestroyImmediate(_spillMaterial);
            if (_spillMesh != null) UnityEngine.Object.DestroyImmediate(_spillMesh);
            if (_canalMesh != null) UnityEngine.Object.DestroyImmediate(_canalMesh);
            if (_canalMaterial != null) UnityEngine.Object.DestroyImmediate(_canalMaterial);
            if (Root != null) UnityEngine.Object.DestroyImmediate(Root);
            Root = null;
            _lamps.Clear();
        }
    }
}
