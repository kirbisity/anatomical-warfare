using System;
using System.Collections.Generic;
using Hacs.Sim;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>
    /// What the lofted armour's build reads of a man beyond his <see cref="BodyRecord"/> (and its BASE block): his outfit as worn and three
    /// numbers of his body that sculptTraits reads. All of it is the JS's, for the caller to supply (the dress record's inputs and the sim's
    /// outfit tables, or a golden).
    /// </summary>
    public sealed class ArmourDress
    {
        /// <summary>The same dress in another look: a man's own colours over the group's build (a null look: this one).</summary>
        public ArmourDress Wearing(DressValue look)
        {
            var other = (ArmourDress)MemberwiseClone();
            if (!look.IsNull) other.Look = look;
            return other;
        }

        /// <summary>outfits.js outfitOf(inputs).look (top, bottom, armor, head, feet, ...).</summary>
        public DressValue Look = DressValue.Null;
        /// <summary>outfitOf(inputs).kind ('knight', 'samuraiTosei').</summary>
        public string Outfit;
        /// <summary>outfits.js factionOf(inputs) (the cloth atlas's materials by people).</summary>
        public string Faction;
        /// <summary>outfitOf(inputs).spec.gaps?.mail: where the set's gaps are closed with mail (an array of names, or Null).</summary>
        public DressValue MailGaps = DressValue.Null;
        /// <summary>body.js buildBody's muscleKg, statureM (inputs.heightCm / 100) and inputs.exercise (sculpt.js sculptTraits).</summary>
        public double MuscleKg, StatureM, Exercise;
        /// <summary>The Sim's tables and the man's tear (outfits.js ragTear(inputs.outfit)): where his rags are torn away (RagTorn and its kin). Null tables: no rags drawn torn.</summary>
        public Hacs.Sim.Engine.Tables Tables;
        public RagsPlain Tear;
        /// <summary>The modelled kit he wears (KitShelf; null: none): what it brings is taken out of <see cref="Look"/>, and <see cref="Worn"/> is his look with it.</summary>
        public KitSet Kit;
        /// <summary>The parts of it he goes without (KitShelf.LessOf).</summary>
        public string[] KitOff;
        public DressValue Worn;
    }

    /// <summary>The lofted armour's build: <see cref="Pieces"/>.</summary>
    public static class ArmourBuild
    {
        /// <summary>
        /// Every piece of the man's outfit lofted over his rings (src/loftbody.js buildLoftBodySteps :4939-6172 for the body style 'base':
        /// `{ sculpt: 'rules', rules: { share: 0, density: 'medium' }, base: true }`), the mesh as it stands before the base skin is added (the
        /// golden's `pre` stage). <paramref name="rig"/>: the man's sex's baked base mesh (its joints place the rings).
        /// </summary>
        public static ArmourMesh Pieces(BodyRecord body, ArmourDress dress, BaseRig rig, LoftDetail detail = null) => ArmourLoft.BuildPieces(body, dress, rig, detail);
    }

    /// <summary>
    /// (crowd dress) A coarser loft than the page's, for crowd men only: the sides round a piece and the rings along it scaled. Null (every lead): the page's
    /// own counts, untouched.
    /// </summary>
    public sealed class LoftDetail
    {
        /// <summary>The share of LOFT.sides and of LOFT.medium.trunkSides kept (at least 6 sides), and of LOFT.rowDensity.</summary>
        public double Sides = 1, Rows = 1;
        /// <summary>The skin's samples' spacing in the fit (LOFT.fit.sampling) times this: 2, half as many along an edge.</summary>
        public double Sampling = 1;
        /// <summary>A side count at this share: an even count, as the page's are (the pieces split at the middle front and back), at least 6.</summary>
        /// <summary>A skirt at least this long (thigh lengths) keeps all its sides in the crowd: a point stands before each thigh.</summary>
        public const double HalfThigh = 0.5;
        public int Fewer(int n) => Math.Max(6, 2 * (int)Math.Round(n * Sides / 2));
    }

    /// <summary>The build itself (buildLoftBodySteps), in the source's order of operations; the branches the duel's two men do not run throw.</summary>
    internal static partial class ArmourLoft
    {
        private static readonly string[] FarPatterns = { "mail", "studded", "scales", "lamellae", "lames", "rows", "rivets", "brocade", "braid" };

        /// <summary>armorPieces (:1461): a kit's pieces for a slot (and side), each [from, to, inflate, paint] (or [hem, flare, inflate, paint]).</summary>
        private static List<DressValue> ArmorPieces(DressValue kind, string slot, string side)
        {
            var list = new List<DressValue>();
            DressValue value = kind == null ? DressValue.Null : kind.Get(slot);
            if (!Js2.Truthy(value)) return list;
            DressValue forSide = value.IsArray ? value : value.Get(side);
            if (!Js2.Truthy(forSide)) return list;
            if (forSide[0].IsArray) for (int i = 0; i < forSide.Count; i++) list.Add(forSide[i]);
            else list.Add(forSide);
            return list;
        }

        // tocapu's squares in turn (TOCAPU_ROLES)
        private static readonly string[] TocapuRoles = { "cloth", "gold", "lace", "cloth2", "leather", "cloth", "lace", "gold", "cloth2" };

        // the sode's paint (:5997)
        private static readonly DressValue SodePaint = PaintJson.Parse("{\"rows\":[\"steel\",\"lace\"],\"board\":{\"wide\":0.3,\"bow\":0.012}}");

        private static PaintFunc RolePaint(string role) => (ring, angle, index, step) => role;

        /// <summary>paintFor (:1473): a paint as the loft wants it, a role or a function of the ring and its place.</summary>
        private static PaintFunc PaintFor(DressValue paint, DressValue armor = null)
        {
            if (paint.IsString) return RolePaint(paint.Text);
            bool far = Js2.Truthy(paint.Get("far"));
            if (far) foreach (string key in FarPatterns) if (Js2.Truthy(paint.Get(key))) throw Unported("a piece's pattern seen from afar (farPaint)");
            if (Js2.Truthy(paint.Get("mail"))) return (ring, angle, index, step) => (index + step) % 2 != 0 ? "mail" : "mail2";
            if (Js2.Truthy(paint.Get("heraldry")))
            {
                string field = armor == null ? null : armor.Get("heraldry").AsString();
                return (ring, angle, index, step) => Heraldry(field, ring.T, -Hacs.Sim.SimSpace.Side * PageMath.Sin(angle), PageMath.Cos(angle));
            }
            DressValue mon = paint.Get("mon");
            string baseRole = paint.Get("base").AsString();
            if (Js2.Truthy(mon))
            {
                double centre = mon[0].Number, size = mon[1].Number;
                string role = mon[2].Text;
                return (ring, angle, index, step) => PageMath.Cos(angle) > 0 && JsMath.Hypot((ring.T - centre) / size, PageMath.Sin(angle) / (size * 2.6)) < 1 ? role : baseRole;
            }
            DressValue panel = paint.Get("panel");
            if (Js2.Truthy(panel))
            {
                double from = panel[0].Number, to = panel[1].Number, ahead = panel[2].Number;
                string role = panel[3].Text;
                return (ring, angle, index, step) => ring.T > from && ring.T < to && PageMath.Cos(angle) > ahead ? role : baseRole;
            }
            DressValue backValue = paint.Get("back"), yokeValue = paint.Get("yoke"), tocapuValue = paint.Get("tocapu"), braidValue = paint.Get("braid");
            bool back = Js2.Truthy(backValue), checks = Js2.Truthy(paint.Get("checks")), yoke = Js2.Truthy(yokeValue), tocapu = Js2.Truthy(tocapuValue);
            bool tocapuAll = tocapuValue.Kind == DressKind.True;
            bool spots = Js2.Truthy(paint.Get("spots")), lacework = Js2.Truthy(paint.Get("lacework")), boning = Js2.Truthy(paint.Get("boning"));
            bool busk = Js2.Truthy(paint.Get("busk")), brocade = Js2.Truthy(paint.Get("brocade")), scales = Js2.Truthy(paint.Get("scales")), braid = Js2.Truthy(braidValue);
            DressValue mirror = paint.Get("mirror");
            bool hasMirror = Js2.Truthy(mirror);
            double mirrorAt = hasMirror ? mirror[0].Number : 0, mirrorSize = hasMirror ? mirror[1].Number : 0;
            string mirrorRole = hasMirror ? mirror[2].Text : null;
            bool lames = Js2.Truthy(paint.Get("lames"));
            bool studded = Js2.Truthy(paint.Get("studded")), studsDrawn = Js2.Truthy(paint.Get("studsDrawn"));
            bool lined = armor != null && armor.IsObject && Js2.Truthy(armor.Get("lining"));
            DressValue openingValue = paint.Get("opening"), apron = paint.Get("apron"), placketValue = paint.Get("placket");
            bool opening = Js2.Truthy(openingValue), hasApron = Js2.Truthy(apron), placket = Js2.Truthy(placketValue), bands = Js2.Truthy(paint.Get("bands"));
            string edgeOrBase = !paint.Get("edge").IsNull ? paint.Get("edge").Text : baseRole;
            bool lamellae = Js2.Truthy(paint.Get("lamellae"));
            DressValue buckle = paint.Get("buckle");
            string buckleRole = Js2.Truthy(buckle) ? buckle.Text : null;
            DressValue rivetsValue = paint.Get("rivets");
            bool rivets = Js2.Truthy(rivetsValue);
            double rivetEvery = rivets ? rivetsValue.Number : 0;
            DressValue edge = paint.Get("edge");
            string edgeRole = Js2.Truthy(edge) ? edge.Text : null;
            DressValue rows = paint.Get("rows");
            string[] rowRoles = null;
            if (Js2.Truthy(rows))
            {
                rowRoles = new string[rows.Count];
                for (int i = 0; i < rows.Count; i++) rowRoles[i] = rows[i].Text;
            }
            return (ring, angle, index, step) =>
            {
                // (a region over the back, `back`: from, to along the piece, its role: a silverback's saddle)
                if (back && ring.T > backValue[0].Number && ring.T < backValue[1].Number && PageMath.Cos(angle) < -0.2) return backValue[2].Text;
                // (a round plate over the breast, `mirror`: centre up the trunk, size, role)
                if (hasMirror && PageMath.Cos(angle) > 0 && JsMath.Hypot((ring.T - mirrorAt) / mirrorSize, PageMath.Sin(angle) / (mirrorSize * 2.6)) < 1) return mirrorRole;
                // (an Andean weave: a checkerboard of the cloth's two colours under a stepped yoke; or tocapu, squares each of its own colour)
                if (checks)
                {
                    if (yoke && ring.T > yokeValue[0].Number - 0.14 * Math.Max(0, Math.Abs(PageMath.Cos(angle)) - 0.4)) return yokeValue[1].Text;
                    return (Math.Floor(index / 3.0) + Math.Floor(step / 2.0)) % 2 != 0 ? "cloth2" : "cloth";
                }
                if (tocapu && (tocapuAll || (ring.T > tocapuValue[0].Number && ring.T < tocapuValue[1].Number)))
                    return TocapuRoles[(int)((Math.Floor(index / 2.0) * 2 + Math.Floor(step / 2.0)) % TocapuRoles.Length)];
                // (a big cat's rosettes; sheer lace)
                if (spots) return (index * 7 + step * 3) % 5 == 0 ? "cloth2" : "cloth";
                if (lacework) return index % 2 == 0 || step % 3 == 0 ? "lace" : "skin";
                // (a corset: laced up the back, a steel busk down the front, a bone every few panels, brocade between them)
                if (boning)
                {
                    if (PageMath.Cos(angle) < -0.93) return "lace";
                    if (PageMath.Cos(angle) > 0.97) return busk && index % 4 == 2 ? "gold" : "cloth";
                    if (step % 3 == 0) return "cloth2";
                    if (brocade && (index * 5 + step * 3) % 7 == 0) return "cloth2";
                    return "cloth";
                }
                // (scales: rows of them, each offset by half a scale, every third row's lower edge dark with its lacing)
                if (scales) return index % 3 == 2 ? "lace" : (step + index) % 2 != 0 ? "steel" : "steel2";
                if (lames) return index % 2 != 0 ? "steel2" : "steel";
                // (a brigandine: its edges, front opening and splits bound in the second colour; in a crowd, its apron, placket and bands painted)
                if (studded)
                {
                    // (Unity's look: where the dress names a lining, `armor.lining`, a coat's slits show it, its hem still bound)
                    if (lined && index != 0 && InLamellaGap(paint, angle)) return "lining";
                    if ((edgeRole != null && index == 0) || (opening && PageMath.Cos(angle) > 1 - openingValue.Number) || InLamellaGap(paint, angle)) return edgeOrBase;
                    if (studsDrawn) return baseRole;
                    if (hasApron && ApronEdge(apron, ring.T, angle)) return edgeOrBase;
                    if (placket && PageMath.Cos(angle) > PageMath.Cos(placketValue.Number * 2)) return edgeOrBase;
                    if (bands && index > 0 && index % 2 == 0) return "steel";
                    return baseRole;
                }
                if (lamellae) return InLamellaGap(paint, angle) ? "cloth" : index % 3 == 2 ? "lace" : "steel";
                if (buckleRole != null) return PageMath.Cos(angle) > 0.96 ? buckleRole : baseRole;
                if (braid) return (index + step) % 2 != 0 ? braidValue.Text : baseRole;
                if (rivets && index % rivetEvery == 1 && step % 3 == 0) return "gold";
                if (edgeRole != null && index == 0) return edgeRole;
                if (rowRoles != null) return rowRoles[index % rowRoles.Length];
                return baseRole;
            };
        }

        /// <summary>(Unity) A garment's rings marked with the stretch of the limb they lie on (<see cref="LooseCloth"/>; 0: none).</summary>
        private static ArmourRings OnLimb(ArmourRings rings, int stretch, bool left)
        {
            if (stretch != 0) foreach (ArmourRing ring in rings) ring.Limb = stretch + (left ? 0 : 1);
            return rings;
        }

        internal static ArmourMesh BuildPieces(BodyRecord body, ArmourDress dress, BaseRig baseRig, LoftDetail detail = null)
        {
            DressValue tables = LoftData.Shared.Tables;
            DressValue LOFT = LoftTable;
            DressValue TOPS = LoftData.Shared.Tops;
            DressValue ARMOR_KINDS = LoftData.Shared.ArmorKinds;
            bool detailMaps = Js2.Truthy(tables.Get("DETAIL_MAPS").Get("on"));
            const bool lowDetail = false;
            BaseRecord baseRecord = body.Base ?? throw new InvalidOperationException("the lofted armour is built over the base body: the man has no BASE record");

            // :4952-4980 (sculpt 'rules', rules { share 0, density 'medium' }: sculpted, ruled, medium, not fine)
            int sides = (int)LOFT.Get("sides").Number;
            double rowDensity = LOFT.Get("rowDensity").Number;
            int Count(double n) => (int)Math.Max(2, Js.Round(n * rowDensity));
            int trunkSides = (int)LOFT.Get("medium").Get("trunkSides").Number;
            int FoldSides(bool draped) => draped && detail == null ? LooseCloth.Sides : sides;
            int FoldRows(int rows, bool draped) => draped && detail == null ? (int)Math.Ceiling(rows * LooseCloth.Rows) : rows;
            if (detail != null)
            {
                sides = detail.Fewer(sides);
                trunkSides = detail.Fewer(trunkSides);
                rowDensity *= detail.Rows;
            }
            // :4987-4999 the rings on the base mesh's own joints
            D3[] rigPoints = Rig.BindPoints(body);
            BaseBody.BindJoints baseJoints = BaseBody.BindJointsOf(baseRig, rigPoints, body.HeightM, baseRecord.Apart, baseRecord.WristToFist);
            D3[] points = baseJoints.Loft;
            var frames = new BoneFrame[Rig.BoneCount];
            new Rig(body).BoneFrames(points, frames);
            D3 At(int p) => points[p];
            double[] Lg = body.Lengths;
            var mesh = new ArmourMesh();
            ArmourRings Tagged(string name, ArmourRings rings)
            {
                rings.Part = name;
                return rings;
            }
            double R = body.MuscleRadius(BodyRecord.TrunkSegment);
            double fatLayer = Math.Max(0, body.SkinRadius(BodyRecord.TrunkSegment) - body.MuscleRadius(BodyRecord.TrunkSegment));
            bool female = body.Has(BodyRecord.Female);
            var forward = new D3(1, 0, 0);

            // :5013-5047 the trunk
            double hipHalf = Lg[BodyRecord.HipSpan] / 2 + body.MuscleRadius(BodyRecord.LThighSegment) * 0.85;
            double neckR = Lg[BodyRecord.HeadRadius] * (0.44 + 0.12 * body.NeckIndex);
            ArmourSculpt.Traits traits = ArmourSculpt.SculptTraits(body, dress.MuscleKg, dress.StatureM, dress.Exercise);
            ArmourSculpt.TrunkProfile profiles = ArmourSculpt.TrunkProfiles(body, traits, R, neckR, hipHalf, ArmourSculpt.RulesProfile);
            Func<double, double> leanWidth = profiles.LeanWidth, fatWidth = profiles.FatWidth, leanDepth = profiles.LeanDepth, fatDepth = profiles.FatDepth;
            Func<double, double> leanOffset = profiles.LeanOffset, fatOffset = profiles.FatOffset;
            double belly = Math.Max(0, fatLayer - LOFT.Get("bellyFrom").Number);
            double bellyScale = LOFT.Get("bellyScale").Number;
            Func<double, double> bulge = ArmourSculpt.RulesProfile(-0.12, 0.7, 0.15, 1, 0.4, 0.4, 0.6, 0);
            DressValue look = dress.Look;
            DressValue armor = look.Get("armor");
            string armorKind = armor.Get("kind").AsString();
            DressValue kitOf = armorKind != null ? ARMOR_KINDS.Get(armorKind) : DressValue.Null;
            // :5106-5107 a corset cinches the waist: the trunk drawn in round the natural waist (LOFT.corset)
            bool corseted = Js2.Truthy(kitOf.Get("cinch"));
            DressValue corset = LOFT.Get("corset");
            double cinchBy = corset.Get("cinch").Number, cinchAt = corset.Get("at").Number, cinchSpan = corset.Get("span").Number;
            double Cinch(double u) => corseted ? 1 - cinchBy * Math.Exp(-JsMath.Pow((u - cinchAt) / cinchSpan, 2)) : 1;
            double BodyWidth(double u) => (leanWidth(u) + fatLayer * fatWidth(u)) * Cinch(u);
            double BodyDepth(double u) => (leanDepth(u) + fatLayer * fatDepth(u) + belly * bellyScale * bulge(u)) * Cinch(u);
            double BodyLean(double u) => leanOffset(u) + fatLayer * fatOffset(u) + belly * bellyScale * 0.8 * bulge(u);
            // :5112-5121 below the waistband the trunk carries on as an apron in front of the thighs (a hanging belly's), narrowing and thinning to
            // its hem; sculpted, its hem rounded off (closing in on itself, hemWidth 0.3, hemDepth 0.08). A kit's piece cut below the waist (a
            // scale shirt to the hips) is lofted on these rings too.
            double hem = -0.12 - (belly * LOFT.Get("bellyDrop").Number) / D3.Length(D3.Sub(At(P.Neck), At(P.Pelvis)));
            double Apron(double u) => Math.Sqrt(Math.Max(0, (u - hem) / (-0.12 - hem)));
            const double hemWidth = 0.3, hemDepth = 0.08;
            double Width(double u) => u >= -0.12 ? BodyWidth(u) : BodyWidth(-0.12) * (hemWidth + (1 - hemWidth) * Apron(u));
            double Depth(double u) => u >= -0.12 ? BodyDepth(u) : BodyDepth(-0.12) * (hemDepth + (1 - hemDepth) * Apron(u));
            double Lean(double u) => u >= -0.12 ? BodyLean(u) : BodyLean(-0.12) + BodyDepth(-0.12) * 0.7 * (1 - Apron(u));
            ArmourRings TrunkRings(double from, double to, int rings) => Tagged("trunk", Along(At(P.Pelvis), At(P.Neck), forward, rings, from, to, Depth, Width, Lean));
            // :5049-5053 a coat cut straight (a kit's `straight`): from the chest to the hips never in from the line between them
            const double chestAt = 0.7;
            Func<double, double> Unwaisted(Func<double, double> shape) => u => u <= 0 || u >= chestAt ? shape(u) : Math.Max(shape(u), shape(0) + (shape(chestAt) - shape(0)) * (u / chestAt));
            ArmourRings StraightRings(double from, double to, int rings) => Tagged("trunk", Along(At(P.Pelvis), At(P.Neck), forward, rings, from, to, Unwaisted(Depth), Unwaisted(Width), Lean));
            // :5059-5067 the bones a trunk piece takes
            int[] torso = { Rig.Pelvis, Rig.Spine, Rig.Chest, Rig.LThigh, Rig.RThigh };
            int[] hanging = { Rig.Pelvis, Rig.Spine, Rig.Chest };
            int[] Lumbar(ArmourRing ring, double front) => ring.T < -0.12 || (belly > 0 && front > 0.2) ? hanging : ring.T < 0.55 ? torso : null;
            bool plate = armorKind == "plate";
            double[] breastplate = null;
            if (plate) breastplate = new[] { LOFT.Get("plateBreastplate")[0].Number, LOFT.Get("plateBreastplate")[1].Number };
            else if (Js2.Truthy(kitOf.Get("rigidBreastplate"))) breastplate = new[] { kitOf.Get("rigidBreastplate")[0].Number, kitOf.Get("rigidBreastplate")[1].Number };
            int[] chestOnly = { Rig.Chest };
            int[] Abdomen(ArmourRing ring, double front) => breastplate != null && ring.T >= breastplate[0] && ring.T <= breastplate[1] ? chestOnly : Lumbar(ring, front);
            // :5070-5086 the breastplate's ridge and flared hem, its borders
            bool gothicPlate = armor.Get("fluted").AsString() == "sprays";
            bool brassBorders = armor.Get("decor").Get("kind").AsString() == "brass";
            DressValue ridged = LOFT.Get("ridged"), gothic = LOFT.Get("gothic");
            double Spec(string key) => gothicPlate && gothic.Has(key) ? gothic.Get(key).Number : ridged.Get(key).Number;
            double RidgedPlate(ArmourRing ring, double angle)
            {
                if (breastplate == null || ring.T < breastplate[0] - 0.02 || ring.T > breastplate[1]) return 1;
                double height = breastplate[1] - breastplate[0];
                double along = (ring.T - breastplate[0]) / height;
                double fade = Math.Min(1, Math.Min(along / Spec("fade"), (1 - along) / Spec("fade")));
                double off = Math.Abs(PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle)));
                double keel = Spec("ridge") * Math.Max(0, 1 - off / Spec("width")) * Math.Max(0, fade);
                double flare = Spec("flare") * Math.Max(0, 1 - (ring.T - breastplate[0]) / Spec("flareOver"));
                return 1 + keel + flare - (gothicPlate ? Spec("waist") * Math.Max(0, 1 - along / Spec("waistOver")) : 0);
            }
            bool brassStrips = brassBorders && !lowDetail;
            double rope = ridged.Get("rope").Number;
            string Roped(ArmourRing ring, int step) =>
                breastplate != null && !brassStrips && (Math.Abs(ring.T - breastplate[1] + rope) < rope || Math.Abs(ring.T - breastplate[0] - rope) < rope) ? (brassBorders ? "gold" : step % 2 != 0 ? "steel2" : "steel") : null;
            // :5088-5094 what clothes cover of the trunk (its anatomy not drawn there)
            var coveredTrunk = new List<double[]>();
            DressValue dressedBottom = look.Get("bottom"), dressedTop = look.Get("top");
            if (Js2.Truthy(dressedBottom) && !Js2.Truthy(dressedBottom.Get("skirt")) && dressedBottom.Get("kind").AsString() != "gown") coveredTrunk.Add(new[] { -0.2, 0.26, 0.05 });
            if (Js2.Truthy(dressedTop) && (!Js2.Truthy(dressedTop.Get("female")) || female))
            {
                DressValue shapeOf = TOPS.Get(dressedTop.Get("kind").Text);
                if (!Js2.Truthy(shapeOf.Get("torn"))) coveredTrunk.Add(new[] { shapeOf.Get("hem").Number, shapeOf.Get("neck").Number, 0.03 });
            }
            // :5130 the base mesh's belly (baseBelly :3504: its dome is placed by the base body itself, BaseBody; here only where its fold lies, for the
            // waist worn under it, :5340)
            double baseBellyCentre = 0, baseBellyTall = 0;
            if (belly > 0)
            {
                DressValue ball = LOFT.Get("bellyBall");
                double drop = belly * LOFT.Get("bellyDrop").Number;
                baseBellyCentre = ball.Get("centre").Number - (drop / D3.Length(D3.Sub(At(P.Neck), At(P.Pelvis)))) * ball.Get("dropShare").Number;
                baseBellyTall = ball.Get("tall").Number;
            }
            mesh.Covers["trunk"] = coveredTrunk;
            // :5137-5142
            Func<double, double> Unbulged(Func<double, double> shape, double bellyPart) => u => shape(u) - belly * bellyScale * bellyPart * bulge(u);
            Func<double, double> unbulgedDepth = Unbulged(BodyDepth, 1), unbulgedLean = Unbulged(BodyLean, 0.8);
            // :5131 the trunk as the fit asks it (baseParts.trunk; its `swell`, the hanging belly's, reaches the fit only on a body not mixed of the
            // family builds, :3431: none here)
            mesh.ChestOnly = chestOnly;
            mesh.BaseParts.Add(new SkinPartShape
            {
                Name = "trunk", A = At(P.Pelvis), B = At(P.Neck), Forward = forward, Depth = u => unbulgedDepth(u), Bulged = u => BodyDepth(u), Width = BodyWidth,
                Offset = u => unbulgedLean(u), Bones = (t, front) => Abdomen(new ArmourRing { T = t }, front),
            });
            ArmourRings ShortsRings(double from, double to, int rings) => Tagged("trunk", Along(At(P.Pelvis), At(P.Neck), forward, rings, from, to, unbulgedDepth, BodyWidth, unbulgedLean));

            // :5146-5180 the outfit
            DressValue topLook = Js2.Truthy(dressedTop) && (!Js2.Truthy(dressedTop.Get("female")) || female) ? dressedTop : DressValue.Null;
            bool tight = look.Get("fit").AsString() == "tight";
            // (cut close, `fit: 'tight'`: each garment nearer the body, LOFT.tight; it hangs nothing loose, FitFinishInputs.Tight)
            double tightShare = tight ? LOFT.Get("tight").Get("share").Number : 1;
            double Fitted(double loose) => tight && loose > 1 ? 1 + (loose - 1) * tightShare : loose;
            DressValue topShape = topLook.IsNull ? DressValue.Null : TOPS.Get(topLook.Get("kind").Text);
            // (:5152 a tailored cut, LOFT.tailoring: its lapels, buttons, pockets and skirt, where the design names one; a shell's zip cut is not ported)
            Tailoring cut = Tailoring.Of(topLook, LOFT.Get("tailoring"), LOFT.Get("tailoringLapels"));
            if (cut != null && cut.Has("zip")) throw Unported("a shell's zip cut");
            DressValue bottom = look.Get("bottom");
            mesh.SteelUv = detailMaps && !lowDetail && Js2.Truthy(armor) && !Js2.Truthy(armor.Get("matte"));
            // (:5160 a fluted harness, `armor.fluted` true (the Maximilian): its kind's fluted tiles where it has them, the flutes in the normal map)
            bool fluted = armor.Get("fluted").Kind == DressKind.True;
            string tileKind = fluted && PaintTables.Table("ARMOUR_TILES").Get(armorKind + "Fluted").IsObject ? armorKind + "Fluted" : armorKind;
            mesh.SteelTile = mesh.SteelUv ? DetailMaps.ArmourTileOf(tileKind, "steel") : null;
            mesh.ShellTile = mesh.SteelUv ? DetailMaps.ArmourTileOf(tileKind, "armor") : null;
            string faction = dress.Faction, outfit = dress.Outfit;
            mesh.ClothOf = detailMaps && !lowDetail ? (Func<string, string>)(role => DetailMaps.ClothMaterialOf(look, role, faction, outfit)) : null;
            bool lamellar = armorKind == "lamellar";
            bool hoplomachus = armorKind == "hoplomachus";
            DressValue kit = Js2.Truthy(kitOf) ? kitOf : null;
            double skirtSeam = LOFT.Get("skirtSeam").Number;

            // :5183-5289 a piece from the kit's table
            // (`painted`: the piece's paint as a function of the ring, in place of paintFor(paint): the kit's ridged breastplate, roped)
            void TablePiece(ArmourRings rings, double inflate, DressValue paint, BonesFunc bones, ShapeFunc shape, string slot, string material, PaintFunc painted = null)
            {
                if (slot == "skirt" && Js2.Truthy(paint.Get("gaps")) && Js2.Num(paint.Get("gapWidth"), 0) > skirtSeam) paint = Js2.With(paint, "gapWidth", Js2.Number(skirtSeam));
                string tile = detailMaps && !lowDetail ? DetailMaps.ArmourTileOf(tileKind, material, slot) : null;
                BonesFunc boned = bones ?? NoBones;
                if (slot == "belt" || Js2.Truthy(paint.Get("buckle"))) foreach (ArmourRing ring in rings) ring.Band = true;
                // (a paint handed as a function, `painted`, is not stiffened (stiffnessOf of a function): the ridged breastplate is held rigid as the
                // plate harness's shell is, on the chest bone alone over its span (chestOnly), the rest following the waist)
                string stiffness = painted != null ? null : StiffnessOf(paint);
                DressValue gaps = paint.Get("gaps");
                bool hung = slot == "skirt" && stiffness == "coat" && gaps.IsArray && gaps.Count > 1;
                bool lamesSkirt = slot == "skirt" && stiffness == "rows" && PaintPieces.PieceMaterial(paint) == "steel" && !Js2.Truthy(gaps);
                if (lamesSkirt) foreach (ArmourRing ring in rings) ring.Kind = "rows";
                else
                {
                    double give = 0, bend = 0;
                    if (slot == "skirt") HangingRows(tile, out give, out bend);
                    Stiffen(mesh, rings, stiffness, hung ? gaps.Count : slot == "skirt" ? (int)LOFT.Get("stiff").Get("panels").Number : 0, hung, give, bend);
                }
                // (lamellae over a backing of their dark lacing, the robe showing in the splits: with a laced tile, one shell in rows wearing it)
                if (Js2.Truthy(paint.Get("lamellae")) && !lowDetail)
                {
                    HolesFunc lamellaGaps = Js2.Truthy(paint.Get("gaps")) ? (t, angle) => InLamellaGap(paint, angle) : (HolesFunc)null;
                    Loft(mesh, rings, sides, paint: (ring, angle, index, step) => InLamellaGap(paint, angle) ? "cloth" : "lace", inflate: inflate, capStart: false, capEnd: false, bones: bones);
                    if (tile != null && DetailMaps.IsLacedTile(tile))
                    {
                        string lamellaEdge = Js2.Truthy(paint.Get("edge")) ? paint.Get("edge").Text : null;
                        double shade = Js2.Num(paint.Get("shade"), 0);
                        LacedShell(mesh, rings, inflate, (row, count) => row == 0 && lamellaEdge != null ? lamellaEdge : (row + shade) % 4 == 3 ? "steel2" : "steel", boned, sides + 6, tile, lamellaGaps);
                    }
                    else if (tile != null) throw Unported("lamellae in a field tile of their kind's own");
                    else throw Unported("lamellae drawn plate by plate (lamellaeOn)");
                    return;
                }
                // (scales painted in rows: a laced shell over their lacing, where the maps are drawn)
                if (Js2.Truthy(paint.Get("scales")) && tile != null && DetailMaps.IsLacedTile(tile))
                {
                    Loft(mesh, rings, sides, color: "lace", inflate: inflate, capStart: false, capEnd: false, bones: bones);
                    LacedShell(mesh, rings, inflate, (row, count) => "steel", boned, sides + 6, tile);
                    return;
                }
                if (Js2.Truthy(paint.Get("kozane")) && tile != null)
                {
                    string first = paint.Get("rows")[0].Text;
                    LacedShell(mesh, rings, inflate, (row, count) => first, boned, sides + 6, tile);
                    return;
                }
                // (mail with the mail's maps: one colour, the rings in the picture)
                if (Js2.Truthy(paint.Get("mail")) && tile != null)
                {
                    UvMaker mailUv = ArmourDetail.MailUv(rings, inflate);
                    mailUv.Worn = "mail";
                    Loft(mesh, rings, sides, color: "mail", inflate: inflate, capStart: false, capEnd: false, bones: bones, shape: shape, uv: mailUv);
                    return;
                }
                // (a skirt split into leg panels, `legs`: the splits cut from it, their edges bound, the front panel over the split before)
                LegSplit split = Js2.Truthy(paint.Get("legs")) && !lowDetail ? LegSplitOf(paint, sides) : null;
                // (Unity: a skirt cut through at its gaps into long hung panels, `slits`; in a crowd too, so the robe shows between them)
                LegSplit slit = split == null && slot == "skirt" && Js2.Truthy(paint.Get("slits")) && Js2.Truthy(paint.Get("gaps")) ? SlitsOf(paint, sides) : null;
                PaintFunc Panel(bool drawn) => PaintFor(Js2.With(Js2.With(Js2.With(Js2.With(paint, "studsDrawn", Js2.Bool(drawn)), "gaps", DressValue.Null), "mirror", DressValue.Null), "rivets", DressValue.Null), armor);
                // (a brigandine with its tile: the cloth, its binding and opening in one loft, the rivet heads in the picture)
                if (material == "studded" && tile != null)
                {
                    UvMaker worn = ArmourDetail.TileUv(rings, inflate, tile);
                    worn.Worn = tile;
                    PaintFunc cloth = PaintFor(Js2.With(Js2.With(Js2.With(paint, "studsDrawn", Js2.Bool(true)), "mirror", DressValue.Null), "rivets", DressValue.Null), armor);
                    Loft(mesh, rings, (split ?? slit)?.Sides ?? sides, paint: cloth, inflate: inflate, capStart: false, capEnd: false, bones: bones, shape: shape, uv: worn, holes: (split ?? slit)?.Holes);
                    if (slit != null) SlitEdgesOn(mesh, rings, inflate, paint, boned, slit);
                    if (split != null) LegPanelsOn(mesh, rings, inflate, paint, boned, sides, split, Panel(true), stand => ArmourDetail.TileUv(rings, stand, tile), out _, out _);
                    if (Js2.Truthy(paint.Get("apron"))) ApronOn(mesh, rings, inflate, paint, boned);
                    if (Js2.Truthy(paint.Get("bands"))) BandsOn(mesh, rings, inflate, paint, boned);
                    if (Js2.Truthy(paint.Get("placket"))) PlacketOn(mesh, rings, inflate, paint, boned);
                    return;
                }
                // (cloth over bones with its tile, a corset's satin: the whole piece unrolled, one colour, its seams, bones, binding and lacing in the
                // picture; the busk's clasps their own steel)
                if (material == "boned" && tile != null)
                {
                    Loft(mesh, rings, sides * (int)LOFT.Get("boned").Get("sides").Number, color: "cloth", inflate: inflate, capStart: false, capEnd: false, bones: bones, shape: shape, uv: ArmourDetail.WholeUv(rings, inflate, tile));
                    if (Js2.Truthy(paint.Get("busk"))) BuskOn(mesh, rings, inflate, paint, boned);
                    return;
                }
                bool overShoulder = slot == "upperArm" && rings[0].T < 0 && (material == "steel" || material == "armor");
                HolesFunc frontOnly = null;
                if (Js2.Truthy(paint.Get("front")))
                {
                    double front = paint.Get("front").Number;
                    frontOnly = (t, angle) => Math.Abs(PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle))) > front;
                }
                if (tile != null && tile != "plate" && (material == "steel" || material == "armor"))
                {
                    PaintFunc colour = painted ?? (Js2.Truthy(paint.Get("rows")) && !Js2.Truthy(paint.Get("mon")) ? RolePaint(paint.Get("rows")[0].Text) : PaintFor(paint, armor));
                    Loft(mesh, rings, sides, paint: colour, inflate: inflate, capStart: overShoulder, capEnd: false, bones: bones, shape: shape, uv: ArmourDetail.TileUv(rings, inflate, tile), holes: frontOnly);
                    if (Js2.Truthy(paint.Get("lames"))) LamesOn(mesh, rings, inflate, paint.Get("lames").Number, boned);
                    // (Unity: a foot soldier's short skirt of steel, its rows left unpainted where it wears a tile, was one smooth sheet: lame over lame, as the harness's fauld is)
                    else if (lamesSkirt) LamesOn(mesh, rings, inflate, LOFT.Get("fauld").Get("lames").Number, boned);
                    if (material == "steel" && Includes(tables.Get("ARMOUR_EDGES").Get(armorKind), slot)) HarnessEdgesOn(mesh, rings, inflate, sides, boned);
                    return;
                }
                // (a frill of lace, `frill`: a corset's top edge, with the lace's tile)
                if (Js2.Truthy(paint.Get("frill")) && detailMaps && !lowDetail)
                {
                    Loft(mesh, rings, sides * 2, color: "lace", inflate: inflate, capStart: false, capEnd: false, bones: bones, uv: ArmourDetail.TileUv(rings, inflate, "lace"));
                    return;
                }
                // (drawn as faces of their own, the rivets and the mirror are not painted as well; from afar, lowDetail, one colour: farPaint)
                bool studsDrawn = Js2.Truthy(paint.Get("studded")) && !lowDetail;
                DressValue shown = paint.IsObject && lowDetail ? Js2.With(paint, "far", Js2.Bool(true)) : paint;
                int heldFrom = Js2.Truthy(paint.Get("splints")) ? mesh.Count : -1;
                Loft(mesh, rings, (split ?? slit)?.Sides ?? sides, paint: painted ?? PaintFor(studsDrawn ? Js2.With(Js2.With(shown, "studsDrawn", Js2.Bool(true)), "mirror", DressValue.Null) : shown, armor), inflate: inflate,
                    capStart: overShoulder, capEnd: false, bones: bones, shape: shape, holes: (split ?? slit)?.Holes ?? frontOnly);
                if (slit != null && !lowDetail) SlitEdgesOn(mesh, rings, inflate, paint, boned, slit);
                if (split != null)
                {
                    LegPanelsOn(mesh, rings, inflate, paint, boned, sides, split, Panel(studsDrawn), null, out double edge, out double stand);
                    // (the front panel's own rivet heads, in columns down it as the skirt's)
                    if (studsDrawn)
                    {
                        double frontTop = paint.Get("legs").Get("front")[0].Number + 0.05;
                        var panelRings = rings.FindAll(ring => ring.T <= frontTop);
                        DressValue panelPaint = paint;
                        foreach (string key in new[] { "gaps", "legs", "apron", "placket", "opening" }) panelPaint = Js2.With(panelPaint, key, DressValue.Null);
                        panelPaint = Js2.With(panelPaint, "studded", Js2.Number(paint.Get("studded").Number * 2));
                        StudsOn(mesh, panelRings, stand, panelPaint, boned, edge - LOFT.Get("legs").Get("wide").Number * 1.5);
                    }
                }
                if (Js2.Truthy(paint.Get("lames")) && !lowDetail) LamesOn(mesh, rings, inflate, paint.Get("lames").Number, boned);
                if (Js2.Truthy(paint.Get("splints")) && !lowDetail) SplintsOn(mesh, rings, inflate, paint, boned);
                if (heldFrom >= 0) for (int vertex = heldFrom; vertex < mesh.Count; vertex++) mesh.Held.Add(vertex);
                if (Js2.Truthy(paint.Get("studded")) && !lowDetail) StudsOn(mesh, rings, inflate, paint, boned);
                if (Js2.Truthy(paint.Get("apron")) && !lowDetail) ApronOn(mesh, rings, inflate, paint, boned);
                if (Js2.Truthy(paint.Get("bands")) && !lowDetail) BandsOn(mesh, rings, inflate, paint, boned);
                if (Js2.Truthy(paint.Get("placket")) && !lowDetail) PlacketOn(mesh, rings, inflate, paint, boned);
                if ((Js2.Truthy(paint.Get("slashes")) || Js2.Truthy(paint.Get("panes")) || Js2.Truthy(paint.Get("lozenges"))) && !lowDetail) SlashesOn(mesh, rings, inflate, paint, boned);
            }

            int[] hanging3 = { Rig.Pelvis, Rig.LThigh, Rig.RThigh };
            // :5295-5332 the top's pattern on the trunk
            string topKind = topLook.Get("kind").AsString();
            // (a wrapped robe's collar bands, wrappedCollarOn, are laid as decals, and only where no armour hides them, :5625)
            bool armoured = Js2.Truthy(look.Get("armor"));
            bool robeCollar = Js2.Truthy(topShape.Get("collar"));
            bool zip = Js2.Truthy(topLook.Get("zip")), waistcoatOver = Js2.Truthy(topLook.Get("waistcoat"));
            double topNeckAt = Js2.Truthy(topShape) ? NeckOf() : 0;
            // (Unity: a drape may close the neck higher)
            double NeckOf() => Js2.Num(LooseCloth.Of(topLook).Get("neck"), topShape.Get("neck").Number);
            PaintFunc topPattern = (ring, angle, index, step) =>
            {
                // (a wrapped robe's collar round the nape: its own top edge, behind the neck's sides)
                if (robeCollar && ring.T > topNeckAt - 0.01 && PageMath.Cos(angle) < 0.5) return "trim";
                // (:5302 a tailored cut draws its front as faces of its own, tailoredOn; a shell's lower panels in their colour)
                if (cut != null && Js2.Truthy(topLook.Get("block")) && !cut["block"].IsNull && ring.T < cut.N("block")) return "block";
                if (cut != null && !lowDetail && !armoured) return "top";
                // (:5304-5330 a zip, a suit's V with the shirt and tie in it, an open shirt, checks, a print, quilting, a seam down the side)
                double u = ring.T, ahead = PageMath.Cos(angle), across = Math.Abs(PageMath.Sin(angle));
                switch (topKind)
                {
                    case "jacket": case "hoodie":
                        return zip && ahead > 0 && across < 0.06 ? "trim" : "top";
                    case "compression":
                        return across > 0.93 ? "trim" : "top";
                    case "suit": case "waistcoat":
                    {
                        double open = topKind == "suit" ? 0.5 : 0.55;
                        double width = (u - open) * (topKind == "suit" ? 1.4 : 1.6);
                        if (ahead > 0.25 && u > open && across < width)
                        {
                            if (across < 0.06) return "tie";
                            if (waistcoatOver && across > width * 0.55) return "pattern";
                            return "shirt";
                        }
                        return "top";
                    }
                    case "flannel":
                        if (ahead > 0.2 && across < 0.22) return "shirt";
                        // (Unity: checked only where the look has checks: a plain jacket of this cut, a wokou's or a villager's, was mottled light and dark)
                        return (Js2.Truthy(topLook.Get("check")) || Js2.Truthy(topLook.Get("pattern"))) && ((index >> 1) + (step >> 1)) % 2 != 0 ? "pattern" : "top";
                    case "aloha":
                        if (ahead > 0.2 && across < 0.25) return "skin";
                        return (index * 3 + step * 5) % 7 == 0 ? "pattern" : "top";
                    case "puffer":
                        return index % 2 != 0 ? "trim" : "top";
                    case "turnout":
                        return ahead > 0 && across < 0.08 ? "trim" : "top";
                    default:
                        return "top";
                }
            };
            // :5336-5357 (on the base mesh the cloth is not bent; a waist tilted under a hanging belly: none here, belly 0)
            double trunkSpan = D3.Length(D3.Sub(At(P.Neck), At(P.Pelvis)));
            // :5337-5357 under a belly that hangs the waist is worn under its fold in front (LOFT.bellyBall.foldShare): `waistDrop` (t) how far the fold
            // lies below the waistband. The waist is tilted, not lowered all round: each ring turned about its width axis so its front lies
            // `waistDrop` lower at the waistband, fading to nothing down the shorts (its part's own axis kept, for the fit: ring.along).
            double waistband = LOFT.Get("waistband").Number, baseCrotch = LOFT.Get("baseCrotch").Number;
            double waistDrop = belly > 0 ? Math.Max(0, waistband - (baseBellyCentre - baseBellyTall * LOFT.Get("bellyBall").Get("foldShare").Number)) : 0;
            ArmourRings TiltWaist(ArmourRings rings)
            {
                if (waistDrop == 0) return rings;
                D3 axis = D3.Normalize(D3.Sub(At(P.Neck), At(P.Pelvis)));
                foreach (ArmourRing ring in rings)
                {
                    double reach = Math.Min(1, Math.Max(0, (ring.T - baseCrotch) / (waistband - baseCrotch)));
                    double front = waistDrop * trunkSpan * reach * reach * (3 - 2 * reach);
                    double tilt = PageMath.Atan2(front, 2 * ring.Depth);
                    ring.Along = axis;
                    ring.Center = D3.Sub(ring.Center, D3.Scale(axis, front / 2));
                    ring.DepthAxis = D3.Normalize(D3.Sub(D3.Scale(ring.DepthAxis, PageMath.Cos(tilt)), D3.Scale(axis, PageMath.Sin(tilt))));
                }
                return rings;
            }
            // :5361-5368 (mail breeches where the set's groin gap is closed with mail)
            bool breeches = Js2.Truthy(armor) && detailMaps && !lowDetail && dress.MailGaps.IsArray && Includes(dress.MailGaps, "groin");
            ArmourRings ShortsOn(string role, double inflate)
            {
                ArmourRings rings = TiltWaist(ShortsRings(baseCrotch, 0.2, Count(6)));
                if (breeches && role == "kit")
                {
                    UvMaker uv = ArmourDetail.MailUv(rings, inflate);
                    uv.Worn = "mail";
                    Loft(mesh, rings, trunkSides, color: "mail", uv: uv, inflate: inflate, capStart: false, capEnd: false, bones: Abdomen);
                }
                else Loft(mesh, rings, trunkSides, color: role, inflate: inflate, capStart: false, capEnd: false, bones: Abdomen);
                return rings;
            }
            // (Where each piece is worn, DressPlace: the bottom first, then the top, then armour; set as the build goes on.)
            mesh.Place = DressPlace.Bottom;
            if (Js2.Truthy(bottom))
            {
                string kind = bottom.Get("kind").AsString();
                switch (kind)
                {
                    case "trunks": case "longShorts":
                    {
                        // :5371-5375 the waistband: its top at `rise`, `band` wide
                        ShortsOn("kit", 1.05);
                        double rise = Js2.Num(bottom.Get("rise"), 0.25);
                        bool banded = Js2.Truthy(bottom.Get("band"));
                        double band = Js2.Num(bottom.Get("band"), 0.08);
                        Loft(mesh, TiltWaist(ShortsRings(rise - band, rise, banded ? 2 : 1)), trunkSides, color: Js2.Truthy(bottom.Get("trim")) ? "trim2" : "band", inflate: 1.12 /* (Unity: the page's 1.08 lay so close that the flank came through as he leaned) */, capStart: false, capEnd: false, bones: Abdomen);
                        break;
                    }
                    case "mawashi":
                        // :5376-5380
                        if (Js2.Truthy(bottom.Get("under"))) ShortsOn("under", 1.04);
                        ShortsOn("mawashi", Js2.Truthy(bottom.Get("under")) ? 1.07 : 1.04);
                        Loft(mesh, ShortsRings(-0.04, 0.2, Count(3)), sides, color: "mawashi", inflate: 1.14, capStart: false, capEnd: false, bones: Abdomen);
                        break;
                    case "ragTrousers":
                    {
                        // :5395-5398 a plain wrap over the hips (LOFT.rags), held up with a length of rope: one thin ring
                        DressValue rags = LOFT.Get("rags");
                        int hipSides = (int)rags.Get("hipSides").Number;
                        double hipsLoose = rags.Get("hipsLoose").Number;
                        Loft(mesh, ShortsRings(-0.12, 0.2, (int)rags.Get("hips").Number), hipSides, color: "kit", inflate: hipsLoose, capStart: false, capEnd: false, bones: Abdomen);
                        Loft(mesh, ShortsRings(0.13, 0.15, 1), hipSides, color: "rope", inflate: hipsLoose + 0.025, capStart: false, capEnd: false, bones: Abdomen);
                        break;
                    }
                    case "loincloth":
                        // :5382-5385 the subligaculum: wrapped linen (its fold hanging in front is lofted below, :5553)
                        ShortsOn("kit", 1.05);
                        break;
                    case "slacks": case "pants": case "jeans": case "cargo":
                        ArmourRings hips = ShortsOn("kit", 1.06);
                        if (Js2.Truthy(bottom.Get("fallFront")) && !lowDetail)
                        {
                            // :5386-5394 a fall front: a flap across the front buttoned at its top corners, its seams across and down each side (LOFT.fallFront)
                            DressValue fall = LOFT.Get("fallFront");
                            double high = fall.Get("top").Number, footAt = fall.Get("foot").Number, half = fall.Get("half").Number, button = fall.Get("button").Number;
                            double a = PlaceAt(hips, footAt), b = PlaceAt(hips, high);
                            void Seam(double[][] corners) => AddPatch(mesh, hips, corners, "trim2", Abdomen);
                            Seam(new[] { new[] { b - 0.06, -half, 1.075 }, new[] { b - 0.06, half, 1.075 }, new[] { b, half, 1.075 }, new[] { b, -half, 1.075 } });
                            foreach (double edge in new[] { -half, half })
                                Seam(new[] { new[] { a, edge - 0.02, 1.075 }, new[] { a, edge + 0.02, 1.075 }, new[] { b, edge + 0.02, 1.075 }, new[] { b, edge - 0.02, 1.075 } });
                            foreach (double edge in new[] { -half + button, half - button })
                            {
                                var disc = new double[8][];
                                for (int k = 0; k < 8; k++) disc[k] = new[] { b - 0.25 + 0.14 * PageMath.Sin((k / 8.0) * Math.PI * 2), edge + 0.045 * PageMath.Cos((k / 8.0) * Math.PI * 2), 1.08 };
                                AddPatch(mesh, hips, disc, "button", Abdomen);
                            }
                        }
                        Loft(mesh, TiltWaist(ShortsRings(0.12, 0.17, 1)), trunkSides, color: "belt", inflate: 1.075, capStart: false, capEnd: false, bones: Abdomen);
                        break;
                    default:
                        ShortsOn("kit", kind == "tights" ? 1.03 : 1.06);
                        break;
                }
            }
            // :5412-5419 a skirt hangs from the waist
            double trunkLength = D3.Length(D3.Sub(At(P.Neck), At(P.Pelvis)));
            double SkirtTo(double share) => -0.12 - (share * Lg[BodyRecord.Thigh]) / trunkLength;
            // (Unity: `flareAt`, where a long robe's flare is full, so it opens over the thighs and falls straight below; NaN: at its hem)
            ArmourRings SkirtRings(double hemAt, int rings, double flare = 0.3, double top = 0.2, double flareAt = double.NaN)
            {
                double full = double.IsNaN(flareAt) ? hemAt : Math.Max(hemAt, flareAt);
                double Opened(double u) => Math.Sqrt(Math.Min(1, (-0.12 - u) / (-0.12 - full)));
                return Along(At(P.Pelvis), At(P.Neck), forward, rings, hemAt, top,
                    u => u >= -0.12 ? unbulgedDepth(u) : BodyDepth(-0.12) * (1 + flare * 0.7 * Opened(u)),
                    u => u >= -0.12 ? BodyWidth(u) : BodyWidth(-0.12) * (1 + flare * Opened(u)),
                    u => u >= -0.12 ? unbulgedLean(u) : unbulgedLean(-0.12));
            }
            // :5421-5425 a skirt's rings marked with how far down below the hips each lies, of its whole fall (looseness, LOFT.sway.hung)
            ArmourRings HungSkirt(ArmourRings rings)
            {
                double hemAt = double.PositiveInfinity;
                foreach (ArmourRing ring in rings) hemAt = Math.Min(hemAt, ring.T);
                foreach (ArmourRing ring in rings) ring.Hung = Math.Max(0, Math.Min(1, (-0.05 - ring.T) / (-0.05 - hemAt)));
                return rings;
            }
            bool skirted = Js2.Truthy(bottom.Get("skirt")) && female;
            // :5427 a skirt: hung from the waist to most of the way down the thighs, of the kit's cloth
            if (skirted) Loft(mesh, HungSkirt(SkirtRings(SkirtTo(0.85), Count(8), 0.5)), (int)LOFT.Get("sides").Number, color: "kit", inflate: 1.16, capStart: false, capEnd: false, bones: (ring, front) => hanging3);
            // :5429-5455 hakama worn long (LOFT.hakama): over the hips one piece from the waist to the crotch, pleated across the front, open at each side;
            // its cords tied round the waist over it, knotted in front (the board behind is laid with the robe, below)
            bool longHakama = bottom.Get("kind").AsString() == "hakama" && Js2.Truthy(bottom.Get("long"));
            DressValue hakamaSpec = LOFT.Get("hakama");
            int[] hakamaWaist = null;
            if (longHakama && !skirted)
            {
                // (hakama are tied on over the robe, its skirt tucked into them)
                mesh.Place = DressPlace.OverTop;
                DressValue yoke = hakamaSpec.Get("yoke"), cords = hakamaSpec.Get("cords"), knot = hakamaSpec.Get("knot");
                double cordOut = hakamaSpec.Get("cordOut").Number, shade = hakamaSpec.Get("shade").Number;
                double yokeFoot = baseCrotch;
                ArmourRings yokeRings = Pleated(TiltWaist(ShortsRings(yokeFoot, 0.2, Count(6))), hakamaSpec.Get("pleats")[0].Number + hakamaSpec.Get("pleats")[1].Number, hakamaSpec.Get("fold").Number * yoke.Get("fold").Number);
                double vent = yoke.Get("vent").Number, ventWide = yoke.Get("ventWide").Number;
                PaintFunc yokePattern = (ring, angle, index, step) =>
                {
                    // (the side openings: widest at the waist, closing down to `vent` of the way to the crotch)
                    double down = (0.2 - ring.T) / (0.2 - yokeFoot);
                    if (!lowDetail && down < vent && Math.Abs(PageMath.Sin(angle)) > ventWide + (1 - ventWide) * (down / vent)) return "top";
                    double pleat = PleatAt(ring, angle);
                    return (double.IsNaN(pleat) ? 1 : pleat) < shade ? "trim2" : "kit";
                };
                int yokeFrom = mesh.Indices.Count;
                Loft(mesh, yokeRings, lowDetail ? trunkSides : trunkSides * 2, paint: yokePattern, inflate: yoke.Get("out").Number,
                    shape: (ring, angle) => { double pleat = PleatAt(ring, angle); return 1 + ring.Fold * ((double.IsNaN(pleat) ? 0.5 : pleat) - 0.5); }, capStart: false, capEnd: false, bones: Abdomen);
                ArmourRings cordRings = TiltWaist(ShortsRings(cords[0].Number, cords[1].Number, 3));
                Loft(mesh, cordRings, trunkSides, paint: (ring, angle, index, step) => index == 1 || index == 2 ? "kit" : "trim2", inflate: cordOut, capStart: false, capEnd: false, bones: Abdomen);
                // (noted from the yoke on, for what is laid over the hakama's waist: its board behind)
                hakamaWaist = new[] { yokeFrom, mesh.Indices.Count };
                if (!lowDetail)
                {
                    // (the knot: the bow lying across, and the end drawn up over it)
                    double middle = (cords[0].Number + cords[1].Number) / 2;
                    double span = D3.Length(D3.Sub(At(P.Neck), At(P.Pelvis)));
                    double ahead = BodyDepth(middle) * cordOut, aside = BodyWidth(middle) * cordOut;
                    for (int layer = 0; layer < knot.Count; layer++)
                    {
                        double across = knot[layer][0].Number, tall = knot[layer][1].Number;
                        double from = PlaceAt(cordRings, middle - tall / 2 / span), to = PlaceAt(cordRings, middle + tall / 2 / span);
                        AddGrid(mesh, cordRings, CurvedPlate(from, to, 0, across / 2 / aside, 1 + (0.012 + 0.008 * layer) / ahead), layer != 0 ? "kit" : "trim2", Abdomen);
                    }
                }
            }
            // :5459-5463 the plate harness's fauld
            mesh.Place = DressPlace.Armour;
            if (plate)
            {
                DressValue fauldSpec = LOFT.Get("fauld");
                ArmourRings fauld = Stiffen(mesh, SkirtRings(SkirtTo(fauldSpec.Get("reach").Number), Count(3), fauldSpec.Get("flare").Number), "rows", (int)LOFT.Get("stiff").Get("panels").Number);
                Loft(mesh, fauld, sides, paint: (ring, angle, index, step) => index % 2 != 0 ? "steel2" : "steel", inflate: 1.2, capStart: false, capEnd: false, bones: (ring, front) => hanging3);
                if (!lowDetail && !Js2.Truthy(armor.Get("over"))) LamesOn(mesh, fauld, 1.2, fauldSpec.Get("lames").Number, (ring, front) => hanging3);
            }
            // :5464-5468 kusazuri: the laced skirt of plates in panels over the hips and thighs (with the detail maps one stepped shell, the kozane's)
            bool kozane = lamellar && detailMaps && !lowDetail;
            if (kozane)
            {
                HangingRows("kozane", out double kusaGive, out double kusaBend);
                ArmourRings kusazuri = Stiffen(mesh, SkirtRings(SkirtTo(0.5), Count(6), 0.45), "rows", (int)LOFT.Get("stiff").Get("panels").Number, false, kusaGive, kusaBend);
                bool kusaTrim = Js2.Truthy(armor.Get("trim"));
                LacedShell(mesh, kusazuri, 1.24, (row, count) => row == 0 && kusaTrim ? "gold" : "steel", (ring, front) => hanging3, sides + 6, "kozane");
            }
            else if (lamellar)
                Loft(mesh, Stiffen(mesh, SkirtRings(SkirtTo(0.5), Count(6), 0.45), "rows", (int)LOFT.Get("stiff").Get("panels").Number), sides,
                    paint: (ring, angle, index, step) => index % 2 != 0 ? "lace" : "steel", inflate: 1.24, capStart: false, capEnd: false, bones: (ring, front) => hanging3);
            mesh.Place = DressPlace.Bottom;
            // :5471-5550 a gown, or a skirt over another bottom (`gown`: bloomers under a bubble skirt)
            string gownShape = bottom.Get("kind").AsString() == "gown" ? (bottom.Get("shape").AsString() ?? "crinoline") : Js2.Truthy(bottom.Get("gown")) ? bottom.Get("gown").AsString() : null;
            if (gownShape != null) GownOn(mesh, LOFT.Get("gowns").Get(gownShape), corseted, BodyDepth, BodyWidth, unbulgedDepth, unbulgedLean, SkirtTo, At(P.Pelvis), At(P.Neck), forward, Lg[BodyRecord.Thigh], sides, Count, (ring, front) => hanging3, detailMaps && !lowDetail);
            // :5553 the loincloth's fold hanging in front, from the pelvis and both thighs
            if (bottom.Get("kind").AsString() == "loincloth")
                Loft(mesh, SkirtRings(SkirtTo(0.22), Count(2), 0.5), sides, color: "kit", inflate: 1.16, capStart: false, capEnd: false, bones: (ring, front) => hanging3);
            // :5555 the hoplomachus's broad belt of bronze, its middle band gilt
            mesh.Place = DressPlace.Armour;
            if (hoplomachus) Loft(mesh, ShortsRings(0.04, 0.24, Count(3)), sides, paint: (ring, angle, index, step) => index == 1 ? "gold" : "steel", inflate: 1.14, capStart: false, capEnd: false, bones: Abdomen);
            // :5557 a top's inner layer (an under-robe): its trunk under the robe's, from the waist to the neck
            mesh.Place = DressPlace.Top;
            if (Js2.Truthy(topShape.Get("inner"))) Loft(mesh, TrunkRings(-0.02, 0.99, Count(12)), trunkSides, color: "shirt", inflate: TOPS.Get(topShape.Get("inner").Text).Get("loose").Number, capStart: false, capEnd: false, bones: Abdomen);
            // :5557-5560 a top's skirt (a tunic's, to mid-thigh), hung from the hips, and its belt unless it has none or wears it over
            if (Js2.Truthy(topShape.Get("skirt")))
            {
                DressValue skirtFlare = topShape.Get("skirtFlare");
                DressValue flareTo = topShape.Get("skirtFlareTo");
                ArmourRings topSkirt = HungSkirt(SkirtRings(SkirtTo(topShape.Get("skirt").Number), Count(flareTo.IsNull ? 5 : 7), skirtFlare.IsNull ? 0.45 : skirtFlare.Number,
                    flareAt: flareTo.IsNull ? double.NaN : SkirtTo(flareTo.Number)));
                // (Unity: `skirtSway`, a share of the hung skirt's free swing on the GPU: a close robe weighed to the thighs sways a little at its hem only)
                double swayShare = Js2.Num(topShape.Get("skirtSway"), 1);
                if (swayShare != 1) foreach (ArmourRing ring in topSkirt) ring.Hung *= swayShare;
                // (Unity: `skirtLoose`, how far a long robe's skirt stands off the body, so a thigh thrust forward in a stride stays under it)
                int robeFrom = mesh.Count;
                // (Unity: with pleats of its own, LooseCloth)
                bool drapedSkirt = LooseCloth.Of(topLook).Get("skirt").IsObject;
                if (drapedSkirt) foreach (ArmourRing ring in topSkirt) ring.Limb = LooseCloth.Skirt;
                // (Unity: `skirtLegs`, a close robe weighed to the shins too, so below the knee it follows each leg rather than riding the thigh's line out)
                int[] robeBones = Js2.Truthy(topShape.Get("skirtLegs")) ? new[] { Rig.Pelvis, Rig.LThigh, Rig.RThigh, Rig.LShin, Rig.RShin } : hanging3;
                // (Unity: so does every skirt that reaches half way down the thigh, `HalfThigh`: with six sides it has a point before the middle and one at each
                // flank and none before a thigh, and a thigh raised in a stride came through its front whole.)
                // (on skirt bones a crowd man's long robe keeps all its sides: with half of them none of its points behind go with a leg stretched back, which stands out of it whole)
                mesh.Tube |= Js2.Num(topShape.Get("skirt"), 0) >= 1;
                // (Unity: a long robe falls in between his legs, before and behind, the more the nearer its hem: round all the way down it hung about him like a bell)
                bool longRobe = Js2.Num(topShape.Get("skirt"), 0) >= 1;
                double Between(ArmourRing ring, double angle)
                {
                    double front = Math.Atan2(Math.Sin(angle), Math.Cos(angle)) / 0.42, back = Math.Atan2(Math.Sin(angle - Math.PI), Math.Cos(angle - Math.PI)) / 0.42;
                    return 1 - 0.24 * (double.IsNaN(ring.Hung) ? 0 : ring.Hung) * (Math.Exp(-front * front) + 0.75 * Math.Exp(-back * back));
                }
                Loft(mesh, topSkirt, LoftSkirts.On && drapedSkirt && detail == null ? 2 * sides : Js2.Num(topShape.Get("skirt"), 0) >= LoftDetail.HalfThigh ? (int)LOFT.Get("sides").Number : sides, color: "top", inflate: Js2.Num(topShape.Get("skirtLoose"), 1.2), capStart: false, capEnd: false, bones: (ring, front) => robeBones, shape: longRobe ? Between : (ShapeFunc)null);
                // (Unity: `skirtWeighAt`, a long robe weighed no lower than this far down the thigh (thigh lengths): below it every point takes the
                // bones of the ring there at its angle, so it hangs from the hips and is carried part way with the thighs, not swung out along them)
                DressValue weighTo = topShape.Get("skirtWeighAt");
                if (!weighTo.IsNull) WeighNoLower(mesh, topSkirt, robeFrom, SkirtTo(weighTo.Number));
                if (!Js2.Truthy(topShape.Get("unbelted")) && !Js2.Truthy(topShape.Get("beltOver")))
                    Loft(mesh, ShortsRings(0.1, 0.16, 1), sides, color: "belt", inflate: 1.16, capStart: false, capEnd: false, bones: Abdomen);
            }
            // :5600-5605 rags: this man's tear (outfits.js RAGS), cut from a coarse wrap (TOPS.rags.torn)
            // :5562-5598 a tailored coat's skirt (`cut.skirt`): hung from the pelvis and both thighs as any skirt, flared to its hem, open in front (an open
            // sheet round the rest of each ring, its fronts sloping apart down it), its hem lowered in front or behind or on one side (`tilt`), a vent up
            // the middle of the back (a seam's line, the cloth lapped). A belt of its cloth round the waist, its ends knotted on his left and hanging.
            void CoatSkirt(NotedPiece piece, double topLoose)
            {
                DressValue spec = cut["skirt"];
                if (Js2.Truthy(spec))
                {
                    double skirtTop = spec.Get("top").Number;
                    double hemAt = SkirtTo(spec.Get("hem").Number);
                    ArmourRings made = SkirtRings(hemAt, Count(lowDetail ? 4 : 8), spec.Get("flare").Number, skirtTop);
                    D3 up = D3.Normalize(D3.Sub(At(P.Neck), At(P.Pelvis)));
                    DressValue tilt = spec.Get("tilt");
                    foreach (ArmourRing ring in made)
                    {
                        // (`ring.fall` in loftbody.js: kept apart from a hung sleeve's bone, ArmourRing.Fall)
                        ring.Down = Math.Max(0, Math.Min(1, (skirtTop - ring.T) / (skirtTop - hemAt)));
                        ring.Hung = Math.Max(0, Math.Min(1, (-0.05 - ring.T) / (-0.05 - hemAt)));
                        // (aslant: each ring leant about its middle, the hem most, as an overskirt is hung)
                        if (Js2.Truthy(tilt))
                        {
                            double front = tilt[0].Number * Lg[BodyRecord.Thigh] * Math.Pow(ring.Down, 1.5), aside = -Hacs.Sim.SimSpace.Side * tilt[1].Number * Lg[BodyRecord.Thigh] * Math.Pow(ring.Down, 1.5);
                            ring.DepthAxis = D3.Normalize(D3.Sub(Scale(ring.DepthAxis, ring.Depth), Scale(up, front)));
                            ring.WidthAxis = D3.Normalize(D3.Sub(Scale(ring.WidthAxis, ring.Width), Scale(up, aside)));
                        }
                    }
                    double shut = spec.Get("open")[0].Number, wideOpen = spec.Get("open")[1].Number;
                    ArcFunc arc = null;
                    if (shut > 0 || wideOpen > 0)
                        arc = (ArmourRing ring, out double from, out double to) =>
                        {
                            double gap = shut + (wideOpen - shut) * Math.Pow(ring.Down, 1.3);
                            from = gap;
                            to = Math.PI * 2 - gap;
                        };
                    string skirtRole = Js2.Truthy(topLook.Get("block")) && !cut["block"].IsNull ? "block" : "top";
                    NotedPiece skirtPiece = NotedPiece(mesh, made, rings => Loft(mesh, rings, lowDetail ? sides : sides * 2, color: skirtRole, inflate: 1.16, capStart: false, capEnd: false, bones: (ring, front) => hanging3, arc: arc));
                    DressValue vent = spec.Get("vent");
                    if (Js2.Truthy(vent) && !lowDetail && !armoured)
                    {
                        double ventUp = InPiece(skirtPiece, RingAt(made, PlaceAt(made, skirtTop - (skirtTop - hemAt) * vent[1].Number)).Center)[0];
                        double topUp = InPiece(skirtPiece, made[0].Center)[0];
                        DecalOn(mesh, skirtPiece, StripLayout(new[] { topUp + 0.01, 0 }, new[] { ventUp, 0.0 }, 0.0025, 0.0005, 6), CollarLift[0], "seam", (ring, front) => hanging3, facing: -1);
                        DecalOn(mesh, skirtPiece, StripLayout(new[] { ventUp, -0.012 }, new[] { topUp + 0.01, -0.012 }, 0.003, 0.0008, 6), CollarLift[0], "seam", (ring, front) => hanging3, facing: -1);
                    }
                }
                DressValue belt = cut["belt"];
                if (Js2.Truthy(belt)) Loft(mesh, TrunkRings(belt[0].Number, belt[1].Number, 2), trunkSides, color: "top", inflate: topLoose + 0.04, capStart: false, capEnd: false, bones: Abdomen);
                if (Js2.Truthy(belt) && cut.Has("tails") && !lowDetail && !armoured)
                {
                    double beltUp = InPiece(piece, RingAt(piece.Rings, PlaceAt(piece.Rings, (belt[0].Number + belt[1].Number) / 2)).Center)[0];
                    double width = RingAt(piece.Rings, PlaceAt(piece.Rings, belt[0].Number)).Width;
                    foreach (var (off, along) in new[] { (0.28, 1.0), (0.4, 0.8) })
                        DecalOn(mesh, piece, StripLayout(new[] { beltUp, off * width }, new[] { beltUp - cut.N("tails") * along, (off + 0.08) * width }, (belt[1].Number - belt[0].Number) * 0.32, 0.002, 6), 0.012, "top", Abdomen);
                }
            }
            DressValue tornSpec = topShape.Get("torn");
            if (Js2.Truthy(tornSpec))
            {
                RagsPlain tear = dress.Tear;
                Hacs.Sim.Engine.Tables ragTables = dress.Tables ?? throw new InvalidOperationException("a torn shirt needs the Sim's tables (ArmourDress.Tables)");
                Loft(mesh, TrunkRings(topShape.Get("hem").Number, topShape.Get("neck").Number, (int)tornSpec.Get("rings").Number), (int)tornSpec.Get("sides").Number, color: "top",
                    inflate: Fitted(topShape.Get("loose").Number), capStart: false, capEnd: false, bones: Abdomen, holes: (u, angle) => Outfits.RagTorn(ragTables, tear, u, angle));
            }
            else if (Js2.Truthy(topShape))
            {
                // :5609-5617 (under a coat of the kit closed at the neck, the shirt ends behind at the coat's neck)
                double coatTop = double.NegativeInfinity;
                foreach (DressValue piece in ArmorPieces(kit, "trunk", "l")) coatTop = Math.Max(coatTop, piece[1].Number);
                double topNeck = NeckOf();
                HolesFunc behind = null;
                if (coatTop >= LOFT.Get("closedJoint").Get("top").Get("trunk").Number && coatTop < topNeck && !lowDetail) behind = (t, angle) => t > coatTop && PageMath.Cos(angle) < 0;
                // (:5612 a tailored coat's trunk ends at its own `body`: its skirt hangs on below, CoatSkirt)
                double topHem = cut != null ? cut.Body : topShape.Get("hem").Number;
                ArmourRings topRings = TrunkRings(topHem, topNeck, Count(Math.Max(4, Js.Round(14 * (topNeck - topHem)))));
                double topLoose = Fitted(topShape.Get("loose").Number);
                mesh.TopPiece = NotedPiece(mesh, topRings, rings => Loft(mesh, rings, trunkSides, paint: topPattern, inflate: topLoose, capStart: false, capEnd: false, bones: Abdomen, holes: behind));
                // (:5621-5624 a bertha: a deep band of lace round an off-the-shoulder neckline)
                DressValue berthaSpan = topShape.Get("bertha");
                if (Js2.Truthy(berthaSpan))
                {
                    ArmourRings bertha = TrunkRings(berthaSpan[0].Number, berthaSpan[1].Number, Count(3));
                    ArmourRing berthaTop = bertha[0];
                    Loft(mesh, bertha, trunkSides * (lowDetail ? 1 : 2), color: "trim", inflate: topLoose + 0.05, shape: (ring, angle) => 1 + 0.02 * (ring == berthaTop ? 1 : 0) * PageMath.Cos(angle * 24),
                        capStart: false, capEnd: false, bones: Abdomen, uv: LaceUv(bertha, topLoose + 0.05));
                }
                if (Js2.Truthy(topShape.Get("jabot"))) throw Unported("a top's jabot");
                // (:5627 a wrapped robe's collar bands and the under-robe in its opening, not under armour, where they are not seen)
                if (robeCollar && !lowDetail && !armoured && !LooseCloth.Of(topLook).Get("collar").IsObject) WrappedCollarOn(mesh, mesh.TopPiece, topShape.Get("collar"), neckR, "trim", "shirt", Abdomen);
                // (:5629 a martial-arts belt, about 4-5 cm wide round the jacket at the hips, lofted after it so it is held outside it)
                if (Js2.Truthy(topShape.Get("beltOver"))) Loft(mesh, ShortsRings(0.05, 0.15, 2), sides, color: "trim2", inflate: topLoose + 0.15, capStart: false, capEnd: false, bones: Abdomen);
                // (:5631-5639 over long hakama, their koshi-ita: a board in the cloth, one stiff body on the small of the back above the cords, laid over the
                // cords and the hakama's own top behind as well as the robe)
                if (longHakama && !skirted && !lowDetail && !armoured)
                {
                    NotedPiece topPiece = mesh.TopPiece;
                    DressValue cords = hakamaSpec.Get("cords"), board = hakamaSpec.Get("board");
                    double HeightOf(double t) => InPiece(topPiece, RingAt(topPiece.Rings, PlaceAt(topPiece.Rings, t)).Center)[0];
                    double boardFoot = HeightOf(cords[0].Number + 0.02), boardHead = HeightOf(board.Get("top").Number);
                    double footHalf = board.Get("foot").Number, headHalf = board.Get("head").Number;
                    mesh.Body = mesh.StiffBody("plate");
                    NotedPiece withWaist = topPiece.WithJoined(hakamaWaist);
                    DecalOn(mesh, withWaist, _ =>
                    {
                        var grid = new DecalTarget[4][];
                        for (int row = 0; row < 4; row++)
                        {
                            grid[row] = new DecalTarget[7];
                            for (int column = 0; column < 7; column++)
                                grid[row][column] = new[] { boardFoot + ((boardHead - boardFoot) * row) / 3, (column / 3.0 - 1) * (footHalf + ((headHalf - footHalf) * row) / 3) };
                        }
                        return grid;
                    }, board.Get("lift").Number, "kit", Abdomen, facing: -1, taut: true);
                    mesh.Body = 0;
                }
                // (:5642-5644 a tailored coat: its skirt, its belt, its front's faces (not under armour))
                if (cut != null) CoatSkirt(mesh.TopPiece, topLoose);
                if (cut != null && !lowDetail && !armoured)
                    TailoredOn(mesh, mesh.TopPiece, cut, topLook, neckR, Js2.Truthy(cut["skirt"]) ? cut["skirt"].Get("top").Number : double.NaN, Abdomen);
                // (:5645 a ribbed hem, not on a tailored coat)
                if (Js2.Truthy(topShape.Get("ribbed")) && cut == null) Loft(mesh, TrunkRings(topHem, topHem + 0.06, 1), trunkSides, color: "trim", inflate: topLoose + 0.012, capStart: false, capEnd: false, bones: Abdomen);
                if (Js2.Truthy(topLook.Get("kataginu"))) throw Unported("a kataginu");
            }
            // :5647-5673 body armour over the top: the plate's shell, its breastplate's front and borders
            mesh.Place = DressPlace.Armour;
            {
                DressValue shellOf = null;
                if (plate) shellOf = Js2.Number(0);
                else if (armorKind == "riot" || armorKind == "heavyRiot" || armorKind == "carrier")
                {
                    // (:5648 a modern kit's shell, [from, to, inflate]: a vest, a riot suit's, a carrier's front and back plates over its cloth)
                    double[] modern = armorKind == "riot" ? new[] { -0.05, 0.97, 1.25 } : armorKind == "heavyRiot" ? new[] { -0.08, 1.12, 1.3 } : new[] { 0.05, 0.9, 1.2 };
                    bool carrier = armorKind == "carrier";
                    Loft(mesh, TrunkRings(modern[0], modern[1], Count(12)), sides, paint: (ring, angle, index, step) => carrier && Math.Abs(PageMath.Sin(angle)) >= 0.75 ? "top" : "armor",
                        inflate: modern[2], capStart: false, capEnd: false, bones: Abdomen);
                }
                if (lamellar)
                {
                    // (the dō: [-0.1, 1.02, 1.2], its laced rows; with the maps the lacing's colour under the kozane's shell, the leather front
                    // panel where the bowstring would catch left open in it)
                    const double shellFrom = -0.1, shellTo = 1.02, shellInflate = 1.2;
                    bool panel = Js2.Truthy(armor.Get("panel")), trim = Js2.Truthy(armor.Get("trim"));
                    bool InPanel(double t, double angle) => panel && t > 0.3 && t < 0.86 && PageMath.Cos(angle) > 0.82;
                    ArmourRings shellRings = TrunkRings(shellFrom, shellTo, Count(15));
                    if (kozane)
                    {
                        Loft(mesh, shellRings, sides, paint: (ring, angle, index, step) => InPanel(ring.T, angle) ? "leather" : "lace", inflate: shellInflate, capStart: false, capEnd: false, bones: Abdomen);
                        LacedShell(mesh, shellRings, shellInflate, (row, rows) => trim && row == rows - 1 ? "gold" : "steel", Abdomen, sides + 6, "kozane", panel ? InPanel : (HolesFunc)null);
                    }
                    else
                        Loft(mesh, shellRings, sides, paint: (ring, angle, index, step) =>
                        {
                            if (InPanel(ring.T, angle)) return "leather";
                            if (trim && index % 5 == 0) return "gold";
                            return index % 3 == 2 ? "lace" : "steel";
                        }, inflate: shellInflate, capStart: false, capEnd: false, bones: Abdomen);
                }
                if (shellOf != null)
                {
                    const double shellFrom = -0.12, shellTo = 1.1, shellInflate = 1.17;
                    PaintFunc role = (ring, angle, index, step) =>
                    {
                        if (ring.T < breastplate[0]) return index % 2 != 0 ? "steel2" : "steel";
                        // (fluted: with the maps the flutes are the fluted tile's; without, every other step darker)
                        return Roped(ring, step) ?? (fluted && !mesh.SteelUv && step % 2 != 0 ? "steel2" : "steel");
                    };
                    ArmourRings shellRings = TrunkRings(shellFrom, shellTo, Count(12));
                    Loft(mesh, shellRings, sides, paint: role, inflate: shellInflate, capStart: false, capEnd: false, bones: Abdomen, shape: RidgedPlate);
                    // (a fluted harness's breastplate fluted as the rest: its patches wear the fluted tile)
                    mesh.PatchTile = fluted && mesh.SteelUv ? mesh.SteelTile : null;
                    if (!lowDetail && !Js2.Truthy(armor.Get("over"))) BreastplateOn(mesh, shellRings, shellInflate, RidgedPlate, breastplate, true, gothicPlate ? gothic : null, Abdomen);
                    mesh.PatchTile = null;
                    if (brassStrips) RopedBorders(mesh, shellRings, shellInflate, RidgedPlate, breastplate, Abdomen);
                }
            }
            // :5676-5694 the kit's trunk and skirt pieces (a field per pale drawn sharp, paleOn, except in a crowd)
            bool SharpPale(DressValue paint) => Js2.Truthy(paint.Get("heraldry")) && armor.Get("heraldry").AsString() == "pale" && !lowDetail;
            // (Unity: the kit's outermost trunk piece, which its straps are laid on)
            ArmourRings strapRings = null;
            double strapInflate = 0;
            double vested = 0;
            foreach (DressValue piece in ArmorPieces(kit, "trunk", "l"))
            {
                double from = piece[0].Number, to = piece[1].Number, inflate = piece[2].Number;
                DressValue paint = piece[3];
                // (Unity: a cloth vest tucked in under its sash over a robe ends there; its hem stood out below, between the sash and the skirt, and tore through both)
                DressValue sash = kit.Get("belt");
                if (paint.IsString && paint.Text == "cloth" && Js2.Truthy(topShape.Get("skirt")) && sash.IsArray && sash.Count > 0 && sash[0].IsNumber)
                {
                    from = Math.Max(from, sash[0].Number + 0.025);
                    // (and clear of the robe it is worn over, which came through it at the waist in teeth)
                    inflate = Math.Max(inflate, Math.Max(Js2.Num(topShape.Get("loose"), 1) + 0.045, Js2.Num(topShape.Get("skirtLoose"), 1) + 0.025));
                    vested = inflate;
                }
                bool sharpPale = SharpPale(paint);
                // (a boned piece is cut close and curved all the way up: LOFT.boned.rings times the rings)
                double bonedRings = Js2.Truthy(paint.Get("boning")) && !lowDetail ? LOFT.Get("boned").Get("rings").Number : 1;
                int count = Count(Math.Max(4, Js.Round(14 * bonedRings * (to - from))));
                // (Unity: a mail shirt with nothing over it hangs from the chest to the hips; it was drawn in at the waist like a knitted one)
                bool hangs = Js2.Truthy(paint.Get("mail"));
                if (hangs) foreach (DressValue over in ArmorPieces(kit, "trunk", "l")) hangs &= over[2].Number <= inflate;
                ArmourRings rings = hangs || Js2.Truthy(kit.Get("straight")) ? StraightRings(from, to, count) : TrunkRings(from, to, count);
                if (inflate >= strapInflate) { strapRings = rings; strapInflate = inflate; }
                // :5679-5687 (a kit's steel breastplate, rigidBreastplate, is ridged and its borders roped)
                bool ridgedPiece = Js2.Truthy(kit.Get("rigidBreastplate")) && paint.IsString && paint.Text == "steel";
                TablePiece(rings, inflate, sharpPale ? Js2.Text("cloth") : paint, inflate == vested ? (ring, front) => ring.T < 0.3 ? hanging : Abdomen(ring, front) : (BonesFunc)Abdomen, ridgedPiece ? RidgedPlate : (ShapeFunc)null, "trunk", PaintPieces.PieceMaterial(paint),
                    ridgedPiece ? (ring, angle, index, step) => Roped(ring, step) ?? "steel" : (PaintFunc)null);
                // (its ridged front wears the breastplate's own tile)
                mesh.PatchTile = ridgedPiece && mesh.SteelUv ? DetailMaps.ArmourTileOf(armorKind, "steel", "trunk") : null;
                if (ridgedPiece && !lowDetail) BreastplateOn(mesh, rings, inflate, RidgedPlate, breastplate, false, null, Abdomen);
                mesh.PatchTile = null;
                if (ridgedPiece && brassStrips) RopedBorders(mesh, rings, inflate, RidgedPlate, breastplate, Abdomen);
                // (:5688-5689 a field per pale drawn sharp down the middle; a device over it, the Templar's cross pattee)
                if (sharpPale) PaleOn(mesh, rings, inflate * 1.02, "cloth2", Abdomen);
                if (Js2.Truthy(paint.Get("heraldry")) && Js2.Truthy(armor.Get("charge")) && !lowDetail) ChargeOn(mesh, rings, armor.Get("charge").Get("kind").AsString(), inflate * 1.06, "charge", Abdomen);
            }
            foreach (DressValue piece in ArmorPieces(kit, "skirt", "l"))
            {
                double hemAt = piece[0].Number, flare = piece[1].Number, inflate = piece[2].Number;
                DressValue paint = piece[3];
                bool sharpPale = SharpPale(paint);
                ArmourRings rings = SkirtRings(SkirtTo(hemAt), Count(6), flare);
                TablePiece(rings, inflate, sharpPale ? Js2.Text("cloth") : paint, (ring, front) => hanging3, null, "skirt", PaintPieces.PieceMaterial(paint));
                if (sharpPale) PaleOn(mesh, rings, inflate * 1.02, "cloth2", (ring, front) => hanging3);
            }
            // :5695-5699 the kit's belt (round the waist on the shorts' rings, held out over what it gathers: tablePiece's `band`)
            foreach (DressValue piece in ArmorPieces(kit, "belt", "l"))
            {
                double from = piece[0].Number, to = piece[1].Number, inflate = piece[2].Number;
                // (a sash of cloth bound over a vest lies on it: at the belt's own distance it stood off his waist like a hoop)
                if (vested > 0 && piece[3].IsString) inflate = Math.Min(inflate, vested + 0.05);
                DressValue paint = piece[3];
                ArmourRings rings = ShortsRings(from, to, Count(3));
                // (and goes with his hips, not a thigh)
                TablePiece(rings, inflate, paint, vested > 0 ? (ring, front) => hanging : (BonesFunc)Abdomen, null, "belt", PaintPieces.PieceMaterial(paint));
                if (Js2.Truthy(paint.Get("plaques")) && !lowDetail) PlaquesOn(mesh, rings, inflate * 1.03, (int)paint.Get("plaques").Number, "gold", Abdomen);
            }
            // :5700-5705 straps across the trunk
            if (kit != null && Js2.Truthy(kit.Get("straps")) && !lowDetail)
            {
                // ([from t, from angle, to t, to angle, width rad, out, role])
                DressValue straps = kit.Get("straps");
                if (strapRings != null)
                {
                    // (Unity: laid on the trunk piece they cross, its own rings, StrapStand over it, so they ride it as it is fitted (ridePiece: the
                    // points of the piece last lofted on a ring) and bend with it; on rings of their own at the table's `out`, the sepoy's crossbelts
                    // lay up to 3 cm inside his coat in places and 2 cm or more off it in others, and showed at the flank in frills and a sliver)
                    for (int s = 0; s < straps.Count; s++)
                    {
                        DressValue strap = straps[s];
                        StripOn(mesh, strapRings, new[] { PlaceAt(strapRings, strap[0].Number), strap[1].Number }, new[] { PlaceAt(strapRings, strap[2].Number), strap[3].Number }, strap[4].Number, strapInflate + StrapStand, strap[6].Text, Abdomen);
                    }
                }
                else
                {
                    ArmourRings rings = TrunkRings(0, 1, 20);
                    for (int s = 0; s < straps.Count; s++)
                    {
                        DressValue strap = straps[s];
                        StripOn(mesh, rings, new[] { strap[0].Number * 20, strap[1].Number }, new[] { strap[2].Number * 20, strap[3].Number }, strap[4].Number, strap[5].Number, strap[6].Text, Abdomen);
                    }
                }
            }
            // :5706-5714 studs on the trunk ([t, angle, half-size rad, out, role]): buttons, bosses
            if (kit != null && Js2.Truthy(kit.Get("studs")) && !lowDetail)
            {
                ArmourRings rings = TrunkRings(0, 1, 20);
                DressValue studs = kit.Get("studs");
                for (int s = 0; s < studs.Count; s++)
                {
                    DressValue stud = studs[s];
                    double t = stud[0].Number, angle = stud[1].Number, size = stud[2].Number, out_ = stud[3].Number;
                    double place = t * 20;
                    double tall = size * 0.6;
                    AddPatch(mesh, rings, new[] { new[] { place - tall, angle - size, out_ }, new[] { place - tall, angle + size, out_ }, new[] { place + tall, angle + size, out_ }, new[] { place + tall, angle - size, out_ } }, stud[4].Text, Abdomen);
                }
            }
            // :5715-5729 round plates on the trunk ([t, angle, radius rad, out, role]): a mirror over the heart, a gilt rim round it
            if (kit != null && Js2.Truthy(kit.Get("mirrors")) && !lowDetail)
            {
                ArmourRings rings = TrunkRings(0, 1, 20);
                DressValue mirrors = kit.Get("mirrors");
                for (int m = 0; m < mirrors.Count; m++)
                {
                    DressValue mirror = mirrors[m];
                    double t = mirror[0].Number, angle = mirror[1].Number, radius = mirror[2].Number, out_ = mirror[3].Number;
                    double tall = radius * 9;
                    double[][] Disc(double scale, double lift)
                    {
                        var disc = new double[16][];
                        for (int side = 0; side < 16; side++)
                        {
                            double turn = (side / 16.0) * Math.PI * 2;
                            disc[side] = new[] { t * 20 + PageMath.Sin(turn) * tall * scale, angle + PageMath.Cos(turn) * radius * scale, out_ + lift };
                        }
                        return disc;
                    }
                    // (Unity's look, the owner's reference photos 12-19: the mirror raised as a low dome, not a flat disc, and where the entry names a
                    // sixth item, a role, set in a padded ring of it studded round with the coat's rivet heads)
                    string mirrorRing = mirror.Count > 5 && mirror[5].IsString ? mirror[5].Text : null;
                    if (mirrorRing != null)
                    {
                        AddPatch(mesh, rings, Disc(1.38, 0.004), mirrorRing, Abdomen);
                        for (int mStud = 0; mStud < 12; mStud++)
                        {
                            double mTurn = (mStud / 12.0) * Math.PI * 2, mSize = radius * 0.035, mTall = mSize * 9 * 0.6;
                            double mPlace = t * 20 + PageMath.Sin(mTurn) * tall * 1.25, mRound = angle + PageMath.Cos(mTurn) * radius * 1.25;
                            AddPatch(mesh, rings, new[] { new[] { mPlace - mTall, mRound - mSize, out_ + 0.012 }, new[] { mPlace - mTall, mRound + mSize, out_ + 0.012 }, new[] { mPlace + mTall, mRound + mSize, out_ + 0.012 }, new[] { mPlace + mTall, mRound - mSize, out_ + 0.012 } }, "steel", Abdomen);
                        }
                    }
                    AddPatch(mesh, rings, Disc(1.12, 0.008), "gold", Abdomen);
                    const int mirrorRows = 4;
                    var mirrorDome = new double[mirrorRows + 1][][];
                    for (int mRow = 0; mRow <= mirrorRows; mRow++)
                    {
                        double mShare = 1 - mRow / (double)mirrorRows;
                        double[][] mCircle = Disc(mShare, 0.016 + 0.05 * (1 - mShare * mShare));
                        mirrorDome[mRow] = new double[17][];
                        for (int mCol = 0; mCol <= 16; mCol++) mirrorDome[mRow][mCol] = mCircle[mCol % 16];
                    }
                    AddGrid(mesh, rings, mirrorDome, mirror[4].Text, Abdomen);
                }
            }
            // :5730-5749 rigid plates and domed discs on the trunk
            if (kit != null && Js2.Truthy(kit.Get("plates")) && !lowDetail)
            {
                // ([from t, to t, centre angle, half-width rad, out, role, rim]: curved with the trunk, standing proud of the mail they are set in, a rim round each)
                ArmourRings rings = TrunkRings(0, 1, 20);
                DressValue plates = kit.Get("plates");
                for (int k = 0; k < plates.Count; k++)
                {
                    DressValue pl = plates[k];
                    double from = pl[0].Number, to = pl[1].Number, angle = pl[2].Number, half = pl[3].Number, out_ = pl[4].Number;
                    DressValue rim = pl.Count > 6 ? pl[6] : DressValue.Null;
                    if (Js2.Truthy(rim)) AddGrid(mesh, rings, CurvedPlate(from * 20 - 0.25, to * 20 + 0.25, angle, half + 0.05, out_ - 0.01), rim.Text, Abdomen);
                    AddGrid(mesh, rings, CurvedPlate(from * 20, to * 20, angle, half, out_), pl[5].Text, Abdomen);
                }
            }
            if (kit != null && Js2.Truthy(kit.Get("discs")) && !lowDetail)
            {
                // ([t, angle, radius m, out, role, rim, dome m]: a krug's belly plate and its boss, a mirror over the breast)
                ArmourRings rings = TrunkRings(0, 1, 20);
                DressValue discs = kit.Get("discs");
                for (int k = 0; k < discs.Count; k++)
                {
                    DressValue d = discs[k];
                    double t = d[0].Number, angle = d[1].Number, radius = d[2].Number, out_ = d[3].Number, dome = d[6].Number;
                    AddGrid(mesh, rings, DomedDisc(rings, t * 20, angle, radius * 1.12, out_ - 0.005, dome * 0.6), d[5].Text, Abdomen);
                    AddGrid(mesh, rings, DomedDisc(rings, t * 20, angle, radius, out_, dome), d[4].Text, Abdomen);
                }
            }
            // :5750-5756 tassels down the skirt ([angle, how far down (thigh lengths below the waist), width rad, out, role])
            if (kit != null && Js2.Truthy(kit.Get("tassels")) && !lowDetail)
            {
                DressValue tassels = kit.Get("tassels");
                for (int s = 0; s < tassels.Count; s++)
                {
                    DressValue tassel = tassels[s];
                    double angle = tassel[0].Number, length = tassel[1].Number, width = tassel[2].Number, out_ = tassel[3].Number;
                    ArmourRings rings = SkirtRings(SkirtTo(length), 8, 0.3);
                    StripOn(mesh, rings, new[] { 8, angle }, new[] { 0, angle + 0.05 }, width, out_, tassel[4].Text, (ring, front) => hanging3);
                }
            }
            // :5757-5763 cloth worn over the armour (`armor.over`, a kind from the table: Joan's huque over her plate), over a ridged plate lying over the
            // ridge; marked `over` (on the base mesh laid outside the armour beneath it wherever it covers it, keepLayersInside)
            DressValue overKit = armor.Get("over").IsString ? ARMOR_KINDS.Get(armor.Get("over").Text) : DressValue.Null;
            if (Js2.Truthy(armor.Get("over")) && !Js2.Truthy(overKit)) throw new InvalidOperationException("no kind " + armor.Get("over").AsString() + " to wear over the armour");
            ArmourRings OverRings(ArmourRings rings)
            {
                rings.Over = true;
                return rings;
            }
            foreach (DressValue piece in ArmorPieces(Js2.Truthy(overKit) ? overKit : null, "trunk", "l"))
            {
                double from = piece[0].Number, to = piece[1].Number;
                TablePiece(OverRings(TrunkRings(from, to, Count(Math.Max(4, Js.Round(14 * (to - from)))))), piece[2].Number, piece[3], Abdomen, plate ? RidgedPlate : (ShapeFunc)null, null, PaintPieces.PieceMaterial(piece[3]));
            }
            foreach (DressValue piece in ArmorPieces(Js2.Truthy(overKit) ? overKit : null, "skirt", "l"))
                TablePiece(OverRings(SkirtRings(SkirtTo(piece[0].Number), Count(6), piece[1].Number)), piece[2].Number, piece[3], (ring, front) => hanging3, null, null, PaintPieces.PieceMaterial(piece[3]));
            // :5764-5765 the neck as the fit asks it (baseParts.neck; sculpted: its girth by the trunk's fat)
            double neckGirth = 1 + 3.4 * Math.Max(0, traits.Trunk.Fat - 0.03);
            mesh.BaseParts.Add(new SkinPartShape { Name = "neck", A = At(P.Neck), B = At(P.Head), Forward = forward, Depth = _ => neckR * neckGirth, Width = _ => neckR * 1.05 * neckGirth, Offset = _ => 0 });
            // :5773-5786 the collar up the neck: plate's gorget, a kit's collar
            DressValue kitCollar = kit != null ? kit.Get("collar") : DressValue.Null;
            bool hasCollar = Js2.Truthy(kitCollar);
            bool underCoat = hasCollar && !Js2.Truthy(kit.Get("trunk")) && !plate && !lamellar && Js2.Truthy(topShape) && !Js2.Truthy(topShape.Get("torn"))
                && topShape.Get("neck").Number >= LOFT.Get("closedJoint").Get("top").Get("trunk").Number;
            double collarFrom = plate ? -0.45 : underCoat ? LOFT.Get("collarUnder").Number : lamellar || hasCollar ? -0.15 : -0.6;
            double Flare(double t) => 1 + (lamellar || hasCollar ? 0 : (plate ? 0.7 : 0.9) * Math.Max(0, -t) / 0.6);
            if (plate || lamellar || hasCollar || armorKind == "heavyRiot")
            {
                ArmourRings collarRings = Tagged("neck", Along(At(P.Neck), At(P.Head), forward, Count(3), collarFrom, 0.55, t => neckR * 1.55 * Flare(t), t => neckR * 1.6 * Flare(t) * Flare(t)));
                // (a mail collar with the mail's maps)
                UvMaker mailMaps = kitCollar.AsString() == "mail" && detailMaps && !lowDetail ? ArmourDetail.MailUv(collarRings, 1) : null;
                Stiffen(mesh, collarRings, hasCollar ? StiffnessOf(kitCollar) : "plate");
                if (hasCollar) foreach (ArmourRing ring in collarRings) ring.Collar = true;
                PaintFunc collarPaint = hasCollar ? PaintFor(kitCollar, armor) : plate ? RolePaint("steel") : RolePaint("armor");
                Loft(mesh, collarRings, sides, paint: collarPaint, capStart: false, capEnd: false, uv: mailMaps);
                if (plate && brassStrips) GorgetBorder(mesh, collarRings);
            }
            // :5795-5816 a tailored coat's collar round the back of the neck over the shirt's collar band, open in front where its ends come down to the
            // lapels (TailoredOn). (`free`, as a hakama's leg: standing clear of the neck on its own rings, not fitted to the flesh.)
            if (cut != null && !armoured)
            {
                mesh.Place = DressPlace.Top;
                ArmourRings NeckRings(double from, double to, int count, Func<double, double> outOf)
                {
                    ArmourRings made = Tagged("neck", Along(At(P.Neck), At(P.Head), forward, count, from, to, u => neckR * neckGirth * outOf(u), u => neckR * 1.05 * neckGirth * outOf(u)));
                    foreach (ArmourRing ring in made) ring.Free = true;
                    return made;
                }
                if (!lowDetail) Loft(mesh, NeckRings(0.05, 0.3, 2, _ => 1.12), sides, color: "shirt", capStart: false, capEnd: false);
                double collarOpen = LOFT.Get("tailoringLapels").Get("collarOpen").Number;
                ArmourRings coatCollar = NeckRings(-0.4, 0.2, Count(3), u => 1.3 - 0.12 * Math.Max(0, u) / 0.2);
                UvMaker velvet = Js2.Truthy(topLook.Get("velvet")) && detailMaps && !lowDetail ? ArmourDetail.TileUv(coatCollar, 1, "velvet") : null;
                Loft(mesh, coatCollar, lowDetail ? sides : sides * 2, color: "collar", capStart: false, capEnd: false, uv: velvet,
                    arc: (ArmourRing ring, out double from, out double to) => { from = collarOpen; to = Math.PI * 2 - collarOpen; });
            }
            if (Js2.Truthy(topShape.Get("standCollar"))) throw Unported("a standing collar");
            // :5818-5826 a plate harness's pieces
            double harnessUnder = LOFT.Get("harness").Get("under").Number;
            // :5818 (`role` a role, plate ? 'steel' : 'armor' unless given, or `rows` a function of the ring: then stiff row by row)
            void ArmorPiece(ArmourRings rings, double inflate, string role = null, PaintFunc rows = null)
            {
                role = role ?? (plate ? "steel" : "armor");
                if (rows != null) Loft(mesh, Stiffen(mesh, rings, "rows"), sides, paint: rows, inflate: inflate, capStart: false, capEnd: false);
                else Loft(mesh, Stiffen(mesh, rings, StiffnessOf(Js2.Text(role))), sides, color: role, inflate: inflate, capStart: false, capEnd: false);
            }
            void HarnessPiece(ArmourRings rings, double inflate, double lames = 0)
            {
                ArmorPiece(rings, inflate);
                if (!plate || !mesh.SteelUv) return;
                HarnessEdgesOn(mesh, rings, inflate, sides);
                if (lames != 0) LamesOn(mesh, rings, inflate, lames, NoBones);
            }
            DressValue harness = LOFT.Get("harness"), harnessEdge = LOFT.Get("harnessEdge");
            bool gloved = body.Has(BodyRecord.Gloved);

            foreach (string side in new[] { "l", "r" })
            {
                bool left = side == "l";
                // :5830-5866 the arm's rings
                D3 shoulder = At(left ? P.LShoulder : P.RShoulder), elbow = At(left ? P.LElbow : P.RElbow), hand = At(left ? P.LHand : P.RHand);
                int upperSeg = left ? BodyRecord.LUpperArmSegment : BodyRecord.RUpperArmSegment;
                double upperR = body.SkinRadius(upperSeg) * 1;
                double foreR = body.SkinRadius(left ? BodyRecord.LForearmSegment : BodyRecord.RForearmSegment) * 1;
                double armBuild = body.Muscle(upperSeg) / (body.Muscle(upperSeg) + body.Fat(upperSeg));
                D3 armForward = frames[left ? Rig.LUpperArm : Rig.RUpperArm].X;
                Func<double, double> upperDepth = ArmourSculpt.RulesProfile(-0.22, upperR * 0.3, -0.14, upperR * 0.95, -0.06, upperR * 1.22, 0.15, upperR * 1.2, 0.5, upperR * (1 + 0.15 * armBuild), 0.9, upperR * 0.74, 1, upperR * 0.7);
                Func<double, double> upperWidth = ArmourSculpt.RulesProfile(-0.22, upperR * 0.3 * 1.02, -0.14, upperR * 0.95 * 1.02, -0.06, upperR * 1.25, 0.15, upperR * 1.15, 0.5, upperR * 0.92, 1, upperR * 0.72);
                double sleeveReach = Js2.Truthy(topShape) ? Js2.Num(topShape.Get("sleeve"), double.NaN) : double.NaN;
                var sleeveCover = new List<double[]>();
                if (sleeveReach != 0 && !double.IsNaN(sleeveReach)) sleeveCover.Add(new[] { -0.4, Math.Min(1.1, sleeveReach) });
                var foreCover = new List<double[]>();
                if (sleeveReach > 1) foreCover.Add(new[] { -0.1, sleeveReach - 1 });
                mesh.Covers[side + "Upper"] = sleeveCover;
                double wrist = gloved ? 0.74 : 0.98;
                Func<double, double> foreDepth = ArmourSculpt.RulesProfile(-0.04, upperR * 0.7, 0.2, foreR * 1.05, 0.74, foreR * 0.6, 0.98, foreR * 0.6);
                Func<double, double> foreWidth = ArmourSculpt.RulesProfile(-0.04, upperR * 0.72, 0.2, foreR * 1.18, 0.74, foreR * 0.68, 0.98, foreR * 0.7);
                ArmourRings ForearmRings(double from, double to, int rings) => Tagged(side + "Fore", Along(elbow, hand, armForward, rings, from, to, foreDepth, foreWidth));
                mesh.Covers[side + "Fore"] = foreCover;
                ArmourRings UpperArmRings(double from, double to, int rings) =>
                    Tagged(side + "Upper", Along(shoulder, elbow, armForward, rings, from, to, t => Math.Max(upperDepth(t), upperR * 0.9), t => Math.Max(upperWidth(t), upperR * 0.9)));
                // :5851-5852 the arm as the fit asks it (baseParts)
                mesh.BaseParts.Add(new SkinPartShape { Name = side + "Upper", A = shoulder, B = elbow, Forward = armForward, Depth = upperDepth, Width = upperWidth, Offset = _ => 0 });
                mesh.BaseParts.Add(RingProfiles(side + "Fore", t => Along(elbow, hand, armForward, 0, t, t, foreDepth, foreWidth, null, new[] { t })[0], elbow, hand, armForward));
                // :5867-5937 the top's sleeve
                mesh.Place = DressPlace.Top;
                // :5938-5972 a tailored sleeve's end (LOFT.tailoring): buttons on the cuff where the sleeve's seam runs out behind (`cuff`), a cuff turned back
                // and the shirt's frill out of it (`cuffs`, `ruffle`); a shell's seams over the elbow (`elbows`) and its cuff drawn in with a tab (`wrist`)
                void SleeveTailoring(ArmourRings foreSleeve, double sleeve, double sleeveLoose, PaintFunc forePattern)
                {
                    double end = sleeve - 1;
                    double foreLength = D3.Length(D3.Sub(hand, elbow));
                    double Share(double metres) => metres / foreLength;
                    double back = (left ? 1 : -1) * (Math.PI / 2 + LOFT.Get("tailoringLapels").Get("cuffTurn").Number);
                    void Button(ArmourRings rings, double t, double radius, double outAt, string buttonRole)
                    {
                        double place = PlaceAt(rings, t);
                        ArmourRing ring = RingAt(rings, place);
                        double spacing = Math.Abs(rings[1].T - rings[0].T) * foreLength;
                        var corners = new double[8][];
                        for (int step = 0; step < 8; step++)
                        {
                            double turn = (step / 8.0) * Math.PI * 2;
                            corners[step] = new[] { place + (radius / spacing) * PageMath.Sin(turn), back + (radius / (ring.Width * outAt)) * PageMath.Cos(turn), outAt + 0.012 };
                        }
                        AddPatch(mesh, rings, corners, buttonRole, NoBones);
                    }
                    if (cut.Has("cuffs"))
                    {
                        double cuffs = cut.N("cuffs");
                        ArmourRings cuff = ForearmRings(end - Share(cuffs), end + 0.005, 2);
                        Loft(mesh, cuff, sides, color: "top", inflate: sleeveLoose + 0.08, capStart: false, capEnd: false);
                        ArmourRings frill = ForearmRings(end - 0.01, end + Share(cut.N("ruffle")), 2);
                        ArmourRing frillEnd = frill[frill.Count - 1];
                        Loft(mesh, frill, sides * 2, color: "shirt", inflate: sleeveLoose, capStart: false, capEnd: false, shape: (ring, angle) => (ring == frillEnd ? 1.18 : 0.95) * (1 + 0.05 * PageMath.Cos(angle * 14)));
                        for (int index = 0; index < cut.N("cuff"); index++)
                            Button(cuff, end - Share(cuffs * (0.35 + 0.35 * index)), 0.007, sleeveLoose + 0.08, Js2.Truthy(topLook.Get("brass")) ? "gold" : "button");
                    }
                    else for (int index = 0; index < cut.N("cuff"); index++) Button(foreSleeve, end - Share(0.03 + 0.017 * index), 0.0055, sleeveLoose, "button");
                    if (cut.Has("elbows"))
                    {
                        DressValue elbows = cut["elbows"];
                        Loft(mesh, UpperArmRings(elbows[0].Number - 0.012, elbows[0].Number + 0.012, 1), sides, color: "seam", inflate: sleeveLoose + 0.015, capStart: false, capEnd: false);
                        Loft(mesh, ForearmRings(elbows[1].Number - 0.012, elbows[1].Number + 0.012, 1), sides, color: "seam", inflate: sleeveLoose + 0.015, capStart: false, capEnd: false);
                    }
                    if (cut.Has("wrist"))
                    {
                        ArmourRings cuff = ForearmRings(end - Share(0.07), end, 2);
                        Loft(mesh, cuff, sides, paint: forePattern, inflate: sleeveLoose + 0.04, capStart: false, capEnd: false);
                        double a = PlaceAt(cuff, end - Share(0.055)), b = PlaceAt(cuff, end - Share(0.02)), o = sleeveLoose + 0.06;
                        AddPatch(mesh, cuff, new[] { new[] { a, back - 0.35, o }, new[] { a, back + 0.35, o }, new[] { b, back + 0.35, o }, new[] { b, back - 0.35, o } }, "seam", NoBones);
                    }
                }
                // :5867-5974 a sleeve (sleeveOf): the under-robe's (`inner`, role 'shirt') under the top's
                void SleeveOf(DressValue worn, string role)
                {
                    if (!Js2.Truthy(worn.Get("sleeve"))) return;
                    bool own = role == "top";
                    double head = LOFT.Get("sleeveHead").Number;
                    double sleeve = worn.Get("sleeve").Number;
                    double sleeveLoose = tight && own ? Fitted(Js2.Num(worn.Get("sleeveLoose"), 1)) : worn.Get("sleeveLoose").Number;
                    if (plate) sleeveLoose = Math.Min(sleeveLoose, harnessUnder);
                    // (:5873-5876 a sleeve's pattern: a stripe down its outside, the flannel's checks, the aloha's print)
                    double outerSide = left ? 1 : -1;
                    PaintFunc sleevePattern = (ring, angle, index, step) => role;
                    if (own && Js2.Truthy(topLook.Get("stripe"))) sleevePattern = (ring, angle, index, step) => PageMath.Sin(angle) * outerSide > 0.85 ? "stripe" : "top";
                    if (own && topKind == "flannel" && (Js2.Truthy(topLook.Get("check")) || Js2.Truthy(topLook.Get("pattern")))) sleevePattern = (ring, angle, index, step) => ((index >> 1) + (step >> 1)) % 2 != 0 ? "pattern" : "top";
                    if (own && topKind == "aloha") sleevePattern = (ring, angle, index, step) => (index * 3 + step * 5) % 7 == 0 ? "pattern" : "top";
                    // (:5877-5881 a torn sleeve: a short coarse tube cut where this side's ends, one torn off at the shoulder)
                    DressValue tornSleeve = worn.Get("torn");
                    if (Js2.Truthy(tornSleeve))
                    {
                        Hacs.Sim.Engine.Tables ragTables = dress.Tables ?? throw new InvalidOperationException("a torn sleeve needs the Sim's tables (ArmourDress.Tables)");
                        Loft(mesh, UpperArmRings(head, sleeve, (int)tornSleeve.Get("sleeveRings").Number), (int)tornSleeve.Get("sleeveSides").Number, paint: sleevePattern, inflate: sleeveLoose,
                            capStart: false, capEnd: false, holes: (t, angle) => Outfits.RagSleeveTorn(ragTables, dress.Tear, side, t, angle));
                        return;
                    }
                    // (:5883-5908 a wide sleeve, `sleeveFlare`: close at the shoulder, widening down the arm to an open mouth that stands off the
                    // forearm and hangs; hung, `sleeveHang`, a flat bag below the arm, two layers of cloth close round it)
                    if (Js2.Truthy(worn.Get("sleeveFlare")))
                    {
                        double flareTo = worn.Get("sleeveFlare").Number;
                        bool drapedHang = own && !plate && !armoured && LooseCloth.Of(topLook).IsObject;
                        ArmourRings upper = UpperArmRings(drapedHang ? Math.Max(head, -0.1) : head, drapedHang ? 1.14 : 1.05, FoldRows(Count(6), drapedHang));
                        double elbowSize = Math.Max(upper[upper.Count - 1].Depth, upper[upper.Count - 1].Width);
                        double hang = Js2.Num(worn.Get("sleeveHang"), 0);
                        double mid = hang != 0 ? sleeveLoose : sleeveLoose * (1 + (flareTo - 1) * (1.35 / (sleeve + 0.3)));
                        double mouth = hang != 0 ? sleeveLoose : sleeveLoose * flareTo;
                        // (the bag drawn on twice the sides round, so its lobe below the arm is a rounded fold)
                        int round = hang != 0 && !lowDetail ? sides * 2 : sides;
                        ArmourRings bag = Bagged(Widened(upper, hang != 0 ? Math.Min(1.1, mid) : 1.1, mid), 0, hang);
                        DressValue hangFrom = worn.Get("sleeveHangFrom");
                        if (hang != 0 && Js2.Truthy(hangFrom))
                            foreach (ArmourRing ring in bag)
                            {
                                double share = Math.Max(0, Math.Min(1, (ring.T - hangFrom[0].Number) / (hangFrom[1].Number - hangFrom[0].Number)));
                                ring.Hang = hang * share * share * (3 - 2 * share);
                            }
                        ArmourRings fore = Bagged(Widened(ForearmRings(drapedHang ? -0.05 : 0.05, sleeve - 1, Count(4)), mid, mouth, hang != 0 ? 0 : elbowSize), hang, hang);
                        // (the bag falls to the low side of the arm, each part by its own bone's turn: fallOf)
                        if (hang != 0)
                        {
                            foreach (ArmourRing ring in bag) ring.Fall = left ? Rig.LUpperArm : Rig.RUpperArm;
                            foreach (ArmourRing ring in fore) ring.Fall = left ? Rig.LForearm : Rig.RForearm;
                        }
                        int corner = mesh.Indices.Count;
                        // (Unity: with a drape of its own its head lies down the shoulder's line, LooseCloth: as lofted the two stood up beside his neck like cushions)
                        if (drapedHang) OnLimb(bag, LooseCloth.UpperSleeve, left);
                        Loft(mesh, bag, round, paint: sleevePattern, shape: Flared, capStart: false, capEnd: false);
                        // (what is laid on the robe's trunk lies over the sleeve's head too: pieceFace)
                        if (own && mesh.TopPiece != null) mesh.TopPiece.Joined.Add(new[] { corner, mesh.Indices.Count });
                        Loft(mesh, fore, round, paint: sleevePattern, shape: Flared, capStart: false, capEnd: hang > 0);
                        return;
                    }
                    // (:5911-5921 a puffed sleeve, `puff`: gathered into the armhole, swelling to its fullest at `at` and gathered in again by `to`, the
                    // gathers folds round it, deepest where it is fullest; a short puff gathered into a band of the trim)
                    DressValue puff = worn.Get("puff");
                    if (Js2.Truthy(puff))
                    {
                        double puffOut = puff.Get("out").Number, fullest = puff.Get("at").Number, puffTo = puff.Get("to").Number, gathers = puff.Get("gathers").Number;
                        double Ease(double x)
                        {
                            double c = Math.Max(0, Math.Min(1, x));
                            return c * c * (3 - 2 * c);
                        }
                        double Swell(double t) => t <= fullest ? Ease((t + 0.3) / (fullest + 0.3)) : 1 - Ease((t - fullest) / (puffTo - fullest));
                        ArmourRings puffed = UpperArmRings(head, sleeve > 1 ? 1.05 : sleeve, Count(sleeve > 1 ? 12 : 6));
                        foreach (ArmourRing ring in puffed)
                        {
                            ring.Swell = Swell(ring.T);
                            ring.Flare = sleeveLoose * (1 + (puffOut - 1) * ring.Swell);
                        }
                        Loft(mesh, puffed, lowDetail ? sides : sides * 2, paint: sleevePattern, shape: (ring, angle) => ring.Flare * (1 + 0.04 * ring.Swell * PageMath.Cos(angle * gathers)), capStart: false, capEnd: false);
                        if (sleeve > 1) Loft(mesh, ForearmRings(-0.06, sleeve - 1, Count(5)), sides, paint: sleevePattern, inflate: sleeveLoose, capStart: false, capEnd: false);
                        else Loft(mesh, UpperArmRings(sleeve - 0.05, sleeve + 0.02, 1), sides, color: "trim", inflate: sleeveLoose + 0.03, capStart: false, capEnd: false);
                        return;
                    }
                    // (:5927-5929 a tailored coat's: its sleeve's head padded square, `cut.pads`; a shell's forearm in its lower panels' colour)
                    bool tailored = own && cut != null && !armoured;
                    ShapeFunc padded = tailored && cut.Has("pads") ? (ring, angle) => 1 + cut.N("pads") * Math.Exp(-Math.Pow((ring.T + 0.05) / 0.14, 2)) : (ShapeFunc)null;
                    PaintFunc forePattern = tailored && Js2.Truthy(topLook.Get("block")) && !cut["block"].IsNull ? (ring, angle, index, step) => "block" : sleevePattern;
                    // (Unity: under a Ming arm guard the sleeve is the guard's own, riveted to the lames, BuildBibo; the top's is not drawn at all, so
                    // neither a stub on the shoulder by the collar nor cloth between the rigid lames as the arm bends shows)
                    if (own && BiboOf(armor, kit) != null) return;
                    // (Unity: a sleeve with a drape of its own (LooseCloth) marked, on rings enough to carry its folds)
                    bool draped = own && LooseCloth.Of(topLook).IsObject;
                    // (under a guard laced on over it nothing of its folds is seen)
                    bool foldedFore = draped && LooseCloth.Of(topLook).Get("guard").IsNull;
                    Loft(mesh, OnLimb(UpperArmRings(plate ? LOFT.Get("pauldron").Get("from").Number + 0.06 : head, sleeve > 1 ? 1.05 : sleeve, FoldRows(Count(6), draped)), own && !plate && cut == null ? LooseCloth.UpperSleeve : 0, left), FoldSides(draped), paint: sleevePattern, inflate: sleeveLoose, capStart: false, capEnd: false, shape: padded);
                    if (sleeve > 1)
                    {
                        ArmourRings foreSleeve = OnLimb(ForearmRings(-0.06, sleeve - 1, FoldRows(Count(5), foldedFore)), own && !plate && cut == null ? LooseCloth.ForeSleeve : 0, left);
                        Loft(mesh, foreSleeve, FoldSides(foldedFore), paint: forePattern, inflate: sleeveLoose, capStart: false, capEnd: false);
                        // (:5938 a ribbed cuff; a suit's shirt cuff out of the sleeve)
                        if ((Js2.Truthy(worn.Get("ribbed")) && !tailored) || topKind == "suit")
                            Loft(mesh, ForearmRings(sleeve - 1.07, sleeve - 1, 1), sides, color: topKind == "suit" ? "shirt" : "trim", inflate: sleeveLoose + 0.04, capStart: false, capEnd: false);
                        if (tailored && !lowDetail) SleeveTailoring(foreSleeve, sleeve, sleeveLoose, forePattern);
                    }
                }
                if (Js2.Truthy(topShape.Get("inner"))) SleeveOf(TOPS.Get(topShape.Get("inner").Text), "shirt");
                SleeveOf(topShape, "top");
                // :5978 prajioud: a Muay Thai fighter's twisted cloth bands round each upper arm over the biceps
                if (Js2.Truthy(look.Get("prajioud")) && !Js2.Truthy(topShape.Get("sleeve"))) Loft(mesh, UpperArmRings(0.33, 0.45, 3), sides, color: "rope", inflate: 1.17, capStart: false, capEnd: false);
                // :5979-6030 the arm's armour
                mesh.Place = DressPlace.Armour;
                DressValue armKit = armor.Get("arms");
                void TableArms(DressValue table)
                {
                    foreach (DressValue piece in ArmorPieces(table, "upperArm", side))
                    {
                        double top = piece[0].Number, to = piece[1].Number, inflate = piece[2].Number;
                        DressValue paint = piece[3];
                        double from = !Js2.Truthy(paint.Get("board")) && StiffnessOf(paint) == null ? Math.Max(top, LOFT.Get("sleeveHead").Number) : top;
                        ArmourRings rings = UpperArmRings(from, to, Count(Math.Max(3, Js.Round(7 * (to - from)))));
                        if (!plate && !Js2.Truthy(paint.Get("board")) && StiffnessOf(paint) != "plate") OnLimb(rings, LooseCloth.OverSleeve, left);
                        if (Js2.Truthy(paint.Get("board"))) BoardOn(mesh, rings, left ? 1 : -1, inflate, paint, detailMaps && !lowDetail ? DetailMaps.ArmourTileOf(tileKind, PaintPieces.PieceMaterial(paint), "upperArm") : null);
                        else TablePiece(rings, inflate, paint, null, null, "upperArm", PaintPieces.PieceMaterial(paint));
                    }
                    foreach (DressValue piece in ArmorPieces(table, "forearm", side))
                    {
                        double from = piece[0].Number, to = piece[1].Number, inflate = piece[2].Number;
                        // (Unity: a guard laced on over a sleeve gathered at it begins below the elbow, the sleeve's fullness above it)
                        if (detail == null) from = Math.Max(from, Js2.Num(LooseCloth.Of(topLook).Get("guard"), from));
                        TablePiece(ForearmRings(from, to <= 0 ? wrist + to : to, Count(5)), inflate, piece[3], null, null, "forearm", PaintPieces.PieceMaterial(piece[3]));
                    }
                }
                // (the Ming arm guard, the dress's or the kit's `bibo`: Unity's own segmented lames in place of the kit's arm pieces, BuildBibo.cs)
                DressValue bibo = BiboOf(armor, kit);
                if (bibo != null)
                {
                    BiboShape biboShape = BiboShape.Of(bibo);
                    biboShape.Coarse = detail != null;
                    BiboOn(mesh, UpperArmRings(-0.06, 1.1, Count(12)), ForearmRings(-0.1, wrist + 0.02, Count(10)), UpperArmRings(-0.26, 0.3, Count(6)), left ? 1 : -1, wrist, biboShape, sides);
                    mesh.Covers[side + "Upper"].Add(new[] { -0.06, 1.1 });
                    mesh.Covers[side + "Fore"].Add(new[] { -0.1, wrist });
                }
                else if (Js2.Truthy(armKit)) TableArms(armKit);
                else if (lamellar)
                {
                    // :5996-5999 sode, the great laced shoulder boards hung beside the arm; kote, armoured cloth sleeves
                    BoardOn(mesh, UpperArmRings(-0.22, 0.72, Count(4)), left ? 1 : -1, 1.5, SodePaint, kozane ? "kozane" : null, Js2.Num(armor.Get("sode"), 1));
                    TablePiece(ForearmRings(detail == null ? Js2.Num(LooseCloth.Of(topLook).Get("guard"), -0.04) : -0.04, wrist - 0.04, Count(4)), 1.3, tables.Get("SPLINTED_SLEEVE"), null, null, "forearm", PaintPieces.PieceMaterial(tables.Get("SPLINTED_SLEEVE")));
                }
                else if (hoplomachus)
                {
                    // :6000-6005 the manica: a segmented guard down the sword arm only
                    if (!left)
                    {
                        ArmorPiece(UpperArmRings(-0.25, 1.02, Count(7)), 1.32, rows: (ring, angle, index, step) => index % 2 != 0 ? "lace" : "steel");
                        ArmorPiece(ForearmRings(-0.06, wrist - 0.02, Count(6)), 1.32, rows: (ring, angle, index, step) => index % 2 != 0 ? "lace" : "steel");
                    }
                }
                else if (kit != null) TableArms(kit);
                else if (Js2.Truthy(armor) && armorKind != "carrier")
                {
                    // (:6007-6009 a jousting harness: mail at the armpit under the pauldron, the pauldron in lames (LOFT.joust); its tassets longer, below)
                    bool joust = Js2.Truthy(armor.Get("joust"));
                    DressValue joustSpec = LOFT.Get("joust");
                    if (joust)
                    {
                        DressValue mailSpan = joustSpec.Get("mail");
                        Loft(mesh, UpperArmRings(mailSpan[0].Number, mailSpan[1].Number, Count(3)), sides, paint: PaintFor(tables.Get("MAIL"), armor), inflate: mailSpan[2].Number, capStart: false, capEnd: false);
                        double big = joustSpec.Get("pauldron").Number;
                        ArmourRings pauldron = UpperArmRings(-0.2, 0.38, Count(4));
                        if (plate) HarnessPiece(pauldron, big);
                        else ArmorPiece(pauldron, big);
                        if (!lowDetail) LamesOn(mesh, pauldron, big, joustSpec.Get("pauldronLames").Number, NoBones);
                        if (plate)
                        {
                            HarnessPiece(UpperArmRings(0.36, 1.0, Count(4)), harness.Get("limb").Number);
                            HarnessPiece(ForearmRings(-0.12, 0.12, Count(2)), harness.Get("cop").Number, harnessEdge.Get("copLames").Number);
                            HarnessPiece(ForearmRings(0.12, wrist - 0.06, Count(4)), harness.Get("limb").Number);
                        }
                        else ArmorPiece(ForearmRings(0.12, wrist - 0.06, Count(4)), 1.42);
                    }
                    else if (!plate)
                    {
                        // (:6008-6026 a modern kit's shoulder pad and forearm guard: {riot 1.6, heavyRiot 1.85}, another kind's at the loft's own 1)
                        double big = armorKind == "riot" ? 1.6 : armorKind == "heavyRiot" ? 1.85 : 1;
                        ArmorPiece(UpperArmRings(-0.2, 0.38, Count(3)), big);
                        ArmorPiece(ForearmRings(0.12, wrist - 0.06, Count(4)), 1.42);
                    }
                    else
                    {
                    DressValue spec = LOFT.Get("pauldron");
                    DressValue flare = spec.Get("flare");
                    ArmourRings cap = UpperArmRings(spec.Get("from").Number, spec.Get("to").Number, Count(6));
                    foreach (ArmourRing ring in cap)
                    {
                        int next = -1;
                        for (int i = 0; i < flare.Count; i++) if (flare[i][0].Number >= ring.T) { next = i; break; }
                        next = Math.Max(1, next);
                        double a = flare[next - 1][0].Number, lowFlare = flare[next - 1][1].Number;
                        DressValue upper = next < flare.Count ? flare[next] : throw Unported("a pauldron's flare past its table");
                        double b = upper[0].Number, highFlare = upper[1].Number;
                        ring.Flare = lowFlare + (highFlare - lowFlare) * Math.Max(0, Math.Min(1, (ring.T - a) / (b - a)));
                    }
                    Loft(mesh, Stiffen(mesh, cap, "plate"), sides, color: "steel", shape: (ring, angle) => ring.Flare, capEnd: false);
                    if (mesh.SteelUv) HarnessEdgesOn(mesh, new ArmourRings { cap[cap.Count - 2], cap[cap.Count - 1] }, flare[flare.Count - 1][1].Number, sides);
                    HarnessPiece(UpperArmRings(0.36, 1.0, Count(4)), harness.Get("limb").Number);
                    HarnessPiece(ForearmRings(-0.12, 0.12, Count(2)), harness.Get("cop").Number, harnessEdge.Get("copLames").Number);
                    HarnessPiece(ForearmRings(0.12, wrist - 0.06, Count(4)), harness.Get("limb").Number);
                    }
                }

                // :6033-6111 the leg
                D3 hip = At(left ? P.LHip : P.RHip), knee = At(left ? P.LKnee : P.RKnee), foot = At(left ? P.LFoot : P.RFoot);
                double thighR = body.SkinRadius(left ? BodyRecord.LThighSegment : BodyRecord.RThighSegment) * 1;
                double shankR = body.SkinRadius(left ? BodyRecord.LShankSegment : BodyRecord.RShankSegment) * 1;
                D3 legForward = frames[left ? Rig.LThigh : Rig.RThigh].X;
                Func<double, double> thighDepth = ArmourSculpt.RulesProfile(-0.14, thighR * 1.0, 0.1, thighR * 1.18, 0.5, thighR * 1.0, 0.92, thighR * 0.66, 1, shankR * 0.92);
                Func<double, double> thighWidth = ArmourSculpt.RulesProfile(-0.14, thighR * 1.0, 0.1, thighR * 1.1, 0.5, thighR * 0.95, 1, shankR * 0.9);
                Func<double, double> thighOffset = ArmourSculpt.RulesProfile(0, 0, 0.5, thighR * 0.08, 1, 0);
                ArmourRings ThighRings(double from, double to, int rings) => Tagged(side + "Thigh", Along(hip, knee, legForward, rings, from, to, thighDepth, thighWidth, thighOffset));
                // :6050 the thigh as the fit asks it (baseParts)
                mesh.BaseParts.Add(RingProfiles(side + "Thigh", t => Along(hip, knee, legForward, 0, t, t, thighDepth, thighWidth, thighOffset, new[] { t })[0], hip, knee, legForward));
                string bottomKind = bottom.Get("kind").AsString();
                double[] legReach;
                switch (bottomKind)
                {
                    case "hakama": legReach = longHakama ? new[] { 1.04, 0.9 } : new[] { 1.04, 0.3 }; break;
                    case "bloomers": legReach = new[] { 0.42, 0.0 }; break;
                    case "trunks": legReach = new[] { 0.42, 0.0 }; break;
                    case "longShorts": legReach = new[] { 0.62, 0.0 }; break;
                    case "splitShorts": legReach = new[] { 0.28, 0.0 }; break;
                    case "hikingShorts": legReach = new[] { 0.55, 0.0 }; break;
                    case "tights": legReach = new[] { 1.04, 0.92 }; break;
                    case "trackPants": legReach = new[] { 1.04, 0.9 }; break;
                    case "pants": legReach = new[] { 1.04, 0.9 }; break;
                    case "slacks": legReach = new[] { 1.04, 0.92 }; break;
                    case "jeans": legReach = new[] { 1.04, 0.9 }; break;
                    case "cargo": legReach = new[] { 1.04, 0.9 }; break;
                    case "joggers": legReach = new[] { 1.04, 0.9 }; break;
                    case "bunker": legReach = new[] { 1.04, 0.93 }; break;
                    case "ragTrousers":
                    {
                        RagsTrousers trousers = (dress.Tables ?? throw new InvalidOperationException("rag trousers need the Sim's tables (ArmourDress.Tables)")).Outfits.Rags.Trousers;
                        legReach = new[] { 1.04, trousers.Hem + trousers.Jag * 1.7 };
                        break;
                    }
                    default: legReach = new[] { 0.0, 0.0 }; break;
                }
                if (Js2.Truthy(bottom.Get("reach")) && legReach[1] == 0) legReach[0] = bottom.Get("reach").Number;
                mesh.Covers[side + "Thigh"] = legReach[0] > 0 ? new List<double[]> { new[] { -0.3, legReach[0] } } : new List<double[]>();
                double legLooseOf;
                if (bottom.Get("loose").IsNumber) legLooseOf = bottom.Get("loose").Number;
                else
                    switch (bottomKind)
                    {
                        case "hakama": legLooseOf = 1.3; break;
                        case "bloomers": legLooseOf = 1.32; break;
                        case "tights": legLooseOf = 1.03; break;
                        case "trackPants": legLooseOf = 1.14; break;
                        case "splitShorts": legLooseOf = 1.06; break;
                        case "trunks": legLooseOf = 1.08; break;
                        case "longShorts": legLooseOf = 1.1; break;
                        case "ragTrousers": legLooseOf = 1.24; break;
                        case "bunker": legLooseOf = 1.3; break;
                        default: legLooseOf = 1.12; break;
                    }
                double legLoose = Fitted(legLooseOf);
                bool drapedLeg = !longHakama && LooseCloth.Of(bottom).IsObject;
                double outer = left ? 1 : -1;
                bool stripe = Js2.Truthy(bottom.Get("stripe"));
                PaintFunc legPattern = (ring, angle, index, step) =>
                {
                    // (a pleat's fold lies in its neighbour's shade)
                    double pleat = PleatAt(ring, angle);
                    if ((double.IsNaN(pleat) ? 1 : pleat) < hakamaSpec.Get("shade").Number) return "trim2";
                    if (stripe && PageMath.Sin(angle) * outer > 0.9) return "trim2"; // (Unity: down the outside only; the page paints the inside too, and where the legs meet it showed as a white scrap in front)
                    if (bottomKind == "cargo" && ring.T > 0.35 && ring.T < 0.62 && PageMath.Sin(angle) * outer > 0.55) return "trim2";
                    return "kit";
                };
                if (Js2.Truthy(bottom.Get("under")) || Js2.Truthy(bottom.Get("vents"))) throw Unported("trousers' under-layer or vents");
                // (:6063-6069 a pressed crease down the front and back of the leg, LOFT.trousers, drawn on twice the sides so it is a line)
                bool creased = Js2.Truthy(bottom.Get("crease")) && !lowDetail;
                DressValue trousersSpec = LOFT.Get("trousers");
                double crease = trousersSpec.Get("crease").Number, creaseWide = trousersSpec.Get("creaseWide").Number;
                ShapeFunc creaseShape = (ring, angle) =>
                {
                    double off = Math.Abs(PageMath.Atan2(PageMath.Sin(angle), PageMath.Cos(angle)));
                    return 1 + crease * (Math.Exp(-Math.Pow(off / creaseWide, 2)) + Math.Exp(-Math.Pow((Math.PI - off) / creaseWide, 2)));
                };
                // (:6071 rags: a plain coarse tube down the thigh, LOFT.rags)
                DressValue ragLeg = bottomKind == "ragTrousers" ? LOFT.Get("rags") : null;
                // (:6073-6076 long hakama: a straight cut from the hip to the knee, LOFT.hakama, on twice the sides for its pleats, flat and clear of the leg)
                ArmourRings HakamaLeg(ArmourRings rings, double from, double to) =>
                    Flattened(Pleated(Widened(rings, from, to, thighR * 1.2), hakamaSpec.Get("pleats")[left ? 1 : 0].Number, hakamaSpec.Get("fold").Number, left ? -1 : 1), hakamaSpec.Get("flat").Number);
                int hakamaSides = lowDetail ? sides : sides * 2;
                mesh.Place = longHakama ? DressPlace.OverTop : DressPlace.Bottom;
                mesh.WideLegs |= longHakama && !skirted;
                if (longHakama && !skirted)
                    Loft(mesh, HakamaLeg(ThighRings(-0.05, 1.04, Count(9)), hakamaSpec.Get("hip").Number / 1.2, hakamaSpec.Get("knee").Number / 1.2), hakamaSides, paint: legPattern, shape: Flared, capStart: false, capEnd: false);
                // (Unity: under a robe that reaches the knee the trousers' thighs are drawn close to the leg (the robe stands off 1.12 at its closest, the Ming's):
                // a wide stance parts a close robe and the thigh shows between its halves, and left undrawn it showed bare where the page has dark trousers
                // (the Ming foot at Tumu, both sides at Pyongyang))
                // (final: and in the robe's own cloth: a deep stance carries the thigh out through the hung skirt, which does not follow it, and dark trousers
                // showed there in patches on a pale robe; in the robe's cloth it reads as the skirt lying over the thigh. The shins below the hem are the trousers'.)
                else if (legReach[0] > 0 && !skirted)
                {
                    bool underRobe = Js2.Num(topShape.Get("skirt"), 0) >= 1;
                    ArmourRings thighCloth = OnLimb(ThighRings(-0.05, legReach[0], ragLeg != null ? (int)ragLeg.Get("thigh").Number : FoldRows(Count(Math.Max(3, Js.Round(9 * legReach[0]))), drapedLeg)), longHakama ? 0 : LooseCloth.Thigh, left);
                    Loft(mesh, thighCloth, ragLeg != null ? (int)ragLeg.Get("sides").Number : creased || stripe && !lowDetail ? sides * 2 : FoldSides(drapedLeg), paint: underRobe ? topPattern : legPattern, inflate: underRobe ? Math.Min(legLoose, 1.05) : legLoose, capStart: false, capEnd: false, shape: creased ? creaseShape : null);
                }
                // :6091 hakama bloused out at the knee, where they are tied over the shin guards
                if (bottomKind == "hakama" && !skirted && !longHakama) Loft(mesh, ThighRings(0.72, 1.06, Count(3)), sides, color: "kit", inflate: 1.48, capStart: false, capEnd: false);
                // (:6082 under a fine gown, drawers of the skirt's own colour over the top of the thigh, where it stands out of a skirt snug over the hips)
                if (bottomKind == "gown" && Js2.Truthy(LOFT.Get("gowns").Get(bottom.Get("shape").AsString() ?? "crinoline").Get("sides")) && !lowDetail)
                    Loft(mesh, ThighRings(-0.05, 0.3, Count(3)), sides, color: "kit", inflate: 1.05, capStart: false, capEnd: false);
                if (bottomKind == "bloomers") throw Unported("bloomers");
                mesh.Place = DressPlace.Armour;
                if (lamellar) ArmorPiece(ThighRings(0.25, 0.85, Count(5)), 1.3, rows: (ring, angle, index, step) => index % 2 != 0 ? "lace" : "steel"); // :6094 haidate
                else if (hoplomachus) ArmorPiece(ThighRings(0.68, 1.05, Count(3)), 1.34, "steel"); // :6097 ocreae, high greaves up over the knee
                else if (kit != null)
                {
                    foreach (DressValue piece in ArmorPieces(kit, "thigh", side))
                    {
                        double from = piece[0].Number, to = piece[1].Number;
                        TablePiece(ThighRings(from, to, Count(Math.Max(2, Js.Round(8 * (to - from))))), piece[2].Number, piece[3], null, null, "thigh", PaintPieces.PieceMaterial(piece[3]));
                    }
                    foreach (DressValue piece in ArmorPieces(kit, "knee", side))
                        TablePiece(ThighRings(piece[0].Number, piece[1].Number, Count(2)), piece[2].Number, piece[3], null, null, "knee", PaintPieces.PieceMaterial(piece[3]));
                }
                else if (Js2.Truthy(armor))
                {
                    if (plate)
                    {
                        HarnessPiece(ThighRings(-0.05, 0.84, Count(5)), harness.Get("thigh").Number);
                        DressValue tasset = LOFT.Get("tasset");
                        // (a jousting harness's tassets longer, in more lames: LOFT.joust)
                        bool joust = Js2.Truthy(armor.Get("joust"));
                        DressValue joustSpec = LOFT.Get("joust");
                        if (!Js2.Truthy(armor.Get("over")))
                            TassetOn(mesh, ThighRings(tasset.Get("from").Number, joust ? joustSpec.Get("tassetTo").Number : tasset.Get("to").Number, Count(joust ? 6 : 4)), left ? 1 : -1,
                                joust ? joustSpec.Get("tassetLames").Number : tasset.Get("lames").Number);
                    }
                    // (a heavy riot suit's thigh guard; a modern kit's knee pad)
                    if (armorKind == "heavyRiot") ArmorPiece(ThighRings(0.05, 0.7, Count(3)), 1.35);
                    if (plate) HarnessPiece(ThighRings(0.82, 1.05, Count(2)), harness.Get("cop").Number, harnessEdge.Get("copLames").Number);
                    else ArmorPiece(ThighRings(0.82, 1.05, Count(2)), 1.45, "pad");
                }

                // :6114-6154 the shin
                mesh.Place = DressPlace.Bottom;
                D3 shinForward = frames[left ? Rig.LShin : Rig.RShin].X;
                Func<double, double> shinDepth = ArmourSculpt.RulesProfile(-0.12, shankR * 0.6, 0, shankR * 0.92, 0.28, shankR * 1.1, 0.7, shankR * 0.7, 0.97, shankR * 0.5);
                Func<double, double> shinWidth = ArmourSculpt.RulesProfile(-0.12, shankR * 0.6, 0, shankR * 0.9, 0.28, shankR * 0.98, 0.97, shankR * 0.52);
                Func<double, double> shinOffset = ArmourSculpt.RulesProfile(0, 0, 0.28, -shankR * 0.18, 0.7, -shankR * 0.05, 1, 0);
                ArmourRings ShinRings(double from, double to, int rings) => Tagged(side + "Shin", Along(knee, foot, shinForward, rings, from, to, shinDepth, shinWidth, shinOffset));
                // :6118 the shin as the fit asks it (baseParts)
                mesh.BaseParts.Add(RingProfiles(side + "Shin", t => Along(knee, foot, shinForward, 0, t, t, shinDepth, shinWidth, shinOffset, new[] { t })[0], knee, foot, shinForward));
                mesh.Covers[side + "Shin"] = legReach[1] > 0 ? new List<double[]> { new[] { -0.3, legReach[1] } } : new List<double[]>();
                if (legReach[1] > 0 && !skirted && !plate)
                {
                    bool gathered = bottomKind == "joggers" || bottomKind == "trackPants";
                    if (Js2.Truthy(bottom.Get("flare")) || Js2.Truthy(bottom.Get("break"))) throw Unported("trousers flared or broken");
                    double reachTo = legReach[1];
                    ArmourRings straight = Along(knee, foot, shinForward, ragLeg != null ? (int)ragLeg.Get("shin").Number : Count(8), longHakama ? -0.1 : -0.14, reachTo, u => shankR * 1.12 * 1, u => shankR * 1.1 * 1);
                    double trouserInflate = bottomKind == "tights" ? 1.0 : gathered ? 1.12 : ragLeg != null ? ragLeg.Get("shinLoose").Number : bottomKind == "bunker" ? 1.32 : 1.22;
                    // (:6126 breeches cut off ragged below the knee, outfits.js RAGS: whole quads gone at the hem)
                    HolesFunc ragged = null;
                    if (ragLeg != null)
                    {
                        Hacs.Sim.Engine.Tables ragTables = dress.Tables;
                        ragged = (t, angle) => Outfits.RagHemTorn(ragTables, dress.Tear, side, t, angle);
                    }
                    // (on skirt bones: what of the trousers' lower leg a robe hangs over is in the robe's cloth, as the thigh is: its top reaches up over the knee,
                    // which a raised thigh brings out through the skirt)
                    double robeTo = LoftSkirts.On ? (Js2.Num(topShape.Get("skirt"), 0) - 1) * Lg[BodyRecord.Thigh] / Lg[BodyRecord.Shank] - LoftSkirts.Spec.HemShows : double.NegativeInfinity;
                    PaintFunc shinPattern = (ring, angle, index, step) => ring.T < robeTo ? "top" : legPattern(ring, angle, index, step);
                    if (!longHakama) OnLimb(straight, LooseCloth.Shin, left);
                    // (long hakama: on from the knee's breadth, a hair inside it, to the hem)
                    if (longHakama)
                        Loft(mesh, Tagged(side + "Shin", HakamaLeg(straight, (hakamaSpec.Get("knee").Number / 1.2) * 0.985, hakamaSpec.Get("hem").Number / 1.2)), hakamaSides, paint: legPattern, shape: Flared, capStart: false, capEnd: false);
                    else Loft(mesh, Tagged(side + "Shin", straight), ragLeg != null ? (int)ragLeg.Get("sides").Number : creased ? sides * 2 : FoldSides(drapedLeg), paint: shinPattern, inflate: trouserInflate, capStart: false, capEnd: false, holes: ragged, shape: creased ? creaseShape : null);
                    // (:6140 joggers and track pants gathered into a cuff)
                    if (gathered) Loft(mesh, ShinRings(legReach[1] - 0.08, legReach[1], 1), sides, color: "trim2", inflate: 1.15, capStart: false, capEnd: false);
                }
                // :6142 suneate: splinted shin guards
                mesh.Place = DressPlace.Armour;
                if (lamellar) TablePiece(ShinRings(0.04, 0.86, Count(5)), 1.3, tables.Get("SPLINTED_SHIN"), null, null, "shin", PaintPieces.PieceMaterial(tables.Get("SPLINTED_SHIN")));
                else if (hoplomachus) ArmorPiece(ShinRings(-0.14, 0.9, Count(6)), 1.32, rows: (ring, angle, index, step) => index == 0 ? "gold" : "steel");
                else if (kit != null)
                {
                    foreach (DressValue piece in ArmorPieces(kit, "shin", side))
                    {
                        double from = piece[0].Number, to = piece[1].Number;
                        TablePiece(ShinRings(from, to, Count(Math.Max(2, Js.Round(7 * (to - from))))), piece[2].Number, piece[3], null, null, "shin", PaintPieces.PieceMaterial(piece[3]));
                    }
                }
                else if (Js2.Truthy(armor))
                {
                    if (plate) HarnessPiece(ShinRings(-0.12, 0.12, Count(2)), harness.Get("cop").Number);
                    else ArmorPiece(ShinRings(-0.12, 0.12, Count(2)), 1.45, "pad");
                    if (plate) HarnessPiece(ShinRings(0.1, 0.95, Count(4)), harness.Get("limb").Number);
                    else if (armorKind != "carrier") ArmorPiece(ShinRings(0.1, 0.8, Count(4)), 1.35);
                }
                // :6156-6170 boot shafts up the shin
                mesh.Place = DressPlace.Bottom;
                DressValue feet = female && Js2.Truthy(look.Get("femaleFeet")) ? look.Get("femaleFeet") : Js2.Truthy(look.Get("feet")) ? look.Get("feet") : DressValue.Null;
                bool high = Js2.Truthy(feet.Get("high"));
                double[] shaft = null;
                bool shaftOver = false;
                switch (feet.Get("kind").AsString())
                {
                    case "boxingBoot": shaft = new[] { high ? 0.45 : 0.62, 1.2 }; break;
                    case "hikingBoot": shaft = new[] { 0.74, 1.36 }; break;
                    case "compactBoot": shaft = new[] { 0.76, 1.3 }; break;
                    case "tacticalBoot": shaft = new[] { 0.66, 1.36 }; break;
                    case "heelAnkleBoot": shaft = new[] { high ? 0.5 : 0.74, 1.2 }; break;
                    case "jinBoot": shaft = new[] { 0.3, 1.28 }; break;
                    case "ridingBoot": shaft = new[] { 0.04, 1.3 }; shaftOver = true; break;
                    case "turnshoe": shaft = new[] { 0.84, 1.16 }; break;
                    case "clothBoot": shaft = new[] { 0.38, 1.26 }; shaftOver = true; break;
                    case "lamellarBoot": shaft = new[] { 0.38, 1.26 }; shaftOver = true; break;
                    case "feltBoot": shaft = new[] { 0.3, 1.34 }; shaftOver = true; break;
                    case "ottomanBoot": shaft = new[] { 0.08, 1.24 }; shaftOver = true; break;
                    case "lugBoot": shaft = new[] { 0.5, 1.3 }; break;
                }
                if (shaft != null && !plate)
                {
                    // (A rider's boot, `over`, pulled on over the trousers: its shaft as straight and full as they are, untagged.)
                    ArmourRings shaftRings = shaftOver
                        ? Along(knee, foot, shinForward, Count(4), shaft[0], 0.98, t => shankR * (1.14 - 0.03 * t), t => shankR * (1.12 - 0.03 * t))
                        : ShinRings(shaft[0], 0.98, Count(3));
                    Loft(mesh, shaftRings, sides, color: "boot", inflate: shaft[1], capStart: false, capEnd: false);
                }
                // :6168-6170 a sock's top round the calf; a Muay Thai fighter's ankle supports
                if (Js2.Truthy(feet.Get("socks"))) Loft(mesh, ShinRings(0.66, 0.75, 1), sides, color: "sock", inflate: 1.28, capStart: false, capEnd: false);
                if (Js2.Truthy(feet.Get("ankles"))) Loft(mesh, ShinRings(0.82, 0.99, Count(3)), sides, color: "sock", inflate: 1.12, capStart: false, capEnd: false);
            }
            return mesh;
        }

        /// <summary>laceUv (:5175): the lace's tile over a run where the detail maps are drawn (not in a crowd), else none.</summary>
        private static UvMaker LaceUv(ArmourRings rings, double inflate) => Js2.Truthy(LoftData.Shared.Tables.Get("DETAIL_MAPS").Get("on")) ? ArmourDetail.TileUv(rings, inflate, "lace") : null;

        /// <summary>(Unity) How much a gown's fullness (its depth's flare) takes from its swing: the share it swings is 1 / (1 + this x the flare).</summary>
        internal const double GownSwayFullness = 0.5;

        /// <summary>
        /// A gown's skirt (:5471-5550, LOFT.gowns): belled out from the waist (from the corset's foot over one), its folds deepening to the hem; the hem's
        /// band (a braid, or a pleated flounce) and an overskirt hung aslant over it with lace at its edge, where it is drawn fine (`sides`).
        /// </summary>
        private static void GownOn(ArmourMesh mesh, DressValue gown, bool corseted, Func<double, double> bodyDepth, Func<double, double> bodyWidth, Func<double, double> unbulgedDepth,
            Func<double, double> unbulgedLean, Func<double, double> skirtTo, D3 pelvis, D3 neck, D3 forward, double thigh, int sides, Func<double, int> count, BonesFunc hanging, bool maps)
        {
            double waistDepth = bodyDepth(-0.12);
            double gownTop = corseted ? 0.01 : 0.2;
            double G(string key, double or) => Js2.Num(gown.Get(key), or);
            bool balloon = Js2.Truthy(gown.Get("balloon"));
            double tiers = G("tiers", 0), bell = G("bell", 0.5), bustleOf = G("bustle", 0), hips = G("hips", 0);
            double depthFlare = gown.Get("depthFlare").Number, flare = gown.Get("flare").Number, gownHem = gown.Get("hem").Number;
            bool hasSides = Js2.Truthy(gown.Get("sides"));
            // (Unity: a full skirt swings less the fuller it is, its weight of cloth and petticoats held out round her: a share 1 / (1 + GownSwayFullness
            // times its depth's flare). Swung whole, the ball gown blew out to one side like a cape and its overskirt crossed the lace under its hem.)
            double gownSwing = 1 / (1 + GownSwayFullness * depthFlare);
            ArmourRings GownRings(double hem, double fuller, int rings, double[] stops, out Func<double, double> linear)
            {
                double hemAt = skirtTo(hem);
                double fullAt = skirtTo(gownHem);
                Func<double, double> lin = u => Math.Max(0, (-0.12 - u) / (-0.12 - fullAt));
                linear = lin;
                double Down(double u)
                {
                    double d = lin(u);
                    if (balloon) return PageMath.Sin(Math.Min(1, d) * Math.PI * 0.82) * 0.9;
                    if (tiers != 0) return Math.Sqrt(d) * 0.7 + 0.3 * ((d * tiers) % 1);
                    return JsMath.Pow(d, bell);
                }
                double Fullness(double u) => 1 + (fuller - 1) * Math.Min(1, Math.Max(0, (-0.12 - u) / (-0.12 - hemAt)) * 2);
                double Bustle(double u) => u >= -0.12 ? 0 : bustleOf * waistDepth * Math.Exp(-JsMath.Pow((JsMath.Pow(Down(u), 2) - 0.16) / 0.2, 2)) * (hasSides ? Math.Min(1, lin(u) * 6) : 1);
                ArmourRings made = Along(pelvis, neck, forward, rings, hemAt, gownTop,
                    u => ((u >= -0.12 ? unbulgedDepth(u) : waistDepth * (1 + depthFlare * Down(u))) + Bustle(u)) * Fullness(u),
                    u => u >= -0.12 ? bodyWidth(u) : bodyWidth(-0.12) * (1 + hips * Math.Min(1, 3 * Down(u)) + flare * Down(u)) * Fullness(u),
                    u => unbulgedLean(Math.Max(u, -0.12)) - Bustle(u), stops);
                foreach (ArmourRing ring in made) { ring.Down = Math.Max(0, (-0.12 - ring.T) / (-0.12 - hemAt)); ring.Swing = gownSwing; }
                return made;
            }
            DressValue snug = LoftTable.Get("gownSnug");
            double snugBand = snug[0].Number, snugHips = snug[1].Number, snugBy = snug[2].Number;
            ShapeFunc Fluted(DressValue flutes, double sweep = 0)
            {
                double folds = Js2.Truthy(flutes) ? flutes[0].Number : 0, deep = Js2.Truthy(flutes) ? flutes[1].Number : 0;
                return (ring, angle) =>
                {
                    double turn = angle + sweep * ring.Down;
                    double held = ring.T >= -0.12 ? snugHips + (snugBand - snugHips) * Math.Min(1, (ring.T + 0.12) / (gownTop + 0.12)) : snugHips + (1 - snugHips) * Math.Min(1, ring.Down / snugBy);
                    return held * (1 + deep * JsMath.Pow(ring.Down, 1.3) * (PageMath.Cos(turn * folds) + 0.45 * PageMath.Cos(turn * (folds - 3) + 1.3)));
                };
            }
            bool fine = maps && hasSides;
            int gownSides = fine ? (int)gown.Get("sides").Number : sides;
            double hemBand = G("hemBand", 0);
            double hemAt0 = skirtTo(gownHem), bandAt = skirtTo(gownHem - hemBand);
            double[] stops = null;
            if (fine)
            {
                int ringsOf = (int)gown.Get("rings").Number;
                var list = new List<double>();
                for (int index = 0; index <= ringsOf; index++)
                {
                    double t = hemAt0 + ((gownTop - hemAt0) * index) / ringsOf;
                    if (hemBand == 0 || t > bandAt + 0.01 || t == hemAt0) list.Add(t);
                }
                if (hemBand != 0) { list.Add((hemAt0 + bandAt) / 2); list.Add(bandAt); }
                var unique = new List<double>();
                foreach (double t in list) if (!unique.Contains(t)) unique.Add(t);
                unique.Sort();
                stops = unique.ToArray();
            }
            ArmourRings rings = GownRings(gownHem, 1, fine ? 0 : count(9), stops, out Func<double, double> linear);
            // (gathered cloth: darker folds every few steps; tiers, a darker hem to each ruffle)
            // (Unity: `apron`, a linen apron painted down the front of a plain petticoat, to a hand above its hem: how far round, by the cosine)
            double apron = G("apron", 0);
            PaintFunc gathered = (ring, angle, index, step) =>
            {
                if (apron > 0 && ring.Down < 0.88 && PageMath.Cos(angle) > apron) return "trim2";
                if (tiers != 0 && (linear(ring.T) * tiers) % 1 > 0.82) return "trim2";
                return (balloon || tiers != 0) && step % 3 == 0 ? "trim2" : "kit";
            };
            DressValue flutesOf = gown.Get("flutes");
            Loft(mesh, rings, gownSides, paint: gathered, inflate: 1.2, capStart: false, capEnd: false, bones: hanging, shape: fine ? Fluted(flutesOf) : null);
            // (the hem's band: a braid sewn round it, or a flounce pleated on, standing a little off the skirt)
            DressValue flounce = gown.Get("flounce");
            if (hemBand != 0 && fine)
            {
                var band = new ArmourRings();
                foreach (ArmourRing ring in rings) if (ring.T <= bandAt + 1e-9) band.Add(ring.Copy());
                ShapeFunc folds = Fluted(flutesOf);
                double Into(ArmourRing ring) => Math.Max(0, 1 - (1 - ring.Down) / (hemBand / gownHem));
                ShapeFunc pleats = Js2.Truthy(flounce)
                    ? (ring, angle) => folds(ring, angle) * (1 + flounce[1].Number * Into(ring) * Math.Abs(PageMath.Sin((angle * flounce[0].Number) / 2)))
                    : folds;
                Loft(mesh, band, gownSides * (Js2.Truthy(flounce) ? 2 : 1), color: "trim2", inflate: 1.2 + (Js2.Truthy(flounce) ? 0.03 : 0.012), capStart: false, capEnd: false, bones: hanging, shape: pleats);
            }
            // (an overskirt, `over`: draped over the skirt, hung aslant, its folds swept round, its hem edged with lace)
            DressValue over = gown.Get("over");
            if (Js2.Truthy(over) && fine)
            {
                double overHem = over.Get("hem").Number, fuller = over.Get("fuller").Number, lace = over.Get("lace").Number;
                ArmourRings made = GownRings(overHem, fuller, (int)gown.Get("rings").Number, null, out _);
                D3 up = D3.Normalize(Sub(neck, pelvis));
                double tiltFront = over.Get("tilt")[0].Number, tiltSide = over.Get("tilt")[1].Number;
                foreach (ArmourRing ring in made)
                {
                    double front = tiltFront * thigh * JsMath.Pow(ring.Down, 1.5), side = -Hacs.Sim.SimSpace.Side * tiltSide * thigh * JsMath.Pow(ring.Down, 1.5);
                    ring.DepthAxis = D3.Normalize(Sub(Scale(ring.DepthAxis, ring.Depth), Scale(up, front)));
                    ring.WidthAxis = D3.Normalize(Sub(Scale(ring.WidthAxis, ring.Width), Scale(up, side)));
                }
                ShapeFunc drape = Fluted(over.Get("flutes"), Js2.Num(over.Get("sweep"), 0));
                Loft(mesh, new ArmourRings(made.GetRange(1, made.Count - 1)), gownSides, color: "kit", inflate: 1.22, capStart: false, capEnd: false, bones: hanging, shape: drape);
                // (the lace: from the cloth's edge down, its own edge scalloped)
                ArmourRings edge = GownRings(overHem + lace, fuller, 0, new[] { skirtTo(overHem + lace), made[1].T }, out _);
                ArmourRing m1 = made[1];
                edge[0].Down = edge[1].Down = 1;
                for (int index = 0; index < 2; index++)
                {
                    ArmourRing ring = edge[index];
                    ring.DepthAxis = m1.DepthAxis;
                    ring.WidthAxis = m1.WidthAxis;
                    ring.Center = index == 0 ? Add(m1.Center, Scale(up, -lace * thigh)) : m1.Center;
                    ring.Depth = index == 0 ? m1.Depth * 1.03 : m1.Depth;
                    ring.Width = index == 0 ? m1.Width * 1.03 : m1.Width;
                }
                ArmourRing edgeFoot = edge[0];
                Loft(mesh, edge, gownSides, color: "trim2", inflate: 1.225, capStart: false, capEnd: false, bones: hanging,
                    shape: (ring, angle) => drape(ring, angle) * (ring == edgeFoot ? 1 + 0.012 * PageMath.Cos(angle * 40) : 1), uv: LaceUv(edge, 1.2));
            }
        }

        /// <summary>buskOn (:2311): a corset's busk, `paint.busk` clasps up its front, each a loop plate tapering to an eye over its stud, a rivet at its end.</summary>
        private static void BuskOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones)
        {
            DressValue spec = LoftTable.Get("busk");
            RingMeasure measure = ArmourDetail.MeasureRings(rings, inflate);
            double[] along = measure.Along;
            double length = measure.Length;
            double Places(double metres)
            {
                int found = -1;
                for (int i = 0; i < along.Length; i++) if (along[i] >= metres) { found = i; break; }
                int index = Math.Max(1, found);
                double gap = along[index] - along[index - 1];
                return index - 1 + (metres - along[index - 1]) / (gap == 0 || double.IsNaN(gap) ? 1 : gap);
            }
            int clasps = (int)paint.Get("busk").Number;
            double span0 = spec.Get("span")[0].Number, span1 = spec.Get("span")[1].Number;
            double longLoop = spec.Get("loop")[0].Number, tall = spec.Get("loop")[1].Number, lift = spec.Get("lift").Number, rivet = spec.Get("rivet").Number, stud = spec.Get("stud").Number;
            for (int clasp = 0; clasp < clasps; clasp++)
            {
                double up = length * (span0 + ((span1 - span0) * clasp) / Math.Max(1, clasps - 1));
                double centre = Places(up);
                ArmourRing ring = RingAt(rings, centre);
                int lowIndex = (int)Math.Floor(centre);
                double spacing = along[Math.Min(rings.Count - 1, lowIndex + 1)] - along[lowIndex];
                if (spacing == 0 || double.IsNaN(spacing)) spacing = 0.02;
                double[] At(double across, double high, double liftBy) => new[] { centre + high / spacing, across / (ring.Width * inflate), inflate + liftBy / ring.Depth };
                double[][] outline =
                {
                    new[] { -longLoop, -tall / 2 }, new[] { -longLoop * 0.25, -tall * 0.36 }, new[] { 0, -tall * 0.22 }, new[] { longLoop * 0.16, 0 },
                    new[] { 0, tall * 0.22 }, new[] { -longLoop * 0.25, tall * 0.36 }, new[] { -longLoop, tall / 2 },
                };
                var corners = new double[outline.Length][];
                for (int k = 0; k < outline.Length; k++) corners[k] = At(outline[k][0], outline[k][1], lift);
                AddPatch(mesh, rings, corners, "gold", bones);
                AddGrid(mesh, rings, DomedDisc(rings, centre, (-longLoop * 0.82) / (ring.Width * inflate), rivet, inflate + (lift * 1.1) / ring.Depth, rivet * 0.5), "gold", bones);
                AddGrid(mesh, rings, DomedDisc(rings, centre, 0, stud, inflate + (lift * 1.2) / ring.Depth, stud * 0.9), "gold", bones);
            }
        }

        /// <summary>slashesOn: a garment's slashes (the puffed lining showing through rows of cuts), panes (bands down it) or lozenges, each its own faces a hair out.</summary>
        private static void SlashesOn(ArmourMesh mesh, ArmourRings rings, double inflate, DressValue paint, BonesFunc bones)
        {
            double out_ = inflate + L("slashes.lift");
            int last = rings.Count - 1;
            void Quad(double from, double to, double left, double right, string role) =>
                AddPatch(mesh, rings, new[] { new[] { from, left, out_ }, new[] { from, right, out_ }, new[] { to, right, out_ }, new[] { to, left, out_ } }, role, bones);
            DressValue slashes = paint.Get("slashes"), panes = paint.Get("panes"), lozenges = paint.Get("lozenges");
            if (Js2.Truthy(slashes))
            {
                int count = (int)slashes.Get("count").Number;
                int total = (int)Math.Max(1, Js.Round(last * slashes.Get("rows").Number));
                double half = (Math.PI / count) * slashes.Get("width").Number;
                double tall = (last / (double)total) * slashes.Get("length").Number * 0.5;
                string role = slashes.Get("role").Text;
                for (int row = 0; row < total; row++)
                {
                    double middle = ((row + 0.5) / total) * last;
                    for (int column = 0; column < count; column++)
                    {
                        double angle = ((column + (row % 2) * 0.5) / count) * Math.PI * 2;
                        Quad(middle - tall, middle + tall, angle - half, angle + half, role);
                    }
                }
            }
            if (Js2.Truthy(panes))
            {
                int count = (int)panes.Get("count").Number;
                double half = (Math.PI / count) * panes.Get("width").Number;
                string role = panes.Get("role").Text;
                for (int column = 0; column < count; column++)
                {
                    double angle = (column / (double)count) * Math.PI * 2;
                    for (int ring = 0; ring < last; ring++) Quad(ring, ring + 1, angle - half, angle + half, role);
                }
            }
            if (Js2.Truthy(lozenges))
            {
                int count = (int)lozenges.Get("count").Number;
                int total = (int)Math.Max(1, Js.Round(last * lozenges.Get("rows").Number));
                double half = Math.PI / count;
                double tall = (last / (double)total) * 0.5;
                string role = lozenges.Get("role").Text;
                for (int row = 0; row < total; row++)
                {
                    double middle = ((row + 0.5) / total) * last;
                    for (int column = 0; column < count; column++)
                    {
                        double angle = ((column + (row % 2) * 0.5) / count) * Math.PI * 2;
                        AddPatch(mesh, rings, new[] { new[] { middle - tall, angle, out_ }, new[] { middle, angle + half, out_ }, new[] { middle + tall, angle, out_ }, new[] { middle, angle - half, out_ } }, role, bones);
                    }
                }
            }
        }

        /// <summary>heraldry (:3162): a surcoat's field: plain, per pale, quarterly, a cross, a chevron, or a chief.</summary>
        private static string Heraldry(string kind, double t, double across, double ahead)
        {
            switch (kind)
            {
                case "pale": return across > 0 ? "cloth" : "cloth2";
                case "quarterly": return (across > 0) != (t > 0.45) ? "cloth" : "cloth2";
                case "cross": return ahead > 0 && (Math.Abs(across) < 0.16 || Math.Abs(t - 0.62) < 0.06) ? "cloth2" : "cloth";
                case "chevron": return ahead > 0 && Math.Abs(t - (0.35 + Math.Abs(across) * 0.5)) < 0.07 ? "cloth2" : "cloth";
                case "chief": return t > 0.74 ? "cloth2" : "cloth";
                default: return "cloth";
            }
        }

        /// <summary>chargeOn (:3110): a device over the field, as faces of their own: the cross pattee (no other device is drawn).</summary>
        private static void ChargeOn(ArmourMesh mesh, ArmourRings rings, string kind, double out_, string role, BonesFunc bones)
        {
            if (kind != "pattee") return;
            const double centre = 0.65;
            const int steps = 12;
            double Angle(double across) => Math.Asin(Math.Max(-0.95, Math.Min(0.95, across)));
            void Patch(double[][] corners)
            {
                var placed = new double[corners.Length][];
                for (int k = 0; k < corners.Length; k++) placed[k] = new[] { PlaceAt(rings, corners[k][0]), Angle(corners[k][1]), out_ };
                AddPatch(mesh, rings, placed, role, bones);
            }
            // (the upright half as wide at the middle as at its ends; the arms across as long, as narrow and as flared)
            const double uReach = 0.2, uMiddle = 0.07, uEnd = 0.17, bReach = 0.62, bMiddle = 0.035, bEnd = 0.085;
            foreach (int way in new[] { 1, -1 })
                for (int step = 0; step < steps; step++)
                {
                    double a = step / (double)steps, b = (step + 1) / (double)steps;
                    double Wide(double u) => uMiddle + (uEnd - uMiddle) * u * u;
                    double T(double u) => centre + way * uReach * u;
                    Patch(new[] { new[] { T(a), -Wide(a) }, new[] { T(a), Wide(a) }, new[] { T(b), Wide(b) }, new[] { T(b), -Wide(b) } });
                    double High(double u) => bMiddle + (bEnd - bMiddle) * u * u;
                    double Across(double u) => way * bReach * u;
                    Patch(new[] { new[] { centre - High(a), Across(a) }, new[] { centre + High(a), Across(a) }, new[] { centre + High(b), Across(b) }, new[] { centre - High(b), Across(b) } });
                }
        }

        /// <summary>paleOn (:3137): a field halved per pale, the second colour laid over the right half as its own faces, a hair out from the cloth.</summary>
        private static void PaleOn(ArmourMesh mesh, ArmourRings rings, double out_, string role, BonesFunc bones)
        {
            const int steps = 24;
            for (int index = 0; index < rings.Count - 1; index++)
                for (int step = 0; step < steps; step++)
                {
                    double a = -Math.PI + (Math.PI * step) / steps, b = -Math.PI + (Math.PI * (step + 1)) / steps;
                    AddPatch(mesh, rings, new[] { new double[] { index, a, out_ }, new double[] { index, b, out_ }, new double[] { index + 1, b, out_ }, new double[] { index + 1, a, out_ } }, role, bones);
                }
        }

        /// <summary>plaquesOn (:3152): a belt's plaques, `count` round it, each its own faces a hair out from the leather.</summary>
        private static void PlaquesOn(ArmourMesh mesh, ArmourRings rings, double out_, int count, string role, BonesFunc bones)
        {
            double half = (Math.PI / count) * 0.5;
            double low = 0.15 * (rings.Count - 1), high = 0.85 * (rings.Count - 1);
            for (int plaque = 0; plaque < count; plaque++)
            {
                double angle = (plaque / (double)count) * Math.PI * 2;
                AddPatch(mesh, rings, new[] { new[] { low, angle - half, out_ }, new[] { low, angle + half, out_ }, new[] { high, angle + half, out_ }, new[] { high, angle - half, out_ } }, role, bones);
            }
        }

        /// <summary>curvedPlate (:1729): a rigid plate's grid over a run of rings, `half` each side of `angle`, standing a little more out over its middle.</summary>
        private static double[][][] CurvedPlate(double from, double to, double angle, double half, double out_)
        {
            const int rows = 4;
            int columns = (int)Math.Max(3, Js.Round(half * 10));
            var grid = new double[rows + 1][][];
            for (int row = 0; row <= rows; row++)
            {
                grid[row] = new double[columns + 1][];
                for (int column = 0; column <= columns; column++)
                {
                    double across = column / (double)columns - 0.5;
                    grid[row][column] = new[] { from + ((to - from) * row) / rows, angle + across * 2 * half, out_ + 0.02 * (1 - (2 * across) * (2 * across)) };
                }
            }
            return grid;
        }

        /// <summary>domedDisc (:1747): a round domed plate's grid, kept round where the piece narrows, its middle `dome` (m) proud of its rim.</summary>
        private static double[][][] DomedDisc(ArmourRings rings, double centre, double angle, double radius, double out_, double dome)
        {
            const int turns = 18;
            double spacing = D3.Length(D3.Sub(RingAt(rings, centre + 0.5).Center, RingAt(rings, centre - 0.5).Center));
            if (spacing == 0) spacing = 0.025;
            var grid = new double[5][][];
            for (int r = 0; r < 5; r++)
            {
                double reach = r / 4.0;
                grid[r] = new double[turns + 1][];
                for (int side = 0; side <= turns; side++)
                {
                    double turn = (side / (double)turns) * Math.PI * 2;
                    double place = centre + (PageMath.Sin(turn) * radius * reach) / spacing;
                    ArmourRing ring = RingAt(rings, place);
                    double across = Math.Asin(Math.Max(-0.95, Math.Min(0.95, (PageMath.Cos(turn) * radius * reach) / (ring.Width * out_))));
                    grid[r][side] = new[] { place, angle + across, out_ + (dome * (1 - reach * reach)) / ring.Depth };
                }
            }
            return grid;
        }

        /// <summary>`list.includes(value)` for a table's array of names (false where it is not an array).</summary>
        private static bool Includes(DressValue list, string value)
        {
            if (list == null || !list.IsArray) return false;
            for (int i = 0; i < list.Count; i++) if (list[i].IsString && list[i].Text == value) return true;
            return false;
        }
    }
}
