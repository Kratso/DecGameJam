using System;
using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    // Review graph only. The G1 shorts are about 49 mm deeper than a turned wooden thigh.
    // Always use the actual leg mesh, which stays with the wearer when a hat changes.
    public sealed class SeatContact : StateMachineBehaviour
    {
        float offset;
        Transform hips;

        public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            offset = 0;
            var lods = animator.GetComponentInChildren<LODGroup>(true);
            if (!lods)
            {
                // The old costume has a deeper hip. Keep its silhouette off the bevel.
                offset = -.0277f;
                return;
            }
            foreach (var renderer in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string mesh = renderer.name;
                if (!mesh.EndsWith("_Near", StringComparison.Ordinal)) continue;
                bool shorts = mesh.StartsWith("Alba", StringComparison.Ordinal) ||
                              mesh.StartsWith("Leo", StringComparison.Ordinal) ||
                              mesh.StartsWith("Violeta", StringComparison.Ordinal);
                if (!shorts) offset = .049f;
                break;
            }
        }

        public override void OnStateIK(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
        {
            if (offset == 0 || !hips ||
                stateInfo.fullPathHash != animator.GetCurrentAnimatorStateInfo(layerIndex).fullPathHash) return;
            float depth = -animator.transform.InverseTransformPoint(hips.position).z;
            float supported = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.21f, .34f, depth));
            float extra = 0;
            if (offset < 0 && (stateInfo.IsName("Base Layer.Bench.SitDown") ||
                               stateInfo.IsName("Base Layer.Bench.StandUp")))
            {
                // Allow the original longer shoes past the seat lip and the spring at contact.
                float f = stateInfo.normalizedTime;
                if (stateInfo.IsName("Base Layer.Bench.StandUp")) f = 1 - f;
                float recoil = Mathf.Abs(f * 66 - 49);
                extra = Mathf.SmoothStep(0, .010f, 1 - recoil / 9);
                float clear = Mathf.SmoothStep(0, .004f, 1 - Mathf.Abs(f * 66 - 18) / 11);
                animator.bodyPosition += animator.transform.forward * clear;
            }
            animator.bodyPosition -= Vector3.up * ((offset - extra) * supported);
        }
    }
}
