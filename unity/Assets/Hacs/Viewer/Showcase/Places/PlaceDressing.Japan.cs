using UnityEngine;

namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>
    /// (live11) The Japanese garden and the city round a daimyo's residence in winter, from PlaceKit's shapes: the owner asked the Edo mansion's grounds be more than
    /// flat snow, long halls and a few bare trees (the night-mansion reference: a lit residence behind clipped pines, rocks and lanterns). Shared pieces any Japanese
    /// place stands (cloud-pruned black pines, bare maples, azalea mounds under snow, garden rocks, stone lanterns lit or not, a frozen pond with its slab bridge,
    /// storehouses, a well, bamboo fences, a roofed gate, trodden paths, drifts, the neighbours' roofs beyond the walls); the Edo mansion's plan places them
    /// (<see cref="EdoGrounds"/>). Every piece keeps out of the floor and its margin (<see cref="Free"/>): decoration only, the sim is never asked.
    /// </summary>
    public sealed partial class PlaceDressing
    {
        /// <summary>A stone lantern (tōrō) at (x, z): the tall kasuga kind on its post, or the low wide-capped snow-viewing kind (yukimi) on three legs; its paper fire
        /// box lit, with a pool of its light on the snow round it (<see cref="Pool"/>, a night's), <paramref name="size"/> times the common size.</summary>
        public void Toro(float x, float z, float size = 1f, bool lit = true, bool yukimi = false)
        {
            if (!Free(x, z, 0.8f * size)) return;
            Kit.Begin("toro", low: true);
            Vector3 p = On(x, z);
            float s = size;
            if (yukimi)
            {
                // three legs splayed under a low fire box, the wide cap that holds the snow
                for (int k = 0; k < 3; k++)
                {
                    float a = k * 120f * Mathf.Deg2Rad;
                    Vector3 foot = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.42f * s;
                    Kit.Pole("greystone", foot + Vector3.down * 0.05f, p + Vector3.up * 0.48f * s + (foot - p) * 0.35f, 0.07f * s, 0.06f * s, 5);
                }
                Kit.Cylinder("greystone", p + Vector3.up * 0.45f * s, 0.26f * s, 0.06f * s, 6);
                Kit.Box("shoji", p + Vector3.up * 0.51f * s, new Vector3(0.36f, 0.3f, 0.36f) * s, 0f);
                for (int c = 0; c < 4; c++) Kit.Box("greystone", p + Quaternion.Euler(0, 45f + c * 90f, 0) * Vector3.forward * 0.25f * s + Vector3.up * 0.51f * s, new Vector3(0.06f, 0.3f, 0.06f) * s, 45f + c * 90f);
                Kit.Cone("greystone", p + Vector3.up * 0.8f * s, 0.75f * s, 0.26f * s, 6);
                Kit.Blob("snow", p + Vector3.up * 0.86f * s, new Vector3(0.7f, 0.2f, 0.7f) * s, R(0, 360), 0.12f, Pick(1000));
                if (lit) Pool(p, 3f * s, 0.16f);
                return;
            }
            Kit.Cylinder("greystone", p + Vector3.down * 0.1f, 0.34f * s, 0.25f * s, 6);
            Kit.Pole("greystone", p + Vector3.up * 0.15f * s, p + Vector3.up * 1.05f * s, 0.12f * s, 0.1f * s, 8);
            Kit.Cylinder("greystone", p + Vector3.up * 1.05f * s, 0.3f * s, 0.1f * s, 6);
            Kit.Box("shoji", p + Vector3.up * 1.15f * s, new Vector3(0.3f, 0.34f, 0.3f) * s, 0f);
            for (int c = 0; c < 4; c++) Kit.Box("greystone", p + Quaternion.Euler(0, 45f + c * 90f, 0) * Vector3.forward * 0.2f * s + Vector3.up * 1.15f * s, new Vector3(0.06f, 0.34f, 0.06f) * s, 45f + c * 90f);
            Kit.Cone("greystone", p + Vector3.up * 1.49f * s, 0.44f * s, 0.26f * s, 6);
            Kit.Blob("snow", p + Vector3.up * 1.55f * s, new Vector3(0.38f, 0.13f, 0.38f) * s, R(0, 360), 0.15f, Pick(1000));
            Kit.Blob("greystone", p + Vector3.up * 1.76f * s, new Vector3(0.07f, 0.1f, 0.07f) * s, 0f, 0f, 0, 0.6f, 8, 3);
            if (lit) Pool(p, 3.2f * s, 0.18f);
        }

        /// <summary>A black pine (matsu) clipped to clouds, <paramref name="height"/> m: its trunk leaning in an S, limbs out to flat pads of needles each under its
        /// cap of snow, one at the crown; <paramref name="pads"/> of them (fewer for the city's far pines); <paramref name="low"/>: one that never stands between the lens
        /// and the fight (beyond a wall), merged with the low pieces round it (PlaceKit.MergeCell).</summary>
        public void Matsu(float x, float z, float height, int pads = 6, float lean = -1f, bool low = false)
        {
            if (!Free(x, z, height * 0.4f)) return;
            Kit.Begin("matsu", low);
            Vector3 p = On(x, z);
            float way = lean >= 0f ? lean : R(0, 360);
            Vector3 side = Quaternion.Euler(0, way, 0) * Vector3.forward;
            Vector3 Trunk(float t) => p + Vector3.up * (height * 0.85f * t) + side * (height * 0.22f * Mathf.Sin(t * 2.2f)) + Vector3.Cross(side, Vector3.up) * (height * 0.06f * Mathf.Sin(t * 5f));
            const int segments = 5;
            for (int k = 0; k < segments; k++)
            {
                float t0 = k / (float)segments, t1 = (k + 1) / (float)segments;
                Kit.Pole("bark", Trunk(t0) + (k == 0 ? Vector3.down * 0.3f : Vector3.zero), Trunk(t1), Mathf.Lerp(0.055f, 0.02f, t0) * height, Mathf.Lerp(0.055f, 0.02f, t1) * height, 7);
            }
            for (int k = 0; k < pads; k++)
            {
                bool crown = k == pads - 1;
                float t = crown ? 1f : Mathf.Lerp(0.35f, 0.92f, (k + R(-0.2f, 0.2f)) / Mathf.Max(1, pads - 1));
                Vector3 from = Trunk(t);
                float turn = way + 90f + k * 137.5f + R(-20, 20);
                Vector3 out_ = Quaternion.Euler(0, turn, 0) * Vector3.forward;
                float reach = crown ? 0f : height * R(0.22f, 0.36f) * (1.15f - t * 0.5f);
                // (the limb out and a little down, then up to its pad: the trained pine's elbow)
                Vector3 elbow = from + out_ * reach * 0.6f + Vector3.down * reach * 0.12f;
                Vector3 end = from + out_ * reach + Vector3.up * (crown ? 0.25f : R(0.05f, 0.3f));
                if (!crown) { Kit.Pole("bark", from, elbow, 0.03f * height, 0.022f * height, 5); Kit.Pole("bark", elbow, end, 0.022f * height, 0.014f * height, 5); }
                float rx = crown ? height * 0.2f : reach * 0.6f + 0.55f, rz = rx * R(0.7f, 0.9f), ry = Mathf.Max(0.4f, rx * 0.58f);
                // (the lead's review: flat grey plates. Each cloud a rounded heap of needle lumps, dark green on its sides and underside, the snow only a cap
                // on its top; a second, smaller cloud off the elbow on some limbs, so the branching is not a row of plates on sticks)
                // (final, Edo pass 1, the lead: still a stack of black plates. Each cloud deeper (0.58 of its width, was 0.45) and made of seven uneven lumps
                // with a ragged outline, the snow lying lump by lump and not as one flat lid, so the edge against the sky is broken as needles break it)
                void Cloud(Vector3 at, float cx, float cy, float cz, float t2)
                {
                    const int lumps = 7;
                    for (int l = 0; l < lumps; l++)
                    {
                        Vector3 off = l == 0 ? Vector3.zero : Quaternion.Euler(0, t2 + l * 60f + R(-25, 25), 0) * Vector3.forward * cx * R(0.4f, 0.7f) + Vector3.up * cy * R(-0.35f, 0.15f);
                        float k = l == 0 ? 0.8f : R(0.38f, 0.58f);
                        Vector3 size = new Vector3(cx * k, cy * (l == 0 ? 1f : R(0.6f, 0.85f)), cz * k);
                        Kit.Blob("pine", at + off, size, t2 + l * 50f, 0.45f, Pick(10000), 0.9f, 10, 5);
                        if (l != 2) Kit.Blob("snow", at + off + Vector3.up * size.y * 0.55f, new Vector3(size.x * 0.72f, size.y * 0.42f, size.z * 0.68f), t2 + l * 50f, 0.35f, Pick(10000), 0f, 10, 3);
                    }
                }
                Cloud(end, rx, ry, rz, turn);
                if (!crown && Pick(2) == 0)
                {
                    Vector3 twig = elbow + Quaternion.Euler(0, turn + R(-70, 70), 0) * Vector3.forward * reach * 0.35f + Vector3.up * R(0.2f, 0.6f);
                    Kit.Pole("bark", elbow, twig, 0.016f * height, 0.01f * height, 4);
                    Cloud(twig, rx * 0.55f, ry * 0.7f, rz * 0.55f, turn + 40f);
                }
            }
        }

        /// <summary>A bare maple (momiji) in winter, <paramref name="height"/> m: a short trunk forking three times into a fine crown of twigs.</summary>
        public void BareTree(float x, float z, float height)
        {
            if (!Free(x, z, height * 0.3f)) return;
            Kit.Begin("bare maple");
            Vector3 p = On(x, z);
            void Branch(Vector3 from, Vector3 dir, float length, float radius, int depth)
            {
                Vector3 end = from + dir * length;
                Kit.Pole("bark", from, end, radius, radius * 0.65f, depth > 1 ? 6 : 4);
                if (depth == 0) return;
                int n = depth > 1 ? 3 : 2;
                for (int k = 0; k < n; k++)
                {
                    Vector3 d = Quaternion.AngleAxis(R(25, 45), Vector3.Cross(dir, Quaternion.Euler(0, R(0, 360), 0) * Vector3.forward).normalized) * dir;
                    d = (d + Vector3.up * 0.25f).normalized;
                    Branch(Vector3.Lerp(from, end, R(0.7f, 1f)), d, length * R(0.6f, 0.75f), radius * 0.6f, depth - 1);
                }
            }
            Branch(p + Vector3.down * 0.2f, (Vector3.up + new Vector3(R(-0.15f, 0.15f), 0, R(-0.15f, 0.15f))).normalized, height * 0.38f, height * 0.035f, 3);
        }

        /// <summary><paramref name="count"/> clipped azalea mounds (karikomi) about (x, z) under their snow, <paramref name="size"/> m across each.</summary>
        public void Shrubs(float x, float z, float size, int count)
        {
            Kit.Begin("azaleas", low: true);
            for (int k = 0; k < count; k++)
            {
                float cx = x + R(-1.2f, 1.2f) * size * (k > 0 ? 1f : 0f), cz = z + R(-1.2f, 1.2f) * size * (k > 0 ? 1f : 0f), r = R(0.55f, 1.05f) * size;
                if (!Free(cx, cz, r)) continue;
                float g = _ground(cx, cz);
                float turn = R(0, 360);
                Kit.Blob("shrub", new Vector3(cx, g - 0.06f, cz), new Vector3(r, r * 0.62f, r * 0.85f), turn, 0.2f, Pick(10000), 0f, 12, 4);
                Kit.Blob("snow", new Vector3(cx, g + r * 0.33f, cz), new Vector3(r * 0.74f, r * 0.3f, r * 0.64f), turn + R(-20, 20), 0.25f, Pick(10000), 0f, 12, 3);
            }
        }

        /// <summary>A garden rock at (x, z), <paramref name="size"/> m, set deep in the ground, its top under snow.</summary>
        public void Rock(float x, float z, float size, bool snow = true)
        {
            if (!Free(x, z, size)) return;
            float g = _ground(x, z), turn = R(0, 360);
            Kit.Blob("rock", new Vector3(x, g - size * 0.2f, z), new Vector3(size, size * R(0.55f, 0.85f), size * R(0.6f, 0.85f)), turn, 0.3f, Pick(10000), 0.3f, 10, 4);
            if (snow) Kit.Blob("snow", new Vector3(x, g + size * 0.32f, z), new Vector3(size * 0.7f, size * 0.2f, size * 0.55f), turn, 0.2f, Pick(10000), 0f, 10, 3);
        }

        /// <summary>A frozen pond of <paramref name="rx"/> by <paramref name="rz"/> m about (x, z), dark ice ringed by rocks, a granite slab bridge across it at
        /// <paramref name="bridgeZ"/> (NaN: none).</summary>
        public void Pond(float x, float z, float rx, float rz, float bridgeZ = float.NaN)
        {
            Kit.Begin("pond", low: true);
            float y = _ground(x, z) + 0.03f;
            var mid = new Vector3(x, y, z);
            const int n = 24;
            Vector3 Edge(int k)
            {
                float a = Mathf.PI * 2f * k / n, wob = 1f + 0.08f * Mathf.Sin(a * 3f + 1.3f) + 0.05f * Mathf.Sin(a * 5f);
                return mid + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz) * wob;
            }
            for (int k = 0; k < n; k++) Kit.Tri("ice", mid, Edge(k), Edge(k + 1), Vector3.up);
            for (int k = 0; k < n; k += 2)
            {
                Vector3 e = Edge(k);
                if (!float.IsNaN(bridgeZ) && Mathf.Abs(e.z - bridgeZ) < 1.3f) continue;
                Vector3 o = (e - mid).normalized;
                Rock(e.x + o.x * 0.3f, e.z + o.z * 0.3f, R(0.35f, 0.8f));
            }
            if (float.IsNaN(bridgeZ)) return;
            // the bridge: one long granite slab on a stone at each bank
            float half = rx * (1f + 0.1f) + 0.9f;
            Kit.Box("greystone", new Vector3(x, y + 0.12f, bridgeZ), new Vector3(2f * half, 0.22f, 0.95f), 0f);
            Kit.Blob("snow", new Vector3(x, y + 0.34f, bridgeZ), new Vector3(half * 0.95f, 0.06f, 0.42f), 0f, 0.05f, Pick(1000), 0f, 12, 2);
            foreach (float s in new[] { -1f, 1f }) Kit.Box("greystone", new Vector3(x + s * (half - 0.4f), y - 0.4f, bridgeZ), new Vector3(0.8f, 0.55f, 1.2f), 0f);
        }

        /// <summary>A storehouse (kura) <paramref name="width"/> by <paramref name="depth"/> m at (x, z): thick white plaster over a black-and-white tiled skirt, a
        /// heavy door and a high window in black, the tiled roof under snow.</summary>
        public void Kura(float x, float z, float width, float depth, float yaw)
        {
            if (!Free(x, z, Mathf.Max(width, depth) * 0.5f)) return;
            Kit.Begin("kura");
            var foot = new Vector3(x, 0f, z);
            foot.y = Low(foot, width, depth, yaw) - 0.05f;
            Kit.AgeGround = foot.y;
            Vector3 front = Quaternion.Euler(0, yaw, 0) * Vector3.back, along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Kit.Box("namako", foot + Vector3.down, new Vector3(width + 0.12f, 2.3f, depth + 0.12f), yaw);
            Kit.Box("whitewash", foot + Vector3.up * 1.3f, new Vector3(width, 4.3f, depth), yaw);
            Kit.Box("whitewash", foot + Vector3.up * 5.5f, new Vector3(width + 0.35f, 0.4f, depth + 0.35f), yaw);
            Kit.Box("dark", foot + front * (depth / 2 + 0.03f) + Vector3.up * 0.2f, new Vector3(1.5f, 2.3f, 0.1f), yaw);
            Kit.Box("dark", foot + front * (depth / 2 + 0.03f) + Vector3.up * 3.6f, new Vector3(0.8f, 0.7f, 0.1f), yaw);
            Kit.Box("planks", foot + front * (depth / 2 + 0.6f), new Vector3(2.2f, 0.25f, 1.1f), yaw);
            Kit.Gable("edotiles", "whitewash", foot + Vector3.up * 5.9f, depth, width, 0f, depth * 0.36f, 0.55f, yaw + 90f, 0.2f);
            Kit.Gable("snow", null, foot + Vector3.up * 6.02f, depth, width, 0f, depth * 0.36f, 0.45f, yaw + 90f, 0.1f);
            Vector3 ridge = foot + Vector3.up * (5.9f + depth * 0.36f + 0.1f);
            Kit.Pole("edotiles", ridge - along * (width / 2 + 0.5f), ridge + along * (width / 2 + 0.5f), 0.2f, 0.2f, 6);
            Kit.Contact(foot, width / 2 + 0.06f, depth / 2 + 0.06f, yaw, _ground);
        }

        /// <summary>A well (ido) at (x, z): its stone kerb, a small tiled roof on two posts over it, the pulley's beam.</summary>
        public void JapaneseWell(float x, float z, float yaw)
        {
            if (!Free(x, z, 1.5f)) return;
            Kit.Begin("well", low: true);
            Vector3 p = On(x, z), along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            Kit.Cylinder("greystone", p + Vector3.down * 0.3f, 0.62f, 1.05f, 10);
            Kit.Cylinder("dark", p + Vector3.up * 0.7f, 0.48f, 0.04f, 10);
            Kit.Blob("snow", p + Vector3.up * 0.75f, new Vector3(0.66f, 0.05f, 0.66f), 0f, 0f, 0, 0f, 12, 2);
            foreach (float s in new[] { -1f, 1f }) Kit.Pole("darkwood", p + along * s * 0.8f, p + along * s * 0.8f + Vector3.up * 2.3f, 0.07f, 0.06f, 5);
            Kit.Pole("darkwood", p - along * 0.9f + Vector3.up * 1.9f, p + along * 0.9f + Vector3.up * 1.9f, 0.05f, 0.05f, 5);
            Kit.Gable("edotiles", null, p + Vector3.up * 2.2f, 1.3f, 2.1f, 0f, 0.45f, 0.2f, yaw, 0.1f);
            Kit.Gable("snow", null, p + Vector3.up * 2.3f, 1.2f, 2.0f, 0f, 0.42f, 0.15f, yaw, 0.06f);
        }

        /// <summary>A bamboo fence (takegaki) from <paramref name="a"/> to <paramref name="b"/> (x, z): posts, rails and the close-set canes, a snow line along its top.</summary>
        public void Takegaki(Vector2 a, Vector2 b, float high = 1.7f)
        {
            Kit.Begin("bamboo fence", low: true);
            Vector2 d = b - a;
            float length = d.magnitude;
            if (length < 0.5f) return;
            float yaw = -Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            int n = Mathf.CeilToInt(length / 1.8f);
            for (int k = 0; k < n; k++)
            {
                Vector2 m = Vector2.Lerp(a, b, (k + 0.5f) / n), q = Vector2.Lerp(a, b, k / (float)n);
                if (!Free(m.x, m.y, 0.3f)) continue;
                Vector3 mid = On(m.x, m.y), post = On(q.x, q.y);
                Kit.Box("bamboo", mid + Vector3.down * 0.1f, new Vector3(length / n, high, 0.06f), yaw);
                Kit.Pole("darkwood", post + Vector3.down * 0.2f, post + Vector3.up * (high + 0.1f), 0.06f, 0.06f, 6);
                foreach (float h in new[] { 0.45f, 1.25f }) Kit.Box("darkwood", mid + Vector3.up * h, new Vector3(length / n, 0.06f, 0.12f), yaw);
                Kit.Blob("snow", mid + Vector3.up * (high - 0.08f), new Vector3(length / n * 0.52f, 0.07f, 0.09f), yaw, 0.1f, Pick(1000), 0f, 8, 2);
            }
        }

        /// <summary>A roofed gate (yakuimon) at (x, z) facing <paramref name="yaw"/>: two great posts and their tie beam, the doors shut, a tiled gable under snow.</summary>
        public void JapaneseGate(float x, float z, float yaw, float width = 4.4f)
        {
            Kit.Begin("gate");
            Vector3 p = On(x, z), along = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            foreach (float s in new[] { -1f, 1f })
            {
                Kit.Box("darkwood", p + along * s * width / 2 + Vector3.down * 0.3f, new Vector3(0.38f, 4.3f, 0.38f), yaw);
                Kit.Box("greystone", p + along * s * width / 2 + Vector3.down * 0.1f, new Vector3(0.6f, 0.3f, 0.6f), yaw);
            }
            Kit.Box("darkwood", p + Vector3.up * 3.45f, new Vector3(width + 0.9f, 0.4f, 0.42f), yaw);
            Kit.Box("darkwood", p + Vector3.up * 0.05f, new Vector3(width - 0.4f, 3.2f, 0.14f), yaw);
            Kit.Box("dark", p + Vector3.up * 0.05f, new Vector3(0.05f, 3.2f, 0.16f), yaw);
            Kit.Gable("edotiles", null, p + Vector3.up * 3.95f, 2.8f, width + 1.4f, 0f, 1.1f, 0.6f, yaw + 90f, 0.18f);
            Kit.Gable("snow", null, p + Vector3.up * 4.07f, 2.7f, width + 1.3f, 0f, 1.08f, 0.5f, yaw + 90f, 0.08f);
            Vector3 ridge = p + Vector3.up * (3.95f + 1.15f);
            Kit.Pole("edotiles", ridge - along * (width / 2 + 1.3f), ridge + along * (width / 2 + 1.3f), 0.2f, 0.2f, 6);
        }

        /// <summary>A trodden path in the snow through <paramref name="points"/> (x, z), <paramref name="width"/> m: greyer, packed snow following the ground, with
        /// stepping stones (tobi-ishi) along it where <paramref name="stones"/>.</summary>
        public static string PathSurface = "trodden";
        public void Path(Vector2[] points, float width, bool stones = false)
        {
            // (a sheet on the ground casts no shadow: its own drew it a dark band)
            Kit.Begin("path", low: true, cast: false);
            for (int k = 0; k + 1 < points.Length; k++)
            {
                Vector2 a = points[k], b = points[k + 1], d = b - a;
                float length = d.magnitude;
                if (length < 0.1f) continue;
                Vector2 side = new Vector2(-d.y, d.x) / length * (width / 2f);
                int n = Mathf.CeilToInt(length / 1.5f);
                for (int i = 0; i < n; i++)
                {
                    Vector2 p0 = Vector2.Lerp(a, b, i / (float)n), p1 = Vector2.Lerp(a, b, (i + 1) / (float)n);
                    if (!Free((p0.x + p1.x) / 2, (p0.y + p1.y) / 2, width / 2)) continue;
                    Vector3 G(Vector2 q) => new Vector3(q.x, _ground(q.x, q.y) + 0.025f, q.y);
                    Kit.Face(PathSurface, G(p0 - side), G(p1 - side), G(p1 + side), G(p0 + side), Vector3.up);
                }
            }
            if (!stones) return;
            Kit.Begin("stepping stones", low: true);
            for (int k = 0; k + 1 < points.Length; k++)
            {
                Vector2 a = points[k], b = points[k + 1], d = b - a;
                float length = d.magnitude;
                if (length < 0.1f) continue;
                Vector2 side = new Vector2(-d.y, d.x) / length * (width / 2f);
                // (each stone sunk in a rim of snow, set off the line by a hand's breadth either way and at uneven strides: a row of black ovals read)
                for (float t = 0.4f; t < length; t += R(0.6f, 1.15f))
                {
                    Vector2 q = Vector2.Lerp(a, b, t / length) + side.normalized * R(-0.35f, 0.35f);
                    if (!Free(q.x, q.y, 0.4f)) continue;
                    float r = R(0.24f, 0.4f), g = _ground(q.x, q.y);
                    Kit.Blob("greystone", new Vector3(q.x, g - 0.04f, q.y), new Vector3(r, 0.1f, r * R(0.7f, 0.9f)), R(0, 360), 0.15f, Pick(10000), 0.5f, 9, 2);
                    Kit.Blob(PathSurface, new Vector3(q.x, g - 0.02f, q.y), new Vector3(r + 0.14f, 0.07f, r * 0.85f + 0.14f), R(0, 360), 0.2f, Pick(10000), 0f, 10, 2);
                    // (live11, judged in the player: still black ovals down the lit path from the fixed view; each stone under a crust of snow, its dark showing only
                    // at the edge, as a garden's stones lie in a snowfall nobody has swept; rim and crust in the path's own white: the kit's "snow" reads darker than it)
                    Kit.Blob(PathSurface, new Vector3(q.x, g + 0.05f, q.y), new Vector3(r * 0.78f, 0.045f, r * 0.62f), R(0, 360), 0.3f, Pick(10000), 0f, 10, 2);
                }
            }
        }

        /// <summary>A drift of snow heaped against a wall's foot at (x, z) along <paramref name="yaw"/>'s x, <paramref name="length"/> m, <paramref name="high"/> m high.</summary>
        public void Drift(float x, float z, float yaw, float length, float high, float deep)
        {
            if (!Free(x, z, deep)) return;
            Kit.Blob("snow", new Vector3(x, _ground(x, z) - 0.05f, z), new Vector3(length / 2f, high, deep), yaw, 0.18f, Pick(10000), 0f, 12, 3);
        }

        /// <summary>A light's pool on the ground about <paramref name="middle"/> (the lit screens' spill shader, radial), <paramref name="share"/> of the screens' light.</summary>
        private void Pool(Vector3 middle, float radius, float share)
        {
            const int n = 16;
            Vector3 G(Vector3 q) { q.y = _ground(q.x, q.z) + 0.045f; return q; }
            Vector3 c = G(middle);
            for (int k = 0; k < n; k++)
            {
                float a0 = Mathf.PI * 2f * k / n, a1 = Mathf.PI * 2f * (k + 1) / n;
                Vector3 p0 = G(middle + new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * radius), p1 = G(middle + new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * radius);
                _spillAt.Add(c); _spillAt.Add(p0); _spillAt.Add(p1);
                _spillUv.Add(new Vector2(0.5f, 0f)); _spillUv.Add(new Vector2(0.5f, 1f)); _spillUv.Add(new Vector2(0.5f, 1f));
                for (int i = 0; i < 3; i++) _spillNear.Add(new Vector2(share, 0f));
            }
        }

        /// <summary>
        /// The city round the compound (the owner: "not empty white"): beyond each wall a lane, the neighbours' tile-capped walls and their halls' snowy roofs,
        /// townhouses behind with a lit screen here and there, black pines among them; rows <paramref name="rows"/> deep, in one piece a row.
        /// </summary>
        public void EdoTown(float wx, float wz, int rows = 4)
        {
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float sign = side % 2 == 0 ? -1f : 1f;
                float wall = alongX ? wz : wx, span = (alongX ? wx : wz) + 40f;
                float yaw = alongX ? (sign < 0 ? 0f : 180f) : (sign < 0 ? 90f : 270f);
                Vector3 At(float u, float o) => alongX ? new Vector3(u, 0, sign * (wall + o)) : new Vector3(sign * (wall + o), 0, u);
                // the neighbours' wall across the lane
                Kit.Begin("town wall", low: true);
                for (float u = -span; u < span; u += 6f)
                {
                    Vector3 q = At(u + 3f, 7f);
                    q.y = _ground(q.x, q.z);
                    float turn = alongX ? 0f : 90f;
                    Kit.Box("whitewash", q + Vector3.down, new Vector3(6.05f, 3.4f, 0.55f), turn);
                    Kit.Box("timber", q + Vector3.down, new Vector3(6.1f, 1.9f, 0.6f), turn);
                    Kit.Gable("edotiles", null, q + Vector3.up * 2.4f, 0.6f, 6.05f, 0, 0.3f, 0.25f, turn + 90f, 0.08f);
                    Kit.Gable("snow", null, q + Vector3.up * 2.45f, 0.5f, 6.05f, 0, 0.28f, 0.2f, turn + 90f, 0.05f);
                }
                for (int row = 0; row < rows; row++)
                {
                    Kit.Begin("town row", low: true);
                    float o = 14f + row * 15f;
                    for (float u = -span - row * 10f; u < span + row * 10f; u += R(9f, 14f))
                    {
                        if (Pick(7) == 0) { Vector3 t = At(u, o + R(-2, 2)); Matsu(t.x, t.z, R(5f, 8f), 3, low: true); Kit.Begin("town row", low: true); continue; }
                        float w = R(7f, 12f), d = R(6f, 9f), storeys = Pick(4) == 0 ? 2 : 1;
                        Vector3 f = At(u, o + R(-1.5f, 1.5f));
                        f.y = Low(f, w, d, yaw) - 0.05f;
                        float high = 2.8f * storeys;
                        bool plaster = Pick(3) != 0;
                        Kit.Box(plaster ? "whitewash" : "darkwood", f + Vector3.down, new Vector3(w, high + 1f, d), yaw);
                        Kit.Hip("edotiles", f + Vector3.up * high, d, w, 0, d * 0.32f, 0.8f, yaw + 90f);
                        Kit.Hip("snow", f + Vector3.up * (high + 0.12f), d, w, 0, d * 0.32f, 0.7f, yaw + 90f);
                        if (Pick(3) == 0)
                        {
                            Vector3 face = Quaternion.Euler(0, yaw, 0) * Vector3.back;
                            Kit.Box("shoji", f + face * (d / 2 + 0.03f) + Vector3.up * 0.9f, new Vector3(R(1.2f, 2.4f), 1.1f, 0.06f), yaw);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// (live11) The Edo mansion's grounds inside its wall (the compound <paramref name="wx"/> by <paramref name="wz"/> half sizes, the residence's front at
        /// <paramref name="front"/>): a pond garden on the west with its pines, rocks, lanterns and azaleas; the south garden's stepping-stone path between lanterns;
        /// the storehouses, the well and the bamboo fences of the service yards in the corners; the lanterns before the verandah; drifts at the walls; the trodden
        /// paths from the gate.
        /// </summary>
        /// <summary>
        /// (final, Edo pass 2) What a place's garden plants in the landscape's own models (PlaceLandscape.Plan.Planted, as Pyongyang's town trees): the Edo mansion's
        /// tall pines along its walls and behind its halls, young pines and scanned boulders in its garden, all outside the floor and its margin. Empty elsewhere.
        /// </summary>
        public static System.Collections.Generic.List<PlaceScatter.Thing> Garden(string key, double hx, double hz)
        {
            var things = new System.Collections.Generic.List<PlaceScatter.Thing>();
            if (key != "edoMansion") return things;
            double wx = hx + PlaceDress.Keep + 13, wz = hz + PlaceDress.Keep + 23;
            void Put(PlaceScatter.Kind kind, double x, double z, double high, double turn)
            {
                if (!PlaceDress.Kept(x, z, hx, hz, 1.5)) things.Add(new PlaceScatter.Thing { Kind = kind, X = x, Z = z, Height = high, Turn = turn });
            }
            // tall pines: past the north wall behind the residence, inside the south and west walls
            Put(PlaceScatter.Kind.Pine, -wx + 6, wz + 4.5, 13, 20); Put(PlaceScatter.Kind.Pine, -wx * 0.45, wz + 5.5, 15, 140); Put(PlaceScatter.Kind.Pine, -4, wz + 4, 12, 260);
            Put(PlaceScatter.Kind.Pine, wx * 0.35, wz + 5, 16, 80); Put(PlaceScatter.Kind.Pine, wx - 5, wz + 4.5, 13, 200);
            Put(PlaceScatter.Kind.Pine, -wx * 0.35, -(wz - 3), 10, 310); Put(PlaceScatter.Kind.Pine, wx * 0.3, -(wz - 3.5), 12, 50);
            Put(PlaceScatter.Kind.Pine, -(wx - 2.5), -16, 11, 170); Put(PlaceScatter.Kind.Pine, -(wx - 2.5), 21, 13, 100);
            // young pines by the pond and in the south garden
            Put(PlaceScatter.Kind.Young, -(wx - 8), -6, 3.2, 30); Put(PlaceScatter.Kind.Young, -(wx - 9), 12, 2.6, 200); Put(PlaceScatter.Kind.Young, 9, -(hz + 11), 3.6, 120);
            Put(PlaceScatter.Kind.Young, -9, -(hz + 13), 2.8, 280); Put(PlaceScatter.Kind.Young, wx - 10, -(wz - 12), 3.4, 60);
            // boulders: by the pond, in the south garden, at the stepping path's start
            Put(PlaceScatter.Kind.Boulder, -(wx - 10.5), 1.5, 1.5, 40); Put(PlaceScatter.Kind.Rock, -(wx - 11.6), 0.1, 0.8, 200);
            Put(PlaceScatter.Kind.Boulder, 3, -(hz + 12), 1.7, 130); Put(PlaceScatter.Kind.Rock, 4.8, -(hz + 13), 0.9, 300);
            Put(PlaceScatter.Kind.Boulder, -20, -(hz + 15), 1.3, 250); Put(PlaceScatter.Kind.Rock, -18.5, -(hz + 15.8), 0.7, 20);
            return things;
        }

        private void EdoGrounds(float wx, float wz, float front, float gateX)
        {
            // the lanterns before the verandah, their lamps the warm pools on the snow (the two real lamps the phone's budget leaves)
            foreach (int k in new[] { -1, 1 })
            {
                float lx = k * _hx * 0.55f, lz = front - 2.5f;
                Toro(lx, lz, 1.1f, true);
                Lamp(lx, lz, new Color(1f, 0.62f, 0.32f), 9f, 1.3f);
                Shrubs(k * (_hx * 0.55f + 4.5f), front - 3f, 0.75f, 3);
                Rock(k * (_hx * 0.55f - 2.2f), front - 3.2f, 0.55f);
            }
            Matsu(-_hx - 1.5f, front - 3.5f, 4.2f, 5, 90f);
            Matsu(_hx + 1.5f, front - 3.5f, 3.8f, 4, 270f);
            // the pond garden on the west
            float px = -(wx - 5.5f), pz = 3f;
            Pond(px, pz, 3.3f, 6.2f, pz + 1.8f);
            Toro(px + 4.2f, pz + 7.5f, 1f, true, yukimi: true);
            Toro(px + 4.5f, pz - 7.8f, 0.9f, true);
            Matsu(px + 4f, pz - 3.5f, 5.5f, 6, 270f);
            Matsu(px - 2.5f, pz + 11.5f, 6.5f, 7);
            Matsu(px - 2f, pz - 12f, 4.6f, 5);
            BareTree(px + 1.5f, pz - 19f, 6.5f);
            BareTree(px + 3.5f, pz + 16.5f, 5.5f);
            Shrubs(px + 3.5f, pz - 12f, 1f, 4);
            Shrubs(px - 3f, pz - 17f, 1.1f, 5);
            Shrubs(px + 4.5f, pz + 12f, 0.9f, 3);
            Shrubs(px - 3.5f, pz + 7f, 0.8f, 3);
            Rock(px + 5f, pz - 15f, 0.9f); Rock(px + 6f, pz - 14f, 0.5f); Rock(px + 4.2f, pz - 16f, 0.6f);
            // the service yard in the south-west corner: a storehouse and the well behind a bamboo fence
            Kura(-(wx - 6f), -(wz - 7f), 8f, 6f, 90f);
            JapaneseWell(-(wx - 14f), -(wz - 5f), 0f);
            Takegaki(new Vector2(-(wx - 0.5f), -(wz - 13f)), new Vector2(-(wx - 9f), -(wz - 13f)));
            Takegaki(new Vector2(-(wx - 12f), -(wz - 13f)), new Vector2(-(wx - 17f), -(wz - 13f)));
            // the south garden: a stepping-stone path between lanterns, a great pine, maples, azaleas and rocks; a second storehouse in the south-east yard
            float sz = -(_hz + 6f);
            Path(new[] { new Vector2(-_hx - 2f, sz), new Vector2(-6f, sz - 1.5f), new Vector2(6f, sz - 0.5f), new Vector2(_hx + 2f, sz - 2f) }, 1.3f, stones: true);
            Toro(-7f, sz + 1.5f, 1f, true);
            Lamp(-7f, sz + 1.5f, new Color(1f, 0.6f, 0.3f), 7f, 1.15f);
            Toro(8f, sz + 1.3f, 1f, true);
            Matsu(13f, sz - 7f, 7f, 7);
            Matsu(-14f, sz - 8f, 5f, 6);
            BareTree(-2f, sz - 11f, 6.5f);
            BareTree(4f, -(wz - 3f), 5.5f);
            Shrubs(1.5f, sz - 4f, 1.1f, 5);
            Shrubs(-10f, sz - 4.5f, 1f, 4);
            Shrubs(_hx + 1f, sz + 1f, 0.9f, 3);
            Rock(5f, sz - 6.5f, 1.1f); Rock(6.4f, sz - 5.6f, 0.6f); Rock(-4f, sz - 5f, 0.7f);
            // (live11, the lead: the fixed view read an empty courtyard: the south-west corner of the garden, where that view's foreground falls (its eye
            // at -28, -22), a pine over a snow-lantern, azaleas and rocks at the stepping path's start)
            // (live12, judged in the player: that group stood under and left of the frame (the lantern 7 m from the eye, below its foot). Moved out to where the
            // fixed view's ground is, 12 to 18 m out: the pine over the stepping path on the frame's right, the lantern by the stepping path in the frame's lower
            // middle, lit (a real lamp: its light on the azaleas and the rocks round it, not only a pool on the snow), the south garden's first lantern lit too)
            // (final, Edo pass 1: at -11.5, -20.5 the pine stood 16 m from the fixed eye and was cut by the frame's right edge, a black stack over the path; farther
            // along the path it stands whole against the snow, under the south garden's lantern)
            Matsu(-3.5f, -21.5f, 6f, 7, 330f);
            Toro(-16f, -14.3f, 1f, true);
            Lamp(-16f, -14.3f, new Color(1f, 0.6f, 0.3f), 7f, 1.15f);
            Shrubs(-19.2f, -14.6f, 0.85f, 3);
            Shrubs(-22.6f, -12.2f, 0.9f, 3);
            Shrubs(-13.2f, -14.4f, 0.7f, 2);
            Rock(-17.6f, -14.3f, 0.6f); Rock(-14.2f, -14.1f, 0.7f); Rock(-21.6f, -14.8f, 0.5f);
            Kura(wx - 6.5f, -(wz - 6.5f), 7f, 5.5f, 0f);
            Takegaki(new Vector2(_hx + 3f, -(wz - 14f)), new Vector2(wx - 0.5f, -(wz - 14f)));
            // the paths from the gate to the residence and the fight
            Path(new[] { new Vector2(gateX + 1.5f, front - 3f), new Vector2(-_hx - 3.5f, front - 4f), new Vector2(-_hx - 3.5f, _hz + 2f) }, 1.6f);
            // (final, Edo pass 3: the yard. A swept path from the gate to the residence (dark ground showing, a low bank of snow each side), the snow trodden
            // along both verandahs, lanterns inside the gate so it and the wall read in the mid ground, and one trained pine's limb across the fixed view's
            // upper right, near the lens and clear of the fight)
            {
                string was = PathSurface;
                PathSurface = "swept";
                var sweep = new[] { new Vector2(gateX, wz - 1f), new Vector2(gateX + 1.5f, front - 3f), new Vector2(-_hx * 0.44f, front - 3f) };
                Path(sweep, 2.2f);
                PathSurface = was;
                Kit.Begin("swept banks", low: true);
                for (int k = 0; k + 1 < sweep.Length; k++)
                {
                    Vector2 d = sweep[k + 1] - sweep[k];
                    float length = d.magnitude, yaw = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 90f;
                    Vector2 side = new Vector2(-d.y, d.x) / length * 1.35f;
                    for (float t = 1f; t < length - 0.5f; t += 2.6f)
                        foreach (float e in new[] { -1f, 1f })
                        {
                            Vector2 q = sweep[k] + d * (t / length) + side * e;
                            if (Free(q.x, q.y, 1.4f)) Drift(q.x, q.y, yaw, 2.8f, 0.2f, 0.5f);
                        }
                }
                Path(new[] { new Vector2(-_hx * 0.44f, front - 3f), new Vector2(_hx + 4f, front - 3f) }, 1.6f);
                Toro(gateX - 2.4f, wz - 3f, 1f, true);
                Toro(gateX + 2.4f, wz - 3f, 1f, true);
                Matsu(-25.5f, -23.5f, 8f, 5, 60f);
            }
            // drifts at the walls' feet inside, and under the halls' back eaves
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float half = alongX ? wx : wz, at = alongX ? (side == 0 ? -wz : wz) : (side == 2 ? -wx : wx), inward = (side % 2 == 0) ? 1f : -1f;
                Kit.Begin("drift", low: true);
                for (float s = -half + 2f; s < half - 2f; s += R(3.5f, 6f))
                {
                    float x = alongX ? s : at + inward * 0.5f, z = alongX ? at + inward * 0.5f : s;
                    if (alongX && side == 1 && Mathf.Abs(x - gateX) < 3.5f) continue;
                    Drift(x, z, alongX ? 0f : 90f, R(3f, 5.5f), R(0.35f, 0.75f), R(0.9f, 1.6f));
                }
            }
        }
    }
}
