using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static HumanosVsPalomas.ErrandCard;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.Tests
{
    public sealed class ErrandTests
    {
        static readonly Errands[] Stops =
            { Errands.Street, Errands.Paper, Errands.Post, Errands.Bench, Errands.Window };

        // Enumerate all 5 × 4 × 3 choices of the private shuffle, without relying on
        // a particular implementation of seeded Random or a probability threshold.
        sealed class Picks : Random
        {
            int value;
            public Picks(int index) => value = index;

            public override int Next(int maximum)
            {
                int index = value % maximum;
                value /= maximum;
                return index;
            }
        }

        static MatchRound Play(int pick, bool twoHumans = false)
        {
            ulong[] roster = twoHumans ? new ulong[] { 0, 1, 2 } : new ulong[] { 0, 1 };
            var game = new MatchRound(7, 100, roster, 1, null);
            Assert.IsTrue(game.DealErrands(new Picks(pick)));
            foreach (ulong seat in roster)
                Assert.IsTrue(game.Loaded(7, seat, 101));
            game.Step(7, game.Starts);
            return game;
        }

        static int With(Errands destination) =>
            Enumerable.Range(0, 60).First(i => (Deal(new Picks(i)) & destination) != 0);

        static int Ticks(Errands stop) => stop switch
        {
            Errands.Paper => 33,
            Errands.Post => 42,
            Errands.Bench => 150,
            Errands.Window => 120,
            Errands.Street => 150,
            _ => throw new ArgumentOutOfRangeException(nameof(stop))
        };

        static Visit Send(MatchRound game, uint action, Errands stop, Signal signal) =>
            game.ObserveErrand(game.Id, game.Now, 1, action, stop, signal);

        // Only the host knows which of the visits actually earned credit.
        static void Perform(MatchRound game, uint action, Errands stop, bool cancel = false)
        {
            game.Step(game.Id, game.Now + 1);
            Assert.AreEqual(Visit.Active, Send(game, action, stop, Signal.Begin));
            var before = game.ForOwner(1).Done;
            long due = game.Now + Ticks(stop);
            if (stop != Errands.Street)
                while (game.Now + 1 < due)
                {
                    game.Step(game.Id, game.Now + 1);
                    Assert.AreEqual(Visit.Active, Send(game, action, stop, Signal.Aligned));
                }
            Assert.AreEqual(before, game.ForOwner(1).Done);
            game.Step(game.Id, due);
            var signal = stop == Errands.Street ? Signal.BackInside : Signal.Aligned;
            Assert.AreEqual(cancel ? Visit.Interrupted : Visit.Finished,
                Send(game, action, stop, cancel ? Signal.Cancel : signal));
            Assert.AreEqual(Visit.Ignored, Send(game, action, stop, signal));
            Assert.AreEqual(Visit.Ignored, Send(game, action, stop, Signal.Cancel));
            Assert.AreEqual(Visit.Ignored, Send(game, action, stop, Signal.Begin));
        }

        [Test]
        public void StationAdmissionRequiresADealtHumanSeat()
        {
            var draw = new MatchRound(7, 100, new ulong[] { 0, 1, 2 }, 1, null);
            Assert.IsFalse(draw.HasCard(1), "single-paper draws use the existing kiosk");
            Assert.IsTrue(draw.DealErrands(new Picks(0)));
            Assert.IsFalse(draw.HasCard(0), "bird");
            Assert.IsFalse(draw.HasCard(3), "stranger");
            Assert.IsTrue(draw.HasCard(1));
            Assert.IsTrue(draw.HasCard(2));
        }

        [Test]
        public void DealExactlyOnceToHumansAcrossEveryLegalTeamSplit()
        {
            var random = new Random(49);
            for (int count = 2; count <= 12; ++count)
                for (int birds = 1; birds < count; ++birds)
                {
                    var lobby = new RoundLobby();
                    for (ulong id = 0; id < (ulong)count; ++id) lobby.Join(id);
                    Assert.IsTrue(lobby.Configure(birds));
                    for (ulong id = 0; id < (ulong)count; ++id) lobby.SetReady(id, true);
                    Assert.IsTrue(lobby.Draw(0, random));
                    var game = lobby.Current;
                    Assert.IsFalse(game.DealErrands(null));
                    Assert.IsTrue(game.DealErrands(random));
                    Assert.IsFalse(game.DealErrands(random));
                    int humans = 0;
                    for (ulong id = 0; id < (ulong)count; ++id)
                    {
                        var own = game.ForOwner(id);
                        Assert.AreEqual(Errands.None, own.Done);
                        Assert.IsFalse(own.Complete);
                        if (own.Bird) Assert.AreEqual(Errands.None, own.Assigned);
                        else
                        {
                            ++humans;
                            Assert.AreEqual(3, Stops.Count(stop => (own.Assigned & stop) != 0));
                        }
                    }
                    Assert.AreEqual(count - birds, humans);
                }
        }

        [Test]
        public void AllTenListsAreEquallyLikelyAndFinishInEveryOrder()
        {
            var deals = Enumerable.Range(0, 60).GroupBy(i => Deal(new Picks(i))).ToList();
            Assert.AreEqual(10, deals.Count);
            foreach (var group in deals)
            {
                Assert.AreEqual(6, group.Count());
                var stops = Stops.Where(s => (group.Key & s) != 0).ToArray();
                Assert.AreEqual(3, stops.Length);
                foreach (var first in stops)
                    foreach (var second in stops.Where(s => s != first))
                    {
                        var game = Play(group.First());
                        var last = group.Key ^ first ^ second;
                        Perform(game, 1, first);
                        Assert.AreEqual(first, game.ForOwner(1).Done);
                        Perform(game, 2, second);
                        Assert.AreEqual(first | second, game.ForOwner(1).Done);
                        Assert.IsFalse(game.ForOwner(1).Complete);
                        Perform(game, 3, last);
                        Assert.IsTrue(game.ForOwner(1).Complete);
                        Assert.AreEqual(group.Key, game.ForOwner(1).Done);
                        Assert.AreEqual(Phase.Playing, game.Stage);
                        game.Step(7, game.Deadline);
                        Assert.AreEqual(Result.LivingFinisher, game.Outcome);
                    }
            }
        }

        [Test]
        public void RepeatsAndDecoysLookIdenticalAndOnlyChangeTheCorrectOwner()
        {
            var game = Play(23, true);
            var before = game.ForOwner(1);
            uint action = 0;
            Errands seen = Errands.None;
            foreach (var stop in Stops)
                for (int repeat = 0; repeat < 2; ++repeat)
                {
                    Perform(game, ++action, stop);
                    seen |= stop;
                    Assert.AreEqual(seen & before.Assigned, game.ForOwner(1).Done);
                    Assert.AreEqual(Errands.None, game.ForOwner(2).Done);
                    Assert.AreEqual(Errands.None, game.ForOwner(0).Done);
                }
            Assert.AreEqual(Errands.None, before.Done, "owner snapshots are values");
            Assert.IsTrue(game.ForOwner(1).Complete);
            game.Step(7, game.Deadline);
            Assert.AreEqual(Result.LivingFinisher, game.Outcome);
        }

        [Test]
        public void InterruptOnTheContactTickAndStartOver()
        {
            foreach (var stop in Stops)
            {
                var game = Play(With(stop));
                Perform(game, 1, stop, true);
                Assert.AreEqual(Errands.None, game.ForOwner(1).Done);
                Perform(game, 2, stop);
                Assert.AreEqual(stop, game.ForOwner(1).Done);
                Perform(game, 3, stop, true);
                Assert.AreEqual(stop, game.ForOwner(1).Done);
            }
        }

        [Test]
        public void ADeadFinisherCannotWinAndAThirdTaskAtZeroIsTooLate()
        {
            foreach (int offset in new[] { -1, 0 })
            {
                var game = Play(0, true); // street, window, bench
                Perform(game, 1, Errands.Bench);
                Perform(game, 2, Errands.Window);
                game.Step(7, game.Deadline - 150 + offset);
                Assert.AreEqual(Visit.Active, Send(game, 3, Errands.Street, Signal.Begin));
                game.Step(7, game.Deadline + offset);
                Assert.AreEqual(offset < 0 ? Visit.Finished : Visit.Ignored,
                    Send(game, 3, Errands.Street, Signal.BackInside));
                Assert.AreEqual(offset < 0, game.ForOwner(1).Complete);
                game.Step(7, game.Deadline);
                Assert.AreEqual(offset < 0 ? Result.LivingFinisher : Result.Draw, game.Outcome);
            }

            var other = Play(0, true);
            Perform(other, 1, Errands.Street);
            Perform(other, 2, Errands.Window);
            Perform(other, 3, Errands.Bench);
            var dive = new Dive(7, 0, 1);
            Assert.AreEqual(Rejection.None, other.Release(dive));
            other.Step(7, other.Now + 1, new[] { new Impact(dive, Contact.Human, 1) });
            Assert.IsTrue(other.ForOwner(1).Complete && other.ForOwner(1).Eliminated);
            other.Step(7, other.Deadline);
            Assert.AreEqual(Result.Draw, other.Outcome);
        }

        [Test]
        public void DepartureAndRedrawInvalidateTheOldVisitAndReverseWhoCanEarn()
        {
            var lobby = new RoundLobby();
            lobby.Join(0);
            lobby.Join(1);
            MatchRound Draw(int order)
            {
                lobby.SetReady(0, true);
                lobby.SetReady(1, true);
                Assert.IsTrue(lobby.Draw(0, new Picks(order)));
                var game = lobby.Current;
                game.DealErrands(new Picks(0));
                game.Loaded(game.Id, 0, 0);
                game.Loaded(game.Id, 1, 0);
                game.Step(game.Id, game.Starts);
                return game;
            }

            var first = Draw(1);
            Perform(first, 1, Errands.Bench);
            first.Step(first.Id, first.Now + 1);
            Assert.AreEqual(Visit.Active, Send(first, 2, Errands.Street, Signal.Begin));
            Assert.IsTrue(lobby.Leave(1));
            Assert.AreEqual(Stop.Departure, first.AbortedBy);
            Assert.AreEqual(Visit.Ignored, Send(first, 2, Errands.Street, Signal.BackInside));
            lobby.ReturnToLobby();
            lobby.Join(1);
            var next = Draw(0);
            Assert.AreNotEqual(first.Id, next.Id);
            Assert.AreEqual(Errands.None, next.ForOwner(1).Assigned);
            Assert.AreEqual(Errands.None, next.ForOwner(0).Done);
            Assert.AreEqual(Visit.Ignored,
                next.ObserveErrand(first.Id, next.Now, 0, 2, Errands.Street, Signal.BackInside));
            Assert.AreEqual(Visit.Active,
                next.ObserveErrand(next.Id, next.Now, 0, 1, Errands.Street, Signal.Begin));
        }

        [Test]
        public void MissedAlignmentBreaksContinuityAndAStaleCancelCannotStopANewAction()
        {
            var game = Play(With(Errands.Bench));
            const Errands bench = Errands.Bench;
            Assert.AreEqual(Visit.Active, Send(game, 1, bench, Signal.Begin));
            game.Step(7, game.Now + 150);
            Assert.AreEqual(Visit.Interrupted, Send(game, 1, bench, Signal.Aligned));
            game.Step(7, game.Now + 1);
            Assert.AreEqual(Visit.Ignored, Send(game, 1, bench, Signal.Begin));
            Assert.AreEqual(Visit.Active, Send(game, 2, bench, Signal.Begin));
            game.Step(7, game.Now + 1);
            Assert.AreEqual(Visit.Ignored, Send(game, 1, bench, Signal.Cancel));
            Assert.AreEqual(Visit.Ignored, Send(game, 3, Errands.Window, Signal.Begin));
            Assert.AreEqual(Visit.Ignored, Send(game, 2, Errands.Window, Signal.Aligned));
            Assert.AreEqual(Visit.Active, Send(game, 2, bench, Signal.Aligned));
            Assert.AreEqual(Visit.Ignored, Send(game, 2, bench, Signal.Aligned));
            Assert.AreEqual(Visit.Interrupted, Send(game, 2, bench, Signal.Cancel));
            Assert.AreEqual(Errands.None, game.ForOwner(1).Done);
        }

        [Test]
        public void StreetNeedsAnUninterruptedTripAndAConfirmedReturn()
        {
            var game = Play(With(Errands.Street));
            const Errands trip = Errands.Street;
            Assert.AreEqual(Visit.Active, Send(game, 1, trip, Signal.Begin));
            game.Step(7, game.Now + 149);
            Assert.AreEqual(Visit.Interrupted, Send(game, 1, trip, Signal.BackInside));
            game.Step(7, game.Now + 1);
            Assert.AreEqual(Visit.Ignored, Send(game, 1, trip, Signal.BackInside));
            Assert.AreEqual(Visit.Active, Send(game, 2, trip, Signal.Begin));
            game.Step(7, game.Now + 310);
            Assert.AreEqual(Visit.Ignored, Send(game, 2, trip, Signal.Aligned));
            Assert.AreEqual(Errands.None, game.ForOwner(1).Done);
            Assert.AreEqual(Visit.Finished, Send(game, 2, trip, Signal.BackInside));
            Assert.AreEqual(trip, game.ForOwner(1).Done);
        }

        [Test]
        public void InvalidRequestsAndTheOldPaperShortcutCannotChangeAFullDraw()
        {
            var game = new MatchRound(7, 0, new ulong[] { 0, 1 }, 1, null);
            game.Loaded(7, 0, 1);
            Assert.IsFalse(game.DealErrands(new Random(49)));
            Assert.AreEqual(Visit.Ignored, Send(game, 1, Errands.Paper, Signal.Begin));
            game = Play(With(Errands.Paper));
            long now = game.Now;
            Visit Try(ushort round, long tick, ulong id) =>
                game.ObserveErrand(round, tick, id, 1, Errands.Paper, Signal.Begin);
            Assert.AreEqual(Visit.Ignored, Try(7, now - 1, 1));
            Assert.AreEqual(Visit.Ignored, Try(7, now + 1, 1));
            Assert.AreEqual(Visit.Ignored, Try(6, now, 1));
            Assert.AreEqual(Visit.Ignored, Try(7, now, 0));
            Assert.AreEqual(Visit.Ignored, Try(7, now, 99));
            Assert.AreEqual(Visit.Ignored, Send(game, 0, Errands.Paper, Signal.Begin));
            Assert.AreEqual(Visit.Ignored, Send(game, 1, Errands.Paper | Errands.Post, Signal.Begin));
            Assert.AreEqual(Visit.Ignored, Send(game, 1, (Errands)128, Signal.Begin));
            game.SetMenu(7, 1, true);
            Assert.AreEqual(Visit.Ignored, Try(7, now, 1));
            game.SetMenu(7, 1, false);
            Assert.IsFalse(game.TryCreditPaper(7, now, 1));
            game.Step(7, now + 1, completed: new ulong[] { 1 });
            Assert.IsFalse(game.ForOwner(1).Paper);
            Perform(game, 1, Errands.Paper);
            Assert.IsTrue(game.ForOwner(1).Paper);
            game.Step(7, game.Deadline);
            Assert.AreEqual(Result.Draw, game.Outcome);
        }
    }
}
