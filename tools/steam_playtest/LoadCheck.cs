using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;
using Watch = System.Diagnostics.Stopwatch;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        IEnumerator LoadCheck(int birds)
        {
            for (int draw = 1; draw <= 2; ++draw)
                yield return LoadDraw(draw, birds);
            yield return CloseSession("load-offline");
        }

        void CheckLoadPrivacy(int birds)
        {
            var avatars = session.Avatars.Values;
            Require(Mine.IsOwner && avatars.Count(a => a.IsPigeon) == birds &&
                avatars.Count == (Host ? clients : birds + (Mine.IsPigeon ? 0 : 1)) &&
                session.Manager.SpawnManager.SpawnedObjects.Count == avatars.Count + 1, "load visibility");
            if (Host) return;
            foreach (var a in avatars)
                Require(a.IsOwner || (a.IsPigeon && a.Own.Equals(default) && a.ToDo == 0 &&
                    a.Done == 0 && a.AtStop.Equals(default) && a.Outing.Equals(default(PlazaAvatar.Trip)) && a.Alive),
                    "remote private state");
        }

        IEnumerator LoadDraw(int draw, int birds)
        {
            string stage = $"load-{draw}";
            var room = session.Room;
            var ticks = session.Manager.NetworkTickSystem;
            var micros = new List<long>();
            long before = 0;
            int steps = 0;
            // Subscribe on either side of OpenRound's Publish callback. Count walking ticks only.
            void Begin()
            {
                steps = session.Crowd.HostSteps;
                before = Watch.GetTimestamp();
            }
            void End()
            {
                if (steps != session.Crowd.HostSteps)
                    micros.Add((Watch.GetTimestamp() - before) * 1000000 / Watch.Frequency);
            }

            Require(!room.State.Active && !Enumerable.Range(0, clients).Any(room.IsReady), "load reset");
            if (Host) room.SetPigeons(birds);
            yield return Until(() => room.Pigeons == birds, "load split");
            yield return Barrier(stage + "-lobby");
            if (!Host) room.ReadyRpc(true);
            yield return Until(() => room.CanStart, "load ready");
            yield return Barrier(stage + "-ready");
            if (Host)
            {
                room.Shuffle = new System.Random(draw == 2 ? 58 : clients == 3 ? 61 : 59);
                ticks.Tick += Begin;
                Require(room.StartMatch(), "load start");
                ticks.Tick += End;
            }
            yield return Until(() => session.Street.Ready && game.Player && Mine.Shown &&
                room.State.Active && room.State.Stage == Phase.Countdown, "load countdown");
            game.PauseControls();
            Require(room.State.Draw == draw && session.Street.Round == draw &&
                Mine.Own.Equals(default) && session.Street.Count == 30 + 5 * (clients - birds), "load opening");
            CheckLoadPrivacy(birds);
            yield return Until(() => room.Running, "load play");
            double start = Time.realtimeSinceStartupAsDouble;
            int first = micros.Count;
            while (Time.realtimeSinceStartupAsDouble - start < 6)
            {
                CheckLoadPrivacy(birds);
                yield return null;
            }
            double seconds = Time.realtimeSinceStartupAsDouble - start;
            if (Host)
            {
                ticks.Tick -= Begin;
                ticks.Tick -= End;
                Debug.Log($"LOAD timing {draw} {(long)(seconds * 1000000)} " +
                    string.Join(" ", micros.Skip(first)));
            }
            // Compare predicted deadlines on one machine's monotonic clock, independent of frame order.
            double deadline = (double)Watch.GetTimestamp() / Watch.Frequency +
                (room.State.Until - session.Manager.ServerTime.Time);
            Debug.Log($"LOAD clock {draw} {(long)(deadline * 1000)}");
            yield return Barrier(stage, true);
            if (Host)
            {
                var match = session.Live.Match;
                if (draw == 1)
                {
                    ulong buyer = session.Avatars.Values.Where(a => !a.IsPigeon).Max(a => a.Player);
                    Require(buyer != Me && match.TryCreditPaper(match.Id, match.Now, buyer) &&
                        !match.TryCreditPaper(match.Id, match.Now, buyer), "single guest credit");
                }
                match.Step(match.Id, match.Deadline - Hz);
            }
            yield return Until(() => room.State.Stage == Phase.Finished, "load finish");
            yield return new WaitForSecondsRealtime(.8f);
            CheckLoadPrivacy(birds);
            var state = room.State;
            Require(!room.Running && state.Draw == draw && state.Limit == clients - birds &&
                Mine.Alive && Mine.Own.Equals(new Score { Paper = Mine.Own.Paper }), "load recap");
            if (Host)
                foreach (var a in session.Avatars.Values)
                    Debug.Log($"LOAD seat {draw} {a.Player} {a.IsPigeon} {a.Own.Paper}");
            Debug.Log($"LOAD result {draw} {Me} {Mine.IsPigeon} {Mine.Own.Paper} " +
                $"{state.Outcome} {state.Elapsed} {state.Mistakes}");
            yield return Barrier(stage + "-result");
            if (Host) room.ReturnToLobby();
            yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open &&
                !room.State.Active, "load lobby");
            Require(room.Count == clients && room.State.Stop == Stop.None && session.Live == null &&
                session.Crowd.People.Count == 0 && !session.Voice.Talking, "load cleanup");
            yield return Barrier(stage + "-closed");
        }
    }
}
