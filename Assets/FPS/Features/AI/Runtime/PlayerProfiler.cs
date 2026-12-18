using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    [System.Serializable]
    public class PlayerProfile
    {
        internal readonly RecentCombat recentCombat = new();
        internal WeaponManager weapons;
        internal WeaponFireHandler fire;
        public Transform playerTransform;
        public int playerIndex;
        public ulong clientId;
        public SessionPlayerId stablePlayerId;

        public Transform cameraTransform;
        public PlayerHealth cachedHealth;
        public PlayerInfectionController cachedInfection;
        public PlayerCombatTelemetry combatTelemetry;

        public List<Vector3> positionHistory = new List<Vector3>();
        public bool isCamping;
        public float campingDuration;

        public int totalKills;
        public int headshotKills;
        public float headshotRatio;

        public float currentHealth;
        public float currentInfection;
        public InfectionStage currentInfectionStage = InfectionStage.None;
        public float currentAmmoPercent = 1f;
        public bool isReloading;
        public Vector3 lookDirection;

        public float distanceToNearestAlly;
        public bool isIsolated;
    }

    public class PlayerProfiler : MonoBehaviour
    {
        public static PlayerProfiler Instance { get; private set; }

        [Header("Settings")]
        [SerializeField] private float positionUpdateInterval = 0.5f;
        [SerializeField] private int positionHistorySize = 60;
        [SerializeField] private float campingRadius = 5f;
        [SerializeField] private float campingTimeThreshold = 10f;
        [SerializeField] private float isolationDistance = 15f;
        [SerializeField] private float stateUpdateInterval = 0.1f;
        [SerializeField] private float teamMetricsUpdateInterval = 0.2f;

        private readonly List<PlayerProfile> playerProfiles = new List<PlayerProfile>();
        private readonly Dictionary<ulong, PlayerProfile> profilesByClientId = new Dictionary<ulong, PlayerProfile>();
        private readonly Dictionary<ulong, PlayerProfile> profilesByStableId = new Dictionary<ulong, PlayerProfile>();
        private readonly List<PlayerProfile> nextProfiles = new List<PlayerProfile>();
        private readonly List<NetworkClient> connectedClientCache = new List<NetworkClient>();
        private readonly HashSet<ulong> activeClientIds = new HashSet<ulong>();
        private readonly List<ulong> staleClientIds = new List<ulong>();
        private float lastPositionUpdate;
        private float lastPlayerCheck;
        private float lastStateUpdate;
        private float lastTeamMetricsUpdate;

        public List<PlayerProfile> AllProfiles => playerProfiles;
        public int PlayerCount => playerProfiles.Count;

        public int TeamCriticalInfectedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < playerProfiles.Count; i++)
                {
                    if (playerProfiles[i] != null && playerProfiles[i].currentInfectionStage >= InfectionStage.Critical)
                        count++;
                }
                return count;
            }
        }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private bool subscribedToNetworkEvents;

        private void Start()
        {
            // Subscribe sau Awake() của tất cả objects — đảm bảo NetworkManager đã init
            if (NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback += OnClientChanged;
                NetworkManager.Singleton.OnClientDisconnectCallback += OnClientChanged;
                subscribedToNetworkEvents = true;
            }
            RefreshPlayers();
        }

        private void OnDestroy()
        {
            if (subscribedToNetworkEvents && NetworkManager.Singleton != null)
            {
                NetworkManager.Singleton.OnClientConnectedCallback -= OnClientChanged;
                NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientChanged;
            }

            if (Instance == this)
                Instance = null;
        }

        private void OnClientChanged(ulong clientId) => RefreshPlayers();

        private void Update()
        {
            // Lobby connections may precede campaign PlayerObject spawns or replacements.
            if (Time.time - lastPlayerCheck >= .25f)
            {
                lastPlayerCheck = Time.time;
                var network = NetworkManager.Singleton;
                if (network != null && network.IsListening && network.IsServer && RosterChanged(network))
                    RefreshNetworkPlayers();
            }

            if (Time.time - lastPositionUpdate >= positionUpdateInterval)
            {
                UpdatePositionTracking();
                lastPositionUpdate = Time.time;
            }

            if (Time.time - lastStateUpdate >= Mathf.Max(0.02f, stateUpdateInterval))
            {
                UpdateCurrentState();
                lastStateUpdate = Time.time;
            }

            if (playerProfiles.Count > 1 && Time.time - lastTeamMetricsUpdate >= Mathf.Max(0.02f, teamMetricsUpdateInterval))
            {
                UpdateTeamMetrics();
                lastTeamMetricsUpdate = Time.time;
            }
        }

        private bool RosterChanged(NetworkManager network)
        {
            int count = 0;
            foreach (var client in network.ConnectedClientsList)
            {
                var obj = client.PlayerObject;
                if (obj == null || !obj.IsSpawned || !obj.gameObject.activeInHierarchy) continue;
                if (obj.TryGetComponent<PlayerHealth>(out var health) && health.IsDead) continue;
                if (!profilesByClientId.TryGetValue(client.ClientId, out var profile)
                    || profile.playerTransform != obj.transform || profile.cachedHealth != health
                    || health != null && health.StablePlayerId.Value != profile.stablePlayerId.Value) return true;
                count++;
            }
            return count != playerProfiles.Count;
        }

        private void RefreshPlayers()
        {
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
                RefreshNetworkPlayers();
        }

        private void RefreshNetworkPlayers()
        {
            nextProfiles.Clear();
            connectedClientCache.Clear();

            foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
                connectedClientCache.Add(client);

            connectedClientCache.Sort(CompareNetworkClientsById);

            int index = 0;
            foreach (var client in connectedClientCache)
            {
                NetworkObject playerObject = client.PlayerObject;
                if (playerObject == null || !playerObject.IsSpawned) continue;
                if (!playerObject.gameObject.activeInHierarchy) continue;

                PlayerHealth playerHealth = playerObject.GetComponent<PlayerHealth>();
                if (playerHealth != null && playerHealth.IsDead) continue;

                SessionPlayerId stablePlayerId = playerHealth != null ? playerHealth.StablePlayerId : default;
                PlayerProfile profile = null;
                if (stablePlayerId.IsValid)
                    profilesByStableId.TryGetValue(stablePlayerId.Value, out profile);
                if (profile == null && profilesByClientId.TryGetValue(client.ClientId, out var byClient)
                    && (!stablePlayerId.IsValid || !byClient.stablePlayerId.IsValid || byClient.stablePlayerId.Value == stablePlayerId.Value))
                    profile = byClient;
                if (profile == null)
                {
                    profile = new PlayerProfile();
                }

                profilesByClientId[client.ClientId] = profile;
                if (stablePlayerId.IsValid)
                    profilesByStableId[stablePlayerId.Value] = profile;
                profile.clientId = client.ClientId;
                profile.stablePlayerId = stablePlayerId;
                profile.playerTransform = playerObject.transform;
                profile.cachedHealth = playerHealth;
                profile.weapons = playerObject.GetComponent<WeaponManager>();
                profile.fire = playerObject.GetComponent<WeaponFireHandler>();
                profile.cachedInfection = playerObject.GetComponent<PlayerInfectionController>();
                profile.playerIndex = index++;
                profile.cameraTransform = FindCameraTransform(playerObject.gameObject);
                profile.combatTelemetry = playerObject.GetComponent<PlayerCombatTelemetry>();

                nextProfiles.Add(profile);
            }

            playerProfiles.Clear();
            playerProfiles.AddRange(nextProfiles);

            CleanupStaleProfiles();
            DirectorTrace.Receiver?.Invoke($"profiles,{NetworkManager.Singleton.ServerTime.Tick},{playerProfiles.Count}");
        }

        private void CleanupStaleProfiles()
        {
            activeClientIds.Clear();
            staleClientIds.Clear();

            for (int i = 0; i < nextProfiles.Count; i++)
                activeClientIds.Add(nextProfiles[i].clientId);

            foreach (ulong clientId in profilesByClientId.Keys)
            {
                if (!activeClientIds.Contains(clientId))
                {
                    staleClientIds.Add(clientId);
                }
            }

            foreach (ulong clientId in staleClientIds)
            {
                profilesByClientId.Remove(clientId);
            }
        }

        private static int CompareNetworkClientsById(NetworkClient left, NetworkClient right)
        {
            return left.ClientId.CompareTo(right.ClientId);
        }

        private static Transform FindCameraTransform(GameObject player)
        {
            Camera playerCamera = player.GetComponentInChildren<Camera>(true);
            return playerCamera != null ? playerCamera.transform : null;
        }

        private void UpdatePositionTracking()
        {
            foreach (var profile in playerProfiles)
            {
                if (!IsProfileValid(profile)) continue;

                profile.positionHistory.Add(profile.playerTransform.position);

                while (profile.positionHistory.Count > positionHistorySize)
                {
                    profile.positionHistory.RemoveAt(0);
                }

                UpdateCampingStatus(profile);
            }
        }

        private void UpdateCampingStatus(PlayerProfile profile)
        {
            if (profile.positionHistory.Count < 20) return;

            int checkCount = Mathf.Min(20, profile.positionHistory.Count);
            Vector3 avgPosition = Vector3.zero;

            for (int i = profile.positionHistory.Count - checkCount; i < profile.positionHistory.Count; i++)
            {
                avgPosition += profile.positionHistory[i];
            }
            avgPosition /= checkCount;

            float maxDeviation = 0f;
            for (int i = profile.positionHistory.Count - checkCount; i < profile.positionHistory.Count; i++)
            {
                float dist = Vector3.Distance(profile.positionHistory[i], avgPosition);
                maxDeviation = Mathf.Max(maxDeviation, dist);
            }

            bool positionStable = maxDeviation < campingRadius;

            if (positionStable)
            {
                profile.campingDuration += positionUpdateInterval;
                profile.isCamping = profile.campingDuration >= campingTimeThreshold;
            }
            else
            {
                profile.campingDuration = 0f;
                profile.isCamping = false;
            }
        }

        private void UpdateCurrentState()
        {
            foreach (var profile in playerProfiles)
            {
                if (!IsProfileValid(profile)) continue;

                if (profile.cachedHealth != null)
                    profile.currentHealth = profile.cachedHealth.CurrentHealth;

                if (profile.cachedInfection != null)
                {
                    profile.currentInfection = profile.cachedInfection.CurrentInfection;
                    profile.currentInfectionStage = profile.cachedInfection.CurrentStage;
                }

                UpdateCombatTelemetry(profile);
                profile.lookDirection = profile.cameraTransform != null
                    ? profile.cameraTransform.forward
                    : profile.playerTransform.forward;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                    ObserveOpportunity(profile);
            }
        }

        private static void ObserveOpportunity(PlayerProfile profile)
        {
            var actor = profile.cachedHealth;
            var weapon = profile.weapons != null ? profile.weapons.GetWeapon(profile.weapons.CurrentWeaponIndex) : null;
            var data = weapon != null ? weapon.Data : null;
            var campaign = CampaignMissionController.Instance;
            bool helping = campaign != null && campaign.IsAiding(profile.clientId);
            bool ready = false;
            if (!helping && data != null && actor != null && actor.CanUseCombat && campaign?.BlocksInput != true
                && profile.fire != null && profile.fire.IsSpawned && !profile.fire.IsServerReloading
                && !profile.fire.IsServerEquipping && profile.fire.ServerMagazineAmmo > 0)
            {
                var origin = actor.transform.position + Vector3.up * 1.55f;
                foreach (var enemy in EnemyAI.PressureRoster)
                {
                    if (enemy == null || !enemy.IsAliveForDirector) continue;
                    var aim = enemy.transform.position + Vector3.up;
                    Vector3 delta = aim - origin;
                    if (delta.sqrMagnitude > data.MaximumTravelDistance * data.MaximumTravelDistance
                        || Vector3.Dot(delta.normalized, profile.lookDirection) < .64f) continue;
                    if (CombatLineOfSight.IsClear(origin, aim, actor.transform, enemy.transform)) { ready = true; break; }
                }
            }
            profile.recentCombat.Observe(Time.time, ready, data != null ? data.FireInterval : 1, helping, data != null ? data.damage : 0);
            DirectorTrace.Receiver?.Invoke($"opportunity,{NetworkManager.Singleton.ServerTime.Tick},{profile.clientId},{ready},{helping},{actor != null && actor.CanUseCombat},{profile.isReloading},{profile.currentAmmoPercent:F2}");
        }

        private void UpdateTeamMetrics()
        {
            foreach (var profile in playerProfiles)
            {
                if (!IsProfileValid(profile)) continue;

                float nearestDist = float.MaxValue;

                foreach (var other in playerProfiles)
                {
                    if (other == profile || !IsProfileValid(other)) continue;

                    float dist = Vector3.Distance(
                        profile.playerTransform.position,
                        other.playerTransform.position
                    );
                    nearestDist = Mathf.Min(nearestDist, dist);
                }

                profile.distanceToNearestAlly = nearestDist;
                profile.isIsolated = nearestDist > isolationDistance;
            }
        }

        public void ReportKill(int playerIndex, Vector3 zombiePosition, bool wasHeadshot, float reactionTime)
        {
            if (playerIndex < 0 || playerIndex >= playerProfiles.Count) return;

            var profile = playerProfiles[playerIndex];
            if (!IsProfileValid(profile)) return;

            profile.totalKills++;

            if (wasHeadshot)
                profile.headshotKills++;

            profile.headshotRatio = (float)profile.headshotKills / profile.totalKills;

            SessionPlayerId stableId = profile.cachedHealth != null
                ? profile.cachedHealth.StablePlayerId
                : default;
            NetworkManager networkManager = NetworkManager.Singleton;
            NetworkGameManager.Instance?.Telemetry?.RecordKill(
                stableId,
                networkManager != null && networkManager.IsListening ? networkManager.ServerTime.Tick : 0,
                wasHeadshot);

        }

        public void ReportKill(DamageInfo damageInfo, Vector3 zombiePosition)
        {
            if (!damageInfo.HasAttacker) return;

            int playerIndex = damageInfo.attackerPlayerIndex;
            if (damageInfo.attackerSessionId != 0)
            {
                playerIndex = -1;
                foreach (var actor in playerProfiles)
                    if (actor.stablePlayerId.Value == damageInfo.attackerSessionId) { playerIndex = actor.playerIndex; break; }
            }
            else if (damageInfo.attackerClientId != ulong.MaxValue)
            {
                PlayerProfile profile = GetProfileByClientId(damageInfo.attackerClientId);
                playerIndex = profile != null ? profile.playerIndex : -1;
            }

            if (playerIndex < 0) return;

            ReportKill(playerIndex, zombiePosition, damageInfo.isHeadshot, damageInfo.reactionTime);
        }

        public PlayerProfile GetProfileByClientId(ulong clientId)
        {
            return profilesByClientId.TryGetValue(clientId, out PlayerProfile profile) ? profile : null;
        }

        public PlayerProfile GetCarryPlayer()
        {
            PlayerProfile carry = null;
            float highestThreat = 0f;

            foreach (var profile in playerProfiles)
            {
                if (!IsProfileValid(profile)) continue;

                float threat = profile.recentCombat.Advantage(Time.time);
                if (threat > highestThreat)
                {
                    highestThreat = threat;
                    carry = profile;
                }
            }
            return carry;
        }

        private static bool IsProfileValid(PlayerProfile profile)
        {
            if (profile == null || profile.playerTransform == null) return false;
            if (!profile.playerTransform.gameObject.activeInHierarchy) return false;

            return profile.cachedHealth == null || !profile.cachedHealth.IsDead;
        }

        public PlayerProfile GetNearest(Vector3 position)
        {
            PlayerProfile nearest = null;
            float minDist = float.MaxValue;
            foreach (var profile in playerProfiles)
            {
                if (!IsProfileValid(profile)) continue;
                float dist = (profile.playerTransform.position - position).sqrMagnitude;
                if (dist < minDist) { minDist = dist; nearest = profile; }
            }
            return nearest;
        }

        public Vector3 GetCentroid()
        {
            if (playerProfiles.Count == 0) return Vector3.zero;
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (var p in playerProfiles)
                if (p.playerTransform != null) { sum += p.playerTransform.position; count++; }
            return count > 0 ? sum / count : Vector3.zero;
        }

        public PlayerProfile GetProfileByTransform(Transform t)
        {
            foreach (var p in playerProfiles)
                if (p.playerTransform == t) return p;
            return null;
        }

        private void UpdateCombatTelemetry(PlayerProfile profile)
        {
            if (profile.fire != null && profile.fire.IsServer && profile.fire.IsSpawned && profile.weapons != null
                && profile.weapons.GetWeapon(profile.weapons.CurrentWeaponIndex)?.Data is { } weapon)
            {
                profile.isReloading = profile.fire.IsServerReloading;
                profile.currentAmmoPercent = Mathf.Clamp01(profile.fire.ServerMagazineAmmo / (float)Mathf.Max(1, weapon.magazineSize));
                return;
            }
            if (profile.combatTelemetry == null)
            {
                profile.isReloading = false;
                profile.currentAmmoPercent = 1f;
                return;
            }

            if (!profile.combatTelemetry.IsFresh())
            {
                profile.isReloading = false;
                profile.currentAmmoPercent = 1f;
                return;
            }

            profile.isReloading = profile.combatTelemetry.IsReloading;
            profile.currentAmmoPercent = profile.combatTelemetry.AmmoPercent;
        }
    }
}
