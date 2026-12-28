using NUnit.Framework;
using static HumanosVsPalomas.RoundDisguises;
using Change = HumanosVsPalomas.DisguisePose.View.Change;

namespace HumanosVsPalomas.Tests
{
    internal sealed class DisguiseTests
    {
        const ushort Id = 52, Visit = 0x0111;
        const ulong Owner = 2;
        static readonly Shopper Human = new(Visit, Owner, 1, (1, 2), 4);
        static readonly Shopper Rival = new(0x0112, 3, 1, (7, 8), 4);
        static readonly Shopper Donor = new(0x0113, null, 1, (3, 4));
        static readonly Shopper Other = new(0x0114, null, 1, (5, 6));
        MatchRound match;
        RoundDisguises racks;
        long cover;

        [SetUp]
        public void Open()
        {
            var seats = new ulong[] { 0, 1, Owner, 3 };
            match = new MatchRound(Id, 12, seats, 2, null);
            foreach (ulong seat in seats) match.Loaded(Id, seat, 12);
            match.Step(Id, match.Starts);
            cover = match.Deadline;
            racks = new RoundDisguises(match, _ => cover);
        }

        void Observe(params Shopper[] people) => Assert.IsTrue(racks.Observe(Id, match.Now, people));

        void Advance(int ticks, params Shopper[] people)
        {
            for (int i = 0; i < ticks; ++i)
            {
                match.Step(Id, match.Now + 1);
                Observe(people);
            }
        }

        Result Begin(Shopper person, uint action = 1) =>
            racks.Begin(Id, match.Now, person.Player, person.Visit, action, person.Stall);

        DisguisePose Pose(ushort visit = Visit)
        {
            Assert.IsTrue(racks.TryPose(visit, out var pose));
            return pose;
        }

        [TestCase(93, Result.Started)]
        [TestCase(91, Result.Started)]
        [TestCase(90, Result.TooLate)]
        [TestCase(87, Result.TooLate)]
        [TestCase(0, Result.Uncovered)]
        public void DisguiseMustFinishStrictlyBeforeExposure(int left, Result result)
        {
            cover = match.Now + left;
            Assert.IsTrue(match.TryCreditPaper(Id, match.Now, Owner));
            Observe(Human, Donor);
            Assert.AreEqual(result, Begin(Human));
            Assert.Zero(racks.UsedBy(Owner));
            if (result != Result.Started)
            {
                Assert.Zero(Pose().Version);
                cover = match.Deadline;
                Assert.AreEqual(Result.Ignored, Begin(Human));
                Assert.AreEqual(Result.Started, Begin(Human, 2));
                return;
            }

            long start = match.Now;
            Advance(89, Human, Donor);
            Assert.IsTrue(Pose().StowProps);
            Assert.AreEqual(start, Pose().Since);
            Assert.AreEqual(Human.Clothes, Pose().Clothes);
            Assert.Zero(racks.UsedBy(Owner));
            Advance(1, Human, Donor);
            Assert.AreEqual(start + 90, Pose().Since);
            Assert.AreEqual(Donor.Clothes, Pose().Clothes);
            Assert.AreEqual(Visit, Pose().Visit);
            Assert.IsFalse(Pose().StowProps);
            Assert.AreEqual(Result.Changed, racks.OutcomeFor(Owner));
            Assert.AreEqual(4, racks.UsedBy(Owner));
            Assert.IsTrue(match.ForOwner(Owner).Paper);
            Assert.AreEqual(Result.Spent, Begin(Human, 2));
            Assert.IsFalse(racks.Observe(Id, match.Now, new[] { Human, Donor }));
            Assert.AreEqual(2, Pose().Version);
        }

        [Test]
        public void DisguiseValidatesOwnershipArrivalOrderAndReplayedActions()
        {
            var bird = new Shopper(0x0115, 1, 1, (1, 2), 4);
            var missing = new Shopper(0x0011, null, 1, (1, 2), 4);
            Observe(Human, Rival, Donor, bird, missing);
            Assert.AreEqual(Result.Ignored, Begin(bird));
            Assert.AreEqual(Result.Ignored, Begin(missing));
            Assert.AreEqual(Result.Ignored, racks.Begin(Id + 1, match.Now, Owner, Visit, 1, 4));
            Assert.AreEqual(Result.Ignored, racks.Begin(Id, match.Now - 1, Owner, Visit, 1, 4));
            Assert.AreEqual(Result.Ignored, racks.Begin(Id, match.Now, 3, Visit, 1, 4));
            Assert.AreEqual(Result.Ignored, racks.Begin(Id, match.Now, null, Visit, 1, 4));
            Assert.AreEqual(Result.Ignored, racks.Begin(Id, match.Now, Owner, Visit + 256, 1, 4));
            Assert.AreEqual(Result.OutOfReach, racks.Begin(Id, match.Now, Owner, Visit, 1, 1));
            Assert.AreEqual(Result.OutOfReach, racks.Begin(Id, match.Now, Owner, Visit, 2, 0));
            match.SetMenu(Id, Owner, true);
            Assert.AreEqual(Result.Ignored, Begin(Human, 3));
            match.SetMenu(Id, Owner, false);
            Assert.AreEqual(Result.Ignored, Begin(Human, 3));
            Assert.AreEqual(Result.Started, Begin(Human, 4));
            Assert.AreEqual(Result.Busy, Begin(Human, 5));
            Assert.AreEqual(Result.Busy, Begin(Rival));
            Advance(1, Rival, Donor);
            Assert.AreEqual(Result.Interrupted, racks.OutcomeFor(Owner));
            Assert.IsFalse(racks.TryPose(Visit, out _));
            Assert.AreEqual(Result.Ignored, Begin(Rival));
            Assert.AreEqual(Result.Started, Begin(Rival, 2));
            Advance(90, Rival, Donor);
            Assert.AreEqual(4, racks.UsedBy(3));
            Assert.Zero(racks.UsedBy(Owner));
        }

        [Test]
        public void DisguiseNeedsAPresentCompatibleNeighbourWithADifferentPair()
        {
            var wrongFit = new Shopper(0x0108, null, 2, (9, 8));
            var twin = new Shopper(0x0109, null, 1, Human.Clothes);
            var substitute = new Shopper(0x0119, null, 1, Donor.Clothes);
            Observe(Human, Rival, wrongFit, twin);
            Assert.AreEqual(Result.NoMatch, Begin(Human));
            Advance(1, Human, Other, wrongFit, Donor, twin);
            Assert.AreEqual(Result.Started, Begin(Human, 2));
            Advance(89, Human, Other, substitute);
            Assert.AreEqual(Result.Started, racks.OutcomeFor(Owner));
            Advance(1, Human, Other);
            Assert.AreEqual(Result.NoMatch, racks.OutcomeFor(Owner));
            Assert.Zero(racks.UsedBy(Owner));
            Assert.AreEqual(Human.Clothes, Pose().Clothes);
            Assert.AreEqual(Result.Started, Begin(Human, 3));
            Advance(90, Human, Other);
            Assert.AreEqual(Other.Clothes, Pose().Clothes);
        }

        [Test]
        public void DisguiseCancelsOnMovementMissedObservationLostAccessAndLostCover()
        {
            Observe(Human, Donor);
            Assert.AreEqual(Result.Started, Begin(Human));
            Advance(1, new Shopper(Visit, Owner, 1, Human.Clothes, 4, true), Donor);
            Assert.AreEqual(Result.OutOfReach, racks.OutcomeFor(Owner));
            Assert.IsFalse(Pose().StowProps);
            Advance(1, Human, Donor);
            Assert.AreEqual(Result.Started, Begin(Human, 2));
            match.Step(Id, match.Now + 2);
            Observe(Human, Donor);
            Assert.AreEqual(Result.Interrupted, racks.OutcomeFor(Owner));
            Assert.AreEqual(Result.Started, Begin(Human, 3));
            Advance(1, new Shopper(Visit, Owner, 1, Human.Clothes), Donor);
            Assert.AreEqual(Result.OutOfReach, racks.OutcomeFor(Owner));
            Advance(1, Human, Donor);
            Assert.AreEqual(Result.Started, Begin(Human, 4));
            cover = match.Now + 1;
            Advance(1, Human, Donor);
            Assert.AreEqual(Result.Uncovered, racks.OutcomeFor(Owner));
            Assert.IsFalse(Pose().StowProps);
            Assert.Zero(racks.UsedBy(Owner));
            Assert.AreEqual(Human.Clothes, Pose().Clothes);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DisguiseCannotFinishInsideTheFirstOfTwoImpactCallbacks(bool strikeBuyer)
        {
            Observe(Human, Donor);
            Assert.AreEqual(Result.Started, Begin(Human));
            Advance(89, Human, Donor);
            var first = new MatchRound.Dive(Id, 0, 1);
            var second = new MatchRound.Dive(Id, 1, 1);
            Assert.AreEqual(MatchRound.Rejection.None, match.Release(first));
            Assert.AreEqual(MatchRound.Rejection.None, match.Release(second));
            int callbacks = 0;
            match.ImpactResolved += _ =>
            {
                ++callbacks;
                Assert.IsFalse(racks.Observe(Id, match.Now, new[] { Human, Donor }));
            };
            var last = strikeBuyer ? new MatchRound.Impact(second, MatchRound.Contact.Human, Owner)
                : new MatchRound.Impact(second, MatchRound.Contact.Neighbour, Donor.Visit);
            match.Step(Id, match.Now + 1, new[] { last, new MatchRound.Impact(first, MatchRound.Contact.Miss) });
            Observe(Human, Donor);
            Assert.AreEqual(2, callbacks);
            Assert.AreEqual(strikeBuyer ? Result.Interrupted : Result.NoMatch, racks.OutcomeFor(Owner));
            Assert.AreEqual(!strikeBuyer, racks.TryPose(Visit, out _));
            Assert.Zero(racks.UsedBy(Owner));
        }

        [Test]
        public void DisguiseUsesEveryRackOnceAcrossStreetVisitsAndClearsAtResult()
        {
            uint action = 0;
            foreach (int stall in new[] { 0, 2, 4 })
            {
                var human = new Shopper(Visit, Owner, 1, Human.Clothes, stall);
                Advance(1, human, Other, Donor);
                Assert.AreEqual(Result.Started, Begin(human, ++action));
                Advance(90, human, Other, Donor);
                Assert.AreEqual(Result.Changed, racks.OutcomeFor(Owner));
            }
            Assert.AreEqual(7, racks.UsedBy(Owner));
            var returned = new Shopper(Visit + 256, Owner, 1, Human.Clothes, 0);
            Advance(1, returned, Donor);
            Assert.AreEqual(Result.Spent, Begin(returned, ++action));
            Assert.IsFalse(racks.TryPose(Visit, out _));
            match.Step(Id, match.Deadline);
            Assert.Zero(racks.UsedBy(Owner));
            Assert.IsFalse(racks.TryPose(returned.Visit, out _));
        }

        [Test]
        public void DisguiseSimultaneousFinishesUseOneStreetSampleAtAllThreeRacks()
        {
            // Each neighbour is the other's only compatible source. Resolving
            // clothes in rack order would erase the first pair too early.
            var east = new Shopper(0x0122, null, 1, (5, 6), 2);
            var west = new Shopper(0x0121, null, 1, (3, 4), 0);
            Observe(east, Human, west);
            Assert.AreEqual(Result.Started, Begin(east));
            Assert.AreEqual(Result.Started, Begin(Human));
            Assert.AreEqual(Result.Started, Begin(west));
            Advance(90, west, Human, east);
            Assert.AreEqual(east.Clothes, Pose(west.Visit).Clothes);
            Assert.AreEqual(west.Clothes, Pose(east.Visit).Clothes);
            Assert.AreEqual(west.Clothes, Pose().Clothes);
            Assert.AreEqual(4, racks.UsedBy(Owner));
            Assert.IsFalse(Pose().StowProps);
        }

        [Test]
        public void DisguiseCannotOutrunTheDeadlineOrOutliveDeparture()
        {
            cover = match.Deadline + 900;
            match.Step(Id, match.Deadline - Duration);
            Observe(Human, Donor);
            Assert.AreEqual(Result.TooLate, Begin(Human));
            Assert.Zero(Pose().Version);

            Open();
            Observe(Human, Donor);
            Assert.AreEqual(Result.Started, Begin(Human));
            Advance(89, Human, Donor);
            match.Abort(MatchRound.Stop.Departure);
            Assert.IsFalse(racks.TryPose(Visit, out _));
            Assert.AreEqual(Result.Ignored, racks.OutcomeFor(Owner));
            Assert.Zero(racks.UsedBy(Owner));
        }

        [Test]
        public void DisguiseNeighbourUsesTheSamePoseAndSnapshotRepairCannotReplayAChange()
        {
            var npc = new Shopper(Visit, null, 1, Human.Clothes, 4);
            Observe(npc, Other, Donor);
            var viewer = new DisguisePose.View(Id, Visit);
            var late = new DisguisePose.View(Id, Visit);
            var before = Pose();
            Assert.AreEqual(Change.Restored, viewer.Apply(before));
            Assert.AreEqual(Change.Restored, late.Apply(before));
            Assert.AreEqual(Result.Started, Begin(npc));
            var active = Pose();
            Assert.AreEqual(Change.Started, viewer.Apply(active));
            Advance(90, npc, Other, Donor);
            Assert.AreEqual(Change.Stopped, viewer.Apply(Pose()));
            Assert.AreEqual(Change.Restored, late.Apply(Pose()));
            Assert.AreEqual(Change.Ignored, late.Apply(active));
            Assert.AreEqual(Change.Ignored, late.Apply(Pose()));
            Assert.AreEqual(Donor.Clothes, late.Current.Clothes);
            Assert.AreEqual(Result.Started, Begin(npc, 2), "no personal ledger for a neighbour");
            Assert.AreEqual(Change.Restored, late.Apply(Pose(), true));
            Assert.AreEqual(Change.Ignored, new DisguisePose.View(Id + 1, Visit).Apply(Pose()));
            Assert.AreEqual(Change.Ignored, new DisguisePose.View(Id, Visit + 256).Apply(Pose()));
            match.Abort(MatchRound.Stop.Departure);
            Assert.IsFalse(racks.TryPose(Visit, out _));
            Assert.AreEqual(Result.Ignored, Begin(npc, 3));
        }
    }
}
