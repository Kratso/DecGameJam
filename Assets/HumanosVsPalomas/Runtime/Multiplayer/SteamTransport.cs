using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;
using Sockets = Steamworks.SteamNetworkingSockets;
using State = Steamworks.ESteamNetworkingConnectionState;

namespace HumanosVsPalomas
{
    // One Steam connection per NGO peer. On the host the transport ID is the
    // authenticated Steam ID. The guest only ever talks to its lobby owner.
    internal sealed class SteamTransport : NetworkTransport
    {
        const int Port = 31;
        const int MaxPayload = 65536;
        const int MaxReadsPerFrame = 256;
        const int CloseReason = (int)ESteamNetConnectionEnd.k_ESteamNetConnectionEnd_App_Generic;

        sealed class Peer
        {
            public HSteamNetConnection Socket;
            public bool Connected;
            public ushort Sent;
            public ushort? Received;
        }

        readonly Dictionary<ulong, Peer> peers = new();
        readonly List<(ulong id, float deadline)> awaitingMembership = new();
        readonly Queue<(NetworkEvent type, ulong id)> events = new();
        readonly byte[] received = new byte[MaxPayload + 3];
        readonly IntPtr[] message = new IntPtr[1];
        Callback<SteamNetConnectionStatusChangedCallback_t> changes;
        HSteamListenSocket listener;
        HSteamNetPollGroup group;
        IntPtr sendBuffer;
        int reads;
        public SteamLobby Lobby { get; set; }
        public override ulong ServerClientId => 0;

        public override void Initialize(NetworkManager networkManager = null)
        {
            if (sendBuffer != IntPtr.Zero)
                Shutdown();
            changes = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnState);
            sendBuffer = Marshal.AllocHGlobal(MaxPayload + 3);
            group = Sockets.CreatePollGroup();
        }

        public override bool StartServer()
        {
            if (group == HSteamNetPollGroup.Invalid)
                return false;
            listener = Sockets.CreateListenSocketP2P(Port, 0, null);
            return listener != HSteamListenSocket.Invalid;
        }

        public override bool StartClient()
        {
            if (group == HSteamNetPollGroup.Invalid || !Lobby.HasMember(Lobby.Owner))
                return false;
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID64(Lobby.Owner);
            var connection = Sockets.ConnectP2P(ref identity, Port, 0, null);
            if (connection == HSteamNetConnection.Invalid)
                return false;
            peers.Add(ServerClientId, new Peer { Socket = connection });
            return true;
        }

        void OnState(SteamNetConnectionStatusChangedCallback_t change)
        {
            var socket = change.m_hConn;
            bool server = listener != HSteamListenSocket.Invalid;
            var remote = change.m_info.m_identityRemote.GetSteamID64();
            ulong id = server ? remote : ServerClientId;
            var state = change.m_info.m_eState;

            if (server && state == State.k_ESteamNetworkingConnectionState_Connecting &&
                change.m_info.m_hListenSocket == listener)
            {
                if (!Lobby.Accepting || remote == 0 || remote == Lobby.Owner ||
                    peers.ContainsKey(id) || peers.Count >= PlazaSession.Capacity - 1)
                {
                    Sockets.CloseConnection(socket, CloseReason, "Lobby unavailable", false);
                    return;
                }
                peers.Add(id, new Peer { Socket = socket });
                // Steam can deliver the socket request before the membership
                // update. Do not accept a peer until both have arrived.
                awaitingMembership.Add((id, Time.unscaledTime + 1.5f));
                return;
            }

            // Ignore obsolete callbacks from an earlier connection or another socket.
            if (!peers.TryGetValue(id, out var peer) || peer.Socket != socket)
                return;
            if (state == State.k_ESteamNetworkingConnectionState_Connected && !peer.Connected)
            {
                if ((server ? !Lobby.Accepting : remote != Lobby.Owner) || !Lobby.HasMember(remote) ||
                    !Sockets.SetConnectionPollGroup(socket, group))
                {
                    Close(id, true);
                    return;
                }
                peer.Connected = true;
                events.Enqueue((NetworkEvent.Connect, id));
            }
            else if (state == State.k_ESteamNetworkingConnectionState_ClosedByPeer ||
                     state == State.k_ESteamNetworkingConnectionState_ProblemDetectedLocally)
                Close(id, true);
        }

        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery delivery)
        {
            if (!peers.TryGetValue(clientId, out var peer) || !peer.Connected)
                return;
            if (payload.Count > MaxPayload)
            {
                Close(clientId, true);
                return;
            }

            bool ordered = delivery == NetworkDelivery.UnreliableSequenced;
            bool reliable = !ordered && delivery != NetworkDelivery.Unreliable;
            int flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle :
                Constants.k_nSteamNetworkingSend_UnreliableNoDelay;
            // Steam orders reliable data only. Sequence just the ordered datagrams
            // so that dropping a late transform can never discard a voice packet.
            int header = ordered ? 3 : 1;
            Marshal.WriteByte(sendBuffer, (byte)header);
            if (ordered)
                Marshal.WriteInt16(sendBuffer, 1, unchecked((short)++peer.Sent));
            Marshal.Copy(payload.Array, payload.Offset, IntPtr.Add(sendBuffer, header), payload.Count);
            var result = Sockets.SendMessageToConnection(peer.Socket, sendBuffer,
                (uint)(payload.Count + header), flags, out _);
            if (result != EResult.k_EResultOK && (reliable ||
                result != EResult.k_EResultIgnored && result != EResult.k_EResultLimitExceeded))
                Close(clientId, true);
        }

        protected override void OnEarlyUpdate()
        {
            reads = 0;
            for (int i = awaitingMembership.Count - 1; i >= 0; --i)
            {
                var (id, deadline) = awaitingMembership[i];
                bool member = Lobby.HasMember(id);
                if (Lobby.Accepting && !member && Time.unscaledTime < deadline)
                    continue;
                awaitingMembership.RemoveAt(i);
                if (!Lobby.Accepting || !member ||
                    Sockets.AcceptConnection(peers[id].Socket) != EResult.k_EResultOK)
                    Close(id, false);
            }
        }

        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            clientId = 0;
            payload = default;
            receiveTime = Time.realtimeSinceStartup;
            if (events.Count > 0)
            {
                var next = events.Dequeue();
                clientId = next.id;
                return next.type;
            }

            while (group != HSteamNetPollGroup.Invalid && reads++ < MaxReadsPerFrame)
            {
                int count = Sockets.ReceiveMessagesOnPollGroup(group, message, 1);
                if (count <= 0)
                    return count == 0 ? NetworkEvent.Nothing : NetworkEvent.TransportFailure;
                try
                {
                    var packet = SteamNetworkingMessage_t.FromIntPtr(message[0]);
                    clientId = listener == HSteamListenSocket.Invalid ? ServerClientId : packet.m_identityPeer.GetSteamID64();
                    if (!peers.TryGetValue(clientId, out var peer) || packet.m_conn != peer.Socket ||
                        packet.m_cbSize < 2 || packet.m_cbSize > received.Length)
                        continue;
                    Marshal.Copy(packet.m_pData, received, 0, packet.m_cbSize);
                    int header = received[0];
                    if ((header != 1 && header != 3) || packet.m_cbSize <= header)
                        continue;
                    if (header == 3)
                    {
                        ushort seq = BitConverter.ToUInt16(received, 1);
                        if (peer.Received.HasValue && unchecked((short)(seq - peer.Received.Value)) <= 0)
                            continue;
                        peer.Received = seq;
                    }
                    payload = new ArraySegment<byte>(received, header, packet.m_cbSize - header);
                    return NetworkEvent.Data;
                }
                finally
                {
                    SteamNetworkingMessage_t.Release(message[0]);
                }
            }
            return NetworkEvent.Nothing;
        }

        public override ulong GetCurrentRtt(ulong clientId)
        {
            var status = new SteamNetConnectionRealTimeStatus_t();
            var lane = new SteamNetConnectionRealTimeLaneStatus_t();
            return peers.TryGetValue(clientId, out var peer) &&
                   Sockets.GetConnectionRealTimeStatus(peer.Socket, ref status, 0, ref lane) == EResult.k_EResultOK
                ? (ulong)Math.Max(0, status.m_nPing) : 0;
        }

        public void MemberLeft(ulong steamId) => Close(steamId, true);
        public override void DisconnectRemoteClient(ulong clientId) => Close(clientId, false);
        public override void DisconnectLocalClient() => Close(ServerClientId, false);

        void Close(ulong id, bool notify)
        {
            if (!peers.Remove(id, out var peer))
                return;
            for (int i = awaitingMembership.Count - 1; i >= 0; --i)
                if (awaitingMembership[i].id == id)
                    awaitingMembership.RemoveAt(i);
            Sockets.CloseConnection(peer.Socket, CloseReason, "Left plaza", peer.Connected && !notify);
            if (notify && (peer.Connected || id == ServerClientId))
                events.Enqueue((NetworkEvent.Disconnect, id));
        }

        public override void Shutdown()
        {
            changes?.Dispose();
            changes = null;
            foreach (var id in new List<ulong>(peers.Keys))
                Close(id, false);
            events.Clear();
            if (listener != HSteamListenSocket.Invalid)
                Sockets.CloseListenSocket(listener);
            listener = HSteamListenSocket.Invalid;
            if (group != HSteamNetPollGroup.Invalid)
                Sockets.DestroyPollGroup(group);
            group = HSteamNetPollGroup.Invalid;
            if (sendBuffer != IntPtr.Zero)
                Marshal.FreeHGlobal(sendBuffer);
            sendBuffer = IntPtr.Zero;
        }
    }
}
