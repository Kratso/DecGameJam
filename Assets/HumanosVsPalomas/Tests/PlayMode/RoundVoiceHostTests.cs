using System.Collections;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator RoundVoiceOnlyTheCurrentHostDrawCanOwnTheDevice()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var channel = session.Voice;
            var device = new TestMicrophone { Available = true };
            var seats = new ulong[] { 0, 1, 2 };
            MatchRound Play(ushort draw)
            {
                var match = new MatchRound(draw, 12, seats, 1, null);
                foreach (var seat in seats) match.Loaded(draw, seat, 12);
                match.Step(draw, match.Starts);
                return match;
            }

            var first = Play(1);
            Assert.AreEqual(ProximityVoice.Channel, channel.ActiveChannel);
            var old = channel.ForDraw(first, device);
            var original = channel.ActiveChannel;
            Assert.AreNotEqual(ProximityVoice.Channel, original);
            channel.FollowDraw(3);
            Assert.AreEqual(original, channel.ActiveChannel, "only the host ledger may select a host draw");
            channel.Muted = true;
            old.Tick(1, true, false, true, true);
            Assert.IsTrue(channel.Talking, "incoming mute must not block sending");
            yield return null;
            Assert.IsTrue(channel.Talking, "the live poll must not close synthetic input");

            var next = Play(2);
            var now = channel.ForDraw(next, device);
            Assert.AreNotEqual(original, channel.ActiveChannel, "a late packet must miss the new draw");
            Assert.IsFalse(channel.Talking);
            Assert.IsTrue(channel.Muted);
            Assert.IsFalse(old.CanRelay(1, 1, 0));
            now.Tick(2, true, false, false, true);
            Assert.IsFalse(channel.Talking);
            now.Tick(2, true, false, true, true);
            first.Abort(MatchRound.Stop.Departure);
            Assert.IsTrue(channel.Talking, "late end from old draw");
            session.Leave();
            Assert.AreEqual(ProximityVoice.Channel, channel.ActiveChannel);
            Assert.IsFalse(channel.Talking);
            Assert.IsFalse(now.CanRelay(2, 1, 0));
            now.Tick(2, true, false, true, true);
            Assert.AreEqual(2, device.Opens);
            Assert.AreEqual(2, device.Closes);
            next.Abort(MatchRound.Stop.Departure);
            yield return WaitForStop();
        }
    }
}
