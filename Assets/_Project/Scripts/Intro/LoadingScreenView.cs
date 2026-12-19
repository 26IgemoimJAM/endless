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

        // The plain screen after the ending, with a spinner; built when it is first needed.
        const int Ticks = 12;
        Image blank;
        CanvasGroup spinner;
        readonly Image[] ticks = new Image[Ticks];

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

        /// <summary>Covers the screen with one colour.</summary>
        public void ShowBlank(bool on)
        {
            if (blank == null) { if (!on) return; BuildBlank(); }
            blank.gameObject.SetActive(on);
            // Nothing below it: it would show through while the overlay fades.
            if (loadingGroup != null) loadingGroup.SetActive(!on);
            if (TryGetComponent<Image>(out var background)) background.enabled = !on;
            if (on) SetBlank(1f, 0f);
        }

        /// <param name="white">1 is white, 0 black.</param>
        /// <param name="spin">Opacity of the spinner.</param>
        public void SetBlank(float white, float spin)
        {
            if (blank == null) return;
            blank.color = new Color(white, white, white, 1f);
            spinner.alpha = spin;
            float head = Time.unscaledTime * 1.1f;
            for (int i = 0; i < Ticks; i++)
            {
                // A bright head that runs round clockwise, with a fading tail.
                float behind = Mathf.Repeat(Mathf.Floor(head * Ticks) - i, Ticks) / Ticks;
                var c = ticks[i].color;
                c.a = Mathf.Lerp(1f, .08f, behind);
                ticks[i].color = c;
            }
        }

        void BuildBlank()
        {
            RectTransform Child(string name, Transform parent)
            {
                var go = new GameObject(name, typeof(RectTransform)) { layer = gameObject.layer };
                var rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);
                return rt;
            }
            var cover = Child("Blank", transform);
            cover.anchorMin = Vector2.zero;
            cover.anchorMax = Vector2.one;
            cover.offsetMin = cover.offsetMax = Vector2.zero;
            blank = cover.gameObject.AddComponent<Image>();
            blank.raycastTarget = false;
            var ring = Child("Spinner", cover);
            ring.sizeDelta = Vector2.zero;
            spinner = ring.gameObject.AddComponent<CanvasGroup>();
            for (int i = 0; i < Ticks; i++)
            {
                var tick = Child("Tick", ring);
                float angle = -360f * i / Ticks;
                tick.sizeDelta = new Vector2(11f, 34f);
                tick.localRotation = Quaternion.Euler(0f, 0f, angle);
                tick.anchoredPosition = tick.localRotation * Vector3.up * 62f;
                ticks[i] = tick.gameObject.AddComponent<Image>();
                ticks[i].color = new Color(.22f, 1f, .36f);
                ticks[i].raycastTarget = false;
            }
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
