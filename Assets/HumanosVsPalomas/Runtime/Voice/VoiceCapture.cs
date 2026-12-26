using System;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class VoiceCapture
    {
        readonly float[] mono = new float[Opus.Samples];
        readonly Action<float[]> send;
        AudioClip clip;
        float[] input;
        int cursor, frameSize;
        double lastFrame;

        public VoiceCapture(Action<float[]> sendFrame) => send = sendFrame;
        public bool Recording => clip;
        public string Error { get; private set; }

        static bool DeviceFailure(Exception e) => e is UnityException || e is ArgumentException ||
            e is InvalidOperationException || e is UnauthorizedAccessException;

        public void Start()
        {
            if (clip) return;
            Error = null;
            try { Open(); }
            catch (Exception e) when (DeviceFailure(e)) { Fail(); }
        }

        void Open()
        {
            var devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
            {
                Error = "No microphone found";
                return;
            }
            clip = Microphone.Start(null, true, 1, Opus.Rate);
            if (!clip || clip.channels < 1 || clip.frequency < Opus.FramesPerSecond)
            {
                Fail();
                return;
            }

            // GetPosition and the GetData offset are in sample frames, while
            // GetData returns interleaved channel samples.
            cursor = 0;
            frameSize = clip.frequency / Opus.FramesPerSecond;
            input = new float[frameSize * clip.channels];
            lastFrame = Time.realtimeSinceStartupAsDouble;
        }

        public void Tick()
        {
            if (!clip)
                return;
            int position;
            try { position = Microphone.GetPosition(null); }
            catch (Exception e) when (DeviceFailure(e)) { Fail(); return; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (position < 0 || now - lastFrame > 2)
            {
                Fail();
                return;
            }
            int available = (position - cursor + clip.samples) % clip.samples;
            if (available > 4 * frameSize)
            {
                // A slow frame should never replay an old second of speech.
                available = 2 * frameSize;
                cursor = (position - available + clip.samples) % clip.samples;
            }
            while (available >= frameSize)
            {
                bool read;
                try { read = clip.GetData(input, cursor); }
                catch (Exception e) when (DeviceFailure(e)) { read = false; }
                if (!read)
                {
                    Fail();
                    return;
                }
                cursor = (cursor + frameSize) % clip.samples;
                available -= frameSize;
                lastFrame = now;
                ToMono(input, clip.channels, mono);
                send(mono);
                if (!clip) return;
            }
        }

        internal static void ToMono(float[] input, int channels, float[] output)
        {
            if (channels == 1 && input.Length == output.Length)
            {
                Array.Copy(input, output, output.Length);
                return;
            }
            int frames = input.Length / channels;
            for (int i = 0; i < output.Length; ++i)
            {
                float source = (float)i * frames / output.Length;
                int a = (int)source, b = Math.Min(frames - 1, a + 1);
                float sum = 0;
                for (int c = 0; c < channels; ++c)
                    sum += Mathf.Lerp(input[a * channels + c], input[b * channels + c], source - a);
                output[i] = sum / channels;
            }
        }

        void Fail()
        {
            Stop();
            Error = "Check microphone access";
        }

        public void Stop()
        {
            if (clip)
            {
                try { Microphone.End(null); }
                catch (Exception e) when (DeviceFailure(e)) { Error = "Check microphone access"; }
                UnityEngine.Object.Destroy(clip);
                clip = null;
            }
            input = null;
            Array.Clear(mono, 0, mono.Length);
        }
    }
}
