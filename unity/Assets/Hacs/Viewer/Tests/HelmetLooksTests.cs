using System;
using System.Collections.Generic;
using System.IO;
using Hacs.Content;
using Hacs.Game.Frames;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>
    /// GV-UNITS N1: the custom battle's men wear their looks' headgear (Resources/hacs-helmlooks*, Viewer/Editor/Bake~/helmlooks.mjs): every look a unit's men
    /// are dressed in has its pieces, the pieces are sane and on the head, a man's colours paint them, and a replay's men keep their own pieces.
    /// </summary>
    public class HelmetLooksTests
    {
        private const int MenPerUnit = 6;
        private static string Viewer => Path.Combine(Application.dataPath, "Hacs", "Viewer");
        private static HelmetLooks _looks;
        private static HelmetLooks Looks => _looks ??= HelmetLooks.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks.bytes")), File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks-paint.bytes")));

        /// <summary>A man's inputs as the battle's record holds them (HRPL's OUTFIT block: Sim HrplDress), read back as the viewer reads it.</summary>
        private static DressInputs DressOf(BodyInputs inputs)
        {
            var w = new HrplWriter();
            w.U8(0);
            w.U8(0);
            HrplDress.Value(w, inputs, "inputs");
            byte[] bytes = w.Done();
            int at = 0;
            return DressInputs.Read(bytes, ref at);
        }

        private static readonly SortedSet<string> NotMade = new SortedSet<string>();

        /// <summary>Every unit of every faction's custom battle: its first men, plain and in the faction's red theme.</summary>
        private static IEnumerable<(string id, BodyInputs inputs)> CustomMen()
        {
            var data = CSharpSim.Data;
            Tables t = data.T;
            var factions = new FactionBook(t, FactionsTables.Load());
            var roster = new RosterCards(t, factions, RosterCardsTables.Load(), data.ReadData);
            var themes = new ArmyThemes(t, ArmyThemesTables.Load());
            var cast = new CastMakers(t, CastTables.Load());
            var scenarios = new Scenarios(t, cast, ScenariosTables.Load(), themes);
            var cost = new ArmyCost(t, ArmyCostTables.Load());
            var muster = new Muster(t, factions, scenarios, themes, MusterTables.Load());
            var armies = new RandomArmy(t, factions, roster, scenarios, cost, themes, muster, RandomArmyTables.Load());
            var editor = new UnitEditor(t, cost, cast, UnitEditTables.Load());
            var custom = new CustomBattles(t, factions, roster, scenarios, cost, themes, muster, armies, editor, CustomBattleTables.Load());
            foreach (CustomFaction faction in custom.CustomFactions())
            {
                LevelPlain red = themes.FactionThemes(new[] { faction.Key }, new[] { faction.Key }, factions.PolityKey)["red"];
                foreach (SetupUnit unit in custom.CustomUnitsOf(faction.Key))
                    for (int i = 0; i < MenPerUnit; i++)
                    {
                        // (a unit the C# sim cannot make yet, NotPortedException: UnitSheets draws it as "not made"; it has no men to dress)
                        BodyInputs raw;
                        try { raw = unit.MakeAt(i); }
                        catch (NotPortedException) { NotMade.Add(faction.Key + ":" + unit.Id); break; }
                        yield return (faction.Key + ":" + unit.Id + "#" + i, raw);
                        yield return (faction.Key + ":" + unit.Id + "#" + i + " themed", themes.ThemedMan(raw, red));
                    }
            }
        }

        [Test]
        public void EveryMingManOfACustomBattle_IsDrawnInHisClasssHelm()
        {
            Assert.IsTrue(DressTables.Get(out Tables t, out MemoTables memo), DressTables.Error);
            var palettes = new ArmyThemes(t, ArmyThemesTables.Load());
            HelmetLooks looks = HelmetLooks.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks.bytes")), File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks-paint.bytes")));
            HelmetLookDress.MingDrawn.Clear();
            HelmetLookDress.Apply(looks);
            int regulars = 0, elite = 0;
            foreach ((string id, BodyInputs inputs) in CustomMen())
            {
                var palette = palettes.PaletteOf(inputs.Outfit?.Kind);
                if (palette == null) continue;
                // (scale and lamellar, the kit's last designs, are no brigandine: Koxinga's rank in them wears its plain pointed helmet)
                if (inputs.Outfit.Kind == "mingBrigandine" && inputs.Outfit.Design >= 3) continue;
                // (the garrison and the elite foot wear their kits' own, KitRecipes: no helmet is baked in their tiers' shapes)
                if (palette["class"].Text() == "low" || palette["class"].Text() == "high") continue;
                bool regular = palette["class"].Text() == "regular";
                if (regular) regulars++; else elite++;
                List<string> keys = HelmetLooks.KeysOf(DressOf(inputs), t, memo);
                Assert.IsNotEmpty(keys, id + " is bareheaded");
                HelmetLookDress.MingDrawn.TryGetValue(keys[0] + ":headgear:0", out string drawn);
                Assert.AreEqual(regular ? "douli" : "spire", drawn, id + " (" + keys[0] + ")");
            }
            Assert.Greater(regulars, 20);
            Assert.Greater(elite, 10);
        }

        [Test]
        public void EveryCustomBattleLookHasItsPieces()
        {
            Assert.IsTrue(DressTables.Get(out Tables t, out MemoTables memo), DressTables.Error);
            var renderer = new HelmetRenderer(new HelmetMeshes(Looks.File, null, Shader.Find(HelmetMeshes.ShaderName)), false);
            int men = 0, helmed = 0;
            var missing = new SortedSet<string>();
            foreach ((string id, BodyInputs inputs) in CustomMen())
            {
                men++;
                DressInputs dress = DressOf(inputs);
                List<string> keys = HelmetLooks.KeysOf(dress, t, memo);
                foreach (string key in keys)
                {
                    if (renderer.Has(key)) { if (key.StartsWith(HelmetLooks.LookPrefix, StringComparison.Ordinal)) helmed++; }
                    else if (!Looks.Empty(key)) missing.Add(key + " (" + id + ")");
                }
                int[] colours = Looks.ColoursOf(dress, t, memo, 0xc8262c);
                Assert.AreEqual(Looks.Roles.Length, colours.Length);
            }
            Debug.Log("[helmlooks] " + men + " men, " + helmed + " with a baked helm, " + missing.Count + " looks missing; units the C# sim cannot make: " + string.Join(", ", NotMade));
            Assert.Greater(helmed, men / 2, "most of the custom battle's men wear a helm");
            Assert.IsEmpty(missing, "looks with no pieces baked:\n" + string.Join("\n", missing));
        }

        [Test]
        public void TheLooksPiecesAreSaneAndOnTheHead()
        {
            Assert.Greater(Looks.File.Pieces.Length, 0);
            var renderer = new HelmetRenderer(new HelmetMeshes(Looks.File, null, Shader.Find(HelmetMeshes.ShaderName)), false);
            var off = new List<string>();
            foreach (string key in Looks.Keys)
            {
                double r = Looks.RadiusOf(key);
                Assert.That(r, Is.InRange(0.06, 0.16), key + ": the bake's head radius");
                int[] pieces = renderer.PiecesOf(key);
                Assert.IsNotEmpty(pieces, key);
                var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var max = -min;
                foreach (int index in pieces)
                {
                    HelmetPiece p = Looks.File.Pieces[index];
                    Assert.AreEqual(HelmetMeshFile.AnchorHead, p.Anchor, p.Key + ": on the head");
                    Assert.Greater(p.Vertices, 0, p.Key);
                    Assert.Greater(p.Indices.Length, 0, p.Key);
                    Assert.AreEqual(0, p.Indices.Length % 3, p.Key);
                    foreach (int v in p.Indices) Assert.That(v, Is.InRange(0, p.Vertices - 1), p.Key);
                    for (int v = 0; v < p.Vertices; v++)
                    {
                        var at = new Vector3(p.Positions[v * 3], p.Positions[v * 3 + 1], p.Positions[v * 3 + 2]);
                        Assert.IsFalse(float.IsNaN(at.x) || float.IsNaN(at.y) || float.IsNaN(at.z), p.Key);
                        min = Vector3.Min(min, at);
                        max = Vector3.Max(max, at);
                    }
                }
                float rr = (float)r;
                // (a plume falls down the back, a hat's brim spreads, a crest stands up: all within a few head radii of the head's centre)
                Assert.That(max.magnitude, Is.LessThan(8 * rr), key + ": no piece flies off the head");
                Assert.That(min.magnitude, Is.LessThan(8 * rr), key + ": no piece flies off the head");
                if (!key.StartsWith(HelmetLooks.LookPrefix, StringComparison.Ordinal)) continue;
                // a helm (or a band, a hood) goes round the head: centred side to side, above its middle, as broad and deep as a head
                Vector3 centre = (min + max) / 2;
                if (Mathf.Abs(centre.z) > 0.5f * rr) off.Add(key + ": not centred side to side (" + centre.z / rr + " r)");
                if (max.y < 0.25f * rr) off.Add(key + ": not up round the head (top " + max.y / rr + " r)");
                if (min.y > 0.6f * rr) off.Add(key + ": floats over the head (bottom " + min.y / rr + " r)");
                if (max.x - min.x < 1.2f * rr) off.Add(key + ": shallower than a head (" + (max.x - min.x) / rr + " r)");
                if (max.z - min.z < 1.2f * rr) off.Add(key + ": narrower than a head (" + (max.z - min.z) / rr + " r)");
            }
            Assert.IsEmpty(off, string.Join("\n", off));
        }

        [Test]
        public void EverySheetALookWearsIsThere()
        {
            HelmetSheetFile own = HelmetSheetFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmlooks-sheets.bytes")));
            HelmetSheetFile replays = HelmetSheetFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmsheets.bytes")));
            var missing = new SortedSet<string>();
            foreach (HelmetPiece p in Looks.File.Pieces)
            {
                // (the head wrap's weave is made in code: HeadWrapTests)
                if (p.Sheet.Length == 0 || p.Sheet == HeadWrap.Sheet) continue;
                for (int kind = HelmetSheetFile.Albedo; kind <= HelmetSheetFile.Orm; kind++)
                {
                    HelmetSheetFile.Image image = own.Find(p.Sheet, kind) ?? replays.Find(p.Sheet, kind);
                    if (image == null) missing.Add(p.Sheet + "/" + kind);
                    else Assert.AreEqual(image.Width * image.Height * 4, image.Rgba.Length, p.Sheet);
                }
            }
            Assert.IsEmpty(missing, "sheets no file holds: " + string.Join(", ", missing));
        }

        [Test]
        public void AMansColoursPaintHisPieces()
        {
            int role = Array.IndexOf(Looks.Roles, "head.color");
            Assert.GreaterOrEqual(role, 0, "the helm's colour is a role");
            for (int index = 0; index < Looks.File.Pieces.Length; index++)
            {
                byte[] roles = Looks.Role[index];
                int v = Array.IndexOf(roles, (byte)role);
                if (v < 0) continue;
                var red = new int[Looks.Roles.Length];
                var blue = new int[Looks.Roles.Length];
                for (int i = 0; i < red.Length; i++) { red[i] = -1; blue[i] = -1; }
                red[role] = 0xc8262c;
                blue[role] = 0x2457c5;
                HelmetPiece a = Looks.Paint(index, red), b = Looks.Paint(index, blue);
                Assert.Greater(a.Rgba[v * 4], b.Rgba[v * 4], Looks.File.Pieces[index].Key + ": red paints redder");
                Assert.Less(a.Rgba[v * 4 + 2], b.Rgba[v * 4 + 2], Looks.File.Pieces[index].Key + ": blue paints bluer");
                var none = new int[Looks.Roles.Length];
                for (int i = 0; i < none.Length; i++) none[i] = -1;
                CollectionAssert.AreEqual(Looks.File.Pieces[index].Rgba, Looks.Paint(index, none).Rgba, "no colour given: as baked");
                Assert.AreSame(Looks.File.Pieces[index].Positions, a.Positions, "the geometry is shared");
                return;
            }
            Assert.Fail("no piece takes the helm's colour");
        }

        [Test]
        public void AReplaysMenKeepTheirOwnPieces()
        {
            HelmetMeshFile replays = HelmetMeshFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmets.bytes")));
            HelmetSheetFile sheets = HelmetSheetFile.FromBytes(File.ReadAllBytes(Path.Combine(Viewer, "Resources", "hacs-helmsheets.bytes")));
            Shader shader = Shader.Find(HelmetMeshes.ShaderName);
            int kept = 0;
            foreach (string file in Directory.GetFiles(Path.Combine(Viewer, "Replays"), "*.bytes"))
            {
                RecordedJsFrames source = RecordedJsFrames.FromFile(file);
                var plain = new HelmetRenderer(new HelmetMeshes(replays, sheets, shader), false);
                var dresser = new HelmetDresser(new HelmetMeshes(replays, sheets, shader), Looks);
                for (int i = 0; i < source.FighterCount; i++)
                {
                    string key = source.Key + "/" + i;
                    int template = source.Fighter(i).Template;
                    bool own = plain.Has(key) || (template >= 0 && template != i && plain.Has(source.Key + "/" + template));
                    if (!own) continue;
                    kept++;
                    Assert.IsNull(dresser.LookPiecesOf(source, i), key + ": a replay's man wears his replay's pieces, not a look's");
                    if (plain.Has(key)) Assert.IsTrue(dresser.Draws(source, i), key);
                }
            }
            Assert.Greater(kept, 0, "the replays have men with pieces of their own");
        }
    }
}
