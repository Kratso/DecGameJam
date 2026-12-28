using System;

namespace HumanosVsPalomas
{
    /// <summary>Bind only the host's confirmed hits to the current street, for one draw.</summary>
    internal sealed class RoundReactions
    {
        readonly MatchRound match;
        readonly PlazaSession session;
        readonly Func<Walker, bool> retire;

        public RoundReactions(MatchRound match, PlazaSession session, Func<Walker, bool> retire)
        {
            this.match = match;
            this.session = session;
            this.retire = retire;
            // MatchRound clears this subscription on every finish or abort. A second
            // impact on an already fallen visit is delivered as a miss.
            match.ImpactResolved += Resolve;
        }

        void Resolve(MatchRound.Impact impact)
        {
            if (impact.Kind != MatchRound.Contact.Neighbour) return;
            var crowd = session.Crowd;
            var street = session.Street;
            if (!crowd || !crowd.Hosted || !street.Ready || street.Round != match.Id) return;

            var body = street.Find((byte)impact.Target, (byte)(impact.Target >> 8));
            if (!body) return;
            Walker victim = null;
            foreach (var walker in crowd.People)
                if (!walker.Guided && walker.Actor.transform == body)
                {
                    victim = walker;
                    break;
                }
            if (victim == null) return;

            var point = victim.Position;
            if (!retire(victim) || match.Stage != MatchRound.Phase.Playing) return;
            foreach (var walker in crowd.People)
                walker.Scatter(point);
        }
    }
}
