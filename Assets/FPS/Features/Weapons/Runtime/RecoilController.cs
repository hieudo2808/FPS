using UnityEngine;
using Unity.Netcode;

namespace FPS
{
    [DefaultExecutionOrder(-300)]
    public class RecoilController : NetworkBehaviour
    {
        private const float SightsRealign = 30f;

        private RecoilPattern currentPattern;
        private Weapon boundWeapon;
        private Vector2 currentRecoil, targetRecoil, recoverableRecoil;
        private Vector2 cameraSeparation, cameraFollow = Vector2.one;
        private MouseMovement mouseMovement;
        private double popStart;
        private float popAmount;

        /// <summary>Degrees (up, right) the next round leaves away from the view, because the view climbs less than the gun.</summary>
        public Vector2 CameraSeparation => cameraSeparation;

        private void Awake() => mouseMovement = GetComponentInParent<MouseMovement>();

        public override void OnNetworkDespawn()
        {
            Clear();
        }

        private void Update()
        {
            if (!IsOwner || currentPattern == null || mouseMovement == null || boundWeapon == null) return;
            var state = boundWeapon.PredictedStability;
            targetRecoil = state.TargetAt(currentPattern, boundWeapon.StabilityTime, boundWeapon.Data.FireInterval);
            float snap = 1f - Mathf.Exp(-currentPattern.snappiness * Time.deltaTime);
            Vector2 smooth = Vector2.Lerp(currentRecoil, targetRecoil, snap);
            Vector2 delta = new Vector2(
                ResolveRecoilDelta(currentRecoil.x, smooth.x, recoverableRecoil.x),
                ResolveRecoilDelta(currentRecoil.y, smooth.y, recoverableRecoil.y));
            Vector2 applied = mouseMovement.ApplyRecoil(delta.x, delta.y);
            cameraSeparation = new Vector2(
                AdvanceCameraSeparation(currentRecoil.x, smooth.x, recoverableRecoil.x, applied.x, cameraSeparation.x, cameraFollow.x),
                AdvanceCameraSeparation(currentRecoil.y, smooth.y, recoverableRecoil.y, applied.y, cameraSeparation.y, cameraFollow.y));
            // The sights sit at the view centre, so aiming mid-burst brings the view back onto the round's line.
            cameraSeparation *= Mathf.Exp(-SightsRealign * boundWeapon.AimBlend * Time.deltaTime);
            currentRecoil = smooth;
            recoverableRecoil += applied;

            // Cosmetic pulse never enters MouseMovement's canonical pitch or network input.
            float age = (float)(Time.timeAsDouble - popStart);
            float pulse = age < 0.01f ? Mathf.Clamp01(age / 0.01f) : Mathf.Clamp01(1f - (age - 0.01f) / 0.12f);
            Vector2 pop = new Vector2(popAmount * pulse, 0f);
            float motionScale = SettingsManager.HasInstance ? SettingsManager.Instance.MotionScale : 1f;
            mouseMovement.SetCosmeticRecoil(pop * motionScale - cameraSeparation);
        }

        public void Bind(Weapon weapon, bool aimed)
        {
            if (!IsOwner || weapon == null) return;
            if (boundWeapon != weapon) Clear();
            boundWeapon = weapon;
            currentPattern = weapon.Data.recoilPattern;
            cameraFollow = aimed ? currentPattern.adsCameraRecoilFollow : currentPattern.cameraRecoilFollow;
            // Port adaptation: the extracted crosshair-alpha keys weight new hip pitch kicks by index.
            if (!aimed && currentPattern.hipPitchCameraFollow.length > 0)
                cameraFollow.x *= currentPattern.hipPitchCameraFollow.Evaluate(weapon.PredictedStability.index);
            popStart = Time.timeAsDouble;
            popAmount = currentPattern.cameraPop * (aimed ? 0.5f : 1f);
        }

        public void Release(Weapon weapon)
        {
            if (boundWeapon == weapon) Clear();
        }

        private void Clear()
        {
            if (mouseMovement != null)
            {
                mouseMovement.ApplyRecoil(-recoverableRecoil.x, -recoverableRecoil.y);
                mouseMovement.SetCosmeticRecoil(Vector2.zero);
            }
            boundWeapon = null;
            currentPattern = null;
            currentRecoil = targetRecoil = recoverableRecoil = Vector2.zero;
            cameraSeparation = Vector2.zero;
            cameraFollow = Vector2.one;
            popAmount = 0f;
        }

        public void ConsumeLookCompensation(Vector2 look)
        {
            recoverableRecoil.x += LimitReturn(look.x, recoverableRecoil.x);
            recoverableRecoil.y += LimitReturn(look.y, recoverableRecoil.y);
        }

        public static float LimitReturn(float delta, float remaining)
        {
            if (remaining == 0f || Mathf.Sign(delta) == Mathf.Sign(remaining)) return 0f;
            return Mathf.Sign(delta) * Mathf.Min(Mathf.Abs(delta), Mathf.Abs(remaining));
        }

        public static float ResolveRecoilDelta(float previousModel, float nextModel, float recoverable)
        {
            float returning = ReturningDelta(previousModel, nextModel);
            // Crossing zero returns the old kick, then introduces a new kick on the other side.
            return LimitReturn(returning, recoverable) + (nextModel - previousModel - returning);
        }

        public static float AdvanceCameraSeparation(float before, float after, float recoverable,
            float applied, float separation, float follow)
        {
            float returning = ReturningDelta(before, after);
            float appliedReturn = LimitReturn(applied, -LimitReturn(returning, recoverable));
            float remaining = before == 0f ? 1f : 1f - Mathf.Abs(returning / before);
            // Mouse compensation consumes gameplay debt, but visual separation decays with the model.
            return separation * remaining + (applied - appliedReturn) * (1f - follow);
        }

        private static float ReturningDelta(float before, float after)
            => before == 0f ? 0f : Mathf.Sign(before) != Mathf.Sign(after) ? -before
                : Mathf.Abs(after) < Mathf.Abs(before) ? after - before : 0f;
    }
}
