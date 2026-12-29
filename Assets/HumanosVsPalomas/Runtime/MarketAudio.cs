using System.Collections.Generic;
using UnityEngine;
using Bus = HumanosVsPalomas.MarketLevels.Bus;

namespace HumanosVsPalomas
{
    // Distance follows the visible player. Unity pans each world emitter from the
    // orbiting camera. Only the score and diffuse breeze are entirely in stereo.
    internal sealed partial class MarketAudio : MonoBehaviour
    {
        internal static MarketAudio Instance { get; private set; }
        internal MarketLevels Levels { get; private set; }
        readonly System.Random random = new();
        readonly List<Vector3> cafes = new();
        readonly Dictionary<PigeonMotor, PigeonMotor.Mode> flights = new();
        readonly AudioSource[] chatter = new AudioSource[3];
        readonly AudioLowPassFilter[] haze = new AudioLowPassFilter[3];
        readonly float[] intensity = new float[3];
        readonly List<AudioSource> loops = new();
        AudioSource music, waves, wind, gull, cups;
        Transform rig, ear;
        TeamTest game;
        GameObject player;
        PlazaAvatar seat;
        float gullLevel, cupsLevel;
        float gain, nextGull, nextCups, nextDetail, duck, speech, speechUntil, rushUntil;
        bool playing, started, paused;
        internal float Rush => duck;
        internal float Speech => speech;
        internal Transform Listener => ear;

        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        // Panning comes from the source transform. One distance law is applied here,
        // independent of how far the camera happens to be pushed in by a building.
        AudioSource Source(Bus bus, string clip, int priority, float spatial, float spread = 0, bool loop = false)
        {
            var node = new GameObject(clip ?? bus.ToString());
            node.transform.SetParent(rig, false);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.volume = 0;
            source.outputAudioMixerGroup = Levels.Group(bus);
            source.priority = priority;
            source.spatialBlend = spatial;
            source.spread = spread;
            source.dopplerLevel = 0;
            source.reverbZoneMix = 0;
            if (spatial > 0)
            {
                source.maxDistance = 150;
                source.rolloffMode = AudioRolloffMode.Custom;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, AnimationCurve.Linear(0, 1, 1, 1));
            }
            if (clip != null) source.clip = Resources.Load<AudioClip>("MarketAudio/" + clip);
            if (loop) loops.Add(source);
            return source;
        }

        void Awake()
        {
            Instance = this;
            game = GetComponent<TeamTest>();
            Levels = new MarketLevels(!Application.isEditor);
            rig = new GameObject("Local market sound").transform;
            rig.SetParent(transform, false);
            music = Source(Bus.Music, "SolDePlaza", 74, 0, 0, true);
            wind = Source(Bus.Coast, "Wind", 181, 0, 0, true);
            waves = Source(Bus.Coast, "Waves", 175, .54f, 85, true);
            waves.transform.position = new Vector3(12, 0, -57);
            for (int i = 0; i < chatter.Length; ++i)
            {
                var talk = chatter[i] = Source(Bus.Crowd, "Crowd", 190 + i, .95f, 45, true);
                talk.transform.position = new Vector3((i - 1) * 16.5f, 1.48f, i == 1 ? -11 : 4);
                haze[i] = talk.gameObject.AddComponent<AudioLowPassFilter>();
                haze[i].lowpassResonanceQ = 1;
            }
            gull = Source(Bus.Coast, "Gull", 168, .98f, 18);
            cups = Source(Bus.Props, "Cups", 158, 1, 10);
            foreach (var item in game.Session.Layout.GetComponentsInChildren<Transform>())
                if (item.name == "M07 Cafe table") cafes.Add(item.position + Vector3.up * .86f);
            if (cafes.Count == 0)
            {
                cafes.Add(game.Session.Layout.Newsstand.position + new Vector3(2.4f, .9f, -.7f));
                cafes.Add(game.Session.Layout.ShopWindow.position + new Vector3(-2, .9f, 2));
            }
            PrepareActions();
            // The plaza populates during sceneLoaded, before TeamTest.Start.
            // PedestrianVisual wires everyone who joins after this point.
            if (game.Session.Crowd)
                foreach (var walker in game.Session.Crowd.People)
                    if (walker.Actor && !walker.Actor.TryGetComponent<MarketStride>(out _))
                        walker.Actor.AddComponent<MarketStride>();
        }

        void Start() => Levels.Start();

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Levels?.Release();
            }
        }

        void Listen()
        {
            if (!ReferenceEquals(player, game.Player))
            {
                player = game.Player;
                seat = player ? player.GetComponent<PlazaAvatar>() : null;
                ClearActions();
                if (started && player)
                {
                    gain = Mathf.Min(.38f, gain);
                    nextGull = Time.time + Range(5, 14);
                    nextCups = Time.time + Range(1, 3);
                }
            }
            ear = seat ? seat.Shown : player ? player.transform : null;
        }

        void Begin()
        {
            if (paused)
            {
                foreach (var s in loops) s.UnPause();
                paused = false;
            }
            else
            {
                for (int i = 0; i < chatter.Length; i++)
                    chatter[i].time = chatter[i].clip.length * (i * .313f + .037f);
                foreach (var s in loops) s.Play();
            }
            started = true;
            nextGull = Time.time + Range(6, 14);
            nextCups = Time.time + Range(1, 3);
        }

        void Suspend(bool keepPosition)
        {
            if (started || paused)
                foreach (var s in loops)
                {
                    if (keepPosition) s.Pause();
                    else s.Stop();
                }
            paused = keepPosition;
            started = false;
            ClearActions();
        }

        void Update()
        {
            Listen();
            var session = game.Session;
            bool active = ear && (!session.Online || session.InRound && session.Room.Running);
            playing = active && (!game.MenuOpen || Adjusting && !session.Online) &&
                !AudioListener.pause && Time.timeScale > 0;
            if (playing && !started) Begin();
            if (paused && !active) Suspend(false);
            if (!started) return;

            float dt = Time.unscaledDeltaTime;
            gain = Mathf.MoveTowards(gain, playing ? 1 : 0, dt * (playing ? 1.4f : 5.5f));
            if (!playing && gain <= 0)
            {
                foreach (var s in loops) s.volume = 0;
                Suspend(active);
                return;
            }

            var here = ear ? ear.position : Vector3.zero;
            if (playing) Birds(here);
            bool dive = Time.unscaledTime < rushUntil;
            bool voices = session.Voice != null && (session.Voice.Talking ||
                !Levels.Muted(Bus.Voice) && !session.Voice.Muted && Time.unscaledTime < speechUntil);
            duck = Mathf.MoveTowards(duck, dive ? 1 : 0, dt * (dive ? 13 : 1.95f));
            speech = Mathf.MoveTowards(speech, voices ? 1 : 0, dt * (voices ? 9 : 2.2f));
            float bed = gain * (1 - .67f * duck) * (1 - .52f * speech);
            music.volume = gain * (1 - .39f * duck) * (1 - .32f * speech);
            Surroundings(here, bed, dt);
            if (playing && !dive && !voices) Details(here);
            UpdateActions(here);
        }

        // Separate acoustic centres share one power budget. The loop offsets stay
        // different so a single recording cannot build up as a central mono voice.
        void Surroundings(Vector3 here, float bed, float dt)
        {
            float height = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.7f, 12, here.y));
            float edge = Mathf.Max(Mathf.Abs(here.x) / 50, Mathf.Abs(here.z) / 35);
            float open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.46f, .97f, edge));
            float coast = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(8, -31, here.z));
            wind.volume = bed * (.19f + .12f * open + .29f * height);
            waves.volume = bed * (.135f + .31f * coast + .11f * open + .095f * height);
            float power = 0;
            for (int i = 0; i < chatter.Length; ++i)
            {
                float d = Vector3.Distance(here, chatter[i].transform.position);
                float close = Near(d, 1.8f, 28);
                intensity[i] = close;
                power += close * close;
                var cutoff = Mathf.Lerp(1250, 4800, close * (1 - height));
                haze[i].cutoffFrequency = Mathf.Lerp(haze[i].cutoffFrequency, cutoff, 1 - Mathf.Exp(-8 * dt));
            }
            float budget = bed * .66f * (1 - .82f * height) / Mathf.Sqrt(Mathf.Max(1, power));
            for (int i = 0; i < chatter.Length; ++i)
                chatter[i].volume = budget * intensity[i];
        }

        void Details(Vector3 here)
        {
            if (Time.time < nextDetail || gain < .7f) return;
            if (Time.time >= nextGull)
            {
                var at = new Vector3(Mathf.Clamp(here.x + Range(-19, 19), -48, 48), Range(10, 19), -39);
                float reach = Near(Vector3.Distance(here, at), 15, 73);
                if (reach > .08f)
                {
                    gullLevel = .76f * reach;
                    Play(gull, at, gullLevel, .94f, 1.03f);
                    nextDetail = Time.time + 4;
                }
                nextGull = Time.time + Range(21, 43);
                return;
            }
            if (Time.time < nextCups) return;
            Vector3 best = cafes[0];
            float distance = Vector3.Distance(here, best);
            for (int i = 1; i < cafes.Count; i++)
            {
                float d = Vector3.Distance(here, cafes[i]);
                if (d >= distance) continue;
                best = cafes[i];
                distance = d;
            }
            if (distance > 15 || here.y > 5)
            {
                nextCups = Time.time + .75f;
                return;
            }
            cupsLevel = .88f * Near(distance, 1.2f, 17);
            Play(cups, best, cupsLevel, .96f, 1.04f);
            nextCups = Time.time + Range(11, 24);
            nextDetail = Time.time + 3;
        }

        internal void HeardSpeech() => speechUntil = Time.unscaledTime + .28f;
        internal static float Near(float d, float inner, float outer) =>
            Mathf.SmoothStep(1, 0, Mathf.InverseLerp(inner, outer, d));

        void Play(AudioSource source, Vector3 at, float level, float low, float high)
        {
            source.transform.position = at;
            source.volume = level * gain;
            source.pitch = Range(low, high);
            source.Play();
        }
    }
}
