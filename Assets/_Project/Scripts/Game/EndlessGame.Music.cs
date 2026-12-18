using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Endless.Game
{
    // Background music: starts with the bar bursting out of the monitor, and everything on screen
    // gives a small "boom" on each of its beats.
    public partial class EndlessGame
    {
        [Header("Music")]
        [SerializeField] AudioClip bgm;
        [Tooltip("Tempo of the BGM clip.")]
        [SerializeField] float bgmBpm = 115f;
        [Tooltip("Time of the clip's first beat (s). Playback starts here so the first beat hits with the burst.")]
        [SerializeField] float bgmFirstBeat = .521f; // as Unity decodes it (51 ms later than ffmpeg)
        [SerializeField, Range(0f, 1f)] float bgmVolume = .6f;
        [Tooltip("How much the play field grows on a beat.")]
        [SerializeField] float beatScale = .022f;

        AudioSource music;
        Bloom bloom;
        readonly object musicTag = new object();
        /// <summary>1 right on a beat, decaying to 0 before the next one.</summary>
        float pulse;
        /// <summary>Smoothed playback position (s): the audio position only advances in buffer-sized steps.</summary>
        double musicClock;

        bool HasBgm => bgm != null && music != null;

        void BuildMusic()
        {
            music = gameObject.AddComponent<AudioSource>();
            music.clip = bgm;
            music.loop = true;
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            music.volume = bgmVolume;
        }

        /// <summary>How long before the burst the music must start for its first beat to hit with it.</summary>
        public float MusicLead => HasBgm ? bgmFirstBeat : 0f;

        /// <summary>True once the cued music has reached its first beat (or there is nothing to wait for).</summary>
        public bool MusicOnFirstBeat => !HasBgm || !music.isPlaying || (double)music.timeSamples / bgm.frequency >= bgmFirstBeat;

        /// <summary>Starts the music from the top, <see cref="MusicLead"/> ahead of the burst.</summary>
        public void CueMusic() => StartMusic(0f);

        void StartMusic(float at)
        {
            if (!HasBgm) return;
            tw.Kill(musicTag);
            music.volume = bgmVolume;
            music.mute = synth.Muted;
            music.time = at;
            music.Play();
            musicClock = at;
        }

        void StopMusic(float fade)
        {
            if (!HasBgm || !music.isPlaying) return;
            tw.Kill(musicTag);
            if (fade <= 0f) { music.Stop(); return; }
            float from = music.volume;
            tw.Run(musicTag, fade, Ease.Power2In, k => music.volume = from * (1f - k), () => music.Stop());
        }

        void UpdateBeat()
        {
            pulse = 0f;
            if (HasBgm && music.isPlaying)
            {
                double heard = (double)music.timeSamples / bgm.frequency;
                musicClock += Time.unscaledDeltaTime;
                double drift = heard - musicClock;
                if (System.Math.Abs(drift) > .15) musicClock = heard; // started, looped or stalled
                else musicClock += drift * .08;
                double beats = (musicClock - bgmFirstBeat) * bgmBpm / 60.0;
                if (beats >= -.02)
                {
                    float into = (float)(beats - System.Math.Floor(beats + .02)) + .02f; // a hair early feels on time
                    pulse = Mathf.Exp(-into * 6f) * (music.volume / Mathf.Max(.001f, bgmVolume));
                }
            }
            if (bloom != null) bloom.intensity.value = .85f + .55f * pulse;
        }

        /// <summary>The beat's swell, applied around the play field's centre.</summary>
        void ApplyBeat()
        {
            if (pulse <= 0f) return;
            float s = 1f + beatScale * pulse;
            cv.Scale(s, s, s);
        }
    }
}
