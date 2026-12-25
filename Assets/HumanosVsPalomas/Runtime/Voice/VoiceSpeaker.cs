using UnityEngine;

namespace HumanosVsPalomas
{
    [RequireComponent(typeof(AudioSource))]
    internal sealed class VoiceSpeaker : MonoBehaviour
    {
        readonly VoiceBuffer buffer = new();
        AudioSource source;
        volatile int outputRate;
        float lastPacket;

        public static VoiceSpeaker Create(PlazaAvatar avatar)
        {
            var origin = new GameObject("Proximity voice");
            origin.transform.SetParent(avatar.transform, false);
            origin.transform.localPosition = Vector3.up * (avatar.IsPigeon ? 0.25f : 1.5f);
            return origin.AddComponent<VoiceSpeaker>();
        }

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            // The camera is behind the character. Use it for direction, while
            // computing volume from the two avatars in ProximityVoice.
            source.minDistance = ProximityVoice.Range + 8;
            source.maxDistance = source.minDistance + 1;
            outputRate = AudioSettings.outputSampleRate;
        }

        public void Offer(ushort sequence, byte[] packet, int length, float volume)
        {
            if (!buffer.Offer(sequence, packet, length))
                return;
            lastPacket = Time.unscaledTime;
            source.volume = volume;
            if (!source.isPlaying)
                source.Play();
        }

        public bool UpdateGain(float volume)
        {
            if (volume <= 0 || Time.unscaledTime - lastPacket > 0.35f)
                return false;
            outputRate = AudioSettings.outputSampleRate;
            source.volume = volume;
            return true;
        }

        void OnAudioFilterRead(float[] data, int channels) => buffer.Read(data, channels, outputRate);

        public void Stop()
        {
            source.Stop();
            buffer.Dispose();
            Destroy(gameObject);
        }

        void OnDestroy() => buffer.Dispose();
    }
}
