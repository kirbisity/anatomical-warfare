using System.Collections;
using System.Reflection;
using Hacs.Game.Frames;
using Hacs.Viewer.Audio;
using NUnit.Framework;
using UnityEngine;

namespace Hacs.Viewer.Tests
{
    /// <summary>What the player's sound hears of a live fight's packets (HacsAudio.HearPacket).</summary>
    public class SoundPacketTests
    {
        /// <summary>All but a fight's first packet come as a typed frame with no JSON: they are read, and their events arrive (12-25: every one of them was lost).</summary>
        [Test]
        public void ATypedPacketWithNoJson_IsHeard()
        {
            var go = new GameObject("sound packet test");
            try
            {
                HacsAudio audio = go.AddComponent<HacsAudio>();
                const BindingFlags own = BindingFlags.Instance | BindingFlags.NonPublic;
                MethodInfo hear = typeof(HacsAudio).GetMethod("HearPacket", own);
                Assert.IsNotNull(hear);
                var typed = new SoundFrame { TakesEvents = true, HasEvents = true, Time = 2.5 };
                for (int i = 0; i < 3; i++) typed.Events.Add(new CueEvent());
                hear.Invoke(audio, new object[] { null, typed, 1.0 });
                hear.Invoke(audio, new object[] { null, typed, double.NaN });
                Assert.AreEqual(2, audio.Packets);
                Assert.AreEqual(6, ((ICollection)typeof(HacsAudio).GetField("_events", own).GetValue(audio)).Count);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
