// Two detached players. Only the host knows the seed or advances the match.
using System.Collections;
using UnityEngine;
using static HumanosVsPalomas.RoundAwnings;

namespace HumanosVsPalomas
{
    internal sealed partial class RoundCheck
    {
        static string RoofRow(long tick, Frame f) =>
            $"{f.Round} {tick} {f.Version} {f.Mask} {f.Retract} {f.Extend} {f.SwitchAt}";

        static void ShowRoofs(View view, long tick, Frame frame, bool repair)
        {
            var change = view.Apply(frame, repair);
            if (change != View.Change.Ignored)
                Debug.Log($"AWNING {RoofRow(tick, view.Current)} {change}");
        }

        IEnumerator AwningPair()
        {
            for (ushort draw = 1; draw <= 2; ++draw)
            {
                var view = new View(draw);
                if (host)
                {
                    yield return Expect($"ready {draw}");
                    long epoch = 7000L * draw;
                    var match = new MatchRound(draw, epoch, new ulong[] { 0, other }, 1, null);
                    match.Loaded(draw, 0, epoch);
                    match.Loaded(draw, other, epoch);
                    var roofs = new RoundAwnings(match, draw == 1 ? 53 : 52);
                    string delayed = null;
                    for (long tick = match.Starts; tick < match.Deadline; ++tick)
                    {
                        match.Step(draw, tick);
                        Require(roofs.TrySample(tick, out var state), "active awning clock");
                        if (tick != match.Starts && view.Current.Version == state.Version) continue;
                        ShowRoofs(view, tick, state, false);
                        string row = RoofRow(tick, state);
                        // Delay a whole warning past the switch. Later, withhold an
                        // exchange and repair its state without playing the stop.
                        if (draw == 2 && state.Version == 3)
                        {
                            delayed = row;
                            continue;
                        }
                        bool repair = draw == 2 && state.Version == 8;
                        Send((repair ? "repair " : "live ") + row);
                        Send("live " + row);
                        if (delayed != null)
                        {
                            Send("live " + delayed);
                            delayed = null;
                        }
                        yield return new WaitForSecondsRealtime(.06f);
                    }
                    match.Step(draw, match.Deadline);
                    Require(!roofs.TrySample(match.Now, out _), "end of play");
                    Send($"end {draw}");
                    yield return Expect($"seen {draw}");
                }
                else
                {
                    Send($"ready {draw}");
                    while (true)
                    {
                        yield return WaitFor(() => inbox.Count > 0, "awning poses");
                        var row = inbox.Dequeue();
                        if (row == $"end {draw}") break;
                        var fields = row.Split(' ');
                        Require(fields.Length == 8 && (fields[0] == "repair" || fields[0] == "live"), "roof fields");
                        var frame = new Frame(ushort.Parse(fields[1]), byte.Parse(fields[3]), byte.Parse(fields[4]),
                            int.Parse(fields[5]), int.Parse(fields[6]), long.Parse(fields[7]));
                        ShowRoofs(view, long.Parse(fields[2]), frame, fields[0] == "repair");
                    }
                    Require(view.Current.Version == 16, "last exchange");
                    Send($"seen {draw}");
                }
            }
            if (host)
            {
                Send("done");
                yield return WaitFor(() => session.Room && session.Room.Count == 1, "guest departure");
            }
            else
            {
                yield return Expect("done");
                session.Leave();
                yield return WaitFor(() => !session.Online, "leave");
            }
        }
    }
}
