using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>Apply a draw's roof decisions to its host motors. No input or network listeners.</summary>
    internal sealed class RoundRoofs
    {
        readonly MatchRound round;
        readonly IReadOnlyList<Transform> slots;
        readonly IReadOnlyDictionary<ulong, PigeonMotor> birds;

        public RoundRoofs(MatchRound round, IReadOnlyList<Transform> slots,
            IReadOnlyDictionary<ulong, PigeonMotor> birds)
        {
            this.round = round;
            this.slots = slots;
            this.birds = birds;
            round.ImpactResolved += ReturnToRoof;
        }

        void ReturnToRoof(MatchRound.Impact impact)
        {
            ulong bird = impact.Dive.Bird;
            // A terminal mistake freezes the result without issuing another move.
            if (impact.Kind == MatchRound.Contact.Neighbour && round.PerchOf(bird) is int slot)
                birds[bird].PerchAt(slots[slot]);
        }

        public bool TakeOff(ushort id, ulong bird)
        {
            if (!birds.TryGetValue(bird, out var motor) || !motor || motor.Current != PigeonMotor.Mode.Perch ||
                !round.TakeOff(id, bird))
                return false;
            motor.TakeOff();
            return true;
        }

        public bool Approach(ushort id, ulong bird, int slot)
        {
            if (!birds.TryGetValue(bird, out var motor) || !motor || !round.ReservePerch(id, bird, slot))
                return false;
            if (motor.TryPerch(slots[slot])) return true;
            // A blocked or out-of-range approach must not strand a reservation.
            round.TakeOff(id, bird);
            return false;
        }
    }
}
