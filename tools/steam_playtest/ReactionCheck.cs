// Only the detached player drives the host dive. Both views use the normal street channel.
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using static HumanosVsPalomas.MatchRound;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        IEnumerator ReactionCheck()
        {
            for (ushort draw = 1; draw <= 2; ++draw)
            {
                yield return ReactionDraw(draw);
                if (Host) session.Room.ReturnToLobby();
                yield return Until(() => !session.InRound && NoPlayers() && !session.Street.Open, "reaction reset");
                Require(Kiosk.Count == 0 && session.Crowd.People.Count == 0, "reaction survived reset");
                yield return Barrier($"reaction-reset-{draw}");
            }
            yield return CloseSession("reaction-offline");
        }

        IEnumerator ReactionDraw(ushort draw)
        {
            var street = session.Street;
            var crowd = session.Crowd;
            if (Host)
            {
                Time.timeScale = 0;
                DrawPair(draw == 1);
            }
            yield return Until(() => street.Ready && game.Player && Mine.Shown && street.Count == 5, "reaction draw");
            game.PauseControls();
            Require(draw == street.Round && Mine.IsPigeon == (Host == (draw == 1)), "wrong reaction role");
            street.Changed += StreetEvent;
            yield return StreetSnapshot($"line-{draw}");

            MatchRound match = null;
            Walker[] waiting = null;
            int start = crowd.HostSteps;
            if (Host)
            {
                var bird = session.Avatars.Values.Single(a => a.IsPigeon).Player;
                var seats = new[] { bird, Shopper.Player };
                match = new MatchRound(draw, 0, seats, 1, null);
                foreach (var owner in seats) match.Loaded(draw, owner, 0);
                match.Step(draw, match.Starts);
                var victim = Kiosk.At(0);
                waiting = crowd.People.Where(w => w != victim).ToArray();
                var visit = street.Bodies().Single(p => p.transform == victim.Actor.transform).body;
                var at = victim.Actor.transform.position;
                var body = new DiveBody(visit.Id, visit.Generation, null, at, at);
                new RoundReactions(match, session, w => Retire(w) == visit.Id);
                var cover = new DiveSweep(session.Layout.gameObject.scene.GetPhysicsScene(),
                    session.Layout.GetComponentsInChildren<Collider>());
                var dives = new RoundDives(match, cover);
                Require(dives.Release(new Dive(draw, bird, 1), PigeonMotor.Mode.Fly,
                    at + Vector3.up * 2.2f, 0, at) == Rejection.None, "release at counter");
                dives.Step(match.Now + 1, new[] { body });
                Require(match.Mistakes == 1 && match.ForOwner(bird).AttackAt == match.Now + 300 &&
                    victim.Ticket == 0 && !victim.Actor.activeSelf && Kiosk.Count == 0 &&
                    waiting.Length == 3 && waiting.All(w => w.Fleeing && w.Ticket == 0), "impact and flight");
            }

            yield return Until(() => street.Count == 4, "one casualty");
            yield return StreetSnapshot($"vacancy-{draw}");
            if (Host)
            {
                Time.timeScale = 1;
                yield return Until(() => crowd.HostSteps >= start + 48, "moving away");
                Require(waiting.All(w => w.Fleeing), "reaction ended early");
            }
            yield return StreetSnapshot($"moving-{draw}");
            if (Host)
            {
                Time.timeScale = 1;
                yield return Until(() => crowd.HostSteps >= start + 150 && crowd.People.Count == 4, "recovery");
                Require(waiting.All(w => !w.Fleeing && crowd.People.Contains(w)), "lost a bystander");
                match.Abort(Stop.Cancelled);
            }
            yield return StreetSnapshot($"recovered-{draw}");
            Require(street.Count == 5 && Mine.Alive && Mine.Done == 0 && Mine.AtStop.Ticket == 0,
                "unexpected player change");
            Debug.Log($"REACTION {draw} {(Mine.IsPigeon ? "bird" : "human")} clear");
            street.Changed -= StreetEvent;
            yield return Barrier($"observed-{draw}");
            Time.timeScale = 1;
        }
    }
}
