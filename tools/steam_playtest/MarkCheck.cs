// Detached diagnostic only. Run the synthetic regression, then three scored market draws.
// Each client receives only its own view. No visit keys are serialized in marker messages.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        const string MarkChannel = "check.marks";
        static readonly int[] MarkSamples = { 0, 1, 2, 3, 91, 92, 93, 182, 183, 184, 185, 186, 187, 188, 189 };

        IEnumerator MarkCheck()
        {
            Require(clients == 3, "two pigeons and one human");
            var messages = session.Manager.CustomMessagingManager;
            int received = 0;
            void Receive(ulong sender, FastBufferReader reader)
            {
                Require(sender == NetworkManager.ServerClientId, "mark sender");
                reader.ReadValueSafe(out string row);
                ++received;
                Debug.Log(row);
            }

            if (!Host) messages.RegisterNamedMessageHandler(MarkChannel, Receive);
            try
            {
                yield return Barrier("marks-ready");
                for (ushort draw = 1; draw <= 3; ++draw)
                {
                    if (Host) yield return MarkDraw(draw);
                    else yield return Until(() => received == draw * MarkSamples.Length, "marker delivery");
                    yield return Barrier($"marks-{draw}");
                }
                for (ushort draw = 1; draw <= 3; ++draw)
                {
                    yield return ScoredMarkDraw(draw);
                    if (!Host) yield return Until(() => received == 3 * MarkSamples.Length + draw * ScoredSamples,
                        "scored marker delivery");
                    yield return Barrier($"pursuit-{draw}-delivered");
                    if (Host) session.Room.ReturnToLobby();
                    yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open &&
                        !session.Room.State.Active && session.Live == null, "pursuit teardown");
                    yield return Barrier($"pursuit-{draw}-closed");
                }
            }
            finally
            {
                if (!Host) messages.UnregisterNamedMessageHandler(MarkChannel);
            }
            yield return CloseSession("marks-offline");
        }

        static string MarkerText(RoundMarks.Marker marker, long start)
        {
            var p = marker.Point;
            long expiry = marker.Live ? 0 : marker.Expires - start;
            return $"{marker.Slot}:{p.x:F0}/{p.y:F0}/{p.z:F0}@{expiry}";
        }

        IEnumerator MarkDraw(ushort draw)
        {
            var seats = new ulong[3];
            for (int i = 0; i < seats.Length; ++i)
                seats[i] = session.Room[(draw - 1 + i) % 3].ClientId;
            var match = new MatchRound(draw, draw * 1000, seats, 2, null);
            foreach (ulong seat in seats) Require(match.Loaded(draw, seat, match.Now), "marker load");
            var eyes = new Dictionary<ulong, Vector3> { [seats[0]] = Vector3.left, [seats[1]] = Vector3.right };
            bool left = true, right = true;
            var marks = new RoundMarks(match, seats, (eye, _) => eye.x < 0 ? left : right);
            var view = new List<RoundMarks.Marker>();

            for (int age = 0; age <= MarkSamples[MarkSamples.Length - 1]; ++age)
            {
                // Both lose sight at 3 and 93. Only the right eye gets it back at 92.
                left = age < 2 || age >= 183;
                right = age < 3 || age == 92 || age >= 183;
                bool replaced = age >= 187;
                int x = age <= 2 ? age : age == 92 ? 6 : age < 183 ? 35 : age - 177;
                var point = new Vector3(x, 0, x + 1);
                var walker = new DiveBody(1, (byte)(replaced ? 2 : 1), replaced ? null : seats[2], point, point);
                var other = new DiveBody(2, 1, null, Vector3.zero, new Vector3(-5, 0, 2));
                var attack = new Dive(draw, seats[0], 1);
                if (age == 185)
                    Require(match.Release(attack) == Rejection.None, "release");
                match.Step(draw, match.Starts + age, age == 185
                    ? new[] { new Impact(attack, Contact.Neighbour, other.Visit) } : null);
                Require(marks.Observe(draw, match.Now, eyes, new[] { walker, other }), "marker sample");

                bool Select(int bird, ushort sequence, DiveBody target) =>
                    marks.Select(draw, seats[bird], sequence, match.Now, target.Visit);
                switch (age)
                {
                    case 1:
                        Require(Select(0, 1, walker) && Select(1, 1, other) && !Select(2, 1, other), "mark roles");
                        break;
                    case 2:
                        Require(!Select(0, 2, other), "blocked replacement");
                        break;
                    case 184:
                        Require(Select(0, 3, other) && Select(1, 2, walker), "fresh marks");
                        break;
                    case 186:
                        Require(!match.CanMove(seats[0]) && Select(0, 4, walker), "locked observer");
                        break;
                    case 188:
                        Require(Select(0, 5, walker), "new generation");
                        break;
                    case 189:
                        match.Abort(Stop.Cancelled);
                        break;
                }

                if (Array.IndexOf(MarkSamples, age) < 0) continue;
                for (int i = 0; i < seats.Length; ++i)
                {
                    ulong viewer = seats[i];
                    marks.ForViewer(viewer, view);
                    string role = match.ForOwner(viewer).Bird ? $"bird{i}" : "human";
                    string payload = view.Count == 0 ? "-" :
                        string.Join(",", view.Select(m => MarkerText(m, match.Starts)));
                    SendMark(viewer, $"MARK {draw} {age} {role} {payload}");
                }
                yield return new WaitForSecondsRealtime(.06f);
            }
        }

        void SendMark(ulong viewer, string row)
        {
            if (viewer == Me) Debug.Log(row);
            else
            {
                using var writer = new FastBufferWriter(256, Allocator.Temp);
                writer.WriteValueSafe(row);
                session.Manager.CustomMessagingManager.SendNamedMessage(MarkChannel, viewer, writer,
                    NetworkDelivery.ReliableSequenced);
            }
        }

        const int ScoredSamples = 186 + 4; // Every cover tick, then before and after each dive.

        // Choose the same cyclic order as the synthetic draw through RoundLobby's Fisher-Yates shuffle.
        sealed class MarkShuffle : System.Random
        {
            readonly int draw;
            public MarkShuffle(int draw) => this.draw = draw;
            public override int Next(int count) => count == 3 ? (draw + 1) % 3 : draw == 1 ? 1 : 0;
        }

        IEnumerator ScoredMarkDraw(ushort draw)
        {
            var room = session.Room;
            var seats = Enumerable.Range(0, 3).Select(i => room[(draw - 1 + i) % 3].ClientId).ToArray();
            int seat = Array.IndexOf(seats, Me);
            if (Host)
            {
                var crowd = Resources.Load<CrowdSettings>("PlazaCrowd");
                crowd.fixedPopulation = 1;
                crowd.seed = 45;
                room.SetPigeons(2);
                room.SetLimit(2);
                room.Shuffle = new MarkShuffle(draw);
            }
            yield return Until(() => room.Pigeons == 2 && room.Limit == 2, "pursuit rules");
            if (!Host) room.ReadyRpc(true);
            yield return Until(() => room.CanStart, "pursuit ready");
            yield return Barrier($"pursuit-{draw}-ready");
            if (Host) Require(room.StartMatch(), "start pursuit");
            yield return Until(() => session.Street.Ready && game.Player && Mine.Shown &&
                room.State.Active && room.State.Stage == Phase.Countdown, "pursuit countdown");
            game.PauseControls();
            Require(room.State.Draw == draw && Mine.IsPigeon == (seat < 2), "pursuit roles");
            yield return Until(() => room.Running, "pursuit play");
            if (Host)
            {
                // Keep NGO publishing. Advance the scored host explicitly so the crowd waits at
                // the counter and a slow frame can't skip either side of the expiry boundary.
                Time.timeScale = 0;
                try
                {
                    yield return Barrier($"pursuit-{draw}-playing");
                    yield return PursuitSteps(draw, seats);
                }
                finally { Time.timeScale = 1; }
            }
            else yield return Barrier($"pursuit-{draw}-playing");
            yield return Until(() => room.State.Stage == Phase.Finished &&
                (seat == 0 ? Mine.Own.Mistakes == 1 : seat == 1 ? Mine.Own.Hits == 1 : !Mine.Alive),
                "pursuit result and private scores");
            Require(room.State.Outcome == Result.LastHumanDown && room.State.Mistakes == 1, "pursuit outcome");
            Debug.Log($"PURSUIT_RESULT {draw} {seat} {Mine.Own.Mistakes} {Mine.Own.Hits} {Mine.Alive}");
        }

        IEnumerator PursuitSteps(ushort draw, ulong[] seats)
        {
            var live = session.Live;
            var match = live.Match;
            var birds = new Dictionary<ulong, PigeonMotor>();
            for (int i = 0; i < 2; ++i)
            {
                Require(match.PerchOf(seats[i]) == i, "rotated perch");
                birds.Add(seats[i], session.Avatars[seats[i]].GetComponent<PigeonMotor>());
                live.TakeOff(seats[i]);
            }
            var marks = new ScoredMarks(session, live, birds);
            var view = new List<RoundMarks.Marker>();
            var street = session.Street;
            var shopper = Shopper;
            // Awnings move during a match. Use the one that stays out the longest.
            var stall = session.Layout.GetComponentsInChildren<MarketAwning>()
                .OrderByDescending(rig => live.Awnings.CoveredUntil(rig.Stall)).First().transform;
            var middle = stall.GetComponentsInChildren<BoxCollider>().First(c => c.name == "Canvas").bounds.center;
            var feet = new Vector3(middle.x, stall.position.y, middle.z);
            var side = feet + Vector3.up * 1.3f + stall.right;
            var high = middle + Vector3.up * 2;
            long start = match.Now + 1;

            ushort Visit(GameObject actor)
            {
                var body = street.Bodies().Single(p => p.transform.gameObject == actor).body;
                return (ushort)(body.Id | body.Generation << 8);
            }
            bool Select(int i, ushort sequence, ushort visit) =>
                marks.Select(draw, seats[i], sequence, match.Now, visit);

            void Sample(string label, Vector3? expected, int slot = 0, int expiry = 0)
            {
                for (int i = 0; i < seats.Length; ++i)
                {
                    marks.ForViewer(seats[i], view);
                    string payload = "-";
                    if (i < 2 && expected.HasValue)
                    {
                        Require(view.Count == 1 && view[0].Slot == slot && view[0].Point == expected.Value &&
                            view[0].Expires == (expiry == 0 ? 0 : start + expiry), $"pursuit point {label}");
                        var p = view[0].Point;
                        var mm = Vector3Int.RoundToInt(p * 1000);
                        long until = view[0].Live ? 0 : view[0].Expires - start;
                        payload = $"{view[0].Slot}:{mm.x}/{mm.y}/{mm.z}@{until}";
                    }
                    else Require(view.Count == 0, $"unexpected marker {label}");
                    SendMark(seats[i], $"PURSUIT {draw} {label} {i} {payload}");
                }
            }

            ushort human = Visit(shopper.Body);
            float began = Now;
            for (int age = 0; age <= 185; ++age)
            {
                while (Now < began + age / (float)Hz) yield return null;
                bool hidden = age >= 3 && age < 92 || age >= 93 && age < 183;
                var point = feet + stall.forward * (hidden ? -.1f - age * .001f :
                    age == 2 ? .1f : age == 92 ? -.05f : 0);
                StandAt(shopper, point);
                HoldAt(birds[seats[0]], age < 2 ? side : high);
                HoldAt(birds[seats[1]], hidden ? high + stall.forward * .3f : side + stall.forward * .4f);
                Require(live.Step() && match.Now == start + age, "scored host step");
                var visits = street.Bodies().ToList();
                if (age == 185)
                {
                    // Same accelerated ID reuse as the Play Mode fixture. Never change the street itself.
                    int index = visits.FindIndex(p => p.transform == shopper.Body.transform);
                    var next = visits[index].body;
                    ++next.Generation;
                    visits[index] = (next, shopper.Body.transform);
                }
                Require(marks.Observe(visits), "scored observation");
                if (age == 1) Require(Select(0, 1, human) && !Select(2, 1, human), "pursuit owner");
                if (age == 2) Require(!Select(0, 2, human), "covered owner");
                if (age == 184) Require(Select(1, 1, human), "new selection");
                if (age == 185) Require(!Select(1, 2, human), "retired generation");
                if (hidden)
                    Sample(age.ToString(), feet + stall.forward * (age < 92 ? .1f : -.05f), 0, age < 92 ? 93 : 183);
                else Sample(age.ToString(), age == 0 || age == 183 || age == 185 ? null : point, age == 184 ? 1 : 0);
            }

            // Both contacts go through the market sweep. The first leaves the other bird free to hunt.
            for (int i = 0; i < 2; ++i)
            {
                if (i == 1) StandAt(shopper, Kiosk.Slot(0));
                var actor = i == 0 ? Kiosk.At(0).Actor : shopper.Body;
                var point = actor.transform.position;
                ulong bird = seats[i];
                HoldAt(birds[bird], CounterStart(point));
                Require(live.Step() && marks.Observe(street.Bodies()) && Select(i, 3, Visit(actor)), "mark victim");
                Sample(i == 0 ? "neighbour" : "shopper", point, i);
                Require(live.Dive(bird, CounterAim(point)) == Rejection.None, "pursuit dive");
                for (int step = 0; step < Hz && match.ForOwner(bird).LastContact == Contact.None; ++step)
                {
                    yield return new WaitForSecondsRealtime(1f / Hz);
                    if (live.Step()) Require(marks.Observe(street.Bodies()), "dive observation");
                }
                Require(match.ForOwner(bird).LastContact == (i == 0 ? Contact.Neighbour : Contact.Human),
                    "pursuit contact");
                Sample(i == 0 ? "penalty" : "result", null);
            }
        }
    }
}
