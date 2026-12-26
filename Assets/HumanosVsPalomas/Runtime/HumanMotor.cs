using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Walks a human around the map. Players and neighbours share it so they move alike.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController), typeof(Animator))]
    public sealed class HumanMotor : MonoBehaviour
    {
        static readonly int JumpTrigger = Animator.StringToHash("Jump");
        static readonly int Ground = Animator.StringToHash("Ground");

        [SerializeField, Min(0)] float walkSpeed = 1.4f;
        [SerializeField, Min(0)] float runSpeed = 2.85f;
        [SerializeField, Min(0)] float acceleration = 9f;
        [SerializeField, Min(0)] float turnSpeed = 600f;

        CharacterController body;
        Animator animator;
        Vector3 direction, velocity;
        bool running;
        float fall;
        Transform worn;

        void Awake()
        {
            body = GetComponent<CharacterController>();
            animator = GetComponent<Animator>();
        }

        /// <summary>Sets the horizontal world direction to walk in until the next call. Zero stops.</summary>
        public void Move(Vector3 worldDirection, bool run)
        {
            worldDirection.y = 0;
            direction = Vector3.ClampMagnitude(worldDirection, 1);
            running = run;
        }

        /// <summary>Moves and animates a separate visible body. This object keeps only the collider.</summary>
        internal void Wear(Animator visible)
        {
            animator = visible;
            worn = visible.transform;
        }

        /// <summary>Continues from a spot and a walking pace after somebody else moved the body.</summary>
        internal void Resume(Vector3 position, Quaternion rotation, Vector3 pace)
        {
            transform.SetPositionAndRotation(position, rotation);
            direction = Vector3.zero;
            velocity = pace;
            fall = 0;
        }

        /// <summary>Plays the jump in place. The clip lifts the body, so the collider stays on the ground.</summary>
        public void Jump()
        {
            if (body.isGrounded && !animator.IsInTransition(0) &&
                animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Ground)
            {
                if (TryGetComponent<Unity.Netcode.Components.NetworkAnimator>(out var sync) && sync.IsSpawned)
                    sync.SetTrigger(JumpTrigger);
                else
                    animator.SetTrigger(JumpTrigger);
            }
        }

        void Update()
        {
            if (!worn)
                Step(Time.deltaTime);
        }

        // A worn body moves on the same host ticks as the other pedestrians.
        internal void Step(float dt)
        {
            if (dt <= 0 || !enabled)
                return;

            velocity = Vector3.MoveTowards(velocity, direction * (running ? runSpeed : walkSpeed), acceleration * dt);
            fall = body.isGrounded ? -2 : fall + Physics.gravity.y * dt;
            var before = transform.position;
            body.Move((velocity + Vector3.up * fall) * dt);

            if (direction.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), turnSpeed * dt);

            // CharacterController.velocity divides by frame time even on a network tick.
            PedestrianVisual.Stride(animator, (transform.position - before) / dt, dt);
            if (worn)
                worn.SetPositionAndRotation(PedestrianVisual.Ground(transform.position), transform.rotation);
        }
    }
}
