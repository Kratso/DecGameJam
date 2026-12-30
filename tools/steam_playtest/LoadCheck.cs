using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;
using Watch = System.Diagnostics.Stopwatch;
using SyncProbe = Unity.Netcode.SyncProbe;

namespace HumanosVsPalomas
{
    // Both call sites and the host decision hook exist only in the detached build.
    internal sealed partial class PlazaAvatar
    {
        int DriveStamp(ushort sequence, int production)
        {
            var trial = PlazaCheck.DriveTrial;
            if (!trial) return production;
            int raw = NetworkManager.ServerTime.Tick;
            trial.UpdateEstimates();
            int smooth = (int)Math.Floor(trial.Smooth * PlazaSession.TickRate);
            int tick = trial.DriveMode switch
            {
                "raw" => raw,
                "smooth" => smooth,
                "fast" => trial.Comparison.Tick,
                _ => production
            };
            trial.RecordDrive(Player, session.Street.Round, sequence, tick, raw, smooth, "send");
            return tick;
        }

        void ObserveDrive(ushort round, ushort sequence, int tick, bool accepted)
        {
            var trial = PlazaCheck.DriveTrial;
            if (!trial) return;
            int now = NetworkManager.ServerTime.Tick;
            // Same precedence as Accept and Fresh, before received advances.
            string result = accepted ? "accepted" :
                !IsSpawned || !IsServer || !Playing || OwnerClientId != Player ? "inactive" :
                session.Street.Round != round ? "round" :
                unchecked((short)(sequence - received)) <= 0 ? "sequence" :
                now - tick < -6 ? "future" : now - tick > 15 ? "stale" : "invalid";
            trial.RecordDrive(Player, round, sequence, tick, now, received, result);
        }
    }

    internal sealed partial class PlazaCheck
    {
        internal static PlazaCheck DriveTrial;
        internal string DriveMode;
        readonly List<(long stamp, ulong player, ushort round, ushort seq, int tick,
            int raw, int detail, long fast, string result)> drives = new();
        readonly List<long> smoothFrames = new();
        readonly List<(long stamp, long server, bool acquiring)> fastFrames = new();
        long lastStamp;
        double initialLag;
        internal double Smooth;
        internal GuestClock Comparison;
        GuestClock Observed => DriveMode == "production" ? session.Clock : Comparison;
        double ObservedTime => DriveMode == "production" ? session.MatchTime : Comparison.Time;
        bool TraceFast => DriveMode == "fast" || DriveMode == "production";

        // Use the guest's own monotonic elapsed time. Only the audit uses shared QPC.
        // Keep the estimate alive through countdown, pause, lobby and redraw.
        internal void UpdateEstimates()
        {
            long stamp = Watch.GetTimestamp();
            double now = (double)stamp / Watch.Frequency;
            double raw = session.Manager.ServerTime.Time;
            if (lastStamp == 0)
            {
                Smooth = raw - initialLag;
                if (DriveMode == "fast")
                    Comparison = new GuestClock(now, Smooth);
            }
            else
            {
                double dt = (stamp - lastStamp) / (double)Watch.Frequency;
                Smooth = Math.Max(Smooth + .99 * dt, Math.Min(Smooth + 1.10 * dt, raw));
            }
            Comparison?.Advance(now, raw, session.Room.State,
                session.Street.Open ? session.Street.Round : (ushort)0);
            lastStamp = stamp;
        }

        internal void RecordDrive(ulong player, ushort round, ushort seq, int tick, int raw, int detail, string result)
        {
            QueryPerformanceCounter(out long stamp);
            long observed = !Host && TraceFast ? Micros(ObservedTime) : 0;
            drives.Add((Micros((double)stamp / counterHz), player, round, seq, tick, raw, detail, observed, result));
        }

        // Windows performance counter values share an epoch across these local players.
        // Keep Mono's Stopwatch alongside it to audit the original six-second check.
        [DllImport("kernel32.dll")]
        static extern bool QueryPerformanceCounter(out long count);
        [DllImport("kernel32.dll")]
        static extern bool QueryPerformanceFrequency(out long frequency);

        struct ClockFrame
        {
            public long Wall, Mono, Server, Until, Tick, EndTick;
            public int Draw, Delta;
            public string Stage, Marker;
        }

        long counterHz;
        List<ClockFrame> clockFrames;
        static long Micros(double seconds) => (long)Math.Round(seconds * 1000000);

        ClockFrame RecordClock(string marker)
        {
            var state = session.Room.State;
            var match = session.Live?.Match;
            Require(QueryPerformanceCounter(out long stamp), "performance counter");
            var row = new ClockFrame
            {
                Wall = Micros((double)stamp / counterHz),
                Mono = Micros((double)Watch.GetTimestamp() / Watch.Frequency),
                Server = Micros(session.Manager.ServerTime.Time),
                Until = Micros(state.Until),
                Draw = state.Draw,
                Stage = state.Active ? state.Stage.ToString() : "Lobby",
                Tick = match?.Now ?? -1,
                EndTick = match == null ? -1 : state.Stage == Phase.Countdown ? match.Starts : match.Deadline,
                Delta = (int)Micros(Time.unscaledDeltaTime),
                Marker = marker
            };
            clockFrames.Add(row);
            if (DriveTrial && !Host)
            {
                UpdateEstimates();
                smoothFrames.Add(Micros(Smooth));
                if (TraceFast)
                    fastFrames.Add((Micros(Observed.Stamp), Micros(ObservedTime), Observed.Acquiring));
            }
            return row;
        }

        void LateUpdate()
        {
            if (clockFrames != null && session.Room)
                RecordClock(Time.timeScale == 0 ? "paused" : "frame");
        }

        // The detached session invokes this once, inside the Connected transition.
        internal static Action LoadConnected;

        void PrepareLoad(string[] args)
        {
            Require(QueryPerformanceFrequency(out counterHz) && counterHz > 0, "counter frequency");
            var frames = new List<ClockFrame>(2400);
            int drive = Array.IndexOf(args, "-driveClock");
            if (drive >= 0)
            {
                DriveMode = args[drive + 1];
                if (index == 1 && args.Contains("-lateStart")) initialLag = .350;
                DriveTrial = this;
            }
            LoadConnected = () =>
            {
                LoadConnected = null;
                clockFrames = frames;
                RecordClock("connected");
            };
        }

        IEnumerator LoadCheck(int birds)
        {
            Require(clockFrames != null, "connection observation");
            var packets = new List<(long wall, int next, SyncProbe.Observation sync)>(512);
            RecordClock("barrier");
            using (SyncProbe.Listen(session.Manager, sync =>
            {
                QueryPerformanceCounter(out long stamp);
                packets.Add((Micros((double)stamp / counterHz), clockFrames.Count, sync));
            }))
            {
                yield return Barrier("sync-listeners");
                for (int draw = 1; draw <= 2; ++draw)
                    yield return LoadDraw(draw, birds);
            }
            RecordClock("closed");
            // Defer all trace I/O until the second lobby.
            if (DriveTrial)
            {
                DriveTrial = null;
                if (!Host)
                    File.WriteAllLines(FileFor("smooth", index), smoothFrames.Select(t => t.ToString()));
                if (!Host && TraceFast)
                {
                    using var fast = new StreamWriter(FileFor("fast", index));
                    fast.WriteLine("mono_us,server_us,acquiring");
                    foreach (var f in fastFrames)
                        fast.WriteLine($"{f.stamp},{f.server},{(f.acquiring ? 1 : 0)}");
                }
                using var output = new StreamWriter(FileFor("drive", index));
                output.WriteLine(Host ? "wall_us,client,draw,seq,tick,host,previous,result" :
                    "wall_us,client,draw,seq,tick,raw,smooth," + (TraceFast ? "fast_us," : "") + "result");
                foreach (var d in drives)
                {
                    string fastTick = !Host && TraceFast ? $"{d.fast}," : "";
                    output.WriteLine($"{d.stamp},{d.player},{d.round},{d.seq},{d.tick},{d.raw},{d.detail},{fastTick}{d.result}");
                }
            }
            using (var output = new StreamWriter(FileFor("sync", index)))
            {
                output.WriteLine("wall_us,next_row,client,tick,delivery,server_error_us,local_error_us,threshold_us,rtt_us,buffer_us");
                foreach (var (wall, next, s) in packets)
                {
                    string detail = Host ? $"{s.Delivery},0,0,0,0,0" :
                        $"receive,{Micros(s.ServerError)},{Micros(s.LocalError)},{Micros(s.Threshold)}," +
                        $"{Micros(s.Rtt)},{Micros(s.Buffer)}";
                    output.WriteLine($"{wall},{next},{s.Client},{s.Tick},{detail}");
                }
            }
            using (var output = new StreamWriter(FileFor("clock", index)))
            {
                output.WriteLine("wall_us,mono_us,server_us,until_us,draw,stage,tick,end_tick,delta_us,marker");
                foreach (var r in clockFrames)
                    output.WriteLine($"{r.Wall},{r.Mono},{r.Server},{r.Until},{r.Draw},{r.Stage}," +
                        $"{r.Tick},{r.EndTick},{r.Delta},{r.Marker}");
            }
            clockFrames = null;
            yield return Barrier("clocks-saved");
            yield return CloseSession("load-offline");
        }

        const Errands LoadCard = Errands.Paper | Errands.Bench | Errands.Window;

        void CompleteLoadCard(MatchRound match, ulong buyer)
        {
            // Stage the three station observations in the skipped interval, after sampling.
            match.SetMenu(match.Id, buyer, false);
            uint action = 0;
            foreach (var stop in new[] { Errands.Paper, Errands.Bench, Errands.Window })
            {
                match.Step(match.Id, match.Now + 1);
                Require(match.ObserveErrand(match.Id, match.Now, buyer, ++action, stop, ErrandCard.Signal.Begin)
                    == ErrandCard.Visit.Active, "load visit");
                int duration = ErrandCard.Duration(stop);
                for (int i = 1; i <= duration; ++i)
                {
                    match.Step(match.Id, match.Now + 1);
                    var result = match.ObserveErrand(match.Id, match.Now, buyer, action, stop, ErrandCard.Signal.Aligned);
                    Require(result == (i == duration ? ErrandCard.Visit.Finished : ErrandCard.Visit.Active),
                        "load service");
                }
                Require(match.ObserveErrand(match.Id, match.Now, buyer, action, stop, ErrandCard.Signal.Aligned)
                    == ErrandCard.Visit.Ignored, "load duplicate");
            }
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
            // Barrier(stage, true) reserves stage + "-ready" for the pre-pause samples.
            yield return Barrier(stage + "-seated");
            if (Host)
            {
                room.Shuffle = new System.Random(draw == 2 ? 58 : clients == 3 ? 61 : 59);
                room.Cards = new StationDraw(1);
                ticks.Tick += Begin;
                Require(room.StartMatch(), "load start");
                ticks.Tick += End;
            }
            yield return Until(() => session.Street.Ready && game.Player && Mine.Shown &&
                room.State.Active && room.State.Stage == Phase.Countdown, "load countdown");
            game.PauseControls();
            var assigned = Mine.IsPigeon ? Errands.None : LoadCard;
            yield return Until(() => Mine.Own.Equals(new Score { Assigned = assigned }), "load private card");
            Require(room.State.Draw == draw && session.Street.Round == draw &&
                session.Street.Count == 30 + 5 * (clients - birds), "load opening");
            CheckLoadPrivacy(birds);
            yield return Until(() => room.Running, "load play");
            double start = Time.realtimeSinceStartupAsDouble;
            int first = micros.Count;
            while (Time.realtimeSinceStartupAsDouble - start < 6)
            {
                CheckLoadPrivacy(birds);
                if (DriveTrial && !Host)
                {
                    // Exercise the real rate limiter and unreliable movement channel.
                    int half = (int)((Time.realtimeSinceStartupAsDouble - start) * 2);
                    Mine.Drive(half % 2 == 0 ? Vector3.forward : Vector3.back, 0, false);
                }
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
            var sample = RecordClock("sample");
            Debug.Log($"LOAD clock {draw} {(sample.Wall + sample.Until - sample.Server) / 1000}");
            yield return Barrier(stage, true);
            if (Host)
            {
                var match = session.Live.Match;
                if (draw == 1)
                {
                    ulong buyer = session.Avatars.Values.Where(a => !a.IsPigeon).Max(a => a.Player);
                    Require(buyer != Me, "guest finisher");
                    CompleteLoadCard(match, buyer);
                }
                RecordClock("skip");
                match.Step(match.Id, match.Deadline - Hz);
            }
            yield return Until(() => room.State.Stage == Phase.Finished, "load finish");
            yield return new WaitForSecondsRealtime(.8f);
            CheckLoadPrivacy(birds);
            var state = room.State;
            Require(!room.Running && state.Draw == draw && state.Limit == clients - birds &&
                Mine.Alive && Mine.Own.Equals(new Score { Assigned = assigned,
                    Done = Mine.Own.Paper ? LoadCard : Errands.None }), "load recap");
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
