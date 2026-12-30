#if UNITY_EDITOR || DEBUG
using System.Collections;
using HumanosVsPalomas.MarketMotion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        [UnityTest]
        public IEnumerator LiveFittingChangesOnlyAtCompletionAndCancellationKeepsTheOriginal()
        {
            var shopper = OpenSolo();
            yield return null;
            var outfit = shopper.GetComponent<MarketOutfit>();
            var actor = shopper.GetComponent<Animator>();
            Assert.IsFalse(shopper.TryFitting(), "The human start must be outside a fitting");
            var point = Crowd.Fittings[0];
            Approach(shopper, point.position, point.forward);
            Assert.IsTrue(shopper.TryFitting());
            yield return new WaitForSeconds(.45f);
            PoseIs(actor, "ChangeOutfit");
            Assert.IsFalse(shopper.Handle(true, false));
            Assert.IsFalse(shopper.Changing || outfit.Changed);
            yield return new WaitForSeconds(.35f);
            PoseIs(actor, "Ground");
            Assert.IsTrue(shopper.TryFitting());
            yield return new WaitForSeconds(2.64f);
            Assert.IsTrue(shopper.Changing);
            Assert.IsFalse(outfit.Changed);
            yield return Until(() => outfit.Changed, 2);
            Assert.IsFalse(shopper.Changing);
            Assert.IsNull(shopper.Guide);
            Assert.IsFalse(game.Session.Online);
        }

        [UnityTest]
        public IEnumerator LiveLocalGesturesStopOnMovementAndGetUpOnlyInRehearsal()
        {
            var shopper = OpenSolo();
            var actor = shopper.GetComponent<Animator>();
            // The waits below end before the animator's own update in that frame. One slow frame could
            // then skip most of a clip that the animator has not played yet. Give every frame the same length.
            float previous = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 60;
            try
            {
                yield return null;
                foreach (var (key, clip) in new[] { (KeyCode.Q, "Wave"), (KeyCode.R, "Point"),
                    (KeyCode.T, "Celebrate"), (KeyCode.Z, "DodgeLeft"), (KeyCode.X, "DodgeRight") })
                {
                    Assert.IsTrue(shopper.Gesture(key, false), clip);
                    yield return new WaitForSeconds(.25f);
                    PoseIs(actor, clip);
                    Assert.IsFalse(shopper.Gesture(KeyCode.None, true));
                    // Well before any of these clips would end by itself.
                    yield return new WaitForSeconds(.2f);
                    PoseIs(actor, "Ground");
                    Assert.IsFalse(actor.IsInTransition(0), clip);
                }
                Assert.IsTrue(shopper.Gesture(KeyCode.F, false));
                yield return new WaitForSeconds(1.47f);
                PoseIs(actor, "Down");
                Assert.IsTrue(shopper.Gesture(KeyCode.F, false));
                yield return new WaitForSeconds(.32f);
                PoseIs(actor, "GetUp");
                yield return new WaitForSeconds(1.8f);
                PoseIs(actor, "Ground");
            }
            finally { Time.captureDeltaTime = previous; }
        }

        [UnityTest]
        public IEnumerator LiveLocalPeckUsesOneCrumbAndMarkIsInterruptible()
        {
            Crowd.Close();
            game.Choose(TeamTest.Team.Paloma);
            game.ShowMenu(true);
            var motor = game.Player.GetComponent<PigeonMotor>();
            var actor = game.Player.GetComponent<Animator>();
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            yield return new WaitForSeconds(.35f);
            Assert.IsTrue(motor.Gesture(KeyCode.Q));
            yield return new WaitForSeconds(.26f);
            PoseIs(actor, "Mark");
            motor.TakeOff();
            yield return new WaitForSeconds(1);
            Assert.IsTrue(motor.Gesture(KeyCode.Q));
            yield return new WaitForSeconds(.31f);
            PoseIs(actor, "MarkAir");
            Hover(motor, game.Session.Layout.HumanStarts[0].position + Vector3.up);
            motor.Move(Vector3.zero, -1, false);
            yield return Until(() => motor.Current == PigeonMotor.Mode.Ground, 3);
            motor.Move(Vector3.zero, 0, false);
            yield return new WaitForSeconds(1.28f);
            Assert.IsTrue(motor.Gesture(KeyCode.F));
            var crumb = actor.transform.Find("Crumb(Clone)");
            Assert.IsTrue(crumb);
            var expected = MarketHandProps.In(game.Session.Layout.gameObject.scene).Model("Crumb");
            Assert.AreSame(expected.GetComponentInChildren<MeshFilter>().sharedMesh,
                crumb.GetComponentInChildren<MeshFilter>().sharedMesh);
            yield return new WaitForSeconds(.49f);
            PoseIs(actor, "Peck");
            Assert.IsTrue(crumb);
            yield return new WaitForSeconds(.44f);
            Assert.IsFalse(crumb);
            yield return new WaitForSeconds(.7f);
            Assert.IsTrue(motor.Gesture(KeyCode.R));
            yield return new WaitForSeconds(.24f);
            PoseIs(actor, "WindUp");
            motor.TakeOff();
            yield return new WaitForSeconds(.23f);
            PoseIs(actor, "TakeOff");
        }
    }
}
#endif
