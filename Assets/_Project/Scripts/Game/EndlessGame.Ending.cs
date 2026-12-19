using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // The ending. The transition after the last game goes wrong: the bar and the percentage rattle, and the
    // nines multiply without end while the character panics below them. Then it all bursts, and the blast
    // throws the character against the camera until nothing but white is left.
    public partial class EndlessGame
    {
        const string EndingId = "ending";
        // Seconds: the runaway, a held breath (a beat), the flight at the camera, and the white once it has hit.
        // The runaway stretches a little so that the burst falls on the final hit of the music.
        const float RunawayTime = 6.6f, BreathTime = 60f / 115f, ThrownTime = .75f, WhiteTime = .45f;
        const float BoomAt = RunawayTime + BreathTime, StuckAt = BoomAt + ThrownTime, WhiteAt = StuckAt + WhiteTime;
        // Where the leap of the transition comes down: feet and height.
        const float PanicY = 195f, PanicTall = 134f;

        /// <summary>Set by the intro: called at the end of the ending, while the view is completely white.</summary>
        public System.Action Ended;

        float endClock, endPhase;
        /// <summary>Seconds to the burst: in all, and from now on.</summary>
        float boomTotal, boomIn;
        /// <summary>How much of the bar's gap is left; the runaway halves it over and over.</summary>
        float gapLeft = 1f;
        bool boomed, stuck, whitened;
        int lastNine;
        float nextTick;

        struct Bit { public string text; public Vector3 pos, vel, rot, spin; public float size, life; }
        readonly List<Bit> bits = new List<Bit>();

        void ResetEnding()
        {
            endClock = endPhase = nextTick = 0f;
            gapLeft = 1f;
            boomed = stuck = whitened = false;
            bits.Clear();
        }

        /// <summary>0 calm, 1 right before the burst. It creeps in during the transition that leads here.</summary>
        float Unrest()
        {
            if (mode == EndingId) return endClock >= RunawayTime ? 0f : .14f + .86f * Mathf.Pow(Clamp(endClock / RunawayTime), 1.8f);
            return bridge != null && bridge.to.id == EndingId ? .14f * Sq(Clamp((bridge.at - .9f) / 1.1f)) : 0f;
        }

        float Jitter(float seed) => .6f * Sin(time * 83f + seed * 12.9f) + .4f * Sin(time * 137f + seed * 78.2f);

        void Rattle(float seed, float pixels, float turn)
        {
            float u = Unrest();
            if (u <= 0f) return;
            cv.Translate(Jitter(seed) * pixels * u, Jitter(seed + 1f) * pixels * u);
            cv.Rotate(Jitter(seed + 2f) * turn * u);
        }

        // ------------------------------------------------------------------ flow

        /// <summary>Takes over from the transition at its widest point.</summary>
        void StartEnding()
        {
            ResetEnding();
            State(EndingId);
            bridge.at = 2f;
            lastNine = Nines;
            finale = HasBgm && music.isPlaying;
            boomTotal = boomIn = finale ? CueFinale(6.1f) : BoomAt;
            finaleHeard = finale ? Heard : 0; // it stands still until the new source starts
            float runaway = Mathf.Round((boomTotal - BreathTime) * 10f) / 10f;
            synth.Note(62f, runaway, .1f, 620f);
            synth.Note(1240f, runaway, .016f, 3100f, .4f, Wave.Triangle);
        }

        /// <summary>The music plays its closing bars, and the countdown to the burst follows it.</summary>
        bool finale;
        double finaleHeard;

        void CountDown(float dt)
        {
            if (boomed) { endClock += dt; return; }
            boomIn -= dt;
            if (finale && music.isPlaying && Heard != finaleHeard)
            {
                finaleHeard = Heard;
                // Like the beat clock: the position comes in steps, so pull gently unless a frame got lost.
                float off = FinaleIn - boomIn;
                boomIn += Mathf.Abs(off) > .06f ? off : off * .15f;
            }
            float clock = boomIn <= BreathTime ? BoomAt - boomIn : RunawayTime * (1f - (boomIn - BreathTime) / (boomTotal - BreathTime));
            endClock = Mathf.Max(endClock, clock);
        }

        void UpdateEnding(float dt)
        {
            float before = endClock;
            CountDown(dt);
            float t = endClock;
            if (t < RunawayTime)
            {
                float u = Unrest();
                endPhase += dt * (.5f + 2.6f * u);
                gapLeft = Mathf.Exp(-.75f * t);
                shake = 1.5f * u;
                chroma.intensity.value = .08f + .5f * u * u;
                lens.intensity.value = -.22f * u * u;
                // A tick for every new nine, as long as they can be told apart.
                int nine = Mathf.FloorToInt(NineCount());
                if (nine > lastNine && t >= nextTick)
                {
                    synth.Note(Mathf.Min(2400f, 520f + 34f * (nine - Nines)), .05f, .035f, -1f, 0f, Wave.Triangle);
                    nextTick = t + .05f;
                }
                lastNine = nine;
                return;
            }
            if (before < RunawayTime)
            {
                // Everything holds still for the last beat; only the music goes on to its final hit.
                shake = 0f;
                synth.StopAll();
            }
            if (t >= BoomAt && !boomed) Boom();
            if (boomed)
            {
                for (int i = bits.Count - 1; i >= 0; i--)
                {
                    var b = bits[i];
                    b.life -= dt;
                    b.vel.y += 260f * dt;
                    b.pos += b.vel * dt;
                    b.rot += b.spin * dt;
                    if (b.life <= 0f || b.pos.z < -880f) bits.RemoveAt(i);
                    else bits[i] = b;
                }
            }
            if (t >= StuckAt && !stuck)
            {
                stuck = true;
                synth.Note(118f, .34f, .3f, 34f);
                synth.Note(420f, .09f, .16f, 90f, 0f, Wave.Triangle);
            }
            // The last gaps at the edges close with the impact.
            if (boomed && t >= BoomAt + .9f * ThrownTime) flashImage.color = new Color(1f, 1f, 1f, Smooth((t - BoomAt - .9f * ThrownTime) / (.1f * ThrownTime)));
            if (t >= WhiteAt && !whitened)
            {
                whitened = true;
                flashImage.color = Color.white;
                if (Ended != null) { Ended(); return; }
                // Without the intro (the game's own test scene) the white clears on a fresh bar.
                tw.Call(popTag, 1f, () =>
                {
                    Restart();
                    tw.FromTo(popTag, v => flashImage.color = new Color(1f, 1f, 1f, v), 1f, 0f, 1.2f, Ease.Power2InOut);
                });
            }
        }

        void Boom()
        {
            boomed = true;
            synth.Note(1850f, .13f, .2f, 60f, 0f, Wave.Triangle);
            synth.Note(190f, .3f, .22f, 34f);
            synth.Note(58f, 1.1f, .32f, 24f);
            synth.Note(700f, .55f, .06f, 2400f, .03f, Wave.Triangle);
            tw.FromTo(popTag, v => flashImage.color = new Color(.9f, 1f, .93f, v), .9f, 0f, .4f, Ease.Power2Out);
            tw.FromTo(popTag, v => shake = v, 2.2f, 0f, .55f, Ease.Power2Out);
            tw.FromTo(popTag, v => chroma.intensity.value = v, 1f, .08f, .9f, Ease.Power2Out);
            tw.FromTo(popTag, v => lens.intensity.value = v, -.5f, 0f, .55f, Ease.Power2Out);

            // Every figure flies off on its own, away from the middle and at us.
            EachNine((text, x, y, size, value, open) =>
            {
                var centre = new Vector2(x + 28f * size, y - 36f * size);
                var away = (centre - new Vector2(0f, 60f)).normalized;
                bits.Add(new Bit
                {
                    text = text, size = size, life = .7f + Random.value * .7f, pos = new Vector3(centre.x, centre.y, -4f),
                    vel = new Vector3(away.x * Random.Range(250f, 950f), away.y * Random.Range(250f, 850f), -Random.Range(100f, 1300f)),
                    spin = new Vector3(Random.Range(-500f, 500f), Random.Range(-500f, 500f), Random.Range(-400f, 400f)),
                });
            });
            // The bar breaks up as well.
            const int cols = 30, rows = 3;
            float half = FlatHalf * 1.2f;
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    float x = Mix(-560f, 430f, (i + .5f) / cols), y = Mix(-half, half, (j + .5f) / rows), life = .7f + Random.value * .8f;
                    shards.Add(new Shard
                    {
                        pos = new Vector3(x, y, -10f), life = life, maxLife = life,
                        vel = new Vector3(x * 1.3f + Random.Range(-220f, 220f), y * 6f + Random.Range(-420f, 260f), -Random.Range(150f, 1000f)),
                        spin = new Vector3(Random.Range(-900f, 900f), Random.Range(-900f, 900f), Random.Range(-600f, 600f)),
                        size = new Vector2(Random.Range(18f, 38f), Random.Range(14f, 30f)),
                    });
                }
            Burst(0f, -60f, 160);
        }

        // ------------------------------------------------------------------ 99.999...

        /// <summary>Decimals the transition has shown before it goes wrong, and the last of them.</summary>
        int Nines => Mathf.Min((bridge.completed - 1) / 3 + 1, 7);
        int LastDigit => progressDigits[(bridge.completed - 1) % 3 + 1];

        /// <summary>Decimals so far: they grow exponentially.</summary>
        float NineCount() => Nines + .8f * (Mathf.Exp(.95f * Mathf.Max(0f, Mathf.Min(endClock, RunawayTime) - .35f)) - 1f);

        /// <summary>What a decimal shows: like in the transitions it rolls up to 9, from 0 when it is new.</summary>
        float Rolled(int place)
        {
            int n = place - Nines;
            float from = n < 0 ? LastDigit : 0f;
            if (place < Nines - 1) return 9f;
            // When the count got here: the inverse of NineCount.
            float start = n < 0 ? .1f : .35f + Mathf.Log(n / .8f + 1f) / .95f;
            return Mix(from, 9f, Smooth((endClock - start) / Mix(.85f, .38f, Clamp((start - 1f) / 3.5f))));
        }

        const float SmallType = .95f;

        /// <summary>Lays the number out: one line that shrinks to fit, and from then on line after line,
        /// scrolling up. Calls back with each visible character, its left end, baseline and size, the value of
        /// a rolling figure (else 9), and how far its column has opened.</summary>
        void EachNine(System.Action<string, float, float, float, float, float> draw)
        {
            float count = NineCount(), digit = cv.Measure("9", 100f, 1), dot = cv.Measure(".", 100f, 1);
            int whole = Mathf.FloorToInt(count), total = 2 + whole + 1; // the newest one is still rolling in
            float coming = count - whole, available = Mix(850f, 1010f, Smooth(endClock / 1.5f));
            float width = (2f + count) * digit + dot + 56f, size = Mathf.Max(SmallType, Mathf.Min(3.38f, available / width));
            // Lines hold as many figures as fit at the final size.
            int cols = Mathf.Max(8, Mathf.FloorToInt((1010f / SmallType - dot) / digit));
            float line = 80f, rows = Mathf.Max(0f, (2f + count) / cols - 1f), left = -Mix(Mathf.Min(available, width * size), (cols * digit + dot) * SmallType, Smooth(rows / .6f)) / 2f;
            float baseline = -179f + 35f * size - Mathf.Max(0f, rows - 4.5f) * line;
            bool single = size > SmallType + .0001f;
            for (int k = 0; k < total; k++)
            {
                int row = single ? 0 : k / cols, col = single ? k : k % cols;
                float y = baseline + row * line, x = left + (col * digit + (row == 0 && k >= 2 ? dot : 0f)) * size;
                if (k == 2 && y > -420f) draw(".", x - dot * size, y, size, 9f, 1f);
                if (y < -420f) continue;
                bool newest = k == total - 1;
                draw("9", x, y, size, k < 2 ? 9f : Rolled(k - 2), newest ? coming : 1f);
                // The sign is pushed along by the newest column.
                if (newest) draw("%", x + (coming * digit + 6f) * size, y - 39f * size, size * .48f, 9f, 1f);
            }
        }

        void RunawayType()
        {
            float u = Unrest();
            // It heats up from dark to bright green, and turns white right before it bursts.
            float heat = u * u;
            bool breath = endClock >= RunawayTime;
            Color top = breath ? Glow(Paper, 1.2f) : Color.Lerp(Hex(0x1c9252), Glow(Green, .9f), heat);
            Color bottom = breath ? Mint : Color.Lerp(Hex(0x0b4728), Hex(0x17a34a), heat);
            Color sign = breath ? Glow(Paper, 1.4f) : Color.Lerp(Hex(0x41c976), Glow(Mint, 1.2f), heat);
            cv.Save();
            Rattle(3f, 15f, .035f);
            int i = 0;
            float digit = cv.Measure("9", 100f, 1);
            EachNine((text, x, y, size, value, open) =>
            {
                i++;
                float loose = 9f * u * u * Mathf.Min(1.4f, size);
                x += Jitter(i * 3.1f) * loose;
                y += Jitter(i * 5.7f) * loose;
                if (value >= 9f && open >= 1f)
                {
                    cv.Text(text, x, y, 100f * size, text == "%" ? sign : top, 1, text == "%" ? sign : bottom);
                    return;
                }
                if (open <= .01f) return;
                // The same mechanical counter as in ProgressType.
                cv.Save();
                cv.Alpha *= open;
                cv.Translate(x, y);
                cv.Scale(size * open, size);
                cv.ClipRect(-1f, -76f, digit + 2f, 80f);
                int current = Mathf.Min(9, Mathf.FloorToInt(value));
                float offset = (value - current) * 80f;
                cv.Text(current.ToString(), 0f, -offset, 100f, top, 1, bottom);
                if (current < 9) cv.Text((current + 1).ToString(), 0f, 80f - offset, 100f, top, 1, bottom);
                cv.Restore();
            });
            cv.Restore();
        }

        // ------------------------------------------------------------------ drawing

        void DrawEnding()
        {
            cv.Save();
            ApplyBeat();
            if (!boomed)
            {
                RunawayType();
                cv.Save();
                cv.Rotate(endPhase * 2f);
                Orbit(2f);
                cv.Restore();
                cv.Save();
                Rattle(7f, 13f, .03f);
                DrawTrack();
                cv.Restore();
            }
            foreach (var b in bits)
            {
                cv.Save();
                cv.Alpha = Clamp(b.life * 2.5f);
                cv.Translate(b.pos.x, b.pos.y, b.pos.z);
                cv.Rotate3D(b.rot.x, b.rot.y, b.rot.z);
                cv.Text(b.text, -28f * b.size, 36f * b.size, 100f * b.size, Glow(Paper, 1.2f), 1, Glow(Green, 1.2f));
                cv.Restore();
            }
            if (boomed)
            {
                Ripple(0f, 0f, (endClock - BoomAt) / .5f, 560f);
                Ripple(0f, 0f, (endClock - BoomAt - .07f) / .55f, 380f);
                FlashLines(0f, 0f, (endClock - BoomAt) / .45f, 620f, Mint);
                Thrown();
            }
            else Panic();
            cv.Restore();
        }

        readonly float[] panicArms = new float[8];

        void SetArms(float elbowX, float elbowY, float handX, float handY, float wave)
        {
            for (int i = 0; i < 2; i++)
            {
                float side = 2 * i - 1;
                panicArms[4 * i] = side * elbowX;
                panicArms[4 * i + 1] = elbowY + wave * side;
                panicArms[4 * i + 2] = side * handX;
                panicArms[4 * i + 3] = handY - wave * side;
            }
        }

        /// <summary>The character looks around, runs to and fro with its hands on its head, and at last cowers.</summary>
        void Panic()
        {
            float t = Mathf.Min(endClock, RunawayTime), still = endClock >= RunawayTime ? 0f : 1f;
            float run = Smooth((t - 1.9f) / .4f) * (1f - Smooth((t - 5.3f) / .3f)), cower = Smooth((t - 5.35f) / .35f);
            // Looking about gets quicker.
            float glance = Mathf.Pow(Mathf.Max(0f, t - .5f), 1.35f) * 1.5f;
            float pace = (t - 1.9f) * 3.1f, x = run * 150f * Sin(pace) * Smooth((t - 1.9f) / .8f);
            int dir = run > .5f ? (Cos(pace) < 0f ? -1 : 1) : Mathf.FloorToInt(glance) % 2 == 0 ? 1 : -1;
            float worry = Smooth((t - 1.3f) / .35f);
            if (worry > 0f) SetArms(Mix(19f, 25f, worry), Mix(-58f, -79f, worry) + 20f * cower, Mix(24f, 8f, worry), Mix(-40f, -93f, worry) + 26f * cower, 1.6f * Sin(time * 31f) * still);
            float tremble = still * Unrest() * 4f;
            float landing = -.18f * Mathf.Exp(-7f * endClock) + .27f * Rebound(endClock / .64f);
            cv.Save();
            cv.Translate(0f, 0f, -22f);
            Ripple(0f, 128f, endClock, 184f);
            Ripple(0f, 128f, Clamp((endClock - .12f) * 1.35f), 110f);
            cv.Ellipse(x, PanicY, 42f, 7f, HexA(0x000a05, .75f));
            Pictogram(x + Jitter(21f) * tremble, PanicY, PanicTall, new Pose
            {
                dir = dir, outline = 4f + 12f * Smooth((t - 4f) / 1f), run = run, phase = t * 17f, lean = 5f * run + 2f * Sin(glance * Mathf.PI), crouch = 5f * worry + 19f * cower,
                stance = 5f * cower, arms = worry > 0f ? panicArms : null,
            }, landing + .05f * Sin(time * 9f) * still * worry);
            // Drops of sweat.
            if (worry > 0f && still > 0f)
                for (int i = 0; i < 6; i++)
                {
                    float p = Mathf.Repeat(time * 1.9f + i * .37f, 1f), side = i % 2 == 0 ? -1f : 1f, a = .5f + i * .16f;
                    float r = 24f + 34f * p, hx = x + dir * 6f, hy = PanicY - PanicTall * (.9f - .22f * cower);
                    float dx = side * Cos(a), dy = -Sin(a);
                    cv.Line(hx + dx * r, hy + dy * r + 26f * p * p, hx + dx * (r + 9f), hy + dy * (r + 9f) + 26f * p * p, HexA(0xa1ffc0, worry * Sin(Mathf.PI * p)), 3f);
                }
            cv.Restore();
        }

        /// <summary>Hurled at the camera until it is flat against it: nothing but white.</summary>
        void Thrown()
        {
            float t = endClock - BoomAt, k = Clamp(t / ThrownTime);
            // It grows like something that really comes closer, in one go until its body covers the view.
            float size = PanicTall / (1f - .978f * Mathf.Pow(k, .85f));
            float turn = Mix(0f, 2f * Tau - .16f, 1f - Sq(1f - k));
            float middle = Mix(.5f, .58f, Smooth((k - .5f) * 2f));
            float y = Mix(PanicY - PanicTall / 2f, 0f, Smooth(k)) - 150f * Sin(Mathf.PI * k) * (1f - k);
            // Limbs fly about, and end up spread wide.
            float on = Smooth((k - .6f) / .3f), flail = 16f * Sin(t * 34f) * (1f - on);
            SetArms(Mix(24f, 27f, on), Mix(-70f, -78f, on), Mix(36f, 47f, on), Mix(-84f, -99f, on), flail);
            const float depth = 900f;
            float away = 310f / Mathf.Tan(fieldOfView * .5f * Mathf.Deg2Rad);
            cv.Save();
            // In front of everything that flies about, at the same size on the screen.
            float lift = depth * Smooth(k * 3f), shrink = (away - lift) / away;
            cv.Translate(0f, 0f, -lift);
            cv.Scale(shrink, shrink);
            cv.Translate(0f, y);
            cv.Rotate(turn);
            Pictogram(0f, size * middle, size, new Pose { arms = panicArms, stance = Mix(8f + 8f * Sin(t * 27f), 20f, on), crouch = 2f, outline = 4f * (1f - on) },
                .25f * (1f - k));
            cv.Restore();
        }
    }
}
