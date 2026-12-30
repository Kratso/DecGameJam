using UnityEngine;

namespace HumanosVsPalomas.MotionStudies
{
    // WalkPace preview only. Blending idle and walk interpolates rotations, so
    // even two supported poses can put the edge of a shoe below the pavement.
    public sealed class WalkContact : StateMachineBehaviour
    {
        static readonly int Speed = Animator.StringToHash("Speed");
        const float LastWalkThreshold = 1f + (1.60f - .93f) / (2.85f - .93f);

        // Cross sections of the two rigid shoe lasts, in foot-bone space.
        // Match the flat ring in painted_cast/people.py and the original boots.
        static readonly Vector3[] Painted = Profile(new(.047544f, .140744f, -.052300f),
            .150f, .079f, .72f, .58f, 16);
        static readonly Vector3[] Original = Profile(new(.042573f, .148881f, -.046820f),
            .173f, .098f, .82f, 0, 20);

        static Vector3[] Profile(Vector3 center, float length, float width, float power, float flare, int count)
        {
            static float Round(float x, float p) => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), p);
            var forward = new Vector3(-.45249f, .73994f, .49773f);
            var across = new Vector3(-.73995f, 0f, -.67267f);
            var points = new Vector3[count];
            for (int i = 0; i < count; ++i)
            {
                float angle = 2 * Mathf.PI * i / count;
                float z = length * Round(Mathf.Cos(angle), power);
                float x = width * Round(Mathf.Sin(angle), power) * (1 + z * flare);
                points[i] = center + forward * z + across * x;
            }
            return points;
        }

        Transform left, right;
        Vector3[] sole;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (!animator.isHuman) return;
            left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            // Only the painted review prefabs have a LOD group.
            sole = animator.GetComponentInChildren<LODGroup>(true) ? Painted : Original;
        }

        float Lowest(Transform foot)
        {
            var matrix = foot.localToWorldMatrix;
            float y = float.MaxValue;
            foreach (var point in sole)
                y = Mathf.Min(y, matrix.MultiplyPoint3x4(point).y);
            return y;
        }

        public override void OnStateIK(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (!animator.isHuman || animator.GetFloat(Speed) > LastWalkThreshold) return;
            if (!left || !right) return;
            // Flat plaza, with the motor's anchor at ground height. Move the
            // visual body only. Never pull a lifted foot down or move the root.
            float depth = animator.transform.position.y - Mathf.Min(Lowest(left), Lowest(right));
            if (depth > 0) animator.bodyPosition += Vector3.up * Mathf.Min(.04f, depth);
        }
    }
}
