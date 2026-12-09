// livesim.mjs's packets in C# (slice B4): the hello, and the bout's start, tick and stop (the next commit).
using System;
using System.Text;
using Hacs.Game.Frames;

namespace Hacs.Game.Host
{
    public sealed partial class LiveHost
    {
        private readonly HrplWriter _out = new HrplWriter(1 << 16);

        /// <summary>A packet begun in a fresh writer (its kind first), ended by <see cref="End"/>.</summary>
        private HrplWriter Begin() => _out.Reset();

        private void End(byte kind)
        {
            byte[] payload = _out.Done();
            _send(kind, payload, payload.Length);
        }

        private void TextPacket(byte kind, string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text);
            _send(kind, payload, payload.Length);
        }

        /// <summary>livesim.mjs:452-462 the hello: the protocol and HRPL versions, the load time, the runtime's names, the key map's JSON.</summary>
        private void SendHello()
        {
            HrplWriter o = Begin();
            o.U16(LivePackets.ProtocolVersion);
            o.U16(HrplHeaderRecords.Version);
            o.F64(0);
            o.Str(Runtime);
            o.Str("");
            o.Bytes(Encoding.UTF8.GetBytes(HostPad.KeyMapJson(_data.Play.C, _data.T)));
            End(LivePackets.Hello);
        }

        /// <summary>livesim.mjs:434 onPacket: a start, a tick or a stop.</summary>
        public void Receive(byte kind, byte[] payload, int length) => throw new NotImplementedException("B4: the bout's packets (the next commit)");
    }
}
