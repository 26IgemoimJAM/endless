using System;
using UnityEngine;

namespace Endless.Game
{
    // The move from one game to the next, timed in beats: fold 0..1, fly 1..2, unfold 2..3 and
    // land by 4 (game.js and transition.js). Turns into and out of 3D games take extra beats.
    public partial class EndlessGame
    {
        const float LandAt = 3.24f;
        // Where DrawTrack leaves the standing bar: cap, green edge and half its width.
        const float StandTop = -240f, StandFront = 145f, StandHalf = 42f;
        // Where DrawTrack draws the flat bar at 90%: cap, green edge and half its height.
        const float FlatCap = 400f, FlatEdge = 316f, FlatHalf = 42f;

        class Bridge
        {
            public Stage from2, to;
            public double start, pressed;
            public int firstStep, completed;
            public float at, remaining;
            public Vector3 from; // take-off: centre x, y and height
            public float[] phrase;
            // The plan.
            public string enterStyle, exitStyle;
            public float enterAt, exitBeats, enterBeats, until, total;
            /// <summary>The bar turns upright and the course takes over from exactly that bar.</summary>
            public bool stands;
            /// <summary>We go into the empty end of the flat bar, and the course draws the bar around it.</summary>
            public bool dives;
            /// <summary>When the character leaps off (see Transition), and when it lands.</summary>
            public float leapAt = .32f;
            public float Land => dives ? enterAt : LandAt;
            public Mini course;
            // Values the tweens start from.
            public float fill0, detail0, hammer0;

            /// <summary>Bridge time for the leap, which holds still until the character is free to go.</summary>
            public float LeapTime(float t)
            {
                if (leapAt <= .32f || t >= 2f) return t;
                return t < leapAt ? .32f * Clamp((t - leapAt + .1f) / .1f) : .32f + 1.68f * (t - leapAt) / (2f - leapAt);
            }

            /// <summary>Maps a clock in beats to bridge time, stretching only the turns.</summary>
            public float TimeAt(float clock)
            {
                float span = until - 2f;
                if (clock < 1f + exitBeats) return clock / (1f + exitBeats);
                float p = clock - 2f - exitBeats;
                if (p < 0f) return clock - exitBeats;
                return p < span + enterBeats ? 2f + p * span / (span + enterBeats) : clock - exitBeats - enterBeats;
            }
        }
        Bridge bridge;

        void Finish()
        {
            State("change");
            drag = null;
            ClearControls();
            round++;
            destination = stages[NextStage(stage.id)];
            int first = Mathf.Max(musicStep, (int)Math.Ceiling(beats * 2.0));
            var b = bridge = new Bridge
            {
                from2 = stage, to = destination, firstStep = first, start = first * .5, pressed = beats, completed = round,
                from = heroSpot ?? new Vector3(316f, 0f, 70f), fill0 = fx.fill, detail0 = fx.detail, hammer0 = fx.hammerTurn,
            };
            // The plan creates the next course, so the leap can preview it without playing it.
            b.until = 3f;
            if (stage.is3D)
            {
                b.exitStyle = stage.transition.exit;
                b.exitBeats = stage.transition.exitBeats;
                b.leapAt = stage.transition.leapAt;
            }
            if (destination.is3D)
            {
                var into = destination.transition;
                b.enterStyle = stage == destination && into.again != null ? into.again : into.enter;
                b.stands = b.enterStyle == "stand";
                b.dives = b.enterStyle == "dive";
                b.enterAt = b.stands ? 2.54f : b.dives ? 2.59f : 2.35f;
                b.enterBeats = b.stands || b.dives ? into.enterBeats : 0f;
                b.until = into.enterUntil;
                b.course = destination.create();
                b.course.Enter(b.enterStyle);
            }
            b.total = 4f + b.exitBeats + b.enterBeats;
            b.phrase = PhraseFor(Mathf.RoundToInt(b.total));
            synth.Note(440f, .18f, .06f, 660f);
            if (stage.id == "pull")
            {
                Burst(Edge(), 0f, 22);
                synth.Note(1850f, .11f, .17f, 66f, 0f, Wave.Triangle);
                synth.Note(175f, .19f, .14f, 38f);
            }
        }

        static readonly Func<float, float> recoil = Ease.ElasticOut(1f, .5f);

        /// <summary>The bar's values at bridge time t, like a paused timeline that is scrubbed.</summary>
        void ScrubBridge(Bridge b, float t)
        {
            if (b.from2.id == "pull")
                fx.fill = t < .14f ? Mix(b.fill0, .85f, Ease.Power3Out(Clamp(t / .14f))) : Mix(.85f, .9f, recoil(Clamp((t - .14f) / .72f)));
            else fx.fill = Mix(b.fill0, .9f, Ease.Power2InOut(Clamp((t - .12f) / .76f)));
            if (b.from2.id == "hammer") fx.hammerTurn = Mix(b.hammer0, 1f, Ease.Power2InOut(Clamp((t - .18f) / .82f)));
            float foldAt = b.from2.foldAt;
            fx.detail = Mix(b.detail0, 0f, Ease.Power2In(Clamp((t - foldAt) / (1f - foldAt))));
            fx.dive = (b.stands ? .3f : 1f) * Ease.Power2InOut(Clamp((t - 1f) / (b.stands ? 1f : 2f)));
        }

        void AdvanceBridge()
        {
            var b = bridge;
            float clock = Clamp((float)(beats - b.start), 0f, b.total);
            b.remaining = (b.total - clock) * 60f / BeatBpm;
            b.at = b.TimeAt(clock);
            if (b.to.id == EndingId && b.at >= 2f)
            {
                ScrubBridge(b, 2f);
                StartEnding();
                return;
            }
            if (mode == "change")
            {
                if (stage.id == "pull") fx.separation = Clamp((float)((beats - b.pressed) / (b.start + 1.0 - b.pressed)));
                ScrubBridge(b, b.at);
                if (b.at >= 3f) Prepare(destination, b.course);
            }
            if (b.at >= 3f) fx.detail = 1f - Mathf.Pow(Mathf.Max(0f, 4f - b.at), 3f);
            if (clock >= b.total)
            {
                bridge = null;
                fx.detail = 1f;
                PlayStage();
            }
        }

        /// <summary>0 looks at the 3D bar from the side, 1 looks straight at the picture plane (3D games).</summary>
        float FlatView()
        {
            if (destination != null && destination.id == EndingId) return 1f;
            if (bridge != null)
                return Mathf.Lerp(bridge.from2.is3D ? 1f : 0f, bridge.to.is3D ? 1f : 0f, Smooth(bridge.at - 1f));
            if (stage == null || !stage.is3D) return 0f;
            return mode == "retry" ? fx.detail : 1f;
        }

        // ------------------------------------------------------------------ 3D views

        /// <summary>What a 3D course should show.</summary>
        struct CourseView
        {
            /// <summary>'enter', 'play' or 'exit'.</summary>
            public string phase;
            /// <summary>0 is the bar and 1 the open course: linear in time, and eased.</summary>
            public float progress, open;
            /// <summary>False while playing or opening from the menu.</summary>
            public bool bridged;
            /// <summary>Opacity of the character.</summary>
            public float hero;
            /// <summary>Seconds left before play starts.</summary>
            public float lead;

            public static CourseView Make(string phase, float progress, float t) => new CourseView
            {
                phase = phase, progress = progress, open = Smooth(progress), hero = Smooth((t - LandAt) / .16f),
            };
            /// <summary>Playing, or opening from the menu while detail runs 0..1.</summary>
            public static CourseView Stage(float detail) => Make(detail < 1f ? "enter" : "play", Clamp(4f * detail / LandAt), 4f * detail);
        }

        /// <summary>The course visible at this point of the bridge, or null while only the bar is.</summary>
        Mini BridgeCourse(out CourseView view, out bool solid, out Stage owner)
        {
            var b = bridge;
            float t = b.at;
            view = default;
            solid = false;
            owner = null;
            if (b.exitStyle != null && mode == "change" && t < 1f)
            {
                solid = b.exitStyle == "lie"; // turns and lies down as the bar, instead of fading
                view = CourseView.Make("exit", solid ? 1f - t : Clamp((1f - t) / .68f), b.LeapTime(t) < .32f ? 4f : 0f);
                view.bridged = true;
                owner = b.from2;
                return mini;
            }
            if (b.course == null || t < b.enterAt) return null;
            solid = b.stands || b.dives;
            view = CourseView.Make("enter", Clamp((t - b.enterAt) / (LandAt - b.enterAt)), t);
            view.bridged = true;
            view.lead = b.remaining;
            owner = b.to;
            return b.course;
        }

        // ------------------------------------------------------------------ the leap

        // Both halves of the leap use the same four-beat clock as the bar.
        Vector2 FlightPoint(float t)
        {
            float a = Clamp((t - .32f) / 1.68f), b = Clamp(t - 2f);
            if (t < 2f) return new Vector2(bridge.from.x * (1f - a), bridge.from.y * (1f - a) + 128f * a - 480f * a * (1f - a));
            var d = destination.anchor();
            return new Vector2(d.x * b, 128f * (1f - b) + d.y * b - 380f * b * (1f - b));
        }

        void DrawBridge()
        {
            float t = bridge.LeapTime(bridge.at), landAt = bridge.Land, over = bridge.dives ? landAt : 3.4f;
            if (t < .32f || t >= over) return;
            // Land when the course reaches full depth, just before it takes over.
            float FlightTime(float u) => bridge.course != null && u > 2f ? 2f + (u - 2f) / (landAt - 2f) : u;
            var p = FlightPoint(FlightTime(t));
            var land = destination.anchor();
            float tail = Mathf.Min(.43f, t - .32f, over - t), hit = Clamp(t - 2f);
            cv.Save();
            cv.Translate(0f, 0f, -22f);
            Ripple(0f, 128f, hit, 184f);
            Ripple(0f, 128f, Clamp((hit - .12f) * 1.35f), 110f);
            FlashLines(p.x, p.y, Clamp((FlightTime(t) - 3f) * 2.8f), 92f, Mint);
            for (int i = 4; i >= 0; i--)
            {
                if (i > 0 && tail < .05f) continue;
                float u = FlightTime(t - tail * i / 4f);
                var q = FlightPoint(u);
                float dir = u < 2f ? -bridge.from.x : land.x;
                float size = Mix(Mix(bridge.from.z, 134f, EaseOut((u - .32f) / 1.68f)), land.z, Sq(Clamp(u - 2f)));
                cv.Alpha = (bridge.dives ? 1f : Clamp((3.4f - t) / .16f)) * (i > 0 ? .2f / i : 1f);
                float leap = Sin(Mathf.PI * Clamp((u - .32f) / 1.68f)) + Sin(Mathf.PI * Clamp(u - 2f));
                // Keep the stride open in the air, even at the widest part of the squash.
                Pictogram(q.x, q.y + size * .5f, size, new Pose
                {
                    dir = dir < 0f ? -1 : 1, run = 1f, phase = .64f * Sin((u - 2f) * 5.5f), jump = leap,
                    color = i > 0 ? Green : Paper, outline = i > 0 ? 0f : 4f,
                }, BridgeStretch(u));
            }
            cv.Restore();
        }

        // ------------------------------------------------------------------ zoom effects

        /// <summary>Speed lines. Fixed phase offsets keep them continuous across frames and pauses.</summary>
        void ZoomTrails(float x, float reach, float phase, float power)
        {
            cv.Save();
            cv.Translate(x, 0f);
            float alpha = cv.Alpha * power;
            for (int i = 0; i < 56; i++)
            {
                float angle = i * 2.39996f, dx = Cos(angle), dy = Sin(angle);
                float t = (phase * 1.65f + i * .75488f) % 1f;
                float r = 76f + reach * .58f * t * t;
                float tail = r - (18f + 108f * t * t) * (i % 3 == 0 ? 1f : .48f);
                cv.Alpha = alpha * 4f * t * (1f - t) * (i % 3 == 0 ? .52f : .28f);
                cv.Line(dx * tail, dy * tail, dx * r, dy * r, i % 3 == 0 ? Mint : Green, 1f + t * 2f);
            }
            cv.Restore();
        }

        void Orbit(float t)
        {
            float strength = Sin(Mathf.PI * Clamp((t - 1f) / 2f));
            if (strength <= 0f) return;
            float radius = 74f + 115f * strength;
            cv.Save();
            cv.Alpha *= strength;
            cv.Rotate((t - 2f) * 1.9f);
            for (int i = 0; i < 3; i++)
                cv.Arc(0f, 0f, radius + i * 15f, i == 1 ? 3f : 1f, i == 1 ? Green : HexA(0x62cb99, .5f), i * 2.1f, i * 2.1f + 1.68f * strength);
            for (int i = 0; i < 48; i++)
            {
                cv.Rotate(Tau / 48f);
                float r = radius + 46f;
                if (i % 6 == 0) cv.Line(r, 0f, r + 18f * strength, 0f, Mint, 2f);
                else cv.Circle(r, 0f, 1.5f, HexA(0x86ffb9, .67f), 8);
            }
            cv.Restore();
        }

        // The bar shows the magnified last slice; the type shows total progress: 99 -> 99.5 -> 99.8 ->
        // 99.9 -> 99.95 ... Decimal places are built as glyphs, so a long run never rounds up to 100%.
        static readonly int[] progressDigits = { 0, 5, 8, 9 };

        /// <param name="n">Stages completed, from 1.</param>
        void ProgressType(float t, int n)
        {
            float enter = 1f - Mathf.Pow(1f - Clamp(t / .65f), 3f);
            float leave = Sq(Clamp((t - 2.85f) / .75f));
            if (enter <= 0f || leave >= 1f) return;
            float spin = Smooth((t - .75f) / 1.25f);
            int phase = (n - 1) % 3, places = (n - 1) / 3 + 1;
            int from = progressDigits[phase], to = progressDigits[phase + 1];
            float value = from + (to - from) * spin;
            string prefix = places <= 6 ? "99." + new string('9', places - 1) : "99.999\u202699";
            bool addDigit = phase == 0, addPoint = addDigit && places == 1;
            float reveal = addDigit ? 1f - Mathf.Pow(1f - Clamp((t - .6f) / .65f), 3f) : 1f;
            float flash = 1f - Clamp(Mathf.Abs(t - 2f) / .38f);

            float digit = cv.Measure("9", 100f, 1), slot = cv.Measure(prefix, 100f, 1);
            float fixedWidth = addPoint ? cv.Measure("99", 100f, 1) : slot;
            float width = fixedWidth + (slot + digit - fixedWidth) * reveal + 56f;
            // Slide into the clear space beside a vertical board, staying upright.
            float vertical = Mix(fx.vertical, destination.upright ? 1f : 0f, fx.dive);
            float side = vertical * vertical * vertical;
            float boardEdge = 115f * unit / scale;
            float available = 850f + (465f - boardEdge - 850f) * side;
            float size = Mathf.Min(3.38f, available / width);
            float focus = Sq(Sin(Mathf.PI * Clamp((t - 1f) / 2f)));
            cv.Save();
            cv.Translate(side * (boardEdge + 465f) / 2f, -132f + 96f * (1f - enter) - 85f * leave - 47f * focus);
            cv.Scale(size, size);
            cv.Translate(-width / 2f, 35f);
            cv.Alpha *= enter * (1f - leave);
            Color top = Hex(0x1c9252), bottom = Hex(0x0b4728);
            void Glyph(string text, float x, float y) => cv.Text(text, x, y, 100f, top, 1, bottom);
            Glyph(addPoint ? "99" : prefix, 0f, 0f);
            cv.Save();
            cv.Alpha *= reveal;
            cv.Translate(fixedWidth, 0f);
            cv.Scale(Mathf.Max(reveal, .001f), 1f);
            cv.Translate(-fixedWidth, 0f);
            if (addPoint) Glyph(".", fixedWidth, 0f);
            // Only the changing column rolls upward, like a mechanical counter.
            cv.ClipRect(slot - 1f, -76f, digit + 2f, 80f);
            int current = Mathf.FloorToInt(value);
            float offset = (value - current) * 80f;
            Glyph(current.ToString(), slot, -offset);
            if (current < to) Glyph((current + 1).ToString(), slot, 80f - offset);
            if (flash > 0f && current >= to - 1)
            {
                cv.Alpha *= flash;
                cv.Text(to.ToString(), slot, current == to ? -offset : 80f - offset, 100f, Green, 1);
            }
            cv.Restore();
            cv.Translate(width - 50f, -39f);
            cv.Scale(.48f, .48f);
            cv.Text("%", 0f, 0f, 100f, Hex(0x41c976), 1);
            cv.Restore();
        }
    }
}
