using System.Collections.Generic;

namespace HumanosVsPalomas
{
    // A connection number is never an account. Retain the last lobby's
    // account choices in memory while this player reconnects to it.
    internal sealed class VoiceMutes
    {
        readonly HashSet<ulong> accounts = new();
        readonly HashSet<ulong> connections = new();
        ulong lobby;

        public void Join(ulong lobbyId)
        {
            if (lobbyId == 0 || lobbyId != lobby) accounts.Clear();
            connections.Clear();
            lobby = lobbyId;
        }

        public void Disconnect()
        {
            connections.Clear();
            if (lobby == 0) accounts.Clear();
        }

        public bool Contains(Member member) => member.SteamId != 0
            ? accounts.Contains(member.SteamId) : connections.Contains(member.ClientId);

        public bool Toggle(Member member)
        {
            var set = member.SteamId != 0 ? accounts : connections;
            ulong key = member.SteamId != 0 ? member.SteamId : member.ClientId;
            if (set.Add(key)) return true;
            set.Remove(key);
            return false;
        }
    }
}
