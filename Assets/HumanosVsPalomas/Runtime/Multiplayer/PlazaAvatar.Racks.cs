namespace HumanosVsPalomas
{
    // Changing clothes. The body walks up and performs like a neighbour's. LiveDisguises decides.
    internal sealed partial class PlazaAvatar
    {
        void VisitRack(MatchRound match)
        {
            var wardrobe = session.Live.Wardrobe;
            var rack = NearRack;
            if (wardrobe == null || rack == null || !match.CanMove(Player))
                return;
            // Say no before the body moves. The rules look again once it stands at the rack.
            var answer = wardrobe.Preview(Player, actor.Value, rack.Stall);
            if (answer != RoundDisguises.Result.Started && answer != RoundDisguises.Result.Ignored)
            {
                RackRefused(answer);
                return;
            }
            guide = crowd.Fit(Body, Look, transform.position, rack);
            if (guide == null)
            {
                Refuse(crowd.Free(rack) ? Refusal.Blocked : Refusal.RackBusy);
                return;
            }
            refusal = Refusal.None;
            StartVisit();
        }

        internal void RackRefused(RoundDisguises.Result reason) => Refuse(reason switch
        {
            RoundDisguises.Result.Busy => Refusal.RackBusy,
            RoundDisguises.Result.Spent => Refusal.RackUsed,
            RoundDisguises.Result.Uncovered => Refusal.RackOpen,
            RoundDisguises.Result.TooLate => Refusal.RackLate,
            RoundDisguises.Result.NoMatch => Refusal.NoOutfit,
            _ => Refusal.Blocked
        });
    }
}
