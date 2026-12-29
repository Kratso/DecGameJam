using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.TestTools;
using Bus = HumanosVsPalomas.MarketLevels.Bus;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        static AudioSource[] Sources(MarketAudio audio) => audio.GetComponentsInChildren<AudioSource>(true);
        static AudioSource[] Strip(MarketAudio audio, Bus bus) =>
            Sources(audio).Where(s => s.outputAudioMixerGroup == audio.Levels.Group(bus)).ToArray();

        [UnityTest]
        public IEnumerator MarketAudioFollowsPlay()
        {
            var audio = game.GetComponent<MarketAudio>();
            Assert.IsNotNull(audio);
            var people = game.Session.Crowd.People;
            Assert.IsNotEmpty(people);
            Assert.IsTrue(people.All(w => w.Actor.GetComponents<MarketStride>().Length == 1));
            var loops = Sources(audio).Where(s => s.loop).ToArray();
            Assert.AreEqual(6, loops.Length);
            Assert.IsTrue(loops.All(s => s.clip && s.volume == 0 && !s.playOnAwake && s.outputAudioMixerGroup));
            var clips = Resources.LoadAll<AudioClip>("MarketAudio");
            Assert.AreEqual(13, clips.Length);
            Assert.IsTrue(clips.All(c => c.frequency == 48000 && c.samples > 0));
            Assert.AreEqual(6, clips.Count(c => c.name.StartsWith("Step") && c.channels == 1 && c.length < .4f));

            game.Session.enabled = false;
            game.Choose(TeamTest.Team.Human);
            yield return null;
            yield return null;
            Assert.IsTrue(game.Player.GetComponent<MarketStride>());
            Assert.IsFalse(game.MenuOpen);
            Assert.IsTrue(Strip(audio, Bus.Music).Single().volume > 0);
            Assert.IsTrue(Strip(audio, Bus.Coast).Where(s => s.loop).All(s => s.volume > 0));
            Assert.IsTrue(Strip(audio, Bus.Crowd).Any(s => s.volume > 0));
            var feet = game.Player.transform.position;
            int first = audio.Step(feet, false, -1);
            Assert.That(first, Is.InRange(0, 3));
            Assert.AreNotEqual(first, audio.Step(feet, false, first));
            Assert.AreEqual(-1, audio.Step(feet + Vector3.right * 12, true, -1));
            game.EndLocalPlay();
            game.Session.enabled = true;
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(loops.All(s => s.volume == 0 && !s.isPlaying));
            Assert.AreEqual(-1, audio.Step(Vector3.zero, false, -1));
        }

        [UnityTest]
        public IEnumerator MarketAudioPlacesTheSquareAndProtectsNearFootContacts()
        {
            game.Session.enabled = false;
            game.Choose(TeamTest.Team.Human);
            var audio = game.GetComponent<MarketAudio>();
            // Inject the exact foot contacts below. Do not let a random passing
            // neighbour spend that same distance budget on the previous frame.
            game.Session.Crowd.Close();
            var sources = Sources(audio);
            Assert.IsTrue(sources.All(s => s.outputAudioMixerGroup && s.dopplerLevel == 0 && !s.playOnAwake));
            Assert.AreEqual(0, Strip(audio, Bus.Music).Single().spatialBlend);
            Assert.AreEqual(3, Strip(audio, Bus.Crowd).Select(s => s.transform.position).Distinct().Count());
            Assert.IsTrue(Strip(audio, Bus.Crowd).All(s => s.spatialBlend > .9f));
            Assert.IsTrue(Strip(audio, Bus.Props).Single().spatialBlend == 1);
            var body = game.Player.GetComponent<CharacterController>();
            body.enabled = false;
            game.Player.GetComponent<HumanMotor>().enabled = false;
            game.Player.transform.position = new Vector3(0, 0, -9);
            yield return new WaitForSeconds(.85f);
            var chatter = Strip(audio, Bus.Crowd);
            Assert.Greater(chatter[1].volume, chatter[0].volume * 3);
            float below = chatter.Sum(s => s.volume);
            float air = sources.Single(s => s.clip && s.clip.name == "Wind").volume;
            var at = audio.Listener.position;
            int sample = audio.Step(at + Vector3.right * 6, false, -1);
            Assert.That(sample, Is.InRange(0, 3));
            Assert.AreEqual(-1, audio.Step(at - Vector3.right * 6, false, -1), "distant duplicate within budget");
            Assert.That(audio.Step(at, true, -1), Is.InRange(4, 5), "two personal channels stay available");
            var shoes = Strip(audio, Bus.Footsteps);
            Assert.That(shoes.Count(s => s.spatialBlend == 1), Is.EqualTo(4));
            Assert.That(shoes.First(s => s.spatialBlend == 1 && s.clip).transform.position.x, Is.EqualTo(6).Within(.02f));
            Assert.Greater(shoes[0].volume, shoes.First(s => s.spatialBlend == 1 && s.clip).volume * 3);
            game.Player.transform.position += Vector3.up * 12;
            yield return new WaitForSeconds(.48f);
            Assert.Less(chatter.Sum(s => s.volume), below * .4f);
            Assert.Greater(sources.Single(s => s.clip && s.clip.name == "Wind").volume, air * 1.8f);
            game.Choose(TeamTest.Team.Paloma);
            yield return null;
            yield return null;
            Assert.IsFalse(shoes.Any(s => s.isPlaying));
            game.Session.enabled = true;
        }

        [UnityTest]
        public IEnumerator MarketAudioReservesWingsAndOnlyDucksACommittedDive()
        {
            game.Session.enabled = false;
            game.Choose(TeamTest.Team.Paloma);
            game.Player.GetComponent<PigeonControls>().enabled = false;
            var bird = game.Player.GetComponent<PigeonMotor>();
            var audio = game.GetComponent<MarketAudio>();
            yield return new WaitForSeconds(.84f);
            var music = Strip(audio, Bus.Music).Single();
            float full = music.volume;
            var wings = Strip(audio, Bus.Wings);
            Assert.AreEqual(3, wings.Length);
            Assert.IsTrue(wings.Skip(1).All(s => s.spatialBlend == 1));
            Assert.AreEqual(0, wings[0].volume);
            bird.TakeOff();
            Hover(bird, new Vector3(-5, 11, 0));
            yield return null;
            yield return null;
            Assert.Greater(wings[0].volume, .2f);
            Assert.IsTrue(bird.Aim(bird.transform.position + new Vector3(3, -14, 0), out _));
            yield return null;
            Assert.AreEqual(0, audio.Rush);
            Assert.That(music.volume, Is.EqualTo(full).Within(.01f));
            bird.ReleaseDive();
            Assert.AreEqual(PigeonMotor.Mode.Dive, bird.Current);
            yield return new WaitForSeconds(.12f);
            Assert.Greater(audio.Rush, .5f);
            Assert.Less(music.volume, full * .82f);
            yield return new WaitForSeconds(2);
            Assert.That(music.volume, Is.EqualTo(full).Within(.01f));
            game.EndLocalPlay();
            game.Session.enabled = true;
        }

        [UnityTest]
        public IEnumerator MarketAudioScreensOtherStepsBehindSolidScenery()
        {
            game.Session.enabled = false;
            game.Choose(TeamTest.Team.Human);
            game.Session.Crowd.Close();
            var actor = game.Player;
            actor.GetComponent<CharacterController>().enabled = false;
            actor.GetComponent<HumanMotor>().enabled = false;
            // Keep this test above the art, independent of the current building layout.
            actor.transform.position = new Vector3(0, 27, 0);
            var position = actor.transform.position + Vector3.right * 3;
            var audio = game.GetComponent<MarketAudio>();
            yield return new WaitForSeconds(.85f);
            int sample = audio.Step(position, false, -1);
            Assert.That(sample, Is.InRange(0, 3));
            var source = Strip(audio, Bus.Footsteps).First(s => s.spatialBlend == 1 && s.clip);
            float open = source.volume;
            Assert.Greater(source.GetComponent<AudioLowPassFilter>().cutoffFrequency, 5000);
            yield return new WaitForSeconds(.5f);
            var wall = new GameObject("Solid scenery test").AddComponent<BoxCollider>();
            try
            {
                wall.transform.position = actor.transform.position + new Vector3(1.5f, 1, 0);
                wall.size = new Vector3(.3f, 2, 1);
                Physics.SyncTransforms();
                int blocked = audio.Step(position, false, sample);
                Assert.That(blocked, Is.InRange(0, 3));
                Assert.AreNotEqual(sample, blocked);
                source = Strip(audio, Bus.Footsteps).First(s => s.clip && s.clip.name == "Step" + blocked);
                Assert.Less(source.volume, open * .4f);
                Assert.Less(source.GetComponent<AudioLowPassFilter>().cutoffFrequency, 1500);
            }
            finally
            {
                Object.Destroy(wall.gameObject);
                game.EndLocalPlay();
                game.Session.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator MarketAudioSettingsVoiceDuckAndRestore()
        {
            game.Session.enabled = false;
            game.Choose(TeamTest.Team.Human);
            var audio = game.GetComponent<MarketAudio>();
            var levels = audio.Levels;
            var mixer = Resources.Load<AudioMixer>("Market");
            foreach (Bus bus in System.Enum.GetValues(typeof(Bus)))
            {
                Assert.AreSame(mixer, levels.Group(bus).audioMixer, bus.ToString());
                Assert.IsTrue(mixer.GetFloat(bus + "dB", out _), bus.ToString());
            }
            yield return new WaitForSeconds(.84f);
            float initial = Strip(audio, Bus.Music).Single().volume;
            var talker = VoiceSpeaker.Create();
            Assert.AreSame(levels.Group(Bus.Voice), talker.GetComponent<AudioSource>().outputAudioMixerGroup);
            talker.Stop();
            audio.HeardSpeech();
            yield return new WaitForSeconds(.17f);
            Assert.Greater(audio.Speech, .65f);
            Assert.Less(Strip(audio, Bus.Music).Single().volume, initial * .86f);
            yield return new WaitForSeconds(.76f);
            Assert.That(Strip(audio, Bus.Music).Single().volume, Is.EqualTo(initial).Within(.01f));
            levels.Level(Bus.Voice, 0);
            audio.HeardSpeech();
            yield return new WaitForSeconds(.17f);
            Assert.AreEqual(0, audio.Speech);
            levels.Reset();
            audio.BeginAdjustment();
            Assert.IsTrue(game.MenuOpen && audio.Adjusting);
            levels.Level(Bus.Music, 0);
            yield return null;
            Assert.IsTrue(mixer.GetFloat("MusicdB", out float zero));
            Assert.That(zero, Is.EqualTo(-80).Within(.01f));
            Assert.IsFalse(levels.Muted(Bus.World));
            Assert.IsTrue(mixer.GetFloat("FootstepsdB", out float shoes));
            levels.Level(Bus.Footsteps, 1);
            yield return null;
            Assert.IsTrue(mixer.GetFloat("FootstepsdB", out float raised));
            Assert.That(raised - shoes, Is.EqualTo(3).Within(.05f));
            levels.Level(Bus.Master, 0);
            Assert.IsTrue(levels.Muted(Bus.Voice));
            levels.Reset();
            yield return null;
            Assert.IsTrue(mixer.GetFloat("MusicdB", out float restored));
            Assert.Greater(restored, -20);
            Assert.IsTrue(mixer.GetFloat("FootstepsdB", out float back));
            Assert.That(back, Is.EqualTo(shoes).Within(.01f));
            audio.EndAdjustment(true);
            Assert.IsFalse(game.MenuOpen || audio.Adjusting);
            game.ShowMenu(true);
            yield return new WaitForSecondsRealtime(.35f);
            Assert.IsFalse(Sources(audio).Any(s => s.isPlaying));
            game.ShowMenu(false);
            yield return new WaitForSeconds(.35f);
            Assert.Greater(Strip(audio, Bus.Music).Single().volume, 0);
            game.Session.enabled = true;
        }
    }
}
