using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// A small kit of boxes and panels in the kit file's own format, on the standard body: a bowl on the head with a standing plume, a neck guard, a gorget, a lame
    /// across each elbow and four skirt panels of two segments: what the tests read in place of a modelled kit.
    /// </summary>
    public sealed class KitSample
    {
        private readonly List<string> _bones = new List<string>();
        private readonly Dictionary<string, int> _index = new Dictionary<string, int>();
        private readonly List<string> _parts = new List<string>(), _zones = new List<string>();
        private readonly List<float> _p = new List<float>(), _uv = new List<float>(), _sway = new List<float>();
        private readonly List<int> _bone = new List<int>(), _zone = new List<int>(), _part = new List<int>(), _tri = new List<int>();
        private readonly string _level;

        private KitSample(string level)
        {
            _level = level;
            foreach (string name in Rig.Names) _index[name] = _index.Count;
        }

        // (the JSON is written with ' for ", turned at the end)
        private static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);
        private static string V(D3 v) => "[" + N(v.X) + "," + N(v.Y) + "," + N(v.Z) + "]";

        private void Bone(string name, string json)
        {
            _index[name] = _index.Count;
            _bones.Add("{'name':'" + name + "'," + json + "}");
        }

        private static int Of(List<string> list, string name)
        {
            if (!list.Contains(name)) list.Add(name);
            return list.IndexOf(name);
        }

        /// <summary>A grid of points as one sheet riding one bone, its faces looking along u × v.</summary>
        private void Sheet(string part, string zone, string bone, int rows, int cols, Func<double, double, D3> at, double sway0 = 0, double sway1 = 0)
        {
            int start = _p.Count / 3, on = _index[bone], z = Of(_zones, zone), q = Of(_parts, part);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    double v = r / (rows - 1.0), u = c / (cols - 1.0);
                    D3 p = at(u, v);
                    _p.AddRange(new[] { (float)p.X, (float)p.Y, (float)p.Z });
                    _uv.AddRange(new[] { (float)u, (float)v });
                    _sway.Add((float)(sway0 + (sway1 - sway0) * v));
                    _bone.Add(on);
                    _zone.Add(z);
                    _part.Add(q);
                }
            for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c + 1 < cols; c++)
                {
                    int a = start + r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                    _tri.AddRange(new[] { a, b, d, b, e, d });
                }
        }

        private void Box(string part, string zone, string bone, D3 middle, D3 half)
        {
            D3 P(double a, double b, double c) => D3.Add(middle, new D3(half.X * a, half.Y * b, half.Z * c));
            foreach (int s in new[] { 1, -1 })
            {
                Sheet(part, zone, bone, 2, 2, (u, v) => P(s, s * (2 * u - 1), 2 * v - 1));
                Sheet(part, zone, bone, 2, 2, (u, v) => P(2 * v - 1, s, s * (2 * u - 1)));
                Sheet(part, zone, bone, 2, 2, (u, v) => P(s * (2 * u - 1), 2 * v - 1, s));
            }
        }

        private static string Leg(BoneFrame[] bind, char side)
        {
            BoneFrame thigh = bind[side == 'l' ? Rig.LThigh : Rig.RThigh], shin = bind[side == 'l' ? Rig.LShin : Rig.RShin];
            string Stop(string bone, BoneFrame f, double from, double to, double ra, double rb) => "{'bone':'" + side + bone + "','a':" + V(D3.Add(f.Origin, D3.Scale(f.Y, from))) + ",'b':" + V(D3.Add(f.Origin, D3.Scale(f.Y, to)))
                + ",'ra':" + N(ra) + ",'rb':" + N(rb) + "}";
            return Stop("Thigh", thigh, 0.05, 0.42, 0.095, 0.07) + "," + Stop("Shin", shin, 0, 0.38, 0.07, 0.06);
        }

        /// <summary>The file's bytes. <paramref name="level"/>: near, crowd or far (far has no kit bones).</summary>
        public static byte[] Make(string level = "near")
        {
            var kit = new KitSample(level);
            bool far = level == "far";
            BoneFrame[] bind = KitBodies.Bind("standard", out double r);
            D3 head = bind[Rig.Head].Origin;
            kit.Sheet("helmet.bowl", "steel", "head", 6, 13, (u, v) =>
            {
                double a = 2 * Math.PI * u, tall = Math.PI / 2 * (1 - v), wide = (r + 0.03) * Math.Cos(tall);
                return new D3(head.X + wide * Math.Cos(a), head.Y + 0.02 + (r + 0.06) * Math.Sin(tall), wide * Math.Sin(a));
            });
            string plume = "head", nape = "head";
            if (!far)
            {
                plume = "plume";
                nape = "nape";
                kit.Bone(plume, "'kind':'hinge','parent':'head','joint':" + V(new D3(head.X, head.Y + r + 0.08, 0)) + ",'axis':null,'rest':[0,1,0],'length':0.16,'halfWidth':0.02,'limit':35,'pushed':35,'hang':0.6,'slide':0,'ground':false,'stops':[]");
                kit.Bone(nape, "'kind':'hinge','parent':'head','joint':" + V(new D3(head.X - r - 0.03, head.Y - 0.02, 0)) + ",'axis':[0,0,-1],'rest':[0,-1,0],'length':0.14,'halfWidth':0.1,'limit':20,'pushed':70,'hang':0.6,'slide':0,'ground':false,"
                    + "'stops':[{'bone':'chest','a':[0.03,1.33,-0.12],'b':[0.03,1.33,0.12],'ra':0.07,'rb':0.07}]");
            }
            kit.Box("helmet.plume", "tuft", plume, new D3(head.X, head.Y + r + 0.16, 0), new D3(0.015, 0.08, 0.015));
            kit.Sheet("helmet.nape", "cloth", nape, 4, 5, (u, v) => new D3(head.X - r - 0.03 - 0.01 * v, head.Y - 0.02 - 0.14 * v, 0.1 - 0.2 * u), 0, 1);
            kit.Box("gorget", "steel", "chest", new D3(0.02, 1.33, 0), new D3(0.13, 0.03, 0.13));
            foreach (char side in "lr")
            {
                string on = side + "UpperArm";
                if (!far)
                {
                    on = side + "Elbow";
                    kit.Bone(on, "'kind':'mix','a':'" + side + "UpperArm','b':'" + side + "Forearm','share':0.5");
                }
                kit.Box(side + "Arm", "steel", on, bind[side == 'l' ? Rig.LForearm : Rig.RForearm].Origin, new D3(0.06, 0.03, 0.06));
            }
            string legs = Leg(bind, 'l') + "," + Leg(bind, 'r');
            foreach (string name in new[] { "lFront", "rFront", "lBack", "rBack" })
            {
                double sign = name[0] == 'l' ? 1 : -1, facing = (name.EndsWith("Front") ? 25 : 155) * Math.PI / 180;
                D3 outward = new D3(Math.Cos(facing), 0, sign * Math.Sin(facing)), rest = new D3(0, -1, 0), axis = D3.Cross(rest, outward);
                D3 joint = D3.Add(new D3(0, 0.95, 0), D3.Scale(outward, 0.21)), knee = D3.Add(joint, D3.Scale(rest, 0.24));
                string upper = "pelvis", lower = "pelvis";
                if (!far)
                {
                    upper = name + ".1";
                    lower = name + ".2";
                    string Hinge(string parent, D3 at, double limit) => "'kind':'hinge','parent':'" + parent + "','joint':" + V(at) + ",'axis':" + V(axis) + ",'rest':" + V(rest)
                        + ",'length':0.24,'halfWidth':0.14,'limit':" + N(limit) + ",'pushed':125,'hang':1,'slide':0.05,'ground':true,'stops':[" + legs + "]";
                    kit.Bone(upper, Hinge("pelvis", joint, 20));
                    kit.Bone(lower, Hinge(upper, knee, 60));
                }
                for (int s = 0; s < 2; s++)
                {
                    D3 top = s == 0 ? joint : knee;
                    kit.Sheet("skirt." + name, "cloth", s == 0 ? upper : lower, 4, 5, (u, v) => D3.Add(top, D3.Add(D3.Scale(rest, 0.24 * v), D3.Scale(axis, 0.14 * (2 * u - 1)))), s * 0.5, s * 0.5 + 0.5);
                }
            }
            return kit.Write();
        }

        private byte[] Write()
        {
            int n = _p.Count / 3, at = 0;
            var arrays = new StringBuilder();
            var data = new MemoryStream();
            var w = new BinaryWriter(data);
            void Array(string name, string type, int width, Action write)
            {
                arrays.Append(arrays.Length > 0 ? "," : "").Append("'" + name + "':[" + at + ",'" + type + "'," + width + "]");
                write();
                at = (int)data.Length;
            }
            Array("position", "f32", 3, () => { foreach (float v in _p) w.Write(v); });
            Array("uv", "f32", 2, () => { foreach (float v in _uv) w.Write(v); });
            Array("bones", "u8", 4, () => { foreach (int b in _bone) w.Write(b); });
            Array("weights", "f32", 4, () => { for (int i = 0; i < n * 4; i++) w.Write(i % 4 == 0 ? 1f : 0f); });
            Array("zone", "u8", 1, () => { foreach (int z in _zone) w.Write((byte)z); });
            Array("part", "u8", 1, () => { foreach (int q in _part) w.Write((byte)q); });
            Array("sway", "f32", 1, () => { foreach (float v in _sway) w.Write(v); });
            Array("index", "u32", 3, () => { foreach (int i in _tri) w.Write(i); });
            string Names(IEnumerable<string> names) => "'" + string.Join("','", names) + "'";
            return Pack("{'kit':'Sample','level':'" + _level + "','body':'standard','heightM':1.7424,'bones':[" + Names(Rig.Names) + (_bones.Count > 0 ? "," + string.Join(",", _bones) : "")
                + "],'parts':[" + Names(_parts) + "],'zones':[" + Names(_zones) + "],'replaces':['armor','head'],'covers':[{'bone':'chest','from':0.1,'to':0.9,'arcFrom':-90,'arcTo':90,'hide':'all'}],"
                + "'vertices':" + n + ",'triangles':" + _tri.Count / 3 + ",'arrays':{" + arrays + "}}", data.ToArray());
        }

        /// <summary>A kit file of a header (' for ") and its arrays' bytes.</summary>
        public static byte[] Pack(string header, byte[] data, uint version = 1)
        {
            var file = new MemoryStream();
            using (var gz = new GZipStream(file, CompressionLevel.Optimal, true))
            {
                byte[] text = Encoding.UTF8.GetBytes(header.Replace('\'', '"'));
                gz.Write(Encoding.ASCII.GetBytes("AWKT"), 0, 4);
                gz.Write(BitConverter.GetBytes(version), 0, 4);
                gz.Write(BitConverter.GetBytes((uint)text.Length), 0, 4);
                gz.Write(text, 0, text.Length);
                gz.Write(data, 0, data.Length);
            }
            return file.ToArray();
        }
    }
}
