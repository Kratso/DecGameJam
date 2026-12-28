using UnityEngine;

namespace HumanosVsPalomas
{
    // Only the isolated host opts into these stops. Controls and RPCs still
    // use the kiosk path. The host supplies monotonically increasing actions
    // across the shopper's entire draw, never the line's local ticket number.
    internal sealed partial class PlazaAvatar
    {
        MatchRound stations;
        uint lastRequest, stationAction, stationTicket;
        Errands destination;
        bool serving;
        long started;

        internal bool JoinStation(MatchRound match, ushort draw, uint action, Errand stop)
        {
            if (!IsSpawned || !IsServer || OwnerClientId != Player || !human || !Alive || !Body ||
                !session.Street.Ready || draw != session.Street.Round || match == null || match.Id != draw ||
                stations != null && stations != match || !match.HasCard(Player) ||
                action <= lastRequest || (uint)stop >= (uint)Errand.Stroll)
                return false;
            lastRequest = action;
            if (!match.CanMove(Player) || trip.Value.Stage != Stage.None) return false;
            if (guide != null)
            {
                Refuse(Refusal.AlreadyQueued);
                return false;
            }

            var line = crowd.Lines[(int)stop];
            if (!InReach(Body.transform.position, Flat(transform.position)))
            {
                Refuse(Refusal.Blocked);
                return false;
            }
            guide = crowd.Queue(Body, Look, transform.position, line, out var reason);
            if (guide == null)
            {
                Refuse(reason);
                return false;
            }
            if (stations == null)
            {
                stations = match;
                stations.ImpactResolved += StationHit;
                stations.Ended += EndStations;
            }
            stationAction = action;
            stationTicket = guide.Ticket;
            destination = line.Destination;
            refusal = Refusal.None;
            StartVisit();
            return true;
        }

        static bool InReach(Vector3 point, Vector3 position) =>
            (Flat(point) - position).sqrMagnitude <= PlazaCrowd.Reach * PlazaCrowd.Reach;

        // Called once after this tick's impacts and the real walker step.
        // Animation time, camera yaw and time spent waiting never count.
        void SampleStation()
        {
            if (stationAction == 0) return;
            if (guide.Ticket != stationTicket || guide.Line == null || guide.Line.Destination != destination)
            {
                CancelStation();
                return;
            }
            if (!serving && guide.State != Activity.Interacting) return;
            if (!guide.Aligned || crowd.HostTick - guide.ServiceTick != (serving ? stations.Now - started : 0))
            {
                CancelStation();
                return;
            }

            var result = stations.ObserveErrand(stations.Id, stations.Now, Player, stationAction, destination,
                serving ? ErrandCard.Signal.Aligned : ErrandCard.Signal.Begin);
            if (result == ErrandCard.Visit.Active)
            {
                if (!serving) started = stations.Now;
                serving = true;
            }
            else if (result == ErrandCard.Visit.Finished)
            {
                stationAction = 0;
                serving = false;
            }
            else CancelStation();
        }

        void CancelStation()
        {
            if (serving)
                stations.ObserveErrand(stations.Id, stations.Now, Player, stationAction, destination,
                    ErrandCard.Signal.Cancel);
            serving = false;
            stationAction = 0;
            if (guide?.Line != null) guide.Cancel();
        }

        void StationHit(MatchRound.Impact hit)
        {
            if (hit.Kind == MatchRound.Contact.Human && hit.Target == Player) EndLife();
        }

        void EndStations()
        {
            if (stations == null) return;
            stations.ImpactResolved -= StationHit;
            stations.Ended -= EndStations;
            CancelStation();
            stations = null;
            lastRequest = 0;
            if (guide != null && Body && crowd) HandBack();
            Carrying = false;
            visit.Value = default;
        }
    }
}
