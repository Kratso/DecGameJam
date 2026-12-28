// Detached diagnostic only. Three actual connections, synthetic host ticks and line of sight.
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
                Debug.Log("MARK " + row);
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
                    string row = $"{draw} {age} {role} {payload}";
                    if (viewer == Me) Debug.Log("MARK " + row);
                    else
                    {
                        using var writer = new FastBufferWriter(256, Allocator.Temp);
                        writer.WriteValueSafe(row);
                        session.Manager.CustomMessagingManager.SendNamedMessage(MarkChannel, viewer, writer,
                            NetworkDelivery.ReliableSequenced);
                    }
                }
                yield return new WaitForSecondsRealtime(.06f);
            }
        }
    }
}
