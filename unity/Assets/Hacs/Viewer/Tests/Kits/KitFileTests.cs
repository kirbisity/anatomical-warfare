using System;
using System.IO;
using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    /// <summary>The kit file's reader (<see cref="KitFile"/>, kit v1): what it reads, what it does without, and that what is wrong is said. No UnityEngine here (unity/dotnet-kits runs it too).</summary>
    public sealed class KitFileTests
    {
        [Test]
        public void TheSampleReads()
        {
            foreach (string level in new[] { "near", "crowd", "far" })
            {
                KitFile kit = KitFile.Read(KitSample.Make(level), "Sample." + level);
                Assert.That(kit.Kit, Is.EqualTo("Sample"));
                Assert.That(kit.Level, Is.EqualTo(level));
                Assert.That(kit.Bones.Length, Is.EqualTo(level == "far" ? 0 : 12), "2 on the helmet, 2 mixes, 4 x 2 panels");
                Assert.That(kit.Replaces, Is.EqualTo(new[] { "armor", "head" }));
                Assert.That(kit.Covers.Length, Is.EqualTo(1));
                Assert.That(kit.Covers[0].Bone, Is.EqualTo(Rig.Chest));
                Assert.That(kit.Covers[0].ArcFrom, Is.EqualTo(-Math.PI / 2).Within(1e-12));
                Assert.That(kit.Covers[0].Clothes, Is.True);
                Assert.That(kit.Normal.Length, Is.EqualTo(kit.Vertices * 3), "normals made where the file has none");
                for (int v = 0; v < kit.Vertices; v++) Assert.That(kit.BoneIndex[v * 4], Is.LessThan(Rig.BoneCount + kit.Bones.Length));
                Assert.That(kit.Parts[kit.Part[0]], Is.EqualTo("helmet.bowl"));
                Assert.That(kit.Normal[3 * 13 * 3], Is.GreaterThan(0.3), "the bowl's front looks forward");
            }
        }

        private const string Bones = "['pelvis','spine','chest','neck','head','lClavicle','lUpperArm','lForearm','rClavicle','rUpperArm','rForearm','lThigh','lShin','lFoot','rThigh','rShin','rFoot'";
        private const string Arrays = "{'position':[0,'f32',3],'bones':[36,'u8',4],'weights':[48,'f32',4],'index':[96,'u32',3]}";

        /// <summary>One triangle: 36 bytes of positions, 12 of bones, 48 of weights, 12 of indices.</summary>
        private static byte[] One(string bones = Bones + "]", string arrays = Arrays, int bone = 4, uint third = 2, uint version = 1, float weight = 1)
        {
            var data = new MemoryStream();
            var w = new BinaryWriter(data);
            foreach (float v in new[] { 0f, 0, 0, 1, 0, 0, 0, 1, 0 }) w.Write(v);
            for (int v = 0; v < 3; v++) w.Write(bone);
            for (int i = 0; i < 12; i++) w.Write(i % 4 == 0 ? weight : 0f);
            foreach (uint v in new[] { 0u, 1u, third }) w.Write(v);
            return KitSample.Pack("{'vertices':3,'triangles':1,'bones':" + bones + ",'arrays':" + arrays + "}", data.ToArray(), version);
        }

        [Test]
        public void WhatMayBeLeftOutMay()
        {
            KitFile kit = KitFile.Read(One(weight: 3));
            Assert.That(kit.Bones.Length + kit.Covers.Length + kit.Replaces.Length, Is.EqualTo(0));
            Assert.That(kit.Body, Is.EqualTo("standard"));
            Assert.That(kit.Weights[0], Is.EqualTo(1), "weights made to sum to one");
            Assert.That(kit.Normal[2], Is.EqualTo(1).Within(1e-6));
            Assert.That(kit.Sway.Length, Is.EqualTo(3));
            Assert.That(kit.Uv.Length, Is.EqualTo(6));
        }

        [Test]
        public void TheRigsBonesAreTakenByName()
        {
            string swapped = Bones.Replace("'head'", "'x'").Replace("'pelvis'", "'head'").Replace("'x'", "'pelvis'") + "]";
            Assert.That(KitFile.Read(One(swapped)).BoneIndex[0], Is.EqualTo(Rig.Pelvis));
        }

        private static void Wrong(byte[] file, string says)
        {
            var e = Assert.Throws<InvalidDataException>(() => KitFile.Read(file, "K"));
            Assert.That(e.Message, Does.Contain(says));
            Assert.That(e.Message, Does.StartWith("K"));
        }

        [Test]
        public void WhatIsWrongIsSaid()
        {
            Wrong(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 }, "gzip");
            Wrong(One(version: 2), "version 2");
            Wrong(One(third: 7), "names vertex 7");
            Wrong(One(bone: 30), "rides bone 30");
            Wrong(One(weight: 0), "no weight");
            Wrong(One(Bones.Replace("'head'", "'hed'") + "]"), "'hed'");
            Wrong(One(arrays: "{'position':[0,'f32',3]}"), "no 'weights'");
            Wrong(One(arrays: "{'position':[100,'f32',3]}"), "past the file's end");
            Wrong(One(arrays: "{'position':[0,'f64',3]}"), "f64");
            Wrong(One(Bones + ",{'name':'a','kind':'spring'}]"), "'spring'");
            Wrong(One(Bones + ",{'name':'a','kind':'mix','a':'lUpperArm'}]"), "missing");
            Wrong(One(Bones + ",{'name':'a','kind':'hinge','parent':'b','joint':[0,0,0],'rest':[0,1,0],'length':1}]"), "no bone before it");
        }

        [Test]
        public void ABadHingeIsSaid()
        {
            var flap = new KitBone { Name = "flap", Hinge = true, Rest = new D3(0, -1, 0), Axis = new D3(0, 1, 0), Length = 0.2 };
            var e = Assert.Throws<InvalidDataException>(() => new KitBones(KitBodies.Bind("standard", out _), new[] { flap }, "K"));
            Assert.That(e.Message, Does.Contain("'flap'"));
        }
    }
}
