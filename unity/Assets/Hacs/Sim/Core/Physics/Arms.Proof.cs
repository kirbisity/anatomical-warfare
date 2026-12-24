// What the armour at a place stops of a point, from its build (tables/armourbuild.json: thickness, metal, lapping, backing) instead of the kit's one figure (Unity's own).
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim.Physics
{
    public static partial class Arms
    {
        /// <summary>
        /// The kit's guard at a place with its `pierce` from what is worn there: the energy its plates, its quilting and any mail under them ask of a 10 mm point, square on
        /// (ArmourProof), as the figure every weapon's puncture is read from. A place whose build is not known, or that is bare, clothed or mail beside the kit's plates, keeps its figure.
        /// </summary>
        private static GuardOver Built(Tables t, GearTraits gear, string capsuleKey, double? along, GuardOver guard, string stuff)
        {
            if (!((guard.Pierce ?? 0) > 0) || guard.Worn == true || stuff == "bare") return guard;
            int place = PlaceOf(t, capsuleKey, along);
            if (gear.Proof == null) gear.Proof = ProofsOf(t, gear);
            BuiltProof built = gear.Proof[place];
            if (built.Pierce == 0 && place == ArmourPlace.Shoulder) built = gear.Proof[ArmourPlace.UpperArm];
            else if (built.Pierce == 0 && place == ArmourPlace.Thigh) built = gear.Proof[ArmourPlace.Hips];
            else if (built.Pierce == 0 && place == ArmourPlace.Hips) built = gear.Proof[capsuleKey == "trunk" ? ArmourPlace.Trunk : ArmourPlace.Thigh];
            if (built.Pierce == 0) return guard;
            // (Mail or cloth met where the build tells of plates: a part of the place they do not reach.)
            if (stuff == "mail" && !built.Rings || stuff == "cloth" && built.Plates) return guard;
            // (The guard is this call's own, made anew by KitGuardAt: written in place.)
            return guard.Set("pierce", built.Pierce);
        }

        internal struct BuiltProof
        {
            /// <summary>The figure (0: not known), and whether it is of rings or of plates.</summary>
            public double Pierce;
            public bool Rings, Plates;
        }

        private static int PlaceOf(Tables t, string capsuleKey, double? along)
        {
            string part = PartOf(capsuleKey);
            switch (part)
            {
                case "head": return ArmourPlace.Head;
                case "trunk": return along < HipsTo ? ArmourPlace.Hips : ArmourPlace.Trunk;
                case "UpperArm": return along < ShoulderTo ? ArmourPlace.Shoulder : ArmourPlace.UpperArm;
                case "Forearm": return along >= t.LeafBody.ArmourCover.HandFrom ? ArmourPlace.Hand : ArmourPlace.Forearm;
                case "Hand": return ArmourPlace.Hand;
                case "Thigh": return along < SkirtTo ? ArmourPlace.Hips : ArmourPlace.Thigh;
                default: return along >= t.LeafBody.ArmourCover.FootFrom ? ArmourPlace.Foot : ArmourPlace.Shank;
            }
        }

        // (Where a fauld or a coat's skirt takes over from the cuirass, a pauldron or sode from the arm's own guard, a tasset or a skirt from the cuisse: estimates from the kits as drawn.)
        private const double HipsTo = 0.08, ShoulderTo = 0.33, SkirtTo = 0.25;

        /// <summary>Each place's figure for this kit, read once and kept on it.</summary>
        private static BuiltProof[] ProofsOf(Tables t, GearTraits gear)
        {
            var proofs = new BuiltProof[ArmourPlace.Count];
            string kind = gear.Cover?.Armor, head = gear.Cover?.Head;
            if (gear.Machine) return proofs;
            // (A harness of the same name made for another use, by the helm that goes with it: the tilt's plate under its great helm.)
            string made = kind + "+" + head;
            ArmourBuild build = t.ArmourBuild.Has(made) ? t.ArmourBuild.Of(made) : t.ArmourBuild.Has(kind) ? t.ArmourBuild.Of(kind) : null;
            for (int place = 0; place < proofs.Length; place++)
            {
                // (Another kit's arm guard keeps its own kit's figures.)
                if (gear.Cover?.Arms != null && ArmourPlace.OfArm(place)) continue;
                ArmourPiece piece = place == ArmourPlace.Head ? t.ArmourBuild.HeadOf(head) : build?.At(place);
                if (piece == null) continue;
                double joules = piece.PointJoules(gear.Metal);
                if (!(joules > 0)) continue;
                if (gear.Under?.Covers != null && System.Array.IndexOf(gear.Under.Covers, UnderPart(place)) >= 0)
                    joules += Weapons.PunctureOf(t, (gear.Under.Regions?[UnderPart(place)] ?? gear.Under.Guard).Pierce);
                proofs[place] = new BuiltProof { Pierce = Weapons.PierceOfPuncture(t, joules), Rings = piece.Metal == "mail" || piece.Metal == "butted", Plates = piece.Mm > 0 && piece.Metal != "mail" && piece.Metal != "butted" };
            }
            return proofs;
        }

        // (UNDER_ARMOUR's names for a place.)
        private static string UnderPart(int place)
        {
            switch (place)
            {
                case ArmourPlace.Head: return "head";
                case ArmourPlace.Trunk: case ArmourPlace.Hips: return "torso";
                case ArmourPlace.Shoulder: case ArmourPlace.UpperArm: return "UpperArm";
                case ArmourPlace.Forearm: return "Forearm";
                case ArmourPlace.Thigh: return "Thigh";
                default: return "";
            }
        }
    }
}
