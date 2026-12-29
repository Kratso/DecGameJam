using UnityEngine;

namespace HumanosVsPalomas
{
    // Measure the visible walker, including guests and AI, never its hidden network seat.
    internal sealed class MarketStride : MonoBehaviour
    {
        Animator animator;
        Vector3 previous;
        float distance;
        int last = -1;

        void Awake() => animator = GetComponent<Animator>();

        void OnEnable()
        {
            previous = transform.position;
            distance = .3f;
        }

        void LateUpdate()
        {
            var position = transform.position;
            var delta = position - previous;
            previous = position;
            delta.y = 0;
            float travel = delta.magnitude;
            if (travel < .001f || travel > .8f || !MarketAudio.Instance ||
                !animator.isInitialized || animator.GetCurrentAnimatorStateInfo(0).fullPathHash != Walker.GroundPath)
                return;

            bool running = travel > 2.1f * Time.deltaTime;
            float stride = running ? .92f : .65f;
            distance += travel;
            if (distance < stride) return;
            distance -= stride;
            last = MarketAudio.Instance.Step(position, running, last);
        }
    }
}
