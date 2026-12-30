namespace HumanosVsPalomas
{
    sealed partial class Walker
    {
        /// <summary>The gesture for a change of clothes. The first four belong to the stops.</summary>
        internal const byte Fitting = 4;
        Rack aim, rack;
        bool aligned;

        /// <summary>The rack this pedestrian has to itself, on the way to it or in front of it.</summary>
        public Rack Reserved => rack;
        /// <summary>The stall of that rack once the pedestrian stands still in front of it, or -1.</summary>
        public int Stall => rack != null && aligned ? rack.Stall : -1;

        /// <summary>Takes the last steps to a free rack. LiveDisguises decides whether the change may start.</summary>
        public bool Fit(Rack at)
        {
            if (!crowd.Free(at))
                return false;
            rack = at;
            aligned = false;
            Destination = Errand.Rack;
            speed = pace;
            Change(Activity.AtRack);
            return true;
        }

        void StandAtRack(float dt)
        {
            if (Stuck && !Guided)
            {
                Cancel();
                return;
            }
            aligned = false;
            if (!At(rack.Spot))
            {
                if (Settled(Ground))
                    Advance(rack.Spot, dt);
                return;
            }
            blocked = 0;
            aligned = Face(rack.Face, dt) && Settled(Ground);
        }

        /// <summary>The same three seconds for a player and a neighbour.</summary>
        public void TryOn()
        {
            animator.SetTrigger(Triggers[Fitting]);
            Gesture = Fitting;
            ++Gestures;
            Change(Activity.Changing);
        }

        /// <summary>The clothes are on. The clip ends by itself.</summary>
        public void Dressed()
        {
            LeaveRack();
            Change(Activity.Looking);
        }

        void LeaveRack()
        {
            if (rack == null)
                return;
            rack = null;
            aligned = false;
            pause = crowd.Between(.2f, .9f);
        }
    }
}
