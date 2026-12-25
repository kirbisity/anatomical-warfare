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
        public static string Json(Tables t, World world, bool withDropped, out int count) => Json(t, world, withDropped, out count, null);

        /// <summary>
        /// As above, each weapon's and arrow's text kept in <paramref name="cache"/> (null: none) and written again while what it is made from is
        /// unchanged (a weapon lying still, an arrow spent on the ground): the same text, its numbers not formatted again each tick.
        /// </summary>
        public static string Json(Tables t, World world, bool withDropped, out int count, LooseCache cache)
        {
            cache?.Turn();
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
                if (cache != null)
                {
                    LooseFragment kept = cache.Find(piece);
                    bool same = kept != null && kept.Name == piece.Weapon && kept.Flag == (piece.Stuck == null);
                    for (int k = 0; same && k < 3; k++) same = kept.Key[k] == piece.X[k];
                    for (int k = 0; same && k < 4; k++) same = kept.Key[3 + k] == piece.Q[k];
                    if (!same)
                    {
                        var one = new JsJson();
                        WeaponText(one, spec, piece);
                        kept = new LooseFragment { Name = piece.Weapon, Flag = piece.Stuck == null, Text = one.Text, Key = new double[7] };
                        for (int k = 0; k < 3; k++) kept.Key[k] = piece.X[k];
                        for (int k = 0; k < 4; k++) kept.Key[3 + k] = piece.Q[k];
                    }
                    cache.Keep(piece, kept);
                    json.Raw(kept.Text);
                    count++;
                    continue;
                }
                WeaponText(json, spec, piece);
                count++;
            }
            json.CloseArray();
            // The live game's shots (withDropped: the live path): the arrows in the air and spent on the ground ("a"), and each bow drawn ("b").
            if (withDropped) count += Shields(world, json) + Shots(world, json, cache);
            return json.Close().Text;
        }

        /// <summary>
        /// The rows Json(t, world, true, ...) writes, put in <paramref name="into"/> (emptied first) as numbers: the same things, in the same order, rounded the
        /// same. <paramref name="v"/>: the pool its vectors are slots of. Returns how many.
        /// </summary>
        public static int Fill(Tables t, World world, LooseFrame into, V3Pool v)
        {
            into.Begin();
            int lying = 0;
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris d = world.Debris[i];
                if (d.Kind == "weapon" && d.Stuck == null && d.Taken != true && d.Weapon != null) lying++;
            }
            int skipDropped = lying > MostDropped ? lying - MostDropped : 0;
            for (int i = 0; i < world.Debris.Count; i++)
            {
                Debris piece = world.Debris[i];
                if (piece.Kind != "weapon" || piece.Taken == true || piece.Weapon == null) continue;
                if (piece.Stuck == null && skipDropped > 0) { skipDropped--; continue; }
                WeaponSpec spec = JsObj.At(t.Weapons.Weapons, piece.Weapon);
                if (spec == null) continue;
                int mark = v.Mark();
                double back = ((spec.Length ?? 0) - (spec.Handle ?? 0)) / 2;
                double[] along = WeaponPose.QuatRotate(v, piece.Q, v.Of(0, 1, 0));
                double[] edge = WeaponPose.QuatRotate(v, piece.Q, v.Of(0, 0, 1));
                double[] grip = v.Sub(piece.X, v.Scale(along, back));
                into.LooseArms.Add(new LooseFrame.ArmRow
                {
                    Kind = piece.Weapon, Colour = piece.Colour, Dropped = piece.Stuck == null, Ox = R(grip[0]), Oy = R(grip[1]), Oz = R(grip[2]),
                    Yx = R(along[0]), Yy = R(along[1]), Yz = R(along[2]), Zx = R(edge[0]), Zy = R(edge[1]), Zz = R(edge[2]),
                });
                v.Release(mark);
            }
            for (int i = world.Debris.Count - 1; i >= 0 && into.Shields.Count < MostShields; i--)
            {
                Debris piece = world.Debris[i];
                if (!LostShield(piece)) continue;
                int mark = v.Mark();
                double[] up = WeaponPose.QuatRotate(v, piece.Q, v.Of(0, 1, 0)), face = WeaponPose.QuatRotate(v, piece.Q, v.Of(0, 0, 1));
                into.Shields.Add(new LooseFrame.ShieldRow
                {
                    Kind = piece.Shield, Bearer = (int)(piece.Owner ?? -1), Ox = R(piece.X[0]), Oy = R(piece.X[1]), Oz = R(piece.X[2]),
                    Yx = R(up[0]), Yy = R(up[1]), Yz = R(up[2]), Zx = R(face[0]), Zy = R(face[1]), Zz = R(face[2]),
                });
                v.Release(mark);
            }
            for (int i = world.Arrows.Count - 1; i >= 0 && into.Shots.Count < MostArrows; i--)
            {
                Arrow arrow = world.Arrows[i];
                if (arrow.Done || arrow.X == null || arrow.V == null) continue;
                into.Shots.Add(new LooseFrame.ShotRow
                {
                    Ox = R(arrow.X[0]), Oy = R(arrow.X[1]), Oz = R(arrow.X[2]), Vx = R(arrow.V[0]), Vy = R(arrow.V[1]), Vz = R(arrow.V[2]), Landed = arrow.Landed, Length = arrow.Length ?? 0.8,
                });
            }
            for (int i = 0; i < world.Fighters.Count; i++)
            {
                Fighter fighter = world.Fighters[i];
                Weapon weapon = fighter.Weapon;
                if (weapon == null || !weapon.Held || weapon.Spec == null || weapon.Spec.Bow != true || (weapon.Draw ?? 0) <= 0.05 || fighter.X == null) continue;
                int hand = (weapon.Off == "L" ? P.LHand : P.RHand) * 3;
                into.Bows.Add(new LooseFrame.BowRow
                {
                    Fighter = i, Draw = R(weapon.Draw ?? 0), Hx = R(fighter.X[hand]), Hy = R(fighter.X[hand + 1]), Hz = R(fighter.X[hand + 2]), Handle = weapon.Spec.Handle ?? 0.0, Length = weapon.Spec.Length ?? 0.0,
                });
            }
            return into.Count;
        }

        /// <summary>One weapon's `{"k","d"?,"o","y","z"}`.</summary>
        private static void WeaponText(JsJson json, WeaponSpec spec, Debris piece)
        {
            {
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
            }
        }

        /// <summary>Most lying (dropped) weapons sent, the newest kept: a 500-man battle's drop pile stays bounded for the viewer's pool; lodged ones are never cut.</summary>
        public const int MostDropped = 512;

        /// <summary>Most lost shields sent, the newest.</summary>
        public const int MostShields = 256;

        private static bool LostShield(Debris piece) => piece.Kind == "shield" && piece.Taken != true && piece.Shield != null && piece.X != null && piece.Q != null;

        /// <summary>"s":[{"k":kind,"f":whose,"o":[middle],"y":[up],"z":[face]}], the shields let go or torn off, the newest first; nothing where there are none. Returns how many.</summary>
        private static int Shields(World world, JsJson json)
        {
            int written = 0;
            for (int i = world.Debris.Count - 1; i >= 0 && written < MostShields; i--)
            {
                Debris piece = world.Debris[i];
                if (!LostShield(piece)) continue;
                if (written++ == 0) json.Key("s").OpenArray();
                double[] up = WeaponPose.QuatRotate(piece.Q, new double[] { 0, 1, 0 }), face = WeaponPose.QuatRotate(piece.Q, new double[] { 0, 0, 1 });
                json.Open().Value("k", piece.Shield);
                json.Value("f", piece.Owner ?? -1);
                json.Key("o").OpenArray().Number(R(piece.X[0])).Number(R(piece.X[1])).Number(R(piece.X[2])).CloseArray();
                json.Key("y").OpenArray().Number(R(up[0])).Number(R(up[1])).Number(R(up[2])).CloseArray();
                json.Key("z").OpenArray().Number(R(face[0])).Number(R(face[1])).Number(R(face[2])).CloseArray();
                json.Close();
            }
            if (written > 0) json.CloseArray();
            return written;
        }

        /// <summary>Most arrows sent in one packet (a battle's volleys are no more than this to the eye).</summary>
        public const int MostArrows = 300;

        /// <summary>
        /// "a":[{"o":[at],"v":[flight],"l":landed,"n":length}] and "b":[{"f":fighter,"d":draw,"h":[the string hand],"hd":handle,"ln":length}], as keys of the
        /// packet's object: where each arrow is and which way it flew (weaponview.js updateArrows), and each bow being drawn (weaponview.js drawString).
        /// Nothing is written where there are none. Returns how many rows were written.
        /// </summary>
        private static int Shots(World world, JsJson json, LooseCache cache)
        {
            int written = 0;
            var arrows = world.Arrows;
            bool opened = false;
            for (int i = arrows.Count - 1; i >= 0 && written < MostArrows; i--)
            {
                Arrow arrow = arrows[i];
                if (arrow.Done || arrow.X == null || arrow.V == null) continue;
                if (!opened) { json.Key("a").OpenArray(); opened = true; }
                if (cache != null)
                {
                    LooseFragment kept = cache.Find(arrow);
                    double length = arrow.Length ?? 0.8;
                    bool same = kept != null && kept.Flag == arrow.Landed && kept.Key[6] == length;
                    for (int k = 0; same && k < 3; k++) same = kept.Key[k] == arrow.X[k] && kept.Key[3 + k] == arrow.V[k];
                    if (!same)
                    {
                        var one = new JsJson();
                        ArrowText(one, arrow);
                        kept = new LooseFragment { Flag = arrow.Landed, Text = one.Text, Key = new double[7] };
                        for (int k = 0; k < 3; k++) { kept.Key[k] = arrow.X[k]; kept.Key[3 + k] = arrow.V[k]; }
                        kept.Key[6] = length;
                    }
                    cache.Keep(arrow, kept);
                    json.Raw(kept.Text);
                }
                else ArrowText(json, arrow);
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

        /// <summary>One arrow's `{"o","v","l","n"}`.</summary>
        private static void ArrowText(JsJson json, Arrow arrow)
        {
            json.Open();
            json.Key("o").OpenArray().Number(R(arrow.X[0])).Number(R(arrow.X[1])).Number(R(arrow.X[2])).CloseArray();
            json.Key("v").OpenArray().Number(R(arrow.V[0])).Number(R(arrow.V[1])).Number(R(arrow.V[2])).CloseArray();
            json.Value("l", arrow.Landed ? 1.0 : 0.0);
            json.Value("n", arrow.Length ?? 0.8);
            json.Close();
        }

        private static double R(double value) => HrplLook.RoundFixed(value, 4);
    }

    /// <summary>A weapon's or an arrow's text in the loose packet, and what it was made from.</summary>
    public sealed class LooseFragment
    {
        public string Name;
        public bool Flag;
        public double[] Key;
        public string Text;
    }

    /// <summary>
    /// (lane pace) One bout's loose packet texts by the thing they were made for, kept from one packet to the next (LooseWeapons.Json): what was
    /// written last time is looked up there, what is written this time kept for the next; a thing gone is dropped with the packet after.
    /// </summary>
    public sealed class LooseCache
    {
        private OrderedMap<object, LooseFragment> _last = new OrderedMap<object, LooseFragment>();
        private OrderedMap<object, LooseFragment> _now = new OrderedMap<object, LooseFragment>();

        /// <summary>A new packet: what the last one wrote becomes what is looked up.</summary>
        public void Turn()
        {
            OrderedMap<object, LooseFragment> last = _last;
            _last = _now;
            _now = last;
            _now.Clear();
        }

        /// <summary>The text the last packet wrote for <paramref name="thing"/> (by reference), or null.</summary>
        public LooseFragment Find(object thing) => _last.TryGetValue(thing, out LooseFragment kept) ? kept : null;

        /// <summary>The text this packet writes for <paramref name="thing"/>, kept for the next.</summary>

        public void Keep(object thing, LooseFragment fragment) => _now[thing] = fragment;
    }
}
