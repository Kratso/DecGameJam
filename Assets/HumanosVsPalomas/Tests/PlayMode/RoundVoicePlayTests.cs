using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    internal sealed class RoundVoicePlayTests
    {
        sealed class Device : VoiceCapture.IDevice
        {
            public bool Available => true;
            public int Opens, Closes;
            public int Position { get; set; }
            public AudioClip Open()
            {
                ++Opens;
                Position = 0;
                var clip = AudioClip.Create("Synthetic input", 8 * Opus.Samples, 1, Opus.Rate, false);
                var samples = new float[clip.samples];
                for (int i = 0; i < samples.Length; ++i) samples[i] = i % 2 == 0 ? .05f : -.05f;
                Assert.IsTrue(clip.SetData(samples, 0));
                return clip;
            }
            public void Close() => ++Closes;
        }

        static MatchRound Playing(ushort id, bool reverse = false)
        {
            var seats = reverse ? new ulong[] { 0, 1, 2 } : new ulong[] { 1, 0, 2 };
            var match = new MatchRound(id, 17, seats, 1, null);
            foreach (var seat in seats) match.Loaded(id, seat, 17);
            match.Step(id, match.Starts);
            return match;
        }

        [UnityTest]
        public IEnumerator RoundVoiceDropsPendingFramesAndRequiresAFreshPressAtEveryInterruption()
        {
            var match = Playing(1);
            var device = new Device();
            int frames = 0, stops = 0;
            float[] last = null;
            var input = new VoiceCapture(samples => { ++frames; last = samples; }, device);
            using var voice = new RoundVoice(match, 0, input, () => ++stops, _ => { }, () => { });
            foreach (var reason in new[] { "focus", "overlay", "menu", "release" })
            {
                voice.Tick(1, true, false, false, true);
                Assert.IsFalse(input.Recording);
                voice.Tick(1, true, false, true, true);
                Assert.IsTrue(input.Recording);
                Assert.AreEqual(stops, frames, "replayed pending speech");
                device.Position = Opus.Samples;
                voice.Tick(1, true, false, false, true);
                Assert.AreEqual(stops + 1, frames);
                Assert.Greater(last[0], 0);
                device.Position += Opus.Samples;
                match.SetMenu(1, 0, reason == "menu");
                voice.Tick(1, reason != "focus", reason == "overlay", false, reason != "release");
                Assert.IsFalse(input.Recording, reason);
                Assert.Zero(last[0]);
                Assert.AreEqual(stops, frames, "pending frame escaped");
                match.SetMenu(1, 0, false);
                voice.Tick(1, true, false, false, true);
                Assert.IsFalse(input.Recording);
                Assert.AreEqual(device.Opens, device.Closes);
                yield return null;
            }
            Assert.AreEqual(4, stops);
            Assert.AreEqual(4, frames);
        }

        [UnityTest]
        public IEnumerator RoundVoiceDeathDisposesPlaybackBeforeRedrawAndStaleCallbacksCannotRestartIt()
        {
            var device = new Device();
            var input = new VoiceCapture(_ => Assert.Fail("Unexpected capture"), device);
            var first = Playing(1);
            int resets = 0;
            var source = VoiceSpeaker.Create();
            using var old = new RoundVoice(first, 0, input, () => { }, _ => Assert.Fail(), () =>
            {
                ++resets;
                if (source) source.Stop();
            });
            try
            {
                using var encoder = new Opus.Encoder();
                var packet = new byte[Opus.MaxBytes];
                int size = encoder.Encode(new float[Opus.Samples], packet);
                Assert.Greater(size, 0);
                source.Offer(1, packet, size, 1);
                old.Tick(1, true, false, true, true);
                Assert.IsTrue(input.Recording);
                var dive = new Dive(1, 1, 1);
                Assert.AreEqual(Rejection.None, first.Release(dive));
                first.Step(1, first.Now + 1, new[] { new Impact(dive, Contact.Human, 0) });
                Assert.AreEqual(Phase.Playing, first.Stage);
                Assert.IsFalse(input.Recording);
                Assert.AreEqual(1, resets);
                Assert.IsFalse(old.CanRelay(1, 0, 2) || old.CanRelay(1, 1, 0));
                Assert.IsTrue(old.CanRelay(1, 1, 2));
                old.Tick(1, true, false, true, true);
                Assert.IsFalse(input.Recording);
                yield return null;
                Assert.IsFalse(source);
                first.Step(1, first.Deadline);
                var next = Playing(2, true);
                using var current = new RoundVoice(next, 0, input, () => { }, _ => { }, () => ++resets);
                current.Tick(2, true, false, false, true);
                current.Tick(1, true, false, true, true);
                Assert.IsFalse(input.Recording);
                current.Tick(2, true, false, true, true);
                old.Tick(1, false, true, false, false);
                Assert.IsTrue(input.Recording);
                next.Abort(Stop.Departure);
                Assert.IsFalse(input.Recording);
                Assert.AreEqual(2, device.Opens);
                Assert.AreEqual(2, device.Closes);
            }
            finally
            {
                if (source) source.Stop();
            }
        }

        [UnityTest]
        public IEnumerator RoundVoiceAlternatingRolesAlwaysStartAndEndSilent()
        {
            var device = new Device();
            var input = new VoiceCapture(_ => Assert.Fail(), device);
            int cleared = 0;
            for (ushort id = 1; id <= 10; ++id)
            {
                var game = Playing(id, (id & 1) == 0);
                using var voice = new RoundVoice(game, 0, input, () => { }, _ => { }, () => ++cleared);
                voice.Tick(id, true, false, false, true);
                Assert.IsFalse(input.Recording);
                voice.Tick(id, true, false, true, true);
                Assert.IsTrue(input.Recording);
                if (game.ForOwner(0).Bird) game.Abort(Stop.Cancelled);
                else game.Step(id, game.Deadline);
                Assert.IsFalse(input.Recording);
                Assert.AreEqual(id, cleared);
                yield return null;
            }
            Assert.AreEqual(10, device.Closes);
        }
    }
}
