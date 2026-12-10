using UnityEngine;

namespace FPS
{
    /// <summary>Samples authored insertion clips (rappel, equip, walk, idle) with light rope-grip IK.</summary>
    // SampleAnimation requires an Animator for these Generic clips in a player build; it is authored with the pose.
    [RequireComponent(typeof(Animator))]
    public sealed class HelicopterRappellerPose : MonoBehaviour
    {
        public Transform pelvis, leftShoulder, leftElbow, leftHand, rightShoulder, rightElbow, rightHand;
        public Transform leftFoot, rightFoot;
        public GameObject readyWeapon;
        public AnimationClip rappelPose, armedEquip, armedWalk, armedIdle;
        [Min(0)] public float footSoleHeight = .14f;
        public bool IsArmed => readyWeapon != null && readyWeapon.activeInHierarchy;
        public float EquipEnd => armedEquip != null ? armedEquip.length : 0f;

        /// <summary>Pelvis-relative heights of the upper and lower rope grip, and the rope's distance in front of the body.</summary>
        internal const float RopeUpperGrip = .62f, RopeLowerGrip = .38f, RopeClearance = .43f;

        private Transform[] blendTransforms;
        private Vector3[] blendPositions;
        private Quaternion[] blendRotations;

        public void Pose(float hanging, float time, float touchdown = 4.25f, float dismount = 0f)
        {
            float groundedTime = time - touchdown;
            if (readyWeapon != null) readyWeapon.SetActive(groundedTime >= Mathf.Min(.15f, EquipEnd));

            // Always reset deterministically from the authored hanging clip so seeking backwards never leaks pose state.
            if (rappelPose != null) rappelPose.SampleAnimation(gameObject, 0f);

            if (groundedTime >= 0f)
            {
                bool equipping = armedEquip != null && groundedTime < EquipEnd;
                bool walking = !equipping && armedWalk != null && dismount > 0f && dismount < 1f;
                AnimationClip clip = equipping ? armedEquip : walking ? armedWalk : armedIdle;
                if (clip != null)
                {
                    float clipTime = equipping
                        ? Mathf.Min(groundedTime, clip.length)
                        : Mathf.Repeat(groundedTime - EquipEnd, Mathf.Max(.01f, clip.length));
                    if (hanging > .001f)
                    {
                        EnsureBlendBuffer();
                        for (int i = 0; i < blendTransforms.Length; i++)
                        {
                            blendPositions[i] = blendTransforms[i].localPosition;
                            blendRotations[i] = blendTransforms[i].localRotation;
                        }
                        clip.SampleAnimation(gameObject, clipTime);
                        float w = 1f - hanging;
                        for (int i = 0; i < blendTransforms.Length; i++)
                        {
                            if (blendTransforms[i] == transform) continue;
                            blendTransforms[i].localPosition = Vector3.Lerp(blendPositions[i], blendTransforms[i].localPosition, w);
                            blendTransforms[i].localRotation = Quaternion.Slerp(blendRotations[i], blendTransforms[i].localRotation, w);
                        }
                    }
                    else
                    {
                        clip.SampleAnimation(gameObject, clipTime);
                    }
                }
            }

            if (pelvis != null && leftFoot != null && rightFoot != null)
            {
                float plant = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((groundedTime + .15f) / .15f));
                pelvis.position += Vector3.up * (transform.position.y + footSoleHeight - Mathf.Min(leftFoot.position.y, rightFoot.position.y)) * plant;
            }
        }

        /// <summary>Places both hands on the near side of the rope with elbows clear of the cable.</summary>
        internal void GripRope(Vector3 upper, Vector3 lower, float weight)
        {
            if (pelvis == null || weight <= 0f) return;
            SolveLimb(leftShoulder, leftElbow, leftHand, pelvis.position + transform.rotation * new Vector3(-.45f, .3f, .12f),
                Vector3.Lerp(leftHand != null ? leftHand.position : upper, upper, weight));
            SolveLimb(rightShoulder, rightElbow, rightHand, pelvis.position + transform.rotation * new Vector3(.45f, .1f, .12f),
                Vector3.Lerp(rightHand != null ? rightHand.position : lower, lower, weight));
        }

        private void EnsureBlendBuffer()
        {
            if (blendTransforms != null) return;
            blendTransforms = GetComponentsInChildren<Transform>(true);
            blendPositions = new Vector3[blendTransforms.Length];
            blendRotations = new Quaternion[blendTransforms.Length];
        }

        private static void SolveLimb(Transform upper, Transform middle, Transform end, Vector3 pole, Vector3 goal)
        {
            if (upper == null || middle == null || end == null) return;
            float a = Vector3.Distance(upper.position, middle.position), b = Vector3.Distance(middle.position, end.position);
            Vector3 delta = goal - upper.position;
            float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
            Vector3 axis = delta.normalized;
            Vector3 side = Vector3.ProjectOnPlane(pole - upper.position, axis).normalized;
            float along = (a * a + distance * distance - b * b) / (2f * distance);
            float height = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
            Aim(upper, middle, upper.position + axis * along + side * height);
            Aim(middle, end, goal);
        }

        private static void Aim(Transform joint, Transform child, Vector3 target)
        {
            Vector3 from = child.position - joint.position, to = target - joint.position;
            if (from.sqrMagnitude > .000001f && to.sqrMagnitude > .000001f)
                joint.rotation = Quaternion.FromToRotation(from, to) * joint.rotation;
        }
    }
}
