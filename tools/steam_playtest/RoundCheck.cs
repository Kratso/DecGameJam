// Copied into the detached verification player only. Real NGO delivery, synthetic host ticks and contacts.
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
    internal sealed class RoundCheck : MonoBehaviour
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
                var dive = new Dive(id, bird, 1);
                Require(game.Release(dive) == Rejection.None, "release");
                if (draw > 1)
                    game.Step((ushort)(id - 1), game.Deadline, completed: new[] { human });
                var contact = draw == 1 ? new Impact(dive, Contact.Human, human) :
                    draw == 4 ? new Impact(dive, Contact.Miss) : new Impact(dive, Contact.Neighbour, 257);
                game.Step(id, game.Starts + 33, new[] { contact }, draw == 4 ? null : new[] { human });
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
            }
            yield return Expect("done");
            session.Leave();
            yield return WaitFor(() => !session.Online, "leave");
        }
    }
}
