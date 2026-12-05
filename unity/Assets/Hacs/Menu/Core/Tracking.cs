using System.Globalization;

namespace Hacs.Menu
{
    /// <summary>
    /// CSS `letter-spacing` in em for a label. USS letter-spacing renders at about a twentieth of the CSS strength in Unity 6, so the
    /// tracking is carried in the text instead, as the rich text tag `&lt;cspace&gt;`, which spaces as CSS does.
    /// </summary>
    public static class Tracking
    {
        /// <summary>The text wrapped to be spaced `em` ems at `fontSize` px; the text as it is when either is not above zero.</summary>
        public static string Apply(string text, float em, float fontSize) =>
            em > 0f && fontSize > 0f ? "<cspace=" + (em * fontSize).ToString("0.###", CultureInfo.InvariantCulture) + "px>" + text + "</cspace>" : text;
    }
}
