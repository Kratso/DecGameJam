using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Keyboard and mouse for a paloma player.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PigeonMotor))]
    public sealed class PigeonControls : MonoBehaviour
    {
        public const string Help = "WASD  fly or walk\nSpace  take off and climb\nCtrl  descend and land\n" +
            "E  perch when close\nHold left click  aim, release to dive\nHold right click  zoom\nMiddle click or Q  mark in a match\nShift  run on the ground\nMouse  look around";

        const float AimDistance = 60;

        public ThirdPersonCamera View { get; set; }
        public IReadOnlyList<Transform> Perches { get; set; }
        public Transform ImpactMarker { get; set; }
        public Transform PerchInReach { get; private set; }
        PigeonMotor motor;
        PlazaAvatar online;
        Vector3 target;
        bool holdingAim;

        void Awake()
        {
            motor = GetComponent<PigeonMotor>();
            online = GetComponent<PlazaAvatar>();
        }

        void OnDisable()
        {
            if (online) online.StopInput();
            else motor.Move(Vector3.zero, 0, false);
            motor.StopAiming();
            holdingAim = false;
            if (View) View.Zoomed = false;
            PerchInReach = null;
            if (ImpactMarker)
                ImpactMarker.gameObject.SetActive(false);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (online) online.ActRpc(PlazaAvatar.Action.Jump, default);
                else motor.TakeOff();
            }
            View.Zoomed = Input.GetMouseButton(1);
            // Also during a roof penalty. Watching is all that is left then.
            if (online && (Input.GetMouseButtonDown(2) || Input.GetKeyDown(KeyCode.Q)))
                online.Mark(new Ray(View.transform.position, View.transform.forward));
            float climb = (Input.GetKey(KeyCode.Space) ? 1 : 0) - (Input.GetKey(KeyCode.LeftControl) ? 1 : 0);
            var direction = View.ToWorld(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            bool run = Input.GetKey(KeyCode.LeftShift);

            PerchInReach = online ? online.NearestPerch() : NearestPerch(motor, Perches);
            if (PerchInReach && Input.GetKeyDown(KeyCode.E))
            {
                if (online) online.ActRpc(PlazaAvatar.Action.Perch, default);
                else motor.TryPerch(PerchInReach);
            }

            // Releasing a menu button must never issue a dive.
            if (Input.GetMouseButtonDown(0))
                holdingAim = true;
            bool aim = holdingAim && Input.GetMouseButton(0);
            bool hit = false;
            if (aim)
            {
                target = AimPoint();
                hit = motor.Aim(target, out var point);
                if (hit)
                    ImpactMarker.position = point + Vector3.up * 0.03f;
            }
            else if (holdingAim && Input.GetMouseButtonUp(0))
            {
                if (online)
                {
                    online.ActRpc(PlazaAvatar.Action.Dive, target);
                    motor.StopAiming();
                }
                else motor.ReleaseDive();
            }
            holdingAim = aim;
            if (online) online.Drive(direction, climb, run, aim, target);
            else
            {
                motor.Move(direction, climb, run);
#if UNITY_EDITOR || DEBUG
                motor.Gesture(SoloGestures.Pressed());
#endif
            }
            ImpactMarker.gameObject.SetActive(hit);
        }

        Vector3 AimPoint()
        {
            // Start level with the paloma so its own collider and anything behind it never count.
            var eye = View.transform;
            var origin = eye.position + eye.forward * (Vector3.Distance(eye.position, View.Pivot) + 0.5f);
            return Physics.Raycast(origin, eye.forward, out var hit, AimDistance)
                ? hit.point
                : origin + eye.forward * AimDistance;
        }

        internal static Transform NearestPerch(PigeonMotor motor, IReadOnlyList<Transform> perches,
            PlazaSession session = null)
        {
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (var perch in perches)
            {
                float distance = (perch.position - motor.transform.position).sqrMagnitude;
                if (distance < bestDistance && motor.CanReach(perch) && (!session || session.IsFree(perch)))
                {
                    best = perch;
                    bestDistance = distance;
                }
            }
            return best;
        }
    }
}
