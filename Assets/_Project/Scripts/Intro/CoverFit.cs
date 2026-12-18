using UnityEngine;

namespace Endless.Intro
{
    /// <summary>
    /// Scales a fixed-size RectTransform so it covers its parent while keeping its aspect,
    /// matching how the phone screen fills the camera at the end of the zoom.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public class CoverFit : MonoBehaviour
    {
        [Tooltip("Extra scale; 1 / the zoom's overfill factor keeps the hand-off seamless.")]
        public float overscan = 1f;

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            var p = parent.rect.size;
            var s = rt.rect.size;
            if (s.x <= 0f || s.y <= 0f) return;
            float scale = Mathf.Max(p.x / s.x, p.y / s.y) * overscan;
            rt.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
