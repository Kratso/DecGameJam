using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>One cast and population preset for all the plazas. See Resources/PlazaCrowd.</summary>
    public sealed class CrowdSettings : ScriptableObject
    {
        public GameObject[] neighbours;
        [Range(1, 11)] public int startingHumans = 4;
        [Tooltip("Leave at zero to roll a different crowd for every visit.")]
        public int seed;
        [Tooltip("Set a nonzero headcount for a fixed-size playtest, for example 66.")]
        [Range(0, 74)] public int fixedPopulation;
    }
}
