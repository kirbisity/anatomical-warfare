using System;

namespace Hacs.Menu
{
    /// <summary>
    /// Photo mode's camera: an eye flown freely about a fight held still. Moves go where it looks, along the ground's plane, up and down apart; it keeps over the ground and within
    /// reach of where it began. Unity's axes (y up; yaw 0 looks along +z, turning to the right), metres and radians. Plain, so its rules are tested without a scene.
    /// </summary>
    public sealed class PhotoCam
    {
        public const double Reach = 80, Over = 0.15, Highest = 45, PitchMost = 1.5, FovLeast = 12, FovMost = 75;
        /// <summary>Its speed (m/s) at full throw: walking pace near, and the faster one asked for.</summary>
        public const double Slow = 3.2, Fast = 14;

        public double X, Y, Z, Yaw, Pitch, Fov = 50;
        private double _x0, _z0, _vx, _vy, _vz;

        /// <summary>Begins where a camera stands, looking the way it looks (its forward direction).</summary>
        public void Begin(double x, double y, double z, double forwardX, double forwardY, double forwardZ, double fov)
        {
            X = _x0 = x;
            Y = y;
            Z = _z0 = z;
            double length = Math.Sqrt(forwardX * forwardX + forwardY * forwardY + forwardZ * forwardZ);
            Yaw = Math.Atan2(forwardX, forwardZ);
            Pitch = length > 0 ? Clamp(Math.Asin(Clamp(forwardY / length, -1, 1)), -PitchMost, PitchMost) : 0;
            Fov = Clamp(fov, FovLeast, FovMost);
            _vx = _vy = _vz = 0;
        }

        /// <summary>Turns it (radians: right and up positive); a long lens turns slower, as a hand holding one does.</summary>
        public void Turn(double right, double up)
        {
            double share = Fov / 50;
            Yaw += right * share;
            Pitch = Clamp(Pitch + up * share, -PitchMost, PitchMost);
        }

        /// <summary>Nearer (over 1) or wider (under 1) by the lens.</summary>
        public void Zoom(double by) { if (by > 0) Fov = Clamp(Fov / by, FovLeast, FovMost); }

        /// <summary>Flown for <paramref name="dt"/> seconds: ahead, to the right and up, each -1 to 1, eased in and out. <paramref name="ground"/>: the ground's height where it would stand.</summary>
        public void Fly(double ahead, double right, double up, bool fast, double dt, Func<double, double, double> ground)
        {
            double speed = fast ? Fast : Slow, sin = Math.Sin(Yaw), cos = Math.Cos(Yaw);
            double ease = 1 - Math.Exp(-9 * Math.Max(0, dt));
            _vx += ((sin * ahead + cos * right) * speed - _vx) * ease;
            _vy += (up * speed * 0.7 - _vy) * ease;
            _vz += ((cos * ahead - sin * right) * speed - _vz) * ease;
            double x = X + _vx * dt, z = Z + _vz * dt, away = Math.Sqrt((x - _x0) * (x - _x0) + (z - _z0) * (z - _z0));
            if (away > Reach)
            {
                x = _x0 + (x - _x0) * Reach / away;
                z = _z0 + (z - _z0) * Reach / away;
            }
            double floor = ground != null ? ground(x, z) + Over : Over;
            X = x;
            Z = z;
            Y = Clamp(Y + _vy * dt, floor, Math.Max(floor, floor + Highest));
        }

        /// <summary>The way it looks.</summary>
        public void Forward(out double x, out double y, out double z)
        {
            x = Math.Sin(Yaw) * Math.Cos(Pitch);
            y = Math.Sin(Pitch);
            z = Math.Cos(Yaw) * Math.Cos(Pitch);
        }

        private static double Clamp(double v, double least, double most) => v < least ? least : v > most ? most : v;
    }
}
