using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;
using Mode = HumanosVsPalomas.PigeonMotor.Mode;

namespace HumanosVsPalomas.PlayTests
{
    public sealed class DiveTests
    {
        static readonly Vector3 Start = Vector3.up * 2.4f;
        static readonly Vector3 Offset = Vector3.up * .185f;
        static readonly DiveBody Buyer = new(7, 1, 0, Vector3.zero, Vector3.zero);
        static readonly DiveBody Walker = new(4, 1, null, Vector3.zero, Vector3.zero);
        Scene scene;
        MatchRound round;
        DiveSweep sweep;
        RoundDives dives;

        [SetUp]
        public void Open()
        {
            scene = SceneManager.CreateScene("Dive tests", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var seats = new ulong[] { 1, 2, 0, 3 };
            round = new MatchRound(1, 0, seats, 2, null);
            foreach (ulong seat in seats) round.Loaded(1, seat, 0);
            round.Step(1, round.Starts);
            Cover();
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        BoxCollider Box(Vector3 centre, int layer = 0)
        {
            var obj = new GameObject("Test solid") { layer = layer };
            SceneManager.MoveGameObjectToScene(obj, scene);
            obj.transform.position = centre;
            var box = obj.AddComponent<BoxCollider>();
            box.size = new Vector3(.5f, .1f, .5f);
            return box;
        }

        void Cover(params Collider[] solids)
        {
            Physics.SyncTransforms();
            sweep = new DiveSweep(scene.GetPhysicsScene(), solids);
            dives = new RoundDives(round, sweep);
        }

        Rejection Fly(ushort sequence = 1, ulong bird = 1) =>
            dives.Release(new Dive(1, bird, sequence), Mode.Fly, Start - Offset, 0, Vector3.zero);

        void Tick(params DiveBody[] people) => dives.Step(round.Now + 1, people);

        [Test]
        public void OnlyFiniteDownwardAimFromFlightOrPerchCommits()
        {
            ushort sequence = 0;
            Rejection Try(Mode mode, Vector3 centre, Vector3 aim) =>
                dives.Release(new Dive(1, 1, ++sequence), mode, centre - Offset, 0, aim);

            foreach (var mode in new[] { Mode.Ground, Mode.Approach, Mode.Dive })
                Assert.AreEqual(Rejection.InvalidPose, Try(mode, Start, Vector3.zero));
            Assert.AreEqual(Rejection.InvalidPose, Try(Mode.Fly, Vector3.positiveInfinity, Vector3.zero));
            foreach (var point in new[] { Start, Start + Vector3.up, Start + Vector3.down * .8f,
                Start + Vector3.right * 8 + Vector3.down, new Vector3(0, float.NaN, 0), Vector3.negativeInfinity })
                Assert.AreEqual(Rejection.InvalidAim, Try(Mode.Fly, Start, point));
            Assert.AreEqual(Rejection.OutOfRange, Try(Mode.Fly, Start, Start + Vector3.down * 40.01f));
            Assert.AreEqual(Rejection.Stale, Fly(sequence));
            Assert.IsTrue(round.CanMove(1));
            Assert.AreEqual(Rejection.None, Try(Mode.Fly, Start, Start + Vector3.down * 40));
            Assert.AreEqual(Rejection.Diving, Try(Mode.Fly, Start, Start + Vector3.right + Vector3.down));
            round.SetMenu(1, 1, true);
            Tick(Buyer);
            Assert.AreEqual(Contact.Human, round.ForOwner(1).LastContact);
            Assert.IsFalse(round.CanTransmit(1));
        }

        [Test]
        public void FastBystanderInterceptsTheDiveAsTheBuyerStepsAway()
        {
            Assert.AreEqual(Rejection.None, Fly());
            var escaping = new DiveBody(7, 1, 0, Vector3.zero, Vector3.right * 2);
            var crossing = new DiveBody(4, 1, null, Vector3.left * 3, Vector3.right * .5f);
            Tick(escaping, crossing);
            Assert.IsFalse(round.ForOwner(0).Eliminated);
            Assert.AreEqual(Contact.Neighbour, round.ForOwner(1).LastContact);
            Assert.AreEqual(1, round.Mistakes);
            Assert.AreEqual(round.Now + 300, round.ForOwner(1).AttackAt);
            Assert.IsFalse(round.CanMove(1));
            dives.Step(round.Now + 299, new[] { crossing });
            Assert.AreEqual(Rejection.Recovering, Fly(2));
            Tick();
            Assert.AreEqual(Rejection.None, Fly(3));
            Tick(Walker, new DiveBody(4, 2, null, Vector3.zero, Vector3.zero));
            Assert.AreEqual(2, round.Mistakes, "a new visit of the same street ID can be hit");
        }

        [Test]
        public void RelativeMotionCoversCapsSideTangentsAndInitialOverlaps()
        {
            float At(Vector3 start, Vector3 delta) => sweep.First(round, start, delta, 0, 1, new[] { Buyer }, out _);
            Assert.AreEqual(.455f / .6f, At(Start, Vector3.down * .6f), .0001f);
            Assert.AreEqual(.845f, At(Vector3.down, Vector3.up), .0001f);
            Assert.AreEqual(.3f, At(new Vector3(-1, 1, 0), Vector3.right * 2), .0001f);
            Assert.AreEqual(.5f, At(new Vector3(-1, 1, .4f), Vector3.right * 2), .0003f);
            Assert.IsTrue(float.IsInfinity(At(new Vector3(-1, 1, .401f), Vector3.right * 2)));
            Assert.AreEqual(0, At(Vector3.up, Vector3.zero));
            Assert.IsTrue(float.IsInfinity(At(Vector3.one, Vector3.zero)));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void EarliestSolidOrPedestrianWins(bool inFront)
        {
            Cover(Box(Vector3.up * (inFront ? 2 : 1.65f)));
            Assert.AreEqual(Rejection.None, Fly());
            Tick(Buyer);
            Assert.AreEqual(inFront ? Contact.Miss : Contact.Human, round.ForOwner(1).LastContact);
            Assert.AreEqual(!inFront, round.ForOwner(0).Eliminated);
            Assert.AreEqual(round.Now + (inFront ? 90 : 60), round.ForOwner(1).AttackAt);
        }

        [Test]
        public void FastHumanCrossesBeforeTheNeighbourAndTiesUseOnlyVisitNumbers()
        {
            var start = Vector3.up;
            var delta = Vector3.down * .6f;
            var human = new DiveBody(7, 1, 0, Vector3.left, Vector3.right * 3);
            var other = new DiveBody(4, 1, null, Vector3.right * 3, Vector3.left);
            Assert.AreEqual(.15f, sweep.First(round, start, delta, 0, 1, new[] { other, human }, out var hit), .0001f);
            Assert.AreEqual(0UL, hit.Player);
            foreach (var people in new[] { new[] { Buyer, Walker }, new[] { Walker, Buyer } })
            {
                Assert.Zero(sweep.First(round, start, delta, 0, 1, people, out hit));
                Assert.AreEqual(Walker.Visit, hit.Visit);
            }
        }

        [Test]
        public void CrowdedCastsAndOverlapsSkipSelfCosmeticsHelpersAndTriggers()
        {
            for (int i = 0; i < 80; ++i)
            {
                Box(Start);
                Box(Start + Vector3.down * .3f);
            }
            var trigger = Box(Start);
            trigger.isTrigger = true;
            var boundary = Box(Start, 2);
            var near = Box(Vector3.up * 1.95f);
            var embedded = Box(Start);
            embedded.enabled = false;
            Cover(trigger, boundary, Box(Vector3.up * 1.8f), near, embedded);
            Assert.AreEqual(.225f, sweep.Cover(Start, Vector3.down), .001f);
            near.enabled = false;
            Assert.AreEqual(.375f, sweep.Cover(Start, Vector3.down), .001f);
            Assert.AreEqual(Rejection.None, Fly());
            embedded.enabled = true;
            Physics.SyncTransforms();
            Assert.Zero(sweep.Cover(Start, Vector3.down));
            Tick(Buyer);
            Assert.AreEqual(Contact.Miss, round.ForOwner(1).LastContact);
        }

        [Test]
        public void BlockedPerchConsumesSequenceAndTheLaunchItselfCanBeHit()
        {
            // The centre line clears this lip by 9 cm. The bird's side clips it.
            var rim = Box(Start + new Vector3(.9f, .25f, .34f));
            Cover(rim);
            Rejection Leap(ushort sequence) => dives.Release(new Dive(1, 1, sequence),
                Mode.Perch, Start - Offset, 90, Vector3.right * 1.8f);
            Assert.AreEqual(Rejection.Blocked, Leap(1));
            Assert.AreEqual(0, round.PerchOf(1), "failed launch must keep its place");
            rim.enabled = false;
            Assert.AreEqual(Rejection.Stale, Leap(1));
            Assert.AreEqual(Rejection.None, Leap(2));
            Assert.IsNull(round.PerchOf(1));
            var feet = new Vector3(.31f, 1, 0);
            Tick(new DiveBody(7, 1, 0, feet + Vector3.back, feet + Vector3.forward));
            Assert.IsTrue(round.ForOwner(0).Eliminated);
        }

        [Test]
        public void PerchTurnUsesOnlyTheRemainingTimeOfTickFour()
        {
            var end = Start + new Vector3(0, .5f, 1.8f);
            Assert.AreEqual(Rejection.None, dives.Release(new Dive(1, 1, 1),
                Mode.Perch, Start - Offset, 0, end + Vector3.down * 4));
            for (int i = 0; i < 3; ++i) Tick();
            // The first 0.068 m finishes the leap. The next 0.532 m reaches the buyer.
            var feet = end - Vector3.up * 2.45f;
            // A neighbour crosses behind the bird halfway through the tick. Sweeping
            // its whole motion during the short hop would incorrectly hit it.
            var behind = new Vector3(0, 2, 1.38f);
            Tick(new DiveBody(7, 1, 0, feet, feet),
                new DiveBody(4, 1, null, behind + Vector3.left * 3, behind + Vector3.right * 3));
            Assert.AreEqual(Contact.Human, round.ForOwner(1).LastContact);
        }

        [Test]
        public void EmptyFlightEndsAtFortyMetresBeforeALateCrossing()
        {
            var centre = Vector3.up * 41.8f;
            Assert.AreEqual(Rejection.None, dives.Release(new Dive(1, 1, 1), Mode.Fly,
                centre - Offset, 0, centre + Vector3.down * 40));
            for (int i = 0; i < 66; ++i) Tick();
            Assert.Zero(round.ForOwner(1).LastImpact);
            Tick(new DiveBody(7, 1, 0, Vector3.left * 4, Vector3.right));
            Assert.AreEqual(Contact.Miss, round.ForOwner(1).LastContact);
            Assert.AreEqual(round.Starts + 67 + 90, round.ForOwner(1).AttackAt);
        }

        [Test]
        public void SameTickHitsAreOrderedOnceBeforeCreditAndFallenBodiesDoNotShieldOthers()
        {
            var applied = new List<Impact>();
            round.ImpactResolved += applied.Add;
            Assert.AreEqual(Rejection.None, Fly());
            Assert.AreEqual(Rejection.None, Fly(1, 2));
            dives.Step(round.Now + 1, new[] { Buyer }, new ulong[] { 0 });
            dives.Step(round.Now, new[] { Buyer });
            Assert.AreEqual(2, applied.Count);
            Assert.AreEqual(1, applied[0].Dive.Bird);
            Assert.AreEqual(Contact.Human, applied[0].Kind);
            Assert.AreEqual(2, applied[1].Dive.Bird);
            Assert.AreEqual(Contact.Miss, applied[1].Kind);
            Assert.AreEqual(1, round.Survivors);
            Assert.IsFalse(round.ForOwner(0).Paper);
            Assert.AreEqual(1, round.ForOwner(1).Hits);
            Assert.AreEqual(1, round.ForOwner(2).Misses);
            dives.Step(round.Now + 60, new[] { Buyer });
            Assert.AreEqual(Rejection.None, Fly(2));
            Tick(Buyer, new DiveBody(0, 1, null, Start, Start), new DiveBody(1, 1, 2, Start, Start),
                new DiveBody(8, 1, 3, Vector3.zero, Vector3.zero));
            Assert.AreEqual(Result.LastHumanDown, round.Outcome);
            Assert.AreEqual(2, round.ForOwner(1).Hits);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DeadlineOrDepartureDiscardsAnActiveDive(bool leave)
        {
            if (!leave) round.Step(1, round.Deadline - 1);
            round.ImpactResolved += _ => Assert.Fail("an interrupted dive emitted an impact");
            Assert.AreEqual(Rejection.None, Fly());
            if (leave) round.Abort(Stop.Departure);
            Tick(Buyer);
            Assert.AreEqual(leave ? Result.None : Result.Draw, round.Outcome);
            Assert.AreEqual(2, round.Survivors);
            Assert.Zero(round.ForOwner(1).LastImpact);
        }

        [Test]
        public void CatchUpMustSupplyEachMotionSampleAndCannotReplayAnEarlierDraw()
        {
            Assert.AreEqual(Rejection.WrongRound, dives.Release(new Dive(0, 1, 1), Mode.Fly,
                Start - Offset, 0, Vector3.zero));
            Assert.AreEqual(Rejection.None, Fly());
            Assert.Throws<System.ArgumentException>(() => dives.Step(round.Now + 2, new[] { Buyer }));
            dives.Step(round.Now - 1, new[] { Buyer });
            Assert.Zero(round.ForOwner(1).Hits);
            Tick(Buyer);
            Assert.AreEqual(1, round.ForOwner(1).Hits);
            Assert.AreEqual(Rejection.Stale, Fly());
        }
    }
}
