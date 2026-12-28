namespace HumanosVsPalomas
{
    // One anonymous street visit. A failed attempt ends the gesture just like a
    // successful one. No owner, outfit source, private reason or use ledger here.
    internal readonly struct DisguisePose
    {
        public readonly ushort Round, Visit;
        public readonly uint Version;
        public readonly long Since;
        public readonly int Stall;
        public readonly (byte Hat, byte Jacket) Clothes;
        public bool StowProps => Stall >= 0;

        public DisguisePose(ushort round, ushort visit, uint version, long since,
            int stall, (byte Hat, byte Jacket) clothes)
        {
            Round = round;
            Visit = visit;
            Version = version;
            Since = since;
            Stall = stall;
            Clothes = clothes;
        }

        // Bind once per visit. A full pose repairs the clothes even if the whole
        // change was missed. Replaying a snapshot must never start another gesture.
        internal sealed class View
        {
            public enum Change { Ignored, Restored, Started, Stopped }

            readonly ushort round, visit;
            bool ready;
            public DisguisePose Current { get; private set; }

            public View(ushort round, ushort visit) => (this.round, this.visit) = (round, visit);

            public Change Apply(DisguisePose pose, bool repair = false)
            {
                if (pose.Round != round || pose.Visit != visit || ready && pose.Version <= Current.Version)
                    return Change.Ignored;
                bool live = ready && !repair && pose.Version == Current.Version + 1;
                Current = pose;
                ready = true;
                if (!live) return Change.Restored;
                return pose.StowProps ? Change.Started : Change.Stopped;
            }
        }
    }
}
