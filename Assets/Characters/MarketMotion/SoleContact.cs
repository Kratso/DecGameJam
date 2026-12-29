using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    // Blending idle and walk interpolates rotations, so
    // even two supported poses can put the edge of a shoe below the pavement.
    public sealed class SoleContact : StateMachineBehaviour
    {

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

        Transform left, right, hip, head;
        float packDepth, hairDepth;
        Vector3[] sole;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (!animator.isHuman) return;
            left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            hip = animator.GetBoneTransform(HumanBodyBones.Hips);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            packDepth = hairDepth = 0;
            // Held objects have LODs too. Only the group on the animator identifies a painted body.
            var group = animator.GetComponent<LODGroup>();
            sole = group ? Painted : Original;
            if (!group || !(stateInfo.IsName("Base Layer.Reactions.Down") ||
                            stateInfo.IsName("Base Layer.Reactions.Fall") ||
                            stateInfo.IsName("Base Layer.Reactions.GetUp"))) return;
            // Clearances of the back seam and hair at full recline, measured in metres.
            string name = group.GetLODs()[0].renderers[0].name;
            packDepth = name switch { "Ines_Near" => .010f, "Nico_Near" => .004f, _ => 0 };
            hairDepth = name switch { "Lena_Near" => .008f, "Rosa_Near" => .012f, _ => 0 };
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
            if (!animator.isHuman) return;
            if (!left || !right || !hip ||
                stateInfo.fullPathHash != animator.GetCurrentAnimatorStateInfo(layerIndex).fullPathHash) return;
            // Flat plaza, with the motor's anchor at ground height. Move the
            // visual body only. Never pull a lifted foot down or move the root.
            float depth = animator.transform.position.y - Mathf.Min(Lowest(left), Lowest(right));
            // The older costume has a deeper carved pelvis. Preserve the authored
            // rebound when it rotates onto its back, without affecting the G1 figures.
            if (sole == Original)
            {
                float height = hip.position.y - animator.transform.position.y;
                float roll = Mathf.InverseLerp(.275f, .14f, height);
                depth = Mathf.Max(depth, Mathf.SmoothStep(0, .038f, roll));
            }
            if (packDepth > 0)
                depth = Mathf.Max(depth, packDepth + .167f - animator.transform.InverseTransformPoint(hip.position).y);
            if (hairDepth > 0 && head)
                depth = Mathf.Max(depth, hairDepth + .210f - animator.transform.InverseTransformPoint(head.position).y);
            if (depth > 0) animator.bodyPosition += Vector3.up * Mathf.Min(.04f, depth);
        }
    }
}
