using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator MarketAudioFollowsPlay()
        {
            var audio = game.GetComponent<MarketAudio>();
            Assert.IsNotNull(audio);
            var loops = game.GetComponents<AudioSource>().Where(s => s.loop).ToArray();
            Assert.AreEqual(4, loops.Length);
            Assert.IsTrue(loops.All(s => s.clip && s.volume == 0 && !s.playOnAwake));
            var clips = Resources.LoadAll<AudioClip>("MarketAudio");
            Assert.AreEqual(13, clips.Length);
            Assert.IsTrue(clips.All(c => c.frequency == 48000 && c.samples > 0));
            Assert.AreEqual(6, clips.Count(c => c.name.StartsWith("Step") && c.channels == 1));

            // Batch mode has no focused Game view. Isolate solo playback from auto-pause.
            game.Session.enabled = false;
            game.Choose(TeamTest.Team.Human);
            yield return null;
            yield return null;
            Assert.IsTrue(game.Player.GetComponent<MarketStride>());
            Assert.IsFalse(game.MenuOpen);
            foreach (var source in loops)
                Assert.Greater(source.volume, 0, source.clip.name);
            int first = audio.Step(game.Player.transform.position, false, -1);
            Assert.That(first, Is.InRange(0, 3));
            Assert.AreNotEqual(first, audio.Step(game.Player.transform.position, false, first));
            Assert.AreEqual(-1, audio.Step(game.Player.transform.position + Vector3.right * 12, true, -1));

            game.EndLocalPlay();
            game.Session.enabled = true;
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(loops.All(s => s.volume == 0 && !s.isPlaying));
            Assert.AreEqual(-1, audio.Step(Vector3.zero, false, -1));
        }
    }
}
