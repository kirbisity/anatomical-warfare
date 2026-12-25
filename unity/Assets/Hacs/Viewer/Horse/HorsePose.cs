using System;
using Hacs.Sim.Foundation;

namespace Hacs.Viewer
{
    /// <summary>What the view reads of a horse each frame (horseview.js updateHorseView): the physics' state, in the JS world's axes.</summary>
    public struct HorseState
    {
        /// <summary>horse.at (x, z), yaw, speed (m/s, signed), stride (phase), roll, fall (0..1), bank, bob, pitch, rock, sunk.</summary>
        public double AtX, AtZ, Yaw, Speed, Stride, Roll, Fall, Bank, Bob, Pitch, Rock, Sunk;
        /// <summary>horse.state === 'up', horse.dead, the leg lameLegOf names (0..3, else -1), horse.id, the fight's clock (s).</summary>
        public bool Up, Dead;
        public int Lame, Id;
        public double Time;
        /// <summary>horse.paces.gallop (m/s), horse.withers.</summary>
        public double Gallop, Withers;
    }

    /// <summary>
    /// Poses a horse's fifteen bones as updateHorseView and updateBaseHorse do (horseview.js :861-966 and :1187-1212): the group, the body rolled and
    /// pitched about the barrel, the frame, the neck and head nodding, each leg's three pieces laid from the physics' root, knee and hoof (the
    /// fetlock and coronet found with twoBoneIK as the view does), the upper leg from the model's own joint to the knee. Every bone's world matrix
    /// is three.js's (Object3D.updateMatrixWorld: matrix = compose(position, quaternion from the Euler), world = parent × local).
    /// The legs are the recorded ones (`legs`: root, knee, hoof of each, nine numbers a leg, in the JS axes), poseHorse's own output. Not allocated per call.
    /// </summary>
    public sealed class HorsePose
    {
        private readonly HorseModel _model;
        private readonly double[] _q = new double[4];
        private readonly double[] _local = new double[16];
        private readonly double[] _group = new double[16], _body = new double[16], _frame = new double[16], _neck = new double[16], _head = new double[16];
        private readonly double[] _tmp = new double[16];
        private readonly double[] _a = new double[3], _b = new double[3], _c = new double[3], _d = new double[3];
        private readonly double[] _x = new double[3], _y = new double[3], _z = new double[3];
        private readonly double[] _stretch = new double[16];
        private readonly double[] _root = new double[3], _knee = new double[3];
        private readonly double[] _pole = new double[3], _fetlock = new double[3], _lower = new double[3], _fwd = new double[3], _from = new double[3], _to = new double[3], _a2 = new double[3], _b2 = new double[3];

        /// <summary>The bones' world matrices (15 × 16 doubles), as base.bones[i].matrixWorld.</summary>
        public readonly double[] Bones = new double[HorseModel.BoneCount * 16];
        /// <summary>The cannon holders' world positions (the knees as drawn), per leg.</summary>
        public readonly double[] Knees = new double[12];

        public HorsePose(HorseModel model) { _model = model; }

        /// <summary>Object3D.updateMatrix of a node with a position and a rotation (Euler in <paramref name="order"/>), then its world matrix.</summary>
        private void Node(double[] world, double[] parent, double px, double py, double pz, double ex, double ey, double ez, int order)
        {
            Three.QuaternionOfEuler(ex, ey, ez, order, _q);
            Three.Compose(_local, 0, px, py, pz, _q);
            if (parent == null) Array.Copy(_local, world, 16);
            else Skinning.Multiply(parent, 0, _local, 0, world, 0);
        }

        /// <summary>layHorsePart: a piece from <paramref name="from"/> to <paramref name="to"/>, its x towards <paramref name="forward"/>, as a world matrix at <paramref name="at"/> of <see cref="Bones"/>.</summary>
        private void Lay(int bone, double[] from, double[] to, double[] forward)
        {
            double[] y = _y, x = _x, z = _z;
            y[0] = to[0] - from[0]; y[1] = to[1] - from[1]; y[2] = to[2] - from[2];
            Three.Normalize(y);
            x[0] = forward[0]; x[1] = forward[1]; x[2] = forward[2];
            double d = -(x[0] * y[0] + x[1] * y[1] + x[2] * y[2]);
            x[0] += y[0] * d; x[1] += y[1] * d; x[2] += y[2] * d;
            if (x[0] * x[0] + x[1] * x[1] + x[2] * x[2] < 1e-6)
            {
                x[0] = 0; x[1] = 0; x[2] = 1;
                double e = -y[2];
                x[0] += y[0] * e; x[1] += y[1] * e; x[2] += y[2] * e;
            }
            Three.Normalize(x);
            Three.Cross(x, y, z);
            Three.Basis(_tmp, 0, x, y, z);
            Three.QuaternionOfMatrix(_tmp, 0, _q);
            Three.Compose(Bones, bone * 16, from[0], from[1], from[2], _q);
        }

        /// <summary>Mounted.StandsFrom, and the `stand` gait's own pace (GAITS upTo): between them (m/s) a horse comes to its stand.</summary>
        private const double StandsFrom = 1.0, StandsAt = 0.3;

        /// <summary>A joint moved by <paramref name="share"/> to where the model's own (<paramref name="own"/>) is over its hoof (<paramref name="hoof"/>, both in withers) set down at <paramref name="sole"/>.</summary>
        private static void Toward(double[] joint, double[] own, double[] hoof, double[] sole, double[] forward, double W, double share)
        {
            double x = (own[0] - hoof[0]) * W, z = (own[2] - hoof[2]) * W;
            // (the horse's left, across `forward`: Mounted.HorsePoint)
            joint[0] += (sole[0] + forward[0] * x - forward[2] * z - joint[0]) * share;
            joint[1] += (sole[1] + own[1] * W - joint[1]) * share;
            joint[2] += (sole[2] + forward[2] * x + forward[0] * z - joint[2]) * share;
        }

        private static double Apart(double[] a, double[] b)
        {
            double x = a[0] - b[0], y = a[1] - b[1], z = a[2] - b[2];
            return Math.Sqrt(x * x + y * y + z * z);
        }

        /// <summary>A bone's piece made longer or shorter along itself (its y).</summary>
        private void Stretch(int bone, double by)
        {
            for (int i = 4; i < 7; i++) Bones[bone * 16 + i] *= by;
        }

        /// <summary>pose.js twoBoneIK.</summary>
        public static void TwoBoneIK(double[] root, double[] target, double upperLength, double lowerLength, double[] pole, double[] into)
        {
            var d = new D3(target[0] - root[0], target[1] - root[1], target[2] - root[2]);
            double reach = upperLength + lowerLength;
            double distance = Math.Min(D3.Length(d), reach * 0.999);
            D3 axis = D3.Normalize(d);
            double along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2 * distance);
            double off = Math.Sqrt(Math.Max(0, upperLength * upperLength - along * along));
            var p = new D3(pole[0], pole[1], pole[2]);
            D3 poleOff = D3.Sub(p, D3.Scale(axis, D3.Dot(p, axis)));
            D3 bend = D3.Normalize(D3.Length(poleOff) > 1e-6 ? poleOff : new D3(0, -1, 0));
            D3 r = D3.Add(new D3(root[0], root[1], root[2]), D3.Add(D3.Scale(axis, along), D3.Scale(bend, off)));
            into[0] = r.X; into[1] = r.Y; into[2] = r.Z;
        }

        /// <summary>Pose the horse: its bones' world matrices into <see cref="Bones"/>.</summary>
        public void Pose(in HorseState s, double[] legs, int legsAt)
        {
            double W = s.Withers;
            double pivot = 0.76 * W;
            double speed = Math.Abs(s.Speed);
            double pace = Math.Min(1, speed / s.Gallop);
            double cycle = s.Stride;
            double fall = s.Fall;
            double moving = s.Up ? Math.Min(1, speed / 1.5) : 0;
            double nod = JsMath.Sin(cycle * Math.PI * 2 * (speed > 2.4 && speed < 4.6 ? 2 : 1) + 0.6) * moving;
            double idle = JsMath.Sin(s.Time * 0.7 + s.Id) * 0.025 * (1 - moving);
            // the group (Euler YXZ: bank about x, yaw about y), the body (XYZ: roll and rock about x, pitch about z), the frame, the neck, the head
            Node(_group, null, s.AtX, s.Bob - s.Sunk, s.AtZ, s.Bank, s.Yaw, 0, Three.YXZ);
            // (a fallen body comes down only as it rolls, as the simulation has it, Mounted.HorsePoint: by the time alone it sank upright on folded legs)
            double drop = fall > 0 ? (0.76 * W - 0.21 * W) * (1 - Math.Cos(s.Roll)) : 0;
            Node(_body, _group, 0, 0.76 * W - drop, 0, s.Roll + s.Rock, 0, s.Pitch, Three.XYZ);
            Node(_frame, _body, 0, -pivot, 0, 0, 0, 0, Three.XYZ);
            double pitchAmp = speed < 2.4 ? 0.07 : speed < 4.6 ? 0.025 : 0.06;
            double neckZ = -0.22 * pace - pitchAmp * nod * 0.6 + idle - fall * 0.5 + (s.Dead ? -0.1 * fall : 0);
            double neckY = s.Up ? JsMath.Sin(cycle * Math.PI * 2) * 0.05 * moving : 0;
            Node(_neck, _frame, _model.NeckPivot[0], _model.NeckPivot[1], _model.NeckPivot[2], 0, neckY, neckZ, Three.XYZ);
            Node(_head, _neck, _model.Poll[0], _model.Poll[1], _model.Poll[2], 0, 0, 0.12 * pace + pitchAmp * nod * 0.9 - idle * 0.6 - fall * 0.1, Three.XYZ);
            Array.Copy(_frame, 0, Bones, 0, 16);
            Array.Copy(_neck, 0, Bones, 16, 16);
            Array.Copy(_head, 0, Bones, 32, 16);
            double[] forward = _a, back = _b;
            forward[0] = JsMath.Cos(s.Yaw); forward[1] = 0; forward[2] = -JsMath.Sin(s.Yaw);
            back[0] = -forward[0]; back[1] = 0; back[2] = -forward[2];
            for (int leg = 0; leg < 4; leg++)
            {
                int at = legsAt + leg * 9;
                double[] root = _root, knee = _knee;
                root[0] = legs[at]; root[1] = legs[at + 1]; root[2] = legs[at + 2];
                knee[0] = legs[at + 3]; knee[1] = legs[at + 4]; knee[2] = legs[at + 5];
                double[] hoof = _c;
                hoof[0] = legs[at + 6]; hoof[1] = legs[at + 7]; hoof[2] = legs[at + 8];
                bool lame = leg == s.Lame;
                if (lame)
                {
                    // Broken: held up and swinging, the lower leg hanging from the knee.
                    double swing = JsMath.Sin(s.Time * 3.1) * 0.03 * W;
                    hoof[0] = root[0] + swing; hoof[1] = root[1] - 0.26 * W; hoof[2] = root[2];
                    double[] pole = _pole;
                    pole[0] = knee[0] - (root[0] + hoof[0]) / 2; pole[1] = knee[1] - (root[1] + hoof[1]) / 2; pole[2] = knee[2] - (root[2] + hoof[2]) / 2;
                    TwoBoneIK(root, hoof, 0.33 * W, 0.37 * W, pole, knee);
                }
                double lifted = lame ? 1 : Math.Min(1, Math.Max(0, (hoof[1] - 0.04 * W) / (0.05 * W)));
                // The sole rests on the ground when the hoof does; the coronet a hoof's height above it.
                double sx = hoof[0], sy = Math.Max(0, hoof[1] - 0.03 * W), sz = hoof[2];
                double hoofHeight = _model.Hoof;
                double[] coronet = _d;
                coronet[0] = sx; coronet[1] = sy + hoofHeight; coronet[2] = sz;
                // vec.lerp(coronet, knee, 0.12 * lifted)
                double lt = 0.12 * lifted;
                coronet[0] = coronet[0] + (knee[0] - coronet[0]) * lt;
                coronet[1] = coronet[1] + (knee[1] - coronet[1]) * lt;
                coronet[2] = coronet[2] + (knee[2] - coronet[2]) * lt;
                double[] fetlock = _fetlock;
                TwoBoneIK(knee, coronet, _model.Cannon, _model.Pastern, back, fetlock);
                // axisDown = normalize(lerp(down, normalize(coronet - fetlock), lifted))
                D3 toward = D3.Normalize(new D3(coronet[0] - fetlock[0], coronet[1] - fetlock[1], coronet[2] - fetlock[2]));
                D3 axisDown = D3.Normalize(new D3(0 + (toward.X - 0) * lifted, -1 + (toward.Y - -1) * lifted, 0 + (toward.Z - 0) * lifted));
                coronet[0] = sx - axisDown.X * hoofHeight; coronet[1] = sy - axisDown.Y * hoofHeight; coronet[2] = sz - axisDown.Z * hoofHeight;
                if (lifted < 0.01) { coronet[0] = sx; coronet[1] = sy + hoofHeight; coronet[2] = sz; }
                TwoBoneIK(knee, coronet, _model.Cannon, _model.Pastern, back, fetlock);
                // lower = knee + normalize(fetlock - knee) * cannon
                D3 along = D3.Normalize(new D3(fetlock[0] - knee[0], fetlock[1] - knee[1], fetlock[2] - knee[2]));
                double[] lower = _lower;
                lower[0] = knee[0] + along.X * _model.Cannon; lower[1] = knee[1] + along.Y * _model.Cannon; lower[2] = knee[2] + along.Z * _model.Cannon;
                int bone = 3 + leg * 3;
                // At rest the leg is as the model stands (its own joints over the hoof, HorseBaseData.Legs): the pieces a stride is laid with are longer than its own cannon and pastern, so a leg
                // straightened with them had its knee at the breast. The share goes with the simulation's (Mounted.PoseHorse), so the two come to the stand together.
                double stand = s.Up && !lame ? Math.Max(0, Math.Min(1, (StandsFrom - speed) / (StandsFrom - StandsAt))) * (1 - lifted) : 0;
                double cannon = 1, foot = 1;
                if (stand > 0)
                {
                    double[][] own = HorseBaseData.Legs[leg];
                    double[] end = _a2, sole = _b2;
                    D3 down = D3.Normalize(new D3(coronet[0] - fetlock[0], coronet[1] - fetlock[1], coronet[2] - fetlock[2]));
                    double length = _model.Pastern + _model.Hoof;
                    end[0] = fetlock[0] + down.X * length; end[1] = fetlock[1] + down.Y * length; end[2] = fetlock[2] + down.Z * length;
                    sole[0] = sx; sole[1] = sy; sole[2] = sz;
                    Toward(knee, own[1], own[3], sole, forward, W, stand);
                    Toward(lower, own[2], own[3], sole, forward, W, stand);
                    Toward(end, own[3], own[3], sole, forward, W, stand);
                    fetlock[0] = lower[0]; fetlock[1] = lower[1]; fetlock[2] = lower[2];
                    coronet[0] = end[0]; coronet[1] = end[1]; coronet[2] = end[2];
                    cannon = Apart(knee, lower) / _model.Cannon;
                    foot = Apart(fetlock, end) / length;
                }
                Lay(bone, root, knee, forward);
                Lay(bone + 1, knee, lower, forward);
                Lay(bone + 2, fetlock, coronet, forward);
                if (stand > 0) { Stretch(bone + 1, cannon); Stretch(bone + 2, foot); }
                Knees[leg * 3] = knee[0]; Knees[leg * 3 + 1] = knee[1]; Knees[leg * 3 + 2] = knee[2];
            }
            // updateBaseHorse: each upper leg from the model's own joint (on the trunk) to the knee, stretched to the joint's distance
            double fx = _frame[0], fy = _frame[1], fz = _frame[2];
            double fl = Math.Sqrt(fx * fx + fy * fy + fz * fz);
            if (fl == 0) fl = 1;
            double fs = 1 / fl;
            double[] fwd = _fwd, from = _from, to = _to;
            fwd[0] = fx * fs; fwd[1] = fy * fs; fwd[2] = fz * fs;
            for (int leg = 0; leg < 4; leg++)
            {
                double[] r = _model.Roots[leg];
                // Vector3.applyMatrix4 (frame.matrixWorld)
                double w = 1 / (_frame[3] * r[0] + _frame[7] * r[1] + _frame[11] * r[2] + _frame[15]);
                from[0] = (_frame[0] * r[0] + _frame[4] * r[1] + _frame[8] * r[2] + _frame[12]) * w;
                from[1] = (_frame[1] * r[0] + _frame[5] * r[1] + _frame[9] * r[2] + _frame[13]) * w;
                from[2] = (_frame[2] * r[0] + _frame[6] * r[1] + _frame[10] * r[2] + _frame[14]) * w;
                to[0] = Bones[(4 + leg * 3) * 16 + 12]; to[1] = Bones[(4 + leg * 3) * 16 + 13]; to[2] = Bones[(4 + leg * 3) * 16 + 14];
                Three.BaseFrame(from, to, fwd, _tmp);
                double dx = from[0] - to[0], dy = from[1] - to[1], dz = from[2] - to[2];
                Three.Scale(_stretch, 1, Math.Sqrt(dx * dx + dy * dy + dz * dz) / _model.Upper, 1);
                Skinning.Multiply(_tmp, 0, _stretch, 0, Bones, (3 + leg * 3) * 16);
            }
        }

        /// <summary>Three.js Skeleton.update: each bone's world matrix times its inverse, in doubles, stored as float32 (15 × 16).</summary>
        public void Matrices(float[] into, int to)
        {
            for (int bone = 0; bone < HorseModel.BoneCount; bone++)
            {
                Skinning.Multiply(Bones, bone * 16, _model.Inverses, bone * 16, _tmp, 0);
                for (int i = 0; i < 16; i++) into[to + bone * 16 + i] = (float)_tmp[i];
            }
        }
    }
}
