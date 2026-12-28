using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        const float QueueStep = 1f / MatchRound.Hz;
        static readonly Errand[] Stations = { Errand.Paper, Errand.Post, Errand.Bench, Errand.Window };

        Walker Neighbour(ErrandLine line)
        {
            var point = line.Tail;
            var actor = PedestrianVisual.Create(Crowd.Cast[0], point, Quaternion.identity, Crowd.transform);
            var walker = new Walker(Crowd, actor.gameObject, point, false);
            Crowd.People.Add(walker);
            walker.Begin(line, false);
            Assert.AreSame(line, walker.Line);
            return walker;
        }

        Walker EnterStop(MatchRound match, Errand stop, uint action)
        {
            var line = Crowd.Lines[(int)stop];
            Place(customer, line.Tail);
            Assert.IsTrue(customer.JoinStation(match, match.Id, action, stop),
                $"{stop} admission {customer.AtStop.Refusal}");
            var walker = line.At(line.Count - 1);
            Assert.IsTrue(walker.Guided);
            Assert.AreSame(customer.Body, walker.Actor);
            Assert.AreEqual(line.Count, customer.AtStop.Place);
            Assert.AreEqual(walker.Ticket, customer.AtStop.Ticket);
            return walker;
        }

        // Reproduce the host order without yielding between successive ticks.
        // Evaluate the market animations explicitly, including the sit transition.
        void StationStep(MatchRound match, Impact[] hits = null)
        {
            match.Step(match.Id, match.Now + 1, hits);
            customer.ValidateVisit();
            Crowd.StepHost(Crowd.HostTick + 1);
            customer.StepHost(QueueStep);
            foreach (var walker in Crowd.People)
                walker.Actor.GetComponent<Animator>().Update(QueueStep);
        }

        void AdvanceTo(MatchRound match, Walker walker, System.Func<bool> ready, int limit = 510)
        {
            for (int n = 0; n < limit && !ready(); ++n) StationStep(match);
            Assert.IsTrue(ready(), $"{walker.Destination} {walker.State}, ticket {walker.Ticket}, " +
                $"place {walker.Place}, position {walker.Position}, elapsed {Crowd.HostTick - walker.ServiceTick}");
        }

        [UnityTest]
        public IEnumerator MixedQueueChecksTailCapacityDuplicatesAndTheRealDrawer()
        {
            yield return OpenKiosk(0);
            var match = Shopping(2);
            var limits = new[] { 4, 3, 2, 3 };
            uint action = 0;
            foreach (var stop in Stations)
            {
                var line = Crowd.Lines[(int)stop];
                var first = Neighbour(line);
                for (int i = 1; i < limits[(int)stop] - 1; ++i) Neighbour(line);
                Place(customer, line.Tail);
                Assert.IsFalse(customer.JoinStation(match, 0, ++action, stop));
                Assert.IsFalse(customer.JoinStation(match, match.Id, ++action, Errand.Leave));
                match.SetMenu(match.Id, 0, true);
                Assert.IsFalse(customer.JoinStation(match, match.Id, ++action, stop));
                match.SetMenu(match.Id, 0, false);
                customer.Body.transform.position += line.Side * 2;
                Assert.IsFalse(customer.JoinStation(match, match.Id, ++action, stop));
                Place(customer, line.Slot(0));
                Assert.IsFalse(customer.JoinStation(match, match.Id, ++action, stop));
                Assert.AreEqual(PlazaAvatar.Refusal.GoToBack, customer.AtStop.Refusal);
                var shopper = EnterStop(match, stop, ++action);
                Assert.AreEqual(limits[(int)stop], line.Count);
                Assert.IsFalse(line.HasRoom(false));
                Assert.IsFalse(customer.JoinStation(match, match.Id, action, stop));
                Assert.IsFalse(customer.JoinStation(match, match.Id, ++action, stop));
                Assert.AreSame(first, line.At(0));
                Assert.Less(first.Ticket, shopper.Ticket);
                Interrupt(customer);
                AdvanceTo(match, shopper, () => customer.AtStop.Step == PlazaAvatar.Step.None);
                Assert.Zero(shopper.Ticket);
                Assert.IsTrue(line.HasRoom(false));
                Assert.IsFalse(customer.JoinStation(match, match.Id, action, stop));
            }
            Assert.AreEqual(Errands.None, match.ForOwner(0).Done);
            match.Abort(Stop.Cancelled);
        }

        [UnityTest]
        public IEnumerator MixedQueueOnlyTheAlignedFrontEarnsCreditAndRepeatsLookTheSame()
        {
            yield return OpenKiosk(0);
            var match = Shopping(2); // Letter, bench and display. Paper is a decoy.
            var duration = new[] { 33, 42, 150, 120 };
            uint action = 0;
            foreach (var stop in new[] { Errand.Paper, Errand.Post, Errand.Bench, Errand.Window, Errand.Post })
            {
                var line = Crowd.Lines[(int)stop];
                var before = match.ForOwner(0);
                var shopper = EnterStop(match, stop, ++action);
                var ticket = shopper.Ticket;
                AdvanceTo(match, shopper, () => shopper.State == Activity.Interacting);
                Assert.AreEqual(Crowd.HostTick, shopper.ServiceTick);
                Assert.IsTrue(shopper.Aligned);
                Assert.AreEqual((byte)stop, customer.Gesture);
                Assert.AreEqual(before.Done, match.ForOwner(0).Done);
                for (int elapsed = 1; elapsed <= duration[(int)stop]; ++elapsed)
                {
                    if (stop == Errand.Window && elapsed == 40)
                        Camera.main.transform.Rotate(Vector3.up, 100);
                    StationStep(match);
                    Assert.AreEqual(ticket, shopper.Ticket);
                    Assert.AreSame(shopper, line.At(0));
                    var done = elapsed == duration[(int)stop] ? before.Done | (before.Assigned & line.Destination) : before.Done;
                    Assert.AreEqual(done, match.ForOwner(0).Done, $"{stop} age {elapsed}");
                }
                Assert.AreEqual(stop == Errand.Paper, customer.Carrying);
                Assert.AreEqual(PlazaAvatar.Tasks.None, customer.Done, "legacy grant");
                AdvanceTo(match, shopper, () => customer.AtStop.Step == PlazaAvatar.Step.None);
                Assert.Zero(shopper.Ticket);
                Assert.IsTrue(customer.GetComponent<HumanMotor>().enabled);
            }
            Assert.IsTrue(match.ForOwner(0).Complete);
            match.Step(match.Id, match.Deadline);
            Assert.AreEqual(Result.LivingFinisher, match.Outcome);
        }

        [UnityTest]
        public IEnumerator MixedQueueMovingBeforeFeedAndBreakingWindowAlignmentAllowFreshVisits()
        {
            yield return OpenKiosk(0);
            var match = Shopping(2);
            uint action = 0;
            foreach (var stop in new[] { Errand.Bench, Errand.Window })
            {
                var line = Crowd.Lines[(int)stop];
                var walker = EnterStop(match, stop, ++action);
                AdvanceTo(match, walker, () => walker.Aligned);
                int duration = stop == Errand.Bench ? 150 : 120;
                for (int tick = 1; tick < duration; ++tick) StationStep(match);
                if (stop == Errand.Bench) Interrupt(customer);
                else customer.Body.transform.Rotate(Vector3.up, 100);
                StationStep(match);
                Assert.Zero(walker.Ticket);
                Assert.AreEqual(0, (int)(match.ForOwner(0).Done & line.Destination));
                AdvanceTo(match, walker, () => customer.AtStop.Step == PlazaAvatar.Step.None);
                Assert.IsFalse(customer.Body.GetComponent<Animator>().GetBool(Walker.Sitting));
                var retry = EnterStop(match, stop, ++action);
                AdvanceTo(match, retry, () => retry.Aligned);
                for (int tick = 0; tick < duration; ++tick) StationStep(match);
                Assert.AreEqual(line.Destination, match.ForOwner(0).Done & line.Destination);
                Interrupt(customer);
                AdvanceTo(match, retry, () => customer.AtStop.Step == PlazaAvatar.Step.None);
                Assert.AreEqual(line.Destination, match.ForOwner(0).Done & line.Destination);
            }
            match.Abort(Stop.Departure);
        }

        [UnityTest] public IEnumerator MixedQueueTakesTheOpenSideAndServesTheNextNeighbour() => BlockedExit(false);
        [UnityTest] public IEnumerator MixedQueueGivesControlBackWhenBothSidesStayBlocked() => BlockedExit(true);

        IEnumerator BlockedExit(bool prolonged)
        {
            yield return OpenKiosk(0);
            var match = Shopping(2);
            var line = Crowd.Lines[(int)Errand.Post];
            var first = Neighbour(line);
            var shopper = EnterStop(match, Errand.Post, 1);
            var last = Neighbour(line);
            var ticket = shopper.Ticket;
            Assert.AreEqual(2, shopper.Place);
            AdvanceTo(match, first, () => first.Ticket == 0);
            Assert.AreEqual(ticket, shopper.Ticket);
            Assert.Zero(shopper.ServiceTick);
            Assert.AreEqual(Errands.None, match.ForOwner(0).Done);
            AdvanceTo(match, shopper, () => shopper.Aligned);
            var left = Block(line.Exit(-1));
            var right = Block(line.Exit(1));
            try
            {
                AdvanceTo(match, shopper, () => shopper.State == Activity.SteppingOut);
                var start = shopper.Position;
                for (int i = 0; i < MatchRound.Hz; ++i) StationStep(match);
                Assert.AreEqual(start, shopper.Position);
                Assert.AreEqual(ticket, shopper.Ticket);
                Assert.AreEqual(2, last.Place);
                Assert.Zero(last.ServiceTick);
                Assert.AreEqual(Errands.Post, match.ForOwner(0).Done);

                if (prolonged)
                {
                    for (int i = 0; i < 6 * MatchRound.Hz; ++i) StationStep(match);
                    Assert.AreEqual(PlazaAvatar.Step.None, customer.AtStop.Step);
                    Assert.AreEqual(PlazaAvatar.Refusal.Blocked, customer.AtStop.Refusal);
                    Assert.AreEqual(start, shopper.Position);
                    Place(customer, Vector3.zero);
                }
                else
                {
                    right.enabled = false;
                    AdvanceTo(match, shopper, () => customer.AtStop.Step == PlazaAvatar.Step.None);
                    Assert.Less(Vector3.Distance(line.Exit(1), shopper.Position), .02f);
                }
                Assert.IsTrue(customer.GetComponent<HumanMotor>().enabled);
                Assert.Zero(shopper.Ticket);
                Assert.AreEqual(Errands.Post, match.ForOwner(0).Done);
                Assert.AreEqual(1, last.Place);
                AdvanceTo(match, last, () => last.Aligned);
            }
            finally
            {
                Object.Destroy(left.gameObject);
                Object.Destroy(right.gameObject);
                match.Abort(Stop.Departure);
            }
        }

        [UnityTest]
        public IEnumerator MixedQueueDisplacedShopperDoesNotFinishWithAValidTicket()
        {
            yield return OpenKiosk(0);
            var match = Shopping(2);
            var shopper = EnterStop(match, Errand.Post, 1);
            AdvanceTo(match, shopper, () => shopper.Aligned);
            for (int i = 1; i < 42; ++i) StationStep(match);
            customer.Body.transform.position += shopper.Line.Side * .3f;
            StationStep(match);
            Assert.Zero(shopper.Ticket);
            Assert.AreEqual(Errands.None, match.ForOwner(0).Done);
            match.Abort(Stop.Departure);
        }

        [UnityTest] public IEnumerator MixedQueueDisconnectWhileSeatedFreesTheBench() => LeaveBench(true);
        [UnityTest] public IEnumerator MixedQueueAbortWhileSeatedFreesTheBench() => LeaveBench(false);

        IEnumerator LeaveBench(bool disconnect)
        {
            yield return OpenKiosk(0);
            var match = Shopping(2);
            var shopper = EnterStop(match, Errand.Bench, 1);
            var last = Neighbour(shopper.Line);
            AdvanceTo(match, shopper, () => shopper.Aligned);
            if (disconnect) customer.NetworkObject.Despawn();
            else
            {
                match.Abort(Stop.Departure);
                Assert.IsFalse(customer.Body.GetComponent<Animator>().GetBool(Walker.Sitting));
                Assert.AreEqual(PlazaAvatar.Step.None, customer.AtStop.Step);
                Assert.IsTrue(customer.GetComponent<HumanMotor>().enabled);
                Assert.IsFalse(customer.JoinStation(match, match.Id, 2, Errand.Bench));
            }
            Assert.Zero(shopper.Ticket);
            Assert.IsFalse(Crowd.People.Contains(shopper));
            Assert.AreEqual(1, last.Place);
            Assert.AreEqual(Errands.None, match.ForOwner(0).Done);
            if (disconnect) match.Abort(Stop.Departure);
        }

        [UnityTest] public IEnumerator MixedQueueHitOnLetterContactCancels() => LetterHit(42);
        [UnityTest] public IEnumerator MixedQueueHitAfterLetterContactKeepsCredit() => LetterHit(43);

        IEnumerator LetterHit(int age)
        {
            yield return OpenKiosk(0);
            var match = Shopping(2);
            var front = EnterStop(match, Errand.Post, 1);
            var next = Neighbour(front.Line);
            AdvanceTo(match, front, () => front.Aligned);
            for (int i = 1; i < age; ++i) StationStep(match);
            var dive = new Dive(match.Id, 1, 1);
            Assert.AreEqual(Rejection.None, match.Release(dive));
            StationStep(match, new[] { new Impact(dive, Contact.Human, 0) });
            Assert.AreEqual(1, match.Survivors);
            Assert.AreEqual(age == 42 ? Errands.None : Errands.Post, match.ForOwner(0).Done);
            Assert.IsFalse(customer.Alive);
            Assert.Zero(front.Ticket);
            Assert.AreEqual(1, next.Place);
            AdvanceTo(match, next, () => next.ServiceTick > 0);
            match.Abort(Stop.Departure);
        }
    }
}
