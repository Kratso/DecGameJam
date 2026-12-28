using System.Collections.Generic;
using NUnit.Framework;
using static HumanosVsPalomas.RoundAwnings;

namespace HumanosVsPalomas.Tests
{
    public sealed class AwningTests
    {
        const long Epoch = 8000000123;
        MatchRound match;
        RoundAwnings roofs;

        void Open(int seed, ushort draw = 1)
        {
            match = new MatchRound(draw, Epoch, new ulong[] { 1, 0 }, 1, null);
            roofs = new RoundAwnings(match, seed);
            Assert.IsFalse(roofs.TrySample(match.Now, out _));
            match.Loaded(draw, 1, Epoch);
            match.Loaded(draw, 0, Epoch + 4);
            Assert.IsFalse(roofs.TrySample(match.Now, out _));
        }

        Frame At(int elapsed)
        {
            long tick = match.Starts + elapsed;
            match.Step(match.Id, tick);
            Assert.IsTrue(roofs.TrySample(tick, out var state));
            return state;
        }

        [Test]
        public void AwningClockHasEightExchangesAndNoWarningForZero()
        {
            Open(53);
            var view = new View(match.Id);
            var masks = new[] { 57, 43, 46, 30, 23, 53, 57, 43, 46 };
            int warnings = 0, exchanges = 0;
            for (int tick = 0; tick < MatchRound.PlayTicks; ++tick)
            {
                var state = At(tick);
                int pair = tick / 600;
                bool warning = pair < 8 && tick % 600 >= 450;
                Assert.AreEqual(masks[pair], state.Mask);
                Assert.AreEqual(warning, state.Warning);
                Assert.AreEqual(2 * pair + (warning ? 1 : 0), state.Version);
                switch (view.Apply(state))
                {
                    case View.Change.Restored: Assert.Zero(tick); break;
                    case View.Change.Warning:
                        Assert.AreEqual(450 + 600 * warnings++, tick);
                        Assert.AreEqual(match.Now + 150, state.SwitchAt);
                        Assert.IsTrue(state.Covers(state.Retract));
                        Assert.IsFalse(state.Covers(state.Extend));
                        Assert.AreEqual(state.SwitchAt, roofs.CoveredUntil(state.Retract));
                        break;
                    case View.Change.Exchange:
                        Assert.AreEqual(600 * ++exchanges, tick);
                        Assert.AreEqual(match.Now, state.SwitchAt);
                        Assert.IsFalse(state.Covers(state.Retract));
                        Assert.IsTrue(state.Covers(state.Extend));
                        break;
                }
            }
            Assert.AreEqual(8, warnings);
            Assert.AreEqual(8, exchanges);
            Assert.IsFalse(roofs.TrySample(match.Deadline, out _));
            match.Step(match.Id, match.Deadline);
            Assert.AreEqual(MatchRound.Result.Draw, match.Outcome);
            Assert.Zero(roofs.CoveredUntil(1));
            Assert.IsFalse(roofs.TrySample(match.Now, out _));
        }

        [Test]
        public void AwningShuffleReachesAllFifteenOpeningsAndNeverStarvesAStall()
        {
            var openings = new HashSet<byte>();
            for (int seed = 0; seed < 150; ++seed)
            {
                Open(seed);
                var previous = At(0);
                openings.Add(previous.Mask);
                var replica = new RoundAwnings(match, seed);
                var seen = new HashSet<int>();
                for (int step = 1; step <= 8; ++step)
                {
                    var next = At(step * 600);
                    Assert.IsTrue(replica.TrySample(match.Now, out var same));
                    Assert.AreEqual(next, same);
                    Assert.IsTrue(previous.Covers(next.Retract));
                    Assert.IsFalse(previous.Covers(next.Extend));
                    Assert.AreEqual(previous.Mask ^ (1 << next.Retract) ^ (1 << next.Extend), next.Mask);
                    if (step <= 6) Assert.IsTrue(seen.Add(next.Retract));
                    int count = 0;
                    for (int stall = 0; stall < 6; ++stall)
                    {
                        if (next.Covers(stall)) ++count;
                        Assert.AreEqual(next.Covers(stall), roofs.CoveredUntil(stall) > match.Now);
                        Assert.LessOrEqual(roofs.CoveredUntil(stall), match.Deadline);
                    }
                    Assert.AreEqual(4, count);
                    previous = next;
                }
                Assert.AreEqual(6, seen.Count);
            }
            Assert.AreEqual(15, openings.Count);
        }

        [Test]
        public void AwningCrossingHasEnoughCoverOnlyOnTheRightRotation()
        {
            Open(53);
            Assert.IsTrue(At(26 * 30).Covers(1), "north-central at 02:34");
            Assert.IsTrue(At(78 * 30).Covers(4));
            Assert.Greater(roofs.CoveredUntil(4), match.Now + 90);
            Assert.IsTrue(At(81 * 30).Covers(4), "south-central at 01:39");
            Open(52);
            Assert.IsTrue(At(78 * 30).Covers(4));
            Assert.AreEqual(match.Now + 60, roofs.CoveredUntil(4));
            Assert.IsFalse(At(80 * 30).Covers(4));
            Assert.Zero(roofs.CoveredUntil(-1));
            Assert.Zero(roofs.CoveredUntil(32));
        }

        [Test]
        public void AwningRestoresSkipOldCuesAndCannotCrossDraws()
        {
            Open(52);
            var view = new View(match.Id);
            var opening = At(0);
            Assert.AreEqual(View.Change.Restored, view.Apply(opening));
            Assert.IsFalse(roofs.TrySample(match.Now + 2, out _));
            var warning = At(450);
            var swapped = At(600);
            Assert.AreEqual(View.Change.Restored, view.Apply(swapped), "warning lost");
            Assert.AreEqual(View.Change.Ignored, view.Apply(warning));
            Assert.AreEqual(View.Change.Ignored, view.Apply(swapped));
            Assert.AreEqual(View.Change.Restored, view.Apply(At(1050), true));
            Assert.AreEqual(View.Change.Exchange, view.Apply(At(1200)));
            Assert.AreEqual(View.Change.Ignored, view.Apply(opening));
            Assert.AreEqual(4, view.Current.Version);
            match.Abort(MatchRound.Stop.Departure);
            Assert.IsFalse(roofs.TrySample(match.Now, out _));
            Assert.Zero(roofs.CoveredUntil(1));
            Open(53, 2);
            view = new View(match.Id);
            Assert.AreEqual(View.Change.Ignored, view.Apply(swapped));
            Assert.AreEqual(View.Change.Restored, view.Apply(At(0)));
            Assert.IsFalse(roofs.TrySample(match.Now - 1, out _));
        }
    }
}
