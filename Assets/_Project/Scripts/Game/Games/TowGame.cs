using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        /// <summary>Pull the gauge to the right while dodging saws, boxes and lasers.</summary>
        class TowGame : Mini
        {
            class Hazard { public float x, y, v; public bool saw; }
            class Laser { public float y, warn; }
            readonly List<Hazard> hazards = new List<Hazard>();
            readonly List<Laser> lasers = new List<Laser>();
            float p = .08f, y, invincible, next = .85f, laserTime = 2.6f;
            public TowGame(EndlessGame game) : base(game) { }

            float PlayerX => GaugeX(p) + 36f;
            bool Pulling => g.contact != null || g.held.Contains(KeyCode.Space) || g.IsDown(KeyCode.D, KeyCode.RightArrow);

            void Hit()
            {
                if (invincible > 0f) return;
                g.Burst(PlayerX, y, 16);
                invincible = 1.15f;
                p = Mathf.Max(.05f, p - .1f);
            }

            public override void Update(float dt)
            {
                float dy = g.contact != null ? (g.contact.y - y) * Mathf.Min(1f, dt * 12f) : g.Vertical() * 276f * dt;
                y = Clamp(y + dy, -116f, 116f);
                if (Pulling) p = Clamp(p + dt * .095f);
                invincible = Mathf.Max(0f, invincible - dt);
                next -= dt;
                laserTime -= dt;
                if (next <= 0f)
                {
                    next = .72f + Random.value * .55f;
                    hazards.Add(new Hazard { x = 462f, y = Random.value * 224f - 112f, saw = Random.value < .5f, v = 240f + Random.value * 130f });
                }
                if (laserTime <= 0f)
                {
                    laserTime = 2.9f + Random.value * 1.1f;
                    lasers.Add(new Laser { y = Random.value * 212f - 106f, warn = .95f });
                }
                foreach (var h in hazards)
                {
                    h.x -= dt * h.v;
                    if (Mathf.Abs(h.x - PlayerX) < (h.saw ? 30f : 38f) && Mathf.Abs(h.y - y) < 32f) Hit();
                }
                foreach (var l in lasers)
                {
                    l.warn -= dt;
                    if (l.warn <= 0f && l.warn > -.32f && Mathf.Abs(l.y - y) < 20f) Hit();
                }
                hazards.RemoveAll(h => h.x <= -449f);
                lasers.RemoveAll(l => l.warn <= -.32f);
                g.fx.fill = p * .9f;
                if (p >= 1f) g.Finish();
            }

            public override void Draw()
            {
                float time = g.time, edge = GaugeX(p), px = PlayerX;
                cv.Rect(-412f, -152f, 824f, 304f, 26f, Black);
                cv.StrokeRect(-412f, -152f, 824f, 304f, 26f, Green, 3f);
                cv.Rect(-405f, -145f, edge + 405f, 290f, 21f, 0f, 0f, 21f, Hex(0x0a4324));
                cv.Rect(edge - 6f, -145f, 6f, 290f, 3f, Green);
                cv.Dashed(316f, -145f, 316f, 145f, Mint, 2f, 5f, 8f);
                cv.Save();
                cv.ClipRect(-410f, -150f, 820f, 300f, 24f);
                for (int i = 0; i < 20; i++)
                {
                    float x = 414f - (time * (68f + i % 4 * 38f) + i * 137f) % 890f, yy = -138f + i * 73 % 277;
                    cv.Line(x, yy, x + 12f + i % 5 * 7f, yy, Hex(x < edge ? 0x11603b : 0x0b301b), i % 3 != 0 ? 1.5f : 3f);
                }
                foreach (var h in hazards)
                {
                    for (int k = -1; k < 2; k++) cv.Line(h.x + 27f, h.y + 8f * k, h.x + 52f + 15f * Cos(time * 9f + k), h.y + 8f * k, Hex(0x81342d), 2f);
                    cv.Save();
                    cv.Translate(h.x, h.y, -8f);
                    if (h.saw)
                    {
                        cv.Rotate(time * 5f);
                        for (int j = 0; j < 10; j++)
                        {
                            cv.Rotate(Tau / 10f);
                            cv.Slab(-3f, -23f, 8f, 14f, 1f, 6f, Coral, Hex(0x742f2a));
                        }
                        cv.Arc(0f, 0f, 12f, 9f, Coral);
                        cv.Line(-4f, 0f, 4f, 0f, Coral, 3f);
                    }
                    else
                    {
                        cv.Slab(-25f, -16f, 50f, 32f, 4f, 8f, Coral, Hex(0x742f2a));
                        cv.Line(-7f, -7f, 7f, 7f, Black, 4f);
                        cv.Line(-7f, 7f, 7f, -7f, Black, 4f);
                    }
                    cv.Restore();
                }
                foreach (var l in lasers)
                {
                    if (l.warn > 0f)
                    {
                        cv.Rect(-410f, l.y - 11f, 820f, 22f, 0f, HexA(0xff806c, .1f));
                        cv.Dashed(-410f, l.y, 410f, l.y, Coral, 2f, 10f, 9f);
                        cv.Line(410f - 820f * (1f - l.warn / .95f), l.y - 7f, 410f, l.y - 7f, Coral, 2f);
                    }
                    else
                    {
                        cv.Save();
                        cv.Translate(0f, 0f, -9f);
                        cv.Line(-410f, l.y, 410f, l.y, Glow(Coral, 1.6f), 14f);
                        cv.Line(-410f, l.y, 410f, l.y, Color.white, 4f);
                        cv.Restore();
                    }
                }
                cv.Restore();
                bool pulling = Pulling;
                cv.Line(edge, y, px - 9f, y, Green, 4f);
                if (invincible > 0f) g.Brackets(px, y, 48f, 58f + 4f * Sin(time * 20f), Coral, 7f);
                if (pulling) g.Streaks(edge - 4f, y, 68f, 30f, Mint, time * 3f);
                g.Hero(px, y + 26f, 52f, new Pose
                {
                    color = invincible > .85f ? Coral : Paper, outline = 5f, lean = pulling ? 9f : 2f,
                    run = pulling ? 1f : 0f, phase = px * .16f, stretch = .38f * Rebound((1.15f - invincible) * 2f),
                    arms = new[] { -9f, -55f, -23f, -50f, 26f, -52f, 40f, -57f - 13f * Sin(px * .16f) },
                });
            }
        }
    }
}
