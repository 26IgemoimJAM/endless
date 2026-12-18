using UnityEngine;

namespace Endless.Game
{
    public partial class EndlessGame
    {
        static float GaugeX(float p) => -395f + 711f * p;

        /// <summary>Keep the seesawing bar level while the character tows the liquid to the end.</summary>
        class BalanceGame : Mini
        {
            float angle, velocity, liquid = .08f, spill;
            bool pulling;
            public BalanceGame(EndlessGame game) : base(game) { }
            public override float Tilt => angle;

            public override void Update(float dt)
            {
                pulling = g.held.Contains(KeyCode.Space) || g.IsDown(KeyCode.W, KeyCode.UpArrow) || g.contact != null;
                float steer = g.contact != null ? Clamp(g.contact.x / 260f, -1f, 1f) : g.Horizontal();
                float wave = Sin(g.elapsed * 1.95f) * .58f + (liquid - .5f) * .42f;
                velocity += (angle * 2.05f + wave * .52f + (pulling ? .16f : 0f) + steer * 2.55f) * dt;
                velocity *= Mathf.Pow(.22f, dt);
                angle += velocity * dt;
                spill = Mathf.Max(0f, spill - dt);
                if (Mathf.Abs(angle) > .38f)
                {
                    velocity = -Mathf.Sign(angle) * .5f;
                    angle = Mathf.Sign(angle) * .14f;
                    liquid = Mathf.Max(.05f, liquid - .2f);
                    spill = .42f;
                }
                else if (pulling) liquid = Clamp(liquid + dt * .145f * Clamp(1f - Mathf.Abs(angle) / .38f, .35f, 1f));
                g.fx.fill = .9f * liquid;
                if (liquid >= 1f) g.Finish();
            }

            public override void Draw()
            {
                float time = g.time;
                var color = spill > 0f || Mathf.Abs(angle) > .27f ? Coral : Mint;
                cv.Dashed(-420f, 0f, 420f, 0f, Hex(0x28844c), 2f, 6f, 8f);
                cv.Triangle(new Vector2(0f, 42f), new Vector2(-39f, 98f), new Vector2(39f, 98f), color);
                for (int k = 0; k < 3; k++) cv.Line(-15f + k * 6f, 90f - 7f * k, 15f - k * 6f, 90f - 7f * k, Black, 3f);
                cv.Save();
                cv.Rotate(angle * g.fx.detail);
                float edge = GaugeX(liquid);
                cv.Line(edge, -42f, edge, 42f, Black, 4f);
                cv.Rect(edge - 4f, -40f, 8f, 80f, 3f, color);
                float correction = Clamp(angle * 2.6f + velocity * .32f, -1f, 1f);
                float swing = 21f * correction + 4f * Sin(time * 7f);
                g.Hero(edge, -44f, 76f, new Pose
                {
                    color = spill > 0f ? Coral : Paper, run = pulling ? .86f : 0f, phase = edge * .11f,
                    lean = -15f * correction, crouch = 4f + 5f * Mathf.Abs(correction),
                    stretch = .35f * Rebound(1f - spill / .42f) - .08f * Mathf.Abs(correction),
                    arms = new[] { -26f, -64f + swing * .55f, -48f, -63f + swing, 26f, -64f - swing * .55f, 48f, -63f - swing },
                });
                if (pulling) g.Streaks(edge - 24f, -63f, 62f, 31f, Green, time * 2.7f);
                if (edge < 238f) g.Chevrons(edge + 24f, 0f, 0f, 9f, Green);
                g.FlashLines(edge, -42f, 1f - spill / .42f, 76f, Coral);
                cv.Restore();
                cv.Line(-192f, -212f, 192f, -212f, Hex(0x226b41), 4f);
                for (int i = -12; i <= 12; i++) cv.Line(i * 16f, -204f, i * 16f, -204f + (i % 3 != 0 ? 5f : 11f), Hex(0x2a774b), 2f);
                for (int i = -1; i <= 1; i += 2)
                {
                    cv.Line(i * 192f, -226f, i * 192f, -198f, Coral, 4f);
                    g.ArrowIcon(i < 0 ? 0 : 3, i * 242f, -212f, 16f, Mint);
                }
                cv.Rect(-34f, -221f, 68f, 18f, 5f, Hex(0x198749));
                float indicator = angle / .38f * 192f;
                cv.Rect(indicator - 4f, -235f, 8f, 44f, 3f, color);
                g.Brackets(indicator, -212f, 27f, 48f, color, 6f);
            }
        }
    }
}
