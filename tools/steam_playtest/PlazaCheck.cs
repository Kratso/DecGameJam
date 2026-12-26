// Compiled only in the verification checkout. No Steam account or microphone required.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class PlazaCheck : MonoBehaviour
    {
        TeamTest game;
        PlazaSession session;
        UnityTransport transport;
        int index, clients;
        string folder;
        MarketTrace trace;
        bool Host => index == 0;
        ulong Me => session.Manager.LocalClientId;
        PlazaAvatar Mine => session.Avatars[Me];
        float Now => Time.realtimeSinceStartup;
        string FileFor(string stage, int peer) => Path.Combine(folder, $"{stage}-{peer}");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ConfigureCrowd()
        {
            var args = Environment.GetCommandLineArgs();
            if (!args.Contains("-plazaCheck") || !args.Contains("-baseline")) return;
            int seed = Array.IndexOf(args, "-crowdSeed");
            if (seed >= 0)
                Resources.Load<CrowdSettings>("PlazaCrowd").seed = int.Parse(args[seed + 1]);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            int check = Array.IndexOf(args, "-plazaCheck");
            if (check < 0) return;
            var probe = new GameObject("Standalone integration check").AddComponent<PlazaCheck>();
            if (!args.Contains("-baseline")) return;
            // sceneLoaded has populated the market. Start waits two frames, which is too late.
            probe.trace = new MarketTrace(args[check + 1], args[check + 2] == "0");
            probe.trace.Record("initial");
        }

        void Require(bool ok, string description)
        {
            if (ok) return;
            var manager = session?.Manager;
            if (manager && manager.IsListening)
                Debug.Log($"PLAZA client={manager.LocalClientId} connected={manager.IsConnectedClient} " +
                    $"host={manager.IsHost} room={session.Room?.Count} objects={manager.SpawnManager.SpawnedObjects.Count}");
            Debug.LogError($"FAIL {index} {description}");
            Application.Quit(2);
            throw new InvalidOperationException(description);
        }

        IEnumerator Until(Func<bool> ready, string condition)
        {
            float end = Now + 30;
            while (!ready())
            {
                Require(Now < end, $"timeout {condition}, {session.State} {session.Message}");
                yield return null;
            }
        }

        // Files only synchronize test stages. All gameplay and voice state travels over NGO.
        IEnumerator Barrier(string stage, bool sample = false)
        {
            if (sample) trace?.Record(stage, session);
            File.WriteAllText(FileFor(stage, index), "");
            yield return Until(() => Enumerable.Range(0, clients).All(i => File.Exists(FileFor(stage, i))), stage);
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            int first = Array.IndexOf(args, "-plazaCheck") + 1;
            folder = args[first++];
            index = int.Parse(args[first++]);
            clients = int.Parse(args[first++]);
            ushort port = ushort.Parse(args[first++]);
            string address = args[first];

            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            yield return null;
            yield return null;
            game = FindAnyObjectByType<TeamTest>();
            Require(game && game.MenuOpen, "market boot");
            session = game.Session;
            Require(Opus.Available() && !session.Voice.Talking, "voice startup");
            transport = session.gameObject.AddComponent<UnityTransport>();
            // Retry a lost connection acknowledgement before the host's first
            // heartbeat. These timings apply only to the local UDP harness.
            transport.ConnectTimeoutMS = 300;
            transport.HeartbeatTimeoutMS = 1400;
            transport.DisconnectTimeoutMS = 6500;
            transport.SetConnectionData(address, port, address);
            if (!Host) yield return Until(() => File.Exists(FileFor("listening", 0)), "listen");
            session.StartSession(Host, transport);
            if (Host) File.WriteAllText(FileFor("listening", 0), "");
            yield return Connected("joined");
            if (Host)
            {
                session.Room.SetPigeons(clients);
                if (clients == PlazaSession.Capacity)
                    Require(session.Room.Pigeons == 1, "invalid pigeon count accepted");
                else
                {
                    session.Room.Draw();
                    Require(!session.InRound, "invalid teams accepted");
                }
                session.Room.SetPigeons(1);
                session.Room.Draw();
            }
            yield return Spawned(1);
            yield return Barrier("spawned", true);
            if (trace != null) yield return Walk();
            yield return Move();
            yield return Barrier("moved", true);
            // The landing mode can arrive before NetworkTransform finishes interpolating.
            // Keep the immediate pose above, then measure both replicas at rest.
            if (trace != null) yield return new WaitForSecondsRealtime(.65f);
            // Compare settled coordinates in the verifier before the host
            // teleports anyone for the voice exercise. No peer reads the logs.
            var final = session.Avatars.OrderBy(p => p.Key).Where(p => !p.Value.IsPigeon)
                .Select(p => p.Value.transform.position)
                .Select(p => $"{Mathf.RoundToInt(p.x * 100)},{Mathf.RoundToInt(p.z * 100)}");
            Debug.Log("PLAZA settled " + string.Join(" ", final));
            yield return Barrier("settled", true);
            yield return Voice();
            yield return Barrier("voice");
            if (Host) session.Room.ReturnToLobby();
            yield return Until(() => !session.InRound && session.Avatars.Count == 0 && !game.Player, "despawn");
            yield return Barrier("lobby", true);
            if (Host)
            {
                session.Room.SetPigeons(clients - 1);
                session.Room.Draw();
            }
            yield return Spawned(clients - 1);
            yield return Barrier("redrawn", true);
            if (index == clients - 1)
            {
                session.Leave();
                yield return Until(() => !session.Online, "leave");
            }
            else
                yield return Until(() => session.Room && session.Room.Count == clients - 1 &&
                    !session.InRound && session.Avatars.Count == 0, "peer departure");
            if (trace != null)
                yield return Until(() => NoPlayers() && (Host || Offline()), "departure cleanup");
            yield return Barrier("departure", true);
            if (index == clients - 1) session.StartSession(false, transport);
            yield return Connected("rejoined");
            if (args.Contains("-partition"))
                yield return Partition();
            if (trace != null)
                yield return Rehost();
            else
            {
                if (Host) session.Leave();
                yield return Until(() => !session.Online && !game.Player && session.Avatars.Count == 0, "host loss");
                Require(!session.Voice.Talking && game.MenuOpen && !FindAnyObjectByType<VoiceSpeaker>(),
                    "silent return to menu");
            }
            game.Choose(TeamTest.Team.Human);
            Require(game.Player && !game.Player.GetComponent<PlazaAvatar>(), "return to solo");
            if (trace != null)
            {
                Require(!session.Online && game.Player.GetComponent<HumanControls>() && !session.Voice.Talking,
                    "offline solo controls");
                yield return Barrier("solo", true);
            }
            Debug.Log($"PLAZA PASS {index}");
            Application.Quit();
        }

        bool NoPlayers() => !game.Player && session.Avatars.Count == 0 && !FindAnyObjectByType<PlazaAvatar>();

        bool Offline() => session.State == PlazaSession.Phase.Offline && !session.Manager.IsListening &&
            !session.Manager.ShutdownInProgress && !session.Room && !FindAnyObjectByType<PlazaRoom>() &&
            NoPlayers() && game.MenuOpen && !session.Voice.Talking && !FindAnyObjectByType<VoiceSpeaker>();

        IEnumerator CloseSession(string stage)
        {
            if (Host) session.Leave();
            yield return Until(Offline, stage + " teardown");
            yield return Barrier(stage, true);
        }

        IEnumerator Rehost()
        {
            yield return CloseSession("offline");
            if (Host)
            {
                session.StartSession(true, transport);
                yield return Until(() => session.Manager.IsListening && session.Manager.IsHost && session.Room,
                    "second host listening");
                File.WriteAllText(FileFor("listening-again", 0), "");
            }
            else
            {
                yield return Until(() => File.Exists(FileFor("listening-again", 0)), "second host ready");
                session.StartSession(false, transport);
            }
            yield return Connected("rehosted");
            if (Host)
            {
                session.Room.SetPigeons(1);
                session.Room.Draw();
            }
            yield return Spawned(1);
            yield return Barrier("fresh-draw", true);
            yield return CloseSession("offline-again");
        }

        IEnumerator Partition()
        {
            if (Host)
            {
                session.Room.SetPigeons(1);
                session.Room.Draw();
            }
            yield return Spawned(1);
            yield return Barrier("third-round");
            Arrange(false);
            yield return new WaitForSecondsRealtime(.65f);
            yield return Barrier("transmit");
            var tone = Tone();
            float end = Now + 1;
            while (Now < end)
            {
                session.Voice.SendFrame(tone);
                yield return new WaitForSecondsRealtime(.018f);
            }
            Require(session.Avatars.Keys.Any(session.Voice.Hearing), "active voice before loss");
            // When all peers reach this barrier the UDP runner cuts both
            // directions. Nobody sends a disconnect or requests a normal leave.
            yield return Barrier("partition");
            if (Host)
                yield return Until(() => session.Room && session.Room.Count == 1 && !session.InRound &&
                    session.Avatars.Count == 0 && !game.Player, "host recovered after losing all guests");
            else
                yield return Until(() => !session.Online, "guest recovered after host loss");
            Require(!FindAnyObjectByType<VoiceSpeaker>(), "speaker survived network loss");
            Debug.Log($"PLAZA loss recovered role={(Host ? "host" : "guest")}");
        }

        IEnumerator Connected(string stage)
        {
            if (!Host)
            {
                yield return Until(() => !session.Online || session.State == PlazaSession.Phase.Connected,
                    stage + " transport");
                if (!session.Online)
                {
                    // The impaired proxy also drops handshake packets. Exercise a
                    // single explicit retry via the same session entry point.
                    Debug.Log($"PLAZA retry {stage} after {session.Message}");
                    session.StartSession(false, transport);
                }
            }
            yield return Until(() => session.State == PlazaSession.Phase.Connected &&
                session.Room && session.Room.Count == clients, stage);
            Require(session.Manager.IsConnectedClient && session.Manager.IsHost == Host, "client state");
            yield return new WaitForSecondsRealtime(.55f);
            var ids = session.Manager.ConnectedClientsIds;
            string peers = Host ? string.Join(",", ids.Select(id => $"{id}:{transport.GetCurrentRtt(session.Manager.GetTransportIdFromClientId(id))}ms")) : "-";
            Debug.Log($"PLAZA {stage} isConnectedClient={session.Manager.IsConnectedClient} localClientId={Me} transport={transport.GetType().Name} members={session.Room.Count} peers={peers}");
            yield return Barrier(stage, true);
        }

        IEnumerator Spawned(int pigeons)
        {
            yield return Until(() => session.InRound && game.Player && session.Avatars.Count == clients, "draw");
            Require(session.Avatars.Values.Count(a => a.IsPigeon) == pigeons, "wrong team count");
            Require(Mine.gameObject == game.Player && Mine.IsOwner, "camera target");
            yield return Until(() => session.Avatars.Values.Where(a => a.IsPigeon)
                .Select(a => a.ReservedPerch).Where(p => p).Distinct().Count() == pigeons, "unique roof spots");
            foreach (var avatar in session.Avatars.Values)
            {
                var controls = avatar.GetComponent<HumanControls>() || avatar.GetComponent<PigeonControls>();
                Require(controls == avatar.IsOwner, "remote input enabled");
                if (trace != null)
                    Require(avatar.GetComponent<CharacterController>().enabled == (Host && !avatar.IsPigeon),
                        "controller authority at spawn");
                Require((avatar.IsPigeon ? (Behaviour)avatar.GetComponent<PigeonMotor>() :
                    avatar.GetComponent<HumanMotor>()).enabled == Host, "motor authority");
            }
            if (trace != null)
            {
                Require(FindObjectsByType<PlazaRoom>().Length == 1 &&
                    FindObjectsByType<PlazaAvatar>().Length == clients &&
                    session.Avatars.Values.Count(a => a.IsOwner) == 1, "unique room, avatars and local binding");
                trace.Draw(session);
            }
            game.PauseControls();
            string roles = string.Join(",", session.Avatars.OrderBy(p => p.Key)
                .Select(p => $"{p.Key}={(p.Value.IsPigeon ? "P" : "H")}"));
            Debug.Log($"PLAZA draw objects={session.Manager.SpawnManager.SpawnedObjects.Count} roles={roles}");
        }

        IEnumerator Walk()
        {
            var human = session.Avatars.Values.Single(a => !a.IsPigeon);
            var t = human.transform;
            var start = t.position;
            var direction = t.forward;
            float until = Now + 1;
            while (Now < until)
            {
                if (human.IsOwner) human.Drive(direction, 0, false);
                yield return null;
            }
            if (human.IsOwner) human.StopInput();
            yield return Barrier("walk-stop");
            yield return new WaitForSecondsRealtime(.55f);
            var stopped = t.position;
            yield return new WaitForSecondsRealtime(.2f);
            float distance = Vector3.Distance(start, stopped);
            Require(distance > .5f && distance < 2 && Vector3.Distance(t.position, stopped) < .05f,
                "walk displacement or stop");
            yield return Barrier("walked", true);
        }

        IEnumerator Move()
        {
            var initial = session.Avatars.ToDictionary(p => p.Key, p => p.Value.transform.position);
            var direction = Mine.transform.forward;
            if (Mine.IsPigeon) Mine.ActRpc(PlazaAvatar.Action.Jump, default);
            bool jumped = false;
            var sawJump = new HashSet<ulong>();
            float start = Now;
            while (Now - start < 2)
            {
                Mine.Drive(direction, Mine.IsPigeon ? .4f : 0, true);
                if (!Mine.IsPigeon && !jumped && Now - start > .6f)
                {
                    Mine.ActRpc(PlazaAvatar.Action.Jump, default);
                    jumped = true;
                }
                foreach (var p in session.Avatars)
                    if (!p.Value.IsPigeon && p.Value.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0).shortNameHash ==
                        Animator.StringToHash("Jump")) sawJump.Add(p.Key);
                yield return null;
            }
            Mine.StopInput();
            yield return Barrier("stop");
            if (Host)
            {
                var bodies = session.Avatars.Values.Where(a => !a.IsPigeon)
                    .Select(a => a.GetComponent<CharacterController>()).ToArray();
                float since = Now;
                float Fastest() => bodies.Max(body => Vector3.ProjectOnPlane(body.velocity, Vector3.up).magnitude);
                while (Fastest() > .1f && Now - since < 1.25f)
                    yield return null;
                Debug.Log($"PLAZA stop movers={bodies.Length} seconds={Now - since:F3} maxSpeed={Fastest():F3}");
                Require(Fastest() < .1f && Now - since < .85f, "input kept moving after stop");
            }
            else
                yield return new WaitForSecondsRealtime(.55f);
            float shortest = session.Avatars.Min(p => Vector3.Distance(initial[p.Key], p.Value.transform.position));
            var bird = session.Avatars.Values.Single(a => a.IsPigeon);
            string movements = string.Join(", ", session.Avatars.Select(p =>
                $"{p.Key} moved {Vector3.Distance(initial[p.Key], p.Value.transform.position):F2}"));
            Debug.Log($"PLAZA distances {movements}");
            Require(shortest > 1 && bird.GetComponent<PigeonMotor>().Current == PigeonMotor.Mode.Fly,
                $"movement {movements} bird {bird.GetComponent<PigeonMotor>().Current}");
            Require(sawJump.Count == clients - 1, $"jump clips {sawJump.Count}");
            Require(bird.GetComponent<Animator>().GetBool("Airborne"), "wing animation");
            yield return Barrier("flying", true);
            if (Mine.IsPigeon)
            {
                var point = Mine.transform.position + direction * 8;
                point.y = 0;
                Mine.ActRpc(PlazaAvatar.Action.Dive, point);
            }
            var motor = bird.GetComponent<PigeonMotor>();
            yield return Until(() => motor.Current == PigeonMotor.Mode.Dive, "dive");
            yield return Until(() => motor.RecoveryLeft > 0 && motor.Current == PigeonMotor.Mode.Fly, "pull up");
            yield return Barrier("recovered");
            float landBy = Now + 7;
            while (motor.Current != PigeonMotor.Mode.Ground)
            {
                Require(Now < landBy, "landing");
                if (Mine.IsPigeon) Mine.Drive(Vector3.zero, -1, false);
                yield return null;
            }
            if (Mine.IsPigeon) Mine.StopInput();
            Debug.Log($"PLAZA motion moved={clients} minimum={shortest:F2} jumps={sawJump.Count} dive=True recovery=True landed=True");
        }

        void Arrange(bool far)
        {
            if (!Host) return;
            var perch = session.Layout.PigeonPerches[0];
            int i = 0;
            foreach (var avatar in session.Avatars.Values)
            {
                var t = avatar.transform;
                if (avatar.IsPigeon)
                    avatar.GetComponent<PigeonMotor>().PerchAt(perch);
                else
                {
                    var controller = avatar.GetComponent<CharacterController>();
                    controller.enabled = false;
                    t.position = new Vector3((far ? 29 : -12) + 2 * (i % 4), 0, 23 + 2 * (i / 4));
                    ++i;
                    controller.enabled = true;
                }
                avatar.GetComponent<NetworkTransform>().Teleport(t.position, t.rotation, Vector3.one);
            }
        }

        IEnumerator InvalidVoice(float[] tone)
        {
            // A valid mono frame falsely attributed to someone else, a short
            // message, an oversized message and a frame with the wrong duration.
            if (index == 1)
            {
                var other = session.Avatars.Values.FirstOrDefault(a => !a.IsOwner && a.OwnerClientId != 0);
                using var encoder = new Opus.Encoder();
                var packet = new byte[Opus.MaxBytes];
                int size = encoder.Encode(tone, packet);
                for (int i = 0; i < 4; ++i)
                {
                    using var writer = new FastBufferWriter(200, Allocator.Temp);
                    writer.WriteValueSafe(i == 0 ? (other ? other : session.Avatars[0]).NetworkObjectId : Mine.NetworkObjectId);
                    if (i != 1) writer.WriteValueSafe((ushort)1);
                    if (i == 0) writer.WriteBytesSafe(packet, size);
                    if (i == 2) writer.WriteBytesSafe(new byte[Opus.MaxBytes + 1], Opus.MaxBytes + 1);
                    if (i == 3) writer.WriteByteSafe(0x80);
                    session.Manager.CustomMessagingManager.SendNamedMessage("hvp.voice.v1", 0, writer, NetworkDelivery.ReliableSequenced);
                }
            }
            float end = Now + .65f;
            while (Now < end)
            {
                Require(!session.Avatars.Keys.Any(session.Voice.Hearing), "unexpected voice from invalid message");
                yield return null;
            }
            yield return Barrier("invalid");
            Debug.Log("PLAZA invalid voice silent");
        }

        static float[] Tone()
        {
            var tone = new float[Opus.Samples];
            for (int i = 0; i < tone.Length; ++i)
                tone[i] = .02f * Mathf.Sin(i * 2 * Mathf.PI * 400 / Opus.Rate);
            return tone;
        }

        IEnumerator Voice()
        {
            Arrange(false);
            yield return new WaitForSecondsRealtime(.65f);
            yield return Barrier("near");
            var peers = session.Avatars.Keys.Where(id => id != Me).ToArray();
            var bird = session.Avatars.Values.Single(a => a.IsPigeon);
            var motor = bird.GetComponent<PigeonMotor>();
            yield return Until(() => motor.Current == PigeonMotor.Mode.Perch, "arrived on roof");
            yield return Barrier("roof");
            if (Mine.IsPigeon) Mine.ActRpc(PlazaAvatar.Action.Jump, default);
            yield return Until(() => motor.Current == PigeonMotor.Mode.Fly, "second takeoff");
            yield return Barrier("takeoff");
            if (Mine.IsPigeon) Mine.ActRpc(PlazaAvatar.Action.Perch, default);
            yield return Until(() => motor.Current == PigeonMotor.Mode.Perch, "re-perch");
            yield return Barrier("perched");
            Debug.Log("PLAZA perch restored");
            var voice = session.Voice;
            var tone = Tone();
            yield return InvalidVoice(tone);
            foreach (string stage in new[] { "nearby", "muted", "individual", "distant" })
            {
                voice.Muted = stage == "muted";
                if (stage == "individual") voice.Toggle(peers[0]);
                if (stage == "distant")
                {
                    voice.Toggle(peers[0]);
                    Arrange(true);
                    yield return new WaitForSecondsRealtime(.7f);
                }
                yield return Barrier(stage + "-start");
                float until = Now + 1.4f, next = Now;
                var heard = new HashSet<ulong>();
                while (Now < until)
                {
                    if (Now >= next)
                    {
                        next += .02f;
                        voice.SendFrame(tone);
                    }
                    if (Now > until - .8f)
                        foreach (ulong id in peers)
                            if (voice.Hearing(id)) heard.Add(id);
                    yield return null;
                }
                voice.StopTalking();
                int expected = stage == "nearby" ? clients - 1 : stage == "muted" ? 0 :
                    stage == "individual" ? clients - 2 : Mine.IsPigeon ? 0 : clients - 2;
                Debug.Log($"PLAZA {stage} heard={heard.Count} expected={expected}");
                Require(heard.Count == expected && !voice.Hearing(Me), stage);
                if (stage == "individual") Require(!heard.Contains(peers[0]), "individual mute");
                if (stage == "distant") Require(!heard.Contains(bird.OwnerClientId), "range");
                yield return Barrier(stage + "-end");
            }
        }
    }
}
