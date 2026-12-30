using NUnit.Framework;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.Tests
{
    public sealed class GuestClockTests
    {
        static RoundState Countdown(ushort draw) =>
            new() { Active = true, Draw = draw, Stage = Phase.Countdown };

        [Test]
        public void LateStartCatchesUpWithinOneSecondWithoutOvershooting()
        {
            var clock = new GuestClock(50, 9.2);
            clock.Advance(50.2, 10.2, default, 0);
            Assert.AreEqual(9.6, clock.Time, 1e-8);
            clock.Advance(51, 11, Countdown(3), 3);
            Assert.AreEqual(11, clock.Time);
            Assert.AreEqual(330, clock.Tick);
        }

        [Test]
        public void CrossingFrameSplitsAtCutoffAndRedrawDoesNotRearmIt()
        {
            var clock = new GuestClock(0, 10);
            clock.Advance(0, 10, Countdown(4), 4);
            clock.Advance(.9, 10.9, Countdown(4), 4);
            clock.Advance(1.1, 15, Countdown(4), 4);
            Assert.AreEqual(11.21, clock.Time, 1e-8);
            Assert.IsFalse(clock.Acquiring);
            clock.Advance(2.1, 18, default, 0);
            clock.Advance(3.1, 19, Countdown(5), 5);
            Assert.AreEqual(13.41, clock.Time, 1e-8);
            Assert.IsFalse(clock.Acquiring);
        }

        [Test]
        public void PreviousRoomStateCannotEndCatchUpOnReconnect()
        {
            var clock = new GuestClock(0, 10);
            var old = new RoundState { Active = true, Draw = 2, Stage = Phase.Playing };
            clock.Advance(.1, 10.1, old, 0);
            clock.Advance(.2, 10.2, old, 3);
            clock.Advance(.3, 10.3, Countdown(3), 3);
            clock.Advance(1.2, 12, Countdown(3), 3);
            Assert.IsTrue(clock.Acquiring);
            Assert.AreEqual(12, clock.Time);
            clock.Advance(1.4, 12.2, Countdown(3), 3);
            Assert.IsFalse(clock.Acquiring);
        }

        [Test]
        public void DelayedSyncCannotReverseTimerOrAgeTheNextInput()
        {
            var clock = new GuestClock(0, 10);
            var playing = new RoundState { Active = true, Draw = 1, Stage = Phase.Playing };
            clock.Advance(0, 10, playing, 1);
            Assert.IsFalse(clock.Acquiring);
            clock.Advance(.1, 9.4, playing, 1);
            Assert.AreEqual(10.099, clock.Time, 1e-8);
            Assert.AreEqual(302, clock.Tick);
            Assert.IsTrue(PlazaAvatar.Fresh(1, 1, 1, 2, 309 - clock.Tick, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(1, 1, 1, 2, 309 - 282, 15));
            clock.Advance(.1, 12, playing, 1);
            clock.Advance(.05, 12, playing, 1);
            Assert.AreEqual(10.099, clock.Time, 1e-8);
            clock.Advance(.2, 12, playing, 1);
            Assert.AreEqual(10.209, clock.Time, 1e-8);
        }
    }
}
