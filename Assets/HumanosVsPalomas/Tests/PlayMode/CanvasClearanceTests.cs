using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed class CanvasClearanceTests
    {
        Scene scene;
        MatchRound match;
        RoundAwnings schedule;
        CanvasClearance clearance;
        BoxCollider[][] panels;
        BoxCollider post, obstruction;
        Transform exitFrame;
        Transform[] slots;
        Dictionary<ulong, PigeonMotor> birds;
        DiveSweep sweep;

        GameObject Place(string name, Vector3 position)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = position;
            return go;
        }

        [SetUp]
        public void Open()
        {
            scene = SceneManager.CreateScene("Canvas", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            ulong[] seats = { 1, 2, 3, 0 };
            match = new MatchRound(52, 127, seats, 3, null);
            foreach (var seat in seats) match.Loaded(match.Id, seat, 127);
            match.Step(match.Id, match.Starts);
            schedule = new RoundAwnings(match, 53);
            panels = new BoxCollider[6][];
            var solids = new List<Collider>();
            for (int i = 0; i < panels.Length; ++i)
            {
                panels[i] = new BoxCollider[2];
                for (int side = 0; side < 2; ++side)
                {
                    int sign = side == 0 ? -1 : 1;
                    var point = new Vector3((i % 3 - 1) * 26.6f, 3.5f, (i < 3 ? 13.5f : -13.5f) + sign * 3.5f);
                    var box = Place("Cloth", point).AddComponent<BoxCollider>();
                    box.size = new Vector3(16, .14f, 7.11f);
                    box.transform.rotation = Quaternion.Euler(sign * 8, 0, 0);
                    panels[i][side] = box;
                    solids.Add(box);
                }
            }
            post = Place("Fixed post", Vector3.zero).AddComponent<BoxCollider>();
            post.size = new Vector3(.1f, 4, .1f);
            solids.Add(post);
            obstruction = Place("Temporary obstruction", Vector3.zero).AddComponent<BoxCollider>();
            obstruction.size = new Vector3(3, .02f, 3);
            solids.Add(obstruction);
            // A 70 cm square opening. Keep the frame outside the stalls until needed.
            exitFrame = Place("Shared exit", Vector3.down * 10).transform;
            foreach (var side in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var rim = Place("Rim", exitFrame.position + side * .75f).AddComponent<BoxCollider>();
                rim.transform.SetParent(exitFrame);
                rim.size = side.x == 0 ? new Vector3(2.3f, .1f, .8f) : new Vector3(.8f, .1f, .7f);
                solids.Add(rim);
            }
            slots = new Transform[3];
            birds = new Dictionary<ulong, PigeonMotor>();
            for (int i = 2; i >= 0; --i)
            {
                slots[i] = Place("Perch", new Vector3(i, 7, 0)).transform;
                var actor = Object.Instantiate(Resources.Load<PlazaAvatar>("OnlinePigeon"));
                SceneManager.MoveGameObjectToScene(actor.gameObject, scene);
                var motor = actor.GetComponent<PigeonMotor>();
                birds.Add((ulong)i + 1, motor);
                motor.PerchAt(slots[i]);
            }
            sweep = new DiveSweep(scene.GetPhysicsScene(), solids);
            clearance = new CanvasClearance(match, scene.GetPhysicsScene(), solids, panels, slots, birds);
            Assert.Zero(Apply(0));
        }

        [UnityTearDown]
        public IEnumerator Close()
        {
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        RoundAwnings.Frame Pose(int elapsed)
        {
            long tick = match.Starts + elapsed;
            if (tick > match.Now + 1) match.Step(match.Id, tick - 1);
            Assert.IsTrue(schedule.TrySample(tick, out var frame));
            for (int i = 0; i < panels.Length; ++i)
                foreach (var panel in panels[i]) panel.enabled = frame.Covers(i);
            Physics.SyncTransforms();
            return frame;
        }

        int Apply(int elapsed) => clearance.Apply(Pose(elapsed), match.Starts + elapsed);

        void Put(ulong id, Vector3 feet, bool flying = true)
        {
            Assert.IsTrue(match.TakeOff(match.Id, id));
            var motor = birds[id];
            motor.transform.position = feet;
            motor.ShowState(PigeonMotor.Mode.Ground, null, 0, 1);
            motor.GetComponent<CharacterController>().enabled = true;
            if (flying) motor.TakeOff();
        }

        [Test]
        public void BothSidesSwitchOnTheIncomingTickWithoutRefreshingAttack()
        {
            var resting = panels[4][1].transform.position + Vector3.up * .071f;
            var caught = panels[1][0].transform.position;
            Put(1, resting, false);
            Put(2, caught);
            Assert.Zero(Apply(599));
            Assert.AreEqual(resting, birds[1].transform.position);
            Assert.AreEqual(caught, birds[2].transform.position);
            Assert.AreEqual(PigeonMotor.Mode.Ground, birds[1].Current);
            Assert.IsTrue(BlockedAbove(resting));
            Assert.IsFalse(BlockedAbove(caught));

            var dive = new Dive(match.Id, 1, 1);
            Assert.AreEqual(Rejection.None, match.Release(dive));
            match.Step(match.Id, match.Starts + 599, new[] { new Impact(dive, Contact.Miss) });
            long attack = match.ForOwner(1).AttackAt;
            birds[1].Recover(3);
            var exchange = Pose(600);
            Assert.AreEqual(match.Now + 1, exchange.SwitchAt);
            Assert.Zero(clearance.Apply(exchange, match.Starts + 600));
            Assert.IsFalse(BlockedAbove(resting));
            Assert.IsTrue(BlockedAbove(caught));
            AssertClear(1, resting);
            AssertClear(2, caught);
            Assert.AreEqual(3f, birds[1].RecoveryLeft, .001f);
            Assert.AreEqual(attack, match.ForOwner(1).AttackAt);
            Assert.AreEqual(Rejection.Recovering, match.Release(new Dive(match.Id, 1, 2)));
            match.Step(match.Id, attack);
            Assert.AreEqual(Rejection.None, match.Release(new Dive(match.Id, 1, 3)));
        }

        bool BlockedAbove(Vector3 feet) => sweep.Cover(feet + Vector3.up, Vector3.down * 2) <= 1;

        void AssertClear(ulong id, Vector3 before)
        {
            var motor = birds[id];
            Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current);
            Assert.AreNotEqual(before, motor.transform.position);
            Assert.IsTrue(motor.GetComponent<CharacterController>().enabled);
            Assert.Greater(sweep.Cover(motor.transform.position + Vector3.up * .185f, Vector3.zero), 1);
        }

        [Test]
        public void RepairRespectsPostsOtherBirdsAndReservedSlotsOnlyOnce()
        {
            var start = panels[1][1].transform.position;
            Put(1, start);
            Put(2, start + Vector3.left * .5f);
            // The slot is reserved even while its owner is elsewhere.
            slots[2].position = start + Vector3.up * .5f;
            post.transform.position = slots[2].position + Vector3.right * .5f;
            var repair = Pose(600);
            Assert.Zero(clearance.Apply(repair, match.Starts + 600));
            AssertClear(1, start);
            AssertClear(2, start + Vector3.left * .5f);
            Assert.AreEqual(start + (Vector3.up + Vector3.left) * .5f, birds[1].transform.position);
            Assert.Greater(Vector3.Distance(birds[1].transform.position, birds[2].transform.position), .35f);
            Assert.AreEqual(2, match.PerchOf(3));
            Assert.IsTrue(post.enabled);
            Assert.IsTrue(BlockedAbove(post.transform.position));

            birds[1].transform.position = start;
            Assert.Zero(clearance.Apply(repair, match.Starts + 600));
            Assert.AreEqual(start, birds[1].transform.position);
        }

        [Test]
        public void ThinSolidAcrossEveryExitPreventsTeleportEvenWithClearEndpoints()
        {
            var start = panels[1][0].transform.position;
            Put(1, start);
            obstruction.transform.position = start + Vector3.up * .43f;
            var exchange = Pose(600);
            Assert.Greater(sweep.Cover(start + Vector3.up * .685f, Vector3.zero), 1);
            Assert.AreEqual(1, clearance.Apply(exchange, match.Starts + 600));
            Assert.AreEqual(start, birds[1].transform.position);
        }

        [TestCase(1)]
        [TestCase(4)]
        public void BlockedBirdRetriesOncePerHostTickAndEscapesBeforeNextSwap(int stall)
        {
            var start = panels[stall][0].transform.position;
            if (stall == 4) start += Vector3.up * .071f;
            Put(1, start, false);
            obstruction.transform.position = start + Vector3.up * .43f;
            var warning = Pose(599);
            Assert.Zero(clearance.Apply(warning, match.Starts + 599));
            var dive = new Dive(match.Id, 1, 1);
            Assert.AreEqual(Rejection.None, match.Release(dive));
            match.Step(match.Id, match.Starts + 599, new[] { new Impact(dive, Contact.Miss) });
            long attack = match.ForOwner(1).AttackAt;
            birds[1].Recover(3);

            var exchange = Pose(600);
            Assert.AreEqual(1, clearance.Apply(exchange, match.Starts + 600));
            Assert.AreEqual(1, Apply(601));
            Assert.AreEqual(start, birds[1].transform.position);
            Assert.AreEqual(PigeonMotor.Mode.Ground, birds[1].Current);

            // A repeat of 601 after the obstacle moves must not consume the next attempt.
            obstruction.transform.position = Vector3.zero;
            Put(2, start + Vector3.up * .5f);
            slots[2].position = start + (Vector3.up + Vector3.right) * .5f;
            Assert.AreEqual(1, Apply(601));
            Assert.AreEqual(start, birds[1].transform.position);
            var next = Pose(602);
            Assert.AreEqual(exchange, next);
            Assert.AreEqual(1, clearance.Apply(warning, match.Starts + 602));
            Assert.AreEqual(start, birds[1].transform.position);
            Assert.Zero(clearance.Apply(next, match.Starts + 602));
            AssertClear(1, start);
            Assert.AreEqual(start + (Vector3.up + Vector3.left) * .5f, birds[1].transform.position);
            Assert.AreEqual(attack, match.ForOwner(1).AttackAt);
            Assert.AreEqual(3f, birds[1].RecoveryLeft, .001f);

            // Returning to the same contact after success must not restart clearance.
            birds[1].transform.position = start;
            Assert.Zero(Apply(603));
            Assert.AreEqual(start, birds[1].transform.position);
        }

        [Test]
        public void TwoBlockedBirdsTakeTheSameExitInOrderWithoutResettingRecovery()
        {
            var centre = panels[1][0].transform.position;
            var first = centre + Vector3.left * .5f;
            var second = centre + Vector3.right * .5f;
            var exit = centre + Vector3.up * .5f;
            // At head height the rim blocks every destination except the shared centre.
            exitFrame.position = centre + Vector3.up * .75f;
            obstruction.transform.position = centre + Vector3.up * .43f;
            Put(1, first, false);
            Put(2, second, false);
            Assert.Zero(Apply(599));
            var dive = new Dive(match.Id, 2, 1);
            Assert.AreEqual(Rejection.None, match.Release(dive));
            match.Step(match.Id, match.Starts + 599, new[] { new Impact(dive, Contact.Miss) });
            long attack = match.ForOwner(2).AttackAt;
            birds[2].Recover(3);

            Assert.AreEqual(2, Apply(600));
            Assert.AreEqual(first, birds[1].transform.position);
            Assert.AreEqual(second, birds[2].transform.position);

            // Bird 1 wins even though the fixture inserted bird 2 first.
            obstruction.transform.position = Vector3.zero;
            for (int tick = 601; tick <= 602; ++tick)
            {
                Assert.AreEqual(1, Apply(tick));
                AssertClear(1, first);
                Assert.AreEqual(exit, birds[1].transform.position);
                Assert.AreEqual(second, birds[2].transform.position);
                Assert.AreEqual(PigeonMotor.Mode.Ground, birds[2].Current);
                Assert.AreEqual(attack, match.ForOwner(2).AttackAt);
                Assert.AreEqual(3f, birds[2].RecoveryLeft, .001f);
            }

            birds[1].transform.position = exit + Vector3.up;
            Assert.Zero(Apply(603));
            Assert.AreEqual(exit + Vector3.up, birds[1].transform.position);
            AssertClear(2, second);
            Assert.AreEqual(exit, birds[2].transform.position);
            Assert.AreEqual(3f, birds[2].RecoveryLeft, .001f);
            Assert.AreEqual(attack, match.ForOwner(2).AttackAt);
            match.Step(match.Id, attack - 1);
            Assert.AreEqual(Rejection.Recovering, match.Release(new Dive(match.Id, 2, 2)));
            match.Step(match.Id, attack);
            Assert.AreEqual(Rejection.None, match.Release(new Dive(match.Id, 2, 3)));
        }

        [Test]
        public void LeavingThePanelCancelsTheRetryWithoutMovingTheBird()
        {
            var start = panels[1][0].transform.position;
            Put(1, start);
            obstruction.transform.position = start + Vector3.up * .43f;
            Assert.AreEqual(1, Apply(600));
            obstruction.transform.position = Vector3.zero;
            var free = start + Vector3.up * 2;
            birds[1].transform.position = free;
            Assert.Zero(Apply(601));
            Assert.AreEqual(free, birds[1].transform.position);
            birds[1].transform.position = start;
            Assert.Zero(Apply(602));
            Assert.AreEqual(start, birds[1].transform.position);
        }

        [Test]
        public void MissedExchangesCompareWholeMasksEvenWhenLatestFrameIsAWarning()
        {
            var start = panels[1][0].transform.position;
            Put(1, start);
            var unchanged = panels[3][1].transform.position + Vector3.up * .071f;
            Put(2, unchanged, false);
            var warning = Pose(1650);
            Assert.IsTrue(warning.Warning);
            Assert.Zero(clearance.Apply(warning, match.Starts + 1650));
            AssertClear(1, start);
            Assert.AreEqual(unchanged, birds[2].transform.position);
            Assert.AreEqual(PigeonMotor.Mode.Ground, birds[2].Current);
        }
    }
}
