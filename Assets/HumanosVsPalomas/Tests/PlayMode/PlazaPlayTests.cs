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
                    Vector3 feet = PlazaRoom.SpawnPose(layout, bird, i, out _).position;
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

        IEnumerator WaitForStop()
        {
            float until = Time.realtimeSinceStartup + 6;
            while (game.Session.Online && Time.realtimeSinceStartup < until)
                yield return null;
            Assert.IsFalse(game.Session.Online);
        }
    }
}
