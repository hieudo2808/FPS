using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    public class SpecialInfectedRegistry : MonoBehaviour
    {
        public static SpecialInfectedRegistry Instance { get; private set; }
        public event System.Action<GameObject> OnSpecialSpawned;

        [Header("Special Infected Types")]
        [SerializeField] private List<SpecialInfectedData> specialTypes = new List<SpecialInfectedData>();

        [Header("Spawn Settings")]
        [SerializeField] private float minTimeBetweenSpecials = 30f;
        [Tooltip("Without a special for this long, the next wave outside Relax is one. Peak alone is too short to rely on.")]
        [SerializeField] private float maxTimeBetweenSpecials = 90f;
        [SerializeField] private int maxSpecialsAlive = 2;

        private float lastSpecialSpawnTime;
        private List<GameObject> aliveSpecials = new List<GameObject>();
        private float lastAliveCleanupTime = -999f;
        [SerializeField] private float aliveCleanupInterval = 0.5f;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                lastSpecialSpawnTime = Time.time;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (Time.time - lastAliveCleanupTime < aliveCleanupInterval)
                return;

            lastAliveCleanupTime = Time.time;
            aliveSpecials.RemoveAll(s => s == null || !s.activeInHierarchy);
        }

        private void Start()
        {
            if (ZombiePoolManager.Instance == null)
                return;

            for (int i = 0; i < specialTypes.Count; i++)
            {
                SpecialInfectedData special = specialTypes[i];
                if (IsPlayableSpecial(special))
                    ZombiePoolManager.Instance.InitializePool(special.prefab, 2);
            }
        }

        public bool SpecialOverdue => Time.time - lastSpecialSpawnTime >= maxTimeBetweenSpecials;

        public bool CanSpawnSpecial()
        {
            if (AdaptiveGateClosed()) return false;
            if (Time.time - lastSpecialSpawnTime < minTimeBetweenSpecials)
                return false;

            if (aliveSpecials.Count >= maxSpecialsAlive)
                return false;

            return AvailableSpecials().Any();
        }

        private IEnumerable<SpecialInfectedData> AvailableSpecials()
        {
            var campaign = CampaignMissionController.Instance;
            bool solo = (PlayerProfiler.Instance?.PlayerCount ?? 1) == 1;
            return specialTypes.Where(special =>
                (campaign == null || campaign.AllowsSpecial(special.type.ToString()))
                && IsPlayableSpecial(special)
                && (!solo || special.allowedInSolo)
                && special.IsReady
                && GetSpecialCost(special.type) <= GetRemainingBudget()
                && !HasReachedTypeCap(special.type)
                && PassesSpawnRules(special));
        }

        public SpecialInfectedData GetRandomSpecial()
        {
            List<SpecialInfectedData> available = AvailableSpecials().ToList();
            if (available.Count == 0)
                return null;

            // Never the same type twice in a row while another one is allowed.
            if (available.Count > 1)
            {
                SpecialInfectedData latest = available[0];
                foreach (var special in available)
                    if (special.lastSpawnTime > latest.lastSpawnTime) latest = special;
                if (latest.lastSpawnTime > 0f) available.Remove(latest);
            }

            float totalWeight = 0f;
            foreach (var special in available) totalWeight += special.spawnWeight;
            float random = Random.Range(0, totalWeight);
            float cumulative = 0f;
            
            foreach (var special in available)
            {
                cumulative += special.spawnWeight;
                if (random < cumulative)
                    return special;
            }
            
            return available[0];
        }

        public GameObject SpawnSpecial(Vector3 position)
        {
            if (!CanSpawnSpecial()) return null;

            var data = GetRandomSpecial();
            if (data == null)
                return null;
            
            if (CampaignMissionController.Instance != null
                && (DirectorSpawnService.Instance == null
                    || !DirectorSpawnService.Instance.ValidateCampaignSpecialPosition(position, data.type == SpecialType.Tank, data.type == SpecialType.Infector)))
                return null;

            return SpawnRegisteredSpecial(data, position);
        }

        private static bool AdaptiveGateClosed()
        {
            var director = AIDirector.Instance;
            return director != null && !director.AdaptiveSpecialGateOpen;
        }

        public bool HasLivingSpecial
        {
            get
            {
                foreach (var special in aliveSpecials)
                    if (special != null && special.activeInHierarchy
                        && (special.GetComponent<EnemyHealth>() == null || !special.GetComponent<EnemyHealth>().IsDead)) return true;
                return false;
            }
        }

        public GameObject TrySpawnCampaignTank(Vector3 position, bool relaxed = false)
        {
            // Authored story beats bypass optional budgets and first respect protection and other specials.
            // Once the caller escalates to relaxed, only physical validity remains: the beat is mandatory.
            if (!relaxed && (HasLivingSpecial || AIDirector.Instance != null && AIDirector.Instance.AdaptiveSpawningBlocked)) return null;
            var campaign = CampaignMissionController.Instance;
            if (campaign == null || !campaign.IsSpawned || !campaign.IsServer || campaign.ActivePlayerCount == 0
                || campaign.State.phase is CampaignPhase.Insertion or CampaignPhase.Transitioning or CampaignPhase.Completed or CampaignPhase.Failed
                || campaign.State.tankStage != CampaignTankStage.Pending || DirectorSpawnService.Instance == null
                || !DirectorSpawnService.Instance.IsTankPositionValid(position)) return null;
            var data = specialTypes.Find(entry => entry != null && entry.type == SpecialType.Tank && IsPlayableSpecial(entry));
            if (data == null || data.prefab.GetComponent<NetworkObject>() == null || data.prefab.GetComponent<EnemyHealth>() == null) return null;
            // Story encounters intentionally bypass random weight, peak budget and optional-health cooldown rules.
            return SpawnRegisteredSpecial(data, position);
        }

        private GameObject SpawnRegisteredSpecial(SpecialInfectedData data, Vector3 position)
        {
            GameObject special = ZombiePoolManager.Instance != null
                ? ZombiePoolManager.Instance.GetZombie(data.prefab, position, Quaternion.identity)
                : Instantiate(data.prefab, position, Quaternion.identity);
            if (special == null)
                return null;
            var networkObject = special.GetComponent<NetworkObject>();
            if (networkObject != null && !networkObject.IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                networkObject.Spawn(true);
            data.lastSpawnTime = Time.time;
            lastSpecialSpawnTime = Time.time;
            
            aliveSpecials.RemoveAll(existing => existing == null || !existing.activeInHierarchy || existing == special);
            aliveSpecials.Add(special);
            OnSpecialSpawned?.Invoke(special);

            return special;
        }

        private const int Budget = 4;

        public static int GetSpecialCost(SpecialType type)
        {
            return type switch
            {
                SpecialType.Screamer => 1,
                SpecialType.Infector => 2,
                SpecialType.Tank => 3,
                _ => 1
            };
        }

        public int GetRemainingBudget()
        {
            int spent = 0;
            for (int i = aliveSpecials.Count - 1; i >= 0; i--)
            {
                GameObject special = aliveSpecials[i];
                if (special == null)
                {
                    aliveSpecials.RemoveAt(i);
                    continue;
                }

                SpecialInfectedBase brain = special.GetComponent<SpecialInfectedBase>();
                if (brain != null)
                    spent += GetSpecialCost(brain.Type);
            }
            return Mathf.Max(0, Budget - spent);
        }

        /// <summary>One of each type at a time, so a Screamer in hiding does not hold back an Infector.</summary>
        private bool HasReachedTypeCap(SpecialType type)
        {
            for (int i = 0; i < aliveSpecials.Count; i++)
            {
                SpecialInfectedBase brain = aliveSpecials[i] != null
                    ? aliveSpecials[i].GetComponent<SpecialInfectedBase>()
                    : null;
                if (brain != null && brain.Type == type)
                    return true;
            }
            return false;
        }

        private bool PassesSpawnRules(SpecialInfectedData special)
        {
            SpecialInfectedBase specialBrain = special.prefab != null
                ? special.prefab.GetComponent<SpecialInfectedBase>()
                : null;

            if (specialBrain == null)
                return true;

            IReadOnlyList<PlayerProfile> profiles = PlayerProfiler.Instance != null
                ? PlayerProfiler.Instance.AllProfiles
                : null;
            return specialBrain.ShouldSpawnForTeam(profiles);
        }

        private static bool IsPlayableSpecial(SpecialInfectedData special)
        {
            return special != null
                && special.IsPlayable
                && special.prefab != null;
        }
    }

    [System.Serializable]
    public enum SpecialImplementationState
    {
        FrameworkOnly,
        Playable
    }

    [System.Serializable]
    public class SpecialInfectedData
    {
        public string displayName;
        public SpecialType type;
        public GameObject prefab;
        public SpecialImplementationState implementationState = SpecialImplementationState.FrameworkOnly;
        public bool allowedInSolo = true;
        public float spawnWeight = 5f;
        public float cooldown = 60f;

        [HideInInspector]
        public float lastSpawnTime = -999f;

        public bool IsReady => Time.time - lastSpawnTime >= cooldown;
        public bool IsPlayable => implementationState == SpecialImplementationState.Playable;
    }
}
