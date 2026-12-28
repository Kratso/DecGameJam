using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    internal sealed class VoiceRecoveryTests
    {
        sealed class Device : VoiceCapture.IDevice
        {
            public bool Available { get; set; }
            public int Opens, Closes;
            public AudioClip Clip;
            public bool Denied, FailedRead, FailedClose, Empty, Short;
            public int Position => FailedRead ? throw new InvalidOperationException() : Opus.Samples;

            public AudioClip Open()
            {
                ++Opens;
                if (Denied) throw new UnauthorizedAccessException();
                if (Empty) return null;
                return Clip = AudioClip.Create("Synthetic voice", Opus.Samples * (Short ? 1 : 8),
                    1, Opus.Rate, false);
            }

            public void Close()
            {
                ++Closes;
                if (FailedClose) throw new UnityException("Detached device");
            }
        }

        [UnityTest]
        public IEnumerator VoiceRecoveryClosesALostClipAndWaitsForANewPress()
        {
            var device = new Device { Available = true };
            int sent = 0;
            var input = new VoiceCapture(_ => ++sent, device);
            input.Tick(true, true, true);
            Assert.AreEqual(1, sent);
            UnityEngine.Object.Destroy(device.Clip);
            yield return null;
            device.FailedClose = true;
            input.Tick(true, false, true);
            Assert.AreEqual(1, device.Closes);
            Assert.AreEqual("Check microphone access", input.Error);
            Assert.IsFalse(input.Recording);
            device.FailedClose = false;
            input.Tick(true, false, true);
            Assert.AreEqual(1, device.Opens);
            input.Tick(true, true, true);
            Assert.IsNull(input.Error);
            Assert.AreEqual(2, sent);
            device.FailedRead = true;
            input.Tick(true, false, true);
            Assert.IsFalse(input.Recording);
            Assert.AreEqual(2, device.Closes);
            device.FailedRead = false;
            input.Tick(true, false, true);
            Assert.AreEqual(2, sent);
            input.Tick(true, true, true);
            Assert.IsNull(input.Error);
            Assert.AreEqual(3, sent);
            input.Stop();
            input.Stop();
            Assert.AreEqual(3, device.Closes);
        }

        [UnityTest]
        public IEnumerator VoiceRecoveryHandlesAbsentDeniedEmptyAndShortInputWithoutSending()
        {
            var device = new Device();
            var input = new VoiceCapture(_ => Assert.Fail("Unexpected audio"), device);
            input.Tick(true, true, true);
            Assert.AreEqual("No microphone found", input.Error);
            device.Available = true;
            device.Denied = true;
            input.Tick(true, true, true);
            Assert.AreEqual("Check microphone access", input.Error);
            Assert.Zero(device.Closes);
            device.Denied = false;
            device.Empty = true;
            input.Tick(true, true, true);
            Assert.IsFalse(input.Recording);
            Assert.AreEqual(1, device.Closes);
            device.Empty = false;
            device.Short = true;
            input.Tick(true, true, true);
            Assert.IsFalse(input.Recording);
            Assert.AreEqual(2, device.Closes);
            Assert.AreEqual(3, device.Opens);
            yield return null;
        }
    }
}
