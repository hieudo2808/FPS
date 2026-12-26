using System.Collections.Generic;
using System.Collections;
using UnityEngine.AI;
using UnityEngine;

namespace FPS
{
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
}
