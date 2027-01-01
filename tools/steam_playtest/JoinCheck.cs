// Detached loopback check of joins that must fail. One extra process knocks while the others hold their seats.
// It always starts from the same public entry points as the menu and must end offline with solo play working.
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        bool Outsider => index == clients;

        // The outsider takes part in these barriers, unlike the ordinary ones.
        IEnumerator Everyone(string stage)
        {
            File.WriteAllText(FileFor(stage, index), "");
            yield return Until(() => Enumerable.Range(0, clients + 1).All(i => File.Exists(FileFor(stage, i))), stage, 60);
        }

        IEnumerator JoinCheck()
        {
            yield return Everyone("join-full");
            if (Outsider) yield return Refused("full");
            yield return Everyone("join-full-done");
            Roster("full", clients);

            // One seat leaves, so that only the version can be wrong.
            bool spare = index == clients - 1;
            if (spare)
            {
                session.Leave();
                yield return Until(() => !session.Online, "spare seat leaves");
            }
            else if (!Outsider)
                yield return Until(() => session.Room.Count == clients - 1, "free seat");
            yield return Everyone("join-version");
            if (Outsider)
            {
                var config = session.Manager.NetworkConfig;
                ++config.ProtocolVersion;
                yield return Refused("version");
                --config.ProtocolVersion;
            }
            yield return Everyone("join-version-done");
            if (!spare) Roster("version", clients - 1);

            yield return Everyone("join-cancel");
            if (Outsider)
            {
                // From the same frame up to after the host has already admitted this player.
                foreach (int wait in new[] { 0, 1, 50, 120, 250, 500, 1000 })
                {
                    session.StartSession(false, transport);
                    if (wait == 1) yield return null;
                    else if (wait > 1) yield return new WaitForSecondsRealtime(wait / 1000f);
                    string at = session.State.ToString();
                    session.Leave();
                    float from = Now;
                    yield return Until(Offline, "cancelled join ends", 8);
                    Require(session.Message == "", "a cancelled join shows an error: " + session.Message);
                    Debug.Log($"JOIN cancel {wait} {at} {Seconds(from)}");
                }
            }
            yield return Everyone("join-cancel-done");
            if (!Outsider && !spare)
            {
                yield return Until(() => session.Room.Count == clients - 1, "ghost seat after a cancelled join", 12);
                Roster("cancel", clients - 1);
            }

            yield return Everyone("join-started");
            var room = session.Room;
            if (Host) room.SetPigeons(1);
            if (!Outsider && !spare)
            {
                yield return new WaitForSecondsRealtime(.5f);
                if (!Host) room.ReadyRpc(true);
                // A guest can see the match start without seeing that everybody was ready.
                yield return Until(() => room.CanStart || !Host && room.State.Active, "everybody ready");
                if (Host)
                {
                    File.WriteAllText(FileFor("join-can-start", 0), "");
                    Require(room.StartMatch(), "match start");
                }
                yield return Until(() => room.State.Active && room.State.Stage == Phase.Countdown, "countdown", 40);
                if (Host) File.WriteAllText(FileFor("join-countdown", 0), "");
            }
            if (Outsider)
            {
                yield return Until(() => File.Exists(FileFor("join-countdown", 0)), "countdown", 60);
                yield return Refused("countdown");
            }
            yield return Everyone("join-countdown-done");
            if (!Outsider && !spare)
            {
                yield return Until(() => room.Running, "play");
                Roster("countdown", clients - 1);
            }
            yield return Everyone("join-playing");
            if (Outsider) yield return Refused("playing");
            yield return Everyone("join-playing-done");
            if (!Outsider && !spare)
            {
                Require(room.State.Active && room.State.Stage == Phase.Playing && room.State.Draw == 1 &&
                    session.Street.Ready && game.Player, "the match kept running");
                Roster("playing", clients - 1);
                if (Host) room.ReturnToLobby();
                yield return Until(() => !session.InRound && NoPlayers(), "back to the lobby");
            }

            // The same player gets in as soon as there is a seat and no match.
            yield return Everyone("join-retry");
            if (Outsider)
            {
                float from = Now;
                for (int tries = 1; session.State != PlazaSession.Phase.Connected; ++tries)
                {
                    Require(tries < 4, "retry after the refusals: " + session.Message);
                    session.StartSession(false, transport);
                    yield return Until(() => session.State is PlazaSession.Phase.Connected or PlazaSession.Phase.Offline, "retry");
                }
                Debug.Log($"JOIN retry {Seconds(from)}");
            }
            if (!spare)
            {
                yield return Until(() => session.Room && session.Room.Count == clients, "the retry has a seat");
                Roster("retry", clients);
            }
            yield return Everyone("join-end");
            if (Host) session.Leave();
            yield return Until(Offline, "host closes", 20);
        }

        static string Seconds(float from) => (Time.realtimeSinceStartup - from).ToString("F2", CultureInfo.InvariantCulture);

        void Roster(string stage, int seats)
        {
            if (Outsider) return;
            Require(session.State == PlazaSession.Phase.Connected && session.Room.Count == seats &&
                Enumerable.Range(0, seats).Select(i => session.Room[i].ClientId).Distinct().Count() == seats &&
                (!Host || session.Manager.ConnectedClientsIds.Count == seats), $"{stage} roster {session.Room?.Count}");
            Debug.Log($"JOIN roster {stage} {seats}");
        }

        IEnumerator Refused(string why)
        {
            float from = Now;
            bool entered = false;
            session.StartSession(false, transport);
            while (session.Online)
            {
                entered |= session.State == PlazaSession.Phase.Connected;
                Require(Now - from < 30, $"{why} join never ended, {session.State}");
                yield return null;
            }
            Require(!entered && Offline(), why + " join was let in or left something behind");
            Debug.Log($"JOIN refused {why} {Seconds(from)} {session.Message}");
            yield return new WaitForSecondsRealtime(.3f);
            Require(session.Crowd.Running && session.Crowd.People.Count > 0, "solo plaza after " + why);
            string message = session.Message;
            game.Choose(TeamTest.Team.Human);
            Require(game.Player && !game.Player.GetComponent<PlazaAvatar>(), "solo after " + why);
            game.EndLocalPlay();
            game.ShowMenu(true);
            Require(message != "", "no explanation for " + why);
        }
    }
}
