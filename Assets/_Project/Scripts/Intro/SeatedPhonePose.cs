using System;
using System.Collections.Generic;
using UnityEngine;

namespace Endless.Intro
{
    /// <summary>
    /// Poses a humanoid character sitting and holding a phone sideways with both hands.
    /// Body and fingers come from humanoid muscle values; arms are solved with two-bone IK
    /// so the hands stay on the phone while it moves. Runs in edit mode too, so the scene
    /// shows the final pose without entering Play.
    /// </summary>
    [ExecuteAlways]
    public class SeatedPhonePose : MonoBehaviour
    {
        [Serializable]
        public struct Muscle
        {
            public string name;
            [Range(-1f, 1f)] public float value;
            public Muscle(string n, float v) { name = n; value = v; }
        }

        [Serializable]
        public class HandGrip
        {
            [Tooltip("Wrist position in the phone's local space (meters).")]
            public Vector3 wristOffset;
            [Tooltip("Direction the fingers point, in the phone's local space.")]
            public Vector3 fingerDirection = Vector3.up;
            [Tooltip("Direction from little finger toward index finger, in the phone's local space.")]
            public Vector3 thumbSide = Vector3.left;
            [Tooltip("Elbow pole position in the phone's local space.")]
            public Vector3 elbowHint;
        }

        public Avatar avatar;
        public Transform phone;
        public bool hideHead = true;
        [Tooltip("Normalized hips position relative to the root (from the humanoid pose).")]
        public Vector3 bodyPosition = new Vector3(0f, 1f, 0f);
        public List<Muscle> muscles = new List<Muscle>();
        public HandGrip leftGrip = new HandGrip();
        public HandGrip rightGrip = new HandGrip();

        HumanPoseHandler handler;
        HumanPose pose;
        Avatar handlerAvatar;
        Animator animator;

        Transform lUpper, lLower, lHand, rUpper, rLower, rHand, head, neck;
        Vector3 lFingerLocal, lThumbLocal, rFingerLocal, rThumbLocal;
        bool bound;

        void OnEnable() => bound = false;

        void OnDisable()
        {
            if (head != null) head.localScale = Vector3.one;
            handler?.Dispose();
            handler = null;
        }

        bool Bind()
        {
            if (avatar == null || !avatar.isHuman) return false;
            animator = GetComponent<Animator>();
            if (animator == null || animator.avatar != avatar) return false;

            if (handler == null || handlerAvatar != avatar)
            {
                handler?.Dispose();
                handler = new HumanPoseHandler(avatar, transform);
                handlerAvatar = avatar;
                pose.muscles = new float[HumanTrait.MuscleCount];
            }

            lUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            lLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            lHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            rUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            rLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            neck = animator.GetBoneTransform(HumanBodyBones.Neck);

            // Hand axes measured in a neutral (all-muscles-zero) pose.
            ApplyMuscles(neutral: true);
            MeasureHand(lHand, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftIndexProximal,
                HumanBodyBones.LeftLittleProximal, out lFingerLocal, out lThumbLocal);
            MeasureHand(rHand, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightIndexProximal,
                HumanBodyBones.RightLittleProximal, out rFingerLocal, out rThumbLocal);
            bound = true;
            return true;
        }

        void MeasureHand(Transform hand, HumanBodyBones middle, HumanBodyBones index, HumanBodyBones little,
            out Vector3 fingerLocal, out Vector3 thumbLocal)
        {
            var m = animator.GetBoneTransform(middle).position;
            var i = animator.GetBoneTransform(index).position;
            var l = animator.GetBoneTransform(little).position;
            fingerLocal = hand.InverseTransformDirection(m - hand.position).normalized;
            thumbLocal = hand.InverseTransformDirection(i - l).normalized;
        }

        void LateUpdate()
        {
            if (!bound && !Bind()) return;
            ApplyPose();
        }

        public void ApplyPose()
        {
            if (!bound && !Bind()) return;
            if (head != null) head.localScale = Vector3.one;

            ApplyMuscles(neutral: false);

            if (phone != null)
            {
                Solve(lUpper, lLower, lHand, leftGrip, lFingerLocal, lThumbLocal);
                Solve(rUpper, rLower, rHand, rightGrip, rFingerLocal, rThumbLocal);
            }

            if (hideHead && head != null && Application.isPlaying)
                head.localScale = Vector3.one * 0.001f;
        }

        void ApplyMuscles(bool neutral)
        {
            Array.Clear(pose.muscles, 0, pose.muscles.Length);
            if (!neutral)
            {
                foreach (var m in muscles)
                {
                    int idx = MuscleIndex(m.name);
                    if (idx >= 0) pose.muscles[idx] = m.value;
                }
            }
            pose.bodyPosition = bodyPosition;
            pose.bodyRotation = Quaternion.identity;
            handler.SetHumanPose(ref pose);
        }

        static Dictionary<string, int> muscleLookup;
        static int MuscleIndex(string name)
        {
            if (muscleLookup == null)
            {
                muscleLookup = new Dictionary<string, int>();
                for (int i = 0; i < HumanTrait.MuscleCount; i++) muscleLookup[HumanTrait.MuscleName[i]] = i;
            }
            return muscleLookup.TryGetValue(name, out int v) ? v : -1;
        }

        void Solve(Transform a, Transform b, Transform c, HandGrip grip, Vector3 fingerLocal, Vector3 thumbLocal)
        {
            var target = phone.TransformPoint(grip.wristOffset);
            var hint = phone.TransformPoint(grip.elbowHint);
            SolveTwoBone(a, b, c, target, hint);

            var fingerW = phone.TransformDirection(grip.fingerDirection).normalized;
            var thumbW = Vector3.ProjectOnPlane(phone.TransformDirection(grip.thumbSide), fingerW).normalized;
            var thumbL = Vector3.ProjectOnPlane(thumbLocal, fingerLocal).normalized;
            c.rotation = Quaternion.LookRotation(fingerW, thumbW) *
                         Quaternion.Inverse(Quaternion.LookRotation(fingerLocal, thumbL));
        }

        static void SolveTwoBone(Transform a, Transform b, Transform c, Vector3 target, Vector3 hint)
        {
            float la = (b.position - a.position).magnitude;
            float lb = (c.position - b.position).magnitude;
            float d = Mathf.Clamp((target - a.position).magnitude, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f);

            // Bend the elbow so the shoulder-to-wrist distance equals d.
            float cur = Vector3.Angle(a.position - b.position, c.position - b.position);
            float want = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - d * d) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            // Bend in the elbow's current (anatomical) plane; the muscle pose pre-bends it.
            var bendAxis = Vector3.Cross(b.position - a.position, c.position - b.position);
            if (bendAxis.sqrMagnitude < 1e-8f) bendAxis = Vector3.Cross(c.position - a.position, hint - a.position);
            bendAxis.Normalize();
            // Open/close the elbow; pick whichever rotation sign yields the wanted reach.
            float delta = cur - want;
            var before = b.rotation;
            b.rotation = Quaternion.AngleAxis(delta, bendAxis) * before;
            float errA = Mathf.Abs((c.position - a.position).magnitude - d);
            b.rotation = Quaternion.AngleAxis(-delta, bendAxis) * before;
            float errB = Mathf.Abs((c.position - a.position).magnitude - d);
            if (errA < errB) b.rotation = Quaternion.AngleAxis(delta, bendAxis) * before;

            // Point the chain at the target.
            a.rotation = Quaternion.FromToRotation(c.position - a.position, target - a.position) * a.rotation;

            // Swing the elbow toward the hint around the shoulder-target axis.
            var axis = (target - a.position).normalized;
            var curElbow = Vector3.ProjectOnPlane(b.position - a.position, axis);
            var wantElbow = Vector3.ProjectOnPlane(hint - a.position, axis);
            if (curElbow.sqrMagnitude > 1e-8f && wantElbow.sqrMagnitude > 1e-8f)
                a.rotation = Quaternion.FromToRotation(curElbow, wantElbow) * a.rotation;
        }
    }
}
