using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        // The host plays the human. Bird 1 has a body on the first perch but nobody at the controls.
        LiveRound OpenLive(int? limit, out PigeonMotor motor, int? card = null, int? rotation = null)
        {
            var session = game.Session;
            var seats = new ulong[] { 1, 0 };
            var slot = session.Perches[0];
            motor = Object.Instantiate(session.Pigeon, slot.position, slot.rotation).GetComponent<PigeonMotor>();
            motor.PerchAt(slot);
            var match = new MatchRound(session.Street.Round, session.Manager.NetworkTickSystem.LocalTime.Tick, seats, 1, limit);
            if (card.HasValue) Assert.IsTrue(match.DealErrands(new Pick(card.Value)));
            var live = new LiveRound(match, session, new Dictionary<ulong, PigeonMotor> { [1] = motor }, rotation);
            session.Live = live;
            live.Begin(seats);
            session.Room.Report();
            return live;
        }

        void CloseLive(LiveRound live, PigeonMotor motor)
        {
            live.Match.Abort(Stop.Cancelled);
            game.Session.Live = null;
            if (motor) Object.Destroy(motor.gameObject);
        }

        // From over the street in front of the kiosk, so its roof is never in the way.
        void DiveAtTheCounter(LiveRound live, PigeonMotor motor, Vector3 feet)
        {
            live.TakeOff(1);
            Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current);
            var aim = feet + Vector3.up * 1.2f;
            Hover(motor, aim - kiosk.Face * 3.2f + Vector3.up * 1.8f);
            Assert.AreEqual(Rejection.None, live.Dive(1, aim));
            Assert.AreEqual(PigeonMotor.Mode.Dive, motor.Current);
        }

        [UnityTest]
        public IEnumerator LiveCountdownHoldsEverybodyThenAMistakeSendsTheBirdToARoof()
        {
            yield return OpenKiosk(1);
            Place(customer, game.Session.Layout.HumanStarts[0].position);
            var live = OpenLive(null, out var motor);
            try
            {
                var room = game.Session.Room;
                var walker = kiosk.At(0);
                var stood = customer.transform.position;
                int steps = Crowd.HostSteps;
                Assert.AreEqual(Phase.Countdown, room.State.Stage);
                Assert.IsFalse(room.Running);
                Assert.AreEqual(Rejection.InvalidAim, live.Dive(1, walker.Position));
                live.TakeOff(1);
                Assert.AreEqual(PigeonMotor.Mode.Perch, motor.Current);
                float end = Time.realtimeSinceStartup + 1;
                while (Time.realtimeSinceStartup < end)
                {
                    customer.Drive(Vector3.forward, 0, true);
                    Assert.AreEqual(steps, Crowd.HostSteps);
                    yield return null;
                }
                Assert.AreEqual(stood, customer.transform.position);
                yield return Until(() => room.Running, 5);
                Assert.That(room.State.Until - game.Session.Manager.ServerTime.Time, Is.InRange(179.0, 180.1));

                DiveAtTheCounter(live, motor, walker.Position);
                yield return Until(() => room.State.Mistakes == 1, 3);
                Assert.IsFalse(walker.Actor && walker.Actor.activeSelf);
                Assert.AreEqual(PigeonMotor.Mode.Perch, motor.Current);
                Assert.That(motor.RecoveryLeft, Is.InRange(9f, 10.1f));
                Assert.AreEqual(RoundState.Unlimited, room.State.Limit);
                live.Steer(1, Vector3.forward, 1, false, false, default);
                live.TakeOff(1);
                Assert.AreEqual(PigeonMotor.Mode.Perch, motor.Current, "the penalty holds the bird on the roof");
                Assert.AreEqual(Phase.Playing, room.State.Stage);
                Assert.IsTrue(customer.Alive);
                Assert.AreEqual(new Score { Assigned = Errands.Paper }, customer.Own, "a human learns nothing private from the hit");
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveLastHumanEndsTheMatchAndFreezesTheStreet()
        {
            yield return OpenKiosk(0);
            Place(customer, kiosk.Slot(0));
            var live = OpenLive(1, out var motor);
            try
            {
                var room = game.Session.Room;
                yield return Until(() => room.Running, 5);
                DiveAtTheCounter(live, motor, customer.transform.position);
                yield return Until(() => room.State.Stage == Phase.Finished, 3);
                Assert.AreEqual(Result.LastHumanDown, room.State.Outcome);
                Assert.IsFalse(customer.Alive);
                Assert.IsFalse(customer.Body.activeSelf);
                Assert.AreEqual(1, live.Match.ForOwner(1).Hits);
                Assert.Zero(room.State.Mistakes);
                Assert.IsFalse(motor.enabled);
                int steps = Crowd.HostSteps;
                yield return new WaitForSecondsRealtime(.3f);
                Assert.AreEqual(steps, Crowd.HostSteps);
                Assert.IsTrue(game.MenuOpen, "the result needs the menu");
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveMissRecoversInTheAirAndTheBirdCanDiveAgain()
        {
            yield return OpenKiosk(1);
            Place(customer, game.Session.Layout.HumanStarts[0].position);
            var live = OpenLive(1, out var motor);
            try
            {
                var room = game.Session.Room;
                var walker = kiosk.At(0);
                yield return Until(() => room.Running, 5);
                // Two metres short of the only neighbour in line.
                DiveAtTheCounter(live, motor, walker.Position - kiosk.Face * 2 - Vector3.up * 1.1f);
                yield return Until(() => live.Match.ForOwner(1).Misses == 1, 4);
                Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current);
                Assert.That(motor.RecoveryLeft, Is.InRange(2f, 3.1f));
                Assert.AreEqual(Rejection.InvalidAim, live.Dive(1, walker.Position), "still recovering");
                // Climb away, as a player would. A miss only locks the next attack, not the wings.
                // A bird left alone this low circles into the stalls and lands, where it cannot aim.
                float low = motor.transform.position.y;
                live.Steer(1, Vector3.zero, 1, false, false, default);
                yield return Until(() => live.Match.Now >= live.Match.ForOwner(1).AttackAt && motor.RecoveryLeft <= 0, 5);
                Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current);
                Assert.Greater(motor.transform.position.y, low + 2);
                Assert.IsTrue(walker.Actor && walker.Actor.activeSelf);
                // The neighbour may have walked off with a paper. Use the same clear line to the counter.
                var aim = kiosk.Slot(0) + Vector3.up * 1.2f;
                Hover(motor, aim - kiosk.Face * 3.2f + Vector3.up * 1.8f);
                Assert.AreEqual(Rejection.None, live.Dive(1, aim));
                yield return Until(() => live.Match.ForOwner(1).AttackAt > live.Match.Now &&
                    motor.Current != PigeonMotor.Mode.Dive, 4);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveMistakeLimitEndsTheMatchForTheHumans()
        {
            yield return OpenKiosk(1);
            Place(customer, game.Session.Layout.HumanStarts[0].position);
            var live = OpenLive(1, out var motor);
            try
            {
                var room = game.Session.Room;
                yield return Until(() => room.Running, 5);
                DiveAtTheCounter(live, motor, kiosk.At(0).Position);
                yield return Until(() => room.State.Stage == Phase.Finished, 3);
                Assert.AreEqual(Result.MistakeLimit, room.State.Outcome);
                Assert.AreEqual(1, room.State.Mistakes);
                Assert.IsTrue(customer.Alive);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LivePaperCountsAndTheBuyerWinsAtTheDeadline()
        {
            yield return OpenKiosk(0);
            var live = OpenLive(1, out var motor);
            try
            {
                var room = game.Session.Room;
                Ask(1);
                Assert.Zero(kiosk.Count, "nobody shops before the countdown ends");
                yield return Until(() => room.Running, 5);
                Ask(2);
                Assert.AreEqual(1, kiosk.Count, customer.AtStop.Refusal.ToString());
                yield return Until(() => customer.Own.Paper, 8);
                Assert.IsTrue(live.Match.ForOwner(0).Complete);
                Assert.IsTrue(customer.Carrying);
                // Skip the quiet middle of the match.
                live.Match.Step(live.Match.Id, live.Match.Deadline - 5);
                yield return Until(() => room.State.Stage == Phase.Finished, 3);
                Assert.AreEqual(Result.LivingFinisher, room.State.Outcome);
                Assert.AreEqual(180, room.State.Elapsed);
            }
            finally { CloseLive(live, motor); }
        }

        void Press(ushort sequence, PlazaAvatar.Offer offer) =>
            customer.RequestRpc(game.Session.Street.Round, sequence, game.Session.Manager.ServerTime.Tick,
                PlazaAvatar.Action.Interact, default, offer);

        [UnityTest]
        public IEnumerator LiveErrandsServeAllFourStopsAndOnlyTheListCounts()
        {
            yield return OpenKiosk(0);
            // Letter, bench and shop window. The newspaper is a decoy.
            var live = OpenLive(null, out var motor, 2);
            try
            {
                var room = game.Session.Room;
                var expected = Errands.None;
                Assert.AreEqual(Errands.Post | Errands.Bench | Errands.Window, customer.Own.Assigned);
                yield return Until(() => room.Running, 5);
                ushort pressed = 0;
                foreach (var stop in Stations)
                {
                    var line = Crowd.Lines[(int)stop];
                    Place(customer, line.Tail);
                    Assert.AreEqual(PlazaAvatar.OfferAt(stop), customer.Available);
                    // An offer for another stop cannot reach this line.
                    Press(++pressed, stop == Errand.Window ? PlazaAvatar.Offer.Line : PlazaAvatar.Offer.Window);
                    Assert.AreEqual(PlazaAvatar.Step.None, customer.AtStop.Step);
                    Press(++pressed, customer.Available);
                    Assert.AreNotEqual(PlazaAvatar.Step.None, customer.AtStop.Step, $"{stop} {customer.AtStop.Refusal}");
                    yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.Buying, 15);
                    Assert.AreEqual(stop, customer.AtStop.Stop);
                    Assert.AreEqual(expected, customer.Own.Done);
                    yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.None, 15);
                    expected |= customer.Own.Assigned & line.Destination;
                    Assert.AreEqual(expected, customer.Own.Done, $"after {stop}");
                    Assert.IsTrue(customer.GetComponent<HumanMotor>().enabled);
                }
                Assert.IsTrue(live.Match.ForOwner(0).Complete);
                live.Match.Step(live.Match.Id, live.Match.Deadline - 5);
                yield return Until(() => room.State.Stage == Phase.Finished, 3);
                Assert.AreEqual(Result.LivingFinisher, room.State.Outcome);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveErrandsMovingOffTheBenchEarnsNothingAndCanBeRetried()
        {
            yield return OpenKiosk(0);
            var live = OpenLive(null, out var motor, 2);
            try
            {
                yield return Until(() => game.Session.Room.Running, 5);
                var bench = Crowd.Lines[(int)Errand.Bench];
                for (ushort attempt = 1; attempt <= 2; ++attempt)
                {
                    Place(customer, bench.Tail);
                    Press(attempt, PlazaAvatar.Offer.Bench);
                    yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.Buying, 15);
                    if (attempt == 1)
                    {
                        yield return new WaitForSeconds(2);
                        Interrupt(customer);
                    }
                    yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.None, 15);
                    Assert.AreEqual(attempt == 1 ? Errands.None : Errands.Bench, customer.Own.Done);
                }
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveErrandsCountAStreetTripOnlyOnceBackInside()
        {
            yield return OpenKiosk(0);
            // Street, bench and shop window.
            var live = OpenLive(null, out var motor, 0);
            try
            {
                yield return Until(() => game.Session.Room.Running, 5);
                Place(customer, new Vector3(0, 0, -31.5f));
                Assert.AreEqual(PlazaAvatar.Offer.Street, customer.Available);
                Press(1, PlazaAvatar.Offer.Street);
                Assert.AreEqual(PlazaAvatar.Stage.Leaving, customer.Outing.Stage);
                yield return Until(() => customer.Away, 40);
                Assert.AreEqual(Errands.None, customer.Own.Done);
                yield return Until(() => customer.Outing.Stage == PlazaAvatar.Stage.None, 60);
                // Every player's score follows at the end of the same host tick.
                yield return Until(() => customer.Own.Done == Errands.Street, 1);
                Assert.IsTrue(customer.Alive);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveMatchNeedsASecondPlayerAndKeepsItsRules()
        {
            yield return OpenKiosk(0);
            var room = game.Session.Room;
            Assert.IsFalse(room.CanStart);
            Assert.IsFalse(room.StartMatch());
            Assert.IsNull(game.Session.Live);
            Assert.Zero(room.Limit);
            room.SetLimit(-2);
            room.SetLimit(100);
            Assert.Zero(room.Limit);
            room.SetLimit(RoundState.Unlimited);
            Assert.AreEqual(RoundState.Unlimited, room.Limit);
            room.SetLimit(4);
            Assert.AreEqual(4, room.Limit);
            Assert.IsFalse(room.State.Active);
        }
    }
}
