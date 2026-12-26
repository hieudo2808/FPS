using System.Collections.Generic;
using System.Collections;
using System;
using UnityEngine;

namespace FPS
{
    public enum ScreamerState
    {
        DetectTeam,
        SeekCover,
        Scream,
        Relocate,
        Dead
    }

    public class SI_Screamer : SpecialInfectedBase
    {
        private const float ScreamActionDuration = 2.783f;
        private const float PlannerInterval = 1f / 3f;

        [Header("Screamer Settings")]
        [SerializeField] private float detectionDistance = 30f;
        [SerializeField] private float escapeDistance = 14f;
        [SerializeField] private float destinationTolerance = 0.7f;
        [SerializeField] private LayerMask visibilityMask = Physics.DefaultRaycastLayers;

        [Header("Audio")]
        [SerializeField] private AudioClip screamSound;
        [SerializeField] private AudioClip screamOverride;
        [SerializeField] private AudioClip attackOverride;
        [SerializeField] private AudioClip deathOverride;
        [SerializeField] private float screamVolume = 1f;

        protected override AudioClip AttackClipOverride => attackOverride;
        protected override AudioClip DeathClipOverride => deathOverride;
        private AudioClip ScreamClip => screamOverride != null ? screamOverride : screamSound;

        private static readonly int ScreamTrigger = Animator.StringToHash("Scream");
        private static readonly EnemyActionTiming ScreamTiming = new(
            EnemyActionType.Scream,
            ScreamActionDuration,
            ScreamActionDuration,
            ScreamActionDuration);

        private readonly SpecialEscapePlanner escapePlanner = new();
        private ScreamerState screamerState = ScreamerState.DetectTeam;
        private bool isScreaming;
        private float nextPlanTime;
        private Vector3 currentDestination;
        private Vector3 recentDestination;
        private EnemyMotionLockHandle screamMotionLock;
        private Coroutine screamRoutine;

        public override bool TryGetPressureThreat(out Transform target)
        {
            target = null;
            return false; // Screams affect pacing through crescendo and summoned enemies.
        }

        protected override bool UsesGenericServerBrain => false;
        protected override bool AutoTriggerPrimaryAbility => false;
        protected override bool PreserveAuthoredAgentSettings => true;

        public override void ResetAI()
        {
            CancelScream();
            base.ResetAI();
            screamerState = ScreamerState.DetectTeam;
            isScreaming = false;
            nextPlanTime = 0f;
            currentDestination = Vector3.zero;
            recentDestination = Vector3.zero;
        }

        protected override void TickCustomServerBrain()
        {
            switch (screamerState)
            {
                case ScreamerState.DetectTeam:
                    DetectTeam();
                    break;
                case ScreamerState.SeekCover:
                    UpdateEscapeMovement(beginScreamAtDestination: true);
                    break;
                case ScreamerState.Relocate:
                    UpdateEscapeMovement(beginScreamAtDestination: false);
                    break;
            }
        }

        private void DetectTeam()
        {
            if (!abilityReady || !TryGetLivingTeam(out IReadOnlyList<PlayerProfile> observers))
                return;

            float nearestSqr = float.PositiveInfinity;
            Vector3 nearest = default;
            for (int i = 0; i < observers.Count; i++)
            {
                PlayerProfile profile = observers[i];
                if (!InfectorPrey.IsLiving(profile))
                    continue;
                float sqr = (profile.playerTransform.position - transform.position).sqrMagnitude;
                if (sqr >= nearestSqr)
                    continue;
                nearestSqr = sqr;
                nearest = profile.playerTransform.position;
            }

            if (nearestSqr > detectionDistance * detectionDistance)
            {
                // The director spawns up to 110 m away. Standing there it is never met, and holds back every later special.
                if (nearestSqr < float.PositiveInfinity && Time.time >= nextPlanTime)
                {
                    nextPlanTime = Time.time + PlannerInterval;
                    ResumeAgentMotion();
                    TrySubmitAgentDestination(nearest);
                }
                return;
            }

            EnterEscapeState(ScreamerState.SeekCover);
        }

        private void EnterEscapeState(ScreamerState nextState)
        {
            screamerState = nextState;
            nextPlanTime = 0f;
            currentDestination = Vector3.zero;
            PlanEscape(true);
        }

        private void UpdateEscapeMovement(bool beginScreamAtDestination)
        {
            if (!TryGetLivingTeam(out _))
            {
                screamerState = ScreamerState.DetectTeam;
                StopAgentMotion();
                return;
            }

            bool destinationReached = currentDestination != Vector3.zero
                && Vector3.Distance(transform.position, currentDestination) <= destinationTolerance;
            bool pathFailed = !IsAgentReady()
                || currentDestination == Vector3.zero
                || !agent.hasPath
                || agent.pathStatus != UnityEngine.AI.NavMeshPathStatus.PathComplete;

            // Keep the chosen cover while it is still cover. A fresh plan starts from wherever it stands now, so
            // planning again on the way moved the goal ahead of it forever: it ran off the map and never screamed.
            if (!destinationReached && Time.time >= nextPlanTime)
            {
                nextPlanTime = Time.time + PlannerInterval;
                if (pathFailed || SpecialEscapePlanner.IsVisibleToAnyLivingPlayer(
                        currentDestination + Vector3.up * 0.9f, PlayerProfiler.Instance.AllProfiles, visibilityMask))
                    PlanEscape(true);
            }

            if (!destinationReached)
                return;

            if (beginScreamAtDestination)
            {
                bool hiddenNow = !SpecialEscapePlanner.IsVisibleToAnyLivingPlayer(
                    transform.position + Vector3.up * 0.9f,
                    PlayerProfiler.Instance.AllProfiles,
                    visibilityMask);
                if (hiddenNow)
                    UseAbility();
                else
                    PlanEscape(false);
            }
            else
            {
                screamerState = ScreamerState.DetectTeam;
                StopAgentMotion();
            }
        }

        private void PlanEscape(bool force)
        {
            if (!force && Time.time < nextPlanTime)
                return;
            nextPlanTime = Time.time + PlannerInterval;

            IReadOnlyList<PlayerProfile> observers = PlayerProfiler.Instance?.AllProfiles;
            if (observers == null || observers.Count == 0)
                return;

            Vector3 teamCenter = Vector3.zero;
            int count = 0;
            for (int i = 0; i < observers.Count; i++)
            {
                if (!InfectorPrey.IsLiving(observers[i]))
                    continue;
                teamCenter += observers[i].playerTransform.position;
                count++;
            }
            if (count == 0)
                return;

            if (!escapePlanner.TryPlan(
                    agent,
                    transform.position,
                    transform.position - teamCenter / count,
                    observers,
                    escapeDistance,
                    visibilityMask,
                    recentDestination,
                    out SpecialEscapePlan plan))
            {
                return;
            }

            recentDestination = currentDestination;
            currentDestination = plan.Destination;
            ResumeAgentMotion();
            TrySubmitAgentDestination(currentDestination);
        }

        public override void UseAbility()
        {
            if (!CanRunServerLogic() || isScreaming || !abilityReady || screamerState != ScreamerState.SeekCover)
                return;

            screamRoutine = StartCoroutine(ScreamRoutine());
        }

        private IEnumerator ScreamRoutine()
        {
            isScreaming = true;
            screamerState = ScreamerState.Scream;
            lastAbilityTime = Time.time;
            screamMotionLock = AcquireMotionLock(ScreamTiming);

            double now = GameplayClock.Now(NetworkManager);
            SetSpecialAbilityReplicated(true, now + ScreamTiming.PresentationSeconds);
            TrySetAnimatorTrigger(ScreamTrigger);
            PlayLocalSound(ScreamClip, 4f, 60f, screamVolume);
            SpecialThreatSignal.Raise(transform.position, ScreamTiming.PresentationSeconds);

            yield return new WaitForSeconds(ScreamTiming.MotionLockSeconds);

            if (this == null || screamerState == ScreamerState.Dead)
                yield break;

            AIDirector.Instance?.RequestCrescendo(12f);
            ReleaseMotionLock(screamMotionLock);
            screamMotionLock = default;
            isScreaming = false;
            screamRoutine = null;
            SetSpecialAbilityReplicated(false);
            EnterEscapeState(ScreamerState.Relocate);
        }

        private void CancelScream()
        {
            if (screamRoutine != null)
            {
                StopCoroutine(screamRoutine);
                screamRoutine = null;
            }
            ReleaseMotionLock(screamMotionLock);
            screamMotionLock = default;
            isScreaming = false;
            ClearSpecialActionReplicated();
        }

        public override void OnDeath()
        {
            if (screamerState == ScreamerState.Dead)
                return;
            CancelScream();
            screamerState = ScreamerState.Dead;
            base.OnDeath();
        }

        public override void OnNetworkDespawn()
        {
            CancelScream();
            base.OnNetworkDespawn();
        }

        protected override void OnReplicatedSpecialAbilityStarted(int elapsedTicks)
        {
            isScreaming = true;
            screamerState = ScreamerState.Scream;
            TrySetAnimatorTrigger(ScreamTrigger);
            PlayLocalSound(ScreamClip, 4f, 60f, screamVolume);
            SpecialThreatSignal.Raise(transform.position, ScreamTiming.PresentationSeconds);
        }

        protected override void OnReplicatedSpecialAbilityEnded()
        {
            isScreaming = false;
        }

        protected override EnemyLocomotionState ResolveReplicatedLocomotion()
        {
            return screamerState switch
            {
                ScreamerState.SeekCover => EnemyLocomotionState.Moving,
                ScreamerState.Relocate => EnemyLocomotionState.Moving,
                ScreamerState.Scream => EnemyLocomotionState.Attacking,
                ScreamerState.Dead => EnemyLocomotionState.Dead,
                _ => EnemyLocomotionState.Idle
            };
        }

        private static bool TryGetLivingTeam(out IReadOnlyList<PlayerProfile> observers)
        {
            observers = PlayerProfiler.Instance?.AllProfiles;
            if (observers == null)
                return false;
            for (int i = 0; i < observers.Count; i++)
            {
                if (InfectorPrey.IsLiving(observers[i]))
                    return true;
            }
            return false;
        }
    }

    public static class SpecialThreatSignal
    {
        public static event Action<Vector3, float> Raised;

        public static void Raise(Vector3 worldPosition, float durationSeconds)
        {
            Raised?.Invoke(worldPosition, Mathf.Max(0.1f, durationSeconds));
        }
    }
}
