using UnityEngine;

namespace HumanosVsPalomas
{
    [RequireComponent(typeof(AudioSource))]
    internal sealed class VoiceSpeaker : MonoBehaviour
    {
        readonly VoiceBuffer buffer = new();
        AudioSource source;
        Transform listener;
        volatile int outputRate;
        volatile float pan;
        float lastPacket;

        /// <summary>Speech from a point in the plaza. It is not attached to a body, which would give it away.</summary>
        public static VoiceSpeaker Create() => new GameObject("Proximity voice").AddComponent<VoiceSpeaker>();

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            if (MarketAudio.Instance)
                source.outputAudioMixerGroup = MarketAudio.Instance.Levels.Group(MarketLevels.Bus.Voice);
            source.loop = true;
            // A clipless OnAudioFilterRead generator feeds the mixer directly.
            // Pan its samples explicitly. Unity still handles master volume and mute.
            source.spatialBlend = 0;
            var camera = Camera.main;
            if (camera) listener = camera.transform;
        }

        public void Offer(ushort sequence, byte[] packet, int length, float volume)
        {
            if (!buffer.Offer(sequence, packet, length))
                return;
            lastPacket = Time.unscaledTime;
            UpdateGain(volume);
            if (volume > .08f && MarketAudio.Instance) MarketAudio.Instance.HeardSpeech();
            if (!source.isPlaying)
                source.Play();
        }

        public bool UpdateGain(float volume)
        {
            if (volume <= 0 || Time.unscaledTime - lastPacket > 0.35f)
                return false;
            outputRate = AudioSettings.outputSampleRate;
            if (listener)
                pan = StereoPosition(transform.position - listener.position, listener.right);
            source.volume = volume;
            return true;
        }

        // Ease toward the centre as a source passes through the camera.
        internal static float StereoPosition(Vector3 offset, Vector3 right) =>
            Mathf.Clamp(Vector3.Dot(offset, right) / Mathf.Max(1f, offset.magnitude), -1, 1);

        void OnAudioFilterRead(float[] data, int channels) => buffer.Read(data, channels, outputRate, pan);

        public void Stop()
        {
            source.Stop();
            buffer.Dispose();
            Destroy(gameObject);
        }

        void OnDestroy() => buffer.Dispose();
    }
}
