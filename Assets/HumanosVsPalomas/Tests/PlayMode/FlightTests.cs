using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        // Three birds and one human. The birds begin on slots 0, 1 and 2.
        void OpenFlight(out MatchRound match, out RoundRoofs roofs, out Dictionary<ulong, PigeonMotor> birds)
        {
            var session = game.Session;
            var seats = new ulong[] { 1, 2, 3, 0 };
            match = new MatchRound(session.Street.Round, 0, seats, 3, null);
            foreach (ulong seat in seats) match.Loaded(match.Id, seat, 0);
            match.Step(match.Id, match.Starts);
            birds = new Dictionary<ulong, PigeonMotor>();
            for (ulong bird = 1; bird <= 3; ++bird)
            {
                var slot = session.Perches[match.PerchOf(bird).Value];
                var motor = Object.Instantiate(session.Pigeon, slot.position, slot.rotation)
                    .GetComponent<PigeonMotor>();
                birds.Add(bird, motor);
                motor.PerchAt(slot);
            }
            roofs = new RoundRoofs(match, session.Perches, birds);
        }

        static void CloseFlight(MatchRound match, Dictionary<ulong, PigeonMotor> birds)
        {
            match.Abort(Stop.Cancelled);
            foreach (var motor in birds.Values) Object.Destroy(motor.gameObject);
        }

        static void Hover(PigeonMotor motor, Vector3 point)
        {
            // An enabled CharacterController leaves its collider behind until the next physics step,
            // where it can hide a perch from another bird. Recreate it at the new point.
            var shape = motor.GetComponent<CharacterController>();
            bool flying = shape.enabled;
            shape.enabled = false;
            motor.transform.position = point;
            shape.enabled = flying;
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator FlightKeepsItsSpeedAndCeilingAtAnyFrameRate([Values(30, 60, 144)] int rate)
        {
            var spot = game.Session.Layout.PigeonPerches[0];
            var motor = Object.Instantiate(Resources.Load<PlazaAvatar>("OnlinePigeon"), spot.position, spot.rotation)
                .GetComponent<PigeonMotor>();
            float before = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / rate;
            try
            {
                motor.PerchAt(spot);
                motor.TakeOff();
                Hover(motor, Vector3.up * 11);
                float highest = 0;
                motor.Move(Vector3.zero, 1, false);
                for (int i = 0; i < rate * 3; ++i)
                {
                    yield return null;
                    highest = Mathf.Max(highest, motor.transform.position.y);
                }
                Assert.That(highest, Is.InRange(12.95f, 13.001f));

                // Diagonal input and the ground run key must not add speed.
                motor.Move(new Vector3(1, 0, 1), 0, true);
                var last = motor.transform.position;
                float fastest = 0;
                for (int i = 0; i < rate; ++i)
                {
                    if (i == rate * 4 / 5) motor.Move(new Vector3(1, 0, 1), 1, true);
                    yield return null;
                    var step = motor.transform.position - last;
                    last = motor.transform.position;
                    highest = Mathf.Max(highest, last.y);
                    step.y = 0;
                    fastest = Mathf.Max(fastest, step.magnitude * rate);
                }
                Assert.AreEqual(9, fastest, .05f);
                // Level circles must not creep upwards either.
                motor.Move(Vector3.zero, 0, false);
                for (int i = 0; i < rate * 4; ++i)
                {
                    yield return null;
                    highest = Mathf.Max(highest, motor.transform.position.y);
                }
                Assert.LessOrEqual(highest, 13.01f, $"now at {motor.transform.position}");
                Assert.LessOrEqual(motor.transform.position.y, 13.01f);
                Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current);
            }
            finally
            {
                Time.captureDeltaTime = before;
                Object.Destroy(motor.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator FlightOffersTheNearestFreePerchAndHoldsItThroughTheApproach()
        {
            yield return OpenKiosk(1);
            OpenFlight(out var match, out var roofs, out var birds);
            var slots = game.Session.Perches;
            ushort id = match.Id;
            GameObject shade = null;
            try
            {
                Assert.IsNull(roofs.Offer(id, 1), "already on a perch");
                for (ulong bird = 1; bird <= 3; ++bird) Assert.IsTrue(roofs.TakeOff(id, bird));

                // Both are closest to slot 0. The second request falls to its neighbour.
                var between = Vector3.Lerp(slots[0].position, slots[4].position, .25f) + Vector3.up;
                Hover(birds[1], between);
                // Step out square to the row. The perches face diagonally, towards slot 4.
                var front = Vector3.Cross(Vector3.up, slots[4].position - slots[0].position).normalized;
                if (Vector3.Dot(front, slots[0].forward) < 0) front = -front;
                Hover(birds[2], between + front * .6f);
                Assert.AreEqual(0, roofs.Offer(id, 1));
                Assert.AreEqual(0, roofs.Offer(id, 2), $"in reach {birds[2].CanReach(slots[0])}, " +
                    $"distances {Vector3.Distance(slots[0].position, birds[2].transform.position)} and " +
                    $"{Vector3.Distance(slots[4].position, birds[2].transform.position)}");
                Assert.IsNull(roofs.Offer((ushort)(id + 1), 1), "another draw");
                Assert.IsNull(roofs.Offer(id, 0), "the human");
                Assert.IsTrue(roofs.Approach(id, 1));
                Assert.AreEqual(4, roofs.Offer(id, 2));
                Assert.IsTrue(roofs.Approach(id, 2));

                // Neither repeated input nor a dive loses the held spot.
                Assert.IsFalse(roofs.Approach(id, 1));
                Assert.IsFalse(roofs.TakeOff(id, 1));
                var dives = new RoundDives(match, MarketCover());
                Assert.AreEqual(Rejection.InvalidPose, dives.Release(new Dive(id, 1, 1), birds[1].Current,
                    birds[1].transform.position, 0, Vector3.zero));
                Assert.AreEqual(0, match.PerchOf(1));

                // Slot 8 is the last free one in this group. Try both sides of 6 m, then cover it.
                Hover(birds[3], slots[8].position + Vector3.up * 6.05f);
                Assert.IsNull(roofs.Offer(id, 3));
                Hover(birds[3], slots[8].position + Vector3.up * 5.95f);
                Assert.AreEqual(8, roofs.Offer(id, 3));
                match.SetMenu(id, 3, true);
                Assert.IsNull(roofs.Offer(id, 3));
                match.SetMenu(id, 3, false);
                shade = new GameObject("Shade");
                shade.transform.position = slots[8].position + Vector3.up * 3;
                shade.AddComponent<BoxCollider>().size = new Vector3(8, .1f, 8);
                Physics.SyncTransforms();
                Assert.IsNull(roofs.Offer(id, 3));
                Assert.IsFalse(roofs.Approach(id, 3));
                Assert.IsNull(match.PerchOf(3));
                Object.DestroyImmediate(shade);
                Physics.SyncTransforms();
                Assert.AreEqual(8, roofs.Offer(id, 3));

                yield return Until(() => birds[1].Current == PigeonMotor.Mode.Perch &&
                    birds[2].Current == PigeonMotor.Mode.Perch, 4);
                Assert.AreSame(slots[0], birds[1].Perch);
                Assert.AreSame(slots[4], birds[2].Perch);
                Assert.IsTrue(roofs.TakeOff(id, 1));
                Hover(birds[3], slots[0].position + Vector3.up);
                Assert.IsNull(match.PerchOf(1));
                Assert.AreNotEqual(0, roofs.Offer(id, 3), "the departing bird is still in the way");
                Hover(birds[1], slots[0].position + Vector3.up * 4);
                Assert.AreEqual(0, roofs.Offer(id, 3), "takeoff frees the spot");
                match.Abort(Stop.Departure);
                Assert.IsNull(roofs.Offer(id, 3));
                Assert.IsFalse(roofs.Approach(id, 3));
            }
            finally
            {
                if (shade) Object.Destroy(shade);
                CloseFlight(match, birds);
            }
        }

        [UnityTest]
        public IEnumerator FlightPenaltyHoldsOneBirdOnTheHostClockAndLeavesTheOthersFree()
        {
            yield return OpenKiosk(1);
            OpenFlight(out var match, out var roofs, out var birds);
            var slots = game.Session.Perches;
            ushort id = match.Id;
            var none = System.Array.Empty<DiveBody>();
            try
            {
                var walker = kiosk.At(0).Actor.transform;
                var visit = game.Session.Street.Bodies().Single(entry => entry.transform == walker).body;
                var neighbour = new DiveBody(visit.Id, visit.Generation, null, walker.position, walker.position);
                var dives = new RoundDives(match, MarketCover());
                Assert.IsTrue(roofs.TakeOff(id, 1));
                Assert.IsTrue(roofs.TakeOff(id, 2));
                Hover(birds[1], walker.position + Vector3.up * 2.2f);
                Assert.IsTrue(roofs.Steer(id, 1, Vector3.forward, 1, false));
                Assert.IsTrue(roofs.Aim(id, 1, walker.position, out _));
                Assert.AreEqual(Rejection.None, dives.Release(new Dive(id, 1, 1), birds[1].Current,
                    birds[1].transform.position, 0, walker.position));
                birds[1].ReleaseDive();
                var animator = birds[1].GetComponent<Animator>();
                Assert.AreNotEqual(1, animator.speed);
                Assert.IsFalse(roofs.Steer(id, 1, Vector3.forward, 1, false), "no steering in a dive");

                dives.Step(match.Now + 1, new[] { neighbour });
                Assert.AreEqual(1, match.Mistakes);
                Assert.AreEqual(PigeonMotor.Mode.Perch, birds[1].Current);
                Assert.AreEqual(1, animator.speed, "the stretched dive clip must not reach the roof");
                var roof = birds[1].Perch;
                var street = roof.position + roof.forward * 4 + Vector3.down * 4;
                long unlock = match.Now + 300;

                void Locked()
                {
                    Assert.IsFalse(roofs.Steer(id, 1, Vector3.forward, 1, false));
                    Assert.IsFalse(roofs.TakeOff(id, 1));
                    Assert.IsNull(roofs.Offer(id, 1));
                    Assert.IsFalse(roofs.Aim(id, 1, street, out _));
                    Assert.AreSame(roof, birds[1].Perch);
                }

                Locked();
                match.SetMenu(id, 1, true);
                Locked();
                match.SetMenu(id, 1, false);
                Locked();
                for (int i = 0; i < 5; ++i) yield return null;
                Assert.AreEqual(roof.position, birds[1].transform.position);

                // The other two can aim, fly and take a perch while this one waits.
                var free = Enumerable.Range(0, slots.Count).First(slot =>
                    birds.Keys.All(bird => match.PerchOf(bird) != slot));
                Hover(birds[2], slots[free].position + Vector3.up);
                Assert.IsTrue(roofs.Steer(id, 2, Vector3.forward, 0, false));
                Assert.AreEqual(free, roofs.Offer(id, 2));
                Assert.IsTrue(roofs.Approach(id, 2));
                var other = birds[3].Perch;
                Assert.IsTrue(roofs.Aim(id, 3, other.position + other.forward * 4 + Vector3.down * 4, out _));

                dives.Step(unlock - 1, none);
                Locked();
                dives.Step(unlock, none);
                Assert.IsTrue(roofs.Aim(id, 1, street, out _));
                Assert.IsTrue(roofs.TakeOff(id, 1));
                Assert.AreEqual(PigeonMotor.Mode.Fly, birds[1].Current);

                // A miss only delays the next attack.
                Hover(birds[1], walker.position + Vector3.up * 2.2f);
                Assert.AreEqual(Rejection.None, dives.Release(new Dive(id, 1, 2), birds[1].Current,
                    birds[1].transform.position, 0, walker.position));
                for (int i = 0; i < 10 && match.ForOwner(1).Misses == 0; ++i) dives.Step(match.Now + 1, none);
                Assert.AreEqual(1, match.ForOwner(1).Misses);
                Assert.IsTrue(roofs.Steer(id, 1, Vector3.zero, 0, false));
                Assert.IsFalse(roofs.Aim(id, 1, walker.position, out _));
                dives.Step(match.ForOwner(1).AttackAt - 1, none);
                Assert.IsFalse(roofs.Aim(id, 1, walker.position, out _));
                dives.Step(match.ForOwner(1).AttackAt, none);
                Assert.IsTrue(roofs.Aim(id, 1, walker.position, out _));
            }
            finally { CloseFlight(match, birds); }
        }
    }
}
