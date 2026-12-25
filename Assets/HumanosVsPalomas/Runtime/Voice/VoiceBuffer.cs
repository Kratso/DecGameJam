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
                    return false;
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
                playing = false;
                return false;
            }
            if (size > 0) missing = 0;
            if (!decoder.Decode(size > 0 ? packets[slot] : null, size, decoded))
                Array.Clear(decoded, 0, decoded.Length);
            sizes[slot] = 0;
            next++;
            cursor -= Opus.Samples;
            return true;
        }

        public void Read(float[] data, int channels, int outputRate)
        {
            Array.Clear(data, 0, data.Length);
            if (outputRate <= 0 || channels <= 0)
                return;
            lock (gate)
            {
                if (!playing)
                    return;
                double step = (double)Opus.Rate / outputRate;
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
                    for (int c = 0; c < channels; ++c)
                        data[i + c] = value;
                    cursor += step;
                }
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                disposed = true;
                playing = false;
                decoder?.Dispose();
                decoder = null;
                Array.Clear(decoded, 0, decoded.Length);
            }
        }
    }
}
