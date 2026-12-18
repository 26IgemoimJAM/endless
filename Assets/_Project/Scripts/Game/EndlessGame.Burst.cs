using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    // Hand-off from the intro: the flat 2D bar on the monitor bursts into the 3D bar.
    public partial class EndlessGame
    {
        // While match > 0 the bar is drawn over the intro's 2D bar (same screen rect).
        float match, matchSX = 1f, matchSY = 1f, matchX, matchY;
        float popZ, extrude = 1f;

        struct Shard { public Vector3 pos, vel, rot, spin; public Vector2 size; public float life, maxLife; }
        readonly List<Shard> shards = new List<Shard>();

        /// <summary>
        /// Take over from the intro. <paramref name="barPx"/> is the 2D bar's frame in screen pixels
        /// (origin bottom-left), <paramref name="progress"/> its fill (0..1).
        /// </summary>
        public void BeginFromIntro(Rect barPx, float progress)
        {
            SetActiveView(true);
            Measure();
            tw.KillAll();
            fx = new Fx { fill = progress };
            stage = round = beat = 0;
            nextBeat = elapsed = limit = time = 0f;
            bpm = 96f;
            rate = 1f;
            drag = null;
            sparks.Clear();
            shards.Clear();
            destination = 1;
            State("burst");

            matchSX = barPx.width / scale / 642f;
            matchSY = barPx.height / scale / 48f;
            matchX = (barPx.center.x - w / 2f) / scale;
            matchY = -(barPx.center.y - h / 2f) / scale;
            match = 1f;
            crtX = crtY = 1f;
            extrude = 0f;
            popZ = 0f;
            cameraBlend = 0f;
            UpdateCamera(0f);

            Shatter(.9f, progress);
            if (HasBgm && !music.isPlaying) StartMusic(bgmFirstBeat); // not cued by the intro
            synth.Note(1850f, .11f, .17f, 66f, 0f, Wave.Triangle);
            synth.Note(175f, .19f, .14f, 38f);
            synth.Note(62f, .7f, .22f, 31f);
            synth.Note(660f, .5f, .05f, 1980f, .04f, Wave.Triangle);

            // The broken-off tail snaps back to 90 % like the rope's recoil.
            tw.To(fx, () => fx.fill, v => fx.fill = v, .85f, .09f, Ease.Power3Out);
            tw.To(fx, () => fx.fill, v => fx.fill = v, .9f, .6f, Ease.ElasticOut(1f, .5f), .09f);

            tw.FromTo(popTag, v => flashImage.color = new Color(.85f, 1f, .9f, v), .7f, 0f, .45f, Ease.Power2Out);
            tw.Run(popTag, .13f, Ease.Power3Out, k => popZ = k);
            tw.To(popTag, () => popZ, v => popZ = v, 0f, 1.15f, Ease.ElasticOut(1f, .42f), .13f);
            tw.FromTo(popTag, v => extrude = v, 0f, 1f, .45f, Ease.BackOut);
            tw.To(popTag, () => match, v => match = v, 0f, .95f, Ease.ElasticOut(1f, .55f), .04f);
            tw.To(popTag, () => cameraBlend, v => cameraBlend = v, 1f, 1.5f, Ease.Power2InOut, .1f);
            tw.FromTo(popTag, v => shake = v, 1f, 0f, .6f, Ease.Power2Out);
            tw.FromTo(popTag, v => chroma.intensity.value = v, 1f, .08f, .9f, Ease.Power2Out);
            tw.FromTo(popTag, v => lens.intensity.value = v, -.45f, 0f, .7f, Ease.ElasticOut(1f, .4f));
            tw.Call(popTag, 1.35f, Enter);
        }

        void ApplyIntroPop()
        {
            if (match > 0f)
            {
                cv.Translate(matchX * match, matchY * match);
                cv.Scale(Mathf.LerpUnclamped(1f, matchSX, match), Mathf.LerpUnclamped(1f, matchSY, match));
            }
            if (popZ != 0f)
            {
                cv.Translate(0f, 0f, -620f * popZ);
                cv.Rotate3D(38f * popZ, 16f * popZ, -10f * popZ);
            }
        }

        /// <summary>Break the fill between <paramref name="from"/> and <paramref name="to"/> into flying 3D shards.</summary>
        void Shatter(float from, float to)
        {
            // Closed bar geometry (open = 0): length 642, height 48, inset 7.
            const float inside = 628f, x0 = -314f;
            float a = x0 + inside * from, b = x0 + inside * to;
            const int cols = 7, rows = 3;
            float cw = (b - a) / cols, ch = 34f / rows;
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    float x = a + cw * (i + .5f), y = -17f + ch * (j + .5f);
                    var pos = new Vector3(matchX + x * matchSX, matchY + y * matchSY, -8f);
                    float life = .9f + Random.value * .7f;
                    shards.Add(new Shard
                    {
                        pos = pos,
                        vel = new Vector3(120f + Random.value * 560f + i * 40f, -520f + Random.value * 620f, -500f - Random.value * 1200f),
                        rot = Vector3.zero,
                        spin = new Vector3(Random.Range(-900f, 900f), Random.Range(-900f, 900f), Random.Range(-600f, 600f)),
                        size = new Vector2(cw * matchSX * (.9f + Random.value * .7f), ch * matchSY * (.9f + Random.value * .7f)),
                        life = life,
                        maxLife = life,
                    });
                }
            float edge = matchX + b * matchSX;
            Burst(edge, matchY, 90);
        }

        void UpdateShards(float dt)
        {
            for (int i = shards.Count - 1; i >= 0; i--)
            {
                var s = shards[i];
                s.life -= dt;
                if (s.life <= 0f) { shards.RemoveAt(i); continue; }
                s.vel.y += 900f * dt;
                s.vel *= 1f - .6f * dt;
                s.pos += s.vel * dt;
                s.rot += s.spin * dt;
                shards[i] = s;
            }
        }

        void DrawShards()
        {
            foreach (var s in shards)
            {
                cv.Save();
                cv.Alpha = Clamp(s.life / s.maxLife * 2f);
                cv.Translate(s.pos.x, s.pos.y, s.pos.z);
                cv.Rotate3D(s.rot.x, s.rot.y, s.rot.z);
                Block(-s.size.x / 2f, -s.size.y / 2f, s.size.x, s.size.y, 1.5f, 10f, Glow(Green, 1.4f), Side);
                cv.Restore();
            }
        }
    }
}
