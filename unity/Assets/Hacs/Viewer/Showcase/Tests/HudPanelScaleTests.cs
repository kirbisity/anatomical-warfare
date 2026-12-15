using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hacs.Viewer.Showcase.Tests
{
    /// <summary>
    /// (round 31) <see cref="HudPanelScale"/>: a copy of the HUD's panel asset made ConstantPixelSize draws at the scale UI Toolkit's own
    /// ConstantPhysicalSize gives the asset (PanelSettingsUtility.ResolveScale, at the editor's screen dpi), and the rule at chosen dpi values.
    /// </summary>
    public class HudPanelScaleTests
    {
        private static float Resolve(PanelSettings settings)
        {
            Type utility = typeof(PanelSettings).Assembly.GetType("UnityEngine.UIElements.PanelSettingsUtility");
            MethodInfo resolve = utility?.GetMethod("ResolveScale", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(resolve, "PanelSettingsUtility.ResolveScale (UI Toolkit's own)");
            return (float)resolve.Invoke(null, new object[] { settings, new Vector2(1600, 900) });
        }

        [Test]
        public void PixelPanelScalesAsThePhysicalOne()
        {
            PanelSettings asset = Resources.Load<PanelSettings>("LiveHud/LiveHudPanel");
            Assert.AreEqual(PanelScaleMode.ConstantPhysicalSize, asset.scaleMode, "the HUD's asset is drawn at a constant physical size");
            var host = new GameObject("hud panel scale test");
            try
            {
                PanelSettings made = HudPanelScale.Load(host);
                Assert.AreEqual(PanelScaleMode.ConstantPixelSize, made.scaleMode);
                Assert.AreEqual(Resolve(asset), Resolve(made), 1e-6f, $"the scale at the editor's dpi ({Screen.dpi})");
                UnityEngine.Object.DestroyImmediate(made);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [TestCase(96f), TestCase(72f), TestCase(144f), TestCase(220f), TestCase(326f), TestCase(460f)]
        public void RuleAtADpi(float dpi)
        {
            // (ConstantPhysicalSize: the reference dpi over the dpi, divided by the scale; ConstantPixelSize: one over the scale)
            float physical = 96f / dpi / 1.25f;
            float pixel = 1f / HudPanelScale.PixelScale(dpi, 96f, 96f, 1.25f);
            Assert.AreEqual(physical, pixel, physical * 1e-6f);
            Assert.AreEqual(1.25f, HudPanelScale.PixelScale(0f, 96f, 96f, 1.25f), 1e-6f, "no dpi reported: the fallback's (96 over 96)");
        }
    }
}
