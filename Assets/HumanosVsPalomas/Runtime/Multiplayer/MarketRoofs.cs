using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>The six moving awnings of a market, in stall order, and their few bytes in each motion packet.</summary>
    internal sealed class MarketRoofs
    {
        public const int Bytes = 5;
        const byte Nobody = 15;
        readonly MarketAwning[] rigs;

        MarketRoofs(MarketAwning[] rigs) => this.rigs = rigs;

        public BoxCollider[][] Panels => rigs.Select(rig => rig.Panels).ToArray();
        public bool Covered(int stall) => rigs[stall].Covered;

        /// <summary>Null on a map without the complete set. Its canvas never moves.</summary>
        public static MarketRoofs In(MarketLayout layout)
        {
            var found = layout.GetComponentsInChildren<MarketAwning>().OrderBy(rig => rig.Stall).ToArray();
            return found.Select(rig => rig.Stall).SequenceEqual(Enumerable.Range(0, RoundAwnings.Count))
                ? new MarketRoofs(found) : null;
        }

        /// <summary>Moves the cloth and what blocks sight, dives and bodies together.</summary>
        public void Show(RoundAwnings.Frame frame, double hostTick)
        {
            foreach (var rig in rigs)
                rig.Apply(frame, hostTick);
        }

        /// <summary>All six stay out between matches, as in the scene.</summary>
        public void Rest() => Show(new RoundAwnings.Frame(0, 0, (1 << RoundAwnings.Count) - 1, -1, -1, 0), 0);

        /// <summary>An empty mask means that this round has no moving awnings.</summary>
        public static void Write(FastBufferWriter writer, RoundAwnings.Frame frame, long now)
        {
            writer.WriteValueSafe(frame.Version);
            writer.WriteValueSafe(frame.Mask);
            writer.WriteValueSafe((byte)((frame.Retract < 0 ? Nobody : frame.Retract) |
                (frame.Extend < 0 ? Nobody : frame.Extend) << 4));
            writer.WriteValueSafe((short)Math.Clamp(frame.SwitchAt - now, short.MinValue, short.MaxValue));
        }

        /// <summary>The switch comes back on the clock of the packet's own tick.</summary>
        public static bool TryRead(FastBufferReader reader, ushort round, int tick, out RoundAwnings.Frame frame)
        {
            reader.ReadValueSafe(out byte version);
            reader.ReadValueSafe(out byte mask);
            reader.ReadValueSafe(out byte pair);
            reader.ReadValueSafe(out short left);
            int retract = pair & 15, extend = pair >> 4;
            bool still = retract == Nobody && extend == Nobody;
            frame = new RoundAwnings.Frame(round, version, mask, still ? -1 : retract, still ? -1 : extend, tick + left);
            int open = 0;
            for (int bits = mask; bits != 0; bits &= bits - 1) ++open;
            return open == 4 && mask < 1 << RoundAwnings.Count && still == (version == 0) &&
                (still || retract < RoundAwnings.Count && extend < RoundAwnings.Count && retract != extend);
        }
    }
}
