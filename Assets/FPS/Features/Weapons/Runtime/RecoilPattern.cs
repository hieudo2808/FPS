using UnityEngine.Serialization;
using UnityEngine;

namespace FPS
{
    [CreateAssetMenu(fileName = "New Recoil Pattern", menuName = "FPS/Recoil Pattern")]
    public class RecoilPattern : ScriptableObject
    {
        [Header("Curve stability (BR-Port)")]
        public AnimationCurve pitchEnvelope, yawEnvelope, firingError, recoveryTime;
        public AnimationCurve walkingError, runningError, jumpingError;
        public Vector2 sprintRecoilMultiplier = new Vector2(1.5f, 1.5f);
        [Tooltip("Recoil multiplier while not grounded (native Jumping state). Takes precedence over sprint.")]
        public Vector2 jumpRecoilMultiplier = Vector2.one;
        public Vector2 adsRecoilMultiplier = new Vector2(.7f, .7f);
        public AnimationCurve aimedFiringError;
        [Tooltip("Camera fraction of new gameplay recoil. Does not change canonical bullet aim.")]
        public Vector2 cameraRecoilFollow = Vector2.one;
        public Vector2 adsCameraRecoilFollow = Vector2.one;
        [Tooltip("Optional hip pitch follow by shot stability index; empty keeps the constant follow.")]
        public AnimationCurve hipPitchCameraFollow;
        [Min(0)] public int protectedShots = 3;
        [FormerlySerializedAs("yawSwitchInterval"), Min(0.001f)] public float yawSwitchDuration = 0.6f;
        [Range(0f, 1f), Tooltip("Native BaseYawSwitchChance: added to the accumulated switch chance on each failed sample.")]
        public float yawSwitchChance = 0.07f;
        [Min(0f), Tooltip("Native YawSwitchStabilityMultipliers[Running].")]
        public float yawSwitchRunningMultiplier = 1f;
        [Min(0f), Tooltip("Native YawSwitchStabilityMultipliers[Jumping].")]
        public float yawSwitchJumpingMultiplier = 1f;
        [Min(1f)] public float tapEfficiency = 1f;
        [Min(0f)] public float adsErrorMultiplier = 1.15f;
        public float adsErrorAddend = -0.13f;
        [Min(0f), Tooltip("Cosmetic camera pulse in degrees, excluded from bullet aim.")]
        public float cameraPop = 0.15f;

        public float MaximumStabilityIndex => Mathf.Max(1f, Mathf.Max(
            Mathf.Max(LastTime(pitchEnvelope), LastTime(yawEnvelope)),
            Mathf.Max(LastTime(firingError), Mathf.Max(LastTime(recoveryTime), LastTime(aimedFiringError)))));

        private static float LastTime(AnimationCurve curve) => curve.length == 0 ? 0f : curve[curve.length - 1].time;

        public float GetSpread(float stabilityIndex, WeaponStabilityContext context)
        {
            var movement = !context.grounded ? jumpingError : context.sprinting ? runningError : walkingError;
            bool aimedOverride = context.aimed && aimedFiringError.length > 0;
            float error = Mathf.Max((aimedOverride ? aimedFiringError : firingError).Evaluate(stabilityIndex),
                movement.Evaluate(Mathf.Clamp01(context.normalizedSpeed)));
            return Mathf.Clamp(context.aimed && !aimedOverride ? error * adsErrorMultiplier + adsErrorAddend : error, 0f, 45f);
        }

        [Tooltip("How fast the gun snaps to the new recoil angle (higher = faster kick).")]
        public float snappiness = 20f;

    }
}
