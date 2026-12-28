using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using static HumanosVsPalomas.RoundDisguises;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator DisguiseUnderTheSouthCanvasPreservesSideSightAndDoesNotReviveALostMark()
        {
            var layout = game.Session.Layout;
            var stall = layout.GetComponentsInChildren<Transform>().Where(t => t.name == "CoveredStalls")
                .OrderBy(t => t.position.z).Take(3).OrderBy(t => t.position.x).ElementAt(1);
            Physics.SyncTransforms();
            var centre = stall.GetComponentsInChildren<BoxCollider>().First(c => c.name == "Canvas").bounds.center;
            var feet = new Vector3(centre.x, stall.position.y, centre.z);
            var side = feet + Vector3.up * 1.6f + stall.right;
            var high = centre + Vector3.up * 2;
            var sight = new MarkSight(market.GetPhysicsScene(), layout.GetComponentsInChildren<Collider>());
            var sweep = MarketCover();
            var seats = new ulong[] { 1, 2, 0 };
            var views = new List<RoundMarks.Marker>();
            foreach (bool sideStays in new[] { true, false })
            {
                ushort draw = (ushort)(sideStays ? 1 : 2);
                var match = new MatchRound(draw, 27, seats, 2, null);
                foreach (ulong seat in seats) match.Loaded(draw, seat, 27);
                match.Step(draw, match.Starts);
                Assert.IsTrue(match.TryCreditPaper(draw, match.Now, 0));
                var marks = new RoundMarks(match, seats, sight.Visible);
                var eyes = new Dictionary<ulong, Vector3> { [1] = side, [2] = high };
                var seen = feet + stall.right * .25f;
                var first = new DiveBody(1, 1, 0, seen, seen);
                Assert.IsTrue(marks.Observe(draw, match.Now, eyes, new[] { first }));
                Assert.IsTrue(marks.Select(draw, 1, 1, match.Now, first.Visit));
                Assert.IsFalse(marks.Select(draw, 2, 1, match.Now, first.Visit));

                var body = new DiveBody(1, 1, 0, feet, feet);
                var human = new Shopper(body.Visit, 0, 3, (11, 12), 4);
                var donor = new Shopper(0x0102, null, 3, (21, 22));
                var street = new[] { human, donor };
                var racks = new RoundDisguises(match, stallId => stallId == 4 ? match.Deadline : 0);
                if (!sideStays) eyes[1] = high;
                float previous = 0;
                for (int step = 0; step <= Duration; ++step)
                {
                    match.Step(draw, match.Now + 1);
                    Assert.IsTrue(racks.Observe(draw, match.Now, street));
                    if (step == 0)
                        Assert.AreEqual(Result.Started, racks.Begin(draw, match.Now, 0, body.Visit, 1, 4));
                    Assert.IsTrue(racks.TryPose(body.Visit, out var pose));
                    Assert.AreEqual(step < Duration, pose.StowProps);
                    Assert.AreEqual(step < Duration ? human.Clothes : donor.Clothes, pose.Clothes);

                    Assert.IsTrue(marks.Observe(draw, match.Now, eyes, new[] { body }));
                    marks.ForViewer(2, views);
                    if (sideStays || step < Duration)
                    {
                        Assert.AreEqual(sideStays, views.Single().Live);
                        Assert.AreEqual(sideStays ? feet : seen, views[0].Point);
                    }
                    else Assert.IsEmpty(views);

                    if (step == 0 || step == Duration)
                    {
                        float at = sweep.First(match, side, -stall.right * 2, 0, 1, new[] { body }, out var hit);
                        Assert.AreEqual(body.Visit, hit.Visit);
                        if (step == 0) previous = at;
                        else Assert.AreEqual(previous, at, .0001f, "unchanged hit capsule");
                    }
                }
                Assert.IsTrue(match.ForOwner(0).Paper);
                Assert.AreEqual(4, racks.UsedBy(0));
                eyes[1] = side;
                match.Step(draw, match.Now + 1);
                marks.Observe(draw, match.Now, eyes, new[] { body });
                marks.ForViewer(1, views);
                Assert.AreEqual(sideStays ? 1 : 0, views.Count);
                var replacement = new DiveBody(1, 2, 0, feet, feet);
                match.Step(draw, match.Now + 1);
                marks.Observe(draw, match.Now, eyes, new[] { replacement });
                marks.ForViewer(1, views);
                Assert.IsEmpty(views);
                match.Abort(MatchRound.Stop.Cancelled);
                Assert.Zero(racks.UsedBy(0));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator DisguiseLosesTheLastMatchingNeighbourToASweepOnTheCompletionTick()
        {
            yield return OpenKiosk(1);
            var street = game.Session.Street;
            var actor = kiosk.At(0).Actor.transform;
            var visit = street.Bodies().Single(p => p.transform == actor).body;
            var target = new DiveBody(visit.Id, visit.Generation, null, actor.position, actor.position);
            var buyer = street.Bodies().Single(p => p.transform == customer.Shown).body;
            var human = new Shopper((ushort)(buyer.Id | buyer.Generation << 8), 0, 2, (1, 4), 2);
            var people = new[] { human, new Shopper(target.Visit, null, 2, (6, 8)) };
            var match = DivingRound(street.Round);
            var racks = new RoundDisguises(match, _ => match.Deadline);
            for (int i = 0; i < Duration; ++i)
            {
                if (i > 0) match.Step(match.Id, match.Now + 1);
                Assert.IsTrue(racks.Observe(match.Id, match.Now, people));
                if (i == 0)
                    Assert.AreEqual(Result.Started, racks.Begin(match.Id, match.Now, 0, human.Visit, 1, 2));
            }
            var dives = new RoundDives(match, MarketCover());
            Assert.AreEqual(MatchRound.Rejection.None, dives.Release(new MatchRound.Dive(match.Id, 1, 1),
                PigeonMotor.Mode.Fly, actor.position + Vector3.up * 2.2f, 0, actor.position));
            dives.Step(match.Now + 1, new[] { target });
            Assert.AreEqual(1, match.Mistakes);
            Assert.IsTrue(racks.Observe(match.Id, match.Now, people), "stale body still supplied");
            Assert.AreEqual(Result.NoMatch, racks.OutcomeFor(0));
            Assert.Zero(racks.UsedBy(0));
            Assert.IsTrue(racks.TryPose(human.Visit, out var pose));
            Assert.IsFalse(pose.StowProps);
            Assert.AreEqual(human.Clothes, pose.Clothes);
            match.Abort(MatchRound.Stop.Cancelled);
        }
    }
}
