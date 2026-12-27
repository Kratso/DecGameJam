using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    // Advance a real Netcode clock in bursts without pausing or accelerating the editor.
    public sealed class RoundLifecycleTests
    {
        sealed class Order : System.Random
        {
            readonly int pick;

            public Order(bool exchange) => pick = exchange ? 0 : 1;
            public override int Next(int maximum) => pick;
        }

        static RoundLobby Pair()
        {
            var lobby = new RoundLobby();
            lobby.Join(0);
            lobby.Join(1);
            return lobby;
        }

        static MatchRound Draw(RoundLobby lobby, long start, bool exchange = false)
        {
            lobby.SetReady(0, true);
            lobby.SetReady(1, true);
            Assert.IsTrue(lobby.Draw(start, new Order(exchange)));
            var game = lobby.Current;
            game.Loaded(game.Id, 0, start);
            game.Loaded(game.Id, 1, start);
            return game;
        }

        [UnityTest]
        public IEnumerator MenuStopsNewInputButTheCommittedDiveAndClockContinue()
        {
            var game = Draw(Pair(), 0);
            var clock = new NetworkTickSystem(PlazaSession.TickRate, 0, 0);
            var dive = new Dive(game.Id, 0, 2);
            var obstacle = new[] { new Impact(dive, Contact.Miss) };
            void Step()
            {
                int tick = clock.LocalTime.Tick;
                game.Step(game.Id, tick, tick == 95 ? obstacle : null);
            }
            clock.Tick += Step;
            try
            {
                clock.UpdateTick(3.01, 3.01);
                Assert.AreEqual(90, game.Now);
                game.SetMenu(game.Id, 0, true);
                Assert.IsFalse(game.CanMove(0));
                Assert.IsFalse(game.CanTransmit(0));
                Assert.AreEqual(Rejection.Menu, game.Release(new Dive(game.Id, 0, 1)));
                game.SetMenu(game.Id, 0, false);
                Assert.AreEqual(Rejection.None, game.Release(dive));
                game.SetMenu(game.Id, 0, true);
                yield return null;
                clock.UpdateTick(4, 4);
                Assert.AreEqual(120, game.Now);
                Assert.AreEqual(185, game.ForOwner(0).AttackAt);
                Assert.AreEqual(1, game.ForOwner(0).Misses);
                Assert.IsFalse(game.CanTransmit(0));
                Assert.IsTrue(game.CanMove(1));
                game.SetMenu(game.Id, 0, false);
                Assert.IsTrue(game.CanMove(0));
                clock.UpdateTick(184.5 / Hz, 184.5 / Hz);
                Assert.AreEqual(Rejection.Recovering, game.Release(new Dive(game.Id, 0, 3)));
                clock.UpdateTick(185.5 / Hz, 185.5 / Hz);
                Assert.AreEqual(Rejection.None, game.Release(new Dive(game.Id, 0, 4)));
                game.SetMenu(game.Id, 1, true);
                clock.UpdateTick(183.01, 183.01);
                Assert.AreEqual(Result.Draw, game.Outcome);
                Assert.AreEqual(5490, game.Now);
            }
            finally { clock.Tick -= Step; }
        }

        [UnityTest]
        public IEnumerator LeavingDuringCountdownOrDuringADiveAbortsWithoutScoring()
        {
            foreach (bool started in new[] { false, true })
            {
                var lobby = Pair();
                var game = Draw(lobby, 0);
                var dive = new Dive(game.Id, 0, 1);
                if (started)
                {
                    game.Step(game.Id, game.Starts);
                    Assert.AreEqual(Rejection.None, game.Release(dive));
                }
                Assert.IsTrue(lobby.Leave(1));
                yield return null;
                game.Step(game.Id, game.Starts + 1, new[] { new Impact(dive, Contact.Human, 1) });
                Assert.AreEqual(Stop.Departure, game.AbortedBy);
                Assert.AreEqual(Result.None, game.Outcome);
                Assert.AreEqual(1, game.Survivors);
                Assert.IsFalse(game.CanTransmit(0));
                lobby.ReturnToLobby();
                Assert.AreEqual(1, lobby.Count);
                Assert.IsTrue(lobby.Join(2));
                Assert.AreEqual(RoundLobby.Block.NotReady, lobby.DrawBlock);
            }
        }

        [UnityTest]
        public IEnumerator TenReversedDrawsClearRoofLocksAndUnfinishedDivesWithoutAnotherTick()
        {
            var lobby = Pair();
            lobby.Configure(1, RoundLobby.Limit.Unlimited);
            var sweep = new DiveSweep(Physics.defaultPhysicsScene, System.Array.Empty<Collider>());
            var walkers = new[] { new DiveBody(1, 1, null, Vector3.zero, Vector3.zero) };
            int impacts = 0, ends = 0;
            long now = 0;
            ushort previous = 0;
            for (int draw = 1; draw <= 10; ++draw)
            {
                ulong bird = draw % 2 == 1 ? 0UL : 1UL;
                ulong buyer = 1 - bird;
                var game = Draw(lobby, now, bird == 1);
                var dives = new RoundDives(game, sweep);
                game.ImpactResolved += _ => ++impacts;
                game.Ended += () => ++ends;
                game.Step(game.Id, game.Starts);
                Assert.AreNotEqual(previous, game.Id);
                Assert.IsFalse(game.TakeOff(previous, bird));
                Assert.AreEqual(0, game.PerchOf(bird));
                Assert.IsNull(game.PerchOf(buyer));
                Assert.Zero(game.ForOwner(bird).AttackAt);
                Assert.Zero(game.Mistakes);
                Assert.IsFalse(game.ForOwner(buyer).Paper);
                Assert.IsTrue(game.CanMove(bird) && game.CanMove(buyer));
                Assert.AreEqual(Rejection.WrongRound, game.Release(new Dive(previous, bird, 1)));
                game.Step(previous, game.Deadline, completed: new[] { buyer });
                Assert.AreEqual(game.Starts, game.Now);

                // Reuse the same visit and sequence on every draw, with the opposite owner.
                Rejection Fly(ushort sequence) => dives.Release(new Dive(game.Id, bird, sequence),
                    PigeonMotor.Mode.Fly, Vector3.up * 2.2f, 0, Vector3.zero);
                Assert.AreEqual(Rejection.None, Fly(1));
                dives.Step(game.Now + 1, walkers, new[] { buyer });
                Assert.IsTrue(game.ForOwner(buyer).Paper);
                Assert.AreEqual(1, game.Mistakes);
                Assert.AreEqual(0, game.PerchOf(bird));
                Assert.IsFalse(game.CanMove(bird));
                if (draw % 3 == 0)
                {
                    game.SetMenu(game.Id, bird, true);
                    lobby.ReturnToLobby();
                    Assert.AreEqual(Stop.Cancelled, game.AbortedBy);
                }
                else
                {
                    game.Step(game.Id, game.Deadline - 1);
                    Assert.AreEqual(Rejection.None, Fly(2));
                    Assert.AreEqual(1, dives.ActiveCount);
                    if (draw % 3 == 1)
                    {
                        Assert.IsTrue(lobby.Leave(1));
                        Assert.AreEqual(Stop.Departure, game.AbortedBy);
                    }
                    else
                    {
                        game.Step(game.Id, game.Deadline);
                        Assert.AreEqual(Result.LivingFinisher, game.Outcome);
                    }
                }
                Assert.Zero(dives.ActiveCount);
                Assert.IsNull(game.PerchOf(bird));
                lobby.ReturnToLobby();
                if (lobby.Count == 1) Assert.IsTrue(lobby.Join(1));
                Assert.AreEqual(RoundLobby.Block.NotReady, lobby.DrawBlock);
                dives.Step(game.Now + 1, walkers);
                Assert.AreEqual(draw, impacts);
                Assert.AreEqual(draw, ends);
                previous = game.Id;
                now = game.Now + 1;
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator HostCancellationAndReverseDrawForgetOldInputPenaltiesAndCredit()
        {
            var lobby = Pair();
            lobby.Configure(1, RoundLobby.Limit.Unlimited);
            var first = Draw(lobby, 0);
            first.Step(first.Id, first.Starts);
            var old = new Dive(first.Id, 0, 1);
            Assert.AreEqual(Rejection.None, first.Release(old));
            first.Step(first.Id, first.Now + 1, new[] { new Impact(old, Contact.Neighbour, 257) },
                new ulong[] { 1 });
            Assert.IsTrue(first.ForOwner(1).Paper);
            Assert.AreEqual(1, first.Mistakes);
            first.SetMenu(first.Id, 0, true);
            lobby.ReturnToLobby();
            Assert.AreEqual(Stop.Cancelled, first.AbortedBy);
            Assert.AreEqual(Result.None, first.Outcome);
            Assert.IsNull(lobby.Current);
            yield return null;
            var next = Draw(lobby, first.Now + 1, true);
            Assert.AreNotEqual(first.Id, next.Id);
            Assert.IsTrue(next.ForOwner(1).Bird);
            Assert.IsFalse(next.ForOwner(0).Bird);
            next.Step(next.Id, next.Starts);
            next.SetMenu(first.Id, 0, true);
            next.Step(first.Id, next.Deadline, completed: new ulong[] { 0 });
            Assert.IsTrue(next.CanMove(0));
            Assert.IsTrue(next.CanMove(1));
            Assert.IsFalse(next.ForOwner(0).Paper || next.ForOwner(1).Paper);
            Assert.Zero(next.ForOwner(0).AttackAt);
            Assert.Zero(next.Mistakes);
            Assert.AreEqual(Rejection.WrongRound, next.Release(old));
            var attack = new Dive(next.Id, 1, 1);
            Assert.AreEqual(Rejection.None, next.Release(attack));
            next.Step(next.Id, next.Now + 1, new[] { new Impact(attack, Contact.Human, 0) });
            lobby.ReturnToLobby();
            Assert.AreEqual(Result.LastHumanDown, next.Outcome);
            Assert.AreEqual(Stop.None, next.AbortedBy);
            Assert.AreEqual(2, lobby.Count);
        }
    }
}
