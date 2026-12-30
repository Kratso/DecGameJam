using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>A clothes rack under one of the moving awnings.</summary>
    sealed class Rack
    {
        // Metres from the approach within which a player can ask for the rack.
        public const float Reach = 1.2f;

        public readonly Vector3 Spot, Face;
        public readonly MarketAwning Awning;
        public int Stall => Awning.Stall;
        /// <summary>The rack's place in a player's private record of used racks.</summary>
        public int Bit => 1 << Stall / 2;

        public Rack(Transform approach, MarketAwning awning)
        {
            Spot = new Vector3(approach.position.x, 0, approach.position.z);
            Face = new Vector3(approach.forward.x, 0, approach.forward.z).normalized;
            Awning = awning;
        }
    }
}
