using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Feet-level poses for spawning and interacting in a map scene. Forward faces the target.</summary>
    [DisallowMultipleComponent]
    public sealed class MarketLayout : MonoBehaviour
    {
        [Header("Starting positions")]
        [SerializeField] Transform[] humanStarts;
        [SerializeField] Transform[] pigeonPerches;

        [Header("Errand positions")]
        [SerializeField] Transform newsstand;
        [SerializeField] Transform mailbox;
        [SerializeField] Transform bench;
        [SerializeField] Transform shopWindow;

        public IReadOnlyList<Transform> HumanStarts => humanStarts;
        public IReadOnlyList<Transform> PigeonPerches => pigeonPerches;
        public Transform Newsstand => newsstand;
        public Transform Mailbox => mailbox;
        public Transform Bench => bench;
        public Transform ShopWindow => shopWindow;
    }
}
