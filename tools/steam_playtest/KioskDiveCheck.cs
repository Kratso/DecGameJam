// Detached loopback check. The host scripts the approach, but the normal queue,
// pedestrian visit and private task state determine whether the purchase completed.
using System.Collections;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        const string DiveChannel = "check.kiosk-dive";

        IEnumerator KioskDiveCheck()
        {
            for (ushort draw = 1; draw <= 6; ++draw)
            {
                yield return KioskDiveAt(draw, PublicBody.PaperTicks - 1 + (draw - 1) / 2);
                if (Host) session.Room.ReturnToLobby();
                yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open, "dive reset");
                Require(Kiosk.Count == 0 && session.Crowd.People.Count == 0, "leaked visit");
                yield return Barrier($"dive-reset-{draw}");
            }
            yield return CloseSession("kiosk-dive-offline");
        }

        static string DiveReceipt(MatchRound match, ulong client)
        {
            var own = match.ForOwner(client);
            string recap = own.Bird ? $"bird {own.Hits} {own.LastImpact} {own.AttackAt}" :
                $"buyer {own.Eliminated} {own.Paper}";
            return $"{match.Id} {match.Outcome} {match.Now} {recap}";
        }

        IEnumerator KioskDiveAt(ushort draw, int impactAge)
        {
            var clock = session.Manager.NetworkTickSystem;
            var messages = session.Manager.CustomMessagingManager;
            var street = session.Street;
            MatchRound match = null;
            RoundDives dives = null;
            PlazaAvatar buyer = null;
            Walker front = null;
            ulong bird = 0;
            PublicBody visit = default;
            var previous = Vector3.zero;
            string receipt = null, serving = null;
            bool hidden = false, paid = false;
            uint hostTicket = 0;

            void Receive(ulong sender, FastBufferReader reader)
            {
                Require(sender == NetworkManager.ServerClientId && receipt == null, "unexpected dive receipt");
                reader.ReadValueSafe(out string value);
                Require(value.StartsWith($"{draw} "), "stale dive receipt");
                receipt = value;
            }

            // Both processes follow the public visit independently of the owner's task state.
            void Observe(ushort round, int tick, PlazaStreet.Kind kind, PublicBody body)
            {
                string key = $"{body.Id}.{body.Generation}";
                if (kind == PlazaStreet.Kind.Change && body.KioskPlace == 1 && body.Gestures != 0 &&
                    body.Gesture == 0 && body.ActionTick == tick)
                {
                    Require(round == draw && serving == null, "unexpected service");
                    serving = key;
                    Debug.Log($"KDR serve {round} {key} {tick}");
                }
                if (key != serving) return;
                if (kind == PlazaStreet.Kind.Change && (body.Hold & PublicBody.Pose.Carrying) != 0)
                {
                    paid = true;
                    Debug.Log($"KDR transfer {round} {key} {tick}");
                }
                if (kind == PlazaStreet.Kind.Hide)
                {
                    hidden = true;
                    Debug.Log($"KDR hide {round} {key} {tick}");
                }
            }

            void Resolve(Impact hit)
            {
                Require(hit.Kind == Contact.Human && hit.Target == buyer.Player && buyer.Alive &&
                    front.Ticket == hostTicket && match.Now == front.ServiceTick + impactAge, "wrong counter impact");
                buyer.EndLife();
                Require(!buyer.Alive && !buyer.Carrying && !buyer.Body.activeSelf && front.Ticket == 0 &&
                    !session.Crowd.People.Contains(front) && Kiosk.Count == 0, "impact left a live visit");
            }

            // Subscribe on either side of PlazaStreet.Publish so even multiple host ticks
            // in one frame process contact before service and read the actual grant after it.
            void BeforePublish()
            {
                if (front == null || front.ServiceTick == 0 || match.Stage != Phase.Playing) return;
                int tick = clock.LocalTime.Tick;
                var feet = front.Actor.transform.position;
                if (tick - front.ServiceTick == impactAge - 2)
                {
                    var aim = feet + Vector3.up * 1.2f;
                    var start = aim - Kiosk.Face * 1.6f + Vector3.up * (1.2f - .185f);
                    Require(dives.Release(new Dive(draw, bird, 1), PigeonMotor.Mode.Fly, start, 0, aim) ==
                        Rejection.None, "kiosk release rejected");
                    Debug.Log($"KDR launch {draw} {visit.Id}.{visit.Generation} {tick} {hostTicket}");
                }
                var body = new DiveBody(visit.Id, visit.Generation, buyer.Player, previous, feet);
                previous = feet;
                dives.Step(tick, new[] { body });
            }

            void AfterPublish()
            {
                if (front == null || buyer.Done != PlazaAvatar.Tasks.Paper || match.ForOwner(buyer.Player).Paper) return;
                int tick = session.Crowd.HostTick;
                Require(front.Bought && buyer.Carrying && match.TryCreditPaper(draw, tick, buyer.Player),
                    "unconfirmed paper credit");
                Debug.Log($"KDR credit {draw} {tick}");
            }

            void Grant(PlazaAvatar.Tasks from, PlazaAvatar.Tasks to) => Debug.Log($"KDR grant {draw} {from} {to}");

            if (Host)
            {
                Time.timeScale = 0;
                clock.Tick += BeforePublish;
                DrawPair(draw % 2 == 1);
                clock.Tick += AfterPublish;
            }
            else messages.RegisterNamedMessageHandler(DiveChannel, Receive);
            yield return Until(() => street.Ready && game.Player && Mine.Shown, "dive draw");
            game.PauseControls();
            Require(street.Round == draw && Mine.Done == 0 && Mine.Alive, "stale dive state");
            street.Changed += Observe;
            var progress = MyProgress;
            progress.OnValueChanged += Grant;
            try
            {
                if (Host)
                {
                    ThinLine(0);
                    StandAt(Kiosk.Slot(0));
                }
                yield return Request("dive", 1);
                // Keep the owner's observation independent of the host ledger even
                // on draws where the host also happens to be the buyer.
                uint ownerTicket = Mine.AtStop.Ticket;
                yield return Barrier(Stage("ticket"));
                if (Host)
                {
                    buyer = Shopper;
                    bird = session.Avatars.Values.Single(a => a.IsPigeon).Player;
                    visit = street.Bodies().Single(p => p.transform == buyer.Body.transform).body;
                    long now = clock.LocalTime.Tick;
                    long ready = now - CountdownTicks;
                    match = new MatchRound(draw, ready, new[] { bird, buyer.Player }, 1, null);
                    match.Loaded(draw, bird, ready);
                    match.Loaded(draw, buyer.Player, ready);
                    match.Step(draw, now);
                    match.ImpactResolved += Resolve;
                    dives = new RoundDives(match, new DiveSweep(session.Layout.gameObject.scene.GetPhysicsScene(),
                        session.Layout.GetComponentsInChildren<Collider>()));
                    front = Kiosk.At(0);
                    previous = front.Actor.transform.position;
                    hostTicket = front.Ticket;
                    Require(hostTicket != 0 && front.Actor == buyer.Body && front.Guided, "wrong buyer");
                    Time.timeScale = 1;
                    yield return Until(() => match.Stage == Phase.Finished, "counter impact", 10);
                    receipt = DiveReceipt(match, Me);
                    using var writer = new FastBufferWriter(256, Allocator.Temp);
                    writer.WriteValueSafe(DiveReceipt(match, session.Room[1].ClientId));
                    messages.SendNamedMessage(DiveChannel, session.Room[1].ClientId, writer,
                        NetworkDelivery.ReliableSequenced);
                }

                yield return Until(() => receipt != null && hidden && (Mine.IsPigeon ||
                    !Mine.Alive && !Mine.Shown && Mine.AtStop.Ticket == 0 && (!paid || Mine.Done != 0)), "dive receipt");
                Debug.Log($"KDR result {receipt}");
                if (Mine.IsPigeon)
                {
                    Require(ownerTicket == 0 && Mine.AtStop.Equals(default) &&
                        Mine.ToDo == 0 && Mine.Done == 0 && (Host || !Shopper),
                        "observer received a private visit");
                    Debug.Log($"KDR bird {draw} private=0");
                }
                else Debug.Log($"KDR buyer {draw} {ownerTicket} {Mine.Alive} {Mine.Done} {Mine.AtStop.Ticket}");
                yield return Barrier(Stage("scored"));
            }
            finally
            {
                progress.OnValueChanged -= Grant;
                street.Changed -= Observe;
                if (Host)
                {
                    clock.Tick -= BeforePublish;
                    clock.Tick -= AfterPublish;
                    if (match != null) match.ImpactResolved -= Resolve;
                    Time.timeScale = 1;
                }
                else messages.UnregisterNamedMessageHandler(DiveChannel);
            }
        }
    }
}
