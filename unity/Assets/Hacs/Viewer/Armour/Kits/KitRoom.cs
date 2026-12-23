using System;

namespace Hacs.Viewer
{
    /// <summary>
    /// How far out a kit's trunk stands round the hips and the ribs, and what an arm drawn over it does about it. A heavy man's skirt of plates is wider and his shoulders are not, so his
    /// arms hung into it: here his elbow swings out about the line from his shoulder to his hand, both of which stay, until arm and forearm clear the kit by as much as on the kit's own
    /// body, or <see cref="Most"/>. Only what is drawn: the fight knows nothing of it. No UnityEngine here, and nothing allocated a frame.
    /// </summary>
    public sealed class KitRoom
    {
        /// <summary>The furthest an elbow is moved (m) and turned (rad), and the girth (over the kit's body's) from which a man's are, to where wholly.</summary>
        public const double Most = 0.035, Turn = Math.PI / 4, HeavyFrom = 1.05, HeavyFull = 1.18;
        /// <summary>The bone's half thickness counted for an arm (m): more room than this it does not ask for.</summary>
        private const double Thick = 0.055;

        /// <summary>(a proof's switch) Off: his elbows where the fight has them.</summary>
        public static bool On = true;

        private const int Sectors = 24, Rows = 25;
        private const double Low = -0.15, Row = 0.02;
        // the kit's body standing easy: his elbow and hand from his shoulder (m), out to the left
        private static readonly D3 RestElbow = new D3(-0.0153, -0.3059, 0.0428), RestHand = new D3(0.0547, -0.6242, 0.0747);

        // where on the arm it is measured (0 the shoulder, 1 the elbow, 2 the hand), and how much of the elbow's move that place makes
        private static readonly double[] Places = { 0.65, 1, 1.25, 1.5 }, Shares = { 0.65, 1, 0.75, 0.5 };

        private readonly double[] _out = new double[Sectors * Rows];
        private readonly double[] _clear = new double[4];

        public KitRoom(KitFile kit, BoneFrame[] bind)
        {
            BoneFrame hips = bind[Rig.Pelvis];
            for (int v = 0; v < kit.Vertices; v++)
            {
                int most = 0;
                for (int s = 1; s < 4; s++) if (kit.Weights[v * 4 + s] > kit.Weights[v * 4 + most]) most = s;
                int bone = kit.BoneIndex[v * 4 + most];
                while (bone >= Rig.BoneCount) { KitBone own = kit.Bones[bone - Rig.BoneCount]; bone = own.Hinge ? own.Parent : own.Share < 0.5 ? own.A : own.B; }
                if (bone != Rig.Pelvis && bone != Rig.Spine && bone != Rig.Chest) continue;
                D3 p = D3.Sub(new D3(kit.Position[v * 3], kit.Position[v * 3 + 1], kit.Position[v * 3 + 2]), hips.Origin);
                double x = D3.Dot(p, hips.X), z = D3.Dot(p, hips.Z), h = D3.Dot(p, hips.Y);
                int row = (int)Math.Floor((h - Low) / Row);
                if (row < 0 || row >= Rows) continue;
                int at = row * Sectors + Sector(Math.Atan2(z, x));
                _out[at] = Math.Max(_out[at], Math.Sqrt(x * x + z * z));
            }
            D3 shoulder = bind[Rig.LUpperArm].Origin;
            // (his left by the kit's axes, whichever way the hips' own run)
            for (int i = 0; i < _clear.Length; i++) _clear[i] = Math.Min(Thick, Clear(Along(shoulder, D3.Add(shoulder, RestElbow), D3.Add(shoulder, RestHand), Places[i]), hips, 1, 1));
        }

        private static int Sector(double angle) => (int)Math.Floor((angle / (2 * Math.PI) + 1) * Sectors) % Sectors;

        private static D3 Along(in D3 shoulder, in D3 elbow, in D3 hand, double place) =>
            place <= 1 ? D3.Add(shoulder, D3.Scale(D3.Sub(elbow, shoulder), place)) : D3.Add(elbow, D3.Scale(D3.Sub(hand, elbow), place - 1));

        /// <summary>How far (m) a point is outside the kit's trunk, drawn <paramref name="deep"/> times as deep and <paramref name="wide"/> times as wide; a great way over or under it.</summary>
        private double Clear(in D3 point, in BoneFrame hips, double deep, double wide)
        {
            D3 p = D3.Sub(point, hips.Origin);
            double x = D3.Dot(p, hips.X), z = D3.Dot(p, hips.Z), row = (D3.Dot(p, hips.Y) - Low) / Row - 0.5;
            if (row < 0 || row >= Rows - 1) return 1;
            double r = Math.Sqrt(x * x + z * z);
            if (r < 1e-6) return 0;
            double round = Math.Atan2(z / wide, x / deep) / (2 * Math.PI) * Sectors - 0.5 + Sectors, f = row - Math.Floor(row), g = round - Math.Floor(round);
            int i = (int)Math.Floor(row) * Sectors, a = (int)Math.Floor(round) % Sectors, b = (a + 1) % Sectors;
            double reach = (_out[i + a] * (1 - g) + _out[i + b] * g) * (1 - f) + (_out[i + Sectors + a] * (1 - g) + _out[i + Sectors + b] * g) * f;
            double c = x / r, s = z / r;
            return r - reach * Math.Sqrt(c * c * deep * deep + s * s * wide * wide);
        }

        /// <summary>Where a wearer's elbow is drawn: <paramref name="elbow"/> itself, but on a heavy man whose arm would lie in his kit.</summary>
        public D3 Elbow(in D3 shoulder, in D3 elbow, in D3 hand, in BoneFrame hips, KitWearer wearer)
        {
            double heavy = Math.Max(0, Math.Min(1, (wearer.Girth[Rig.Pelvis] - HeavyFrom) / (HeavyFull - HeavyFrom)));
            if (heavy <= 0) return elbow;
            double lack = 0;
            for (int i = 0; i < Places.Length; i++) lack = Math.Max(lack, (_clear[i] - Clear(Along(shoulder, elbow, hand, Places[i]), hips, wearer.Girth[Rig.Pelvis], wearer.Wide)) / Shares[i]);
            if (lack <= 0) return elbow;
            // (from nothing by degrees, so that he does not twitch as his arm comes near)
            double want = heavy * Math.Min(Most, lack * lack / (lack + 0.008));
            D3 line = D3.Sub(hand, shoulder), arm = D3.Sub(elbow, shoulder);
            double length = D3.Length(line);
            if (length < 0.05) return elbow;
            line = D3.Scale(line, 1 / length);
            D3 bend = D3.Sub(arm, D3.Scale(line, D3.Dot(arm, line)));
            double round = D3.Length(bend);
            if (round < 0.01) return elbow;
            D3 off = D3.Sub(elbow, hips.Origin);
            off = D3.Sub(off, D3.Scale(hips.Y, D3.Dot(off, hips.Y)));
            double from = D3.Length(off);
            if (from < 1e-3) return elbow;
            D3 swing = D3.Cross(line, bend);
            double gain = D3.Dot(swing, off) / from;
            double turn = Math.Min(Turn, want / Math.Max(Math.Abs(gain), 0.3 * round)) * (gain < 0 ? -1 : 1);
            // (an elbow that already points straight out turns neither way)
            turn *= Math.Min(1, Math.Abs(gain) / (0.15 * round));
            return D3.Add(elbow, D3.Add(D3.Scale(bend, Math.Cos(turn) - 1), D3.Scale(swing, Math.Sin(turn))));
        }
    }
}
