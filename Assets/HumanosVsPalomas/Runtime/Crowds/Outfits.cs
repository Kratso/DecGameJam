using HumanosVsPalomas.MarketMotion;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// The hat and jacket of each look and of its spare outfit, from the table in painted-cast.md.
    /// Equal pairs look alike on two different people.
    /// </summary>
    static class Outfits
    {
        const byte Straw = 1, GreenCap = 2, Sailor = 1, Blue = 2;
        internal static readonly (byte Hat, byte Jacket) Sail = (Straw, Sailor), SailCap = (GreenCap, Sailor),
            Track = (GreenCap, Blue), TrackStraw = (Straw, Blue);

        /// <summary>What a look wears. Outfits that nobody shares get a pair of their own.</summary>
        public static (byte Hat, byte Jacket) Of(string name, int look, bool spare)
        {
            if (spare)
                switch (name)
                {
                    case "Alba": case "Hugo": case "Iris": case "Nico": case "Violeta": return Track;
                    case "Bruno": case "Paco": return SailCap;
                    case "Dani": case "Ines": case "Leo": return Sail;
                    case "Lena": case "Rosa": return TrackStraw;
                }
            else if (name == "Alba")
                return Sail;
            byte own = (byte)(16 + 2 * look + (spare ? 1 : 0));
            return (own, own);
        }

        public static void Wear(GameObject actor, bool spare)
        {
            if (actor.TryGetComponent<MarketOutfit>(out var outfit))
                outfit.Confirm(spare);
        }
    }
}
