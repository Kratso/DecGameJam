using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Unity.Collections;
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
        public void PublicRecordsRoundTripInTheirFixedSize()
        {
            var body = new PublicBody
            {
                Id = 201, Generation = 3, Look = 11, Gesture = 2, Gestures = 255, ActionTick = 13645, Clip = -123456789, ClipTime = .5f,
                Hold = PublicBody.Pose.Carrying | PublicBody.Pose.Waiting | PublicBody.Pose.Spare, KioskPlace = 4,
                Position = new Vector3(-53.2f, 0, 38.2f), Yaw = 271
            };
            using var writer = new FastBufferWriter(64, Allocator.Temp);
            body.WriteMove(writer);
            Assert.AreEqual(PublicBody.MoveBytes, writer.Length);
            body.WriteFull(writer);
            Assert.AreEqual(PublicBody.MoveBytes + PublicBody.FullBytes, writer.Length);
            // The largest street, with three full records, must fit in one unfragmented packet.
            Assert.Less(9 + 3 * PublicBody.FullBytes + 85 * PublicBody.MoveBytes + MarketRoofs.Bytes, 1000);

            using var reader = new FastBufferReader(writer, Allocator.Temp);
            var move = new PublicBody();
            move.ReadMove(reader);
            var full = new PublicBody();
            full.ReadFull(reader);
            Assert.AreEqual((body.Id, body.Generation), (move.Id, move.Generation));
            Assert.Less(Vector3.Distance(body.Position, move.Position), .002f);
            Assert.AreEqual(body.Yaw, move.Yaw, .01f);
            Assert.AreEqual((body.Look, body.Hold, body.Gesture, body.Gestures, body.Clip),
                (full.Look, full.Hold, full.Gesture, full.Gestures, full.Clip));
            Assert.AreEqual(.5f, full.ClipTime, .01f);
            Assert.AreEqual(body.ActionTick, full.ActionTick);
            Assert.AreEqual(4, full.KioskPlace);
            Assert.AreEqual(ErrandProps.PaperContact, PublicBody.PaperTicks / (float)PlazaSession.TickRate);
            Assert.AreEqual(33, PublicBody.PaperTicks);
            Assert.AreEqual(reader.Length, reader.Position);
        }

        [Test]
        public void InputNeedsThisRoundANewSequenceAndARecentTick()
        {
            Assert.IsTrue(PlazaAvatar.Fresh(7, 7, 41, 42, 3, 15));
            Assert.IsTrue(PlazaAvatar.Fresh(7, 7, ushort.MaxValue, 0, 0, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(7, 6, 41, 42, 0, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(7, 7, 41, 41, 0, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(7, 7, 41, 40, 0, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(7, 7, 41, 42, 16, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(7, 7, 41, 42, -7, 15));
        }

        [TestCase(1, 0, 1, 1, false)]
        [TestCase(1, 1, 0, 1, false)]
        [TestCase(1, 1, 1, 12, false)]
        [TestCase(2, 1, 1, 1, false)]
        [TestCase(2, 2, 1, 1, true)]
        [TestCase(3, 2, 1, 1, false)]
        public void ACompleteBaselineHasDistinctVisitsAndKnownLooks(int count, int id, int generation, int look, bool valid)
        {
            using var writer = new FastBufferWriter(64, Allocator.Temp);
            writer.WriteValueSafe((byte)count);
            if (count > 1)
                new PublicBody { Id = 1, Generation = 1 }.WriteFull(writer);
            new PublicBody { Id = (byte)id, Generation = (byte)generation, Look = (byte)look }.WriteFull(writer);
            using var reader = new FastBufferReader(writer, Allocator.Temp);
            Assert.AreEqual(valid, PlazaStreet.ReadBaseline(reader, 12, out var bodies));
            Assert.AreEqual(valid ? count : 0, bodies?.Length ?? 0);
        }

        [Test]
        public void AnOldVisitCannotChangeOrRemoveItsReplacement()
        {
            var view = new StreetView();
            var first = new PublicBody { Id = 19, Generation = 255 };
            var next = new PublicBody { Id = 19, Generation = 1 };
            Assert.IsFalse(view.Start(0, 0, 0));
            Assert.IsTrue(view.Start(1, 10, 0));
            Assert.IsTrue(view.Show(10, first));
            Assert.IsFalse(view.Show(11, first));
            Assert.IsTrue(view.Change(12, first));
            Assert.IsFalse(view.Change(12, first));
            Assert.IsFalse(view.Hide(11, first.Id, first.Generation));
            Assert.IsTrue(view.Hide(13, first.Id, first.Generation));
            Assert.IsFalse(view.Change(14, first));
            Assert.IsTrue(view.Show(14, next));
            Assert.IsFalse(view.Show(15, first));
            Assert.IsFalse(view.Hide(16, first.Id, first.Generation));
            Assert.IsTrue(view.Change(17, next));
            view.Clear();
            Assert.IsFalse(view.Show(18, next));
        }

        [Test]
        public void PublicIdsAreShuffledAndNeverReturnUnderTheSameGeneration()
        {
            var ids = new BodyIds(new System.Random(40));
            var seen = new HashSet<(byte, byte)>();
            var order = new List<byte>();
            for (int i = 0; i < 255 * 3; ++i)
            {
                var (id, generation) = ids.Take();
                Assert.IsTrue(id != 0 && generation != 0 && seen.Add((id, generation)));
                order.Add(id);
                ids.Return(id);
            }
            Assert.AreEqual(255, new HashSet<byte>(order).Count);
            CollectionAssert.AreNotEqual(new byte[] { 1, 2, 3, 4, 5, 6 }, order.GetRange(0, 6));
        }

        [Test]
        public void AGuestIgnoresOldRoundsAndOvertakenPackets()
        {
            var view = new StreetView();
            Assert.IsTrue(view.Start(2, 100, 0));
            Assert.IsFalse(view.Start(2, 101, 0), "the same round twice");
            Assert.IsFalse(view.Start(1, 200, 0), "an older round");
            Assert.IsTrue(view.Advance(101, 0));
            Assert.IsFalse(view.Advance(101, 0));
            Assert.IsFalse(view.Advance(100, 0));
            view.Clear();
            Assert.IsFalse(view.Open);
            Assert.IsFalse(view.Start(2, 300, 0), "a late baseline must not reopen the round");
            Assert.IsTrue(view.Start(3, 300, 0));
            view.Forget();
            Assert.IsTrue(view.Start(1, 5, 0), "a new host counts from one");
        }

        [Test]
        public void StreetOpeningsAreOnlyAtTheFourEdges()
        {
            Assert.AreEqual(0, PlazaCrowd.StreetAt(new Vector3(3, 0, 32)));
            Assert.AreEqual(1, PlazaCrowd.StreetAt(new Vector3(0, 0, -31.5f)));
            Assert.AreEqual(2, PlazaCrowd.StreetAt(new Vector3(-47, 0, -6)));
            Assert.AreEqual(3, PlazaCrowd.StreetAt(new Vector3(47, 0, 0)));
            Assert.AreEqual(-1, PlazaCrowd.StreetAt(Vector3.zero));
            Assert.AreEqual(-1, PlazaCrowd.StreetAt(new Vector3(20, 0, 33)));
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
