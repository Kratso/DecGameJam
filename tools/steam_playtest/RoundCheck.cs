// Copied into the detached verification player only. Real NGO delivery, synthetic ticks and body motion.
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class RoundCheck : MonoBehaviour
    {
        const string Channel = "check.round";
        readonly Queue<string> inbox = new();
        PlazaSession session;
        bool host;
        ushort port;
        ulong other;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-roundCheck");
            if (at < 0) return;
            var probe = new GameObject("Round check").AddComponent<RoundCheck>();
            probe.host = args[at + 1] == "host";
            probe.port = ushort.Parse(args[at + 2]);
        }

        static void Require(bool ok, string detail)
        {
            if (ok) return;
            Debug.LogError("ROUND FAIL " + detail);
            Application.Quit(2);
            throw new InvalidOperationException(detail);
        }

        IEnumerator WaitFor(Func<bool> done, string stage)
        {
            float until = Time.realtimeSinceStartup + 20;
            while (!done())
            {
                Require(Time.realtimeSinceStartup < until, "timeout " + stage);
                yield return null;
            }
        }

        void Send(string message)
        {
            using var writer = new FastBufferWriter(512, Allocator.Temp);
            writer.WriteValueSafe(message);
            session.Manager.CustomMessagingManager.SendNamedMessage(Channel, other, writer,
                NetworkDelivery.ReliableSequenced);
        }

        void Receive(ulong sender, FastBufferReader reader)
        {
            Require(host ? session.Room && session.Room.Count == 2 && sender == session.Room[1].ClientId :
                sender == NetworkManager.ServerClientId, "unexpected sender");
            reader.ReadValueSafe(out string message);
            inbox.Enqueue(message);
        }

        IEnumerator Expect(string expected)
        {
            yield return WaitFor(() => inbox.Count > 0, expected);
            Require(inbox.Dequeue() == expected, "expected " + expected);
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            Application.targetFrameRate = 60;
            yield return null;
            yield return null;
            session = FindAnyObjectByType<TeamTest>().Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            session.StartSession(host, transport);
            var messages = session.Manager.CustomMessagingManager;
            messages.RegisterNamedMessageHandler(Channel, Receive);
            yield return WaitFor(() => session.State == PlazaSession.Phase.Connected &&
                session.Room && session.Room.Count == 2, "two seats");
            other = host ? session.Room[1].ClientId : NetworkManager.ServerClientId;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-errands") >= 0)
                yield return ErrandPair();
            else if (Array.IndexOf(Environment.GetCommandLineArgs(), "-awnings") >= 0)
                yield return AwningPair();
            else
                yield return host ? Host() : Guest();
            Require(inbox.Count == 0, "unexpected message");
            messages.UnregisterNamedMessageHandler(Channel);
            Debug.Log("ROUND PASS");
            Application.Quit();
        }

        // Two deterministic permutations exercise a real shuffle without adding a live override.
        sealed class Order : System.Random
        {
            readonly int pick;

            public Order(int draw) => pick = draw % 2;
            public override int Next(int maximum) => pick;
        }

        static string Role(Recap own) => own.Bird ? "bird" : "human";

        static string Receipt(ushort id, Recap own) =>
            $"owner {id} {Role(own)} {own.Paper} {own.Eliminated} {own.Hits} {own.Mistakes} " +
            $"{own.Misses} {own.LastImpact} {own.AttackAt}";

        void SweepDive(MatchRound game, int draw, ulong bird, ulong human)
        {
            // A 20 m line reaches the buyer on tick 33. Two draws put a crossing
            // neighbour in the way. On the final draw a solid shields the buyer.
            var cover = new GameObject("Round check cover").AddComponent<BoxCollider>();
            var actor = Instantiate(session.Pigeon);
            try
            {
                var motor = actor.GetComponent<PigeonMotor>();
                motor.PerchAt(session.Perches[0]);
                var roofs = new RoundRoofs(game, session.Perches, new Dictionary<ulong, PigeonMotor> { [bird] = motor });
                Require(game.PerchOf(bird) == 0 && roofs.TakeOff(game.Id, bird), "initial takeoff");
                cover.transform.position = Vector3.up;
                cover.size = new Vector3(.72f, 2, 1);
                cover.enabled = draw == 4;
                Physics.SyncTransforms();
                var dives = new RoundDives(game, new DiveSweep(Physics.defaultPhysicsScene, new[] { cover }));
                var aim = Vector3.up * .895f;
                var feet = aim + new Vector3(-16, 12, 0) - Vector3.up * .185f;
                var dive = new Dive(game.Id, bird, 1);
                motor.transform.position = feet;
                Require(dives.Release(dive, motor.Current, motor.transform.position, 0, aim) == Rejection.None, "release");
                var buyer = new DiveBody(1, 1, human, Vector3.zero, Vector3.zero);
                var people = new DiveBody[draw == 2 || draw == 3 ? 2 : 1];
                people[0] = buyer;
                for (int tick = 1; tick <= PublicBody.PaperTicks; ++tick)
                {
                    bool transfer = tick == PublicBody.PaperTicks;
                    if (people.Length == 2)
                    {
                        var from = new Vector3(-.25f, 0, -1);
                        people[1] = new DiveBody(2, 1, null, from, transfer ? from + Vector3.forward * 2 : from);
                    }
                    dives.Step(game.Starts + tick, people, transfer && draw != 4 ? new[] { human } : null);
                    Require(game.ForOwner(bird).LastImpact == (transfer ? 1 : 0), "impact timing");
                }
                Require(dives.ActiveCount == 0, "flight cleanup");
                if (draw == 3)
                {
                    long contact = game.Now, until = game.ForOwner(bird).AttackAt;
                    int slot = game.PerchOf(bird) ?? -1;
                    Require(slot == 0 && motor.Perch == session.Perches[slot], "forced return");
                    game.SetMenu(game.Id, bird, true);
                    game.Step(game.Id, until - 1);
                    game.SetMenu(game.Id, bird, false);
                    Require(!roofs.TakeOff(game.Id, bird) && !game.CanMove(bird), "early escape");
                    game.Step(game.Id, until);
                    Require(roofs.TakeOff(game.Id, bird) && motor.Current == PigeonMotor.Mode.Fly, "unlock");
                    Debug.Log($"ROUND roof {game.Id} {slot} {contact} {game.Now}");
                }
                else Require(motor.Current == PigeonMotor.Mode.Fly, "unexpected return");
            }
            finally
            {
                Destroy(actor.gameObject);
                Destroy(cover.gameObject);
            }
        }

        IEnumerator Host()
        {
            ulong me = NetworkManager.ServerClientId;
            var lobby = new RoundLobby();
            Require(lobby.Join(me) && lobby.Join(other), "join");
            long tick = 100;
            for (int draw = 1; draw <= 4; ++draw)
            {
                var mode = draw == 1 ? RoundLobby.Limit.StartingHumans :
                    draw == 2 ? RoundLobby.Limit.Fixed : RoundLobby.Limit.Unlimited;
                Require(lobby.Configure(1, mode, draw == 2 ? 1 : 0), "rules");
                yield return Expect($"ready {draw}");
                Require(lobby.SetReady(me, true) && lobby.SetReady(other, true) &&
                    lobby.Draw(tick, new Order(draw)), "draw");
                var game = lobby.Current;
                int ends = 0;
                game.Ended += () => ++ends;
                ushort id = game.Id;
                bool hostBird = game.ForOwner(me).Bird;
                ulong bird = hostBird ? me : other;
                ulong human = hostBird ? other : me;
                Debug.Log($"ROUND role {id} {Role(game.ForOwner(me))}");
                Send($"role {id} {Role(game.ForOwner(other))}");
                Require(game.Loaded(id, me, tick), "host loaded");
                yield return Expect($"loaded {id}");
                Require(game.Loaded(id, other, tick + 1), "guest loaded");
                game.Step(id, game.Starts);
                Send($"play {id}");
                yield return Expect($"input {id} " + (hostBird ? "wait" : "dive"));

                // One dive at the kiosk, then a later draw with an old credit in flight.
                if (draw > 1)
                {
                    Require(!game.TakeOff((ushort)(id - 1), bird), "stale takeoff");
                    game.Step((ushort)(id - 1), game.Deadline, completed: new[] { human });
                }
                Require(game.ForOwner(bird).AttackAt == 0 && !game.ForOwner(human).Paper &&
                    game.Mistakes == 0 && game.PerchOf(human) == null, "dirty draw");
                SweepDive(game, draw, bird, human);
                game.Step(id, game.Deadline, completed: new[] { human });
                Require(game.Stage == Phase.Finished, "missing result");
                string result = $"result {id} {game.Outcome} {game.Starts} {game.Now} {game.Mistakes} " +
                    (game.Limit?.ToString() ?? "unlimited");
                Debug.Log("ROUND " + result);
                Debug.Log("ROUND " + Receipt(id, game.ForOwner(me)));
                Send(result);
                Send(Receipt(id, game.ForOwner(other)));
                yield return Expect($"seen {id}");
                tick = game.Now + 1;
                lobby.ReturnToLobby();
                Require(ends == 1 && game.PerchOf(bird) == null && lobby.Current == null &&
                    lobby.DrawBlock == RoundLobby.Block.NotReady, "draw teardown");
                Send($"reset {id}");
                yield return Expect($"reset-seen {id}");
                Debug.Log($"ROUND reset {id}");
            }
            Send("done");
            yield return WaitFor(() => session.Room && session.Room.Count == 1, "guest departure");
        }

        IEnumerator Guest()
        {
            for (int draw = 1; draw <= 4; ++draw)
            {
                Send($"ready {draw}");
                yield return WaitFor(() => inbox.Count > 0, "role");
                var role = inbox.Dequeue();
                Require(role == $"role {draw} human" || role == $"role {draw} bird", "private role");
                Debug.Log("ROUND " + role);
                Send($"loaded {draw}");
                yield return Expect($"play {draw}");
                Send($"input {draw} " + (role.EndsWith("bird") ? "dive" : "wait"));
                yield return WaitFor(() => inbox.Count >= 2, "result and recap");
                Debug.Log("ROUND " + inbox.Dequeue());
                Debug.Log("ROUND " + inbox.Dequeue());
                Send($"seen {draw}");
                yield return Expect($"reset {draw}");
                Debug.Log($"ROUND reset {draw}");
                Send($"reset-seen {draw}");
            }
            yield return Expect("done");
            session.Leave();
            yield return WaitFor(() => !session.Online, "leave");
        }
    }
}
