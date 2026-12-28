using System;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed class VoiceCapture
    {
        internal interface IDevice
        {
            bool Available { get; }
            AudioClip Open();
            int Position { get; }
            void Close();
        }

        sealed class DefaultDevice : IDevice
        {
            public bool Available => Microphone.devices?.Length > 0;
            public AudioClip Open() => Microphone.Start(null, true, 1, Opus.Rate);
            public int Position => Microphone.GetPosition(null);
            public void Close() => Microphone.End(null);
        }

        IDevice microphone;
        readonly float[] mono = new float[Opus.Samples];
        readonly Action<float[]> send;
        AudioClip clip;
        bool opened;
        float[] input;
        int cursor, frameSize;
        double lastFrame;

        internal void UseDevice(IDevice device)
        {
            Stop();
            Error = null;
            microphone = device ?? new DefaultDevice();
        }

        public VoiceCapture(Action<float[]> sendFrame, IDevice microphone = null)
        {
            send = sendFrame;
            this.microphone = microphone ?? new DefaultDevice();
        }

        public bool Recording => opened;
        public string Error { get; private set; }

        static bool DeviceFailure(Exception e) => e is UnityException || e is ArgumentException ||
            e is InvalidOperationException || e is UnauthorizedAccessException;

        public void Tick(bool allowed, bool pressed, bool held)
        {
            // A destroyed Unity clip compares equal to null. We still own
            // the device until Close, even if it disappeared between polls.
            if (opened && !clip)
            {
                Fail();
                return;
            }
            if (!allowed || !held)
            {
                if (clip) Stop();
                return;
            }
            // Returning from a menu or regaining focus requires a fresh press.
            if (pressed && !clip)
            {
                Error = null;
                try { Open(); }
                catch (Exception e) when (DeviceFailure(e)) { Fail(); }
            }
            if (clip) Read();
        }

        void Open()
        {
            if (!microphone.Available)
            {
                Error = "No microphone found";
                return;
            }
            clip = microphone.Open();
            opened = true;
            if (!clip || clip.channels < 1 || clip.frequency < Opus.FramesPerSecond ||
                clip.samples < 2 * (clip.frequency / Opus.FramesPerSecond))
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

        void Read()
        {
            int position;
            try { position = microphone.Position; }
            catch (Exception e) when (DeviceFailure(e)) { Fail(); return; }
            double now = Time.realtimeSinceStartupAsDouble;
            if (position < 0 || position >= clip.samples || now - lastFrame > 2)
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
            if (opened)
            {
                opened = false;
                try { microphone.Close(); }
                catch (Exception e) when (DeviceFailure(e)) { Error = "Check microphone access"; }
                if (clip) UnityEngine.Object.Destroy(clip);
                clip = null;
            }
            if (input != null) Array.Clear(input, 0, input.Length);
            input = null;
            Array.Clear(mono, 0, mono.Length);
        }
    }
}
