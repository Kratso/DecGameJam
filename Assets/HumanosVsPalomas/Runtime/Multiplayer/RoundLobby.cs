using System;
using System.Collections.Generic;

namespace HumanosVsPalomas
{
    /// <summary>Host draw rules: who is ready, how the roles are shuffled and how many mistakes are allowed.</summary>
    internal sealed class RoundLobby
    {
        public enum Limit { StartingHumans, Fixed, Unlimited }
        public enum Block { None, Locked, Teams, NotReady }

        readonly List<ulong> members = new();
        readonly HashSet<ulong> ready = new();
        int pigeons = 1, fixedLimit;
        Limit mode;
        ushort lastRound;

        public MatchRound Current { get; private set; }
        public int Count => members.Count;
        public bool Ready(ulong id) => ready.Contains(id);

        public Block DrawBlock => Current != null ? Block.Locked :
            !PlazaRoom.ValidTeams(Count, pigeons) ? Block.Teams :
            ready.Count != Count ? Block.NotReady : Block.None;

        public bool Join(ulong id)
        {
            if (Current != null || Count >= PlazaSession.Capacity || members.Contains(id))
                return false;
            members.Add(id);
            ready.Clear();
            return true;
        }

        public bool Leave(ulong id)
        {
            if (!members.Remove(id))
                return false;
            ready.Clear();
            Current?.Abort(MatchRound.Stop.Departure);
            return true;
        }

        public bool Configure(int birds, Limit limit = Limit.StartingHumans, int maximum = 0)
        {
            // A roster can still be filling. Validate the actual split again at draw.
            if (Current != null || birds < 1 || birds >= PlazaSession.Capacity ||
                !Enum.IsDefined(typeof(Limit), limit) || (limit == Limit.Fixed ? maximum < 1 : maximum != 0))
                return false;
            if (birds != pigeons || limit != mode || maximum != fixedLimit)
                ready.Clear();
            pigeons = birds;
            mode = limit;
            fixedLimit = maximum;
            return true;
        }

        public bool SetReady(ulong id, bool value)
        {
            if (Current != null || !members.Contains(id))
                return false;
            if (value) ready.Add(id);
            else ready.Remove(id);
            return true;
        }

        public bool Draw(long tick, Random random)
        {
            if (DrawBlock != Block.None || tick < 0 || random == null)
                return false;
            var order = members.ToArray();
            for (int i = order.Length - 1; i > 0; --i)
            {
                int j = random.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            int? limit = mode == Limit.Unlimited ? null :
                mode == Limit.Fixed ? fixedLimit : Count - pigeons;
            if (++lastRound == 0) ++lastRound;
            Current = new MatchRound(lastRound, tick, order, pigeons, limit);
            ready.Clear();
            return true;
        }

        public void ReturnToLobby()
        {
            Current?.Abort(MatchRound.Stop.Cancelled);
            Current = null;
        }
    }
}
