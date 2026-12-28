using System;
using NUnit.Framework;

namespace HumanosVsPalomas.Tests
{
    public sealed class TrafficTests
    {
        // Alternate the shortest and longest interval. Force all eleven target values.
        sealed class Rolls : Random
        {
            int roll;

            public override int Next(int maximum)
            {
                Assert.AreEqual(11, maximum);
                return roll++ % maximum;
            }

            public override double NextDouble() => roll % 2 == 1 ? 0 : .999999;
        }

        [Test]
        public void EverySplitUsesBothEndsAndAllIntermediateTargetsOnTheHostClock()
        {
            int cases = 0;
            for (int players = 2; players <= PlazaSession.Capacity; ++players)
            for (int birds = 1; birds < players; ++birds)
            {
                ++cases;
                int low = 20 + 4 * (players - birds);
                var population = new StreetPopulation(players - birds, 0, new Rolls());
                for (int i = 0; i < 11; ++i)
                {
                    Assert.AreEqual(low, population.Minimum);
                    Assert.AreEqual(low + i, population.Target);
                    int ticks = (i % 2 == 0 ? 30 : 45) * MatchRound.Hz;
                    for (int tick = 1; tick < ticks; ++tick)
                        population.Step(1f / PlazaSession.TickRate);
                    Assert.AreEqual(low + i, population.Target);
                    population.Step(1f / PlazaSession.TickRate);
                    Assert.AreEqual(low + (i + 1) % 11, population.Target);
                }
            }
            Assert.AreEqual(66, cases);
        }

        [Test]
        public void FixedDiagnosticCrowdsStayFixedAcrossRerolls()
        {
            var population = new StreetPopulation(11, 8, new Random(49));
            for (int i = 0; i < 180 * PlazaSession.TickRate; ++i)
                population.Step(1f / PlazaSession.TickRate);
            Assert.AreEqual(8, population.Minimum);
            Assert.AreEqual(8, population.Target);
        }
    }
}
