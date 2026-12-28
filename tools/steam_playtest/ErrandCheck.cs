// Runs only in the detached round player. Both processes see every public visit.
// Only the human's copy includes the card. Swap who receives it on every redraw.
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using static HumanosVsPalomas.ErrandCard;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class RoundCheck
    {
        static readonly (Errands stop, int ticks, bool cancel)[] Route =
        {
            (Errands.Bench, 149, true), (Errands.Paper, 33, false), (Errands.Street, 180, false),
            (Errands.Window, 120, false), (Errands.Post, 42, false), (Errands.Bench, 150, false),
            (Errands.Paper, 33, false)
        };

        IEnumerator ErrandPair()
        {
            const int draws = 6;
            if (!host)
            {
                for (int draw = 1; draw <= draws; ++draw)
                {
                    Send($"ready {draw}");
                    for (int i = 0; i < Route.Length + 2; ++i)
                    {
                        yield return WaitFor(() => inbox.Count > 0, "errand record");
                        Debug.Log("ERRAND " + inbox.Dequeue());
                    }
                    Send($"seen {draw}");
                }
                yield return Expect("done");
                session.Leave();
                yield return WaitFor(() => !session.Online, "leave");
                yield break;
            }

            ulong me = NetworkManager.ServerClientId;
            var lobby = new RoundLobby();
            var random = new System.Random(49);
            Require(lobby.Join(me) && lobby.Join(other), "join");
            long tick = 0;
            for (int draw = 1; draw <= draws; ++draw)
            {
                yield return Expect($"ready {draw}");
                Require(lobby.SetReady(me, true) && lobby.SetReady(other, true) &&
                    lobby.Draw(tick, new Order(draw)), "draw");
                var match = lobby.Current;
                ushort id = match.Id;
                Require(match.DealErrands(random), "deal");

                void Report(string action)
                {
                    string Row(Recap own) => $"{id} {action} " + (own.Bird ? "bird" :
                        $"human {(byte)own.Assigned} {(byte)own.Done}");
                    Debug.Log("ERRAND " + Row(match.ForOwner(me)));
                    Send(Row(match.ForOwner(other)));
                }

                Report("deal");
                Require(match.Loaded(id, me, tick) && match.Loaded(id, other, tick), "loaded");
                ulong human = match.ForOwner(me).Bird ? other : me;
                tick = match.Starts;
                match.Step(id, tick);
                uint action = 0;
                foreach (var (stop, ticks, cancel) in Route)
                {
                    match.Step(id, ++tick);
                    long start = tick;
                    Require(match.ObserveErrand(id, tick, human, ++action, stop, Signal.Begin) ==
                        Visit.Active, "visit start");
                    var before = match.ForOwner(human).Done;
                    for (int age = 1; age < ticks; ++age)
                    {
                        match.Step(id, ++tick);
                        if (stop != Errands.Street)
                            Require(match.ObserveErrand(id, tick, human, action, stop, Signal.Aligned) ==
                                Visit.Active, "early finish");
                        Require(match.ForOwner(human).Done == before, "early credit");
                    }
                    match.Step(id, ++tick);
                    var signal = cancel ? Signal.Cancel : stop == Errands.Street ? Signal.BackInside : Signal.Aligned;
                    var state = match.ObserveErrand(id, tick, human, action, stop, signal);
                    Require(state == (cancel ? Visit.Interrupted : Visit.Finished), "service");
                    Require(match.ObserveErrand(id, tick, human, action, stop, signal) ==
                        Visit.Ignored, "duplicate service");
                    Report($"{action} {stop} {start - match.Starts} {tick - match.Starts} {state}");
                }
                Require(match.Stage == Phase.Playing, "premature result");
                match.Step(id, match.Deadline);
                Report($"result {match.Outcome} {match.Now - match.Starts}");
                yield return Expect($"seen {draw}");
                tick = match.Now + 1;
                lobby.ReturnToLobby();
            }
            Send("done");
            yield return WaitFor(() => session.Room && session.Room.Count == 1, "guest departure");
        }
    }
}
