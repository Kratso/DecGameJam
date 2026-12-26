// Isolated one-account test. verify.py limits the lobby to private and
// accepts only the owner's loopback connection in this detached checkout.
using System;
using System.Collections;
using System.Linq;
using Steamworks;
using Unity.Netcode.Components;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class SteamCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Environment.GetCommandLineArgs().Contains("-privateSteamCheck"))
                new GameObject("Steam integration check").AddComponent<SteamCheck>();
        }

        static void Require(bool ok, string description)
        {
            if (ok)
            {
                Debug.Log($"STEAM {description}");
                return;
            }
            Debug.LogError($"FAIL {description}");
            Application.Quit(2);
            throw new InvalidOperationException(description);
        }

        static IEnumerator Until(Func<bool> ready, string condition)
        {
            float end = Time.realtimeSinceStartup + 26;
            while (!ready() && Time.realtimeSinceStartup < end)
                yield return null;
            Require(ready(), condition);
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            yield return null;
            yield return null;
            var game = FindAnyObjectByType<TeamTest>();
            var host = game.Session;
            host.Host();
            Require(host.Online, "create lobby");
            host.Leave();
            yield return Until(() => !host.Online, "cancel pending request");
            host.Host();
            yield return Until(() => host.State == PlazaSession.Phase.Connected || !host.Online, "retry completed");
            Require(host.Online, "private lobby " + host.Message);
            var lobby = host.Steam;
            var id = new CSteamID(lobby.Id);
            Require(lobby.IsHost && lobby.HasMember(lobby.Owner) && !lobby.HasMember(0), "membership");
            Require(SteamMatchmaking.GetLobbyMemberLimit(id) == PlazaSession.Capacity &&
                SteamMatchmaking.GetLobbyData(id, "hvp.host") == lobby.Owner.ToString() &&
                SteamMatchmaking.GetLobbyData(id, "hvp.game") == $"humanos-palomas/{PlazaSession.Protocol}/ElMercado",
                "capacity, host and map metadata");

            // The second NGO manager has its own transport but shares this process's
            // Steam lifetime. Both sockets use the actual signed-in identity.
            var peer = new GameObject("Loopback guest");
            var guest = peer.AddComponent<PlazaSession>();
            guest.Setup(game, host.Layout);
            var sockets = peer.AddComponent<SteamTransport>();
            sockets.Lobby = lobby;
            Require(host.SetOpen(false), "lock the lobby");
            guest.StartSession(false, sockets);
            yield return Until(() => !guest.Online, "reject a late connection");
            Require(host.Room.Count == 1 && host.SetOpen(true), "reopen after rejection");
            guest.StartSession(false, sockets);
            yield return Until(() => host.Room && host.Room.Count == 2 && guest.Room && guest.Room.Count == 2 &&
                guest.Manager.IsConnectedClient, "P2P connection, approval and roster");
            ulong clientId = guest.Manager.LocalClientId;
            Require(clientId != 0 && guest.Room[1].ClientId == clientId && guest.Room[1].SteamId == lobby.Owner,
                "identity mapped to guest");
            host.Room.Draw();
            yield return Until(() => guest.InRound && guest.Avatars.TryGetValue(clientId, out var own) &&
                guest.Avatars.Count == (own.IsPigeon ? 1 : 2) && guest.Street.Count > 0 &&
                host.Avatars.Count == 2 && !lobby.Accepting, "both avatars and locked lobby");
            game.PauseControls();

            var mine = guest.Avatars[clientId];
            var twin = host.Avatars[clientId];
            var original = mine.transform.position;
            var direction = twin.transform.forward;
            if (mine.IsPigeon) mine.ActRpc(PlazaAvatar.Action.Jump, default);
            float end = Time.realtimeSinceStartup + 1.6f;
            while (Time.realtimeSinceStartup < end)
            {
                mine.Drive(direction, .4f, true);
                yield return null;
            }
            mine.StopInput();
            yield return new WaitForSecondsRealtime(.4f);
            Require(Vector3.Distance(mine.transform.position, original) > .5f &&
                Vector3.Distance(mine.transform.position, twin.transform.position) < 2, "replica movement");

            foreach (var actor in host.Avatars.Values)
            {
                if (actor.IsPigeon)
                    actor.GetComponent<PigeonMotor>().PerchAt(host.Layout.PigeonPerches[0]);
                else
                {
                    actor.GetComponent<CharacterController>().enabled = false;
                    actor.transform.position = new Vector3(-11, 0, 24);
                    actor.GetComponent<CharacterController>().enabled = true;
                }
                var t = actor.transform;
                actor.GetComponent<NetworkTransform>().Teleport(t.position, t.rotation, Vector3.one);
            }
            yield return new WaitForSecondsRealtime(.45f);
            bool fromHost = false, fromPeer = false;
            var tone = new float[Opus.Samples];
            for (int i = 0; i < tone.Length; ++i)
                tone[i] = .00001f * Mathf.Sin(2 * Mathf.PI * 400 * i / Opus.Rate);
            end = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < end)
            {
                guest.Voice.SendFrame(tone);
                host.Voice.SendFrame(tone);
                yield return new WaitForSecondsRealtime(.018f);
                fromHost |= guest.Voice.Hearing(0);
                fromPeer |= host.Voice.Hearing(clientId);
            }
            Require(fromHost && fromPeer, "bidirectional Opus");
            host.Room.ReturnToLobby();
            yield return Until(() => !guest.InRound && guest.Avatars.Count == 0 &&
                host.Avatars.Count == 0 && lobby.Accepting, "end round and reopen");
            host.Voice.Toggle(clientId);
            guest.Leave();
            yield return Until(() => !guest.Online && host.Room.Count == 1, "guest leave");
            guest.StartSession(false, sockets);
            yield return Until(() => guest.Room && guest.Room.Count == 2 && host.Room.Count == 2,
                "guest rejoin");
            Require(guest.Manager.LocalClientId != clientId && host.Voice.IsMuted(guest.Manager.LocalClientId),
                "mute follows Steam identity");
            guest.Leave();
            yield return Until(() => !guest.Online && host.Room.Count == 1, "final guest leave");
            Destroy(peer);
            yield return null;
            host.Leave();
            yield return Until(() => !host.Online && lobby.Id == 0, "host leave");
            Debug.Log("STEAM PASS");
            Application.Quit();
        }
    }
}
