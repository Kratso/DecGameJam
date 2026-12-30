using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator LiveImpactUsesTheSameCueForHumanAndNeighbour([Values(false, true)] bool human)
        {
            yield return OpenKiosk(human ? 0 : 1);
            Place(customer, human ? kiosk.Slot(0) : game.Session.Layout.HumanStarts[0].position);
            var live = OpenLive(null, out var motor);
            var street = game.Session.Street;
            int count = 0;
            PublicBody gone = default, final = default;
            street.Changed += (_, _, kind, body) =>
            {
                if (kind == PlazaStreet.Kind.Hide) gone = body;
                if (kind == PlazaStreet.Kind.Change && body.Gesture == ImpactMotion.Cue)
                {
                    final = body;
                    ++count;
                }
            };
            try
            {
                yield return Until(() => game.Session.Room.Running, 5);
                DiveAtTheCounter(live, motor, human ? customer.transform.position : kiosk.At(0).Position);
                yield return Until(() => count > 0, 3);
                Assert.AreEqual(gone.Id, final.Id);
                Assert.AreEqual(gone.Generation, final.Generation);
                Assert.AreEqual(gone.Look, final.Look);
                Assert.AreEqual(gone.Hold & PublicBody.Pose.Spare, final.Hold, "only the outfit stays");
                Assert.IsFalse(street.Find(final.Id, final.Generation));
                Assert.AreEqual(!human, customer.Alive);
                var visual = game.Session.GetComponentInChildren<ImpactMotion>();
                Assert.IsTrue(visual);
                Assert.AreEqual((gone.Hold & PublicBody.Pose.Spare) != 0, Spare(visual));
                Assert.IsFalse(visual.GetComponentInChildren<Collider>());
                Assert.IsFalse(visual.GetComponent<Unity.Netcode.NetworkObject>());
                var actor = visual.GetComponent<Animator>();
                yield return null;
                PoseIs(actor, "Hit");
                yield return new WaitForSeconds(.5f);
                PoseIs(actor, "Fall");
                yield return new WaitForSeconds(1.13f);
                PoseIs(actor, "Down");
                Assert.AreEqual(1, count);
                yield return Until(() => !visual, 3);
            }
            finally { CloseLive(live, motor); }
        }

        [UnityTest]
        public IEnumerator LiveImpactGuestOnlyAcceptsOneCueAfterTheMatchingRemoval()
        {
            var guest = new StreetView();
            var body = new PublicBody { Id = 13, Generation = 3, Position = new Vector3(-11, 0, 0) };
            guest.Start(1, 10, 0);
            guest.Show(10, body);
            guest.Tick(0, 0, Crowd);
            var group = guest.Find(13, 3).parent;
            try
            {
                body.Gesture = ImpactMotion.Cue;
                body.ActionTick = 12;
                Assert.IsFalse(guest.Change(12, body));
                Assert.IsTrue(guest.Hide(12, 13, 3));
                guest.Tick(.3, .3f, Crowd);
                Assert.Zero(guest.Count);
                Assert.IsFalse(group.GetComponentInChildren<ImpactMotion>());
                var wrong = body;
                wrong.Generation++;
                Assert.IsFalse(guest.Change(12, wrong));
                Assert.IsFalse(guest.Change(13, body));
                Assert.IsTrue(guest.Change(12, body));
                Assert.IsFalse(guest.Change(12, body));
                guest.Tick(.83, .53f, Crowd);
                yield return null;
                var visuals = group.GetComponentsInChildren<ImpactMotion>();
                Assert.AreEqual(1, visuals.Length);
                PoseIs(visuals[0].GetComponent<Animator>(), "Fall");
                Assert.IsFalse(guest.Find(13, 3));
                guest.Clear();
                yield return null;
                Assert.IsFalse(visuals[0]);
            }
            finally { guest.Clear(); }
        }

        [UnityTest]
        public IEnumerator LiveGuestLateSaleContinuesAtTheHostPhase()
        {
            var guest = new StreetView();
            var body = new PublicBody { Id = 7, Generation = 1, Position = Crowd.Lines[0].Slot(0) };
            guest.Start(1, 10, 0);
            guest.Show(10, body);
            guest.Tick(0, 0, Crowd);
            try
            {
                var actor = guest.Find(7, 1).GetComponent<Animator>();
                yield return null;
                body.Gestures = 1;
                body.ActionTick = 12;
                guest.Advance(42, 1);
                Assert.IsTrue(guest.Change(12, body));
                guest.Tick(1, .02f, Crowd);
                yield return new WaitForSeconds(.10f);
                guest.Pose();
                PoseIs(actor, "BuyPaper");
                Assert.That(actor.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.InRange(.41f, .69f));
                Assert.IsTrue(actor.transform.Find("FoldedPaper(Clone)").gameObject.activeSelf);
                Assert.IsFalse(guest.Change(12, body));
            }
            finally { guest.Clear(); }
        }
    }
}
