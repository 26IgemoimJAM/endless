using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Endless.Intro
{
    /// <summary>
    /// Intro sequence:
    /// 1. Fade in on a room with a desk, monitor and keyboard.
    /// 2. The monitor's green loading bar fills while the camera slowly pushes in, then stalls at ~90%.
    /// 3. On click the camera zooms into the monitor until its screen fills the view,
    ///    then a full-screen copy of the screen UI takes over and the game can start.
    /// </summary>
    public class IntroDirector : MonoBehaviour
    {
        enum Phase { FadeIn, Loading, Waiting, Zooming, Handoff, Done }

        [Header("References")]
        [SerializeField] Camera cam;
        [Tooltip("RectTransform of the monitor's world-space screen canvas.")]
        [SerializeField] RectTransform screen;
        [SerializeField] LoadingScreenView screenView;
        [SerializeField] LoadingScreenView overlayView;
        [SerializeField] CanvasGroup overlayGroup;
        [SerializeField] CanvasGroup fadeGroup;
        [SerializeField] Volume postVolume;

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

        [Header("After intro")]
        [Tooltip("Scene loaded after the intro if it is in Build Settings. Leave empty to stay.")]
        [SerializeField] string nextSceneName = "";
        public UnityEvent onIntroFinished;

        Phase phase;
        float phaseTime;
        float totalTime;
        Vector3 startPos;
        Quaternion startRot;
        float pushIn;   // 0..1 along start -> full-screen pose
        float zoomFrom;
        float sway = 1f;
        float progress;
        DepthOfField dof;

        public bool IsWaitingForClick => phase == Phase.Waiting;

        void Awake()
        {
            if (cam == null) cam = Camera.main;
            startPos = cam.transform.position;
            startRot = cam.transform.rotation;
            if (postVolume != null && postVolume.profile != null)
                postVolume.profile.TryGet(out dof);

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
                        Enter(Phase.Done);
                        onIntroFinished?.Invoke();
                        if (!string.IsNullOrEmpty(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
                            SceneManager.LoadScene(nextSceneName);
                    }
                    break;
            }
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
            float d = Mathf.Min(size.x * 0.5f / tanH, size.y * 0.5f / tanV) * fillFactor;
            d = Mathf.Max(d, cam.nearClipPlane * 1.5f);

            var forward = screen.forward;   // UI faces a viewer looking along +forward
            pos = screen.TransformPoint(screen.rect.center) - forward * d;
            rot = Quaternion.LookRotation(forward, screen.up);
        }

        void SetProgress(float value)
        {
            progress = value;
            bool waiting = phase >= Phase.Waiting;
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
