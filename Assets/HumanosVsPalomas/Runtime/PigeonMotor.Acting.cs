using Unity.Netcode.Components;
using UnityEngine;

namespace HumanosVsPalomas
{
    // One-shot acting only. Never steer the motor or change when an attack is allowed.
    public sealed partial class PigeonMotor
    {
        static readonly int Flying = Animator.StringToHash("Base Layer.Flight.Fly");
        static readonly int Watching = Animator.StringToHash("Base Layer.Observation.Perch");
        static readonly int Floor = Animator.StringToHash("Base Layer.Ground");
        static readonly int TakingOff = Animator.StringToHash("Base Layer.Flight.TakeOff");
        static readonly int Landing = Animator.StringToHash("Base Layer.Flight.Land");
        static readonly int Sighted = Animator.StringToHash("Base Layer.Flight.Aim");
        static readonly int Dazed = Animator.StringToHash("Base Layer.Observation.Stunned");

        NetworkAnimator networkAnimator;
        float stillTime, turnAmount, nextBank;
        int previousTurn, restAction, accent;
        int startedFrame;

        bool InPose(int path) => !animator.IsInTransition(0) &&
            animator.GetCurrentAnimatorStateInfo(0).fullPathHash == path;

        void Accent(string trigger)
        {
            accent = Animator.StringToHash(trigger);
            startedFrame = Time.frameCount;
            if (networkAnimator && networkAnimator.IsSpawned)
                networkAnimator.SetTrigger(accent);
            else
                animator.SetTrigger(accent);
        }

        // Interrupt optional gestures even during their first blend. Leaving a trigger
        // pending here would play it again after the next landing.
        void Interrupt(int path)
        {
            turnAmount = stillTime = 0;
            if (accent == 0) return;
            animator.ResetTrigger(accent);
            accent = 0;
            animator.CrossFadeInFixedTime(path, .08f, 0, 0);
        }

        void Observe(float dt)
        {
            bool roof = Current == Mode.Perch;
            if (Current != Mode.Ground && !roof || aiming || RecoveryLeft > 0 || accent != 0 ||
                !roof && (direction.sqrMagnitude > .001f || !body.isGrounded))
            {
                stillTime = 0;
                return;
            }
            if (!InPose(roof ? Watching : Floor)) return;
            stillTime += dt;
            if (stillTime < (roof ? 5.2f : 4.7f)) return;
            stillTime = 0;
            Accent(roof ? "Scan" : (restAction++ % 3) switch
            {
                0 => "Preen", 1 => "Ruffle", _ => "Hop"
            });
        }

        // Accumulate degrees instead of counting frames. The authored wings already
        // compensate for the motor's 30-degree lean. Do not double it or bank in an idle circle.
        void Bank(bool steering, float turned, float dt)
        {
            if (!steering || aiming || Mathf.Abs(turned) < 110 * dt || !InPose(Flying) || Time.time < nextBank)
            {
                turnAmount = 0;
                return;
            }
            int sign = turned > 0 ? 1 : -1;
            if (sign != previousTurn) turnAmount = 0;
            previousTurn = sign;
            turnAmount += Mathf.Abs(turned);
            if (turnAmount < 19) return;
            turnAmount = 0;
            nextBank = Time.time + 1.28f;
            Accent(sign > 0 ? "BankRight" : "BankLeft");
        }

        void FinishAccents(float dt)
        {
            if (accent != 0 && Time.frameCount > startedFrame && !animator.IsInTransition(0))
            {
                int path = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
                if (path == Floor || path == Watching || path == Flying) accent = 0;
            }
            Observe(dt);
        }

        internal void Recover(float seconds)
        {
            recoverUntil = Time.time + seconds;
            if (seconds <= 0 || Current != Mode.Perch) return;
            // A confirmed penalty has already returned the body to its roof.
            // The visual settles before control returns, without shortening the lock.
            animator.CrossFadeInFixedTime(Dazed, .08f, 0, 0);
        }
    }
}
