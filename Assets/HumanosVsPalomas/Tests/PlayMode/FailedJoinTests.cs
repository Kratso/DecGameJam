using System.Collections;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator FailedJoinDuringAMatchExplainsAndLeavesItRunning() => RecoveryPair(KnockDuringAMatch);

        [UnityTest]
        public IEnumerator FailedJoinWithAnotherVersionExplainsAndCanRetry() => RecoveryPair(KnockWithAnotherVersion);

        [UnityTest]
        public IEnumerator FailedJoinCancelledAtAnyMomentLeavesNoSeat() => RecoveryPair(CancelTheJoin);

        static PlazaSession Knocker(PlazaSession guest, TeamTest game, out UnityTransport wire)
        {
            var late = new GameObject("Late guest").AddComponent<PlazaSession>();
            late.Setup(game, game.Session.Layout);
            wire = late.gameObject.AddComponent<UnityTransport>();
            var known = guest.GetComponent<UnityTransport>().ConnectionData;
            wire.SetConnectionData(known.Address, known.Port);
            return late;
        }

        IEnumerator Refused(PlazaSession late, UnityTransport wire, string message)
        {
            late.StartSession(false, wire);
            Assert.IsTrue(late.Online);
            float end = Time.realtimeSinceStartup + 12;
            while (late.Online)
            {
                Assert.AreNotEqual(PlazaSession.Phase.Connected, late.State);
                Assert.Less(Time.realtimeSinceStartup, end, "the refused player is stuck");
                yield return null;
            }
            Assert.AreEqual(message, late.Message);
            Assert.IsFalse(late.Room);
            Assert.IsNull(late.Clock);
            Assert.Zero(late.Avatars.Count);
            Assert.IsFalse(late.Manager.IsListening);
        }

        static IEnumerator Discard(PlazaSession late)
        {
            if (late.Online) late.Leave();
            yield return Until(() => !late.Online, 6);
            Object.Destroy(late.gameObject);
            yield return null;
        }

        IEnumerator KnockDuringAMatch(PlazaSession guest)
        {
            yield return StartRecoveryDraw(guest, false);
            var room = game.Session.Room;
            var late = Knocker(guest, game, out var wire);
            long before = game.Session.Live.Match.Now;
            yield return Refused(late, wire, "A match is already running. Try again when it ends.");
            Assert.AreEqual(2, room.Count);
            Assert.AreEqual(Phase.Playing, room.State.Stage);
            Assert.AreEqual(Phase.Playing, guest.Room.State.Stage);
            yield return Until(() => game.Session.Live.Match.Now > before, 6);
            room.ReturnToLobby();
            yield return Until(() => !guest.InRound, 5);
            late.StartSession(false, wire);
            yield return Until(() => late.State == PlazaSession.Phase.Connected && room.Count == 3, 8);
            yield return Discard(late);
            yield return Until(() => room.Count == 2, 8);
        }

        IEnumerator KnockWithAnotherVersion(PlazaSession guest)
        {
            var room = game.Session.Room;
            yield return Until(() => room.Count == 2, 8);
            var late = Knocker(guest, game, out var wire);
            // The first attempt creates the manager whose version the second one changes.
            late.StartSession(false, wire);
            late.Leave();
            yield return Until(() => !late.Online, 6);
            ++late.Manager.NetworkConfig.ProtocolVersion;
            LogAssert.ignoreFailingMessages = true;
            yield return Refused(late, wire, "Could not join. The host may have left or has a different game version.");
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(2, room.Count);
            --late.Manager.NetworkConfig.ProtocolVersion;
            late.StartSession(false, wire);
            yield return Until(() => late.State == PlazaSession.Phase.Connected && room.Count == 3, 8);
            yield return Discard(late);
        }

        IEnumerator CancelTheJoin(PlazaSession guest)
        {
            var room = game.Session.Room;
            yield return Until(() => room.Count == 2, 8);
            var late = Knocker(guest, game, out var wire);
            foreach (float wait in new[] { 0, .001f, .02f, .05f, .1f, .2f, .4f })
            {
                late.StartSession(false, wire);
                if (wait > 0) yield return new WaitForSecondsRealtime(wait);
                late.Leave();
                // Asking again too early must not break the cancellation.
                late.StartSession(false, wire);
                Assert.AreEqual(PlazaSession.Phase.Leaving, late.State, $"after {wait} s");
                yield return Until(() => !late.Online, 6);
                Assert.IsEmpty(late.Message);
                Assert.IsFalse(late.Room);
            }
            yield return Until(() => room.Count == 2, 8);
            late.StartSession(false, wire);
            yield return Until(() => late.State == PlazaSession.Phase.Connected && room.Count == 3, 8);
            yield return Discard(late);
        }
    }
}
