using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public class EnemyHealth : NetworkBehaviour, IPoolResettable, IAttributedDamageable
    {
        public void ResetForPool() => ResetHealth();
        [Header("Health Settings")]
        [SerializeField] private float maxHealth = 100f;

        [Header("Death Settings")]
        [SerializeField] private float destroyDelay = 3f;

        // FIX 2: NetworkVariable để client biết HP hiện tại
        // Cần cho health bar UI, hit feedback, death visual, v.v.
        private NetworkVariable<float> currentHealth = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private readonly NetworkVariable<float> networkMaxHealth = new NetworkVariable<float>(
            0f,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        // FIX 5: isDead cũng sync để client trigger animation/ragdoll
        private NetworkVariable<bool> isDead = new NetworkVariable<bool>(
            false,
            NetworkVariableReadPermission.Everyone,
            NetworkVariableWritePermission.Server
        );

        private float originalMaxHealth;
        private float localCurrentHealth;
        private bool localIsDead;

        // Offline/edit-mode instances do not have a NetworkBehaviour binding. Keep their
        // state in memory instead of writing a NetworkVariable before NGO has spawned them.
        private bool HasBoundNetworkState => IsSpawned
            && NetworkManager.Singleton != null
            && NetworkManager.Singleton.IsListening;

        private bool CanMutateAuthoritativeState => !HasBoundNetworkState || IsServer;

        // Properties
        public float CurrentHealth => HasBoundNetworkState ? currentHealth.Value : localCurrentHealth;
        public float MaxHealth => HasBoundNetworkState ? networkMaxHealth.Value : maxHealth;
        public float AuthoredMaxHealth => originalMaxHealth > 0f ? originalMaxHealth : maxHealth;
        public bool IsDead => HasBoundNetworkState ? isDead.Value : localIsDead;
        public float PartyHealthScale { get; private set; } = 1f;

        public event System.Action<DamageInfo> OnDamageApplied;
        public event System.Action OnDeathServer;

        // FIX 3: Start() chỉ cache component, KHÔNG init state network
        // Tránh race condition với OnNetworkSpawn
        private void Awake()
        {
            originalMaxHealth = maxHealth;
            localCurrentHealth = maxHealth;
            localIsDead = false;
        }

        public override void OnNetworkSpawn()
        {
            isDead.OnValueChanged += HandleDeathChanged;

            // FIX 3: Chỉ server khởi tạo state
            if (IsServer)
            {
                networkMaxHealth.Value = maxHealth;
                currentHealth.Value = maxHealth;
                isDead.Value = false;
            }
        }

        public override void OnNetworkDespawn()
        {
            isDead.OnValueChanged -= HandleDeathChanged;
            PartyHealthScale = 1f;
        }

        private void HandleDeathChanged(bool previous, bool current)
        {
            // Disable collider trên tất cả client để không block raycast
            if (current && !previous && TryGetComponent<Collider>(out var col))
                col.enabled = false;
        }

        // DAMAGE: Only server-authoritative gameplay code may call TakeDamage.
        // WeaponFireHandler.RequestFireServerRpc validates the shot and looks up damage from WeaponData.
        // Gọi trực tiếp từ server-side code (EnemyAI, trap, explosion, v.v.)
        public void TakeDamage(float damage)
        {
            if (!CanMutateAuthoritativeState) return;
            TakeDamage(new DamageInfo(damage));
        }

        public void TakeDamage(DamageInfo damageInfo)
        {
            if (!CanMutateAuthoritativeState) return;
            if (IsDead || damageInfo.amount <= 0f) return;

            TakeDamageInternal(damageInfo);
        }

        private void TakeDamageInternal(DamageInfo damageInfo)
        {
            float appliedDamage = Mathf.Min(CurrentHealth, damageInfo.amount);
            if (appliedDamage <= 0f)
                return;

            float nextHealth = Mathf.Max(0f, CurrentHealth - appliedDamage);
            SetCurrentHealth(nextHealth);
            var source = PlayerProfiler.Instance?.GetProfileByClientId(damageInfo.attackerClientId);
            if (source != null && (damageInfo.attackerSessionId == 0 || source.stablePlayerId.Value == damageInfo.attackerSessionId))
                source.recentCombat.Credit(Time.time, appliedDamage);
            damageInfo.amount = appliedDamage;
            OnDamageApplied?.Invoke(damageInfo);

            if (CurrentHealth <= 0f)
                Die();
        }

        internal void SetPartyHealthScale(float partyHealthScale)
        {
            if (CanMutateAuthoritativeState)
                PartyHealthScale = partyHealthScale;
        }

        public void SetMaxHealth(float newMaxHealth)
        {
            if (!CanMutateAuthoritativeState) return;

            maxHealth = Mathf.Max(1f, newMaxHealth);
            if (HasBoundNetworkState)
                networkMaxHealth.Value = maxHealth;

            SetCurrentHealth(maxHealth);

            GameLog.Info(() => $"[EnemyHealth] {gameObject.name} maxHealth scaled to {MaxHealth}");
        }

        private void Die()
        {
            if (IsDead) return; // double-check

            SetDead(true);
            SetCurrentHealth(0f);
            GameLog.Info(() => $"[EnemyHealth] {gameObject.name} died!");

            OnDeathServer?.Invoke();
            AIDirector.Instance?.OnZombieDied();

            StartCoroutine(LeaveAfterDeath());
        }

        private IEnumerator LeaveAfterDeath()
        {
            bool networked = IsSpawned;
            yield return new WaitForSeconds(destroyDelay);
            // Something else may have despawned the body during the delay.
            if (networked && !IsSpawned) yield break;

            if (ZombiePoolManager.HasInstance) ZombiePoolManager.Instance.ReturnZombie(gameObject);
            else if (networked) NetworkObject.Despawn(true);
            else Destroy(gameObject);
        }

        public void ResetHealth()
        {
            if (!CanMutateAuthoritativeState) return;

            PartyHealthScale = 1f;
            SetDead(false);
            maxHealth = originalMaxHealth;
            if (HasBoundNetworkState)
                networkMaxHealth.Value = maxHealth;
            SetCurrentHealth(maxHealth);
        }

        private void SetCurrentHealth(float value)
        {
            if (HasBoundNetworkState)
                currentHealth.Value = value;
            else
                localCurrentHealth = value;
        }

        private void SetDead(bool value)
        {
            if (HasBoundNetworkState)
                isDead.Value = value;
            else
                localIsDead = value;
        }
    }
}
