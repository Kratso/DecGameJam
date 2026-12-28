using System;

namespace HumanosVsPalomas
{
    /// <summary>The opening draw fixes the band for the lifetime of this street.</summary>
    internal sealed class StreetPopulation
    {
        readonly Random random;
        readonly int maximum;
        double remaining;

        public int Minimum { get; }
        public int Target { get; private set; }

        public StreetPopulation(int humans, int fixedCount, Random random)
        {
            this.random = random;
            Minimum = fixedCount > 0 ? fixedCount : 20 + 4 * humans;
            maximum = fixedCount > 0 ? fixedCount : Minimum + 10;
            Roll();
        }

        void Roll()
        {
            Target = Minimum == maximum ? Minimum : Minimum + random.Next(maximum - Minimum + 1);
            remaining = 30 + random.NextDouble() * 15;
        }

        public void Step(float seconds)
        {
            remaining -= seconds;
            if (remaining <= 0)
                Roll();
        }
    }
}
