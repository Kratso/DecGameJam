using System;

namespace HumanosVsPalomas
{
    // Bounded reordering window per speaker. Producers run on the game thread.
    // The mixer consumes at its own rate, without calling Unity or allocating.
    internal sealed class VoiceBuffer : IDisposable
    {
        internal const int Window = 8;
        const int Priming = 2 * Opus.Samples;
        readonly byte[][] packets = new byte[Window][];
        readonly int[] sizes = new int[Window];
        readonly float[] decoded = new float[Opus.Samples];
        readonly object gate = new();
        Opus.Decoder decoder;
        ushort next;
        int missing;
        double delay, cursor;
        bool playing, disposed;

        public VoiceBuffer()
        {
            for (int i = 0; i < Window; ++i)
                packets[i] = new byte[Opus.MaxBytes];
        }

        public bool Offer(ushort sequence, byte[] packet, int size)
        {
            if (!Opus.ValidPacket(packet, size))
                return false;
            lock (gate)
            {
                if (disposed)
                    return false;
                int distance = unchecked((short)(sequence - next));
                if (decoder != null && distance < 0)
                {
                    // A burst can begin out of order. While priming, accept an
                    // earlier start if it fits without evicting any queued audio.
                    if (!playing || delay <= 0 || distance <= -Window)
                        return false;
                    for (int i = distance; i < 0; ++i)
                        if (sizes[(next + i + Window) % Window] != 0)
                            return false;
                    next = sequence;
                }
                if (!playing || distance >= Window)
                {
                    Array.Clear(sizes, 0, Window);
                    decoder?.Dispose();
                    decoder = new Opus.Decoder();
                    next = sequence;
                    delay = Priming;
                    cursor = Opus.Samples;
                    missing = 0;
                    playing = true;
                }
                int slot = sequence % Window;
                if (sizes[slot] != 0)
                    return false;
                Array.Copy(packet, packets[slot], size);
                sizes[slot] = size;
                return true;
            }
        }

        bool Advance()
        {
            int slot = next % Window;
            int size = sizes[slot];
            if (size == 0 && ++missing > 2)
            {
                // Stop synthesising after 40 ms. If speech has already
                // resumed, play the next queued frame instead of dropping it.
                int skip = 1;
                while (skip < Window && sizes[(slot + skip) % Window] == 0)
                    skip++;
                if (skip == Window)
                {
                    playing = false;
                    return false;
                }
                next = unchecked((ushort)(next + skip));
                slot = next % Window;
                size = sizes[slot];
            }
            if (size > 0) missing = 0;
            if (!decoder.Decode(size > 0 ? packets[slot] : null, size, decoded))
                Array.Clear(decoded, 0, decoded.Length);
            sizes[slot] = 0;
            next++;
            cursor -= Opus.Samples;
            return true;
        }

        public void Read(float[] data, int channels, int outputRate, float pan = 0)
        {
            Array.Clear(data, 0, data.Length);
            if (outputRate <= 0 || channels <= 0)
                return;
            lock (gate)
            {
                if (!playing)
                    return;
                double step = (double)Opus.Rate / outputRate;
                // Constant power across the front pair. Never send speech to LFE.
                float left = channels == 1 ? 1 : (float)Math.Sqrt(.5 * (1 - pan));
                float right = (float)Math.Sqrt(.5 * (1 + pan));
                for (int i = 0; i < data.Length; i += channels)
                {
                    if (delay > 0)
                    {
                        delay -= step;
                        continue;
                    }
                    if (cursor >= Opus.Samples && !Advance())
                        return;
                    int a = (int)cursor, b = Math.Min(a + 1, Opus.Samples - 1);
                    float value = decoded[a] + (decoded[b] - decoded[a]) * (float)(cursor - a);
                    data[i] = value * left;
                    if (channels > 1)
                        data[i + 1] = value * right;
                    cursor += step;
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                playing = false;
                decoder?.Dispose();
                decoder = null;
                Array.Clear(sizes, 0, sizes.Length);
                foreach (var packet in packets)
                    Array.Clear(packet, 0, packet.Length);
                Array.Clear(decoded, 0, decoded.Length);
            }
        }
    }
}
