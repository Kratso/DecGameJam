using System.Collections.Generic;
using NUnit.Framework;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.Tests
{
    internal sealed class RoundVoiceTests
    {
        const ushort Id = 57;
        const ulong Bird = 0, A = 4, B = 9;
        readonly ulong[] seats = { Bird, A, B };
        MatchRound match;
        RoundVoice voice;
        List<ulong> silenced;
        int clears;

        [SetUp]
        public void Open()
        {
            silenced = new List<ulong>();
            clears = 0;
            match = new MatchRound(Id, 101, seats, 1, null);
            // No local input polling in the host permission checks.
            voice = new RoundVoice(match, Bird, new VoiceCapture(_ => Assert.Fail()),
                () => { }, silenced.Add, () => ++clears);
        }

        [TearDown]
        public void Close() => voice.Dispose();

        void Start()
        {
            foreach (ulong seat in seats) Assert.IsTrue(match.Loaded(Id, seat, 101));
            match.Step(Id, match.Starts);
        }

        void Hit(ushort sequence, Contact contact, ulong target)
        {
            var key = new Dive(Id, Bird, sequence);
            Assert.AreEqual(Rejection.None, match.Release(key));
            match.Step(Id, match.Now + 1, new[] { new Impact(key, contact, target) });
        }

        [Test]
        public void RoundVoiceNeedsTheCurrentPlayingDrawAndTwoDifferentSeats()
        {
            Assert.IsFalse(voice.CanRelay(Id, A, Bird));
            foreach (ulong seat in seats) match.Loaded(Id, seat, 101);
            match.Step(Id, match.Starts - 1);
            Assert.IsFalse(voice.CanSend(Id, A));
            match.Step(Id, match.Starts);
            foreach (ulong a in seats)
                foreach (ulong b in seats)
                    Assert.AreEqual(a != b, voice.CanRelay(Id, a, b));
            Assert.IsFalse(voice.CanRelay(Id - 1, Bird, A));
            Assert.IsFalse(voice.CanRelay(Id + 1, A, B));
            Assert.IsFalse(voice.CanRelay(Id, 123, B));
            Assert.IsFalse(voice.CanRelay(Id, B, 123));
        }

        [Test]
        public void RoundVoiceDoesNotConfuseMenuOrRoofLockWithDeath()
        {
            Start();
            match.SetMenu(Id, A, true);
            Assert.IsFalse(voice.CanRelay(Id, A, B));
            Assert.IsTrue(voice.CanRelay(Id, B, A));
            match.SetMenu(Id, A, false);
            Hit(1, Contact.Neighbour, 0x0102);
            Assert.IsFalse(match.CanMove(Bird));
            Assert.IsTrue(voice.CanRelay(Id, Bird, A));
            Assert.IsTrue(voice.CanRelay(Id, B, Bird));
            Assert.IsEmpty(silenced);
        }

        [Test]
        public void RoundVoiceRemovesOnlyTheDefeatedSpeakerAndEndsOnTheLastHit()
        {
            Start();
            Hit(1, Contact.Human, A);
            CollectionAssert.AreEqual(new[] { A }, silenced);
            Assert.IsFalse(voice.CanRelay(Id, Bird, A));
            Assert.IsFalse(voice.CanRelay(Id, A, B));
            Assert.IsTrue(voice.CanRelay(Id, B, Bird));
            Assert.Zero(clears);
            match.Step(Id, match.ForOwner(Bird).AttackAt);
            Hit(2, Contact.Human, A);
            Assert.AreEqual(Contact.Miss, match.ForOwner(Bird).LastContact);
            Assert.AreEqual(1, silenced.Count);
            match.Step(Id, match.ForOwner(Bird).AttackAt);
            Hit(3, Contact.Human, B);
            Assert.AreEqual(Result.LastHumanDown, match.Outcome);
            Assert.IsFalse(voice.CanSend(Id, Bird));
            voice.Dispose();
            Assert.AreEqual(1, clears);
        }

        [TestCase(Stop.Departure)]
        [TestCase(Stop.Cancelled)]
        [TestCase(Stop.LoadTimeout)]
        [TestCase(Stop.None)]
        public void RoundVoiceClearsWithoutWaitingForAnotherInputUpdate(Stop reason)
        {
            if (reason == Stop.LoadTimeout)
                match.Step(Id, match.LoadUntil);
            else
            {
                Start();
                if (reason == Stop.None) match.Step(Id, match.Deadline);
                else match.Abort(reason);
            }
            Assert.AreEqual(reason, match.AbortedBy);
            Assert.AreEqual(1, clears);
            Assert.IsFalse(voice.CanRelay(Id, A, B));
            match.Abort(Stop.Cancelled);
            Assert.AreEqual(1, clears);
        }

        [Test]
        public void RoundVoiceDisposalUnhooksPendingImpactAndResult()
        {
            Start();
            voice.Dispose();
            Assert.IsFalse(voice.CanSend(Id, Bird));
            Hit(1, Contact.Human, A);
            match.Abort(Stop.Departure);
            Assert.IsEmpty(silenced);
            Assert.AreEqual(1, clears);
        }
    }
}
