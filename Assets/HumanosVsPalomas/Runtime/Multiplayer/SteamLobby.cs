using System;
using Steamworks;
using UnityEngine;
using Match = Steamworks.SteamMatchmaking;

namespace HumanosVsPalomas
{
    // One callback pump for the plaza. Keep Steam alive between games to receive
    // overlay invitations, but never require it for solo movement.
    internal sealed class SteamLobby : IDisposable
    {
        const string GameKey = "hvp.game", HostKey = "hvp.host";
        readonly string game;
        CallResult<LobbyCreated_t> creating;
        CallResult<LobbyEnter_t> entering;
        Callback<GameLobbyJoinRequested_t> invited;
        Callback<NewUrlLaunchParameters_t> launch;
        Callback<GameOverlayActivated_t> overlay;
        Callback<LobbyChatUpdate_t> membership;
        CSteamID lobby;
        bool initialized;
        float checkAt;

        public event Action<bool> Ready;
        public event Action<string> Failed;
        public event Action<ulong> MemberLeft;
        public event Action<ulong> Invitation;

        public ulong Id => lobby.m_SteamID;
        public ulong Owner { get; private set; }
        public bool Accepting { get; private set; }
        public bool OverlayOpen { get; private set; }
        public bool IsHost => Id != 0 && Owner == SteamUser.GetSteamID().m_SteamID;

        public SteamLobby(string scene) => game = $"humanos-palomas/{PlazaSession.Protocol}/{scene}";

        public bool Connect()
        {
            if (!initialized)
            {
                try
                {
                    if (!SteamAPI.IsSteamRunning() ||
                        SteamAPI.InitEx(out _) != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                        return Error("Open Steam and check your development App ID.");
                    initialized = true;
                    SteamNetworkingUtils.InitRelayNetworkAccess();
                    invited = Callback<GameLobbyJoinRequested_t>.Create(e => Invitation?.Invoke(e.m_steamIDLobby.m_SteamID));
                    launch = Callback<NewUrlLaunchParameters_t>.Create(_ => ReadLaunchInvite());
                    membership = Callback<LobbyChatUpdate_t>.Create(OnMembership);
                    overlay = Callback<GameOverlayActivated_t>.Create(e => OverlayOpen = e.m_bActive != 0);
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException ||
                                           ex is BadImageFormatException || ex is PlatformNotSupportedException)
                {
                    Dispose();
                    return Error("Steam support is unavailable in this build. Solo play is available.");
                }
            }
            return SteamUser.BLoggedOn() || Error("Sign in to Steam to play with friends.");
        }

        public void ReadLaunchInvite()
        {
            if (initialized && SteamApps.GetLaunchCommandLine(out var args, 4096) > 0 &&
                TryInvite(args.Split(' '), out var id))
                Invitation?.Invoke(id);
        }

        internal static bool TryInvite(string[] args, out ulong id)
        {
            id = 0;
            int index = Array.IndexOf(args, "+connect_lobby");
            return index >= 0 && index + 1 < args.Length && TryLobbyId(args[index + 1], out id);
        }

        internal static bool TryLobbyId(string text, out ulong id)
        {
            if (!ulong.TryParse(text, out id))
                return false;
            var value = new CSteamID(id);
            return value.IsValid() && value.IsLobby();
        }

        public void Host()
        {
            if (!Connect())
                return;
            var call = Match.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, PlazaSession.Capacity);
            if (call == SteamAPICall_t.Invalid)
            {
                Error("Steam could not create the lobby. Try again.");
                return;
            }
            creating = CallResult<LobbyCreated_t>.Create(OnCreated);
            creating.Set(call);
        }

        public void Join(ulong id)
        {
            if (!Connect())
                return;
            var call = Match.JoinLobby(new CSteamID(id));
            if (call == SteamAPICall_t.Invalid)
            {
                Error("Steam could not find this lobby. Check its ID.");
                return;
            }
            entering = CallResult<LobbyEnter_t>.Create(OnEntered);
            entering.Set(call);
        }

        void OnCreated(LobbyCreated_t result, bool ioFailed)
        {
            if (ioFailed || result.m_eResult != EResult.k_EResultOK)
            {
                Error("Steam could not create the lobby. Try again.");
                return;
            }
            lobby = new CSteamID(result.m_ulSteamIDLobby);
            Owner = SteamUser.GetSteamID().m_SteamID;
            if (!Match.SetLobbyData(lobby, GameKey, game) || !Match.SetLobbyData(lobby, HostKey, Owner.ToString()))
            {
                Error("Steam could not publish the lobby details.");
                return;
            }
            Accepting = true;
            Ready?.Invoke(true);
        }

        void OnEntered(LobbyEnter_t result, bool ioFailed)
        {
            var response = (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse;
            if (ioFailed || response != EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Error(response == EChatRoomEnterResponse.k_EChatRoomEnterResponseFull
                    ? "The lobby is full." : "Lobby unavailable. Check the ID or ask for a new invite.");
                return;
            }
            lobby = new CSteamID(result.m_ulSteamIDLobby);
            Owner = Match.GetLobbyOwner(lobby).m_SteamID;
            if (IsHost || !HasMember(Owner) || Match.GetLobbyData(lobby, HostKey) != Owner.ToString() ||
                Match.GetLobbyData(lobby, GameKey) != game)
            {
                Error("The host left or is using a different game version or map.");
                return;
            }
            Ready?.Invoke(false);
        }

        public bool HasMember(ulong id)
        {
            if (id == 0 || Id == 0)
                return false;
            int count = Match.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; ++i)
                if (Match.GetLobbyMemberByIndex(lobby, i).m_SteamID == id)
                    return true;
            return false;
        }

        void OnMembership(LobbyChatUpdate_t change)
        {
            if (Id == 0 || change.m_ulSteamIDLobby != Id ||
                change.m_rgfChatMemberStateChange == (uint)EChatMemberStateChange.k_EChatMemberStateChangeEntered)
                return;

            ulong id = change.m_ulSteamIDUserChanged;
            if (id == Owner || id == SteamUser.GetSteamID().m_SteamID)
                Error("The Steam lobby closed.");
            else
                MemberLeft?.Invoke(id);
        }

        public void Tick()
        {
            if (!initialized)
                return;
            SteamAPI.RunCallbacks();
            if (Id == 0 || Time.unscaledTime < checkAt)
                return;
            checkAt = Time.unscaledTime + 1;
            // Steam reassigns lobby ownership automatically. This simulation
            // belongs to the original host and cannot follow that reassignment.
            if (!SteamUser.BLoggedOn() || Match.GetLobbyOwner(lobby).m_SteamID != Owner)
                Error("Lost the Steam host. Start or join another lobby.");
        }

        public bool SetOpen(bool open)
        {
            if (!IsHost || !Match.SetLobbyJoinable(lobby, open))
                return false;
            Accepting = open;
            return true;
        }

        public bool Invite()
        {
            if (Id == 0 || !SteamUtils.IsOverlayEnabled())
                return false;
            SteamFriends.ActivateGameOverlayInviteDialog(lobby);
            return true;
        }

        public string Name(ulong steamId)
        {
            if (Id == 0 || steamId == 0)
                return null;
            string name = SteamFriends.GetFriendPersonaName(new CSteamID(steamId));
            return name?.Replace('\n', ' ').Replace('\r', ' ');
        }

        bool Error(string reason)
        {
            Failed?.Invoke(reason);
            return false;
        }

        public void Leave()
        {
            creating?.Dispose();
            entering?.Dispose();
            creating = null;
            entering = null;
            if (Id != 0)
            {
                if (IsHost)
                    Match.SetLobbyJoinable(lobby, false);
                Match.LeaveLobby(lobby);
            }
            lobby = default;
            Owner = 0;
            Accepting = false;
        }

        public void Dispose()
        {
            if (!initialized)
                return;
            Leave();
            membership?.Dispose();
            invited?.Dispose();
            launch?.Dispose();
            overlay?.Dispose();
            SteamAPI.Shutdown();
            initialized = false;
            OverlayOpen = false;
        }
    }
}
