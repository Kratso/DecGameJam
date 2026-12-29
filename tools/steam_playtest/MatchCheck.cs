// Detached loopback check of the shipped match flow. The host only stages positions, the role order and the
// quiet middle of the clock. Ready, countdown, inputs, contacts, credit and results are the real ones.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        string Role => Mine.IsPigeon ? "bird" : "human";
        Vector3 CounterAim(Vector3 feet) => feet + Vector3.up * 1.2f;
        Vector3 CounterStart(Vector3 feet) => CounterAim(feet) - Kiosk.Face * 3.2f + Vector3.up * 1.8f;

        // Optional review pictures. The checks keep the menu open, so close it only for the frame being drawn.
        IEnumerator Picture(string name, bool menu = false)
        {
            if (!Environment.GetCommandLineArgs().Contains("-pictures")) yield break;
            game.ShowMenu(menu);
            yield return new WaitForEndOfFrame();
            var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            using (var file = File.Create(Path.Combine(folder, $"{name}-{index}.ppm")))
            {
                var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{shot.width} {shot.height}\n255\n");
                file.Write(header, 0, header.Length);
                var pixels = shot.GetRawTextureData();
                for (int row = shot.height - 1; row >= 0; --row)
                    file.Write(pixels, row * shot.width * 3, shot.width * 3);
            }
            Destroy(shot);
            game.PauseControls();
        }

        IEnumerator MatchCheck()
        {
            yield return NeighbourThenPaper();
            yield return LastHumanDown();
            yield return CancelledCountdown();
            yield return CloseSession("match-offline");
        }

        IEnumerator StartScored(int draw, bool hostIsBird)
        {
            var room = session.Room;
            string stage = $"match-{draw}";
            Require(!room.State.Active && !room.CanStart && !room.IsReady(0) && !room.IsReady(1), "stale readiness");
            if (Host)
            {
                Require(!room.StartMatch() && !session.InRound, "started before everybody was ready");
                room.SetPigeons(1);
            }
            yield return Barrier(stage + "-lobby");
            if (!Host) room.ReadyRpc(true);
            yield return Until(() => room.CanStart, "guest ready");
            if (draw == 1) yield return Picture("1-lobby", true);
            yield return Barrier(stage + "-ready");
            if (draw == 1)
            {
                // A rule change needs everybody's agreement again.
                if (Host) room.SetLimit(2);
                yield return Until(() => room.Limit == 2 && !room.CanStart, "limit clears readiness");
                yield return Barrier(stage + "-limit");
                if (!Host) room.ReadyRpc(true);
                yield return Until(() => room.CanStart, "guest ready again");
                yield return Barrier(stage + "-ready-again");
            }
            if (Host)
            {
                // The room shuffles two seats with one coin toss. One leaves the host first, as the bird.
                int seed = 1;
                while (new System.Random(seed).Next(2) == 1 != hostIsBird) ++seed;
                room.Shuffle = new System.Random(seed);
                // Newspaper, bench and shop window. A letter is a decoy.
                room.Cards = new StationDraw(1);
                Require(room.StartMatch(), "start match");
            }
            yield return Until(() => session.Street.Ready && game.Player && Mine.Shown &&
                room.State.Active && room.State.Stage >= Phase.Countdown, "scored draw");
            game.PauseControls();
            Require(room.State.Stage == Phase.Countdown && !room.Running && room.State.Draw == draw &&
                session.Street.Round == draw && Mine.IsPigeon == (Host == hostIsBird),
                $"countdown {room.State.Stage} draw {room.State.Draw} {Role}");
            var list = Mine.IsPigeon ? Errands.None : Errands.Paper | Errands.Bench | Errands.Window;
            yield return Until(() => Mine.Own.Equals(new Score { Assigned = list }), "private list");
            Debug.Log($"MATCH countdown {draw} {Role} {room.State.Limit}");
            if (draw == 1) yield return Picture("2-countdown");
        }

        // Controls stay shut until the clock starts, whatever a player sends.
        IEnumerator PushThroughCountdown()
        {
            var from = Mine.Shown.position;
            while (!session.Room.Running)
            {
                Require(Vector3.Distance(from, Mine.Shown.position) < .02f, "moved before play");
                Mine.Drive(Mine.Shown.forward, 1, true);
                Mine.ActRpc(PlazaAvatar.Action.Jump, default);
                yield return null;
            }
            Mine.StopInput();
            float left = (float)(session.Room.State.Until - session.Manager.ServerTime.Time);
            Require(left > 178 && left < 180.6f, $"clock starts at {left}");
        }

        void HoldAt(PigeonMotor motor, Vector3 point)
        {
            var shape = motor.GetComponent<CharacterController>();
            shape.enabled = false;
            motor.transform.position = point;
            shape.enabled = true;
            Physics.SyncTransforms();
        }

        IEnumerator ShowResult(int draw, Result expected)
        {
            var room = session.Room;
            yield return Until(() => room.State.Stage == Phase.Finished, "result");
            yield return Until(() => game.MenuOpen && !session.Voice.Talking, "result menu");
            // Private results travel on their own objects and can arrive after the public one.
            yield return new WaitForSecondsRealtime(.8f);
            var own = Mine.Own;
            var state = room.State;
            Require(state.Outcome == expected && !room.Running, $"result {state.Outcome}");
            int steps = session.Crowd.HostSteps;
            yield return new WaitForSecondsRealtime(.3f);
            Require(session.Crowd.HostSteps == steps, "street ran behind the result");
            Debug.Log($"MATCH result {draw} {state.Outcome} {state.Mistakes} {state.Elapsed}");
            Debug.Log($"MATCH own {draw} {Role} {(int)own.Assigned} {(int)own.Done} {own.Hits} {own.Mistakes} {own.Misses} {Mine.Alive}");
            yield return Picture($"{4 + draw}-result", true);
            yield return Barrier($"match-{draw}-result");
        }

        IEnumerator BackToLobby(int draw, Stop reason)
        {
            if (Host) session.Room.ReturnToLobby();
            yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open &&
                !session.Room.State.Active, "back to the lobby");
            Require(session.Room.State.Stop == reason && session.Room.Count == 2 && session.Live == null &&
                Kiosk.Count == 0 && session.Crowd.People.Count == 0, $"lobby after {session.Room.State.Stop}");
            Debug.Log($"MATCH lobby {draw} {session.Room.State.Stop}");
            if (reason != Stop.None) yield return Picture("7-cancelled", true);
            yield return Barrier($"match-{draw}-closed");
        }

        IEnumerator NeighbourThenPaper()
        {
            yield return StartScored(1, true);
            yield return PushThroughCountdown();
            var room = session.Room;
            var motor = session.Avatars.Values.Single(a => a.IsPigeon).GetComponent<PigeonMotor>();
            if (Host)
            {
                // The only neighbour is still at the counter.
                Mine.ActRpc(PlazaAvatar.Action.Jump, default);
                yield return Until(() => motor.Current == PigeonMotor.Mode.Fly, "takeoff");
                var feet = Kiosk.At(0).Position;
                HoldAt(motor, CounterStart(feet));
                Mine.ActRpc(PlazaAvatar.Action.Dive, CounterAim(feet));
                Require(motor.Current == PigeonMotor.Mode.Dive, "dive released");
            }
            yield return Until(() => room.State.Mistakes == 1, "neighbour hit");
            yield return Until(() => motor.Current == PigeonMotor.Mode.Perch && motor.RecoveryLeft > 5 &&
                (!Mine.IsPigeon || Mine.Own.Mistakes == 1), "roof penalty");
            Require(room.Running && Mine.Alive, "one mistake of two ended the match");
            if (Mine.IsPigeon)
            {
                Mine.ActRpc(PlazaAvatar.Action.Jump, default);
                yield return new WaitForSecondsRealtime(.5f);
                Require(motor.Current == PigeonMotor.Mode.Perch, "left the roof during the penalty");
            }
            Debug.Log($"MATCH neighbour 1 {Role} {Mine.Own.Mistakes} {Mine.Own.LastContact}");
            yield return Picture("3-penalty");
            yield return Barrier("match-1-penalty");

            foreach (var stop in new[] { Errand.Paper, Errand.Post, Errand.Bench, Errand.Window })
                yield return VisitStop(stop);
            if (Host)
            {
                var match = session.Live.Match;
                match.Step(match.Id, match.Deadline - 2 * Hz);
            }
            yield return ShowResult(1, Result.LivingFinisher);
            yield return BackToLobby(1, Stop.None);
        }

        // The guest presses E for real. The host only clears the line and saves them the walk.
        IEnumerator VisitStop(Errand stop)
        {
            var line = session.Crowd.Lines[(int)stop];
            if (Host)
            {
                while (line.Count > 0)
                {
                    var npc = line.At(line.Count - 1);
                    Require(!npc.Guided, "fixture tried to release the player's ticket");
                    npc.Release();
                    session.Crowd.People.Remove(npc);
                    npc.Actor.SetActive(false);
                    Destroy(npc.Actor);
                }
                StandAt(line.Tail);
            }
            yield return Barrier($"match-1-{stop}-counter");
            if (!Mine.IsPigeon)
            {
                yield return Until(() => Mine.Available == PlazaAvatar.OfferAt(stop), $"{stop} offer");
                Mine.ActRpc(PlazaAvatar.Action.Interact, default);
                yield return Until(() => Mine.AtStop.Step == PlazaAvatar.Step.Buying && Mine.AtStop.Stop == stop,
                    $"{stop} service");
                if (stop == Errand.Bench) yield return Picture("4-bench");
                yield return Until(() => Mine.AtStop.Step == PlazaAvatar.Step.None, $"{stop} finished");
                yield return new WaitForSecondsRealtime(.5f);
            }
            yield return Barrier($"match-1-{stop}-done");
            Debug.Log($"MATCH stop 1 {stop} {Role} {(int)Mine.Own.Done}");
        }

        IEnumerator LastHumanDown()
        {
            yield return StartScored(2, false);
            if (Host)
            {
                ThinLine(0);
                StandAt(Kiosk.Slot(0));
            }
            yield return Barrier("match-2-staged");
            yield return Until(() => session.Room.Running, "second match");
            var motor = session.Avatars.Values.Single(a => a.IsPigeon).GetComponent<PigeonMotor>();
            var feet = Kiosk.Slot(0);
            var start = CounterStart(feet);
            if (Host)
            {
                yield return Until(() => motor.Current == PigeonMotor.Mode.Fly, "guest takeoff");
                // Hold the hover while the guest's view catches up. Its own dive then takes over.
                while (motor.Current == PigeonMotor.Mode.Fly && session.Room.Running)
                {
                    HoldAt(motor, start);
                    yield return null;
                }
            }
            else
            {
                Mine.ActRpc(PlazaAvatar.Action.Jump, default);
                yield return Until(() => Vector3.Distance(motor.transform.position, start) < .3f, "hover arrives");
                Mine.ActRpc(PlazaAvatar.Action.Dive, CounterAim(feet));
            }
            yield return ShowResult(2, Result.LastHumanDown);
            yield return BackToLobby(2, Stop.None);
        }

        IEnumerator CancelledCountdown()
        {
            yield return StartScored(3, true);
            yield return Barrier("match-3-started");
            yield return BackToLobby(3, Stop.Cancelled);
        }
    }
}
