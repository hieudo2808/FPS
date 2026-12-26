using UnityEngine;

namespace FPS
{
    /// <summary>Publishes what the enemy is doing from the server and presents it on clients.</summary>
    public sealed class EnemyReplication
    {
        private readonly EnemyAI ai;

        public EnemyReplication(EnemyAI ai) => this.ai = ai;

        // Server side.
        private ushort serverActionSequence;
        private int serverActionStartTick;
        private EnemySpecialActionKind specialActionKind;
        private int specialAbilityDeadlineTick;
        // Client side.
        private ushort lastPresentedActionSequence;

        public bool SpecialActive { get; private set; }

        public void BeginAction()
        {
            serverActionSequence++;
            serverActionStartTick = GetServerTick();
        }

        public void StartSpecialAction(
            EnemySpecialActionKind actionKind,
            double deadlineServerTime)
        {
            if (!ai.CanRunServerLogic())
                return;

            if (actionKind == EnemySpecialActionKind.None)
            {
                EndSpecialAction();
                return;
            }

            if (!SpecialActive || specialActionKind != actionKind)
                BeginAction();

            SpecialActive = true;
            specialActionKind = actionKind;
            specialAbilityDeadlineTick = ServerTimeToTick(deadlineServerTime);
            Publish(force: true);
        }

        public void EndSpecialAction()
        {
            if (!ai.CanRunServerLogic())
                return;

            DropSpecialAction();
            Publish(force: true);
        }

        /// <summary>Forgets the special action without publishing it.</summary>
        public void DropSpecialAction()
        {
            SpecialActive = false;
            specialActionKind = EnemySpecialActionKind.None;
            specialAbilityDeadlineTick = 0;
        }

        public void Publish(bool force = false)
        {
            if (!ai.IsServer || !ai.IsSpawned)
                return;

            EnemyActionFlags flags = EnemyActionFlags.None;
            if (ai.BrainState == EnemyBrainState.Attack && ai.Melee.IsSwinging())
                flags |= EnemyActionFlags.Attack;
            if (ai.BrainState == EnemyBrainState.Dead)
                flags |= EnemyActionFlags.Dead;
            if (SpecialActive)
                flags |= EnemyActionFlags.SpecialAbility;
            if (specialActionKind == EnemySpecialActionKind.Stagger)
                flags |= EnemyActionFlags.Stagger;

            EnemyReplicatedState next = new EnemyReplicatedState
            {
                locomotion = ai.PublishedLocomotion(),
                speedSteps = EnemyReplicatedState.QuantizeSpeed(ai.Presentation.Speed),
                actionFlags = flags,
                specialActionKind = specialActionKind,
                actionSequence = serverActionSequence,
                actionStartServerTick = serverActionStartTick,
                specialAbilityDeadlineTick = specialAbilityDeadlineTick
            };
            ai.HitReaction.WriteTo(ref next);

            if (force || !next.Equals(ai.ReplicatedState))
                ai.ReplicatedState = next;
        }

        public void Apply(
            EnemyReplicatedState previous,
            EnemyReplicatedState current,
            bool force)
        {
            if (ai.BodyAnimator != null)
            {
                ai.Presentation.SetFloat(EnemyPresentation.AnimSpeed, current.PlanarSpeed);
                ai.Presentation.SetFloat(
                    EnemyPresentation.AnimLocomotionRate,
                    ai.LocomotionCalibration.ResolvePlaybackRate(current.PlanarSpeed));
            }

            bool newAction = force || current.actionSequence != lastPresentedActionSequence;
            int elapsedTicks = Mathf.Max(0, GetServerTick() - current.actionStartServerTick);
            int attackPresentationTicks = Mathf.CeilToInt(
                ai.AttackPresentationSeconds * GetNetworkTickRate());

            if ((current.actionFlags & EnemyActionFlags.Dead) != 0
                && (force || (previous.actionFlags & EnemyActionFlags.Dead) == 0))
            {
                if (force && ai.BodyAnimator != null && ai.BodyAnimator.HasState(0, EnemyPresentation.DeathStateHash))
                {
                    ai.BodyAnimator.Play(EnemyPresentation.DeathStateHash, 0, 1f);
                    ai.BodyAnimator.Update(0f);
                }
                else
                {
                    ai.Presentation.SetTrigger(EnemyPresentation.AnimDead);
                }

                if (!force)
                    ai.PresentDeathVoice();
            }
            else if (newAction
                && (current.actionFlags & EnemyActionFlags.Attack) != 0
                && elapsedTicks <= attackPresentationTicks)
            {
                ai.Presentation.SetTrigger(EnemyPresentation.AnimAttack);
                ai.PlayAttackVoice();
            }

            bool specialStarted = (current.actionFlags & EnemyActionFlags.SpecialAbility) != 0
                && (force || (previous.actionFlags & EnemyActionFlags.SpecialAbility) == 0 || newAction);
            bool specialEnded = (current.actionFlags & EnemyActionFlags.SpecialAbility) == 0
                && (previous.actionFlags & EnemyActionFlags.SpecialAbility) != 0;
            if (specialStarted && GetServerTick() < current.specialAbilityDeadlineTick)
                ai.PresentSpecialActionStarted(current.specialActionKind, elapsedTicks);
            else if (specialEnded)
                ai.PresentSpecialActionEnded(previous.specialActionKind);

            lastPresentedActionSequence = current.actionSequence;
            ai.HitReaction.PresentReplicated(current, force);
        }

        public void Reset()
        {
            serverActionSequence = 0;
            serverActionStartTick = 0;
            DropSpecialAction();
            lastPresentedActionSequence = 0;
        }

        private int GetServerTick()
        {
            // These ticks describe gameplay animation age; NGO transport ticks keep running during a reading pause.
            return Mathf.FloorToInt((float)(GameplayClock.Now(ai.NetworkManager) * GetNetworkTickRate()));
        }

        private int ServerTimeToTick(double serverTime)
        {
            if (serverTime <= 0.0)
                return 0;

            return Mathf.CeilToInt((float)(serverTime * GetNetworkTickRate()));
        }

        private int GetNetworkTickRate()
        {
            return ai.NetworkManager != null && ai.NetworkManager.NetworkConfig != null
                ? Mathf.Max(1, (int)ai.NetworkManager.NetworkConfig.TickRate)
                : NetworkGameplayPolicy.SimulationHz;
        }
    }
}
