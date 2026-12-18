using UnityEngine;
using UnityEngine.UI;

namespace Endless.Intro
{
    /// <summary>
    /// Black phone screen with a green loading bar. The same view is used on the
    /// phone's world-space canvas and on the full-screen overlay, so the hand-off
    /// between the two is seamless.
    /// </summary>
    public class LoadingScreenView : MonoBehaviour
    {
        [SerializeField] RectTransform fill;
        [SerializeField] Text percentLabel;
        [SerializeField] float cursorBlinkInterval = 0.5f;

        float progress;
        bool waiting;

        public void SetProgress(float value, bool isWaiting)
        {
            progress = Mathf.Clamp01(value);
            waiting = isWaiting;
            if (fill != null)
            {
                var max = fill.anchorMax;
                max.x = progress;
                fill.anchorMax = max;
            }
        }

        void Update()
        {
            if (percentLabel == null) return;
            int pct = Mathf.FloorToInt(progress * 100f);
            bool cursorOn = !waiting || Mathf.Repeat(Time.unscaledTime, cursorBlinkInterval * 2f) < cursorBlinkInterval;
            percentLabel.text = cursorOn ? $"LOADING {pct}%_" : $"LOADING {pct}% ";
        }
    }
}
