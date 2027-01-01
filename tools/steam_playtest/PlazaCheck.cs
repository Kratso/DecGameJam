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
    internal sealed partial class PlazaCheck : MonoBehaviour
    {
        TeamTest game;
        PlazaSession session;
        UnityTransport transport;
        int index, clients, draws;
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
            // A person playing solo keeps the preset. Only diagnostic runs can choose a seed.
            if (!args.Contains("-plazaCheck")) return;
            int seed = Array.IndexOf(args, "-crowdSeed");
            if (seed >= 0)
                Resources.Load<CrowdSettings>("PlazaCrowd").seed = int.Parse(args[seed + 1]);
            int load = Math.Max(Array.IndexOf(args, "-scoredLoad"), Array.IndexOf(args, "-busy"));
            if (load >= 0)
            {
                int players = int.Parse(args[Array.IndexOf(args, "-plazaCheck") + 3]);
                int birds = int.Parse(args[load + 1]);
                var crowd = Resources.Load<CrowdSettings>("PlazaCrowd");
                crowd.fixedPopulation = 30 + 4 * (players - birds);
                crowd.seed = 58;
            }
            if (args.Contains("-street"))
            {
                var crowd = Resources.Load<CrowdSettings>("PlazaCrowd");
                crowd.fixedPopulation = 8;
                crowd.seed = 41;
                crowd.neighbours = crowd.neighbours.Take(4).ToArray();
            }
            if (args.Contains("-kiosk") || args.Contains("-kioskDive") || args.Contains("-reactions") ||
                args.Contains("-match"))
            {
                var crowd = Resources.Load<CrowdSettings>("PlazaCrowd");
                crowd.fixedPopulation = args.Contains("-kioskDive") || args.Contains("-match") ? 1 : 4;
                crowd.seed = 45;
            }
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

        IEnumerator Until(Func<bool> ready, string condition, float seconds = 30)
        {
            float end = Now + seconds;
            while (!ready())
            {
                Require(Now < end, $"timeout {condition}, {session.State} {session.Message}");
                yield return null;
            }
        }

        // Files synchronize test stages. They also tell the guests which bodies are players, because the game
        // never does. All gameplay and voice state travels over NGO.
        IEnumerator Barrier(string stage, bool sample = false)
        {
            if (sample)
            {
                bool round = session.InRound;
                if (round)
                {
                    // Stop time on the host alone. It keeps publishing, so every peer settles on one street.
                    yield return Barrier(stage + "-ready");
                    if (Host) Time.timeScale = 0;
                    yield return new WaitForSecondsRealtime(1.2f);
                    yield return Barrier(stage + "-still");
                    Debug.Log($"PLAZA street {stage} " + string.Join(" ", session.Street.Bodies().Select(b =>
                        $"{b.body.Id}.{b.body.Generation}.{b.body.Look}.{(int)b.body.Hold}:" +
                        $"{Mathf.RoundToInt(b.transform.position.x * 100)},{Mathf.RoundToInt(b.transform.position.z * 100)}")));
                }
                else if (session.Online)
                    Require(session.Street.Count == 0 && !session.Crowd.Running && session.Crowd.People.Count == 0 &&
                        !GameObject.Find("Street"), "empty plaza between rounds");
                else
                    Require(session.Crowd.Running && session.Crowd.People.Count > 0, "solo crowd");
                trace?.Record(stage, session);
                if (round)
                {
                    yield return Barrier(stage + "-sampled");
                    Time.timeScale = 1;
                }
            }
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
            if (args.Contains("-withoutOpus"))
            {
                yield return WithoutCodec();
                Application.Quit();
                yield break;
            }
            SyntheticLobby = args.Contains("-speech") && address == "127.0.0.1";
            Require(Opus.Available() && !session.Voice.Talking, "voice startup");
            transport = session.gameObject.AddComponent<UnityTransport>();
            // Retry a lost connection acknowledgement before the host's first
            // heartbeat. These timings apply only to the local UDP harness.
            transport.ConnectTimeoutMS = 300;
            transport.HeartbeatTimeoutMS = 1400;
            transport.DisconnectTimeoutMS = 6500;
            transport.SetConnectionData(address, port, address);
            if (!Host) yield return Until(() => File.Exists(FileFor("listening", 0)), "listen");
            if (args.Contains("-scoredLoad")) PrepareLoad(args);
            if (args.Contains("-joins") && Outsider)
            {
                yield return JoinCheck();
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
            session.StartSession(Host, transport);
            if (Host) File.WriteAllText(FileFor("listening", 0), "");
            if (args.Contains("-mixed"))
            {
                yield return Connected("joined");
                yield return CheckStations();
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
            yield return Connected("joined");
            if (args.Contains("-scoredLoad"))
            {
                yield return LoadCheck(int.Parse(args[Array.IndexOf(args, "-scoredLoad") + 1]));
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
            if (args.Contains("-busy") || args.Contains("-joins"))
            {
                if (args.Contains("-joins")) yield return JoinCheck();
                else yield return BusyCheck(int.Parse(args[Array.IndexOf(args, "-busy") + 1]));
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
            if (args.Contains("-disguises"))
            {
                yield return DisguiseCheck();
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
            if (args.Contains("-street") || args.Contains("-kiosk") || args.Contains("-kioskDive") ||
                args.Contains("-marks") || args.Contains("-reactions") || args.Contains("-match"))
            {
                if (args.Contains("-marks")) yield return MarkCheck();
                else if (args.Contains("-match")) yield return MatchCheck();
                else if (args.Contains("-reactions")) yield return ReactionCheck();
                else if (args.Contains("-street")) yield return StreetCheck();
                else if (args.Contains("-kioskDive")) yield return KioskDiveCheck();
                else yield return KioskCheck();
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
            if (SyntheticLobby)
            {
                yield return SpeechCheck();
                Debug.Log($"PLAZA PASS {index}");
                Application.Quit();
                yield break;
            }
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
            var final = Humans().Select(t => t.position)
                .Select(p => $"{Mathf.RoundToInt(p.x * 100)},{Mathf.RoundToInt(p.z * 100)}");
            Debug.Log("PLAZA settled " + string.Join(" ", final));
            yield return Barrier("settled", true);
            yield return LeaveAndReturn();
            yield return BuyPaper();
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
            Require(Peers().Any(session.Voice.Hearing), "active voice before loss");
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
            yield return Until(() => session.InRound && game.Player && session.Street.Count > 0 &&
                session.Avatars.Values.Count(a => a.IsPigeon) == pigeons, "draw");
            // A guest holds the birds and itself. It has no object, owner or count for any other human.
            Require(session.Avatars.Count == (Host ? clients : pigeons + (Mine.IsPigeon ? 0 : 1)) &&
                session.Manager.SpawnManager.SpawnedObjects.Count == session.Avatars.Count + 1, "private human control");
            if (Host)
            {
                Require(session.Street.Count >= 20 + 5 * (clients - pigeons), "population");
                TellHumans();
            }
            yield return Barrier("told" + ++draws);
            Require(Humans().Length == clients - pigeons, "every human is a pedestrian");
            Require(Mine.IsPigeon || Mine.Shown && !Mine.GetComponentsInChildren<Renderer>().Any(r => r.enabled),
                "player sees the public body");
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
                    FindObjectsByType<PlazaAvatar>().Length == session.Avatars.Count &&
                    session.Avatars.Values.Count(a => a.IsOwner) == 1, "unique room, avatars and local binding");
                trace.Draw(session);
            }
            game.PauseControls();
            string birds = string.Join(",", session.Avatars.Where(p => p.Value.IsPigeon).Select(p => p.Key).OrderBy(k => k));
            Debug.Log($"PLAZA draw round={session.Street.Round} birds={birds}");
        }

        // Written by the host for the test alone, in client order.
        void TellHumans()
        {
            var ids = session.Avatars.Where(p => !p.Value.IsPigeon).OrderBy(p => p.Key)
                .Select(p => session.Street.Bodies().Single(b => b.transform == p.Value.Shown).body);
            File.WriteAllText(Path.Combine(folder, "humans"), string.Join(" ", ids.Select(b => $"{b.Id}.{b.Generation}")));
        }

        Transform[] Humans() => File.ReadAllText(Path.Combine(folder, "humans")).Split(' ')
            .Select(id => id.Split('.').Select(byte.Parse).ToArray())
            .Select(id => session.Street.Find(id[0], id[1])).Where(t => t).ToArray();

        IEnumerator LeaveAndReturn()
        {
            // The others stand by the north stalls. The first human leaves by the south street.
            Arrange(false);
            var before = File.ReadAllText(Path.Combine(folder, "humans"));
            ulong traveller = Enumerable.Range(0, clients).Select(i => (ulong)i)
                .FirstOrDefault(id => session.Avatars.TryGetValue(id, out var a) && !a.IsPigeon);
            if (Host)
            {
                var controller = session.Avatars[traveller].GetComponent<CharacterController>();
                controller.enabled = false;
                controller.transform.position = new Vector3(0, 0, -31.5f);
                controller.enabled = true;
                File.WriteAllText(Path.Combine(folder, "traveller"), traveller.ToString());
            }
            yield return new WaitForSecondsRealtime(.8f);
            yield return Barrier("at-street");
            var old = Humans()[0];
            bool me = Me == ulong.Parse(File.ReadAllText(Path.Combine(folder, "traveller")));
            Require(old && PlazaCrowd.StreetAt(old.position) == 1, "street opening");
            if (me)
            {
                Require((Mine.ToDo & PlazaAvatar.Tasks.Street) != 0 && Mine.Done == 0 && Mine.CanLeave, "street errand offered");
                // A bird or a neighbour can be in the way. A person would try again too.
                float end = Now + 60;
                bool away = false;
                while (Mine.Done == 0)
                {
                    Require(Now < end, $"street errand {Mine.Outing.Stage} {Mine.Outing.Note}");
                    if (Mine.CanLeave) Mine.ActRpc(PlazaAvatar.Action.Interact, default);
                    if (Mine.Away)
                    {
                        away = true;
                        Require(!Mine.Shown || !Host, "body left behind");
                    }
                    yield return null;
                }
                // The street is shown a moment later than the private credit.
                yield return Until(() => Mine.Shown && PlazaCrowd.Inside(Mine.Shown.position), "new body inside", 3);
                Require(away, "time out of sight");
                Require(Mine.Outing.Stage == PlazaAvatar.Stage.None && !Mine.CanLeave, "rest after the return");
                var from = Mine.Shown.position;
                float until = Now + 1.2f;
                while (Now < until)
                {
                    Mine.Drive(-from.normalized, 0, false);
                    yield return null;
                }
                Mine.StopInput();
                yield return new WaitForSecondsRealtime(.3f);
                Require(Vector3.Distance(from, Mine.Shown.position) > .3f, "walk after the return");
                File.WriteAllText(FileFor("returned", 0), "");
            }
            else
                yield return Until(() => File.Exists(FileFor("returned", 0)), "a traveller", 75);
            if (Host) TellHumans();
            yield return new WaitForSecondsRealtime(.4f);
            yield return Barrier("street-errand", true);
            var after = File.ReadAllText(Path.Combine(folder, "humans"));
            // The host hides and reuses its body. A guest must have destroyed the first one.
            Require(before.Split(' ')[0] != after.Split(' ')[0] && (Host || !old) && Humans().Length == clients - 1,
                "a new pedestrian for the same player");
            Debug.Log("PLAZA street errand completed");
        }

        // The same traveller queues among the neighbours, gives up at the counter, queues again and is served.
        IEnumerator BuyPaper()
        {
            ulong buyer = ulong.Parse(File.ReadAllText(Path.Combine(folder, "traveller")));
            bool me = Me == buyer;
            var body = Humans()[0];
            var animator = body.GetComponent<Animator>();
            var subject = session.Street.Bodies().Single(p => p.transform == body).body;
            void Trace(ushort round, int tick, PlazaStreet.Kind kind, PublicBody current)
            {
                if (kind == PlazaStreet.Kind.Change && current.Id == subject.Id && current.Generation == subject.Generation)
                    Debug.Log($"PLAZA purchase {round} {tick} {current.Id}.{current.Generation} " +
                        $"{current.Gesture}.{current.Gestures}.{current.ActionTick}.{(int)current.Hold}");
            }
            session.Street.Changed += Trace;
            int buy = Animator.StringToHash("BuyPaper"), ground = Animator.StringToHash("Ground");
            int Clip() => animator.IsInTransition(0) ? 0 : animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            bool Carried() => session.Street.Bodies().Any(b => b.transform == body &&
                (b.body.Hold & PublicBody.Pose.Carrying) != 0);
            yield return Barrier("kiosk-ready");
            var line = session.Crowd.LineAt(session.Layout.Newsstand.position);
            foreach (string part in new[] { "cancelled", "bought" })
            {
                bool saw = false, finished = false;
                float end = Now + 80, press = 0, buying = float.PositiveInfinity;
                while (!finished)
                {
                    Require(session.InRound && animator && Now < end,
                        $"kiosk {part} saw={saw} {(me && session.InRound ? Mine.AtStop.Step + " " + Mine.AtStop.Refusal : "")}");
                    // Stands in for walking there. The host alone knows where the line ends.
                    if (Host && session.Avatars[buyer] is var seat && seat.AtStop.Step == PlazaAvatar.Step.None &&
                        !File.Exists(FileFor(part, 0)) && !File.Exists(FileFor("joined-" + part, 0)) &&
                        line.Count > 0 && line.HasRoom(false) &&
                        Vector3.Distance(seat.transform.position, line.Tail) > .8f)
                    {
                        // A local buyer can press E in this same frame. Stage both halves of
                        // the body before the host checks for displacement on the next tick.
                        StandAt(seat, line.Tail);
                    }
                    if (me)
                    {
                        if (Mine.AtStop.Step == PlazaAvatar.Step.InLine && !File.Exists(FileFor("joined-" + part, 0)))
                            File.WriteAllText(FileFor("joined-" + part, 0), "");
                        if (Mine.Available == PlazaAvatar.Offer.Line && Now > press && !File.Exists(FileFor("joined-" + part, 0)))
                        {
                            press = Now + .3f;
                            // One press, received twice.
                            Mine.ActRpc(PlazaAvatar.Action.Interact, default);
                            Mine.ActRpc(PlazaAvatar.Action.Interact, default);
                        }
                        // Leave everybody time to see it start. The paper changes hands after 1.1 seconds.
                        if (Mine.AtStop.Step == PlazaAvatar.Step.Buying)
                            buying = Mathf.Min(buying, Now);
                        bool stop = part == "cancelled" && Now - buying > .4f;
                        Mine.Drive(stop ? Vector3.back : Vector3.zero, 0, false);
                        if (part == "cancelled")
                            Require((Mine.Done & PlazaAvatar.Tasks.Paper) == 0, "credit before the paper changed hands");
                    }
                    saw |= Clip() == buy;
                    if (me && saw && Mine.AtStop.Step == PlazaAvatar.Step.None && File.Exists(FileFor("joined-" + part, 0)))
                    {
                        Mine.StopInput();
                        File.WriteAllText(FileFor(part, 0), "");
                    }
                    finished = saw && File.Exists(FileFor(part, 0)) && Clip() == ground;
                    yield return null;
                }
                if (part == "bought")
                    yield return Until(Carried, "a paper in the hand", 3);
                else
                    Require(!Carried(), "no paper after giving up");
                if (me)
                    Require((Mine.Done & PlazaAvatar.Tasks.Paper) != 0 == (part == "bought"), "private credit " + part);
                yield return Barrier("kiosk-" + part);
            }
            yield return Barrier("kiosk", true);
            session.Street.Changed -= Trace;
            Debug.Log("PLAZA kiosk cancelled once and bought once");
        }

        IEnumerator Walk()
        {
            var t = Humans().Single();
            var start = t.position;
            var direction = t.forward;
            float until = Now + 1;
            while (Now < until)
            {
                if (!Mine.IsPigeon) Mine.Drive(direction, 0, false);
                yield return null;
            }
            if (!Mine.IsPigeon) Mine.StopInput();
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
            var bird = session.Avatars.Values.Single(a => a.IsPigeon);
            var movers = Humans().Append(bird.transform).ToArray();
            var initial = movers.Select(t => t.position).ToArray();
            var direction = Mine.Shown.forward;
            // A human's jump would give them away. The host must ignore it.
            Mine.ActRpc(PlazaAvatar.Action.Jump, default);
            int jump = Animator.StringToHash("Jump");
            float start = Now;
            while (Now - start < 2)
            {
                Mine.Drive(direction, Mine.IsPigeon ? .4f : 0, true);
                foreach (var t in movers)
                    Require(t == bird.transform || t.GetComponent<Animator>().GetCurrentAnimatorStateInfo(0)
                        .shortNameHash != jump, "human jumped online");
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
            var distances = movers.Select((t, i) => Vector3.Distance(initial[i], t.position)).ToArray();
            float shortest = distances.Min();
            string movements = string.Join(", ", distances.Select(d => d.ToString("F2")));
            Debug.Log($"PLAZA distances {movements}");
            Require(shortest > 1 && bird.GetComponent<PigeonMotor>().Current == PigeonMotor.Mode.Fly,
                $"movement {movements} bird {bird.GetComponent<PigeonMotor>().Current}");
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
            Debug.Log($"PLAZA motion moved={clients} minimum={shortest:F2} dive=True recovery=True landed=True");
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
            // A valid mono frame that names another speaker, a short message, an
            // oversized message and a frame with the wrong duration.
            if (index == 1)
            {
                using var encoder = new Opus.Encoder();
                var packet = new byte[Opus.MaxBytes];
                int size = encoder.Encode(tone, packet);
                for (int i = 0; i < 4; ++i)
                {
                    using var writer = new FastBufferWriter(200, Allocator.Temp);
                    if (i == 0) writer.WriteValueSafe(0ul);
                    if (i == 1) writer.WriteByteSafe(1);
                    else writer.WriteValueSafe((ushort)1);
                    if (i == 0) writer.WriteBytesSafe(packet, size);
                    if (i == 2) writer.WriteBytesSafe(new byte[Opus.MaxBytes + 1], Opus.MaxBytes + 1);
                    if (i == 3) writer.WriteByteSafe(0x80);
                    session.Manager.CustomMessagingManager.SendNamedMessage(ProximityVoice.Channel, 0, writer, NetworkDelivery.ReliableSequenced);
                }
            }
            float end = Now + .65f;
            while (Now < end)
            {
                Require(!Peers().Any(session.Voice.Hearing), "unexpected voice from invalid message");
                yield return null;
            }
            yield return Barrier("invalid");
            Debug.Log("PLAZA invalid voice silent");
        }

        ulong[] Peers() => Enumerable.Range(0, session.Room.Count).Select(i => session.Room[i].ClientId)
            .Where(id => id != Me).ToArray();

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
            var peers = Peers();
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
