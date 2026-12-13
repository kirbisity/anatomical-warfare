using UnityEngine;

namespace Hacs.Viewer
{
    /// <summary>
    /// A robot dog's look (robotdogview.js; reference-images machines/robots: quadruped-robot-yellow-forest-path-02, Spot;
    /// military-quadruped-robot-antenna-03, Vision 60): its body of shells round a frame with the sensor faces and hip motors, its legs' links, knee
    /// and rubber foot, and what it carries (Spot's arm, the Vision 60's rifle turret). Built in the robot's own frame (JS axes: x forward, y up, z left,
    /// the origin on the line of its body capsules), metres; the renderer lays the body on the physics' capsules and each leg's links from hip to knee to
    /// foot. The body is bevelled boxes (moulded covers) rather than the page's sharp ones, and the Vision 60 carries its antennas and sensor mast.
    /// </summary>
    public static class RobotDog
    {
        /// <summary>DOG_LOOK: each robot's paint (shell, frame and links, feet, the sensor glass, its lights).</summary>
        public readonly struct Paint
        {
            public readonly int Shell, Frame, Foot, Glass, Light;
            public Paint(int shell, int frame, int foot, int glass, int light) { Shell = shell; Frame = frame; Foot = foot; Glass = glass; Light = light; }
        }

        public static Paint PaintOf(string breed)
        {
            switch (breed)
            {
                case "spot": return new Paint(0xf2c21b, 0x1d1e22, 0x141414, 0x0c0d10, 0xffffff);
                // (the reference's Vision 60 is desert tan with black links; the page's olive drab is the kit's colour: kept, a touch lighter)
                case "vision60": return new Paint(0x5a6150, 0x24262a, 0x161616, 0x0c0d10, 0xff5a3c);
                default: return new Paint(0xc8ccd2, 0x2a2b2f, 0x1a1a1c, 0x0c0d10, 0x46b4ff);
            }
        }

        /// <summary>The body (JS axes, see the class): <paramref name="length"/> nose to tail, <paramref name="r"/> its capsules' radius, <paramref name="width"/> its breadth.</summary>
        public static MachineParts Body(string breed, float length, float r, float width, Paint paint)
        {
            var g = new MachineParts();
            var shell = new MachineParts.Finish(paint.Shell, 0.55f, 0f);
            var frame = new MachineParts.Finish(paint.Frame, 0.4f, 0.1f);
            var glass = new MachineParts.Finish(paint.Glass, 0.85f, 0f);
            var light = new MachineParts.Finish(paint.Light, 0.9f, 0f);
            // the trunk: a frame box, the shell over its top and ends
            g.Box(frame, new Vector3(length, r * 1.5f, width), Vector3.zero, null, 0.25f);
            g.Box(shell, new Vector3(length * 0.92f, r * 0.5f, width * 1.04f), new Vector3(0, r * 0.62f, 0), null, 0.45f);
            if (breed == "spot")
            {
                // Spot: the yellow top and its black belly; stereo cameras at the front and back faces and on its flanks
                for (int end = -1; end <= 1; end += 2)
                {
                    g.Box(shell, new Vector3(length * 0.18f, r * 1.2f, width * 0.9f), new Vector3(end * length * 0.46f, r * 0.1f, 0), Quaternion.Euler(0, 0, end * 8), 0.4f);
                    g.Box(glass, new Vector3(0.02f, r * 0.55f, width * 0.6f), new Vector3(end * length * 0.56f, r * 0.05f, 0), null, 0.2f);
                }
                for (int side = -1; side <= 1; side += 2) g.Box(glass, new Vector3(length * 0.5f, r * 0.5f, 0.012f), new Vector3(0, 0, side * width * 0.52f), null, 0.2f);
                g.Box(light, new Vector3(0.05f, 0.02f, 0.08f), new Vector3(length * 0.2f, r * 0.9f, 0), null, 0);
                // the arm's mount and its stowed cradle on the back
                g.Box(frame, new Vector3(length * 0.22f, r * 0.25f, width * 0.5f), new Vector3(length * 0.28f, r * 0.95f, 0), null, 0.3f);
            }
            else if (breed == "go2")
            {
                // Go2: the grey shell, the lidar dome under its chin, the camera face, a light strip; the battery's handle on its back
                g.Box(shell, new Vector3(length * 0.2f, r * 1.1f, width * 0.85f), new Vector3(length * 0.5f, r * 0.05f, 0), null, 0.45f);
                g.Ball(glass, r * 0.55f, new Vector3(length * 0.62f, -r * 0.35f, 0), new Vector3(1, 0.8f, 1));
                g.Box(glass, new Vector3(0.012f, r * 0.45f, width * 0.55f), new Vector3(length * 0.61f, r * 0.2f, 0), null, 0.2f);
                for (int side = -1; side <= 1; side += 2) g.Box(light, new Vector3(0.04f, 0.012f, 0.012f), new Vector3(length * 0.6f, r * 0.38f, side * width * 0.25f), null, 0);
                g.Box(frame, new Vector3(length * 0.3f, r * 0.3f, width * 0.5f), new Vector3(-length * 0.1f, r * 0.95f, 0), null, 0.3f);
            }
            else
            {
                // Vision 60: a long armoured box, chamfered ends, sensor heads fore and aft, a light at the nose; its flank plates; the radio mast's two
                // antennas and the sensor puck on its back (the reference's)
                for (int end = -1; end <= 1; end += 2)
                {
                    g.Box(shell, new Vector3(length * 0.16f, r * 1.1f, width * 0.9f), new Vector3(end * length * 0.5f, 0, 0), Quaternion.Euler(0, 0, end * 20), 0.3f);
                    g.Box(glass, new Vector3(0.02f, r * 0.4f, width * 0.5f), new Vector3(end * length * 0.6f, r * 0.05f, 0), null, 0.2f);
                }
                g.Box(light, new Vector3(0.03f, 0.02f, 0.05f), new Vector3(length * 0.61f, r * 0.35f, 0), null, 0);
                for (int side = -1; side <= 1; side += 2) g.Box(shell, new Vector3(length * 0.6f, r * 0.9f, 0.02f), new Vector3(0, 0, side * width * 0.53f), null, 0.3f);
                g.Box(frame, new Vector3(length * 0.25f, r * 0.35f, width * 0.6f), new Vector3(-length * 0.22f, r * 0.95f, 0), null, 0.3f);
                g.Drum(frame, r * 0.28f, r * 0.35f, new Vector3(-length * 0.05f, r * 1.0f, 0), 'y');
                for (int side = -1; side <= 1; side += 2)
                    g.Link(frame, new Vector3(-length * 0.3f, r * 1.1f, side * width * 0.12f), new Vector3(-length * 0.3f - side * 0.04f, r * 1.1f + 0.28f, side * width * 0.2f), 0.008f, 0.7f, 8);
            }
            return g;
        }

        /// <summary>A hip motor at a leg's root (JS axes in the body's frame, its axis across the body).</summary>
        public static void HipMotor(MachineParts g, Vector3 root, float legRadius, Paint paint) =>
            g.Drum(new MachineParts.Finish(paint.Frame, 0.4f, 0.1f), legRadius * 1.6f, legRadius * 2.2f, root + new Vector3(0, 0, Mathf.Sign(root.z) * legRadius * 0.6f), 'z');

        /// <summary>A unit link along y (0..1), radius r at its root and r * ends at its end, in a finish; scaled along y to its length when drawn.</summary>
        public static MachineParts UnitLink(MachineParts.Finish f, float r, float ends)
        {
            var g = new MachineParts();
            g.Tube(f, r, r * ends, 0, 1, 14);
            return g;
        }

        /// <summary>A ball (a knee, a foot) of radius r.</summary>
        public static MachineParts Knob(MachineParts.Finish f, float r)
        {
            var g = new MachineParts();
            g.Ball(f, r, Vector3.zero);
            return g;
        }

        /// <summary>The Vision 60's turret (JS axes: x along the gun, y up), centred on its trunnion: the receiver, the optic, the barrel and the can.</summary>
        public static MachineParts Turret()
        {
            var g = new MachineParts();
            var dark = new MachineParts.Finish(0x2b2f28, 0.4f, 0.1f);
            var steel = new MachineParts.Finish(0x3a3d40, 0.6f, 0.6f);
            var black = new MachineParts.Finish(0x111214, 0.7f, 0f);
            g.Box(dark, new Vector3(0.3f, 0.12f, 0.12f), new Vector3(0, 0, 0), null, 0.25f);
            g.Box(black, new Vector3(0.16f, 0.06f, 0.05f), new Vector3(0, 0.09f, 0), null, 0.3f);
            g.Link(steel, new Vector3(0.15f, 0, 0), new Vector3(0.6f, 0, 0), 0.012f, 1, 10);
            g.Link(steel, new Vector3(0.6f, 0, 0), new Vector3(0.75f, 0, 0), 0.022f, 1, 12);
            return g;
        }

        /// <summary>The turret's mount and yoke (JS axes, y up, x the gun's heading), from the robot's back up to the trunnion at <paramref name="height"/>.</summary>
        public static MachineParts TurretMount(float height)
        {
            var g = new MachineParts();
            var dark = new MachineParts.Finish(0x2b2f28, 0.4f, 0.1f);
            g.Drum(dark, 0.07f, 0.1f, new Vector3(0, 0.02f, 0), 'y');
            g.Box(dark, new Vector3(0.12f, Mathf.Max(0.06f, height), 0.16f), new Vector3(0, height / 2 + 0.01f, 0), null, 0.25f);
            return g;
        }

        /// <summary>Spot's gripper jaw (JS axes: x along the forearm).</summary>
        public static MachineParts Jaw(Paint paint)
        {
            var g = new MachineParts();
            var black = new MachineParts.Finish(paint.Frame, 0.4f, 0.1f);
            g.Box(black, new Vector3(0.12f, 0.035f, 0.05f), new Vector3(0.0f, 0.012f, 0), null, 0.3f);
            g.Box(black, new Vector3(0.1f, 0.02f, 0.045f), new Vector3(0.01f, -0.022f, 0), Quaternion.Euler(0, 0, 10), 0.3f);
            return g;
        }
    }
}
