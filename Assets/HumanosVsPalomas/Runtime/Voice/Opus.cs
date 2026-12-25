using System;
using System.Runtime.InteropServices;

namespace HumanosVsPalomas
{
    // One stateful encoder per push-to-talk burst and one decoder per audible peer.
    internal static class Opus
    {
        public const int Rate = 48000, FramesPerSecond = 50, Samples = Rate / FramesPerSecond;
        public const int MaxBytes = 160, Bitrate = 24000;
        const int Voip = 2048, SetBitrate = 4002;
        const string Library = "opus";

        public static bool Available()
        {
            try { return opus_get_version_string() != IntPtr.Zero; }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException ||
                                       ex is BadImageFormatException) { return false; }
        }

        public static bool ValidPacket(byte[] bytes, int count) =>
            bytes != null && count > 0 && count <= MaxBytes && count <= bytes.Length &&
            opus_packet_get_nb_channels(bytes) == 1 && opus_packet_get_nb_samples(bytes, count, Rate) == Samples;

        internal sealed class Encoder : IDisposable
        {
            IntPtr handle;

            public Encoder()
            {
                handle = opus_encoder_create(Rate, 1, Voip, out int error);
                if (error != 0 || handle == IntPtr.Zero || opus_encoder_ctl(handle, SetBitrate, Bitrate) != 0)
                {
                    Dispose();
                    throw new InvalidOperationException("Could not start the Opus encoder.");
                }
            }

            public int Encode(float[] mono, byte[] output)
            {
                if (handle == IntPtr.Zero || mono == null || mono.Length != Samples ||
                    output == null || output.Length < MaxBytes)
                    return -1;
                return opus_encode_float(handle, mono, Samples, output, MaxBytes);
            }

            public void Dispose()
            {
                if (handle != IntPtr.Zero)
                    opus_encoder_destroy(handle);
                handle = IntPtr.Zero;
            }
        }

        internal sealed class Decoder : IDisposable
        {
            IntPtr handle;

            public Decoder()
            {
                handle = opus_decoder_create(Rate, 1, out int error);
                if (handle == IntPtr.Zero || error != 0)
                {
                    Dispose();
                    throw new InvalidOperationException("Could not start the Opus decoder.");
                }
            }

            // Null with zero length requests Opus packet loss concealment.
            public bool Decode(byte[] packet, int count, float[] mono)
            {
                if (handle == IntPtr.Zero || mono == null || mono.Length != Samples ||
                    (packet == null ? count != 0 : !ValidPacket(packet, count)))
                    return false;
                return opus_decode_float(handle, packet, count, mono, Samples, 0) == Samples;
            }

            public void Dispose()
            {
                if (handle != IntPtr.Zero)
                    opus_decoder_destroy(handle);
                handle = IntPtr.Zero;
            }
        }

        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr opus_get_version_string();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr opus_encoder_create(int rate, int channels, int application, out int error);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int opus_encoder_ctl(IntPtr encoder, int request, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int opus_encode_float(IntPtr encoder, float[] pcm, int samples, [Out] byte[] bytes, int capacity);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern void opus_encoder_destroy(IntPtr encoder);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern IntPtr opus_decoder_create(int rate, int channels, out int error);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int opus_packet_get_nb_channels(byte[] bytes);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int opus_packet_get_nb_samples(byte[] bytes, int count, int rate);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern int opus_decode_float(IntPtr decoder, byte[] bytes, int count, [Out] float[] pcm, int samples, int fec);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)]
        static extern void opus_decoder_destroy(IntPtr decoder);
    }
}
