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
            clock.Advance(50.2, 10.2, default);
            Assert.AreEqual(9.6, clock.Time, 1e-8);
            clock.Advance(51, 11, Countdown(3));
            Assert.AreEqual(11, clock.Time);
            Assert.AreEqual(330, clock.Tick);
        }

        [Test]
        public void CrossingFrameSplitsAtCutoffAndRedrawDoesNotRearmIt()
        {
            var clock = new GuestClock(0, 10);
            clock.Advance(0, 10, Countdown(4));
            clock.Advance(.9, 10.9, Countdown(4));
            clock.Advance(1.1, 15, Countdown(4));
            Assert.AreEqual(11.21, clock.Time, 1e-8);
            Assert.IsFalse(clock.Acquiring);
            clock.Advance(2.1, 18, default);
            clock.Advance(3.1, 19, Countdown(5));
            Assert.AreEqual(13.41, clock.Time, 1e-8);
            Assert.IsFalse(clock.Acquiring);
        }

        [Test]
        public void DelayedSyncCannotReverseTimerOrAgeTheNextInput()
        {
            var clock = new GuestClock(0, 10);
            var playing = new RoundState { Active = true, Stage = Phase.Playing };
            clock.Advance(0, 10, playing);
            Assert.IsFalse(clock.Acquiring);
            clock.Advance(.1, 9.4, playing);
            Assert.AreEqual(10.099, clock.Time, 1e-8);
            Assert.AreEqual(302, clock.Tick);
            Assert.IsTrue(PlazaAvatar.Fresh(1, 1, 1, 2, 309 - clock.Tick, 15));
            Assert.IsFalse(PlazaAvatar.Fresh(1, 1, 1, 2, 309 - 282, 15));
            clock.Advance(.1, 12, playing);
            clock.Advance(.05, 12, playing);
            Assert.AreEqual(10.099, clock.Time, 1e-8);
            clock.Advance(.2, 12, playing);
            Assert.AreEqual(10.209, clock.Time, 1e-8);
        }
    }
}
