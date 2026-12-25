using NUnit.Framework;

namespace Hacs.Viewer.Tests
{
    public sealed class LiveStartTests
    {
        [Test]
        public void TheStartPacketIsTheNamedFightsAsBeforeOrTheEntrys()
        {
            // (a named duel's start is byte for byte what LiveWatch wrote before: the recorded sessions are such starts)
            Assert.That(LiveStart.Json("duel-sengoku", 7, 0), Is.EqualTo("{\"fight\":\"duel-sengoku\",\"seed\":7,\"command\":{\"player\":0}}"));
            Assert.That(LiveStart.Json("duel-colosseum", 152, -1), Is.EqualTo("{\"fight\":\"duel-colosseum\",\"seed\":152}"));
            Assert.That(LiveStart.Json("{\"mode\":\"battle\",\"key\":\"port\"}", 3, 1), Is.EqualTo("{\"entry\":{\"mode\":\"battle\",\"key\":\"port\"},\"seed\":3,\"playAs\":1}"));
            Assert.That(LiveStart.Json("a\"b", 1, -1), Is.EqualTo("{\"fight\":\"a\\\"b\",\"seed\":1}"));
            // (a stage's own game, the story's: the request's object as it is, the seed put in)
            Assert.That(LiveStart.Json("{\"stage\":{\"story\":\"dunnottar\",\"save\":null}}", 1, 0), Is.EqualTo("{\"stage\":{\"story\":\"dunnottar\",\"save\":null},\"seed\":1}"));
        }
    }
}
