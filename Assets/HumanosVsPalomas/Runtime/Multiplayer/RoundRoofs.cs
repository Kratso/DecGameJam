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

        bool Active(ushort id, ulong bird, out PigeonMotor motor)
        {
            motor = null;
            return id == round.Id && round.CanMove(bird) && birds.TryGetValue(bird, out motor) && motor;
        }

        /// <summary>Hands over this bird's direction. A menu, dive or roof penalty clears any held one.</summary>
        public bool Steer(ushort id, ulong bird, Vector3 direction, float climb, bool run)
        {
            if (Active(id, bird, out var motor))
            {
                motor.Move(direction, climb, run);
                return true;
            }
            if (id == round.Id && birds.TryGetValue(bird, out motor) && motor)
                motor.Move(Vector3.zero, 0, false);
            return false;
        }

        /// <summary>Lines up a dive once the host clock allows this bird's next attack.</summary>
        public bool Aim(ushort id, ulong bird, Vector3 target, out Vector3 point)
        {
            point = default;
            if (Active(id, bird, out var motor) && round.Now >= round.ForOwner(bird).AttackAt)
                return motor.Aim(target, out point);
            if (id == round.Id && birds.TryGetValue(bird, out motor) && motor)
                motor.StopAiming();
            return false;
        }

        /// <summary>The perch E would take: the nearest free one in reach and in sight, or null.</summary>
        public int? Offer(ushort id, ulong bird)
        {
            if (!Active(id, bird, out var motor) || motor.Current != PigeonMotor.Mode.Fly) return null;
            int? best = null;
            float nearest = float.PositiveInfinity;
            for (int slot = 0; slot < slots.Count; ++slot)
            {
                float distance = (slots[slot].position - motor.transform.position).sqrMagnitude;
                if (distance >= nearest || !Free(slot) || !motor.CanReach(slots[slot])) continue;
                best = slot;
                nearest = distance;
            }
            return best;
        }

        // An approach and a penalty return hold their slots in the round too.
        bool Free(int slot)
        {
            foreach (ulong bird in birds.Keys)
                if (round.PerchOf(bird) == slot) return false;
            return true;
        }

        public bool Approach(ushort id, ulong bird) =>
            Offer(id, bird) is int slot && Approach(id, bird, slot);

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
