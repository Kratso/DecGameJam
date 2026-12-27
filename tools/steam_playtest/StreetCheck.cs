// T6 is compiled only in the detached verification player.
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        // Pick a reproducible draw without telling a guest who controls a pedestrian.
        void DrawPair(bool hostIsBird)
        {
            Require(Host && session.Room.Count == 2, "pair draw");
            for (int seed = 1; seed <= 100; ++seed)
            {
                UnityEngine.Random.InitState(seed);
                UnityEngine.Random.Range(0, 1);
                int bird = UnityEngine.Random.Range(0, 2) == 0 ? 1 : 0;
                if ((session.Room[bird].ClientId == Me) != hostIsBird) continue;
                UnityEngine.Random.InitState(seed);
                session.Room.Draw();
                Require(Mine.IsPigeon == hostIsBird, "fixture role");
                return;
            }
            Require(false, "no seed for the requested draw");
        }

        static void StreetEvent(ushort round, int tick, PlazaStreet.Kind kind, PublicBody b)
        {
            string pose = kind == PlazaStreet.Kind.Hide ? "-" : $"{b.Look}.{(int)b.Hold}.{b.Gesture}.{b.Gestures}.{b.ActionTick}.{b.KioskPlace}";
            Debug.Log($"T6 event {round} {tick} {kind} {b.Id}.{b.Generation} {pose}");
        }

        IEnumerator StreetSnapshot(string stage)
        {
            if (Host) Time.timeScale = 0;
            yield return Barrier(stage + "-paused");
            yield return new WaitForSecondsRealtime(1.2f);
            var bodies = session.Street.Bodies().ToList();
            Debug.Log($"PLAZA street {stage} " + string.Join(" ", bodies.Select(b =>
                $"{b.body.Id}.{b.body.Generation}.{b.body.Look}.{(int)b.body.Hold}." +
                $"{b.body.Gesture}.{b.body.Gestures}.{b.body.ActionTick}.{b.body.KioskPlace}:" +
                $"{Mathf.RoundToInt(b.transform.position.x * 100)},{Mathf.RoundToInt(b.transform.position.z * 100)}")));
            Debug.Log($"T6 headings {stage} " + string.Join(" ", bodies.Select(b =>
                $"{b.body.Id}:{Mathf.RoundToInt(b.transform.eulerAngles.y * 100)}")));
            yield return Barrier(stage + "-captured");
        }

        // Force turnover without waiting for the rest of the 255-ID pool to leave naturally.
        // Only the fixture retires this pedestrian. The production allocator, entrance,
        // replication, generation check and the ordinary walker handle the replacement.
        byte Retire(Walker visitor)
        {
            var street = session.Street;
            var record = street.Bodies().Single(b => b.transform == visitor.Actor.transform).body;
            visitor.Cancel();
            visitor.Release();
            session.Crowd.People.Remove(visitor);
            visitor.Actor.SetActive(false);
            Destroy(visitor.Actor);
            Debug.Log($"T6 retire {record.Id}.{record.Generation}");
            return record.Id;
        }

        IEnumerator StreetCheck()
        {
            var street = session.Street;
            var crowd = session.Crowd;
            int cameras = FindObjectsByType<Camera>().Length;
            // Hold the guest before it can materialize and acknowledge its baseline.
            for (int draw = 1; draw <= 3; ++draw)
            {
                if (!Host) session.enabled = false;
                yield return Barrier($"before-{draw}");
                if (Host) DrawPair(draw == 2);
                yield return Until(() => session.InRound && street.Open && street.Round == draw &&
                    session.Avatars.ContainsKey(Me), "baseline received");
                yield return new WaitForSecondsRealtime(.25f);
                Require(!street.Ready && !game.Player && crowd.HostSteps == 0 &&
                    !Mine.GetComponent<HumanControls>() && !Mine.GetComponent<PigeonControls>(), "early control");
                yield return Barrier($"held-{draw}");
                if (draw != 1)
                {
                    if (!Host) session.enabled = true;
                    yield return Until(() => street.Ready && game.Player && Mine.Shown && street.Count == 9, "bound");
                    game.PauseControls();
                    Require(game.Player == Mine.gameObject && Mine.IsOwner && Mine.IsPigeon == (Host == (draw == 2)),
                        "wrong local binding");
                    Require(FindObjectsByType<HumanControls>().Length + FindObjectsByType<PigeonControls>().Length == 1 &&
                        FindObjectsByType<Camera>().Length == cameras, "duplicate control or camera");
                    yield return Barrier($"playing-{draw}");
                }
                if (draw == 3) break;
                if (Host) session.Room.ReturnToLobby();
                yield return Until(() => !session.InRound && !street.Open && NoPlayers(), "cancelled draw");
                session.enabled = true;
                yield return null;
                Require(!street.Ready && crowd.HostSteps == 0 && !crowd.Running && !crowd.People.Any() &&
                    !GameObject.Find("Street") && !GameObject.Find("Players in the street") &&
                    FindObjectsByType<Camera>().Length == cameras, "leak after abort");
                Debug.Log($"T6 abort {draw} clear");
                yield return Barrier($"aborted-{draw}");
            }

            Require(street.Bodies().GroupBy(b => b.body.Look).Count(g => g.Count() >= 2) == 4, "matching looks");
            if (Host)
                Require(crowd.Running && crowd.People.Count == 8 && session.Avatars.Count == 2, "host simulation");
            else
                Require(!crowd.Running && !crowd.People.Any() && crowd.Lines.All(l => l.Count == 0) &&
                    session.Avatars.Count == 1 && Mine.IsPigeon && Mine.ToDo == 0 && Mine.AtStop.Equals(default) &&
                    Mine.Done == 0 && session.Manager.SpawnManager.SpawnedObjects.Count == 2, "bird received private data");
            var fields = typeof(PublicBody).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Debug.Log($"T6 view {(Host ? "street" : "perch")} fields=" + string.Join(",", fields.Select(f => f.Name).OrderBy(n => n)));
            // Subscribe on both sides while the host is stationary so the traces have the same endpoints.
            yield return StreetSnapshot("opening");
            street.Changed += StreetEvent;
            yield return Barrier("listening-events");
            // The guest may take more than three ticks to receive Play. A cumulative threshold
            // would then anchor this sample before the deliberate 1.2 second snapshot pause.
            int pausedSteps = crowd.HostSteps;
            if (Host) Time.timeScale = 1;
            yield return Until(() => !Host || crowd.HostSteps >= pausedSteps + 3, "clock resumed");
            int tick = crowd.HostTick, steps = crowd.HostSteps;
            yield return new WaitForSecondsRealtime(2);
            if (Host)
            {
                Debug.Log($"T6 clock steps={crowd.HostSteps - steps} ticks={crowd.HostTick - tick}");
                Require(crowd.HostTick - tick == crowd.HostSteps - steps && crowd.HostSteps - steps >= 50, "clock drift");
            }
            yield return StreetSnapshot("actions");
            for (int visit = 1; visit <= 2; ++visit)
            {
                byte id = 0;
                if (Host)
                {
                    id = Retire(crowd.People.Last());
                    yield return Until(() => street.Count == 8, "departure");
                }
                yield return StreetSnapshot($"gone-{visit}");
                Require(street.Count == 8, "visitor still present");
                if (Host)
                {
                    var pool = (BodyIds)typeof(PlazaStreet).GetField("ids", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(street);
                    for (int i = 0; i < byte.MaxValue - street.Count - 1; ++i)
                        pool.Return(pool.Take().id);
                    Time.timeScale = 1;
                    yield return Until(() => street.Find(id, (byte)(visit + 1)), "entrance with reused ID");
                }
                yield return Barrier($"entered-{visit}");
                yield return new WaitForSecondsRealtime(1.5f);
                yield return StreetSnapshot($"restored-{visit}");
                Require(street.Count == 9, "wrong population after turnover");
            }
            street.Changed -= StreetEvent;
            if (!Host)
                Debug.Log($"T6 motion gaps={street.MotionGaps}");
            yield return Barrier("end-events");
            Time.timeScale = 1;
            yield return CloseSession("t6-offline");
            game.Choose(TeamTest.Team.Human);
            yield return null;
            Require(game.Player && game.Player.GetComponent<HumanControls>() && !game.Player.GetComponent<PlazaAvatar>() &&
                !street.Open && !street.Ready && crowd.Running && crowd.HostSteps == 0 && crowd.People.Count == 8 &&
                FindObjectsByType<Camera>().Length == cameras && FindObjectsByType<HumanControls>().Length == 1, "solo reset");
            Debug.Log("T6 solo clear");
        }
    }
}
