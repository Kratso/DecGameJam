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
        [UnityTest]
        public IEnumerator LivePursuitGuestMarksLosesAndRegainsAShopper() => RecoveryPair(GuestPursuit);

        IEnumerator GuestPursuit(PlazaSession guest)
        {
            yield return StartRecoveryDraw(guest, false);
            var host = game.Session;
            var match = host.Live.Match;
            ulong bird = guest.Manager.LocalClientId;
            var buyer = host.Avatars[0];
            var seat = guest.Avatars[bird];
            var motor = host.Avatars[bird].GetComponent<PigeonMotor>();
            var view = new List<PublicMark>();
            var none = new List<PublicMark>();
            // Open pavement, clear of the queues.
            var spot = new Vector3(-11, 0, 0);
            var post = spot + new Vector3(2.5f, 3, 0);
            bool hold = true;
            // The bird circles by itself. Hold it still for the whole test.
            IEnumerator Holding()
            {
                while (hold && motor)
                {
                    if (motor.Current == PigeonMotor.Mode.Fly) Hover(motor, post);
                    yield return null;
                }
            }
            List<PublicMark> Seen()
            {
                guest.Street.Marks(view);
                host.Street.Marks(none);
                Assert.IsEmpty(none, "the human host's own view");
                return view;
            }
            void Click(Vector3 feet)
            {
                var eye = seat.transform.position + new Vector3(1.5f, .6f, 0);
                seat.Mark(new Ray(eye, (feet + Vector3.up - eye).normalized));
            }
            try
            {
                Place(buyer, spot);
                host.Live.TakeOff(bird);
                game.StartCoroutine(Holding());
                var key = host.Street.Bodies().Single(row => row.transform == buyer.Shown).body;
                yield return Until(() => Vector3.Distance(seat.transform.position, post) < .1f &&
                    guest.Street.Find(key.Id, key.Generation) &&
                    Vector3.Distance(guest.Street.Find(key.Id, key.Generation).position, buyer.Shown.position) < .05f, 6);
                Assert.IsEmpty(Seen());
                // Looking at the empty street next to the shopper marks nobody.
                Click(spot + Vector3.forward * 6);
                yield return new WaitForSeconds(.4f);
                Assert.IsEmpty(Seen());
                Click(spot);
                yield return Until(() => Seen().Count == 1, 3);
                Assert.IsTrue(view[0].Live);
                Assert.Less(Vector3.Distance(view[0].Point, buyer.Shown.position), .05f);

                // The mark walks along with the person it is on.
                var next = spot + Vector3.forward * .8f;
                Place(buyer, next);
                yield return Until(() => Seen().Count == 1 && Vector3.Distance(view[0].Point, buyer.Shown.position) < .05f, 3);

                // Only the market's own cover blocks sight. Use a stall and fly above its canvas.
                // Awnings move during a match. Use the one that stays out the longest.
                var stall = host.Layout.GetComponentsInChildren<MarketAwning>()
                    .OrderByDescending(rig => host.Live.Awnings.CoveredUntil(rig.Stall)).First().transform;
                var middle = stall.GetComponentsInChildren<BoxCollider>().First(c => c.name == "Canvas").bounds.center;
                var under = new Vector3(middle.x, stall.position.y, middle.z);
                Place(buyer, under);
                post = middle + Vector3.up * 2;
                yield return Until(() => Seen().Count == 1 && !view[0].Live, 3);
                var last = view[0].Point;
                byte left = view[0].Left;
                Assert.Less(left, 91);
                Place(buyer, under + stall.forward * .4f);
                yield return new WaitForSeconds(.5f);
                Assert.AreEqual(1, Seen().Count);
                Assert.AreEqual(last, view[0].Point, "a hidden shopper must not move the mark");
                Assert.Less(view[0].Left, left);

                // Down beside the stall the bird sees them again, without another click.
                post = under + Vector3.up * 1.3f + stall.right;
                yield return Until(() => Seen().Count == 1 && view[0].Live, 2);
                Assert.Less(Vector3.Distance(view[0].Point, buyer.Shown.position), .05f);

                // Out of sight for three seconds loses them for good.
                post = middle + Vector3.up * 2;
                yield return Until(() => Seen().Count == 1 && !view[0].Live, 3);
                yield return Until(() => Seen().Count == 0, 4);
                post = under + Vector3.up * 1.3f + stall.right;
                yield return new WaitForSeconds(1);
                Assert.IsEmpty(Seen());

                Click(buyer.Shown.position);
                yield return Until(() => Seen().Count == 1 && view[0].Live, 3);
                match.Step(match.Id, match.Deadline);
                yield return Until(() => guest.Room.State.Stage == Phase.Finished, 4);
                yield return Until(() => Seen().Count == 0, 2);
                Assert.IsTrue(buyer.Alive);
            }
            finally { hold = false; }
        }

        [UnityTest]
        public IEnumerator LivePursuitAPenalisedBirdStillWatchesAndMarks()
        {
            yield return OpenKiosk(1);
            Place(customer, game.Session.Layout.HumanStarts[0].position);
            var live = OpenLive(null, out var motor);
            try
            {
                var session = game.Session;
                var marks = new List<PublicMark>();
                yield return Until(() => session.Room.Running, 5);
                DiveAtTheCounter(live, motor, kiosk.At(0).Position);
                yield return Until(() => live.Match.Mistakes == 1, 3);
                Assert.AreEqual(PigeonMotor.Mode.Perch, motor.Current);
                yield return null;
                // Find pavement that this roof overlooks, then stand somebody there.
                var cover = ScoredMarks.Cover(session.Layout);
                var eye = ScoredMarks.Eye(ScoredMarks.Head(motor));
                Vector3? open = null;
                for (int x = -20; x <= 20 && !open.HasValue; x += 2)
                    for (int z = -14; z <= 14 && !open.HasValue; z += 2)
                    {
                        var feet = PedestrianVisual.Ground(new Vector3(x, 0, z));
                        if (!Physics.CheckCapsule(feet + Vector3.up * .4f, feet + Vector3.up * 1.5f, .35f) &&
                            cover.Visible(eye, feet)) open = feet;
                    }
                Assert.IsTrue(open.HasValue, "the penalty roof sees none of the plaza");
                Place(customer, open.Value);
                long now = live.Match.Now;
                yield return Until(() => live.Match.Now > now + 2, 2);
                Assert.IsFalse(live.Match.CanMove(1));
                Assert.IsFalse(live.Mark(0, 1, 0, StreetVisit(customer.Body)), "a human cannot mark");
                Assert.IsTrue(live.Mark(1, 1, 0, StreetVisit(customer.Body)));
                live.MarksFor(1, marks);
                Assert.IsTrue(marks.Single().Live);
                live.MarksFor(0, marks);
                Assert.IsEmpty(marks);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LivePursuitEveryRoofSpotOverlooksThePlaza()
        {
            Crowd.Close();
            var session = game.Session;
            var cover = ScoredMarks.Cover(session.Layout);
            var poor = new List<string>();
            for (int i = 0; i < PlazaSession.Capacity - 1; ++i)
            {
                var pose = PlazaRoom.SpawnPose(session.Layout, true, i);
                var spot = new GameObject("Roof spot").transform;
                spot.SetPositionAndRotation(pose.position, pose.rotation);
                var motor = Object.Instantiate(session.Pigeon ? session.Pigeon : Resources.Load<PlazaAvatar>("OnlinePigeon"))
                    .GetComponent<PigeonMotor>();
                motor.PerchAt(spot);
                yield return null;
                yield return null;
                var eye = ScoredMarks.Eye(ScoredMarks.Head(motor));
                int seen = 0, all = 0;
                for (int x = -20; x <= 20; x += 2)
                    for (int z = -14; z <= 14; z += 2, ++all)
                        if (cover.Visible(eye, PedestrianVisual.Ground(new Vector3(x, 0, z)))) ++seen;
                Debug.Log($"Roof spot {i} sees {seen} of {all}");
                if (seen < all / 5) poor.Add($"{i}: {seen}/{all}");
                Object.Destroy(motor.gameObject);
                Object.Destroy(spot.gameObject);
            }
            Assert.IsEmpty(poor, string.Join(", ", poor));
        }

        [UnityTest]
        public IEnumerator LivePursuitZoomNarrowsTheViewAndEndsWithTheControls()
        {
            game.Choose(TeamTest.Team.Paloma);
            var lens = Camera.main;
            var view = lens.GetComponent<ThirdPersonCamera>();
            // PigeonControls clears the zoom every frame without a mouse button. Hold it after its update.
            game.Player.GetComponent<PigeonControls>().enabled = false;
            Assert.AreEqual(60, lens.fieldOfView);
            view.Zoomed = true;
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(24, lens.fieldOfView, .01f);
            Assert.AreEqual(.4f, view.Precision, .001f);
            game.Player.GetComponent<PigeonControls>().enabled = true;
            game.ShowMenu(true);
            Assert.IsFalse(view.Zoomed);
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(60, lens.fieldOfView, .01f);
            view.Zoomed = true;
            yield return new WaitForSeconds(.4f);
            game.Choose(TeamTest.Team.Human);
            Assert.AreEqual(60, lens.fieldOfView, .01f);
            Assert.IsFalse(view.Zoomed);
        }
    }
}
