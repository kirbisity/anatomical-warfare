using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>A stretch of the man a kit's fixed, closed piece hides: a run of a rig bone (shares of origin to end), an arc round it (rad; 0 the front, positive to the l side).</summary>
    public struct KitCover
    {
        public int Bone;
        public double From, To, ArcFrom, ArcTo;
        /// <summary>The game's clothes hidden with his skin (else his skin alone).</summary>
        public bool Clothes;
    }

    /// <summary>A body a kit was made on that is not the standard: its skin's bind frames (each bone's x, y, z axes and origin), its girths (trunk, upper arm, forearm, thigh, shank: skinRadius, m) and three lengths (m).</summary>
    public sealed class KitOwnBody
    {
        public double[] Rows, Girths;
        public double Head, Forearm, Neck;
    }

    /// <summary>
    /// One level of an armour kit as its modeller wrote it (kit v1: <c>&lt;Kit&gt;.&lt;level&gt;.kit.bytes</c>, gzip of "AWKT", u32 version 1, u32 header length, a UTF-8 JSON
    /// header, then the arrays, little-endian, at the header's byte offsets after it). In the JS world's axes, on the kit's own body's bind pose.
    /// Position, index, bones and weights are required, and the rig's 17 names; anything else missing is given its plain default. What is wrong throws
    /// <see cref="InvalidDataException"/> naming the kit and the field.
    /// </summary>
    public sealed class KitFile
    {
        public string Kit = "", Level = "", Body = "standard";
        /// <summary>The body it was made on where that is somebody's own (Tools~ common/dump_person.mjs), or null: the standard.</summary>
        public KitOwnBody Own;
        public double HeightM = 1.7424;
        public int Vertices, Triangles;
        /// <summary>The kit's bones after the rig's 17, in order.</summary>
        public KitBone[] Bones = Array.Empty<KitBone>();
        public string[] Parts = { "" }, Zones = { "cloth" }, Replaces = Array.Empty<string>();
        public KitCover[] Covers = Array.Empty<KitCover>();
        /// <summary>In a file of many men's parts (<see cref="KitRecipes"/>): what each part hides, for those who wear it.</summary>
        public Dictionary<string, KitCover[]> PartCovers = new Dictionary<string, KitCover[]>();
        public float[] Position, Normal, Uv, Weights, Sway;
        /// <summary>Four a vertex: 0-16 the rig's (<see cref="Rig.Names"/>' order, whatever the file's), then <see cref="Bones"/>.</summary>
        public int[] BoneIndex;
        /// <summary>Per vertex: its zone (an index into <see cref="Zones"/>), its part (into <see cref="Parts"/>), 0 an outer face or 1 an inner one.</summary>
        public byte[] Zone, Part, Side;
        /// <summary>How black with soot each vertex is (0 to 255), or null: a kit that has none.</summary>
        public byte[] Soot;
        /// <summary>Three a triangle, counter-clockwise from outside in the JS world's axes.</summary>
        public int[] Index;

        public const int StopsMost = 4;

        private int[][] _ofPart;
        private readonly object _sorting = new object();

        /// <summary>
        /// Each part's triangles (their first places in <see cref="Index"/>), sorted out once a file, on whichever thread asks first. A family's file holds a hundred men's parts, and who asks for one man's
        /// collar or cap read all of them.
        /// </summary>
        public int[][] TrianglesOf { get { lock (_sorting) return _ofPart ??= Sorted(); } }

        private int[][] Sorted()
        {
            var lists = new List<int>[Parts.Length];
            for (int p = 0; p < lists.Length; p++) lists[p] = new List<int>();
            for (int t = 0; t < Index.Length; t += 3) lists[Part[Index[t]]].Add(t);
            return Array.ConvertAll(lists, l => l.ToArray());
        }

        public static KitFile Read(byte[] file, string name = "kit")
        {
            byte[] raw;
            try
            {
                using (var gz = new GZipStream(new MemoryStream(file), CompressionMode.Decompress))
                using (var all = new MemoryStream())
                {
                    gz.CopyTo(all);
                    raw = all.ToArray();
                }
            }
            // (Unity's Mono says an IOException of bytes that are no gzip)
            catch (Exception e) when (e is InvalidDataException || e is IOException) { throw new InvalidDataException(name + ": not a kit file (not gzip)"); }
            if (raw.Length < 12 || raw[0] != 'A' || raw[1] != 'W' || raw[2] != 'K' || raw[3] != 'T') throw new InvalidDataException(name + ": not a kit file (no AWKT)");
            uint version = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(4)), header = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(8));
            if (version != 1) throw new InvalidDataException(name + ": kit file version " + version + ", this reads 1");
            if (header > raw.Length - 12) throw new InvalidDataException(name + ": the header runs past the file's end");
            try { return Read(Data.ParseJson(Encoding.UTF8.GetString(raw, 12, (int)header), name), raw, 12 + (int)header, name); }
            catch (FormatException e) { throw new InvalidDataException(name + ": " + e.Message, e); }
        }

        private static KitFile Read(DataNode h, byte[] raw, int start, string name)
        {
            var kit = new KitFile { Vertices = h["vertices"].Int(), Triangles = h["triangles"].Int() };
            if (kit.Vertices <= 0 || kit.Triangles <= 0) throw new InvalidDataException(name + ": no vertices or no triangles");
            kit.Kit = Text(h, "kit", name);
            kit.Level = Text(h, "level", "");
            kit.Body = Text(h, "body", "standard");
            kit.HeightM = Number(h, "heightM", kit.HeightM);
            if (Has(h, "bind")) kit.Own = OwnBodyOf(h, name);
            if (Has(h, "parts") && h["parts"].Count > 0) kit.Parts = Texts(h["parts"]);
            if (Has(h, "zones") && h["zones"].Count > 0) kit.Zones = Texts(h["zones"]);
            if (Has(h, "replaces")) kit.Replaces = Texts(h["replaces"]);
            int[] order = kit.ReadBones(h["bones"], name);
            if (Has(h, "covers")) kit.Covers = CoversOf(h["covers"], name);
            if (Has(h, "partCovers")) foreach (KeyValuePair<string, DataNode> part in h["partCovers"].Members) kit.PartCovers[part.Key] = CoversOf(part.Value, name);

            DataNode arrays = h["arrays"];
            int n = kit.Vertices;
            ReadOnlySpan<byte> At(string key, string type, int size, int width, int count, bool required)
            {
                if (!Has(arrays, key)) return required ? throw new InvalidDataException(name + ": no '" + key + "' array") : default;
                DataNode a = arrays[key];
                if (a[1].Text() != type || a[2].Int() != width) throw new InvalidDataException(name + ": '" + key + "' is " + a[1].Text() + " x " + a[2].Int() + ", kit v1 has " + type + " x " + width);
                long from = (long)start + a[0].Int(), length = (long)count * width * size;
                if (a[0].Int() < 0 || from + length > raw.Length) throw new InvalidDataException(name + ": '" + key + "' runs past the file's end");
                return raw.AsSpan((int)from, (int)length);
            }
            float[] Floats(string key, int width, bool required)
            {
                ReadOnlySpan<byte> bytes = At(key, "f32", 4, width, n, required);
                if (bytes.IsEmpty) return null;
                var values = new float[n * width];
                for (int i = 0; i < values.Length; i++)
                {
                    values[i] = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(i * 4)));
                    if (float.IsNaN(values[i]) || float.IsInfinity(values[i])) throw new InvalidDataException(name + ": '" + key + "' of vertex " + i / width + " is not a number");
                }
                return values;
            }
            byte[] Bytes(string key, int below)
            {
                ReadOnlySpan<byte> bytes = At(key, "u8", 1, 1, n, false);
                if (bytes.IsEmpty) return new byte[n];
                for (int v = 0; v < n; v++) if (bytes[v] >= below) throw new InvalidDataException(name + ": '" + key + "' of vertex " + v + " is " + bytes[v] + ", of " + below);
                return bytes.ToArray();
            }
            kit.Position = Floats("position", 3, true);
            kit.Weights = Floats("weights", 4, true);
            kit.Uv = Floats("uv", 2, false) ?? new float[n * 2];
            kit.Sway = Floats("sway", 1, false) ?? new float[n];
            kit.Zone = Bytes("zone", kit.Zones.Length);
            kit.Part = Bytes("part", kit.Parts.Length);
            kit.Side = Bytes("side", 256);
            if (Has(arrays, "soot")) kit.Soot = Bytes("soot", 256);
            ReadOnlySpan<byte> index = At("index", "u32", 4, 3, kit.Triangles, true);
            kit.Index = new int[kit.Triangles * 3];
            for (int i = 0; i < kit.Index.Length; i++)
            {
                uint v = BinaryPrimitives.ReadUInt32LittleEndian(index.Slice(i * 4));
                if (v >= n) throw new InvalidDataException(name + ": triangle " + i / 3 + " names vertex " + v + ", of " + n);
                kit.Index[i] = (int)v;
            }
            ReadOnlySpan<byte> bones = At("bones", "u8", 1, 4, n, true);
            kit.BoneIndex = new int[n * 4];
            for (int v = 0; v < n; v++)
            {
                double sum = 0;
                for (int s = 0; s < 4; s++) sum += kit.Weights[v * 4 + s];
                if (!(sum > 1e-3)) throw new InvalidDataException(name + ": vertex " + v + " has no weight");
                for (int s = 0; s < 4; s++)
                {
                    int at = v * 4 + s, bone = bones[at];
                    kit.Weights[at] = (float)(kit.Weights[at] / sum);
                    if (bone >= order.Length)
                    {
                        if (kit.Weights[at] != 0) throw new InvalidDataException(name + ": vertex " + v + " rides bone " + bone + ", of " + order.Length);
                        bone = 0;
                    }
                    kit.BoneIndex[at] = order[bone];
                }
            }
            kit.Normal = Floats("normal", 3, false) ?? Normals(kit.Position, kit.Index);
            return kit;
        }

        private static KitOwnBody OwnBodyOf(DataNode h, string name)
        {
            DataNode bind = h["bind"], girths = h["girths"], lengths = h["lengths"];
            if (bind.Count != Rig.BoneCount || girths.Count != 5) throw new InvalidDataException(name + ": its own body has " + bind.Count + " bones and " + girths.Count + " girths, the rig " + Rig.BoneCount + " and 5");
            var own = new KitOwnBody { Rows = new double[Rig.BoneCount * 12], Girths = new double[5], Head = Number(lengths, "headRadius", 0), Forearm = Number(lengths, "forearmToFist", 0), Neck = Number(lengths, "neckToHead", 0) };
            for (int b = 0; b < Rig.BoneCount; b++) for (int k = 0; k < 12; k++) own.Rows[b * 12 + k] = bind[b][k].Number();
            for (int g = 0; g < 5; g++) if (!((own.Girths[g] = girths[g].Number()) > 0)) throw new InvalidDataException(name + ": its own body has no girth " + g);
            if (!(own.Head > 0) || !(own.Forearm > 0) || !(own.Neck > 0)) throw new InvalidDataException(name + ": its own body has no head, forearm or neck");
            return own;
        }

        private static KitCover[] CoversOf(DataNode list, string name)
        {
            var covers = new KitCover[list.Count];
            for (int i = 0; i < covers.Length; i++)
            {
                DataNode c = list[i];
                covers[i] = new KitCover
                {
                    Bone = RigBone(c["bone"], name), From = Number(c, "from", 0), To = Number(c, "to", 1),
                    ArcFrom = Number(c, "arcFrom", -180) * Math.PI / 180, ArcTo = Number(c, "arcTo", 180) * Math.PI / 180, Clothes = Text(c, "hide", "all") != "skin",
                };
            }
            return covers;
        }

        /// <summary>
        /// A kit of some of this file's parts, in the order named, called <paramref name="kit"/>: their points and triangles as they are, the kit's own bones that they ride (and those these hang
        /// on), and what they hide. A part the file has not (a coarse level leaves the small ones out) is on its list with nothing drawn, so a man's parts are the same at every level; none of them at all throws.
        /// </summary>
        public KitFile Only(string kit, string[] parts)
        {
            var place = new int[Parts.Length];
            var taken = new List<string>();
            var covers = new List<KitCover>(Covers);
            for (int i = 0; i < place.Length; i++) place[i] = -1;
            foreach (string part in parts)
            {
                if (taken.Contains(part)) continue;
                int at = Array.IndexOf(Parts, part);
                if (at >= 0) place[at] = taken.Count;
                taken.Add(part);
                if (PartCovers.TryGetValue(part, out KitCover[] his)) covers.AddRange(his);
            }
            var to = new int[Vertices];
            var points = new List<int>();
            for (int v = 0; v < Vertices; v++)
            {
                to[v] = place[Part[v]] < 0 ? -1 : points.Count;
                if (to[v] >= 0) points.Add(v);
            }
            var index = new List<int>();
            for (int t = 0; t < Index.Length; t += 3) if (to[Index[t]] >= 0) for (int c = 0; c < 3; c++) index.Add(to[Index[t + c]]);
            if (index.Count == 0) throw new InvalidDataException(kit + ": none of its parts are in " + Kit + "." + Level);
            int[] order = points.ToArray();
            var made = new KitFile
            {
                Kit = kit, Level = Level, Body = Body, Own = Own, Soot = Soot == null ? null : KitCovers.Pick(Soot, order, 1), HeightM = HeightM, Vertices = order.Length, Triangles = index.Count / 3, Parts = taken.ToArray(), Zones = Zones, Replaces = Replaces, Covers = covers.ToArray(),
                Position = KitCovers.Pick(Position, order, 3), Normal = KitCovers.Pick(Normal, order, 3), Uv = KitCovers.Pick(Uv, order, 2), Weights = KitCovers.Pick(Weights, order, 4), Sway = KitCovers.Pick(Sway, order, 1),
                BoneIndex = KitCovers.Pick(BoneIndex, order, 4), Zone = KitCovers.Pick(Zone, order, 1), Part = KitCovers.Pick(Part, order, 1), Side = KitCovers.Pick(Side, order, 1), Index = index.ToArray(),
            };
            for (int v = 0; v < made.Part.Length; v++) made.Part[v] = (byte)place[made.Part[v]];

            var used = new bool[Bones.Length];
            for (int s = 0; s < made.BoneIndex.Length; s++) if (made.Weights[s] > 0 && made.BoneIndex[s] >= Rig.BoneCount) used[made.BoneIndex[s] - Rig.BoneCount] = true;
            // (a parent comes before its child)
            void Keep(int bone) { if (bone >= Rig.BoneCount) used[bone - Rig.BoneCount] = true; }
            for (int b = Bones.Length - 1; b >= 0; b--)
            {
                if (!used[b]) continue;
                if (!Bones[b].Hinge) { Keep(Bones[b].A); Keep(Bones[b].B); continue; }
                Keep(Bones[b].Parent);
                foreach (KitStop stop in Bones[b].Stops) Keep(stop.Bone);
            }
            var bones = new List<KitBone>();
            var now = new int[Rig.BoneCount + Bones.Length];
            for (int b = 0; b < Rig.BoneCount; b++) now[b] = b;
            for (int b = 0, kept = 0; b < Bones.Length; b++)
            {
                if (!used[b]) continue;
                now[Rig.BoneCount + b] = Rig.BoneCount + kept++;
                bones.Add(Bones[b].Moved(now));
            }
            made.Bones = bones.ToArray();
            for (int s = 0; s < made.BoneIndex.Length; s++) made.BoneIndex[s] = now[made.BoneIndex[s]];
            return made;
        }

        /// <summary>The bones' records; returns where each of the file's bones is in ours (the rig's 17 by name, then its own as they come).</summary>
        private int[] ReadBones(DataNode list, string name)
        {
            var order = new List<int>();
            var names = new Dictionary<string, int>();
            for (int i = 0; i < Rig.BoneCount; i++) names[Rig.Names[i]] = i;
            var made = new List<KitBone>();
            foreach (DataNode node in list.Items)
            {
                if (node.IsString)
                {
                    if (made.Count > 0) throw new InvalidDataException(name + ": the rig's bones come before the kit's own");
                    order.Add(RigBone(node, name));
                    continue;
                }
                int BoneOf(DataNode of) => of.IsNumber ? of.Int() < order.Count ? order[of.Int()] : throw new InvalidDataException(name + ": " + of.Path + " names a later bone")
                    : names.TryGetValue(of.Text(), out int found) ? found : throw new InvalidDataException(name + ": " + of.Path + " is '" + of.Text() + "', no bone before it");
                var bone = new KitBone { Name = Text(node, "name", "bone " + (Rig.BoneCount + made.Count)) };
                string kind = node["kind"].Text();
                if (kind == "mix")
                {
                    bone.A = BoneOf(node["a"]);
                    bone.B = BoneOf(node["b"]);
                    bone.Share = Math.Max(0, Math.Min(1, node["share"].Number()));
                }
                else if (kind == "hinge")
                {
                    bone.Hinge = true;
                    bone.Parent = BoneOf(node["parent"]);
                    bone.Joint = Vector(node["joint"]);
                    bone.Rest = Vector(node["rest"]);
                    bone.Free = !Has(node, "axis");
                    if (!bone.Free) bone.Axis = Vector(node["axis"]);
                    bone.Length = node["length"].Number();
                    bone.HalfWidth = Number(node, "halfWidth", 0.1);
                    bone.Limit = Number(node, "limit", 20) * Math.PI / 180;
                    bone.Pushed = Number(node, "pushed", 135) * Math.PI / 180;
                    bone.Hang = Number(node, "hang", 1);
                    bone.Slide = Number(node, "slide", 0);
                    bone.Ground = Has(node, "ground") && node["ground"].Bool();
                    if (Has(node, "stops"))
                    {
                        if (node["stops"].Count > StopsMost) throw new InvalidDataException(name + ": " + node.Path + " '" + bone.Name + "' has " + node["stops"].Count + " stops, at most " + StopsMost);
                        bone.Stops = new KitStop[node["stops"].Count];
                        for (int i = 0; i < bone.Stops.Length; i++)
                        {
                            DataNode s = node["stops"][i];
                            bool mount = s["bone"].IsString && s["bone"].Text() == "mount";
                            bone.Stops[i] = mount ? new KitStop { Bone = KitStop.Mount } : new KitStop { Bone = BoneOf(s["bone"]), A = Vector(s["a"]), B = Vector(s["b"]), Ra = s["ra"].Number(), Rb = s["rb"].Number() };
                        }
                    }
                }
                else throw new InvalidDataException(name + ": " + node.Path + " is a '" + kind + "', kit v1 has mix and hinge");
                if (names.ContainsKey(bone.Name)) throw new InvalidDataException(name + ": two bones named '" + bone.Name + "'");
                names[bone.Name] = Rig.BoneCount + made.Count;
                order.Add(Rig.BoneCount + made.Count);
                made.Add(bone);
            }
            Bones = made.ToArray();
            return order.ToArray();
        }

        private static int RigBone(DataNode node, string name)
        {
            int bone = Array.IndexOf(Rig.Names, node.Text());
            return bone >= 0 ? bone : throw new InvalidDataException(name + ": " + node.Path + " is '" + node.Text() + "', no bone of the rig");
        }

        private static bool Has(DataNode node, string key) => node.Has(key) && !node[key].IsNull;
        private static string Text(DataNode node, string key, string otherwise) => Has(node, key) ? node[key].Text() : otherwise;
        private static double Number(DataNode node, string key, double otherwise) => Has(node, key) ? node[key].Number() : otherwise;
        private static D3 Vector(DataNode node) => new D3(node[0].Number(), node[1].Number(), node[2].Number());

        private static string[] Texts(DataNode node)
        {
            var texts = new string[node.Count];
            for (int i = 0; i < texts.Length; i++) texts[i] = node[i].Text();
            return texts;
        }

        /// <summary>Normals from the faces, by their size, for a file without them.</summary>
        private static float[] Normals(float[] p, int[] index)
        {
            var sums = new double[p.Length];
            for (int t = 0; t < index.Length; t += 3)
            {
                int a = index[t] * 3, b = index[t + 1] * 3, c = index[t + 2] * 3;
                D3 n = D3.Cross(new D3(p[b] - p[a], p[b + 1] - p[a + 1], p[b + 2] - p[a + 2]), new D3(p[c] - p[a], p[c + 1] - p[a + 1], p[c + 2] - p[a + 2]));
                for (int corner = 0; corner < 3; corner++)
                {
                    int at = index[t + corner] * 3;
                    sums[at] += n.X;
                    sums[at + 1] += n.Y;
                    sums[at + 2] += n.Z;
                }
            }
            var normals = new float[p.Length];
            for (int v = 0; v < p.Length; v += 3)
            {
                D3 n = D3.Normalize(new D3(sums[v], sums[v + 1], sums[v + 2]));
                normals[v] = (float)n.X;
                normals[v + 1] = (float)n.Y;
                normals[v + 2] = (float)n.Z;
            }
            return normals;
        }
    }
}
