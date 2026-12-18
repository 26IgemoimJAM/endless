using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public enum Wave { Sine, Triangle }

    /// <summary>
    /// Tiny oscillator synth matching the web prototype's note(): a pitch sweep with an
    /// exponential frequency ramp, a 6 ms attack and an exponential decay. Clips are rendered
    /// once per distinct note and cached.
    /// </summary>
    public class Synth : MonoBehaviour
    {
        const int SampleRate = 44100;
        const int Voices = 24;

        public bool Muted { get; set; }
        [SerializeField] float masterVolume = 1.6f;

        AudioSource[] voices;
        int nextVoice;
        readonly Dictionary<long, AudioClip> cache = new Dictionary<long, AudioClip>();

        void Awake()
        {
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                var s = gameObject.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;
                voices[i] = s;
            }
        }

        public void StopAll()
        {
            if (voices == null) return;
            foreach (var v in voices) v.Stop();
        }

        public void Note(float freq, float length = .12f, float volume = .06f, float end = -1f, float delay = 0f, Wave wave = Wave.Sine)
        {
            if (Muted || voices == null) return;
            if (end <= 0f) end = freq;
            var clip = Render(freq, length, volume, end, wave);
            var v = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            v.Stop();
            v.clip = clip;
            v.volume = masterVolume;
            if (delay > 0f) v.PlayScheduled(AudioSettings.dspTime + delay);
            else v.Play();
        }

        AudioClip Render(float freq, float length, float volume, float end, Wave wave)
        {
            long key = ((long)Mathf.RoundToInt(freq * 10f) << 40) ^ ((long)Mathf.RoundToInt(end * 10f) << 20)
                       ^ ((long)Mathf.RoundToInt(length * 1000f) << 8) ^ ((long)Mathf.RoundToInt(volume * 1000f) << 1) ^ (long)wave;
            if (cache.TryGetValue(key, out var clip)) return clip;

            int n = Mathf.CeilToInt((length + .01f) * SampleRate);
            var data = new float[n];
            double phase = 0;
            const float attack = .006f;
            float ratio = end / freq;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float k = Mathf.Min(t / length, 1f);
                float f = freq * Mathf.Pow(ratio, k);
                phase += 2.0 * Mathf.PI * f / SampleRate;
                float g = t < attack
                    ? volume * t / attack
                    : volume * Mathf.Pow(.0001f / volume, Mathf.Min((t - attack) / (length - attack), 1f));
                float p = (float)(phase / (2.0 * Mathf.PI) % 1.0);
                float s = wave == Wave.Sine ? Mathf.Sin((float)phase) : 1f - 4f * Mathf.Abs(p - .5f);
                data[i] = s * g;
            }
            clip = AudioClip.Create("note", n, 1, SampleRate, false);
            clip.SetData(data, 0);
            cache[key] = clip;
            return clip;
        }
    }
}
