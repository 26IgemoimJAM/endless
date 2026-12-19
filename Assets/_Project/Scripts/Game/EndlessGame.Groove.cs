using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // Playing along: a press that lands on a beat of the music throws off extra rings and rays, an equalizer
    // flares up at the sides of the screen and a chime answers. Hits in a row make all of it bigger.
    // Only the games that are played press by press take part; they report each press that did something.
    public partial class EndlessGame
    {
        [Header("Playing on the beat")]
        [Tooltip("How far off the beat a press may be (s).")]
        [SerializeField] float grooveWindow = .1f;
        [Tooltip("Presses are judged this much later than the music's position: sound takes a while to get out (s).")]
        [SerializeField] float grooveLatency = .03f;

        [Tooltip("Loudness of the clap on every hit; 0 turns it off.")]
        [SerializeField, Range(0f, 1f)] float clapVolume = .5f;
        [Tooltip("Optional: a sound to play instead of the built-in clap.")]
        [SerializeField] AudioClip clapSound;

        const float GrooveLife = .62f, GrooveGap = .26f;
        const int GrooveFull = 8;

        /// <summary>The beat clock as it reaches the ear: presses are timed against this.</summary>
        double HeardBeats => beats - grooveLatency * BeatBpm / 60.0;

        /// <summary>
        /// A swing from side to side that passes its middle right on a beat, every second one. Games that ask
        /// for a press at the right place move with it, so that the right moment is always a beat.
        /// </summary>
        struct BeatSwing
        {
            const double Every = 2.0;
            /// <summary>How far from the beat a press still counts (s).</summary>
            public const float Window = .12f;
            double start, first;
            bool on;

            public bool On => on;
            /// <summary>Sets off from the near end, to reach the middle on the next beat but one at the latest.</summary>
            public void Begin(double now)
            {
                on = true;
                start = now;
                first = System.Math.Ceiling(now + .7);
            }
            /// <summary>-1 at the near end, 0 in the middle, 1 at the far end.</summary>
            public float At(double now)
            {
                if (!on) return -1f;
                if (now < first) return -Cos(Mathf.PI / 2f * Clamp((float)((now - start) / (first - start))));
                return Sin(Mathf.PI * (float)((now - first) / Every % 2.0));
            }
            /// <summary>Beats to the nearest pass through the middle.</summary>
            public float Off(double now)
            {
                if (!on) return 99f;
                double passes = System.Math.Max(0.0, System.Math.Round((now - first) / Every));
                return (float)System.Math.Abs(now - first - passes * Every);
            }
        }
        bool InTime(in BeatSwing swing) => swing.Off(HeardBeats) * 60f / BeatBpm < BeatSwing.Window;

        struct Groove { public float x, y, age; public int streak; }
        readonly List<Groove> grooves = new List<Groove>();
        /// <summary>Hits in a row, and the beat of the last one.</summary>
        int grooveStreak;
        double grooveBeat = -100;
        float lastPress = -1f;
        /// <summary>1 on a hit, dying away after it.</summary>
        float grooveGlow;

        static readonly float[] chimes = { 880f, 1046.5f, 1174.66f, 1318.5f, 1568f, 1760f, 2093f, 2349.3f };

        void ResetGroove()
        {
            grooves.Clear();
            grooveStreak = 0;
            grooveBeat = -100;
            lastPress = -1f;
            grooveGlow = 0f;
        }

        /// <summary>How big the current streak makes everything, 0..1.</summary>
        static float GrooveSize(int streak) => Mathf.Min(1f, (streak - 1f) / (GrooveFull - 1f));

        /// <summary>A press that did something, at this place on the canvas.</summary>
        /// <param name="free">Quick presses in a row are part of the game: they do not end the streak.</param>
        /// <param name="grid">Notes to a beat that count: 2 also takes the half beats.</param>
        void Press(float x, float y, bool free = false, int grid = 1)
        {
            double now = HeardBeats, beat = System.Math.Round(now * grid) / grid;
            float off = Mathf.Abs((float)(now - beat)) * 60f / BeatBpm;
            // Hammering away would hit every beat by chance.
            bool hasty = lastPress >= 0f && time - lastPress < (grid > 1 ? .05f : GrooveGap);
            lastPress = time;
            if (hasty && free) return;
            if (off > grooveWindow || hasty)
            {
                grooveStreak = 0;
                return;
            }
            if (beat <= grooveBeat) return;
            grooveStreak = beat - grooveBeat <= 8.0 ? grooveStreak + 1 : 1;
            grooveBeat = beat;
            grooveGlow = 1f;
            grooves.Add(new Groove { x = x, y = y, streak = grooveStreak });
            float size = GrooveSize(grooveStreak);
            Burst(x, y, 14 + Mathf.RoundToInt(26f * size));
            // A press that is a little early waits for the beat, so the clap itself is in time.
            synth.Clap(clapVolume, (float)(beat - beats) * 60f / BeatBpm, clapSound);
            float chime = chimes[Mathf.Min(grooveStreak, chimes.Length) - 1];
            synth.Note(chime, .26f, .05f, -1f, 0f, Wave.Triangle);
            synth.Note(chime * 1.5f, .34f, .028f, -1f, .06f);
            if (grooveStreak >= 4) synth.Note(chime * 2f, .4f, .02f, -1f, .12f);
        }

        void UpdateGroove(float dt)
        {
            grooveGlow = Mathf.Max(0f, grooveGlow - dt / .5f);
            for (int i = grooves.Count - 1; i >= 0; i--)
            {
                var hit = grooves[i];
                hit.age += dt;
                if (hit.age >= GrooveLife) grooves.RemoveAt(i);
                else grooves[i] = hit;
            }
        }

        void DrawGroove()
        {
            if (grooves.Count == 0 && grooveGlow <= 0f) return;
            cv.Save();
            cv.Translate(0f, 0f, -46f);
            foreach (var hit in grooves)
            {
                float t = hit.age / GrooveLife, size = GrooveSize(hit.streak), reach = 70f + 46f * size, grow = EaseOut(t);
                cv.Save();
                cv.Translate(hit.x, hit.y);
                cv.Alpha = Sq(1f - t);
                // Two rings and a square that turns as it opens.
                cv.Arc(0f, 0f, reach * (.3f + grow), 1.5f + 5f * (1f - t), Glow(Paper, 1.5f));
                float late = Clamp((t - .14f) / .86f);
                if (late > 0f) cv.Arc(0f, 0f, reach * (.2f + .75f * EaseOut(late)), 1f + 5f * (1f - late), Glow(Green, 1.5f));
                cv.Save();
                cv.Rotate(Tau / 8f + .9f * grow);
                float half = reach * (.28f + .62f * grow);
                cv.StrokeRect(-half, -half, 2f * half, 2f * half, 6f, Glow(Mint, 1.5f), 1.5f + 3f * (1f - t));
                cv.Restore();
                int rays = 8 + 2 * Mathf.Min(6, hit.streak - 1);
                for (int i = 0; i < rays; i++)
                {
                    cv.Save();
                    cv.Rotate(Tau * (i + .5f * (hit.streak % 2)) / rays);
                    float tip = reach * (i % 2 == 0 ? 1.75f : 1.35f);
                    cv.Line(0f, -tip * (.35f + .5f * grow), 0f, -tip * (.45f + .6f * EaseOut(t + .18f)), Glow(i % 2 == 0 ? Paper : Mint, 1.5f), i % 2 == 0 ? 4f : 2.5f);
                    cv.Restore();
                }
                cv.Restore();
            }
            if (grooveGlow > 0f)
            {
                // Equalizer bars reaching in from both edges of the screen, nearer than any part of the games.
                FaceScreen(4.2f);
                float edge = w / scale / 2f + 6f, tall = h / scale / 2f, size = GrooveSize(Mathf.Max(1, grooveStreak)), level = EaseOut(grooveGlow);
                const int rows = 15;
                cv.Alpha = .35f + .55f * grooveGlow;
                for (int i = 0; i < rows; i++)
                {
                    float middle = 1f - Mathf.Abs(2f * (i + .5f) / rows - 1f);
                    float wobble = .55f + .45f * Sin((float)grooveBeat * 2.7f + i * 1.9f + time * 9f);
                    float length = 14f + level * (34f + 86f * size) * (.35f + .65f * middle) * wobble, y = Mix(-tall, tall, (i + .5f) / rows);
                    var color = Color.Lerp(Green, Paper, size * middle);
                    for (int side = -1; side <= 1; side += 2)
                        cv.Rect(side < 0 ? -edge : edge - length, y - 6f, length, 12f, 4f, Glow(color, 1.2f));
                }
            }
            cv.Restore();
        }
    }
}
