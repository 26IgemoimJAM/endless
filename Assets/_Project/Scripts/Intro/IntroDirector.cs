using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Endless.Game;

namespace Endless.Intro
{
    /// <summary>
    /// Intro sequence:
    /// 1. Fade in on a room with a desk, monitor and keyboard.
    /// 2. The monitor's green loading bar fills while the camera slowly pushes in, then stalls at ~90%.
    /// 3. On click the camera zooms into the monitor until its screen fills the view,
    ///    then a full-screen copy of the screen UI takes over.
    /// 4. A second click charges the bar to 99 % while it shakes harder and harder, until it
    ///    bursts and the 3D bar of <see cref="EndlessGame"/> leaps out to start the game.
    /// 5. On a game over the screen switches off, the monitor shows a spinner while the
    ///    camera pulls back into the room, and the loading starts again from 0 %.
    /// 6. After the ending the view is white: that is the monitor, as the camera pulling back shows.
    ///    It goes dark, shows a spinner, and then the loading starts again from 0 %.
    /// </summary>
    public class IntroDirector : MonoBehaviour
    {
        enum Phase { FadeIn, Loading, Waiting, Zooming, Handoff, FullScreen, Charging, Peak, Done, Reboot, Ending }

        [Header("References")]
        [SerializeField] Camera cam;
        [Tooltip("RectTransform of the monitor's world-space screen canvas.")]
        [SerializeField] RectTransform screen;
        [SerializeField] LoadingScreenView screenView;
        [SerializeField] LoadingScreenView overlayView;
        [SerializeField] CanvasGroup overlayGroup;
        [SerializeField] CanvasGroup fadeGroup;
        [Tooltip("Colour grade, bloom etc. Faded out during the zoom so the overlay UI matches.")]
        [SerializeField] Volume postVolume;
        [Tooltip("Depth of field only. Stays on through the zoom so the background blur never pops.")]
        [SerializeField] Volume dofVolume;

        [Header("Timing")]
        [SerializeField] float fadeInDuration = 2.5f;
        [SerializeField] float loadDuration = 9f;
        [SerializeField, Range(0f, 1f)] float stallProgress = 0.9f;
        [Tooltip("Progress over normalized load time. Flat parts read as small hitches.")]
        [SerializeField] AnimationCurve loadCurve = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.18f, 0.22f), new Keyframe(0.3f, 0.25f),
            new Keyframe(0.55f, 0.58f), new Keyframe(0.65f, 0.6f), new Keyframe(0.85f, 0.86f),
            new Keyframe(1f, 1f));
        [SerializeField] float zoomDuration = 1.8f;
        [SerializeField] float overlayFadeDuration = 0.2f;

        [Header("Camera")]
        [Tooltip("How far (0..1) the slow push-in travels toward the full-screen pose during fade-in and loading.")]
        [SerializeField, Range(0f, 1f)] float slowPushIn = 0.45f;
        [SerializeField] float swayAngle = 0.25f;
        [SerializeField] float swaySpeed = 0.3f;
        [Tooltip("Screen overfill at the end of the zoom (<1 = screen slightly larger than the view).")]
        [SerializeField] float fillFactor = 0.97f;

        [Header("Burst into the game")]
        [SerializeField] EndlessGame game;
        [SerializeField] float chargeDuration = 2.2f;
        [SerializeField, Range(0f, 1f)] float burstProgress = 0.99f;
        [SerializeField] float peakHold = 0.22f;
        [Tooltip("Shake amplitude of the bar at full charge, in screen-frame pixels.")]
        [SerializeField] float shakePixels = 16f;
        public UnityEvent onIntroFinished;

        [Header("Restart after a game over")]
        [Tooltip("How long the spinner turns before the loading starts again.")]
        [SerializeField] float rebootDuration = 5f;
        [Tooltip("Time the spinner stays full-screen before the camera pulls back.")]
        [SerializeField] float rebootHold = 1.1f;
        [SerializeField] float pullBackDuration = 2.6f;

        [Header("After the ending")]
        [Tooltip("Time the white monitor fills the view before the camera pulls back.")]
        [SerializeField] float whiteHold = .8f;
        [SerializeField] float endingPullBack = 3.4f;
        [Tooltip("When the white monitor starts to go dark, and how long that takes.")]
        [SerializeField] float monitorOffAt = 5f;
        [SerializeField] float monitorOffDuration = 1.2f;
        [Tooltip("When the spinner shows up and when the loading bar replaces it.")]
        [SerializeField] float spinnerAt = 7f;
        [SerializeField] float endingDuration = 10f;

        Vector2 barRestPos;
        int lastPercent;

        Phase phase;
        float phaseTime;
        float totalTime;
        Vector3 startPos;
        Quaternion startRot;
        float pushIn;   // 0..1 along start -> full-screen pose
        float zoomFrom;
        /// <summary>Below 1 the full-screen pose is nearer to the monitor, so no edge of it can show.</summary>
        float closeUp = 1f;
        const float EndingCloseUp = .9f;
        float sway = 1f;
        float progress;
        DepthOfField dof;

        public bool IsWaitingForClick => phase == Phase.Waiting;
        bool musicCued;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            startPos = cam.transform.position;
            startRot = cam.transform.rotation;
            var dofSource = dofVolume != null ? dofVolume : postVolume;
            if (dofSource != null && dofSource.profile != null)
                dofSource.profile.TryGet(out dof);
            if (game != null) { game.GameOver = OnGameOver; game.Ended = OnEnded; }

            overlayGroup.alpha = 0f;
            overlayGroup.gameObject.SetActive(false);
            fadeGroup.alpha = 1f;
            Enter(Phase.FadeIn);
            SetProgress(0f);
        }

        void Enter(Phase next)
        {
            phase = next;
            phaseTime = 0f;
        }

        void Update()
        {
            phaseTime += Time.deltaTime;
            float intro = fadeInDuration + loadDuration;

            switch (phase)
            {
                case Phase.FadeIn:
                    totalTime += Time.deltaTime;
                    fadeGroup.alpha = 1f - Smooth(phaseTime / fadeInDuration);
                    pushIn = Smooth(totalTime / intro) * slowPushIn;
                    if (phaseTime >= fadeInDuration)
                    {
                        fadeGroup.alpha = 0f;
                        Enter(Phase.Loading);
                    }
                    break;

                case Phase.Loading:
                {
                    totalTime += Time.deltaTime;
                    float n = Mathf.Clamp01(phaseTime / loadDuration);
                    SetProgress(loadCurve.Evaluate(n) * stallProgress);
                    pushIn = Smooth(totalTime / intro) * slowPushIn;
                    if (n >= 1f) Enter(Phase.Waiting);
                    break;
                }

                case Phase.Waiting:
                    SetProgress(stallProgress);
                    if (ClickPressed())
                    {
                        zoomFrom = pushIn;
                        Enter(Phase.Zooming);
                    }
                    break;

                case Phase.Zooming:
                {
                    float n = Mathf.Clamp01(phaseTime / zoomDuration);
                    float e = n * n * (3f - 2f * n);   // ease in-out
                    e = e * e * 0.35f + e * 0.65f;     // a bit more acceleration at the start
                    pushIn = Mathf.Lerp(zoomFrom, 1f, e);
                    sway = 1f - e;
                    // Overlay UI is not post-processed: fade the grade out so the handoff has no colour jump.
                    if (postVolume != null) postVolume.weight = 1f - Smooth(n);
                    if (n >= 1f)
                    {
                        overlayGroup.gameObject.SetActive(true);
                        Enter(Phase.Handoff);
                    }
                    break;
                }

                case Phase.Handoff:
                    overlayGroup.alpha = Mathf.Clamp01(phaseTime / overlayFadeDuration);
                    if (phaseTime >= overlayFadeDuration)
                    {
                        overlayGroup.alpha = 1f;
                        Enter(Phase.FullScreen);
                    }
                    break;

                case Phase.FullScreen:
                    SetProgress(stallProgress);
                    if (ClickPressed())
                    {
                        var bar = overlayView.Bar;
                        barRestPos = bar.anchoredPosition;
                        lastPercent = Mathf.FloorToInt(stallProgress * 100f);
                        if (game != null) game.Synth.Note(70f, chargeDuration + .3f, .08f, 420f);
                        musicCued = false;
                        Enter(Phase.Charging);
                    }
                    break;

                case Phase.Charging:
                {
                    float n = Mathf.Clamp01(phaseTime / chargeDuration);
                    // Fast at first, crawling into 99 %.
                    float k = 1f - Mathf.Pow(1f - n, 1.7f);
                    SetProgress(Mathf.Lerp(stallProgress, burstProgress, k), false);
                    int pct = Mathf.FloorToInt(progress * 100f + .001f);
                    if (pct != lastPercent && game != null)
                        game.Synth.Note(260f + (pct - 90) * 70f, .07f, .07f, 200f + (pct - 90) * 90f, 0f, Wave.Triangle);
                    lastPercent = pct;
                    ShakeBar(.08f + Mathf.Pow(n, 2.2f));
                    // Start the BGM from its very beginning so its first beat lands on the burst.
                    if (game != null && !musicCued && chargeDuration + peakHold - phaseTime <= game.MusicLead)
                    {
                        game.CueMusic();
                        musicCued = true;
                    }
                    if (n >= 1f) Enter(Phase.Peak);
                    break;
                }

                case Phase.Peak:
                    // A held breath at 99 % before it gives.
                    ShakeBar(1.25f);
                    // Burst on the music's first beat (give up waiting after a moment).
                    if (phaseTime >= peakHold && (game == null || game.MusicOnFirstBeat || phaseTime >= peakHold + .5f)) Burst();
                    break;

                case Phase.Reboot:
                {
                    float length = Mathf.Max(rebootDuration, rebootHold + pullBackDuration);
                    SetSpinner(Smooth(phaseTime / .35f) * (1f - Smooth((phaseTime - length + .4f) / .3f)));
                    // The full-screen copy gives way to the real monitor, then the camera backs off.
                    float fade = Mathf.Clamp01((phaseTime - rebootHold) / overlayFadeDuration);
                    overlayGroup.alpha = 1f - fade;
                    if (fade >= 1f && overlayGroup.gameObject.activeSelf) overlayGroup.gameObject.SetActive(false);
                    float n = Mathf.Clamp01((phaseTime - rebootHold) / pullBackDuration);
                    float e = Smooth(n);
                    e = e * e * (3f - 2f * e);   // a softer start and landing than the zoom
                    pushIn = Mathf.Lerp(1f, RestPushIn, e);
                    sway = e;
                    if (postVolume != null) postVolume.weight = e;
                    if (phaseTime >= length)
                    {
                        screenView.ShowBlank(false);
                        overlayView.ShowBlank(false);
                        LoadAgain();
                    }
                    break;
                }

                case Phase.Ending:
                {
                    float white = 1f - Smooth((phaseTime - monitorOffAt) / monitorOffDuration);
                    float spin = Smooth((phaseTime - spinnerAt) / .35f) * (1f - Smooth((phaseTime - endingDuration + .4f) / .3f));
                    screenView.SetBlank(white, spin);
                    // The white monitor already fills the view behind the overlay, so this only evens out
                    // the tint; all that is seen of the change is the camera pulling back.
                    overlayGroup.alpha = 1f - Smooth((phaseTime - .3f * whiteHold) / (.7f * whiteHold));
                    if (phaseTime >= whiteHold && overlayGroup.gameObject.activeSelf) overlayGroup.gameObject.SetActive(false);
                    float e = Smooth((phaseTime - whiteHold) / endingPullBack);
                    pushIn = Mathf.Lerp(1f, RestPushIn, e);
                    closeUp = Mathf.Lerp(EndingCloseUp, 1f, e);
                    sway = e;
                    if (postVolume != null) postVolume.weight = 1f;
                    if (phaseTime >= endingDuration)
                    {
                        screenView.ShowBlank(false);
                        overlayView.ShowBlank(false);
                        ShowOverlayBacking(true);
                        LoadAgain();
                    }
                    break;
                }
            }
        }

        float RestPushIn => Smooth(fadeInDuration / (fadeInDuration + loadDuration)) * slowPushIn;

        /// <summary>Back to the loading bar at 0 %, with the camera at rest.</summary>
        void LoadAgain()
        {
            if (game != null) game.Synth.Note(660f, .16f, .05f, 660f, 0f, Wave.Triangle);
            totalTime = fadeInDuration;   // the slow push-in continues from RestPushIn
            Enter(Phase.Loading);
            SetProgress(0f);
        }

        /// <summary>Back to the room's camera, right in front of the monitor and covered by the overlay.</summary>
        void ShowRoom()
        {
            cam.enabled = true;
            if (postVolume != null) { postVolume.gameObject.SetActive(true); postVolume.weight = 0f; }
            if (dofVolume != null) dofVolume.gameObject.SetActive(true);
            pushIn = 1f;
            sway = 0f;
            overlayGroup.gameObject.SetActive(true);
            overlayGroup.alpha = 1f;
        }

        /// <summary>The black behind the overlay's screen; it would darken the white while that fades.</summary>
        void ShowOverlayBacking(bool on)
        {
            var black = overlayGroup.transform.Find("Black");
            if (black != null) black.gameObject.SetActive(on);
        }

        /// <summary>Called by the game at the end of the ending (the view is white).</summary>
        void OnEnded()
        {
            ShowRoom();
            screenView.ShowBlank(true);
            overlayView.ShowBlank(true);
            ShowOverlayBacking(false);
            closeUp = EndingCloseUp;
            SetProgress(0f, false);
            game.Hide();
            // Ringing ears.
            game.Synth.Note(3150f, 3.6f, .012f);
            Enter(Phase.Ending);
        }

        /// <summary>Called by the game once its screen has switched off (the view is black).</summary>
        void OnGameOver()
        {
            ShowRoom();
            screenView.ShowBlank(true);
            overlayView.ShowBlank(true);
            SetSpinner(0f);
            SetProgress(0f, false);
            if (game != null)
            {
                game.Hide();
                game.Synth.Note(60f, rebootDuration, .045f, 75f, .2f);
            }
            Enter(Phase.Reboot);
        }

        /// <summary>A black monitor with the spinner this visible, also on the full-screen copy.</summary>
        void SetSpinner(float visible)
        {
            screenView.SetBlank(0f, visible);
            overlayView.SetBlank(0f, visible);
        }

        void ShakeBar(float amount)
        {
            var bar = overlayView.Bar;
            float px = shakePixels * amount;
            bar.anchoredPosition = barRestPos + Random.insideUnitCircle * px;
            bar.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-1f, 1f) * px * .09f);
            bar.localScale = Vector3.one * (1f + .025f * amount * Mathf.Sin(Time.time * 55f));
        }

        void Burst()
        {
            var bar = overlayView.Bar;
            bar.anchoredPosition = barRestPos;
            bar.localRotation = Quaternion.identity;
            bar.localScale = Vector3.one;
            // Screen-space overlay canvas: world corners are screen pixels.
            var corners = new Vector3[4];
            bar.GetWorldCorners(corners);
            var rect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);

            overlayGroup.gameObject.SetActive(false);
            cam.enabled = false;
            if (postVolume != null) postVolume.gameObject.SetActive(false);
            if (dofVolume != null) dofVolume.gameObject.SetActive(false);
            Enter(Phase.Done);
            if (game != null) game.BeginFromIntro(rect, progress);
            onIntroFinished?.Invoke();
        }

        void LateUpdate()
        {
            if (phase == Phase.Done) return;

            GetFullScreenPose(out var endPos, out var endRot);
            // Ease the path so the push-in reads as a dolly rather than a linear slide.
            var pos = Vector3.Lerp(startPos, endPos, pushIn);
            var rot = Quaternion.Slerp(startRot, endRot, pushIn);
            float time = Time.time * swaySpeed;
            var noise = Quaternion.Euler(
                Noise(time, 51f) * swayAngle * sway,
                Noise(time, 67f) * swayAngle * sway, 0f);
            cam.transform.SetPositionAndRotation(pos, rot * noise);

            if (dof != null)
                dof.focusDistance.value = Vector3.Distance(cam.transform.position, screen.position);
        }

        /// <summary>Camera pose where the screen exactly covers the viewport.</summary>
        void GetFullScreenPose(out Vector3 pos, out Quaternion rot)
        {
            var size = Vector2.Scale(screen.rect.size, screen.lossyScale);
            float tanV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * cam.aspect;
            // Smaller distance of the two so the screen covers both width and height.
            float d = Mathf.Min(size.x * 0.5f / tanH, size.y * 0.5f / tanV) * fillFactor * closeUp;
            d = Mathf.Max(d, cam.nearClipPlane * 1.5f);

            var forward = screen.forward;   // UI faces a viewer looking along +forward
            pos = screen.TransformPoint(screen.rect.center) - forward * d;
            rot = Quaternion.LookRotation(forward, screen.up);
        }

        void SetProgress(float value) => SetProgress(value, phase >= Phase.Waiting);

        void SetProgress(float value, bool waiting)
        {
            progress = value;
            if (screenView != null) screenView.SetProgress(progress, waiting);
            if (overlayView != null) overlayView.SetProgress(progress, waiting);
        }

        static bool ClickPressed()
        {
            if (Input.GetMouseButtonDown(0)) return true;
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
            return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
        }

        static float Noise(float t, float seed) => (Mathf.PerlinNoise(t, seed) - 0.5f) * 2f;
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    }
}
