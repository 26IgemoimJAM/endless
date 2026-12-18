using UnityEngine;
using UnityEngine.UI;

namespace Endless.Intro
{
    /// <summary>
    /// Black monitor screen with a green loading bar, or the reboot screen shown after a
    /// game over. The same view is used on the monitor's world-space canvas and on the
    /// full-screen overlay, so the hand-off between the two is seamless.
    /// </summary>
    public class LoadingScreenView : MonoBehaviour
    {
        [Header("Loading")]
        [SerializeField] GameObject loadingGroup;
        [Tooltip("The bar's outer frame (shaken before the burst; its rect is handed to the game).")]
        [SerializeField] RectTransform bar;
        [SerializeField] RectTransform fill;
        [SerializeField] Text percentLabel;
        [SerializeField] float cursorBlinkInterval = 0.5f;

        [Header("Reboot")]
        [SerializeField] GameObject rebootGroup;
        [SerializeField] Text rebootTitle;
        [SerializeField] Text rebootLog;
        [SerializeField] RectTransform rebootFill;

        public RectTransform Bar => bar;

        static readonly string[] LogLines =
        {
            "> FATAL: THE REMAINING 10% COULD NOT BE LOADED",
            "> DUMPING MEMORY ............. OK",
            "> RESTORING SESSION .......... OK",
            "> RESTARTING LOADER",
        };

        float progress;
        bool waiting;
        bool rebooting;
        float rebootProgress;

        public void SetProgress(float value, bool isWaiting)
        {
            progress = Mathf.Clamp01(value);
            waiting = isWaiting;
            SetFill(fill, progress);
        }

        public void ShowReboot(bool on)
        {
            rebooting = on;
            if (loadingGroup != null) loadingGroup.SetActive(!on);
            if (rebootGroup != null) rebootGroup.SetActive(on);
            if (on) SetReboot(0f);
        }

        public void SetReboot(float value)
        {
            rebootProgress = Mathf.Clamp01(value);
            SetFill(rebootFill, rebootProgress);
            if (rebootLog == null) return;
            int shown = Mathf.Min(LogLines.Length, 1 + Mathf.FloorToInt(rebootProgress * LogLines.Length));
            rebootLog.text = string.Join("\n", LogLines, 0, shown);
        }

        static void SetFill(RectTransform rt, float value)
        {
            if (rt == null) return;
            var max = rt.anchorMax;
            max.x = value;
            rt.anchorMax = max;
        }

        void Update()
        {
            if (rebooting)
            {
                if (rebootTitle != null)
                {
                    int dots = Mathf.FloorToInt(Time.unscaledTime / .35f) % 4;
                    rebootTitle.text = "REBOOTING" + new string('.', dots);
                }
                return;
            }
            if (percentLabel == null) return;
            int pct = Mathf.FloorToInt(progress * 100f);
            bool cursorOn = !waiting || Mathf.Repeat(Time.unscaledTime, cursorBlinkInterval * 2f) < cursorBlinkInterval;
            percentLabel.text = cursorOn ? $"LOADING {pct}%_" : $"LOADING {pct}% ";
        }
    }
}
