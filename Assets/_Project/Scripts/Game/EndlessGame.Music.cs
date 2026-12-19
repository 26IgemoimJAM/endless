using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Endless.Game
{
    // Background music: starts with the bar bursting out of the monitor, and everything on screen
    // gives a small "boom" on each of its beats. The same beat clock times the transitions.
    public partial class EndlessGame
    {
        [Header("Music")]
        [SerializeField] AudioClip bgm;
        [Tooltip("Tempo of the BGM clip.")]
        [SerializeField] float bgmBpm = 115f;
        [Tooltip("Sound offset (s): moves everything that follows the beat (pulses, obstacles, presses, transitions, the final burst) against the music. Raise it if the picture is ahead of the sound, lower it if it lags. Can be tuned while playing, but Unity drops changes made in play mode, so note the value.")]
        [SerializeField, Range(-1f, 1f)] float soundOffset = 0f;
        [Tooltip("Time of the clip's first beat (s). Playback starts here so the first beat hits with the burst.")]
        [SerializeField] float bgmFirstBeat = .601f; // the attack of the first kick, as Unity decodes it (51 ms later than ffmpeg)
        [Tooltip("Beats from the first one to the final hit of the clip; only silence follows.")]
        [SerializeField] int bgmLastBeat = 337;
        [Tooltip("While the games go on, the music jumps from this beat back by so many beats, so it never runs out.")]
        [SerializeField] int bgmLoopFrom = 304, bgmLoopBack = 240;
        [SerializeField, Range(0f, 1f)] float bgmVolume = .6f;
        [Tooltip("How much the play field grows on a beat.")]
        [SerializeField] float beatScale = .022f;

        /// <summary>The source that leads, and the one it is crossfading from.</summary>
        AudioSource music, fading;
        /// <summary>Volume of both, and progress of the crossfade between them.</summary>
        float musicLevel = 1f, musicBlend = 1f;
        float blendWait, blendTime;
        Bloom bloom;
        readonly object musicTag = new object();
        /// <summary>1 right on a beat, decaying to 0 before the next one.</summary>
        float pulse;
        /// <summary>Beats since the start. Only ever runs forward, also across the clip's loop point,
        /// and follows the phase of the music that is heard.</summary>
        double beats;
        double lastHeard = -1;
        int musicStep;

        bool HasBgm => bgm != null && music != null;
        /// <summary>Tempo of the beat clock: the BGM's own, or the rising game tempo without one.</summary>
        float BeatBpm => HasBgm ? bgmBpm : bpm;
        float BeatPhase => (float)(beats - System.Math.Floor(beats));
        double Heard => (double)music.timeSamples / bgm.frequency;

        void BuildMusic()
        {
            AudioSource Source()
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.clip = bgm;
                source.loop = true;
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.volume = bgmVolume;
                return source;
            }
            music = Source();
            fading = Source();
        }

        /// <summary>Where in the clip the first beat counts as heard.</summary>
        float FirstBeat => bgmFirstBeat + soundOffset;
        /// <summary>The first beat that can be heard: a large negative offset puts some before the clip's start,
        /// and the intro needs a moment (its held breath) to start the music ahead of it.</summary>
        float OpeningBeat
        {
            get
            {
                float at = FirstBeat;
                while (at < .28f) at += 60f / bgmBpm;
                return at;
            }
        }
        double BeatTime(double beat) => FirstBeat + beat * 60.0 / bgmBpm;

        void MixMusic()
        {
            music.volume = bgmVolume * musicLevel * Mathf.Sin(musicBlend * Mathf.PI / 2f);
            fading.volume = bgmVolume * musicLevel * Mathf.Cos(musicBlend * Mathf.PI / 2f);
            music.mute = fading.mute = synth.Muted;
        }

        /// <summary>
        /// Crossfades to another place of the clip. A shift by whole beats goes unnoticed: the new source is
        /// started by the audio clock, so both run exactly in step.
        /// </summary>
        void ShiftMusic(double seconds, float fade)
        {
            const double lead = .2;
            double to = Heard + lead + seconds;
            (music, fading) = (fading, music);
            music.Stop();
            music.pitch = 1f;
            music.loop = true;
            music.timeSamples = (int)(to * bgm.frequency);
            musicBlend = 0f;
            MixMusic();
            music.PlayScheduled(AudioSettings.dspTime + lead);
            lastHeard = Heard; // the beat clock runs on until the new source is heard
            blendWait = (float)lead;
            blendTime = fade;
        }

        void BlendMusic(float dt)
        {
            if (musicBlend >= 1f) return;
            if (blendWait > 0f) { blendWait -= dt; return; }
            musicBlend = Mathf.Min(1f, musicBlend + dt / blendTime);
            if (musicBlend >= 1f) fading.Stop();
        }

        /// <summary>
        /// Moves to the close of the clip, keeping the place in the bar, so that its final hit sounds after at
        /// least this many seconds (and less than a bar more). Returns how long that will take.
        /// </summary>
        float CueFinale(float atLeast)
        {
            double bar = 240.0 / bgmBpm, last = BeatTime(bgmLastBeat), left = last - Heard;
            double wanted = atLeast + (left - atLeast) - System.Math.Floor((left - atLeast) / bar) * bar;
            ShiftMusic(left - wanted, .9f);
            music.loop = false;
            return (float)wanted;
        }

        /// <summary>Seconds until the final hit of the clip.</summary>
        float FinaleIn => (float)(BeatTime(bgmLastBeat) - Heard);

        void StopSources()
        {
            if (!HasBgm) return;
            music.Stop();
            fading.Stop();
            musicBlend = 1f;
        }

        /// <summary>How long before the burst the music must start for its first beat to hit with it.</summary>
        public float MusicLead => HasBgm ? OpeningBeat : 0f;

        /// <summary>True once the cued music has reached its first beat (or there is nothing to wait for).</summary>
        public bool MusicOnFirstBeat => !HasBgm || !music.isPlaying || Heard >= OpeningBeat;

        /// <summary>Starts the music from the top, <see cref="MusicLead"/> ahead of the burst.</summary>
        public void CueMusic() => StartMusic(0f);

        void StartMusic(float at)
        {
            if (!HasBgm) return;
            tw.Kill(musicTag);
            StopSources();
            musicLevel = 1f;
            MixMusic();
            music.loop = true;
            music.pitch = 1f;
            music.time = at;
            music.Play();
            lastHeard = -1;
        }

        void StopMusic(float fade)
        {
            if (!HasBgm || !music.isPlaying) return;
            tw.Kill(musicTag);
            if (fade <= 0f) { StopSources(); return; }
            float from = musicLevel;
            tw.Run(musicTag, fade, Ease.Power2In, k => musicLevel = from * (1f - k), StopSources);
        }

        void UpdateBeat()
        {
            pulse = 0f;
            bool playingMusic = HasBgm && music.isPlaying;
            beats += (playingMusic ? Time.unscaledDeltaTime : Time.deltaTime) * BeatBpm / 60.0;
            if (playingMusic)
            {
                BlendMusic(Time.unscaledDeltaTime);
                MixMusic();
                if (mode != EndingId && musicBlend >= 1f && Heard > BeatTime(bgmLoopFrom) - .3) ShiftMusic(-bgmLoopBack * 60.0 / bgmBpm, .5f);
                // The audio position only advances in buffer-sized steps, so pull the phase gently.
                double heard = Heard;
                if (heard != lastHeard)
                {
                    double off = (heard - FirstBeat) * bgmBpm / 60.0 - beats;
                    off -= System.Math.Round(off);
                    beats += lastHeard < 0 ? off : off * .08;
                    lastHeard = heard;
                }
                if (heard >= FirstBeat - .02)
                {
                    float into = (float)(beats - System.Math.Floor(beats + .02)) + .02f; // a hair early feels on time
                    pulse = Mathf.Exp(-into * 6f) * musicLevel;
                }
            }
            if (bloom != null) bloom.intensity.value = .85f + .55f * pulse + .45f * grooveGlow;
        }

        /// <summary>The beat's swell, applied around the play field's centre.</summary>
        void ApplyBeat()
        {
            float s = 1f + beatScale * (pulse + .9f * grooveGlow * grooveGlow);
            if (s <= 1f) return;
            cv.Scale(s, s, s);
        }

        // ------------------------------------------------------------------ synth notes on the beat

        static readonly float[] melody = { 220f, 330f, 440f, 330f, 261.63f, 392f, 523.25f, 392f };
        static readonly float[] flourish = { 440f, 660f, 880f, 659.25f, 523.25f, 659.25f, 880f, 1320f };
        static readonly float[] rise = { 784f, 880f, 988f, 1174.66f };

        /// <summary>Longer bridges repeat the rise in the middle and keep the same cadence.</summary>
        static float[] PhraseFor(int length)
        {
            if (length == 4) return flourish;
            var phrase = new float[2 * length];
            for (int i = 0; i < phrase.Length; i++)
                phrase[i] = i < 6 ? flourish[i] : i < phrase.Length - 2 ? rise[(i - 6) % 4] : i == phrase.Length - 2 ? 880f : 1320f;
            return phrase;
        }

        /// <summary>Schedules eighth notes a little ahead. With the BGM only the bridges are heard.</summary>
        void PlayNotes()
        {
            double half = 30.0 / BeatBpm, now = beats * 2.0;
            if (musicStep < now - 1.0) musicStep = (int)System.Math.Ceiling(now);
            for (; (musicStep - now) * half <= .06; musicStep++)
            {
                float wait = Mathf.Max(0f, (float)((musicStep - now) * half)), eighth = (float)half;
                int i = bridge != null ? musicStep - bridge.firstStep : -1;
                if (bridge != null && i >= bridge.phrase.Length) break;
                if (!HasBgm && (i < 0 ? musicStep : i) % 2 == 0) synth.Note(154f, .23f, .1f, 43f, wait);
                if (i < 0)
                {
                    if (!HasBgm) synth.Note(melody[musicStep % 8], .21f, .035f, -1f, wait, Wave.Triangle);
                    continue;
                }
                synth.Note(bridge.phrase[i], eighth * 1.6f, HasBgm ? .04f : .055f, -1f, wait, Wave.Triangle);
                if (i == 2) synth.Note(110f, eighth * 2f, .08f, 880f, wait);
                if (i == 4) synth.Note(880f, eighth * 2f, .065f, 165f, wait);
                if (i == bridge.phrase.Length - 2) synth.Note(220f, eighth * 2f, .08f, 220f, wait);
            }
        }
    }
}
