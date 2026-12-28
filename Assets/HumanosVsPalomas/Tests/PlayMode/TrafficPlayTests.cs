using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        void OpenTraffic(int humans, int count, int seed, System.Func<Vector3, PlazaAvatar, float> watch)
        {
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            int previous = settings.fixedPopulation, oldSeed = settings.seed;
            try
            {
                settings.fixedPopulation = count;
                settings.seed = seed;
                Crowd.Open(humans, watched: watch);
            }
            finally
            {
                settings.fixedPopulation = previous;
                settings.seed = oldSeed;
            }
        }

        static int Opening(Vector3 p) =>
            Mathf.Abs(p.x) > 45 ? (p.x < 0 ? 2 : 3) : (p.z > 0 ? 0 : 1);

        [UnityTest]
        public IEnumerator EveryOpeningWaitsForCoverAndReleasesOneTicket()
        {
            int clear = -1;
            OpenTraffic(1, 1, 49, (p, _) => Opening(p) == clear ? float.PositiveInfinity : 85f);
            var current = Crowd.People.Single();
            var line = current.Line;
            Assert.AreEqual(1, line.Count);
            for (int side = 0; side < 4; ++side)
            {
                clear = -1;
                Assert.IsTrue(Crowd.RetireNeighbour(current));
                Assert.IsFalse(Crowd.RetireNeighbour(current));
                Assert.AreEqual(0, current.Ticket);
                Assert.IsFalse(current.Actor.activeSelf);
                Assert.AreEqual(0, line.Count);
                for (int i = 0; i < 7 * MatchRound.Hz; ++i)
                    Crowd.StepHost(Crowd.HostTick + 1);
                Assert.IsEmpty(Crowd.People, "even a distant observer rules out a door");
                clear = side;
                Crowd.StepHost(Crowd.HostTick + 1);
                current = Crowd.People.Single();
                Assert.AreEqual(side, Opening(current.Position));
                Assert.IsTrue(Crowd.Paths.Clear(current.Position));

                // Completing the walk under observation must turn the same body back.
                clear = -1;
                current.Head(current.Position, Errand.Leave);
                Crowd.StepHost(Crowd.HostTick + 1);
                Assert.AreSame(current, Crowd.People.Single());
                Assert.IsFalse(current.AtExit);
                yield return null;
            }

            Crowd.Close();
            Assert.IsFalse(Crowd.RetireNeighbour(current));
            Assert.AreEqual(0, Crowd.Target);
            Assert.AreEqual(0, Crowd.HostSteps);
        }

        [UnityTest]
        public IEnumerator AReturningPlayerNeedsAnotherUnwatchedStreetAndNeverFillsANeighbourSlot()
        {
            int clear = -1;
            OpenTraffic(1, 1, 73, (p, _) => Opening(p) == clear ? float.PositiveInfinity : 100f);
            var body = PedestrianVisual.Create(Crowd.Cast[0], Vector3.zero, Quaternion.identity, null).gameObject;
            body.SetActive(false);
            try
            {
                for (int tick = 1; tick <= 7 * MatchRound.Hz; ++tick)
                {
                    Crowd.StepHost(tick);
                    Assert.IsNull(Crowd.LeadIn(body, 0, 0));
                }
                clear = 0;
                Assert.IsNull(Crowd.LeadIn(body, 0, 0), "the departure side is excluded");
                Assert.IsFalse(body.activeSelf);
                clear = 2;
                var guide = Crowd.LeadIn(body, 0, 0);
                Assert.IsTrue(body.activeSelf);
                Assert.AreEqual(2, Opening(guide.Position));
                Assert.IsFalse(Crowd.RetireNeighbour(guide));
                Assert.IsTrue(Crowd.RetireNeighbour(Crowd.People.Single(w => !w.Guided)));
                clear = 1;
                Crowd.StepHost(Crowd.HostTick + 1);
                Assert.AreEqual(2, Crowd.People.Count);
                Crowd.Release(guide);
                Assert.IsFalse(Crowd.People.Single().Guided);
            }
            finally { Object.Destroy(body); }
            yield return null;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator TrafficSurvivesACasualtyAndRerollsFromTheStartingDraw()
        {
            float previous = Time.captureDeltaTime;
            try
            {
                // Three 30 Hz host ticks per rendered frame, including animator transitions.
                Time.captureDeltaTime = .1f;
                foreach (var (players, birds) in new[] { (2, 1), (5, 1), (8, 2), (12, 3), (12, 1), (12, 11) })
                {
                    int humans = players - birds, low = 20 + 4 * humans;
                    int seed = players * 100 + birds;
                    while (new System.Random(seed + market.buildIndex).Next(11) != 10)
                        ++seed;
                    bool watched = true;
                    OpenTraffic(humans, 0, seed, (_, _) => watched ? 50 : float.PositiveInfinity);
                    int high = low + 10;
                    Assert.AreEqual(high, Crowd.Target);
                    Assert.AreEqual(high, Crowd.People.Count);
                    var regulars = Crowd.People.Where(w => w.Regular).ToArray();
                    Assert.AreEqual((high + 2) / 3, regulars.Length);
                    Assert.GreaterOrEqual(Crowd.People.Select(w => w.Destination).Distinct().Count(), 4);
                    var victim = Crowd.People.First(w => !w.Regular && w.Ticket != 0);
                    var opening = Crowd.People.ToArray();
                    Assert.IsTrue(Crowd.RetireNeighbour(victim));
                    int start = Crowd.Target, lowest = high, highest = 0, last = start, changes = 0;
                    for (int tick = 1; tick <= 90 * MatchRound.Hz; ++tick)
                    {
                        watched = tick <= 6 * MatchRound.Hz;
                        Crowd.StepHost(tick);
                        if (tick % 3 == 0)
                            yield return null;
                        int actual = Crowd.People.Count;
                        lowest = Mathf.Min(lowest, actual);
                        highest = Mathf.Max(highest, actual);
                        Assert.That(actual, Is.InRange(low, high));
                        Assert.That(Crowd.Target, Is.InRange(low, high));
                        if (watched)
                            Assert.AreEqual(high - 1, actual);
                        if (tick == 6 * MatchRound.Hz + 1)
                            Assert.AreEqual(high, actual);
                        if (last != Crowd.Target)
                        {
                            Assert.GreaterOrEqual(tick, 30 * MatchRound.Hz);
                            ++changes;
                            last = Crowd.Target;
                        }
                    }
                    int departed = opening.Count(w => !Crowd.People.Contains(w));
                    Assert.Greater(departed, 1, "normal visits also turned over");
                    Assert.Greater(changes, 0);
                    Assert.IsTrue(regulars.All(w => Crowd.People.Contains(w)));
                    Assert.AreEqual(Crowd.Cast.Count, Crowd.People.Select(w => w.Look).Distinct().Count());
                    Debug.Log($"Traffic {players} players {birds} birds seed {seed} target {start}->{last} " +
                        $"observed {lowest}-{highest} regulars {regulars.Length} departures {departed}");
                }
            }
            finally { Time.captureDeltaTime = previous; }
        }
    }
}
