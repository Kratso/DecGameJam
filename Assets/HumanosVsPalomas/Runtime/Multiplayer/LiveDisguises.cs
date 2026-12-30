using System.Collections.Generic;
using HumanosVsPalomas.MarketMotion;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Host only. Runs the racks of one scored draw on the real street. Players and neighbours follow the same
    /// steps, and everybody else sees only the pedestrian. Reasons and used racks go to their owner alone.
    /// </summary>
    internal sealed class LiveDisguises
    {
        internal struct Visitor
        {
            public ushort Visit;
            public int Look;
            public MarketOutfit Outfit;
            public Walker Walker;
            public PlazaAvatar Player;
        }

        // Enough for a neighbour to cross the plaza and still finish under the awning.
        const int Walk = 8 * MatchRound.Hz;

        readonly MatchRound match;
        readonly PlazaSession session;
        readonly RoundAwnings awnings;
        readonly RoundDisguises rules;
        readonly List<Visitor> visitors = new();
        readonly List<RoundDisguises.Shopper> shoppers = new();
        uint requests;

        public LiveDisguises(MatchRound match, PlazaSession session, RoundAwnings awnings)
        {
            this.match = match;
            this.session = session;
            this.awnings = awnings;
            rules = new RoundDisguises(match, awnings.CoveredUntil);
        }

        public byte UsedBy(ulong player) => rules.UsedBy(player);

        public RoundDisguises.Result Preview(ulong player, ushort visit, int stall) => rules.Preview(player, visit, stall);

        public bool Offers(int stall) =>
            awnings.CoveredUntil(stall) - match.Now > RoundDisguises.Duration + Walk;

        /// <summary>Once per tick, after its impacts and everybody's steps and before the street goes out.</summary>
        public void Step()
        {
            session.Street.Visitors(visitors);
            var cast = session.Crowd.Cast;
            shoppers.Clear();
            foreach (var one in visitors)
            {
                bool spare = one.Outfit && one.Outfit.Changed;
                string name = cast[one.Look].name;
                shoppers.Add(new RoundDisguises.Shopper(one.Visit, one.Player ? one.Player.Player : null, 0,
                    Outfits.Of(name, one.Look, spare), one.Walker?.Stall ?? -1, false,
                    Outfits.Of(name, one.Look, !spare)));
            }
            if (!rules.Observe(match.Id, match.Now, shoppers))
                return;

            for (int i = 0; i < visitors.Count; ++i)
            {
                var one = visitors[i];
                if (one.Walker?.State != Activity.Changing || !rules.TryPose(one.Visit, out var pose) || pose.StowProps)
                    continue;
                if (pose.Clothes != shoppers[i].Clothes)
                {
                    one.Outfit.Confirm(!one.Outfit.Changed);
                    one.Walker.Dressed();
                }
                else
                {
                    one.Walker.Cancel();
                    if (one.Player)
                        one.Player.RackRefused(rules.OutcomeFor(one.Player.Player));
                }
            }
            foreach (var one in visitors)
            {
                if (one.Walker == null || one.Walker.State != Activity.AtRack || one.Walker.Stall < 0)
                    continue;
                ulong? player = one.Player ? one.Player.Player : null;
                var answer = rules.Begin(match.Id, match.Now, player, one.Visit, ++requests, one.Walker.Stall);
                if (answer == RoundDisguises.Result.Started)
                {
                    one.Walker.TryOn();
                    continue;
                }
                one.Walker.Cancel();
                if (one.Player)
                    one.Player.RackRefused(answer);
            }
        }
    }
}
