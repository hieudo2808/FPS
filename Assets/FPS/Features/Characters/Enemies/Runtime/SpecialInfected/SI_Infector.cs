using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using System.Collections;
using UnityEngine.AI;

namespace FPS
{
    public enum InfectorState
    {
        Search,
        Stalk,
        Approach,
        Implant,
        Retreat,
        Cooldown,
        Dead
    }

    /// <summary>The Infector: its authored numbers, its state and its decisions. The rules live in the Infector* helpers.</summary>
    public class SI_Infector : SpecialInfectedBase
    {
        private const float DefaultRunSpeed = 5.75f;

        [Header("Infector Combat Settings")]
        [SerializeField] private float implantDamage = 15f;
        [SerializeField] private float implantInfectionAmount = 35f;
        [SerializeField] private float implantRange = 2.2f;
        [SerializeField] private float implantCooldown = 12f;
        [SerializeField] private float retreatDuration = 8f;
        [SerializeField] private float retreatDistance = 12f;
        [SerializeField] private float stalkDistance = 8f;
        [SerializeField] private LayerMask visibilityMask = Physics.DefaultRaycastLayers;

        [Header("Audio")]
        [SerializeField] private AudioClip stalkHissSound;
        [SerializeField] private AudioClip implantWindupSound;
        [SerializeField] private AudioClip implantStabSound;
        [SerializeField] private AudioClip roarSound;
        [SerializeField] private AudioClip acquisitionOverride;
        [SerializeField] private AudioClip approachOverride;
        [SerializeField] private AudioClip deathOverride;
        [SerializeField] private float audioVolume = 1f;

        protected override AudioClip DeathClipOverride => deathOverride;

        internal enum WarningCue : byte { Acquisition, Approach }

        private static readonly int AnimRoar = Animator.StringToHash("Roar");

        private InfectorPrey prey;
        private InfectorImplant implant;
        private InfectorHits hits;
        private InfectorRetreat retreat;
        private InfectorVoice sounds;
        public InfectorPrey Prey => prey ??= new InfectorPrey(this);
        public InfectorImplant Implant => implant ??= new InfectorImplant(this);
        public InfectorHits Hits => hits ??= new InfectorHits(this);
        public InfectorRetreat Retreat => retreat ??= new InfectorRetreat(this);
        public InfectorVoice Sounds => sounds ??= new InfectorVoice(this);

        private InfectorState currentInfectorState = InfectorState.Search;
        private float stateStartTime;

        internal float RetreatDistance => retreatDistance;
        internal LayerMask VisibilityMask => visibilityMask;
        internal AudioClip StalkHissSound => stalkHissSound;
        internal AudioClip ImplantWindupSound => implantWindupSound;
        internal AudioClip ImplantStabSound => implantStabSound;
        internal AudioClip RoarSound => roarSound;
        internal AudioClip AcquisitionOverride => acquisitionOverride;
        internal AudioClip ApproachOverride => approachOverride;
        internal float AudioVolume => audioVolume;

        public InfectorState CurrentState => currentInfectorState;
        public float EffectiveImplantDamage => ScaleDamage(implantDamage);
        public float ImplantInfectionAmount => implantInfectionAmount;
        public float EffectiveImplantInfectionAmount => ScaleStatus(implantInfectionAmount);
        public float ImplantRange => implantRange;
        public float RetreatDuration => retreatDuration;
        public bool IsPerformingImplant => Implant.IsPerforming;
        public bool LastRetreatSucceeded => Retreat.LastSucceeded;
        public override bool TryGetPressureThreat(out Transform target)
        {
            target = Prey.Current;
            return CanReportPressure(target, currentInfectorState == InfectorState.Implant,
                currentInfectorState == InfectorState.Approach || currentInfectorState == InfectorState.Stalk);
        }

        protected override bool UsesGenericServerBrain => false;
        protected override bool AutoTriggerPrimaryAbility => false;
        protected override bool PreserveAuthoredAgentSettings => true;

        public override void ResetAI()
        {
            Implant.Cancel();
            abilityCooldown = implantCooldown;
            base.ResetAI();
            currentInfectorState = InfectorState.Search;
            Prey.Clear();
            Retreat.Reset();
            if (agent != null && agent.enabled)
                agent.speed = DefaultRunSpeed;
        }

        protected override void TickCustomServerBrain()
        {
            switch (currentInfectorState)
            {
                case InfectorState.Search:
                    UpdateSearchState();
                    break;
                case InfectorState.Stalk:
                    UpdateStalkState();
                    break;
                case InfectorState.Approach:
                    UpdateApproachState();
                    break;
                case InfectorState.Implant:
                    if (Implant.ChasesDuringWindup && Prey.IsValid()) TrySubmitAgentDestination(Prey.Current.position);
                    break;
                case InfectorState.Retreat:
                    Retreat.Tick();
                    break;
                case InfectorState.Cooldown:
                    UpdateCooldownState();
                    break;
            }
        }

        private void UpdateSearchState()
        {
            Prey.PickBest();
            if (Prey.Current == null)
                return;

            currentInfectorState = InfectorState.Stalk;
            stateStartTime = Time.time;
            TrySetAnimatorTrigger(AnimRoar);
            BroadcastWarning(WarningCue.Acquisition);
        }

        private void UpdateStalkState()
        {
            if (!Prey.IsValid())
            {
                currentInfectorState = InfectorState.Search;
                return;
            }

            float distance = Vector3.Distance(transform.position, Prey.Current.position);
            if (agent != null)
                agent.speed = DefaultRunSpeed * 0.85f;
            TrySubmitAgentDestination(Prey.Current.position);

            if (distance <= stalkDistance || Time.time - stateStartTime > 2.5f)
            {
                currentInfectorState = InfectorState.Approach;
                stateStartTime = Time.time;
                BroadcastWarning(WarningCue.Approach);
            }
        }

        private void BroadcastWarning(WarningCue cue)
        {
            if (IsSpawned)
                PlayWarningClientRpc(cue);
            else if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
                Sounds.PlayWarning(cue);
        }

        [ClientRpc]
        private void PlayWarningClientRpc(WarningCue cue) => Sounds.PlayWarning(cue);

        internal AudioClip ResolveWarningClip(WarningCue cue) => Sounds.ResolveWarningClip(cue);

        private void UpdateApproachState()
        {
            if (!Prey.IsValid())
            {
                currentInfectorState = InfectorState.Search;
                return;
            }

            if (agent != null)
                agent.speed = DefaultRunSpeed;
            TrySubmitAgentDestination(Prey.Current.position);

            if (Vector3.Distance(transform.position, Prey.Current.position) <= implantRange
                && abilityReady
                && !IsPerformingImplant)
            {
                StartImplantAttack();
            }
        }

        private void StartImplantAttack()
        {
            if (IsPerformingImplant || !CanRunServerLogic())
                return;

            currentInfectorState = InfectorState.Implant;
            Implant.Begin();
        }

        internal void StartAbilityCooldown() => lastAbilityTime = Time.time;

        internal void BeginRetreat()
        {
            currentInfectorState = InfectorState.Retreat;
            Retreat.Begin();
        }

        internal void ReturnToStalk()
        {
            currentInfectorState = InfectorState.Stalk;
            stateStartTime = Time.time;
            if (!Prey.IsValid())
                Prey.PickBest();
        }

        internal void EnterCooldown()
        {
            currentInfectorState = InfectorState.Cooldown;
            stateStartTime = Time.time;
            if (IsAgentReady())
            {
                agent.ResetPath();
                ResumeAgentMotion();
            }
        }

        private void UpdateCooldownState()
        {
            if (abilityReady)
                currentInfectorState = InfectorState.Search;
        }

        public override void UseAbility()
        {
            if (CanUseAbility())
                StartImplantAttack();
        }

        protected override bool CanUseAbility()
        {
            return currentInfectorState == InfectorState.Approach
                && !IsPerformingImplant
                && abilityReady
                && Prey.IsValid()
                && Vector3.Distance(transform.position, Prey.Current.position) <= implantRange;
        }

        protected override void OnReplicatedSpecialAbilityStarted(int elapsedTicks) => Implant.Present(elapsedTicks);

        protected override void OnReplicatedSpecialAbilityEnded() => Implant.EndPresentation();

        public override void OnDeath()
        {
            if (currentInfectorState == InfectorState.Dead)
                return;

            Implant.Cancel();
            currentInfectorState = InfectorState.Dead;
            base.OnDeath();
        }

        public override void OnNetworkDespawn()
        {
            Implant.Cancel();
            base.OnNetworkDespawn();
        }

        protected override float CalculateVisualMoveSpeed() => base.CalculateVisualMoveSpeed();

        protected override Vector3 GetLookDirection()
        {
            if (currentInfectorState == InfectorState.Implant && Prey.Current != null)
                return Prey.Current.position - transform.position;
            return base.GetLookDirection();
        }

        protected override bool ShouldRotateForPresentation()
        {
            return currentInfectorState != InfectorState.Search
                && currentInfectorState != InfectorState.Dead;
        }

        protected override EnemyLocomotionState ResolveReplicatedLocomotion()
        {
            return currentInfectorState switch
            {
                InfectorState.Stalk => EnemyLocomotionState.Moving,
                InfectorState.Approach => EnemyLocomotionState.Moving,
                InfectorState.Retreat => EnemyLocomotionState.Moving,
                InfectorState.Implant => EnemyLocomotionState.Attacking,
                InfectorState.Dead => EnemyLocomotionState.Dead,
                _ => EnemyLocomotionState.Idle
            };
        }

        /// <summary>It comes while anyone standing can still be infected further, however sick the rest of the squad is.</summary>
        public override bool ShouldSpawnForTeam(IReadOnlyList<PlayerProfile> profiles) =>
            profiles != null && profiles.Any(profile => InfectorPrey.IsLiving(profile)
                && profile.cachedInfection != null && profile.cachedInfection.CurrentStage < InfectionStage.Sepsis);
    }

    /// <summary>The Infector's sounds: its warnings, the implant wind-up and the stab.</summary>
    public sealed class InfectorVoice
    {
        private readonly SI_Infector infector;

        public InfectorVoice(SI_Infector infector) => this.infector = infector;

        internal AudioClip ResolveWarningClip(SI_Infector.WarningCue cue) => cue switch
        {
            SI_Infector.WarningCue.Acquisition => infector.AcquisitionOverride != null ? infector.AcquisitionOverride : infector.RoarSound,
            SI_Infector.WarningCue.Approach => infector.ApproachOverride != null ? infector.ApproachOverride : infector.StalkHissSound,
            _ => null
        };

        internal void PlayWarning(SI_Infector.WarningCue cue)
        {
            AudioClip clip = ResolveWarningClip(cue);
            if (cue == SI_Infector.WarningCue.Acquisition)
                infector.Presentation.PlaySound(clip, 4f, 35f, infector.AudioVolume);
            else if (cue == SI_Infector.WarningCue.Approach)
                infector.Presentation.PlaySound(clip, 2f, 20f, infector.AudioVolume * 0.7f);
        }

        public void PlayWindup() => infector.Presentation.PlaySound(infector.ImplantWindupSound, 2f, 15f, infector.AudioVolume);

        public void PlayStab() => infector.Presentation.PlaySound(infector.ImplantStabSound, 2f, 15f, infector.AudioVolume);
    }

    /// <summary>Runs the implant: wind-up, stab, recovery and how other machines show it.</summary>
    public sealed class InfectorImplant
    {
        private const float ImplantActionDuration = 1.625f;
        private static readonly int AnimAttack = Animator.StringToHash("Attack");
        private static readonly EnemyActionTiming ImplantTiming = new(
            EnemyActionType.Implant,
            0.5f,
            ImplantActionDuration,
            ImplantActionDuration);

        private readonly SI_Infector infector;

        public InfectorImplant(SI_Infector infector) => this.infector = infector;

        private bool isPerforming;
        private bool windingUp;
        private EnemyMotionLockHandle implantMotionLock;
        private Coroutine activeImplantRoutine;
        private Coroutine activePresentationRoutine;

        public bool IsPerforming => isPerforming;
        /// <summary>The stab winds up on the run and plants the body only once it lands.</summary>
        public bool ChasesDuringWindup => isPerforming && windingUp;

        public void Begin() => activeImplantRoutine = infector.StartCoroutine(Routine());

        private IEnumerator Routine()
        {
            isPerforming = true;
            windingUp = true;
            infector.StartAbilityCooldown();
            infector.Presentation.SetTrigger(AnimAttack);
            infector.Sounds.PlayWindup();

            double now = GameplayClock.Now(infector.NetworkManager);
            infector.Replication.StartSpecialAction(EnemySpecialActionKind.Primary, now + ImplantTiming.PresentationSeconds);

            yield return new WaitForSeconds(ImplantTiming.ImpactSeconds);
            windingUp = false;
            infector.Sounds.PlayStab();
            infector.Hits.LandImplant();

            float recovery = ImplantTiming.MotionLockSeconds - ImplantTiming.ImpactSeconds;
            if (recovery > 0f)
            {
                implantMotionLock = infector.AcquireMotionLock(recovery);
                yield return new WaitForSeconds(recovery);
            }

            infector.ReleaseMotionLock(implantMotionLock);
            implantMotionLock = default;
            isPerforming = false;
            activeImplantRoutine = null;
            infector.Replication.EndSpecialAction();
            infector.BeginRetreat();
        }

        public void Cancel()
        {
            if (activeImplantRoutine != null)
            {
                infector.StopCoroutine(activeImplantRoutine);
                activeImplantRoutine = null;
            }
            if (activePresentationRoutine != null)
            {
                infector.StopCoroutine(activePresentationRoutine);
                activePresentationRoutine = null;
            }

            infector.ReleaseMotionLock(implantMotionLock);
            implantMotionLock = default;
            infector.Replication.EndSpecialAction();
            isPerforming = false;
            windingUp = false;
        }

        public void Present(int elapsedTicks)
        {
            isPerforming = true;
            infector.Presentation.SetTrigger(AnimAttack);

            float elapsedSeconds = elapsedTicks / (float)GetPresentationTickRate();
            if (elapsedSeconds < ImplantTiming.ImpactSeconds)
                infector.Sounds.PlayWindup();

            if (activePresentationRoutine != null)
                infector.StopCoroutine(activePresentationRoutine);
            activePresentationRoutine = infector.StartCoroutine(PresentReplicatedImpact(elapsedSeconds));
        }

        public void EndPresentation()
        {
            isPerforming = false;
            if (activePresentationRoutine != null)
            {
                infector.StopCoroutine(activePresentationRoutine);
                activePresentationRoutine = null;
            }
        }

        private IEnumerator PresentReplicatedImpact(float elapsedSeconds)
        {
            float remaining = Mathf.Max(0f, ImplantTiming.ImpactSeconds - elapsedSeconds);
            if (remaining > 0f)
                yield return new WaitForSeconds(remaining);

            if (elapsedSeconds <= ImplantTiming.PresentationSeconds)
                infector.Sounds.PlayStab();
            activePresentationRoutine = null;
        }

        private int GetPresentationTickRate()
        {
            return infector.NetworkManager != null && infector.NetworkManager.NetworkConfig != null
                ? Mathf.Max(1, (int)infector.NetworkManager.NetworkConfig.TickRate)
                : NetworkGameplayPolicy.SimulationHz;
        }
    }

    /// <summary>Decides whether the implant reaches the survivor, and lands its damage and infection.</summary>
    public sealed class InfectorHits
    {
        private const float ImplantArcDegrees = 120f;
        private static readonly RaycastHit[] impactHits = new RaycastHit[24];

        private readonly SI_Infector infector;

        public InfectorHits(SI_Infector infector) => this.infector = infector;

        public void LandImplant()
        {
            if (!CanImpactCurrentTarget())
                return;

            float damage = infector.EffectiveImplantDamage;
            float infectionAmount = infector.EffectiveImplantInfectionAmount;
            PlayerHealth playerHealth = infector.Prey.Profile?.cachedHealth;
            if (playerHealth == null)
                infector.Prey.Current.TryGetComponent(out playerHealth);
            playerHealth?.TakeDamage(new DamageInfo(damage, damageType: DamageType.Melee, sourcePosition: infector.transform.position));

            PlayerInfectionController infection = infector.Prey.Profile?.cachedInfection;
            if (infection == null)
                infector.Prey.Current.TryGetComponent(out infection);
            if (infection != null)
            {
                infection.AddInfectionServer(infectionAmount);
            }
            GameLog.Info(() => $"[Infector] Implant hit: damage={damage:F1}, infection={infectionAmount:F1}");
        }

        private bool CanImpactCurrentTarget()
        {
            return infector.Prey.IsValid()
                && CanImpactTarget(infector.transform, infector.Prey.Current, infector.ImplantRange, ImplantArcDegrees);
        }

        public static bool CanImpactTarget(Transform attacker, Transform target, float range, float arcDegrees)
        {
            if (attacker == null || target == null || range <= 0f)
                return false;

            Vector3 origin = attacker.position + Vector3.up;
            Vector3 targetPoint = target.position + Vector3.up;
            Vector3 toTarget = targetPoint - origin;
            if (toTarget.sqrMagnitude > range * range)
                return false;

            Vector3 flatForward = Vector3.ProjectOnPlane(attacker.forward, Vector3.up);
            Vector3 flatTarget = Vector3.ProjectOnPlane(toTarget, Vector3.up);
            if (flatTarget.sqrMagnitude > 0.0001f
                && Vector3.Angle(flatForward, flatTarget) > arcDegrees * 0.5f)
            {
                return false;
            }

            // The attacking arms can cross this ray at the impact frame. Ignore only
            // the attacker's own hierarchy, preserving walls and intervening actors.
            int count = Physics.RaycastNonAlloc(origin, toTarget.normalized, impactHits, toTarget.magnitude,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var hits = impactHits;
            if (count == hits.Length)
            {
                hits = Physics.RaycastAll(origin, toTarget.normalized, toTarget.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                count = hits.Length;
            }
            float closest = float.PositiveInfinity;
            bool visible = true;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (hit.distance >= closest || hit.collider.transform.IsChildOf(attacker)) continue;
                closest = hit.distance;
                visible = hit.collider.transform.IsChildOf(target);
            }
            return visible;
        }
    }

    /// <summary>Runs from the survivors after an implant until nobody has seen the Infector for a moment.</summary>
    public sealed class InfectorRetreat
    {
        private const float DefaultRetreatSpeed = 6.2f;
        private const float HiddenConfirmationDuration = 1.5f;
        private const float RetreatReplanInterval = 1f / 3f;

        private readonly SI_Infector infector;

        public InfectorRetreat(SI_Infector infector) => this.infector = infector;

        private readonly SpecialEscapePlanner escapePlanner = new();
        private float retreatStartedAt;
        private float hiddenSince = -1f;
        private float nextRetreatPlanTime;
        private Vector3 lastRetreatDestination;
        private bool lastRetreatSucceeded;

        public bool LastSucceeded => lastRetreatSucceeded;

        public void Reset()
        {
            retreatStartedAt = 0f;
            hiddenSince = -1f;
            nextRetreatPlanTime = 0f;
            lastRetreatDestination = Vector3.zero;
            lastRetreatSucceeded = false;
        }

        public void Begin()
        {
            retreatStartedAt = Time.time;
            hiddenSince = -1f;
            nextRetreatPlanTime = 0f;
            lastRetreatSucceeded = false;
            if (infector.NavigationAgent != null)
                infector.NavigationAgent.speed = DefaultRetreatSpeed;
            Replan(true);
        }

        public void Tick()
        {
            IReadOnlyList<PlayerProfile> observers = InfectorPrey.Observers();
            bool visible = SpecialEscapePlanner.IsVisibleToAnyLivingPlayer(
                infector.transform.position + Vector3.up * 0.9f,
                observers,
                infector.VisibilityMask);

            if (visible)
            {
                hiddenSince = -1f;
                Replan(false);
            }
            else
            {
                if (hiddenSince < 0f)
                    hiddenSince = Time.time;
                if (Time.time - hiddenSince >= HiddenConfirmationDuration)
                {
                    lastRetreatSucceeded = true;
                    infector.EnterCooldown();
                    return;
                }
            }

            NavMeshAgent agent = infector.NavigationAgent;
            bool pathFinished = !infector.Motor.IsReady()
                || !agent.hasPath
                || agent.pathStatus != NavMeshPathStatus.PathComplete
                || agent.remainingDistance <= Mathf.Max(agent.stoppingDistance + 0.2f, 0.4f);
            if (pathFinished)
                Replan(false);

            if (Time.time - retreatStartedAt >= Mathf.Max(8f, infector.RetreatDuration))
                Fail();
        }

        private void Fail()
        {
            lastRetreatSucceeded = false;
            hiddenSince = -1f;
            infector.ReturnToStalk();
        }

        private void Replan(bool force)
        {
            if (!force && Time.time < nextRetreatPlanTime)
                return;

            nextRetreatPlanTime = Time.time + RetreatReplanInterval;
            IReadOnlyList<PlayerProfile> observers = InfectorPrey.Observers();
            if (!escapePlanner.TryPlan(
                    infector.NavigationAgent,
                    infector.transform.position,
                    ResolveFleeDirection(observers),
                    observers,
                    infector.RetreatDistance,
                    infector.VisibilityMask,
                    lastRetreatDestination,
                    out SpecialEscapePlan plan))
            {
                return;
            }

            lastRetreatDestination = plan.Destination;
            infector.Motor.Resume();
            infector.Motor.TrySubmitDestination(plan.Destination);
        }

        private Vector3 ResolveFleeDirection(IReadOnlyList<PlayerProfile> observers)
        {
            Vector3 center = Vector3.zero;
            int count = 0;
            if (observers != null)
            {
                for (int i = 0; i < observers.Count; i++)
                {
                    PlayerProfile profile = observers[i];
                    if (!InfectorPrey.IsLiving(profile))
                        continue;
                    center += profile.playerTransform.position;
                    count++;
                }
            }

            if (count > 0)
                return infector.transform.position - center / count;
            return infector.Prey.Current != null
                ? infector.transform.position - infector.Prey.Current.position
                : -infector.transform.forward;
        }
    }

    /// <summary>Picks which survivor the Infector hunts and remembers who it is.</summary>
    public sealed class InfectorPrey
    {
        private readonly SI_Infector infector;

        public InfectorPrey(SI_Infector infector) => this.infector = infector;

        private Transform current;
        private PlayerProfile profile;

        public Transform Current => current;
        public PlayerProfile Profile => profile;

        public void Clear()
        {
            current = null;
            profile = null;
        }

        public void PickBest()
        {
            IReadOnlyList<PlayerProfile> profiles = Observers();
            PlayerProfile bestProfile = null;
            float highestScore = float.MinValue;
            if (profiles != null)
            {
                for (int i = 0; i < profiles.Count; i++)
                {
                    PlayerProfile candidate = profiles[i];
                    if (!IsLiving(candidate))
                        continue;

                    float score = CalculateScore(candidate);
                    if (score > highestScore)
                    {
                        highestScore = score;
                        bestProfile = candidate;
                    }
                }
            }

            profile = bestProfile;
            current = bestProfile?.playerTransform;
        }

        public float CalculateScore(PlayerProfile profile)
        {
            if (profile?.playerTransform == null)
                return float.MinValue;

            float distance = Vector3.Distance(infector.transform.position, profile.playerTransform.position);
            float distanceScore = Mathf.Clamp01(1f - distance / 40f) * 2f;
            float isolationScore = profile.isIsolated ? 2f : 0f;
            float healthScore = Mathf.Clamp01(1f - profile.currentHealth / 100f) * 0.8f;
            float reloadScore = profile.isReloading ? 0.6f : 0f;
            float ammoScore = Mathf.Clamp01(1f - profile.currentAmmoPercent) * 0.3f;
            float campingScore = profile.isCamping && CampaignMissionController.Instance?.IsFinale != true ? 0.4f : 0f;
            float infectedPenalty = 0f;

            PlayerInfectionController infection = profile.cachedInfection;
            if (infection == null && profile.playerTransform != null)
                profile.playerTransform.TryGetComponent(out infection);
            if (infection != null && infection.IsInfected)
                infectedPenalty = 3f * infection.CurrentInfection / 100f;

            float teammateClosenessPenalty = profile.distanceToNearestAlly < 4f ? 0.8f : 0f;
            if (profile.cachedHealth != null && AIDirector.Instance != null && AIDirector.Instance.Overloaded(profile.cachedHealth, 0))
                return distanceScore - infectedPenalty - teammateClosenessPenalty;
            return distanceScore + isolationScore + healthScore + reloadScore + ammoScore
                + campingScore - infectedPenalty - teammateClosenessPenalty;
        }

        public bool IsValid()
        {
            return IsLiving(profile)
                && profile.playerTransform == current;
        }

        public static bool IsLiving(PlayerProfile profile)
        {
            if (profile?.playerTransform == null || !profile.playerTransform.gameObject.activeInHierarchy)
                return false;
            PlayerHealth health = profile.cachedHealth;
            if (health == null)
                profile.playerTransform.TryGetComponent(out health);
            return health != null && !health.IsDead && health.LifeState == PlayerLifeState.Alive;
        }

        public static IReadOnlyList<PlayerProfile> Observers()
        {
            return PlayerProfiler.Instance != null ? PlayerProfiler.Instance.AllProfiles : null;
        }
    }
}
