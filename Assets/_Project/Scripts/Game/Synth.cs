using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public enum Wave { Sine, Triangle }

    /// <summary>
    /// Tiny oscillator synth matching the web prototype's note(): a pitch sweep with an
    /// exponential frequency ramp, a 6 ms attack and an exponential decay. Clips are rendered
    /// once per distinct note and cached. It also claps its hands.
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
            for (int i = 0; i < claps.Length; i++) claps[i] = RenderClap(i + 1);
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

        // A few takes, so quick claps in a row do not sound like a machine.
        readonly AudioClip[] claps = new AudioClip[4];
        int nextClap;
        const float ClapLead = .016f;

        /// <param name="delay">Until the moment of the clap (s); below 0 if that has just passed.</param>
        /// <param name="own">Plays this clip instead of the built-in clap.</param>
        public void Clap(float volume, float delay = 0f, AudioClip own = null)
        {
            if (Muted || voices == null || volume <= 0f) return;
            var v = voices[nextVoice];
            nextVoice = (nextVoice + 1) % Voices;
            v.Stop();
            v.clip = own != null ? own : claps[nextClap];
            nextClap = (nextClap + 1) % claps.Length;
            v.volume = volume;
            // The loud part comes after a short flam: start ahead by that much, or skip into it when it is late.
            if (own == null) delay -= ClapLead;
            v.timeSamples = own == null && delay < 0f ? (int)(Mathf.Min(-delay, ClapLead) * SampleRate) : 0;
            if (delay > 0f) v.PlayScheduled(AudioSettings.dspTime + delay);
            else v.Play();
        }

        /// <summary>Several hands that meet a few milliseconds apart, then the room: bursts of noise around 1-2 kHz.</summary>
        static AudioClip RenderClap(int seed)
        {
            const float length = .3f;
            int n = Mathf.CeilToInt(length * SampleRate);
            var random = new System.Random(seed);
            float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);
            float second = .008f + .002f * (float)random.NextDouble(), third = .017f + .003f * (float)random.NextDouble();
            float tone = 1150f * (1f + .06f * Noise());
            var data = new float[2 * n];
            // Band-pass filters: the palm's body and the snap above it, for each side.
            var low = new[] { new Band(tone, 1.1f), new Band(tone * 1.03f, 1.1f) };
            var high = new[] { new Band(2600f, .8f), new Band(2680f, .8f) };
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / SampleRate;
                float Hit(float at, float decay) => t < at ? 0f : Mathf.Min(1f, (t - at) / .0006f) * Mathf.Exp(-(t - at) / decay);
                float level = .75f * Hit(0f, .0035f) + .7f * Hit(second, .0035f) + Hit(third, .016f) + .28f * Hit(third, .065f);
                level *= Mathf.Clamp01((length - t) / .03f);
                float middle = Noise();
                for (int side = 0; side < 2; side++)
                {
                    float x = level * (.8f * middle + .45f * Noise());
                    float y = low[side].Next(x) + .55f * high[side].Next(x);
                    data[2 * i + side] = y;
                    peak = Mathf.Max(peak, Mathf.Abs(y));
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] *= .95f / peak;
            var clip = AudioClip.Create("clap", n, 2, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        class Band
        {
            readonly float b, a1, a2;
            float x1, x2, y1, y2;
            public Band(float freq, float q)
            {
                float w = 2f * Mathf.PI * freq / SampleRate, alpha = Mathf.Sin(w) / (2f * q), a0 = 1f + alpha;
                b = alpha / a0;
                a1 = -2f * Mathf.Cos(w) / a0;
                a2 = (1f - alpha) / a0;
            }
            public float Next(float x)
            {
                float y = b * (x - x2) - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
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
