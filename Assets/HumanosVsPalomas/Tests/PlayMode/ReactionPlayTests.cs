using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        // Stand in for the traffic branch until its removal callback lands.
        bool RetireHit(Walker victim)
        {
            Assert.IsFalse(victim.Guided);
            if (!Crowd.People.Remove(victim)) return false;
            victim.Release();
            victim.Actor.SetActive(false);
            Object.Destroy(victim.Actor);
            return true;
        }

        DiveBody Neighbour(Walker walker)
        {
            var body = game.Session.Street.Bodies().Single(b => b.transform == walker.Actor.transform).body;
            return new DiveBody(body.Id, body.Generation, null, walker.Position, walker.Position);
        }

        [UnityTest]
        public IEnumerator ReactionTwoDivesReleaseOneVictimAndFreeTheLine()
        {
            yield return OpenKiosk(4);
            var victim = kiosk.At(0);
            var bystanders = Crowd.People.Skip(1).ToArray();
            var starts = bystanders.Select(w => w.Position).ToArray();
            var body = Neighbour(victim);
            var match = new MatchRound(game.Session.Street.Round, 0, new ulong[] { 1, 2, 0 }, 2, null);
            foreach (ulong seat in new ulong[] { 0, 1, 2 }) match.Loaded(match.Id, seat, 0);
            match.Step(match.Id, match.Starts);
            int removals = 0;
            new RoundReactions(match, game.Session, w =>
            {
                ++removals;
                Assert.AreSame(victim, w);
                return RetireHit(w);
            });
            var dives = new RoundDives(match, MarketCover());
            var feet = victim.Actor.transform.position;
            foreach (ulong bird in new ulong[] { 2, 1 })
                Assert.AreEqual(Rejection.None, dives.Release(new Dive(match.Id, bird, 1), PigeonMotor.Mode.Fly,
                    feet + Vector3.up * 2.2f, 0, feet));
            dives.Step(match.Now + 1, new[] { body });
            Assert.AreEqual(1, removals);
            Assert.AreEqual(1, match.Mistakes);
            Assert.AreEqual(1, match.ForOwner(2).Misses);
            Assert.IsFalse(match.CanMove(1));
            Assert.IsTrue(match.CanMove(2));
            Assert.IsFalse(victim.Actor.activeSelf);
            Assert.Zero(victim.Ticket);
            Assert.Zero(kiosk.Count);
            Assert.IsTrue(bystanders.All(w => w.Fleeing && w.Ticket == 0 && w.Line == null));
            int start = Crowd.HostSteps;
            yield return Until(() => Crowd.HostSteps >= start + 5 * Hz, 12);
            Assert.AreEqual(4, Crowd.People.Count, "normal traffic replaces one casualty");
            for (int i = 0; i < bystanders.Length; ++i)
            {
                var walker = bystanders[i];
                Assert.IsFalse(walker.Fleeing);
                Assert.Greater(Vector3.Distance(starts[i], walker.Position), 1.2f);
                Assert.IsTrue(Crowd.Paths.Clear(walker.Position));
            }
            Assert.IsTrue(customer.Alive);
            match.Abort(Stop.Cancelled);
        }

        [UnityTest]
        public IEnumerator ReactionDoesNotSteerAPlayerOrCancelTheirTicket()
        {
            yield return OpenKiosk(1);
            Ask(1);
            var victim = kiosk.At(0);
            var guide = kiosk.At(1);
            var ticket = guide.Ticket;
            var match = DivingRound(game.Session.Street.Round);
            new RoundReactions(match, game.Session, RetireHit);
            var hit = new Dive(match.Id, 1, 1);
            Assert.AreEqual(Rejection.None, match.Release(hit));
            match.Step(match.Id, match.Now + 1, new[] { new Impact(hit, Contact.Neighbour, Neighbour(victim).Visit) });
            Assert.AreSame(guide, kiosk.At(0));
            Assert.AreEqual(ticket, guide.Ticket);
            Assert.IsFalse(guide.Fleeing);
            yield return Until(() => customer.Done == PlazaAvatar.Tasks.Paper, 12);
            Assert.IsTrue(guide.Bought || customer.Carrying);
            match.Abort(Stop.Cancelled);
        }

        [UnityTest]
        public IEnumerator ReactionRejectsAnOldGenerationAndNoRunStartsAtTheMistakeLimit()
        {
            yield return OpenKiosk(2);
            var victim = kiosk.At(0);
            var waiting = kiosk.At(1);
            ushort visit = Neighbour(victim).Visit;
            ushort id = game.Session.Street.Round;
            var match = DivingRound(id);
            new RoundReactions(match, game.Session, RetireHit);
            var dive = new Dive(id, 1, 1);
            Assert.AreEqual(Rejection.None, match.Release(dive));
            match.Step(id, match.Now + 1, new[] { new Impact(dive, Contact.Neighbour, (ushort)(visit ^ 0x8000)) });
            Assert.AreSame(victim, kiosk.At(0));
            Assert.IsFalse(waiting.Fleeing);
            match.Abort(Stop.Cancelled);

            var final = new MatchRound(id, 0, new ulong[] { 1, 0 }, 1, 1);
            final.Loaded(id, 0, 0);
            final.Loaded(id, 1, 0);
            final.Step(id, final.Starts);
            new RoundReactions(final, game.Session, RetireHit);
            Assert.AreEqual(Rejection.None, final.Release(dive));
            final.Step(id, final.Now + 1, new[] { new Impact(dive, Contact.Neighbour, visit) });
            Assert.AreEqual(Result.MistakeLimit, final.Outcome);
            Assert.IsFalse(victim.Actor.activeSelf);
            Assert.AreSame(waiting, kiosk.At(0));
            Assert.IsFalse(waiting.Fleeing);
        }

        [UnityTest]
        public IEnumerator ReactionInterruptsAllFourRealServicesAndClearsTheirReservedLanes()
        {
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            int previous = settings.fixedPopulation, oldSeed = settings.seed;
            float previousTime = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / Hz;
                settings.fixedPopulation = 11;
                settings.seed = 51;
                Crowd.Open(1, watched: (_, _) => float.PositiveInfinity);
                var fronts = Crowd.Lines.Select(line => line.At(0)).ToArray();
                var started = new int[fronts.Length];
                var finished = new int[fronts.Length];
                var points = new Vector3[fronts.Length];
                for (int tick = 1; tick <= 12 * Hz; ++tick)
                {
                    Crowd.StepHost(tick);
                    for (int i = 0; i < fronts.Length; ++i)
                    {
                        var walker = fronts[i];
                        if (started[i] == 0 && walker.State == Activity.Interacting)
                        {
                            started[i] = tick;
                            points[i] = walker.Position;
                            var line = walker.Line;
                            walker.Scatter(walker.Position - line.Face);
                            Assert.AreEqual(Walker.Stop, walker.Gesture);
                            Assert.Zero(walker.Ticket);
                            Assert.IsNull(walker.Line);
                            Assert.IsFalse(walker.Actor.GetComponent<Animator>().GetBool(Walker.Sitting));
                            Assert.AreEqual(-1, line.Index(walker));
                        }
                        if (started[i] > 0 && !walker.Fleeing && finished[i] == 0)
                        {
                            finished[i] = tick;
                            Assert.That(tick - started[i], Is.InRange(2 * Hz, 4 * Hz));
                            Assert.IsTrue(Crowd.Paths.Clear(walker.Position),
                                $"still in {(Errand)i} lane after {tick - started[i]} steps, " +
                                $"from {points[i]} to {walker.Position}, front {Crowd.Lines[i].Front}");
                            Assert.Greater(Vector3.Distance(points[i], walker.Position), 1, $"stuck at {(Errand)i}");
                        }
                    }
                    if (finished.All(t => t != 0)) break;
                    yield return null;
                }
                Assert.IsTrue(finished.All(t => t != 0), $"starts {string.Join(",", started)}");
            }
            finally
            {
                Time.captureDeltaTime = previousTime;
                settings.fixedPopulation = previous;
                settings.seed = oldSeed;
            }
        }

        [UnityTest]
        public IEnumerator ReactionWaitsAtABlockedCounterWithoutKeepingTheTicketOrPaper()
        {
            yield return OpenKiosk(1);
            var walker = kiosk.At(0);
            yield return Until(() => walker.Bought, 8);
            var at = walker.Position;
            var left = Block(at - kiosk.Side * 1.3f);
            var right = Block(at + kiosk.Side * 1.3f);
            try
            {
                walker.Scatter(at + Vector3.forward * 6.01f);
                Assert.IsFalse(walker.Fleeing);
                Assert.AreEqual(1, kiosk.Count);
                walker.Scatter(at + Vector3.forward * 6);
                Assert.IsTrue(walker.Fleeing, $"distance {Vector3.Distance(at, at + Vector3.forward * 6):R}");
                Assert.IsFalse(walker.Carrying);
                Assert.AreEqual(Walker.Stop, walker.Gesture);
                Assert.Zero(kiosk.Count);
                int start = Crowd.HostSteps;
                yield return Until(() => !walker.Fleeing, 8);
                Assert.That(Crowd.HostSteps - start, Is.InRange(2 * Hz, 4 * Hz + 2));
                Assert.AreEqual(at, walker.Position, "both exits remained blocked");
                right.enabled = false;
                Physics.SyncTransforms();
                yield return Until(() => Crowd.Paths.Clear(walker.Position), 6);
                Assert.Greater(Vector3.Dot(walker.Position - at, kiosk.Side), 1);
                Assert.Zero(walker.Ticket);
                Assert.IsFalse(walker.Carrying);
            }
            finally
            {
                Object.Destroy(left.gameObject);
                Object.Destroy(right.gameObject);
            }
        }
    }
}
