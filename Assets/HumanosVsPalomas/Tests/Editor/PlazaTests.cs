using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.Tests
{
    public sealed class PlazaTests
    {
        [Test]
        public void LobbyRequiresOneOfEachTeamAndAtMostTwelve()
        {
            Assert.AreEqual(12, PlazaSession.Capacity);
            Assert.AreEqual(30, PlazaSession.TickRate);
            for (int players = 0; players <= 13; ++players)
                for (int birds = 0; birds <= 13; ++birds)
                    Assert.AreEqual(players >= 2 && players <= 12 && birds > 0 && birds < players,
                        PlazaRoom.ValidTeams(players, birds), $"players={players}, pigeons={birds}");
        }

        [Test]
        public void OnlySteamLobbyIdentitiesCanBeJoined()
        {
            const string lobby = "109775241012345678";
            Assert.IsTrue(SteamLobby.TryInvite(new[] { "game", "+connect_lobby", lobby }, out var id));
            Assert.AreEqual(lobby, id.ToString());
            foreach (string invalid in new[] { "0", "7", "-1", "76561198000000003", "10abc", "18446744073709551616" })
                Assert.IsFalse(SteamLobby.TryLobbyId(invalid, out _), invalid);
            Assert.IsFalse(SteamLobby.TryInvite(new[] { "+connect_lobby" }, out _));
            Assert.IsFalse(SteamLobby.TryInvite(new[] { "+connect", lobby }, out _));
        }

        [Test]
        public void ServerRejectsImpossibleMovementAndAim()
        {
            Assert.IsTrue(PlazaAvatar.ValidInput(Vector3.forward, -1, new Vector3(110, 30, -85)));
            Assert.IsFalse(PlazaAvatar.ValidInput(Vector3.one, 0, default));
            Assert.IsFalse(PlazaAvatar.ValidInput(default, 1.1f, default));
            Assert.IsFalse(PlazaAvatar.ValidInput(default, float.NaN, default));
            Assert.IsFalse(PlazaAvatar.ValidInput(default, 0, Vector3.positiveInfinity));
            Assert.IsFalse(PlazaAvatar.ValidInput(default, 0, Vector3.right * 201));
        }

        [Test]
        public void RegisteredVariantsKeepTheirSourceAndStableNetworkIdentity()
        {
            var ids = new HashSet<uint>();
            foreach (var name in new[] { "PlazaRoom", "OnlineHuman", "OnlinePigeon" })
            {
                var prefab = Resources.Load<GameObject>(name);
                Assert.IsTrue(prefab, name);
                var obj = prefab.GetComponent<NetworkObject>();
                Assert.IsTrue(obj && obj.PrefabIdHash != 0 && ids.Add(obj.PrefabIdHash), name);
                StringAssert.Contains($"  GlobalObjectIdHash: {obj.PrefabIdHash}",
                    File.ReadAllText(AssetDatabase.GetAssetPath(prefab)));
                Assert.AreEqual(0, GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab));
                if (name == "PlazaRoom")
                {
                    Assert.IsTrue(prefab.GetComponent<PlazaRoom>());
                    continue;
                }

                var source = PrefabUtility.GetCorrespondingObjectFromSource(prefab);
                Assert.AreEqual(name.Substring(6), source.name);
                Assert.IsNull(source.GetComponent<NetworkObject>());
                Assert.IsTrue(prefab.GetComponent<PlazaAvatar>());
                var sync = prefab.GetComponent<NetworkTransform>();
                Assert.IsTrue(sync.Interpolate && sync.UseUnreliableDeltas);
                Assert.IsFalse(sync.UseHalfFloatPrecision);
                Assert.AreEqual(.05f, sync.PositionMaxInterpolationTime);
                Assert.AreEqual(.05f, sync.RotationMaxInterpolationTime);
                Assert.AreEqual(NetworkTransform.AuthorityModes.Server, sync.AuthorityMode);
                var animation = prefab.GetComponent<NetworkAnimator>();
                Assert.AreEqual(prefab.GetComponent<Animator>(), animation.Animator);
                Assert.IsTrue(animation.Animator.runtimeAnimatorController);
                Assert.AreEqual(NetworkAnimator.AuthorityModes.Server, animation.AuthorityMode);
            }
        }
    }
}
