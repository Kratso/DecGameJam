#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using HumanosVsPalomas.MarketMotion;

namespace HumanosVsPalomas
{
    // One seeking path for the editor and the development player. Normal play
    // uses the controller transitions and never calls Animator.Update by hand.
    internal sealed class MotionSample
    {
        readonly Animator animator;
        readonly Take take;
        readonly ErrandProps props;
        int burst = -1;
        static readonly float[] Toss = { 57, 144, 235.2f };

        internal MotionSample(Animator animator, Take take)
        {
            this.animator = animator;
            this.take = take;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            animator.Rebind();
            take.Prepare(animator);
            animator.SetBool("Airborne", take.state.Contains(".Flight.") && take.Name != "Land");
            if (!take.Avian)
            {
                animator.SetBool("Reading", take.Name == "ReadPaper");
                animator.SetBool("Waiting", take.Name == "Wait");
                animator.SetBool("Sitting", take.Name is "SitDown" or "Seated" or "Feed");
                props = new ErrandProps(animator);
            }
            else
            {
                animator.SetBool("Perched", take.Name == "Perch");
                animator.SetBool("Aiming", take.Name == "Aim");
            }
        }

        void Evaluate(float frame)
        {
            // A zero-duration seek alone can skip the IK pass.
            float step = Mathf.Min(.125f, Mathf.Max(0, frame));
            animator.Play(take.state, 0, Mathf.Clamp((frame - step) / take.frames, 0, .999999f));
            animator.Update(0);
            animator.Update(Mathf.Max(.000001f, step / 60f));
        }

        // Recreate the actual launch position when scrubbing a ballistic arc out of order.
        public void Seek(float frame, bool carry = false)
        {
            if (take.Name == "Feed")
            {
                int next = frame < Toss[0] ? -1 : frame < Toss[1] ? 0 : frame < Toss[2] ? 1 : 2;
                if (next != burst)
                {
                    Evaluate(0);
                    props.Pose(false);
                    if (next >= 0)
                    {
                        Evaluate(Toss[next] + .0002f);
                        props.Pose(false);
                    }
                    burst = next;
                }
            }
            Evaluate(frame);
            PoseObjects(carry);
        }

        public void PoseObjects(bool carry)
        {
            props?.Pose(carry);
        }
    }
}
#endif
