using System;
using UnityEngine;
using UnityEngine.Audio;

namespace HumanosVsPalomas
{
    // One fader per existing sound family. The reference balance belongs to the mixer
    // asset. A local adjustment is relative to that balance and can always be reset.
    internal sealed class MarketLevels
    {
        internal enum Bus { Master, Music, Ambience, World, Voice, Crowd, Coast, Footsteps, Wings, Props, Threats, UI }
        static readonly string[] Names = Enum.GetNames(typeof(Bus));
        const string Pref = "Market.Audio.v2.";
        const float Reference = .8f;
        readonly AudioMixerGroup[] groups = new AudioMixerGroup[Names.Length];
        readonly float[] levels = new float[Names.Length];
        readonly float[] reference = new float[Names.Length];
        readonly string[] parameters = new string[Names.Length];
        readonly AudioMixer mixer;
        readonly bool save;
        bool dirty;

        public MarketLevels(bool save)
        {
            this.save = save;
            mixer = Resources.Load<AudioMixer>("Market");
            foreach (var group in mixer.FindMatchingGroups("Master"))
                if (Enum.TryParse<Bus>(group.name, out var slot))
                    groups[(int)slot] = group;
            for (int i = 0; i < Names.Length; i++)
            {
                if (!groups[i]) throw new InvalidOperationException("Missing audio bus " + Names[i]);
                parameters[i] = Names[i] + "dB";
                levels[i] = save ? Mathf.Clamp01(PlayerPrefs.GetFloat(Pref + Names[i], Reference)) : Reference;
            }
        }

        // Unity applies exposed gains after Awake. Read the actual snapshot, including
        // changes made by a mixer in the editor, before applying user trims.
        public void Start()
        {
            for (int i = 0; i < Names.Length; ++i)
            {
                if (!mixer.GetFloat(parameters[i], out reference[i]))
                    throw new InvalidOperationException("Missing mixer fader " + parameters[i]);
                Apply(i);
            }
        }

        public AudioMixerGroup Group(Bus bus) => groups[(int)bus];
        public float Level(Bus bus) => levels[(int)bus];
        public bool Muted(Bus bus) => Level(Bus.Master) <= 0 || Level(bus) <= 0;
        internal static float Trim(float level) =>
            level <= 0 ? -80 : Mathf.Max(-80, 31 * Mathf.Log10(Mathf.Clamp01(level) / Reference));

        void Apply(int i)
        {
            float gain = levels[i] <= 0 ? -80 : Mathf.Max(-80, reference[i] + Trim(levels[i]));
            mixer.SetFloat(parameters[i], gain);
        }

        public void Level(Bus bus, float value)
        {
            int i = (int)bus;
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(levels[i], value)) return;
            levels[i] = value;
            Apply(i);
            dirty = true;
        }

        public void Reset()
        {
            for (int i = 0; i < Names.Length; ++i)
                Level((Bus)i, Reference);
        }

        public void Save()
        {
            if (!save || !dirty) return;
            for (int i = 0; i < Names.Length; ++i)
                PlayerPrefs.SetFloat(Pref + Names[i], levels[i]);
            PlayerPrefs.Save();
            dirty = false;
        }

        public void Release()
        {
            Save();
            foreach (string parameter in parameters)
                mixer.ClearFloat(parameter);
        }
    }
}
