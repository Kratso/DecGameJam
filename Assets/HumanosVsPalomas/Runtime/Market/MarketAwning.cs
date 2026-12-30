using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// One double-pitch roof over three identical stall bays. The two Canvas boxes stay in the
    /// gameplay coordinate system. Only the cloth, hem, rollers and crank move. No local timer.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MarketAwning : MonoBehaviour
    {
        [SerializeField, Range(0, 5)] int stall;
        [SerializeField] BoxCollider[] panels;
        [SerializeField] Transform[] fabric;
        [SerializeField] Transform[] valances;
        [SerializeField] Transform[] rollers;
        [SerializeField] Transform crank;

        bool posed;
        Vector3 lastPose;

        void OnEnable() => posed = false;

        public int Stall => stall;
        public bool Covered => panels[0].enabled;
        internal BoxCollider[] Panels => panels;

        // Both wings reach the middle of the trading area on SwitchAt. The host frame
        // controls the two blockers together, including on a late join or a clock repair.
        internal void Apply(RoundAwnings.Frame frame, double hostTick)
        {
            bool covered = frame.Covers(stall);
            foreach (var panel in panels)
                if (panel.enabled != covered)
                    panel.enabled = covered;

            bool changing = stall == frame.Retract || stall == frame.Extend;
            bool warning = changing && frame.Warning;
            float seconds = (float)((hostTick - frame.SwitchAt) / MatchRound.Hz);
            float sign = stall == frame.Retract ? 1f : -1f;
            float length = covered ? 1 : 0;
            float shiver = 0, turns = 0;

            if (warning)
            {
                float remaining = Mathf.Clamp01((float)((frame.SwitchAt - hostTick) / RoundAwnings.Notice));
                float wind = Mathf.SmoothStep(0, 1, (1 - remaining) * 9);
                shiver = wind * Mathf.Sin(seconds * 19) * (1 - .41f * Mathf.Cos(seconds * 4));
                turns = sign * (5 * remaining + .025f * shiver);
            }

            // Precision at the tick edge matters even if the next frame arrives late.
            if (changing && Mathf.Abs(seconds) < .32f)
            {
                float sweep = Mathf.SmoothStep(0, 1, .5f + seconds / .64f);
                float desired = sign > 0 ? 1 - sweep : sweep;
                // The folded edge keeps 3.2% on the drum. Cross the panel centre (3.5 m)
                // on the cover tick, including that residual length.
                length = covered ? Mathf.Max(.50f, desired) : Mathf.Min(.475f, desired);
                turns += sign * 3 * (1 - sweep);
            }
            else if (changing && !frame.Warning && seconds >= .32f && seconds < .6f)
            {
                float stop = (seconds - .32f) / .28f;
                turns = sign * .041f * Mathf.Sin(2 * Mathf.PI * stop) * (1 - stop);
            }
            Pose(length, shiver, turns * 360);
        }

        // All measurements are in metres from the ridge. The roller takes up the folded fabric.
        void Pose(float length, float shiver, float degrees)
        {
            var current = new Vector3(length, shiver, degrees);
            if (posed && lastPose.Equals(current)) return;
            lastPose = current;
            posed = true;

            float reach = Mathf.Lerp(.032f, 1, length);
            float drop = 1.222f * reach + Mathf.Lerp(.012f, .041f, length) * shiver;
            for (int i = 0; i < fabric.Length; ++i)
            {
                fabric[i].localScale = new Vector3(1, Mathf.Max(.018f, drop / 1.222f), reach);
                var edge = valances[i];
                edge.localPosition = new Vector3(0, -drop, -6.966f * reach);
                edge.localRotation = Quaternion.Euler(8 * shiver + 57 * (1 - length), 0, 0);
            }
            float radius = Mathf.Lerp(1.82f, 1, length);
            var rotation = Quaternion.AngleAxis(degrees, Vector3.right);
            foreach (var roller in rollers)
            {
                roller.localScale = new Vector3(1, radius, radius);
                roller.localRotation = rotation;
            }
            crank.localRotation = rotation;
        }
    }
}
