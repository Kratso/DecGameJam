using System;

namespace HumanosVsPalomas
{
    /// <summary>One host draw. Only tests opt in until the room uses MatchRound.</summary>
    internal sealed class RoundVoice : IDisposable
    {
        readonly MatchRound match;
        readonly ulong local;
        readonly VoiceCapture input;
        readonly Action endBurst;
        readonly Action<ulong> silence;
        readonly Action clearPlayback;
        bool closed;
        public ushort Id => match.Id;
        internal VoiceCapture Input => input;

        public RoundVoice(MatchRound match, ulong local, VoiceCapture input, Action endBurst,
            Action<ulong> silence, Action clearPlayback)
        {
            this.match = match;
            this.local = local;
            this.input = input;
            this.endBurst = endBurst;
            this.silence = silence;
            this.clearPlayback = clearPlayback;
            match.ImpactResolved += Impact;
            match.Ended += Dispose;
        }

        // Derive sender from the connection. Apply range and mute separately.
        // Death and the end of the draw close both directions. A menu only
        // stops sending, and movement penalties never change voice permissions.
        public bool CanSend(ushort draw, ulong sender) =>
            !closed && draw == match.Id && match.CanTransmit(sender);

        public bool CanRelay(ushort draw, ulong sender, ulong listener) =>
            sender != listener && CanSend(draw, sender) && match.CanListen(listener);

        // Call once per local input update instead of polling V a second time.
        // An old callback must not close a newer player's burst.
        public void Tick(ushort draw, bool focused, bool overlay, bool pressed, bool held)
        {
            if (closed || draw != match.Id) return;
            bool recording = input.Recording;
            input.Tick(focused && !overlay && CanSend(draw, local), pressed, held);
            if (recording && !input.Recording) endBurst();
        }

        void Impact(MatchRound.Impact hit)
        {
            // A terminal hit is followed immediately by Ended.
            if (hit.Kind != MatchRound.Contact.Human || match.Stage != MatchRound.Phase.Playing) return;
            if (hit.Target == local) Reset();
            else silence(hit.Target);
        }

        void Reset()
        {
            input.Stop();
            endBurst();
            clearPlayback();
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            match.ImpactResolved -= Impact;
            match.Ended -= Dispose;
            Reset();
        }
    }
}
