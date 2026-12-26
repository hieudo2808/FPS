using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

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

        public override bool ShouldSpawnForTeam(IReadOnlyList<PlayerProfile> profiles)
        {
            if (profiles == null || profiles.Count == 0)
                return false;

            // A downed or dead teammate does not hold it back: pacing already protects a fresh down.
            float totalInfection = 0f;
            int living = 0;
            for (int i = 0; i < profiles.Count; i++)
            {
                PlayerProfile profile = profiles[i];
                if (!InfectorPrey.IsLiving(profile)
                    || profile.cachedHealth == null || profile.cachedHealth.LifeState != PlayerLifeState.Alive)
                    continue;
                PlayerInfectionController infection = profile.cachedInfection;
                if (infection == null || infection.CurrentStage >= InfectionStage.Critical)
                    return false;
                totalInfection += infection.CurrentInfection;
                living++;
            }

            return living > 0 && totalInfection / living < 50f;
        }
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
}
