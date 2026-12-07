using System;
using NUnit.Framework;
using UnityEngine;
using Hacs.Viewer.Showcase.Fx;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// Slice V3d: the flesh's dent against the page's own spring (src/soft.js): SoftShell.dentLocal's first velocity and update's step, run here as the page writes
    /// them, at a step fine enough to be the spring's true motion; and the carrying of a blow's point to the bind pose (render.js showImpact).
    /// </summary>
    public class FleshDentTests
    {
        // soft.js update, a vertex at the dent's very point (falloff 1), stepped `steps` times of dt
        private static double Stepped(double impulse, double firmness, double seconds, double dt)
        {
            double omega = 15 + (34 - 15) * firmness;
            double depth = Math.Min(0.05, impulse * 0.0016 * (1.6 - firmness));
            double stiffness = omega * omega, damping = 2 * 0.22 * omega;
            double offset = 0, velocity = -depth * omega;
            int steps = (int)Math.Round(seconds / dt);
            for (int i = 0; i < steps; i++)
            {
                velocity += (-stiffness * offset - damping * velocity) * dt;
                offset += velocity * dt;
            }
            return offset;
        }

        [Test]
        public void The_dent_is_the_pages_spring_rung_out()
        {
            foreach (double firmness in new[] { 0.2, 0.55, 1.0 })
                foreach (double impulse in new[] { 4.0, 12.0, 60.0 })
                    foreach (double t in new[] { 0.02, 0.05, 0.1, 0.2, 0.4, 0.8 })
                        Assert.AreEqual(Stepped(impulse, firmness, t, 1e-6), FleshDent.Offset(impulse, firmness, t), 2e-6, $"firmness {firmness}, impulse {impulse}, at {t} s");
        }

        [Test]
        public void A_blow_goes_in_first_then_rings_back_out_and_is_never_deeper_than_the_most()
        {
            // (firm muscle: omega 34, the quarter turn at about 0.047 s; inward is negative)
            Assert.Less(FleshDent.Offset(12, 1, 0.03), -0.003);
            Assert.Greater(FleshDent.Offset(12, 1, 0.12), 0);
            Assert.AreEqual(0, FleshDent.Offset(12, 1, 0), 1e-12);
            Assert.AreEqual(0, FleshDent.Offset(12, 1, FleshDent.Lasts + 0.01), 0);
            for (double t = 0; t < 1; t += 0.005) Assert.LessOrEqual(Math.Abs(FleshDent.Offset(1000, 0.2, t)), FleshDent.MaxDent);
            // (the softest flesh's last ring, where a blow is let go)
            Assert.Less(Math.Abs(FleshDent.Offset(1000, 0.2, FleshDent.Lasts)), 1e-4);
        }

        [Test]
        public void A_point_is_carried_to_the_bind_pose_through_the_bone_it_lies_by()
        {
            var bind = new BoneFrame[Rig.BoneCount];
            var now = new BoneFrame[Rig.BoneCount];
            for (int b = 0; b < Rig.BoneCount; b++)
            {
                // every bone far off but the chest: upright in the bind pose, and now moved and turned a quarter about the height
                var far = new D3(100 + b, 0, 0);
                bind[b] = new BoneFrame { Origin = far, X = new D3(1, 0, 0), Y = new D3(0, 1, 0), Z = new D3(0, 0, 1), End = D3.Add(far, new D3(0, 0.3, 0)) };
                now[b] = bind[b];
            }
            bind[Rig.Chest] = new BoneFrame { Origin = new D3(0, 1.2, 0), X = new D3(1, 0, 0), Y = new D3(0, 1, 0), Z = new D3(0, 0, 1), End = new D3(0, 1.5, 0) };
            now[Rig.Chest] = new BoneFrame { Origin = new D3(3, 1.0, 2), X = new D3(0, 0, 1), Y = new D3(0, 1, 0), Z = new D3(-1, 0, 0), End = new D3(3, 1.3, 2) };
            // a point 0.1 m along the chest's x, 0.2 up it and 0.05 along its z, in the JS world; Unity's point has z mirrored
            var js = new D3(3 + 0 * 0.1 - 1 * 0.05, 1.0 + 0.2, 2 + 1 * 0.1);
            Vector3 rest = FleshDent.ToRest(now, bind, new Vector3((float)js.X, (float)js.Y, -(float)js.Z));
            Assert.AreEqual(0.1f, rest.x, 1e-5f);
            Assert.AreEqual(1.4f, rest.y, 1e-5f);
            Assert.AreEqual(-0.05f, rest.z, 1e-5f);
        }
    }
}
