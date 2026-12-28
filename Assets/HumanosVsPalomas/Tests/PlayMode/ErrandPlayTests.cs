using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine.TestTools;
using static HumanosVsPalomas.ErrandCard;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        // With pick 1 the three choices are paper, window and bench. With pick 0
        // they are street, window and bench. Both shoppers do the same public action.
        sealed class Pick : System.Random
        {
            readonly int index;
            public Pick(int index) => this.index = index;
            public override int Next(int maximum) => index;
        }

        static MatchRound Shopping(int pick)
        {
            var game = new MatchRound(1, 0, new ulong[] { 1, 0, 2 }, 1, null);
            Assert.IsTrue(game.DealErrands(new Pick(pick)));
            for (ulong id = 0; id <= 2; ++id) game.Loaded(1, id, 0);
            game.Step(1, game.Starts);
            return game;
        }

        [UnityTest]
        public IEnumerator SameRealKioskTransferCanBeAnObjectiveOrADecoy()
        {
            yield return OpenKiosk(0);
            var assigned = Shopping(1);
            var decoy = Shopping(0);
            Ask(1);
            Assert.AreEqual(1, kiosk.Count);
            var front = kiosk.At(0);
            uint ticket = front.Ticket;
            var clock = game.Session.Manager.NetworkTickSystem;
            int samples = 0;
            void Observe()
            {
                if (front.ServiceTick == 0 || samples > 33) return;
                int age = Crowd.HostTick - front.ServiceTick;
                Assert.AreEqual(samples++, age);
                Assert.AreEqual(ticket, front.Ticket);
                Assert.AreEqual(age == 33, front.Bought);
                Assert.AreEqual(age == 33, customer.Carrying);
                Visit Replay(MatchRound match)
                {
                    match.Step(1, match.Starts + age);
                    return match.ObserveErrand(1, match.Now, customer.Player, ticket,
                        Errands.Paper, age == 0 ? Signal.Begin : Signal.Aligned);
                }
                var visit = Replay(assigned);
                Assert.AreEqual(visit, Replay(decoy));
                Assert.AreEqual(age == 33 ? Visit.Finished : Visit.Active, visit);
                Assert.AreEqual(front.Bought, assigned.ForOwner(customer.Player).Paper);
                Assert.AreEqual(Errands.None, decoy.ForOwner(customer.Player).Done);
            }

            clock.Tick += Observe;
            try
            {
                yield return Until(() => samples == 34 && kiosk.Count == 0, 12);
                Assert.IsTrue(assigned.ForOwner(0).Paper);
                Assert.IsFalse(decoy.ForOwner(0).Paper);
                Assert.Zero(front.Ticket);
            }
            finally { clock.Tick -= Observe; }
        }

        [UnityTest]
        public IEnumerator ContactsPrecedeErrandsEvenWhenSeveralHostTicksRunInOneFrame()
        {
            foreach (int hitAt in new[] { 119, 120, 121 })
            {
                var match = Shopping(1);
                var dive = new Dive(1, 1, 1);
                var clock = new NetworkTickSystem(PlazaSession.TickRate, 0, 0);
                Assert.AreEqual(Visit.Active,
                    match.ObserveErrand(1, match.Now, 0, 1, Errands.Window, Signal.Begin));
                int impacts = 0;
                match.ImpactResolved += _ =>
                {
                    ++impacts;
                    // Even an unaffected shopper cannot start in the middle of a contact batch.
                    Assert.AreEqual(Visit.Ignored,
                        match.ObserveErrand(1, match.Now, 2, 1, Errands.Post, Signal.Begin));
                };
                void Step()
                {
                    int age = clock.LocalTime.Tick;
                    if (age == hitAt) Assert.AreEqual(Rejection.None, match.Release(dive));
                    match.Step(1, match.Starts + age, age == hitAt
                        ? new[] { new Impact(dive, Contact.Human, 0) } : null);
                    var sample = match.ObserveErrand(1, match.Now, 0, 1, Errands.Window, Signal.Aligned);
                    if (age >= hitAt) Assert.AreEqual(Visit.Ignored, sample);
                    else Assert.AreEqual(age == 120 ? Visit.Finished : Visit.Active, sample);
                }

                clock.Tick += Step;
                try
                {
                    clock.UpdateTick(3.91, 3.91);
                    yield return null;
                    clock.UpdateTick(4.1, 4.1);
                    Assert.AreEqual(1, impacts);
                    Assert.AreEqual(hitAt > 120 ? Errands.Window : Errands.None, match.ForOwner(0).Done);
                    Assert.IsTrue(match.ForOwner(0).Eliminated);
                    Assert.AreEqual(Phase.Playing, match.Stage);
                }
                finally { clock.Tick -= Step; }
            }
        }
    }
}
