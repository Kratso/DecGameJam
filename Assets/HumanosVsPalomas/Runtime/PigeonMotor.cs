using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Walks, flies, perches and dives a paloma. A dive hits nothing yet, so each one counts as a miss.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController), typeof(Animator))]
    public sealed partial class PigeonMotor : MonoBehaviour
    {
        public enum Mode { Ground, Fly, Approach, Perch, Dive }

        // Foot speed of the Walk and Run clips in m/s.
        const float WalkClipSpeed = 0.21f, RunClipSpeed = 0.58f;
        // Seconds of the Dive clip before it leaves for PullUp.
        const float DiveClipTime = 0.85f;

        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int Airborne = Animator.StringToHash("Airborne");
        static readonly int FlightMode = Animator.StringToHash("FlightMode");
        static readonly int Perched = Animator.StringToHash("Perched");
        static readonly int Aiming = Animator.StringToHash("Aiming");
        static readonly int DiveState = Animator.StringToHash("Dive");
        static readonly int PullUpState = Animator.StringToHash("PullUp");

        [Header("Ground")]
        [SerializeField, Min(0)] float walkSpeed = 0.35f;
        [SerializeField, Min(0)] float runSpeed = 0.58f;

        [Header("Flight")]
        [SerializeField, Min(0)] float flySpeed = 9f;
        [SerializeField, Min(0)] float climbSpeed = 4f;
        [SerializeField, Min(0)] float descendSpeed = 5f;
        [SerializeField, Min(0)] float acceleration = 14f;
        [SerializeField, Min(0)] float turnSpeed = 220f;
        [Tooltip("Speed and radius of the slow circles flown without input.")]
        [SerializeField, Min(0)] float circleSpeed = 3f;
        [SerializeField, Min(0.1f)] float circleRadius = 2.5f;
        [Tooltip("Highest point in world space. Keeps the flight near the rooftops.")]
        [SerializeField] float ceiling = 13f;

        [Header("Perch and dive")]
        [SerializeField, Min(0)] float perchRange = 6f;
        [SerializeField, Min(0.1f)] float approachSpeed = 5f;
        [SerializeField, Min(0.1f)] float diveSpeed = 18f;
        [SerializeField, Min(0)] float diveRange = 40f;
        [Tooltip("Leap out (z) and up (y) from a perch before the straight part of a dive, to clear the roof edge.")]
        [SerializeField] Vector3 perchLeap = new Vector3(0, 0.5f, 1.8f);
        [SerializeField, Min(0)] float missRecovery = 3f;

        CharacterController body;
        Animator animator;
        Vector3 direction, velocity, diveDirection, leap;
        Transform perch;
        float climb, diveLeft, recoverUntil, yaw, roll;
        bool running, aiming, canHit, guided;
        Vector3 glide;

        public Mode Current { get; private set; } = Mode.Ground;
        public float RecoveryLeft => Mathf.Max(0, recoverUntil - Time.time);
        public bool CanAim => (Current == Mode.Fly || Current == Mode.Perch) && RecoveryLeft <= 0;

        Vector3 Center => transform.position + body.center;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            animator = GetComponent<Animator>();
            networkAnimator = GetComponent<Unity.Netcode.Components.NetworkAnimator>();
            yaw = transform.eulerAngles.y;
        }

        /// <summary>Sets the horizontal world direction and the climb, from -1 to 1, until the next call.</summary>
        public void Move(Vector3 worldDirection, float climbInput, bool run)
        {
            worldDirection.y = 0;
            direction = Vector3.ClampMagnitude(worldDirection, 1);
            climb = Mathf.Clamp(climbInput, -1, 1);
            running = run;
        }

        public void TakeOff()
        {
            if (Current != Mode.Ground && Current != Mode.Perch)
                return;
            StopAiming();
            perch = null;
            EnterFlight();
            velocity = Vector3.up * climbSpeed;
        }

        /// <summary>Settles at once, for spawning on a perch or a forced return in the middle of a dive.</summary>
        public void PerchAt(Transform target)
        {
            StopAiming();
            Move(Vector3.zero, 0, false);
            animator.speed = 1;
            guided = false;
            perch = target;
            body.enabled = false;
            transform.SetPositionAndRotation(target.position, target.rotation);
            Settle();
        }

        // A disabled replica still needs to trace the aiming ring and show
        // the perch and recovery prompts. Only the host moves the body.
        internal void ShowState(Mode mode, Transform target, float recovery, float animationSpeed)
        {
            Current = mode;
            perch = mode == Mode.Approach || mode == Mode.Perch ? target : null;
            recoverUntil = Time.time + recovery;
            animator.speed = animationSpeed;
        }

        internal Transform Perch => perch;

        /// <summary>Flies to a perch in reach. Returns false when it is too far away or blocked.</summary>
        public bool TryPerch(Transform target)
        {
            if (!CanReach(target))
                return false;
            StopAiming();
            Interrupt(Flying);
            perch = target;
            Current = Mode.Approach;
            body.enabled = false;
            return true;
        }

        public bool CanReach(Transform target) =>
            target && Current == Mode.Fly &&
            (target.position - transform.position).sqrMagnitude <= perchRange * perchRange &&
            !Sweep.Blocked(transform, Center, target.position + Vector3.up * 0.3f);

        /// <summary>Lines up a dive on a world point. Returns true with the first surface in the way.</summary>
        public bool Aim(Vector3 target, out Vector3 hitPoint)
        {
            hitPoint = default;
            canHit = false;
            if (!CanAim)
            {
                StopAiming();
                return false;
            }

            if (!aiming) Interrupt(Current == Mode.Perch ? Watching : Sighted);
            aiming = true;
            animator.SetBool(Aiming, true);
            // From a perch, the straight line starts past the edge of the roof.
            leap = Current == Mode.Perch ? perch.rotation * perchLeap : Vector3.zero;
            var start = Center + leap;
            var path = target - start;
            if (path.sqrMagnitude < 0.01f)
                return false;
            diveDirection = path.normalized;
            // The path must fall by about ten degrees and reach something solid.
            if (diveDirection.y > -0.17f || leap != Vector3.zero && Sweep.Blocked(transform, Center, start) ||
                !Sweep.Cast(transform, start, body.radius, diveDirection, diveRange, out var hit) ||
                hit.distance < 1)
                return false;
            canHit = true;
            diveLeft = hit.distance;
            hitPoint = hit.point;
            return true;
        }

        /// <summary>Lets go of the aim and dives straight at the last valid point, without steering.</summary>
        public void ReleaseDive()
        {
            bool dive = aiming && canHit && CanAim;
            StopAiming();
            if (!dive)
                return;

            perch = null;
            Current = Mode.Dive;
            body.enabled = true;
            var heading = new Vector3(diveDirection.x, 0, diveDirection.z);
            if (heading.sqrMagnitude > .0001f)
                yaw = Quaternion.LookRotation(heading).eulerAngles.y;
            animator.SetBool(Airborne, true);
            animator.SetBool(Perched, false);
            animator.CrossFadeInFixedTime(DiveState, 0.08f);
            // Stretch the clip over the whole fall.
            animator.speed = Mathf.Clamp(DiveClipTime * diveSpeed / Mathf.Max(leap.magnitude + diveLeft, 0.1f), 0.3f, 3f);
        }

        /// <summary>
        /// Starts the dive just aimed at for a scored round. The host's sweep supplies every position and the end,
        /// so what people see is what counts.
        /// </summary>
        internal void CommitDive()
        {
            ReleaseDive();
            if (Current != Mode.Dive)
                return;
            guided = true;
            glide = transform.position;
            body.enabled = false;
        }

        internal void Glide(Vector3 feet) => glide = feet;

        internal void EndDive(Vector3 feet, float recovery)
        {
            if (!guided)
                return;
            transform.position = feet;
            body.enabled = true;
            PullUp(recovery);
        }

        public void StopAiming()
        {
            if (!aiming)
                return;
            aiming = canHit = false;
            animator.SetBool(Aiming, false);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0)
                return;
            switch (Current)
            {
                case Mode.Ground: Walk(dt); break;
                case Mode.Fly: Fly(dt); break;
                case Mode.Approach: Approach(dt); break;
                case Mode.Perch: if (aiming) TurnTo(diveDirection, dt); break;
                case Mode.Dive: Dive(dt); break;
            }
            FinishAccents(dt);
            transform.rotation = Quaternion.Euler(0, yaw, roll);
        }

        void Walk(float dt)
        {
            roll = 0;
            velocity.y = body.isGrounded ? -1 : velocity.y + Physics.gravity.y * dt;
            if (direction.sqrMagnitude > .001f && accent != 0) Interrupt(Floor);
            var planar = direction * (running ? runSpeed : walkSpeed);
            velocity = new Vector3(planar.x, velocity.y, planar.z);
            body.Move(velocity * dt);
            if (direction.sqrMagnitude > 0.001f)
                TurnTo(direction, dt * 2);

            // Stepping off a ledge opens the wings.
            if (velocity.y < -2)
            {
                EnterFlight();
                return;
            }
            var covered = body.velocity;
            covered.y = 0;
            float speed = covered.magnitude;
            animator.SetFloat(Speed, speed < WalkClipSpeed
                ? speed / WalkClipSpeed
                : 1 + Mathf.InverseLerp(WalkClipSpeed, RunClipSpeed, speed), 0.08f, dt);
        }

        void Fly(float dt)
        {
            bool steering = direction.sqrMagnitude > 0.001f;
            float turned = 0;
            Vector3 target;
            if (aiming)
            {
                target = Vector3.zero;
                turned = TurnTo(diveDirection, dt);
            }
            else if (steering)
            {
                target = direction * flySpeed;
                turned = TurnTo(direction, dt);
            }
            else if (climb != 0)
                target = Vector3.zero;
            else
            {
                turned = circleSpeed / circleRadius * Mathf.Rad2Deg * dt;
                yaw += turned;
                target = Quaternion.Euler(0, yaw, 0) * Vector3.forward * circleSpeed;
            }
            if (!aiming)
                target.y = climb > 0 ? climb * climbSpeed : climb * descendSpeed;

            velocity = Vector3.MoveTowards(velocity, target, acceleration * dt);
            float room = ceiling - transform.position.y;
            // CharacterController can gain a fraction of a millimetre per level move.
            // Above the ceiling this turns into a gentle descent instead of adding up.
            velocity.y = Mathf.Min(velocity.y, Mathf.Max(-descendSpeed, room * 3));
            var flags = body.Move(velocity * dt);

            roll = Mathf.Lerp(roll, Mathf.Clamp(-turned / dt * 0.2f, -30, 30), 1 - Mathf.Exp(-8 * dt));
            Bank(steering, turned, dt);
            // 0 flaps, 1 glides and 2 hovers.
            float wings = steering ? (climb < 0 ? 1 : 0) : climb > 0 ? 2 : 1;
            animator.SetFloat(FlightMode, wings, 0.15f, dt);

            if ((flags & CollisionFlags.Below) != 0 && climb <= 0 && velocity.y <= 0 && !aiming)
                Land();
        }

        void Approach(float dt)
        {
            var to = perch.position - transform.position;
            transform.position = Vector3.MoveTowards(transform.position, perch.position,
                Mathf.Min(approachSpeed, 1 + to.magnitude * 3) * dt);
            roll = Mathf.MoveTowards(roll, 0, 90 * dt);
            TurnTo(perch.forward, dt);
            animator.SetFloat(FlightMode, 2, 0.1f, dt);
            if (to.sqrMagnitude < 0.0004f)
                Settle();
        }

        void Dive(float dt)
        {
            roll = 0;
            if (guided)
            {
                // The sweep moves 30 times a second. Catch up smoothly in between.
                transform.position = Vector3.MoveTowards(transform.position, glide, diveSpeed * 1.1f * dt);
                return;
            }
            if (leap != Vector3.zero)
            {
                var hop = Vector3.ClampMagnitude(leap, diveSpeed * dt);
                leap -= hop;
                body.Move(hop);
                return;
            }
            float step = Mathf.Min(diveSpeed * dt, diveLeft);
            diveLeft -= step;
            var flags = body.Move(diveDirection * step);
            if (diveLeft > 0 && flags == CollisionFlags.None)
                return;
            PullUp(missRecovery);
        }

        void PullUp(float recovery)
        {
            guided = false;
            animator.speed = 1;
            animator.CrossFadeInFixedTime(PullUpState, 0.08f);
            Current = Mode.Fly;
            Recover(recovery);
            velocity = new Vector3(diveDirection.x, 0, diveDirection.z) * flySpeed * 0.5f + Vector3.up * climbSpeed;
        }

        void EnterFlight()
        {
            Interrupt(TakingOff);
            Current = Mode.Fly;
            body.enabled = true;
            animator.SetFloat(FlightMode, 0);
            animator.SetFloat(Speed, 0);
            animator.SetBool(Airborne, true);
            animator.SetBool(Perched, false);
        }

        void Land()
        {
            Interrupt(Landing);
            Current = Mode.Ground;
            velocity = Vector3.zero;
            animator.SetBool(Airborne, false);
        }

        void Settle()
        {
            Interrupt(Watching);
            Current = Mode.Perch;
            velocity = Vector3.zero;
            roll = 0;
            yaw = perch.eulerAngles.y;
            animator.SetFloat(Speed, 0);
            animator.SetBool(Airborne, false);
            animator.SetBool(Perched, true);
        }

        float TurnTo(Vector3 facing, float dt)
        {
            facing.y = 0;
            if (facing.sqrMagnitude < 0.0001f)
                return 0;
            float before = yaw;
            yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(facing).eulerAngles.y, turnSpeed * dt);
            return Mathf.DeltaAngle(before, yaw);
        }
    }
}
