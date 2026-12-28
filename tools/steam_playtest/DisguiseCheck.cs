// Only compiled in the detached player. No live rack prompts or clothing assets.
using System.Collections;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using static HumanosVsPalomas.RoundDisguises;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        const string RackChannel = "check.clothes";
        const ushort FirstVisit = 0x0111, SecondVisit = 0x0112;

        static string ClothesRow(DisguisePose pose) =>
            $"{pose.Visit}:{pose.Version}:{pose.Since}:{pose.Stall}:{pose.Clothes.Hat}:{pose.Clothes.Jacket}";

        string ReadClothes(DisguisePose.View view, ushort draw, string row, bool repair)
        {
            var fields = row.Split(':');
            Require(fields.Length == 6, "public clothing fields");
            var pose = new DisguisePose(draw, ushort.Parse(fields[0]), uint.Parse(fields[1]),
                long.Parse(fields[2]), int.Parse(fields[3]), (byte.Parse(fields[4]), byte.Parse(fields[5])));
            var change = view.Apply(pose, repair);
            Require(view.Apply(pose) == DisguisePose.View.Change.Ignored, "duplicate clothing cue");
            return $"{ClothesRow(view.Current)}:{change}";
        }

        IEnumerator DisguiseCheck()
        {
            Require(clients == 3, "two human seats and a bird");
            var messages = session.Manager.CustomMessagingManager;
            for (ushort draw = 1; draw <= 3; ++draw)
            {
                var a = new DisguisePose.View(draw, FirstVisit);
                var b = new DisguisePose.View(draw, SecondVisit);
                bool done = false;
                void Observe(string row)
                {
                    var fields = row.Split(' ');
                    Require(fields.Length == 5 && ushort.Parse(fields[0]) == draw, "rack draw");
                    bool repair = fields[1] == "94";
                    string first = ReadClothes(a, draw, fields[2], repair);
                    string second = ReadClothes(b, draw, fields[3], repair);
                    Debug.Log($"RACK {draw} {fields[1]} {first} {second} {fields[4]}");
                    done = repair;
                }

                void Receive(ulong sender, FastBufferReader reader)
                {
                    Require(sender == NetworkManager.ServerClientId, "rack sender");
                    reader.ReadValueSafe(out string row);
                    Observe(row);
                }

                if (!Host) messages.RegisterNamedMessageHandler(RackChannel, Receive);
                try
                {
                    yield return Barrier($"rack-ready-{draw}");
                    if (Host) yield return DisguiseDraw(draw, Observe);
                    yield return Until(() => done, "clothing repair");
                    yield return Barrier($"rack-done-{draw}");
                }
                finally
                {
                    if (!Host) messages.UnregisterNamedMessageHandler(RackChannel);
                }
            }
            yield return CloseSession("racks-offline");
        }

        IEnumerator DisguiseDraw(ushort draw, System.Action<string> local)
        {
            var seats = new ulong[3];
            for (int i = 0; i < seats.Length; ++i)
                seats[i] = session.Room[(draw - 1 + i) % seats.Length].ClientId;
            var match = new MatchRound(draw, 1000 * draw, seats, 1, null);
            foreach (ulong seat in seats) match.Loaded(draw, seat, match.Now);
            var racks = new RoundDisguises(match, stall => stall == 0 || stall == 4 ? match.Deadline : 0);
            ulong buyer = seats[1], rival = seats[2];
            for (int tick = 0; tick <= 94; ++tick)
            {
                match.Step(draw, match.Starts + tick);
                var street = new[]
                {
                    new Shopper(FirstVisit, buyer, 1, (1, 2), 4, tick == 2),
                    new Shopper(SecondVisit, null, 1, (1, 2), 0, tick == 2),
                    new Shopper(0x0113, rival, 1, (5, 6), 4),
                    new Shopper(0x0114, null, 1, (3, 4))
                };
                Require(racks.Observe(draw, match.Now, street), "rack sample");
                if (tick == 1 || tick == 3)
                {
                    Require(racks.Begin(draw, match.Now, buyer, FirstVisit, (uint)tick, 4) == Result.Started &&
                        racks.Begin(draw, match.Now, null, SecondVisit, (uint)tick, 0) == Result.Started,
                        "same start for both shoppers");
                }
                string buyerOnly = "-", rivalOnly = "-";
                switch (tick)
                {
                    case 0:
                        Require(racks.UsedBy(buyer) == 0 && racks.UsedBy(rival) == 0, "fresh history");
                        break;
                    case 1:
                        rivalOnly = $"{racks.Begin(draw, match.Now, rival, 0x0113, 1, 4)}/{racks.UsedBy(rival)}";
                        buyerOnly = $"{racks.OutcomeFor(buyer)}/{racks.UsedBy(buyer)}";
                        break;
                    case 2:
                    case 3:
                    case 93:
                        buyerOnly = $"{racks.OutcomeFor(buyer)}/{racks.UsedBy(buyer)}";
                        break;
                    case 92: break;
                    case 94:
                        buyerOnly = $"{racks.Begin(draw, match.Now, buyer, FirstVisit, 4, 4)}/{racks.UsedBy(buyer)}";
                        break;
                    default: continue;
                }

                Require(racks.TryPose(FirstVisit, out var first), "first shopper");
                Require(racks.TryPose(SecondVisit, out var second), "second shopper");
                foreach (ulong peer in seats)
                {
                    // Withhold completion from one observer, then send a full
                    // repair. Rotate the observer and both private recipients.
                    if (peer == seats[0] && tick == 93) continue;
                    string receipt = peer == buyer ? buyerOnly : peer == rival ? rivalOnly : "-";
                    string row = $"{draw} {tick} {ClothesRow(first)} {ClothesRow(second)} {receipt}";
                    if (peer == Me) local(row);
                    else
                    {
                        using var writer = new FastBufferWriter(256, Allocator.Temp);
                        writer.WriteValueSafe(row);
                        session.Manager.CustomMessagingManager.SendNamedMessage(RackChannel, peer, writer,
                            NetworkDelivery.ReliableSequenced);
                    }
                }
                yield return new WaitForSecondsRealtime(.06f);
            }
            match.Abort(MatchRound.Stop.Cancelled);
            Require(racks.UsedBy(buyer) == 0 && !racks.TryPose(FirstVisit, out _), "rack teardown");
        }
    }
}
