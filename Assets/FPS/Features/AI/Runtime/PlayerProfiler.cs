using System.Collections.Generic;
using System.Linq;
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

        public List<Vector3> positionHistory = new List<Vector3>();
        public bool isCamping;
        public float campingDuration;


        public float currentHealth;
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
        private float lastPositionUpdate;
        private float lastPlayerCheck;
        private float lastStateUpdate;
        private float lastTeamMetricsUpdate;

        public List<PlayerProfile> AllProfiles => playerProfiles;
        public int PlayerCount => playerProfiles.Count;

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
            playerProfiles.Clear();
            int index = 0;
            foreach (var client in NetworkManager.Singleton.ConnectedClientsList.OrderBy(client => client.ClientId))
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
                profile ??= new PlayerProfile();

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
                var camera = playerObject.GetComponentInChildren<Camera>(true);
                profile.cameraTransform = camera != null ? camera.transform : null;

                playerProfiles.Add(profile);
            }

            foreach (ulong stale in profilesByClientId.Keys.Where(id => playerProfiles.All(profile => profile.clientId != id)).ToArray())
                profilesByClientId.Remove(stale);
            DirectorTrace.Receiver?.Invoke($"profiles,{NetworkManager.Singleton.ServerTime.Tick},{playerProfiles.Count}");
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

            var recent = profile.positionHistory.Skip(profile.positionHistory.Count - 20);
            Vector3 average = recent.Aggregate(Vector3.zero, (sum, position) => sum + position) / 20f;
            bool positionStable = recent.Max(position => Vector3.Distance(position, average)) < campingRadius;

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
            profile.isReloading = false;
            profile.currentAmmoPercent = 1f;
        }
    }

    // One fixed bucket per second. No sample means no directional preference.
    public sealed class RecentCombat
    {
        private struct Bucket { public int second, chances; public float ready, useful, support, potential; }
        private readonly Bucket[] buckets = new Bucket[30];
        private float nextChance, lastPoll, cachedScore;
        private int evaluated = -1;
        private ref Bucket Current(float now)
        {
            int second = (int)now;
            ref Bucket b = ref buckets[second % buckets.Length];
            if (b.second != second) b = new Bucket { second = second };
            return ref b;
        }
        public void Observe(float now, bool ready, float interval, bool supporting, float baseDamage = 100f)
        {
            float dt = Mathf.Clamp(now - lastPoll, 0, .3f);
            lastPoll = now;
            if (supporting) { Current(now).support += dt; return; }
            if (!ready) return;
            ref var b = ref Current(now);
            b.ready += dt;
            if (now >= nextChance)
            {
                b.chances++;
                b.potential += Mathf.Clamp(baseDamage, 1, 150);
                nextChance = now + Mathf.Max(interval, .1f);
            }
        }
        public void Credit(float now, float damage) => Current(now).useful += Mathf.Max(0, damage);
        public float Advantage(float now)
        {
            if (evaluated == (int)now) return cachedScore;
            evaluated = (int)now;
            float seconds = 0, damage = 0, help = 0, potential = 0;
            int chances = 0;
            foreach (var b in buckets)
                if (evaluated >= b.second && evaluated - b.second < 30)
                { seconds += b.ready; chances += b.chances; damage += b.useful; help += b.support; potential += b.potential; }
            return cachedScore = seconds < 10 || chances < 5 ? 0 : Mathf.Clamp01(damage / Mathf.Max(1, potential) + help * .025f);
        }
    }
}
