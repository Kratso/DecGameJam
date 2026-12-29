using UnityEngine;

namespace HumanosVsPalomas
{
    // One local mix. Distance is measured from the player, stereo direction from the camera.
    internal sealed class MarketAudio : MonoBehaviour
    {
        internal static MarketAudio Instance { get; private set; }
        readonly System.Random random = new();
        readonly AudioClip[] steps = new AudioClip[6];
        readonly AudioSource[] feet = new AudioSource[6];
        AudioSource music, crowd, waves, wind, gull, cups, wings;
        TeamTest game;
        Transform cameraTransform;
        GameObject listener;
        PigeonMotor bird;
        PigeonMotor.Mode previous;
        float gain, bustle, nextGull, nextCups;
        bool playing, started;

        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        AudioSource Source(string clip = null, bool loop = false)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = 0;
            source.priority = loop ? 180 : 160;
            if (clip != null) source.clip = Resources.Load<AudioClip>("MarketAudio/" + clip);
            return source;
        }

        void Awake()
        {
            Instance = this;
            game = GetComponent<TeamTest>();
            cameraTransform = Camera.main.transform;
            music = Source("SolDePlaza", true);
            crowd = Source("Crowd", true);
            waves = Source("Waves", true);
            wind = Source("Wind", true);
            gull = Source("Gull");
            cups = Source("Cups");
            wings = Source("Wings");
            for (int i = 0; i < feet.Length; i++)
            {
                feet[i] = Source();
                steps[i] = Resources.Load<AudioClip>("MarketAudio/Step" + i);
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var session = game.Session;
            playing = game.Player && !game.MenuOpen &&
                (!session.Online || session.InRound && session.Room.Running);
            if (listener != game.Player)
            {
                listener = game.Player;
                bird = listener ? listener.GetComponent<PigeonMotor>() : null;
                previous = bird ? bird.Current : default;
            }

            if (playing && !started)
            {
                started = true;
                music.Play();
                crowd.Play();
                waves.Play();
                wind.Play();
                nextGull = Time.time + Range(4, 10);
                nextCups = Time.time + Range(2, 7);
            }

            bool diving = bird && bird.Current == PigeonMotor.Mode.Dive;
            float target = playing ? (diving ? .36f : 1f) : 0;
            gain = Mathf.MoveTowards(gain, target, Time.unscaledDeltaTime * (target < gain ? 4 : .8f));
            if (playing)
            {
                Vector3 p = listener.transform.position;
                float height = Mathf.InverseLerp(1, 13, p.y);
                float edge = Mathf.Max(Mathf.Abs(p.x) / 50, Mathf.Abs(p.z) / 35);
                bustle = (1 - height) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.4f, 1, edge)));
                if (Time.time >= nextGull)
                {
                    Play(gull, .056f, Range(-.8f, .8f));
                    nextGull = Time.time + Range(17, 36);
                }
                if (Time.time >= nextCups && bustle > .45f)
                {
                    Play(cups, .085f * bustle, Range(-.7f, .7f));
                    nextCups = Time.time + Range(10, 23);
                }
                if (bird && bird.Current == PigeonMotor.Mode.Fly && previous != bird.Current)
                    Play(wings, .16f, 0);
            }
            if (bird) previous = bird.Current;
            music.volume = gain * .17f;
            crowd.volume = gain * Mathf.Lerp(.032f, .09f, bustle);
            waves.volume = gain * Mathf.Lerp(.105f, .065f, bustle);
            wind.volume = gain * Mathf.Lerp(.075f, .04f, bustle);
            if (!playing && gain == 0 && started)
                StopAll();
        }


        void StopAll()
        {
            started = false;
            music.Stop();
            crowd.Stop();
            waves.Stop();
            wind.Stop();
            gull.Stop();
            cups.Stop();
            wings.Stop();
            foreach (var source in feet) source.Stop();
        }

        void Play(AudioSource source, float level, float pan)
        {
            source.panStereo = pan;
            source.volume = level * gain;
            source.pitch = Range(.94f, 1.06f);
            source.Play();
        }

        internal int Step(Vector3 position, bool running, int last)
        {
            if (!playing || !listener) return last;
            Vector3 offset = position - listener.transform.position;
            float distance = offset.magnitude;
            if (distance > 10) return last;

            // Reserve two voices for close walkers even in a dense crossing.
            for (int i = distance < 2 ? 0 : 2; i < feet.Length; i++)
            {
                var source = feet[i];
                if (source.isPlaying) continue;
                int first = running ? 4 : 0, count = running ? 2 : 4;
                int index = first + random.Next(count);
                if (index == last) index = first + (index - first + 1) % count;
                source.clip = steps[index];
                float falloff = 1 - Mathf.InverseLerp(.3f, 10, distance);
                float pan = Mathf.Clamp(Vector3.Dot(cameraTransform.right, offset) / 3, -.9f, .9f);
                Play(source, .2f * falloff * falloff, pan);
                return index;
            }
            return last;
        }
    }
}
