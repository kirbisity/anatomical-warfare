// The player's own face in a fight (the Face customiser's hand-back): `entry.face`, a plain object, is worn by the man the player plays. It is his look's
// BoutEntry.Face (the cast HrplFaceRecords.CustomPhotoCast makes from it) and the look keys beside it that the head already draws (hairColor, eyeColor,
// facialHair, hairStyle). The look is the only thing changed: the face is drawn from it, never fought with, so the bout is the one it would have been.
//   faceId     a face of the manifest (the twin of his sex is worn if it is the other's);
//   skin, hair '#rrggbb' (the face's own where left out); eyeColor, facialHair, hairStyle: the look's own keys' values;
//   width, eyeRow, mouthRow  -1..1;  stubble, freckles, moles, redness, wrinkles  0..1.
using System.Collections.Generic;
using Hacs.Content;
using Hacs.Content;
using Hacs.Sim;
using Hacs.Sim.Body;
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Game.Host
{
    public static class GameFaces
    {
        /// <summary>Gives each man of each side the face `faces` holds for him (`{ red?: [face|null], blue?: [face|null] }`, in the side's order); a null one changes nothing.</summary>
        public static void WearEach(DataNode faces, List<BoutEntry> entries)
        {
            if (faces == null) return;
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                if (!faces.Has(corner) || !faces[corner].IsArray) continue;
                int index = 0;
                foreach (DataNode face in faces[corner].Items) // js-for-of
                {
                    if (face.IsObject) Wear(face, entries, corner, index);
                    index++;
                }
            }
        }

        /// <summary>A custom battle's: each man whose own build holds a face (the setup's fighter editor, ManBuild) wears it; <paramref name="battle"/>: the battle as it is fought, its men in the entries' order.</summary>
        public static void WearBuilt(LevelPlain battle, List<BoutEntry> entries)
        {
            foreach (string corner in new[] { "red", "blue" }) // js-for-of
            {
                LevelPlain men = battle["sides"][corner]["men"];
                if (men.Kind != LevelPlain.Kinds.Array) continue;
                for (int i = 0; i < men.Count; i++)
                    if (ManBuild.FaceOf(men[i][ManBuild.Key]) is LevelPlain face) Wear(Data.ParseJson(face.Json(), "a man's shaped face"), entries, corner, i);
            }
        }

        /// <summary>
        /// Gives <paramref name="face"/> to the <paramref name="index"/>-th man of <paramref name="corner"/> (a null face, or a side without that man,
        /// changes nothing). A face with no `faceId` is thrown.
        /// </summary>
        public static void Wear(DataNode face, List<BoutEntry> entries, string corner, int index)
        {
            if (face == null) return;
            if (!face.Has("faceId") || !face["faceId"].IsString) throw new System.ArgumentException("a made face names its face (`faceId`)");
            int seen = 0;
            foreach (BoutEntry entry in entries) // js-for-of
            {
                if (entry.Corner != corner || seen++ != index) continue;
                var changes = new List<(string Key, object Value)>();
                foreach (string[] pair in new[] { new[] { "hair", "hairColor" }, new[] { "eyeColor", "eyeColor" }, new[] { "facialHair", "facialHair" }, new[] { "hairStyle", "hairStyle" } }) // js-for-of (the face's key, then the look's)
                    if (face.Has(pair[0]) && face[pair[0]].IsString && face[pair[0]].Text().Length > 0) changes.Add((pair[1], face[pair[0]].Text()));
                BodyLook look = BodyLook.JsWith(entry.Inputs.Look ?? BodyLook.JsLiteral(), changes.ToArray());
                entry.Inputs = BodyInputs.JsWith(entry.Inputs, ("look", look));
                entry.Face = BodyLook.ReadMade(face);
                return;
            }
        }
    }
}
