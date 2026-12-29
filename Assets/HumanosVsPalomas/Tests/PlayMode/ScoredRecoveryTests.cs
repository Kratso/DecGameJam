using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas.PlayTests
{
    public sealed partial class PlazaPlayTests
    {
        IEnumerator RecoveryPair(System.Func<PlazaSession, IEnumerator> scenario)
        {
            var host = game.Session;
            var server = host.gameObject.AddComponent<UnityTransport>();
            ushort port;
            using (var socket = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
                port = (ushort)((IPEndPoint)socket.Client.LocalEndPoint).Port;
            server.SetConnectionData("127.0.0.1", port);
            host.StartSession(true, server);
            var guest = new GameObject("Recovery guest").AddComponent<PlazaSession>();
            try
            {
                guest.Setup(game, host.Layout);
                var client = guest.gameObject.AddComponent<UnityTransport>();
                client.SetConnectionData("127.0.0.1", port);
                guest.StartSession(false, client);
                yield return scenario(guest);
                // Let NGO disconnect before Unity destroys the guest's transport.
                if (guest.Online)
                {
                    guest.Leave();
                    yield return Until(() => !guest.Online, 6);
                }
            }
            finally
            {
                guest.enabled = true;
                if (guest.Online) guest.Leave();
                Object.Destroy(guest.gameObject);
            }
            yield return null;
        }

        IEnumerator StartRecoveryDraw(PlazaSession guest, bool hostBird, bool stall = false)
        {
            var room = game.Session.Room;
            yield return Until(() => guest.State == PlazaSession.Phase.Connected &&
                guest.Room && guest.Room.Count == 2 && room.Count == 2, 8);
            Assert.IsFalse(room.CanStart);
            guest.Room.ReadyRpc(true);
            yield return Until(() => room.CanStart, 4);
            int seed = 1;
            while ((new System.Random(seed).Next(2) == 1) != hostBird) ++seed;
            room.Shuffle = new System.Random(seed);
            // Keep NGO pumping, but withhold PlazaStreet.Tick's Bound acknowledgement.
            guest.enabled = !stall;
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            int population = settings.fixedPopulation;
            try
            {
                settings.fixedPopulation = 1;
                Assert.IsTrue(room.StartMatch());
            }
            finally { settings.fixedPopulation = population; }
            Assert.AreEqual(hostBird, game.Session.Avatars[0].IsPigeon);
            if (stall) yield break;
            yield return Until(() => room.State.Stage == Phase.Playing && guest.InRound &&
                guest.Room.State.Stage == Phase.Playing && guest.Street.Ready, 10);
            game.PauseControls();
        }

        static List<Object> RecoveryActors(params PlazaSession[] peers)
        {
            var actors = new List<Object>();
            foreach (var peer in peers)
            {
                foreach (var avatar in peer.Avatars.Values) actors.Add(avatar.gameObject);
                foreach (var (_, shown) in peer.Street.Bodies())
                    if (shown) actors.Add(shown.gameObject);
            }
            Assert.IsNotEmpty(actors);
            return actors;
        }

        static void CheckRecovery(PlazaSession peer)
        {
            Assert.IsNull(peer.Live);
            Assert.IsFalse(peer.InRound || peer.Street.Open || peer.Street.Ready);
            Assert.Zero(peer.Street.Count);
            Assert.IsEmpty(peer.Avatars);
            Assert.IsFalse(peer.Voice.Talking);
            if (!peer.Online)
            {
                Assert.IsFalse(peer.Room);
                Assert.IsFalse(peer.Manager.IsListening);
                Assert.AreEqual(ProximityVoice.Channel, peer.Voice.ActiveChannel);
                return;
            }
            Assert.IsFalse(peer.Room.State.Active || peer.Room.CanStart);
            Assert.AreEqual(Result.None, peer.Room.State.Outcome);
            for (int i = 0; i < peer.Room.Count; i++) Assert.IsFalse(peer.Room.IsReady(i));
            foreach (var line in peer.Crowd.Lines) Assert.Zero(line.Count);
        }

        [UnityTest]
        public IEnumerator ScoredRecoveryLoadingTimeout() => RecoveryPair(TimeoutAndReturn);

        IEnumerator TimeoutAndReturn(PlazaSession guest)
        {
            var host = game.Session;
            yield return StartRecoveryDraw(guest, false, true);
            float start = Time.unscaledTime;
            var match = host.Live.Match;
            yield return Until(() => guest.Street.Open && guest.InRound, 5);
            var actors = RecoveryActors(host, guest);
            Assert.AreEqual(Phase.Loading, match.Stage);
            yield return Until(() => !host.InRound, 25);
            Assert.GreaterOrEqual(Time.unscaledTime - start, 20f);
            guest.enabled = true;
            yield return Until(() => !guest.InRound && !guest.Street.Open && guest.Avatars.Count == 0, 5);
            yield return null;
            Assert.AreEqual(Stop.LoadTimeout, match.AbortedBy);
            Assert.AreEqual(Result.None, match.Outcome);
            foreach (var peer in new[] { host, guest })
            {
                Assert.AreEqual(Stop.LoadTimeout, peer.Room.State.Stop);
                Assert.AreEqual(2, peer.Room.Count);
                CheckRecovery(peer);
            }
            foreach (var actor in actors) Assert.IsFalse(actor);
        }

        [UnityTest]
        public IEnumerator ScoredRecoveryGuestLossRedrawAndHostLoss() => RecoveryPair(RedrawAfterDeparture);

        IEnumerator RedrawAfterDeparture(PlazaSession guest)
        {
            var host = game.Session;
            yield return StartRecoveryDraw(guest, false);
            var old = host.Live.Match;
            ulong bird = guest.Manager.LocalClientId;
            var actors = RecoveryActors(host, guest);
            customer = host.Avatars[0];
            // Put the buyer in earshot of the perch and prime real Opus playback.
            Place(customer, host.Avatars[bird].transform.position + Vector3.right * 2);
            host.Voice.SendFrame(new float[Opus.Samples]);
            yield return Until(() => guest.Voice.Hearing(0), 3);
            kiosk = Crowd.Lines[(int)Errand.Paper];
            Place(customer, kiosk.Tail);
            Ask(1);
            Assert.Greater(customer.AtStop.Ticket, 0);
            var buyer = kiosk.At(kiosk.Count - 1);
            Assert.AreEqual(customer.AtStop.Ticket, buyer.Ticket);
            var device = new TestMicrophone { Available = true };
            var voice = host.Voice.ForDraw(old, device);
            string channel = host.Voice.ActiveChannel;
            host.Voice.Muted = true;
            voice.Tick(old.Id, true, false, true, true);
            Assert.IsTrue(host.Voice.Talking);
            int ends = 0, impacts = 0, changes = 0;
            old.Ended += () => ends++;
            old.ImpactResolved += _ => impacts++;
            host.Street.Changed += (_, _, _, _) => changes++;
            guest.Manager.Shutdown(true);
            yield return Until(() => !guest.Online && host.Room.Count == 1 && !host.InRound, 8);
            yield return null;
            CheckRecovery(host);
            CheckRecovery(guest);
            Assert.IsFalse(guest.Voice.Hearing(0));
            Assert.IsFalse(Object.FindAnyObjectByType<VoiceSpeaker>());
            Assert.AreEqual(Stop.Departure, host.Room.State.Stop);
            Assert.AreEqual(Stop.Departure, old.AbortedBy);
            Assert.AreEqual(Result.None, old.Outcome);
            Assert.Zero(buyer.Ticket);
            Assert.AreEqual(1, device.Closes);
            Assert.IsFalse(voice.CanRelay(old.Id, bird, 0));
            foreach (var actor in actors) Assert.IsFalse(actor);

            int previous = changes;
            guest.StartSession(false, guest.GetComponent<UnityTransport>());
            yield return StartRecoveryDraw(guest, true);
            var next = host.Live.Match;
            Assert.AreNotEqual(old.Id, next.Id);
            Assert.AreNotEqual(channel, host.Voice.ActiveChannel);
            Assert.IsTrue(host.Voice.Muted);
            Assert.AreEqual(previous, changes);
            var dive = new Dive(old.Id, bird, 1);
            old.Step(old.Id, old.Deadline, new[] { new Impact(dive, Contact.Human, 0) });
            Assert.AreEqual(Rejection.WrongRound, next.Release(dive));
            Assert.AreEqual(1, ends);
            Assert.Zero(impacts);
            var pigeon = host.Avatars[0];
            var motor = pigeon.GetComponent<PigeonMotor>();
            void Jump(ushort draw) => pigeon.RequestRpc(draw, 1, host.Manager.ServerTime.Tick,
                PlazaAvatar.Action.Jump, default, PlazaAvatar.Offer.None);
            Jump(old.Id);
            Assert.AreEqual(PigeonMotor.Mode.Perch, motor.Current);
            Jump(next.Id);
            Assert.AreEqual(PigeonMotor.Mode.Fly, motor.Current);
            var human = host.Avatars[guest.Manager.LocalClientId];
            Assert.Zero(human.AtStop.Ticket);
            Assert.IsFalse(human.Carrying);
            // The new human already owns a fresh card. Every progress field must be reset.
            var assigned = next.ForOwner(guest.Manager.LocalClientId).Assigned;
            Assert.AreNotEqual(Errands.None, assigned);
            Assert.AreEqual(new Score { Assigned = assigned }, human.Own);
            // Force a reliable hide event and prove only the new listener receives it.
            bool hidden = false;
            host.Street.Changed += (id, _, kind, _) =>
                hidden |= id == next.Id && kind == PlazaStreet.Kind.Hide;
            human.Body.SetActive(false);
            yield return Until(() => hidden, 3);
            Assert.AreEqual(previous, changes);
            human.Body.SetActive(true);
            actors = RecoveryActors(host, guest);
            host.Manager.Shutdown(true);
            yield return Until(() => !host.Online && !guest.Online, 8);
            yield return null;
            StringAssert.Contains("Disconnected from the host", guest.Message);
            Assert.AreEqual(Result.None, next.Outcome);
            Assert.IsTrue(game.MenuOpen && !game.Player);
            CheckRecovery(guest);
            CheckRecovery(host);
            foreach (var actor in actors) Assert.IsFalse(actor);
        }
    }
}
