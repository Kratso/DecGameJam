using System;
using System.Collections.Generic;
using NUnit.Framework;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.Tests
{
    public sealed class RoundTests
    {
        // Keep the roster order or reverse a two-seat lobby. The live draw never gets a role override.
        sealed class Ordered : Random
        {
            public override int Next(int maximum) => maximum - 1;
        }

        static RoundLobby Room(int count, int birds, RoundLobby.Limit mode = RoundLobby.Limit.StartingHumans,
            int limit = 0)
        {
            var lobby = new RoundLobby();
            for (ulong id = 0; id < (ulong)count; ++id)
                Assert.IsTrue(lobby.Join(id));
            Assert.IsTrue(lobby.Configure(birds, mode, limit));
            for (ulong id = 0; id < (ulong)count; ++id)
                Assert.IsTrue(lobby.SetReady(id, true));
            return lobby;
        }

        static MatchRound Play(int count = 2, int birds = 1,
            RoundLobby.Limit mode = RoundLobby.Limit.StartingHumans, int limit = 0)
        {
            var lobby = Room(count, birds, mode, limit);
            Assert.IsTrue(lobby.Draw(100, new Ordered()));
            var game = lobby.Current;
            for (ulong id = 0; id < (ulong)count; ++id)
                Assert.IsTrue(game.Loaded(game.Id, id, 105));
            game.Step(game.Id, game.Starts);
            Assert.AreEqual(Phase.Playing, game.Stage);
            return game;
        }

        static Dive Launch(MatchRound game, ulong bird = 0, ushort sequence = 1)
        {
            var dive = new Dive(game.Id, bird, sequence);
            Assert.AreEqual(Rejection.None, game.Release(dive));
            return dive;
        }

        [Test]
        public void PaperRequiresAllContactsOnTheCurrentTickAndALivingBuyer()
        {
            var game = Play(5, 2);
            long tick = game.Now + 1;
            Assert.IsFalse(game.TryCreditPaper(game.Id, tick, 2));
            int callbacks = 0;
            game.ImpactResolved += _ =>
            {
                ++callbacks;
                Assert.IsFalse(game.TryCreditPaper(game.Id, tick, 2));
                Assert.IsFalse(game.TryCreditPaper(game.Id, tick - 1, 3));
            };
            game.Step(game.Id, tick, new[]
            {
                new Impact(Launch(game, 0), Contact.Miss),
                new Impact(Launch(game, 1), Contact.Human, 2)
            });
            Assert.AreEqual(2, callbacks);
            Assert.IsFalse(game.TryCreditPaper(game.Id, tick, 2));
            Assert.IsFalse(game.TryCreditPaper(game.Id, tick, 1));
            Assert.IsFalse(game.TryCreditPaper(game.Id, tick, 99));
            Assert.IsFalse(game.TryCreditPaper((ushort)(game.Id - 1), tick, 3));
            Assert.IsFalse(game.TryCreditPaper(game.Id, tick - 1, 3));
            Assert.IsTrue(game.TryCreditPaper(game.Id, tick, 3));
            Assert.IsFalse(game.TryCreditPaper(game.Id, tick, 3));
            game.Step(game.Id, game.Deadline);
            Assert.AreEqual(Result.LivingFinisher, game.Outcome);
            Assert.IsFalse(game.TryCreditPaper(game.Id, game.Now, 4));
            Assert.IsFalse(game.ForOwner(2).Paper || game.ForOwner(4).Paper);
        }

        [Test]
        public void EverySplitShufflesExactlyTheRosterAndDefaultsToTheHumanCount()
        {
            var random = new Random(47);
            var firstBirds = new HashSet<ulong>();
            for (int count = 2; count <= 12; ++count)
                for (int birds = 1; birds < count; ++birds)
                {
                    var room = Room(count, birds);
                    Assert.IsTrue(room.Draw(1, random));
                    var game = room.Current;
                    Assert.AreEqual(count - birds, game.Limit);
                    Assert.AreEqual(count - birds, game.Survivors);
                    int actual = 0;
                    var starts = new HashSet<int>();
                    for (ulong id = 0; id < (ulong)count; ++id)
                    {
                        if (game.ForOwner(id).Bird)
                        {
                            if (actual == 0) firstBirds.Add(id);
                            ++actual;
                            int slot = game.PerchOf(id).Value;
                            Assert.That(slot, Is.InRange(0, birds - 1));
                            Assert.IsTrue(starts.Add(slot));
                        }
                        else Assert.IsNull(game.PerchOf(id));
                        Assert.IsFalse(game.TakeOff(game.Id, id));
                        Assert.IsTrue(game.Loaded(game.Id, id, 2));
                    }
                    Assert.AreEqual(birds, actual);
                    Assert.AreEqual(Phase.Countdown, game.Stage);
                    Assert.IsFalse(room.Draw(2, random));
                    Assert.IsFalse(room.Join(100));
                    Assert.IsFalse(room.Configure(1));
                    Assert.IsFalse(room.SetReady(0, true));
                    Assert.AreSame(game, room.Current);
                }
            Assert.Greater(firstBirds.Count, 1, "the first member cannot always be the bird");
        }

        [Test]
        public void InvalidTeamsAndLimitsNeverLockAnUndrawnRoom()
        {
            var room = Room(1, 1);
            Assert.AreEqual(RoundLobby.Block.Teams, room.DrawBlock);
            Assert.IsFalse(room.Draw(0, new Random()));
            Assert.IsNull(room.Current);
            Assert.IsFalse(room.Configure(0));
            Assert.IsFalse(room.Configure(12));
            Assert.IsFalse(room.Configure(1, RoundLobby.Limit.Fixed, 0));
            Assert.IsFalse(room.Configure(1, RoundLobby.Limit.Fixed, -2));
            Assert.IsFalse(room.Configure(1, RoundLobby.Limit.Unlimited, 1));
            Assert.IsFalse(room.Configure(1, (RoundLobby.Limit)99));
            for (ulong i = 1; i < 12; ++i) Assert.IsTrue(room.Join(i));
            Assert.IsFalse(room.Join(12));
            Assert.AreEqual(12, room.Count);
        }

        [Test]
        public void RealRosterAndRuleChangesInvalidateEveryone()
        {
            var room = Room(3, 1);
            Assert.IsFalse(room.Join(0));
            Assert.IsFalse(room.SetReady(40, true));
            Assert.IsFalse(room.Leave(40));
            Assert.IsTrue(room.Configure(1));
            Assert.AreEqual(RoundLobby.Block.None, room.DrawBlock);
            Assert.IsTrue(room.Configure(2));
            Assert.IsFalse(room.Ready(1));
            Assert.IsFalse(room.Draw(1, new Ordered()));
            Assert.IsTrue(room.SetReady(0, true));
            Assert.IsTrue(room.Configure(2, RoundLobby.Limit.Fixed, 4));
            Assert.IsFalse(room.Ready(0));
            room.SetReady(2, true);
            room.Join(3);
            Assert.IsFalse(room.Ready(2));
            room.SetReady(3, true);
            room.Leave(2);
            Assert.IsFalse(room.Ready(3));
            Assert.AreEqual(RoundLobby.Block.NotReady, room.DrawBlock);
        }

        [Test]
        public void LoadAndCountdownUseTheLastValidAcknowledgement()
        {
            var room = Room(2, 1);
            room.Draw(50, new Ordered());
            var game = room.Current;
            Assert.IsFalse(game.Loaded(0, 0, 50));
            Assert.IsFalse(game.Loaded(game.Id, 9, 50));
            Assert.IsTrue(game.Loaded(game.Id, 0, 50));
            Assert.IsFalse(game.Loaded(game.Id, 0, 52));
            Assert.IsFalse(game.CanMove(1));
            Assert.IsTrue(game.Loaded(game.Id, 1, 649));
            Assert.AreEqual(739, game.Starts);
            Assert.AreEqual(6139, game.Deadline);
            game.Step(game.Id, 738, completed: new ulong[] { 1 });
            Assert.AreEqual(Phase.Countdown, game.Stage);
            Assert.IsFalse(game.CanTransmit(0));
            Assert.IsFalse(game.ForOwner(1).Paper);
            Assert.AreEqual(Rejection.NotPlaying, game.Release(new Dive(game.Id, 0, 1)));
            game.Step(game.Id, 739);
            Assert.IsTrue(game.CanMove(1));
            Assert.IsTrue(game.CanTransmit(0));
            Assert.AreEqual(Rejection.Stale, game.Release(new Dive(game.Id, 0, 1)));
            Launch(game, 0, 2);
        }

        [Test]
        public void LastAcknowledgementAtTwentySecondsAbortsWithoutAWinner()
        {
            var room = Room(2, 1);
            room.Draw(1000, new Ordered());
            var game = room.Current;
            Assert.IsTrue(game.Loaded(game.Id, 0, 1050));
            Assert.IsFalse(game.Loaded(game.Id, 1, 1600));
            Assert.AreEqual(Stop.LoadTimeout, game.AbortedBy);
            Assert.AreEqual(Result.None, game.Outcome);
            Assert.IsFalse(game.CanMove(0));
            room.ReturnToLobby();
            Assert.AreEqual(RoundLobby.Block.NotReady, room.DrawBlock);
            Assert.AreEqual(Stop.LoadTimeout, game.AbortedBy);
        }

        [Test]
        public void OnlyALivingFinisherAtZeroWinsAndTheResultFreezes()
        {
            var game = Play();
            long end = game.Deadline;
            game.Step(game.Id, end - 1, completed: new ulong[] { 0, 1, 1, 7 });
            Assert.IsFalse(game.ForOwner(0).Paper);
            Assert.IsTrue(game.ForOwner(1).Paper);
            Assert.AreEqual(Result.None, game.Outcome);
            var kill = new Impact(Launch(game), Contact.Human, 1);
            game.Step(game.Id, end, new[] { kill });
            game.Step(game.Id, end + 100, new[] { kill });
            Assert.AreEqual(Result.LivingFinisher, game.Outcome);
            Assert.AreEqual(end, game.Now);
            Assert.AreEqual(1, game.Survivors);
            Assert.IsFalse(game.CanMove(1));
            Assert.AreEqual(0, game.ForOwner(0).Hits);
        }

        [TestCase(0)]
        [TestCase(12)]
        public void CreditAndInnocentHitAtOrBeyondZeroAreTooLate(int extra)
        {
            var game = Play();
            var innocent = new Impact(Launch(game), Contact.Neighbour, 257);
            game.Step(game.Id, game.Deadline + extra, new[] { innocent }, new ulong[] { 1 });
            Assert.AreEqual(Result.Draw, game.Outcome);
            Assert.AreEqual(game.Deadline, game.Now);
            Assert.Zero(game.Mistakes);
            Assert.IsFalse(game.ForOwner(1).Paper);
        }

        [Test]
        public void DeadFinisherCannotWinAndImpactPrecedesSimultaneousCredit()
        {
            var game = Play(4, 1);
            game.Step(game.Id, game.Now + 1, completed: new ulong[] { 1 });
            game.Step(game.Id, game.Now + 1, new[] { new Impact(Launch(game), Contact.Human, 1) });
            Assert.IsTrue(game.ForOwner(1).Paper);
            Assert.IsTrue(game.ForOwner(1).Eliminated);
            Assert.IsFalse(game.CanTransmit(1));
            Assert.IsFalse(game.CanMove(1));
            Assert.IsTrue(game.CanMove(0));
            Assert.AreEqual(game.Now + 60, game.ForOwner(0).AttackAt);
            game.Step(game.Id, game.Now + 60);
            var second = Launch(game, 0, 2);
            game.Step(game.Id, game.Now + 1, new[] { new Impact(second, Contact.Human, 2) }, new ulong[] { 2 });
            Assert.IsFalse(game.ForOwner(2).Paper);
            Assert.AreEqual(1, game.Survivors);
            game.Step(game.Id, game.Deadline);
            Assert.AreEqual(Result.Draw, game.Outcome);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void StableAttackerOrderChoosesTheFirstTerminalContact(bool mistakeFirst)
        {
            var game = Play(3, 2);
            var mission = new Impact(Launch(game, mistakeFirst ? 1UL : 0UL), Contact.Human, 2);
            var innocent = new Impact(Launch(game, mistakeFirst ? 0UL : 1UL), Contact.Neighbour, 257);
            var reverseOrder = mistakeFirst ? new[] { mission, innocent } : new[] { innocent, mission };
            long lastTick = game.Deadline - 1;
            game.Step(game.Id, lastTick, reverseOrder, new ulong[] { 2 });
            Assert.AreEqual(mistakeFirst ? Result.MistakeLimit : Result.LastHumanDown, game.Outcome);
            Assert.AreEqual(mistakeFirst ? 1 : 0, game.Mistakes);
            Assert.AreEqual(mistakeFirst ? 1 : 0, game.Survivors);
            Assert.IsFalse(game.ForOwner(2).Paper);
            game.Step(game.Id, game.Deadline, reverseOrder);
            Assert.AreEqual(lastTick, game.Now);
            Assert.Zero(game.ForOwner(1).LastImpact);
            Assert.AreEqual(Stop.None, game.AbortedBy);
        }

        [Test]
        public void UnlimitedCountsEachNeighbourOnceAndLocksOnlyTheAttacker()
        {
            var game = Play(3, 2, RoundLobby.Limit.Unlimited);
            Assert.IsNull(game.Limit);
            var first = new Impact(Launch(game), Contact.Neighbour, 257);
            var second = new Impact(Launch(game, 1), Contact.Neighbour, 257);
            game.Step(game.Id, game.Now + 1, new[] { second, first, first });
            Assert.AreEqual(1, game.Mistakes);
            Assert.AreEqual(1, game.ForOwner(0).Mistakes);
            Assert.AreEqual(1, game.ForOwner(1).Misses);
            Assert.IsFalse(game.CanMove(0));
            Assert.IsTrue(game.CanMove(1));
            Assert.AreEqual(game.Now + 90, game.ForOwner(1).AttackAt);
            long unlock = game.Now + 300;
            Assert.AreEqual(unlock, game.ForOwner(0).AttackAt);
            game.Step(game.Id, unlock - 1);
            Assert.AreEqual(Rejection.Recovering, game.Release(new Dive(game.Id, 0, 2)));
            Assert.IsFalse(game.CanMove(0));
            game.Step(game.Id, unlock);
            Assert.IsTrue(game.CanMove(0));
            Assert.AreEqual(Rejection.Stale, game.Release(new Dive(game.Id, 0, 2)));
            var newVisit = new Impact(Launch(game, 0, 3), Contact.Neighbour, 513);
            game.Step(game.Id, unlock + 1, new[] { first, newVisit });
            Assert.AreEqual(2, game.Mistakes, "new generation of the same public ID");
            game.Step(game.Id, game.Deadline);
            Assert.AreEqual(Result.Draw, game.Outcome);
        }

        [Test]
        public void TwoBirdsCanOnlyEliminateTheSamePersonOnce()
        {
            var game = Play(4, 2);
            var a = new Impact(Launch(game), Contact.Human, 2);
            var b = new Impact(Launch(game, 1), Contact.Human, 2);
            game.Step(game.Id, game.Now + 1, new[] { b, a, a });
            game.Step(game.Id, game.Now + 1, new[] { a, b });
            Assert.AreEqual(1, game.Survivors);
            Assert.AreEqual(1, game.ForOwner(0).Hits);
            Assert.AreEqual(1, game.ForOwner(1).Misses);
            Assert.Zero(game.Mistakes);
            Assert.AreEqual(Result.None, game.Outcome);
        }

        [Test]
        public void WrongRoundActorTickOrActionCannotConsumeTheActiveDive()
        {
            var game = Play();
            Assert.AreEqual(Rejection.WrongRound, game.Release(new Dive(0, 0, 1)));
            Assert.AreEqual(Rejection.NotBird, game.Release(new Dive(game.Id, 1, 1)));
            Assert.AreEqual(Rejection.NotBird, game.Release(new Dive(game.Id, 2, 1)));
            var dive = Launch(game);
            Assert.AreEqual(Rejection.Stale, game.Release(dive));
            Assert.AreEqual(Rejection.Diving, game.Release(new Dive(game.Id, 0, 2)));
            var hit = new Impact(dive, Contact.Human, 1);
            game.Step(0, game.Deadline, new[] { hit });
            game.Step(game.Id, game.Now, new[] { hit });
            game.Step(game.Id, game.Now - 1, new[] { hit });
            game.Step(game.Id, game.Now + 1, new[]
            {
                new Impact(new Dive(0, 0, 1), Contact.Human, 1),
                new Impact(new Dive(game.Id, 0, 2), Contact.Human, 1),
                new Impact(dive, Contact.Human, 0), new Impact(dive, Contact.Human, 7),
                new Impact(dive, Contact.Neighbour, 1), new Impact(dive, Contact.Neighbour, 256),
                new Impact(dive, Contact.None), new Impact(dive, (Contact)77)
            });
            Assert.AreEqual(1, game.Survivors);
            Assert.Zero(game.ForOwner(0).LastImpact);
            Assert.Zero(game.Mistakes);
            game.Step(game.Id, game.Now + 1, new[] { hit });
            Assert.AreEqual(Result.LastHumanDown, game.Outcome);
            Assert.AreEqual(1, game.ForOwner(0).LastImpact);
        }

        [Test]
        public void RoofRecoveryRespectsApproachesAndHoldsTheSlotUntilTakeoff()
        {
            var game = Play(12, 11, RoundLobby.Limit.Unlimited);
            ushort id = game.Id;
            var dive = Launch(game);
            Assert.IsNull(game.PerchOf(0));
            Assert.IsFalse(game.ReservePerch(id, 0, 0), "committed dive");
            Assert.IsFalse(game.ReservePerch(id, 11, 0), "human");
            Assert.IsTrue(game.TakeOff(id, 1));
            Assert.IsFalse(game.ReservePerch(id, 1, -1));
            Assert.IsFalse(game.ReservePerch(id, 1, 11));
            Assert.IsFalse(game.ReservePerch(id, 1, 2));
            Assert.IsTrue(game.ReservePerch(id, 1, 0));
            Assert.IsFalse(game.ReservePerch(id, 1, 1), "only one approach per bird");

            game.SetMenu(id, 0, true);
            game.Step(id, game.Now + 1, new[] { new Impact(dive, Contact.Neighbour, 257) });
            long unlock = game.Now + 300;
            Assert.AreEqual(1, game.PerchOf(0), "only remaining spot");
            Assert.AreEqual(0, game.PerchOf(1));
            Assert.IsFalse(game.TakeOff(id, 0));
            Assert.IsTrue(game.TakeOff(id, 2), "unaffected teammate");
            game.SetMenu(id, 0, false);
            Assert.IsTrue(game.CanTransmit(0));
            Assert.IsFalse(game.CanMove(0));
            game.Step(id, unlock - 1);
            Assert.IsFalse(game.TakeOff(id, 0));
            Assert.AreEqual(Rejection.Recovering, game.Release(new Dive(id, 0, 2)));
            game.SetMenu(id, 0, true);
            game.Step(id, unlock);
            Assert.IsFalse(game.TakeOff(id, 0), "menu still open");
            game.SetMenu(id, 0, false);
            Assert.IsTrue(game.CanMove(0));
            Assert.IsFalse(game.ReservePerch(id, 2, 1), "still perched");
            Assert.AreEqual(Rejection.Stale, game.Release(new Dive(id, 0, 2)));
            Assert.IsTrue(game.TakeOff(id, 0));
            Assert.IsTrue(game.ReservePerch(id, 2, 1));
            Assert.IsFalse(game.TakeOff(id, 0));
        }

        [Test]
        public void ElevenSimultaneousPenaltiesUseDistinctRoofsInAttackerOrder()
        {
            var game = Play(12, 11, RoundLobby.Limit.Unlimited);
            var hits = new List<Impact>();
            for (int i = 10; i >= 0; --i)
                hits.Add(new Impact(Launch(game, (ulong)i), Contact.Neighbour, (ulong)(257 + i)));
            int seen = 0;
            game.ImpactResolved += hit =>
            {
                Assert.AreEqual((ulong)seen, hit.Dive.Bird);
                Assert.AreEqual(seen++, game.PerchOf(hit.Dive.Bird));
            };
            game.Step(game.Id, game.Now + 1, hits);
            game.Step(game.Id, game.Now + 1, hits);
            Assert.AreEqual(11, game.Mistakes);
            Assert.AreEqual(11, seen);
            for (ulong bird = 0; bird < 11; ++bird)
            {
                Assert.AreEqual((int)bird, game.PerchOf(bird));
                Assert.IsFalse(game.CanMove(bird));
                Assert.AreEqual(game.Now + 299, game.ForOwner(bird).AttackAt);
            }
        }

        [Test]
        public void SimultaneousRecoveriesBlockOnlyTheAffectedActionsForExactlyTheirDuration()
        {
            var game = Play(6, 4, RoundLobby.Limit.Unlimited);
            ushort id = game.Id;
            game.Step(id, game.Now + 1, new[]
            {
                new Impact(Launch(game, 3), Contact.Miss),
                new Impact(Launch(game, 2), Contact.Human, 4),
                new Impact(Launch(game, 1), Contact.Neighbour, 257),
                new Impact(Launch(game, 0), Contact.Neighbour, 257)
            });
            Assert.AreEqual(1, game.Mistakes);
            Assert.AreEqual(1, game.Survivors);
            Assert.AreEqual(Contact.Miss, game.ForOwner(1).LastContact);
            long contact = game.Now;
            void CheckUnlock(int delay, params ulong[] birds)
            {
                game.Step(id, contact + delay - 1);
                foreach (var bird in birds)
                {
                    Assert.AreEqual(contact + delay, game.ForOwner(bird).AttackAt);
                    Assert.AreEqual(bird == 0, game.PerchOf(bird).HasValue);
                    Assert.AreEqual(bird != 0, game.CanMove(bird));
                    if (bird != 0)
                    {
                        Assert.IsTrue(game.ReservePerch(id, bird, 5));
                        Assert.IsTrue(game.TakeOff(id, bird));
                    }
                    Assert.AreEqual(Rejection.Recovering, game.Release(new Dive(id, bird, 2)));
                }
                game.Step(id, contact + delay);
                foreach (var bird in birds)
                {
                    Launch(game, bird, 3);
                    Assert.IsNull(game.PerchOf(bird));
                }
            }
            CheckUnlock(60, 2);
            CheckUnlock(90, 1, 3);
            CheckUnlock(300, 0);
        }

        [Test]
        public void FinalMistakePublishesOnceBeforeCleanupAndSkipsTheNextAttacker()
        {
            var game = Play(4, 3, RoundLobby.Limit.Fixed, 2);
            var events = new List<string>();
            game.ImpactResolved += hit => events.Add($"{hit.Dive.Bird} {game.Stage}");
            game.Ended += () => events.Add("ended");
            game.Step(game.Id, game.Now + 1, new[]
            {
                new Impact(Launch(game, 2), Contact.Human, 3),
                new Impact(Launch(game, 1), Contact.Neighbour, 258),
                new Impact(Launch(game, 0), Contact.Neighbour, 257)
            }, new ulong[] { 3 });
            game.Abort(Stop.Cancelled);
            CollectionAssert.AreEqual(new[] { "0 Playing", "1 Finished", "ended" }, events);
            for (ulong id = 0; id < 3; ++id) Assert.IsNull(game.PerchOf(id));
            Assert.AreEqual(Result.MistakeLimit, game.Outcome);
            Assert.AreEqual(1, game.ForOwner(1).Mistakes);
            Assert.Zero(game.ForOwner(2).Hits);
            Assert.IsFalse(game.ForOwner(3).Paper);
        }

        [Test]
        public void FixedLimitSpansBirdsAndEndsBeforeAnyTaskIsComplete()
        {
            var game = Play(3, 2, RoundLobby.Limit.Fixed, 2);
            game.Step(game.Id, game.Now + 1, new[] { new Impact(Launch(game), Contact.Neighbour, 267) });
            Assert.AreEqual(Result.None, game.Outcome);
            game.Step(game.Id, game.Now + 1, new[] { new Impact(Launch(game, 1), Contact.Neighbour, 268) });
            Assert.AreEqual(Result.MistakeLimit, game.Outcome);
            Assert.AreEqual(2, game.Mistakes);
            Assert.IsFalse(game.ForOwner(2).Paper);
        }
    }
}
