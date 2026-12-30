using UnityEngine;
using Bus = HumanosVsPalomas.MarketLevels.Bus;

namespace HumanosVsPalomas
{
    internal sealed partial class MarketAudio
    {
        const int Personal = 2;
        readonly AudioClip[] steps = new AudioClip[6];
        readonly AudioSource[] feet = new AudioSource[6];
        readonly AudioLowPassFilter[] sole = new AudioLowPassFilter[6];
        readonly float[] footLevel = new float[6];
        readonly AudioSource[] flaps = new AudioSource[3];
        readonly Transform[] followed = new Transform[3];
        float farStepAt, closeStepAt;

        void PrepareActions()
        {
            for (int i = 0; i < feet.Length; ++i)
            {
                steps[i] = Resources.Load<AudioClip>("MarketAudio/Step" + i);
                feet[i] = Source(Bus.Footsteps, null, i < Personal ? 65 : 158, i < Personal ? .34f : 1, 12);
                sole[i] = feet[i].gameObject.AddComponent<AudioLowPassFilter>();
                sole[i].lowpassResonanceQ = 1;
            }
            for (int i = 0; i < flaps.Length; ++i)
                flaps[i] = Source(Bus.Wings, "Wings", i == 0 ? 56 : 123, i == 0 ? .4f : 1, 24);
        }

        void ClearActions()
        {
            foreach (var source in feet) source.Stop();
            for (int i = 0; i < flaps.Length; ++i)
            {
                followed[i] = null;
                flaps[i].Stop();
            }
            cups.Stop();
            gull.Stop();
            flights.Clear();
            closeStepAt = farStepAt = nextDetail = rushUntil = speechUntil = duck = speech = 0;
        }

        void Birds(Vector3 here)
        {
            if (game.Session.Online)
            {
                foreach (var avatar in game.Session.Avatars.Values)
                    if (avatar && avatar.IsPigeon && avatar.Alive)
                        Watch(avatar.GetComponent<PigeonMotor>(), here);
            }
            else if (game.Current == TeamTest.Team.Paloma && player.TryGetComponent<PigeonMotor>(out var bird))
                Watch(bird, here);
        }

        void Watch(PigeonMotor bird, Vector3 here)
        {
            var mode = bird.Current;
            float distance = Vector3.Distance(here, bird.transform.position);
            if (mode == PigeonMotor.Mode.Dive && distance < 20)
                rushUntil = Time.unscaledTime + .22f;
            bool seen = flights.TryGetValue(bird, out var previous);
            bool launched = mode == PigeonMotor.Mode.Fly && previous != mode && seen;
            flights[bird] = mode;
            if (!launched || distance > 14) return;
            bool own = bird.transform == ear;
            for (int i = own ? 0 : 1; i < (own ? 1 : flaps.Length); ++i)
            {
                if (flaps[i].isPlaying) continue;
                followed[i] = bird.transform;
                Play(flaps[i], bird.transform.position, WingVolume(i, distance), .97f, 1.035f);
                break;
            }
        }

        static float WingVolume(int slot, float distance) => slot == 0 ? .51f : .31f * Near(distance, 1, 14);

        void UpdateActions(Vector3 here)
        {
            for (int i = 0; i < flaps.Length; ++i)
            {
                var source = flaps[i];
                if (!source.isPlaying) continue;
                var wing = followed[i];
                if (!wing || !wing.gameObject.activeInHierarchy)
                {
                    source.Stop();
                    continue;
                }
                source.transform.position = wing.position;
                source.volume = gain * WingVolume(i, Vector3.Distance(here, wing.position));
            }
            for (int i = 0; i < feet.Length; ++i)
                if (feet[i].isPlaying) feet[i].volume = gain * FootGain(i);
            if (gull.isPlaying) gull.volume = gullLevel * gain * (1 - .7f * Mathf.Max(duck, speech));
            if (cups.isPlaying) cups.volume = cupsLevel * gain * (1 - .6f * Mathf.Max(duck, speech));
        }

        float FootGain(int index) => footLevel[index] *
            (1 - (index < Personal ? .18f : .56f) * Mathf.Max(duck, speech));

        // Two reserved channels for one's own feet. All other pedestrians compete
        // on distance and visibility, regardless of controller, owner or clothing.
        internal int Step(Vector3 position, bool running, int last, Transform actor = null)
        {
            if (!playing || !ear || !game.Player || Time.deltaTime <= 0) return last;
            float d = Vector3.Distance(ear.position, position);
            bool own = actor ? actor == ear : d < .1f;
            bool far = d > 3.8f;
            if (!own && (d >= 8.5f || Time.time < closeStepAt ||
                far && (Time.time < farStepAt || duck > .12f || speech > .15f))) return last;
            for (int i = own ? 0 : Personal; i < (own ? Personal : feet.Length); ++i)
            {
                var source = feet[i];
                if (source.isPlaying) continue;
                int first = running ? 4 : 0, count = running ? 2 : 4;
                int index = first + random.Next(count);
                if (index == last) index = first + (index - first + 1) % count;
                source.clip = steps[index];
                bool muffled = !own && d > 1.25f && Physics.Linecast(ear.position + Vector3.up,
                    position + Vector3.up * .32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                sole[i].cutoffFrequency = muffled ? 1150 : own ? 14300 : Mathf.Lerp(3250, 9800, Near(d, 1, 8.5f));
                footLevel[i] = own ? .51f : .26f * Near(d, .8f, 8.5f) * (muffled ? .33f : 1);
                source.priority = own ? 65 : far ? 212 : 145;
                Play(source, position, FootGain(i), .965f, 1.035f);
                if (!own) closeStepAt = Time.time + .068f;
                if (far) farStepAt = Time.time + .32f;
                return index;
            }
            return last;
        }
    }
}
