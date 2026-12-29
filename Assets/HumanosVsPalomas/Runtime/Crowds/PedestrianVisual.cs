using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>The visible body has no knowledge of the driver, its inputs or its owner.</summary>
    internal static class PedestrianVisual
    {
        static readonly int Speed = Animator.StringToHash("Speed");
        const float Walk = .93f, Run = 2.85f;

        public static Animator Create(GameObject look, Vector3 position, Quaternion rotation, Transform parent)
        {
            var actor = Object.Instantiate(look, Ground(position), rotation, parent);
            actor.layer = 2; // The camera passes through every pedestrian.
            var animator = actor.GetComponent<Animator>();
            if (MarketAudio.Instance)
                actor.AddComponent<MarketStride>();
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return animator;
        }

        // Stand on the pavement, independent of controller skin or network height.
        public static Vector3 Ground(Vector3 position)
        {
            position.y = 0;
            position.y = PlazaPaths.Height(position);
            return position;
        }

        // Ground's three blend points are idle, walk and run. Use the horizontal
        // distance actually travelled, so pushing against a wall returns to idle.
        public static void Stride(Animator animator, Vector3 velocity, float dt)
        {
            velocity.y = 0;
            float speed = velocity.magnitude;
            float blend = speed < Walk ? speed / Walk : 1 + Mathf.InverseLerp(Walk, Run, speed);
            animator.SetFloat(Speed, blend, .08f, dt);
        }
    }
}
