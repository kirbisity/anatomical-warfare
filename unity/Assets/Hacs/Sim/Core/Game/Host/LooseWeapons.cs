using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;
using Hacs.Game.Frames;
using Hacs.Sim;
using Hacs.Sim.Physics;

namespace Hacs.Game.Host
{
    /// <summary>
    /// The weapons left in wounds (lodge.js: a blade held in a man, riding the part it is in; the user's call 2026-12-01: an execution's point stays in
    /// the gap it went through), each as the viewer draws a weapon: the grip (the mesh's origin), the way along it and the edge's way, in the JS axes.
    /// weaponview.js updateDebris: the debris point is the weapon's middle, the grip (length - handle) / 2 back along it.
    /// </summary>
    public static class LooseWeapons
    {
        /// <summary>{"w":[{"k":kind,"o":[grip],"y":[along],"z":[edge]}]} for each weapon stuck in a man and not taken up; <paramref name="count"/> of them.</summary>
        public static string Json(Tables t, World world, out int count) => Json(t, world, false, out count);

        /// <summary>As above; with <paramref name="withDropped"/> the weapons lying or tumbling on the ground (knocked out, let go, a dead man's) too, each marked "d":1.</summary>
        public static string Json(Tables t, World world, bool withDropped, out int count)
        {
            var json = new JsJson().Open();
            json.Key("w").OpenArray();
            count = 0;
            // Only what is sent is capped (the world's Debris stays whole for the rules and pick-up): of the lying weapons, the newest MostDropped.
            int skipDropped = 0;
            if (withDropped)
            {
                int lying = 0;
                for (int i = 0; i < world.Debris.Count; i++)
                {
                    Debris d = world.Debris[i];
                    if (d.Kind == "weapon" && d.Stuck == null && d.Taken != true && d.Weapon != null) lying++;
                }
                if (lying > MostDropped) skipDropped = lying - MostDropped;
            }
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris piece = world.Debris[i];
                if (piece.Kind != "weapon" || (piece.Stuck == null && !withDropped) || piece.Taken == true || piece.Weapon == null) continue;
                if (piece.Stuck == null && skipDropped > 0) { skipDropped--; continue; }
                WeaponSpec spec = JsObj.At(t.Weapons.Weapons, piece.Weapon);
                if (spec == null) continue;
                double back = ((spec.Length ?? 0) - (spec.Handle ?? 0)) / 2;
                double[] along = WeaponPose.QuatRotate(piece.Q, new double[] { 0, 1, 0 });
                double[] edge = WeaponPose.QuatRotate(piece.Q, new double[] { 0, 0, 1 });
                double[] grip = V3.Sub(piece.X, V3.Scale(along, back));
                json.Open().Value("k", piece.Weapon);
                if (piece.Stuck == null) json.Value("d", 1.0);
                json.Key("o").OpenArray().Number(R(grip[0])).Number(R(grip[1])).Number(R(grip[2])).CloseArray();
                json.Key("y").OpenArray().Number(R(along[0])).Number(R(along[1])).Number(R(along[2])).CloseArray();
                json.Key("z").OpenArray().Number(R(edge[0])).Number(R(edge[1])).Number(R(edge[2])).CloseArray();
                json.Close();
                count++;
            }
            json.CloseArray();
            // The live game's shots (withDropped: the live path): the arrows in the air and spent on the ground ("a"), and each bow drawn ("b").
            if (withDropped) count += Shots(world, json);
            return json.Close().Text;
        }

        /// <summary>Most lying (dropped) weapons sent, the newest kept: a 500-man battle's drop pile stays bounded for the viewer's pool; lodged ones are never cut.</summary>
        public const int MostDropped = 512;

        /// <summary>Most arrows sent in one packet (a battle's volleys are no more than this to the eye).</summary>
        public const int MostArrows = 300;

        /// <summary>
        /// "a":[{"o":[at],"v":[flight],"l":landed,"n":length}] and "b":[{"f":fighter,"d":draw,"h":[the string hand],"hd":handle,"ln":length}], as keys of the
        /// packet's object: where each arrow is and which way it flew (weaponview.js updateArrows), and each bow being drawn (weaponview.js drawString).
        /// Nothing is written where there are none. Returns how many rows were written.
        /// </summary>
        private static int Shots(World world, JsJson json)
        {
            int written = 0;
            var arrows = world.Arrows;
            bool opened = false;
            for (int i = arrows.Count - 1; i >= 0 && written < MostArrows; i--)
            {
                Arrow arrow = arrows[i];
                if (arrow.Done || arrow.X == null || arrow.V == null) continue;
                if (!opened) { json.Key("a").OpenArray(); opened = true; }
                json.Open();
                json.Key("o").OpenArray().Number(R(arrow.X[0])).Number(R(arrow.X[1])).Number(R(arrow.X[2])).CloseArray();
                json.Key("v").OpenArray().Number(R(arrow.V[0])).Number(R(arrow.V[1])).Number(R(arrow.V[2])).CloseArray();
                json.Value("l", arrow.Landed ? 1.0 : 0.0);
                json.Value("n", arrow.Length ?? 0.8);
                json.Close();
                written++;
            }
            if (opened) json.CloseArray();
            opened = false;
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                Weapon weapon = fighter.Weapon;
                if (weapon == null || !weapon.Held || weapon.Spec == null || weapon.Spec.Bow != true || (weapon.Draw ?? 0) <= 0.05 || fighter.X == null) continue;
                double[] hand = Fighters.Point(fighter.X, weapon.Off == "L" ? P.LHand : P.RHand);
                if (!opened) { json.Key("b").OpenArray(); opened = true; }
                json.Open().Value("f", (double)i);
                json.Value("d", R(weapon.Draw ?? 0));
                json.Key("h").OpenArray().Number(R(hand[0])).Number(R(hand[1])).Number(R(hand[2])).CloseArray();
                json.Value("hd", weapon.Spec.Handle ?? 0.0);
                json.Value("ln", weapon.Spec.Length ?? 0.0);
                json.Close();
                written++;
            }
            if (opened) json.CloseArray();
            return written;
        }

        private static double R(double value) => HrplLook.RoundFixed(value, 4);
    }
}
