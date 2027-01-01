using System;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    // The host derives this pair from the connection, never from a guest's payload.
    internal struct Member : INetworkSerializable, IEquatable<Member>
    {
        public ulong ClientId, SteamId;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref SteamId);
        }

        public bool Equals(Member other) => ClientId == other.ClientId && SteamId == other.SteamId;
    }

    internal sealed class PlazaRoom : NetworkBehaviour
    {
        readonly NetworkVariable<byte> pigeons = new(1);
        readonly NetworkVariable<bool> playing = new();
        // Seats in roster order. Any change to the roster or rules clears all of them.
        readonly NetworkVariable<ushort> ready = new();
        // Zero follows the number of starting humans.
        readonly NetworkVariable<short> limit = new();
        readonly NetworkVariable<RoundState> state = new();
        readonly RoundLobby lobby = new();
        NetworkList<Member> members;
        PlazaSession session;

        public int Count => members.Count;
        public Member this[int index] => members[index];
        public int Pigeons => pigeons.Value;
        public bool Playing => playing.Value;
        public bool CanDraw => !Playing && ValidTeams(Count, Pigeons);
        public int Limit => limit.Value;
        public RoundState State => state.Value;
        /// <summary>People can act: a scored round is past its countdown, or this draw is not scored.</summary>
        public bool Running => !state.Value.Active || state.Value.Stage == MatchRound.Phase.Playing;
        public bool IsReady(int index) => (ready.Value & 1 << index) != 0;
        /// <summary>The host is ready by starting. Everybody else must have said so.</summary>
        public bool CanStart
        {
            get
            {
                if (!CanDraw) return false;
                for (int i = 0; i < Count; ++i)
                    if (members[i].ClientId != NetworkManager.ServerClientId && !IsReady(i)) return false;
                return true;
            }
        }
        /// <summary>The diagnostics choose the roles.</summary>
        internal System.Random Shuffle { get; set; }
        /// <summary>The diagnostics choose the errands.</summary>
        internal System.Random Cards { get; set; }
        public static bool ValidTeams(int players, int birds) =>
            players <= PlazaSession.Capacity && birds >= 1 && birds < players;

        void Awake() => members = new NetworkList<Member>();

        public override void OnNetworkSpawn()
        {
            session = NetworkManager.GetComponent<PlazaSession>();
            session.Room = this;
            if (!IsServer)
                return;
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
                Add(id);
            NetworkManager.OnClientConnectedCallback += Add;
            NetworkManager.OnClientDisconnectCallback += Remove;
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer)
            {
                NetworkManager.OnClientConnectedCallback -= Add;
                NetworkManager.OnClientDisconnectCallback -= Remove;
                lobby.ReturnToLobby();
            }
            if (session)
            {
                session.Live = null;
                session.Room = null;
            }
        }

        void Add(ulong id)
        {
            if (Playing || Count >= PlazaSession.Capacity)
            {
                NetworkManager.DisconnectClient(id, Playing ? PlazaSession.Started : PlazaSession.Full);
                return;
            }
            members.Add(new Member { ClientId = id, SteamId = session.SteamId(id) });
            lobby.Join(id);
            ShowReady();
        }

        void Remove(ulong id)
        {
            if (NetworkManager.ShutdownInProgress)
                return;
            for (int i = 0; i < Count; ++i)
            {
                if (members[i].ClientId != id)
                    continue;
                members.RemoveAt(i);
                lobby.Leave(id);
                ShowReady();
                // Nobody has to stay for the others to read a finished result.
                if (Playing && !(state.Value.Active && state.Value.Stage == MatchRound.Phase.Finished))
                    ReturnToLobby(MatchRound.Stop.Departure);
                return;
            }
        }

        public void SetPigeons(int number)
        {
            if (!IsServer || Playing || number < 1 || number >= PlazaSession.Capacity)
                return;
            pigeons.Value = (byte)number;
            Configure();
        }

        /// <summary>Mistakes the pigeons can share: a number, zero for one per human, or unlimited.</summary>
        public void SetLimit(int number)
        {
            if (!IsServer || Playing || number < RoundState.Unlimited || number > 99)
                return;
            limit.Value = (short)number;
            Configure();
        }

        void Configure()
        {
            lobby.Configure(Pigeons, Limit > 0 ? RoundLobby.Limit.Fixed :
                Limit == 0 ? RoundLobby.Limit.StartingHumans : RoundLobby.Limit.Unlimited, Mathf.Max(0, Limit));
            ShowReady();
        }

        void ShowReady()
        {
            int seats = 0;
            for (int i = 0; i < Count; ++i)
                if (lobby.Ready(members[i].ClientId)) seats |= 1 << i;
            ready.Value = (ushort)seats;
        }

        // The connection says who is ready, never the message.
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        internal void ReadyRpc(bool value, RpcParams from = default)
        {
            if (Playing || !lobby.SetReady(from.Receive.SenderClientId, value))
                return;
            ShowReady();
        }

        /// <summary>Starts a scored match once everybody is ready.</summary>
        public bool StartMatch()
        {
            if (!IsServer || !session.Crowd || !CanStart || !session.SetOpen(false))
                return false;
            lobby.SetReady(NetworkManager.ServerClientId, true);
            if (!lobby.Draw(NetworkManager.NetworkTickSystem.LocalTime.Tick, Shuffle ?? new System.Random()))
            {
                session.SetOpen(true);
                return false;
            }
            ShowReady();
            var match = lobby.Current;
            match.DealErrands(Cards ?? new System.Random());
            // The round already gave each bird a perch. The order of the humans means nothing.
            var order = new ulong[Count];
            int next = Pigeons;
            for (int i = 0; i < Count; ++i)
            {
                ulong id = members[i].ClientId;
                order[match.PerchOf(id) ?? next++] = id;
            }
            Deal(order, match);
            return true;
        }

        /// <summary>Copies the round to its players: the shared state to all, each result to its owner.</summary>
        internal void Report()
        {
            var live = session.Live;
            if (!IsServer || live == null)
                return;
            var now = live.Public(NetworkManager.ServerTime.Time);
            if (!now.Equals(state.Value))
                state.Value = now;
            foreach (var avatar in session.Avatars.Values)
                avatar.Report(new Score(live.Match.ForOwner(avatar.Player)));
        }

        /// <summary>Random roles without a clock or score, for maps without a crowd and the diagnostics.</summary>
        public void Draw()
        {
            if (!IsServer || !CanDraw || !session.SetOpen(false))
                return;
            var order = new ulong[Count];
            for (int i = 0; i < order.Length; ++i)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                order[i] = order[j];
                order[j] = members[i].ClientId;
            }
            Deal(order, null);
        }

        void Deal(ulong[] order, MatchRound match)
        {
            playing.Value = true;
            state.Value = match == null ? default : new RoundState { Active = true, Draw = match.Id };
            var humans = new System.Collections.Generic.List<PlazaAvatar>();
            var birds = new System.Collections.Generic.Dictionary<ulong, PigeonMotor>();
            var starts = session.Crowd ? session.Crowd.Starts(Count - Pigeons) : null;
            for (int i = 0; i < order.Length; ++i)
            {
                bool bird = i < Pigeons;
                int index = bird ? i : i - Pigeons;
                var pose = !bird && starts != null && index < starts.Count ? starts[index] :
                    SpawnPose(session.Layout, bird, index);
                var avatar = Instantiate(bird ? session.Pigeon : session.Human, pose.position, pose.rotation);
                if (bird)
                {
                    var motor = avatar.GetComponent<PigeonMotor>();
                    motor.PerchAt(session.Perches[index]);
                    birds.Add(order[i], motor);
                    avatar.NetworkObject.SpawnAsPlayerObject(order[i], true);
                    continue;
                }
                // NGO shows every player object to every client. An owned object stays between
                // the host and its player, so nobody else can learn which pedestrian it moves.
                ulong owner = order[i];
                avatar.NetworkObject.CheckObjectVisibility = id => id == NetworkManager.ServerClientId || id == owner;
                avatar.NetworkObject.SpawnWithOwnership(owner, true);
                humans.Add(avatar);
            }
            if (match != null)
            {
                session.Live = new LiveRound(match, session, birds);
                session.Voice.ForDraw(match, null);
            }
            if (session.Crowd)
                session.Street.OpenRound(session.Crowd, humans, match?.Id ?? 0);
        }

        // The roof starts, and a fallback for humans on a map without a crowd. Four starts in El mercado. Spread the next two groups out along
        // the street or roof edge while retaining each authored facing.
        internal static Pose SpawnPose(MarketLayout layout, bool bird, int index)
        {
            var starts = bird ? layout.PigeonPerches : layout.HumanStarts;
            var start = starts[index % starts.Count];
            int row = index / starts.Count;
            float offset = (row % 2 == 0 ? -1 : 1) * ((row + 1) / 2);
            var axis = Mathf.Abs(start.right.x) > Mathf.Abs(start.right.z) ? Vector3.right : Vector3.forward;
            // A perch can be only one metre from the end of its arcade.
            float spacing = bird ? .65f : 1f;
            return new Pose(start.position + axis * (offset * spacing), start.rotation);
        }

        public void ReturnToLobby(MatchRound.Stop reason = MatchRound.Stop.Cancelled)
        {
            if (!IsServer || !Playing)
                return;
            var match = lobby.Current;
            // This also ends its dives, voice and roof reservations. A finished match stays finished.
            match?.Abort(reason);
            lobby.ReturnToLobby();
            session.Live = null;
            state.Value = new RoundState { Stop = match?.AbortedBy ?? MatchRound.Stop.None };
            playing.Value = false;
            session.Street.Close();
            foreach (var avatar in new System.Collections.Generic.List<PlazaAvatar>(session.Avatars.Values))
                if (avatar && avatar.IsSpawned)
                    avatar.NetworkObject.Despawn();
            session.SetOpen(true);
        }
    }
}
