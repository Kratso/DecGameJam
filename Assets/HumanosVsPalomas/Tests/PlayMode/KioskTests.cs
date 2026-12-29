using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        PlazaAvatar customer;
        ErrandLine kiosk;
        PlazaCrowd Crowd => game.Session.Crowd;

        IEnumerator OpenKiosk(int keep, System.Action beforePublish = null)
        {
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            StartKioskRound(keep, beforePublish);
        }

        void StartKioskRound(int keep, System.Action beforePublish = null)
        {
            var session = game.Session;
            customer = Object.Instantiate(session.Human, Vector3.zero, Quaternion.identity);
            customer.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            // Instantiate only the requested line. Removing a normal full market would make
            // the host refill it through the streets throughout the obstruction test.
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            int previous = settings.fixedPopulation, seed = settings.seed;
            try
            {
                settings.fixedPopulation = Mathf.Max(1, keep);
                settings.seed = 45;
                if (beforePublish != null)
                    session.Manager.NetworkTickSystem.Tick += beforePublish;
                session.Street.OpenRound(Crowd, new List<PlazaAvatar> { customer });
            }
            finally
            {
                settings.fixedPopulation = previous;
                settings.seed = seed;
            }
            game.PauseControls();
            kiosk = Crowd.Lines[(int)Errand.Paper];
            // Empty-counter cases remove the front ticket before the first tick.
            for (int i = Crowd.People.Count - 1; i >= keep; --i)
            {
                var walker = Crowd.People[i];
                walker.Release();
                walker.Actor.SetActive(false);
                Object.Destroy(walker.Actor);
                Crowd.People.RemoveAt(i);
            }
            Assert.AreEqual(keep, kiosk.Count);
            Place(customer, kiosk.Tail);
        }

        void Ask(ushort sequence, int age = 0, int roundOffset = 0) =>
            customer.RequestRpc((ushort)(game.Session.Street.Round + roundOffset), sequence,
                game.Session.Manager.ServerTime.Tick - age, PlazaAvatar.Action.Interact, default, PlazaAvatar.Offer.Line);

        static BoxCollider Block(Vector3 point)
        {
            var obstacle = new GameObject("Kiosk test obstruction").AddComponent<BoxCollider>();
            obstacle.transform.position = point + Vector3.up;
            obstacle.size = new Vector3(.38f, 2, .38f);
            Physics.SyncTransforms();
            return obstacle;
        }

        [UnityTest]
        public IEnumerator AdmissionChecksTheOwnerRequestPathAndExactRadius()
        {
            yield return OpenKiosk(0);
            Ask(1, roundOffset: -1);
            Ask(2, age: 61);
            customer.RequestRpc(game.Session.Street.Round, 3, game.Session.Manager.ServerTime.Tick,
                PlazaAvatar.Action.Interact, default, (PlazaAvatar.Offer)255);
            Assert.Zero(kiosk.Count);
            Place(customer, kiosk.Slot(0) - kiosk.Face * 1.51f);
            // A client naming the counter as its aim cannot claim to be standing there.
            customer.RequestRpc(game.Session.Street.Round, 3, game.Session.Manager.ServerTime.Tick,
                PlazaAvatar.Action.Interact, kiosk.Slot(0), PlazaAvatar.Offer.Line);
            Assert.AreEqual(PlazaAvatar.Refusal.GoToCounter, customer.AtStop.Refusal);
            Assert.Zero(customer.AtStop.Ticket);
            Place(customer, kiosk.Slot(0) - kiosk.Face * 1.5f);
            var barrier = Block(kiosk.Slot(0) - kiosk.Face * .75f);
            try
            {
                Ask(4);
                Assert.AreEqual(PlazaAvatar.Refusal.Blocked, customer.AtStop.Refusal);
                barrier.enabled = false;
                Ask(4);
                Assert.Zero(kiosk.Count, "a duplicate failed request cannot turn into a ticket");
                Ask(5);
                Assert.AreEqual(1, kiosk.Count, "1.5 metres is inclusive");
                var ticket = customer.AtStop.Ticket;
                Assert.Greater(ticket, 0);
                Assert.IsFalse(kiosk.Join(kiosk.At(0), false));
                Ask(5);
                Assert.AreEqual(PlazaAvatar.Refusal.None, customer.AtStop.Refusal);
                Ask(6);
                Assert.AreEqual(PlazaAvatar.Refusal.AlreadyQueued, customer.AtStop.Refusal);
                Assert.AreEqual(ticket, customer.AtStop.Ticket);
                Interrupt(customer);
                Assert.Zero(kiosk.Count);
                yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.None, 4);
                Place(customer, kiosk.Slot(0));
                Ask(6);
                Ask(5);
                Assert.Zero(kiosk.Count, "neither an old nor duplicate packet rejoins");
                Ask(7);
                Assert.Greater(customer.AtStop.Ticket, ticket);
                var walker = kiosk.At(0);
                game.Session.Street.Close();
                Assert.Zero(kiosk.Count);
                Assert.Zero(walker.Ticket);
                Assert.Zero(Crowd.People.Count);
            }
            finally { Object.Destroy(barrier.gameObject); }
        }

        [UnityTest]
        public IEnumerator DisconnectReleasesTheTicketBeforeRoundCleanup()
        {
            yield return OpenKiosk(1);
            Ask(1);
            Assert.AreEqual(2, kiosk.Count, customer.AtStop.Refusal.ToString());
            var walker = kiosk.At(1);
            customer.NetworkObject.Despawn();
            Assert.AreEqual(1, kiosk.Count);
            Assert.Zero(walker.Ticket);
            Assert.IsFalse(Crowd.People.Contains(walker));
            Assert.IsFalse(game.Player);
        }

        enum Interruption { Move, Life, Displace }

        [UnityTest] public IEnumerator MovingOnTick32Cancels() => AtContact(32, Interruption.Move);
        [UnityTest] public IEnumerator MovingOnTick33KeepsCredit() => AtContact(33, Interruption.Move);
        [UnityTest] public IEnumerator LosingLifeOnTick32Cancels() => AtContact(32, Interruption.Life);
        [UnityTest] public IEnumerator LosingLifeOnTick34KeepsCredit() => AtContact(34, Interruption.Life);
        [UnityTest] public IEnumerator RangeBreakBeforeContactCancels() => AtContact(32, Interruption.Displace);

        IEnumerator AtContact(int interruptAt, Interruption reason)
        {
            yield return OpenKiosk(0);
            Ask(1);
            Assert.AreEqual(1, kiosk.Count, customer.AtStop.Refusal.ToString());
            var front = kiosk.At(0);
            bool stopped = false, early = false;
            int transfer = -1;
            // This delegate runs after the production tick, including all catch-up ticks in a frame.
            void Observe()
            {
                if (front.ServiceTick == 0 || stopped) return;
                int age = Crowd.HostTick - front.ServiceTick;
                if (age < 33 && (front.Bought || customer.Carrying || customer.Done != 0)) early = true;
                if (customer.Carrying && transfer < 0) transfer = age;
                if (age != interruptAt) return;
                stopped = true;
                if (reason == Interruption.Move) Interrupt(customer);
                else if (reason == Interruption.Displace) customer.transform.position += Vector3.right * 2;
                else
                {
                    customer.EndLife();
                    customer.EndLife();
                    Ask(2);
                }
            }
            var clock = game.Session.Manager.NetworkTickSystem;
            clock.Tick += Observe;
            try
            {
                yield return Until(() => stopped && front.Ticket == 0 && customer.AtStop.Step == PlazaAvatar.Step.None, 8);
                Assert.IsFalse(early);
                Assert.AreEqual(interruptAt < 33 ? -1 : 33, transfer);
                Assert.AreEqual(interruptAt < 33 ? PlazaAvatar.Tasks.None : PlazaAvatar.Tasks.Paper, customer.Done);
                Assert.AreEqual(reason != Interruption.Life, customer.Alive);
                Assert.AreEqual(reason != Interruption.Life && interruptAt >= 33, customer.Carrying);
                Assert.Zero(kiosk.Count);
                Assert.IsFalse(Crowd.People.Contains(front));
                if (reason == Interruption.Displace)
                    Assert.AreEqual(PlazaAvatar.Refusal.Blocked, customer.AtStop.Refusal);
            }
            finally { clock.Tick -= Observe; }
        }

        [UnityTest] public IEnumerator AShopperBetweenTwoNeighboursTakesTheReopenedLeft() => Reopen(-1);
        [UnityTest] public IEnumerator AShopperBetweenTwoNeighboursTakesTheReopenedRight() => Reopen(1);

        IEnumerator WaitForLine(System.Func<bool> ready, int seconds, string stage, Walker middle, Walker last)
        {
            int start = Crowd.HostTick;
            float deadline = Time.realtimeSinceStartup + seconds + 15;
            while (!ready() && (start == 0 || Crowd.HostTick - start < seconds * PlazaSession.TickRate) &&
                   Time.realtimeSinceStartup < deadline)
            {
                if (start == 0) start = Crowd.HostTick;
                yield return null;
            }
            Assert.IsTrue(ready(), $"{stage} after {Crowd.HostTick - start} ticks, " +
                $"buyer {middle.State}/{middle.Ticket} at {middle.Position}, " +
                $"next {last.State}/{last.Ticket} at {last.Position}, queue {kiosk.Count}");
        }

        IEnumerator Reopen(int side)
        {
            yield return OpenKiosk(1);
            var first = kiosk.At(0);
            Ask(1);
            Assert.AreEqual(2, kiosk.Count, customer.AtStop.Refusal.ToString());
            var middle = kiosk.At(1);
            var point = kiosk.Tail;
            var actor = PedestrianVisual.Create(Crowd.Cast[0], point, Quaternion.identity, Crowd.transform);
            var last = new Walker(Crowd, actor.gameObject, point, false);
            Crowd.People.Add(last);
            last.Begin(kiosk, false);
            Assert.Less(first.Ticket, middle.Ticket);
            Assert.Less(middle.Ticket, last.Ticket);
            Assert.AreEqual(2, customer.AtStop.Place);
            var ticket = middle.Ticket;
            yield return WaitForLine(() => customer.AtStop.Step == PlazaAvatar.Step.Buying, 15, "first exit", middle, last);
            Assert.Zero(first.Ticket);
            Assert.AreEqual(ticket, middle.Ticket);
            Assert.AreSame(middle, kiosk.At(0));
            Assert.AreSame(last, kiosk.At(1));
            var left = Block(kiosk.Exit(-1));
            var right = Block(kiosk.Exit(1));
            try
            {
                yield return WaitForLine(() => customer.AtStop.Step == PlazaAvatar.Step.SteppingAside, 10, "buyer turn", middle, last);
                int blocked = Crowd.HostTick;
                yield return WaitForLine(() => Crowd.HostTick - blocked >= 35, 4, "blocked", middle, last);
                Assert.AreSame(middle, kiosk.At(0));
                Assert.AreEqual(PlazaAvatar.Tasks.Paper, customer.Done);
                Assert.AreEqual(0, last.ServiceTick, "nobody passes the blocked customer");
                (side < 0 ? left : right).enabled = false;
                yield return WaitForLine(() => middle.Ticket == 0, 5, "reopened exit", middle, last);
                Assert.Greater(side * Vector3.Dot(customer.transform.position - kiosk.Front, kiosk.Side), 1.3f);
                Assert.AreSame(last, kiosk.At(0));
                yield return WaitForLine(() => last.Bought, 10, "next service", middle, last);
                Assert.AreEqual(1, last.KioskPlace);
                Assert.AreEqual(PlazaAvatar.Tasks.Paper, customer.Done);
            }
            finally
            {
                Object.Destroy(left.gameObject);
                Object.Destroy(right.gameObject);
            }
        }

        static Mesh[] PropMeshes(Transform prop) =>
            prop.GetComponentsInChildren<MeshFilter>(true).Select(filter => filter.sharedMesh).ToArray();

        [UnityTest]
        public IEnumerator AHostedShopperHoldsTheSamePropsAsTheNeighbours()
        {
            yield return OpenKiosk(1);
            var art = MarketHandProps.In(game.Session.Layout.gameObject.scene);
            var neighbour = kiosk.At(0).Actor.transform;
            yield return Until(() => neighbour.Find("FoldedPaper(Clone)"), 15);
            CollectionAssert.AreEqual(PropMeshes(art.Model("FoldedPaper").transform),
                PropMeshes(neighbour.Find("FoldedPaper(Clone)")), "neighbour");

            // Hold each errand's pose on the player's real body. The crumbs appear with the first throw.
            var actor = customer.Body.GetComponent<Animator>();
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var (state, moment, prop) in new[]
            {
                ("Base Layer.Market.BuyPaper", .5f, "FoldedPaper"), ("Base Layer.Market.ReadPaper", .5f, "OpenPaper"),
                ("Base Layer.Market.PostLetter", .5f, "StampedLetter"), ("Base Layer.Bench.Feed", .24f, "Crumb")
            })
            {
                actor.Play(state, 0, moment);
                yield return Until(() => actor.transform.Find(prop + "(Clone)"), 1);
                var expected = PropMeshes(art.Model(prop).transform);
                Assert.IsNotEmpty(expected, prop);
                CollectionAssert.AreNotEqual(expected,
                    PropMeshes(Resources.Load<GameObject>("ErrandProps/" + prop).transform), "legacy " + prop);
                CollectionAssert.AreEqual(expected, PropMeshes(actor.transform.Find(prop + "(Clone)")), prop);
            }
        }

        [UnityTest]
        public IEnumerator AProlongedObstructionReturnsControlAndKeepsThePaper()
        {
            yield return OpenKiosk(0);
            Ask(1);
            var left = Block(kiosk.Exit(-1));
            var right = Block(kiosk.Exit(1));
            try
            {
                yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.SteppingAside, 10);
                yield return Until(() => customer.AtStop.Step == PlazaAvatar.Step.None, 9);
                Assert.AreEqual(PlazaAvatar.Refusal.Blocked, customer.AtStop.Refusal);
                Assert.AreEqual(PlazaAvatar.Tasks.Paper, customer.Done);
                Assert.IsTrue(customer.Carrying && customer.GetComponent<HumanMotor>().enabled);
                Assert.Zero(customer.AtStop.Ticket);
                Assert.Zero(kiosk.Count);
            }
            finally
            {
                Object.Destroy(left.gameObject);
                Object.Destroy(right.gameObject);
            }
        }
    }
}
