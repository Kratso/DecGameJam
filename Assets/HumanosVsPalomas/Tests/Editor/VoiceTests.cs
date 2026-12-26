using System;
using NUnit.Framework;
using UnityEngine;

namespace HumanosVsPalomas.Tests
{
    public sealed class VoiceTests
    {
        static float[] Tone()
        {
            var mono = new float[Opus.Samples];
            for (int i = 0; i < mono.Length; ++i)
                mono[i] = 0.4f * Mathf.Sin(2 * Mathf.PI * 400 * i / Opus.Rate);
            return mono;
        }

        [Test]
        public void LocalVoiceFadesAndEndsAtEighteenMetresInAnyDirection()
        {
            Assert.AreEqual(18, ProximityVoice.Range);
            Assert.AreEqual(1, ProximityVoice.Gain(Vector3.zero, Vector3.up * 3));
            Assert.AreEqual(0.5f, ProximityVoice.Gain(Vector3.zero, Vector3.right * 10.5f), 0.001f);
            Assert.AreEqual(0, ProximityVoice.Gain(Vector3.zero, Vector3.up * 18));
            Assert.AreEqual(0, ProximityVoice.Gain(Vector3.zero, Vector3.one * 11));
            Assert.AreEqual(0, ProximityVoice.Gain(Vector3.zero, Vector3.positiveInfinity));
        }

        [Test]
        public void VoiceBudgetLimitsBurstsButAllowsContinuousSpeech()
        {
            var budget = new ProximityVoice.Budget();
            for (int i = 0; i < 8; ++i)
                Assert.IsTrue(budget.Accept(0));
            Assert.IsFalse(budget.Accept(0));
            for (int i = 1; i < 500; ++i)
                Assert.IsTrue(budget.Accept(i / 50d));
        }

        [Test]
        public void StereoInputAtFortyFourKhzIsResampledAndMixedDown()
        {
            var input = new float[882 * 2];
            for (int i = 0; i < 882; ++i)
                input[2 * i] = i / 881f;
            float[] mono = new float[960];
            VoiceCapture.ToMono(input, 2, mono);
            Assert.AreEqual(0f, mono[0]);
            Assert.AreEqual(.25f, mono[480], .001f);
            Assert.AreEqual(.5f, mono[959], .001f);
        }

        [Test]
        public void InvalidSizesStopBeforeNativeCalls()
        {
            Assert.IsFalse(Opus.ValidPacket(null, 10));
            Assert.IsFalse(Opus.ValidPacket(new byte[5], 6));
            Assert.IsFalse(Opus.ValidPacket(new byte[8], -1));
            Assert.IsFalse(Opus.ValidPacket(new byte[8], 0));
            Assert.IsFalse(Opus.ValidPacket(new byte[161], 161));
        }

#if UNITY_EDITOR_WIN
        [Test]
        public void NativeOpusRoundTripsTwentyMillisecondMonoFrames()
        {
            Assert.IsTrue(Opus.Available());
            Assert.AreEqual(48000, Opus.Rate);
            Assert.AreEqual(960, Opus.Samples);
            Assert.AreEqual(24000, Opus.Bitrate);
            Assert.AreEqual(160, Opus.MaxBytes);
            using var encoder = new Opus.Encoder();
            using var decoder = new Opus.Decoder();
            var mono = Tone();
            var pcm = new float[Opus.Samples];
            var packet = new byte[Opus.MaxBytes];
            long total = 0;
            for (int i = 0; i < Opus.FramesPerSecond; ++i)
            {
                int size = encoder.Encode(mono, packet);
                Assert.That(size, Is.InRange(1, Opus.MaxBytes));
                Assert.IsTrue(Opus.ValidPacket(packet, size));
                Assert.IsTrue(decoder.Decode(packet, size, pcm));
                total += size;
            }
            Assert.That(total, Is.InRange(500L, 5000L));
            Assert.Greater(Array.FindAll(pcm, sample => Math.Abs(sample) > .05f).Length, 400);
            Assert.IsTrue(decoder.Decode(null, 0, pcm));
            Assert.IsFalse(decoder.Decode(packet, packet.Length + 1, pcm));
            Assert.IsFalse(Opus.ValidPacket(new byte[] { 0x80 }, 1)); // 2.5 ms
            Assert.IsFalse(Opus.ValidPacket(new byte[] { 0xfc }, 1)); // stereo
            TestContext.WriteLine($"Opus mono, 1 s = {total} bytes");
        }

        [Test]
        public void TalkerFollowsTheCameraAndUsesTheFrontChannels()
        {
            var offset = new Vector3(3, 0, 0);
            Assert.AreEqual(0, VoiceSpeaker.StereoPosition(offset, Vector3.forward));
            Assert.AreEqual(0, VoiceSpeaker.StereoPosition(Vector3.zero, Vector3.right));
            using var encoder = new Opus.Encoder();
            var packet = new byte[Opus.MaxBytes];
            int size = encoder.Encode(Tone(), packet);
            foreach (int side in new[] { -1, 1 })
            {
                float pan = VoiceSpeaker.StereoPosition(offset, Vector3.right * side);
                Assert.AreEqual(side, pan);
                using var buffer = new VoiceBuffer();
                Assert.IsTrue(buffer.Offer(0, packet, size));
                var mix = new float[3 * Opus.Samples * 6];
                buffer.Read(mix, 6, Opus.Rate, pan);
                int channel = side > 0 ? 1 : 0;
                Assert.IsTrue(Array.Exists(mix, sample => sample > .05f));
                for (int i = 0; i < mix.Length; ++i)
                    if (i % 6 != channel && mix[i] != 0)
                        Assert.Fail($"Unexpected sample on channel {i % 6}");
            }
        }

        [Test]
        public void AReorderedStartAndLongGapKeepAlreadyBufferedSpeech()
        {
            using var encoder = new Opus.Encoder();
            using var buffer = new VoiceBuffer();
            var packet = new byte[Opus.MaxBytes];
            var mono = Tone();
            int size = encoder.Encode(mono, packet);
            Assert.IsTrue(buffer.Offer(0, packet, size));
            Assert.IsTrue(buffer.Offer(65535, packet, size));
            Assert.IsTrue(buffer.Offer(4, packet, size));
            Assert.IsFalse(buffer.Offer(65532, packet, size)); // Would replace 4.
            var mix = new float[Opus.Samples];
            buffer.Read(mix, 1, Opus.Rate);
            buffer.Read(mix, 1, Opus.Rate);
            for (int i = 0; i < 5; ++i)
            {
                buffer.Read(mix, 1, Opus.Rate);
                // Opus may fade concealed frames to silence. The real frame
                // after the gap must be audible without waiting for another.
                if (i < 2 || i == 4)
                    Assert.IsTrue(Array.Exists(mix, sample => Math.Abs(sample) > .01f), $"frame {i}");
            }
            Assert.IsFalse(buffer.Offer(3, packet, size));
        }

        [Test]
        public void PlayoutReordersWrapsConcealsLossAndStops()
        {
            using var buffer = new VoiceBuffer();
            using var encoder = new Opus.Encoder();
            var packet = new byte[Opus.MaxBytes];
            var mono = Tone();
            int size = encoder.Encode(mono, packet);
            Assert.IsTrue(buffer.Offer(65534, packet, size));
            Assert.IsTrue(buffer.Offer(0, packet, size));
            Assert.IsTrue(buffer.Offer(65535, packet, size));
            Assert.IsFalse(buffer.Offer(0, packet, size));
            var mix = new float[Opus.Samples * 2];
            for (int i = 0; i < 2; ++i)
            {
                buffer.Read(mix, 2, Opus.Rate);
                Assert.IsTrue(Array.TrueForAll(mix, sample => sample == 0));
            }
            for (int i = 0; i < 3; ++i)
            {
                buffer.Read(mix, 2, Opus.Rate);
                Assert.IsTrue(Array.Exists(mix, sample => sample > 0.05f));
            }
            Assert.IsFalse(buffer.Offer(65535, packet, size));
            Assert.IsTrue(buffer.Offer(2, packet, size)); // 1 lost
            buffer.Read(mix, 2, Opus.Rate);
            Assert.IsTrue(Array.Exists(mix, sample => Math.Abs(sample) > .01f));
            buffer.Read(mix, 2, Opus.Rate);
            Assert.IsTrue(Array.Exists(mix, sample => sample > .05f));
            for (int i = 0; i < 4; ++i)
                buffer.Read(mix, 2, 44100);
            Assert.IsTrue(Array.TrueForAll(mix, sample => sample == 0));
            Assert.IsTrue(buffer.Offer(23, packet, size));
            buffer.Dispose();
            Assert.IsFalse(buffer.Offer(24, packet, size));
            buffer.Read(mix, 2, Opus.Rate);
            Assert.IsTrue(Array.TrueForAll(mix, sample => sample == 0));
        }
#endif
    }
}
