// Compiled only in the detached verification player. Files synchronize stages, never identities.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        ErrandLine Kiosk => session.Crowd.Lines[(int)Errand.Paper];
        PlazaAvatar Shopper => session.Avatars.Values.SingleOrDefault(a => !a.IsPigeon);
        string Stage(string label) => $"t3-{session.Street.Round}-{label}";

        NetworkVariable<PlazaAvatar.Tasks> MyProgress => (NetworkVariable<PlazaAvatar.Tasks>)typeof(PlazaAvatar)
            .GetField("done", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(Mine);

        static void PurchaseEvent(ushort round, int tick, PlazaStreet.Kind kind, PublicBody b)
        {
            if (kind == PlazaStreet.Kind.Change)
                Debug.Log($"T3 event {round} {tick} {b.Id}.{b.Generation} {b.KioskPlace} " +
                    $"{(int)b.Hold} {b.Gesture} {b.Gestures} {b.ActionTick}");
        }

        // The host alone stages positions. Both copies log what the ordinary game received.
        void StandAt(Vector3 point) => StandAt(Shopper, point);

        void StandAt(PlazaAvatar buyer, Vector3 point)
        {
            Require(Host && buyer.AtStop.Step == PlazaAvatar.Step.None, "cannot move a guided shopper");
            var controller = buyer.GetComponent<CharacterController>();
            controller.enabled = false;
            buyer.transform.position = buyer.Body.transform.position = point;
            controller.enabled = true;
            Physics.SyncTransforms();
        }

        void ThinLine(int keep)
        {
            while (Kiosk.Count > keep)
            {
                var npc = Kiosk.At(Kiosk.Count - 1);
                Require(!npc.Guided, "fixture tried to release the player's ticket");
                npc.Release();
                session.Crowd.People.Remove(npc);
                npc.Actor.SetActive(false);
                Destroy(npc.Actor);
            }
        }

        Walker NextNeighbour(ErrandLine line)
        {
            var crowd = session.Crowd;
            var point = line.Tail;
            var actor = PedestrianVisual.Create(crowd.Cast[1], point, Quaternion.LookRotation(line.Face), crowd.transform);
            var walker = new Walker(crowd, actor.gameObject, point, false) { Look = 1 };
            crowd.People.Add(walker);
            walker.Begin(line, false);
            return walker;
        }

        IEnumerator Snapshot(string label)
        {
            if (Host) Time.timeScale = 0;
            yield return Barrier(Stage(label + "-held"));
            yield return new WaitForSecondsRealtime(.8f);
            var round = session.Street.Round;
            var line = session.Street.Bodies().Where(p => p.body.KioskPlace > 0).OrderBy(p => p.body.KioskPlace).ToArray();
            Require(line.Length <= 4 && line.Select((p, i) => p.body.KioskPlace == i + 1).All(ok => ok), "slot order");
            string Public(int i) => $"{line[i].body.Id}.{line[i].body.Generation}";
            var positions = Enumerable.Range(0, line.Length);
            Debug.Log($"T3 public {round} {label} " + (line.Length == 0 ? "-" : string.Join(",", positions.Select(Public))));
            if (Host)
            {
                Require(Kiosk.Count == line.Length && positions.All(i => Kiosk.At(i).Actor.transform == line[i].transform),
                    $"ticket and public place mismatch at {label}");
                Debug.Log($"T3 tickets {round} {label} " + (line.Length == 0 ? "-" :
                    string.Join(",", positions.Select(i => $"{Kiosk.At(i).Ticket}:{Public(i)}"))));
            }
            else
                Require(!session.Crowd.Running && Kiosk.Count == 0, "guest owns a queue");
            if (Mine.IsPigeon)
            {
                Require(Mine.AtStop.Equals(default) && Mine.ToDo == 0 && Mine.Done == 0 && (Host || !Shopper),
                    "observer received a private visit");
                Debug.Log($"T3 observer {round} {label} private=0");
            }
            else
            {
                var v = Mine.AtStop;
                Require(v.Place == 0 || line[v.Place - 1].transform == Mine.Shown, "private and public places differ");
                Debug.Log($"T3 owner {round} {label} {v.Ticket} {v.Place} {v.Step} {v.Refusal} " +
                    $"{(v.Paper ? 1 : 0)} {((Mine.Done & PlazaAvatar.Tasks.Paper) != 0 ? 1 : 0)}");
            }
            yield return Barrier(Stage(label + "-recorded"));
        }

        IEnumerator Request(string label, ushort sequence, PlazaAvatar.Refusal refusal = PlazaAvatar.Refusal.None,
            PlazaAvatar.Offer offer = PlazaAvatar.Offer.Line)
        {
            yield return Barrier(Stage(label + "-request"));
            if (!Mine.IsPigeon)
            {
                int tick = session.Manager.ServerTime.Tick;
                for (int copy = 0; copy < 2; ++copy)
                    Mine.RequestRpc(session.Street.Round, sequence, tick, PlazaAvatar.Action.Interact, default, offer);
                yield return Until(() => refusal != PlazaAvatar.Refusal.None ? Mine.AtStop.Refusal == refusal :
                    Mine.AtStop.Step == (offer == PlazaAvatar.Offer.Read ? PlazaAvatar.Step.Reading : PlazaAvatar.Step.InLine),
                    "owner response " + label, 6);
            }
            yield return Barrier(Stage(label + "-response"));
        }

        IEnumerator FinishVisit(string label, bool before = false, bool reading = false, bool automatic = false)
        {
            if (Host) Time.timeScale = 1;
            if (!Mine.IsPigeon)
            {
                if (!reading)
                    yield return Until(() => before ? Mine.AtStop.Step == PlazaAvatar.Step.Buying :
                        Mine.AtStop.Paper, "service " + label, 30);
                if (!automatic)
                {
                    Mine.Drive(Vector3.zero, 0, false);
                    yield return new WaitForSecondsRealtime(.22f);
                }
                float until = Now + 12;
                while (Mine.AtStop.Step != PlazaAvatar.Step.None)
                {
                    Require(Now < until, "visit did not release " + label);
                    if (!automatic) Mine.Drive(Vector3.back, 0, false);
                    yield return null;
                }
                Mine.StopInput();
                Require(before ? Mine.Done == 0 : Mine.Done == PlazaAvatar.Tasks.Paper, "wrong task credit " + label);
            }
            yield return Barrier(Stage(label + "-finished"));
            if (Host)
            {
                Time.timeScale = 0;
                StandAt(new Vector3(-11, 0, 0));
            }
            yield return Snapshot(label);
        }

        IEnumerator MixedQueue()
        {
            if (Host) StandAt(Kiosk.Slot(3) + Kiosk.Side);
            yield return Request("full", 1, PlazaAvatar.Refusal.LineFull);
            yield return Snapshot("full");
            if (Host)
            {
                ThinLine(1);
                StandAt(Kiosk.Slot(0) + Kiosk.Side);
            }
            yield return Request("front", 2, PlazaAvatar.Refusal.GoToBack);
            yield return Snapshot("front");
            if (Host) StandAt(Kiosk.Tail);
            yield return Request("join", 3);
            if (Host) NextNeighbour(Kiosk);
            yield return Snapshot("mixed");
            yield return FinishVisit("cancel", before: true);

            if (Host) StandAt(Kiosk.Tail);
            yield return Barrier(Stage("stale-request"));
            if (!Mine.IsPigeon)
            {
                int tick = session.Manager.ServerTime.Tick;
                // Replay the old sequence, an expired request and a previous draw at a valid rear position.
                Mine.RequestRpc(session.Street.Round, 3, tick, PlazaAvatar.Action.Interact, default, PlazaAvatar.Offer.Line);
                Mine.RequestRpc(session.Street.Round, 4, tick - 90, PlazaAvatar.Action.Interact, default, PlazaAvatar.Offer.Line);
                Mine.RequestRpc((ushort)(session.Street.Round - 1), 4, tick, PlazaAvatar.Action.Interact, default, PlazaAvatar.Offer.Line);
            }
            yield return Snapshot("stale");
            yield return Request("rejoin", 4);
            yield return Snapshot("rejoin");
            yield return FinishVisit("paid");
            yield return Request("read", 5, offer: PlazaAvatar.Offer.Read);
            yield return Snapshot("read");
            yield return FinishVisit("stop-read", reading: true);
            if (Host)
            {
                ThinLine(0);
                StandAt(Kiosk.Slot(0));
            }
            yield return Request("repeat", 6);
            yield return Snapshot("repeat");
            yield return FinishVisit("exit", automatic: true);
        }

        IEnumerator KioskCheck()
        {
            for (int draw = 1; draw <= 3; ++draw)
            {
                if (Host)
                {
                    Time.timeScale = 0;
                    DrawPair(draw == 2);
                }
                yield return Until(() => session.Street.Ready && game.Player && Mine.Shown, "kiosk draw");
                game.PauseControls();
                session.Street.Changed += PurchaseEvent;
                var progress = MyProgress;
                void Grant(PlazaAvatar.Tasks from, PlazaAvatar.Tasks to) => Debug.Log($"T3 grant {draw} {from} {to}");
                progress.OnValueChanged += Grant;
                yield return Barrier(Stage("ready"));
                if (draw == 1)
                {
                    yield return Snapshot("npc");
                    if (Host)
                    {
                        var first = Kiosk.At(0);
                        Time.timeScale = 1;
                        yield return Until(() => first.Ticket == 0, "NPC-only exit", 12);
                    }
                    yield return Snapshot("advanced");
                }
                else yield return MixedQueue();
                progress.OnValueChanged -= Grant;
                session.Street.Changed -= PurchaseEvent;
                yield return Barrier(Stage("end"));
                if (Host) session.Room.ReturnToLobby();
                yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open, "reset");
                Time.timeScale = 1;
                Require(Kiosk.Count == 0 && session.Crowd.People.Count == 0, "leaked visit");
                yield return Barrier($"reset-{draw}");
            }
            yield return CloseSession("t3-offline");
        }

        // Only the host stages customers or sees the cards. Files synchronize
        // stages without carrying any identity, ticket or completion data.
        sealed class StationDraw : System.Random
        {
            readonly int pick;
            public StationDraw(int pick) => this.pick = pick;
            public override int Next(int maximum) => pick;
        }

        IEnumerator CheckStations()
        {
            var settings = Resources.Load<CrowdSettings>("PlazaCrowd");
            settings.fixedPopulation = 1;
            settings.seed = 45;
            var clock = session.Manager.NetworkTickSystem;
            var street = session.Street;
            var stops = new[] { Errand.Paper, Errand.Post, Errand.Bench, Errand.Window, Errand.Post };
            for (ushort round = 1; round <= 2; ++round)
            {
                MatchRound match = null;
                void Step()
                {
                    if (Time.timeScale > 0 && street.Ready && match != null)
                        match.Step(match.Id, match.Now + 1);
                }
                if (Host)
                {
                    Time.timeScale = 0;
                    clock.Tick += Step; // Resolve the host tick before the street steps the queues.
                    DrawPair(round == 2);
                }
                yield return Until(() => street.Ready && game.Player && Mine.Shown, "station draw");
                game.PauseControls();
                Require(street.Round == round, "wrong station draw");
                if (Host)
                {
                    var bird = session.Avatars.Values.Single(a => a.IsPigeon).Player;
                    match = new MatchRound(round, 0, new[] { bird, Shopper.Player }, 1, null);
                    Require(match.DealErrands(new StationDraw(round == 1 ? 2 : 1)), "station deal");
                    match.Loaded(round, bird, 0);
                    match.Loaded(round, Shopper.Player, 0);
                    match.Step(round, match.Starts);
                }
                for (int i = 0; i < stops.Length; ++i)
                    yield return CheckStation(match, stops[i], i + 1);
                if (Host)
                {
                    Require(match.ForOwner(Shopper.Player).Complete, "incomplete station card");
                    clock.Tick -= Step;
                    match.Abort(MatchRound.Stop.Departure);
                    session.Room.ReturnToLobby();
                }
                yield return Until(() => !session.InRound && NoPlayers() && !street.Open, "station reset");
                Time.timeScale = 1;
                Require(session.Crowd.People.Count == 0 && session.Crowd.Lines.All(l => l.Count == 0),
                    "station cleanup");
                yield return Barrier($"stations-reset-{round}");
            }
            yield return CloseSession("stations-offline");
        }

        Walker StageNeighbour(ErrandLine line)
        {
            // Replace the previous customer before it heads out on a random itinerary.
            var crowd = session.Crowd;
            var previous = crowd.People.Single();
            Require(!previous.Guided, "fixture replaced a player");
            previous.Release();
            crowd.People.Remove(previous);
            previous.Actor.SetActive(false);
            Destroy(previous.Actor);
            return NextNeighbour(line);
        }

        IEnumerator CheckStation(MatchRound match, Errand stop, int action)
        {
            var street = session.Street;
            ushort draw = street.Round;
            string stage = $"stations-{draw}-{action}";
            var events = new List<int>();
            var customers = new HashSet<(byte, byte)>();
            void Observe(ushort round, int tick, PlazaStreet.Kind kind, PublicBody body)
            {
                if (kind != PlazaStreet.Kind.Change || body.Gestures == 0 || body.ActionTick != tick) return;
                Require(round == draw && body.Gesture == (byte)stop &&
                    body.KioskPlace == (stop == Errand.Paper ? 1 : 0) &&
                    body.Hold.HasFlag(PublicBody.Pose.Sitting) == (stop == Errand.Bench) &&
                    customers.Add((body.Id, body.Generation)), "wrong or repeated public gesture " + stage);
                events.Add(tick);
            }
            street.Changed += Observe;
            yield return Barrier(stage + "-ready");
            Walker shopper = null;
            Errands expected = Errands.None;
            if (Host)
            {
                var line = session.Crowd.Lines[(int)stop];
                var neighbour = StageNeighbour(line);
                StandAt(line.Tail);
                Require(Shopper.JoinStation(match, draw, (uint)action, stop), "station admission " + stage);
                shopper = line.At(1);
                Require(neighbour.Place == 1 && shopper.Guided && shopper.Ticket > neighbour.Ticket,
                    "station order " + stage);
                var card = match.ForOwner(Shopper.Player);
                expected = card.Done | (card.Assigned & line.Destination);
            }
            if (!Mine.IsPigeon)
                yield return Until(() => Mine.AtStop.Place == 2 && Mine.AtStop.Ticket != 0, "private second place");
            uint ticket = Mine.AtStop.Ticket;
            yield return Barrier(stage + "-queued");
            if (Host) Time.timeScale = 1;
            yield return Until(() => events.Count >= 2, "two public gestures " + stage);
            if (Mine.IsPigeon)
                Require(Mine.AtStop.Equals(default) && Mine.ToDo == 0 && Mine.Done == 0 && (Host || !Shopper),
                    "observer saw private visit");
            else
            {
                yield return Until(() => Mine.AtStop.Step == PlazaAvatar.Step.Buying, "owner service");
                Require(Mine.AtStop.Ticket == ticket && Mine.AtStop.Place == 1, "owner lost ticket");
                yield return Until(() => Mine.AtStop.Step == PlazaAvatar.Step.None, "owner release");
                Require(Mine.AtStop.Ticket == 0 && Mine.Done == 0, "stale ticket or legacy credit");
            }
            if (Host)
            {
                yield return Until(() => Shopper.AtStop.Step == PlazaAvatar.Step.None, "host release");
                Time.timeScale = 0;
                var card = match.ForOwner(Shopper.Player);
                Require(shopper.Ticket == 0 && card.Done == expected, "wrong credit " + stage);
                Debug.Log($"STATIONS card {draw} {action} {(byte)card.Done}");
            }
            yield return Barrier(stage + "-exit");
            street.Changed -= Observe;
            Require(events.Count == 2 && events[1] > events[0], "missing or extra service " + stage);
            string role = Mine.IsPigeon ? "observer" : "owner";
            Debug.Log($"STATIONS view {draw} {action} {stop} {role} {events[0]} {events[1]}");
            yield return Barrier(stage + "-logged");
        }
    }
}
