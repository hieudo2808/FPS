using UnityEngine;

namespace FPS
{
    /// <summary>Drives the animator and plays sounds at the body.</summary>
    public sealed class EnemyPresentation
    {
        private readonly EnemyAI ai;

        public EnemyPresentation(EnemyAI ai) => this.ai = ai;

        public static readonly int AnimSpeed = Animator.StringToHash("Speed");
        public static readonly int AnimLocomotionRate = Animator.StringToHash("LocomotionRate");
        public static readonly int AnimAttack = Animator.StringToHash("Attack");
        public static readonly int AnimDead = Animator.StringToHash("Die");
        public static readonly int DeathStateHash = Animator.StringToHash("Death");

        /// <summary>Animator layer that swings the upper body while the base layer keeps the legs running.</summary>
        public const string AttackLayer = "Attack";
        private static readonly int EmptyStateHash = Animator.StringToHash("Empty");

        /// <summary>Movement speed last shown on the server, also published to clients.</summary>
        public float Speed { get; private set; }

        public void ShowMovement(float speed)
        {
            Speed = speed;
            SetFloat(AnimSpeed, speed, 0.08f, Time.deltaTime);
            SetFloat(AnimLocomotionRate, ai.LocomotionCalibration.ResolvePlaybackRate(speed), 0.08f, Time.deltaTime);
        }

        public void Reset() => Speed = 0f;

        public void SetTrigger(int triggerHash)
        {
            // UnityEngine.Object can be a CLR-non-null destroyed/missing reference.
            // Use Unity's overloaded null check instead of the null-conditional operator.
            if (ai.BodyAnimator != null)
                ai.BodyAnimator.SetTrigger(triggerHash);
        }

        /// <summary>Drops the upper-body swing. The legs keep whatever the base layer is doing.</summary>
        public void CancelAttack()
        {
            Animator body = ai.BodyAnimator;
            if (body == null) return;
            body.ResetTrigger(AnimAttack);
            int layer = body.GetLayerIndex(AttackLayer);
            if (layer >= 0) body.CrossFadeInFixedTime(EmptyStateHash, 0.12f, layer);
        }

        public void SetFloat(
            int parameterHash,
            float value,
            float dampTime = 0f,
            float deltaTime = 0f)
        {
            if (ai.BodyAnimator == null)
                return;

            if (dampTime > 0f)
                ai.BodyAnimator.SetFloat(parameterHash, value, dampTime, deltaTime);
            else
                ai.BodyAnimator.SetFloat(parameterHash, value);
        }

        public void PlaySound(AudioClip clip, float minimumDistance, float maximumDistance, float volumeMultiplier)
        {
            AudioSource spatialAudio = clip != null ? ai.SpatialAudio : null;
            if (spatialAudio == null)
                return;

            spatialAudio.minDistance = Mathf.Max(0.01f, minimumDistance);
            spatialAudio.maxDistance = Mathf.Max(spatialAudio.minDistance + 0.01f, maximumDistance);
            spatialAudio.PlayOneShot(clip, Mathf.Clamp01(ai.SoundVolume * Mathf.Max(0f, volumeMultiplier)));
        }
    }
}
