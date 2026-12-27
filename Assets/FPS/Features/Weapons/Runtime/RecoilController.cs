using UnityEngine;
using Unity.Netcode;
using System.Collections.Generic;
using System;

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

    // BR-Port-v2: project equations with recovered tuning; the native update was unavailable.
    public struct WeaponStability : INetworkSerializable, IEquatable<WeaponStability>
    {
        public float index, firingErrorIndex;
        public float pitchTarget, yawMagnitude;
        public float yawSwitchChance;
        public double lastShotTime, yawSwitchStartTime;
        public int acceptedShots, yawFromSign, yawToSign;
        public uint burstSeed;
        public bool hasShot;

        public float RecoveryFraction(RecoilPattern profile, double now, float fireInterval)
        {
            if (!hasShot) return 1f;
            float duration = profile.recoveryTime.Evaluate(index);
            double elapsed = now - (lastShotTime + fireInterval);
            return duration == 0f ? (elapsed < 0 ? 0f : 1f) : Mathf.Clamp01((float)(elapsed / duration));
        }

        public Vector2 TargetAt(RecoilPattern profile, double now, float fireInterval)
            => new Vector2(pitchTarget, yawMagnitude * YawDirectionAt(profile, now))
                * (1f - RecoveryFraction(profile, now, fireInterval));

        public float YawDirectionAt(RecoilPattern profile, double now)
            => Mathf.Lerp(yawFromSign, yawToSign,
                Mathf.Clamp01((float)((now - yawSwitchStartTime) / profile.yawSwitchDuration)));

        public float Fire(RecoilPattern profile, double now, float fireInterval,
            WeaponStabilityContext context, uint shotSeed)
        {
            float recovery = RecoveryFraction(profile, now, fireInterval);
            float previous = index * (1f - recovery);
            float previousError = firingErrorIndex * (1f - recovery);
            if (recovery >= 1f)
            {
                burstSeed = shotSeed;
                yawFromSign = yawToSign = Noise(shotSeed) < 0.5f ? -1 : 1;
                yawSwitchStartTime = now;
                acceptedShots = 0;
                yawSwitchChance = 0f;
            }
            else
            {
                // [INFERENCE] Native has YawSwitchChanceRecoveryInterpolationType but its caller is unidentified;
                // the chance decays with the same recovery fraction as pitch and yaw.
                yawSwitchChance *= 1f - recovery;
            }
            acceptedShots++;
            MovementState state = StateOf(context);
            bool transitioning = yawFromSign != yawToSign
                && now < yawSwitchStartTime + profile.yawSwitchDuration;
            float yawStateMultiplier = state == MovementState.Jumping ? profile.yawSwitchJumpingMultiplier
                : state == MovementState.Running ? profile.yawSwitchRunningMultiplier : 1f;
            if (YawSwitchStep(ref yawSwitchChance, transitioning, previous, profile.protectedShots,
                    profile.yawSwitchChance, yawStateMultiplier, Noise(shotSeed ^ burstSeed ^ 0xA511E9B3u)))
            {
                yawFromSign = yawToSign;
                yawToSign = -yawFromSign;
                yawSwitchStartTime = now;
            }
            float next = Mathf.Min(previous + 1f, profile.MaximumStabilityIndex);
            Vector2 stateMultiplier = state == MovementState.Jumping ? profile.jumpRecoilMultiplier
                : state == MovementState.Running ? profile.sprintRecoilMultiplier : Vector2.one;
            Vector2 multiplier = Vector2.Scale(stateMultiplier,
                context.aimed ? profile.adsRecoilMultiplier : Vector2.one);
            pitchTarget = pitchTarget * (1f - recovery)
                + (profile.pitchEnvelope.Evaluate(next) - profile.pitchEnvelope.Evaluate(previous)) * multiplier.x;
            yawMagnitude = Mathf.Max(0f, yawMagnitude * (1f - recovery)
                + (profile.yawEnvelope.Evaluate(next) - profile.yawEnvelope.Evaluate(previous)) * multiplier.y);
            float spread = profile.GetSpread(previousError, context);
            float errorStep = recovery >= 1f ? 1f : (1f - recovery) + recovery / profile.tapEfficiency;
            firingErrorIndex = Mathf.Min(previousError + errorStep, profile.MaximumStabilityIndex);
            index = next;
            lastShotTime = now;
            hasShot = true;
            return spread;
        }

        public enum MovementState { Walking, Running, Jumping }

        // Native uses one exclusive stability state; airborne wins over sprinting.
        public static MovementState StateOf(WeaponStabilityContext context)
            => !context.grounded ? MovementState.Jumping
                : context.sprinting ? MovementState.Running : MovementState.Walking;

        /// <summary>
        /// Native yaw switch decision (accrue_yaw_switch_chance + yaw_switch_then_advance_index).
        /// No sample while the direction is still transitioning. A sample at or below the accumulated
        /// chance switches and resets it; otherwise the chance grows, but only once the decayed
        /// stability index before the shot has reached the protected count.
        /// </summary>
        public static bool YawSwitchStep(ref float chance, bool transitioning, float previousIndex,
            float protectedIndex, float baseChance, float stateMultiplier, float sample)
        {
            if (transitioning) return false; // [INFERENCE] native skips sampling; accrual while skipped is unverified.
            if (sample <= chance)
            {
                chance = 0f;
                return true;
            }
            // [INFERENCE] native interpolates this increase over a caller-supplied duration; applied immediately here.
            if (previousIndex >= protectedIndex) chance += baseChance * stateMultiplier;
            return false;
        }

        private static float Noise(uint value)
        {
            value ^= value >> 16; value *= 0x7FEB352Du;
            value ^= value >> 15; value *= 0x846CA68Bu; value ^= value >> 16;
            return (value & 0x00FFFFFFu) / 16777216f;
        }

        public bool Equals(WeaponStability other) => index.Equals(other.index)
            && firingErrorIndex.Equals(other.firingErrorIndex) && pitchTarget.Equals(other.pitchTarget)
            && yawMagnitude.Equals(other.yawMagnitude) && yawSwitchChance.Equals(other.yawSwitchChance)
            && lastShotTime.Equals(other.lastShotTime)
            && yawSwitchStartTime.Equals(other.yawSwitchStartTime) && acceptedShots == other.acceptedShots
            && yawFromSign == other.yawFromSign && yawToSign == other.yawToSign
            && burstSeed == other.burstSeed && hasShot == other.hasShot;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref index);
            serializer.SerializeValue(ref firingErrorIndex);
            serializer.SerializeValue(ref pitchTarget);
            serializer.SerializeValue(ref yawMagnitude);
            serializer.SerializeValue(ref yawSwitchChance);
            serializer.SerializeValue(ref lastShotTime);
            serializer.SerializeValue(ref yawSwitchStartTime);
            serializer.SerializeValue(ref acceptedShots);
            serializer.SerializeValue(ref yawFromSign);
            serializer.SerializeValue(ref yawToSign);
            serializer.SerializeValue(ref burstSeed);
            serializer.SerializeValue(ref hasShot);
        }
    }

    public sealed class WeaponStabilityPrediction
    {
        private struct PendingShot
        {
            public ushort sequence;
            public double time;
            public uint seed;
            public WeaponStabilityContext context;
            public bool continuousAuto;
        }

        private readonly List<PendingShot> pending = new();
        public WeaponStability State { get; private set; }
        public int PendingCount => pending.Count;

        public float Fire(RecoilPattern profile, float interval, ushort sequence, double time,
            WeaponStabilityContext context, uint seed, bool predict, bool continuousAuto = false)
        {
            if (predict) pending.Add(new PendingShot { sequence = sequence, time = time, context = context,
                seed = seed, continuousAuto = continuousAuto });
            var state = State;
            double shotTime = WeaponFireClock.ShotTime(time, state.hasShot ? state.lastShotTime + interval : 0,
                interval, continuousAuto);
            float spread = state.Fire(profile, shotTime, interval, context, seed);
            State = state;
            return spread;
        }

        public void Reconcile(RecoilPattern profile, float interval, WeaponStability authoritative,
            bool hasResolvedSequence, ushort resolvedSequence)
        {
            if (hasResolvedSequence)
                pending.RemoveAll(s => !NetworkSequence.IsNewer(s.sequence, resolvedSequence));
            var state = authoritative;
            foreach (var shot in pending)
            {
                double time = WeaponFireClock.ShotTime(shot.time,
                    state.hasShot ? state.lastShotTime + interval : 0, interval, shot.continuousAuto);
                state.Fire(profile, time, interval, shot.context, shot.seed);
            }
            State = state;
        }

        public void ClearPending() => pending.Clear();
    }

    public struct WeaponStabilityContext
    {
        public float normalizedSpeed;
        public bool grounded, sprinting, aimed;
    }

    /// <summary>
    /// The transport reports only its latest round trip, and a hitch on either peer inflates that sample for as long
    /// as nothing reliable is sent. Keep the smallest of the last three. One reading alone may be that hitch, so
    /// cap it: 190 ms is the most that still keeps a hitched first shot within the server's two future ticks.
    /// </summary>
    public struct RoundTripFilter
    {
        private const ulong UnprovenLimitMs = 190;
        private ulong newest, middle, oldest;
        private int count;

        public ulong Add(ulong rttMs)
        {
            if (count == 0 || rttMs != newest)
            {
                oldest = count > 1 ? middle : rttMs;
                middle = count > 0 ? newest : rttMs;
                newest = rttMs;
                count = System.Math.Min(count + 1, 3);
            }
            ulong smallest = System.Math.Min(newest, System.Math.Min(middle, oldest));
            return count < 2 ? System.Math.Min(smallest, UnprovenLimitMs) : smallest;
        }
    }

    public static class WeaponFireClock
    {
        // NGO's two clocks have different offsets. Remove the local buffer and cap
        // the result by the buffered server clock plus measured one-way latency.
        public static int EstimateRemoteTick(int server, int local, ulong rttMs, int rate,
            double serverBuffer, double localBuffer, int confirmedTick)
        {
            int localEstimate = local - (int)System.Math.Round(localBuffer * rate);
            int measured = server + (int)System.Math.Floor((serverBuffer + System.Math.Min(rttMs, 500UL) / 2000d) * rate);
            return System.Math.Max(System.Math.Max(server, confirmedTick), System.Math.Min(localEstimate, measured));
        }

        // Rounds fired on time can arrive together. Hold each until the weapon is ready, so none fires faster than
        // the weapon allows, but no longer than the server may look back for its target.
        public static bool CanWait(double now, double deadline)
            => deadline > now && deadline - now <= NetworkHardeningRuntime.Current.MaxRewindSeconds;

        // Keep sub-frame lateness from accumulating; a missed interval never banks extra shots.
        public static double ShotTime(double now, double deadline, float interval, bool continuousAuto)
            => continuousAuto && deadline > 0 && now - deadline < interval
                ? deadline : System.Math.Max(now, deadline);
    }
}
