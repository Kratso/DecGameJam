using System;

namespace HumanosVsPalomas
{
    // One instance per guest connection. A late reliable NGO sync can put
    // ServerTime hundreds of milliseconds behind its previous value.
    internal sealed class GuestClock
    {
        double acquireUntil = double.PositiveInfinity;
        public double Stamp { get; private set; }
        public double Time { get; private set; }
        public int Tick => (int)Math.Floor(Time * PlazaSession.TickRate);
        public bool Acquiring => Stamp < acquireUntil;

        public GuestClock(double now, double serverTime)
        {
            Stamp = now;
            Time = serverTime;
        }

        public void Advance(double now, double serverTime, RoundState round, ushort openDraw)
        {
            // NGO can initially send the previous room value while a lobby update
            // is pending. Only a draw opened on this connection can end catch-up.
            if (double.IsPositiveInfinity(acquireUntil) && round.Active &&
                openDraw != 0 && round.Draw == openDraw)
            {
                if (round.Stage == MatchRound.Phase.Countdown)
                    acquireUntil = now + 1;
                else if (round.Stage >= MatchRound.Phase.Playing)
                    acquireUntil = now;
            }
            if (now <= Stamp)
                return;

            double elapsed = now - Stamp;
            // Split the interval at the cutoff. Allow 2x forward catch-up
            // initially, then 1.10x. Always advance at least 0.99x.
            double early = Math.Max(0, Math.Min(now, acquireUntil) - Stamp);
            double latest = Time + 2 * early + 1.10 * (elapsed - early);
            Time = Math.Clamp(serverTime, Time + .99 * elapsed, latest);
            Stamp = now;
        }
    }
}
