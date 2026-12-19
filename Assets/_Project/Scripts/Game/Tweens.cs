using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Game
{
    /// <summary>GSAP-style easing curves (power1 = quad, power2 = cubic, power3 = quart).</summary>
    public static class Ease
    {
        public static readonly Func<float, float> None = t => t;
        public static readonly Func<float, float> Power1InOut = t => t < .5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
        public static readonly Func<float, float> Power2In = t => t * t * t;
        public static readonly Func<float, float> Power2Out = t => 1f - Mathf.Pow(1f - t, 3f);
        public static readonly Func<float, float> Power2InOut = t => t < .5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        public static readonly Func<float, float> Power3Out = t => 1f - Mathf.Pow(1f - t, 4f);
        public static readonly Func<float, float> BackOut = t => { const float c1 = 1.70158f, c3 = c1 + 1f; return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); };

        /// <summary>GSAP elastic.out(amplitude, period).</summary>
        public static Func<float, float> ElasticOut(float amplitude = 1f, float period = .3f)
        {
            float p1 = Mathf.Max(1f, amplitude);
            float p2 = period / Mathf.Min(1f, amplitude);
            float p3 = p2 / (2f * Mathf.PI) * Mathf.Asin(1f / p1);
            float w = 2f * Mathf.PI / p2;
            return t => t >= 1f ? 1f : p1 * Mathf.Pow(2f, -10f * t) * Mathf.Sin((t - p3) * w) + 1f;
        }
    }

    /// <summary>
    /// Minimal tween runner driven from the owner's Update. Tweens are grouped by a tag object
    /// so a whole group can be killed, like gsap.killTweensOf.
    /// </summary>
    public class Tweens
    {
        class Item
        {
            public object tag;
            public float delay, duration, time;
            public Func<float, float> ease;
            public Action begin;
            public Action<float> update;
            public Action done;
            public bool started;
        }

        readonly List<Item> items = new List<Item>();
        readonly List<Item> running = new List<Item>();

        public void Run(object tag, float duration, Func<float, float> ease, Action<float> update,
            Action done = null, float delay = 0f, Action begin = null)
        {
            items.Add(new Item { tag = tag, duration = duration, ease = ease ?? Ease.None, update = update, done = done, delay = delay, begin = begin });
        }

        /// <summary>Tween a value from whatever it is when the tween starts to <paramref name="to"/>.</summary>
        public void To(object tag, Func<float> get, Action<float> set, float to, float duration, Func<float, float> ease,
            float delay = 0f, Action done = null, Action begin = null)
        {
            float from = 0f;
            Run(tag, duration, ease, k => set(from + (to - from) * k), done, delay, () => { begin?.Invoke(); from = get(); });
        }

        public void FromTo(object tag, Action<float> set, float from, float to, float duration, Func<float, float> ease,
            float delay = 0f, Action done = null, bool immediate = true)
        {
            if (immediate) set(from);
            Run(tag, duration, ease, k => set(from + (to - from) * k), done, delay);
        }

        public void Call(object tag, float delay, Action action) => Run(tag, 0f, null, null, action, delay);

        public void Kill(object tag) => items.RemoveAll(i => Equals(i.tag, tag));
        public void KillAll() => items.Clear();

        public void Tick(float dt)
        {
            running.Clear();
            running.AddRange(items);
            foreach (var i in running)
            {
                if (!items.Contains(i)) continue; // killed by an earlier callback this frame
                float step = dt;
                if (i.delay > 0f)
                {
                    i.delay -= dt;
                    if (i.delay > 0f) continue;
                    step = -i.delay; // carry the overshoot into the tween
                }
                if (!i.started)
                {
                    i.started = true;
                    i.begin?.Invoke();
                }
                i.time += step;
                float k = i.duration <= 0f ? 1f : Mathf.Clamp01(i.time / i.duration);
                i.update?.Invoke(i.ease(k));
                if (k >= 1f)
                {
                    items.Remove(i);
                    i.done?.Invoke();
                }
            }
        }
    }

    /// <summary>Sequential timeline helper: like a gsap timeline, items append at the end unless given a position.</summary>
    public class Sequence
    {
        readonly Tweens tweens;
        readonly object tag;
        public float End { get; private set; }

        public Sequence(Tweens tweens, object tag)
        {
            this.tweens = tweens;
            this.tag = tag;
        }

        public Sequence To(Func<float> get, Action<float> set, float to, float duration, Func<float, float> ease,
            float? position = null, Action begin = null)
        {
            float at = position ?? End;
            tweens.To(tag, get, set, to, duration, ease, at, null, begin);
            End = Mathf.Max(End, at + duration);
            return this;
        }

        public Sequence Call(Action action, float? position = null)
        {
            float at = position ?? End;
            tweens.Call(tag, at, action);
            End = Mathf.Max(End, at);
            return this;
        }
    }
}
