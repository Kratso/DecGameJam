using UnityEngine;

namespace HumanosVsPalomas
{
    // Observe the visible body only. The market walk and run plant opposite heels
    // at 0 and 1/2 of the cycle. Do not retrigger from a cue repair or a warp.
    internal sealed class MarketStride : MonoBehaviour
    {
        Animator animator;
        Vector3 previous;
        int previousBeat, last = -1;
        float lastAt, pace;
        bool tracking;

        void Awake() => animator = GetComponent<Animator>();

        void OnEnable()
        {
            previous = transform.position;
            tracking = false;
            lastAt = -1;
            pace = 0;
        }

        void LateUpdate()
        {
            var position = transform.position;
            var delta = position - previous;
            previous = position;
            delta.y = 0;
            float dt = Time.deltaTime;
            if (dt <= 0 || !MarketAudio.Instance || !animator.isInitialized) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            float travel = delta.magnitude;
            if (travel > .8f || state.fullPathHash != Walker.GroundPath || animator.IsInTransition(0))
            {
                tracking = false;
                pace = 0;
                return;
            }
            // An online host advances at 30 Hz even at 120 rendered frames per
            // second. Smooth the distance across the frames in between ticks.
            pace = Mathf.Lerp(pace, travel / dt, 1 - Mathf.Exp(-dt * 13));
            int beat = Mathf.FloorToInt(state.normalizedTime * 2);
            if (tracking && beat == previousBeat + 1 && pace > .28f && Time.time >= lastAt + .19f)
            {
                lastAt = Time.time;
                var side = (beat & 1) == 0 ? -.103f : .103f;
                last = MarketAudio.Instance.Step(position + transform.right * side, pace > 2.1f, last, transform);
            }
            tracking = true;
            previousBeat = beat;
        }
    }
}
