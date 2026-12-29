using System.Collections;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator GuestClockSurvivesRedrawAndRestartsOnReconnect() =>
            RecoveryPair(CheckGuestClock);

        IEnumerator CheckGuestClock(PlazaSession guest)
        {
            var host = game.Session;
            yield return StartRecoveryDraw(guest, false);
            Assert.IsNull(host.Clock);
            Assert.AreEqual(host.Manager.ServerTime.Time, host.MatchTime);
            var clock = guest.Clock;
            Assert.IsFalse(clock.Acquiring);
            Assert.AreEqual(clock.Time, guest.MatchTime);
            Assert.AreEqual(clock.Tick, guest.MovementTick);
            double first = guest.MatchTime;
            host.Room.ReturnToLobby();
            yield return Until(() => !guest.InRound && guest.Avatars.Count == 0, 5);
            Assert.AreEqual(guest.Manager.ServerTime.Tick, guest.MovementTick);
            yield return StartRecoveryDraw(guest, true);
            Assert.AreSame(clock, guest.Clock);
            Assert.IsFalse(clock.Acquiring);
            Assert.Greater(guest.MatchTime, first);
            guest.Leave();
            yield return Until(() => !guest.Online && host.Room.Count == 1 && !host.InRound, 8);
            Assert.IsNull(guest.Clock);
            guest.StartSession(false, guest.GetComponent<UnityTransport>());
            yield return Until(() => guest.State == PlazaSession.Phase.Connected, 8);
            Assert.AreNotSame(clock, guest.Clock);
            Assert.IsTrue(guest.Clock.Acquiring);
            Assert.AreEqual(guest.Manager.ServerTime.Time, guest.MatchTime, .05);
        }
    }
}
