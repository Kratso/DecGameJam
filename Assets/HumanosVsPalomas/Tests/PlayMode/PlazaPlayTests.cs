using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed class PlazaPlayTests
    {
        TeamTest game;
        Scene market;

        [UnitySetUp]
        public IEnumerator OpenMarket()
        {
            yield return SceneManager.LoadSceneAsync("ElMercado", LoadSceneMode.Additive);
            market = SceneManager.GetSceneByName("ElMercado");
            SceneManager.SetActiveScene(market);
            TeamTest.Begin();
            yield return null;
            game = Object.FindAnyObjectByType<TeamTest>();
            Assert.IsTrue(game && game.Session);
        }

        [UnityTearDown]
        public IEnumerator CloseMarket()
        {
            if (game && game.Session.Online)
            {
                game.Session.Leave();
                yield return WaitForStop();
            }
            if (market.isLoaded)
                yield return SceneManager.UnloadSceneAsync(market);
            yield return null;
            Assert.IsFalse(NetworkManager.Singleton);
        }

        [UnityTest]
        public IEnumerator EveryPermittedTeamHasClearStarts()
        {
            var positions = new HashSet<Vector3>();
            var layout = game.Session.Layout;
            Physics.SyncTransforms();
            foreach (bool bird in new[] { false, true })
            {
                for (int i = 0; i < PlazaSession.Capacity - 1; ++i)
                {
                    Vector3 feet = PlazaRoom.SpawnPose(layout, bird, i).position;
                    Assert.IsTrue(positions.Add(feet), $"Duplicate spawn {feet}");
                    Assert.IsTrue(Physics.Raycast(feet + Vector3.up * .1f, Vector3.down, .2f),
                        $"No support at {feet}");
                    float radius = bird ? .12f : .28f;
                    Assert.IsFalse(Physics.CheckCapsule(feet + Vector3.up * (radius + .02f),
                        feet + Vector3.up * (bird ? .23f : 1.48f), radius), $"Blocked start at {feet}");
                }
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator OfflineTeamsStillUseTheirOwnControls()
        {
            game.Session.Join("not a lobby");
            Assert.IsFalse(game.Session.Online);
            game.Choose(TeamTest.Team.Human);
            Assert.IsTrue(game.Player.GetComponent<HumanControls>());
            var human = game.Player;
            game.Choose(TeamTest.Team.Paloma);
            Assert.IsTrue(game.Player.GetComponent<PigeonControls>());
            Assert.AreEqual(PigeonMotor.Mode.Perch, game.Player.GetComponent<PigeonMotor>().Current);
            yield return null;
            Assert.IsFalse(human);
            Assert.IsFalse(game.Session.Voice.Talking);
        }

        sealed class TestMicrophone : VoiceCapture.IDevice
        {
            public bool Available { get; set; }
            public int Position { get; set; }
            public bool Denied;
            public int Opens, Closes;

            public AudioClip Open()
            {
                ++Opens;
                if (Denied) throw new System.UnauthorizedAccessException();
                var clip = AudioClip.Create("Test microphone", Opus.Samples * 8, 2, Opus.Rate, false);
                var pcm = new float[clip.samples * 2];
                for (int i = 0; i < clip.samples; ++i)
                    pcm[i * 2] = (i / Opus.Samples + 1) / 8f;
                Assert.IsTrue(clip.SetData(pcm, 0));
                return clip;
            }

            public void Close() => ++Closes;
        }

        [UnityTest]
        public IEnumerator MicrophoneNeedsAFreshPressAndDropsOldSpeech()
        {
            var device = new TestMicrophone();
            var frames = new List<int>();
            var mic = new VoiceCapture(samples => frames.Add(Mathf.RoundToInt(samples[0] * 16)), device);
            mic.Tick(true, true, true);
            Assert.AreEqual("No microphone found", mic.Error);
            device.Available = true;
            device.Denied = true;
            mic.Tick(true, true, true);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual("Check microphone access", mic.Error);

            device.Denied = false;
            mic.Tick(false, true, true);
            mic.Tick(true, false, true);
            Assert.AreEqual(1, device.Opens);
            mic.Tick(true, true, true);
            Assert.IsTrue(mic.Recording);
            Assert.IsNull(mic.Error);
            device.Position = Opus.Samples;
            mic.Tick(true, false, true);
            device.Position = 7 * Opus.Samples;
            mic.Tick(true, false, true);
            device.Position = Opus.Samples;
            mic.Tick(true, false, true);
            CollectionAssert.AreEqual(new[] { 1, 6, 7, 8, 1 }, frames);
            mic.Tick(false, false, true);
            mic.Tick(true, false, true);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual(1, device.Closes);
            device.Position = 0;
            mic.Tick(true, true, true);
            mic.Tick(true, false, false);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual(2, device.Closes);
            mic.Tick(true, true, true);
            device.Position = -1;
            mic.Tick(true, false, true);
            Assert.IsFalse(mic.Recording);
            Assert.AreEqual(3, device.Closes);
            Assert.AreEqual(5, frames.Count);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ASecondBirdFindsItsOwnSpotOnABusyRoof()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var start = session.Perches[0];
            var bird = Object.Instantiate(session.Pigeon, start.position, start.rotation);
            bird.GetComponent<PigeonMotor>().PerchAt(start);
            bird.NetworkObject.SpawnAsPlayerObject(0, true);
            game.PauseControls();
            var other = Object.Instantiate(session.Pigeon, start.position + Vector3.up, start.rotation);
            var motor = other.GetComponent<PigeonMotor>();
            motor.TakeOff();
            var spot = PigeonControls.NearestPerch(motor, session.Perches, session);
            Assert.IsTrue(spot);
            Assert.AreNotSame(start, spot);
            Assert.AreEqual(.65f, Vector3.Distance(start.position, spot.position), .01f);
            Assert.IsTrue(motor.TryPerch(spot));
            Object.Destroy(other.gameObject);
            var first = bird.GetComponent<PigeonMotor>();
            first.TakeOff();
            Assert.IsTrue(session.IsFree(start));
            Assert.IsTrue(first.TryPerch(start));
            Assert.IsFalse(session.IsFree(start));
            yield return null;
        }

        [UnityTest]
        public IEnumerator CanHostLeaveAndHostAgainWithoutDuplicatePlayers()
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            for (int attempt = 0; attempt < 2; ++attempt)
            {
                session.StartSession(true, transport);
                yield return null;
                Assert.IsTrue(session.Manager.IsHost && session.Manager.IsConnectedClient);
                Assert.AreEqual(1, session.Room.Count);
                Assert.IsFalse(session.Room.CanDraw);
                session.Room.Draw();
                Assert.IsFalse(session.InRound);
                var avatar = Object.Instantiate(session.Human, session.Layout.HumanStarts[0].position, Quaternion.identity);
                avatar.NetworkObject.SpawnAsPlayerObject(NetworkManager.ServerClientId, true);
                yield return null;
                Assert.AreEqual(game.Player, avatar.gameObject);
                Assert.IsTrue(avatar.GetComponent<HumanControls>());
                Assert.AreEqual(1, session.Avatars.Count);
                Assert.IsFalse(session.Voice.Talking);
                session.Leave();
                yield return WaitForStop();
                Assert.AreEqual(0, session.Avatars.Count);
                Assert.IsFalse(game.Player);
                Assert.IsTrue(game.MenuOpen);
            }
            game.Choose(TeamTest.Team.Human);
            Assert.IsTrue(game.Player);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AHumanLeavesByAStreetAndComesBackAsSomebodyNew()
        {
            var session = game.Session;
            Assert.IsTrue(session.Crowd.Running, "solo crowd");
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            Assert.IsFalse(session.Crowd.Running);
            Assert.AreEqual(0, session.Crowd.People.Count, "empty plaza behind the lobby");

            // The one player stands in the south street, so nobody is left to watch the exits.
            var avatar = Object.Instantiate(session.Human, new Vector3(0, 0, -31.5f), Quaternion.identity);
            avatar.NetworkObject.CheckObjectVisibility = id => id == NetworkManager.ServerClientId;
            avatar.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            session.Street.OpenRound(session.Crowd, new List<PlazaAvatar> { avatar });
            int people = session.Street.Count;
            Assert.That(people, Is.InRange(25, 35), "20 + 4 + up to 10 neighbours and the player");
            var ids = new HashSet<byte>();
            foreach (var (body, _) in session.Street.Bodies())
                Assert.IsTrue(body.Id != 0 && ids.Add(body.Id));
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(avatar.Shown && avatar.CanLeave);
            foreach (var part in avatar.GetComponentsInChildren<Renderer>())
                Assert.IsFalse(part.enabled);
            byte before = IdOf(avatar);

            avatar.ActRpc(PlazaAvatar.Action.Street, default);
            Assert.AreEqual(PlazaAvatar.Stage.Leaving, avatar.Outing.Stage);
            Assert.IsFalse(avatar.GetComponent<HumanMotor>().enabled);
            yield return Until(() => avatar.Away, 30);
            Assert.IsFalse(avatar.Shown);
            Assert.AreEqual(PlazaAvatar.Tasks.None, avatar.Done, "no credit for leaving alone");
            yield return new WaitForSeconds(.2f);
            foreach (var (body, _) in session.Street.Bodies())
                Assert.AreNotEqual(before, body.Id);

            yield return Until(() => avatar.Outing.Stage == PlazaAvatar.Stage.None, 60);
            Assert.AreEqual(PlazaAvatar.Tasks.Street, avatar.Done);
            Assert.IsTrue(avatar.GetComponent<HumanMotor>().enabled && avatar.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(PlazaCrowd.Inside(avatar.transform.position));
            Assert.AreNotEqual(before, IdOf(avatar));
            Assert.IsFalse(avatar.CanLeave);

            session.Leave();
            yield return WaitForStop();
            Assert.AreEqual(0, session.Street.Count);
            Assert.IsTrue(session.Crowd.Running, "solo crowd again");
        }

        byte IdOf(PlazaAvatar avatar)
        {
            foreach (var (body, shown) in game.Session.Street.Bodies())
                if (shown == avatar.Shown)
                    return body.Id;
            Assert.Fail("The player is not in the street");
            return 0;
        }

        static IEnumerator Until(System.Func<bool> ready, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!ready() && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.IsTrue(ready());
        }

        IEnumerator WaitForStop()
        {
            float until = Time.realtimeSinceStartup + 6;
            while (game.Session.Online && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsFalse(game.Session.Online);
        }
    }
}
