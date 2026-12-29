using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        static void PoseIs(Animator actor, string clip)
        {
            var state = actor.GetCurrentAnimatorStateInfo(0);
            Assert.AreEqual(Animator.StringToHash(clip), state.shortNameHash, "Expected " + clip);
        }

        [UnityTest]
        public IEnumerator LiveFlightScanBankInterruptionAndPenalty([Values(30, 120)] int fps)
        {
            Crowd.Close();
            float previous = Time.captureDeltaTime;
            var perch = game.Session.Layout.PigeonPerches[0];
            var actor = Object.Instantiate(Resources.Load<GameObject>("OnlinePigeon")).GetComponent<Animator>();
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var motor = actor.GetComponent<PigeonMotor>();
            IEnumerator Seconds(float dt)
            {
                for (int i = 0; i < Mathf.CeilToInt(fps * dt); ++i) yield return null;
            }
            try
            {
                Time.captureDeltaTime = 1f / fps;
                motor.PerchAt(perch);
                yield return Seconds(5.8f);
                PoseIs(actor, "Scan");
                motor.TakeOff();
                Hover(motor, Vector3.up * 10);
                motor.Move(Vector3.zero, 1, false);
                yield return Seconds(.2f);
                PoseIs(actor, "TakeOff");
                yield return Seconds(1);
                PoseIs(actor, "Fly");
                motor.Move(motor.transform.right, 0, false);
                yield return Seconds(.32f);
                PoseIs(actor, "BankRight");
                motor.Aim(Vector3.zero, out _);
                yield return Seconds(.18f);
                PoseIs(actor, "Aim");
                motor.StopAiming();
                motor.Move(Vector3.zero, 0, false);
                yield return Seconds(1.5f);
                PoseIs(actor, "Fly");
                motor.Move(-motor.transform.right, 0, false);
                yield return Seconds(.32f);
                PoseIs(actor, "BankLeft");
                motor.PerchAt(perch);
                motor.Recover(10);
                yield return Seconds(.3f);
                PoseIs(actor, "Stunned");
                yield return Seconds(3.2f);
                PoseIs(actor, "Perch");
                Assert.IsFalse(motor.CanAim);
                Assert.Greater(motor.RecoveryLeft, 6);
                Assert.AreEqual(perch.position, actor.transform.position);
            }
            finally
            {
                Time.captureDeltaTime = previous;
                Object.Destroy(actor.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator LiveFlightWalkingImmediatelyInterruptsPreening()
        {
            Crowd.Close();
            var feet = game.Session.Layout.HumanStarts[0];
            var actor = Object.Instantiate(Resources.Load<GameObject>("OnlinePigeon"), feet.position, feet.rotation).GetComponent<Animator>();
            var motor = actor.GetComponent<PigeonMotor>();
            actor.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            float prior = Time.timeScale;
            try
            {
                Time.timeScale = 2;
                yield return Until(() => actor.GetCurrentAnimatorStateInfo(0).shortNameHash ==
                    Animator.StringToHash("Preen"), 6);
                motor.Move(feet.forward, 0, false);
                yield return new WaitForSeconds(.23f);
                PoseIs(actor, "Ground");
                Assert.AreEqual(PigeonMotor.Mode.Ground, motor.Current);
            }
            finally
            {
                Time.timeScale = prior;
                Object.Destroy(actor.gameObject);
            }
        }
    }
}
