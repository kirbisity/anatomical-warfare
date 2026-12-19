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
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris piece = world.Debris[i];
                if (piece.Kind != "weapon" || (piece.Stuck == null && !withDropped) || piece.Taken == true || piece.Weapon == null) continue;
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
            return json.Close().Text;
        }

        private static double R(double value) => HrplLook.RoundFixed(value, 4);
    }
}
