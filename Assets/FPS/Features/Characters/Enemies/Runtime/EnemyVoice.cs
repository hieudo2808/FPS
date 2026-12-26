using System.Collections.Generic;
using UnityEngine;

namespace FPS
{
    /// <summary>
    /// An enemy's voice on every peer: idle growls while alive and near the listener, plus attack, pain and
    /// death calls driven by the replicated EnemyAI presentation. Purely cosmetic; the server never waits on it.
    /// SA plan A3: a growl when the enemy starts chasing, and running footsteps from only the nearest few
    /// runners on this peer, so a horde behind the player is heard without turning into noise.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyVoice : MonoBehaviour, IPoolResettable
    {
        [SerializeField] private SoundEvent idle;
        [SerializeField] private SoundEvent attack;
        [SerializeField] private SoundEvent hurt;
        [SerializeField] private SoundEvent death;
        [Tooltip("Growl when this enemy starts chasing (SA plan A3).")]
        [SerializeField] private SoundEvent aggro;
        [Tooltip("Running footstep; only the nearest few runners on this peer play it.")]
        [SerializeField] private SoundEvent footstep;
        [Tooltip("Seconds between idle growls (random in range).")]
        [SerializeField] private Vector2 idleInterval = new(4f, 9f);
        [Tooltip("Idle growls are skipped beyond this listener distance.")]
        [SerializeField, Min(1f)] private float idleRange = 22f;
        [Tooltip("Minimum seconds between two pain calls from this enemy.")]
        [SerializeField, Min(0f)] private float hurtCooldown = 0.7f;
        [Tooltip("Chase growls are skipped beyond this listener distance.")]
        [SerializeField, Min(1f)] private float aggroRange = 30f;
        [Tooltip("Minimum seconds between two chase growls from this enemy.")]
        [SerializeField, Min(0f)] private float aggroCooldown = 8f;

        public const int AudibleRunners = 4;
        const float StrideMetres = 1.4f;
        const float RunningSpeed = 1f;
        static readonly List<EnemyVoice> runners = new();
        static readonly HashSet<EnemyVoice> audibleRunners = new();
        static readonly List<float> runnerDistances = new();
        static readonly List<int> nearestRunners = new();
        static float nextBudget;

        private EnemyAI enemy;
        private float nextIdle;
        private float nextHurt;
        private AudioVoice current;
        private EnemyLocomotionState lastLocomotion;
        private float nextAggro;
        // Started chasing out of earshot: the growl waits until the enemy comes into range.
        private bool aggroPending;
        private float nextStep;
        private float speed;
        private Vector3 lastPosition;

        public SoundEvent Idle => idle;
        public SoundEvent Attack => attack;
        public SoundEvent Hurt => hurt;
        public SoundEvent Death => death;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRunners()
        {
            runners.Clear();
            audibleRunners.Clear();
            nextBudget = 0f;
        }

        private void Awake() => enemy = GetComponent<EnemyAI>();

        private void OnEnable()
        {
            ScheduleIdle(0.5f);
            ResetChase();
        }

        private void OnDisable() => runners.Remove(this);

        public void ResetForPool()
        {
            GameAudio.Stop(current, 0f);
            current = default;
            nextHurt = 0f;
            ScheduleIdle(0.5f);
            ResetChase();
        }

        private void ResetChase()
        {
            lastLocomotion = EnemyLocomotionState.Idle;
            nextAggro = nextStep = 0f;
            aggroPending = false;
            speed = 0f;
            lastPosition = transform.position;
            runners.Remove(this);
        }

        private void ScheduleIdle(float minimum)
            => nextIdle = Time.time + Mathf.Max(minimum, Random.Range(idleInterval.x, idleInterval.y));

        private void Update()
        {
            UpdateChase();
            if (idle == null || Time.time < nextIdle || !GameAudio.CanPlay) return;
            ScheduleIdle(1f);
            if (enemy != null && enemy.PresentsDead) return;
            if (!GameAudio.TryGetListenerPosition(out Vector3 listener)
                || (listener - transform.position).sqrMagnitude > idleRange * idleRange) return;
            if (!GameAudio.IsPlaying(current)) current = GameAudio.Play(idle, Mouth, 1f, transform);
        }

        private void UpdateChase()
        {
            if (enemy == null || !GameAudio.CanPlay) return;
            EnemyLocomotionState locomotion = enemy.PresentedLocomotion;
            if (locomotion != EnemyLocomotionState.Moving) aggroPending = false;
            else if (lastLocomotion == EnemyLocomotionState.Idle) aggroPending = true;
            if (aggroPending) PlayAggro();
            lastLocomotion = locomotion;

            // Measured here rather than read from the server, so host and clients hear the pace they see.
            float dt = Time.deltaTime;
            Vector3 position = transform.position;
            if (dt > 0f)
            {
                float raw = Mathf.Min((position - lastPosition).magnitude / dt, 12f);
                speed = Mathf.Lerp(speed, raw, 1f - Mathf.Exp(-10f * dt));
            }
            lastPosition = position;

            bool running = footstep != null && locomotion == EnemyLocomotionState.Moving && speed > RunningSpeed;
            if (!running)
            {
                runners.Remove(this);
                return;
            }
            if (!runners.Contains(this)) runners.Add(this);
            RefreshAudibleRunners();
            if (!audibleRunners.Contains(this) || Time.time < nextStep) return;
            nextStep = Time.time + StepInterval(speed);
            GameAudio.Play(footstep, position, 1f, transform);
        }

        private void PlayAggro()
        {
            if (aggro == null || Time.time < nextAggro) return;
            if (!GameAudio.TryGetListenerPosition(out Vector3 listener)
                || (listener - transform.position).sqrMagnitude > aggroRange * aggroRange) return;
            aggroPending = false;
            nextAggro = Time.time + aggroCooldown;
            Interrupt();
            current = GameAudio.Play(aggro, Mouth, 1f, transform);
            ScheduleIdle(3f);
        }

        static void RefreshAudibleRunners()
        {
            if (Time.time < nextBudget) return;
            nextBudget = Time.time + 0.25f;
            audibleRunners.Clear();
            if (!GameAudio.TryGetListenerPosition(out Vector3 listener)) return;
            runnerDistances.Clear();
            foreach (EnemyVoice runner in runners)
                runnerDistances.Add((runner.transform.position - listener).sqrMagnitude);
            SelectNearest(runnerDistances, AudibleRunners, nearestRunners);
            foreach (int index in nearestRunners) audibleRunners.Add(runners[index]);
        }

        /// <summary>Indices of the <paramref name="count"/> smallest distances, nearest first.</summary>
        public static void SelectNearest(IReadOnlyList<float> sqrDistances, int count, List<int> result)
        {
            result.Clear();
            for (int i = 0; i < sqrDistances.Count; i++)
            {
                int at = result.Count;
                while (at > 0 && sqrDistances[result[at - 1]] > sqrDistances[i]) at--;
                if (at >= count) continue;
                result.Insert(at, i);
                if (result.Count > count) result.RemoveAt(count);
            }
        }

        /// <summary>Seconds between footfalls: one stride per step, clamped to a believable run or walk.</summary>
        public static float StepInterval(float metresPerSecond) =>
            Mathf.Clamp(StrideMetres / Mathf.Max(metresPerSecond, 0.01f), 0.28f, 0.6f);

        private Vector3 Mouth => transform.position + Vector3.up * 1.6f;

        /// <summary>Returns false when this enemy has no attack voice, so the caller can use its own clip.</summary>
        public bool PlayAttack()
        {
            if (attack == null) return false;
            Interrupt();
            current = GameAudio.Play(attack, Mouth, 1f, transform);
            ScheduleIdle(2f);
            return true;
        }

        public bool PlayHurt()
        {
            if (hurt == null || Time.time < nextHurt) return hurt != null;
            nextHurt = Time.time + hurtCooldown;
            Interrupt();
            current = GameAudio.Play(hurt, Mouth, 1f, transform);
            ScheduleIdle(2f);
            return true;
        }

        public bool PlayDeath()
        {
            if (death == null) return false;
            Interrupt();
            current = GameAudio.Play(death, Mouth);
            nextIdle = float.PositiveInfinity;
            return true;
        }

        // One mouth: a new call cuts the growl that is still going.
        private void Interrupt() => GameAudio.Stop(current, 0.06f);
    }
}
