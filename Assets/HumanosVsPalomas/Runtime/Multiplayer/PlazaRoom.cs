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
        NetworkList<Member> members;
        PlazaSession session;

        public int Count => members.Count;
        public Member this[int index] => members[index];
        public int Pigeons => pigeons.Value;
        public bool Playing => playing.Value;
        public bool CanDraw => !Playing && ValidTeams(Count, Pigeons);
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
            }
            if (session)
                session.Room = null;
        }

        void Add(ulong id)
        {
            if (Playing || Count >= PlazaSession.Capacity)
            {
                NetworkManager.DisconnectClient(id, "Wait until the next round.");
                return;
            }
            members.Add(new Member { ClientId = id, SteamId = session.SteamId(id) });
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
                if (Playing)
                    ReturnToLobby();
                return;
            }
        }

        public void SetPigeons(int number)
        {
            if (IsServer && !Playing && number >= 1 && number < PlazaSession.Capacity)
                pigeons.Value = (byte)number;
        }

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

            playing.Value = true;
            var humans = new System.Collections.Generic.List<PlazaAvatar>();
            var starts = session.Crowd ? session.Crowd.Starts(Count - Pigeons) : null;
            for (int i = 0; i < order.Length; ++i)
            {
                bool bird = i < Pigeons;
                int index = bird ? i : i - Pigeons;
                var pose = !bird && starts != null && index < starts.Count ? starts[index] :
                    SpawnPose(session.Layout, bird, index);
                var avatar = Instantiate(bird ? session.Pigeon : session.Human, pose.position, pose.rotation);
                if (bird)
                    avatar.GetComponent<PigeonMotor>().PerchAt(session.Perches[index]);
                if (bird)
                {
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
            if (session.Crowd)
                session.Street.OpenRound(session.Crowd, humans);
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

        public void ReturnToLobby()
        {
            if (!IsServer || !Playing)
                return;
            playing.Value = false;
            session.Street.Close();
            foreach (var avatar in new System.Collections.Generic.List<PlazaAvatar>(session.Avatars.Values))
                if (avatar && avatar.IsSpawned)
                    avatar.NetworkObject.Despawn();
            session.SetOpen(true);
        }
    }
}
