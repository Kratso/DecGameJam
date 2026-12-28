using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        static MatchRound DivingRound(ushort id)
        {
            var match = new MatchRound(id, 0, new ulong[] { 1, NetworkManager.ServerClientId }, 1, null);
            match.Loaded(id, 0, 0);
            match.Loaded(id, 1, 0);
            match.Step(id, match.Starts);
            return match;
        }

        DiveSweep MarketCover()
        {
            Physics.SyncTransforms();
            return new DiveSweep(market.GetPhysicsScene(), game.Session.Layout.GetComponentsInChildren<Collider>());
        }

        [UnityTest]
        public IEnumerator DiveUsesTheMarketRoofGroundAndRealControllerDimensions()
        {
            var layout = game.Session.Layout;
            var pigeon = Resources.Load<PlazaAvatar>("OnlinePigeon").GetComponent<CharacterController>();
            var human = Resources.Load<PlazaAvatar>("OnlineHuman").GetComponent<CharacterController>();
            Assert.AreEqual(.12f, pigeon.radius);
            Assert.AreEqual(.35f, pigeon.height);
            Assert.AreEqual(.185f, pigeon.center.y);
            Assert.AreEqual(.28f, human.radius);
            Assert.AreEqual(1.75f, human.height);
            Assert.AreEqual(.895f, human.center.y);
            var cover = MarketCover();
            foreach (var perch in layout.PigeonPerches)
            {
                var match = DivingRound(1);
                var dives = new RoundDives(match, cover);
                var aim = perch.position + perch.forward * 4 + Vector3.down * 4;
                Assert.AreEqual(Rejection.None, dives.Release(new Dive(1, 1, 1), PigeonMotor.Mode.Perch,
                    perch.position, perch.eulerAngles.y, aim), perch.name);
            }
            foreach (var support in layout.PigeonPerches.Concat(layout.HumanStarts))
            {
                var match = DivingRound(1);
                var dives = new RoundDives(match, cover);
                var feet = support.position + Vector3.up * 2.4f;
                Assert.AreEqual(Rejection.None, dives.Release(new Dive(1, 1, 1), PigeonMotor.Mode.Fly,
                    feet, 0, support.position + Vector3.down * 3));
                for (int i = 0; i < 6; ++i)
                    dives.Step(match.Now + 1, System.Array.Empty<DiveBody>());
                Assert.AreEqual(Contact.Miss, match.ForOwner(1).LastContact, support.name);
                Assert.That(match.ForOwner(1).AttackAt - match.Starts - 90, Is.InRange(4L, 5L));
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DiveCanStrikeTheActualLayerTwoNeighbourAtTheCounter()
        {
            yield return OpenKiosk(1);
            var walker = kiosk.At(0).Actor;
            Assert.AreEqual(2, walker.layer);
            var shape = walker.GetComponent<CapsuleCollider>();
            Assert.AreEqual(.28f, shape.radius);
            Assert.AreEqual(1.75f, shape.height);
            Assert.AreEqual(.895f, shape.center.y);
            var street = game.Session.Street;
            var visit = street.Bodies().Single(entry => entry.transform == walker.transform).body;
            var feet = walker.transform.position;
            var neighbour = new DiveBody(visit.Id, visit.Generation, null, feet, feet);
            var match = DivingRound(street.Round);
            var dives = new RoundDives(match, MarketCover());
            Assert.AreEqual(Rejection.None, dives.Release(new Dive(match.Id, 1, 1), PigeonMotor.Mode.Fly,
                feet + Vector3.up * 2.2f, 0, feet));
            dives.Step(match.Now + 1, new[] { neighbour });
            Assert.AreEqual(1, match.Mistakes);
            Assert.AreEqual(match.Now + 300, match.ForOwner(1).AttackAt);
            Assert.IsTrue(customer.Alive);
        }

        [UnityTest] public IEnumerator DiveOnTick32CancelsPaper() => DiveAtCounter(32);
        [UnityTest] public IEnumerator DiveOnTick33BeatsPaper() => DiveAtCounter(33);
        [UnityTest] public IEnumerator DiveOnTick34KeepsPaper() => DiveAtCounter(34);

        [UnityTest]
        public IEnumerator RoofRecoveryUsesTheOnlyFreeMarketSpotAndStopsEarlyTakeoff()
        {
            yield return OpenKiosk(1);
            var session = game.Session;
            var slots = session.Perches;
            ushort id = session.Street.Round;
            var seats = new ulong[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 0 };
            var match = new MatchRound(id, 0, seats, 11, null);
            foreach (var seat in seats) match.Loaded(id, seat, 0);
            match.Step(id, match.Starts);
            var birds = new Dictionary<ulong, PigeonMotor>();
            try
            {
                for (ulong bird = 1; bird <= 11; ++bird)
                {
                    var slot = slots[match.PerchOf(bird).Value];
                    var actor = Object.Instantiate(session.Pigeon, slot.position, slot.rotation);
                    var motor = actor.GetComponent<PigeonMotor>();
                    birds.Add(bird, motor);
                    motor.PerchAt(slot);
                }
                var roofs = new RoundRoofs(match, slots, birds);
                var walker = kiosk.At(0).Actor.transform;
                var visit = session.Street.Bodies().Single(entry => entry.transform == walker).body;
                var neighbour = new DiveBody(visit.Id, visit.Generation, null, walker.position, walker.position);
                Assert.IsTrue(roofs.TakeOff(id, 1));
                birds[1].transform.position = walker.position + Vector3.up * 2.2f;
                var dives = new RoundDives(match, MarketCover());
                Assert.AreEqual(Rejection.None, dives.Release(new Dive(id, 1, 1), birds[1].Current,
                    birds[1].transform.position, 0, walker.position));

                // Spot four is next to zero. A failed approach frees the reservation.
                Assert.IsTrue(roofs.TakeOff(id, 5));
                birds[5].transform.position = slots[4].position + Vector3.up * 10;
                Assert.IsFalse(roofs.Approach(id, 5, 0));
                Assert.IsNull(match.PerchOf(5));
                birds[5].transform.position = slots[4].position;
                Physics.SyncTransforms();
                Assert.IsTrue(roofs.Approach(id, 5, 0));
                Assert.AreEqual(PigeonMotor.Mode.Approach, birds[5].Current);
                match.SetMenu(id, 1, true);
                dives.Step(match.Now + 1, new[] { neighbour });
                Assert.AreEqual(1, match.Mistakes);
                Assert.AreEqual(PigeonMotor.Mode.Perch, birds[1].Current);
                Assert.AreSame(slots[4], birds[1].Perch);
                Assert.AreEqual(slots[4].position, birds[1].transform.position);
                Assert.AreEqual(11, birds.Values.Select(m => m.Perch).Distinct().Count());
                long unlock = match.Now + 300;
                match.SetMenu(id, 1, false);
                dives.Step(unlock - 1, System.Array.Empty<DiveBody>());
                Assert.IsFalse(roofs.TakeOff(id, 1));
                Assert.AreSame(slots[4], birds[1].Perch);
                Assert.IsTrue(roofs.TakeOff(id, 2));
                dives.Step(unlock, System.Array.Empty<DiveBody>());
                Assert.IsTrue(roofs.TakeOff(id, 1));
                Assert.AreEqual(PigeonMotor.Mode.Fly, birds[1].Current);
                Assert.IsNull(birds[1].Perch);
                Assert.IsNull(match.PerchOf(1));
            }
            finally
            {
                match.Abort(Stop.Cancelled);
                foreach (var motor in birds.Values) Object.Destroy(motor.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator CancellingADiveReleasesTheKioskBeforeTheNextRound()
        {
            yield return OpenKiosk(0);
            var session = game.Session;
            var street = session.Street;
            var match = DivingRound(street.Round);
            match.Ended += street.Close;
            match.Ended += () => customer.NetworkObject.Despawn();
            Ask(1);
            var front = kiosk.At(0);
            var body = customer.Body;
            yield return Until(() => front.ServiceTick > 0, 8);
            var dives = new RoundDives(match, MarketCover());
            var feet = kiosk.Slot(0) - kiosk.Face * 2 + Vector3.up * 4;
            Assert.AreEqual(Rejection.None, dives.Release(new Dive(match.Id, 1, 1),
                PigeonMotor.Mode.Fly, feet, 0, kiosk.Slot(0)));
            Assert.AreEqual(1, dives.ActiveCount);
            match.Abort(Stop.Cancelled);
            Assert.Zero(dives.ActiveCount);
            Assert.Zero(front.Ticket);
            Assert.Zero(kiosk.Count);
            Assert.Zero(Crowd.People.Count);
            Assert.Zero(session.Avatars.Count);
            Assert.IsFalse(street.Open || street.Ready);
            yield return null;
            Assert.IsFalse(body);

            StartKioskRound(0);
            Assert.AreNotEqual(match.Id, street.Round);
            Ask(1, roundOffset: -1);
            Assert.Zero(kiosk.Count);
            Assert.AreEqual(PlazaAvatar.Tasks.None, customer.Done);
            Ask(1);
            Assert.AreEqual(1, kiosk.Count);
            Assert.AreNotSame(front, kiosk.At(0));
            dives.Step(match.Now + 1, System.Array.Empty<DiveBody>());
            yield return Until(() => customer.Carrying, 8);
            Assert.AreEqual(PlazaAvatar.Tasks.Paper, customer.Done);
            Assert.Zero(front.Ticket);
            Assert.IsFalse(front.Bought);
            Assert.Zero(match.ForOwner(1).LastImpact);
        }

        IEnumerator DiveAtCounter(int when)
        {
            Walker front = null;
            MatchRound match = null;
            RoundDives dives = null;
            PublicBody visit = default;
            var previous = Vector3.zero;
            int impact = -1, credit = -1, observed = 0;
            var released = Rejection.NotPlaying;
            bool hadPaper = false;

            void Resolve(Impact hit)
            {
                if (hit.Kind != Contact.Human || hit.Target != customer.OwnerClientId) return;
                impact = (int)(match.Now - match.Starts);
                hadPaper = front.Bought && customer.Carrying && customer.Done == PlazaAvatar.Tasks.Paper;
                customer.EndLife();
            }

            // Subscribe before PlazaStreet.Publish. The real walker will try to transfer
            // the paper later in this very tick, including during a multi-tick frame.
            void BeforePublish()
            {
                if (front == null || front.ServiceTick == 0 || impact >= 0) return;
                int age = game.Session.Manager.NetworkTickSystem.LocalTime.Tick - front.ServiceTick;
                observed = age;
                var feet = front.Actor.transform.position;
                if (age == when - 2)
                {
                    // Approach from the queue side. 1.5 m to first contact takes three ticks.
                    var aim = feet + Vector3.up * 1.2f;
                    var centre = aim - kiosk.Face * 1.6f + Vector3.up * 1.2f;
                    released = dives.Release(new Dive(match.Id, 1, 1), PigeonMotor.Mode.Fly,
                        centre - Vector3.up * .185f, 0, aim);
                }
                var buyer = new DiveBody(visit.Id, visit.Generation, customer.OwnerClientId, previous, feet);
                previous = feet;
                dives.Step(match.Starts + age, new[] { buyer });
            }

            void AfterPublish()
            {
                if (front == null || credit >= 0 || customer.Done != PlazaAvatar.Tasks.Paper) return;
                int age = Crowd.HostTick - front.ServiceTick;
                if (match.TryCreditPaper(match.Id, match.Starts + age, customer.OwnerClientId))
                    credit = age;
            }

            try
            {
                yield return OpenKiosk(0, BeforePublish);
                var street = game.Session.Street;
                match = DivingRound(street.Round);
                match.ImpactResolved += Resolve;
                dives = new RoundDives(match, MarketCover());
                visit = street.Bodies().Single(entry => entry.transform == customer.Body.transform).body;
                Ask(1);
                Assert.AreEqual(1, kiosk.Count, customer.AtStop.Refusal.ToString());
                front = kiosk.At(0);
                previous = front.Actor.transform.position;
                game.Session.Manager.NetworkTickSystem.Tick += AfterPublish;
                yield return Until(() => impact >= 0 || observed > when, 8);
                Assert.AreEqual(Rejection.None, released);
                Assert.AreEqual(when, impact);
                Assert.AreEqual(Result.LastHumanDown, match.Outcome);
                Assert.AreEqual(1, match.ForOwner(1).Hits);
                Assert.IsFalse(match.CanTransmit(customer.OwnerClientId));
                bool credited = when > PublicBody.PaperTicks;
                Assert.AreEqual(credited ? PublicBody.PaperTicks : -1, credit);
                Assert.AreEqual(credited, hadPaper);
                Assert.AreEqual(credited, match.ForOwner(customer.OwnerClientId).Paper);
                Assert.AreEqual(credited ? PlazaAvatar.Tasks.Paper : PlazaAvatar.Tasks.None, customer.Done);
                Assert.IsFalse(customer.Alive || customer.Carrying || customer.Body.activeSelf);
                Assert.Zero(front.Ticket);
                Assert.Zero(kiosk.Count);
                Assert.IsFalse(Crowd.People.Contains(front));
                Assert.AreEqual(PlazaAvatar.Step.None, customer.AtStop.Step);
            }
            finally
            {
                if (match != null) match.ImpactResolved -= Resolve;
                var clock = game.Session.Manager.NetworkTickSystem;
                if (clock != null)
                {
                    clock.Tick -= BeforePublish;
                    clock.Tick -= AfterPublish;
                }
            }
        }
    }
}
