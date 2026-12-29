using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    /// <summary>
    /// Optional visual pass for the review rig. Call immediately after ErrandProps.Pose.
    /// Uses the live paper and envelope, with the original driver owning visibility, time and awards.
    /// </summary>
    public sealed class PaperGrip
    {
        static readonly int Purchase = Animator.StringToHash("BuyPaper");
        static readonly int Post = Animator.StringToHash("PostLetter");
        static readonly int Read = Animator.StringToHash("ReadPaper");
        const float Knob = .038f;
        const float Radius = .073f; // Five millimetres of purchase on a 78 mm ball.
        readonly Animator animator;
        readonly Transform root, left, right, foreL, foreR;
        Transform open, folded, letter;

        public PaperGrip(Animator actor)
        {
            animator = actor;
            root = actor.transform;
            left = actor.GetBoneTransform(HumanBodyBones.LeftHand);
            right = actor.GetBoneTransform(HumanBodyBones.RightHand);
            foreL = actor.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            foreR = actor.GetBoneTransform(HumanBodyBones.RightLowerArm);
        }

        static Vector3 Centre(Transform hand, Transform elbow) =>
            hand.position + (hand.position - elbow.position).normalized * Knob;

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        public bool LiftingToRead => animator.IsInTransition(0) &&
            animator.GetNextAnimatorStateInfo(0).shortNameHash == Read;

        // Follow the left hand through the actual transition instead of relying on
        // a timer. Only the flexible sheet changes width. Both source meshes are
        // restored to their authored scale before another use.
        void Unfold(Transform sheet, bool fromFolded, float progress)
        {
            Vector3 l = Centre(left, foreL), r = Centre(right, foreR);
            float raise = Ease(.04f, .66f, progress);
            float unfold = Ease(.46f, .99f, progress);
            float half = Mathf.Lerp(.134f, .2655f, unfold);
            float height = Mathf.Lerp(.241f, .365f, unfold);
            var align = Quaternion.FromToRotation(root.right, (r - l).normalized);
            var plane = align * root.rotation * Quaternion.Euler(24, 0, 0);
            var trail = root.rotation * Quaternion.Euler(0, 90, 20) * Quaternion.Euler(0, 180, 0);
            var rotation = Quaternion.Slerp(trail, plane, raise);
            var edge = new Vector3(half + Mathf.Lerp(.0512f, Radius, raise),
                Mathf.Lerp(-.0575f, .041f, raise), Mathf.Lerp(.052f, .054f, raise));
            var origin = l + rotation * edge;
            var centre = (l + r) * .5f + plane * new Vector3(0, .041f, .054f);
            var position = Vector3.Lerp(origin, centre, unfold);
            if (fromFolded)
            {
                sheet.localScale = new Vector3(half / .134f, height / .241f, 1);
                rotation *= Quaternion.Euler(0, 180, 0);
            }
            else
                sheet.localScale = new Vector3(half / .2655f, height / .365f, 1);
            sheet.SetPositionAndRotation(position, rotation);
        }

        public void Fit(bool carry)
        {
            var state = animator.GetCurrentAnimatorStateInfo(0);
            int hash = state.shortNameHash;
            float t = state.normalizedTime;
            if (hash == Read)
            {
                if (!open) open = root.Find("OpenPaper(Clone)");
                if (!open || !open.gameObject.activeSelf) return;
                float amount = animator.IsInTransition(0) ?
                    1 - animator.GetAnimatorTransitionInfo(0).normalizedTime : 1;
                Unfold(open, false, amount);
                return;
            }
            if (hash == Purchase || carry)
            {
                if (!folded) folded = root.Find("FoldedPaper(Clone)");
                if (folded && folded.gameObject.activeSelf)
                {
                    if (LiftingToRead)
                        Unfold(folded, true, animator.GetAnimatorTransitionInfo(0).normalizedTime);
                    else
                    {
                        folded.localScale = Vector3.one;
                        Collect(hash == Purchase ? t : 1);
                    }
                }
            }
            if (hash != Post) return;
            if (!letter) letter = root.Find("StampedLetter(Clone)");
            if (!letter || !letter.gameObject.activeSelf) return;
            var hand = Centre(right, foreR);
            float guide = Ease(.29f, .56f, t);
            var slot = root.TransformPoint(.02f, 1.475f, .83f);
            float vertical = Mathf.Clamp(Vector3.Dot(hand - slot, root.up), -.070f, -.005f);
            float normal = Mathf.Lerp(.018f, vertical, guide);
            float edge = Mathf.Sqrt(Radius * Radius - normal * normal);
            float along = .6f * guide;
            var offset = new Vector3(-.133f - Mathf.Sqrt(1 - along * along) * edge,
                .061f + .0215f * guide + along * edge, normal);
            var held = hand + letter.rotation * offset;
            letter.position = Vector3.Lerp(held, slot, Ease(.56f, .75f, t));
        }

        void Collect(float t)
        {
            // Slide along the near edge, round the corner, then hold the long edge for carrying.
            float turn = Ease(.53f, .92f, t);
            float across = Ease(.53f, .68f, t);
            float corner = Ease(.68f, .78f, t) * (Mathf.PI * .5f);
            float drop = Ease(.78f, .96f, t);
            float normal = .040f - .042f * Ease(.44f, .52f, t) - .050f * turn;
            float edge = Mathf.Sqrt(Radius * Radius - normal * normal);
            // The two stacks leave a 300 mm slot centred on the counter. Let the
            // outside corner clear them before turning the 268 mm paper to the left.
            float cornerHold = .13f * (1 - Ease(.53f, .69f, t));
            var offset = new Vector3(cornerHold - .134f * across - edge * Mathf.Sin(corner),
                .1205f + edge * Mathf.Cos(corner) - .178f * drop, normal);
            var counter = root.TransformPoint(0, 1.069f, .766f);
            var held = Centre(left, foreL) + folded.rotation * offset;
            folded.position = Vector3.Lerp(counter, held, Ease(.41f, .52f, t));
        }
    }
}
