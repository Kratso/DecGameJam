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
        LiveRound StartPursuit(Dictionary<ulong, PigeonMotor> birds)
        {
            var session = game.Session;
            var seats = new ulong[] { 1, 2, 0 };
            var match = new MatchRound(session.Street.Round, 0, seats, 2, null);
            foreach (ulong bird in seats.Take(2))
            {
                var slot = session.Perches[match.PerchOf(bird).Value];
                var motor = Object.Instantiate(session.Pigeon, slot.position, slot.rotation).GetComponent<PigeonMotor>();
                birds.Add(bird, motor);
                motor.PerchAt(slot);
            }
            var live = session.Live = new LiveRound(match, session, birds);
            live.Begin(seats);
            while (match.Stage == Phase.Countdown) live.Step();
            Assert.AreEqual(Phase.Playing, match.Stage);
            return live;
        }

        ushort StreetVisit(GameObject actor)
        {
            var body = game.Session.Street.Bodies().Single(p => p.transform.gameObject == actor).body;
            return (ushort)(body.Id | body.Generation << 8);
        }

        static void CheckShared(ScoredMarks marks, Vector3 point, long expires = 0)
        {
            var view = new List<RoundMarks.Marker>();
            foreach (ulong viewer in new ulong[] { 1, 2 })
            {
                marks.ForViewer(viewer, view);
                var marker = view.Single();
                Assert.AreEqual(0, marker.Slot);
                Assert.AreEqual(point, marker.Point);
                Assert.AreEqual(expires, marker.Expires);
            }
            marks.ForViewer(0, view);
            Assert.IsEmpty(view, "human must not receive even a frozen point");
        }

        [UnityTest]
        public IEnumerator ScoredMarksTrackFromEitherHeadAndExpireUnderCanvas()
        {
            yield return OpenKiosk(1);
            var session = game.Session;
            var birds = new Dictionary<ulong, PigeonMotor>();
            var live = StartPursuit(birds);
            try
            {
                var match = live.Match;
                var marks = new ScoredMarks(session, live, birds);
                // Awnings move during a match. Use the one that stays out the longest.
                var stall = session.Layout.GetComponentsInChildren<MarketAwning>()
                    .OrderByDescending(rig => live.Awnings.CoveredUntil(rig.Stall)).First().transform;
                var middle = stall.GetComponentsInChildren<BoxCollider>().First(c => c.name == "Canvas").bounds.center;
                var feet = new Vector3(middle.x, stall.position.y, middle.z);
                var side = feet + Vector3.up * 1.3f + stall.right;
                var high = middle + Vector3.up * 2;
                var visit = StreetVisit(customer.Body);
                var view = new List<RoundMarks.Marker>();
                void Tick(Vector3 point)
                {
                    Place(customer, point);
                    Assert.IsTrue(live.Step());
                    Assert.IsTrue(marks.Observe(session.Street.Bodies()));
                }

                live.TakeOff(1);
                live.TakeOff(2);
                Hover(birds[1], side);
                Hover(birds[2], side + stall.forward * .4f);
                Tick(feet);
                Assert.IsFalse(marks.Select(match.Id, 0, 1, match.Now, visit));
                Assert.IsTrue(marks.Select(match.Id, 1, 1, match.Now, visit));
                CheckShared(marks, feet);
                Hover(birds[1], high);
                var last = feet + stall.forward * .1f;
                Tick(last);
                Assert.IsFalse(marks.Select(match.Id, 1, 2, match.Now, visit));
                CheckShared(marks, last);

                foreach (int returnAt in new[] { 89, 90 })
                {
                    Hover(birds[2], high + stall.forward * .3f);
                    long hidden = match.Now + 1;
                    for (int i = 0; i < returnAt; ++i)
                    {
                        Tick(feet - stall.forward * (.1f + i * .001f));
                        CheckShared(marks, last, hidden + 3 * Hz);
                    }
                    Hover(birds[2], side);
                    last = feet - stall.forward * .2f;
                    Tick(last);
                    if (returnAt == 89) CheckShared(marks, last);
                    else
                    {
                        marks.ForViewer(2, view);
                        Assert.IsEmpty(view);
                        Tick(feet);
                        marks.ForViewer(1, view);
                        Assert.IsEmpty(view);
                        Assert.IsTrue(marks.Select(match.Id, 2, 1, match.Now, visit));
                    }
                }

                // Recycle the published number immediately instead of waiting for 255 arrivals.
                var visits = session.Street.Bodies().ToList();
                int index = visits.FindIndex(p => p.transform == customer.Body.transform);
                var next = visits[index].body;
                ++next.Generation;
                visits[index] = (next, customer.Body.transform);
                Assert.IsTrue(live.Step());
                Assert.IsTrue(marks.Observe(visits));
                marks.ForViewer(2, view);
                Assert.IsEmpty(view);
                Assert.IsFalse(marks.Select(match.Id, 2, 2, match.Now, visit));
                Assert.IsTrue(marks.Select(match.Id, 2, 3, match.Now, (ushort)(next.Id | next.Generation << 8)));
                match.Abort(Stop.Cancelled);
                marks.ForViewer(2, view);
                Assert.IsEmpty(view);

                session.Live = null;
                session.Street.Close();
                customer.NetworkObject.Despawn();
                yield return null;
                StartKioskRound(1);
                var redraw = new Dictionary<ulong, PigeonMotor>();
                var fresh = StartPursuit(redraw);
                try
                {
                    Assert.AreNotEqual(match.Id, fresh.Match.Id);
                    var clean = new ScoredMarks(session, fresh, redraw);
                    Assert.IsTrue(clean.Observe(session.Street.Bodies()));
                    clean.ForViewer(2, view);
                    Assert.IsEmpty(view);
                    Assert.IsFalse(marks.Observe(session.Street.Bodies()));
                    Assert.IsFalse(clean.Select(match.Id, 2, 4, fresh.Match.Now, StreetVisit(customer.Body)));
                }
                finally { CloseFlight(fresh.Match, redraw); }
            }
            finally
            {
                session.Live = null;
                CloseFlight(live.Match, birds);
            }
        }

        [UnityTest]
        public IEnumerator ScoredMarksClearOnNeighbourAndLastHumanHits()
        {
            yield return OpenKiosk(1);
            var session = game.Session;
            Place(customer, session.Layout.HumanStarts[0].position);
            var birds = new Dictionary<ulong, PigeonMotor>();
            var live = StartPursuit(birds);
            try
            {
                var match = live.Match;
                var marks = new ScoredMarks(session, live, birds);
                var view = new List<RoundMarks.Marker>();
                void Strike(ulong bird, GameObject actor)
                {
                    var feet = actor.transform.position;
                    DiveAtTheCounterForBird(bird, feet);
                    Assert.IsTrue(marks.Observe(session.Street.Bodies()));
                    Assert.IsTrue(marks.Select(match.Id, bird, 1, match.Now, StreetVisit(actor)));
                    marks.ForViewer(3 - bird, view);
                    Assert.AreEqual(feet, view.Single().Point);
                    for (int i = 0; i < Hz && match.ForOwner(bird).LastContact == Contact.None; ++i)
                        if (live.Step()) Assert.IsTrue(marks.Observe(session.Street.Bodies()));
                    marks.ForViewer(3 - bird, view);
                    Assert.IsEmpty(view);
                }
                void DiveAtTheCounterForBird(ulong bird, Vector3 feet)
                {
                    live.TakeOff(bird);
                    var aim = feet + Vector3.up * 1.2f;
                    Hover(birds[bird], aim - kiosk.Face * 3.2f + Vector3.up * 1.8f);
                    Assert.AreEqual(Rejection.None, live.Dive(bird, aim));
                }

                Strike(1, kiosk.At(0).Actor);
                Assert.AreEqual(1, match.Mistakes);
                Assert.AreEqual(Phase.Playing, match.Stage);
                Place(customer, kiosk.Slot(0));
                Assert.IsTrue(live.Step());
                Strike(2, customer.Body);
                Assert.AreEqual(Result.LastHumanDown, match.Outcome);
                Assert.IsFalse(customer.Alive);
            }
            finally
            {
                session.Live = null;
                CloseFlight(live.Match, birds);
            }
        }
    }
}
