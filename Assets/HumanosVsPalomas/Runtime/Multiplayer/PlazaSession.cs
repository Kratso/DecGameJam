using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class PlazaSession : MonoBehaviour
    {
        public const int Capacity = 12;
        public const uint TickRate = 30;
        public const ushort Protocol = 9;
        // The host sends one of these to a player it turns away.
        internal const string Full = "The lobby is full.", Started = "A match is already running. Try again when it ends.";
        const string Closed = "The lobby is closed. Ask the host for a new invite.";
        public enum Phase { Offline, Opening, Connecting, Connected, Leaving }

        /// <summary>By client. The host has everybody. A guest has the birds and its own human.</summary>
        public readonly Dictionary<ulong, PlazaAvatar> Avatars = new();
        public PlazaStreet Street { get; private set; }
        public PlazaCrowd Crowd { get; private set; }
        public MarketLayout Layout { get; private set; }
        public PlazaAvatar Human { get; private set; }
        public PlazaAvatar Pigeon { get; private set; }
        public IReadOnlyList<Transform> Perches { get; private set; }
        public NetworkManager Manager { get; private set; }
        public ProximityVoice Voice { get; private set; }
        public SteamLobby Steam { get; private set; }
        public PlazaRoom Room { get; set; }
        /// <summary>The scored round on the host, or null on a guest and between rounds.</summary>
        internal LiveRound Live { get; set; }
        public Phase State { get; private set; }
        public string Message { get; set; } = "";
        public bool Online => State != Phase.Offline;
        public bool InRound => Room && Room.Playing;
        internal GuestClock Clock { get; private set; }
        internal double MatchTime => Clock?.Time ?? Manager.ServerTime.Time;
        internal int MovementTick => Clock != null && Room && Room.State.Active
            ? Clock.Tick : Manager.ServerTime.Tick;

        TeamTest game;
        GameObject roomPrefab;
        SteamTransport sockets;
        bool background;
        float deadline;

        public void Setup(TeamTest controller, MarketLayout layout)
        {
            game = controller;
            Layout = layout;
            background = Application.runInBackground;
            Steam = new SteamLobby(layout.gameObject.scene.name);
            Steam.Ready += StartSteam;
            Steam.Failed += Leave;
            Steam.MemberLeft += id => sockets?.MemberLeft(id);
            Steam.Invitation += Invitation;
            Voice = new ProximityVoice(this);
            Street = new PlazaStreet(this);
            Crowd = layout.GetComponent<PlazaCrowd>();

            if (SteamLobby.TryInvite(Environment.GetCommandLineArgs(), out ulong invite))
                Invitation(invite);
            else if (!Application.isEditor &&
                     (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamAppId")) ||
                      System.IO.File.Exists("steam_appid.txt")) && Steam.Connect())
                Steam.ReadLaunchInvite();
        }

        public void Host()
        {
            if (Online) return;
            Open("Creating Steam lobby…");
            Steam.Host();
        }

        public void Join(string text)
        {
            if (Online) return;
            if (!SteamLobby.TryLobbyId(text, out ulong id))
            {
                Message = "Enter the Steam lobby ID from the host.";
                return;
            }
            Open("Joining Steam lobby…");
            Steam.Join(id);
        }

        void Invitation(ulong id)
        {
            if (!Online)
                Join(id.ToString());
            else if (id != Steam.Id)
                Message = "Leave this lobby before accepting another invite.";
        }

        // A diagnostic build can run a second session beside the player's. Solo play belongs to the first.
        bool Primary => game && game.Session == this;

        /// <summary>A test guest beside its host. Both show the same scene, and the host moves it.</summary>
        internal bool SharesHost => game && game.Session && game.Session != this &&
            game.Session.Manager && game.Session.Manager.IsServer;

        void Open(string text)
        {
            Message = text;
            if (Primary && Crowd)
                Crowd.Close();
            game.EndLocalPlay();
            Application.runInBackground = true;
            State = Phase.Opening;
            deadline = Time.unscaledTime + 20;
        }

        void StartSteam(bool host)
        {
            if (!sockets)
                sockets = gameObject.AddComponent<SteamTransport>();
            sockets.Lobby = Steam;
            StartSession(host, sockets);
        }

        // Transport injection keeps the exact same room, actors and voice path
        // available to the standalone test pair without a second Steam account.
        internal void StartSession(bool host, NetworkTransport transport)
        {
            if (State == Phase.Offline)
                Open("");
            if (State != Phase.Opening)
                return;
            State = Phase.Connecting;
            deadline = Time.unscaledTime + 25;
            Message = "Connecting to the plaza…";
            if (!Manager)
            {
                roomPrefab = Resources.Load<GameObject>("PlazaRoom");
                Human = Resources.Load<PlazaAvatar>("OnlineHuman");
                Pigeon = Resources.Load<PlazaAvatar>("OnlinePigeon");
                if (!roomPrefab || !Human || !Pigeon)
                {
                    Leave("Online character assets are missing. Check the game installation.");
                    return;
                }
                Perches = BuildPerches();
                Manager = gameObject.AddComponent<NetworkManager>();
                Manager.NetworkConfig = new NetworkConfig
                {
                    ProtocolVersion = Protocol, TickRate = TickRate, EnableSceneManagement = false,
                    ConnectionApproval = true, EnsureNetworkVariableLengthSafety = true
                };
                Manager.AddNetworkPrefab(roomPrefab);
                Manager.AddNetworkPrefab(Human.gameObject);
                Manager.AddNetworkPrefab(Pigeon.gameObject);
                Manager.ConnectionApprovalCallback = Approve;
                Manager.OnClientStopped += Stopped;
                Manager.OnTransportFailure += TransportFailed;
            }
            Manager.NetworkConfig.NetworkTransport = transport;
            if (!(host ? Manager.StartHost() : Manager.StartClient()))
            {
                Leave("Could not start the connection. Please retry.");
                return;
            }
            if (host)
                Instantiate(roomPrefab).GetComponent<NetworkObject>().Spawn(true);
            Voice.Begin();
            Street.Begin();
        }

        // Give each rooftop start its own return point. Only the additional
        // spots need new transforms. Every peer derives the same slot indices.
        Transform[] BuildPerches()
        {
            var slots = new Transform[Capacity - 1];
            for (int i = 0; i < slots.Length; ++i)
            {
                if (i < Layout.PigeonPerches.Count)
                    slots[i] = Layout.PigeonPerches[i];
                else
                {
                    var pose = PlazaRoom.SpawnPose(Layout, true, i);
                    var slot = new GameObject($"Roof spot {i}").transform;
                    slot.SetParent(transform);
                    slot.SetPositionAndRotation(pose.position, pose.rotation);
                    slots[i] = slot;
                }
            }
            return slots;
        }

        public bool IsFree(Transform perch)
        {
            foreach (var avatar in Avatars.Values)
                if (avatar.ReservedPerch == perch)
                    return false;
            return true;
        }

        void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ulong id = request.ClientNetworkId;
            response.CreatePlayerObject = false;
            response.Approved = id == NetworkManager.ServerClientId ||
                !InRound && Manager.ConnectedClientsIds.Count < Capacity &&
                (Steam.Id == 0 || Steam.Accepting && Steam.HasMember(SteamId(id)));
            if (!response.Approved)
                response.Reason = InRound ? Started : Manager.ConnectedClientsIds.Count >= Capacity ? Full : Closed;
        }

        public ulong SteamId(ulong id) => Steam.Id == 0 ? 0 :
            id == NetworkManager.ServerClientId ? Steam.Owner : Manager.GetTransportIdFromClientId(id);

        public bool SetOpen(bool open)
        {
            if (Steam.Id == 0 || Steam.SetOpen(open))
                return true;
            Leave("Steam lost the lobby. Please try again.");
            return false;
        }

        internal void AddAvatar(PlazaAvatar avatar)
        {
            Avatars.Add(avatar.Player, avatar);
            if (!Crowd && avatar.IsOwner)
                game.PlayOnline(avatar);
        }

        internal bool Bound => Room && Room.Playing &&
            Avatars.TryGetValue(Manager.LocalClientId, out var avatar) && avatar.IsOwner && avatar.Shown &&
            Avatars.Count == Room.Pigeons + (avatar.IsPigeon ? 0 : 1);

        internal void GiveControl()
        {
            if (Avatars.TryGetValue(Manager.LocalClientId, out var avatar) && avatar.IsOwner && !game.Player)
                game.PlayOnline(avatar);
        }

        internal void ReleaseControl()
        {
            if (game && game.Player && game.Player.TryGetComponent<PlazaAvatar>(out _))
                game.EndLocalPlay();
        }

        internal void RemoveAvatar(PlazaAvatar avatar)
        {
            Avatars.Remove(avatar.Player);
            Voice.RemoveAvatar(avatar.Player);
            if (game && game.Player == avatar.gameObject)
                game.EndLocalPlay();
        }

        internal void Follow(PlazaAvatar avatar, Transform body)
        {
            if (game && game.Player == avatar.gameObject)
                game.Follow(body);
        }

        void LateUpdate() => Street?.Pose();

        void Update()
        {
            Steam.Tick();
            Street.Tick();
            if (State == Phase.Connecting && Room && Manager.IsConnectedClient)
            {
                State = Phase.Connected;
                if (!Manager.IsServer)
                    Clock = new GuestClock(Time.realtimeSinceStartupAsDouble, Manager.ServerTime.Time);
                Message = "";
            }
            // Track the initial offset in the lobby too, before any HUD or avatar exists.
            if (Clock != null)
                Clock.Advance(Time.realtimeSinceStartupAsDouble, Manager.ServerTime.Time,
                    Room ? Room.State : default, Street.Open ? Street.Round : (ushort)0);
            if ((State == Phase.Opening || State == Phase.Connecting) && Time.unscaledTime >= deadline)
                Leave("Connection timed out. Ask the host for a new invite.");
            if (State == Phase.Leaving && (!Manager || !Manager.ShutdownInProgress && !Manager.IsListening))
            {
                Steam.Leave();
                Avatars.Clear();
                Room = null;
                State = Phase.Offline;
                Application.runInBackground = background;
                if (Primary && Crowd)
                    Crowd.Open();
            }
            if (!game)
                return;
            if (Steam.OverlayOpen || !Application.isFocused)
                game.PauseControls();
            if (State == Phase.Connected)
            {
                FollowRound();
                Voice.Tick(InRound && Room.Running && !game.MenuOpen && Application.isFocused && !Steam.OverlayOpen);
            }
        }

        // Every computer moves its voice and menu along with the public state of the round.
        ushort shownResult;

        void FollowRound()
        {
            var state = Room ? Room.State : default;
            if (!state.Active)
            {
                shownResult = 0;
                return;
            }
            if (!Manager.IsServer)
            {
                Voice.FollowDraw(state.Draw);
                if (state.Stage == MatchRound.Phase.Finished ||
                    Avatars.TryGetValue(Manager.LocalClientId, out var mine) && !mine.Alive)
                    Voice.StopFollowing(state.Draw);
            }
            if (state.Stage == MatchRound.Phase.Finished && shownResult != state.Draw)
            {
                shownResult = state.Draw;
                game.PauseControls();
            }
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused)
                Voice?.StopTalking();
        }

        void TransportFailed() => Leave("Connection failed. Check Steam and try again.");

        void Stopped(bool wasHost)
        {
            if (State != Phase.Leaving)
                Leave(wasHost ? "Lobby closed." : State == Phase.Connecting ? Refusal() :
                    "Disconnected from the host. You can rejoin from the menu.");
        }

        // NGO refuses another version without a reason, and a reason can be lost with the connection.
        string Refusal()
        {
            string reason = Manager.DisconnectReason;
            return reason is Full or Started or Closed ? reason :
                "Could not join. The host may have left or has a different game version.";
        }

        public void Leave(string reason = "")
        {
            if (State == Phase.Leaving)
                return;
            Message = reason;
            if (!Online)
                return;
            State = Phase.Leaving;
            Clock = null;
            Voice.End();
            Street.End();
            if (game)
                game.EndLocalPlay();
            if (Manager && Manager.IsListening && !Manager.ShutdownInProgress)
                Manager.Shutdown();
        }

        void OnDestroy()
        {
            Voice?.End();
            Street?.End();
            if (Manager)
            {
                Manager.OnClientStopped -= Stopped;
                Manager.OnTransportFailure -= TransportFailed;
                if (Manager.IsListening && !Manager.ShutdownInProgress)
                    Manager.Shutdown(true);
            }
            if (sockets) sockets.Shutdown();
            Steam?.Dispose();
            Application.runInBackground = background;
        }
    }
}
