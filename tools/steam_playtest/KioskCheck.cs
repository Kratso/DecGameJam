// Compiled only in the detached verification player. Files synchronize stages, never identities.
using System.Collections;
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

        void NextNeighbour()
        {
            var crowd = session.Crowd;
            var point = Kiosk.Tail;
            var actor = PedestrianVisual.Create(crowd.Cast[1], point, Quaternion.LookRotation(Kiosk.Face), crowd.transform);
            var walker = new Walker(crowd, actor.gameObject, point, false) { Look = 1 };
            crowd.People.Add(walker);
            walker.Begin(Kiosk, false);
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
            if (Host) NextNeighbour();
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
    }
}
