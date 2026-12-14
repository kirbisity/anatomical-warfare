using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hacs.Sim;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// Slice G4-W1c, the lofted armour's paint and split, against the JS:
    /// (1) three.js r128's Color (Tests/Golden/threelite-w1.json), bit for bit;
    /// (2) the page's tile and cloth choices on many inputs (Tests/Golden/loftpaint.json: detailKindOf, clothCellOf, armourTileOf, the uv functions over
    ///     ring runs, pieceMaterial on every paint of ARMOR_KINDS, clothMaterialOf, clothWearOf, roleColors for the first designs of every outfit);
    /// (3) the two duel men's whole paint and split (Tests/Golden/loftarmour.json: roleColors, the worn colours, the steel mask, the triangles' parts).
    /// </summary>
    public class LoftPaintTests
    {
        // ---- the golden files' shapes
        [Serializable] private class ColorGolden { public ColorVectors vectors; }
        [Serializable] private class ColorVectors { public SetHex[] setHex; public SetRgb[] setRGB; public SetStyle[] setStyle; public GetHex[] getHex; public GetHexString[] getHexString; public Multiply[] multiplyScalar; public Lerp[] lerp; public Equal[] equals; public SetScalar[] setScalar; }
        [Serializable] private class SetHex { public int hex; public string[] rgb; }
        [Serializable] private class SetRgb { public string[] @in, rgb; }
        [Serializable] private class SetScalar { public string @in; public string[] rgb; }
        [Serializable] private class SetStyle { public string style; public string[] rgb; }
        [Serializable] private class GetHex { public string[] rgb; public int hex; }
        [Serializable] private class GetHexString { public string[] rgb; public string text; }
        [Serializable] private class Multiply { public int hex; public string f; public string[] rgb; }
        [Serializable] private class Lerp { public int hex, hex2; public string alpha; public string[] rgb; }
        [Serializable] private class Equal { public int hex, hex2; public bool equal; }

        [Serializable] private class PaintGolden
        {
            public DetailKind[] detailKinds; public ClothCell[] cloth; public bool[] metalCells; public TileInfo[] tiles; public string[] armourTile;
            public RingRun[] ringRuns; public PieceMaterial[] pieceMaterials; public WearOf[] wearOf; public DressCase[] dresses;
        }
        [Serializable] private class DetailKind { public string u, kind; }
        [Serializable] private class ClothCell { public string u, v; public int cell; }
        [Serializable] private class TileInfo { public string kind; public string[] size; public bool laced; }
        [Serializable] private class RingRun
        {
            public string[] rings; public string inflate, girth, length; public string[] along; public bool rising;
            public FieldUv[] fields; public string[] whole, strip; public PlateUv[] plate; public ClothUv[] cloth;
        }
        [Serializable] private class FieldUv { public string kind; public string[] uv; }
        [Serializable] private class PlateUv { public string place, angle, kind; public string[] uv; }
        [Serializable] private class ClothUv { public string material, along, share; public string[] uv; }
        [Serializable] private class PieceMaterial { public string paint, material; }
        [Serializable] private class WearOf { public string kind, amount; }
        [Serializable] private class DressCase
        {
            public string key; public int corner; public string dress; public string[] roleNames; public string[] roleColors;
            public string faction, outfit, look; public string[] materials, materialRoles;
        }

        [Serializable] private class ArmourGolden { public string[] roles; public ArmourBody[] bodies; }
        [Serializable] private class ArmourBody
        {
            public string key, sex, inputs, look, dress; public int corner;
            public GRecord record; public GBase @base; public GFinal final; public GPaint paint;
        }
        [Serializable] private class GRecord { public int flags, template; public string heightM, neckIndex; public string[] breastplate, lengths, segments; }
        [Serializable] private class GBase { public string scalars, rings; }
        [Serializable] private class GFinal { public int vertices; public string positions, normals, indices, regions, uvs, skinIndex, skinWeight; }
        [Serializable] private class GPaint { public string[] roleNames; public string roleColors, wearAmount, colors, steelMask, split; public string[] splitKinds; }

        private static string Golden(string name) => Path.Combine(Application.dataPath, "Hacs", "Viewer", "Tests", "Golden", name);
        private static ColorGolden _colors;
        private static PaintGolden _paint;
        private static ArmourGolden _armour;
        private static ColorGolden Colors => _colors ??= JsonUtility.FromJson<ColorGolden>(File.ReadAllText(Golden("threelite-w1.json")));
        private static PaintGolden Paint => _paint ??= JsonUtility.FromJson<PaintGolden>(File.ReadAllText(Golden("loftpaint.json")));
        private static ArmourGolden Armour => _armour ??= JsonUtility.FromJson<ArmourGolden>(File.ReadAllText(Golden("loftarmour.json")));

        // ---- decoding
        private static double Bits(string hex) => BitConverter.Int64BitsToDouble((long)ulong.Parse(hex, NumberStyles.HexNumber));
        private static double F64(string text) => Bits(text.Substring(text.IndexOf(' ') + 1));
        private static string BitsOf(double x) => BitConverter.DoubleToInt64Bits(x).ToString("x16");
        private static byte[] Bytes(string b64) => Convert.FromBase64String(b64);
        private static float[] F32s(string b64) { byte[] b = Bytes(b64); var o = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static double[] F64s(string b64) { byte[] b = Bytes(b64); var o = new double[b.Length / 8]; Buffer.BlockCopy(b, 0, o, 0, b.Length); return o; }
        private static int[] U16s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = b[i * 2] | (b[i * 2 + 1] << 8); return o; }
        private static int[] U8s(string b64) { byte[] b = Bytes(b64); var o = new int[b.Length]; for (int i = 0; i < o.Length; i++) o[i] = b[i]; return o; }

        private static void SameColor(string[] want, R128Color got, string what)
        {
            Assert.AreEqual(want[0], BitsOf(got.R), what + " r");
            Assert.AreEqual(want[1], BitsOf(got.G), what + " g");
            Assert.AreEqual(want[2], BitsOf(got.B), what + " b");
        }

        // ================================================================================================================ three.js r128 Color

        [Test]
        public void TheColorMethodsAreThreeR128sBitForBit()
        {
            ColorVectors v = Colors.vectors;
            Assert.GreaterOrEqual(v.setHex.Length, 100);
            foreach (SetHex c in v.setHex) SameColor(c.rgb, new R128Color().SetHex(c.hex), "setHex " + c.hex);
            foreach (SetRgb c in v.setRGB) SameColor(c.rgb, new R128Color().SetRGB(Bits(c.@in[0]), Bits(c.@in[1]), Bits(c.@in[2])), "setRGB");
            foreach (SetScalar c in v.setScalar) SameColor(c.rgb, new R128Color().SetScalar(Bits(c.@in)), "setScalar");
            foreach (SetStyle c in v.setStyle) SameColor(c.rgb, new R128Color().SetStyle(c.style), "setStyle " + c.style);
            foreach (Multiply c in v.multiplyScalar) SameColor(c.rgb, new R128Color(c.hex).MultiplyScalar(Bits(c.f)), "multiplyScalar " + c.hex);
            foreach (Lerp c in v.lerp) SameColor(c.rgb, new R128Color(c.hex).Lerp(new R128Color(c.hex2), Bits(c.alpha)), "lerp " + c.hex);
            foreach (GetHex c in v.getHex) Assert.AreEqual(c.hex, new R128Color(Bits(c.rgb[0]) * 0 + 0).SetRGB(Bits(c.rgb[0]), Bits(c.rgb[1]), Bits(c.rgb[2])).GetHex(), "getHex");
            foreach (GetHexString c in v.getHexString) Assert.AreEqual(c.text, new R128Color().SetRGB(Bits(c.rgb[0]), Bits(c.rgb[1]), Bits(c.rgb[2])).GetHexString(), "getHexString");
            foreach (Equal c in v.equals) Assert.AreEqual(c.equal, new R128Color(c.hex).EqualsColor(new R128Color(c.hex2)), "equals");
        }

        // ================================================================================================================ the page's tile and cloth choices

        [Test]
        public void TheDetailKindAndClothCellOfACoordinateAreThePages()
        {
            PaintGolden g = Paint;
            Assert.Greater(g.detailKinds.Length, 100);
            foreach (DetailKind d in g.detailKinds) Assert.AreEqual(d.kind, DetailMaps.DetailKindOf(Bits(d.u)) ?? "", "detailKindOf " + Bits(d.u));
            foreach (ClothCell c in g.cloth) Assert.AreEqual(c.cell, DetailMaps.ClothCellOf(Bits(c.u), Bits(c.v)), "clothCellOf " + Bits(c.u) + ", " + Bits(c.v));
            for (int cell = 0; cell < g.metalCells.Length; cell++) Assert.AreEqual(g.metalCells[cell], DetailMaps.MetalClothCell(cell), "metalClothCell " + cell);
            foreach (TileInfo t in g.tiles)
            {
                double[] size = DetailMaps.TileSize(t.kind);
                Assert.AreEqual(t.size[0], BitsOf(size[0]), t.kind + " tile round");
                Assert.AreEqual(t.size[1], BitsOf(size[1]), t.kind + " tile up");
                Assert.AreEqual(t.laced, DetailMaps.IsLacedTile(t.kind), t.kind + " laced");
            }
        }

        [Test]
        public void TheTileAnArmourKindsPieceWearsIsThePages()
        {
            Assert.Greater(Paint.armourTile.Length, 7000);
            foreach (string row in Paint.armourTile)
            {
                string[] f = row.Split('|');
                Assert.AreEqual(f[3], DetailMaps.ArmourTileOf(f[0], f[1], f[2].Length == 0 ? null : f[2]) ?? "", "armourTileOf " + row);
            }
        }

        private static UvRing[] RingsOf(string[] flat)
        {
            var rings = new UvRing[flat.Length / 5];
            for (int i = 0; i < rings.Length; i++)
                rings[i] = new UvRing(new D3(Bits(flat[i * 5]), Bits(flat[i * 5 + 1]), Bits(flat[i * 5 + 2])), Bits(flat[i * 5 + 3]), Bits(flat[i * 5 + 4]));
            return rings;
        }

        private static readonly double[] Shares = { 0, 0.125, 0.5, 0.97, 1 };

        [Test]
        public void TheUvFunctionsOverARunOfRingsArePages()
        {
            int checkedValues = 0;
            for (int run = 0; run < Paint.ringRuns.Length; run++)
            {
                RingRun r = Paint.ringRuns[run];
                UvRing[] rings = RingsOf(r.rings);
                double inflate = Bits(r.inflate);
                string what = "run " + run;
                RingMeasure m = DetailMaps.MeasureRings(rings, inflate);
                Assert.AreEqual(r.girth, BitsOf(m.Girth), what + " girth");
                Assert.AreEqual(r.length, BitsOf(m.Length), what + " length");
                Assert.AreEqual(r.rising, m.Rising, what + " rising");
                for (int i = 0; i < r.along.Length; i++) Assert.AreEqual(r.along[i], BitsOf(m.Along[i]), what + " along " + i);
                foreach (FieldUv f in r.fields)
                {
                    DetailMaps.RunUv uv = DetailMaps.TileUv(rings, inflate, f.kind);
                    int at = 0;
                    for (int ring = 0; ring < rings.Length; ring++)
                        foreach (double share in Shares)
                        {
                            uv.At(ring, share, out double u, out double v);
                            Assert.AreEqual(f.uv[at++], BitsOf(u), what + " " + f.kind + " u");
                            Assert.AreEqual(f.uv[at++], BitsOf(v), what + " " + f.kind + " v");
                            checkedValues += 2;
                        }
                }
                DetailMaps.RunUv whole = DetailMaps.WholeUv(rings, inflate, "corsetSatin");
                int w = 0;
                for (int ring = 0; ring < rings.Length; ring++)
                    foreach (double share in Shares)
                    {
                        whole.At(ring, share, out double u, out double v);
                        Assert.AreEqual(r.whole[w++], BitsOf(u), what + " whole u");
                        Assert.AreEqual(r.whole[w++], BitsOf(v), what + " whole v");
                    }
                DetailMaps.RunUv strip = DetailMaps.StripUv(rings, 0, 1, inflate);
                int s = 0;
                for (int ring = 0; ring < 2; ring++)
                    foreach (double share in Shares)
                    {
                        strip.At(ring, share, out double u, out double v);
                        Assert.AreEqual(r.strip[s++], BitsOf(u), what + " strip u");
                        Assert.AreEqual(r.strip[s++], BitsOf(v), what + " strip v");
                    }
                foreach (PlateUv p in r.plate)
                {
                    DetailMaps.PlateUvAt(m, Bits(p.place), Bits(p.angle), p.kind, out double u, out double v);
                    Assert.AreEqual(p.uv[0], BitsOf(u), what + " plateUvAt u");
                    Assert.AreEqual(p.uv[1], BitsOf(v), what + " plateUvAt v");
                }
                foreach (ClothUv c in r.cloth)
                {
                    DetailMaps.ClothUvAt(m, c.material, Bits(c.share), Bits(c.along), out double u, out double v);
                    Assert.AreEqual(c.uv[0], BitsOf(u), what + " clothUvAt " + c.material + " u");
                    Assert.AreEqual(c.uv[1], BitsOf(v), what + " clothUvAt " + c.material + " v");
                }
            }
            Assert.Greater(checkedValues, 5000);
        }

        [Test]
        public void ThePieceMaterialOfEveryPaintOfTheArmourKindsIsThePages()
        {
            Assert.Greater(Paint.pieceMaterials.Length, 500);
            var seen = new HashSet<string>();
            foreach (PieceMaterial p in Paint.pieceMaterials)
            {
                Assert.AreEqual(p.material, PaintPieces.PieceMaterial(PaintJson.Parse(p.paint)) ?? "", "pieceMaterial " + p.paint);
                seen.Add(p.material);
            }
            Assert.That(seen, Is.SupersetOf(new[] { "", "steel", "mail", "armor", "pad", "kozane", "lamellae", "scales", "studded", "boned" }), "every material is met");
        }

        [Test]
        public void TheWearAmountOfAnOutfitIsThePages()
        {
            foreach (WearOf w in Paint.wearOf)
            {
                DressValue outfit;
                if (w.kind == "(none)") outfit = DressValue.Null;
                else
                {
                    string[] f = w.kind.Split(':');
                    outfit = PaintJson.Parse(f.Length == 1 ? "{\"kind\":\"" + f[0] + "\"}" : f[1].Length == 0 ? "{\"kind\":\"" + f[0] + "\"}" : "{\"kind\":\"" + f[0] + "\",\"design\":" + f[1] + "}");
                }
                Assert.AreEqual(w.amount, BitsOf(ClothWear.AmountOf(outfit)), "clothWearOf " + w.kind);
            }
        }

        private static DressValue DressOf(string dressJson, string lookJson)
        {
            DressValue d = PaintJson.Parse(dressJson);
            DressValue look = PaintJson.Parse(lookJson);
            // (the page's dress.look is the whole outfit look; roleColors reads its `belt` and `rope` only)
            var keys = new List<string>(d.Keys);
            var items = new List<DressValue>(d.Items);
            if (!d.Has("look")) { keys.Add("look"); items.Add(look); }
            return new DressValue(DressKind.Object) { Keys = keys.ToArray(), Items = items.ToArray() };
        }

        [Test]
        public void TheRoleColorsAndClothMaterialsOfEveryOutfitsFirstDesignsArePages()
        {
            Assert.Greater(Paint.dresses.Length, 200);
            foreach (DressCase d in Paint.dresses)
            {
                RolePalette palette = PaintRoles.RoleColors(PaintJson.Parse(d.dress), d.corner, new R128Color(0xc89a78));
                Assert.AreEqual(d.roleNames.Length, palette.Names.Count, d.key + " role count");
                for (int i = 0; i < d.roleNames.Length; i++)
                {
                    Assert.AreEqual(d.roleNames[i], palette.Names[i], d.key + " role " + i);
                    SameColor(new[] { d.roleColors[i * 3], d.roleColors[i * 3 + 1], d.roleColors[i * 3 + 2] }, palette.Colors[i], d.key + " " + d.roleNames[i]);
                }
                DressValue look = PaintJson.Parse(d.look);
                for (int i = 0; i < d.materialRoles.Length; i++)
                    Assert.AreEqual(d.materials[i], DetailMaps.ClothMaterialOf(look, d.materialRoles[i], d.faction, d.outfit) ?? "", d.key + " cloth material of " + d.materialRoles[i]);
            }
        }

        // ================================================================================================================ the two duel men

        private static BodyRecord RecordOf(ArmourBody g)
        {
            GRecord r = g.record;
            var record = new BodyRecord { Flags = r.flags, HeightM = F64(r.heightM), NeckIndex = F64(r.neckIndex), BreastplateFrom = F64(r.breastplate[0]), BreastplateTo = F64(r.breastplate[1]) };
            for (int i = 0; i < BodyRecord.LengthCount; i++) record.Lengths[i] = F64(r.lengths[i]);
            for (int i = 0; i < BodyRecord.SegmentCount * 4; i++) record.Segments[i] = F64(r.segments[i]);
            var b = new BaseRecord();
            b.SetScalars(F64s(g.@base.scalars));
            double[] rings = F64s(g.@base.rings);
            Array.Copy(rings, b.Rings, rings.Length);
            record.Base = b;
            return record;
        }

        private static BaseRig[] _rigs;
        private static D3[] BindPointsOf(ArmourBody g)
        {
            _rigs ??= BaseRig.Load(File.ReadAllBytes(Path.Combine(Application.dataPath, "Hacs", "Viewer", "Resources", "hacs-basebody.bytes")));
            BodyRecord body = RecordOf(g);
            return BaseBody.BindJointsOf(_rigs[g.sex == "female" ? 1 : 0], Rig.BindPoints(body), body.HeightM, body.Base.Apart, body.Base.WristToFist).Bind;
        }

        private static string[] RegionsOf(ArmourBody g)
        {
            int[] at = U16s(g.final.regions);
            var regions = new string[at.Length];
            for (int i = 0; i < at.Length; i++) regions[i] = Armour.roles[at[i]];
            return regions;
        }

        private static DressValue DuelDress(ArmourBody g)
        {
            DressValue d = PaintJson.Parse(g.dress), look = PaintJson.Parse(g.look);
            return new DressValue(DressKind.Object)
            {
                Keys = new[] { "top", "bottom", "armor", "feet", "look" },
                Items = new[] { d.Get("top"), d.Get("bottom"), d.Get("armor"), d.Get("feet"), look },
            };
        }

        public static IEnumerable<string> Men() { yield return "duel/0"; yield return "duel/1"; }
        private static ArmourBody Man(string key) { foreach (ArmourBody b in Armour.bodies) if (b.key == key) return b; throw new ArgumentException(key); }

        [TestCaseSource(nameof(Men))]
        public void TheDuelMansRoleColorsAreThePages(string key)
        {
            ArmourBody g = Man(key);
            RolePalette palette = PaintRoles.RoleColors(DuelDress(g), g.corner, new R128Color(0xc89a78));
            double[] want = F64s(g.paint.roleColors);
            Assert.AreEqual(g.paint.roleNames.Length, palette.Names.Count, "role count");
            for (int i = 0; i < palette.Names.Count; i++)
            {
                Assert.AreEqual(g.paint.roleNames[i], palette.Names[i], "role " + i);
                Assert.AreEqual(BitsOf(want[i * 3]), BitsOf(palette.Colors[i].R), palette.Names[i] + " r");
                Assert.AreEqual(BitsOf(want[i * 3 + 1]), BitsOf(palette.Colors[i].G), palette.Names[i] + " g");
                Assert.AreEqual(BitsOf(want[i * 3 + 2]), BitsOf(palette.Colors[i].B), palette.Names[i] + " b");
            }
        }

        [TestCaseSource(nameof(Men))]
        public void TheDuelMansWornVertexColorsArePages(string key)
        {
            ArmourBody g = Man(key);
            DressValue inputs = PaintJson.Parse(g.inputs);
            Assert.AreEqual(g.paint.wearAmount.Substring(g.paint.wearAmount.IndexOf(' ') + 1), BitsOf(ClothWear.AmountOf(inputs.Get("outfit"))), "wear amount");
            string[] regions = RegionsOf(g);
            RolePalette palette = PaintRoles.RoleColors(DuelDress(g), g.corner, new R128Color(0xc89a78));
            float[] colors = PaintRoles.Colors(regions, palette, new R128Color(0xc89a78));
            float[] positions = F32s(g.final.positions), normals = F32s(g.final.normals);
            Assert.AreEqual(regions.Length * 3, positions.Length);
            ClothWear.Wear(colors, positions, normals, regions, BindPointsOf(g), F64(g.paint.wearAmount));
            float[] want = F32s(g.paint.colors);
            Assert.AreEqual(want.Length, colors.Length);
            double most = 0;
            int exact = 0;
            for (int i = 0; i < want.Length; i++)
            {
                double d = Math.Abs((double)want[i] - colors[i]);
                if (d == 0) exact++;
                most = Math.Max(most, d);
            }
            Debug.Log(key + " worn colours: " + want.Length + " values, " + exact + " bit-exact, max diff " + most);
            Assert.Less(most, 1e-6, key + " worn colours, max diff");
        }

        [TestCaseSource(nameof(Men))]
        public void TheDuelMansSteelMaskAndSplitArePages(string key)
        {
            ArmourBody g = Man(key);
            string[] regions = RegionsOf(g);
            bool[] steel = PaintRoles.SteelMask(regions, false);
            int[] wantSteel = U8s(g.paint.steelMask);
            Assert.AreEqual(wantSteel.Length, steel.Length);
            for (int i = 0; i < steel.Length; i++) Assert.AreEqual(wantSteel[i] == 1, steel[i], "steel mask " + i);
            SplitParts parts = SplitParts.Of(U16s(g.final.indices), F32s(g.final.uvs), steel, PaintRoles.SkinMask(regions));
            int[] want = U8s(g.paint.split);
            Assert.AreEqual(want.Length, parts.TriangleTarget.Length, "triangles");
            for (int t = 0; t < want.Length; t++) Assert.AreEqual(want[t], parts.TriangleTarget[t], "triangle " + t + "'s part");
            CollectionAssert.AreEqual(g.paint.splitKinds, parts.Kinds, "tile kinds in the order met");
            // the lists hold each part's triangles' corners, in triangle order
            int total = parts.Body.Length + parts.Steel.Length + parts.Cloth.Length + parts.Foil.Length + parts.Worn.Length;
            foreach (int[] tile in parts.Tiles) total += tile.Length;
            Assert.AreEqual(want.Length * 3, total, "every corner is in one part");
            Assert.Greater(parts.Tiles.Length, 0, "the armour wears tiles");
            Assert.Greater(parts.Body.Length, 0, "the skin is the body's");
        }

        // ================================================================================================================ the Unity side

        [Test]
        public void TheArmourShaderCompilesAndItsTexturesAreInResources()
        {
            Shader shader = Shader.Find("Hacs/Armour");
            Assert.NotNull(shader, "Hacs/Armour");
            var errors = new System.Text.StringBuilder();
            foreach (UnityEditor.ShaderMessage message in UnityEditor.ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) errors.Append(message.platform).Append(" line ").Append(message.line).Append(": ").Append(message.message).Append('\n');
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), "Hacs/Armour:\n" + errors);
            foreach (string kind in new[] { "plate", "fluted", "harnessEdge", "mail", "yokohagi", "sugake", "kozane" })
                foreach (string map in new[] { "albedo", "normal", "orm" })
                    Assert.NotNull(Resources.Load<Texture2D>("Armour/tile-" + kind + "-" + map), kind + " " + map);
            Texture2D atlas = Resources.Load<Texture2D>("Armour/cloth-atlas");
            Assert.NotNull(atlas, "cloth atlas");
            // (the source's size, capped by the active target's import: the iPhone takes the atlas at 1024)
            int atlasSize = System.Math.Min(2048, TextureCap.Of("Assets/Hacs/Viewer/Resources/Armour/cloth-atlas.png"));
            Assert.AreEqual(atlasSize, atlas.width);
            Assert.AreEqual(atlasSize, atlas.height);
            Texture2D plate = Resources.Load<Texture2D>("Armour/tile-plate-albedo");
            Assert.AreEqual(System.Math.Min(512, TextureCap.Of("Assets/Hacs/Viewer/Resources/Armour/tile-plate-albedo.png")), plate.width);
            Assert.AreEqual(TextureWrapMode.Repeat, plate.wrapMode, "the tiles repeat");
        }

        [Test]
        public void TheMaterialLooksAreTheSkinPartsNumbers()
        {
            SplitMaterials.Look steel = SplitMaterials.LookOf(SplitRole.Steel, null, false, false);
            Assert.AreEqual(1, steel.Mode);
            Assert.AreEqual(0.9, steel.Metalness);
            Assert.AreEqual(0.26, steel.Roughness);
            SplitMaterials.Look lacquered = SplitMaterials.LookOf(SplitRole.Steel, null, false, true);
            Assert.AreEqual(0.45, lacquered.Metalness);
            Assert.AreEqual(0.3, lacquered.Roughness);
            SplitMaterials.Look plate = SplitMaterials.LookOf(SplitRole.Tile, "plate", false, false);
            Assert.AreEqual(2, plate.Mode);
            Assert.AreEqual(1, plate.Metalness);
            Assert.AreEqual(0.55, plate.Roughness, "DETAIL_MAPS.polish");
            Assert.AreEqual(0, plate.PlatesAcross, "a field tile has no plates");
            SplitMaterials.Look kozane = SplitMaterials.LookOf(SplitRole.Tile, "kozane", false, false);
            Assert.AreEqual(0.5, kozane.Metalness, "kozane");
            Assert.AreEqual(4, kozane.PlatesAcross);
            Assert.AreEqual(2, kozane.PlatesRows);
            Assert.AreEqual("lace", kozane.CordA);
            SplitMaterials.Look sugake = SplitMaterials.LookOf(SplitRole.Tile, "sugake", false, false);
            Assert.AreEqual(2, sugake.PlatesAcross, "sugake: columns 2");
            SplitMaterials.Look matte = SplitMaterials.LookOf(SplitRole.Tile, "plate", true, false);
            Assert.AreEqual(0, matte.Metalness, "leather or horn is not metal");
            Assert.AreEqual(1, matte.Roughness);
            SplitMaterials.Look edge = SplitMaterials.LookOf(SplitRole.Tile, "harnessEdge", false, false);
            Assert.AreEqual("gold", edge.CordA, "a harness edge's rivets are the kit's gilt");
            Assert.AreEqual(3, SplitMaterials.LookOf(SplitRole.Cloth, null, false, false).Mode);
            Assert.AreEqual(0.85, SplitMaterials.LookOf(SplitRole.Cloth, null, false, false).Roughness);
        }

        [TestCaseSource(nameof(Men))]
        public void TheSplitUnityMeshHasEveryTriangleInOneSubmeshAndEveryTileAMaterial(string key)
        {
            ArmourBody g = Man(key);
            string[] regions = RegionsOf(g);
            RolePalette palette = PaintRoles.RoleColors(DuelDress(g), g.corner, new R128Color(0xc89a78));
            float[] positions = F32s(g.final.positions), normals = F32s(g.final.normals), uvs = F32s(g.final.uvs);
            int[] indices = U16s(g.final.indices);
            SplitParts parts = SplitParts.Of(indices, uvs, PaintRoles.SteelMask(regions, false), PaintRoles.SkinMask(regions));
            int[] skinIndex = U8s(g.final.skinIndex);
            SplitMesh split = SplitMeshes.Build(key, g.final.vertices, positions, normals, skinIndex, F32s(g.final.skinWeight), PaintRoles.Colors(regions, palette, new R128Color(0xc89a78)), uvs, parts);
            Mesh mesh = split.Mesh;
            Assert.AreEqual(split.Parts.Length, mesh.subMeshCount, "a submesh a part");
            long triangles = 0;
            for (int s = 0; s < mesh.subMeshCount; s++) triangles += mesh.GetIndexCount(s) / 3;
            Assert.AreEqual(indices.Length / 3, triangles, "every triangle in one submesh");
            Assert.AreEqual(g.final.vertices, mesh.vertexCount);
            Assert.AreEqual(-positions[5], mesh.vertices[1].z, "z mirrored");
            Assert.AreEqual(g.final.vertices, mesh.tangents.Length, "tangents made from the uvs");
            // each triangle winds the other way (a, c, b) in its submesh
            SplitPart first = split.Parts[0];
            int[] firstList = mesh.GetIndices(first.Submesh);
            int[] want = first.Role == SplitRole.Body ? parts.Body : null;
            Assert.NotNull(want, "the body is the first part");
            Assert.AreEqual(want[0], firstList[0]);
            Assert.AreEqual(want[2], firstList[1]);
            Assert.AreEqual(want[1], firstList[2]);
            Shader shader = Shader.Find("Hacs/Armour");
            foreach (SplitPart part in split.Parts)
            {
                Material material = SplitMaterials.Make(shader, part.Role, part.Kind, palette, false, false);
                Assert.NotNull(material, part.Role + " " + part.Kind);
                if (part.Role == SplitRole.Tile) Assert.NotNull(material.GetTexture("_MainTex"), part.Kind + " has its albedo (not steel's fall-back)");
            }
        }
    }
}
