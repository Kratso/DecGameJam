using System;
using NUnit.Framework;
using UnityEngine;

namespace HumanosVsPalomas.Tests
{
    internal sealed class VoiceRosterTests
    {
        static Member Peer(ulong seat, ulong account) => new() { ClientId = seat, SteamId = account };

        [Test]
        public void VoiceMuteFollowsAnAccountAcrossDrawsAndEitherSideReconnecting()
        {
            var mutes = new VoiceMutes();
            mutes.Join(31);
            Assert.IsTrue(mutes.Toggle(Peer(1, 200)));
            Assert.IsTrue(mutes.Contains(Peer(1, 200)));
            Assert.IsTrue(mutes.Contains(Peer(8, 200)), "remote rejoined");
            Assert.IsFalse(mutes.Contains(Peer(1, 201)), "reused connection");
            mutes.Disconnect();
            mutes.Join(31);
            Assert.IsTrue(mutes.Contains(Peer(5, 200)), "listener rejoined");
            Assert.IsFalse(mutes.Toggle(Peer(5, 200)));
            Assert.IsFalse(mutes.Contains(Peer(1, 200)));
            mutes.Toggle(Peer(8, 200));
            mutes.Disconnect();
            mutes.Join(32);
            Assert.IsFalse(mutes.Contains(Peer(8, 200)), "other lobby");
            mutes.Join(31);
            Assert.IsFalse(mutes.Contains(Peer(8, 200)), "no account history");
        }

        [Test]
        public void VoiceConnectionFallbackCannotAliasAccountsOrAnotherSession()
        {
            var mutes = new VoiceMutes();
            mutes.Join(10);
            Assert.IsTrue(mutes.Toggle(Peer(0, 0)));
            Assert.IsTrue(mutes.Toggle(Peer(42, 0)));
            Assert.IsFalse(mutes.Contains(Peer(0, 42)));
            Assert.IsTrue(mutes.Toggle(Peer(1, 42)));
            Assert.IsFalse(mutes.Toggle(Peer(42, 0)));
            Assert.IsTrue(mutes.Contains(Peer(1, 42)));
            mutes.Disconnect();
            mutes.Join(10);
            Assert.IsFalse(mutes.Contains(Peer(0, 0)));
            mutes.Join(0);
            Assert.IsFalse(mutes.Contains(Peer(1, 42)));
            mutes.Toggle(Peer(3, 0));
            mutes.Disconnect();
            mutes.Join(0);
            Assert.IsFalse(mutes.Contains(Peer(3, 0)));
        }

        [TestCase(2, 0, 1)]
        [TestCase(3, 0, 1)]
        [TestCase(10, 0, 8f / 15)]
        [TestCase(0, 10, 8f / 15)]
        [TestCase(6, 8, 8f / 15)]
        [TestCase(0, 18, 0)]
        [TestCase(19, 0, 0)]
        public void VoiceLevelUsesTheWholeOffset(float x, float height, float level)
        {
            var a = new Vector3(7, 3, 19);
            var b = a + new Vector3(x, height, 0);
            Assert.AreEqual(level, ProximityVoice.Gain(a, b), .0001f);
            Assert.AreEqual(level, ProximityVoice.Gain(b, a), .0001f);
        }

        [Test]
        public void VoiceCannotPlayPrimedSpeechOrAcceptLatePacketsAfterMute()
        {
            using var encoder = new Opus.Encoder();
            using var buffer = new VoiceBuffer();
            var signal = new float[Opus.Samples];
            var packet = new byte[Opus.MaxBytes];
            for (int i = 0; i < signal.Length; ++i) signal[i] = .05f * Mathf.Sin(i * .05f);
            for (ushort sequence = 0; sequence < VoiceBuffer.Window; ++sequence)
            {
                int size = encoder.Encode(signal, packet);
                Assert.IsTrue(buffer.Offer(sequence, packet, size));
                Assert.IsFalse(buffer.Offer(sequence, packet, size));
            }
            var output = new float[Opus.Samples * 3];
            buffer.Read(output, 1, Opus.Rate);
            Assert.IsTrue(Array.Exists(output, x => Mathf.Abs(x) > .001f));
            buffer.Dispose();
            Assert.IsFalse(buffer.Offer(8, packet, encoder.Encode(signal, packet)));
            buffer.Read(output, 1, Opus.Rate);
            Assert.IsTrue(Array.TrueForAll(output, x => x == 0));
        }
    }
}
